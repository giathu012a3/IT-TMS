namespace ItTms.Models.States;

/// <summary>
/// Trạng thái Đã phân công (StatusId = 2): Ticket đã được giao cho kỹ thuật viên.
/// </summary>
public sealed class AssignedState : TicketStateBase
{
    public AssignedState(Ticket ticket) : base(ticket) { }

    public override int StatusId => TicketStatus.Assigned;
    public override string Name => "Assigned";
    public override string DisplayLabel => "Đã phân công";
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
        Ticket.UpdatedAt = DateTime.UtcNow;
        Ticket.RenewConcurrencyToken();

        Ticket.AddDomainEvent(new TicketAssignedEvent(Ticket.Id, staffId, leaderId, DateTime.UtcNow));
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
        Ticket.RecordFirstResponse(now);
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
}
