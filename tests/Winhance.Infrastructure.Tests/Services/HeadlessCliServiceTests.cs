using System.Text.Json;
using FluentAssertions;
using Moq;
using Winhance.Core.Features.Autounattend.Interfaces;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Core.Features.WimUtil.Models;
using Winhance.Infrastructure.Features.Common.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class HeadlessCliServiceTests
{
    private readonly Mock<ICatalogSettingsRegistry> _registry = new();
    private readonly Mock<IConfigMigrationService> _migration = new();
    private readonly Mock<IFileSystemService> _files = new();
    private readonly Mock<IAutounattendReader> _reader = new();
    private readonly Mock<IAutounattendWriter> _writer = new();
    private readonly Mock<IAnswerFileValidator> _validator = new();
    private readonly ConfigImportState _importState = new();
    private readonly Mock<IConfigurationApplicationBridgeService> _bridge = new();
    private readonly Mock<IWindowsAppsService> _windowsApps = new();
    private readonly Mock<IWindowsAppUninstallService> _windowsUninstall = new();
    private readonly Mock<IExternalAppsService> _externalApps = new();
    private readonly Mock<IAppInstallationService> _appInstall = new();
    private readonly Mock<ILogService> _log = new();

    private readonly Dictionary<string, string> _virtualFiles = new(StringComparer.OrdinalIgnoreCase);

    public HeadlessCliServiceTests()
    {
        _registry.Setup(r => r.GetAll(It.IsAny<CatalogScope>())).Returns(SettingCatalog.ByFeature);
        _files.Setup(f => f.FileExists(It.IsAny<string>()))
            .Returns((string path) => _virtualFiles.ContainsKey(path));
        _files.Setup(f => f.ReadAllTextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string path, CancellationToken _) => _virtualFiles[path]);
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), It.IsAny<string>()))
            .ReturnsAsync((SelectionSet _, CatalogScope _, string path) => path);
        _validator.Setup(v => v.ValidateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnswerFileReport(Array.Empty<AnswerFileFinding>()));
    }

    private HeadlessCliService Sut() => new(
        _registry.Object,
        _migration.Object,
        _files.Object,
        _reader.Object,
        _writer.Object,
        _validator.Object,
        _importState,
        _bridge.Object,
        _windowsApps.Object,
        _windowsUninstall.Object,
        _externalApps.Object,
        _appInstall.Object,
        _log.Object);

    [Fact]
    public async Task GenerateAutounattendAsync_WithConfigScriptsOverridesAndTargetBuild_WritesExpectedSelectionSet()
    {
        const string configPath = @"C:\in\test.winhance";
        const string sysScript = @"C:\scripts\setup.ps1";
        const string usrScript = @"C:\scripts\prefs.reg";
        const string outputPath = @"C:\out\autounattend.xml";

        var config = new WinhanceConfigFile();
        _virtualFiles[configPath] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);
        _virtualFiles[sysScript] = "Write-Host 'sys'";
        _virtualFiles[usrScript] = "Windows Registry Editor Version 5.00";

        SelectionSet? capturedSet = null;
        CatalogScope? capturedScope = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath))
            .Callback<SelectionSet, CatalogScope, string>((s, sc, _) =>
            {
                capturedSet = s;
                capturedScope = sc;
            })
            .ReturnsAsync(outputPath);

        var request = new HeadlessAutounattendRequest(
            outputPath,
            ConfigPath: configPath,
            SystemScripts: [sysScript],
            UserScripts: [usrScript],
            SettingOverrides:
            [
                "autounattend-netfx3=on",
                "autounattend-edition=1",
                "region-time-zone=UTC",
                "autounattend-disk-number=0",
                "gaming-performance-autostart-delay=5000",
                "autounattend-media-editions-list=Pro,Home"
            ],
            TargetBuild: 26100,
            Validate: true);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(request, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        output.ToString().Should().Contain(outputPath);
        _migration.Verify(m => m.MigrateConfig(It.IsAny<WinhanceConfigFile>()), Times.Once);
        _validator.Verify(v => v.ValidateAsync(outputPath, It.IsAny<CancellationToken>()), Times.Once);

        capturedScope.Should().NotBeNull();
        capturedScope!.Value.IncludeAnswerFileOnly.Should().BeTrue();
        capturedScope.Value.IncludeOtherOsVersions.Should().BeFalse();
        capturedScope.Value.TargetBuild.Should().Be(WindowsReleases.TargetOf(26100));

        capturedSet.Should().NotBeNull();
        capturedSet!.Value("autounattend-netfx3").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-edition").Should().Be(new ChoiceValue.Option(1));
        capturedSet.Value("region-time-zone").Should().Be(new ChoiceValue.Keyed("UTC", "UTC"));
        capturedSet.Value("autounattend-disk-number").Should().Be(new ChoiceValue.Text("0"));
        capturedSet.Value("gaming-performance-autostart-delay").Should().Be(new ChoiceValue.Number(5000));
        capturedSet.Value("autounattend-media-editions-list").Should().BeEquivalentTo(new ChoiceValue.Keys(["Pro", "Home"]));

        var sysList = capturedSet.Value("autounattend-user-script-system").Should().BeOfType<ChoiceValue.List>().Subject;
        sysList.Rows.Should().ContainSingle();
        sysList.Rows[0].Values["type"].Should().Be("0");
        sysList.Rows[0].Values["script"].Should().Be("Write-Host 'sys'");

        var usrList = capturedSet.Value("autounattend-user-script-user").Should().BeOfType<ChoiceValue.List>().Subject;
        usrList.Rows.Should().ContainSingle();
        usrList.Rows[0].Values["type"].Should().Be("3");
        usrList.Rows[0].Values["script"].Should().Be("Windows Registry Editor Version 5.00");
    }

    [Fact]
    public async Task GenerateAutounattendAsync_ValidationError_ReturnsOne()
    {
        const string outputPath = @"C:\out\autounattend.xml";
        _validator.Setup(v => v.ValidateAsync(outputPath, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnswerFileReport([
                new AnswerFileFinding(AnswerFileRule.NoAdministratorAccount, AnswerFileSeverity.Error, "Account", "No admin")
            ]));

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(outputPath, Validate: true),
            output,
            error);

        exitCode.Should().Be(1);
        error.ToString().Should().Contain("NoAdministratorAccount");
    }

    [Theory]
    [InlineData("unknown-setting-id=true")]
    [InlineData("autounattend-netfx3=notabool")]
    [InlineData("autounattend-edition=999")]
    [InlineData("gaming-performance-autostart-delay=abc")]
    [InlineData("missing-equals")]
    public async Task GenerateAutounattendAsync_InvalidSetOverride_ReturnsOne(string overrideArg)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(@"C:\out\autounattend.xml", SettingOverrides: [overrideArg]),
            output,
            error);

        exitCode.Should().Be(1);
        error.ToString().Should().NotBeNullOrWhiteSpace();
        _writer.Verify(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GenerateAutounattendAsync_MissingOrUnsupportedScript_ReturnsOne()
    {
        const string badExt = @"C:\scripts\bad.py";
        _virtualFiles[badExt] = "print('hi')";

        using var output1 = new StringWriter();
        using var error1 = new StringWriter();
        int missingResult = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(@"C:\out\autounattend.xml", SystemScripts: [@"C:\scripts\missing.ps1"]),
            output1,
            error1);

        missingResult.Should().Be(1);
        error1.ToString().Should().Contain("not found");

        using var output2 = new StringWriter();
        using var error2 = new StringWriter();
        int unsupportedResult = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(@"C:\out\autounattend.xml", UserScripts: [badExt]),
            output2,
            error2);

        unsupportedResult.Should().Be(1);
        error2.ToString().Should().Contain("Unsupported script extension");
    }

    [Fact]
    public async Task ApplyConfigAsync_AppliesOptimizeAndCustomizeSections_ReturnsZeroOnSuccess()
    {
        const string configPath = @"C:\in\apply.winhance";
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new()
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "privacy-telemetry", Name = "Telemetry", IsSelected = true }]
                    }
                }
            },
            Customize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new()
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "taskbar-search", Name = "Search", SelectedIndex = 0 }]
                    }
                }
            }
        };
        _virtualFiles[configPath] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);

        _bridge.Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()))
            .ReturnsAsync(true);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _bridge.Verify(b => b.ApplyConfigurationSectionAsync(
            It.IsAny<ConfigSection>(),
            "Optimize.Privacy",
            It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()), Times.Once);
        _bridge.Verify(b => b.ApplyConfigurationSectionAsync(
            It.IsAny<ConfigSection>(),
            "Customize.Taskbar",
            It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()), Times.Once);
    }

    [Fact]
    public async Task ApplyConfigAsync_SectionFailureOrMissingConfig_ReturnsOne()
    {
        const string configPath = @"C:\in\fail.winhance";
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new()
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "privacy-telemetry", Name = "Telemetry", IsSelected = true }]
                    }
                }
            }
        };
        _virtualFiles[configPath] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);

        _bridge.Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()))
            .ReturnsAsync(false);

        using var output1 = new StringWriter();
        using var error1 = new StringWriter();
        int failedExit = await Sut().ApplyConfigAsync(configPath, output1, error1);
        failedExit.Should().Be(1);

        using var output2 = new StringWriter();
        using var error2 = new StringWriter();
        int missingExit = await Sut().ApplyConfigAsync(@"C:\in\missing.winhance", output2, error2);
        missingExit.Should().Be(1);
    }
}
