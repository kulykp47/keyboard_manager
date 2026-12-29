using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using KeyboardManager.Core.Models;
using KeyboardManager.Services;
using Wpf.Ui.Controls;

namespace KeyboardManager.Views.Dialogs;

public partial class CommandPickerDialog : FluentWindow
{
    private sealed record CommandListItem(
        CommandAction Action,
        string CategoryName,
        string Title,
        string Description,
        SymbolRegular Icon);

    private sealed record VirtualKeyOption(KeyCode Key, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public CommandPickerDialog(
        LocalizationService localization,
        CommandAction initialCommand,
        KeyCode suggestedVirtualKey)
    {
        InitializeComponent();

        var items = CommandCatalog.All.Select(def =>
        {
            string catKey = def.Category switch
            {
                CommandCategory.InputAndKeys => "Str_CmdCat_Input",
                CommandCategory.WindowManagement => "Str_CmdCat_Windows",
                CommandCategory.ClipboardAndEditing => "Str_CmdCat_Clipboard",
                _ => "Str_CmdCat_Media"
            };

            SymbolRegular icon = Enum.TryParse<SymbolRegular>(def.IconName, out var parsed)
                ? parsed
                : SymbolRegular.Flash24;

            return new CommandListItem(
                def.Action,
                localization.GetString(catKey, def.Category.ToString()),
                localization.GetString(def.ResourceKeyTitle, CommandCatalog.GetLocalizedTitle(def.Action, localization.IsRussian)),
                localization.GetString(def.ResourceKeyDescription, string.Empty),
                icon);
        }).ToList();

        var view = CollectionViewSource.GetDefaultView(items);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CommandListItem.CategoryName)));
        CommandsListBox.ItemsSource = view;

        var fKeyOptions = KeyCatalog.VirtualFunctionKeys
            .Select(k => new VirtualKeyOption(k, KeyCatalog.GetDisplayName(k, false)))
            .ToList();
        VirtualKeyComboBox.ItemsSource = fKeyOptions;

        var defaultKey = KeyCatalog.IsVirtualFunctionKey(suggestedVirtualKey)
            ? suggestedVirtualKey
            : KeyCode.F13;
        VirtualKeyComboBox.SelectedItem = fKeyOptions.First(o => o.Key == defaultKey);

        if (initialCommand != CommandAction.None)
        {
            var initialItem = items.FirstOrDefault(i => i.Action == initialCommand);
            if (initialItem is not null)
            {
                CommandsListBox.SelectedItem = initialItem;
                CommandsListBox.ScrollIntoView(initialItem);
            }
        }
    }

    public CommandAction SelectedCommand { get; private set; } = CommandAction.None;
    public KeyCode SelectedVirtualFunctionKey { get; private set; } = KeyCode.F13;

    private void OnCommandSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CommandsListBox.SelectedItem is CommandListItem item)
        {
            SelectedCommand = item.Action;
            VirtualKeyPanel.Visibility = item.Action == CommandAction.VirtualFunctionKey
                ? Visibility.Visible
                : Visibility.Collapsed;
            AcceptButton.IsEnabled = true;
        }
        else
        {
            SelectedCommand = CommandAction.None;
            VirtualKeyPanel.Visibility = Visibility.Collapsed;
            AcceptButton.IsEnabled = false;
        }
    }

    private void OnCommandsListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedCommand != CommandAction.None && SelectedCommand != CommandAction.VirtualFunctionKey)
        {
            ConfirmAndClose();
        }
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e) => ConfirmAndClose();

    private void ConfirmAndClose()
    {
        if (SelectedCommand == CommandAction.None)
        {
            return;
        }

        if (SelectedCommand == CommandAction.VirtualFunctionKey &&
            VirtualKeyComboBox.SelectedItem is VirtualKeyOption option)
        {
            SelectedVirtualFunctionKey = option.Key;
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
