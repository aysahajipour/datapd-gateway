using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DataPdAI.Gateway.Persistence;

public sealed class GatewayDesignTimeFactory : IDesignTimeDbContextFactory<GatewayDbContext>
{
    public GatewayDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("GATEWAY_MIGRATION_CONNECTION")
            ?? "Host=localhost;Database=vitmeet_design_only;Username=postgres";
        return new GatewayDbContext(new DbContextOptionsBuilder<GatewayDbContext>()
            .UseNpgsql(connection).Options);
    }
}
