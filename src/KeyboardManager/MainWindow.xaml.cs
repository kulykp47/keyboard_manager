using System.ComponentModel;
using System.Windows;
using System.Windows.Shapes;
using KeyboardManager.ViewModels;
using Wpf.Ui.Controls;

namespace KeyboardManager;

public partial class MainWindow : FluentWindow
{
    private readonly AppCoordinator _coordinator;

    public MainWindow(AppCoordinator coordinator)
    {
        _coordinator = coordinator;
        InitializeComponent();

        Loaded += OnWindowLoaded;
        Closed += OnWindowClosed;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        _coordinator.AttachMainWindow(this);
        _coordinator.PropertyChanged += OnCoordinatorPropertyChanged;

        TesterPage.Initialize(_coordinator);
        RemapPage.Initialize(_coordinator);
        SettingsPage.Initialize(_coordinator);

        UpdateStatusIndicators();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _coordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppCoordinator.IsGlobalDisable) or nameof(AppCoordinator.IsHookActive))
        {
            UpdateStatusIndicators();
        }
    }

    private void UpdateStatusIndicators()
    {
        bool paused = _coordinator.IsGlobalDisable;
        GlobalDisableBanner.IsOpen = paused;
        HookErrorBanner.IsOpen = !_coordinator.IsHookActive;

        StatusDot.SetResourceReference(
            Shape.FillProperty,
            paused ? "StatusPausedBrush" : "StatusActiveBrush");

        StatusChipText.SetResourceReference(
            System.Windows.Controls.TextBlock.TextProperty,
            paused ? "Str_Status_Paused" : "Str_Status_Active");
    }

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        if (TesterPage is null || RemapPage is null || SettingsPage is null)
        {
            return;
        }

        TesterPage.Visibility = TabTester.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RemapPage.Visibility = TabRemap.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = TabSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnResumeRemappingClick(object sender, RoutedEventArgs e)
    {
        _coordinator.IsGlobalDisable = false;
    }
}
