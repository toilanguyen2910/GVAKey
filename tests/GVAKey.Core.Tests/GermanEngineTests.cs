using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class GermanEngineTests
{
    private static string TypeSequence(GermanEngine engine, string input, GvaSettings settings, bool rightAlt = false)
    {
        var buffer = new List<char>();
        foreach (char ch in input)
        {
            var res = engine.ProcessChar(ch, settings, rightAlt);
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

    [Theory]
    [InlineData("ueber", "über")]
    [InlineData("Ueber", "Über")]
    [InlineData("UEBER", "ÜBER")]
    [InlineData("Aepfel", "Äpfel")]
    [InlineData("Oel", "Öl")]
    [InlineData("Strasze", "Straße")]
    [InlineData("GROSZ", "GROẞ")]
    [InlineData("Koeln", "Köln")]
    [InlineData("Muenchen", "München")]
    public void SmartTelex_TransformsUmlautsAndEszett(string typed, string expected)
    {
        var settings = new GvaSettings { GermanLayout = GermanLayoutMode.SmartTelex };
        var engine = new GermanEngine();
        Assert.Equal(expected, TypeSequence(engine, typed, settings));
    }

    [Theory]
    [InlineData("neue")]
    [InlineData("Feuer")]
    [InlineData("bauen")]
    [InlineData("Mauer")]
    [InlineData("Pause")]
    [InlineData("Abenteuer")]
    [InlineData("bequem")]
    [InlineData("Quelle")]
    [InlineData("aktuell")]
    [InlineData("Poesie")]
    [InlineData("Poet")]
    [InlineData("Wasser")]
    [InlineData("dass")]
    [InlineData("Klasse")]
    [InlineData("Tasse")]
    public void SmartTelex_PreservesRealGermanDiphthongsAndModernSs(string word)
    {
        var settings = new GvaSettings
        {
            GermanLayout = GermanLayoutMode.SmartTelex,
            EnableSsToEszett = false
        };
        var engine = new GermanEngine();
        Assert.Equal(word, TypeSequence(engine, word, settings));
    }

    [Theory]
    [InlineData("aee", "ae")]
    [InlineData("Aee", "Ae")]
    [InlineData("AEe", "AE")]
    [InlineData("oee", "oe")]
    [InlineData("uee", "ue")]
    [InlineData("szz", "sz")]
    public void SmartTelex_RepeatKeyUndoesTransform(string typed, string expected)
    {
        var settings = new GvaSettings { GermanLayout = GermanLayoutMode.SmartTelex };
        var engine = new GermanEngine();
        Assert.Equal(expected, TypeSequence(engine, typed, settings));
    }

    [Fact]
    public void SmartTelex_OptionalSsToEszett_AndUndo()
    {
        var settings = new GvaSettings
        {
            GermanLayout = GermanLayoutMode.SmartTelex,
            EnableSsToEszett = true
        };
        var engine1 = new GermanEngine();
        Assert.Equal("Straße", TypeSequence(engine1, "Strasse", settings));

        var engine2 = new GermanEngine();
        Assert.Equal("Wasser", TypeSequence(engine2, "Wassser", settings));
    }

    [Fact]
    public void GermanKeymapUsSafe_MapsKeysAndKeepsRawViaRightAlt()
    {
        var settings = new GvaSettings
        {
            GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
            SwapYZInGermanKeymap = false
        };
        var engine = new GermanEngine();
        Assert.Equal("üöäßÜÖÄẞyz", TypeSequence(engine, "[;'-{:\"_yz", settings));

        // Displaced US punctuation recovery via Right Alt (e.g. hyphen in E-Mail, quotes)
        var engineRaw = new GermanEngine();
        var hyphen = engineRaw.ProcessChar('-', settings, rightAltHeld: true);
        Assert.True(hyphen.Handled);
        Assert.Equal("-", hyphen.OutputText);

        var quote = engineRaw.ProcessChar('\'', settings, rightAltHeld: true);
        Assert.True(quote.Handled);
        Assert.Equal("'", quote.OutputText);
    }

    [Fact]
    public void GermanKeymapUsSafe_OptionalSwapYZ()
    {
        var settings = new GvaSettings
        {
            GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
            SwapYZInGermanKeymap = true
        };
        var engine = new GermanEngine();
        Assert.Equal("zyZY", TypeSequence(engine, "yzYZ", settings));
    }

    [Theory]
    [InlineData("aw", "ä")]
    [InlineData("ow", "ö")]
    [InlineData("uw", "ü")]
    [InlineData("sz", "ß")]
    [InlineData("aww", "aw")]
    [InlineData("szz", "sz")]
    public void VietTelexGerman_TransformsAndUndoes(string typed, string expected)
    {
        var settings = new GvaSettings { GermanLayout = GermanLayoutMode.VietTelex };
        var engine = new GermanEngine();
        Assert.Equal(expected, TypeSequence(engine, typed, settings));
    }

    [Fact]
    public void GlobalRightAlt_WorksInEnglishAndVietnameseModes()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.English,
            EnableRightAltGlobal = true
        };
        var coord = new InputSessionCoordinator(settings);

        Assert.Equal("ä", coord.ProcessChar('a', rightAltHeld: true).OutputText);
        Assert.Equal("Ö", coord.ProcessChar('O', rightAltHeld: true).OutputText);
        Assert.Equal("ü", coord.ProcessChar('u', rightAltHeld: true).OutputText);
        Assert.Equal("ß", coord.ProcessChar('s', rightAltHeld: true).OutputText);
        Assert.Equal("ẞ", coord.ProcessChar('S', rightAltHeld: true).OutputText);
        Assert.Equal("€", coord.ProcessChar('e', rightAltHeld: true).OutputText);
        Assert.Equal("„", coord.ProcessChar(',', rightAltHeld: true).OutputText);
        Assert.Equal("“", coord.ProcessChar('.', rightAltHeld: true).OutputText);

        coord.SetMode(InputMode.Vietnamese);
        Assert.Equal("ü", coord.ProcessChar('u', rightAltHeld: true).OutputText);
    }
}
