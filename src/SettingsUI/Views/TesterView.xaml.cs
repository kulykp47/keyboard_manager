using System.Windows;
using System.Windows.Controls;
using KeyboardManager.Controls;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;
using KeyboardManager.ViewModels;

namespace KeyboardManager.Views;

public partial class TesterView : UserControl
{
    private AppCoordinator? _coordinator;
    private ObservedKeyEvent? _lastObservedEvent;
    private bool _isTabActive = true;

    public TesterView()
    {
        InitializeComponent();
        VirtualKeyboard.InteractionMode = KeyboardInteractionMode.Tester;
    }

    public void Initialize(AppCoordinator coordinator)
    {
        if (_coordinator is not null)
        {
            _coordinator.UiObserver.PhysicalKeyObserved -= OnPhysicalKeyObserved;
            _coordinator.Localization.LanguageChanged -= OnLanguageChanged;
        }

        _coordinator = coordinator;
        VirtualKeyboard.ShowRussianLegends = coordinator.Localization.IsRussian;
        UpdateCounterText();

        coordinator.UiObserver.PhysicalKeyObserved += OnPhysicalKeyObserved;
        coordinator.Localization.LanguageChanged += OnLanguageChanged;

        SyncEngineTemporaryPause();
    }

    public void SetTabActive(bool active)
    {
        _isTabActive = active;
        SyncEngineTemporaryPause();
    }

    private void SyncEngineTemporaryPause()
    {
        if (_coordinator is null)
        {
            return;
        }

        bool shouldPause = _isTabActive && PauseRemapsToggle.IsChecked == true;
        _coordinator.SetTesterTemporaryPause(shouldPause);
    }

    private void OnPauseRemapsToggleClick(object sender, RoutedEventArgs e)
    {
        SyncEngineTemporaryPause();
    }

    private void OnPhysicalKeyObserved(ObservedKeyEvent keyEvent)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_coordinator is null)
            {
                return;
            }

            VirtualKeyboard.UpdateTesterKeyState(keyEvent.Key, keyEvent.IsKeyDown);
            UpdateCounterText();

            if (keyEvent.IsKeyDown || _lastObservedEvent is null)
            {
                var matchingRule = _coordinator.FindActiveRuleForKey(keyEvent.Key);
                _lastObservedEvent = keyEvent with { AppliedRule = matchingRule };
                RenderLastKeyInfo();
            }
        });
    }

    private void OnLanguageChanged()
    {
        if (_coordinator is null)
        {
            return;
        }

        VirtualKeyboard.ShowRussianLegends = _coordinator.Localization.IsRussian;
        RenderLastKeyInfo();
    }

    private void RenderLastKeyInfo()
    {
        if (_coordinator is null)
        {
            return;
        }

        if (_lastObservedEvent is null)
        {
            LastKeyValueText.Text = _coordinator.Localization.GetString("Str_Tester_NonePressed", "Press any key...");
            ScanCodePanel.Visibility = Visibility.Collapsed;
            RemapHintPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var ev = _lastObservedEvent.Value;
        bool isRu = _coordinator.Localization.IsRussian;
        LastKeyValueText.Text = $"{KeyCatalog.GetDisplayName(ev.Key, isRu)} ({KeyCatalog.GetHexCode(ev.Key)})";

        ScanCodeValueText.Text = $"0x{ev.ScanCode:X2}";
        ScanCodePanel.Visibility = Visibility.Visible;

        if (ev.AppliedRule is not null)
        {
            RemapHintValueText.Text = ev.AppliedRule.GetTargetDisplayName(isRu);
            RemapHintPanel.Visibility = Visibility.Visible;
        }
        else
        {
            RemapHintPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateCounterText()
    {
        TestedCounterText.Text = $"{VirtualKeyboard.TestedKeyCount} / {VirtualKeyboard.TotalKeyCount}";
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        VirtualKeyboard.ResetTester();
        _lastObservedEvent = null;
        UpdateCounterText();
        RenderLastKeyInfo();
    }
}
