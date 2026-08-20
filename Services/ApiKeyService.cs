using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts;
using DataPdAI.Gateway.Contracts.Admin;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class ApiKeyService : IApiKeyService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IApiKeyRepository _repository;
    private readonly GatewayDbContext _db;
    private readonly ApiKeyOptions _options;
    private readonly ILogger<ApiKeyService> _logger;

    public ApiKeyService(
        IApiKeyRepository repository,
        GatewayDbContext db,
        IOptions<ApiKeyOptions> options,
        ILogger<ApiKeyService> logger)
    {
        _repository = repository;
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<CreateApiKeyResponse> CreateAsync(
        CreateApiKeyRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = ValidateName(request.Name);
        ValidateExpiration(request.ExpiresAt, requireFuture: true);

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.UserId, cancellationToken);

        if (user is null)
            throw new ArgumentException("User was not found.");

        if (!user.IsActive)
            throw new ArgumentException("User is inactive.");

        var allowedModels = NormalizeModels(
            request.AllowedModels,
            fallbackToDefaults: true);

        var plaintext = ApiKeyHasher.GeneratePlaintext();
        var hash = ApiKeyHasher.Hash(plaintext);

        var entity = new ApiKeyEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Name = name,
            KeyHash = hash,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            IsActive = true,
            AllowedModelsJson = SerializeModels(allowedModels)
        };

        await _repository.AddAsync(entity, cancellationToken);

        _logger.LogInformation(
            "API key created id={ApiKeyId} userId={UserId} name={Name}",
            entity.Id,
            entity.UserId,
            entity.Name);

        return new CreateApiKeyResponse
        {
            Id = entity.Id,
            Name = entity.Name,
            UserId = entity.UserId,
            Owner = user.Email,
            ApiKey = plaintext,
            Enabled = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ExpiresAt = entity.ExpiresAt,
            AllowedModels = allowedModels
        };
    }

    public async Task<ApiKeyResponse?> UpdateAsync(
        Guid apiKeyId,
        UpdateApiKeyRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await _repository.GetByIdAsync(apiKeyId, cancellationToken);
        if (entity is null)
            return null;

        if (request.Name is not null)
            entity.Name = ValidateName(request.Name);

        if (request.IsActive.HasValue)
            entity.IsActive = request.IsActive.Value;

        if (request.ClearExpiration)
        {
            entity.ExpiresAt = null;
        }
        else if (request.ExpiresAt.HasValue)
        {
            ValidateExpiration(request.ExpiresAt, requireFuture: true);
            entity.ExpiresAt = request.ExpiresAt;
        }

        if (request.AllowedModels is not null)
        {
            entity.AllowedModelsJson = SerializeModels(
                NormalizeModels(request.AllowedModels, fallbackToDefaults: false));
        }

        await _repository.UpdateAsync(entity, cancellationToken);

        _logger.LogInformation(
            "API key updated id={ApiKeyId} active={IsActive}",
            entity.Id,
            entity.IsActive);

        return Map(entity);
    }

    public async Task<bool> RevokeAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _repository.GetByIdAsync(apiKeyId, cancellationToken);
        if (entity is null)
            return false;

        entity.IsActive = false;
        await _repository.UpdateAsync(entity, cancellationToken);

        _logger.LogInformation("API key revoked id={ApiKeyId}", entity.Id);
        return true;
    }

    public async Task<ApiKeyResponse?> GetAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _repository.GetByIdAsync(apiKeyId, cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<IReadOnlyList<ApiKeyResponse>> ListByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var keys = await _repository.GetUserKeysAsync(userId, cancellationToken);
        return keys.Select(Map).ToList();
    }

    public async Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var hash = ApiKeyHasher.Hash(apiKey);
        var entity = await _repository.GetByHashAsync(hash, cancellationToken);
        if (entity is null)
            return null;

        if (!IsUsable(entity))
            return null;

        entity.LastUsedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(entity, cancellationToken);
        return entity;
    }

    public static bool IsUsable(ApiKeyEntity entity)
    {
        if (!entity.IsActive)
            return false;

        if (entity.ExpiresAt.HasValue &&
            entity.ExpiresAt.Value <= DateTime.UtcNow)
        {
            return false;
        }

        return true;
    }

    public static IReadOnlyList<string> ParseModels(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<string>();

        try
        {
            var models = JsonSerializer.Deserialize<List<string>>(json, JsonOptions);
            return NormalizeModelList(models);
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }

    private static string SerializeModels(IReadOnlyList<string> models) =>
        JsonSerializer.Serialize(models, JsonOptions);

    private IReadOnlyList<string> NormalizeModels(
        IEnumerable<string>? models,
        bool fallbackToDefaults)
    {
        var cleaned = NormalizeModelList(models).ToList();

        if (cleaned.Count == 0 && fallbackToDefaults)
        {
            cleaned = NormalizeModelList(_options.DefaultAllowedModels).ToList();
        }

        if (cleaned.Any(m => m.Length > 200))
            throw new ArgumentException("Allowed model names are too long.");

        return cleaned;
    }

    private static IReadOnlyList<string> NormalizeModelList(IEnumerable<string>? models) =>
        (models ?? Array.Empty<string>())
            .Select(m => m?.Trim())
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static string ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new ArgumentException("Name is required.");

        if (trimmed.Length > 100)
            throw new ArgumentException("Name must be at most 100 characters.");

        return trimmed;
    }

    private static void ValidateExpiration(DateTime? expiresAt, bool requireFuture)
    {
        if (!expiresAt.HasValue)
            return;

        if (requireFuture && expiresAt.Value <= DateTime.UtcNow)
            throw new ArgumentException("Expiration must be in the future.");
    }

    private static ApiKeyResponse Map(ApiKeyEntity entity) =>
        new()
        {
            Id = entity.Id,
            Name = entity.Name,
            UserId = entity.UserId,
            Owner = entity.User?.Email ?? string.Empty,
            Enabled = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            LastUsedAt = entity.LastUsedAt,
            ExpiresAt = entity.ExpiresAt,
            AllowedModels = ParseModels(entity.AllowedModelsJson)
        };
}
