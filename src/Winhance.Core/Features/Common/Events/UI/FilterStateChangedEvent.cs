namespace Winhance.Core.Features.Common.Events.UI;

public sealed record FilterStateChangedEvent(bool IsFilterEnabled) : IDomainEvent;
