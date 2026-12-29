using System.Windows;
using System.Windows.Controls;
using KeyboardManager.Core.Models;
using KeyboardManager.ViewModels;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views.Dialogs;

public partial class KeyCaptureDialog : FluentWindow
{
    private readonly AppCoordinator _coordinator;

    public KeyCaptureDialog(AppCoordinator coordinator)
    {
        _coordinator = coordinator;

        InitializeComponent();

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    public KeyCode CapturedKey { get; private set; } = KeyCode.None;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _coordinator.SetCaptureTemporaryPause(true);
        _coordinator.UiObserver.KeyCaptured += OnObserverKeyCaptured;
        _coordinator.UiObserver.SetCaptureMode(true);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _coordinator.UiObserver.KeyCaptured -= OnObserverKeyCaptured;
        _coordinator.UiObserver.SetCaptureMode(false);
        _coordinator.SetCaptureTemporaryPause(false);
    }

    private void OnObserverKeyCaptured(KeyCode key)
    {
        Dispatcher.BeginInvoke(() =>
        {
            CapturedKey = key;
            CapturedKeyLabel.Text = KeyCatalog.GetDisplayName(key, _coordinator.Localization.IsRussian);
            CapturedKeyHexLabel.Text = KeyCatalog.GetHexCode(key);
            CapturedKeyHexLabel.Visibility = Visibility.Visible;

            CapturedKeyCard.SetResourceReference(Border.BorderBrushProperty, "KeyCapPressedBorder");
            AcceptButton.IsEnabled = true;
        });
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e)
    {
        if (CapturedKey == KeyCode.None)
        {
            return;
        }

        DialogResult = true;
        Close();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
