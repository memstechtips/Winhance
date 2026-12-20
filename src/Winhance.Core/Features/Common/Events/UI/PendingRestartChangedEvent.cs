namespace Winhance.Core.Features.Common.Events;

public class PendingRestartChangedEvent : IDomainEvent
{
    public bool IsPending { get; init; }
}
