using System.Security.Cryptography;
using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Services;

public sealed class GoogleAuthService : IGoogleAuthService
{
    public const string GenericFailure = "Google authentication failed.";
    public const string LinkingRequired = "Google sign-in is not linked to this account.";

    private readonly GatewayDbContext _db;
    private readonly JwtService _jwt;
    private readonly ILogger<GoogleAuthService> _logger;

    public GoogleAuthService(
        GatewayDbContext db,
        JwtService jwt,
        ILogger<GoogleAuthService> logger)
    {
        _db = db;
        _jwt = jwt;
        _logger = logger;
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
            return GoogleSignInResult.Ok(_jwt.GenerateToken(bySubject));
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
            PhoneVerified = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastLogin = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Google sign-in created user userId={UserId}",
            user.Id);

        return GoogleSignInResult.Ok(_jwt.GenerateToken(user));
    }

    private static string HashUnusablePassword()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return BCryptLib.HashPassword(Convert.ToBase64String(bytes));
    }
}
