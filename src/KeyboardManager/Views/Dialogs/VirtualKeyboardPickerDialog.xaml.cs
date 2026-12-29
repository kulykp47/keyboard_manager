using System.Windows;
using KeyboardManager.Controls;
using KeyboardManager.Core.Models;
using KeyboardManager.Services;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views.Dialogs;

public partial class VirtualKeyboardPickerDialog : FluentWindow
{
    private readonly LocalizationService _localization;

    public VirtualKeyboardPickerDialog(LocalizationService localization, KeyCode initialKey = KeyCode.None)
    {
        _localization = localization;

        InitializeComponent();

        KeyboardPicker.InteractionMode = KeyboardInteractionMode.Picker;
        KeyboardPicker.ShowRussianLegends = localization.IsRussian;
        KeyboardPicker.KeySelected += OnKeySelected;
        KeyboardPicker.KeyDoubleClicked += OnKeyDoubleClicked;

        if (initialKey != KeyCode.None)
        {
            KeyboardPicker.SelectedKey = initialKey;
            OnKeySelected(initialKey);
        }
    }

    public KeyCode SelectedKey { get; private set; } = KeyCode.None;

    private void OnKeySelected(KeyCode key)
    {
        SelectedKey = key;
        SelectedKeyText.Text = $"{KeyCatalog.GetDisplayName(key, _localization.IsRussian)} ({KeyCatalog.GetHexCode(key)})";
        AcceptButton.IsEnabled = key != KeyCode.None;
    }

    private void OnKeyDoubleClicked(KeyCode key)
    {
        SelectedKey = key;
        DialogResult = true;
        Close();
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e)
    {
        if (SelectedKey == KeyCode.None)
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
