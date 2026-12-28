using System.Collections;
using System.Globalization;
using System.Windows;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Application = System.Windows.Application;

namespace GVAKey.App.Services;

/// <summary>
/// Manages live UI localization (EN / VI) by swapping the active WPF ResourceDictionary
/// and keeping an immutable thread-safe snapshot for background threads (hook, updater).
/// </summary>
public static class LocalizationService
{
    private const string LocalizationMarker = "Localization/Strings.";

    private static volatile IReadOnlyDictionary<string, string> _snapshot =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public static string CurrentLanguageCode { get; private set; } = UiLanguageResolver.EnglishCode;
    public static bool IsEnglish => !UiLanguageResolver.IsVietnameseCode(CurrentLanguageCode);

    public static event Action? LanguageChanged;

    public static string Apply(UiLanguageMode mode, CultureInfo? cultureOverride = null)
    {
        string code = UiLanguageResolver.ResolveLanguageCode(mode, cultureOverride);
        ApplyCode(code);
        return code;
    }

    public static void ApplyCode(string languageCode)
    {
        string code = UiLanguageResolver.IsVietnameseCode(languageCode)
            ? UiLanguageResolver.VietnameseCode
            : UiLanguageResolver.EnglishCode;

        var dict = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Localization/Strings.{code}.xaml", UriKind.Absolute)
        };

        var nextSnapshot = new Dictionary<string, string>(dict.Count, StringComparer.Ordinal);
        foreach (DictionaryEntry entry in dict)
        {
            if (entry.Key is string key && entry.Value is string val)
                nextSnapshot[key] = val;
        }
        _snapshot = nextSnapshot;

        var app = Application.Current;
        if (app is not null)
        {
            var merged = app.Resources.MergedDictionaries;
            int existingIndex = -1;
            for (int i = 0; i < merged.Count; i++)
            {
                string? src = merged[i].Source?.OriginalString;
                if (src is not null && src.Contains(LocalizationMarker, StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = i;
                    break;
                }
            }

            if (existingIndex >= 0)
                merged[existingIndex] = dict;
            else
                merged.Add(dict);
        }

        CurrentLanguageCode = code;
        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        if (_snapshot.TryGetValue(key, out string? cached))
            return cached;

        var app = Application.Current;
        if (app is not null && app.Dispatcher.CheckAccess() && app.TryFindResource(key) is string value)
            return value;

        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string pattern = Get(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, pattern, args);
        }
        catch (FormatException)
        {
            return pattern;
        }
    }
}
