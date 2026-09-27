using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class RevokedTokenConfiguration
    : IEntityTypeConfiguration<RevokedTokenEntity>
{
    public void Configure(EntityTypeBuilder<RevokedTokenEntity> builder)
    {
        builder.ToTable("RevokedTokens");

        builder.HasKey(x => x.Jti);

        builder.Property(x => x.Jti)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.RevokedAtUtc)
            .IsRequired();

        builder.Property(x => x.ExpiresAtUtc)
            .IsRequired();

        builder.HasIndex(x => x.ExpiresAtUtc);
    }
}
