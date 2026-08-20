using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public static class GoogleAuthHttpResponse
{
    public static async Task WriteAsync(
        HttpContext http,
        GoogleSignInResult result,
        GoogleAuthenticationOptions options)
    {
        if (!result.Success || string.IsNullOrWhiteSpace(result.Token))
        {
            http.Response.StatusCode = result.StatusCode;
            await http.Response.WriteAsJsonAsync(new { error = result.Error ?? GoogleAuthService.GenericFailure });
            return;
        }

        if (TryCreateSafeFrontendRedirect(options.FrontendRedirectUrl, result.Token, out var location))
        {
            http.Response.Redirect(location);
            return;
        }

        http.Response.StatusCode = StatusCodes.Status200OK;
        await http.Response.WriteAsJsonAsync(new { token = result.Token });
    }

    public static bool TryCreateSafeFrontendRedirect(
        string? configured,
        string token,
        out string location)
    {
        location = string.Empty;
        if (string.IsNullOrWhiteSpace(configured) || string.IsNullOrWhiteSpace(token))
            return false;

        if (!Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (!string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
            return false;

        location = configured.Trim() + "#token=" + Uri.EscapeDataString(token);
        return true;
    }
}
