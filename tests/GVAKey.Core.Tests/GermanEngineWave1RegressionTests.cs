using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class GermanEngineWave1RegressionTests
{
    [Theory]
    [InlineData("Einfluesse", "Einflüsse")]
    [InlineData("Einfluessen", "Einflüssen")]
    [InlineData("Umwelteinfluesse", "Umwelteinflüsse")]
    [InlineData("Klimaeinfluesse", "Klimaeinflüsse")]
    [InlineData("EINFLUESSE", "EINFLÜSSE")]
    public void H11_SmartTelex_ConvertsEinfluesseCompoundsAndCases(string typed, string expected)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            MacrosEnabled = false
        };

        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, settings));
        Assert.Equal(expected + " ", TestTypingHarness.TypePhrase(typed + " ", settings));
    }

    [Theory]
    [InlineData("Influenz")]
    [InlineData("Influenza")]
    [InlineData("Influencer")]
    [InlineData("Vogelgrippeinfluenza")]
    public void H11_SmartTelex_PreservesInfluenzFamilyUnchanged(string word)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            MacrosEnabled = false
        };

        Assert.Equal(word, TestTypingHarness.TypeGerman(word, settings));
        Assert.Equal(word + " ", TestTypingHarness.TypePhrase(word + " ", settings));
    }
}
