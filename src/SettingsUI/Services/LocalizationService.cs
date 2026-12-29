using System.Globalization;
using System.Windows;
using KeyboardManager.Core.Models;

namespace KeyboardManager.Services;

/// <summary>
/// Manages dynamic runtime localization between System, Russian, and English without restarting the app.
/// </summary>
public sealed class LocalizationService
{
    private const string RussianUri = "Resources/Strings.ru.xaml";
    private const string EnglishUri = "Resources/Strings.en.xaml";

    private ResourceDictionary? _currentDictionary;

    public AppLanguagePreference Preference { get; private set; } = AppLanguagePreference.System;

    public bool IsRussian { get; private set; } = DetectSystemRussian();

    public event Action? LanguageChanged;

    public void Apply(AppLanguagePreference preference)
    {
        Preference = preference;
        bool useRussian = preference switch
        {
            AppLanguagePreference.Russian => true,
            AppLanguagePreference.English => false,
            _ => DetectSystemRussian()
        };

        IsRussian = useRussian;

        var app = Application.Current;
        if (app is not null)
        {
            var dict = new ResourceDictionary
            {
                Source = new Uri(useRussian ? RussianUri : EnglishUri, UriKind.Relative)
            };

            var merged = app.Resources.MergedDictionaries;
            if (_currentDictionary is not null)
            {
                merged.Remove(_currentDictionary);
            }
            else
            {
                // Remove any design-time initial Strings dictionary merged in App.xaml
                var existing = merged.FirstOrDefault(d =>
                    d.Source?.OriginalString.Contains("Resources/Strings.", StringComparison.OrdinalIgnoreCase) == true);
                if (existing is not null)
                {
                    merged.Remove(existing);
                }
            }

            merged.Add(dict);
            _currentDictionary = dict;
        }

        LanguageChanged?.Invoke();
    }

    public string GetString(string resourceKey, string fallback = "")
    {
        var app = Application.Current;
        if (app?.TryFindResource(resourceKey) is string value)
        {
            return value;
        }

        return fallback;
    }

    private static bool DetectSystemRussian() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);
}
