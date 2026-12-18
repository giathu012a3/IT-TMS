namespace ItTms.Models.States;

/// <summary>
/// Trạng thái Đã giải quyết (StatusId = 5): Chặn bình luận mới, cho phép User nghiệm thu hoặc Auto-Close.
/// </summary>
public sealed class ResolvedState : TicketStateBase
{
    public ResolvedState(Ticket ticket) : base(ticket) { }

    public override int StatusId => TicketStatus.Resolved;
    public override string Name => "Resolved";
    public override string DisplayLabel => "Đã giải quyết";
    public override bool CanComment => false;

    private bool CanCustomerAct(User? user, int userId) =>
        Ticket.CreatorId == userId || user?.Role is UserRole.Leader or UserRole.Admin;

    public override Result Close(Feedback feedback, User? user = null)
    {
        var userId = user?.Id ?? Ticket.CreatorId;
        if (!CanCustomerAct(user, userId))
            return Result.Failure(TicketErrors.UnauthorizedUser);

        if (feedback == null)
            return Result.Failure(TicketErrors.FeedbackRequired);

        var now = DateTime.UtcNow;
        Ticket.Feedback = feedback;
        Ticket.ClosedAt = now;
        Ticket.TransitionTo(new ClosedState(Ticket), userId, now);

        Ticket.AddDomainEvent(new TicketClosedEvent(
            Ticket.Id,
            userId,
            feedback.Rating,
            feedback.Comment,
            now));

        return Result.Success();
    }

    public override Result Close(int userId)
    {
        if (Ticket.CreatorId != userId)
            return Result.Failure(TicketErrors.UnauthorizedUser);

        var now = DateTime.UtcNow;
        Ticket.ClosedAt = now;
        Ticket.TransitionTo(new ClosedState(Ticket), userId, now);

        var rating = Ticket.Feedback?.Rating ?? 5;
        var comment = Ticket.Feedback?.Comment ?? "Xác nhận đóng hoàn tất";
        Ticket.AddDomainEvent(new TicketClosedEvent(
            Ticket.Id,
            userId,
            rating,
            comment,
            now));

        return Result.Success();
    }

    public override Result AutoClose(DateTime now)
    {
        var closeAt = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        Ticket.AutoClosed = true;
        Ticket.ClosedAt = closeAt;
        Ticket.TransitionTo(new ClosedState(Ticket), Ticket.CreatorId, closeAt);

        Ticket.AddDomainEvent(new TicketClosedEvent(
            Ticket.Id,
            Ticket.CreatorId,
            0,
            "Hệ thống tự động đóng sau thời hạn xác nhận",
            closeAt));

        return Result.Success();
    }

    public override Result Reopen(string reason, User? user = null)
    {
        var userId = user?.Id ?? Ticket.CreatorId;
        if (!CanCustomerAct(user, userId))
            return Result.Failure(TicketErrors.UnauthorizedUser);

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(TicketErrors.ReopenReasonRequired);

        return ReopenInternal(userId, DateTime.UtcNow);
    }

    public override Result Reopen(int userId)
    {
        if (Ticket.CreatorId != userId)
            return Result.Failure(TicketErrors.UnauthorizedUser);

        return ReopenInternal(userId, DateTime.UtcNow);
    }

    private Result ReopenInternal(int userId, DateTime now)
    {
        if (Ticket.ResolvedAt.HasValue)
        {
            var sla = BusinessHoursSlaCalculator.Instance;
            var paused = sla.GetBusinessElapsed(Ticket.ResolvedAt.Value, now);
            if (paused > TimeSpan.Zero)
            {
                Ticket.DueAt = sla.AddBusinessTime(Ticket.DueAt, paused);
                Ticket.TotalPausedMinutes += (int)Math.Round(paused.TotalMinutes);
            }
        }

        Ticket.ResolvedAt = null;
        Ticket.ResolutionCode = null;
        Ticket.ResolutionNote = null;

        var hasActiveStaff = Ticket.AssignedToId.HasValue &&
                             (Ticket.AssignedTo == null || Ticket.AssignedTo.IsActive);

        if (hasActiveStaff)
        {
            Ticket.TransitionTo(new InProgressState(Ticket), userId, now);
        }
        else
        {
            Ticket.AssignedToId = null;
            Ticket.TransitionTo(new NewState(Ticket), userId, now);
        }

        return Result.Success();
    }
}
