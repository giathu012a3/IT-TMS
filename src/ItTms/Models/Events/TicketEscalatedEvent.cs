namespace ItTms.Models.Events;

public sealed record TicketEscalatedEvent(
    int TicketId,
    string Reason,
    int EscalatedById,
    DateTime OccurredOn
) : IDomainEvent;
