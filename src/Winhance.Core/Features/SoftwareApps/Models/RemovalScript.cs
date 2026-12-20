using Winhance.Core.Features.Common.Constants;

namespace Winhance.Core.Features.SoftwareApps.Models;

public record RemovalScript
{
    public string Name { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string TargetScheduledTaskName { get; init; } = string.Empty;
    public bool RunOnStartup { get; init; }
    public string? ActualScriptPath { get; init; }
}

internal static class RemovalScriptPreamble
{
    internal static string ElevationAndLogging(string logFileName, string preambleMiddle = "", bool includeLogHint = false)
    {
        var hintLine = includeLogHint ? "\r\n$logHint = if ($Offline) { '' } else { \" See $logFile for details.\" }" : "";
        return $$"""
            If (-not $Image -and !([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')) {
                Try { Start-Process PowerShell.exe -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File "{0}"' -f $PSCommandPath) -Verb RunAs }
                Catch { Write-Host 'Failed to run as Administrator. Please rerun with elevated privileges.' }
                Exit
            }{{preambleMiddle}}
            $Offline = $Image -ne ''
            $logFolder = '{{ScriptPaths.LogsDirectoryLiteral}}'
            $logFile = "$logFolder\{{logFileName}}"{{hintLine}}
            if (-not $Offline) { New-Item -ItemType Directory -Path $logFolder -Force | Out-Null }

            function Write-Log([string]$Message) {
                if ($Offline) { Write-Host $Message; return }
                $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
                if ((Test-Path $logFile) -and (Get-Item $logFile).Length -gt 512000) {
                    Remove-Item $logFile -Force -ErrorAction SilentlyContinue
                    "$timestamp - Log rotated - previous log exceeded 500KB" | Out-File -FilePath $logFile
                }
                "$timestamp - $Message" | Out-File -FilePath $logFile -Append
                Write-Host $Message
            }
            """;
    }
}
