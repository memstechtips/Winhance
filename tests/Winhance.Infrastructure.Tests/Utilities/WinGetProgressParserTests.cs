using System.Text.Json;
using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet.Utilities;
using Winhance.TestSupport;
using Xunit;
using static Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet.Utilities.WinGetProgressParser;

namespace Winhance.Infrastructure.Tests.Utilities;

public class WinGetProgressParserTests
{
    private static readonly ILocalizationService Localization = KeyEchoingLocalization();

    // Echoes the key and its arguments, so a test sees which string the parser asked for.
    private static ILocalizationService KeyEchoingLocalization()
    {
        var localization = new Mock<ILocalizationService>();
        localization.Setup(l => l.GetString(It.IsAny<string>())).Returns<string>(key => $"<{key}>");
        localization.Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns<string, object[]>((key, args) => $"<{key}:{string.Join("|", args)}>");
        return localization.Object;
    }

    private static string? TranslateLine(string? line) => WinGetProgressParser.TranslateLine(line, Localization);

    // The map's values are keys the parser builds from winget's output, which the static key gate cannot see.
    [Fact]
    public void ResourceKeyMap_EveryKeyItMapsTo_IsInEnglish()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.LocalizationDir(), "en.json")));
        var english = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();

        WinGetProgressParser.ResourceKeyMap.Values
            .Where(key => key.Length > 0 && !english.Contains(key))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("UninstallFlowStartingPackageUninstall", "<Progress_WinGetLine_Uninstalling>")]
    [InlineData("UninstallFlowUninstallSuccess", "<Progress_WinGetLine_UninstallSuccess>")]
    [InlineData("NoInstalledPackageFound", "<Progress_WinGetLine_NoInstalledPackage>")]
    public void TranslateLine_UninstallResourceKeys_ReadAsLocalizedText(string key, string expected)
    {
        TranslateLine(key).Should().Be(expected);
    }

    [Fact]
    public void ParseLine_UninstallFlowKeys_DrivePhases()
    {
        WinGetProgressParser.ParseLine("UninstallFlowStartingPackageUninstall")!.Phase.Should().Be(WinGetPhase.Uninstalling);
        WinGetProgressParser.ParseLine("UninstallFlowUninstallSuccess").Should().Be(new WinGetProgressInfo(WinGetPhase.Complete, 100));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void TranslateLine_NullOrWhitespace_ReturnsNull(string? input)
    {
        TranslateLine(input).Should().BeNull();
    }

    [Theory]
    [InlineData("InstallationDisclaimer1")]
    [InlineData("InstallationDisclaimer2")]
    [InlineData("PackageDependencies")]
    public void TranslateLine_SuppressedResourceKeys_ReturnsNull(string key)
    {
        TranslateLine(key).Should().BeNull();
    }

    [Theory]
    [InlineData("PackageRequiresDependencies", "<Progress_WinGetLine_InstallingDependencies>")]
    [InlineData("InstallerHashVerified", "<Progress_WinGetLine_HashVerified>")]
    [InlineData("ExtractingArchive", "<Progress_WinGetLine_ExtractingArchive>")]
    [InlineData("ExtractArchiveSucceeded", "<Progress_WinGetLine_ArchiveExtracted>")]
    [InlineData("InstallFlowStartingPackageInstall", "<Progress_WinGetLine_Installing>")]
    [InlineData("InstallFlowInstallSuccess", "<Progress_WinGetLine_InstallSuccess>")]
    [InlineData("SourceOpenFailedSuggestion", "<Progress_WinGetLine_SourceUnavailable>")]
    [InlineData("UnexpectedErrorExecutingCommand", "<Progress_WinGetLine_UnexpectedError>")]
    [InlineData("InstallingDependencies", "<Progress_WinGetLine_InstallingDependencies>")]
    public void TranslateLine_MappedResourceKeys_ReturnsTranslation(string key, string expected)
    {
        TranslateLine(key).Should().Be(expected);
    }

    [Theory]
    [InlineData("installerhashverified", "<Progress_WinGetLine_HashVerified>")]
    [InlineData("INSTALLERHASHVERIFIED", "<Progress_WinGetLine_HashVerified>")]
    [InlineData("(1/2) PackageRequiresDependencies", "[1/2] <Progress_WinGetLine_InstallingDependencies>")]
    [InlineData("(1/3) InstallationDisclaimer1", null)]
    [InlineData("(2/3) Some normal text", "[2/3] Some normal text")]
    [InlineData("Downloading https://example.com/packages/installer-v1.2.3.exe", "<Progress_Downloading:installer-v1.2.3.exe>")]
    [InlineData("Downloading https://example.com/", "<Progress_WinGetLine_Downloading>")]
    [InlineData("ReportIdentityFound Google Chrome [Google.Chrome] ShowVersion 120.0.1", "<Progress_WinGetLine_Found:Google Chrome|120.0.1>")]
    [InlineData("0x8a15000f : Something went wrong", "<Progress_WinGetLine_Error:Something went wrong>")]
    [InlineData("Some random winget output text", "Some random winget output text")]
    [InlineData("   Some random winget output text   ", "Some random winget output text")]
    [InlineData("  - Microsoft.VCRedist.2015+.x64", "- Microsoft.VCRedist.2015+.x64")]
    public void TranslateLine_FormatsAndPassesThroughExpectedLines(string line, string? expected)
    {
        TranslateLine(line).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void ParseLine_NullOrWhitespace_ReturnsNull(string? input)
    {
        WinGetProgressParser.ParseLine(input).Should().BeNull();
    }

    [Theory]
    [InlineData("Found Google Chrome [Google.Chrome]", WinGetPhase.Found, null)]
    [InlineData("package found: Google Chrome", WinGetPhase.Found, null)]
    [InlineData("ReportIdentityFound Chrome [Google.Chrome] ShowVersion 120.0", WinGetPhase.Found, null)]
    [InlineData("No package found matching input criteria", WinGetPhase.Found, null)]
    [InlineData("No installed package found", WinGetPhase.Found, null)]
    [InlineData("Downloading 52%", WinGetPhase.Downloading, 52.0)]
    [InlineData("\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588  100%", WinGetPhase.Downloading, 100.0)]
    [InlineData("Download progress: 52.3%", WinGetPhase.Downloading, 52.3)]
    [InlineData("1.2 MB / 2.4 MB", WinGetPhase.Downloading, 50.0)]
    [InlineData("0.5 GB / 1.0 GB", WinGetPhase.Downloading, 50.0)]
    [InlineData("Downloading...", WinGetPhase.Downloading, null)]
    [InlineData("Progress: 45%", WinGetPhase.Downloading, 45.0)]
    [InlineData("Installing package...", WinGetPhase.Installing, null)]
    [InlineData("Starting package install...", WinGetPhase.Installing, null)]
    [InlineData("InstallFlowStartingPackageInstall", WinGetPhase.Installing, null)]
    [InlineData("InstallerHashVerified", WinGetPhase.Installing, null)]
    [InlineData("ExtractingArchive", WinGetPhase.Installing, null)]
    [InlineData("ExtractArchiveSucceeded", WinGetPhase.Installing, null)]
    [InlineData("Installing 75%", WinGetPhase.Installing, 75.0)]
    [InlineData("Uninstalling package...", WinGetPhase.Uninstalling, null)]
    [InlineData("Successfully installed", WinGetPhase.Complete, 100.0)]
    [InlineData("Installation successful", WinGetPhase.Complete, 100.0)]
    [InlineData("Successfully uninstalled", WinGetPhase.Complete, 100.0)]
    [InlineData("Uninstall successful", WinGetPhase.Complete, 100.0)]
    [InlineData("InstallFlowInstallSuccess", WinGetPhase.Complete, 100.0)]
    [InlineData("No applicable installer found", WinGetPhase.Error, null)]
    public void ParseLine_MapsLinesToPhaseAndPercent(string line, WinGetPhase phase, double? percent)
    {
        var result = WinGetProgressParser.ParseLine(line);
        result.Should().NotBeNull();
        result!.Phase.Should().Be(phase);
        if (percent is double p)
            result.Percent.Should().Be(p);
        else if (line is "Found Google Chrome [Google.Chrome]" or "Installing package..." or "Uninstalling package..." or "No applicable installer found" or "Downloading...")
            result.Percent.Should().BeNull();
    }

    [Fact]
    public void ParseLine_UnrecognizedLine_ReturnsNull()
    {
        WinGetProgressParser.ParseLine("Some random unrecognized output").Should().BeNull();
    }

    [Fact]
    public void WinGetProgressInfo_RecordEquality_WorksCorrectly()
    {
        var a = new WinGetProgressInfo(WinGetPhase.Downloading, 50);
        var b = new WinGetProgressInfo(WinGetPhase.Downloading, 50);
        a.Should().Be(b);
    }

    [Fact]
    public void WinGetProgressInfo_RecordInequality_WorksCorrectly()
    {
        var a = new WinGetProgressInfo(WinGetPhase.Downloading, 50);
        var b = new WinGetProgressInfo(WinGetPhase.Installing, 50);
        a.Should().NotBe(b);
    }

    [Fact]
    public void Forward_Line_ShowsTheTranslationAsARedrawingProgressLine()
    {
        var progress = new Mock<ITaskProgressService>();
        TaskProgressDetail? shown = null;
        progress.Setup(p => p.UpdateDetailedProgress(It.IsAny<TaskProgressDetail>()))
                .Callback<TaskProgressDetail>(detail => shown = detail);

        WinGetProgressParser.Forward("InstallFlowInstallSuccess", progress.Object, Localization, null);

        shown.Should().NotBeNull();
        shown!.TerminalOutput.Should().Be("<Progress_WinGetLine_InstallSuccess>");
        shown.IsProgressIndicator.Should().BeTrue();
    }

    // A progress line is decoration; whatever goes wrong showing it must not end the install.
    [Fact]
    public void Forward_ProgressServiceThrows_LogsAWarningInsteadOfThrowing()
    {
        var progress = new Mock<ITaskProgressService>();
        progress.Setup(p => p.UpdateDetailedProgress(It.IsAny<TaskProgressDetail>()))
                .Throws(new InvalidOperationException("dispatcher gone"));
        var log = new Mock<ILogService>();

        Action act = () => WinGetProgressParser.Forward("50%", progress.Object, Localization, log.Object);

        act.Should().NotThrow();
        log.Verify(l => l.LogWarning(It.Is<string>(m => m.Contains("dispatcher gone")), It.IsAny<string>()), Times.Once);
    }
}
