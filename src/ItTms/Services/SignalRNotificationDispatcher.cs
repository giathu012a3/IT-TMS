using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ItTms.Services;

/// <summary>
/// Bộ phân phối thông báo và sự kiện thời gian thực qua SignalR WebSocket.
/// </summary>
public sealed class SignalRNotificationDispatcher : INotificationDispatcher
{
    private readonly IHubContext<TicketHub> _hubContext;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SignalRNotificationDispatcher> _logger;

    private IItTmsDbContext _dbContext => _serviceProvider.GetRequiredService<IItTmsDbContext>();

    public SignalRNotificationDispatcher(
        IHubContext<TicketHub> hubContext,
        IServiceProvider serviceProvider,
        ILogger<SignalRNotificationDispatcher> logger)
    {
        _hubContext = hubContext;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task SendToUserAsync(int userId, string message, string link, CancellationToken cancellationToken = default)
    {
        var payload = new NotificationDto
        {
            Id = 0,
            UserId = userId,
            Message = message,
            Link = link,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await _hubContext.Clients.Group($"user_{userId}")
            .SendAsync("ReceiveNotification", payload, cancellationToken);

        var unreadCount = await _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

        await _hubContext.Clients.Group($"user_{userId}")
            .SendAsync("UpdateUnreadNotificationCount", unreadCount, cancellationToken);

        _logger.LogDebug("SignalR: Đã đẩy thông báo tới user_{UserId}: {Message}", userId, message);
    }

    public async Task SendToRoleAsync(string roleName, string message, string link, CancellationToken cancellationToken = default)
    {
        var payload = new NotificationDto
        {
            Id = 0,
            UserId = 0,
            Message = message,
            Link = link,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await _hubContext.Clients.Group($"role_{roleName}")
            .SendAsync("ReceiveNotification", payload, cancellationToken);
    }

    public async Task DispatchDomainEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        switch (domainEvent)
        {
            case CommentAddedEvent comment:
                await HandleCommentAddedAsync(comment, cancellationToken);
                break;

            case TicketStatusChangedEvent statusChanged:
                await HandleStatusChangedAsync(statusChanged, cancellationToken);
                break;

            case TicketCreatedEvent created:
                await SendToRoleAsync(RoleNames.Leader,
                    $"[Yêu cầu mới #{created.TicketId}] {created.Title}",
                    "/Leader/NewQueue", cancellationToken);
                break;

            case TicketEscalatedEvent escalated:
                await SendToRoleAsync(RoleNames.Leader,
                    $"[Chuyển cấp L2 #{escalated.TicketId}] {escalated.Reason}",
                    "/Leader/NewQueue", cancellationToken);
                break;

            case TicketAssignedEvent assigned:
                await HandleTicketAssignedAsync(assigned, cancellationToken);
                break;

            case TicketClosedEvent closed:
                await HandleTicketClosedAsync(closed, cancellationToken);
                break;

            case UserDeactivatedEvent deactivated:
                await _hubContext.Clients.Group($"user_{deactivated.UserId}")
                    .SendAsync("ForceLogout", "Tài khoản của bạn đã bị khóa bởi quản trị viên.", cancellationToken);
                break;
        }
    }

    private async Task HandleCommentAddedAsync(CommentAddedEvent comment, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.FullName, u.Role })
            .FirstOrDefaultAsync(u => u.Id == comment.AuthorUserId, cancellationToken);

        var dto = new CommentDto
        {
            Id = comment.CommentId,
            TicketId = comment.TicketId,
            AuthorUserId = comment.AuthorUserId,
            AuthorName = author?.FullName ?? "Nhân viên",
            AuthorRole = EnumDisplayExtensions.ToViRoleLabel(author?.Role.ToString()),
            Content = comment.Content,
            IsInternal = comment.IsInternal,
            CreatedAt = comment.OccurredOn
        };

        var groupName = comment.IsInternal
            ? $"ticket_{comment.TicketId}_internal"
            : $"ticket_{comment.TicketId}";

        await _hubContext.Clients.Group(groupName)
            .SendAsync("ReceiveComment", dto, cancellationToken);

        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.Title, t.CreatorId, t.AssignedToId })
            .FirstOrDefaultAsync(t => t.Id == comment.TicketId, cancellationToken);

        if (ticket == null) return;

        var authorName = author?.FullName ?? "Nhân viên";
        var noteType = comment.IsInternal ? "ghi chú nội bộ" : "phản hồi";

        if (!comment.IsInternal && comment.AuthorUserId != ticket.CreatorId)
        {
            await SendToUserAsync(
                ticket.CreatorId,
                $"[{authorName}] đã phản hồi yêu cầu #{ticket.Id}: {ticket.Title}",
                $"/Ticket/Details/{ticket.Id}",
                cancellationToken);
        }

        if (ticket.AssignedToId.HasValue && ticket.AssignedToId.Value != comment.AuthorUserId)
        {
            await SendToUserAsync(
                ticket.AssignedToId.Value,
                $"[{authorName}] đã thêm {noteType} trên yêu cầu #{ticket.Id}: {ticket.Title}",
                $"/Staff/Details/{ticket.Id}",
                cancellationToken);
        }
    }

    private async Task HandleStatusChangedAsync(TicketStatusChangedEvent ev, CancellationToken cancellationToken)
    {
        var status = await _dbContext.TicketStatuses
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == ev.NewStatusId, cancellationToken);

        var payload = new TicketStatusChangedDto
        {
            TicketId = ev.TicketId,
            OldStatusId = ev.OldStatusId,
            NewStatusId = ev.NewStatusId,
            NewStatusName = status?.Name ?? "Unknown",
            NewStatusLabel = status?.Label ?? "Không xác định",
            ColorClass = status?.ColorClass ?? "bg-secondary",
            CanComment = ev.NewStatusId != TicketStatus.Resolved &&
                         ev.NewStatusId != TicketStatus.Closed &&
                         ev.NewStatusId != TicketStatus.Rejected,
            UpdatedAt = ev.OccurredOn
        };

        await _hubContext.Clients.Group($"ticket_{ev.TicketId}")
            .SendAsync("TicketStatusChanged", payload, cancellationToken);
    }

    private async Task HandleTicketAssignedAsync(TicketAssignedEvent ev, CancellationToken cancellationToken)
    {
        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.Title, t.CreatorId })
            .FirstOrDefaultAsync(t => t.Id == ev.TicketId, cancellationToken);

        if (ticket == null) return;

        await SendToUserAsync(ev.AssignedToId,
            $"Bạn được giao xử lý yêu cầu #{ticket.Id}: {ticket.Title}",
            $"/Staff/Details/{ticket.Id}", cancellationToken);

        await SendToUserAsync(ticket.CreatorId,
            $"Yêu cầu #{ticket.Id} đã được giao cho kỹ thuật viên.",
            $"/Ticket/Details/{ticket.Id}", cancellationToken);
    }

    private async Task HandleTicketClosedAsync(TicketClosedEvent ev, CancellationToken cancellationToken)
    {
        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.AssignedToId })
            .FirstOrDefaultAsync(t => t.Id == ev.TicketId, cancellationToken);

        if (ticket?.AssignedToId != null)
        {
            var msg = ev.Rating > 0
                ? $"Yêu cầu #{ticket.Id} đã đóng và đánh giá {ev.Rating} sao."
                : $"Yêu cầu #{ticket.Id} đã tự động đóng sau thời hạn xác nhận.";

            await SendToUserAsync(ticket.AssignedToId.Value,
                msg,
                $"/Staff/Details/{ticket.Id}", cancellationToken);
        }
    }
}
