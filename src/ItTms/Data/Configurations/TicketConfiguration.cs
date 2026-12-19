using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ItTms.Data.Configurations;

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd();

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(t => t.Description)
            .IsRequired();

        builder.Property(t => t.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(TicketType.Incident);

        builder.Property(t => t.Impact)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(TicketImpact.Individual);

        builder.Property(t => t.Urgency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(TicketUrgency.Medium);

        builder.Property(t => t.Priority)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(t => t.Location)
            .HasMaxLength(120);

        builder.Property(t => t.RejectionReason)
            .HasMaxLength(500);

        builder.Property(t => t.ResolutionCode)
            .HasConversion<string>()
            .HasMaxLength(40);

        builder.Property(t => t.ResolutionNote)
            .HasMaxLength(2000);

        builder.Property(t => t.IsEscalated)
            .HasDefaultValue(false);

        builder.Property(t => t.EscalationReason)
            .HasMaxLength(500);

        builder.Property(t => t.AutoClosed)
            .HasDefaultValue(false);

        builder.Property(t => t.FirstResponseDueAt).IsRequired();
        builder.Property(t => t.FirstRespondedAt);
        builder.Property(t => t.DueAt).IsRequired();
        builder.Property(t => t.SlaPausedAt);
        builder.Property(t => t.TotalPausedMinutes).HasDefaultValue(0);
        builder.Property(t => t.ResolvedAt);
        builder.Property(t => t.ClosedAt);
        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.UpdatedAt).IsRequired();

        builder.Property(t => t.ConcurrencyToken)
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne(t => t.Creator)
            .WithMany(u => u.CreatedTickets)
            .HasForeignKey(t => t.CreatorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.AssignedTo)
            .WithMany(u => u.AssignedTickets)
            .HasForeignKey(t => t.AssignedToId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(t => t.Status)
            .WithMany(s => s.Tickets)
            .HasForeignKey(t => t.StatusId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Asset)
            .WithMany(a => a.Tickets)
            .HasForeignKey(t => t.AssetId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(t => new { t.CreatorId, t.CreatedAt })
            .HasDatabaseName("IX_Tickets_CreatorId_CreatedAt");

        builder.HasIndex(t => new { t.AssignedToId, t.StatusId })
            .HasDatabaseName("IX_Tickets_AssignedToId_StatusId");

        builder.HasIndex(t => new { t.StatusId, t.DueAt })
            .HasDatabaseName("IX_Tickets_StatusId_DueAt");

        builder.HasIndex(t => new { t.StatusId, t.Priority, t.CreatedAt })
            .HasDatabaseName("IX_Tickets_StatusId_Priority_CreatedAt");

        builder.HasIndex(t => t.AssetId)
            .HasDatabaseName("IX_Tickets_AssetId");

        builder.HasIndex(t => new { t.StatusId, t.ResolvedAt })
            .HasDatabaseName("IX_Tickets_StatusId_ResolvedAt");

        builder.HasIndex(t => t.CreatedAt)
            .HasDatabaseName("IX_Tickets_CreatedAt");

        builder.HasIndex(t => new { t.AssignedToId, t.ResolvedAt })
            .HasDatabaseName("IX_Tickets_AssignedToId_ResolvedAt");
    }
}
