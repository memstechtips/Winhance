using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Localization;
using Xunit;

namespace Winhance.Core.Tests.Catalog;

public class AdditionalCustomizationOptionsTests
{
    private static readonly WinBuild Build = new(26300, 9457);

    [Fact]
    public void NavRecycleBin_CatalogDefinitionAndOperations_MatchSpec()
    {
        const string id = "explorer-customization-nav-recycle-bin";
        const string path = @"HKEY_CURRENT_USER\Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}";
        const string valueName = "System.IsPinnedToNameSpaceTree";

        var setting = SettingCatalog.ById[id];
        Assert.Equal(LocKey.SettingGroup.NavigationPane, setting.Display.GroupName);
        Assert.Equal("26.12.15", setting.Display.AddedInVersion);
        Assert.True(setting.Display.IsSubjectivePreference);
        Assert.Equal("Explorer", Assert.IsType<RestartProcess>(setting.Apply.Restart).Name);

        var target = Assert.IsType<RegTarget>(Assert.Single(setting.Targets));
        Assert.Equal(new[] { path }, target.Paths);
        Assert.Equal(valueName, target.ValueName);
        Assert.Equal(RegistryValueKind.DWord, target.Type);

        var on = setting.States.Single(s => s.Label == LocKey.Common.Enabled);
        var off = setting.States.Single(s => s.Label == LocKey.Common.Disabled);
        Assert.False(on.IsFallback);
        Assert.True(off.IsFallback);
        Assert.True(off.HasRole(RoleKind.WindowsDefault, Build));

        Assert.True(on.Set[valueName].Matches(1, true));
        Assert.False(on.Set[valueName].Matches(0, true));
        Assert.False(on.Set[valueName].Matches(null, false));

        Assert.True(off.Set[valueName].Matches(0, true));
        Assert.True(off.Set[valueName].Matches(null, false));
        Assert.False(off.Set[valueName].Matches(1, true));

        var enableOp = Assert.IsType<RegistryWriteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, true, null, false, Build)!));
        Assert.Equal(path, enableOp.Path);
        Assert.Equal(valueName, enableOp.Target.ValueName);
        Assert.Equal(1, Assert.IsType<int>(enableOp.Value));

        var disableOp = Assert.IsType<RegistryDeleteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, false, null, false, Build)!));
        Assert.Equal(path, disableOp.Path);
        Assert.Equal(valueName, disableOp.Target.ValueName);

        var resetOp = Assert.IsType<RegistryDeleteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, true, null, true, Build)!));
        Assert.Equal(path, resetOp.Path);
        Assert.Equal(valueName, resetOp.Target.ValueName);
    }

    [Theory]
    [InlineData(
        "privacy-show-lock-screen",
        @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Personalization",
        "NoLockScreen")]
    [InlineData(
        "theme-signin-acrylic-blur",
        @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\System",
        "DisableAcrylicBackgroundOnLogon")]
    public void GroupPolicyEnabledByDefaultToggle_DefinitionAndOperations_MatchSpec(
        string id, string path, string valueName)
    {
        var setting = SettingCatalog.ById[id];
        Assert.Null(setting.UiParentId);
        Assert.Equal("26.12.15", setting.Display.AddedInVersion);
        Assert.True(setting.Display.IsSubjectivePreference);

        var target = Assert.IsType<RegTarget>(Assert.Single(setting.Targets));
        Assert.Equal(new[] { path }, target.Paths);
        Assert.Equal(valueName, target.ValueName);
        Assert.Equal(RegistryValueKind.DWord, target.Type);
        Assert.True(target.IsGroupPolicy);

        var on = setting.States.Single(s => s.Label == LocKey.Common.Enabled);
        var off = setting.States.Single(s => s.Label == LocKey.Common.Disabled);
        Assert.False(on.IsFallback);
        Assert.True(on.HasRole(RoleKind.WindowsDefault, Build));
        Assert.True(off.IsFallback);

        Assert.True(on.Set[valueName].Matches(0, true));
        Assert.True(on.Set[valueName].Matches(null, false));
        Assert.False(on.Set[valueName].Matches(1, true));

        Assert.True(off.Set[valueName].Matches(1, true));
        Assert.False(off.Set[valueName].Matches(0, true));
        Assert.False(off.Set[valueName].Matches(null, false));

        var enableOp = Assert.IsType<RegistryDeleteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, true, null, false, Build)!));
        Assert.Equal(path, enableOp.Path);
        Assert.Equal(valueName, enableOp.Target.ValueName);

        var disableOp = Assert.IsType<RegistryWriteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, false, null, false, Build)!));
        Assert.Equal(path, disableOp.Path);
        Assert.Equal(valueName, disableOp.Target.ValueName);
        Assert.Equal(1, Assert.IsType<int>(disableOp.Value));

        var resetOp = Assert.IsType<RegistryDeleteOp>(Assert.Single(ApplyRequestResolver.Resolve(id, false, null, true, Build)!));
        Assert.Equal(path, resetOp.Path);
        Assert.Equal(valueName, resetOp.Target.ValueName);
    }
}
