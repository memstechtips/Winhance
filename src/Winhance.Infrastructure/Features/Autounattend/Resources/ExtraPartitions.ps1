# Configures the Windows partition size and creates/formats any extra partitions on the OS disk.
$ErrorActionPreference = 'Stop'

$LogDir = 'C:\ProgramData\Winhance\Unattend\Logs'
$LogFile = Join-Path $LogDir 'ExtraPartitions.log'
if (-not (Test-Path -LiteralPath $LogDir)) {
    New-Item -ItemType Directory -Path $LogDir -Force | Out-Null
}

function Write-PartLog {
    param([string]$Message)
    $stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    Add-Content -LiteralPath $LogFile -Value "[$stamp] $Message" -Encoding UTF8
}

$WindowsSizeSpec = '{{windows-size-spec}}'
$ExtraPartitions = @(
{{extra-partitions}}
)

$OneMiB = [int64]1048576
$OneGiB = [int64]1073741824
$MinPartitionBytes = [int64](16 * $OneMiB)
$DevDriveMinBytes = [int64](50 * $OneGiB)

function Align-DownMiB {
    param([int64]$Bytes)
    if ($Bytes -le 0) { return [int64]0 }
    return [int64]([Math]::Floor($Bytes / $OneMiB) * $OneMiB)
}

function Parse-SizeSpec {
    param([string]$Expr)
    if ([string]::IsNullOrWhiteSpace($Expr)) {
        return @{ Kind = 'Remaining'; Percent = 0.0; Bytes = [int64]0 }
    }
    $t = $Expr.Trim()
    if ($t -match '^\$\$.+\$\$$') {
        return @{ Kind = 'Remaining'; Percent = 0.0; Bytes = [int64]0 }
    }
    if ($t -match '^([0-9]+(?:\.[0-9]+)?)\s*%$') {
        $pct = [double]::Parse($Matches[1], [System.Globalization.CultureInfo]::InvariantCulture)
        if ($pct -gt 0) {
            return @{ Kind = 'Percentage'; Percent = $pct; Bytes = [int64]0 }
        }
    }
    if ($t -match '^([0-9]+(?:\.[0-9]+)?)\s*(GB|MB)?$') {
        $val = [double]::Parse($Matches[1], [System.Globalization.CultureInfo]::InvariantCulture)
        $unit = if ($Matches[2] -and $Matches[2].ToUpperInvariant() -eq 'MB') { $OneMiB } else { $OneGiB }
        if ($val -gt 0) {
            return @{ Kind = 'FixedBytes'; Percent = 0.0; Bytes = [int64]($val * $unit) }
        }
    }
    return @{ Kind = 'Remaining'; Percent = 0.0; Bytes = [int64]0 }
}

function Compute-EntryBytes {
    param($Spec, [int64]$RemainingForDynamic, [double]$TotalPercent, [int]$RemainingCount)
    if ($Spec.Kind -eq 'FixedBytes') {
        return [int64]$Spec.Bytes
    }
    if ($Spec.Kind -eq 'Percentage') {
        if ($RemainingCount -gt 0 -and $TotalPercent -lt 100.0) {
            return [int64]($RemainingForDynamic * ($Spec.Percent / 100.0))
        }
        return [int64]($RemainingForDynamic * ($Spec.Percent / $TotalPercent))
    }
    if ($TotalPercent -gt 0.0) {
        if ($TotalPercent -lt 100.0 -and $RemainingCount -gt 0) {
            return [int64]($RemainingForDynamic * ((100.0 - $TotalPercent) / 100.0) / $RemainingCount)
        }
        return [int64]0
    }
    if ($RemainingCount -gt 0) {
        return [int64]([Math]::Floor($RemainingForDynamic / $RemainingCount))
    }
    return [int64]0
}

function Resolve-PartitionLayout {
    param([int64]$PoolBytes, $WinSpec, [object[]]$Extras)

    $extraSpecs = @()
    $minBytes = @()
    foreach ($ex in $Extras) {
        $extraSpecs += (Parse-SizeSpec $ex.SizeSpec)
        $cfgMinSpec = Parse-SizeSpec $ex.MinSizeSpec
        $cfgMin = if ($cfgMinSpec.Kind -eq 'FixedBytes') { [int64]$cfgMinSpec.Bytes } else { [int64]0 }
        $ddFloor = if ($ex.Format -eq 'DevDrive') { $DevDriveMinBytes } else { [int64]0 }
        $effMin = [Math]::Max([Math]::Max($cfgMin, $ddFloor), $MinPartitionBytes)
        $minBytes += $effMin
    }

    $skipped = New-Object bool[] $Extras.Count
    $winBytes = [int64]0
    $currentExtras = New-Object int64[] $Extras.Count

    while ($true) {
        $totalFixed = if ($WinSpec.Kind -eq 'FixedBytes') { [int64]$WinSpec.Bytes } else { [int64]0 }
        $totalPercent = if ($WinSpec.Kind -eq 'Percentage') { [double]$WinSpec.Percent } else { 0.0 }
        $remainingCount = if ($WinSpec.Kind -eq 'Remaining') { 1 } else { 0 }

        for ($i = 0; $i -lt $Extras.Count; $i++) {
            if ($skipped[$i]) { continue }
            $sp = $extraSpecs[$i]
            if ($sp.Kind -eq 'FixedBytes') {
                $totalFixed += [int64]$sp.Bytes
            } elseif ($sp.Kind -eq 'Percentage') {
                $totalPercent += [double]$sp.Percent
            } else {
                $remainingCount++
            }
        }

        $remainingForDynamic = [Math]::Max([int64]0, $PoolBytes - $totalFixed)
        $winBytes = Align-DownMiB (Compute-EntryBytes $WinSpec $remainingForDynamic $totalPercent $remainingCount)

        $lastFailing = -1
        for ($i = 0; $i -lt $Extras.Count; $i++) {
            if ($skipped[$i]) { continue }
            $computed = Align-DownMiB (Compute-EntryBytes $extraSpecs[$i] $remainingForDynamic $totalPercent $remainingCount)
            $currentExtras[$i] = $computed
            if ($computed -lt $minBytes[$i]) {
                $lastFailing = $i
            }
        }

        if ($lastFailing -ge 0) {
            Write-PartLog "[WARN] Skipping extra partition '$($Extras[$lastFailing].Label)': computed $(([math]::Round($currentExtras[$lastFailing] / $OneGiB, 2))) GB < minimum $(([math]::Round($minBytes[$lastFailing] / $OneGiB, 2))) GB."
            $skipped[$lastFailing] = $true
            continue
        }
        break
    }

    $outExtras = @()
    for ($i = 0; $i -lt $Extras.Count; $i++) {
        if ($skipped[$i]) { $outExtras += $null } else { $outExtras += $currentExtras[$i] }
    }
    return @{ WindowsBytes = $winBytes; ExtraBytes = $outExtras; ExtraSpecs = $extraSpecs }
}

function Get-UsedDriveLetters {
    $used = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    Get-Partition -ErrorAction SilentlyContinue | Where-Object { $_.DriveLetter } | ForEach-Object { [void]$used.Add($_.DriveLetter.ToString()) }
    Get-Volume -ErrorAction SilentlyContinue | Where-Object { $_.DriveLetter } | ForEach-Object { [void]$used.Add($_.DriveLetter.ToString()) }
    Get-CimInstance -ClassName Win32_LogicalDisk -ErrorAction SilentlyContinue | Where-Object { $_.DeviceID } | ForEach-Object {
        $d = $_.DeviceID.TrimEnd(':')
        if ($d) { [void]$used.Add($d) }
    }
    return ,$used
}

function Resolve-DriveLetter {
    param([string]$Preferred, [string]$OnConflict, $Used)
    $allLetters = 68..90 | ForEach-Object { [string][char]$_ }
    if ([string]::IsNullOrWhiteSpace($Preferred)) {
        foreach ($l in $allLetters) {
            if (-not $Used.Contains($l)) { return $l }
        }
        return $null
    }
    $pref = $Preferred.Trim().TrimEnd(':').ToUpperInvariant()
    if (-not $Used.Contains($pref)) {
        return $pref
    }
    if ($OnConflict -eq 'fail') {
        return $null
    }
    $startCode = [int][char]$pref[0]
    for ($offset = 1; $offset -le 23; $offset++) {
        $code = 68 + (($startCode - 68 + $offset) % 23)
        $cand = [string][char]$code
        if (-not $Used.Contains($cand)) { return $cand }
    }
    return $null
}

try {
    Write-PartLog "Starting ExtraPartitions configuration. WindowsSizeSpec='$WindowsSizeSpec', ExtraCount=$($ExtraPartitions.Count)."
    $osPart = Get-Partition -DriveLetter C -ErrorAction Stop
    $osDisk = $osPart.DiskNumber
    $supported = Get-PartitionSupportedSize -DriveLetter C -ErrorAction Stop
    $poolBytes = [int64]$supported.SizeMax

    $winSpec = Parse-SizeSpec $WindowsSizeSpec
    $plan = Resolve-PartitionLayout -PoolBytes $poolBytes -WinSpec $winSpec -Extras $ExtraPartitions

    $winTarget = [Math]::Max([int64]$plan.WindowsBytes, [int64]$supported.SizeMin)
    $winTarget = [Math]::Min($winTarget, [int64]$supported.SizeMax)
    $winTarget = Align-DownMiB $winTarget

    if ([Math]::Abs($winTarget - [int64]$osPart.Size) -ge (64 * $OneMiB)) {
        Write-PartLog "Resizing C: from $($osPart.Size) to $winTarget bytes."
        Resize-Partition -DriveLetter C -Size $winTarget -ErrorAction Stop
    } else {
        Write-PartLog "C: size ($($osPart.Size) bytes) is within 64 MiB of target ($winTarget bytes); no resize needed."
    }

    if ($ExtraPartitions.Count -eq 0) {
        Write-PartLog "No extra partitions configured. Done."
        exit 0
    }

    $osPartAfter = Get-Partition -DriveLetter C -ErrorAction Stop
    $supportedAfter = Get-PartitionSupportedSize -DriveLetter C -ErrorAction Stop
    $actualFree = [Math]::Max([int64]0, [int64]$supportedAfter.SizeMax - [int64]$osPartAfter.Size)

    $plannedExtraSum = [int64]0
    foreach ($b in $plan.ExtraBytes) {
        if ($null -ne $b) { $plannedExtraSum += [int64]$b }
    }

    if ($plannedExtraSum -gt $actualFree) {
        Write-PartLog "[WARN] Planned extras ($plannedExtraSum) exceed actual free space ($actualFree) after C: clamp; re-resolving extras."
        $dummyWin = @{ Kind = 'FixedBytes'; Percent = 0.0; Bytes = [int64]0 }
        $plan = Resolve-PartitionLayout -PoolBytes $actualFree -WinSpec $dummyWin -Extras $ExtraPartitions
    }

    $lastSurviving = -1
    $consumesRest = $false
    for ($i = 0; $i -lt $ExtraPartitions.Count; $i++) {
        if ($null -ne $plan.ExtraBytes[$i]) {
            $lastSurviving = $i
            if ($plan.ExtraSpecs[$i].Kind -ne 'FixedBytes') {
                $consumesRest = $true
            }
        }
    }

    for ($i = 0; $i -lt $ExtraPartitions.Count; $i++) {
        $partBytes = $plan.ExtraBytes[$i]
        if ($null -eq $partBytes) { continue }

        $cfg = $ExtraPartitions[$i]
        try {
            $used = Get-UsedDriveLetters
            $letter = Resolve-DriveLetter -Preferred $cfg.PreferredLetter -OnConflict $cfg.OnConflict -Used $used
            if (-not $letter) {
                Write-PartLog "[WARN] Drive letter conflict for '$($cfg.Label)' (preferred '$($cfg.PreferredLetter)', policy '$($cfg.OnConflict)'); skipping partition."
                continue
            }

            if ($i -eq $lastSurviving -and $consumesRest) {
                Write-PartLog "Creating last partition '$($cfg.Label)' ($($cfg.Format)) on disk $osDisk using maximum available size, letter ${letter}:."
                $newPart = New-Partition -DiskNumber $osDisk -UseMaximumSize -DriveLetter $letter -ErrorAction Stop
            } else {
                $diskInfo = Get-Disk -Number $osDisk -ErrorAction Stop
                $maxFree = Align-DownMiB ([int64]$diskInfo.LargestFreeExtent)
                $createBytes = [Math]::Min([int64]$partBytes, $maxFree)
                if ($createBytes -lt $MinPartitionBytes) {
                    Write-PartLog "[WARN] Insufficient free extent ($maxFree) for '$($cfg.Label)'; skipping."
                    continue
                }
                Write-PartLog "Creating partition '$($cfg.Label)' ($($cfg.Format)) on disk $osDisk with size $createBytes bytes, letter ${letter}:."
                $newPart = New-Partition -DiskNumber $osDisk -Size $createBytes -DriveLetter $letter -ErrorAction Stop
            }

            $fmtParams = @{
                Partition = $newPart
                Confirm   = $false
                ErrorAction = 'Stop'
            }
            if (-not [string]::IsNullOrWhiteSpace($cfg.Label)) {
                $fmtParams['NewFileSystemLabel'] = $cfg.Label.Trim()
            }

            if ($cfg.Format -eq 'DevDrive') {
                $fmtParams['DevDrive'] = $true
                Format-Volume @fmtParams | Out-Null
            } else {
                $fmtParams['FileSystem'] = $cfg.Format
                Format-Volume @fmtParams | Out-Null
            }

            Write-PartLog "Formatted ${letter}: as $($cfg.Format) (label '$($cfg.Label)')."
        } catch {
            Write-PartLog "ERROR: Failed to create/format partition '$($cfg.Label)': $($_.Exception.Message)"
        }
    }

    Write-PartLog "ExtraPartitions finished."
} catch {
    Write-PartLog "FATAL: $($_.Exception.Message)"
}
