using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Models;

public sealed record SettingDependencyConflict(
    string OtherSettingId,
    LocKey RequiredState,
    bool IsDependentSide);
