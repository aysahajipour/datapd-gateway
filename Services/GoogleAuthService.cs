using System.Security.Cryptography;
using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class GoogleAuthService : IGoogleAuthService
{
    public const string GenericFailure = GoogleAuthMessages.GenericFailure;
    public const string LinkingRequired = GoogleAuthMessages.LinkingRequired;

    private readonly GatewayDbContext _db;
    private readonly JwtService _jwt;
    private readonly IGoogleIdTokenValidator _idTokens;
    private readonly IPhoneLinkTicketService _linkTickets;
    private readonly OtpOptions _otpOptions;
    private readonly ILogger<GoogleAuthService> _logger;

    public GoogleAuthService(
        GatewayDbContext db,
        JwtService jwt,
        IGoogleIdTokenValidator idTokens,
        IPhoneLinkTicketService linkTickets,
        IOptions<OtpOptions> otpOptions,
        ILogger<GoogleAuthService> logger)
    {
        _db = db;
        _jwt = jwt;
        _idTokens = idTokens;
        _linkTickets = linkTickets;
        _otpOptions = otpOptions.Value;
        _logger = logger;
    }

    public async Task<GoogleSignInResult> SignInWithIdTokenAsync(
        string idToken,
        CancellationToken cancellationToken = default)
    {
        var identity = await _idTokens.ValidateAsync(idToken, cancellationToken);
        return await SignInAsync(identity, cancellationToken);
    }

    public async Task<GoogleSignInResult> SignInAsync(
        GoogleIdentity identity,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identity.Subject) ||
            string.IsNullOrWhiteSpace(identity.Email))
        {
            return GoogleSignInResult.Fail(GenericFailure, StatusCodes.Status401Unauthorized);
        }

        if (!identity.EmailVerified)
        {
            _logger.LogWarning("Google sign-in rejected because the email is not verified");
            return GoogleSignInResult.Fail(GenericFailure, StatusCodes.Status401Unauthorized);
        }

        var subject = identity.Subject.Trim();
        var email = identity.Email.Trim().ToLowerInvariant();

        var bySubject = await _db.Users
            .FirstOrDefaultAsync(x => x.GoogleSubjectId == subject, cancellationToken);

        if (bySubject is not null)
        {
            if (!bySubject.IsActive)
            {
                _logger.LogWarning(
                    "Google sign-in rejected for inactive user userId={UserId}",
                    bySubject.Id);
                return GoogleSignInResult.Fail(GenericFailure, StatusCodes.Status401Unauthorized);
            }

            bySubject.LastLogin = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Google sign-in succeeded userId={UserId}",
                bySubject.Id);

            return await IssueAsync(bySubject, cancellationToken);
        }

        var byEmail = await _db.Users
            .FirstOrDefaultAsync(x => x.Email == email, cancellationToken);

        if (byEmail is not null)
        {
            _logger.LogWarning(
                "Google sign-in rejected because account linking is required userId={UserId}",
                byEmail.Id);
            return GoogleSignInResult.Fail(LinkingRequired, StatusCodes.Status409Conflict);
        }

        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = GoogleIdentityParser.ResolveDisplayName(identity.Name, email),
            PasswordHash = HashUnusablePassword(),
            GoogleSubjectId = subject,
            IsActive = true,
            PhoneVerified = false,
            PhoneVerifiedAt = null,
            CreatedAt = DateTime.UtcNow,
            LastLogin = DateTime.UtcNow
        };

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Google sign-in create conflict");
            return GoogleSignInResult.Fail(GenericFailure, StatusCodes.Status401Unauthorized);
        }

        _logger.LogInformation(
            "Google sign-in created user userId={UserId}",
            user.Id);

        return await IssueAsync(user, cancellationToken);
    }

    /// <summary>
    /// Gates the access token behind phone verification. While OTP is disabled there is no way to
    /// verify a phone, so the gate stays off and Google sign-in keeps working as before.
    /// </summary>
    private async Task<GoogleSignInResult> IssueAsync(
        UserEntity user,
        CancellationToken cancellationToken)
    {
        if (!_otpOptions.Enabled || user.PhoneVerified)
            return GoogleSignInResult.Ok(_jwt.GenerateToken(user));

        var linkToken = await _linkTickets.IssueAsync(user.Id, cancellationToken);

        _logger.LogInformation(
            "Google sign-in requires phone link userId={UserId}",
            user.Id);

        return GoogleSignInResult.PhoneLinkRequired(linkToken);
    }

    private static string HashUnusablePassword()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return BCryptLib.HashPassword(Convert.ToBase64String(bytes));
    }
}
