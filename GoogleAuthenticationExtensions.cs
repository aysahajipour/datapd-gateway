using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.Extensions.Options;
using Serilog;

namespace DataPdAI.Gateway.Services;

public static class GoogleAuthenticationExtensions
{
    public static AuthenticationBuilder AddConfiguredGoogleAuthentication(
        this AuthenticationBuilder authentication,
        IConfiguration configuration)
    {
        var google = configuration
            .GetSection(GoogleAuthenticationOptions.SectionName)
            .Get<GoogleAuthenticationOptions>()
            ?? new GoogleAuthenticationOptions();

        if (google.Enabled && !google.IsAvailable)
        {
            Log.Warning(
                "Google authentication is enabled but ClientId or ClientSecret is not configured. Google login remains unavailable.");
        }

        if (!google.IsAvailable)
            return authentication;

        var callbackPath = google.ResolvedCallbackPath;

        if (!callbackPath.StartsWith('/') ||
            callbackPath.StartsWith("//", StringComparison.Ordinal))
        {
            Log.Warning(
                "Google authentication CallbackPath is invalid. Google login remains unavailable.");
            return authentication;
        }

        authentication
            .AddCookie(GoogleAuthenticationOptions.ExternalScheme, options =>
            {
                options.Cookie.Name = ".DataPdAI.Google";
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                options.SlidingExpiration = false;
            })
            .AddGoogle(GoogleAuthenticationOptions.AuthenticationScheme, options =>
            {
                options.ClientId = google.ClientId;
                options.ClientSecret = google.ClientSecret;
                options.CallbackPath = callbackPath;
                options.SignInScheme = GoogleAuthenticationOptions.ExternalScheme;

                options.SaveTokens = false;
                options.UsePkce = true;
                options.AccessType = "online";

                // Explicitly fetch Google's userinfo endpoint.
                options.UserInformationEndpoint =
                    "https://www.googleapis.com/oauth2/v2/userinfo";

                options.CorrelationCookie.HttpOnly = true;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy =
                    CookieSecurePolicy.SameAsRequest;

                // Explicitly map the Google userinfo fields.
                options.ClaimActions.MapJsonKey("sub", "id");
                options.ClaimActions.MapJsonKey("email", "email");
                options.ClaimActions.MapJsonKey("name", "name");
                options.ClaimActions.MapJsonKey("given_name", "given_name");
                options.ClaimActions.MapJsonKey("family_name", "family_name");
                options.ClaimActions.MapJsonKey(
                    "email_verified",
                    "verified_email");

                options.Events.OnTicketReceived = OnTicketReceived;
                options.Events.OnRemoteFailure = OnRemoteFailure;
            });

        return authentication;
    }

    private static async Task OnTicketReceived(TicketReceivedContext context)
    {
        var http = context.HttpContext;

        var googleAuth =
            http.RequestServices.GetRequiredService<IGoogleAuthService>();

        var googleOptions =
            http.RequestServices
                .GetRequiredService<IOptions<GoogleAuthenticationOptions>>()
                .Value;

        context.HandleResponse();

        if (!GoogleIdentityParser.TryCreate(
                context.Principal,
                out var identity) ||
            identity is null)
        {
            http.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            await http.Response.WriteAsJsonAsync(
                new { error = GoogleAuthService.GenericFailure });

            return;
        }

        var result = await googleAuth.SignInAsync(
            identity,
            http.RequestAborted);

        await GoogleAuthHttpResponse.WriteAsync(
            http,
            result,
            googleOptions);
    }

    private static async Task OnRemoteFailure(
        RemoteFailureContext context)
    {
        Log.Warning(
            "Google OAuth remote authentication failure: {Message}",
            context.Failure?.Message ?? "unknown");

        context.HandleResponse();

        context.Response.StatusCode =
            StatusCodes.Status401Unauthorized;

        await context.Response.WriteAsJsonAsync(
            new { error = GoogleAuthService.GenericFailure });
    }
}
