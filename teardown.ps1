#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Removes ThinkerExam lockdown after the exam. Run as Administrator.
#>

$ErrorActionPreference = "Continue"
$ServiceName = "EE186WifiGuard"

Write-Host "=== ThinkerExam Teardown ===" -ForegroundColor Cyan

# Stop and remove WiFi Guard service
Write-Host "`nStopping WiFi Guard service..."
Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
& sc.exe delete $ServiceName | Out-Null
Write-Host "  Service removed." -ForegroundColor Green

# Re-enable Wi-Fi
Write-Host "Re-enabling Wi-Fi adapter..."
try {
    Enable-NetAdapter -Name "Wi-Fi" -Confirm:$false -ErrorAction Stop
    Write-Host "  Wi-Fi enabled." -ForegroundColor Green
} catch {
    Write-Warning "  Could not find adapter named 'Wi-Fi'. Enable it manually via Device Manager."
    Write-Host "  Available adapters:"
    Get-NetAdapter | Select-Object Name, Status, PhysicalMediaType | Format-Table -AutoSize
}

# Re-enable Task Manager (HKLM fallback, and student hive if present)
Write-Host "Re-enabling Task Manager..."
$hklmKey = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"
Remove-ItemProperty -Path $hklmKey -Name DisableTaskMgr -ErrorAction SilentlyContinue

$hivePath = "C:\Users\ee186student\NTUSER.DAT"
if (Test-Path $hivePath) {
    $regMount = "HKLM\TempStudent_$(Get-Random)"
    reg load $regMount $hivePath | Out-Null
    $regKey = "$regMount\Software\Microsoft\Windows\CurrentVersion\Policies\System"
    reg delete $regKey /v DisableTaskMgr /f 2>$null | Out-Null
    [gc]::Collect()
    reg unload $regMount | Out-Null
}
Write-Host "  Task Manager restored." -ForegroundColor Green

Write-Host "`n=== Teardown complete ===" -ForegroundColor Cyan
