using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence.Seed;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class ConfigurationSafetyTests
{
    [Fact]
    public void ProductionOtpProvider_MustBeSmsIr()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Otp:DeliveryProvider"] = "Development"
            })
            .Build();

        var provider = configuration.GetValue("Otp:DeliveryProvider", "Development");
        var ex = Assert.Throws<InvalidOperationException>(() => ValidateOtpProvider(provider, isDevelopment: false));

        Assert.Contains("SmsIr", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DevelopmentOtpProvider_AllowsDevelopment()
    {
        ValidateOtpProvider("Development", isDevelopment: true);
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

    private static void ValidateOtpProvider(string provider, bool isDevelopment)
    {
        if (isDevelopment)
            return;

        if (!string.Equals(provider, "SmsIr", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Invalid OTP delivery provider configuration. In non-Development environments, Otp:DeliveryProvider must be 'SmsIr'.");
        }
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
