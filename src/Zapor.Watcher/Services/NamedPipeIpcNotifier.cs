using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Zapor.Core.Interop;
using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Named-pipe IPC client connecting Zapor.Watcher to Zapor.App over ZaporLockPipe.
/// </summary>
public sealed class NamedPipeIpcNotifier : IIpcNotifier
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _pipeName;
    private readonly int _connectTimeoutMs;

    public NamedPipeIpcNotifier(string? pipeName = null, int connectTimeoutMs = 500)
    {
        _pipeName = string.IsNullOrWhiteSpace(pipeName) ? ZaporConstants.IpcPipeName : pipeName;
        _connectTimeoutMs = connectTimeoutMs;
    }

    public async Task NotifyBlockedAsync(
        BlockReason reason,
        string target,
        CancellationToken cancellationToken = default)
    {
        var message = new ZaporIpcMessage
        {
            Type = ZaporIpcMessageTypes.Blocked,
            Reason = reason,
            Target = string.IsNullOrWhiteSpace(target) ? "unknown" : target.Trim(),
            Timestamp = DateTimeOffset.UtcNow
        };

        await SendMessageAsync(message, expectResponse: false, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ActiveLockState?> RequestCurrentLockStateAsync(CancellationToken cancellationToken = default)
    {
        var request = new ZaporIpcMessage
        {
            Type = ZaporIpcMessageTypes.GetLockState,
            Timestamp = DateTimeOffset.UtcNow
        };

        var response = await SendMessageAsync(request, expectResponse: true, cancellationToken).ConfigureAwait(false);
        return response?.LockState;
    }

    private async Task<ZaporIpcMessage?> SendMessageAsync(
        ZaporIpcMessage message,
        bool expectResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var client = new NamedPipeClientStream(
                ".",
                _pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);

            await client.ConnectAsync(_connectTimeoutMs, cancellationToken).ConfigureAwait(false);

            var payload = JsonSerializer.Serialize(message, JsonOptions) + "\n";
            var bytes = Encoding.UTF8.GetBytes(payload);
            await client.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            await client.FlushAsync(cancellationToken).ConfigureAwait(false);

            if (!expectResponse)
            {
                return null;
            }

            using var reader = new StreamReader(client, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(line))
            {
                return null;
            }

            return JsonSerializer.Deserialize<ZaporIpcMessage>(line, JsonOptions);
        }
        catch
        {
            // Pipe server may not be listening yet during startup or teardown.
            return null;
        }
    }
}
