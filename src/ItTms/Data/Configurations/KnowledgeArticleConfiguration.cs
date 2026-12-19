using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ItTms.Data.Configurations;

public class KnowledgeArticleConfiguration : IEntityTypeConfiguration<KnowledgeArticle>
{
    public void Configure(EntityTypeBuilder<KnowledgeArticle> builder)
    {
        builder.ToTable("KnowledgeArticles");

        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedOnAdd();

        builder.Property(k => k.Title)
            .IsRequired()
            .HasMaxLength(180);

        builder.Property(k => k.Symptoms)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(k => k.Content)
            .IsRequired();

        builder.Property(k => k.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(k => k.Visibility)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(k => k.CreatedAt).IsRequired();
        builder.Property(k => k.UpdatedAt).IsRequired();

        builder.HasOne(k => k.Author)
            .WithMany()
            .HasForeignKey(k => k.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(k => k.SourceTicket)
            .WithMany()
            .HasForeignKey(k => k.SourceTicketId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(k => new { k.Visibility, k.Category })
            .HasDatabaseName("IX_KnowledgeArticles_Visibility_Category");

        builder.HasIndex(k => new { k.Visibility, k.UpdatedAt })
            .HasDatabaseName("IX_KnowledgeArticles_Visibility_UpdatedAt");
    }
}
