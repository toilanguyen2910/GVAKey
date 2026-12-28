using System.Globalization;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

/// <summary>
/// Resolves the active UI language ("en" or "vi") from the user's preference and Windows UI culture.
/// In Auto mode, Vietnamese Windows cultures (vi / vi-VN) select Vietnamese; all other cultures default to English.
/// </summary>
public static class UiLanguageResolver
{
    public const string EnglishCode = "en";
    public const string VietnameseCode = "vi";

    public static string ResolveLanguageCode(UiLanguageMode mode, CultureInfo? uiCulture = null)
    {
        return mode switch
        {
            UiLanguageMode.English => EnglishCode,
            UiLanguageMode.Vietnamese => VietnameseCode,
            _ => IsVietnameseCulture(uiCulture ?? CultureInfo.CurrentUICulture)
                ? VietnameseCode
                : EnglishCode
        };
    }

    public static bool IsVietnamese(UiLanguageMode mode, CultureInfo? uiCulture = null) =>
        string.Equals(ResolveLanguageCode(mode, uiCulture), VietnameseCode, StringComparison.OrdinalIgnoreCase);

    public static bool IsVietnameseCode(string? languageCode) =>
        string.Equals(languageCode, VietnameseCode, StringComparison.OrdinalIgnoreCase);

    private static bool IsVietnameseCulture(CultureInfo culture) =>
        string.Equals(culture.TwoLetterISOLanguageName, VietnameseCode, StringComparison.OrdinalIgnoreCase);
}
