using System.Text;
using FluentAssertions;
using Winhance.Infrastructure.Features.Autounattend.ScriptSections;
using Xunit;

namespace Winhance.Infrastructure.Tests.Autounattend;

public class ScriptPreambleSectionTests
{
    private static string HelpersCalledBy(string script)
    {
        var sb = new StringBuilder();
        ScriptPreambleSection.AppendHelperFunctions(sb, script);
        return sb.ToString();
    }

    private static int DefinedFunctions(string output) => output.Split("\nfunction ").Length - 1;

    [Fact]
    public void AppendHeader_GeneratedScript_ContainsSynopsisParamAndExamples()
    {
        var sb = new StringBuilder();
        ScriptPreambleSection.AppendHeader(sb);
        var output = sb.ToString();
        output.Should().Contain(".SYNOPSIS").And.Contain("Winhance")
            .And.Contain("param(").And.Contain("[switch]$UserCustomizations")
            .And.Contain(".EXAMPLE").And.Contain("Winhancements.ps1");
    }

    [Fact]
    public void AppendLoggingSetup_GeneratedScript_ContainsLogPathWriteLogAndModeDetection()
    {
        var sb = new StringBuilder();
        ScriptPreambleSection.AppendLoggingSetup(sb);
        var output = sb.ToString();
        output.Should().Contain("$LogPath").And.Contain("Winhancements.txt")
            .And.Contain("function Write-Log").And.Contain("[string]$Message")
            .And.Contain("$UserCustomizations").And.Contain("User Customizations Only").And.Contain("System Customizations");
    }

    [Theory]
    [InlineData("Get-TargetUser")]
    [InlineData("Get-UserSID")]
    [InlineData("Set-RegistryValue")]
    [InlineData("Remove-RegistryValue")]
    [InlineData("Remove-RegistryKey")]
    [InlineData("New-RegistryKey")]
    [InlineData("Set-BinaryBit")]
    [InlineData("Set-BinaryByte")]
    [InlineData("Set-RegistryCompositeValue")]
    [InlineData("Set-RegistryStringFlag")]
    [InlineData("Open-RegistryKeyForAcl")]
    [InlineData("Unlock-RegistryKey")]
    [InlineData("Lock-RegistryKey")]
    [InlineData("Start-ProcessAsUser")]
    public void AppendHelperFunctions_ACallWritesThatHelperOnce(string name)
    {
        var output = HelpersCalledBy($"{name} -Path 'HKCU:\\Software\\Winhance' -Description 'test'");

        output.Split($"function {name} {{").Should().HaveCount(2, $"{name} must be defined exactly once");
    }

    // PowerShell ends a here-string only on a line whose first character is the terminator, and this helper
    // carries a whole C# file inside one.
    [Fact]
    public void AppendHelperFunctions_DesktopTypeHelper_ClosesItsHereStringAtColumnZero()
    {
        var output = HelpersCalledBy("Add-WinhanceDesktopType");

        output.Should().Contain("function Add-WinhanceDesktopType {")
            .And.Contain("namespace Winhance.Desktop")
            .And.Contain("\n'@")
            .And.NotContain("\n '@");
    }

    [Fact]
    public void AppendHelperFunctions_WritesOnlyTheHelpersTheScriptCalls()
    {
        var output = HelpersCalledBy("Set-RegistryValue -Path 'HKLM:\\SOFTWARE\\Winhance' -Name 'V' -Type 'DWord' -Value 1 -Description 'test'");

        output.Should().Contain("function Set-RegistryValue {");
        DefinedFunctions(output).Should().Be(1);
    }

    [Fact]
    public void AppendHelperFunctions_ALockCall_AlsoWritesTheHelperItCalls_InDeclaredOrder()
    {
        var output = HelpersCalledBy("Lock-RegistryKey -Path 'HKLM:\\SYSTEM\\Winhance' -Description 'test'");

        DefinedFunctions(output).Should().Be(2);
        output.IndexOf("function Open-RegistryKeyForAcl {", StringComparison.Ordinal)
            .Should().BeGreaterThanOrEqualTo(0)
            .And.BeLessThan(output.IndexOf("function Lock-RegistryKey {", StringComparison.Ordinal));
    }

    [Fact]
    public void AppendHelperFunctions_MatchesACallInAnyCase_ButNotInsideALongerName()
    {
        var output = HelpersCalledBy("unlock-registrykey -Path 'HKLM:\\SYSTEM\\Winhance' -Description 'test'");

        output.Should().Contain("function Unlock-RegistryKey {")
            .And.Contain("function Open-RegistryKeyForAcl {")
            .And.NotContain("function Lock-RegistryKey {");
    }

    [Theory]
    [InlineData("Set-RegistryValueX -Path 'HKLM:\\SOFTWARE\\Winhance'")]
    [InlineData("function Set-RegistryValue { param($Path) }")]
    [InlineData("Write-Log \"nothing to do\" \"INFO\"")]
    public void AppendHelperFunctions_WritesNothingForAScriptThatCallsNoHelper(string script)
    {
        HelpersCalledBy(script).Should().BeEmpty();
    }

    [Fact]
    public void AppendHelperFunctions_StartProcessAsUser_CarriesItsWin32Interop()
    {
        var output = HelpersCalledBy("$success = Start-ProcessAsUser -CommandLine $cmdLine");

        output.Should().Contain("DllImport")
            .And.Contain("advapi32.dll")
            .And.Contain("CreateProcessAsUserW")
            .And.Contain("WTSGetActiveConsoleSessionId");
    }

    [Fact]
    public void AppendCompletionBlock_GeneratedScript_ContainsCompletedMessageAndSeparators()
    {
        var sb = new StringBuilder();
        ScriptPreambleSection.AppendCompletionBlock(sb);
        sb.ToString().Should().Contain("Script Completed").And.Contain("SUCCESS").And.Contain("================");
    }
}
