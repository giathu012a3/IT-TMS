using Microsoft.EntityFrameworkCore;

namespace ItTms.Services;

/// <summary>
/// Observer Pattern: Tự động tạo bản ghi Notification khi các Domain Events phát sinh.
/// </summary>
public sealed class NotificationObserver :
    IDomainEventObserver<TicketCreatedEvent>,
    IDomainEventObserver<TicketAssignedEvent>,
    IDomainEventObserver<TicketStatusChangedEvent>,
    IDomainEventObserver<TicketEscalatedEvent>,
    IDomainEventObserver<CommentAddedEvent>,
    IDomainEventObserver<TicketClosedEvent>
{
    private readonly IItTmsDbContext _dbContext;

    public NotificationObserver(IItTmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task HandleAsync(TicketCreatedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var leaderIds = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Leader && u.Status == UserStatus.Active)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var notifications = new List<Notification>();
        foreach (var leaderId in leaderIds)
        {
            var notif = Notification.Create(
                userId: leaderId,
                message: $"[Yêu cầu mới #{domainEvent.TicketId}] {domainEvent.Title}",
                link: "/Leader/NewQueue"
            );

            if (notif.IsSuccess) notifications.Add(notif.Value);
        }

        if (notifications.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(notifications, cancellationToken);
        }
    }

    public async Task HandleAsync(TicketAssignedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.Title, t.CreatorId })
            .FirstOrDefaultAsync(t => t.Id == domainEvent.TicketId, cancellationToken);

        if (ticket == null) return;

        var notifications = new List<Notification>();

        var staffNotif = Notification.Create(
            userId: domainEvent.AssignedToId,
            message: $"Bạn được giao xử lý ticket #{ticket.Id}: {ticket.Title}",
            link: $"/Staff/Details/{ticket.Id}"
        );
        if (staffNotif.IsSuccess) notifications.Add(staffNotif.Value);

        var userNotif = Notification.Create(
            userId: ticket.CreatorId,
            message: $"Yêu cầu #{ticket.Id} đã được giao cho kỹ thuật viên phụ trách.",
            link: $"/Ticket/Details/{ticket.Id}"
        );
        if (userNotif.IsSuccess) notifications.Add(userNotif.Value);

        if (notifications.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(notifications, cancellationToken);
        }
    }

    public async Task HandleAsync(TicketStatusChangedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        if (domainEvent.NewStatusId == TicketStatus.New || domainEvent.NewStatusId == TicketStatus.Assigned)
            return;

        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.Title, t.CreatorId, t.RejectionReason })
            .FirstOrDefaultAsync(t => t.Id == domainEvent.TicketId, cancellationToken);

        if (ticket == null) return;

        string message;
        string link = $"/Ticket/Details/{ticket.Id}";

        switch (domainEvent.NewStatusId)
        {
            case TicketStatus.InProgress:
                message = $"Yêu cầu #{ticket.Id} đang được kỹ thuật viên xử lý.";
                break;
            case TicketStatus.Waiting:
                message = $"Yêu cầu #{ticket.Id} đang tạm dừng, chờ bạn bổ sung thông tin.";
                break;
            case TicketStatus.Resolved:
                message = $"Yêu cầu #{ticket.Id} đã xử lý xong. Vui lòng kiểm tra và xác nhận.";
                break;
            case TicketStatus.Rejected:
                message = $"Yêu cầu #{ticket.Id} bị từ chối. Lý do: {ticket.RejectionReason ?? "Không hợp lệ"}";
                break;
            default:
                return;
        }

        var notif = Notification.Create(ticket.CreatorId, message, link);
        if (notif.IsSuccess)
        {
            await _dbContext.Notifications.AddAsync(notif.Value, cancellationToken);
        }
    }

    public async Task HandleAsync(TicketEscalatedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var leaderIds = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Leader && u.Status == UserStatus.Active)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var notifications = new List<Notification>();
        foreach (var leaderId in leaderIds)
        {
            var notif = Notification.Create(
                userId: leaderId,
                message: $"[Chuyển cấp L2 #{domainEvent.TicketId}] Cần điều phối lại: {domainEvent.Reason}",
                link: "/Leader/NewQueue"
            );
            if (notif.IsSuccess) notifications.Add(notif.Value);
        }

        if (notifications.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(notifications, cancellationToken);
        }
    }

    public async Task HandleAsync(CommentAddedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        if (domainEvent.IsInternal)
            return;

        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.CreatorId, t.AssignedToId })
            .FirstOrDefaultAsync(t => t.Id == domainEvent.TicketId, cancellationToken);

        if (ticket == null) return;

        Notification? notif = null;

        if (domainEvent.AuthorUserId == ticket.CreatorId && ticket.AssignedToId.HasValue)
        {
            var result = Notification.Create(
                userId: ticket.AssignedToId.Value,
                message: $"Người dùng vừa phản hồi trên yêu cầu #{ticket.Id}.",
                link: $"/Staff/Details/{ticket.Id}"
            );
            if (result.IsSuccess) notif = result.Value;
        }
        else if (domainEvent.AuthorUserId != ticket.CreatorId)
        {
            var result = Notification.Create(
                userId: ticket.CreatorId,
                message: $"Kỹ thuật viên vừa nhắn tin trên yêu cầu #{ticket.Id}.",
                link: $"/Ticket/Details/{ticket.Id}"
            );
            if (result.IsSuccess) notif = result.Value;
        }

        if (notif != null)
        {
            await _dbContext.Notifications.AddAsync(notif, cancellationToken);
        }
    }

    public async Task HandleAsync(TicketClosedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.AssignedToId })
            .FirstOrDefaultAsync(t => t.Id == domainEvent.TicketId, cancellationToken);

        if (ticket?.AssignedToId != null)
        {
            var msg = domainEvent.Rating > 0
                ? $"Yêu cầu #{ticket.Id} đã được đóng và đánh giá {domainEvent.Rating} sao."
                : $"Yêu cầu #{ticket.Id} đã tự động đóng sau thời hạn xác nhận.";

            var notif = Notification.Create(
                userId: ticket.AssignedToId.Value,
                message: msg,
                link: $"/Staff/Details/{ticket.Id}"
            );

            if (notif.IsSuccess)
            {
                await _dbContext.Notifications.AddAsync(notif.Value, cancellationToken);
            }
        }
    }
}
