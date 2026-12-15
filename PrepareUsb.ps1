<#
.SYNOPSIS
    Prepares a USB flash drive for Samsung Odyssey G55C firmware updates (MBR + active 2 GB FAT32 partition).
.DESCRIPTION
    Run as Administrator. Lists connected USB removable drives, asks for confirmation, formats the chosen
    USB drive as MBR + 2 GB FAT32, and optionally copies M-C5500GGZA-1008.4[C0F1].img to its root.
#>
param(
    [string]$FirmwarePath = ".\M-C5500GGZA-1008.4[C0F1].img"
)

$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Error "Please run this script as Administrator."
    exit 1
}

$usbDisks = @(Get-WmiObject Win32_DiskDrive | Where-Object { $_.InterfaceType -eq 'USB' -and $_.MediaType -like '*Removable*' })
if ($usbDisks.Count -eq 0) {
    Write-Error "No removable USB flash drives detected."
    exit 1
}

Write-Host "`nDetected removable USB drives:" -ForegroundColor Cyan
$usbDisks | Select-Object Index, Model, @{N='SizeGB';E={[math]::Round($_.Size / 1GB, 2)}} | Format-Table -AutoSize

$choice = Read-Host "Enter the Disk Index to WIPE and format as MBR + 2 GB FAT32 (or press Enter to cancel)"
if ([string]::IsNullOrWhiteSpace($choice)) { Write-Host "Cancelled."; exit 0 }

$target = $usbDisks | Where-Object { $_.Index -eq [int]$choice }
if (-not $target) {
    Write-Error "Disk $choice is not in the removable USB list above. Aborting for safety."
    exit 1
}

$confirm = Read-Host "WARNING: ALL DATA on Disk $($target.Index) ($($target.Model)) will be ERASED! Type YES to continue"
if ($confirm -ne 'YES') { Write-Host "Cancelled."; exit 0 }

$dpScript = @"
select disk $($target.Index)
clean
convert mbr
create partition primary size=2048
format fs=fat32 quick label=SAMSUNG_FW
active
assign
exit
"@

$dpTemp = Join-Path $env:TEMP "samsung_usb_diskpart.txt"
Set-Content -Path $dpTemp -Value $dpScript -Encoding ASCII
try {
    & diskpart.exe /s $dpTemp
    if ($LASTEXITCODE -ne 0) { throw "diskpart failed with exit code $LASTEXITCODE" }
} finally {
    Remove-Item $dpTemp -Force -ErrorAction SilentlyContinue
}

Start-Sleep -Seconds 2
$vol = Get-WmiObject Win32_LogicalDisk -Filter "VolumeName='SAMSUNG_FW'" | Select-Object -First 1
if (-not $vol) { throw "Formatted volume SAMSUNG_FW not found." }
$driveRoot = "$($vol.DeviceID)\"
Write-Host "`nUSB drive ready at $driveRoot (MBR + FAT32, 2 GB)." -ForegroundColor Green

if (Test-Path -LiteralPath $FirmwarePath) {
    $fileName = Split-Path -Leaf $FirmwarePath
    $dstPath = Join-Path $driveRoot $fileName
    [System.IO.File]::Copy((Resolve-Path -LiteralPath $FirmwarePath).Path, $dstPath, $true)
    $hash = (Get-FileHash -LiteralPath $dstPath -Algorithm SHA256).Hash
    Write-Host "Copied $fileName to $dstPath" -ForegroundColor Green
    Write-Host "SHA-256: $hash"
} else {
    Write-Host "Firmware file not found at '$FirmwarePath'. Copy M-C5500GGZA-1008.4[C0F1].img manually to $driveRoot" -ForegroundColor Yellow
}
