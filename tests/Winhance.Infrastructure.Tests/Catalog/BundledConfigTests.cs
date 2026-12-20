using System.Text.Json;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Catalog;

[Collection(RepoFileWritersCollection.Name)]
public class BundledConfigTests
{
    private const string Personal = "Memory_Personal_Config.winhance";
    private const string Recommended = "Winhance_Recommended_Config.winhance";

    [Theory]
    [InlineData(Personal)]
    [InlineData(Recommended)]
    [InlineData("Winhance_Default_Config_Windows10_22H2.winhance")]
    [InlineData("Winhance_Default_Config_Windows11_25H2.winhance")]
    public void SettingSections_BundledConfig_ListsEachCurrentIdOnceInItsOwnFeature(string file)
    {
        var config = Read(file);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in config.SettingSections())
        {
            Assert.Equal(FeatureDefinitions.OptimizeFeatures.Contains(section.Feature) ? "Optimize" : "Customize", section.Group);
            foreach (var item in section.Items)
            {
                Assert.True(seen.Add(item.Id), $"Duplicate setting {item.Id}");
                Assert.True(SettingCatalog.FeatureById.TryGetValue(item.Id, out var feature), $"Retired or aliased setting {item.Id}");
                Assert.Equal(feature, section.Feature);
            }
        }
    }

    [Fact]
    public void PersonalPreset_VisualCppRuntimes_KeepsX86AndX64AndOmitsArm64()
    {
        var packages = Read(Personal).ExternalApps.Items.Select(i => i.WinGetPackageId);
        Assert.DoesNotContain("Microsoft.VCRedist.2015+.arm64", packages);
        Assert.Contains("Microsoft.VCRedist.2015+.x64", packages);
        Assert.Contains("Microsoft.VCRedist.2015+.x86", packages);
    }

    [Fact]
    public void SmartAppControl_BundledPresets_OnlyPersonalTurnsItOff()
    {
        const string id = "security-smart-app-control";
        Assert.DoesNotContain(SettingCatalog.ById[id].States, state => state.HasRole(RoleKind.Recommended));
        Assert.DoesNotContain(Read(Recommended).SettingSections().SelectMany(s => s.Items), item => item.Id == id);
        Assert.Equal(0, Read(Personal).SettingSections().SelectMany(s => s.Items).Single(item => item.Id == id).SelectedIndex);
    }

    [Fact]
    public void PersonalPreset_CatalogSettings_IncludesOrExplicitlyOmitsEachSetting()
    {
        // This preset tracks a real export. Review each addition instead of silently assigning
        // someone else's language, wallpaper or a value the exporting hardware could not read.
        string[] omitted =
        [
            "ati-powerplay-setting", "gaming-task-program-data-updater", "gaming-task-windows-ai",
            "intel-graphics-power-plan", "internet-explorer-javascript-timer", "processor-core-parking-min-cores",
            "switchable-graphics-gpu-preference", "theme-wallpaper-album", "theme-wallpaper-color",
            "theme-wallpaper-interval", "theme-wallpaper-shuffle",
        ];
        var expected = SettingCatalog.ByFeature.Where(pair => FeatureDefinitions.IsSettingsFeature(pair.Key))
            .SelectMany(pair => pair.Value).Select(s => s.Id)
            .Where(id => SettingCatalog.FeatureById[id] != FeatureIds.TimeRegionLanguage || id == "region-set-time-automatically");
        var included = Read(Personal).SettingSections().SelectMany(s => s.Items).Select(i => i.Id);
        Assert.Equal(expected.Order(), included.Concat(omitted).Order());
    }

    [Theory]
    [InlineData(Personal)]
    [InlineData(Recommended)]
    public void Reconcile_BundledPreset_RequiresNoImplicitChanges(string file)
    {
        var registry = new Mock<ICatalogSettingsRegistry>();
        registry.Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        registry.Setup(r => r.GetFeatureIdForSetting(It.IsAny<string>()))
            .Returns((string id) => SettingCatalog.FeatureById.GetValueOrDefault(id));
        var config = Read(file);
        var before = States();
        if (ConfigRequirements.Reconcile(config, registry.Object, new WinBuild(26300)))
            Assert.Fail("Inconsistent dependencies: " + string.Join(", ", States().Except(before)));

        Dictionary<string, string> States() => config.SettingSections().SelectMany(s => s.Items)
            .ToDictionary(i => i.Id, i => $"{i.IsSelected}/{i.SelectedIndex}");
    }

    private static WinhanceConfigFile Read(string file) => JsonSerializer.Deserialize<WinhanceConfigFile>(
        File.ReadAllText(DefaultConfigProjection.ConfigPath(file)), ConfigFileConstants.JsonOptions)!;
}
