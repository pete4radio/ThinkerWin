using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ThinkerExam.Helpers;

public static class KioskMode
{
    // P/Invoke signatures
    [DllImport("user32.dll")] private static extern IntPtr FindWindow(string cls, string? wnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, LowLevelKeyboardProc cb, IntPtr mod, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandle(string? mod);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);

    private const int SW_HIDE = 0, SW_SHOW = 5;
    private const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
    private const int VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_F4 = 0x73, VK_ESCAPE = 0x1B;

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr w, IntPtr l);
    private static LowLevelKeyboardProc? _hookProc;
    private static IntPtr _hookHandle = IntPtr.Zero;

    public static void SetTaskbarVisibility(bool visible)
    {
        var hwnd = FindWindow("Shell_TrayWnd", null);
        if (hwnd != IntPtr.Zero)
            ShowWindow(hwnd, visible ? SW_SHOW : SW_HIDE);

        // Also hide/show the secondary taskbar (Shell_SecondaryTrayWnd on multi-monitor)
        var hwnd2 = FindWindow("Shell_SecondaryTrayWnd", null);
        if (hwnd2 != IntPtr.Zero)
            ShowWindow(hwnd2, visible ? SW_SHOW : SW_HIDE);
    }

    public static void InstallKeyboardHook()
    {
        _hookProc = HookCallback;
        using var proc = Process.GetCurrentProcess();
        using var mod = proc.MainModule!;
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc,
            GetModuleHandle(mod.ModuleName), 0);
    }

    public static void UninstallKeyboardHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private static IntPtr HookCallback(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && (w == WM_KEYDOWN || w == WM_SYSKEYDOWN))
        {
            int vk = Marshal.ReadInt32(l);
            bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;   // VK_MENU
            bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;  // VK_CONTROL

            if (vk == VK_LWIN || vk == VK_RWIN) return (IntPtr)1;
            if (vk == VK_F4 && alt) return (IntPtr)1;
            if (vk == VK_ESCAPE && ctrl) return (IntPtr)1;
        }
        return CallNextHookEx(_hookHandle, code, w, l);
    }

    public static void DisableTaskManager(bool disable)
    {
        const string key = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
        Registry.CurrentUser.CreateSubKey(key)!
            .SetValue("DisableTaskMgr", disable ? 1 : 0, RegistryValueKind.DWord);
    }
}
