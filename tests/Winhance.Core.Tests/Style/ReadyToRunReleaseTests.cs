using System.Text.RegularExpressions;
using FluentAssertions;
using Winhance.TestSupport;
using Xunit;

namespace Winhance.Core.Tests.Style;

// ReadyToRun is applied by the Publish target only. A plain build ships JIT-only DLLs, so the release script must
// publish and package the publish folder, and the project must turn ReadyToRun on outside Debug.
public class ReadyToRunReleaseTests
{
    private static readonly string Script = File.ReadAllText(
        Path.Combine(RepoPaths.SolutionDir(), "extras", "build-and-package.ps1"));

    private static readonly string Project = File.ReadAllText(
        Path.Combine(RepoPaths.SolutionDir(), "src", "Winhance.UI", "Winhance.UI.csproj"));

    [Fact]
    public void Project_PublishesReadyToRunOutsideDebug()
    {
        Project.Should().Contain("<PublishReadyToRun Condition=\"'$(Configuration)' != 'Debug'\">true</PublishReadyToRun>");
    }

    [Fact]
    public void ReleaseScript_PublishesAndPackagesThePublishFolder()
    {
        Script.Should().Contain("/t:Publish /p:Configuration=Release");
        Script.Should().MatchRegex(@"\$publishOutputPath = "".*\\win-x64\\publish""");
    }

    // An unpackaged app's .pri and .xbf files reach publish only from this package version on; without them the
    // installed app fails on "Cannot locate resource from 'ms-appx:///MainWindow.xaml'".
    [Fact]
    public void Project_ReferencesTheMsixBuildToolsThatPublishThePriAndXbfFiles()
    {
        var match = Regex.Match(Project, @"<PackageReference Include=""Microsoft\.Windows\.SDK\.BuildTools\.MSIX"" Version=""([\d.]+)""");
        match.Success.Should().BeTrue();
        Version.Parse(match.Groups[1].Value).Should().BeGreaterThanOrEqualTo(new Version(1, 7, 260930100));
    }

    [Fact]
    public void Project_AddsThePageXbfFilesToPublish()
    {
        Project.Should().Contain("<Target Name=\"PublishXbfFiles\" AfterTargets=\"ComputeResolvedFilesToPublishList\">");
        Project.Should().Contain("<ResolvedFileToPublish Include=\"@(_XbfToPublish)\" Exclude=\"@(ResolvedFileToPublish)\">");
    }

    [Fact]
    public void ReleaseScript_EmptiesPublishFirstAndFailsOnABuildFileMissingFromIt()
    {
        Script.Should().Contain("if (Test-Path $publishOutputPath) { Remove-Item -Path $publishOutputPath -Recurse -Force }");
        Script.Should().Contain("These build files are missing from the publish folder:");
        Script.IndexOf("Remove-Item -Path $publishOutputPath", StringComparison.Ordinal)
            .Should().BeLessThan(Script.IndexOf("/t:Publish", StringComparison.Ordinal));
    }

    [Fact]
    public void ReleaseScript_SignedBuild_VerifiesAppAssembliesBeforePackaging()
    {
        Project.Should().Contain("PublishReadyToRunExclude Include=");
        Project.Should().Contain("Winhance.dll;Winhance.Core.dll;Winhance.Infrastructure.dll;WindowsPackageManager.Interop.dll");
        var binaries = Script.IndexOf("$applicationBinaries = @(", StringComparison.Ordinal);
        binaries.Should().BePositive();
        var packaging = Script.IndexOf("& $innoCompiler", StringComparison.Ordinal);
        packaging.Should().BeGreaterThan(binaries);
        var step = Script[binaries..packaging];
        step.Should().Contain("'Winhance.exe', 'Winhance.dll', 'Winhance.Core.dll', 'Winhance.Infrastructure.dll', 'WindowsPackageManager.Interop.dll'");
        step.Should().Contain("Get-AuthenticodeSignature").And.Contain("Microsoft.WinUI.dll");
        step.Should().Contain("foreach ($binary in $applicationBinaries)");
        step.Should().Contain("Set-FileSignature").And.Contain("throw");
        Script.Should().Contain("Get-AuthenticodeSignature -LiteralPath $FilePath");
        Script.Should().Contain("$signature.SignerCertificate.Thumbprint -eq $thumbprint");
        Script.Should().NotContain("Continuing with unsigned");
    }

    [Fact]
    public void ReleaseScript_YamlDotNet_BuildsPinnedSourceAndVerifiesBeforeSigning()
    {
        var root = RepoPaths.SolutionDir();
        var builder = File.ReadAllText(Path.Combine(root, "extras", "Build-YamlDotNet.ps1"));
        var infrastructure = File.ReadAllText(Path.Combine(root, "src", "Winhance.Infrastructure", "Winhance.Infrastructure.csproj"));
        var version = Regex.Match(builder, @"\$version = '([\d.]+)'");
        version.Success.Should().BeTrue();
        infrastructure.Should().Contain($"<PackageReference Include=\"YamlDotNet\" Version=\"{version.Groups[1].Value}\" Condition=\"'$(WINHANCE_YAMLDOTNET_ASSEMBLY)' == ''\"");
        infrastructure.Should().Contain("<HintPath>$(WINHANCE_YAMLDOTNET_ASSEMBLY)</HintPath>");
        builder.Should().MatchRegex(@"\$commit = '[a-f0-9]{40}'").And.MatchRegex(@"\$sha256 = '[a-f0-9]{64}'");
        var verify = builder.IndexOf("Get-FileHash -LiteralPath $archive -Algorithm SHA256", StringComparison.Ordinal);
        verify.Should().BePositive();
        builder.IndexOf("OpenRead($archive)", StringComparison.Ordinal).Should().BeGreaterThan(verify);
        builder.Should().Contain("YamlDotNet.csproj.in").And.Contain("& dotnet build $project");
        var build = Script.IndexOf("$env:WINHANCE_YAMLDOTNET_ASSEMBLY = &", StringComparison.Ordinal);
        build.Should().BePositive();
        var publish = Script.IndexOf("/t:Publish", StringComparison.Ordinal);
        publish.Should().BeGreaterThan(build);
        var check = Script.IndexOf("Get-FileHash -LiteralPath $publishedYaml", StringComparison.Ordinal);
        check.Should().BeGreaterThan(publish);
        var sign = Script.IndexOf("foreach ($binary in $applicationBinaries)", StringComparison.Ordinal);
        sign.Should().BeGreaterThan(check);
        Script[check..sign].Should().Contain("-ne $yamlHash").And.Contain("throw").And.Contain("'YamlDotNet.dll'");
    }

    [Fact]
    public void Installer_UpgradePreservesPortableData()
    {
        var installer = File.ReadAllText(Path.Combine(RepoPaths.SolutionDir(), "extras", "Winhance.Installer.iss"));
        installer.Should().MatchRegex(@"CompareText\(FindRec\.Name, 'Scripts'\) <> 0\) and\s+\(CompareText\(FindRec\.Name, 'Data'\) <> 0\) then\s+DelTree");
    }

    [Fact]
    public void Installer_PackagesOneFolderOnly()
    {
        var installer = File.ReadAllText(Path.Combine(RepoPaths.SolutionDir(), "extras", "Winhance.Installer.iss"));
        Regex.Count(installer, @"^Source: ""C:\\Winhance\\src\\", RegexOptions.Multiline).Should().Be(1);
    }

    [Fact]
    public void Installer_PublishDirectory_ExcludesLeftoverBuildArtifacts()
    {
        var installer = File.ReadAllText(Path.Combine(RepoPaths.SolutionDir(), "extras", "Winhance.Installer.iss"));
        var filesLine = Regex.Match(installer, @"^Source: ""C:\\Winhance\\src\\.*$", RegexOptions.Multiline).Value;

        filesLine.Should().Contain("*.pdb")
            .And.Contain("*.xml")
            .And.Contain(@"winget-cli\winget-version.txt");
    }
}
