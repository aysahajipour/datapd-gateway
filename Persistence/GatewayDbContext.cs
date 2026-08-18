using DataPdAI.Gateway.Persistence.Configurations;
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

    public DbSet<OtpCodeEntity> OtpCodes
        => Set<OtpCodeEntity>();


    public DbSet<ApiKeyEntity> ApiKeys
        => Set<ApiKeyEntity>();

    public DbSet<ModelEntity> Models
    => Set<ModelEntity>();

    public DbSet<GpuNodeEntity> GpuNodes
    => Set<GpuNodeEntity>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);


        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(GatewayDbContext).Assembly);
        modelBuilder.ApplyConfiguration(new UserConfiguration());

        modelBuilder.ApplyConfiguration(new OtpCodeConfiguration());

        modelBuilder.ApplyConfiguration(new ApiKeyConfiguration());

        modelBuilder.ApplyConfiguration(new UsageRecordConfiguration());

        modelBuilder.ApplyConfiguration(new GpuNodeConfiguration());

        modelBuilder.ApplyConfiguration(new ModelConfiguration());

        modelBuilder.ApplyConfiguration(new ProviderConfiguration());
    }
}