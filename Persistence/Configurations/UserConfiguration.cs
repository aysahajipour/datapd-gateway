using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class UserConfiguration
    : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(x => x.Id);

        // Nullable: phone-first registration has no email.
        builder.Property(x => x.Email)
            .HasMaxLength(200);

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.PasswordHash)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.Phone)
            .HasMaxLength(32);

        builder.Property(x => x.NormalizedPhone)
            .HasMaxLength(32);

        builder.Property(x => x.PhoneVerifiedAt);

        builder.Property(x => x.PhoneVerified)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.LastLogin);

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.IsAdmin)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.SalesOwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SalesOwnerId);

        builder.Property(x => x.GoogleSubjectId)
            .HasMaxLength(255);

        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("IX_Users_Email_Lower")
            .HasFilter(GatewayIndexFilters.NotNull("Email"));

        builder.HasIndex(x => x.GoogleSubjectId)
            .IsUnique()
            .HasFilter(GatewayIndexFilters.NotNull("GoogleSubjectId"));

        builder.HasIndex(x => x.NormalizedPhone)
            .IsUnique()
            .HasFilter(GatewayIndexFilters.NotNull("NormalizedPhone"));

        builder.HasIndex(x => x.IsActive);

        builder.HasIndex(x => x.IsAdmin);
    }
}
