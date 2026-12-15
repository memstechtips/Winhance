using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;

namespace Winhance.Core.Features.Common.Interfaces;

public interface ISettingDependencyService
{
    bool HasRequiresInvolvement(string settingId);
    bool AreRelated(string firstSettingId, string secondSettingId);
    Task<SettingDependencyConflict?> GetConflictAsync(string settingId, LocKey? knownState = null, CatalogScope scope = default);
}
