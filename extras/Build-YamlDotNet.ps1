# Build the same YamlDotNet sources as the development package, in a clean local directory.
# The GitHub tag and NuGet repository metadata must identify the same commit when updating this pin.
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$version = '16.3.0'
$commit = 'ae480660f4fb26f3eb0b41c1d1fcf21c0e9d9e73'
$sha256 = '702030b81e3f6fbda19428881f4d5633a854334b2b881fd1c2767148f146a4d6'
$infrastructure = Join-Path $PSScriptRoot '..\src\Winhance.Infrastructure\Winhance.Infrastructure.csproj'
$package = (Select-Xml -LiteralPath $infrastructure -XPath "//PackageReference[@Include='YamlDotNet']").Node
if ($package.Version -ne $version) {
    throw "Update the YamlDotNet source pin for package version $($package.Version) before packaging."
}

$work = Join-Path ([IO.Path]::GetTempPath()) ("wh-yaml-" + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $work
try {
    $archive = Join-Path $work 'source.zip'
    Write-Host "Building YamlDotNet $version from verified source ($commit)..."
    Invoke-WebRequest -UseBasicParsing -Uri "https://codeload.github.com/YamlDotNet/YamlDotNet/zip/$commit" -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $sha256) {
        throw "YamlDotNet archive checksum mismatch. Packaging stopped."
    }

    # Only copy library source and the published strong-name key. No upstream MSBuild tasks,
    # project files, package feeds or scripts participate in the build.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $root = "YamlDotNet-$commit/"
        $key = $zip.GetEntry($root + 'YamlDotNet.snk')
        [IO.Compression.ZipFileExtensions]::ExtractToFile($key, (Join-Path $work 'YamlDotNet.snk'))
        $count = 0
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -like "${root}YamlDotNet/*.cs") {
                # Flatten paths to avoid MAX_PATH in nested upstream directories.
                $count++
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $work "$count.cs"))
            }
        }
        if ($count -eq 0) { throw "YamlDotNet source tree missing." }
    } finally {
        $zip.Dispose()
    }

    $project = Join-Path $work 'YamlDotNet.csproj'
    Copy-Item -LiteralPath "$PSScriptRoot\YamlDotNet.csproj.in" -Destination $project
    & dotnet build $project -c Release -o "$work\out" --nologo "-p:Version=$version" -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "YamlDotNet source build failed." }
    $built = Join-Path $work 'out\YamlDotNet.dll'
    $identity = [Reflection.AssemblyName]::GetAssemblyName($built)
    if ($identity.FullName -ne 'YamlDotNet, Version=16.0.0.0, Culture=neutral, PublicKeyToken=ec19458f3c15af5e') {
        throw "Unexpected YamlDotNet assembly identity: $($identity.FullName)"
    }
    $null = New-Item -ItemType Directory -Path $OutputDirectory -Force
    $target = Join-Path $OutputDirectory 'YamlDotNet.dll'
    Copy-Item -LiteralPath $built -Destination $target -Force
    (Get-Item -LiteralPath $target).FullName
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
