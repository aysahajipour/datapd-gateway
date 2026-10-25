using DataPdAI.Gateway.Persistence.Configurations;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;


namespace DataPdAI.Gateway.Persistence;

public sealed class GatewayDbContext : DbContext
{
    public DbSet<AdminRoleEntity> AdminRoles => Set<AdminRoleEntity>();
    public DbSet<AdminMembershipEntity> AdminMemberships => Set<AdminMembershipEntity>();
    public DbSet<AdminSecurityAuditEntity> AdminSecurityAudits => Set<AdminSecurityAuditEntity>();
    public DbSet<AdminAuditEntity> AdminAudits => Set<AdminAuditEntity>();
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

    public DbSet<GpuNodeEntity> GpuNodes
    => Set<GpuNodeEntity>();

    public DbSet<OtpChallengeEntity> OtpChallenges
        => Set<OtpChallengeEntity>();

    public DbSet<PhoneLinkTicketEntity> PhoneLinkTickets
        => Set<PhoneLinkTicketEntity>();

    public DbSet<RevokedTokenEntity> RevokedTokens
        => Set<RevokedTokenEntity>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<AdminRoleEntity>(e => { e.HasKey(x=>x.Id); e.Property(x=>x.Name).HasMaxLength(80); e.HasIndex(x=>x.Name).IsUnique(); e.Property(x=>x.Kind).HasMaxLength(20); e.Property(x=>x.Revision).IsConcurrencyToken(); });
        modelBuilder.Entity<AdminMembershipEntity>(e => { e.HasKey(x=>x.UserId); e.HasOne<UserEntity>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Cascade); e.HasOne<AdminRoleEntity>().WithMany().HasForeignKey(x=>x.RoleId).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<AdminSecurityAuditEntity>(e => { e.HasKey(x=>x.Id); e.Property(x=>x.Action).HasMaxLength(80); e.Property(x=>x.Target).HasMaxLength(100); e.HasIndex(x=>x.CreatedAt); });


        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(GatewayDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new UserConfiguration());

        modelBuilder.ApplyConfiguration(new ApiKeyConfiguration());

        modelBuilder.ApplyConfiguration(new UsageRecordConfiguration());

        modelBuilder.ApplyConfiguration(new GpuNodeConfiguration());

        modelBuilder.ApplyConfiguration(new ModelConfiguration());

        modelBuilder.ApplyConfiguration(new ProviderConfiguration());

        modelBuilder.ApplyConfiguration(new OtpChallengeConfiguration());

        modelBuilder.ApplyConfiguration(new PhoneLinkTicketConfiguration());

        modelBuilder.ApplyConfiguration(new RevokedTokenConfiguration());
    }
}
