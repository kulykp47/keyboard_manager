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

        TesterPage.SetTabActive(TabTester.IsChecked == true);
        UpdateStatusIndicators();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _coordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
        TesterPage.SetTabActive(false);
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppCoordinator.IsGlobalDisable)
            or nameof(AppCoordinator.IsEngineConnected)
            or nameof(AppCoordinator.IsEngineHookActive)
            or nameof(AppCoordinator.IsEngineBusy)
            or nameof(AppCoordinator.IsTemporaryPauseRequested))
        {
            UpdateStatusIndicators();
        }
    }

    private void UpdateStatusIndicators()
    {
        bool connected = _coordinator.IsEngineConnected;
        bool paused = _coordinator.IsGlobalDisable;
        bool tempPaused = _coordinator.IsTemporaryPauseRequested;
        bool busy = _coordinator.IsEngineBusy;

        GlobalDisableBanner.IsOpen = connected && paused;
        EngineOfflineBanner.IsOpen = !connected;

        HeaderEngineToggleButton.IsEnabled = !busy;

        if (!connected)
        {
            StatusDot.SetResourceReference(Shape.FillProperty, "StatusPausedBrush");
            StatusChipText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Status_Offline");

            HeaderEngineToggleButton.SetResourceReference(ContentProperty, "Str_Engine_Start");
            HeaderEngineToggleButton.Icon = new SymbolIcon(SymbolRegular.Play24);
            HeaderEngineToggleButton.Appearance = ControlAppearance.Primary;
        }
        else
        {
            if (paused)
            {
                StatusDot.SetResourceReference(Shape.FillProperty, "StatusPausedBrush");
                StatusChipText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Status_Paused");
            }
            else if (tempPaused)
            {
                StatusDot.SetResourceReference(Shape.FillProperty, "StatusPausedBrush");
                StatusChipText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Status_TestingPaused");
            }
            else
            {
                StatusDot.SetResourceReference(Shape.FillProperty, "StatusActiveBrush");
                StatusChipText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Status_Active");
            }

            HeaderEngineToggleButton.SetResourceReference(ContentProperty, "Str_Engine_Stop");
            HeaderEngineToggleButton.Icon = new SymbolIcon(SymbolRegular.Stop24);
            HeaderEngineToggleButton.Appearance = ControlAppearance.Secondary;
        }
    }

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        if (TesterPage is null || RemapPage is null || SettingsPage is null)
        {
            return;
        }

        bool isTester = TabTester.IsChecked == true;
        TesterPage.Visibility = isTester ? Visibility.Visible : Visibility.Collapsed;
        RemapPage.Visibility = TabRemap.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = TabSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        TesterPage.SetTabActive(isTester);
    }

    private void OnResumeRemappingClick(object sender, RoutedEventArgs e)
    {
        _coordinator.IsGlobalDisable = false;
    }

    private async void OnStartEngineClick(object sender, RoutedEventArgs e)
    {
        await _coordinator.StartBackgroundEngineAsync();
    }

    private async void OnHeaderEngineToggleClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator.IsEngineConnected)
        {
            await _coordinator.StopBackgroundEngineAsync();
        }
        else
        {
            await _coordinator.StartBackgroundEngineAsync();
        }
    }
}
