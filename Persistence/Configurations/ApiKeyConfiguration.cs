using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class ApiKeyConfiguration
    : IEntityTypeConfiguration<ApiKeyEntity>
{
    public void Configure(
        EntityTypeBuilder<ApiKeyEntity> builder)
    {
        builder.ToTable("ApiKeys");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.KeyHash)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.AllowedModelsJson)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.ExpiresAt);

        builder.HasIndex(x => x.KeyHash)
            .IsUnique();

        builder.HasIndex(x => x.IsActive);

        builder.HasOne(x => x.User)
            .WithMany(x => x.ApiKeys)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
