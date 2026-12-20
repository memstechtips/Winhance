namespace Winhance.Core.Features.Common.Events.Settings;

public sealed record SettingAppliedEvent(string SettingId, bool IsEnabled, object? Value = null) : IDomainEvent;
