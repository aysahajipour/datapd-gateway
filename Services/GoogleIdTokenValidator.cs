using System.Globalization;
using System.Net;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Validates Google Identity Services / OIDC ID tokens via Google's tokeninfo endpoint.
/// Used instead of JWKS because some production hosts cannot reach
/// https://www.googleapis.com/oauth2/v3/certs (HTTP 403).
/// </summary>
public sealed class GoogleIdTokenValidator : IGoogleIdTokenValidator
{
    public const string HttpClientName = "GoogleTokenInfo";

    private const string TokenInfoUrl = "https://oauth2.googleapis.com/tokeninfo?id_token=";

    private readonly GoogleAuthenticationOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GoogleIdTokenValidator> _logger;
    private readonly TimeProvider _timeProvider;

    public GoogleIdTokenValidator(
        IOptions<GoogleAuthenticationOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<GoogleIdTokenValidator> logger,
        TimeProvider? timeProvider = null)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<GoogleIdentity> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default)
    {
        if (!_options.IsIdTokenAvailable)
            throw new GoogleAuthUnavailableException();

        if (string.IsNullOrWhiteSpace(idToken))
            throw new InvalidAuthRequestException("idToken is required.");

        var trimmed = idToken.Trim();
        var requestUri = TokenInfoUrl + Uri.EscapeDataString(trimmed);

        HttpResponseMessage response;
        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            response = await client.GetAsync(requestUri, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Google tokeninfo request failed");
            throw new AuthenticationFailedException();
        }

        using (response)
        {
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning(
                    "Google tokeninfo returned non-success status {StatusCode}",
                    (int)response.StatusCode);
                throw new AuthenticationFailedException();
            }

            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Google tokeninfo body read failed");
                throw new AuthenticationFailedException();
            }

            return ParseAndValidateTokenInfo(body);
        }
    }

    private GoogleIdentity ParseAndValidateTokenInfo(string body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Google tokeninfo returned invalid JSON");
            throw new AuthenticationFailedException();
        }

        using (document)
        {
            var root = document.RootElement;

            var subject = ReadString(root, "sub")?.Trim();
            var email = ReadString(root, "email")?.Trim().ToLowerInvariant();
            var audience = ReadString(root, "aud")?.Trim();
            var name = ReadString(root, "name");
            var hostedDomain = ReadString(root, "hd");
            var emailVerified = ReadEmailVerified(root);
            var exp = ReadExpUnixSeconds(root);

            var expectedAudience = _options.ClientId.Trim();
            if (string.IsNullOrEmpty(audience) ||
                !string.Equals(audience, expectedAudience, StringComparison.Ordinal))
            {
                _logger.LogWarning("Google ID token audience mismatch");
                throw new AuthenticationFailedException();
            }

            var now = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
            if (exp is null || exp.Value <= now)
            {
                _logger.LogWarning("Google ID token is expired or missing exp");
                throw new AuthenticationFailedException();
            }

            if (string.IsNullOrWhiteSpace(subject) || subject.Length > 255)
            {
                _logger.LogWarning("Google ID token missing or invalid subject");
                throw new AuthenticationFailedException();
            }

            if (string.IsNullOrWhiteSpace(email) ||
                email.Length > 200 ||
                !email.Contains('@', StringComparison.Ordinal))
            {
                _logger.LogWarning("Google ID token missing or invalid email");
                throw new AuthenticationFailedException();
            }

            if (!emailVerified)
            {
                _logger.LogWarning("Google ID token email is not verified");
                throw new AuthenticationFailedException();
            }

            var identity = new GoogleIdentity
            {
                Subject = subject,
                Email = email,
                EmailVerified = true,
                Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
                HostedDomain = string.IsNullOrWhiteSpace(hostedDomain)
                    ? null
                    : hostedDomain.Trim().ToLowerInvariant()
            };

            if (!GoogleHostedDomainPolicy.IsAllowed(
                    identity.Email,
                    identity.HostedDomain,
                    _options.AllowedHostedDomains))
            {
                _logger.LogWarning("Google sign-in rejected by hosted-domain policy");
                throw new GoogleDomainForbiddenException();
            }

            return identity;
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var property))
            return null;

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static bool ReadEmailVerified(JsonElement root)
    {
        if (!root.TryGetProperty("email_verified", out var property))
            return false;

        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => bool.TryParse(property.GetString(), out var parsed) && parsed,
            _ => false
        };
    }

    private static long? ReadExpUnixSeconds(JsonElement root)
    {
        if (!root.TryGetProperty("exp", out var property))
            return null;

        if (property.ValueKind == JsonValueKind.Number && property.TryGetInt64(out var number))
            return number;

        if (property.ValueKind == JsonValueKind.String &&
            long.TryParse(
                property.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            return parsed;
        }

        return null;
    }
}
