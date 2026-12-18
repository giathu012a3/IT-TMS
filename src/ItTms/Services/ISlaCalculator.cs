namespace ItTms.Services;

public interface ISlaCalculator
{
    TicketPriority CalculatePriority(TicketType type, TicketImpact impact, TicketUrgency urgency);
    (TimeSpan FirstResponse, TimeSpan Resolution) GetSlaTargets(TicketPriority priority);
    (TimeSpan FirstResponse, TimeSpan Resolution) GetSlaTargets(TicketType type, TicketPriority priority);
    DateTime AddBusinessTime(DateTime utcStart, TimeSpan duration);
    TimeSpan GetBusinessElapsed(DateTime utcStart, DateTime utcEnd);
}
