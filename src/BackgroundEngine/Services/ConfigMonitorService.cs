using System.Text;
using KeyboardManager.Core.Ipc;
using KeyboardManager.Core.Models;

namespace BackgroundEngine.Services;

/// <summary>
/// Loads config.json via the NativeAOT System.Text.Json source generator and watches for changes
/// using FileSystemWatcher with debounce + transient-lock retry so updates apply instantaneously.
/// </summary>
internal sealed class ConfigMonitorService : IDisposable
{
    private readonly string _configDir;
    private readonly string _configPath;
    private readonly object _sync = new();
    private readonly Timer _debounceTimer;

    private FileSystemWatcher? _watcher;
    private DateTime _suppressWatchUntilUtc = DateTime.MinValue;
    private AppConfig _lastKnownConfig = AppConfig.CreateDefault();
    private bool _disposed;

    public ConfigMonitorService()
    {
        _configDir = EngineIpcProtocol.GetConfigDirectory();
        _configPath = EngineIpcProtocol.GetConfigFilePath();
        _debounceTimer = new Timer(_ => ReloadNow(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public event Action<AppConfig>? ConfigReloaded;

    public AppConfig CurrentConfig
    {
        get
        {
            lock (_sync)
            {
                return _lastKnownConfig.Clone();
            }
        }
    }

    public AppConfig LoadInitialAndStartWatching()
    {
        Directory.CreateDirectory(_configDir);
        var initial = ReadConfigWithRetry() ?? AppConfig.CreateDefault();

        lock (_sync)
        {
            _lastKnownConfig = initial.Clone();
        }

        _watcher = new FileSystemWatcher(_configDir)
        {
            Filter = "config.json",
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            IncludeSubdirectories = false,
            EnableRaisingEvents = true
        };

        _watcher.Changed += OnWatcherEvent;
        _watcher.Created += OnWatcherEvent;
        _watcher.Renamed += OnWatcherRenamed;

        return initial;
    }

    public void ReloadNow()
    {
        if (_disposed)
        {
            return;
        }

        var loaded = ReadConfigWithRetry();
        if (loaded is null)
        {
            return;
        }

        lock (_sync)
        {
            _lastKnownConfig = loaded.Clone();
        }

        ConfigReloaded?.Invoke(loaded);
    }

    public void PersistGlobalDisable(bool disabled)
    {
        try
        {
            Directory.CreateDirectory(_configDir);
            AppConfig configToSave;

            lock (_sync)
            {
                var latest = ReadConfigWithRetry();
                if (latest is not null)
                {
                    _lastKnownConfig = latest;
                }

                _lastKnownConfig.GlobalDisable = disabled;
                configToSave = _lastKnownConfig.Clone();
                _suppressWatchUntilUtc = DateTime.UtcNow.AddMilliseconds(400);
            }

            string json = ConfigSerializer.Serialize(configToSave);
            string tempPath = _configPath + ".engine.tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, _configPath, overwrite: true);
        }
        catch
        {
            // Ignore transient IO failures during tray toggle persistence
        }
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e)
    {
        ScheduleReload();
    }

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        if (string.Equals(e.Name, "config.json", StringComparison.OrdinalIgnoreCase))
        {
            ScheduleReload();
        }
    }

    private void ScheduleReload()
    {
        if (_disposed)
        {
            return;
        }

        lock (_sync)
        {
            if (DateTime.UtcNow < _suppressWatchUntilUtc)
            {
                return;
            }
        }

        _debounceTimer.Change(120, Timeout.Infinite);
    }

    private AppConfig? ReadConfigWithRetry()
    {
        if (!File.Exists(_configPath))
        {
            return AppConfig.CreateDefault();
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                using var stream = new FileStream(_configPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string json = reader.ReadToEnd();
                if (ConfigSerializer.TryDeserialize(json, out var config, out _) && config is not null)
                {
                    return config;
                }
            }
            catch (IOException)
            {
                Thread.Sleep(40);
            }
            catch
            {
                return null;
            }
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Dispose();
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnWatcherEvent;
            _watcher.Created -= OnWatcherEvent;
            _watcher.Renamed -= OnWatcherRenamed;
            _watcher.Dispose();
            _watcher = null;
        }
    }
}
