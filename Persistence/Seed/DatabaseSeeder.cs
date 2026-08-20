using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Seed;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(
        GatewayDbContext context)
    {
        Console.WriteLine("========== SEED START ==========");

        // ==================================================
        // Apply migrations
        // ==================================================

        await context.Database.MigrateAsync();

        Console.WriteLine(
            $"Models count: {await context.Models.CountAsync()}");

        Console.WriteLine(
            $"GpuNodes count: {await context.GpuNodes.CountAsync()}");


        // ==================================================
        // Seed GPU Node
        // ==================================================

        var gpuNode =
            await context.GpuNodes
                .FirstOrDefaultAsync(x => x.Name == "Local-GPU");

        if (gpuNode == null)
        {
            Console.WriteLine("Insert GPU Node...");

            gpuNode = new GpuNodeEntity
            {
                Id = Guid.NewGuid(),

                Name = "Local-GPU",

                BaseUrl = "http://localhost:8000",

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


        // ==================================================
        // Seed Model
        // ==================================================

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
            Console.WriteLine("Insert served vLLM model...");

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
            Console.WriteLine("Insert Model...");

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
            // Make sure existing model is connected
            // to the Local-GPU node.

            if (model.GpuNodeId != gpuNode.Id)
            {
                Console.WriteLine(
                    "Updating Model -> Local-GPU relation...");

                model.GpuNodeId = gpuNode.Id;
            }

            model.Provider = "vLLM";
            model.ContextWindow = 8192;
            model.MaxTokens = 4096;
            model.SupportsStreaming = true;
            model.IsActive = true;
        }


        // ==================================================
        // Save
        // ==================================================

        await context.SaveChangesAsync();


        // ==================================================
        // Final verification
        // ==================================================

        var finalModel =
            await context.Models
                .Include(x => x.GpuNode)
                .FirstOrDefaultAsync(
                    x => x.Name == "Qwen/Qwen3-4B-AWQ");


        Console.WriteLine(
            $"MODEL => {finalModel?.Name}");

        Console.WriteLine(
            $"MODEL NODE => {finalModel?.GpuNode?.Name}");

        Console.WriteLine(
            $"MODEL NODE URL => {finalModel?.GpuNode?.BaseUrl}");

        Console.WriteLine(
            $"MODEL NODE HEALTHY => {finalModel?.GpuNode?.IsHealthy}");

        Console.WriteLine("========== SEED END ==========");
    }
}
