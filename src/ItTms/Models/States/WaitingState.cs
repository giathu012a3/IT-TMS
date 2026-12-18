namespace ItTms.Models.States;

/// <summary>
/// Trạng thái Chờ phản hồi (StatusId = 4): Đồng hồ SLA tạm dừng khi chờ người dùng bổ sung thông tin.
/// </summary>
public sealed class WaitingState : TicketStateBase
{
    public WaitingState(Ticket ticket) : base(ticket) { }

    public override int StatusId => TicketStatus.Waiting;
    public override string Name => "Waiting";
    public override string DisplayLabel => "Chờ phản hồi";
    public override bool CanComment => true;

    public override Result Assign(User staff, User? leader = null) => Reassign(staff, leader);
    public override Result Assign(int staffId, int leaderId) => Reassign(staffId, leaderId);

    public override Result Reassign(User staff, User? leader = null)
    {
        if (staff == null || staff.Id <= 0)
            return Result.Failure(TicketErrors.InvalidStaff);

        return Reassign(staff.Id, leader?.Id ?? 0);
    }

    public override Result Reassign(int staffId, int leaderId)
    {
        if (staffId <= 0)
            return Result.Failure(TicketErrors.InvalidStaff);

        var now = DateTime.UtcNow;
        Ticket.ResumeSla(now);
        Ticket.AssignedToId = staffId;
        Ticket.TransitionTo(new AssignedState(Ticket), leaderId, now);
        Ticket.AddDomainEvent(new TicketAssignedEvent(Ticket.Id, staffId, leaderId, now));
        return Result.Success();
    }

    public override Result StartProgress(User? staff = null)
    {
        var staffId = staff?.Id ?? Ticket.AssignedToId ?? 0;
        return StartProgress(staffId);
    }

    public override Result StartProgress(int staffId)
    {
        if (Ticket.AssignedToId.HasValue && Ticket.AssignedToId.Value != staffId)
            return Result.Failure(TicketErrors.UnauthorizedStaff);

        var now = DateTime.UtcNow;
        Ticket.ResumeSla(now);
        Ticket.TransitionTo(new InProgressState(Ticket), staffId, now);
        return Result.Success();
    }

    public override Result Escalate(string reason, int staffId)
    {
        if (Ticket.AssignedToId.HasValue && Ticket.AssignedToId.Value != staffId)
            return Result.Failure(TicketErrors.UnauthorizedStaff);

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(TicketErrors.EscalationReasonRequired);

        var now = DateTime.UtcNow;
        var trimmed = reason.Trim();
        Ticket.ResumeSla(now);
        Ticket.IsEscalated = true;
        Ticket.EscalationReason = trimmed;
        Ticket.EscalatedAt = now;
        Ticket.EscalatedById = staffId;
        Ticket.AssignedToId = null;

        Ticket.TransitionTo(new NewState(Ticket), staffId, now);
        Ticket.AddDomainEvent(new TicketEscalatedEvent(Ticket.Id, trimmed, staffId, now));
        return Result.Success();
    }

    public override Result Resolve(int staffId, ResolutionCode resolutionCode, string resolutionNote)
    {
        if (Ticket.AssignedToId.HasValue && Ticket.AssignedToId.Value != staffId)
            return Result.Failure(TicketErrors.UnauthorizedStaff);

        if (!Enum.IsDefined(resolutionCode))
            return Result.Failure(TicketErrors.ResolutionCodeRequired);

        if (string.IsNullOrWhiteSpace(resolutionNote))
            return Result.Failure(TicketErrors.ResolutionNoteRequired);

        var now = DateTime.UtcNow;
        Ticket.ResumeSla(now);
        Ticket.ResolutionCode = resolutionCode;
        Ticket.ResolutionNote = resolutionNote.Trim();
        Ticket.ResolvedAt = now;
        Ticket.TransitionTo(new ResolvedState(Ticket), staffId, now);
        return Result.Success();
    }

    public override Result Resolve(User? staff = null) =>
        Result.Failure(TicketErrors.ResolutionNoteRequired);

    public override Result Resolve(int staffId) =>
        Result.Failure(TicketErrors.ResolutionNoteRequired);
}
