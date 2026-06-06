# ThinkerWin

Windows 11 port of ThinkerExam — an exam-lockdown app for Stanford EE186 (microcontroller design).
Same purpose as the macOS version (see `../Thinker/CLAUDE.md` for full context): kills unauthorized
GUI apps, blocks WiFi, and requires an instructor password to exit. Students log in to a standard
(non-admin) Windows account for the exam.

**If you are a new Claude Code session:** read this file fully before writing any code.
The macOS version is the design reference; the architecture maps closely but the platform APIs differ.

---

## Tech stack

| Layer | Choice | Reason |
|---|---|---|
| Language | C# (.NET 8) | Modern, first-class Windows platform access; equivalent role to Swift on macOS |
| UI framework | WPF | Richer styling than WinForms; MVVM-friendly; closer to SwiftUI's data-binding model |
| Lockdown service | Windows Service (C#, same solution) | Runs as SYSTEM; student account cannot stop it — equivalent to macOS LaunchDaemon |
| Setup script | PowerShell (`setup.ps1`) | Equivalent to macOS `setup.sh`; run by admin before each exam |
| Config storage | `%APPDATA%\ThinkerExam\examconfig.json` | Equivalent to `~/Library/Application Support/ThinkerExam/examconfig.plist` |
| Password hashing | SHA-256 (System.Security.Cryptography) | Same algorithm as macOS version; hashes are portable if ever needed |

---

## Solution structure (planned)

```
ThinkerWin/
├── CLAUDE.md                          ← this file
├── ThinkerWin.sln
├── ThinkerExam/                       ← main WPF app (runs as ee186student)
│   ├── ThinkerExam.csproj
│   ├── App.xaml / App.xaml.cs
│   ├── Models/
│   │   ├── ExamConfig.cs              ← allowedProcessNames[], exitPasswordHash, examName
│   │   └── ExamState.cs               ← INotifyPropertyChanged; Phase enum (Setup / Active)
│   ├── Services/
│   │   └── ProcessMonitor.cs          ← polls running processes every 1.5 s; kills unauthorized ones
│   ├── Views/
│   │   ├── SetupWindow.xaml           ← pre-exam config (exam name, allowlist, password change)
│   │   ├── ExamWindow.xaml            ← black fullscreen kiosk view with activity log
│   │   └── ExitDialog.xaml            ← password prompt sheet; calls ExitKioskMode() on success
│   └── Helpers/
│       └── KioskMode.cs               ← hides taskbar, sets TopMost, installs keyboard hook
└── WifiGuardService/                  ← Windows Service; runs as SYSTEM
    ├── WifiGuardService.csproj
    └── WifiGuard.cs                   ← disables Wi-Fi adapter every 30 s via NetAdapter API
```

---

## Process monitoring (equivalent of ProcessMonitor.swift)

On Windows there are no bundle IDs. Processes are identified by **executable name** (without path,
case-insensitive). The allowlist is a `List<string>` of exe names.

```csharp
// Poll all running processes; kill any GUI process not on the allowlist.
foreach (var proc in Process.GetProcesses())
{
    if (proc.MainWindowHandle == IntPtr.Zero) continue;  // no window → not a user-facing app
    if (IsAllowed(proc.ProcessName)) continue;
    proc.Kill();
    Log(proc.ProcessName, "blocked");
}
```

`MainWindowHandle != IntPtr.Zero` is the Windows equivalent of `activationPolicy == .regular` on
macOS — it filters out background services, helpers, and system processes that have no visible
window. A process can kill any other process **in the same session** without elevation, so
ThinkerExam running as `ee186student` can kill unauthorized apps launched by that same account.

**Default allowlist (process names, case-insensitive):**

| ProcessName | App |
|---|---|
| `STM32CubeIDE` | STM32CubeIDE |
| `STM32CubeMX` | STM32CubeMX |
| `STM32CubeProgrammer` | STM32CubeProgrammer |
| `javaw` | JVM subprocess spawned by Eclipse-based ST apps |
| `java` | alternate JVM process name |
| `AcroRd32`, `Acrobat` | Adobe Reader / Acrobat (PDF datasheets) |
| `SumatraPDF` | lightweight PDF alternative |
| `explorer` | Windows shell — always allowed (equivalent of Finder on macOS) |
| `ThinkerExam` | the app itself |

**Verify the actual process names on the lab machines before the exam:**
```powershell
Get-Process | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object Name, MainWindowTitle
```

---

## Kiosk mode (equivalent of AppDelegate.enterKioskMode)

```csharp
void EnterKioskMode()
{
    // Full-screen, always-on-top, no title bar
    window.WindowStyle = WindowStyle.None;
    window.WindowState = WindowState.Maximized;
    window.Topmost = true;
    window.ResizeMode = ResizeMode.NoResize;

    // Hide the taskbar for the duration of the exam
    KioskMode.SetTaskbarVisibility(false);

    // Install a low-level keyboard hook to block Win key, Alt+F4, Ctrl+Esc
    KioskMode.InstallKeyboardHook();

    // Disable Task Manager (registry key — set during setup, but belt-and-suspenders here)
    Registry.SetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\System",
        "DisableTaskMgr", 1, RegistryValueKind.DWord);

    processMonitor.Start();
}

void ExitKioskMode()
{
    processMonitor.Stop();
    KioskMode.UninstallKeyboardHook();
    KioskMode.SetTaskbarVisibility(true);
    Registry.SetValue(..., "DisableTaskMgr", 0, ...);  // re-enable Task Manager
    window.WindowStyle = WindowStyle.SingleBorderWindow;
    window.Topmost = false;
}
```

**Taskbar hiding** uses `FindWindow("Shell_TrayWnd", null)` + `ShowWindow(hwnd, SW_HIDE)`.
This requires no elevation when called from the logged-in user's session.

**Keyboard hook** uses `SetWindowsHookEx(WH_KEYBOARD_LL, ...)` (P/Invoke). Block:
- `VK_LWIN` / `VK_RWIN` (Windows key)
- `VK_F4` when Alt is held (Alt+F4)
- `VK_ESCAPE` when Ctrl is held (Ctrl+Esc, another taskbar shortcut)

Ctrl+Alt+Del (the Secure Attention Sequence) **cannot** be blocked from user-mode code — this is
by Windows design. Mitigate by: (a) disabling Task Manager via registry (setup.ps1 does this),
and (b) having ProcessMonitor kill Taskmgr.exe if it appears.

---

## WiFi lockout (equivalent of LaunchDaemon)

A Windows Service (`WifiGuardService`) runs as SYSTEM and disables the Wi-Fi adapter every 30 s.
The standard `ee186student` account cannot stop or configure a SYSTEM service.

```csharp
// WifiGuard.cs — runs on a 30-second timer
using System.Net.NetworkInformation;

void DisableWifi()
{
    var proc = Process.Start(new ProcessStartInfo
    {
        FileName = "netsh",
        Arguments = "interface set interface \"Wi-Fi\" disabled",
        CreateNoWindow = true,
        UseShellExecute = false,
    });
    proc?.WaitForExit();
}
```

If the adapter is not named "Wi-Fi", detect it:
```powershell
Get-NetAdapter | Where-Object { $_.PhysicalMediaType -eq "Native 802.11" }
```

`setup.ps1` installs and starts the service. After the exam:
```powershell
Stop-Service -Name "EE186WifiGuard"
sc.exe delete "EE186WifiGuard"
Enable-NetAdapter -Name "Wi-Fi" -Confirm:$false
```

---

## Setup script (`setup.ps1`)

Run as Administrator on each exam Mac. Does the same four jobs as macOS `setup.sh`:

```powershell
# 1. Create standard (non-admin) student account
$pass = Read-Host -AsSecureString "Password for ee186student"
New-LocalUser -Name "ee186student" -FullName "EE186 Exam Student" -Password $pass `
              -PasswordNeverExpires -UserMayNotChangePassword
# Do NOT add to Administrators group — standard user by default

# 2. Disable Task Manager for the student account (Group Policy path)
#    Set under HKLM so it applies to ee186student's HKCU at login via default user hive,
#    or use a logon script; simplest is a scheduled task that runs at ee186student logon.
#    Alternatively, set under HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System

# 3. Install WiFi Guard service
sc.exe create "EE186WifiGuard" binPath= "C:\Program Files\ThinkerExam\WifiGuardService.exe" `
       start= auto obj= LocalSystem DisplayName= "EE186 WiFi Guard"
Start-Service -Name "EE186WifiGuard"

# 4. Copy ThinkerExam to Program Files and create shortcut on ee186student desktop
Copy-Item -Recurse .\ThinkerExam "C:\Program Files\ThinkerExam"
# Create desktop shortcut for ee186student...
```

---

## Build

Prerequisites: Visual Studio 2022 (or `dotnet` CLI), .NET 8 SDK.

```powershell
# From ThinkerWin/ directory
dotnet build ThinkerWin.sln -c Release

# Or open ThinkerWin.sln in Visual Studio 2022
```

No equivalent of xcodegen — the `.csproj` files are hand-maintained (standard for .NET).

**WifiGuardService** must be published as a self-contained single-file executable so it has no
external dependencies when installed as a service:
```powershell
dotnet publish WifiGuardService/WifiGuardService.csproj -c Release -r win-x64 --self-contained
```

---

## Configuration and password

Stored at `%APPDATA%\ThinkerExam\examconfig.json` (i.e., in the logged-in user's AppData,
same as macOS writing to `~/Library/Application Support/ThinkerExam/`).

```json
{
  "examName": "EE186 Exam",
  "exitPasswordHash": "<sha256 hex>",
  "allowedProcessNames": ["STM32CubeIDE", "STM32CubeMX", "javaw", "java", "SumatraPDF", "explorer", "ThinkerExam"]
}
```

**Default password:** `ee186exam` — change in SetupWindow before distributing.

Password verification:
```csharp
static string Sha256(string input) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLower();
```

The hex string format must match the macOS implementation (`%02x` per byte, lowercase) if
you ever want to share a config file across platforms.

---

## macOS design decisions that carry over unchanged

- Non-admin student account; lockdown runs at a level the student account cannot override.
- 1.5 s polling timer + event-driven detection (use `ManagementEventWatcher` for process-start
  events as the Windows equivalent of `NSWorkspace.didLaunchApplicationNotification`).
- Password-gated exit, SHA-256 hashed, stored locally.
- Activity log capped at 500 entries.
- App cannot be closed while exam is active (`Window.Closing` event → cancel if active).

## Key differences from macOS

| macOS | Windows |
|---|---|
| Bundle ID (`com.st.stm32cube.ide.mcu.rcp.product`) | Process exe name (`STM32CubeIDE`) |
| `NSRunningApplication.forceTerminate()` | `Process.Kill()` |
| `NSWorkspace.didLaunchApplicationNotification` | `ManagementEventWatcher` (`Win32_ProcessStartTrace`) |
| `NSApp.presentationOptions` (hide Dock/menu bar) | `FindWindow("Shell_TrayWnd")` + `ShowWindow(SW_HIDE)` |
| LaunchDaemon plist | Windows Service installed via `sc.exe` |
| `networksetup -setairportpower en0 off` | `netsh interface set interface "Wi-Fi" disabled` |
| `xattr -dr com.apple.quarantine` (Gatekeeper bypass) | SmartScreen: right-click → Properties → Unblock, or sign with EV certificate |
| `setup.sh` (bash) | `setup.ps1` (PowerShell, run as Administrator) |
