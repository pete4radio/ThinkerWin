#Requires -RunAsAdministrator
<#
.SYNOPSIS
    ThinkerExam exam-machine setup. Run as Administrator before each exam.
.DESCRIPTION
    1. Creates the ee186student standard (non-admin) account
    2. Installs and starts the EE186WifiGuard Windows Service
    3. Copies ThinkerExam to C:\Program Files\ThinkerExam
    4. Creates a desktop shortcut for ee186student
    5. Disables Task Manager for the student account via registry
#>

$ErrorActionPreference = "Stop"
$InstallDir = "C:\Program Files\ThinkerExam"
$ServiceName = "EE186WifiGuard"
$StudentUser = "ee186student"

Write-Host "=== ThinkerExam Setup ===" -ForegroundColor Cyan

# ── 1. Student account ───────────────────────────────────────────────────────
Write-Host "`n[1/5] Creating student account '$StudentUser'..."
if (Get-LocalUser -Name $StudentUser -ErrorAction SilentlyContinue) {
    Write-Host "  Account already exists — skipping creation."
} else {
    $pass = Read-Host -Prompt "Password for $StudentUser" -AsSecureString
    New-LocalUser -Name $StudentUser -FullName "EE186 Exam Student" `
                  -Password $pass -PasswordNeverExpires -UserMayNotChangePassword
    Write-Host "  Created." -ForegroundColor Green
}
# Ensure NOT in Administrators
Remove-LocalGroupMember -Group "Administrators" -Member $StudentUser -ErrorAction SilentlyContinue

# ── 2. Copy app files ─────────────────────────────────────────────────────────
Write-Host "`n[2/5] Installing ThinkerExam to '$InstallDir'..."
$sourceDir = Join-Path $PSScriptRoot "ThinkerExam\bin\Release\net8.0-windows"
if (-not (Test-Path $sourceDir)) {
    Write-Warning "  Build output not found at '$sourceDir'. Build the solution first."
    Write-Warning "  Run: dotnet build ThinkerWin.sln -c Release"
} else {
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    Copy-Item -Recurse -Force "$sourceDir\*" $InstallDir
    Write-Host "  Copied." -ForegroundColor Green
}

# ── 3. WiFi Guard service ─────────────────────────────────────────────────────
Write-Host "`n[3/5] Installing WiFi Guard service..."
$svcExe = "$InstallDir\WifiGuardService.exe"
$wifiSrcDir = Join-Path $PSScriptRoot "WifiGuardService\bin\Release\net8.0-windows\win-x64\publish"
if (-not (Test-Path $wifiSrcDir)) {
    Write-Warning "  WifiGuardService publish output not found at '$wifiSrcDir'."
    Write-Warning "  Run: dotnet publish WifiGuardService\WifiGuardService.csproj -c Release -r win-x64 --self-contained"
} else {
    Copy-Item -Force "$wifiSrcDir\WifiGuardService.exe" $InstallDir

    $existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($existing) {
        Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
        & sc.exe delete $ServiceName | Out-Null
        Start-Sleep -Seconds 2
    }

    & sc.exe create $ServiceName `
        binPath= "`"$svcExe`"" `
        start= auto `
        obj= LocalSystem `
        DisplayName= "EE186 WiFi Guard" | Out-Null
    Start-Service -Name $ServiceName
    Write-Host "  Service installed and started." -ForegroundColor Green
}

# ── 4. Disable Task Manager for student account ───────────────────────────────
Write-Host "`n[4/5] Configuring Task Manager restriction..."
# Load the student's default hive temporarily
$hivePath = "C:\Users\$StudentUser\NTUSER.DAT"
$regMount = "HKLM\TempStudent_$(Get-Random)"
if (Test-Path $hivePath) {
    reg load $regMount $hivePath | Out-Null
    $regKey = "$regMount\Software\Microsoft\Windows\CurrentVersion\Policies\System"
    reg add $regKey /v DisableTaskMgr /t REG_DWORD /d 1 /f | Out-Null
    [gc]::Collect()
    reg unload $regMount | Out-Null
    Write-Host "  Task Manager disabled for $StudentUser." -ForegroundColor Green
} else {
    Write-Warning "  $StudentUser profile not found — log in as $StudentUser once, then re-run this step."
    # Fallback: HKLM policy applies to all users
    $hklmKey = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"
    Set-ItemProperty -Path $hklmKey -Name DisableTaskMgr -Value 1 -Type DWord
    Write-Host "  Applied HKLM fallback (affects all users)." -ForegroundColor Yellow
}

# ── 5. Desktop shortcut ───────────────────────────────────────────────────────
Write-Host "`n[5/5] Creating desktop shortcut for $StudentUser..."
$studentDesktop = "C:\Users\$StudentUser\Desktop"
if (Test-Path $studentDesktop) {
    $wsh = New-Object -ComObject WScript.Shell
    $lnk = $wsh.CreateShortcut("$studentDesktop\ThinkerExam.lnk")
    $lnk.TargetPath = "$InstallDir\ThinkerExam.exe"
    $lnk.WorkingDirectory = $InstallDir
    $lnk.Description = "EE186 Exam Application"
    $lnk.Save()
    Write-Host "  Shortcut created." -ForegroundColor Green
} else {
    Write-Warning "  Desktop for $StudentUser not found — log in as $StudentUser once first."
}

Write-Host "`n=== Setup complete ===" -ForegroundColor Cyan
Write-Host "Before the exam: log in as $StudentUser and launch ThinkerExam from the desktop."
Write-Host "After the exam, run teardown.ps1 to remove the service and re-enable Wi-Fi."
