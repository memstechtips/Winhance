using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.TechnicalDetails;
using Winhance.UI.Features.Common.Interfaces;

namespace Winhance.UI.Features.Optimize.ViewModels;

// Marshals the build onto the UI thread; the documentation rules live in TechnicalDetailsBuilder, which is pure and unit-tested.
internal sealed partial class TechnicalDetailsManager
{
    private readonly Func<string> _getSettingId;
    private readonly Action<OptionMatrix?> _setMatrix;
    private readonly ILogService _logService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IRegeditLauncher? _regeditLauncher;
    private readonly ILocalizationService _localizationService;
    private readonly WinBuild _build;
    private readonly Func<string, bool>? _isRelatedInScope;

    public TechnicalDetailsManager(
        Func<string> getSettingId,
        Action<OptionMatrix?> setMatrix,
        ILogService logService,
        IDispatcherService dispatcherService,
        IRegeditLauncher? regeditLauncher,
        ILocalizationService localizationService,
        WinBuild build,
        Func<string, bool>? isRelatedInScope = null)
    {
        _getSettingId = getSettingId;
        _setMatrix = setMatrix;
        _logService = logService;
        _dispatcherService = dispatcherService;
        _regeditLauncher = regeditLauncher;
        _localizationService = localizationService;
        _build = build;
        _isRelatedInScope = isRelatedInScope;
    }

    public void Update(Setting? setting, SettingStateSnapshot snapshot)
    {
        _dispatcherService.RunOnUIThread(DispatcherQueuePriority.Low, () =>
        {
            try
            {
                var matrix = TechnicalDetailsBuilder.Build(setting, snapshot, _localizationService, _build, _isRelatedInScope);
                _setMatrix(matrix);
            }
            catch (Exception ex)
            {
                _logService.Log(LogLevel.Error,
                    $"Build failed for '{_getSettingId()}': {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        });
    }

    [RelayCommand]
    private void OpenRegedit(string? path)
    {
        if (!string.IsNullOrEmpty(path))
            _regeditLauncher?.OpenAtPath(path);
    }
}
