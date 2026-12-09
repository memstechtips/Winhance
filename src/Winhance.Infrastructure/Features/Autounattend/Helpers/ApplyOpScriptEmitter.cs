using System.Text;
using System.Text.RegularExpressions;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Helpers;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Core.Features.WimUtil.Models;
using Winhance.Infrastructure.Features.Common.Services;
using static Winhance.Infrastructure.Features.Autounattend.Helpers.PowerShellScriptUtilities;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Infrastructure.Features.Autounattend.Helpers;

internal sealed record PowerCfgRow(string SubgroupGuid, string SettingGuid, int Ac, int Dc, string Description);

internal sealed record PowerPlanChoice(string Guid, string Name);

internal sealed record EmitResult(
    IReadOnlyDictionary<string, string> SystemPassByFeature,
    IReadOnlyDictionary<string, string> UserPassByFeature,
    IReadOnlyList<PowerCfgRow> PowerRows,
    PowerPlanChoice? PowerPlan,
    IReadOnlyList<string> Warnings,
    string SignInAfterSetup);

// Runs every chosen setting through the SAME resolver + plan builder the live app applies with, then writes one
// PowerShell statement per ApplyOp. The autounattend therefore cannot drift from the apply engine: a new op kind
// shows up here as a warning instead of silently emitting nothing.
internal sealed class ApplyOpScriptEmitter
{
    // Matches .reg section headers like `[HKEY_CURRENT_USER\Software\...]` at the start of a line.
    // Headers are the only syntactic indicator of target hive in a .reg file - comments and REG_SZ
    // values can contain "HKCU" as plain text without affecting import behavior.
    private static readonly Regex s_hkcuHeaderRegex = new(
        @"^\s*\[HKEY_CURRENT_USER\\",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private static readonly Regex s_systemHiveHeaderRegex = new(
        @"^\s*\[(HKEY_LOCAL_MACHINE|HKEY_CLASSES_ROOT|HKEY_USERS|HKEY_CURRENT_CONFIG)\\",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);

    internal static bool MixesHives(string content) =>
        s_hkcuHeaderRegex.IsMatch(content) && s_systemHiveHeaderRegex.IsMatch(content);

    private readonly ILogService _log;
    private readonly IOptionProviderRegistry _optionProviders;
    private readonly ILocalizationService? _localization;

    public ApplyOpScriptEmitter(ILogService log, IOptionProviderRegistry optionProviders, ILocalizationService? localization = null)
    {
        _log = log;
        _optionProviders = optionProviders;
        _localization = localization;
    }

    private string Describe(Setting setting) =>
        _localization?.GetStringOrDefault(setting.Display.Description.Value, setting.Display.Description.Value)
        ?? setting.Display.Description.Value;

    // The name sits in a line comment, where a line break would end the comment early.
    private string NameOf(Setting setting) =>
        _localization.SettingName(setting).ReplaceLineEndings(" ");

    public EmitResult Emit(
        SelectionSet set,
        IReadOnlyDictionary<string, IReadOnlyList<Setting>> byFeature,
        WinBuild build,
        string systemIndent,
        string userIndent,
        string signInIndent = "            ")
    {
        var catalog = byFeature.Values.SelectMany(x => x).ToList();
        var byId = new Dictionary<string, Setting>();
        var featureOf = new Dictionary<string, string>();
        foreach (var (featureId, settings) in byFeature)
        {
            foreach (var setting in settings)
            {
                byId[setting.Id] = setting;
                featureOf[setting.Id] = featureId;
            }
        }

        var features = new Dictionary<string, FeatureText>();
        var featureOrder = new List<string>();
        var rows = new List<PowerCfgRow>();
        var warnings = new List<string>();
        PowerPlanChoice? powerPlan = null;

        FeatureText TextFor(string featureId)
        {
            if (!features.TryGetValue(featureId, out var text))
            {
                text = new FeatureText();
                features[featureId] = text;
                featureOrder.Add(featureId);
            }
            return text;
        }

        foreach (var choice in OrderForApply(set.Settings))
        {
            if (!byId.TryGetValue(SettingIdAliases.Normalize(choice.SettingId), out var setting))
            {
                Warn(warnings, MissingSettingMessage(choice.SettingId));
                continue;
            }

            if (setting.IsAnswerFileOnly)
                continue;

            // The power section creates and activates the plan: the activation effect fits neither registry pass.
            if (setting.Options?.Source == OptionSource.PowerPlans
                && choice.Value is ChoiceValue.Keyed keyed
                && Guid.TryParse(keyed.Key, out var planGuid))
            {
                powerPlan = new PowerPlanChoice(planGuid.ToString("D"), keyed.Label);
                continue;
            }

            if (IsUnselectedAction(setting, choice.Value))
                continue;

            var text = TextFor(featureOf[setting.Id]);

            var ops = OpsFor(setting, choice.Value, catalog, build, _optionProviders);
            if (ops is null)
            {
                Warn(warnings, UnresolvedMessage(setting, choice.Value));
                continue;
            }

            EmitOps(ops, setting, choice.Value, text, systemIndent, userIndent, rows, warnings);
        }

        // Every answer-file setting, chosen or not: the XML writers fall back to the seed state for an
        // unchosen one, and that state's script has to agree with the file.
        var chosenById = new Dictionary<string, ChoiceValue>(StringComparer.Ordinal);
        foreach (var choice in set.Settings)
            chosenById[SettingIdAliases.Normalize(choice.SettingId)] = choice.Value;
        var externalApps = set.ExternalApps
            .Where(a => !WinhancePackageIdentity.IsSelf(a.Id) && !WinhancePackageIdentity.IsSelf(a.WinGetPackageId))
            .ToList();
        var externalAppIds = string.Join(",", externalApps.Select(a => a.Id));
        var installOptions = set.InstallOptions?.For(externalApps.Select(a => a.Id))?.ToArgument() ?? string.Empty;
        var apps = externalApps.Count > 0 || OwnInstaller.From(set).Count > 0 ? AppsToInstall.Some : AppsToInstall.None;
        var signIn = new StringBuilder();
        foreach (var (featureId, settings) in byFeature)
        {
            foreach (var setting in settings.Where(s => s.IsAnswerFileOnly))
            {
                // A card greyed out or hidden by another's choice is not used, so its scripts stay out of the file.
                if ((setting.EnabledWhen ?? setting.VisibleWhen) is { } gate && byId.TryGetValue(gate.OtherId, out var gating)
                    && SelectionSet.ChosenState(gating, chosenById.GetValueOrDefault(gate.OtherId)) is { } gatingState
                    && !gate.States.Contains(gatingState.Label))
                    continue;

                EmitAnswerFileScripts(
                    setting, chosenById.GetValueOrDefault(setting.Id), externalAppIds, installOptions, apps, featureId, TextFor, signIn, systemIndent, userIndent, signInIndent);
            }
        }

        var systemPass = new Dictionary<string, string>();
        var userPass = new Dictionary<string, string>();
        foreach (var featureId in featureOrder)
        {
            var text = features[featureId];

            if (text.Tasks.Count > 0)
                AppendScheduledTaskBatch(text.System, text.Tasks, systemIndent);

            if (text.UserTail.Length > 0)
                text.User.Append(text.UserTail);

            if (text.System.Length > 0)
                systemPass[featureId] = text.System.ToString();
            if (text.User.Length > 0)
                userPass[featureId] = text.User.ToString();
        }

        return new EmitResult(systemPass, userPass, rows, powerPlan, warnings, signIn.ToString());
    }

    // Ops arrive in plan order - the registry/task/powercfg ops per target in Targets order, then the state's
    // Effects in authored order - and the script keeps that order, so a script effect still runs after the
    // registry writes it depends on. ApplyPlan.From only partitions async effects out for the live runner, which
    // is why the raw op list is what gets walked here.
    private void EmitOps(
        IReadOnlyList<ApplyOp> ops,
        Setting setting,
        ChoiceValue choice,
        FeatureText text,
        string systemIndent,
        string userIndent,
        List<PowerCfgRow> rows,
        List<string> warnings)
    {
        var described = Describe(setting);
        var desc = EscapePowerShellString(described)!;
        var logDesc = EscapeForDoubleQuotedString(described);
        var acValues = new Dictionary<PowerCfgTarget, int>();
        var dcValues = new Dictionary<PowerCfgTarget, int>();
        var powerTargets = new List<PowerCfgTarget>();

        foreach (var op in ops)
        {
            switch (op)
            {
                case PowerCfgSetOp pc:
                    if (!powerTargets.Contains(pc.Target))
                        powerTargets.Add(pc.Target);
                    if (pc.Context == PowerContext.DC)
                        dcValues[pc.Target] = pc.Value;
                    else
                        acValues[pc.Target] = pc.Value;
                    break;

                case TaskSetOp t:
                    text.Tasks.Add((t.Target.TaskPath, t.Enabled ? "/Enable" : "/Disable", Describe(setting)));
                    break;

                case SlideshowSetOp s when !LocalPath.IsLocal(s.Folder):
                    Warn(warnings, $"Slideshow folder '{s.Folder}' on '{setting.Id}' skipped: only a folder on this PC is accepted");
                    break;

                case SlideshowSetOp s:
                    // The folder id can only be built on the machine holding the folder, so the script runs there.
                    foreach (var script in setting.CustomStateScripts)
                    {
                        // The script reads interval, shuffle and fit from the registry, so it goes behind their rows.
                        bool user = script.Run == RunContext.User;
                        AppendScript(
                            user ? text.UserTail : text.System,
                            user ? userIndent : systemIndent,
                            setting,
                            // The folder lands inside a single-quoted PowerShell literal.
                            script.Script.Replace("{{value}}", EscapePowerShellString(s.Folder)!),
                            logDesc);
                    }
                    break;

                // The adapters only exist on the new install, so the setting's script finds them there. Addresses are
                // checked by now; a template is user text, so it goes in escaped.
                case DnsSetOp d:
                    var servers = string.Join(", ", d.Servers.Select(server =>
                        $"@{{a='{EscapePowerShellString(server.Address)}'; f={server.DohFlags}; t='{EscapePowerShellString(server.Template) ?? string.Empty}'}}"));
                    foreach (var script in setting.CustomStateScripts)
                        AppendScriptEffect(text, systemIndent, userIndent, setting, script with { Script = script.Script.Replace("{{servers}}", servers) }, logDesc);
                    break;

                case EffectOp { Effect: ScriptEffect s }:
                    // The script arrives ready to run: a state's is baked with its option's variables, and a
                    // custom state's carries none. The live engine runs it verbatim, so no placeholder pass
                    // happens here either.
                    AppendScriptEffect(text, systemIndent, userIndent, setting, s, logDesc);
                    break;

                case EffectOp { Effect: RegContentEffect r }:
                    if (string.IsNullOrEmpty(r.Content))
                        break;
                    // Reject mixed-hive blocks: the emitter routes to a single pass per block, so a block
                    // containing both HKCU and HKLM/HKCR/HKU/HKCC headers would silently lose half its
                    // content under the hive filter below. Authors must split such content into separate
                    // RegContentEffect entries.
                    if (MixesHives(r.Content))
                    {
                        throw new InvalidOperationException(
                            $"RegContentEffect for '{setting.Id}' mixes HKEY_CURRENT_USER and system-hive " +
                            $"section headers in a single block. Split it into one RegContentEffect per hive " +
                            $"so each can be routed to the correct autounattend pass.");
                    }
                    if (s_hkcuHeaderRegex.IsMatch(r.Content))
                        AppendRegContent(text.User, userIndent, setting, r.Content, logDesc);
                    else
                        AppendRegContent(text.System, systemIndent, setting, r.Content, logDesc);
                    break;

                // ApplyPlanBuilder.BuildAction turns an Action's RegistryWriteEffects into RegistryWriteOps, so
                // this arm only fires for one sitting in a STATE's Effects.
                case EffectOp { Effect: RegistryWriteEffect rw }:
                    AppendRegistry(
                        text,
                        systemIndent,
                        userIndent,
                        rw.Path,
                        new RegistryWriteOp(new RegTarget(rw.ValueName, new[] { rw.Path }, rw.ValueName, rw.Kind), rw.Path, rw.Value),
                        desc);
                    break;

                // Live-only: the state's registry write is what persists it, and setup has no session to apply it to.
                case EffectOp { Effect: SystemParameterEffect }:
                    break;

                case EffectOp fx:
                    Warn(warnings, $"Effect {fx.Effect.GetType().Name} on '{setting.Id}' has no PowerShell emission");
                    break;

                default:
                    if (RegistryPathOf(op) is { } path)
                        AppendRegistry(text, systemIndent, userIndent, path, op, desc);
                    else
                        Warn(warnings, $"ApplyOp {op.GetType().Name} on '{setting.Id}' has no PowerShell emission");
                    break;
            }
        }

        foreach (var target in powerTargets)
        {
            if (!acValues.TryGetValue(target, out var ac))
                continue;
            int dc = dcValues.TryGetValue(target, out var dcValue) ? dcValue : ac;

            // The resolver takes display units, so a slider value went system -> display (integer division) -> system
            // on the way here; a machine-read 90 s would come back as 60. The choice still holds the exact system
            // value, and powercfg wants system units, so the row takes it from the choice.
            switch (choice)
            {
                case ChoiceValue.Number n: ac = n.Value; dc = n.Value; break;
                case ChoiceValue.AcDcNumber acdc: ac = acdc.Ac; dc = acdc.Dc; break;
            }

            rows.Add(new PowerCfgRow(target.SubgroupGuid, target.SettingGuid, ac, dc, Describe(setting)));
        }
    }

    private static void AppendRegistry(FeatureText text, string systemIndent, string userIndent, string path, ApplyOp op, string desc)
    {
        if (path.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase))
            AppendRegistryOp(text.User, userIndent, op, desc);
        // A write under a service the new PC does not have would create a key for a service that cannot run.
        else if (ServiceStartControl.ServiceNameOf(path) is { } service)
            AppendServiceOp(text.System, systemIndent, path, service, op, desc);
        else
            AppendRegistryOp(text.System, systemIndent, op, desc);
    }

    private static void AppendServiceOp(StringBuilder sb, string indent, string path, string service, ApplyOp op, string desc)
    {
        sb.AppendLine($"{indent}if (Test-Path '{EscapedPath(path)}') {{");
        AppendRegistryOp(sb, indent + "    ", op, desc);
        if (op is RegistryWriteOp or RegistryDeleteOp)
        {
            sb.AppendLine($"{indent}}} else {{");
            sb.AppendLine($"{indent}    Write-Log '{desc} | skipped, this PC has no {EscapePowerShellString(service)} service' \"INFO\"");
        }
        sb.AppendLine($"{indent}}}");
    }

    private void EmitAnswerFileScripts(
        Setting setting,
        ChoiceValue? value,
        string externalAppIds,
        string installOptions,
        AppsToInstall apps,
        string featureId,
        Func<string, FeatureText> textFor,
        StringBuilder signIn,
        string systemIndent,
        string userIndent,
        string signInIndent)
    {
        // A text box or option list has no state to carry an effect: its scripts run only when the box holds text, or
        // an option is picked, which fills {{value}}.
        IEnumerable<ScriptEffect>? effects;
        string? entered = null;
        if (setting.Control == ControlKind.TextBox)
        {
            entered = value is ChoiceValue.Text typed ? typed.Value : setting.TextBox!.Default;
            effects = string.IsNullOrEmpty(entered) ? null : setting.CustomStateScripts;
        }
        else if (setting.Control == ControlKind.KeyedSelection)
        {
            entered = (value as ChoiceValue.Keyed)?.Key;
            effects = string.IsNullOrEmpty(entered) ? null : setting.CustomStateScripts;
        }
        else
        {
            effects = SelectionSet.ChosenState(setting, value)?.Effects.OfType<ScriptEffect>();
        }

        var scripts = effects?
            .Where(script => script.When == AppsToInstall.Either || script.When == apps)
            .ToList();
        if (scripts is not { Count: > 0 })
            return;

        var text = textFor(featureId);
        var logDesc = EscapeForDoubleQuotedString(Describe(setting));
        // The ids and the typed text land inside single-quoted PowerShell literals; the options are base64.
        var ids = EscapePowerShellString(externalAppIds)!;
        var typedText = EscapePowerShellString(entered) ?? string.Empty;
        foreach (var script in scripts)
        {
            var filled = script with { Script = script.Script.Replace("{{external-app-ids}}", ids).Replace("{{install-options}}", installOptions).Replace("{{value}}", typedText) };
            if (filled.Run == RunContext.SignInAfterSetup)
                AppendScript(signIn, signInIndent, setting, filled.Script, logDesc, filled.LogsOwnOutcome);
            else
                AppendScriptEffect(text, systemIndent, userIndent, setting, filled, logDesc);
        }
    }

    private void AppendScriptEffect(
        FeatureText text, string systemIndent, string userIndent, Setting setting, ScriptEffect script, string desc)
    {
        if (script.Run == RunContext.User)
            AppendScript(text.User, userIndent, setting, script.Script, desc, script.LogsOwnOutcome);
        else
            AppendScript(text.System, systemIndent, setting, script.Script, desc, script.LogsOwnOutcome);
    }

    private static string? RegistryPathOf(ApplyOp op) => op switch
    {
        RegistryWriteOp w => w.Path,
        RegistryDeleteOp d => d.Path,
        RegistryEnsureKeyOp e => e.Path,
        RegistryUnlockKeyOp u => u.Path,
        RegistryLockKeyOp l => l.Path,
        RegistryBitSetOp b => b.Path,
        RegistryByteSetOp y => y.Path,
        RegistryStringFlagSetOp f => f.Path,
        RegistryListItemSetOp i => i.Path,
        RegistryCompositeSetOp c => c.Path,
        RegistryPerSubkeyWriteOp p => p.ParentPath,
        RegistryPerSubkeyDeleteOp p => p.ParentPath,
        _ => null,
    };

    private static void AppendRegistryOp(StringBuilder sb, string indent, ApplyOp op, string desc)
    {
        switch (op)
        {
            // A value-less RegTarget controls KEY existence. An empty-string payload additionally writes the
            // key's (Default) value, which is how a shell-extension CLSID block is spelled.
            case RegistryWriteOp keyOp when string.IsNullOrEmpty(keyOp.Target.ValueName):
                sb.AppendLine($"{indent}New-RegistryKey -Path '{EscapedPath(keyOp.Path)}' -Description '{desc}'");
                if (keyOp.Value is string keyDefault && keyDefault.Length == 0)
                    sb.AppendLine($"{indent}Set-RegistryValue -Path '{EscapedPath(keyOp.Path)}' -Name '(Default)' -Type 'String' -Value '' -Description '{desc}'");
                break;

            case RegistryWriteOp emptyOp when emptyOp.Value is string empty && empty.Length == 0:
                sb.AppendLine($"{indent}Set-RegistryValue -Path '{EscapedPath(emptyOp.Path)}' -Name '{EscapedName(emptyOp.Target)}' -Type 'String' -Value '' -Description '{desc}'");
                break;

            case RegistryWriteOp w:
                sb.AppendLine($"{indent}Set-RegistryValue -Path '{EscapedPath(w.Path)}' -Name '{EscapedName(w.Target)}' -Type '{ConvertToRegistryType(w.Target.Type)}' -Value {FormatValueForPowerShell(w.Value, w.Target.Type)} -Description '{desc}'");
                break;

            case RegistryDeleteOp deleteKey when string.IsNullOrEmpty(deleteKey.Target.ValueName):
                sb.AppendLine($"{indent}Remove-RegistryKey -Path '{EscapedPath(deleteKey.Path)}' -Description '{desc}'");
                break;

            case RegistryDeleteOp d:
                sb.AppendLine($"{indent}Remove-RegistryValue -Path '{EscapedPath(d.Path)}' -Name '{EscapedName(d.Target)}' -Description '{desc}'");
                break;

            case RegistryEnsureKeyOp e:
                sb.AppendLine($"{indent}New-RegistryKey -Path '{EscapedPath(e.Path)}' -Description '{desc}'");
                break;

            case RegistryUnlockKeyOp u:
                sb.AppendLine($"{indent}Unlock-RegistryKey -Path '{EscapedPath(u.Path)}' -Description '{desc}'");
                break;

            case RegistryLockKeyOp l:
                sb.AppendLine($"{indent}Lock-RegistryKey -Path '{EscapedPath(l.Path)}' -Description '{desc}'");
                break;

            case RegistryBitSetOp b:
                sb.AppendLine($"{indent}Set-BinaryBit -Path '{EscapedPath(b.Path)}' -Name '{EscapedName(b.Target)}' -ByteIndex {b.ByteIndex} -BitMask 0x{b.BitMask:X2} -SetBit ${b.Set} -Description '{desc}'");
                break;

            case RegistryByteSetOp y:
                sb.AppendLine($"{indent}Set-BinaryByte -Path '{EscapedPath(y.Path)}' -Name '{EscapedName(y.Target)}' -ByteIndex {y.ByteIndex} -ByteValue 0x{y.Value:X2} -Description '{desc}'");
                break;

            case RegistryStringFlagSetOp f:
                sb.AppendLine($"{indent}Set-RegistryStringFlag -Path '{EscapedPath(f.Path)}' -Name '{EscapedName(f.Target)}' -FlagMask {f.FlagMask} -AbsentBase {f.AbsentBase} -Set ${f.Set} -Description '{desc}'");
                break;

            case RegistryListItemSetOp i:
                sb.AppendLine($"{indent}Set-RegistryListItem -Path '{EscapedPath(i.Path)}' -Name '{EscapedName(i.Target)}' -Prefix '{EscapePowerShellString(i.Prefix)}' -Item '{EscapePowerShellString(i.Item)}' -Present ${i.Present} -Description '{desc}'");
                break;

            case RegistryCompositeSetOp c:
                sb.AppendLine(c.SubValue is null
                    ? $"{indent}Set-RegistryCompositeValue -Path '{EscapedPath(c.Path)}' -Name '{EscapedName(c.Target)}' -Key '{EscapePowerShellString(c.CompositeKey)}' -Remove -Description '{desc}'"
                    : $"{indent}Set-RegistryCompositeValue -Path '{EscapedPath(c.Path)}' -Name '{EscapedName(c.Target)}' -Key '{EscapePowerShellString(c.CompositeKey)}' -SubValue '{EscapePowerShellString(c.SubValue)}' -Description '{desc}'");
                break;

            // Enumeration is deferred to install time. ApplyPlanBuilder never routes a bit/byte/composite target
            // through the per-subkey ops, so the plain value write is the only shape reachable inside the loop.
            case RegistryPerSubkeyWriteOp subkeyWrite:
                sb.AppendLine($"{indent}Get-ChildItem -Path '{EscapedPath(subkeyWrite.ParentPath)}' -ErrorAction SilentlyContinue | ForEach-Object {{");
                sb.AppendLine($"{indent}    Set-RegistryValue -Path $_.PSPath -Name '{EscapedName(subkeyWrite.Target)}' -Type '{ConvertToRegistryType(subkeyWrite.Target.Type)}' -Value {FormatValueForPowerShell(subkeyWrite.Value, subkeyWrite.Target.Type)} -Description '{desc}'");
                sb.AppendLine($"{indent}}}");
                break;

            case RegistryPerSubkeyDeleteOp subkeyDelete:
                sb.AppendLine($"{indent}Get-ChildItem -Path '{EscapedPath(subkeyDelete.ParentPath)}' -ErrorAction SilentlyContinue | ForEach-Object {{");
                sb.AppendLine($"{indent}    Remove-RegistryValue -Path $_.PSPath -Name '{EscapedName(subkeyDelete.Target)}' -Description '{desc}'");
                sb.AppendLine($"{indent}}}");
                break;
        }
    }

    private void AppendScript(StringBuilder sb, string indent, Setting setting, string script, string desc, bool logsOwnOutcome = false)
    {
        if (string.IsNullOrEmpty(script))
            return;

        sb.AppendLine();
        sb.AppendLine($"{indent}# PowerShell script for: {NameOf(setting)}");
        sb.AppendLine($"{indent}try {{");
        AppendScriptBody(sb, indent, script);
        if (!logsOwnOutcome)
            sb.AppendLine($"{indent}    Write-Log \"{desc}\" \"SUCCESS\"");
        sb.AppendLine($"{indent}}} catch {{");
        sb.AppendLine($"{indent}    Write-Log \"Failed: {desc} - $($_.Exception.Message)\" \"ERROR\"");
        sb.AppendLine($"{indent}}}");
        sb.AppendLine();
    }

    // A here-string is literal: PowerShell only ends one on a line whose FIRST character is the terminator,
    // so neither its body nor its '@ may be re-indented. Indenting the terminator swallows the rest of the file.
    private static void AppendScriptBody(StringBuilder sb, string indent, string script)
    {
        string? terminator = null;
        foreach (var line in script.Split('\n'))
        {
            var trimmedLine = line.Trim();
            if (terminator is not null)
            {
                if (trimmedLine == terminator)
                {
                    sb.AppendLine(terminator);
                    terminator = null;
                }
                else
                {
                    sb.AppendLine(line.TrimEnd('\r'));
                }

                continue;
            }

            if (string.IsNullOrEmpty(trimmedLine))
                continue;

            sb.AppendLine($"{indent}    {trimmedLine}");
            if (trimmedLine.EndsWith("@'", StringComparison.Ordinal))
                terminator = "'@";
            else if (trimmedLine.EndsWith("@\"", StringComparison.Ordinal))
                terminator = "\"@";
        }
    }

    private static void AppendRegContent(StringBuilder sb, string indent, Setting setting, string content, string desc)
    {
        var varName = SanitizeVariableName(setting.Id);

        sb.AppendLine($"{indent}try {{");
        sb.AppendLine($"{indent}    $regContent_{varName} = @'");
        sb.AppendLine(content);
        sb.AppendLine("'@");
        sb.AppendLine($"{indent}    $tempRegFile = Join-Path $env:TEMP \"winhance_{setting.Id}_$((Get-Date).Ticks).reg\"");
        sb.AppendLine($"{indent}    $regContent_{varName} | Out-File -FilePath $tempRegFile -Encoding Unicode -Force");
        sb.AppendLine($"{indent}    reg import \"$tempRegFile\" 2>&1 | Out-Null");
        sb.AppendLine($"{indent}    if ($LASTEXITCODE -eq 0) {{");
        sb.AppendLine($"{indent}        Write-Log \"{desc}\" \"SUCCESS\"");
        sb.AppendLine($"{indent}    }} else {{");
        sb.AppendLine($"{indent}        Write-Log \"Failed to import registry content for {desc}\" \"ERROR\"");
        sb.AppendLine($"{indent}    }}");
        sb.AppendLine($"{indent}    Remove-Item $tempRegFile -Force -ErrorAction SilentlyContinue");
        sb.AppendLine($"{indent}}} catch {{");
        sb.AppendLine($"{indent}    Write-Log \"Error processing registry content for {desc}: $($_.Exception.Message)\" \"ERROR\"");
        sb.AppendLine($"{indent}}}");
        sb.AppendLine();
    }

    private static void AppendScheduledTaskBatch(StringBuilder sb, List<(string TaskName, string Action, string Description)> tasks, string indent)
    {
        sb.AppendLine();
        sb.AppendLine($"{indent}$scheduledTasks = @(");

        for (int i = 0; i < tasks.Count; i++)
        {
            var (taskName, action, description) = tasks[i];
            var escapedTaskName = EscapeForDoubleQuotedString(taskName);
            var escapedDescription = EscapeForDoubleQuotedString(description);
            var comma = i < tasks.Count - 1 ? "," : "";

            sb.AppendLine($"{indent}    @{{ TN=\"{escapedTaskName}\"; Action=\"{action}\"; Desc=\"{escapedDescription}\" }}{comma}");
        }

        sb.AppendLine($"{indent})");
        sb.AppendLine();
        sb.AppendLine($"{indent}Write-Log \"Applying scheduled task settings...\" \"INFO\"");
        sb.AppendLine($"{indent}$processedCount = 0");
        sb.AppendLine($"{indent}foreach ($task in $scheduledTasks) {{");
        sb.AppendLine($"{indent}    try {{");
        // The file may be built on a PC with tasks this Windows build no longer ships.
        sb.AppendLine($"{indent}        $null = & cmd.exe /c \"schtasks /Query /TN `\"$($task.TN)`\"\" 2>&1");
        sb.AppendLine($"{indent}        if ($LASTEXITCODE -ne 0) {{");
        sb.AppendLine($"{indent}            Write-Log \"$($task.Desc) | skipped, this PC has no $($task.TN) task\" \"INFO\"");
        sb.AppendLine($"{indent}            continue");
        sb.AppendLine($"{indent}        }}");
        sb.AppendLine($"{indent}        $result = & cmd.exe /c \"schtasks /Change /TN `\"$($task.TN)`\" $($task.Action)\" 2>&1");
        sb.AppendLine($"{indent}        if ($LASTEXITCODE -eq 0) {{");
        sb.AppendLine($"{indent}            Write-Log \"$($task.Desc)\" \"SUCCESS\"");
        sb.AppendLine($"{indent}            $processedCount++");
        sb.AppendLine($"{indent}        }} else {{");
        sb.AppendLine($"{indent}            Write-Log \"Task command failed for: $($task.Desc)\" \"WARNING\"");
        sb.AppendLine($"{indent}        }}");
        sb.AppendLine($"{indent}    }} catch {{");
        sb.AppendLine($"{indent}        Write-Log \"Failed to process task: $($task.Desc) - $($_.Exception.Message)\" \"ERROR\"");
        sb.AppendLine($"{indent}    }}");
        sb.AppendLine($"{indent}}}");
        sb.AppendLine($"{indent}Write-Log \"Processed $processedCount scheduled task settings\" \"SUCCESS\"");
        sb.AppendLine();
    }

    internal static string MissingSettingMessage(string settingId) => $"Could not find catalog Setting for: {settingId}";

    internal static string UnresolvedMessage(Setting setting, ChoiceValue value) =>
        $"Setting '{setting.Id}' with value {value} did not resolve to an apply plan";

    // region-system-locale resets Nls\CodePage to legacy ANSI/OEM/MAC values, so region-unicode-utf8 (65001)
    // must always apply after it regardless of selection order.
    internal static IEnumerable<SettingChoice> OrderForApply(IEnumerable<SettingChoice> settings) =>
        settings
            .Select((choice, index) => (choice, index, rank: SettingIdAliases.Normalize(choice.SettingId) == "region-unicode-utf8" ? 1 : 0))
            .OrderBy(x => x.rank)
            .ThenBy(x => x.index)
            .Select(x => x.choice);

    // An Action expresses no "disabled" semantic, so an unselected one emits nothing at all.
    internal static bool IsUnselectedAction(Setting setting, ChoiceValue value) =>
        value is ChoiceValue.Toggle { On: false } && setting.Control == ControlKind.Action;

    // The one plan builder behind the live apply, the answer file's script and the offline image.
    internal static IReadOnlyList<ApplyOp>? OpsFor(
        Setting setting, ChoiceValue value, IReadOnlyList<Setting> catalog, WinBuild build, IOptionProviderRegistry optionProviders)
    {
        var (enable, argument) = ResolverArguments(value);
        return ApplyRequestResolver.Resolve(setting.Id, enable, argument, resetToDefault: false, catalog, build, optionProviders)
            ?? DetectorStateOps(setting, value, build);
    }

    internal static (bool Enable, object? Value) ResolverArguments(ChoiceValue value)
    {
        switch (value)
        {
            case ChoiceValue.Toggle t:
                return (t.On, null);
            case ChoiceValue.CheckBox c:
                return (c.Checked, null);
            case ChoiceValue.Option o:
                return (true, o.Index);
            case ChoiceValue.Keyed k:
                return (true, k.Key);
            case ChoiceValue.AcDcOption a:
                return (true, (a.AcIndex, a.DcIndex));
            case ChoiceValue.CustomValues c:
                return (true, new Dictionary<string, object>(c.Values));
            case ChoiceValue.Number or ChoiceValue.AcDcNumber:
                return (true, value);
            case ChoiceValue.Text text:
                return (true, text.Value);
            default:
                return (true, null);
        }
    }

    // A custom-detector setting with bare states (updates-policy-mode) is special-handled in the live app, so the
    // resolver declines it; that handler's registry half is ApplyPlanBuilder.Build on the chosen state, which is
    // what the autounattend writes too. Its service/task/DLL half is the script builder's Update hardening block.
    internal static IReadOnlyList<ApplyOp>? DetectorStateOps(Setting setting, ChoiceValue value, WinBuild build)
    {
        if (setting.Detector is null) return null;
        LocKey? label = value switch
        {
            ChoiceValue.Option o when o.Index >= 0 && o.Index < setting.States.Count => setting.States[o.Index].Label,
            ChoiceValue.Toggle t => TwoState.Label(ControlKind.Toggle, t.On),
            ChoiceValue.CheckBox c => TwoState.Label(setting.Control, c.Checked),
            _ => null,
        };
        return label is { } stateLabel && setting.States.Any(st => st.Label == stateLabel)
            ? ApplyPlanBuilder.Build(setting, stateLabel, build)
            : null;
    }

    private static string EscapedPath(string path) => EscapePowerShellString(ConvertRegistryPath(path))!;

    private static string EscapedName(RegTarget target) => EscapePowerShellString(target.ValueName) ?? string.Empty;

    private void Warn(List<string> warnings, string message)
    {
        warnings.Add(message);
        _log.Log(LogLevel.Warning, message);
    }

    private sealed class FeatureText
    {
        public StringBuilder System { get; } = new();

        public StringBuilder User { get; } = new();

        public StringBuilder UserTail { get; } = new();

        public List<(string TaskName, string Action, string Description)> Tasks { get; } = new();
    }
}
