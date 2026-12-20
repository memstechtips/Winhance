using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Core.Features.Common.Interfaces;

public interface IApplicationModeService
{
    WinhanceMode CurrentMode { get; }

    BuilderTarget CurrentBuilderTarget { get; }

    event EventHandler? ModeChanged;

    event EventHandler<string>? BuilderStateChanged;

    event EventHandler<ConfigReviewDiff>? ReviewDecisionChanged;

    // Pending and accepted changes project the file's state. Rejection keeps the live value.
    ConfigurationItem? PendingReviewItem(string settingId);

    // The caller seeds the UI from current system state; no system writes occur in Builder mode.
    void EnterBuilderMode(BuilderTarget target);

    // Authored UI state is preserved; only card visibility and the Save output change.
    void SetBuilderTarget(BuilderTarget target);

    // Config Review has its own exit path (IConfigReviewModeService.ExitReviewMode).
    void EnterNormalMode();

    void RecordBuilderEdit(SettingChoice edit);

    // Cleared when entering Builder, returning to Normal, or exiting Review.
    IReadOnlyCollection<SettingChoice> GetBuilderEdits();

    // What a setting ViewModel re-reads to show authored values after its card was rebuilt from live state (a
    // filter or language change rebuilds every card), so it MUST answer from the same store Save writes.
    SettingChoice? GetBuilderEdit(string settingId);

    // True unless the user has taken the setting out of the file being authored.
    bool IsIncluded(string settingId);

    // Both directions mark the session dirty.
    void SetIncluded(string settingId, bool included);

    // Separate from RecordBuilderEdit on purpose: an input shape with no serializable ChoiceValue is still
    // authored work the user would lose on a mode switch.
    void MarkBuilderDirty();

    // This - not GetBuilderEdits - is the gate for "discard unsaved progress?" prompts.
    bool HasBuilderChanges { get; }
}
