# Runs catalog equivalence harness tests from Winhance.Infrastructure.Tests and logs UTF-8 output to extras\catalog-harness-results.txt.
param (
    [string]$Filter = "Equivalence"
)

$ErrorActionPreference = "Continue"
$solutionDir = Resolve-Path "$PSScriptRoot\.."
# Redirect build outputs to a local disk when the repo is on a network share (otherwise Winhance.Core
# silently links a stale prebuilt dll and catalog edits are ignored). No-op on a local repo.
. "$PSScriptRoot\Use-LocalBuildOutputs.ps1" -RepoRoot $solutionDir

# MSBuild otherwise keeps one worker per core alive for about 15 minutes after the build; let them exit with it.
$env:MSBUILDDISABLENODEREUSE = "1"
$proj    = Join-Path $solutionDir "tests\Winhance.Infrastructure.Tests\Winhance.Infrastructure.Tests.csproj"
$logFile = Join-Path $PSScriptRoot "catalog-harness-results.txt"
# Build the test output to a LOCAL dir so testhost.exe launches from C:\ - the Z:\ share blocks
# launching executables (testhost.exe -> "Access is denied"). Source stays on Z:\; only build output is local.
$outDir  = Join-Path $env:TEMP "winhance-catalog-harness"

Write-Host ""
Write-Host ("=" * 60) -ForegroundColor Cyan
Write-Host "  Catalog Equivalence Harness" -ForegroundColor Cyan
Write-Host "  filter : $Filter" -ForegroundColor Cyan
Write-Host "  log    : $logFile" -ForegroundColor Cyan
Write-Host ("=" * 60) -ForegroundColor Cyan

# Fresh log each run, with a header line.
"# Catalog equivalence harness run: $(Get-Date -Format o)  (filter: $Filter)" |
    Out-File -FilePath $logFile -Encoding utf8

# Stream live and write plain UTF-8 (PS 5.1 Tee-Object -FilePath writes UTF-16).
dotnet test "$proj" --filter $Filter --output "$outDir" --verbosity minimal --logger "console;verbosity=detailed" 2>&1 |
    Tee-Object -Variable harnessLines

$code = $LASTEXITCODE
dotnet build-server shutdown 2>&1 | Out-Null
$harnessLines | Out-File -FilePath $logFile -Append -Encoding utf8

Write-Host ""
if ($code -eq 0) {
    Write-Host "  Result: all harness assertions passed (new == old)." -ForegroundColor Green
}
else {
    Write-Host "  Result: harness reported differences or an error - see the [DIFF] lines in the log." -ForegroundColor Yellow
}
Write-Host "  Full output written to: $logFile" -ForegroundColor Green
Write-Host "  The agent reads it at /srv/projects/winhance/extras/catalog-harness-results.txt" -ForegroundColor DarkGray
Write-Host ""

exit $code
