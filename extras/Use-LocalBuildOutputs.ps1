# Shared SMB network-share build redirection and VS/MSBuild lookup for Winhance build/test scripts.
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

function Find-MSBuild {
    $vswherePath = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswherePath) {
        $found = & $vswherePath -latest -requires Microsoft.Component.MSBuild -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
        if ($found -and (Test-Path $found)) { return $found }
    }
    foreach ($ver in @("18", "2022")) {
        foreach ($edition in @("Community", "Professional", "Enterprise")) {
            $path = "${env:ProgramFiles}\Microsoft Visual Studio\$ver\$edition\MSBuild\Current\Bin\MSBuild.exe"
            if (Test-Path $path) { return $path }
        }
    }
    return $null
}

$driveLetter = if ($RepoRoot -match '^([A-Za-z]):\\') { $Matches[1] } else { $null }
$repoIsRemote = $driveLetter -and `
    ((Get-PSDrive $driveLetter -ErrorAction SilentlyContinue).DisplayRoot -like '\\*')

if (-not $repoIsRemote) {
    return
}

$localBuildRoot = Join-Path $env:LOCALAPPDATA 'Winhance-dev\build'
$null = New-Item -ItemType Directory -Path $localBuildRoot -Force
$env:WINHANCE_LOCAL_BUILD_ROOT = $localBuildRoot
Write-Host "  repo on network share - redirecting build outputs to $localBuildRoot" -ForegroundColor Cyan

# Strip any leaked in-tree obj\ / bin\ on the share (left by a non-redirected build - VS, a bare
# dotnet build, or an earlier run of these scripts before this fix). Best-effort: a dir we cannot
# delete is surfaced as a warning rather than aborting the run.
$leaked = 0
foreach ($area in @('src', 'tests')) {
    Get-ChildItem -Path (Join-Path $RepoRoot $area) -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        foreach ($sub in @('obj', 'bin')) {
            $stale = Join-Path $_.FullName $sub
            if (Test-Path $stale) {
                if ($leaked -eq 0) {
                    Write-Host "  stripping leaked in-tree obj\ / bin\ on the share:" -ForegroundColor Cyan
                }
                Write-Host "    removing $stale" -ForegroundColor DarkGray
                Remove-Item -Recurse -Force $stale -ErrorAction SilentlyContinue
                if (Test-Path $stale) {
                    Write-Host "    WARNING: could not remove $stale (permission?); a build may still pull stale files from it" -ForegroundColor Yellow
                }
                $leaked++
            }
        }
    }
}
