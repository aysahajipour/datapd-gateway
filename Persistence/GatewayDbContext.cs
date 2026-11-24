using DataPdAI.Gateway.Persistence.Configurations;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;


namespace DataPdAI.Gateway.Persistence;

public sealed class GatewayDbContext : DbContext
{
    public DbSet<FeatureUsageEntity> FeatureUsageEvents => Set<FeatureUsageEntity>();
    public DbSet<SubscriptionPlanEntity> SubscriptionPlans => Set<SubscriptionPlanEntity>();
    public DbSet<UserSubscriptionEntity> UserSubscriptions => Set<UserSubscriptionEntity>();
    public DbSet<SubscriptionOrderEntity> SubscriptionOrders => Set<SubscriptionOrderEntity>();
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
        modelBuilder.Entity<FeatureUsageEntity>(e=>{e.HasKey(x=>new{x.RequestId,x.Feature});e.Property(x=>x.Feature).HasMaxLength(40);e.Property(x=>x.Outcome).HasMaxLength(20);e.HasIndex(x=>x.Timestamp);e.HasIndex(x=>new{x.Feature,x.Timestamp});});
        modelBuilder.Entity<SubscriptionPlanEntity>(e => { e.HasKey(x=>x.Id); e.Property(x=>x.Id).HasMaxLength(40); e.Property(x=>x.Name).HasMaxLength(80); e.Property(x=>x.Revision).IsConcurrencyToken();
            e.HasData(new SubscriptionPlanEntity{Id="plus",Name="پلاس",PriceToman=290000,MonthlyRequestLimit=1000},new SubscriptionPlanEntity{Id="pro",Name="پرو",PriceToman=790000,MonthlyRequestLimit=4000},new SubscriptionPlanEntity{Id="promax",Name="پرومکس",PriceToman=1490000,MonthlyRequestLimit=10000}); });
        modelBuilder.Entity<UserSubscriptionEntity>(e => { e.HasKey(x=>x.UserId); e.HasOne<UserEntity>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict); e.Property(x=>x.PlanId).HasMaxLength(40); e.Property(x=>x.PlanName).HasMaxLength(80); e.Property(x=>x.Revision).IsConcurrencyToken(); });
        modelBuilder.Entity<SubscriptionOrderEntity>(e => { e.HasKey(x=>x.Id); e.HasOne<UserEntity>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict); e.HasOne<UserEntity>().WithMany().HasForeignKey(x=>x.SalesOwnerId).OnDelete(DeleteBehavior.Restrict); e.Property(x=>x.PlanId).HasMaxLength(40); e.Property(x=>x.PlanName).HasMaxLength(80); e.Property(x=>x.Status).HasMaxLength(20); e.Property(x=>x.PaymentReference).HasMaxLength(120); e.HasIndex(x=>new{x.UserId,x.RequestId}).IsUnique(); e.HasIndex(x=>x.SalesOwnerId); e.HasIndex(x=>x.PaymentReference).IsUnique(); e.HasIndex(x=>x.CreatedAt); });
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

