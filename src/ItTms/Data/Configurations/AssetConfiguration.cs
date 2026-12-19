using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ItTms.Data.Configurations;

public class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("Assets");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        builder.Property(a => a.AssetTag)
            .IsRequired()
            .HasMaxLength(40);

        builder.HasIndex(a => a.AssetTag)
            .IsUnique()
            .HasDatabaseName("IX_Assets_AssetTag");

        builder.Property(a => a.Name)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(a => a.Hostname)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(a => a.IpAddress)
            .HasMaxLength(45);

        builder.Property(a => a.Location)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(a => a.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(a => a.Notes)
            .HasMaxLength(500);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.UpdatedAt).IsRequired();

        builder.HasOne(a => a.AssignedUser)
            .WithMany()
            .HasForeignKey(a => a.AssignedUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => a.AssignedUserId)
            .HasDatabaseName("IX_Assets_AssignedUserId");

        builder.HasIndex(a => new { a.Status, a.IsShared })
            .HasDatabaseName("IX_Assets_Status_IsShared");
    }
}
