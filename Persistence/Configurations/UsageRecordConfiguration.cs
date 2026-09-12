using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class UsageRecordConfiguration
    : IEntityTypeConfiguration<UsageRecordEntity>
{
    public void Configure(
        EntityTypeBuilder<UsageRecordEntity> builder)
    {
        builder.ToTable("UsageRecords");


        builder.HasKey(x => x.Id);



        builder.Property(x => x.Model)
            .HasMaxLength(200)
            .IsRequired();



        builder.Property(x => x.Endpoint)
            .HasMaxLength(100)
            .IsRequired();



        builder.Property(x => x.Node)
            .HasMaxLength(100);



        builder.HasOne(x => x.ApiKey)
            .WithMany(x => x.UsageRecords)
            .HasForeignKey(x => x.ApiKeyId)
            .OnDelete(DeleteBehavior.SetNull);



        builder.HasIndex(x => x.Timestamp);



        builder.HasIndex(x => x.ApiKeyId);
    }
}
