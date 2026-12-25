using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Zapor.Core.Interop;
using Zapor.Core.Models;

namespace Zapor.App.Services;

/// <summary>
/// Named-pipe IPC server hosted by Zapor.App on ZaporLockPipe.
/// Receives block events from Zapor.Watcher (in-process or Windows Service) and answers
/// lock-state queries.
/// </summary>
public sealed class NamedPipeIpcServer : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _pipeName;
    private readonly Func<ActiveLockState> _lockStateProvider;
    private readonly object _lifecycleLock = new();

    private CancellationTokenSource? _cts;
    private Task? _serverLoopTask;
    private bool _disposed;

    public NamedPipeIpcServer(
        Func<ActiveLockState> lockStateProvider,
        string? pipeName = null)
    {
        _lockStateProvider = lockStateProvider ?? throw new ArgumentNullException(nameof(lockStateProvider));
        _pipeName = string.IsNullOrWhiteSpace(pipeName) ? ZaporConstants.IpcPipeName : pipeName;
    }

    public event EventHandler<(BlockReason Reason, string Target)>? BlockReceived;

    public bool IsRunning => _serverLoopTask is { IsCompleted: false };

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_lifecycleLock)
        {
            if (IsRunning)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _serverLoopTask = Task.Run(() => AcceptLoopAsync(token), CancellationToken.None);
        }
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? cts;
        Task? loopTask;
        lock (_lifecycleLock)
        {
            cts = _cts;
            loopTask = _serverLoopTask;
            _cts = null;
            _serverLoopTask = null;
        }

        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // Ignore cancellation exceptions.
            }
        }

        if (loopTask is not null)
        {
            try
            {
                await loopTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort drain.
            }
        }

        cts?.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                var connected = server;
                server = null;
                _ = Task.Run(() => HandleClientAsync(connected, cancellationToken), CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                server?.Dispose();
                break;
            }
            catch
            {
                server?.Dispose();
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken cancellationToken)
    {
        await using (server)
        {
            try
            {
                using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(line))
                {
                    return;
                }

                var message = JsonSerializer.Deserialize<ZaporIpcMessage>(line, JsonOptions);
                if (message is null)
                {
                    return;
                }

                switch (message.Type)
                {
                    case ZaporIpcMessageTypes.Blocked:
                        var reason = message.Reason ?? BlockReason.DisallowedAppSwitched;
                        var target = string.IsNullOrWhiteSpace(message.Target) ? "unknown" : message.Target.Trim();
                        BlockReceived?.Invoke(this, (reason, target));
                        break;

                    case ZaporIpcMessageTypes.GetLockState:
                        var response = new ZaporIpcMessage
                        {
                            Type = ZaporIpcMessageTypes.LockStateResponse,
                            LockState = _lockStateProvider(),
                            Timestamp = DateTimeOffset.UtcNow
                        };
                        var json = JsonSerializer.Serialize(response, JsonOptions) + "\n";
                        var bytes = Encoding.UTF8.GetBytes(json);
                        await server.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                        await server.FlushAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case ZaporIpcMessageTypes.Ping:
                        var pong = Encoding.UTF8.GetBytes("{\"type\":\"pong\"}\n");
                        await server.WriteAsync(pong, cancellationToken).ConfigureAwait(false);
                        await server.FlushAsync(cancellationToken).ConfigureAwait(false);
                        break;
                }
            }
            catch
            {
                // Ignore disconnected clients.
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore disposal errors.
        }

        _cts?.Dispose();
    }
}
