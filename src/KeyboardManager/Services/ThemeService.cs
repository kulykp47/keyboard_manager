using System.Windows;
using KeyboardManager.Core.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace KeyboardManager.Services;

/// <summary>
/// Manages System / Light / Dark Windows 11 Fluent theming via WPF-UI and keeps custom brushes synchronized.
/// </summary>
public sealed class ThemeService
{
    private const string DarkBrushesUri = "Resources/ThemeBrushes.Dark.xaml";
    private const string LightBrushesUri = "Resources/ThemeBrushes.Light.xaml";

    private ResourceDictionary? _currentBrushDictionary;
    private Window? _watchedWindow;
    private bool _isWatchingSystem;

    public AppThemePreference Preference { get; private set; } = AppThemePreference.System;

    public bool IsDarkActive { get; private set; } = true;

    public ThemeService()
    {
        ApplicationThemeManager.Changed += OnWpfUiThemeChanged;
    }

    public void AttachMainWindow(Window window)
    {
        _watchedWindow = window;
        Apply(Preference);
    }

    public void Apply(AppThemePreference preference)
    {
        Preference = preference;

        if (_watchedWindow is not null && _isWatchingSystem)
        {
            SystemThemeWatcher.UnWatch(_watchedWindow);
            _isWatchingSystem = false;
        }

        ApplicationTheme targetTheme;
        if (preference == AppThemePreference.System)
        {
            targetTheme = ResolveSystemApplicationTheme();
            ApplicationThemeManager.Apply(targetTheme, WindowBackdropType.Mica, updateAccent: true);

            if (_watchedWindow is not null)
            {
                SystemThemeWatcher.Watch(_watchedWindow, WindowBackdropType.Mica, updateAccents: true);
                _isWatchingSystem = true;
            }
        }
        else
        {
            targetTheme = preference == AppThemePreference.Dark
                ? ApplicationTheme.Dark
                : ApplicationTheme.Light;

            ApplicationThemeManager.Apply(targetTheme, WindowBackdropType.Mica, updateAccent: true);
        }

        ApplyCustomBrushes(targetTheme != ApplicationTheme.Light);
    }

    private void OnWpfUiThemeChanged(ApplicationTheme currentTheme, System.Windows.Media.Color systemAccent)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            ApplyCustomBrushes(currentTheme != ApplicationTheme.Light);
        });
    }

    private void ApplyCustomBrushes(bool isDark)
    {
        IsDarkActive = isDark;

        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var nextDict = new ResourceDictionary
        {
            Source = new Uri(isDark ? DarkBrushesUri : LightBrushesUri, UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        if (_currentBrushDictionary is not null)
        {
            merged.Remove(_currentBrushDictionary);
        }
        else
        {
            var existing = merged.FirstOrDefault(d =>
                d.Source?.OriginalString.Contains("Resources/ThemeBrushes.", StringComparison.OrdinalIgnoreCase) == true);
            if (existing is not null)
            {
                merged.Remove(existing);
            }
        }

        merged.Add(nextDict);
        _currentBrushDictionary = nextDict;
    }

    private static ApplicationTheme ResolveSystemApplicationTheme()
    {
        if (ApplicationThemeManager.IsSystemHighContrast())
        {
            return ApplicationTheme.HighContrast;
        }

        return ApplicationThemeManager.IsMatchedLight()
            ? ApplicationTheme.Light
            : ApplicationTheme.Dark;
    }
}
