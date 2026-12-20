using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zapor.Core.Interop;
using Zapor.Watcher.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = ZaporConstants.ServiceName;
});

builder.Services.AddHostedService<WatchdogServiceStub>();

// TODO: Register concrete implementations when moving past base scaffold:
//   builder.Services.AddSingleton<IProcessMonitor, Win32ProcessMonitor>();
//   builder.Services.AddSingleton<IAppBlocker, Win32AppBlocker>();
//   builder.Services.AddSingleton<IIpcNotifier, NamedPipeIpcNotifier>();

var host = builder.Build();
host.Run();
