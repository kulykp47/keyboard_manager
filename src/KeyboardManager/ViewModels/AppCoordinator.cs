using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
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
/// Central application state coordinator linking persistence, localization, theming, startup, and the WH_KEYBOARD_LL hook.
/// </summary>
public sealed class AppCoordinator : ObservableObject, IDisposable
{
    private bool _suppressPersistence;
    private AppThemePreference _themePreference;
    private AppLanguagePreference _languagePreference;
    private bool _isGlobalDisable;
    private bool _isAutostartEnabled;
    private bool _isHookActive;

    public AppCoordinator()
    {
        ConfigStorage = new ConfigStorageService();
        Startup = new StartupService();
        Localization = new LocalizationService();
        Theme = new ThemeService();
        HookService = new KeyboardHookService();

        HookService.Engine.GlobalDisableChanged += OnEngineGlobalDisableChanged;
        Localization.LanguageChanged += OnLanguageChanged;
    }

    public ConfigStorageService ConfigStorage { get; }
    public StartupService Startup { get; }
    public LocalizationService Localization { get; }
    public ThemeService Theme { get; }
    public KeyboardHookService HookService { get; }

    public ObservableCollection<RemapRuleViewModel> Rules { get; } = [];

    public AppThemePreference ThemePreference
    {
        get => _themePreference;
        set
        {
            if (SetProperty(ref _themePreference, value))
            {
                Theme.Apply(value);
                PersistConfig();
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
                PersistConfig();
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
                HookService.Engine.SetGlobalDisable(value);
                PersistConfig();
            }
        }
    }

    public bool IsAutostartEnabled
    {
        get => _isAutostartEnabled;
        private set => SetProperty(ref _isAutostartEnabled, value);
    }

    public bool IsHookActive
    {
        get => _isHookActive;
        private set => SetProperty(ref _isHookActive, value);
    }

    public int ActiveRuleCount => Rules.Count(r => r.IsEnabled && r.ToModel().IsConfigured);

    public void Initialize()
    {
        var config = ConfigStorage.Load();
        ApplyConfig(config, saveAfter: false);

        IsAutostartEnabled = Startup.IsEnabled();
        IsHookActive = HookService.Install();
    }

    public void AttachMainWindow(Window window)
    {
        Theme.AttachMainWindow(window);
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
            HookService.Engine.SetGlobalDisable(config.GlobalDisable);

            Rules.Clear();
            foreach (var rule in config.Rules)
            {
                Rules.Add(new RemapRuleViewModel(rule, Localization, OnRuleMutated));
            }

            SyncRulesToEngine();
        }
        finally
        {
            _suppressPersistence = false;
        }

        if (saveAfter)
        {
            PersistConfig();
        }
    }

    private void OnRuleMutated()
    {
        SyncRulesToEngine();
        PersistConfig();
    }

    private void SyncRulesToEngine()
    {
        var seenActiveSources = new HashSet<KeyCode>();
        var models = new List<RemapRule>(Rules.Count);

        foreach (var ruleVm in Rules)
        {
            var model = ruleVm.ToModel();
            models.Add(model);

            if (ruleVm.IsEnabled && ruleVm.SourceKey != KeyCode.None)
            {
                ruleVm.IsDuplicateSource = !seenActiveSources.Add(ruleVm.SourceKey);
            }
            else
            {
                ruleVm.IsDuplicateSource = false;
            }
        }

        HookService.Engine.SetRules(models);
        OnPropertyChanged(nameof(ActiveRuleCount));
    }

    private void OnEngineGlobalDisableChanged(bool disabled)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (_isGlobalDisable != disabled)
            {
                _isGlobalDisable = disabled;
                OnPropertyChanged(nameof(IsGlobalDisable));
                PersistConfig();
            }
        });
    }

    private void OnLanguageChanged()
    {
        foreach (var rule in Rules)
        {
            rule.RefreshLocalizedText();
        }
    }

    private void PersistConfig()
    {
        if (_suppressPersistence)
        {
            return;
        }

        try
        {
            ConfigStorage.Save(BuildSnapshot());
        }
        catch
        {
            // Ignore transient IO failures during background saves
        }
    }

    public void Dispose()
    {
        HookService.Engine.GlobalDisableChanged -= OnEngineGlobalDisableChanged;
        Localization.LanguageChanged -= OnLanguageChanged;
        HookService.Dispose();
    }
}
