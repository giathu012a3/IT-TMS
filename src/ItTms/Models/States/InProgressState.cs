namespace ItTms.Models.States;

/// <summary>
/// Trạng thái Đang xử lý (StatusId = 3): Kỹ thuật viên đang thực hiện sửa chữa, khắc phục.
/// </summary>
public sealed class InProgressState : TicketStateBase
{
    public InProgressState(Ticket ticket) : base(ticket) { }

    public override int StatusId => TicketStatus.InProgress;
    public override string Name => "InProgress";
    public override string DisplayLabel => "Đang xử lý";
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

        Ticket.AssignedToId = staffId;
        Ticket.TransitionTo(new AssignedState(Ticket), leaderId);
        Ticket.AddDomainEvent(new TicketAssignedEvent(Ticket.Id, staffId, leaderId, DateTime.UtcNow));
        return Result.Success();
    }

    public override Result HoldForInfo(string reason, User? staff = null)
    {
        var staffId = staff?.Id ?? Ticket.AssignedToId ?? 0;
        return HoldForInfo(reason, staffId);
    }

    public override Result HoldForInfo(string reason, int staffId)
    {
        if (Ticket.AssignedToId.HasValue && Ticket.AssignedToId.Value != staffId)
            return Result.Failure(TicketErrors.UnauthorizedStaff);

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(TicketErrors.HoldReasonRequired);

        var now = DateTime.UtcNow;
        Ticket.RecordFirstResponse(now);
        Ticket.PauseSla(now);
        Ticket.TransitionTo(new WaitingState(Ticket), staffId, now);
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
        Ticket.RecordFirstResponse(now);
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
        Ticket.RecordFirstResponse(now);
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

    public override Result Reject(string reason, User? leader = null) =>
        Result.Failure(TicketErrors.CannotRejectInProgress);

    public override Result Reject(string reason, int leaderId) =>
        Result.Failure(TicketErrors.CannotRejectInProgress);
}
