using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataPdAI.Gateway.Persistence.Seed;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(
        GatewayDbContext context,
        ILogger logger)
    {
        logger.LogInformation("Applying gateway database migrations and seed data");

        await context.Database.MigrateAsync();

        logger.LogInformation(
            "Seed baseline: {ModelCount} models, {NodeCount} GPU nodes",
            await context.Models.CountAsync(),
            await context.GpuNodes.CountAsync());

        var gpuNode =
            await context.GpuNodes
                .FirstOrDefaultAsync(x => x.Name == "Local-GPU");

        if (gpuNode == null)
        {
            logger.LogInformation("Seeding GPU node Local-GPU");

            gpuNode = new GpuNodeEntity
            {
                Id = Guid.NewGuid(),
                Name = "Local-GPU",
                // Docker Compose default on datapdai-network. Override in DB for host-process deploys.
                BaseUrl = "http://datapdai-vllm:8000",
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

        var model =
            await context.Models
                .FirstOrDefaultAsync(
                    x => x.Name == "Qwen/Qwen3-4B-AWQ");

        var servedModel =
            await context.Models
                .FirstOrDefaultAsync(
                    x => x.Name == "Qwen/Qwen2.5-3B-Instruct-AWQ");

        if (servedModel == null)
        {
            logger.LogInformation("Seeding served vLLM model Qwen/Qwen2.5-3B-Instruct-AWQ");

            servedModel = new ModelEntity
            {
                Id = Guid.NewGuid(),
                Name = "Qwen/Qwen2.5-3B-Instruct-AWQ",
                Provider = "vLLM",
                ContextWindow = 8192,
                MaxTokens = 4096,
                SupportsStreaming = true,
                IsActive = true,
                GpuNodeId = gpuNode.Id
            };

            context.Models.Add(servedModel);
        }
        else
        {
            servedModel.GpuNodeId = gpuNode.Id;
            servedModel.Provider = "vLLM";
            servedModel.ContextWindow = 8192;
            servedModel.MaxTokens = 4096;
            servedModel.SupportsStreaming = true;
            servedModel.IsActive = true;
        }

        if (model == null)
        {
            logger.LogInformation("Seeding model Qwen/Qwen3-4B-AWQ");

            model = new ModelEntity
            {
                Id = Guid.NewGuid(),
                Name = "Qwen/Qwen3-4B-AWQ",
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
            if (model.GpuNodeId != gpuNode.Id)
            {
                logger.LogInformation("Updating Qwen/Qwen3-4B-AWQ to Local-GPU");
                model.GpuNodeId = gpuNode.Id;
            }

            model.Provider = "vLLM";
            model.ContextWindow = 8192;
            model.MaxTokens = 4096;
            model.SupportsStreaming = true;
            model.IsActive = true;
        }

        await context.SaveChangesAsync();

        var finalModel =
            await context.Models
                .Include(x => x.GpuNode)
                .FirstOrDefaultAsync(
                    x => x.Name == "Qwen/Qwen3-4B-AWQ");

        logger.LogInformation(
            "Seed complete: model {Model} on node {Node} ({BaseUrl}), healthy={Healthy}",
            finalModel?.Name,
            finalModel?.GpuNode?.Name,
            finalModel?.GpuNode?.BaseUrl,
            finalModel?.GpuNode?.IsHealthy);
    }
}
