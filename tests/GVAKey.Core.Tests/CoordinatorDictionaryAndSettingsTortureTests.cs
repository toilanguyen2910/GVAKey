using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class CoordinatorDictionaryAndSettingsTortureTests
{
    private static readonly GermanDictionaryService SharedDict = new();

    // --- A. InputSessionCoordinator torture tests ---

    [Theory]
    [InlineData(InputMode.German, InputMode.Vietnamese)]
    [InlineData(InputMode.Vietnamese, InputMode.English)]
    [InlineData(InputMode.English, InputMode.German)]
    public void Coordinator_CycleMode_FollowsExpectedOrder(InputMode start, InputMode next)
    {
        var coord = new InputSessionCoordinator(new GvaSettings { ActiveMode = start });
        Assert.Equal(next, coord.CycleMode());
        Assert.Equal(next, coord.Settings.ActiveMode);
    }

    [Fact]
    public void Coordinator_RapidModeSwitches_ResetWordBufferCleanly()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            VietnameseMethod = VietnameseInputMethod.Telex,
            MacrosEnabled = true
        };
        var coord = new InputSessionCoordinator(settings);

        Assert.Equal("ü", TestTypingHarness.TypePhrase(coord, "ue"));
        coord.SetMode(InputMode.Vietnamese);
        Assert.Equal("tiếng ", TestTypingHarness.TypePhrase(coord, "tieengs "));
        coord.SetMode(InputMode.English);
        Assert.Equal("ueber tieengs ", TestTypingHarness.TypePhrase(coord, "ueber tieengs "));
        coord.SetMode(InputMode.German);
        Assert.Equal("Mit freundlichen Grüßen ", TestTypingHarness.TypePhrase(coord, "mfg "));
    }

    [Theory]
    [InlineData("mfg ", "Mit freundlichen Grüßen ")]
    [InlineData("lg ", "Liebe Grüße ")]
    [InlineData("zB ", "zum Beispiel ")]
    [InlineData("zb ", "zum Beispiel ")]
    [InlineData("dh ", "das heißt ")]
    [InlineData("vdiv ", "Vielen Dank im Voraus ")]
    [InlineData("ggf ", "gegebenenfalls ")]
    [InlineData("bzw ", "beziehungsweise ")]
    [InlineData("usw ", "und so weiter ")]
    [InlineData("mfg.", "Mit freundlichen Grüßen.")]
    [InlineData("lg,", "Liebe Grüße,")]
    [InlineData("usw!", "und so weiter!")]
    [InlineData("bzw?", "beziehungsweise?")]
    [InlineData("mfg\n", "Mit freundlichen Grüßen\n")]
    [InlineData("mfg\t", "Mit freundlichen Grüßen\t")]
    public void Coordinator_DefaultMacrosExpandInGermanMode(string typed, string expected)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            MacrosEnabled = true
        });
        Assert.Equal(expected, TestTypingHarness.TypePhrase(coord, typed));
    }

    [Theory]
    [InlineData("mfg ", true, "Mit freundlichen Grüßen ")]
    [InlineData("mfg ", false, "mfg ")]
    [InlineData("lg ", true, "Liebe Grüße ")]
    [InlineData("lg ", false, "lg ")]
    [InlineData("vdiv ", true, "Vielen Dank im Voraus ")]
    [InlineData("vdiv ", false, "vdiv ")]
    public void Coordinator_MacrosInVietnameseRespectFlag(string typed, bool macrosInVi, string expected)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            MacrosEnabled = true,
            MacrosInVietnamese = macrosInVi
        });
        Assert.Equal(expected, TestTypingHarness.TypePhrase(coord, typed));
    }

    [Theory]
    [InlineData("mfg ")]
    [InlineData("lg ")]
    [InlineData("ueber ")]
    [InlineData("tieengs ")]
    public void Coordinator_EnglishMode_PassesEverythingThrough(string typed)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.English,
            MacrosEnabled = true
        });
        Assert.Equal(typed, TestTypingHarness.TypePhrase(coord, typed));
    }

    [Theory]
    [InlineData('-')]
    [InlineData('[')]
    [InlineData(';')]
    [InlineData('\'')]
    [InlineData(':')]
    [InlineData('"')]
    [InlineData('{')]
    public void Coordinator_UsSafeKeymap_RightAltPunctuationActsAsWordBoundary(char punct)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
            MacrosEnabled = true
        });

        string actual = TestTypingHarness.TypeSteps(
            coord,
            ('E', false),
            (punct, true),
            ('m', false),
            ('f', false),
            ('g', false),
            (' ', false));

        Assert.Equal($"E{punct}Mit freundlichen Grüßen ", actual);
    }

    [Fact]
    public void Coordinator_UsSafeKeymap_RightAltHyphenExpandsPrecedingMacro()
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
            MacrosEnabled = true
        });

        string actual = TestTypingHarness.TypeSteps(
            coord,
            ('m', false),
            ('f', false),
            ('g', false),
            ('-', true));

        Assert.Equal("Mit freundlichen Grüßen-", actual);
    }

    [Theory]
    [InlineData(GermanLayoutMode.SmartTelex, ',', "„")]
    [InlineData(GermanLayoutMode.SmartTelex, '.', "“")]
    [InlineData(GermanLayoutMode.VietTelex, ',', "„")]
    [InlineData(GermanLayoutMode.VietTelex, '.', "“")]
    [InlineData(GermanLayoutMode.GermanKeymapUsSafe, ',', "„")]
    [InlineData(GermanLayoutMode.GermanKeymapUsSafe, '.', "“")]
    public void Coordinator_GermanMode_RightAltQuotesProduceGermanQuotesAcrossAllLayouts(
        GermanLayoutMode layout,
        char key,
        string expected)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = layout,
            EnableRightAltGlobal = true,
            MacrosEnabled = true
        });

        var res = coord.ProcessChar(key, rightAltHeld: true);
        Assert.True(res.Handled);
        Assert.Equal(0, res.Backspaces);
        Assert.Equal(expected, res.OutputText);
    }

    [Theory]
    [InlineData(GermanLayoutMode.SmartTelex)]
    [InlineData(GermanLayoutMode.VietTelex)]
    [InlineData(GermanLayoutMode.GermanKeymapUsSafe)]
    public void Coordinator_GermanMode_RightAltQuotesActAsWordBoundaryAndExpandMacros(GermanLayoutMode layout)
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = layout,
            EnableRightAltGlobal = true,
            MacrosEnabled = true
        });

        string actual = TestTypingHarness.TypeSteps(
            coord,
            (',', true),
            ('m', false),
            ('f', false),
            ('g', false),
            ('.', true));

        Assert.Equal("„Mit freundlichen Grüßen“", actual);
    }

    [Fact]
    public void Coordinator_GermanMode_RightAltQuotesDisabled_PassesThroughRawPunctuation()
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            EnableRightAltGlobal = false,
            MacrosEnabled = false
        });

        Assert.False(coord.ProcessChar(',', rightAltHeld: true).Handled);
        Assert.False(coord.ProcessChar('.', rightAltHeld: true).Handled);
    }

    [Fact]
    public void Coordinator_NullMacrosOrNullMacroItems_DoNotThrow()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            MacrosEnabled = true,
            Macros = [null!, new MacroEntry { Trigger = "hi", Replacement = "Hallo", Enabled = true }]
        };
        var coord = new InputSessionCoordinator(settings);
        Assert.Equal("Hallo ", TestTypingHarness.TypePhrase(coord, "hi "));

        settings.Macros = null!;
        Assert.Equal("test ", TestTypingHarness.TypePhrase(coord, "test "));
    }

    [Theory]
    [InlineData(' ', true)]
    [InlineData('\t', true)]
    [InlineData('\n', true)]
    [InlineData('\r', true)]
    [InlineData('.', true)]
    [InlineData(',', true)]
    [InlineData('!', true)]
    [InlineData('?', true)]
    [InlineData(';', true)]
    [InlineData(':', true)]
    [InlineData('(', true)]
    [InlineData(')', true)]
    [InlineData('[', true)]
    [InlineData(']', true)]
    [InlineData('{', true)]
    [InlineData('}', true)]
    [InlineData('"', true)]
    [InlineData('\'', true)]
    [InlineData('/', true)]
    [InlineData('\\', true)]
    [InlineData('-', true)]
    [InlineData('_', true)]
    [InlineData('=', true)]
    [InlineData('+', true)]
    [InlineData('<', true)]
    [InlineData('>', true)]
    [InlineData('|', true)]
    [InlineData('~', true)]
    [InlineData('`', true)]
    [InlineData('@', true)]
    [InlineData('#', true)]
    [InlineData('$', true)]
    [InlineData('%', true)]
    [InlineData('^', true)]
    [InlineData('&', true)]
    [InlineData('*', true)]
    [InlineData('0', true)]
    [InlineData('5', true)]
    [InlineData('9', true)]
    [InlineData('a', false)]
    [InlineData('Z', false)]
    public void Coordinator_IsWordBoundary_ClassifiesCharactersCorrectly(char ch, bool expected)
    {
        Assert.Equal(expected, InputSessionCoordinator.IsWordBoundary(ch));
    }

    // --- B. GermanDictionaryService torture tests ---

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Dictionary_MaxResultsZeroOrNegative_ReturnsEmptyWithoutThrowing(int maxResults)
    {
        Assert.Empty(SharedDict.Search("Straße", maxResults));
        Assert.Empty(SharedDict.Search("", maxResults));
    }

    [Fact]
    public void Dictionary_NullEntriesOrNullFields_AreSafelyIgnored()
    {
        var entries = new GermanDictEntry?[]
        {
            null,
            new GermanDictEntry { Word = null!, Article = null!, Plural = null!, MeaningVi = null!, MeaningEn = null!, Example = null! },
            new GermanDictEntry { Word = "Apfel", Article = "der", Plural = "die Äpfel", MeaningVi = "quả táo", MeaningEn = "apple" }
        };

        var svc = new GermanDictionaryService(entries!);
        Assert.Equal(1, svc.Count);
        Assert.Single(svc.Search("Apfel"));
        Assert.Single(svc.Search("Aepfel"));
    }

    // Plural search (20 cases)
    [Theory]
    [InlineData("Äpfel", "Apfel")]
    [InlineData("Aepfel", "Apfel")]
    [InlineData("Apfel", "Apfel")]
    [InlineData("die Äpfel", "Apfel")]
    [InlineData("Bäume", "Baum")]
    [InlineData("Baeume", "Baum")]
    [InlineData("Bücher", "Buch")]
    [InlineData("Buecher", "Buch")]
    [InlineData("Füße", "Fuß")]
    [InlineData("Fuesse", "Fuß")]
    [InlineData("Fuesze", "Fuß")]
    [InlineData("Hände", "Hand")]
    [InlineData("Haende", "Hand")]
    [InlineData("Häuser", "Haus")]
    [InlineData("Haeuser", "Haus")]
    [InlineData("Köpfe", "Kopf")]
    [InlineData("Koepfe", "Kopf")]
    [InlineData("Männer", "Mann")]
    [InlineData("Maenner", "Mann")]
    [InlineData("Städte", "Stadt")]
    [InlineData("Staedte", "Stadt")]
    [InlineData("Stühle", "Stuhl")]
    [InlineData("Stuehle", "Stuhl")]
    [InlineData("Länder", "Land")]
    [InlineData("Laender", "Land")]
    public void Dictionary_FindsNounByPluralAndAsciiPlural(string query, string expectedWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Contains(hits, e => e.Word == expectedWord);
    }

    // Smart Telex sz folding (14 cases)
    [Theory]
    [InlineData("Strasze", "Straße")]
    [InlineData("STRASZE", "Straße")]
    [InlineData("die Strasze", "Straße")]
    [InlineData("Fusz", "Fuß")]
    [InlineData("Fuszball", "Fußball")]
    [InlineData("Grusz", "Gruß")]
    [InlineData("Gruesze", "Gruß")]
    [InlineData("Groesze", "Größe")]
    [InlineData("Spasz", "Spaß")]
    [InlineData("Fleisz", "Fleiß")]
    [InlineData("Groszeltern", "Großeltern")]
    [InlineData("Straszenbahn", "Straßenbahn")]
    [InlineData("strasze", "Straße")]
    [InlineData("fusz", "Fuß")]
    public void Dictionary_FindsEszettWordsViaSmartTelexSzFolding(string query, string expectedWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Equal(expectedWord, hits[0].Word);
    }

    // Vietnamese diacritic-stripped meaning search (20 cases)
    [Theory]
    [InlineData("cua so", "Fenster")]
    [InlineData("cửa sổ", "Fenster")]
    [InlineData("qua tao", "Apfel")]
    [InlineData("cuon sach", "Buch")]
    [InlineData("ban chan", "Fuß")]
    [InlineData("ban tay", "Hand")]
    [InlineData("ngoi nha", "Haus")]
    [InlineData("dua tre", "Kind")]
    [InlineData("cai dau", "Kopf")]
    [InlineData("dat nuoc", "Land")]
    [InlineData("nguoi dan ong", "Mann")]
    [InlineData("chia khoa", "Schlüssel")]
    [InlineData("thanh pho", "Stadt")]
    [InlineData("con duong", "Straße")]
    [InlineData("cai ghe", "Stuhl")]
    [InlineData("cai ban", "Tisch")]
    [InlineData("canh cua", "Tür")]
    [InlineData("dau an", "Öl")]
    [InlineData("bong da", "Fußball")]
    [InlineData("xe dien", "Straßenbahn")]
    [InlineData("mua trong nam", "Jahreszeit")]
    public void Dictionary_FindsWordsByDiacriticStrippedVietnameseMeaning(string query, string expectedWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Contains(hits, e => e.Word == expectedWord);
    }

    // Word-prefix ranking above meaning substring (10 cases)
    [Theory]
    [InlineData("Fus", "Fuß")]
    [InlineData("Fuss", "Fuß")]
    [InlineData("Stras", "Straße")]
    [InlineData("Fenst", "Fenster")]
    [InlineData("Apf", "Apfel")]
    [InlineData("Stuh", "Stuhl")]
    [InlineData("Tisc", "Tisch")]
    [InlineData("Schluess", "Schlüssel")]
    [InlineData("Jahresz", "Jahreszeit")]
    [InlineData("Uebun", "Übung")]
    public void Dictionary_RanksWordPrefixAboveMeaningSubstring(string query, string expectedTopWord)
    {
        var hits = SharedDict.Search(query);
        Assert.NotEmpty(hits);
        Assert.Equal(expectedTopWord, hits[0].Word);
    }

    [Fact]
    public void Dictionary_FusRanksFussAndFussballBeforeSicherung()
    {
        var hits = SharedDict.Search("Fus", maxResults: 20);
        int fussIdx = hits.ToList().FindIndex(e => e.Word == "Fuß");
        int sicherungIdx = hits.ToList().FindIndex(e => e.Word == "Sicherung");

        Assert.True(fussIdx >= 0, "Expected der Fuß in results for 'Fus'");
        Assert.Equal(0, fussIdx);
        if (sicherungIdx >= 0)
            Assert.True(fussIdx < sicherungIdx, "Word-prefix match 'Fuß' must rank above English meaning 'fuse' ('Sicherung')");
    }

    [Theory]
    [InlineData("der Apfel", "Apfel")]
    [InlineData("die Straße.", "Straße")]
    [InlineData("das Fenster!", "Fenster")]
    [InlineData("ein Tisch?", "Tisch")]
    [InlineData("eine Frau,", "Frau")]
    [InlineData("den Mann", "Mann")]
    [InlineData("dem Kind", "Kind")]
    [InlineData("des Hauses", "Hauses")]
    [InlineData("„Buch“", "Buch")]
    [InlineData("(Tür)", "Tür")]
    public void Dictionary_CleanQueryStripsArticlesAndPunctuation(string raw, string expected)
    {
        Assert.Equal(expected, GermanDictionaryService.CleanQuery(raw));
    }

    [Fact]
    public void Dictionary_Embedded918NounsIntegrity()
    {
        Assert.Equal(918, SharedDict.Count);
        var all = SharedDict.Search(string.Empty, maxResults: 2000);
        Assert.Equal(918, all.Count);
        foreach (var entry in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Word));
            Assert.Contains(entry.Article, new[] { "der", "die", "das" });
            Assert.False(string.IsNullOrWhiteSpace(entry.MeaningVi));
            Assert.False(string.IsNullOrWhiteSpace(entry.MeaningEn));
            Assert.False(string.IsNullOrWhiteSpace(entry.Level));
        }
    }

    [Fact]
    public void Dictionary_SearchPage_EmptyQuery_ArticleFilterAppliesBeforeTruncation()
    {
        var page = SharedDict.SearchPage(string.Empty, maxResults: 36, article: "das");

        Assert.Equal(36, page.Entries.Count);
        Assert.All(page.Entries, e => Assert.Equal("das", e.Article));
        Assert.Equal(192, page.TotalMatches);
        Assert.True(page.TotalMatches > page.Entries.Count);
    }

    [Fact]
    public void Dictionary_SearchPage_Query_ArticleFilterAppliesBeforeTruncationAndCountsAllMatches()
    {
        int expectedMatches = SharedDict.Search("e", maxResults: 5000)
            .Count(e => string.Equals(e.Article, "die", StringComparison.OrdinalIgnoreCase));

        var page = SharedDict.SearchPage("e", maxResults: 36, article: "die");

        Assert.True(expectedMatches > 36);
        Assert.Equal(36, page.Entries.Count);
        Assert.All(page.Entries, e => Assert.Equal("die", e.Article));
        Assert.Equal(expectedMatches, page.TotalMatches);
    }

    [Fact]
    public void Dictionary_SearchPage_ArticleAllOrNull_MatchesUnfilteredSearch()
    {
        var unfiltered = SharedDict.Search("e", maxResults: 20);

        Assert.Equal(unfiltered, SharedDict.SearchPage("e", maxResults: 20, article: "all").Entries);
        Assert.Equal(unfiltered, SharedDict.SearchPage("e", maxResults: 20, article: null).Entries);
        Assert.Equal(unfiltered, SharedDict.SearchPage("e", maxResults: 20, article: "  ").Entries);
        Assert.Equal(unfiltered, SharedDict.SearchPage("e", maxResults: 20, article: " ALL ").Entries);
    }

    [Fact]
    public void Dictionary_SearchPage_NonPositiveMaxResults_ReturnsEmptyPage()
    {
        var page = SharedDict.SearchPage("Straße", maxResults: 0, article: "der");

        Assert.Empty(page.Entries);
        Assert.Equal(0, page.TotalMatches);
        Assert.Empty(SharedDict.SearchPage(string.Empty, -5, "das").Entries);
        Assert.Empty(SharedDict.Search("Straße", 0));
    }

    // --- C. SettingsStore torture tests ---

    [Fact]
    public void SettingsStore_SaveIsAtomicAndLeavesNoTmpFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_atomic_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new GvaSettings
            {
                ActiveMode = InputMode.Vietnamese,
                GermanLayout = GermanLayoutMode.VietTelex,
                WallpaperScrimOpacity = 0.65
            };
            SettingsStore.Save(settings, path);

            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));

            var loaded = SettingsStore.Load(path);
            Assert.Equal(InputMode.Vietnamese, loaded.ActiveMode);
            Assert.Equal(GermanLayoutMode.VietTelex, loaded.GermanLayout);
            Assert.Equal(0.65, loaded.WallpaperScrimOpacity);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_LoadCorruptJson_BacksUpToBakAndReturnsDefaults()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_corrupt_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "settings.json");
        try
        {
            File.WriteAllText(path, "{ not valid json !!!");
            var loaded = SettingsStore.Load(path);

            Assert.Equal(InputMode.German, loaded.ActiveMode);
            Assert.NotEmpty(loaded.Macros);
            Assert.True(File.Exists(path + ".bak"), "Corrupt settings.json must be backed up to settings.json.bak");
            Assert.Equal("{ not valid json !!!", File.ReadAllText(path + ".bak"));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_LoadSanitizesNullStringsNullListItemsAndInvalidEnums()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_sanitize_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "settings.json");
        try
        {
            string craftedJson = """
            {
              "ActiveMode": 999,
              "GermanLayout": -5,
              "VietnameseMethod": 42,
              "SwitchHotkey": 77,
              "UiLanguage": null,
              "SelectedWallpaper": null,
              "CustomWallpaperPath": null,
              "WallpaperScrimOpacity": 99.0,
              "WallpaperBlurRadius": -10.0,
              "ExcludedApps": ["Code.exe", null, "  ", "cmd.exe"],
              "Macros": [
                null,
                { "Trigger": null, "Replacement": null, "Enabled": true },
                { "Trigger": "ok", "Replacement": "Okay", "Enabled": true }
              ]
            }
            """;
            File.WriteAllText(path, craftedJson);

            var loaded = SettingsStore.Load(path);

            Assert.Equal(InputMode.German, loaded.ActiveMode);
            Assert.Equal(GermanLayoutMode.SmartTelex, loaded.GermanLayout);
            Assert.Equal(VietnameseInputMethod.Telex, loaded.VietnameseMethod);
            Assert.Equal(SwitchHotkeyMode.CtrlShift, loaded.SwitchHotkey);
            Assert.False(string.IsNullOrWhiteSpace(loaded.SelectedWallpaper));
            Assert.NotNull(loaded.CustomWallpaperPath);
            Assert.Equal(0.95, loaded.WallpaperScrimOpacity);
            Assert.Equal(0.0, loaded.WallpaperBlurRadius);
            Assert.DoesNotContain(loaded.ExcludedApps, app => string.IsNullOrWhiteSpace(app));
            Assert.Equal(["Code.exe", "cmd.exe"], loaded.ExcludedApps);
            Assert.DoesNotContain(loaded.Macros, m => m is null || m.Trigger is null || m.Replacement is null);
            Assert.Single(loaded.Macros);
            Assert.Equal("ok", loaded.Macros[0].Trigger);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_LoadMissingFile_ReturnsDefaults()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"gvakey_missing_{Guid.NewGuid():N}", "settings.json");
        var loaded = SettingsStore.Load(missing);
        Assert.Equal(InputMode.German, loaded.ActiveMode);
        Assert.NotEmpty(loaded.Macros);
    }

    [Theory]
    [InlineData(0.0, 0.30)]
    [InlineData(0.30, 0.30)]
    [InlineData(0.78, 0.78)]
    [InlineData(0.95, 0.95)]
    [InlineData(2.5, 0.95)]
    public void SettingsStore_ClampsWallpaperScrimOpacity(double input, double expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"gvakey_scrim_{Guid.NewGuid():N}.json");
        try
        {
            SettingsStore.Save(new GvaSettings { WallpaperScrimOpacity = input }, path);
            Assert.Equal(expected, SettingsStore.Load(path).WallpaperScrimOpacity);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Coordinator_HandleBackspaceWithResult_ForwardsTraditionalToneReposition()
    {
        var coord = new InputSessionCoordinator(new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            ModernTonePlacement = false,
            MacrosEnabled = false
        });

        Assert.Equal("hoàn", TestTypingHarness.TypePhrase(coord, "hoanf"));
        var res = coord.HandleBackspaceWithResult();
        Assert.True(res.Handled);
        Assert.Equal(3, res.Backspaces);
        Assert.Equal("òa", res.OutputText);
    }

    [Fact]
    public void SettingsStore_TrySave_ReturnsTrueOnValidPathAndFalseOnReadOnlyOrInvalidPath()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_trysave_{Guid.NewGuid():N}");
        string validPath = Path.Combine(dir, "settings.json");
        string blockedDirAsFile = Path.Combine(dir, "sub");
        try
        {
            Assert.True(SettingsStore.TrySave(new GvaSettings { ActiveMode = InputMode.Vietnamese }, validPath));
            Assert.Equal(InputMode.Vietnamese, SettingsStore.Load(validPath).ActiveMode);

            // Directory path cannot be overwritten as a file — TrySave must return false without throwing
            Directory.CreateDirectory(blockedDirAsFile);
            Assert.False(SettingsStore.TrySave(new GvaSettings(), blockedDirAsFile));

            // Invalid path with illegal characters must return false without throwing
            Assert.False(SettingsStore.TrySave(new GvaSettings(), Path.Combine(dir, "bad<>|?.json")));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(-5.0, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(12.0, 12.0)]
    [InlineData(24.0, 24.0)]
    [InlineData(100.0, 24.0)]
    public void SettingsStore_ClampsWallpaperBlurRadius(double input, double expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"gvakey_blur_{Guid.NewGuid():N}.json");
        try
        {
            SettingsStore.Save(new GvaSettings { WallpaperBlurRadius = input }, path);
            Assert.Equal(expected, SettingsStore.Load(path).WallpaperBlurRadius);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
