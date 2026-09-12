using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class GpuNodeConfiguration
    : IEntityTypeConfiguration<GpuNodeEntity>
{
    public void Configure(
        EntityTypeBuilder<GpuNodeEntity> builder)
    {
        builder.ToTable("GpuNodes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.BaseUrl)
            .HasMaxLength(500)
            .IsRequired();

        builder.HasIndex(x => x.Name)
            .IsUnique();

        builder.HasIndex(x => x.Priority);

        builder.HasIndex(x => x.IsHealthy);

        builder.HasMany(x => x.Models)
            .WithOne(x => x.GpuNode)
            .HasForeignKey(x => x.GpuNodeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
