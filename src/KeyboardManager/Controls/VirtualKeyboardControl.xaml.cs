using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeyboardManager.Core.Keyboard;
using KeyboardManager.Core.Models;

namespace KeyboardManager.Controls;

public enum KeyboardInteractionMode
{
    Tester,
    Picker
}

public partial class VirtualKeyboardControl : UserControl
{
    private const double UnitPx = 54.0;
    private const double KeyGap = 5.0;

    private enum KeyVisualState
    {
        Idle,
        Pressed,
        Tested,
        Selected
    }

    private sealed class KeyCapVisual
    {
        public required VirtualKeyDefinition Definition { get; init; }
        public required Border Border { get; init; }
        public required TextBlock PrimaryText { get; init; }
        public TextBlock? SecondaryText { get; init; }
        public TextBlock? RussianText { get; init; }
        public required TranslateTransform PressTransform { get; init; }
        public KeyVisualState State { get; set; } = KeyVisualState.Idle;
        public bool IsHovered { get; set; }
    }

    private readonly Dictionary<KeyCode, KeyCapVisual> _keyVisuals = new();
    private readonly HashSet<KeyCode> _testedKeys = [];
    private readonly HashSet<KeyCode> _pressedKeys = [];

    private KeyboardInteractionMode _interactionMode = KeyboardInteractionMode.Tester;
    private KeyCode _selectedKey = KeyCode.None;
    private bool _showRussianLegends;

    public VirtualKeyboardControl()
    {
        InitializeComponent();
        KeyboardCanvas.Width = KeyboardLayoutModel.TotalUnitsWidth * UnitPx;
        KeyboardCanvas.Height = KeyboardLayoutModel.TotalUnitsHeight * UnitPx;
        BuildKeyboard();
    }

    public KeyboardInteractionMode InteractionMode
    {
        get => _interactionMode;
        set
        {
            if (_interactionMode == value)
            {
                return;
            }

            _interactionMode = value;
            UpdateCursorAndStates();
        }
    }

    public bool ShowRussianLegends
    {
        get => _showRussianLegends;
        set
        {
            if (_showRussianLegends == value)
            {
                return;
            }

            _showRussianLegends = value;
            foreach (var cap in _keyVisuals.Values)
            {
                if (cap.RussianText is not null)
                {
                    cap.RussianText.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                }

                cap.Border.ToolTip = FormatKeyTooltip(cap.Definition.Key, value);
            }
        }
    }

    public KeyCode SelectedKey
    {
        get => _selectedKey;
        set
        {
            if (_selectedKey == value)
            {
                return;
            }

            KeyCode previous = _selectedKey;
            _selectedKey = value;

            if (previous != KeyCode.None && _keyVisuals.TryGetValue(previous, out var prevVisual))
            {
                prevVisual.State = KeyVisualState.Idle;
                ApplyKeyVisualBrushes(prevVisual);
            }

            if (_selectedKey != KeyCode.None && _keyVisuals.TryGetValue(_selectedKey, out var nextVisual))
            {
                nextVisual.State = KeyVisualState.Selected;
                ApplyKeyVisualBrushes(nextVisual);
            }
        }
    }

    public int TotalKeyCount => _keyVisuals.Count;
    public int TestedKeyCount => _testedKeys.Count;

    public event Action<KeyCode>? KeySelected;
    public event Action<KeyCode>? KeyDoubleClicked;

    public void UpdateTesterKeyState(KeyCode key, bool isDown)
    {
        if (_interactionMode != KeyboardInteractionMode.Tester)
        {
            return;
        }

        if (!_keyVisuals.TryGetValue(key, out var visual))
        {
            return;
        }

        // Mark as tested on either Down or Up (covers PrintScreen quirks)
        _testedKeys.Add(key);

        if (isDown)
        {
            _pressedKeys.Add(key);
            visual.State = KeyVisualState.Pressed;
            visual.PressTransform.Y = 1.5;
        }
        else
        {
            _pressedKeys.Remove(key);
            visual.State = KeyVisualState.Tested;
            visual.PressTransform.Y = 0.0;
        }

        ApplyKeyVisualBrushes(visual);
    }

    public void ResetTester()
    {
        _testedKeys.Clear();
        _pressedKeys.Clear();

        foreach (var visual in _keyVisuals.Values)
        {
            visual.State = KeyVisualState.Idle;
            visual.PressTransform.Y = 0.0;
            ApplyKeyVisualBrushes(visual);
        }
    }

    private void BuildKeyboard()
    {
        KeyboardCanvas.Children.Clear();
        _keyVisuals.Clear();

        foreach (var def in KeyboardLayoutModel.Standard104)
        {
            var pressTransform = new TranslateTransform(0, 0);

            var grid = new Grid
            {
                Margin = new Thickness(5, 4, 5, 4)
            };

            TextBlock? secondaryText = null;
            if (!string.IsNullOrEmpty(def.SecondaryLabel))
            {
                secondaryText = new TextBlock
                {
                    Text = def.SecondaryLabel,
                    FontSize = def.SecondaryLabel.Length > 2 ? 8.5 : 10,
                    FontWeight = FontWeights.Medium,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    IsHitTestVisible = false
                };
                grid.Children.Add(secondaryText);
            }

            bool hasTopLeftSub = secondaryText is not null;
            var primaryText = new TextBlock
            {
                Text = def.PrimaryLabel,
                FontSize = def.IsCompactText ? 11.5 : 14.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = hasTopLeftSub ? HorizontalAlignment.Center : HorizontalAlignment.Center,
                VerticalAlignment = hasTopLeftSub ? VerticalAlignment.Bottom : VerticalAlignment.Center,
                Margin = hasTopLeftSub ? new Thickness(0, 0, 0, 1) : new Thickness(0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false
            };
            grid.Children.Add(primaryText);

            TextBlock? russianText = null;
            if (!string.IsNullOrEmpty(def.RussianLabel))
            {
                russianText = new TextBlock
                {
                    Text = def.RussianLabel,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Medium,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Visibility = _showRussianLegends ? Visibility.Visible : Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                grid.Children.Add(russianText);
            }

            var border = new Border
            {
                Width = def.Width * UnitPx - KeyGap,
                Height = def.Height * UnitPx - KeyGap,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1, 1, 1, 2.5),
                RenderTransform = pressTransform,
                Child = grid,
                ToolTip = FormatKeyTooltip(def.Key, _showRussianLegends)
            };

            Canvas.SetLeft(border, def.X * UnitPx + KeyGap * 0.5);
            Canvas.SetTop(border, def.Y * UnitPx + KeyGap * 0.5);

            var visual = new KeyCapVisual
            {
                Definition = def,
                Border = border,
                PrimaryText = primaryText,
                SecondaryText = secondaryText,
                RussianText = russianText,
                PressTransform = pressTransform
            };

            border.MouseEnter += (_, _) => OnKeyMouseEnter(visual);
            border.MouseLeave += (_, _) => OnKeyMouseLeave(visual);
            border.MouseLeftButtonDown += (_, e) => OnKeyMouseLeftButtonDown(visual, e);

            ApplyKeyVisualBrushes(visual);

            _keyVisuals[def.Key] = visual;
            KeyboardCanvas.Children.Add(border);
        }

        UpdateCursorAndStates();
    }

    private void UpdateCursorAndStates()
    {
        var cursor = _interactionMode == KeyboardInteractionMode.Picker ? Cursors.Hand : Cursors.Arrow;
        foreach (var visual in _keyVisuals.Values)
        {
            visual.Border.Cursor = cursor;
            visual.IsHovered = false;
            ApplyKeyVisualBrushes(visual);
        }
    }

    private void OnKeyMouseEnter(KeyCapVisual visual)
    {
        if (_interactionMode != KeyboardInteractionMode.Picker)
        {
            return;
        }

        visual.IsHovered = true;
        ApplyKeyVisualBrushes(visual);
    }

    private void OnKeyMouseLeave(KeyCapVisual visual)
    {
        if (_interactionMode != KeyboardInteractionMode.Picker)
        {
            return;
        }

        visual.IsHovered = false;
        ApplyKeyVisualBrushes(visual);
    }

    private void OnKeyMouseLeftButtonDown(KeyCapVisual visual, MouseButtonEventArgs e)
    {
        if (_interactionMode != KeyboardInteractionMode.Picker)
        {
            return;
        }

        SelectedKey = visual.Definition.Key;
        KeySelected?.Invoke(visual.Definition.Key);

        if (e.ClickCount >= 2)
        {
            KeyDoubleClicked?.Invoke(visual.Definition.Key);
        }

        e.Handled = true;
    }

    private static void ApplyKeyVisualBrushes(KeyCapVisual visual)
    {
        string bgKey;
        string borderKey;
        string fgKey;
        string subFgKey;

        switch (visual.State)
        {
            case KeyVisualState.Pressed:
                bgKey = "KeyCapPressedBackground";
                borderKey = "KeyCapPressedBorder";
                fgKey = "KeyCapPressedForeground";
                subFgKey = "KeyCapPressedSubForeground";
                break;

            case KeyVisualState.Tested:
                bgKey = "KeyCapTestedBackground";
                borderKey = "KeyCapTestedBorder";
                fgKey = "KeyCapTestedForeground";
                subFgKey = "KeyCapTestedSubForeground";
                break;

            case KeyVisualState.Selected:
                bgKey = "KeyCapSelectedBackground";
                borderKey = "KeyCapSelectedBorder";
                fgKey = "KeyCapSelectedForeground";
                subFgKey = "KeyCapSelectedSubForeground";
                break;

            default:
                bgKey = visual.IsHovered ? "KeyCapHoverBackground" : "KeyCapIdleBackground";
                borderKey = visual.IsHovered ? "KeyCapHoverBorder" : "KeyCapIdleBorder";
                fgKey = "KeyCapIdleForeground";
                subFgKey = "KeyCapIdleSubForeground";
                break;
        }

        visual.Border.SetResourceReference(Border.BackgroundProperty, bgKey);
        visual.Border.SetResourceReference(Border.BorderBrushProperty, borderKey);
        visual.PrimaryText.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        visual.SecondaryText?.SetResourceReference(TextBlock.ForegroundProperty, subFgKey);
        visual.RussianText?.SetResourceReference(TextBlock.ForegroundProperty, subFgKey);
    }

    private static string FormatKeyTooltip(KeyCode key, bool russian) =>
        $"{KeyCatalog.GetDisplayName(key, russian)} ({KeyCatalog.GetHexCode(key)})";
}
