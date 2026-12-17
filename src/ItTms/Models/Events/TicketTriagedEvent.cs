namespace ItTms.Models.Events;

public sealed record TicketTriagedEvent(
    int TicketId,
    TicketType Type,
    TicketCategory Category,
    TicketPriority OldPriority,
    TicketPriority NewPriority,
    int LeaderId,
    DateTime OccurredOn
) : IDomainEvent;
