namespace ItTms.Models.Entities;

public class Ticket : AggregateRoot<int>
{
    private ITicketState? _currentState;
    private int _statusId = TicketStatus.New;

    public Ticket() { }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketType Type { get; set; } = TicketType.Incident;
    public TicketImpact Impact { get; set; } = TicketImpact.Individual;
    public TicketUrgency Urgency { get; set; } = TicketUrgency.Medium;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketCategory Category { get; set; } = TicketCategory.Other;

    // Context: Thiết bị & Vị trí
    public int? AssetId { get; set; }
    public string? Location { get; set; }

    // Foreign Keys
    public int CreatorId { get; set; }
    public int? AssignedToId { get; set; }

    public int StatusId
    {
        get => _statusId;
        set
        {
            if (_statusId != value)
            {
                _statusId = value;
                _currentState = null;
            }
        }
    }

    public ITicketState CurrentState => _currentState ??= TicketStateFactory.CreateState(this, _statusId);

    // SLA & Timestamps
    public DateTime FirstResponseDueAt { get; set; }
    public DateTime? FirstRespondedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? SlaPausedAt { get; set; }
    public int TotalPausedMinutes { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public bool AutoClosed { get; set; }
    public string? RejectionReason { get; set; }

    // Resolution & Escalation
    public ResolutionCode? ResolutionCode { get; set; }
    public string? ResolutionNote { get; set; }
    public bool IsEscalated { get; set; }
    public string? EscalationReason { get; set; }
    public DateTime? EscalatedAt { get; set; }
    public int? EscalatedById { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Guid ConcurrencyToken { get; set; } = Guid.NewGuid();

    // Navigations
    public virtual User Creator { get; set; } = null!;
    public virtual User? AssignedTo { get; set; }
    public virtual TicketStatus Status { get; set; } = null!;
    public virtual Asset? Asset { get; set; }
    public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public virtual ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
    public virtual Feedback? Feedback { get; set; }

    public bool CanComment() => CurrentState.CanComment;

    internal void TransitionTo(ITicketState nextState, int changedByUserId, DateTime? occurredAt = null)
    {
        var oldStatusId = _statusId;
        var now = occurredAt ?? DateTime.UtcNow;
        _currentState = nextState;
        _statusId = nextState.StatusId;
        UpdatedAt = now;
        RenewConcurrencyToken();

        AddDomainEvent(new TicketStatusChangedEvent(Id, oldStatusId, _statusId, changedByUserId, UpdatedAt));
    }

    public static Result<Ticket> Create(
        string title,
        string description,
        TicketPriority priority,
        TicketCategory category,
        int creatorId,
        DateTime? currentTime = null)
    {
        var (impact, urgency) = priority switch
        {
            TicketPriority.Critical => (TicketImpact.CompanyWide, TicketUrgency.High),
            TicketPriority.High => (TicketImpact.Individual, TicketUrgency.High),
            TicketPriority.Low => (TicketImpact.Individual, TicketUrgency.Low),
            _ => (TicketImpact.Individual, TicketUrgency.Medium)
        };

        return Create(
            title,
            description,
            TicketType.Incident,
            impact,
            urgency,
            category,
            creatorId,
            assetId: null,
            location: null,
            currentTime: currentTime,
            slaCalculator: BusinessHoursSlaCalculator.Instance,
            priorityOverride: priority);
    }

    public static Result<Ticket> Create(
        string title,
        string description,
        TicketType type,
        TicketImpact impact,
        TicketUrgency urgency,
        TicketCategory category,
        int creatorId,
        int? assetId = null,
        string? location = null,
        DateTime? currentTime = null,
        ISlaCalculator? slaCalculator = null,
        TicketPriority? priorityOverride = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Result<Ticket>.Failure(new Error("TICKET_TITLE_REQUIRED", "Tiêu đề yêu cầu không được để trống.", ErrorType.Validation));

        if (title.Length > 150)
            return Result<Ticket>.Failure(new Error("TICKET_TITLE_TOO_LONG", "Tiêu đề không được vượt quá 150 ký tự.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(description))
            return Result<Ticket>.Failure(new Error("TICKET_DESC_REQUIRED", "Mô tả chi tiết không được để trống.", ErrorType.Validation));

        if (!Enum.IsDefined(type))
            return Result<Ticket>.Failure(new Error("TICKET_TYPE_INVALID", "Loại yêu cầu không hợp lệ.", ErrorType.Validation));

        if (!Enum.IsDefined(impact) || !Enum.IsDefined(urgency))
            return Result<Ticket>.Failure(new Error("TICKET_MATRIX_INVALID", "Mức ảnh hưởng hoặc độ gấp không hợp lệ.", ErrorType.Validation));

        if (creatorId <= 0)
            return Result<Ticket>.Failure(new Error("TICKET_CREATOR_INVALID", "Người tạo không hợp lệ.", ErrorType.Validation));

        var sla = slaCalculator ?? BusinessHoursSlaCalculator.Instance;
        var priority = priorityOverride ?? sla.CalculatePriority(type, impact, urgency);
        var (frtTarget, resTarget) = sla.GetSlaTargets(type, priority);

        var now = DateTime.SpecifyKind(currentTime ?? DateTime.UtcNow, DateTimeKind.Utc);
        var firstResponseDueAt = sla.AddBusinessTime(now, frtTarget);
        var dueAt = sla.AddBusinessTime(now, resTarget);

        var ticket = new Ticket
        {
            Title = title.Trim(),
            Description = description.Trim(),
            Type = type,
            Impact = impact,
            Urgency = urgency,
            Priority = priority,
            Category = category,
            AssetId = assetId,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            CreatorId = creatorId,
            StatusId = TicketStatus.New,
            CreatedAt = now,
            UpdatedAt = now,
            FirstResponseDueAt = firstResponseDueAt,
            DueAt = dueAt,
            ConcurrencyToken = Guid.NewGuid()
        };

        ticket.AddDomainEvent(new TicketCreatedEvent(ticket.Id, ticket.Title, ticket.CreatorId, now));
        return Result<Ticket>.Success(ticket);
    }

    public void RecordFirstResponse(DateTime? now = null)
    {
        FirstRespondedAt ??= DateTime.SpecifyKind(now ?? DateTime.UtcNow, DateTimeKind.Utc);
    }

    public void PauseSla(DateTime? now = null)
    {
        SlaPausedAt ??= DateTime.SpecifyKind(now ?? DateTime.UtcNow, DateTimeKind.Utc);
    }

    public void ResumeSla(DateTime? now = null, ISlaCalculator? slaCalculator = null)
    {
        if (!SlaPausedAt.HasValue)
            return;

        var sla = slaCalculator ?? BusinessHoursSlaCalculator.Instance;
        var resumeTime = DateTime.SpecifyKind(now ?? DateTime.UtcNow, DateTimeKind.Utc);
        var paused = sla.GetBusinessElapsed(SlaPausedAt.Value, resumeTime);

        if (paused > TimeSpan.Zero)
        {
            DueAt = sla.AddBusinessTime(DueAt, paused);
            TotalPausedMinutes += (int)Math.Round(paused.TotalMinutes);
        }

        SlaPausedAt = null;
    }

    public Result UpdateTriage(
        TicketType newType,
        TicketCategory newCategory,
        TicketPriority newPriority,
        int leaderId,
        DateTime? now = null,
        ISlaCalculator? slaCalculator = null)
    {
        if (StatusId == TicketStatus.Resolved || StatusId == TicketStatus.Closed || StatusId == TicketStatus.Rejected)
            return Result.Failure(TicketErrors.InvalidTransition(CurrentState.Name, nameof(UpdateTriage)));

        if (!Enum.IsDefined(newType) || !Enum.IsDefined(newCategory) || !Enum.IsDefined(newPriority))
            return Result.Failure(new Error("TICKET_TRIAGE_INVALID", "Thông tin phân loại hoặc mức ưu tiên không hợp lệ.", ErrorType.Validation));

        var sla = slaCalculator ?? BusinessHoursSlaCalculator.Instance;
        var oldPriority = Priority;
        var (frtTarget, resTarget) = sla.GetSlaTargets(newType, newPriority);

        Type = newType;
        Category = newCategory;
        Priority = newPriority;

        if (!FirstRespondedAt.HasValue)
        {
            FirstResponseDueAt = sla.AddBusinessTime(CreatedAt, frtTarget);
        }

        var totalResolutionDuration = resTarget + TimeSpan.FromMinutes(TotalPausedMinutes);
        DueAt = sla.AddBusinessTime(CreatedAt, totalResolutionDuration);

        var timestamp = DateTime.SpecifyKind(now ?? DateTime.UtcNow, DateTimeKind.Utc);
        UpdatedAt = timestamp;
        RenewConcurrencyToken();

        AddDomainEvent(new TicketTriagedEvent(Id, newType, newCategory, oldPriority, newPriority, leaderId, timestamp));
        return Result.Success();
    }

    // Business Methods & State Transitions
    public Result Assign(int staffId, int leaderId) => CurrentState.Assign(staffId, leaderId);
    public Result Assign(User staff, User? leader = null) => CurrentState.Assign(staff, leader);

    public Result Reassign(int staffId, int leaderId) => CurrentState.Reassign(staffId, leaderId);
    public Result Reassign(User staff, User? leader = null) => CurrentState.Reassign(staff, leader);

    public Result StartProgress(int staffId) => CurrentState.StartProgress(staffId);
    public Result StartProgress(User? staff = null) => CurrentState.StartProgress(staff);

    public Result HoldForInfo(string reason, int staffId) => CurrentState.HoldForInfo(reason, staffId);
    public Result HoldForInfo(string reason, User? staff = null) => CurrentState.HoldForInfo(reason, staff);

    public Result Escalate(string reason, int staffId) => CurrentState.Escalate(reason, staffId);

    public Result Resolve(int staffId, ResolutionCode resolutionCode, string resolutionNote) =>
        CurrentState.Resolve(staffId, resolutionCode, resolutionNote);

    public Result Resolve(int staffId) => CurrentState.Resolve(staffId);
    public Result Resolve(User? staff = null) => CurrentState.Resolve(staff);

    public Result Close(int userId) => CurrentState.Close(userId);
    public Result Close(Feedback feedback, User? user = null) => CurrentState.Close(feedback, user);
    public Result AutoClose(DateTime? now = null) => CurrentState.AutoClose(now ?? DateTime.UtcNow);

    public Result Reopen(int userId) => CurrentState.Reopen(userId);
    public Result Reopen(string reason, User? user = null) => CurrentState.Reopen(reason, user);

    public Result Reject(string reason, int leaderId) => CurrentState.Reject(reason, leaderId);
    public Result Reject(string reason, User? leader = null) => CurrentState.Reject(reason, leader);

    public void UnassignOnStaffDeactivated(int adminId, DateTime? now = null, ISlaCalculator? slaCalculator = null)
    {
        var timestamp = DateTime.SpecifyKind(now ?? DateTime.UtcNow, DateTimeKind.Utc);
        if (StatusId == TicketStatus.Waiting)
        {
            ResumeSla(timestamp, slaCalculator);
        }

        AssignedToId = null;
        if (StatusId is TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Waiting)
        {
            TransitionTo(new NewState(this), adminId, timestamp);
        }
    }

    public void RenewConcurrencyToken()
    {
        ConcurrencyToken = Guid.NewGuid();
    }
}
