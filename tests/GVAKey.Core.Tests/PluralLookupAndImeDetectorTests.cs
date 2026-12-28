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

    // --- 3. Active Windows layout warning (German 0x0407 / Vietnamese 0x042A) ---

    [Theory]
    [InlineData(0x0407, true)]
    [InlineData(0x04070407, true)]
    [InlineData(0x0807, true)]
    [InlineData(0x0C07, true)]
    [InlineData(0x1007, true)]
    [InlineData(0x1407, true)]
    [InlineData(0x042A, true)]
    [InlineData(0x042A042A, true)]
    [InlineData(0x0409, false)]
    [InlineData(0x041F, false)]
    [InlineData(0, false)]
    public void ConflictingImeDetector_ClassifiesConflictingWindowsLayouts(int langId, bool expectedConflict)
    {
        string? name = ConflictingImeDetector.GetConflictingLayoutName(langId);
        if (expectedConflict)
        {
            Assert.NotNull(name);
            Assert.Contains("Windows", name);
        }
        else
        {
            Assert.Null(name);
        }
    }

    [Fact]
    public void ConflictingImeDetector_LayoutNamesMentionQwertzAndLangIds()
    {
        string? german = ConflictingImeDetector.GetConflictingLayoutName(ConflictingImeDetector.GermanGermanyLangId);
        Assert.Contains("German", german);
        Assert.Contains("QWERTZ", german);
        Assert.Contains("0x0407", german);

        string? vietnamese = ConflictingImeDetector.GetConflictingLayoutName(ConflictingImeDetector.VietnameseLangId);
        Assert.Contains("Vietnamese", vietnamese);
        Assert.Contains("0x042A", vietnamese);
    }

    [Fact]
    public void ConflictingImeDetector_FormatBannerMessageCoversLayoutOnlyAndBoth()
    {
        string? german = ConflictingImeDetector.GetConflictingLayoutName(0x0407);
        string? vietnamese = ConflictingImeDetector.GetConflictingLayoutName(0x042A);

        string layoutOnly = ConflictingImeDetector.FormatBannerMessage([], german);
        Assert.Contains("German", layoutOnly);
        Assert.DoesNotContain("chạy song song", layoutOnly);

        string viLayoutOnly = ConflictingImeDetector.FormatBannerMessage([], vietnamese);
        Assert.Contains("Vietnamese", viLayoutOnly);
        Assert.Contains("Win + Space", viLayoutOnly);

        string both = ConflictingImeDetector.FormatBannerMessage(["EVKey"], german);
        Assert.Contains("EVKey", both);
        Assert.Contains("German", both);
        Assert.EndsWith(".", both);

        Assert.Equal(string.Empty, ConflictingImeDetector.FormatBannerMessage([], null));
        Assert.Equal(string.Empty, ConflictingImeDetector.FormatBannerMessage([], "   "));
    }

    // --- 4. Crash log & keystroke-free diagnostics report ---

    [Fact]
    public void CrashLogService_FormatsEntryWithSourceVersionAndException()
    {
        var ex = new InvalidOperationException("boom");
        string entry = CrashLogService.FormatCrashEntry("DispatcherUnhandledException", ex, "1.1.4");

        Assert.Contains("v1.1.4", entry);
        Assert.Contains("DispatcherUnhandledException", entry);
        Assert.Contains("System.InvalidOperationException", entry);
        Assert.Contains("boom", entry);
        Assert.Contains("---", entry);

        string nullEntry = CrashLogService.FormatCrashEntry("", null, "");
        Assert.Contains("Unhandled", nullEntry);
        Assert.Contains("vunknown", nullEntry);
        Assert.Contains("Exception: (null)", nullEntry);
    }

    [Fact]
    public void CrashLogService_WritesReadsAndReportsTail()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_crashlog_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "sub", "crash.log");
        try
        {
            Assert.True(CrashLogService.TryLogException("AppDomain.UnhandledException", new Exception("first"), "1.1.4", path));
            Assert.True(CrashLogService.TryLogException("DispatcherUnhandledException", new Exception("second"), "1.1.4", path));
            Assert.True(File.Exists(path));

            string tail = CrashLogService.ReadRecentCrashTail(4000, path);
            Assert.Contains("first", tail);
            Assert.Contains("second", tail);
            Assert.Contains("DispatcherUnhandledException", tail);

            string shortTail = CrashLogService.ReadRecentCrashTail(40, path);
            Assert.StartsWith("...\n", shortTail);
            Assert.True(shortTail.Length <= 44);

            Assert.Equal(string.Empty, CrashLogService.ReadRecentCrashTail(200, Path.Combine(dir, "missing.log")));
            Assert.Equal(string.Empty, CrashLogService.ReadRecentCrashTail(0, path));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CrashLogService_BuildDiagnosticsReportIncludesContextWithoutTypedText()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_diag_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "crash.log");
        try
        {
            CrashLogService.TryLogException("DispatcherUnhandledException", new Exception("boom"), "1.1.4", path);

            string report = CrashLogService.BuildDiagnosticsReport(
                "1.1.4",
                "German",
                "SmartTelex",
                "Telex",
                isAdmin: true,
                activeWindowsLangId: 0x0407,
                conflictingImes: ["EVKey"],
                excludedAppsCount: 3,
                autoCheckUpdates: false,
                customCrashLogPath: path);

            Assert.Contains("GVAKey Diagnostics (keystroke-free)", report);
            Assert.Contains("Version: v1.1.4", report);
            Assert.Contains("Privilege: Admin", report);
            Assert.Contains("Mode: German | DE: SmartTelex | VI: Telex", report);
            Assert.Contains("Windows Layout LANGID: 0x0407", report);
            Assert.Contains("Conflicting IMEs: EVKey", report);
            Assert.Contains("Excluded Apps Count: 3", report);
            Assert.Contains("AutoCheckUpdates: false", report);
            Assert.Contains("Recent crash.log:", report);
            Assert.Contains("boom", report);

            string missingPath = Path.Combine(dir, "missing.log");
            string noConflict = CrashLogService.BuildDiagnosticsReport(
                "1.1.4", "English", "SmartTelex", "Telex",
                isAdmin: false, activeWindowsLangId: 0x0409, conflictingImes: [],
                excludedAppsCount: 0, autoCheckUpdates: true, customCrashLogPath: missingPath);
            Assert.Contains("Windows Layout LANGID: 0x0409", noConflict);
            Assert.Contains("Conflicting IMEs: none", noConflict);
            Assert.DoesNotContain("Recent crash.log:", noConflict);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CrashLogService_TrimIfOversizedPreservesUtf8CharacterBoundaries()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_crashutf8_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "crash.log");
        try
        {
            Directory.CreateDirectory(dir);
            // Seed with multi-byte Vietnamese & German UTF-8 text well over 128 KB so TrimIfOversized runs.
            string chunk = "Tiếng Việt äöüß — lỗi kiểm thử ranh giới UTF-8\n";
            string bigPayload = string.Concat(Enumerable.Repeat(chunk, 2600));
            File.WriteAllText(path, bigPayload, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Assert.True(CrashLogService.TryLogException("Utf8TrimTest", new Exception("end-marker"), "1.1.5", path));

            byte[] trimmed = File.ReadAllBytes(path);
            Assert.True(trimmed.Length <= 64 * 1024);
            Assert.NotEqual(0x80, trimmed[0] & 0xC0);

            string decoded = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(trimmed);
            Assert.DoesNotContain('\uFFFD', decoded);
            Assert.Contains("end-marker", decoded);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CrashLogService_ReadRecentCrashTailDoesNotSplitSurrogatePair()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_surrogate_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "crash.log");
        try
        {
            Directory.CreateDirectory(dir);
            // Put a surrogate pair right across the tail boundary: "1234" + "😀" (2 UTF-16 chars) + "abcd" (total 10 chars).
            // maxChars = 5 lands directly on the low surrogate of "😀".
            File.WriteAllText(path, "1234😀abcd", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            string tail = CrashLogService.ReadRecentCrashTail(maxChars: 5, customPath: path);
            Assert.Equal("...\nabcd", tail);
            Assert.False(char.IsSurrogate(tail[4]));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    // --- 5. Settings persistence for AutoCheckUpdates & DismissedImeConflictWarning ---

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
