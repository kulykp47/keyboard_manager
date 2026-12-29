using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using KeyboardManager.Core.Ipc;
using KeyboardManager.Core.Models;
using KeyboardManager.Services;

namespace KeyboardManager.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class RemapRuleViewModel : ObservableObject
{
    private readonly LocalizationService _localization;
    private readonly Action _onChanged;

    private bool _isEnabled;
    private KeyCode _sourceKey;
    private RemapTargetType _targetType;
    private KeyCode _targetKey;
    private CommandAction _command;
    private bool _isDuplicateSource;

    public RemapRuleViewModel(RemapRule model, LocalizationService localization, Action onChanged)
    {
        Id = model.Id == Guid.Empty ? Guid.NewGuid() : model.Id;
        _localization = localization;
        _onChanged = onChanged;

        _isEnabled = model.IsEnabled;
        _sourceKey = model.SourceKey;
        _targetType = model.TargetType;
        _targetKey = model.TargetKey;
        _command = model.Command;
    }

    public Guid Id { get; }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                _onChanged();
            }
        }
    }

    public KeyCode SourceKey
    {
        get => _sourceKey;
        set
        {
            if (SetProperty(ref _sourceKey, value))
            {
                OnPropertyChanged(nameof(SourceDisplayText));
                OnPropertyChanged(nameof(HasSourceKey));
                _onChanged();
            }
        }
    }

    public RemapTargetType TargetType
    {
        get => _targetType;
        private set => SetProperty(ref _targetType, value);
    }

    public KeyCode TargetKey
    {
        get => _targetKey;
        private set => SetProperty(ref _targetKey, value);
    }

    public CommandAction Command
    {
        get => _command;
        private set => SetProperty(ref _command, value);
    }

    public bool IsDuplicateSource
    {
        get => _isDuplicateSource;
        set => SetProperty(ref _isDuplicateSource, value);
    }

    public bool HasSourceKey => _sourceKey != KeyCode.None;

    public bool HasTarget => ToModel().IsConfigured || _targetType != RemapTargetType.None;

    public string SourceDisplayText =>
        _sourceKey == KeyCode.None
            ? _localization.GetString("Str_Placeholder_SelectKey", "Select key...")
            : KeyCatalog.GetDisplayName(_sourceKey, _localization.IsRussian);

    public string TargetDisplayText =>
        _targetType == RemapTargetType.None
            ? _localization.GetString("Str_Placeholder_SelectAction", "Select action...")
            : ToModel().GetTargetDisplayName(_localization.IsRussian);

    public void SetTargetDisable()
    {
        TargetType = RemapTargetType.Disable;
        TargetKey = KeyCode.None;
        Command = CommandAction.None;
        NotifyTargetChanged();
    }

    public void SetTargetKey(KeyCode key)
    {
        TargetType = RemapTargetType.Key;
        TargetKey = key;
        Command = CommandAction.None;
        NotifyTargetChanged();
    }

    public void SetTargetCommand(CommandAction command, KeyCode virtualFunctionKey = KeyCode.None)
    {
        TargetType = RemapTargetType.Command;
        Command = command;
        TargetKey = command == CommandAction.VirtualFunctionKey ? virtualFunctionKey : KeyCode.None;
        NotifyTargetChanged();
    }

    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(SourceDisplayText));
        OnPropertyChanged(nameof(TargetDisplayText));
    }

    public RemapRule ToModel() => new()
    {
        Id = Id,
        IsEnabled = IsEnabled,
        SourceKey = SourceKey,
        TargetType = TargetType,
        TargetKey = TargetKey,
        Command = Command
    };

    private void NotifyTargetChanged()
    {
        OnPropertyChanged(nameof(TargetDisplayText));
        OnPropertyChanged(nameof(HasTarget));
        _onChanged();
    }
}

/// <summary>
/// Central SettingsUI state coordinator managing config persistence, localization, theming,
/// BackgroundEngine Named Pipe IPC, and the local UI-only keyboard observer.
/// </summary>
public sealed class AppCoordinator : ObservableObject, IDisposable
{
    private readonly DispatcherTimer _enginePollTimer;

    private bool _suppressPersistence;
    private AppThemePreference _themePreference;
    private AppLanguagePreference _languagePreference;
    private bool _isGlobalDisable;
    private bool _isAutostartEnabled;
    private bool _isEngineConnected;
    private bool _isEngineHookActive;
    private bool _isEngineBusy;
    private bool _isTesterPauseActive;
    private bool _isCapturePauseActive;
    private bool _disposed;

    public AppCoordinator()
    {
        ConfigStorage = new ConfigStorageService();
        Startup = new StartupService();
        Localization = new LocalizationService();
        Theme = new ThemeService();
        EngineClient = new EngineIpcClient();
        UiObserver = new UiKeyboardObserverHook();

        Localization.LanguageChanged += OnLanguageChanged;

        _enginePollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _enginePollTimer.Tick += (_, _) => PollEngineStatus();
    }

    public ConfigStorageService ConfigStorage { get; }
    public StartupService Startup { get; }
    public LocalizationService Localization { get; }
    public ThemeService Theme { get; }
    public EngineIpcClient EngineClient { get; }
    public UiKeyboardObserverHook UiObserver { get; }

    public ObservableCollection<RemapRuleViewModel> Rules { get; } = [];

    public AppThemePreference ThemePreference
    {
        get => _themePreference;
        set
        {
            if (SetProperty(ref _themePreference, value))
            {
                Theme.Apply(value);
                PersistConfigAndNotifyEngine();
            }
        }
    }

    public AppLanguagePreference LanguagePreference
    {
        get => _languagePreference;
        set
        {
            if (SetProperty(ref _languagePreference, value))
            {
                Localization.Apply(value);
                PersistConfigAndNotifyEngine();
            }
        }
    }

    public bool IsGlobalDisable
    {
        get => _isGlobalDisable;
        set
        {
            if (SetProperty(ref _isGlobalDisable, value))
            {
                PersistConfigAndNotifyEngine();
                _ = Task.Run(() => EngineClient.SetPersistentPause(value));
            }
        }
    }

    public bool IsAutostartEnabled
    {
        get => _isAutostartEnabled;
        private set => SetProperty(ref _isAutostartEnabled, value);
    }

    public bool IsEngineConnected
    {
        get => _isEngineConnected;
        private set => SetProperty(ref _isEngineConnected, value);
    }

    public bool IsEngineHookActive
    {
        get => _isEngineHookActive;
        private set => SetProperty(ref _isEngineHookActive, value);
    }

    public bool IsEngineBusy
    {
        get => _isEngineBusy;
        private set => SetProperty(ref _isEngineBusy, value);
    }

    public bool IsTemporaryPauseRequested => _isTesterPauseActive || _isCapturePauseActive;

    public int ActiveRuleCount => Rules.Count(r => r.IsEnabled && r.ToModel().IsConfigured);

    public void Initialize()
    {
        var config = ConfigStorage.Load();
        ApplyConfig(config, saveAfter: false);

        IsAutostartEnabled = Startup.IsEnabled();
        UiObserver.Install();

        // Check whether BackgroundEngine.exe is already running (respecting manual Stop/Tray Exit)
        _ = Task.Run(() =>
        {
            var status = EngineClient.GetStatus();
            Application.Current?.Dispatcher.BeginInvoke(() => ApplyEngineStatus(status));
        });

        _enginePollTimer.Start();
    }

    public void AttachMainWindow(Window window)
    {
        Theme.AttachMainWindow(window);
    }

    public async Task<(bool Success, string? ErrorMessage)> StartBackgroundEngineAsync()
    {
        if (IsEngineBusy)
        {
            return (IsEngineConnected, null);
        }

        IsEngineBusy = true;
        try
        {
            var result = await Task.Run(() =>
            {
                bool ok = EngineClient.StartEngine(out var error);
                if (ok && IsTemporaryPauseRequested)
                {
                    EngineClient.SetTemporaryPause(true);
                }

                var status = ok ? EngineClient.GetStatus() : null;
                return (ok, error, status);
            });

            ApplyEngineStatus(result.status);
            return (result.ok, result.error);
        }
        finally
        {
            IsEngineBusy = false;
        }
    }

    public async Task<bool> StopBackgroundEngineAsync()
    {
        if (IsEngineBusy)
        {
            return !IsEngineConnected;
        }

        IsEngineBusy = true;
        try
        {
            bool stopped = await Task.Run(() => EngineClient.StopEngine());
            ApplyEngineStatus(stopped ? null : EngineClient.GetStatus());
            return stopped;
        }
        finally
        {
            IsEngineBusy = false;
        }
    }

    public void SetTesterTemporaryPause(bool paused)
    {
        if (_isTesterPauseActive == paused)
        {
            return;
        }

        _isTesterPauseActive = paused;
        OnPropertyChanged(nameof(IsTemporaryPauseRequested));
        _ = Task.Run(SyncTemporaryPauseToEngine);
    }

    public void SetCaptureTemporaryPause(bool paused)
    {
        if (_isCapturePauseActive == paused)
        {
            return;
        }

        _isCapturePauseActive = paused;
        OnPropertyChanged(nameof(IsTemporaryPauseRequested));
        _ = Task.Run(SyncTemporaryPauseToEngine);
    }

    public RemapRule? FindActiveRuleForKey(KeyCode key)
    {
        if (IsGlobalDisable || IsTemporaryPauseRequested)
        {
            return null;
        }

        foreach (var vm in Rules)
        {
            if (vm.IsEnabled && vm.SourceKey == key)
            {
                var model = vm.ToModel();
                if (model.IsConfigured)
                {
                    return model;
                }
            }
        }

        return null;
    }

    public RemapRuleViewModel AddRule()
    {
        var vm = new RemapRuleViewModel(new RemapRule(), Localization, OnRuleMutated);
        Rules.Add(vm);
        OnRuleMutated();
        return vm;
    }

    public void RemoveRule(RemapRuleViewModel rule)
    {
        if (Rules.Remove(rule))
        {
            OnRuleMutated();
        }
    }

    public KeyCode SuggestNextVirtualFunctionKey(KeyCode? currentKey = null)
    {
        if (currentKey.HasValue && KeyCatalog.IsVirtualFunctionKey(currentKey.Value))
        {
            return currentKey.Value;
        }

        var used = Rules
            .Where(r => r.TargetType == RemapTargetType.Command && r.Command == CommandAction.VirtualFunctionKey)
            .Select(r => r.TargetKey)
            .ToHashSet();

        foreach (var candidate in KeyCatalog.VirtualFunctionKeys)
        {
            if (!used.Contains(candidate))
            {
                return candidate;
            }
        }

        return KeyCode.F13;
    }

    public bool TrySetAutostart(bool enable, out string? errorMessage)
    {
        bool ok = Startup.SetEnabled(enable, out errorMessage);
        IsAutostartEnabled = Startup.IsEnabled();
        return ok;
    }

    public AppConfig BuildSnapshot() => new()
    {
        SchemaVersion = AppConfig.CurrentSchemaVersion,
        Theme = ThemePreference,
        Language = LanguagePreference,
        GlobalDisable = IsGlobalDisable,
        Rules = Rules.Select(r => r.ToModel()).ToList()
    };

    public void ExportConfig(string filePath)
    {
        ConfigStorage.ExportToFile(filePath, BuildSnapshot());
    }

    public bool TryImportConfig(string filePath, out string? errorMessage)
    {
        if (!ConfigStorage.TryImportFromFile(filePath, out var imported, out errorMessage) || imported is null)
        {
            return false;
        }

        ApplyConfig(imported, saveAfter: true);
        return true;
    }

    public void ResetToDefaults()
    {
        Startup.SetEnabled(false, out _);
        IsAutostartEnabled = Startup.IsEnabled();

        ApplyConfig(AppConfig.CreateDefault(), saveAfter: true);
    }

    private void ApplyConfig(AppConfig config, bool saveAfter)
    {
        _suppressPersistence = true;
        try
        {
            _themePreference = config.Theme;
            OnPropertyChanged(nameof(ThemePreference));
            Theme.Apply(config.Theme);

            _languagePreference = config.Language;
            OnPropertyChanged(nameof(LanguagePreference));
            Localization.Apply(config.Language);

            _isGlobalDisable = config.GlobalDisable;
            OnPropertyChanged(nameof(IsGlobalDisable));

            Rules.Clear();
            foreach (var rule in config.Rules)
            {
                Rules.Add(new RemapRuleViewModel(rule, Localization, OnRuleMutated));
            }

            RecomputeRuleMetadata();
        }
        finally
        {
            _suppressPersistence = false;
        }

        if (saveAfter)
        {
            PersistConfigAndNotifyEngine();
        }
    }

    private void OnRuleMutated()
    {
        RecomputeRuleMetadata();
        PersistConfigAndNotifyEngine();
    }

    private void RecomputeRuleMetadata()
    {
        var seenActiveSources = new HashSet<KeyCode>();
        foreach (var ruleVm in Rules)
        {
            if (ruleVm.IsEnabled && ruleVm.SourceKey != KeyCode.None)
            {
                ruleVm.IsDuplicateSource = !seenActiveSources.Add(ruleVm.SourceKey);
            }
            else
            {
                ruleVm.IsDuplicateSource = false;
            }
        }

        OnPropertyChanged(nameof(ActiveRuleCount));
    }

    private void SyncTemporaryPauseToEngine()
    {
        if (_disposed)
        {
            return;
        }

        var status = EngineClient.SetTemporaryPause(IsTemporaryPauseRequested);
        if (status.HasValue)
        {
            Application.Current?.Dispatcher.BeginInvoke(() => ApplyEngineStatus(status));
        }
    }

    private void PollEngineStatus()
    {
        if (_disposed)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            var status = EngineClient.GetStatus();
            Application.Current?.Dispatcher.BeginInvoke(() => ApplyEngineStatus(status));
        });
    }

    private void ApplyEngineStatus(EngineStatusSnapshot? status)
    {
        if (_disposed)
        {
            return;
        }

        if (!status.HasValue)
        {
            IsEngineConnected = false;
            IsEngineHookActive = false;
            return;
        }

        IsEngineConnected = true;
        IsEngineHookActive = status.Value.IsHookActive;

        // Keep SettingsUI synced if user toggled Pause via tray menu or Ctrl+Alt+F12 in BackgroundEngine
        if (_isGlobalDisable != status.Value.IsGloballyDisabled)
        {
            _isGlobalDisable = status.Value.IsGloballyDisabled;
            OnPropertyChanged(nameof(IsGlobalDisable));
        }
    }

    private void OnLanguageChanged()
    {
        foreach (var rule in Rules)
        {
            rule.RefreshLocalizedText();
        }
    }

    private void PersistConfigAndNotifyEngine()
    {
        if (_suppressPersistence)
        {
            return;
        }

        try
        {
            ConfigStorage.Save(BuildSnapshot());
            // FileSystemWatcher in BackgroundEngine automatically detects config.json changes;
            // also send explicit RELOAD over IPC for immediate synchronization.
            _ = Task.Run(() =>
            {
                var status = EngineClient.RequestReload();
                Application.Current?.Dispatcher.BeginInvoke(() => ApplyEngineStatus(status));
            });
        }
        catch
        {
            // Ignore transient IO failures during background saves
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _enginePollTimer.Stop();
        Localization.LanguageChanged -= OnLanguageChanged;
        UiObserver.Dispose();
        EngineClient.Dispose();
    }
}
