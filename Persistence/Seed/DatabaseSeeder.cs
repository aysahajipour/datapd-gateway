using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Seed;

public static class DatabaseSeeder
{
    public static Task MigrateAsync(GatewayDbContext context) =>
        context.Database.MigrateAsync();

    public static async Task SeedAsync(
        GatewayDbContext context,
        IConfiguration configuration)
    {
        var defaultModel = configuration["Gateway:DefaultModel"]?.Trim();
        var nodeUrl = configuration["Gateway:InferenceNodeUrl"]?.Trim();
        if (string.IsNullOrWhiteSpace(nodeUrl))
            nodeUrl = "http://localhost:8000";

        var gpuNode = await context.GpuNodes
            .FirstOrDefaultAsync(x => x.Name == "Local-GPU");

        if (gpuNode == null)
        {
            gpuNode = new GpuNodeEntity
            {
                Id = Guid.NewGuid(),
                Name = "Local-GPU",
                BaseUrl = nodeUrl,
                Priority = 1,
                Weight = 100,
                CurrentLoad = 0,
                MaxConcurrentRequests = 32,
                IsHealthy = true,
                LastHeartbeat = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            };

            context.GpuNodes.Add(gpuNode);
            await context.SaveChangesAsync();
        }
        else if (!string.Equals(gpuNode.BaseUrl, nodeUrl, StringComparison.OrdinalIgnoreCase))
        {
            gpuNode.BaseUrl = nodeUrl;
            await context.SaveChangesAsync();
        }

        if (!string.IsNullOrWhiteSpace(defaultModel))
        {
            // A model swap must leave exactly one routable model for this node.
            // Otherwise NodeManager may pick an older active row and reject the
            // model that vLLM is actually serving.
            var nodeModels = await context.Models
                .Where(x => x.GpuNodeId == gpuNode.Id)
                .ToListAsync();
            foreach (var existing in nodeModels)
                existing.IsActive = string.Equals(
                    existing.Name,
                    defaultModel,
                    StringComparison.OrdinalIgnoreCase);

            var model = await context.Models
                .FirstOrDefaultAsync(x => x.Name == defaultModel);

            if (model == null)
            {
                model = new ModelEntity
                {
                    Id = Guid.NewGuid(),
                    Name = defaultModel,
                    Provider = "vLLM",
                    ContextWindow = 8192,
                    MaxTokens = 4096,
                    SupportsStreaming = true,
                    IsActive = true,
                    GpuNodeId = gpuNode.Id
                };

                context.Models.Add(model);
            }
            else
            {
                model.GpuNodeId = gpuNode.Id;
                model.Provider = "vLLM";
                model.SupportsStreaming = true;
                model.IsActive = true;
            }

            await context.SaveChangesAsync();
        }

        await SeedBootstrapApiKeyAsync(context, configuration);
    }

    private static async Task SeedBootstrapApiKeyAsync(
        GatewayDbContext context,
        IConfiguration configuration)
    {
        var bootstrapKey = configuration["ApiKey:BootstrapKey"];
        if (string.IsNullOrWhiteSpace(bootstrapKey))
            return;

        var hash = ApiKeyHasher.ComputeHash(bootstrapKey.Trim());
        var exists = await context.ApiKeys.AnyAsync(x => x.KeyHash == hash);
        if (exists)
            return;

        const string systemEmail = "system@gateway.local";
        var systemUser = await context.Users
            .FirstOrDefaultAsync(x => x.Email == systemEmail);

        if (systemUser == null)
        {
            systemUser = new UserEntity
            {
                Id = Guid.NewGuid(),
                Email = systemEmail,
                Name = "Gateway System",
                PasswordHash = BCryptLib.HashPassword(Guid.NewGuid().ToString("N")),
                CreatedAt = DateTime.UtcNow,
                    IsActive = true
            };

            context.Users.Add(systemUser);
            await context.SaveChangesAsync();
        }

        context.ApiKeys.Add(new ApiKeyEntity
        {
            Id = Guid.NewGuid(),
            UserId = systemUser.Id,
            Name = "chatbot-bootstrap",
            KeyHash = hash,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        });

        await context.SaveChangesAsync();
    }
}
