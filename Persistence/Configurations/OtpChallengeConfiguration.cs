using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class OtpChallengeConfiguration
    : IEntityTypeConfiguration<OtpChallengeEntity>
{
    public void Configure(EntityTypeBuilder<OtpChallengeEntity> builder)
    {
        builder.ToTable("OtpChallenges");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Purpose)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Destination)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.CodeHash)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.AttemptCount)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        builder.HasIndex(x => new { x.Destination, x.Purpose, x.ConsumedAt });

        builder.HasIndex(x => x.ExpiresAt);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
