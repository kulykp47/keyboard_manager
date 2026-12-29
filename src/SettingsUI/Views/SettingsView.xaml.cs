using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using KeyboardManager.Core.Models;
using KeyboardManager.ViewModels;
using KeyboardManager.Views.Dialogs;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views;

public partial class SettingsView : UserControl
{
    private AppCoordinator? _coordinator;
    private bool _isSyncingUi;

    public SettingsView()
    {
        InitializeComponent();
    }

    public void Initialize(AppCoordinator coordinator)
    {
        if (_coordinator is not null)
        {
            _coordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
        }

        _coordinator = coordinator;
        coordinator.PropertyChanged += OnCoordinatorPropertyChanged;
        SyncControlsFromCoordinator();
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppCoordinator.ThemePreference)
            or nameof(AppCoordinator.LanguagePreference)
            or nameof(AppCoordinator.IsGlobalDisable)
            or nameof(AppCoordinator.IsAutostartEnabled)
            or nameof(AppCoordinator.IsEngineConnected)
            or nameof(AppCoordinator.IsEngineBusy))
        {
            SyncControlsFromCoordinator();
        }
    }

    private void SyncControlsFromCoordinator()
    {
        if (_coordinator is null)
        {
            return;
        }

        _isSyncingUi = true;
        try
        {
            SelectComboByTag(ThemeComboBox, _coordinator.ThemePreference.ToString());
            SelectComboByTag(LanguageComboBox, _coordinator.LanguagePreference.ToString());
            AutostartToggle.IsChecked = _coordinator.IsAutostartEnabled;
            GlobalDisableToggle.IsChecked = _coordinator.IsGlobalDisable;

            bool running = _coordinator.IsEngineConnected;
            bool busy = _coordinator.IsEngineBusy;

            StartEngineButton.IsEnabled = !running && !busy;
            StopEngineButton.IsEnabled = running && !busy;

            SettingsEngineDot.SetResourceReference(
                System.Windows.Shapes.Shape.FillProperty,
                running ? "StatusActiveBrush" : "StatusPausedBrush");
            SettingsEngineStatusText.SetResourceReference(
                System.Windows.Controls.TextBlock.TextProperty,
                running ? "Str_Status_Active" : "Str_Status_Offline");
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private static void SelectComboByTag(ComboBox comboBox, string tag)
    {
        foreach (var item in comboBox.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = cbi;
                return;
            }
        }
    }

    private async void OnStartEngineClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        var (ok, error) = await _coordinator.StartBackgroundEngineAsync();
        if (ok)
        {
            ShowStatus(InfoBarSeverity.Success, _coordinator.Localization.GetString("Str_Msg_EngineStarted"));
        }
        else
        {
            ShowStatus(
                InfoBarSeverity.Error,
                $"{_coordinator.Localization.GetString("Str_Msg_EngineStartError")} {error}");
        }
    }

    private async void OnStopEngineClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        bool stopped = await _coordinator.StopBackgroundEngineAsync();
        if (stopped)
        {
            ShowStatus(InfoBarSeverity.Informational, _coordinator.Localization.GetString("Str_Msg_EngineStopped"));
        }
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi || _coordinator is null)
        {
            return;
        }

        if (ThemeComboBox.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<AppThemePreference>(item.Tag?.ToString(), out var preference))
        {
            _coordinator.ThemePreference = preference;
        }
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi || _coordinator is null)
        {
            return;
        }

        if (LanguageComboBox.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<AppLanguagePreference>(item.Tag?.ToString(), out var preference))
        {
            _coordinator.LanguagePreference = preference;
        }
    }

    private void OnAutostartToggleClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || _coordinator is null)
        {
            return;
        }

        bool desired = AutostartToggle.IsChecked == true;
        if (!_coordinator.TrySetAutostart(desired, out var error))
        {
            SyncControlsFromCoordinator();
            ShowStatus(
                InfoBarSeverity.Error,
                $"{_coordinator.Localization.GetString("Str_Msg_AutostartError")} {error}");
        }
    }

    private void OnGlobalDisableToggleClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || _coordinator is null)
        {
            return;
        }

        _coordinator.IsGlobalDisable = GlobalDisableToggle.IsChecked == true;
    }

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = "keyboard-manager-config.json",
            DefaultExt = ".json",
            Filter = _coordinator.Localization.GetString("Str_FileFilter_Json", "JSON (*.json)|*.json")
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            _coordinator.ExportConfig(dialog.FileName);
            ShowStatus(InfoBarSeverity.Success, _coordinator.Localization.GetString("Str_Msg_ExportSuccess"));
        }
        catch (Exception ex)
        {
            ShowStatus(
                InfoBarSeverity.Error,
                $"{_coordinator.Localization.GetString("Str_Msg_ExportError")} {ex.Message}");
        }
    }

    private void OnImportClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            DefaultExt = ".json",
            Filter = _coordinator.Localization.GetString("Str_FileFilter_Json", "JSON (*.json)|*.json")
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        if (_coordinator.TryImportConfig(dialog.FileName, out var error))
        {
            SyncControlsFromCoordinator();
            ShowStatus(InfoBarSeverity.Success, _coordinator.Localization.GetString("Str_Msg_ImportSuccess"));
        }
        else
        {
            ShowStatus(
                InfoBarSeverity.Error,
                $"{_coordinator.Localization.GetString("Str_Msg_ImportError")} {error}");
        }
    }

    private void OnResetSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        var loc = _coordinator.Localization;
        var confirm = new ConfirmDialog(
            loc.GetString("Str_Msg_ResetConfirm_Title", "Reset Settings"),
            loc.GetString("Str_Msg_ResetConfirm_Body"),
            loc.GetString("Str_Settings_Reset_Button", "Reset"))
        {
            Owner = Window.GetWindow(this)
        };

        if (confirm.ShowDialog() == true)
        {
            _coordinator.ResetToDefaults();
            SyncControlsFromCoordinator();
            ShowStatus(InfoBarSeverity.Informational, loc.GetString("Str_Msg_ResetSuccess"));
        }
    }

    private void ShowStatus(InfoBarSeverity severity, string message)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }
}
