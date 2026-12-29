using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using KeyboardManager.Core.Ipc;

namespace KeyboardManager.Services;

/// <summary>
/// Persistent Named Pipe client connecting SettingsUI to the NativeAOT BackgroundEngine.
/// Keeping the pipe open lets BackgroundEngine automatically release temporary pause leases
/// the instant SettingsUI exits or crashes.
/// </summary>
public sealed class EngineIpcClient : IDisposable
{
    private readonly object _sync = new();
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private bool _desiredTempPause;
    private bool _disposed;

    public bool IsConnected
    {
        get
        {
            lock (_sync)
            {
                return _pipe is { IsConnected: true };
            }
        }
    }

    public static string? ResolveBackgroundEnginePath()
    {
        string baseDir = AppContext.BaseDirectory;
        string direct = Path.Combine(baseDir, EngineIpcProtocol.BackgroundEngineExeName);
        if (File.Exists(direct))
        {
            return direct;
        }

        // Development fallback when running from bin/<Config>/net10.0-windows/
        try
        {
            var dir = new DirectoryInfo(baseDir);
            for (int depth = 0; depth < 5 && dir is not null; depth++)
            {
                string candidate = Path.Combine(dir.FullName, "BackgroundEngine", "bin", "Release", "net10.0-windows", EngineIpcProtocol.BackgroundEngineExeName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                candidate = Path.Combine(dir.FullName, "BackgroundEngine", "bin", "Debug", "net10.0-windows", EngineIpcProtocol.BackgroundEngineExeName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore directory walk failures
        }

        return null;
    }

    public bool EnsureEngineRunningAndConnect()
    {
        if (TryPing())
        {
            return true;
        }

        string? exePath = ResolveBackgroundEnginePath();
        if (exePath is null)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch
        {
            return false;
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            Thread.Sleep(100);
            if (TryPing())
            {
                return true;
            }
        }

        return false;
    }

    public bool TryPing()
    {
        string? resp = SendCommand(EngineIpcProtocol.CmdPing);
        return string.Equals(resp, "PONG", StringComparison.OrdinalIgnoreCase);
    }

    public EngineStatusSnapshot? GetStatus()
    {
        string? resp = SendCommand(EngineIpcProtocol.CmdStatus);
        return EngineIpcProtocol.TryParseStatusResponse(resp, out var status) ? status : null;
    }

    public EngineStatusSnapshot? RequestReload()
    {
        string? resp = SendCommand(EngineIpcProtocol.CmdReload);
        return EngineIpcProtocol.TryParseStatusResponse(resp, out var status) ? status : null;
    }

    public EngineStatusSnapshot? SetTemporaryPause(bool paused)
    {
        lock (_sync)
        {
            _desiredTempPause = paused;
        }

        string? resp = SendCommand(paused ? EngineIpcProtocol.CmdTempPauseOn : EngineIpcProtocol.CmdTempPauseOff);
        return EngineIpcProtocol.TryParseStatusResponse(resp, out var status) ? status : null;
    }

    public EngineStatusSnapshot? SetPersistentPause(bool paused)
    {
        string? resp = SendCommand(paused ? EngineIpcProtocol.CmdSetPauseOn : EngineIpcProtocol.CmdSetPauseOff);
        return EngineIpcProtocol.TryParseStatusResponse(resp, out var status) ? status : null;
    }

    private string? SendCommand(string command)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return null;
            }

            if (!EnsureConnectedLocked())
            {
                return null;
            }

            try
            {
                _writer!.WriteLine(command);
                return _reader!.ReadLine();
            }
            catch
            {
                DisconnectLocked();

                // Retry once in case BackgroundEngine restarted
                if (!EnsureConnectedLocked())
                {
                    return null;
                }

                try
                {
                    if (_desiredTempPause && command != EngineIpcProtocol.CmdTempPauseOn && command != EngineIpcProtocol.CmdTempPauseOff)
                    {
                        _writer!.WriteLine(EngineIpcProtocol.CmdTempPauseOn);
                        _reader!.ReadLine();
                    }

                    _writer!.WriteLine(command);
                    return _reader!.ReadLine();
                }
                catch
                {
                    DisconnectLocked();
                    return null;
                }
            }
        }
    }

    private bool EnsureConnectedLocked()
    {
        if (_pipe is { IsConnected: true } && _reader is not null && _writer is not null)
        {
            return true;
        }

        DisconnectLocked();

        try
        {
            var pipe = new NamedPipeClientStream(".", EngineIpcProtocol.PipeName, PipeDirection.InOut, PipeOptions.None);
            pipe.Connect(timeout: 250);

            _pipe = pipe;
            _reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            _writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

            // Re-apply temporary pause lease on reconnect if active
            if (_desiredTempPause)
            {
                _writer.WriteLine(EngineIpcProtocol.CmdTempPauseOn);
                _reader.ReadLine();
            }

            return true;
        }
        catch
        {
            DisconnectLocked();
            return false;
        }
    }

    private void DisconnectLocked()
    {
        try { _writer?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        try { _pipe?.Dispose(); } catch { }
        _writer = null;
        _reader = null;
        _pipe = null;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (_pipe is { IsConnected: true } && _writer is not null && _desiredTempPause)
            {
                try
                {
                    _writer.WriteLine(EngineIpcProtocol.CmdTempPauseOff);
                    _reader?.ReadLine();
                }
                catch
                {
                    // Pipe closure automatically clears temp pause lease on server
                }
            }

            _disposed = true;
            DisconnectLocked();
        }
    }
}
