namespace DataPdAI.Gateway.Contracts.Auth;

public sealed class SendOtpRequest
{
    /// <summary>Registration | PhoneVerification | LinkPhone | PasswordReset (aliases: register, link-phone, reset).</summary>
    public string Purpose { get; set; } = string.Empty;

    public string Destination { get; set; } = string.Empty;

    public string? Channel { get; set; } = "sms";

    /// <summary>Google phone-link ticket, used instead of a Bearer token for purpose=link-phone.</summary>
    public string? LinkToken { get; set; }
}

public sealed class VerifyOtpRequest
{
    public string Purpose { get; set; } = string.Empty;

    public string Destination { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;
}

public sealed class VerifyPhoneRequest
{
    public string Code { get; set; } = string.Empty;

    /// <summary>Google link flow: no Bearer token required when this is supplied.</summary>
    public string? LinkToken { get; set; }

    /// <summary>Optional phone for the Google link flow when the ticket has no phone yet.</summary>
    public string? Phone { get; set; }
}

public sealed class ForgotPasswordRequest
{
    public string? Phone { get; set; }

    /// <summary>Frontend contract; when phone is omitted the account's verified phone is used.</summary>
    public string? Email { get; set; }
}

public sealed class ResetPasswordRequest
{
    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string Otp { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;

    public string? ConfirmPassword { get; set; }
}

public sealed class GoogleSignInRequest
{
    public string IdToken { get; set; } = string.Empty;
}
