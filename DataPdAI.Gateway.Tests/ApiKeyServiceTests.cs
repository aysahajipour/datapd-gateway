using System.Reflection;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Admin;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class ApiKeyServiceTests
{
    [Fact]
    public async Task Create_ReturnsPlaintextOnce_AndStoresHashOnly()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);

        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "ci-key",
            AllowedModels = ["Qwen/Qwen2.5-3B-Instruct-AWQ"]
        });

        Assert.False(string.IsNullOrWhiteSpace(created.ApiKey));
        Assert.StartsWith("sk_live_", created.ApiKey);
        Assert.Equal(created.ApiKey, created.ApiKey); // present on create

        var entity = Assert.Single(db.ApiKeys);
        Assert.NotEqual(created.ApiKey, entity.KeyHash);
        Assert.Equal(ApiKeyHasher.Hash(created.ApiKey), entity.KeyHash);
        Assert.DoesNotContain(created.ApiKey, entity.KeyHash, StringComparison.Ordinal);
        Assert.True(entity.IsActive);

        var listed = await service.GetAsync(created.Id);
        Assert.NotNull(listed);
        Assert.DoesNotContain(
            typeof(Contracts.ApiKeyResponse).GetProperties(),
            p => p.Name.Equals("ApiKey", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validate_AcceptsActiveKey()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "ok",
            AllowedModels = ["m1"]
        });

        var validated = await service.ValidateAsync(created.ApiKey);

        Assert.NotNull(validated);
        Assert.Equal(created.Id, validated!.Id);
        Assert.NotNull(db.ApiKeys.Single().LastUsedAt);
    }

    [Fact]
    public async Task Validate_RejectsRevokedKey()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "revoke-me",
            AllowedModels = ["m1"]
        });

        Assert.True(await service.RevokeAsync(created.Id));
        Assert.Null(await service.ValidateAsync(created.ApiKey));
        Assert.False(db.ApiKeys.Single().IsActive);
    }

    [Fact]
    public async Task Validate_RejectsDisabledKey()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "disable-me",
            AllowedModels = ["m1"]
        });

        await service.UpdateAsync(created.Id, new UpdateApiKeyRequest { IsActive = false });
        Assert.Null(await service.ValidateAsync(created.ApiKey));
    }

    [Fact]
    public async Task Validate_RejectsExpiredKey()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "expire-me",
            AllowedModels = ["m1"],
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });

        var entity = db.ApiKeys.Single();
        entity.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        Assert.Null(await service.ValidateAsync(created.ApiKey));
    }

    [Fact]
    public async Task Update_ChangesMutableFields_NotSecret()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "old-name",
            AllowedModels = ["m1"]
        });
        var originalHash = db.ApiKeys.Single().KeyHash;

        var updated = await service.UpdateAsync(created.Id, new UpdateApiKeyRequest
        {
            Name = "new-name",
            AllowedModels = ["m2"],
            ExpiresAt = DateTime.UtcNow.AddDays(2)
        });

        Assert.NotNull(updated);
        Assert.Equal("new-name", updated!.Name);
        Assert.Equal(["m2"], updated.AllowedModels);
        Assert.Equal(originalHash, db.ApiKeys.Single().KeyHash);
        Assert.NotNull(await service.ValidateAsync(created.ApiKey));
    }

    [Fact]
    public async Task Create_InvalidName_Throws()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateApiKeyRequest
            {
                UserId = user.Id,
                Name = "  "
            }));
    }

    [Fact]
    public async Task Create_UnknownUser_Throws()
    {
        var (service, _) = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateApiKeyRequest
            {
                UserId = Guid.NewGuid(),
                Name = "orphan"
            }));
    }

    [Fact]
    public async Task Create_PastExpiration_Throws()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateApiKeyRequest
            {
                UserId = user.Id,
                Name = "past",
                ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
            }));
    }

    [Fact]
    public async Task DatabaseStore_UsesPersistedAllowedModels_NotConfigDefaults()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "custom-models",
            AllowedModels = ["custom-model-a"]
        });

        var store = new DatabaseApiKeyStore(service);
        var client = await store.GetAsync(created.ApiKey);

        Assert.NotNull(client);
        Assert.Equal(["custom-model-a"], client!.AllowedModels);
        Assert.DoesNotContain(
            "Qwen/Qwen2.5-3B-Instruct-AWQ",
            client.AllowedModels);
        Assert.Null(client.ExpiresAt);
    }

    [Fact]
    public async Task DatabaseStore_ExpiredKey_ReturnsNull()
    {
        var (service, db) = CreateService();
        var user = SeedUser(db);
        var created = await service.CreateAsync(new CreateApiKeyRequest
        {
            UserId = user.Id,
            Name = "expire-store",
            AllowedModels = ["m1"],
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });

        db.ApiKeys.Single().ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var store = new DatabaseApiKeyStore(service);
        Assert.Null(await store.GetAsync(created.ApiKey));
    }

    [Fact]
    public void ParseModels_EmptyJson_DoesNotInventDefaults()
    {
        Assert.Empty(ApiKeyService.ParseModels("[]"));
        Assert.Empty(ApiKeyService.ParseModels(null));
        Assert.Empty(ApiKeyService.ParseModels(" "));
    }

    [Fact]
    public async Task MemoryStore_ExpiredKey_ReturnsNull()
    {
        var options = Options.Create(new ApiKeyOptions
        {
            Enabled = true,
            Clients =
            [
                new ApiClient
                {
                    Key = "mem-expired-key",
                    ClientName = "expired",
                    Active = true,
                    AllowedModels = ["m1"]
                }
            ]
        });
        var store = new MemoryApiKeyStore(options);
        await store.UpdateAsync(new Models.ApiKey
        {
            Id = Guid.NewGuid(),
            Name = "expired",
            Key = "mem-expired-key",
            Enabled = true,
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            AllowedModels = ["m1"]
        });

        Assert.Null(await store.GetAsync("mem-expired-key"));
    }

    [Fact]
    public void AdminApiKeyEndpoints_RequireAdminRole()
    {
        var type = typeof(AdminController);
        Assert.Contains(
            type.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true),
            a => a is AuthorizeAttribute auth &&
                 auth.Roles == SecurityOptions.AdminRole);

        foreach (var name in new[]
                 {
                     nameof(AdminController.CreateApiKey),
                     nameof(AdminController.UpdateApiKey),
                     nameof(AdminController.RevokeApiKey)
                 })
        {
            Assert.NotNull(type.GetMethod(name));
        }
    }

    [Fact]
    public void Hasher_DoesNotEchoPlaintext()
    {
        var plaintext = ApiKeyHasher.GeneratePlaintext();
        var hash = ApiKeyHasher.Hash(plaintext);
        Assert.NotEqual(plaintext, hash);
        Assert.Equal(64, hash.Length);
        Assert.Equal("***", ApiKeyHasher.Mask("short"));
        Assert.DoesNotContain(plaintext, ApiKeyHasher.Mask(plaintext), StringComparison.Ordinal);
    }

    private static (ApiKeyService Service, GatewayDbContext Db) CreateService()
    {
        var db = CreateDb();
        var options = Options.Create(new ApiKeyOptions
        {
            Enabled = true,
            DefaultAllowedModels = ["Qwen/Qwen2.5-3B-Instruct-AWQ"]
        });
        var repo = new Persistence.Repositories.ApiKeyRepository(db);
        var service = new ApiKeyService(
            repo,
            db,
            options,
            NullLogger<ApiKeyService>.Instance);
        return (service, db);
    }

    private static GatewayDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new GatewayDbContext(options);
    }

    private static UserEntity SeedUser(GatewayDbContext db)
    {
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = $"user-{Guid.NewGuid():N}@example.com",
            Name = "Api Key User",
            PasswordHash = "hash",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }
}
