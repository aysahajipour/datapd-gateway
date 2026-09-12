using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class ModelConfiguration
    : IEntityTypeConfiguration<ModelEntity>
{
    public void Configure(EntityTypeBuilder<ModelEntity> builder)
    {
        builder.ToTable("Models");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Provider)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.ContextWindow)
            .IsRequired();

        builder.Property(x => x.MaxTokens)
            .IsRequired();

        builder.Property(x => x.SupportsStreaming)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.HasIndex(x => x.Name);

        builder.HasOne(x => x.GpuNode)
            .WithMany(x => x.Models)
            .HasForeignKey(x => x.GpuNodeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ProviderEntity)
            .WithMany(x => x.Models)
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
