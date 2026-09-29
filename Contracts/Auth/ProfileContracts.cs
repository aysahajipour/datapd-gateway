namespace DataPdAI.Gateway.Contracts.Auth;

/// <summary>
/// PATCH /api/auth/me. Every field is optional; omitted fields are left unchanged.
/// <see cref="Username"/> is the sign-in identifier (email or mobile) and is accepted only unchanged.
/// </summary>
public sealed class UpdateProfileRequest
{
    public string? Username { get; set; }

    public string? DisplayName { get; set; }

    public string? Email { get; set; }
}

/// <summary>Account profile of the authenticated caller, read from the Gateway user store.</summary>
public sealed record AccountProfile(
    Guid UserId,
    string Username,
    string? DisplayName,
    string? Email,
    string? Phone,
    bool PhoneVerified);
