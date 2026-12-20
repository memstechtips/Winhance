using System.CommandLine;
using System.CommandLine.Parsing;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Services;

namespace Winhance.UI.Helpers;

public enum AppUpdateCheckLaunch
{
    Scheduled,
    Manual,
    Install,
}

public sealed record LaunchOptions(IReadOnlyList<string> InstallApps, string? InstallFolder, string? ConfigFile)
{
    public static LaunchOptions None { get; } = new([], null, null);

    public bool RefreshTrayIcons { get; init; }

    public bool StartInTray { get; init; }

    public bool Diagnostics { get; init; }

    // Opens the window and closes it the way its X does, so the daily support dialog shows. The tray host passes it
    // when its Exit item is chosen and that dialog is due.
    public bool ExitFromTray { get; init; }

    // Re-remove the kept apps Windows put back. On its own it is a job with no window and no instance key; with --tray or
    // --reapply-profile it runs inside that launch.
    public bool Maintain { get; init; }

    public bool MaintainsAlone => Maintain && !StartInTray && !RunsInBackground;

    public string? Profile { get; init; }

    public bool ReapplyProfile { get; init; }

    public bool SwitchesProfile => Profile is not null || ReapplyProfile;

    public AppUpdateCheckLaunch? CheckAppUpdates { get; init; }

    // A job done hidden, after which the process leaves.
    public bool RunsInBackground => SwitchesProfile || CheckAppUpdates is not null;

    public bool StartsHidden => StartInTray || RunsInBackground;

    public bool Headless { get; init; }

    public string? GenerateAutounattend { get; init; }

    public string? AutounattendConfig { get; init; }

    public IReadOnlyList<string> SystemScripts { get; init; } = [];

    public IReadOnlyList<string> UserScripts { get; init; } = [];

    public IReadOnlyList<string> SettingOverrides { get; init; } = [];

    public int? TargetBuild { get; init; }

    public bool Validate { get; init; }

    public bool RunsHeadlessCli => GenerateAutounattend is not null || (Headless && ConfigFile is not null);

    // --tray on its own starts the light tray host instead of the app.
    public bool RunsTrayHost => StartInTray && !RunsInBackground && !InstallsApps && ConfigFile is null && !Headless && GenerateAutounattend is null && AutounattendConfig is null;

    public InstallOptionsStore? InstallOptions { get; init; }

    public bool InstallsApps => InstallApps.Count > 0 || InstallFolder is not null;
}

// Each flag Winhance accepts is one option here; add one only when something starts Winhance with it.
internal static class LaunchCommandLine
{
    private static readonly Option<string?> InstallApps = new("--install-apps")
    {
        Description = "External Apps ids to install, comma-separated.",
    };

    private static readonly Option<bool> RefreshTrayIcons = new("--refresh-tray-icons")
    {
        Description = "Show newly registered Windows 11 tray icons after the answer file installs apps.",
    };

    private static readonly Option<string?> InstallFolder = new("--install-folder")
    {
        Description = "A folder of staged installers to run after the apps.",
    };

    private static readonly Option<string?> InstallOptionsArgument = new("--install-options")
    {
        Description = "How to install those apps, as the answer file wrote it.",
    };

    private static readonly Option<string?> ConfigFile = new("--config")
    {
        Description = "A saved .winhance config to apply.",
    };

    private static readonly Option<bool> Tray = new(SignInTask.TrayFlag)
    {
        Description = "Wait in the system tray. The sign-in task passes it. With a background job, wait there once it is done.",
    };

    private static readonly Option<bool> Diagnostics = new("--diag")
    {
        Description = "Log memory, CPU time and live-object counts on every navigation, mode change and minute. For performance hunting.",
    };

    private static readonly Option<bool> ExitFromTray = new(TrayController.ExitFlag)
    {
        Description = "Open the window and close it as its X does, showing the support dialog when it is due. The tray host passes it.",
    };

    private static readonly Option<bool> Maintain = new(SignInTask.MaintainFlag)
    {
        Description = "Remove the kept apps that Windows put back. On its own: no window, then exit. With --tray or --reapply-profile it runs first. The sign-in task passes it.",
    };

    private static readonly Option<string?> SwitchProfile = new(TrayController.ProfileFlag)
    {
        Description = "Switch to this saved profile in the background, then exit unless --tray is also given.",
    };

    private static readonly Option<bool> Reapply = new(SignInTask.ReapplyFlag)
    {
        Description = "Re-apply the active profile in the background, then exit. The re-apply sign-in task passes it.",
    };

    private static readonly Option<AppUpdateCheckLaunch?> CheckAppUpdates = new(TrayController.CheckAppUpdatesFlag)
    {
        Description = "Check for app updates in the background, then exit unless --tray is also given. The tray passes it.",
    };

    private static readonly Option<bool> Headless = new("--headless")
    {
        Description = "Apply --config headlessly with no GUI window, then exit.",
    };

    private static readonly Option<string?> GenerateAutounattend = new("--generate-autounattend")
    {
        Description = "Generate an autounattend.xml file at this path headlessly, then exit.",
    };

    private static readonly Option<string?> AutounattendConfig = new("--autounattend-config")
    {
        Description = "An autounattend config file (.winhance, .xml, or flat JSON key-value map) to overlay when generating autounattend.xml.",
    };

    private static readonly Option<string[]> SystemScript = new("--system-script")
    {
        Description = "Repeatable script file path (.ps1, .cmd, .bat, .reg) to run as SYSTEM in autounattend.xml.",
        AllowMultipleArgumentsPerToken = false,
    };

    private static readonly Option<string[]> UserScript = new("--user-script")
    {
        Description = "Repeatable script file path (.ps1, .cmd, .bat, .reg) to run per-user in autounattend.xml.",
        AllowMultipleArgumentsPerToken = false,
    };

    private static readonly Option<string[]> SetOverride = new("--set")
    {
        Description = "Repeatable setting-id=value override applied before generating autounattend.xml.",
        AllowMultipleArgumentsPerToken = false,
    };

    private static readonly Option<int?> TargetBuild = new("--target-build")
    {
        Description = "Target Windows build number (e.g. 26100, 19045) for autounattend.xml generation.",
    };

    private static readonly Option<bool> Validate = new("--validate")
    {
        Description = "Validate the generated autounattend.xml and exit non-zero on errors.",
    };

    private static readonly RootCommand Root = new("Winhance - Windows optimization, customization, and autounattend tool.")
    {
        Options =
        {
            InstallApps, InstallFolder, InstallOptionsArgument, RefreshTrayIcons, ConfigFile, Tray, Diagnostics,
            ExitFromTray, Maintain, SwitchProfile, Reapply, CheckAppUpdates,
            Headless, GenerateAutounattend, AutounattendConfig, SystemScript, UserScript, SetOverride, TargetBuild, Validate
        }
    };

    public static bool HasHeadlessCliFlag(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg is "--headless" or "--generate-autounattend" or "--autounattend-config"
                || arg.StartsWith("--headless=", StringComparison.Ordinal)
                || arg.StartsWith("--headless:", StringComparison.Ordinal)
                || arg.StartsWith("--generate-autounattend=", StringComparison.Ordinal)
                || arg.StartsWith("--generate-autounattend:", StringComparison.Ordinal)
                || arg.StartsWith("--autounattend-config=", StringComparison.Ordinal)
                || arg.StartsWith("--autounattend-config:", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool TryValidateHeadlessOptions(LaunchOptions launch, out string errorMessage)
    {
        if (launch.Headless && !launch.RunsHeadlessCli)
        {
            errorMessage = "--headless requires --config <path>.";
            return false;
        }

        if (launch.AutounattendConfig is not null && launch.GenerateAutounattend is null)
        {
            errorMessage = "--autounattend-config requires --generate-autounattend <path>.";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    // Help (-h, -?, /h, /?, --help, ?) and --version run without starting WinUI or touching the single-instance lock.
    internal static bool IsHelpOrVersion(string[] args)
    {
        if (args.Length == 0)
            return false;
        var result = Root.Parse(NormalizeHelpArgs(args));
        return result.Errors.Count == 0 && result.Action is not null;
    }

    internal static int InvokeHelpOrVersion(string[] args, TextWriter output, TextWriter error)
    {
        var result = Root.Parse(NormalizeHelpArgs(args));
        return result.Invoke(new InvocationConfiguration
        {
            Output = output,
            Error = error,
        });
    }

    private static string[] NormalizeHelpArgs(string[] args) =>
        args is ["?"] ? ["--help"] : args;

    // A second launch hands its command line to the running instance as one string, starting with the exe.
    internal static LaunchOptions ParseRedirected(string commandLine, Action<string> logError)
    {
        var args = CommandLineParser.SplitCommandLine(commandLine).ToList();
        if (args.Count > 0 && args[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            args.RemoveAt(0);
        return Parse([.. args], logError);
    }

    internal static LaunchOptions Parse(string[] args, Action<string> logError)
    {
        var result = Root.Parse(args);
        if (result.Errors.Count > 0)
        {
            foreach (var error in result.Errors)
            {
                logError(error.Message);
            }

            return LaunchOptions.None;
        }

        var ids = result.GetValue(InstallApps)
            ?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        return new LaunchOptions(ids, result.GetValue(InstallFolder), result.GetValue(ConfigFile))
        {
            RefreshTrayIcons = result.GetValue(RefreshTrayIcons),
            StartInTray = result.GetValue(Tray),
            Diagnostics = result.GetValue(Diagnostics),
            ExitFromTray = result.GetValue(ExitFromTray),
            Maintain = result.GetValue(Maintain),
            Profile = result.GetValue(SwitchProfile),
            ReapplyProfile = result.GetValue(Reapply),
            CheckAppUpdates = result.GetValue(CheckAppUpdates),
            InstallOptions = InstallOptionsStore.FromArgument(result.GetValue(InstallOptionsArgument)),
            Headless = result.GetValue(Headless),
            GenerateAutounattend = result.GetValue(GenerateAutounattend),
            AutounattendConfig = result.GetValue(AutounattendConfig),
            SystemScripts = result.GetValue(SystemScript) ?? [],
            UserScripts = result.GetValue(UserScript) ?? [],
            SettingOverrides = result.GetValue(SetOverride) ?? [],
            TargetBuild = result.GetValue(TargetBuild),
            Validate = result.GetValue(Validate),
        };
    }
}
