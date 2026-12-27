using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class PluralLookupAndImeDetectorTests
{
    private static readonly GermanDictionaryService SharedDict = new();

    // --- 1. Offline German dictionary plural & dative-plural lookup ---

    [Theory]
    [InlineData("Straßen", "Straße")]
    [InlineData("Strassen", "Straße")]
    [InlineData("Straszen", "Straße")]
    [InlineData("Strasen", "Straße")]
    [InlineData("die Straßen", "Straße")]
    [InlineData("Häuser", "Haus")]
    [InlineData("Haeuser", "Haus")]
    [InlineData("die Häuser", "Haus")]
    [InlineData("keine Häuser", "Haus")]
    [InlineData("Bücher", "Buch")]
    [InlineData("Buecher", "Buch")]
    [InlineData("die Bücher", "Buch")]
    [InlineData("Bucher", "Buch")]
    [InlineData("Kinder", "Kind")]
    [InlineData("Männer", "Mann")]
    [InlineData("Maenner", "Mann")]
    [InlineData("Städte", "Stadt")]
    [InlineData("Staedte", "Stadt")]
    [InlineData("Äpfel", "Apfel")]
    [InlineData("Aepfel", "Apfel")]
    [InlineData("Füße", "Fuß")]
    [InlineData("Fuesse", "Fuß")]
    [InlineData("Fuesze", "Fuß")]
    [InlineData("Bäume", "Baum")]
    [InlineData("Baeume", "Baum")]
    [InlineData("Länder", "Land")]
    [InlineData("Laender", "Land")]
    [InlineData("Wörter", "Wort")]
    [InlineData("Woerter", "Wort")]
    [InlineData("Hände", "Hand")]
    [InlineData("Haende", "Hand")]
    [InlineData("Fenster", "Fenster")]
    [InlineData("Tage", "Tag")]
    [InlineData("Jahre", "Jahr")]
    public void Dictionary_RanksExactPluralAsTopResult(string query, string expectedTopWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Equal(expectedTopWord, hits[0].Word);
    }

    [Theory]
    [InlineData("Häusern", "Haus")]
    [InlineData("Haeusern", "Haus")]
    [InlineData("den Häusern", "Haus")]
    [InlineData("Büchern", "Buch")]
    [InlineData("Buechern", "Buch")]
    [InlineData("den Büchern", "Buch")]
    [InlineData("Kindern", "Kind")]
    [InlineData("den Kindern", "Kind")]
    [InlineData("Männern", "Mann")]
    [InlineData("Maennern", "Mann")]
    [InlineData("Städten", "Stadt")]
    [InlineData("Staedten", "Stadt")]
    [InlineData("Äpfeln", "Apfel")]
    [InlineData("Aepfeln", "Apfel")]
    [InlineData("Füßen", "Fuß")]
    [InlineData("Fuessen", "Fuß")]
    [InlineData("Fueszen", "Fuß")]
    [InlineData("Bäumen", "Baum")]
    [InlineData("Baeumen", "Baum")]
    [InlineData("Ländern", "Land")]
    [InlineData("Laendern", "Land")]
    [InlineData("Wörtern", "Wort")]
    [InlineData("Woertern", "Wort")]
    [InlineData("Händen", "Hand")]
    [InlineData("Haenden", "Hand")]
    [InlineData("Fenstern", "Fenster")]
    [InlineData("Tagen", "Tag")]
    [InlineData("Jahren", "Jahr")]
    public void Dictionary_FindsNounByGermanDativePluralForm(string query, string expectedTopWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Equal(expectedTopWord, hits[0].Word);
    }

    [Theory]
    [InlineData("Häus", "Haus")]
    [InlineData("Haeus", "Haus")]
    [InlineData("Büch", "Buch")]
    [InlineData("Buech", "Buch")]
    [InlineData("Städt", "Stadt")]
    [InlineData("Staed", "Stadt")]
    [InlineData("Strasze", "Straße")]
    public void Dictionary_FindsNounByPluralPrefix(string query, string expectedWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Contains(hits, e => e.Word == expectedWord);
    }

    [Fact]
    public void Dictionary_SupportsMultiplePluralsSeparatedBySlashOrComma()
    {
        var svc = new GermanDictionaryService(
        [
            new GermanDictEntry { Word = "Wort", Article = "das", Plural = "die Wörter / die Worte", MeaningVi = "từ", MeaningEn = "word" },
            new GermanDictEntry { Word = "Pizza", Article = "die", Plural = "die Pizzas, die Pizzen", MeaningVi = "bánh pizza", MeaningEn = "pizza" }
        ]);

        Assert.Equal("Wort", Assert.Single(svc.Search("Wörter")).Word);
        Assert.Equal("Wort", Assert.Single(svc.Search("Wörtern")).Word);
        Assert.Equal("Wort", Assert.Single(svc.Search("Worte")).Word);
        Assert.Equal("Wort", Assert.Single(svc.Search("Worten")).Word);

        Assert.Equal("Pizza", Assert.Single(svc.Search("Pizzas")).Word);
        Assert.Equal("Pizza", Assert.Single(svc.Search("Pizzen")).Word);
        // Plurals ending in -s must not invent a bogus -sn dative form.
        Assert.Empty(svc.Search("Pizzasn"));
    }

    [Fact]
    public void Dictionary_PluralSubstringMatchesCompoundNouns()
    {
        var svc = new GermanDictionaryService(
        [
            new GermanDictEntry { Word = "Krankenhaus", Article = "das", Plural = "die Krankenhäuser", MeaningVi = "bệnh viện", MeaningEn = "hospital" },
            new GermanDictEntry { Word = "Rathaus", Article = "das", Plural = "die Rathäuser", MeaningVi = "tòa thị chính", MeaningEn = "town hall" }
        ]);

        var hits = svc.Search("häuser");
        Assert.Equal(2, hits.Count);
        Assert.Contains(hits, e => e.Word == "Krankenhaus");
        Assert.Contains(hits, e => e.Word == "Rathaus");

        var dativeHits = svc.Search("häusern");
        Assert.Equal(2, dativeHits.Count);
        Assert.Contains(dativeHits, e => e.Word == "Krankenhaus");
        Assert.Contains(dativeHits, e => e.Word == "Rathaus");
    }

    [Theory]
    [InlineData("einen Apfel", "Apfel")]
    [InlineData("einem Haus", "Haus")]
    [InlineData("einer Straße", "Straße")]
    [InlineData("eines Buches", "Buches")]
    [InlineData("keine Häuser", "Häuser")]
    [InlineData("keinen Tag", "Tag")]
    [InlineData("keinem Kind", "Kind")]
    [InlineData("keiner Frau", "Frau")]
    [InlineData("keines Wortes", "Wortes")]
    [InlineData("kein Buch", "Buch")]
    public void Dictionary_CleanQueryStripsInflectedIndefiniteAndNegativeArticles(string raw, string expected)
    {
        Assert.Equal(expected, GermanDictionaryService.CleanQuery(raw));
    }

    // --- 2. Conflicting Vietnamese IME detector ---

    [Theory]
    [InlineData("EVKey", "EVKey")]
    [InlineData("evkey.exe", "EVKey")]
    [InlineData("EVKey64", "EVKey")]
    [InlineData("EVKey32.exe", "EVKey")]
    [InlineData("UniKeyNT", "UniKey")]
    [InlineData("unikey.exe", "UniKey")]
    [InlineData("UniKey64", "UniKey")]
    [InlineData("GoTiengViet", "GoTiengViet")]
    [InlineData("GoTiengViet64.exe", "GoTiengViet")]
    [InlineData("OpenKey", "OpenKey")]
    [InlineData("VietKey2000", "VietKey")]
    public void ConflictingImeDetector_IdentifiesKnownVietnameseImes(string processName, string expectedDisplay)
    {
        var detected = ConflictingImeDetector.FindConflictingNames([processName]);
        Assert.Equal([expectedDisplay], detected);
    }

    [Fact]
    public void ConflictingImeDetector_DeduplicatesAndIgnoresUnrelatedProcesses()
    {
        var detected = ConflictingImeDetector.FindConflictingNames(
        [
            null,
            "",
            "GVAKey",
            "GVAKey.exe",
            "Code",
            "chrome",
            "explorer",
            "evkey_something_else",
            "EVKey",
            "EVKey64.exe",
            "UniKeyNT.exe",
            "unikey"
        ]);

        Assert.Equal(["EVKey", "UniKey"], detected);
    }

    [Fact]
    public void ConflictingImeDetector_FormatBannerMessageIncludesDetectedNames()
    {
        Assert.Equal(string.Empty, ConflictingImeDetector.FormatBannerMessage([]));

        string single = ConflictingImeDetector.FormatBannerMessage(["EVKey"]);
        Assert.Contains("EVKey", single);
        Assert.Contains("GVAKey", single);

        string multi = ConflictingImeDetector.FormatBannerMessage(["EVKey", "UniKey"]);
        Assert.Contains("EVKey, UniKey", multi);
    }

    // --- 3. Settings persistence for AutoCheckUpdates & DismissedImeConflictWarning ---

    [Fact]
    public void SettingsStore_DefaultsKeepAutoCheckUpdatesEnabledAndImeWarningActive()
    {
        var defaults = new GvaSettings();
        Assert.True(defaults.AutoCheckUpdates);
        Assert.False(defaults.DismissedImeConflictWarning);

        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_legacy_settings_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            Directory.CreateDirectory(dir);
            // Simulate a v1.1.2/v1.1.3 settings.json written before these properties existed.
            File.WriteAllText(path, """{"ActiveMode": 1, "ShowOsdOnSwitch": true}""");
            var loaded = SettingsStore.Load(path);
            Assert.True(loaded.AutoCheckUpdates);
            Assert.False(loaded.DismissedImeConflictWarning);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_PersistsAutoCheckUpdatesAndDismissedImeWarning()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_new_settings_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new GvaSettings
            {
                AutoCheckUpdates = false,
                DismissedImeConflictWarning = true
            };
            Assert.True(SettingsStore.TrySave(settings, path));

            var loaded = SettingsStore.Load(path);
            Assert.False(loaded.AutoCheckUpdates);
            Assert.True(loaded.DismissedImeConflictWarning);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }
}
