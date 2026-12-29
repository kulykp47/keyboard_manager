using System.Windows;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views.Dialogs;

public partial class ConfirmDialog : FluentWindow
{
    public ConfirmDialog(string title, string message, string confirmButtonText, ControlAppearance confirmAppearance = ControlAppearance.Danger)
    {
        InitializeComponent();

        Title = title;
        DialogTitleBar.Title = title;
        MessageTextBlock.Text = message;
        ConfirmButton.Content = confirmButtonText;
        ConfirmButton.Appearance = confirmAppearance;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
