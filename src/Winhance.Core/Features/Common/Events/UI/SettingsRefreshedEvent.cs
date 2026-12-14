namespace Winhance.Core.Features.Common.Events.UI;

public sealed record SettingsRefreshedEvent(string SectionDisplayName) : IDomainEvent;
