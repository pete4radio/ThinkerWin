using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WifiGuardService;

var host = Host.CreateDefaultBuilder(args)
    .UseWindowsService(options => options.ServiceName = "EE186WifiGuard")
    .ConfigureServices(services => services.AddHostedService<WifiGuard>())
    .Build();

await host.RunAsync();
