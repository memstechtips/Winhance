# dev-build-and-run.ps1
#
# Bumps the Winhance.UI csproj Version / FileVersion / AssemblyVersion to
# today's date (if the current value is older), builds in Debug/x64, and
# launches the fresh binary.
#
# Run from any working directory:
#   pwsh -File .\extras\dev-build-and-run.ps1
# or
#   & .\extras\dev-build-and-run.ps1
#
# Pass -Clean to wipe per-project obj/ and bin/ before the build. Default is
# incremental — much faster and survives the network-share gotchas a forced
# wipe creates (see comment on the wipe block below).
#
# On network-share repos, in-tree src\*\obj and src\*\bin are ALWAYS wiped
# before build (regardless of -Clean), because those dirs should be empty
# when WINHANCE_LOCAL_BUILD_ROOT is in effect — a populated in-tree obj/
# is a leak from VS or a bare dotnet build and causes 2k+ duplicate-
# definition errors. The local build root under $env:LOCALAPPDATA is left
# alone unless -Clean is passed.
[CmdletBinding()]
param(
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'

# Block at the end so the console window (when launched from Explorer or a
# shortcut) stays open long enough to read AND copy the build output. Fires
# on BOTH success and failure paths — on success the user usually still
# wants to see warnings, the app version that just launched, etc. Without
# this the script just blinks past on a fast clean build.
#
# We deliberately don't use ReadKey here — it intercepts Ctrl+C as "any
# key" before the terminal layer can route it to Copy-on-selection, which
# is exactly what makes "press any key to exit" prompts so frustrating
# when you want to grab the text. Sleeping in a loop instead lets the
# terminal handle Ctrl+C its normal way: copy if text is selected, send
# Break (and exit the script) if nothing is. Closing the window with the
# X button also tears the script down. No-op in non-console hosts (VS
# Code, ISE, etc.) where the window doesn't disappear on script exit
# anyway, and where the wait would be a usability bug.
function Wait-OnExit {
    param([string]$Outcome)
    if ($Host.Name -ne 'ConsoleHost') { return }
    Write-Host ""
    Write-Host ($(if ($Outcome -eq 'success') { 'Build succeeded and app launched.' } else { 'Build failed.' })) -ForegroundColor $(if ($Outcome -eq 'success') { 'Green' } else { 'Red' })
    Write-Host "Window will stay open. Select text and Ctrl+C to copy; close the window when done." -ForegroundColor Yellow
    while ($true) { Start-Sleep -Seconds 3600 }
}

$script:buildOutcome = 'failure'
$pushedLocation = $false

try {

$repoRoot   = Split-Path -Parent $PSScriptRoot
$csprojPath = Join-Path $repoRoot 'src\Winhance.UI\Winhance.UI.csproj'
. "$PSScriptRoot\Use-LocalBuildOutputs.ps1" -RepoRoot $repoRoot
$msbuild    = Find-MSBuild
$buildLogDir = Join-Path $env:LOCALAPPDATA 'Winhance-dev'
$buildLog    = Join-Path $buildLogDir 'last-build.log'
$null = New-Item -ItemType Directory -Path $buildLogDir -Force

$tfm = 'net10.0-windows10.0.19041.0'
$exeBase = if ($env:WINHANCE_LOCAL_BUILD_ROOT) { $env:WINHANCE_LOCAL_BUILD_ROOT } else { Join-Path $repoRoot 'src' }
$exePath = Join-Path $exeBase "Winhance.UI\bin\x64\Debug\$tfm\win-x64\Winhance.exe"

if (-not (Test-Path $csprojPath)) { throw "csproj not found: $csprojPath" }
if (-not $msbuild -or -not (Test-Path $msbuild)) { throw "MSBuild not found: no Visual Studio 18 or 2022 install has MSBuild" }

# Preserve UTF-8-no-BOM so PowerShell 5.1 does not add a BOM or mangle non-ASCII symbols.
$today     = Get-Date -Format 'yy.MM.dd'
$utf8NoBom = New-Object System.Text.UTF8Encoding $false
$content   = [System.IO.File]::ReadAllText($csprojPath, [System.Text.Encoding]::UTF8)
$changed   = $false

foreach ($entry in @(
    @{ Name = 'Version/FileVersion/AssemblyVersion'; Pattern = '<(Version|FileVersion|AssemblyVersion)>(\d{2}\.\d{2}\.\d{2})</\1>'; Group = 2; Replace = "<`$1>$today</`$1>"; Prefix = '' },
    @{ Name = 'InformationalVersion'; Pattern = '<InformationalVersion>v(\d{2}\.\d{2}\.\d{2})</InformationalVersion>'; Group = 1; Replace = "<InformationalVersion>v$today</InformationalVersion>"; Prefix = 'v' }
)) {
    if ($content -match $entry.Pattern) {
        $current = $matches[$entry.Group]
        if ([version]$today -gt [version]$current) {
            Write-Host "Bumping $($entry.Name) $($entry.Prefix)$current -> $($entry.Prefix)$today" -ForegroundColor Cyan
            $content = $content -replace $entry.Pattern, $entry.Replace
            $changed = $true
        } else {
            Write-Host "$($entry.Name) already current: $($entry.Prefix)$current (today: $today)" -ForegroundColor DarkGray
        }
    } else {
        Write-Host "No $($entry.Name) tag found in csproj to bump." -ForegroundColor Yellow
    }
}
if ($changed) { [System.IO.File]::WriteAllText($csprojPath, $content, $utf8NoBom) }

if ($Clean) {
    if ($env:WINHANCE_LOCAL_BUILD_ROOT) {
        if (Test-Path $env:WINHANCE_LOCAL_BUILD_ROOT) {
            Write-Host "Clean build requested - wiping $($env:WINHANCE_LOCAL_BUILD_ROOT)" -ForegroundColor Cyan
            Remove-Item -Recurse -Force $env:WINHANCE_LOCAL_BUILD_ROOT
        }
        $null = New-Item -ItemType Directory -Path $env:WINHANCE_LOCAL_BUILD_ROOT -Force
    } else {
        Write-Host "Clean build requested - wiping all per-project obj/ and bin/" -ForegroundColor Cyan
        Get-ChildItem -Path (Join-Path $repoRoot 'src') -Directory | ForEach-Object {
            foreach ($sub in @('obj', 'bin')) {
                $stale = Join-Path $_.FullName $sub
                if (Test-Path $stale) { Remove-Item -Recurse -Force $stale }
            }
        }
    }
}

Push-Location $repoRoot
$pushedLocation = $true

# Stream full MSBuild output to the console (so errors come with file/line
# context) and tee a copy to a log file for after-the-fact review.
# -v:m (minimal) is the sweet spot: shows warnings + errors with file
# paths but doesn't drown the user in build-step chatter. -restore does
# NuGet restore in the same invocation.
& $msbuild `
    'src\Winhance.UI\Winhance.UI.csproj' `
    -p:Configuration=Debug -p:Platform=x64 -restore -v:m -nologo 2>&1 |
    Tee-Object -FilePath $buildLog

if ($LASTEXITCODE -ne 0) {
    throw "MSBuild failed with exit code $LASTEXITCODE. Full log: $buildLog"
}

if (-not (Test-Path $exePath)) {
    throw "Build succeeded but exe not found at: $exePath"
}

# Output is already local (or repo is local). Launch in place — no mirror
# step needed.
$launchExe = $exePath

Write-Host "Launching: $launchExe" -ForegroundColor Green
Start-Process -FilePath $launchExe
$script:buildOutcome = 'success'

}
catch {
    Write-Host ""
    Write-Host "BUILD FAILED:" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    if ($_.ScriptStackTrace) {
        Write-Host ""
        Write-Host "Stack trace:" -ForegroundColor DarkRed
        Write-Host $_.ScriptStackTrace -ForegroundColor DarkRed
    }
}
finally {
    if ($pushedLocation) { Pop-Location }
}

Wait-OnExit -Outcome $script:buildOutcome
if ($script:buildOutcome -ne 'success') { exit 1 }
