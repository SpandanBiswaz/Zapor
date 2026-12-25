using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zapor.Core.Interop;
using Zapor.Watcher.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = ZaporConstants.ServiceName;
});

builder.Services.AddSingleton<IProcessMonitor, Win32ProcessMonitor>();
builder.Services.AddSingleton<IIpcNotifier, NamedPipeIpcNotifier>();
builder.Services.AddSingleton<IAppBlocker, Win32AppBlocker>();
builder.Services.AddHostedService<WatchdogService>();

var host = builder.Build();
host.Run();
