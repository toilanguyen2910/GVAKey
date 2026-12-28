using System.Globalization;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class UiLanguageTests
{
    [Theory]
    [InlineData(UiLanguageMode.Auto, "vi-VN", "vi")]
    [InlineData(UiLanguageMode.Auto, "vi", "vi")]
    [InlineData(UiLanguageMode.Auto, "en-US", "en")]
    [InlineData(UiLanguageMode.Auto, "en-GB", "en")]
    [InlineData(UiLanguageMode.Auto, "de-DE", "en")]
    [InlineData(UiLanguageMode.Auto, "de-AT", "en")]
    [InlineData(UiLanguageMode.Auto, "de-CH", "en")]
    [InlineData(UiLanguageMode.Auto, "fr-FR", "en")]
    [InlineData(UiLanguageMode.Auto, "ja-JP", "en")]
    [InlineData(UiLanguageMode.Auto, "", "en")]
    [InlineData(UiLanguageMode.English, "vi-VN", "en")]
    [InlineData(UiLanguageMode.English, "de-DE", "en")]
    [InlineData(UiLanguageMode.Vietnamese, "en-US", "vi")]
    [InlineData(UiLanguageMode.Vietnamese, "de-DE", "vi")]
    public void UiLanguageResolver_ResolvesExpectedLanguageCode(
        UiLanguageMode mode,
        string cultureName,
        string expectedCode)
    {
        var culture = string.IsNullOrEmpty(cultureName)
            ? CultureInfo.InvariantCulture
            : CultureInfo.GetCultureInfo(cultureName);

        string resolved = UiLanguageResolver.ResolveLanguageCode(mode, culture);
        Assert.Equal(expectedCode, resolved);
        Assert.Equal(expectedCode == "vi", UiLanguageResolver.IsVietnamese(mode, culture));
    }

    [Fact]
    public void SettingsStore_DefaultsAndLegacyJsonUseAutoUiLanguage()
    {
        var defaults = new GvaSettings();
        Assert.Equal(UiLanguageMode.Auto, defaults.UiLanguage);

        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_uilang_legacy_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, """{"ActiveMode": 1}""");
            var loaded = SettingsStore.Load(path);
            Assert.Equal(UiLanguageMode.Auto, loaded.UiLanguage);

            // Out-of-range enum value must sanitize back to Auto.
            File.WriteAllText(path, """{"UiLanguage": 99}""");
            Assert.Equal(UiLanguageMode.Auto, SettingsStore.Load(path).UiLanguage);

            // Legacy string & null formats from v1.0/v1.1.0 settings.json must load cleanly.
            File.WriteAllText(path, """{"UiLanguage": null}""");
            Assert.Equal(UiLanguageMode.Auto, SettingsStore.Load(path).UiLanguage);

            File.WriteAllText(path, """{"UiLanguage": "vi"}""");
            Assert.Equal(UiLanguageMode.Vietnamese, SettingsStore.Load(path).UiLanguage);

            File.WriteAllText(path, """{"UiLanguage": "en-US"}""");
            Assert.Equal(UiLanguageMode.English, SettingsStore.Load(path).UiLanguage);

            File.WriteAllText(path, """{"UiLanguage": "unknown"}""");
            Assert.Equal(UiLanguageMode.Auto, SettingsStore.Load(path).UiLanguage);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(UiLanguageMode.Auto)]
    [InlineData(UiLanguageMode.English)]
    [InlineData(UiLanguageMode.Vietnamese)]
    public void SettingsStore_PersistsUiLanguagePreference(UiLanguageMode mode)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_uilang_save_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new GvaSettings { UiLanguage = mode };
            Assert.True(SettingsStore.TrySave(settings, path));

            var loaded = SettingsStore.Load(path);
            Assert.Equal(mode, loaded.UiLanguage);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ConflictingImeDetector_SupportsEnglishBannerAndLayoutNames()
    {
        string? deLayout = ConflictingImeDetector.GetConflictingLayoutName(0x0407, english: true);
        string? atLayout = ConflictingImeDetector.GetConflictingLayoutName(0x0C07, english: true);
        string? viLayout = ConflictingImeDetector.GetConflictingLayoutName(0x042A, english: true);

        Assert.Equal("Windows German keyboard (QWERTZ, 0x0407)", deLayout);
        Assert.Equal("Windows German keyboard (QWERTZ, 0x0C07)", atLayout);
        Assert.Equal("Windows Vietnamese keyboard (0x042A)", viLayout);
        Assert.Null(ConflictingImeDetector.GetConflictingLayoutName(0x0409, english: true));

        string banner = ConflictingImeDetector.FormatBannerMessage(["EVKey"], deLayout, english: true);
        Assert.Contains("EVKey is running alongside GVAKey", banner);
        Assert.Contains("Windows German keyboard (QWERTZ, 0x0407)", banner);
        Assert.Contains("Win + Space", banner);
        Assert.DoesNotContain("chạy song song", banner);
        Assert.DoesNotContain("bàn phím", banner);
    }
}
