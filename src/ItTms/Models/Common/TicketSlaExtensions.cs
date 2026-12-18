namespace ItTms.Models.Common;

public static class TicketSlaExtensions
{
    public static bool IsSlaPaused(this Ticket ticket) =>
        ticket.StatusId == TicketStatus.Waiting;

    public static bool IsOverdue(this Ticket ticket, DateTime? currentTime = null)
    {
        var now = currentTime ?? DateTime.UtcNow;
        return ticket.DueAt < now &&
               ticket.StatusId != TicketStatus.Waiting &&
               ticket.StatusId != TicketStatus.Resolved &&
               ticket.StatusId != TicketStatus.Closed &&
               ticket.StatusId != TicketStatus.Rejected;
    }

    public static bool IsFirstResponseBreached(this Ticket ticket, DateTime? currentTime = null)
    {
        if (ticket.FirstRespondedAt.HasValue)
            return ticket.FirstRespondedAt.Value > ticket.FirstResponseDueAt;

        if (ticket.StatusId == TicketStatus.Rejected || ticket.StatusId == TicketStatus.Closed)
            return false;

        var now = currentTime ?? DateTime.UtcNow;
        return now > ticket.FirstResponseDueAt;
    }

    public static TimeSpan RemainingTime(this Ticket ticket, DateTime? currentTime = null)
    {
        var now = currentTime ?? DateTime.UtcNow;
        return ticket.DueAt - now;
    }
}
