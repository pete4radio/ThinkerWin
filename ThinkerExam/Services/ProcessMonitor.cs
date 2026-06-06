using System.Diagnostics;
using System.Management;
using ThinkerExam.Models;

namespace ThinkerExam.Services;

public class ProcessMonitor
{
    private readonly ExamConfig _config;
    private readonly ExamState _state;
    private Timer? _pollTimer;
    private ManagementEventWatcher? _watcher;

    public ProcessMonitor(ExamConfig config, ExamState state)
    {
        _config = config;
        _state = state;
    }

    public void Start()
    {
        // Poll every 1.5 seconds
        _pollTimer = new Timer(_ => KillUnauthorized(), null, 0, 1500);

        // Also subscribe to process-start events for faster reaction
        try
        {
            _watcher = new ManagementEventWatcher(
                new WqlEventQuery("SELECT * FROM Win32_ProcessStartTrace"));
            _watcher.EventArrived += (_, _) => KillUnauthorized();
            _watcher.Start();
        }
        catch
        {
            // Win32_ProcessStartTrace may require elevation; polling covers us
        }
    }

    public void Stop()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;
        _watcher?.Stop();
        _watcher?.Dispose();
        _watcher = null;
    }

    private void KillUnauthorized()
    {
        try
        {
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.MainWindowHandle == IntPtr.Zero) continue;
                    if (IsAllowed(proc.ProcessName)) continue;
                    proc.Kill();
                    _state.AddLog($"Blocked: {proc.ProcessName}");
                }
                catch { }
            }
        }
        catch { }
    }

    private bool IsAllowed(string processName) =>
        _config.AllowedProcessNames.Any(a =>
            string.Equals(a, processName, StringComparison.OrdinalIgnoreCase));
}
