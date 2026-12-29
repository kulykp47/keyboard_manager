using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardManager.Core.Models;
using KeyboardManager.ViewModels;
using KeyboardManager.Views.Dialogs;

namespace KeyboardManager.Views;

public partial class RemapView : UserControl
{
    private AppCoordinator? _coordinator;
    private RemapRuleViewModel? _activeDropdownRule;

    public RemapView()
    {
        InitializeComponent();
    }

    public void Initialize(AppCoordinator coordinator)
    {
        if (_coordinator is not null)
        {
            _coordinator.Rules.CollectionChanged -= OnRulesCollectionChanged;
            _coordinator.PropertyChanged -= OnCoordinatorPropertyChanged;
        }

        _coordinator = coordinator;
        RulesItemsControl.ItemsSource = coordinator.Rules;

        coordinator.Rules.CollectionChanged += OnRulesCollectionChanged;
        coordinator.PropertyChanged += OnCoordinatorPropertyChanged;

        UpdateEmptyStateAndCounter();
    }

    private void OnRulesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateEmptyStateAndCounter();
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppCoordinator.ActiveRuleCount))
        {
            UpdateEmptyStateAndCounter();
        }
    }

    private void UpdateEmptyStateAndCounter()
    {
        if (_coordinator is null)
        {
            return;
        }

        bool isEmpty = _coordinator.Rules.Count == 0;
        EmptyStatePanel.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        RulesScrollViewer.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        ActiveRulesCountText.Text = _coordinator.ActiveRuleCount.ToString();
    }

    private void OnAddRuleClick(object sender, RoutedEventArgs e)
    {
        _coordinator?.AddRule();
    }

    private void OnDeleteRuleClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: RemapRuleViewModel rule })
        {
            _coordinator.RemoveRule(rule);
        }
    }

    private void OnDropDownPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: RemapRuleViewModel rule })
        {
            _activeDropdownRule = rule;
        }
    }

    private RemapRuleViewModel? ResolveRule(object sender)
    {
        if (sender is System.Windows.Controls.MenuItem
            {
                Parent: ContextMenu { PlacementTarget: FrameworkElement { DataContext: RemapRuleViewModel fromTarget } }
            })
        {
            return fromTarget;
        }

        if (sender is FrameworkElement { DataContext: RemapRuleViewModel fromSelf })
        {
            return fromSelf;
        }

        return _activeDropdownRule;
    }

    private void OnSourcePickKeyClick(object sender, RoutedEventArgs e)
    {
        var rule = ResolveRule(sender);
        if (rule is null)
        {
            return;
        }

        var picked = ShowKeyCaptureDialog();
        if (picked != KeyCode.None)
        {
            rule.SourceKey = picked;
        }
    }

    private void OnSourcePickKeyMouseClick(object sender, RoutedEventArgs e)
    {
        var rule = ResolveRule(sender);
        if (rule is null)
        {
            return;
        }

        var picked = ShowMouseKeyPickerDialog(rule.SourceKey);
        if (picked != KeyCode.None)
        {
            rule.SourceKey = picked;
        }
    }

    private void OnTargetDisableClick(object sender, RoutedEventArgs e)
    {
        var rule = ResolveRule(sender);
        rule?.SetTargetDisable();
    }

    private void OnTargetCommandClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null)
        {
            return;
        }

        var rule = ResolveRule(sender);
        if (rule is null)
        {
            return;
        }

        var suggestedFKey = _coordinator.SuggestNextVirtualFunctionKey(
            rule.TargetType == RemapTargetType.Command && rule.Command == CommandAction.VirtualFunctionKey
                ? rule.TargetKey
                : null);

        var dialog = new CommandPickerDialog(
            _coordinator.Localization,
            rule.TargetType == RemapTargetType.Command ? rule.Command : CommandAction.None,
            suggestedFKey)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true && dialog.SelectedCommand != CommandAction.None)
        {
            rule.SetTargetCommand(dialog.SelectedCommand, dialog.SelectedVirtualFunctionKey);
        }
    }

    private void OnTargetPickKeyClick(object sender, RoutedEventArgs e)
    {
        var rule = ResolveRule(sender);
        if (rule is null)
        {
            return;
        }

        var picked = ShowKeyCaptureDialog();
        if (picked != KeyCode.None)
        {
            rule.SetTargetKey(picked);
        }
    }

    private void OnTargetPickKeyMouseClick(object sender, RoutedEventArgs e)
    {
        var rule = ResolveRule(sender);
        if (rule is null)
        {
            return;
        }

        var initialKey = rule.TargetType == RemapTargetType.Key ? rule.TargetKey : KeyCode.None;
        var picked = ShowMouseKeyPickerDialog(initialKey);
        if (picked != KeyCode.None)
        {
            rule.SetTargetKey(picked);
        }
    }

    private KeyCode ShowKeyCaptureDialog()
    {
        if (_coordinator is null)
        {
            return KeyCode.None;
        }

        var dialog = new KeyCaptureDialog(_coordinator.HookService.Engine, _coordinator.Localization)
        {
            Owner = Window.GetWindow(this)
        };

        return dialog.ShowDialog() == true ? dialog.CapturedKey : KeyCode.None;
    }

    private KeyCode ShowMouseKeyPickerDialog(KeyCode initialKey)
    {
        if (_coordinator is null)
        {
            return KeyCode.None;
        }

        var dialog = new VirtualKeyboardPickerDialog(_coordinator.Localization, initialKey)
        {
            Owner = Window.GetWindow(this)
        };

        return dialog.ShowDialog() == true ? dialog.SelectedKey : KeyCode.None;
    }
}
