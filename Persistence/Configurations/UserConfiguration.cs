using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataPdAI.Gateway.Persistence.Configurations;

public sealed class UserConfiguration
    : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(
        EntityTypeBuilder<UserEntity> builder)
    {
        builder.ToTable("Users");


        builder.HasKey(x => x.Id);


        builder.Property(x => x.Email)
            .HasMaxLength(200)
            .IsRequired();


        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();


        builder.HasIndex(x => x.Email)
            .IsUnique();

        builder.HasIndex(x => x.IsActive);
    }
}