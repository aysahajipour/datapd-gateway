namespace DataPdAI.Gateway.Interfaces;

public interface IGoogleIdTokenValidator
{
    /// <summary>
    /// Validates a Google Identity Services / OIDC ID token (signature, issuer, audience,
    /// expiry, email_verified, hosted-domain policy) and projects it onto a GoogleIdentity.
    /// </summary>
    Task<GoogleIdentity> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default);
}
