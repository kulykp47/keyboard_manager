using System.IO.Pipes;
using System.Text;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Ipc;

namespace BackgroundEngine.Services;

/// <summary>
/// Lightweight NativeAOT-safe Named Pipe IPC server allowing SettingsUI to query engine status,
/// force immediate reloads, and request temporary pause leases (auto-released if SettingsUI exits or crashes).
/// </summary>
internal sealed class EngineIpcServer : IDisposable
{
    private readonly RemapEngine _engine;
    private readonly Func<bool> _isHookActive;
    private readonly Action _onReloadRequested;
    private readonly Action<bool> _onSetPauseRequested;
    private readonly Action _onShutdownRequested;

    private readonly CancellationTokenSource _cts = new();
    private readonly object _leaseLock = new();
    private readonly HashSet<int> _tempPauseLeases = [];
    private int _nextClientId;
    private Task? _listenTask;
    private bool _disposed;

    public EngineIpcServer(
        RemapEngine engine,
        Func<bool> isHookActive,
        Action onReloadRequested,
        Action<bool> onSetPauseRequested,
        Action onShutdownRequested)
    {
        _engine = engine;
        _isHookActive = isHookActive;
        _onReloadRequested = onReloadRequested;
        _onSetPauseRequested = onSetPauseRequested;
        _onShutdownRequested = onShutdownRequested;
    }

    public void Start()
    {
        _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = new NamedPipeServerStream(
                    EngineIpcProtocol.PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                int clientId = Interlocked.Increment(ref _nextClientId);
                var connectedPipe = server;
                server = null;
                _ = Task.Run(() => HandleClientAsync(connectedPipe, clientId, ct), ct);
            }
            catch (OperationCanceledException)
            {
                server?.Dispose();
                break;
            }
            catch
            {
                server?.Dispose();
                try
                {
                    await Task.Delay(150, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe, int clientId, CancellationToken ct)
    {
        try
        {
            using (pipe)
            using (var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
            using (var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true })
            {
                while (!ct.IsCancellationRequested && pipe.IsConnected)
                {
                    string? line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null)
                    {
                        break;
                    }

                    string response = ProcessCommand(line.Trim(), clientId);
                    await writer.WriteLineAsync(response.AsMemory(), ct).ConfigureAwait(false);
                }
            }
        }
        catch
        {
            // Client disconnected
        }
        finally
        {
            // Always release temporary pause lease if SettingsUI disconnects or crashes!
            SetClientTempPauseLease(clientId, paused: false);
        }
    }

    private string ProcessCommand(string command, int clientId)
    {
        if (command.Equals(EngineIpcProtocol.CmdPing, StringComparison.OrdinalIgnoreCase))
        {
            return "PONG";
        }

        if (command.Equals(EngineIpcProtocol.CmdStatus, StringComparison.OrdinalIgnoreCase))
        {
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdReload, StringComparison.OrdinalIgnoreCase))
        {
            _onReloadRequested();
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdTempPauseOn, StringComparison.OrdinalIgnoreCase))
        {
            SetClientTempPauseLease(clientId, paused: true);
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdTempPauseOff, StringComparison.OrdinalIgnoreCase))
        {
            SetClientTempPauseLease(clientId, paused: false);
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdSetPauseOn, StringComparison.OrdinalIgnoreCase))
        {
            _onSetPauseRequested(true);
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdSetPauseOff, StringComparison.OrdinalIgnoreCase))
        {
            _onSetPauseRequested(false);
            return BuildStatusLine();
        }

        if (command.Equals(EngineIpcProtocol.CmdShutdown, StringComparison.OrdinalIgnoreCase))
        {
            _onShutdownRequested();
            return "OK";
        }

        return "ERR unknown";
    }

    private string BuildStatusLine() =>
        EngineIpcProtocol.FormatStatusResponse(
            _engine.IsGloballyDisabled,
            _engine.IsTemporarilyPaused,
            _isHookActive(),
            _engine.ActiveRuleCount);

    private void SetClientTempPauseLease(int clientId, bool paused)
    {
        bool anyActive;
        lock (_leaseLock)
        {
            if (paused)
            {
                _tempPauseLeases.Add(clientId);
            }
            else
            {
                _tempPauseLeases.Remove(clientId);
            }

            anyActive = _tempPauseLeases.Count > 0;
        }

        _engine.SetTemporaryPause(anyActive);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
        try
        {
            _listenTask?.Wait(TimeSpan.FromMilliseconds(250));
        }
        catch
        {
            // Ignore shutdown races
        }
        _cts.Dispose();
    }
}
