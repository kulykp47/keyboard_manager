using System.Windows;
using System.Windows.Controls;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;
using KeyboardManager.Services;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views.Dialogs;

public partial class KeyCaptureDialog : FluentWindow
{
    private readonly RemapEngine _engine;
    private readonly LocalizationService _localization;

    public KeyCaptureDialog(RemapEngine engine, LocalizationService localization)
    {
        _engine = engine;
        _localization = localization;

        InitializeComponent();

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    public KeyCode CapturedKey { get; private set; } = KeyCode.None;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _engine.KeyCaptured += OnEngineKeyCaptured;
        _engine.SetCaptureMode(true);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _engine.KeyCaptured -= OnEngineKeyCaptured;
        _engine.SetCaptureMode(false);
    }

    private void OnEngineKeyCaptured(KeyCode key)
    {
        Dispatcher.BeginInvoke(() =>
        {
            CapturedKey = key;
            CapturedKeyLabel.Text = KeyCatalog.GetDisplayName(key, _localization.IsRussian);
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
