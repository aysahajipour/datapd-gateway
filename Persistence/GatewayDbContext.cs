using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;


namespace DataPdAI.Gateway.Persistence;

public sealed class GatewayDbContext : DbContext
{
    public GatewayDbContext(
        DbContextOptions<GatewayDbContext> options)
        : base(options)
    {
    }


    public DbSet<UsageRecordEntity> UsageRecords
        => Set<UsageRecordEntity>();


    public DbSet<UserEntity> Users
        => Set<UserEntity>();


    public DbSet<ApiKeyEntity> ApiKeys
        => Set<ApiKeyEntity>();

    public DbSet<ModelEntity> Models
    => Set<ModelEntity>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);


        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(GatewayDbContext).Assembly);
    }
}