using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using KeyboardManager.Core.Ipc;

namespace KeyboardManager.Services;

/// <summary>
/// Persistent Named Pipe client connecting SettingsUI to the NativeAOT BackgroundEngine.
/// Supports starting and gracefully stopping BackgroundEngine.exe directly from SettingsUI,
/// and automatically releases temporary pause leases on disconnect.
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

    public bool StartEngine(out string? errorMessage)
    {
        errorMessage = null;

        if (TryPing())
        {
            return true;
        }

        string? exePath = ResolveBackgroundEnginePath();
        if (exePath is null)
        {
            errorMessage = "BackgroundEngine.exe not found next to SettingsUI.exe.";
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
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }

        for (int attempt = 0; attempt < 25; attempt++)
        {
            Thread.Sleep(100);
            if (TryPing())
            {
                return true;
            }
        }

        errorMessage = "Timed out waiting for BackgroundEngine.exe to respond.";
        return false;
    }

    public bool StopEngine()
    {
        // 1) Request graceful shutdown over Named Pipe so tray icon and WH_KEYBOARD_LL clean up properly
        _ = SendCommand(EngineIpcProtocol.CmdShutdown);

        lock (_sync)
        {
            DisconnectLocked();
        }

        // 2) Wait briefly for graceful process exit
        for (int attempt = 0; attempt < 15; attempt++)
        {
            if (!IsBackgroundEngineProcessRunning())
            {
                return true;
            }

            Thread.Sleep(100);
        }

        // 3) Fallback termination if a stale/unresponsive BackgroundEngine process remains
        try
        {
            foreach (var proc in Process.GetProcessesByName("BackgroundEngine"))
            {
                using (proc)
                {
                    try
                    {
                        if (!proc.HasExited)
                        {
                            proc.Kill(entireProcessTree: false);
                            proc.WaitForExit(1000);
                        }
                    }
                    catch
                    {
                        // Ignore race if process already exited
                    }
                }
            }
        }
        catch
        {
            // Ignore process enumeration errors
        }

        return !IsBackgroundEngineProcessRunning();
    }

    private static bool IsBackgroundEngineProcessRunning()
    {
        try
        {
            var procs = Process.GetProcessesByName("BackgroundEngine");
            bool anyRunning = procs.Length > 0;
            foreach (var proc in procs)
            {
                proc.Dispose();
            }

            return anyRunning;
        }
        catch
        {
            return false;
        }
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

                // Retry once in case BackgroundEngine restarted (do not retry SHUTDOWN)
                if (command == EngineIpcProtocol.CmdShutdown || !EnsureConnectedLocked())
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
