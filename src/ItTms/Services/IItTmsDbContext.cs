using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ItTms.Services;

public interface IItTmsDbContext
{
    DbSet<User> Users { get; }
    DbSet<TicketStatus> TicketStatuses { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<Comment> Comments { get; }
    DbSet<Feedback> Feedbacks { get; }
    DbSet<Attachment> Attachments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<SystemLog> SystemLogs { get; }
    DbSet<Asset> Assets { get; }
    DbSet<KnowledgeArticle> KnowledgeArticles { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    DatabaseFacade Database { get; }
}
