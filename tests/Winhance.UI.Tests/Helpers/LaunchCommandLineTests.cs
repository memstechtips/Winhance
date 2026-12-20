using FluentAssertions;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Helpers;
using Xunit;

namespace Winhance.UI.Tests.Helpers;

public class LaunchCommandLineTests
{
    private readonly List<string> _errors = [];

    private LaunchOptions Parse(params string[] args) => LaunchCommandLine.Parse(args, _errors.Add);

    [Fact]
    public void Parse_NoArguments_InstallsNothing()
    {
        var options = Parse();

        options.InstallApps.Should().BeEmpty();
        options.InstallFolder.Should().BeNull();
        options.InstallsApps.Should().BeFalse();
        options.ConfigFile.Should().BeNull();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_InstallOptions_ReadsWhatTheAnswerFileWrote()
    {
        var written = new InstallOptionsStore { Defaults = InstallOptions.Default with { Architecture = InstallArchitecture.X86 } };

        var options = Parse("--install-apps", "firefox", "--install-options", written.ToArgument());

        options.InstallOptions!.Defaults.Should().Be(written.Defaults);
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_UnreadableInstallOptions_FallBackToThisPcsOwn()
    {
        Parse("--install-apps", "firefox", "--install-options", "not base64!").InstallOptions.Should().BeNull();
    }

    [Fact]
    public void Parse_Config_KeepsAPathWithSpaces()
    {
        var options = Parse("--config", @"C:\Setup Files\My PC.winhance");

        options.ConfigFile.Should().Be(@"C:\Setup Files\My PC.winhance");
        options.InstallsApps.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_ConfigWithInstallApps_ReadsBoth()
    {
        var options = Parse("--config", @"C:\pc.winhance", "--install-apps", "firefox");

        options.ConfigFile.Should().Be(@"C:\pc.winhance");
        options.InstallApps.Should().Equal("firefox");
    }

    [Fact]
    public void Parse_TrayRefresh_RequiresOptInAndDoesNotStartAQueue()
    {
        Parse("--install-apps", "firefox").RefreshTrayIcons.Should().BeFalse();
        Parse("--refresh-tray-icons").InstallsApps.Should().BeFalse();
        Parse("--install-apps", "firefox", "--refresh-tray-icons").RefreshTrayIcons.Should().BeTrue();
    }

    [Fact]
    public void Parse_InstallApps_SplitsTheIds()
    {
        var options = Parse("--install-apps", "firefox,7zip");

        options.InstallApps.Should().Equal("firefox", "7zip");
        options.InstallFolder.Should().BeNull();
        options.InstallsApps.Should().BeTrue();
    }

    [Fact]
    public void Parse_InstallApps_TrimsTheIdsAndDropsEmptyOnes()
    {
        var options = Parse("--install-apps", " firefox , 7zip ,");

        options.InstallApps.Should().Equal("firefox", "7zip");
    }

    [Fact]
    public void Parse_InstallFolder_KeepsAPathWithSpaces()
    {
        var options = Parse("--install-folder", @"C:\ProgramData\Winhance\Unattend\Apps\Custom Installers");

        options.InstallFolder.Should().Be(@"C:\ProgramData\Winhance\Unattend\Apps\Custom Installers");
        options.InstallApps.Should().BeEmpty();
        options.InstallsApps.Should().BeTrue();
    }

    [Fact]
    public void Parse_BothOptions_ReadsBoth()
    {
        var options = Parse("--install-apps", "firefox", "--install-folder", @"C:\Custom");

        options.InstallApps.Should().Equal("firefox");
        options.InstallFolder.Should().Be(@"C:\Custom");
    }

    [Fact]
    public void Parse_Tray_StartsInTheTray()
    {
        Parse("--tray").StartInTray.Should().BeTrue();
        Parse().StartInTray.Should().BeFalse();
    }

    [Fact]
    public void Parse_Exit_ClosesTheWindowedAppLikeItsX()
    {
        Parse("--exit").ExitFromTray.Should().BeTrue();
        Parse().ExitFromTray.Should().BeFalse();
    }

    [Fact]
    public void Parse_Diag_SetsTheFlag()
    {
        Parse("--diag").Diagnostics.Should().BeTrue();
        Parse().Diagnostics.Should().BeFalse();
    }

    [Fact]
    public void Parse_TrayAlone_RunsTheTrayHost()
    {
        Parse("--tray").RunsTrayHost.Should().BeTrue();
        Parse().RunsTrayHost.Should().BeFalse();
    }

    [Theory]
    [InlineData("--profile Gaming")]
    [InlineData("--reapply-profile")]
    [InlineData("--check-app-updates Scheduled")]
    [InlineData(@"--config C:\Configs\Gaming.winhance")]
    [InlineData("--install-apps firefox")]
    public void Parse_TrayWithAJob_RunsTheFullApp(string job)
    {
        Parse([.. job.Split(' '), "--tray"]).RunsTrayHost.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Manual", AppUpdateCheckLaunch.Manual)]
    [InlineData("Scheduled", AppUpdateCheckLaunch.Scheduled)]
    public void Parse_CheckAppUpdates_ChecksInTheBackground(string kind, AppUpdateCheckLaunch expected)
    {
        var options = Parse("--check-app-updates", kind);

        options.CheckAppUpdates.Should().Be(expected);
        options.RunsInBackground.Should().BeTrue();
        options.StartsHidden.Should().BeTrue();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Profile_SwitchesInTheBackground()
    {
        var options = Parse("--profile", "My Gaming");

        options.Profile.Should().Be("My Gaming");
        options.SwitchesProfile.Should().BeTrue();
        options.StartsHidden.Should().BeTrue();
        options.StartInTray.Should().BeFalse();
    }

    [Fact]
    public void Parse_ReapplyProfile_SwitchesInTheBackground()
    {
        var options = Parse("--reapply-profile");

        options.ReapplyProfile.Should().BeTrue();
        options.StartsHidden.Should().BeTrue();
        Parse().StartsHidden.Should().BeFalse();
    }

    [Theory]
    [InlineData(@"""C:\Program Files\Winhance\Winhance.exe"" --profile ""My Gaming""")]
    [InlineData(@"--profile ""My Gaming""")]
    public void ParseRedirected_DropsTheExeAndKeepsQuotedNames(string commandLine)
    {
        var options = LaunchCommandLine.ParseRedirected(commandLine, _errors.Add);

        options.Profile.Should().Be("My Gaming");
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Maintain_SetsTheFlagAndStaysOutOfTheBackgroundModes()
    {
        var options = Parse("--maintain");

        options.Maintain.Should().BeTrue();
        options.RunsInBackground.Should().BeFalse();
        options.StartsHidden.Should().BeFalse();
        options.MaintainsAlone.Should().BeTrue();
        _errors.Should().BeEmpty();
        Parse().Maintain.Should().BeFalse();
    }

    [Theory]
    [InlineData("--tray")]
    [InlineData("--reapply-profile")]
    public void Parse_MaintainWithAnotherSignInJob_DoesNotRunAlone(string other)
    {
        Parse("--maintain", other).MaintainsAlone.Should().BeFalse();
    }

    [Theory]
    [InlineData("--no-such-flag")]
    [InlineData("stray-argument")]
    [InlineData("--install-apps")]
    [InlineData("--config")]
    public void Parse_InvalidCommandLine_LogsTheErrorAndStartsNormally(string arg)
    {
        var options = Parse(arg);

        options.Should().BeSameAs(LaunchOptions.None);
        _errors.Should().NotBeEmpty();
    }

    [Fact]
    public void Parse_HeadlessWithConfig_SetsRunsHeadlessCli()
    {
        var options = Parse("--headless", "--config", @"C:\Configs\MyPC.winhance");

        options.Headless.Should().BeTrue();
        options.ConfigFile.Should().Be(@"C:\Configs\MyPC.winhance");
        options.RunsHeadlessCli.Should().BeTrue();
        options.RunsTrayHost.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_HeadlessWithoutConfig_DoesNotRunHeadlessCli()
    {
        var options = Parse("--headless");

        options.Headless.Should().BeTrue();
        options.ConfigFile.Should().BeNull();
        options.RunsHeadlessCli.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_GenerateAutounattendWithAllCliOptions_ParsesRepeatableFlags()
    {
        var options = Parse(
            "--generate-autounattend", @"C:\out\autounattend.xml",
            "--config", @"C:\in\base.winhance",
            "--system-script", @"C:\scripts\sys1.ps1",
            "--system-script", @"C:\scripts\sys2.reg",
            "--user-script", @"C:\scripts\usr1.cmd",
            "--set", "autounattend-netfx3=true",
            "--set", "autounattend-edition=1",
            "--target-build", "26100",
            "--validate");

        options.GenerateAutounattend.Should().Be(@"C:\out\autounattend.xml");
        options.ConfigFile.Should().Be(@"C:\in\base.winhance");
        options.SystemScripts.Should().Equal(@"C:\scripts\sys1.ps1", @"C:\scripts\sys2.reg");
        options.UserScripts.Should().Equal(@"C:\scripts\usr1.cmd");
        options.SettingOverrides.Should().Equal("autounattend-netfx3=true", "autounattend-edition=1");
        options.TargetBuild.Should().Be(26100);
        options.Validate.Should().BeTrue();
        options.RunsHeadlessCli.Should().BeTrue();
        options.RunsTrayHost.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("--headless --config C:\\pc.winhance")]
    [InlineData("--generate-autounattend C:\\autounattend.xml")]
    public void Parse_TrayWithHeadlessCli_ExcludesTrayHost(string headlessArgs)
    {
        var options = Parse([.. headlessArgs.Split(' '), "--tray"]);

        options.RunsHeadlessCli.Should().BeTrue();
        options.RunsTrayHost.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("/h")]
    [InlineData("-?")]
    [InlineData("/?")]
    [InlineData("?")]
    public void InvokeHelpOrVersion_HelpFlags_PrintsUsageAndAllCliOptions(string flag)
    {
        LaunchCommandLine.IsHelpOrVersion([flag]).Should().BeTrue();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = LaunchCommandLine.InvokeHelpOrVersion([flag], output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        var text = output.ToString();
        text.Should().Contain("--config");
        text.Should().Contain("--headless");
        text.Should().Contain("--generate-autounattend");
        text.Should().Contain("--autounattend-config");
        text.Should().Contain("--system-script");
        text.Should().Contain("--user-script");
        text.Should().Contain("--set");
        text.Should().Contain("--target-build");
        text.Should().Contain("--validate");
    }

    [Fact]
    public void InvokeHelpOrVersion_VersionFlag_PrintsVersionAndReturnsZero()
    {
        LaunchCommandLine.IsHelpOrVersion(["--version"]).Should().BeTrue();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = LaunchCommandLine.InvokeHelpOrVersion(["--version"], output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        output.ToString().Trim().Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--tray")]
    [InlineData("--headless --config C:\\pc.winhance")]
    public void IsHelpOrVersion_NormalArgs_ReturnsFalse(string argLine)
    {
        var args = string.IsNullOrEmpty(argLine) ? Array.Empty<string>() : argLine.Split(' ');

        LaunchCommandLine.IsHelpOrVersion(args).Should().BeFalse();
    }

    [Theory]
    [InlineData("--headless")]
    [InlineData("--headless=true")]
    [InlineData("--headless:true")]
    [InlineData("--generate-autounattend")]
    [InlineData("--generate-autounattend=out.xml")]
    [InlineData("--generate-autounattend:out.xml")]
    [InlineData("--autounattend-config")]
    [InlineData("--autounattend-config=auto.json")]
    [InlineData("--autounattend-config:auto.json")]
    public void HasHeadlessCliFlag_HeadlessOrGenerateAutounattendForms_ReturnsTrue(string flag)
    {
        LaunchCommandLine.HasHeadlessCliFlag([flag]).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--tray")]
    [InlineData("--headless-other")]
    [InlineData("--generate-autounattend-other")]
    [InlineData("--config C:\\pc.winhance")]
    public void HasHeadlessCliFlag_NonHeadlessArgs_ReturnsFalse(string argLine)
    {
        var args = string.IsNullOrEmpty(argLine) ? Array.Empty<string>() : argLine.Split(' ');

        LaunchCommandLine.HasHeadlessCliFlag(args).Should().BeFalse();
    }

    [Theory]
    [InlineData("--generate-autounattend=out.xml")]
    [InlineData("--generate-autounattend:out.xml")]
    public void Parse_GenerateAutounattendInlineValue_ParsesOutputPath(string arg)
    {
        var options = Parse(arg);

        options.GenerateAutounattend.Should().Be("out.xml");
        options.RunsHeadlessCli.Should().BeTrue();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_HeadlessEqualsTrueWithConfig_SetsRunsHeadlessCli()
    {
        var options = Parse("--headless=true", "--config", @"C:\Configs\MyPC.winhance");

        options.Headless.Should().BeTrue();
        options.ConfigFile.Should().Be(@"C:\Configs\MyPC.winhance");
        options.RunsHeadlessCli.Should().BeTrue();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_GenerateAutounattendWithAutounattendConfig_ParsesPath()
    {
        var options = Parse(
            "--generate-autounattend", @"C:\out\autounattend.xml",
            "--autounattend-config", @"C:\in\auto.json");

        options.GenerateAutounattend.Should().Be(@"C:\out\autounattend.xml");
        options.AutounattendConfig.Should().Be(@"C:\in\auto.json");
        options.RunsHeadlessCli.Should().BeTrue();
        options.RunsTrayHost.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Fact]
    public void TryValidateHeadlessOptions_AutounattendConfigWithoutGenerateAutounattend_ReturnsFalseWithError()
    {
        var options = Parse("--autounattend-config", @"C:\in\auto.json");

        bool valid = LaunchCommandLine.TryValidateHeadlessOptions(options, out var error);

        valid.Should().BeFalse();
        error.Should().Contain("--autounattend-config").And.Contain("--generate-autounattend");
    }

    [Fact]
    public void TryValidateHeadlessOptions_AutounattendConfigWithGenerateAutounattend_ReturnsTrue()
    {
        var options = Parse("--generate-autounattend", @"C:\out\autounattend.xml", "--autounattend-config", @"C:\in\auto.json");

        bool valid = LaunchCommandLine.TryValidateHeadlessOptions(options, out var error);

        valid.Should().BeTrue();
        error.Should().BeEmpty();
    }

    [Fact]
    public void TryValidateHeadlessOptions_HeadlessWithoutConfig_ReturnsFalseWithError()
    {
        var options = Parse("--headless");

        bool valid = LaunchCommandLine.TryValidateHeadlessOptions(options, out var error);

        valid.Should().BeFalse();
        error.Should().Contain("--headless").And.Contain("--config");
    }
}
