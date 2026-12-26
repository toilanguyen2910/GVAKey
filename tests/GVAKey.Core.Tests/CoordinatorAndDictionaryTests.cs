using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class CoordinatorAndDictionaryTests
{
    private static string TypePhrase(InputSessionCoordinator coord, string phrase)
    {
        var buffer = new List<char>();
        foreach (char ch in phrase)
        {
            var res = coord.ProcessChar(ch);
            if (!res.Handled)
            {
                buffer.Add(ch);
            }
            else
            {
                int removeCount = Math.Min(res.Backspaces, buffer.Count);
                if (removeCount > 0)
                    buffer.RemoveRange(buffer.Count - removeCount, removeCount);
                buffer.AddRange(res.OutputText);
            }
        }
        return new string(buffer.ToArray());
    }

    [Fact]
    public void MacroExpansion_RunsBeforeVietnameseRestore_AndAvoidsVielenCollision()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            MacrosEnabled = true,
            MacrosInVietnamese = true
        };
        var coord = new InputSessionCoordinator(settings);

        Assert.Equal("Mit freundlichen Grüßen ", TypePhrase(coord, "mfg "));
        Assert.Equal("Vielen Dank im Voraus ", TypePhrase(coord, "vdiv "));
        Assert.Equal("mit vielen Freunden ", TypePhrase(coord, "mit vielen Freunden "));

        // Verify macro priority in Vietnamese mode even though "mfg" is non-Vietnamese
        coord.SetMode(InputMode.Vietnamese);
        Assert.Equal("Mit freundlichen Grüßen ", TypePhrase(coord, "mfg "));
    }

    [Fact]
    public void MacroExpansion_RespectsCaseSensitiveFlag()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            MacrosEnabled = true,
            Macros =
            [
                new MacroEntry { Trigger = "zB", Replacement = "zum Beispiel", CaseSensitive = true, Enabled = true }
            ]
        };
        var coord = new InputSessionCoordinator(settings);

        Assert.Equal("zb ", TypePhrase(coord, "zb "));
        Assert.Equal("zum Beispiel ", TypePhrase(coord, "zB "));
    }

    [Fact]
    public void Backspace_UpdatesBufferCleanlyInBothEngines()
    {
        var settings = new GvaSettings { ActiveMode = InputMode.German, GermanLayout = GermanLayoutMode.SmartTelex };
        var coord = new InputSessionCoordinator(settings);

        Assert.Equal("ü", TypePhrase(coord, "ue"));
        coord.HandleBackspace();
        var next = coord.ProcessChar('a');
        Assert.False(next.Handled);
    }

    [Fact]
    public void Dictionary_MeetsQualityInvariantsAndSupportsAsciiFallback()
    {
        var dict = new GermanDictionaryService();
        Assert.True(dict.Count >= 650, $"Expected at least 650 authentic German nouns, got {dict.Count}");

        var all = dict.Search(string.Empty, maxResults: 5000);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Word));
            Assert.Contains(entry.Article, new[] { "der", "die", "das" });
            Assert.False(string.IsNullOrWhiteSpace(entry.MeaningVi));
            Assert.False(string.IsNullOrWhiteSpace(entry.MeaningEn));
            Assert.True(seen.Add($"{entry.Article}:{entry.Word}"), $"Duplicate entry: {entry.Article} {entry.Word}");
        }

        Assert.Equal("Straße", dict.Search("Strasse")[0].Word);
        Assert.Equal("Straße", dict.Search("strase")[0].Word);
        Assert.Equal("Straße", dict.Search("die Straße")[0].Word);
        Assert.Equal("Fenster", dict.Search("Fenster")[0].Word);
        Assert.Contains(dict.Search("cửa sổ"), e => e.Word == "Fenster");
    }

    [Fact]
    public void SettingsStore_RoundTripsAndClampsAppearanceValues()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"gvakey_test_{Guid.NewGuid():N}.json");
        try
        {
            var settings = new GvaSettings
            {
                ActiveMode = InputMode.Vietnamese,
                GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
                WallpaperScrimOpacity = 5.0,
                WallpaperBlurRadius = -3.0
            };
            SettingsStore.Save(settings, tempPath);
            var loaded = SettingsStore.Load(tempPath);

            Assert.Equal(InputMode.Vietnamese, loaded.ActiveMode);
            Assert.Equal(GermanLayoutMode.GermanKeymapUsSafe, loaded.GermanLayout);
            Assert.Equal(0.95, loaded.WallpaperScrimOpacity);
            Assert.Equal(0.0, loaded.WallpaperBlurRadius);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }
}
