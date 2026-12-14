namespace Winhance.Core.Features.SoftwareApps.Models;

public static class OneDriveRemovalScript
{
    public const string ScriptName = "OneDriveRemoval";
    public const string ScriptVersion = "2.1";

    public static string GetScript()
    {
        return @"
<#
  .SYNOPSIS
      Removes Microsoft OneDrive from Windows 10/11 systems.
      Script Version: " + ScriptVersion + @"

  .DESCRIPTION
      Detects and removes:
      - OneDrive AppxPackages (Microsoft.OneDriveSync, Microsoft.OneDrive.Photos)
      - Registry-based uninstallation using the HKLM uninstall entries, plus the HKCU entry when run as the signed-in user
      - OneDrive files and folders from every user profile's AppData folder. (NOTE: Userdata in %USERPROFILE%\OneDrive is preserved)
      - System-wide OneDrive installation files
      - OneDrive scheduled tasks
      - Start Menu shortcuts and File Explorer navigation pane entries
      - Default user profile configuration to prevent auto-installation
      Runs in any context: user sessions, SYSTEM account, or scheduled tasks.
      With -Image it cleans a mounted offline Windows image instead: the hive roots are already-loaded registry paths.

  .NOTES
      Source: https://github.com/memstechtips/Winhance
      Requires Windows 10/11, PowerShell 5.1+ and Administrator privileges (auto-elevates).
#>

param([string]$Image = '',
      [string]$SoftwareRoot = 'HKEY_LOCAL_MACHINE\SOFTWARE',
      [string]$UserRoot = 'HKEY_CURRENT_USER')

If (-not $Image -and !([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')) {
    Try { Start-Process PowerShell.exe -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File ""{0}""' -f $PSCommandPath) -Verb RunAs }
    Catch { Write-Host 'Failed to run as Administrator. Please rerun with elevated privileges.' }
    Exit
}

$Offline = $Image -ne ''
$logFolder = 'C:\ProgramData\Winhance\Logs'
$logFile = ""$logFolder\OneDriveRemovalLog.txt""
$logHint = if ($Offline) { '' } else { "" See $logFile for details."" }
if (-not $Offline) { New-Item -ItemType Directory -Path $logFolder -Force | Out-Null }
$root = if ($Offline) { $Image.TrimEnd('\') } else { $env:SystemDrive }

function Write-Log([string]$Message) {
    if ($Offline) { Write-Host $Message; return }
    $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    if ((Test-Path $logFile) -and (Get-Item $logFile).Length -gt 512000) {
        Remove-Item $logFile -Force -ErrorAction SilentlyContinue
        ""$timestamp - Log rotated - previous log exceeded 500KB"" | Out-File -FilePath $logFile
    }
    ""$timestamp - $Message"" | Out-File -FilePath $logFile -Append
    Write-Host $Message
}

# A mounted image has no reboot to wait for, so only a live run queues deletions
function Schedule-DeleteOnReboot([string]$Path) {
    if (-not ([System.Management.Automation.PSTypeName]'Win32.Kernel32').Type) {
        Add-Type -MemberDefinition '[DllImport(""kernel32.dll"", SetLastError=true, CharSet=CharSet.Unicode)] public static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName, int dwFlags);' -Name 'Kernel32' -Namespace 'Win32' -ErrorAction SilentlyContinue
    }
    [Win32.Kernel32]::MoveFileEx($Path, [NullString]::Value, 4)  # 4 = MOVEFILE_DELAY_UNTIL_REBOOT
}

Write-Host ""Starting OneDrive removal process.$logHint""
Write-Log 'Starting OneDrive removal process'

# SYSTEM must never run a command read from a user's registry hive
$runningAsSystem = -not $Offline -and ($env:USERNAME -eq 'SYSTEM' -or $env:USERNAME -like '*$' -or $env:USERPROFILE -like '*\system32\config\systemprofile')

# The full and partial OneDrive uninstallers must not run against the same files at the same time.
if (-not $Offline) {
    $gate = [Threading.Mutex]::new($false, 'Global\WinhanceOneDriveRemoval')
    try { $held = $gate.WaitOne([TimeSpan]::FromMinutes(5)) } catch [Threading.AbandonedMutexException] { $held = $true }
    if (-not $held) { $gate.Dispose(); throw 'Timed out waiting for OneDrive Photos removal.' }
}
try {
# Step 1: Remove OneDrive AppxPackage and check registry for OneDrive installation
if (-not $Offline) {
    Write-Log 'Removing OneDrive AppxPackage if present'
    try {
        foreach ($name in 'Microsoft.OneDriveSync', 'Microsoft.OneDrive.Photos') {
            Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $name | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null
            Get-AppxPackage -AllUsers -Name $name | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue
        }
    }
    catch { Write-Log ""AppxPackage removal failed or not found: $($_.Exception.Message)"" }
}

function Invoke-RegistryUninstall([string]$Key, [string]$Source) {
    Write-Log ""Checking $Source uninstall registry key: $Key""
    try {
        $output = reg.exe query $Key /v UninstallString 2>$null
        $line = if ($LASTEXITCODE -eq 0) { $output | Where-Object { $_ -match 'UninstallString' } | Select-Object -First 1 }
        if ($line -match 'REG_SZ\s+(.+)') {
            $command = $matches[1].Trim()
            Write-Log ""Found $Source uninstall command: $command""
            Write-Log 'Stopping OneDrive processes'
            Stop-Process -Name '*OneDrive*' -Force -ErrorAction SilentlyContinue | Out-Null
            if ($command -match '^""([^""]+)""(.*)') {
                Start-Process -FilePath $matches[1] -ArgumentList $matches[2].Trim() -WindowStyle Hidden -Wait | Out-Null
            } else {
                cmd.exe /c $command 2>&1 | Out-Null
            }
            Write-Log ""$Source registry-based uninstaller completed""
            return $true
        }
        Write-Log ""OneDrive uninstall string not found or not parsable in $Key""
    }
    catch { Write-Log ""$Source registry-based uninstall failed: $($_.Exception.Message)"" }
    return $false
}

# Check HKLM (system-wide installation) in both registry views
$hklmUninstallKeys = ""$SoftwareRoot\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe"",
    ""$SoftwareRoot\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe""
$uninstallExecuted = $false
foreach ($key in $hklmUninstallKeys | Where-Object { -not $Offline }) {
    if (Invoke-RegistryUninstall $key 'HKLM') { $uninstallExecuted = $true }
}

# A per-user install is only uninstalled by its own user. As SYSTEM, the cleanup below removes it.
if (-not $uninstallExecuted -and -not $Offline -and -not $runningAsSystem) {
    Invoke-RegistryUninstall 'HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe' 'HKCU' | Out-Null
}

# Step 3: Always run cleanup tasks
Write-Log 'Starting cleanup tasks'
if (-not $Offline) { Stop-Process -Name '*OneDrive*' -Force -ErrorAction SilentlyContinue }

# 3.1: Delete OneDrive registry keys
$oneDriveClsid = '{018D5C66-4533-4307-9B53-224DE2ED1FE6}'

function Get-PsRegistryPath([string]$Key) {
    if ($Key -match '^HKEY_') { return ""Registry::$Key"" }
    if ($Key -match '^HKU\\(.+)$') { return ""Registry::HKEY_USERS\$($matches[1])"" }
    if ($Key -match '^HKLM\\(.+)$') { return ""Registry::HKEY_LOCAL_MACHINE\$($matches[1])"" }
    if ($Key -match '^HKCU\\(.+)$') { return ""Registry::HKEY_CURRENT_USER\$($matches[1])"" }
    return ""Registry::$Key""
}

$discoveredClsids = @($oneDriveClsid)
$syncRootKey = ""$SoftwareRoot\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager""
$syncRootPs = Get-PsRegistryPath $syncRootKey
if (Test-Path -LiteralPath $syncRootPs) {
    foreach ($entry in Get-ChildItem -LiteralPath $syncRootPs -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like 'OneDrive!*' }) {
        $nsClsid = (Get-ItemProperty -LiteralPath $entry.PSPath -Name 'NamespaceCLSID' -ErrorAction SilentlyContinue).NamespaceCLSID
        if ($nsClsid -is [string] -and $nsClsid -match '^\{[0-9a-fA-F-]{36}\}$' -and $discoveredClsids -notcontains $nsClsid) {
            $discoveredClsids += $nsClsid
        }
        reg.exe delete ""$syncRootKey\$($entry.PSChildName)"" /f 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry key: $syncRootKey\$($entry.PSChildName)"" }
    }
}

$hklmKeys = $hklmUninstallKeys + @(
    ""$SoftwareRoot\Microsoft\OneDrive"",
    ""$SoftwareRoot\WOW6432Node\Microsoft\OneDrive"",
    ""$SoftwareRoot\Classes\CLSID\$oneDriveClsid"",
    ""$SoftwareRoot\Classes\WOW6432Node\CLSID\$oneDriveClsid"",
    ""$SoftwareRoot\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\$oneDriveClsid""
)
foreach ($key in $hklmKeys) {
    reg.exe delete $key /f 2>&1 | Out-Null
    if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry key: $key"" }
}

# 3.1c: Delete the per-user OneDrive keys of every profile, loading the hives of users who are not signed in
function Remove-OneDriveUserKeys([string]$Hive) {
    foreach ($subKey in 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe', 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ODPhotosOneDriveSetup.exe', 'SOFTWARE\Microsoft\OneDrive', 'SOFTWARE\WOW6432Node\Microsoft\OneDrive') {
        reg.exe delete ""$Hive\$subKey"" /f 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry key: $Hive\$subKey"" }
    }

    $clsids = @($discoveredClsids)
    $nameSpaceKey = ""$Hive\Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace""
    $nameSpacePs = Get-PsRegistryPath $nameSpaceKey
    if (Test-Path -LiteralPath $nameSpacePs) {
        foreach ($entry in Get-ChildItem -LiteralPath $nameSpacePs -ErrorAction SilentlyContinue) {
            $defaultVal = (Get-ItemProperty -LiteralPath $entry.PSPath -ErrorAction SilentlyContinue).'(default)'
            if ($defaultVal -is [string] -and $defaultVal -match '^OneDrive(\s+-|$)' -and $entry.PSChildName -match '^\{[0-9a-fA-F-]{36}\}$' -and $clsids -notcontains $entry.PSChildName) {
                $clsids += $entry.PSChildName
            }
        }
    }

    foreach ($clsid in $clsids) {
        reg.exe delete ""$nameSpaceKey\$clsid"" /f 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry key: $nameSpaceKey\$clsid"" }

        foreach ($hideKey in ""$Hive\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel"", ""$Hive\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"") {
            reg.exe delete $hideKey /v $clsid /f 2>&1 | Out-Null
            if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry value: $hideKey\$clsid"" }
        }
    }

    $runKey = ""$Hive\SOFTWARE\Microsoft\Windows\CurrentVersion\Run""
    foreach ($runValue in 'OneDrive', 'OneDriveSetup') {
        reg.exe delete $runKey /v $runValue /f 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry value: $runKey\$runValue"" }
    }

    return $clsids
}

function Remove-OneDriveClassesKeys([string]$ClassesHive, [string[]]$Clsids) {
    foreach ($clsid in $Clsids) {
        foreach ($subKey in ""CLSID\$clsid"", ""WOW6432Node\CLSID\$clsid"") {
            reg.exe delete ""$ClassesHive\$subKey"" /f 2>&1 | Out-Null
            if ($LASTEXITCODE -eq 0) { Write-Log ""Deleted registry key: $ClassesHive\$subKey"" }
        }
    }
}

if ($Offline) {
    $clsids = Remove-OneDriveUserKeys $UserRoot
    Remove-OneDriveClassesKeys ""$UserRoot\Software\Classes"" $clsids
} else {
    $loadedSids = @(Get-ChildItem Registry::HKEY_USERS -ErrorAction SilentlyContinue |
        Where-Object { $_.PSChildName -match '^S-1-5-21-' -and $_.PSChildName -notlike '*_Classes' } |
        ForEach-Object { $_.PSChildName })
    foreach ($sid in $loadedSids) {
        $clsids = Remove-OneDriveUserKeys ""HKU\$sid""
        $classesHive = if (Test-Path ""Registry::HKEY_USERS\${sid}_Classes"") { ""HKU\${sid}_Classes"" } else { ""HKU\$sid\Software\Classes"" }
        Remove-OneDriveClassesKeys $classesHive $clsids
    }

    $profileList = Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' -ErrorAction SilentlyContinue |
        Where-Object { $_.PSChildName -match '^S-1-5-21-' -and $_.PSChildName -notin $loadedSids }
    foreach ($entry in $profileList) {
        $profilePath = (Get-ItemProperty $entry.PSPath).ProfileImagePath
        $clsids = @($discoveredClsids)
        $hive = Join-Path $profilePath 'NTUSER.DAT'
        if (Test-Path $hive) {
            reg.exe load HKU\WinhanceTemp $hive 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) {
                Write-Log ""Could not load $hive""
            } else {
                $clsids = Remove-OneDriveUserKeys 'HKU\WinhanceTemp'
                [gc]::Collect()
                [gc]::WaitForPendingFinalizers()
                reg.exe unload HKU\WinhanceTemp 2>&1 | Out-Null
                if ($LASTEXITCODE -ne 0) { Write-Log ""Could not unload $hive"" }
            }
        }

        $usrClass = Join-Path $profilePath 'AppData\Local\Microsoft\Windows\UsrClass.dat'
        if (Test-Path $usrClass) {
            reg.exe load HKU\WinhanceTempClasses $usrClass 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) {
                Write-Log ""Could not load $usrClass""
            } else {
                Remove-OneDriveClassesKeys 'HKU\WinhanceTempClasses' $clsids
                [gc]::Collect()
                [gc]::WaitForPendingFinalizers()
                reg.exe unload HKU\WinhanceTempClasses 2>&1 | Out-Null
                if ($LASTEXITCODE -ne 0) { Write-Log ""Could not unload $usrClass"" }
            }
        }
    }
}

# 3.2: Delete OneDrive AppData folders and Start Menu entries of every user profile, including Default
$userProfiles = Get-ChildItem -Path ""$root\Users"" -Directory -Force -ErrorAction SilentlyContinue | Where-Object { Test-Path -Path ""$($_.FullName)\NTUSER.DAT"" }

# A user owns their profile, so any folder on the way to OneDrive can be a link into a system folder
function Test-NoLink([string]$Path, [string]$Stop) {
    for ($p = Get-Item -LiteralPath $Path -Force; $p -and $p.FullName -ne $Stop; $p = $p.Parent) { if ($p.Attributes -band 'ReparsePoint') { return $false } }
    $true
}

foreach ($userProfile in $userProfiles) {
    foreach ($folder in ""$($userProfile.FullName)\AppData\Local\Microsoft\OneDrive"", ""$($userProfile.FullName)\AppData\Roaming\Microsoft\OneDrive"") {
        if (Test-Path $folder) {
            if (-not (Test-NoLink $folder $userProfile.FullName)) { Write-Log ""Skipped, a link leads into it: $folder""; continue }
            if ($Offline) {
                takeown /f $folder /r /d y 2>&1 | Out-Null
                icacls $folder /grant '*S-1-5-32-544:F' /t 2>&1 | Out-Null
            }
            Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
            if (-not $Offline -and (Test-Path $folder)) {
                # Explorer holds a shell extension DLL in here. Queue the rest for the next boot: files first, then folders deepest first, because a folder only goes once it is empty.
                $items = Get-ChildItem $folder -Recurse -Force -ErrorAction SilentlyContinue
                @($items | Where-Object { -not $_.PSIsContainer }) + @($items | Where-Object PSIsContainer | Sort-Object { $_.FullName.Length } -Descending) + (Get-Item $folder) | ForEach-Object { Schedule-DeleteOnReboot $_.FullName | Out-Null }
            }
            Write-Log $(if (Test-Path $folder) { ""Could not fully remove: $folder"" } else { ""Removed: $folder"" })
        }
    }
    $startMenuLink = ""$($userProfile.FullName)\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\OneDrive.lnk""
    if (Test-Path $startMenuLink) { Remove-Item $startMenuLink -Force -ErrorAction SilentlyContinue; Write-Log ""Removed: $startMenuLink"" }
}

$systemLink = ""$root\ProgramData\Microsoft\Windows\Start Menu\Programs\OneDrive.lnk""
if (Test-Path $systemLink) { Remove-Item $systemLink -Force -ErrorAction SilentlyContinue; Write-Log 'System-wide Start Menu shortcut removed' }

# 3.4: Delete system OneDrive files
# Users can create the ProgramData folder, so takeown and icacls would follow their links
$userMadePath = ""$root\ProgramData\Microsoft OneDrive""
$systemPaths = ""$root\Windows\System32\OneDriveSetup.exe"", ""$root\Windows\SysWOW64\OneDriveSetup.exe"", ""$root\Program Files\Microsoft OneDrive"", ""$root\Program Files (x86)\Microsoft OneDrive"", $userMadePath

foreach ($path in $systemPaths | Where-Object { Test-Path $_ }) {
    Write-Log ""Removing: $path""
    $isFolder = Test-Path $path -PathType Container
    if ($path -ne $userMadePath) {
        takeown /f $path @(if ($isFolder) { '/r', '/d', 'y' }) 2>&1 | Out-Null
        icacls $path /grant ""${env:USERNAME}:F"" @(if ($isFolder) { '/t' }) 2>&1 | Out-Null
    }
    Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue
}

$remaining = $systemPaths | Where-Object { Test-Path $_ }
if ($remaining -and -not $Offline) {
    Write-Log 'Some files locked, scheduling for deletion on reboot'
    foreach ($path in $remaining) {
        $files = if (Test-Path $path -PathType Container) { (Get-ChildItem $path -Recurse -File -Force -ErrorAction SilentlyContinue).FullName } else { $path }
        foreach ($file in $files) { Schedule-DeleteOnReboot $file | Out-Null }
        Write-Log ""Scheduled for reboot deletion: $path""
    }
}

# 3.5: Delete OneDrive scheduled tasks
if (-not $Offline) {
    Write-Log 'Checking for OneDrive scheduled tasks'
    try {
        foreach ($task in Get-ScheduledTask -TaskName 'OneDrive*' -ErrorAction SilentlyContinue) {
            if ($task.TaskPath -ne '\' -or $task.TaskName -notmatch '^OneDrive (Standalone Update Task|Reporting Task|Startup Task)(-S-1-[0-9-]+)?$') { continue }
            if (-not ($task.Actions | Where-Object { $_.Execute -and [IO.Path]::GetFileName($_.Execute.Trim('""')) -in 'OneDrive.exe','OneDriveStandaloneUpdater.exe','OneDriveSetup.exe' })) { continue }
            try {
                Unregister-ScheduledTask -TaskName $task.TaskName -TaskPath $task.TaskPath -Confirm:$false -ErrorAction SilentlyContinue
                Write-Log ""Deleted scheduled task: $($task.TaskName)""
            }
            catch { Write-Log ""Failed to delete scheduled task: $($task.TaskName) - $($_.Exception.Message)"" }
        }
    }
    catch { Write-Log ""Failed to check scheduled tasks: $($_.Exception.Message)"" }
}

# 3.6: Configure default user registry to prevent OneDrive auto-install
$markerKey = ""$SoftwareRoot\Winhance\OneDriveRemoval""
$null = reg.exe query $markerKey /v DefaultUserConfigured 2>$null

if ($LASTEXITCODE -eq 0) {
    Write-Log 'Default user already configured on this machine, skipping this step.'
} else {
    Write-Log 'Configuring registry to prevent OneDrive auto-install for new users'
    $defaultUser = if ($Offline) { $UserRoot } else { 'HKU\WinhanceDefault_' + [Guid]::NewGuid().ToString('N') }
    $loaded = $false
    $configured = $false
    try {
        if (-not $Offline) {
            reg.exe load $defaultUser (Join-Path $root 'Users\Default\NTUSER.DAT') 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Could not load the default user hive.' }
            $loaded = $true
        }
        $run = ""$defaultUser\SOFTWARE\Microsoft\Windows\CurrentVersion\Run""
        reg.exe query $run /v OneDriveSetup 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) {
            reg.exe delete $run /v OneDriveSetup /f 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Could not remove the default setup entry.' }
        }
        reg.exe add ""$defaultUser\SOFTWARE\Microsoft\OneDrive"" /v EnableTHDFFeatures /t REG_DWORD /d 0 /f 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Could not configure default user settings.' }
        $configured = $true
    } catch { Write-Log $_.Exception.Message }
    finally {
        if ($loaded) {
            reg.exe unload $defaultUser 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { $configured = $false; Write-Log 'Could not unload the default user hive.' }
        }
    }
    if ($configured) {
        reg.exe add $markerKey /v DefaultUserConfigured /t REG_SZ /d ""$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"" /f 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Log 'Default user configuration completed and marked' }
    }
}

Write-Log 'Done.'
Write-Host ""Done.$logHint""
} finally {
    if (-not $Offline) { $gate.ReleaseMutex(); $gate.Dispose() }
}
";
    }
}
