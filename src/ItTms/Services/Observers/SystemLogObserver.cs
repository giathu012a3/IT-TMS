namespace ItTms.Services;

/// <summary>
/// Tự động ghi nhận lịch sử hoạt động vào SystemLogs khi phát sinh sự kiện nghiệp vụ.
/// </summary>
public sealed class SystemLogObserver :
    IDomainEventObserver<TicketCreatedEvent>,
    IDomainEventObserver<TicketAssignedEvent>,
    IDomainEventObserver<TicketStatusChangedEvent>,
    IDomainEventObserver<TicketTriagedEvent>,
    IDomainEventObserver<TicketEscalatedEvent>,
    IDomainEventObserver<CommentAddedEvent>,
    IDomainEventObserver<TicketClosedEvent>,
    IDomainEventObserver<UserDeactivatedEvent>
{
    private readonly IItTmsDbContext _dbContext;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public SystemLogObserver(
        IItTmsDbContext dbContext,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
    }

    private string? GetClientIp() =>
        _httpContextAccessor?.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public async Task HandleAsync(TicketCreatedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "CreateTicket",
            details: $"Tạo yêu cầu '{domainEvent.Title}'. Người gửi: #{domainEvent.CreatorId}.",
            userId: domainEvent.CreatorId,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(TicketAssignedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "AssignTicket",
            details: $"Phân công yêu cầu #{domainEvent.TicketId} cho kỹ thuật viên #{domainEvent.AssignedToId} bởi #{domainEvent.LeaderId}.",
            userId: domainEvent.LeaderId > 0 ? domainEvent.LeaderId : null,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(TicketStatusChangedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "UpdateStatus",
            details: $"Chuyển trạng thái yêu cầu #{domainEvent.TicketId} từ {domainEvent.OldStatusId} sang {domainEvent.NewStatusId}.",
            userId: domainEvent.ChangedByUserId > 0 ? domainEvent.ChangedByUserId : null,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(TicketTriagedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "TriageTicket",
            details: $"Điều chỉnh phân loại yêu cầu #{domainEvent.TicketId}: {domainEvent.Type}, {domainEvent.Category}, ưu tiên {domainEvent.OldPriority} -> {domainEvent.NewPriority}.",
            userId: domainEvent.LeaderId,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(TicketEscalatedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "EscalateTicket",
            details: $"Chuyển cấp L2 yêu cầu #{domainEvent.TicketId}. Lý do: {domainEvent.Reason}",
            userId: domainEvent.EscalatedById,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(CommentAddedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var type = domainEvent.IsInternal ? "Ghi chú nội bộ" : "Phản hồi";
        var snippet = domainEvent.Content.Length > 50 ? domainEvent.Content[..50] + "..." : domainEvent.Content;
        var log = SystemLog.Create(
            action: domainEvent.IsInternal ? "AddInternalNote" : "AddComment",
            details: $"Thêm {type} vào yêu cầu #{domainEvent.TicketId}: {snippet}",
            userId: domainEvent.AuthorUserId,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(TicketClosedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var details = domainEvent.Rating > 0
            ? $"Đóng yêu cầu #{domainEvent.TicketId}. Đánh giá: {domainEvent.Rating}/5 sao. Nhận xét: {(string.IsNullOrWhiteSpace(domainEvent.Comment) ? "Không có" : domainEvent.Comment)}."
            : $"Hệ thống tự động đóng yêu cầu #{domainEvent.TicketId} sau thời hạn xác nhận.";

        var log = SystemLog.Create(
            action: domainEvent.Rating > 0 ? "CloseTicket" : "AutoCloseTicket",
            details: details,
            userId: domainEvent.Rating > 0 ? domainEvent.ClosedByUserId : null,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }

    public async Task HandleAsync(UserDeactivatedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var log = SystemLog.Create(
            action: "DeactivateUser",
            details: $"Khóa tài khoản #{domainEvent.UserId} bởi quản trị viên #{domainEvent.DeactivatedById}.",
            userId: domainEvent.DeactivatedById,
            ipAddress: GetClientIp()
        );

        if (log.IsSuccess)
            await _dbContext.SystemLogs.AddAsync(log.Value, cancellationToken);
    }
}
