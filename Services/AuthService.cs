using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Security;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Services;

public sealed class AuthService
{
    private readonly GatewayDbContext _context;
    private readonly JwtService _jwt;
    private readonly IOtpService _otp;
    private readonly IPhoneLinkTicketService _linkTickets;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        GatewayDbContext context,
        JwtService jwt,
        IOtpService otp,
        IPhoneLinkTicketService linkTickets,
        ILogger<AuthService> logger)
    {
        _context = context;
        _jwt = jwt;
        _otp = otp;
        _linkTickets = linkTickets;
        _logger = logger;
    }

    // ==================================================
    // Registration
    // ==================================================

    public async Task<string> Register(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var displayName = request.ResolvedDisplayName ?? string.Empty;
        if (displayName.Length is < 2 or > 64)
            throw new InvalidAuthRequestException("Display name must be 2 to 64 characters.");

        PasswordPolicy.ValidateConfirmation(request.Password, request.ConfirmPassword);
        PasswordPolicy.ValidatePassword(request.Password);

        if (!SmsIrMobileNormalizer.TryNormalize(request.ResolvedPhone, out var normalizedPhone))
            throw new InvalidAuthRequestException("Invalid mobile number format.");

        var otpCode = request.ResolvedOtp;
        if (string.IsNullOrWhiteSpace(otpCode))
            throw new InvalidAuthRequestException("Verification code is required.");

        // Consume the OTP before creating the user — single-use and proves phone ownership.
        await _otp.VerifyAsync(
            OtpPurposes.Registration,
            normalizedPhone,
            otpCode,
            cancellationToken);

        var phoneTaken = await _context.Users.AnyAsync(
            x => x.NormalizedPhone == normalizedPhone && x.PhoneVerified,
            cancellationToken);

        if (phoneTaken)
            throw new PhoneInUseException();

        var email = NormalizeEmail(request.Email);
        if (email is not null)
        {
            if (_jwt.IsAdminEmail(email))
                throw new InvalidAuthRequestException("This email is reserved.");
            if (email.Length > 254)
                throw new InvalidAuthRequestException("Email must be at most 254 characters.");

            var emailTaken = await _context.Users.AnyAsync(
                x => x.Email != null && x.Email.ToLower() == email,
                cancellationToken);

            if (emailTaken)
                throw new AuthException(StatusCodes.Status409Conflict, "Email is already in use.", AuthErrorCodes.EmailInUse);
        }

        var now = DateTime.UtcNow;
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = displayName,
            PasswordHash = BCryptLib.HashPassword(request.Password),
            Phone = normalizedPhone,
            NormalizedPhone = normalizedPhone,
            PhoneVerified = true,
            PhoneVerifiedAt = now,
            CreatedAt = now,
            IsActive = true
        };

        _context.Users.Add(user);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Register unique constraint conflict");
            var detail = ex.InnerException?.Message ?? ex.Message;
            if (detail.Contains("Email", StringComparison.OrdinalIgnoreCase))
                throw new AuthException(StatusCodes.Status409Conflict, "Email is already in use.", AuthErrorCodes.EmailInUse);
            throw new PhoneInUseException();
        }

        return _jwt.GenerateToken(user);
    }

    // ==================================================
    // Login
    // ==================================================

    public async Task<string> Login(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidAuthRequestException("Password is required.");

        var phoneCandidate = request.ResolvedPhone;
        var legacyIdentifier = request.ResolvedLegacyIdentifier;

        // A mobile number arriving in the legacy field is still a phone login.
        if (string.IsNullOrWhiteSpace(phoneCandidate) &&
            SmsIrMobileNormalizer.TryNormalize(legacyIdentifier, out _))
        {
            phoneCandidate = legacyIdentifier;
        }

        UserEntity? user;

        if (SmsIrMobileNormalizer.TryNormalize(phoneCandidate, out var normalizedPhone))
        {
            user = await _context.Users.FirstOrDefaultAsync(
                x => x.NormalizedPhone == normalizedPhone && x.PhoneVerified,
                cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(legacyIdentifier))
        {
            // Legacy email login for accounts created before phone auth.
            var email = NormalizeEmail(legacyIdentifier);
            user = email is null
                ? null
                : await _context.Users.FirstOrDefaultAsync(
                    x => x.Email == email,
                    cancellationToken);
        }
        else
        {
            throw new InvalidAuthRequestException("Mobile number is required.");
        }

        // Uniform failure — no account enumeration and no Google-only disclosure.
        if (user is null ||
            !user.IsActive ||
            !BCryptLib.Verify(request.Password, user.PasswordHash))
        {
            throw new AuthenticationFailedException(AuthErrorCodes.InvalidCredentials);
        }

        user.LastLogin = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return _jwt.GenerateToken(user);
    }

    // ==================================================
    // OTP dispatch
    // ==================================================

    public OtpDispatch EstimateOtpDispatch() => _otp.EstimateDispatch();

    public async Task<OtpDispatch> SendOtpForPurposeAsync(
        string purpose,
        string destination,
        Guid? authenticatedUserId,
        string? linkToken = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPurpose = OtpPurposes.Normalize(purpose)
            ?? throw new InvalidAuthRequestException("Invalid OTP purpose.");

        switch (normalizedPurpose)
        {
            case OtpPurposes.LinkPhone:
            {
                // Google link flow: the persisted ticket stands in for a Bearer token.
                var userId = authenticatedUserId;

                if (userId is null && !string.IsNullOrWhiteSpace(linkToken))
                {
                    var ticket = await _linkTickets.ResolveAsync(linkToken, cancellationToken)
                        ?? throw new AuthenticationFailedException(AuthErrorCodes.LinkTokenInvalid);
                    userId = ticket.UserId;
                }

                if (userId is null)
                    throw new AuthenticationFailedException();

                return await SendPhoneVerificationOtpAsync(
                    userId.Value,
                    destination,
                    OtpPurposes.LinkPhone,
                    cancellationToken);
            }

            case OtpPurposes.PhoneVerification:
            {
                if (authenticatedUserId is null)
                    throw new AuthenticationFailedException();

                return await SendPhoneVerificationOtpAsync(
                    authenticatedUserId.Value,
                    destination,
                    OtpPurposes.PhoneVerification,
                    cancellationToken);
            }

            case OtpPurposes.PasswordReset:
                return await ForgotPasswordAsync(
                    new ForgotPasswordRequest { Phone = destination },
                    cancellationToken);

            case OtpPurposes.Registration:
            {
                if (!SmsIrMobileNormalizer.TryNormalize(destination, out var normalized))
                    throw new InvalidAuthRequestException("Invalid mobile number format.");

                var taken = await _context.Users.AnyAsync(
                    x => x.NormalizedPhone == normalized && x.PhoneVerified,
                    cancellationToken);

                if (taken)
                    throw new PhoneInUseException();

                return await _otp.SendAsync(
                    OtpPurposes.Registration,
                    normalized,
                    userId: null,
                    cancellationToken);
            }

            case OtpPurposes.LoginVerification:
            {
                if (!SmsIrMobileNormalizer.TryNormalize(destination, out var normalized))
                    throw new InvalidAuthRequestException("Invalid mobile number format.");

                var user = await _context.Users.FirstOrDefaultAsync(
                    x => x.NormalizedPhone == normalized && x.PhoneVerified && x.IsActive,
                    cancellationToken);

                // Anti-enumeration: report success without sending for unknown phones.
                if (user is null)
                    return _otp.EstimateDispatch();

                return await _otp.SendAsync(
                    OtpPurposes.LoginVerification,
                    normalized,
                    user.Id,
                    cancellationToken);
            }

            default:
                throw new InvalidAuthRequestException("Invalid OTP purpose.");
        }
    }

    public async Task<OtpDispatch> SendPhoneVerificationOtpAsync(
        Guid userId,
        string phone,
        string purpose = OtpPurposes.PhoneVerification,
        CancellationToken cancellationToken = default)
    {
        var otpPurpose = OtpPurposes.Normalize(purpose) is OtpPurposes.LinkPhone
            ? OtpPurposes.LinkPhone
            : OtpPurposes.PhoneVerification;

        if (!SmsIrMobileNormalizer.TryNormalize(phone, out var normalized))
            throw new InvalidAuthRequestException("Invalid mobile number format.");

        var user = await _context.Users
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
            throw new AuthenticationFailedException();

        var phoneOwner = await _context.Users.FirstOrDefaultAsync(
            x => x.NormalizedPhone == normalized && x.Id != userId,
            cancellationToken);

        if (phoneOwner is not null)
        {
            // Google link may merge into an existing password account after OTP.
            // Do not claim the unique NormalizedPhone on the Google stub yet.
            if (otpPurpose == OtpPurposes.LinkPhone &&
                string.IsNullOrWhiteSpace(phoneOwner.GoogleSubjectId) &&
                !string.IsNullOrWhiteSpace(user.GoogleSubjectId))
            {
                return await _otp.SendAsync(otpPurpose, normalized, userId, cancellationToken);
            }

            throw new PhoneInUseException();
        }

        user.Phone = normalized;
        user.NormalizedPhone = normalized;
        user.PhoneVerified = false;
        user.PhoneVerifiedAt = null;
        await _context.SaveChangesAsync(cancellationToken);

        return await _otp.SendAsync(otpPurpose, normalized, userId, cancellationToken);
    }

    // ==================================================
    // Phone verification
    // ==================================================

    /// <summary>
    /// Authenticated settings flow: verifies the phone already staged on the account.
    /// </summary>
    public async Task VerifyPhoneAsync(
        Guid userId,
        string code,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null || !user.IsActive || string.IsNullOrWhiteSpace(user.NormalizedPhone))
            throw new InvalidAuthRequestException("Phone number is not set.");

        await MarkPhoneVerifiedAsync(user, code, cancellationToken);
    }

    /// <summary>
    /// Google link flow: consumes the persisted ticket and only then issues the access token.
    /// When the phone already belongs to a password account without Google, merges GoogleSubjectId
    /// onto that account after OTP (password and prior profile are preserved).
    /// </summary>
    public async Task<string> CompletePhoneLinkAsync(
        string linkToken,
        string code,
        string? phone,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _linkTickets.ResolveAsync(linkToken, cancellationToken)
            ?? throw new AuthenticationFailedException(AuthErrorCodes.LinkTokenInvalid);

        var googleUser = await _context.Users
            .FirstOrDefaultAsync(x => x.Id == ticket.UserId, cancellationToken);

        if (googleUser is null || !googleUser.IsActive)
            throw new AuthenticationFailedException();

        string normalizedPhone;
        if (!string.IsNullOrWhiteSpace(phone))
        {
            if (!SmsIrMobileNormalizer.TryNormalize(phone, out var fromRequest))
                throw new InvalidAuthRequestException("Invalid mobile number format.");

            if (!string.IsNullOrWhiteSpace(googleUser.NormalizedPhone) &&
                !string.Equals(googleUser.NormalizedPhone, fromRequest, StringComparison.Ordinal))
            {
                throw new AuthenticationFailedException();
            }

            normalizedPhone = fromRequest;
        }
        else if (!string.IsNullOrWhiteSpace(googleUser.NormalizedPhone))
        {
            normalizedPhone = googleUser.NormalizedPhone!;
        }
        else
        {
            throw new InvalidAuthRequestException("Phone number is not set.");
        }

        await VerifyPhoneOtpAsync(normalizedPhone, code, cancellationToken);

        var phoneOwner = await _context.Users.FirstOrDefaultAsync(
            x => x.NormalizedPhone == normalizedPhone &&
                 x.Id != googleUser.Id,
            cancellationToken);

        // Consume while the Google stub still exists (ticket FK → Users).
        await _linkTickets.ConsumeAsync(ticket, cancellationToken);

        UserEntity sessionUser;

        if (phoneOwner is not null)
        {
            sessionUser = await MergeGoogleIntoPhoneOwnerAsync(
                googleUser,
                phoneOwner,
                cancellationToken);
        }
        else
        {
            googleUser.Phone = normalizedPhone;
            googleUser.NormalizedPhone = normalizedPhone;
            googleUser.PhoneVerified = true;
            googleUser.PhoneVerifiedAt = DateTime.UtcNow;
            googleUser.LastLogin = DateTime.UtcNow;
            sessionUser = googleUser;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return _jwt.GenerateToken(sessionUser);
    }

    /// <summary>
    /// Attach Google identity to the existing verified phone account; drop the Google stub.
    /// </summary>
    private async Task<UserEntity> MergeGoogleIntoPhoneOwnerAsync(
        UserEntity googleUser,
        UserEntity phoneOwner,
        CancellationToken cancellationToken)
    {
        if (!phoneOwner.IsActive)
            throw new AuthenticationFailedException();

        if (!string.IsNullOrWhiteSpace(phoneOwner.GoogleSubjectId) &&
            !string.Equals(
                phoneOwner.GoogleSubjectId,
                googleUser.GoogleSubjectId,
                StringComparison.Ordinal))
        {
            throw new PhoneInUseException();
        }

        if (string.IsNullOrWhiteSpace(googleUser.GoogleSubjectId))
            throw new AuthenticationFailedException();

        phoneOwner.GoogleSubjectId = googleUser.GoogleSubjectId;

        // Fill missing profile fields from Google without overwriting a real password account.
        if (string.IsNullOrWhiteSpace(phoneOwner.Email) &&
            !string.IsNullOrWhiteSpace(googleUser.Email))
        {
            phoneOwner.Email = googleUser.Email;
        }

        if (string.IsNullOrWhiteSpace(phoneOwner.Name) &&
            !string.IsNullOrWhiteSpace(googleUser.Name))
        {
            phoneOwner.Name = googleUser.Name;
        }

        phoneOwner.PhoneVerified = true;
        phoneOwner.PhoneVerifiedAt ??= DateTime.UtcNow;
        phoneOwner.LastLogin = DateTime.UtcNow;

        // Release unique GoogleSubjectId / Email before removing the stub.
        googleUser.GoogleSubjectId = null;
        googleUser.Email = null;
        googleUser.Phone = null;
        googleUser.NormalizedPhone = null;
        googleUser.IsActive = false;

        await _context.SaveChangesAsync(cancellationToken);
        _context.Users.Remove(googleUser);
        await _context.SaveChangesAsync(cancellationToken);

        return phoneOwner;
    }

    private async Task MarkPhoneVerifiedAsync(
        UserEntity user,
        string code,
        CancellationToken cancellationToken)
    {
        await VerifyPhoneOtpAsync(user.NormalizedPhone!, code, cancellationToken);

        var conflict = await _context.Users.AnyAsync(
            x => x.NormalizedPhone == user.NormalizedPhone &&
                 x.Id != user.Id &&
                 x.PhoneVerified,
            cancellationToken);

        if (conflict)
            throw new PhoneInUseException();

        user.PhoneVerified = true;
        user.PhoneVerifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task VerifyPhoneOtpAsync(
        string normalizedPhone,
        string code,
        CancellationToken cancellationToken)
    {
        // Prefer an open LinkPhone challenge (Google), else PhoneVerification (settings).
        try
        {
            await _otp.VerifyAsync(
                OtpPurposes.LinkPhone,
                normalizedPhone,
                code,
                cancellationToken);
        }
        catch (OtpInvalidException)
        {
            await _otp.VerifyAsync(
                OtpPurposes.PhoneVerification,
                normalizedPhone,
                code,
                cancellationToken);
        }
    }

    // ==================================================
    // Password reset
    // ==================================================

    public async Task<OtpDispatch> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        // The controller always answers { sent: true } — this method must not leak existence.
        string? phoneToSend = null;
        Guid? userId = null;

        if (SmsIrMobileNormalizer.TryNormalize(request.Phone, out var fromPhone))
        {
            var user = await _context.Users.FirstOrDefaultAsync(
                x => x.NormalizedPhone == fromPhone && x.PhoneVerified && x.IsActive,
                cancellationToken);

            if (user is not null)
            {
                phoneToSend = fromPhone;
                userId = user.Id;
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = NormalizeEmail(request.Email);
            if (email is not null)
            {
                var user = await _context.Users.FirstOrDefaultAsync(
                    x => x.Email == email &&
                         x.IsActive &&
                         x.PhoneVerified &&
                         x.NormalizedPhone != null,
                    cancellationToken);

                if (user?.NormalizedPhone is not null)
                {
                    phoneToSend = user.NormalizedPhone;
                    userId = user.Id;
                }
            }
        }

        if (phoneToSend is null)
            return _otp.EstimateDispatch();

        // Unknown numbers already returned above. Provider/rate failures must reach the
        // controller so the UI can show a real SMS error instead of a fake "sent" toast.
        return await _otp.SendAsync(
            OtpPurposes.PasswordReset,
            phoneToSend,
            userId,
            cancellationToken);
    }

    /// <summary>
    /// Verifies the reset OTP and rotates the password. Deliberately issues no token —
    /// the client must log in again with the new credentials.
    /// </summary>
    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        PasswordPolicy.ValidateConfirmation(request.NewPassword, request.ConfirmPassword);
        PasswordPolicy.ValidatePassword(request.NewPassword);

        if (string.IsNullOrWhiteSpace(request.Otp))
            throw new OtpInvalidException();

        string? destination = null;
        UserEntity? user = null;

        if (SmsIrMobileNormalizer.TryNormalize(request.Phone, out var phone))
        {
            destination = phone;
            user = await _context.Users.FirstOrDefaultAsync(
                x => x.NormalizedPhone == phone && x.IsActive,
                cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = NormalizeEmail(request.Email);
            if (email is not null)
            {
                user = await _context.Users.FirstOrDefaultAsync(
                    x => x.Email == email && x.IsActive && x.NormalizedPhone != null,
                    cancellationToken);
                destination = user?.NormalizedPhone;
            }
        }

        // Same response as a wrong code so the reset form cannot enumerate accounts.
        if (user is null || destination is null)
            throw new OtpInvalidException();

        await _otp.VerifyAsync(
            OtpPurposes.PasswordReset,
            destination,
            request.Otp,
            cancellationToken);

        user.PasswordHash = BCryptLib.HashPassword(request.NewPassword);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // ==================================================
    // Account profile
    // ==================================================

    private const int MaxProfileEmailLength = 200;

    public async Task<AccountProfile> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        ToProfile(await ActiveUserAsync(userId, cancellationToken));

    /// <param name="tokenIdentifier">
    /// Name claim of the caller's token; still accepted as the unchanged username after an email
    /// change, until the next sign-in issues a token with the new identifier.
    /// </param>
    public async Task<AccountProfile> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        string? tokenIdentifier,
        CancellationToken cancellationToken = default)
    {
        if (request.Username is null && request.DisplayName is null && request.Email is null)
            throw new InvalidAuthRequestException("No profile fields to update.");

        var displayName = request.DisplayName is null ? null : ValidateDisplayName(request.DisplayName);
        var email = request.Email is null ? null : ValidateProfileEmail(request.Email);

        var user = await ActiveUserAsync(userId, cancellationToken);

        if (request.Username is not null && !IsSignInIdentifier(user, request.Username, tokenIdentifier))
            throw new InvalidAuthRequestException(
                "Username is your sign-in email or mobile number and cannot be changed.");

        if (email is not null && !string.Equals(email, user.Email, StringComparison.Ordinal))
        {
            // Admin rights are granted by email when a token is issued, so an unverified
            // self-service email must never be one of them. Same response as a taken email.
            var taken = _jwt.IsAdminEmail(email) || await _context.Users.AnyAsync(
                x => x.Id != user.Id && x.Email != null && x.Email.ToLower() == email,
                cancellationToken);

            if (taken)
                throw EmailInUse();

            user.Email = email;
        }

        if (displayName is not null)
            user.Name = displayName;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Profile update unique constraint conflict userId={UserId}", user.Id);
            throw EmailInUse();
        }

        return ToProfile(user);
    }

    private async Task<UserEntity> ActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

        return user is { IsActive: true } ? user : throw new AuthenticationFailedException();
    }

    private static AccountProfile ToProfile(UserEntity user) => new(
        user.Id,
        JwtService.SignInIdentifier(user),
        string.IsNullOrWhiteSpace(user.Name) ? null : user.Name,
        user.Email,
        user.Phone ?? user.NormalizedPhone,
        user.PhoneVerified);

    private static bool IsSignInIdentifier(UserEntity user, string username, string? tokenIdentifier)
    {
        var candidate = username.Trim();
        if (candidate.Length == 0)
            return false;

        if (string.Equals(candidate, JwtService.SignInIdentifier(user), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(candidate, user.Email, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(candidate, tokenIdentifier?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return user.NormalizedPhone is not null &&
               SmsIrMobileNormalizer.TryNormalize(candidate, out var phone) &&
               phone == user.NormalizedPhone;
    }

    private static string ValidateDisplayName(string displayName)
    {
        var trimmed = displayName.Trim();

        if (trimmed.Length is < 2 or > 64)
            throw new InvalidAuthRequestException("Display name must be 2 to 64 characters.");

        if (trimmed.Any(char.IsControl))
            throw new InvalidAuthRequestException("Display name contains invalid characters.");

        return trimmed;
    }

    private static string ValidateProfileEmail(string email)
    {
        var trimmed = email.Trim().ToLowerInvariant();

        if (trimmed.Length == 0)
            throw new InvalidAuthRequestException("Email is required.");

        if (trimmed.Length > MaxProfileEmailLength)
            throw new InvalidAuthRequestException($"Email must be at most {MaxProfileEmailLength} characters.");

        var at = trimmed.IndexOf('@');
        var valid =
            at > 0 &&
            at == trimmed.LastIndexOf('@') &&
            trimmed.IndexOf('.', at) > at + 1 &&
            !trimmed.EndsWith('.') &&
            !trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) &&
            System.Net.Mail.MailAddress.TryCreate(trimmed, out var parsed) &&
            parsed.Address == trimmed;

        return valid ? trimmed : throw new InvalidAuthRequestException("Invalid email address.");
    }

    private static AuthException EmailInUse() =>
        new(StatusCodes.Status409Conflict, "Email is already in use.", AuthErrorCodes.EmailInUse);

    private static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var trimmed = email.Trim().ToLowerInvariant();
        return trimmed.Contains('@', StringComparison.Ordinal) ? trimmed : null;
    }
}
