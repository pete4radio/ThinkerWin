using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WifiGuardService;

public class WifiGuard : BackgroundService
{
    private readonly ILogger<WifiGuard> _logger;

    public WifiGuard(ILogger<WifiGuard> logger) => _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("WifiGuard started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            DisableWifi();
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }

    private void DisableWifi()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh",
                Arguments = "interface set interface \"Wi-Fi\" disabled",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(5000);
            _logger.LogInformation("Wi-Fi disable attempted at {Time}", DateTime.Now);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to disable Wi-Fi.");
        }
    }
}
