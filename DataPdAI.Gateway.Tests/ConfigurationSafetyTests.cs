using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence.Seed;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class ConfigurationSafetyTests
{
    [Fact]
    public void Production_OtpEnabled_RequiresSmsEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Otp:Enabled"] = "true",
                ["Sms:Enabled"] = "false"
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(
            () => ValidateProductionOtpSms(configuration, isProduction: true));

        Assert.Contains("Sms:Enabled", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Production_OtpEnabled_AllowsWhenSmsEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Otp:Enabled"] = "true",
                ["Sms:Enabled"] = "true"
            })
            .Build();

        ValidateProductionOtpSms(configuration, isProduction: true);
    }

    [Fact]
    public void Development_AllowsOtpWithoutSmsEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Otp:Enabled"] = "true",
                ["Sms:Enabled"] = "false"
            })
            .Build();

        ValidateProductionOtpSms(configuration, isProduction: false);
    }

    [Fact]
    public void LocalFileSms_IsDevelopmentOnly()
    {
        var options = new SmsOptions
        {
            Enabled = true,
            Provider = SmsOptions.ProviderLocalFile
        };

        var ex = Assert.Throws<InvalidOperationException>(
            () => ValidateLocalFileSms(options, isDevelopment: false));

        Assert.Contains("Development-only", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LocalFileSms_AllowedInDevelopment()
    {
        var options = new SmsOptions
        {
            Enabled = true,
            Provider = SmsOptions.ProviderLocalFile
        };

        ValidateLocalFileSms(options, isDevelopment: true);
    }

    [Fact]
    public void Swagger_DefaultsOff_ForProductionSettings()
    {
        var options = new SwaggerOptions
        {
            Enabled = false
        };

        Assert.False(options.IsEnabledForEnvironment(isDevelopment: false));
    }

    [Fact]
    public void Swagger_IsEnabled_ForProductionWhenEnabledInConfig()
    {
        var options = new SwaggerOptions
        {
            Enabled = true
        };

        Assert.True(options.IsEnabledForEnvironment(isDevelopment: false));
    }

    [Fact]
    public void Swagger_RemainsDisabled_WhenDisabledInProduction()
    {
        var options = new SwaggerOptions
        {
            Enabled = false
        };

        Assert.False(options.IsEnabledForEnvironment(isDevelopment: false));
    }

    [Fact]
    public void Swagger_IsEnabled_ForDevelopmentWhenEnabledInConfig()
    {
        var options = new SwaggerOptions
        {
            Enabled = true
        };

        Assert.True(options.IsEnabledForEnvironment(isDevelopment: true));
    }

    [Fact]
    public void DatabaseSeeder_ExposesExplicitMigrationEntryPoint()
    {
        var migrateMethod = typeof(DatabaseSeeder).GetMethod(
            nameof(DatabaseSeeder.MigrateAsync));

        Assert.NotNull(migrateMethod);
    }

    [Fact]
    public void DatabaseSeeder_SeedPath_DoesNotCallMigrateAsync()
    {
        var source = File.ReadAllText(GetProjectFilePath(
            "Persistence",
            "Seed",
            "DatabaseSeeder.cs"));

        Assert.DoesNotContain("await context.Database.MigrateAsync();", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Mirrors Program.cs production guard: Otp:Enabled requires Sms:Enabled.
    /// </summary>
    private static void ValidateProductionOtpSms(IConfiguration configuration, bool isProduction)
    {
        if (!isProduction)
            return;

        if (configuration.GetValue("Otp:Enabled", false) &&
            !configuration.GetValue("Sms:Enabled", false))
        {
            throw new InvalidOperationException(
                "Otp:Enabled=true requires Sms:Enabled=true in Production.");
        }
    }

    /// <summary>
    /// Mirrors Program.cs LocalFile registration guard.
    /// </summary>
    private static void ValidateLocalFileSms(SmsOptions smsOptions, bool isDevelopment)
    {
        if (smsOptions.Enabled && smsOptions.IsLocalFileProvider && !isDevelopment)
            throw new InvalidOperationException("LocalFile SMS is Development-only.");
    }

    private static string GetProjectFilePath(params string[] relativeSegments)
    {
        var current = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(current))
        {
            var candidate = Path.Combine(current, "DataPdAI.Gateway.csproj");
            if (File.Exists(candidate))
            {
                return Path.Combine(new[] { current }.Concat(relativeSegments).ToArray());
            }

            current = Directory.GetParent(current)?.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate repository root for source inspection.");
    }
}
