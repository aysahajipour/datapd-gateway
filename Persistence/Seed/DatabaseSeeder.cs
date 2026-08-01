using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Seed;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(
        GatewayDbContext context)
    {
        Console.WriteLine("========== SEED START ==========");

        await context.Database.MigrateAsync();

        Console.WriteLine($"Models count: {await context.Models.CountAsync()}");
        Console.WriteLine($"GpuNodes count: {await context.GpuNodes.CountAsync()}");

        if (!await context.Models.AnyAsync())
        {
            Console.WriteLine("Insert Model...");

            context.Models.Add(
                new ModelEntity
                {
                    Id = Guid.NewGuid(),
                    Name = "Qwen/Qwen2.5-3B-Instruct",
                    Provider = "vLLM",
                    ContextWindow = 32768,
                    MaxTokens = 4096,
                    SupportsStreaming = true,
                    IsActive = true
                });
        }

        if (!await context.GpuNodes.AnyAsync())
        {
            Console.WriteLine("Insert GPU Node...");

            context.GpuNodes.Add(
                new GpuNodeEntity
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
                });
        }

        await context.SaveChangesAsync();

        Console.WriteLine("========== SEED END ==========");
    }
}