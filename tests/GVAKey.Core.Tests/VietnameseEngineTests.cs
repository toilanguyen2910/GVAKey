using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class VietnameseEngineTests
{
    private static string TypePhrase(string phrase, GvaSettings settings)
    {
        var coord = new InputSessionCoordinator(settings);
        var buffer = new List<char>();
        foreach (char ch in phrase)
        {
            var res = coord.ProcessChar(ch, rightAltHeld: false);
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
    [InlineData("tieengs Vieejt", "tiếng Việt")]
    [InlineData("truwowngf", "trường")]
    [InlineData("truongwf", "trường")]
    [InlineData("nguoifw", "người")]
    [InlineData("nguoiwf", "người")]
    [InlineData("dduocwj", "được")]
    [InlineData("dduwowcj", "được")]
    [InlineData("hoacwj", "hoặc")]
    [InlineData("quow", "quơ")]
    [InlineData("quas", "quá")]
    [InlineData("gias", "giá")]
    [InlineData("gif", "gì")]
    [InlineData("nhw", "như")]
    [InlineData("tw", "tư")]
    [InlineData("nhungw", "nhưng")]
    [InlineData("ww", "w")]
    [InlineData("ddd", "dd")]
    [InlineData("aaa", "aa")]
    [InlineData("ass", "as")]
    public void Telex_TransformsAndUndoesCorrectly(string typed, string expected)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableStandaloneW = true,
            ModernTonePlacement = true,
            MacrosEnabled = false
        };
        Assert.Equal(expected, TypePhrase(typed, settings));
    }

    [Fact]
    public void Telex_ModernVsOldTonePlacement()
    {
        var modern = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            ModernTonePlacement = true,
            MacrosEnabled = false
        };
        var old = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            ModernTonePlacement = false,
            MacrosEnabled = false
        };

        Assert.Equal("hoà", TypePhrase("hoaf", modern));
        Assert.Equal("hòa", TypePhrase("hoaf", old));
        Assert.Equal("thuý", TypePhrase("thuys", modern));
        Assert.Equal("thúy", TypePhrase("thuys", old));
    }

    [Theory]
    [InlineData("tie6ng1 Vie6t5", "tiếng Việt")]
    [InlineData("tru7o7ng2", "trường")]
    [InlineData("truo7ng2", "trường")]
    [InlineData("d9u7o7c5", "được")]
    [InlineData("hoan2", "hoàn")]
    public void Vni_TransformsCorrectly(string typed, string expected)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Vni,
            ModernTonePlacement = true,
            MacrosEnabled = false
        };
        Assert.Equal(expected, TypePhrase(typed, settings));
    }

    [Theory]
    [InlineData("with ", "with ")]
    [InlineData("word ", "word ")]
    [InlineData("window ", "window ")]
    [InlineData("server ", "server ")]
    [InlineData("class ", "class ")]
    [InlineData("github ", "github ")]
    [InlineData("delete ", "delete ")]
    [InlineData("focus ", "focus ")]
    [InlineData("nhw ", "như ")]
    [InlineData("cuar ", "của ")]
    [InlineData("nuowcs ", "nước ")]
    [InlineData("maats ", "mất ")]
    [InlineData("hocj ", "học ")]
    public void Telex_RestoresEnglishWordsWhileKeepingVietnamese(string typed, string expected)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableStandaloneW = true,
            EnableEnglishRestore = true,
            MacrosEnabled = false
        };
        Assert.Equal(expected, TypePhrase(typed, settings));
    }
}
