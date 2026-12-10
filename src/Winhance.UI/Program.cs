using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppLifecycle;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Services;
using Winhance.Infrastructure.Extensions.DI;
using Winhance.UI.Features.Common.Services;
using Winhance.UI.Helpers;
using Windows.ApplicationModel.Activation;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Winhance.UI;

// Runs BEFORE WinUI 3 initialization to redirect duplicate instances.
public static class Program
{
    internal const string AppKey = "Winhance-SingleInstance-Key";

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            StartupLogger.Log("=== Application Starting ===");
            StartupLogger.Log($"Args: {string.Join(", ", args)}");
            StartupLogger.Log($"CurrentDirectory: {Environment.CurrentDirectory}");
            StartupLogger.Log($"BaseDirectory: {AppContext.BaseDirectory}");

            if (LaunchCommandLine.IsHelpOrVersion(args))
            {
                PInvoke.AttachConsole(uint.MaxValue);
                return LaunchCommandLine.InvokeHelpOrVersion(args, Console.Out, Console.Error);
            }

            var parseErrors = new List<string>();
            var launch = LaunchCommandLine.Parse(args, parseErrors.Add);

            if (parseErrors.Count > 0 && LaunchCommandLine.HasHeadlessCliFlag(args))
            {
                PInvoke.AttachConsole(uint.MaxValue);
                foreach (var error in parseErrors)
                    Console.Error.WriteLine(error);
                return 2;
            }

            if (!LaunchCommandLine.TryValidateHeadlessOptions(launch, out var validationError))
            {
                PInvoke.AttachConsole(uint.MaxValue);
                Console.Error.WriteLine(validationError);
                return 2;
            }

            if (launch.RunsHeadlessCli)
            {
                StartupLogger.Log("Running headless CLI");
                return RunHeadlessCli(launch);
            }

            // Runs beside a user's open Winhance, so it takes no instance key either.
            if (launch.MaintainsAlone)
            {
                StartupLogger.Log("Starting the keep-removed job");
                TrayHost.RunMaintenance();
                return 0;
            }

            // Takes no instance key, so a full app started later runs as the main instance and tells the host to leave.
            if (launch.RunsTrayHost && !MainInstanceRunning())
            {
                StartupLogger.Log("Starting the tray host");
                TrayHost.Run(MainInstanceRunning, launch.Maintain);
                return 0;
            }

            StartupLogger.Log("Checking single instance...");
            if (!HandleSingleInstance())
            {
                StartupLogger.Log("Another instance detected - exiting");
                return 0;
            }
            StartupLogger.Log("Single instance check passed");

            StartupLogger.Log("Initializing COM wrappers...");
            WinRT.ComWrappersSupport.InitializeComWrappers();
            StartupLogger.Log("COM wrappers initialized");

            StartupLogger.Log("Starting WinUI 3 Application.Start...");
            Microsoft.UI.Xaml.Application.Start(p =>
            {
                StartupLogger.Log("Inside Application.Start callback");
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                StartupLogger.Log("Creating App instance...");
                _ = new App();
                StartupLogger.Log("App instance created");
            });
            StartupLogger.Log("Application.Start completed (app closed)");
            return 0;
        }
        catch (Exception ex)
        {
            StartupLogger.Log($"FATAL EXCEPTION: {ex}");
            throw;
        }
    }

    private static int RunHeadlessCli(LaunchOptions launch)
    {
        PInvoke.AttachConsole(uint.MaxValue);
        using var services = new ServiceCollection().AddInfrastructureServices().BuildServiceProvider();
        var logService = services.GetRequiredService<ILogService>();
        logService.StartLog();
        var preferences = services.GetRequiredService<IUserPreferencesService>();
        var localization = services.GetRequiredService<ILocalizationService>();
        localization.SetLanguage(preferences.GetPreference(UserPreferenceKeys.Language, "en"));

        var cli = services.GetRequiredService<IHeadlessCliService>();
        if (launch.GenerateAutounattend is { } outputPath)
        {
            var request = new HeadlessAutounattendRequest(
                outputPath,
                launch.ConfigFile,
                launch.SystemScripts,
                launch.UserScripts,
                launch.SettingOverrides,
                launch.TargetBuild,
                launch.Validate,
                launch.AutounattendConfig);
            return cli.GenerateAutounattendAsync(request, Console.Out, Console.Error).GetAwaiter().GetResult();
        }

        return cli.ApplyConfigAsync(launch.ConfigFile!, Console.Out, Console.Error).GetAwaiter().GetResult();
    }

    private static bool MainInstanceRunning() => AppInstance.GetInstances().Any(instance => instance.Key == AppKey);

    private static bool HandleSingleInstance()
    {
        var keyInstance = AppInstance.FindOrRegisterForKey(AppKey);

        if (!keyInstance.IsCurrent)
        {
            RedirectActivationTo(keyInstance);
            return false;
        }

        keyInstance.Activated += OnActivated;
        return true;
    }

    private static void RedirectActivationTo(AppInstance keyInstance)
    {
        var args = AppInstance.GetCurrent().GetActivatedEventArgs();

        // Run redirection on background thread (required for STA compliance)
        var redirectTask = Task.Run(async () =>
        {
            await keyInstance.RedirectActivationToAsync(args);
        });
        redirectTask.Wait();

        if (!LaunchCommandLine.Parse(Environment.GetCommandLineArgs()[1..], _ => { }).StartsHidden)
            ActivateExistingWindow(keyInstance);
    }

    private static void ActivateExistingWindow(AppInstance keyInstance)
    {
        try
        {
            var process = Process.GetProcessById((int)keyInstance.ProcessId);
            var hwnd = new Windows.Win32.Foundation.HWND(process.MainWindowHandle);

            if (hwnd != IntPtr.Zero)
            {
                // Restore if minimized
                if (PInvoke.IsIconic(hwnd))
                {
                    PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_RESTORE);
                }

                // Use AllowSetForegroundWindow for reliable foreground activation
                PInvoke.AllowSetForegroundWindow((uint)keyInstance.ProcessId);
                PInvoke.SetForegroundWindow(hwnd);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or Win32Exception)
        {
            // The other instance is gone (or the process list was unreadable); nothing to bring forward.
        }
    }

    // Runs on the main instance when another one redirects to it. A window hidden in the tray has no MainWindowHandle
    // for the other instance to bring forward, so it is shown from here.
    private static void OnActivated(object? sender, AppActivationArguments args)
    {
        StartupLogger.Log($"Redirected activation: {args.Kind}, {(args.Data as ILaunchActivatedEventArgs)?.Arguments ?? "<no launch arguments>"}");
        var launch = args.Data is ILaunchActivatedEventArgs launched
            ? LaunchCommandLine.ParseRedirected(launched.Arguments ?? string.Empty, message => StartupLogger.Log(message))
            : LaunchOptions.None;
        // The dispatcher service is bound to the main window's thread when the window is built.
        if (App.MainWindow is null)
            return;
        App.Services.GetRequiredService<IDispatcherService>().Enqueue(() =>
        {
            var tray = App.Services.GetRequiredService<TrayController>();
            if (launch.ExitFromTray)
                tray.ExitAsync().FireAndForget(App.Services.GetRequiredService<ILogService>());
            else if (launch.RunsInBackground)
                tray.RunBackgroundLaunchAsync(launch).FireAndForget(App.Services.GetRequiredService<ILogService>());
            else if (launch.StartInTray)
                tray.StayInTray();
            else
                tray.ShowWindow();
        });
    }
}
