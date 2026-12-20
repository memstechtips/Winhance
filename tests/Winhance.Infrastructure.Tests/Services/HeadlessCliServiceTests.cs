using System.Text.Json;
using FluentAssertions;
using Moq;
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
using Winhance.TestSupport;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class HeadlessCliServiceTests
{
    private readonly Mock<ICatalogSettingsRegistry> _registry = new();
    private readonly Mock<ICatalogSettingStateProvider> _stateProvider = new();
    private readonly Mock<IConfigMigrationService> _migration = new();
    private readonly Mock<IFileSystemService> _files = new();
    private readonly Mock<IFileStore> _fileStore = new();
    private readonly Mock<IAutounattendReader> _reader = new();
    private readonly Mock<IAutounattendWriter> _writer = new();
    private readonly Mock<IAnswerFileValidator> _validator = new();
    private readonly ConfigImportState _importState = new();
    private readonly Mock<IConfigurationApplicationBridgeService> _bridge = new();
    private readonly Mock<IWindowsAppsService> _windowsApps = new();
    private readonly Mock<IWindowsAppUninstallService> _windowsUninstall = new();
    private readonly Mock<IInstalledAppsService> _installedApps = new();
    private readonly Mock<IExternalAppsService> _externalApps = new();
    private readonly Mock<IInstallOptionsService> _installOptions = new();
    private readonly Mock<IAppInstallationService> _appInstall = new();
    private readonly Mock<IWindowsUIManagementService> _uiManagement = new();
    private readonly Mock<IExplorerRestartService> _explorerRestart = new();
    private readonly Mock<IPendingRestartService> _pendingRestart = new();
    private readonly Mock<IProcessRestartManager> _processRestart = new();
    private readonly Mock<ILogService> _log = new();

    private readonly Dictionary<string, string> _virtualFiles = new(StringComparer.OrdinalIgnoreCase);

    public HeadlessCliServiceTests()
    {
        _registry.Setup(r => r.GetAll(It.IsAny<CatalogScope>())).Returns(SettingCatalog.ByFeature);
        _files.UseVirtualFiles(_virtualFiles);
        _fileStore.Setup(s => s.LoadAsync(It.IsAny<SelectionSet>()))
            .ReturnsAsync((SelectionSet set) => set);
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), It.IsAny<string>()))
            .ReturnsAsync((SelectionSet _, CatalogScope _, string path) =>
            {
                _virtualFiles[path] = "<unattend />";
                return path;
            });
        _validator.Setup(v => v.ValidateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnswerFileReport(Array.Empty<AnswerFileFinding>()));
        _explorerRestart.Setup(e => e.RestartAsync())
            .ReturnsAsync(OperationResult.Succeeded());
    }

    private HeadlessCliService Sut() => new(
        _registry.Object,
        _stateProvider.Object,
        Mock.Of<IWindowsVersionService>(w => w.GetWindowsBuildNumber() == 26300),
        Mock.Of<IHardwareDetectionService>(),
        _migration.Object,
        _files.Object,
        _fileStore.Object,
        _reader.Object,
        _writer.Object,
        _validator.Object,
        _importState,
        _bridge.Object,
        _windowsApps.Object,
        _windowsUninstall.Object,
        _externalApps.Object,
        _installedApps.Object,
        _installOptions.Object,
        _appInstall.Object,
        _uiManagement.Object,
        _explorerRestart.Object,
        _pendingRestart.Object,
        _processRestart.Object,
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
        string? writtenPath = null;
        _writer.Setup(w => w.WriteAsync(
                It.IsAny<SelectionSet>(),
                It.IsAny<CatalogScope>(),
                It.Is<string>(p => p.StartsWith(outputPath + ".tmp-", StringComparison.Ordinal))))
            .Callback<SelectionSet, CatalogScope, string>((s, sc, p) =>
            {
                capturedSet = s;
                capturedScope = sc;
                writtenPath = p;
                _virtualFiles[p] = "<unattend />";
            })
            .ReturnsAsync((SelectionSet _, CatalogScope _, string p) => p);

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
        writtenPath.Should().NotBeNull();
        _validator.Verify(v => v.ValidateAsync(writtenPath!, It.IsAny<CancellationToken>()), Times.Once);
        _files.Verify(f => f.MoveFileReplacing(writtenPath!, outputPath), Times.Once);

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
    public async Task GenerateAutounattendAsync_ValidationError_ReturnsOneAndPreservesExistingOutput()
    {
        const string outputPath = @"C:\out\autounattend.xml";
        _virtualFiles[outputPath] = "<existing-good-xml />";
        _validator.Setup(v => v.ValidateAsync(
                It.Is<string>(p => p.StartsWith(outputPath + ".tmp-", StringComparison.Ordinal)),
                It.IsAny<CancellationToken>()))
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
        _writer.Verify(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath), Times.Never);
        _files.Verify(f => f.MoveFileReplacing(It.IsAny<string>(), outputPath), Times.Never);
        _files.Verify(f => f.DeleteFile(It.Is<string>(p => p.StartsWith(outputPath + ".tmp-", StringComparison.Ordinal))), Times.Once);
        _virtualFiles[outputPath].Should().Be("<existing-good-xml />");
    }

    [Fact]
    public async Task GenerateAutounattendAsync_WithXmlInputFile_ReadsEmbeddedConfigAndLoadsCarriedFiles()
    {
        const string xmlPath = @"C:\in\existing.xml";
        const string outputPath = @"C:\out\autounattend.xml";
        _virtualFiles[xmlPath] = "<unattend />";
        _reader.Setup(r => r.ReadAsync(xmlPath))
            .ReturnsAsync(new WinhanceAnswerFile("26.12.08", new WinhanceConfigFile { TargetBuild = 22631 }));

        CatalogScope? capturedScope = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath))
            .Callback<SelectionSet, CatalogScope, string>((_, sc, _) => capturedScope = sc)
            .ReturnsAsync(outputPath);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(outputPath, ConfigPath: xmlPath),
            output,
            error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _reader.Verify(r => r.ReadAsync(xmlPath), Times.Once);
        _fileStore.Verify(s => s.LoadAsync(It.IsAny<SelectionSet>()), Times.Once);
        capturedScope.Should().NotBeNull();
        capturedScope!.Value.TargetBuild.Should().Be(WindowsReleases.TargetOf(22631));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyConfigAsync_MissingDiagnostics_OnlyAppliesWhenAlreadyEnabled(bool enabled)
    {
        const string path = "partial.winhance";
        _registry.Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        _registry.Setup(r => r.GetFeatureIdForSetting("privacy-diagnostics")).Returns(FeatureIds.Privacy);
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                ["privacy-diagnostics"] = new() { Success = true, IsEnabled = enabled },
            });
        var config = ConfigFile.Optimize(true, false, FeatureIds.Privacy,
            new ConfigurationItem { Id = "privacy-improve-inking-typing", IsSelected = true });
        _virtualFiles[path] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);
        _bridge.Setup(b => b.ApplyConfigurationSectionAsync(
            It.IsAny<ConfigSection>(), It.IsAny<string>(),
            It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()))
            .ReturnsAsync(true);
        using var error = new StringWriter();

        var result = await Sut().ApplyConfigAsync(path, TextWriter.Null, error);

        result.Should().Be(enabled ? 0 : 1);
        if (!enabled)
            error.ToString().Should().Contain("review the dependencies");
        _bridge.Verify(b => b.ApplyConfigurationSectionAsync(
            It.IsAny<ConfigSection>(), It.IsAny<string>(),
            It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()),
            enabled ? Times.Once() : Times.Never());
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

    [Fact]
    public async Task ApplyConfigAsync_UnsupportedConfigVersion_ReturnsOneAndWritesError()
    {
        const string configPath = @"C:\in\legacy.winhance";
        _virtualFiles[configPath] = """{"Version":"1.0"}""";

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(1);
        error.ToString().Should().Contain("1.0");
        _migration.Verify(m => m.MigrateConfig(It.IsAny<WinhanceConfigFile>()), Times.Never);
        _bridge.Verify(
            b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()),
            Times.Never);
    }

    [Fact]
    public async Task ApplyConfigAsync_SectionWithIsIncludedFalseAndNullCollections_AppliesSectionWithoutThrowing()
    {
        const string configPath = @"C:\in\malformed.winhance";
        _virtualFiles[configPath] = """
            {
              "Version": "2.0",
              "WindowsApps": null,
              "ExternalApps": null,
              "Optimize": {
                "IsIncluded": false,
                "Features": {
                  "Privacy": {
                    "IsIncluded": false,
                    "Items": [
                      { "Id": "privacy-telemetry", "Name": "Telemetry", "IsSelected": true }
                    ]
                  },
                  "Empty": {
                    "IsIncluded": true,
                    "Items": null
                  }
                }
              }
            }
            """;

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
        _bridge.Verify(
            b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                "Optimize.Privacy",
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()),
            Times.Once);
        _bridge.Verify(
            b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                "Optimize.Empty",
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>?>()),
            Times.Never);
    }

    [Fact]
    public async Task ApplyConfigAsync_WindowsAppsRemoval_TreatsNullIsSelectedAsSelectedAndSkipsFalse()
    {
        const string configPath = @"C:\in\winapps.winhance";
        var config = new WinhanceConfigFile
        {
            WindowsApps = new ConfigSection
            {
                IsIncluded = false,
                Items =
                [
                    new ConfigurationItem { Id = "app-null", Name = "NullSelected", IsSelected = null },
                    new ConfigurationItem { Id = "app-true", Name = "TrueSelected", IsSelected = true },
                    new ConfigurationItem { Id = "app-false", Name = "FalseSelected", IsSelected = false },
                ]
            }
        };
        _virtualFiles[configPath] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);

        var appNull = new ItemDefinition { Id = "app-null", Name = "NullSelected", Description = "NullSelected" };
        var appTrue = new ItemDefinition { Id = "app-true", Name = "TrueSelected", Description = "TrueSelected" };
        _windowsApps.Setup(w => w.GetAppByIdAsync("app-null")).ReturnsAsync(appNull);
        _windowsApps.Setup(w => w.GetAppByIdAsync("app-true")).ReturnsAsync(appTrue);

        List<ItemDefinition>? removed = null;
        _windowsUninstall.Setup(u => u.UninstallAppsInParallelAsync(It.IsAny<List<ItemDefinition>>(), true))
            .Callback<List<ItemDefinition>, bool>((apps, _) => removed = apps)
            .ReturnsAsync(OperationResult<int>.Succeeded(2));

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        removed.Should().NotBeNull();
        removed!.Select(a => a.Id).Should().Equal("app-null", "app-true");
        _windowsApps.Verify(w => w.GetAppByIdAsync("app-false"), Times.Never);
        output.ToString().Should().Contain("Removed 2 Windows app(s).");
    }

    [Theory]
    [InlineData(InstallArchitecture.Default, 0)]
    [InlineData(InstallArchitecture.X86, 1)]
    public async Task ApplyConfigAsync_InstalledPackage_OnlyReinstallsWithExplicitOptions(InstallArchitecture architecture, int expected)
    {
        const string path = "repeat.winhance";
        const string id = "winget-Gyan.FFmpeg";
        var config = new WinhanceConfigFile
        {
            ExternalApps = new ConfigSection
            {
                IsIncluded = true,
                Items = [new() { Id = id, IsSelected = true }, new() { Id = id, IsSelected = true }],
            },
        };
        _virtualFiles[path] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);
        _externalApps.Setup(e => e.GetAppsAsync()).ReturnsAsync([]);
        _installOptions.Setup(o => o.EffectiveFor(id)).Returns(InstallOptions.Default with { Architecture = architecture });
        _installedApps.Setup(s => s.GetInstalledAppsAsync(
            It.Is<IReadOnlyList<ItemDefinition>>(apps => apps.Count == 1 && apps[0].Id == id),
            StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], false, new Dictionary<string, bool> { [id] = true }));
        _appInstall.Setup(i => i.InstallAppAsync(It.IsAny<ItemDefinition>(), null, false))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));

        using var output = new StringWriter();
        var result = await Sut().ApplyConfigAsync(path, output, TextWriter.Null);

        result.Should().Be(0);
        _appInstall.Verify(i => i.InstallAppAsync(It.IsAny<ItemDefinition>(), null, false), Times.Exactly(expected));
        if (expected == 0)
            output.ToString().Should().Contain("already installed");
    }

    [Fact]
    public async Task ApplyConfigAsync_ExternalAppsWithInstallOptionsAndSelfPackage_ScopesSessionAndSkipsSelf()
    {
        const string configPath = @"C:\in\extapps.winhance";
        var carriedOptions = new InstallOptionsStore
        {
            Defaults = InstallOptions.Default with { Architecture = InstallArchitecture.X86 }
        };
        var config = new WinhanceConfigFile
        {
            AppInstallOptions = carriedOptions,
            ExternalApps = new ConfigSection
            {
                IsIncluded = false,
                Items =
                [
                    new ConfigurationItem { Id = "winget-memstechtips.Winhance", Name = "Winhance", IsSelected = null },
                    new ConfigurationItem { Id = "firefox", Name = "Firefox", IsSelected = null },
                    new ConfigurationItem { Id = "skipped-app", Name = "Skipped", IsSelected = false },
                ]
            }
        };
        _virtualFiles[configPath] = JsonSerializer.Serialize(config, ConfigFileConstants.JsonOptions);

        var firefox = new ItemDefinition { Id = "firefox", Name = "Firefox", Description = "Firefox" };
        _externalApps.Setup(e => e.GetAppsAsync()).ReturnsAsync([firefox]);
        _installOptions.Setup(o => o.EffectiveFor("firefox")).Returns(carriedOptions.Defaults);

        var events = new List<string>();
        _installOptions.Setup(o => o.BeginSession(It.IsAny<InstallOptionsStore>()))
            .Callback<InstallOptionsStore>(opts =>
            {
                opts.Defaults.Architecture.Should().Be(InstallArchitecture.X86);
                events.Add("begin");
            });
        _appInstall.Setup(i => i.InstallAppAsync(firefox, null, false))
            .Callback(() => events.Add("install:firefox"))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        _installOptions.Setup(o => o.EndSession())
            .Callback(() => events.Add("end"));

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        events.Should().Equal("begin", "install:firefox", "end");
        _appInstall.Verify(i => i.InstallAppAsync(It.IsAny<ItemDefinition>(), null, false), Times.Once);
        output.ToString().Should().Contain("winget-memstechtips.Winhance");
        output.ToString().Should().Contain("Installed 1 external app(s).");
    }

    [Fact]
    public async Task ApplyConfigAsync_AfterSectionsApply_FlushesRegionalBroadcastReportsNotAppliedAndRestartsRunningExplorer()
    {
        const string configPath = @"C:\in\flush.winhance";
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
            .Callback(() => _importState.ReportNotApplied("Privacy: skipped test setting"))
            .ReturnsAsync(true);
        _uiManagement.Setup(u => u.IsProcessRunning("explorer")).Returns(true);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _importState.IsActive.Should().BeFalse();
        _uiManagement.Verify(u => u.BroadcastRegionalSettingChange(), Times.Once);
        _explorerRestart.Verify(e => e.RestartAsync(), Times.Once);
        output.ToString().Should().Contain("Privacy: skipped test setting");
        output.ToString().Should().Contain("Restarted Explorer.");
    }

    [Fact]
    public async Task ApplyConfigAsync_WhenExplorerNotRunning_SkipsExplorerRestartAndLogsMessage()
    {
        const string configPath = @"C:\in\no-explorer.winhance";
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
            .ReturnsAsync(true);
        _uiManagement.Setup(u => u.IsProcessRunning("explorer")).Returns(false);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().ApplyConfigAsync(configPath, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _explorerRestart.Verify(e => e.RestartAsync(), Times.Never);
        output.ToString().Should().Contain("Explorer is not running");
    }

    [Fact]
    public async Task GenerateAutounattendAsync_WithBaseConfigAndWinhanceAutounattendOverlay_MergesSettingsAppsAndOverrides()
    {
        const string basePath = @"C:\in\base.winhance";
        const string overlayPath = @"C:\in\auto.winhance";
        const string outputPath = @"C:\out\autounattend.xml";

        var baseConfig = new WinhanceConfigFile
        {
            TargetBuild = 22631,
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new()
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "privacy-location-services", Name = "Location Services", IsSelected = true }]
                    }
                }
            },
            Autounattend = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Windows Features"] = new()
                    {
                        IsIncluded = true,
                        Items =
                        [
                            new ConfigurationItem { Id = "autounattend-netfx3", Name = "NetFx3", IsSelected = false },
                            new ConfigurationItem { Id = "autounattend-edition", Name = "Edition", SelectedIndex = 0 }
                        ]
                    }
                }
            },
            WindowsApps = new ConfigSection
            {
                IsIncluded = true,
                Items = [new ConfigurationItem { Id = "Microsoft.BingNews", Name = "News", IsSelected = true }]
            },
            ExternalApps = new ConfigSection
            {
                IsIncluded = true,
                Items = [new ConfigurationItem { Id = "Mozilla.Firefox", Name = "Firefox", IsSelected = true, WinGetPackageId = "Mozilla.Firefox" }]
            },
            AppInstallOptions = new InstallOptionsStore
            {
                Defaults = InstallOptions.Default with { Architecture = InstallArchitecture.X64 }
            }
        };

        var overlayConfig = new WinhanceConfigFile
        {
            TargetBuild = 26100,
            Autounattend = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Windows Features"] = new()
                    {
                        IsIncluded = true,
                        Items =
                        [
                            new ConfigurationItem { Id = "autounattend-netfx3", Name = "NetFx3", IsSelected = true },
                            new ConfigurationItem { Id = "autounattend-disk-number", Name = "Disk", Text = "1" }
                        ]
                    }
                }
            }
        };

        _virtualFiles[basePath] = JsonSerializer.Serialize(baseConfig, ConfigFileConstants.JsonOptions);
        _virtualFiles[overlayPath] = JsonSerializer.Serialize(overlayConfig, ConfigFileConstants.JsonOptions);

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
            ConfigPath: basePath,
            SettingOverrides: ["autounattend-edition=1"],
            AutounattendConfigPath: overlayPath);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(request, output, error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _migration.Verify(m => m.MigrateConfig(It.IsAny<WinhanceConfigFile>()), Times.Exactly(2));

        capturedScope.Should().NotBeNull();
        capturedScope!.Value.TargetBuild.Should().Be(WindowsReleases.TargetOf(26100));

        capturedSet.Should().NotBeNull();
        capturedSet!.Value("privacy-location-services").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-netfx3").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-disk-number").Should().Be(new ChoiceValue.Text("1"));
        capturedSet.Value("autounattend-edition").Should().Be(new ChoiceValue.Option(1));
        capturedSet.WindowsApps.Should().ContainSingle(a => a.Id == "Microsoft.BingNews");
        capturedSet.ExternalApps.Should().ContainSingle(a => a.Id == "Mozilla.Firefox");
        capturedSet.InstallOptions!.Defaults.Architecture.Should().Be(InstallArchitecture.X64);
    }

    [Fact]
    public async Task GenerateAutounattendAsync_WithBaseConfigAndFlatJsonAutounattendOverlay_AppliesTypedValues()
    {
        const string basePath = @"C:\in\base.winhance";
        const string overlayPath = @"C:\in\auto.json";
        const string outputPath = @"C:\out\autounattend.xml";

        var baseConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new()
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "privacy-location-services", Name = "Location Services", IsSelected = true }]
                    }
                }
            }
        };

        _virtualFiles[basePath] = JsonSerializer.Serialize(baseConfig, ConfigFileConstants.JsonOptions);
        _virtualFiles[overlayPath] = """
            {
              "autounattend-netfx3": true,
              "autounattend-edition": 1,
              "autounattend-disk-number": "0",
              "gaming-performance-autostart-delay": 5000,
              "autounattend-media-editions-list": ["Pro", "Home"],
              "autounattend-user-script-system": [
                { "type": "0", "script": "Write-Host 'sys'" }
              ]
            }
            """;

        SelectionSet? capturedSet = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath))
            .Callback<SelectionSet, CatalogScope, string>((s, _, _) => capturedSet = s)
            .ReturnsAsync(outputPath);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(outputPath, ConfigPath: basePath, AutounattendConfigPath: overlayPath),
            output,
            error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        capturedSet.Should().NotBeNull();
        capturedSet!.Value("privacy-location-services").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-netfx3").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-edition").Should().Be(new ChoiceValue.Option(1));
        capturedSet.Value("autounattend-disk-number").Should().Be(new ChoiceValue.Text("0"));
        capturedSet.Value("gaming-performance-autostart-delay").Should().Be(new ChoiceValue.Number(5000));
        capturedSet.Value("autounattend-media-editions-list").Should().BeEquivalentTo(new ChoiceValue.Keys(["Pro", "Home"]));

        var sysList = capturedSet.Value("autounattend-user-script-system").Should().BeOfType<ChoiceValue.List>().Subject;
        sysList.Rows.Should().ContainSingle();
        sysList.Rows[0].Values["type"].Should().Be("0");
        sysList.Rows[0].Values["script"].Should().Be("Write-Host 'sys'");
    }

    [Fact]
    public async Task GenerateAutounattendAsync_StandaloneFlatJsonAutounattendConfig_GeneratesWithoutBaseConfig()
    {
        const string overlayPath = @"C:\in\auto.json";
        const string outputPath = @"C:\out\autounattend.xml";

        _virtualFiles[overlayPath] = """
            {
              "autounattend-netfx3": true,
              "autounattend-disk-number": "$$VT_WINDOWS_DISK_1ST_NONUSB$$"
            }
            """;

        SelectionSet? capturedSet = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath))
            .Callback<SelectionSet, CatalogScope, string>((s, _, _) => capturedSet = s)
            .ReturnsAsync(outputPath);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(outputPath, AutounattendConfigPath: overlayPath),
            output,
            error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        capturedSet.Should().NotBeNull();
        capturedSet!.Value("autounattend-netfx3").Should().Be(new ChoiceValue.Toggle(true));
        capturedSet.Value("autounattend-disk-number").Should().Be(new ChoiceValue.Text("$$VT_WINDOWS_DISK_1ST_NONUSB$$"));
    }

    [Fact]
    public async Task GenerateAutounattendAsync_WithXmlAutounattendConfigOverlay_ReadsEmbeddedConfigAndMerges()
    {
        const string basePath = @"C:\in\base.winhance";
        const string overlayXml = @"C:\in\overlay.xml";
        const string outputPath = @"C:\out\autounattend.xml";

        _virtualFiles[basePath] = JsonSerializer.Serialize(new WinhanceConfigFile { TargetBuild = 22631 }, ConfigFileConstants.JsonOptions);
        _virtualFiles[overlayXml] = "<unattend />";
        _reader.Setup(r => r.ReadAsync(overlayXml))
            .ReturnsAsync(new WinhanceAnswerFile("26.12.09", new WinhanceConfigFile
            {
                TargetBuild = 26100,
                Autounattend = new FeatureGroupSection
                {
                    IsIncluded = true,
                    Features = new Dictionary<string, ConfigSection>
                    {
                        ["Windows Features"] = new()
                        {
                            IsIncluded = true,
                            Items = [new ConfigurationItem { Id = "autounattend-netfx3", Name = "NetFx3", IsSelected = true }]
                        }
                    }
                }
            }));

        SelectionSet? capturedSet = null;
        CatalogScope? capturedScope = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<SelectionSet>(), It.IsAny<CatalogScope>(), outputPath))
            .Callback<SelectionSet, CatalogScope, string>((s, sc, _) =>
            {
                capturedSet = s;
                capturedScope = sc;
            })
            .ReturnsAsync(outputPath);

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(outputPath, ConfigPath: basePath, AutounattendConfigPath: overlayXml),
            output,
            error);

        exitCode.Should().Be(0);
        error.ToString().Should().BeEmpty();
        _reader.Verify(r => r.ReadAsync(overlayXml), Times.Once);
        capturedScope!.Value.TargetBuild.Should().Be(WindowsReleases.TargetOf(26100));
        capturedSet!.Value("autounattend-netfx3").Should().Be(new ChoiceValue.Toggle(true));
    }

    [Fact]
    public async Task GenerateAutounattendAsync_MissingAutounattendConfigFile_ReturnsOne()
    {
        const string missingPath = @"C:\in\missing-auto.json";

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(@"C:\out\autounattend.xml", AutounattendConfigPath: missingPath),
            output,
            error);

        exitCode.Should().Be(1);
        error.ToString().Should().Contain(missingPath);
    }

    [Theory]
    [InlineData("""{ "unknown-setting-id": true }""", "unknown-setting-id")]
    [InlineData("""{ "autounattend-netfx3": "notabool" }""", "autounattend-netfx3")]
    [InlineData("""{ "autounattend-edition": 999 }""", "autounattend-edition")]
    [InlineData("""[1, 2, 3]""", "JSON object")]
    public async Task GenerateAutounattendAsync_InvalidAutounattendConfigJson_ReturnsOne(string json, string expectedErrorFragment)
    {
        const string overlayPath = @"C:\in\bad-auto.json";
        _virtualFiles[overlayPath] = json;

        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await Sut().GenerateAutounattendAsync(
            new HeadlessAutounattendRequest(@"C:\out\autounattend.xml", AutounattendConfigPath: overlayPath),
            output,
            error);

        exitCode.Should().Be(1);
        error.ToString().Should().Contain(expectedErrorFragment);
    }
}
