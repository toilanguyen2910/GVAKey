using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class VietnameseEngineTests
{
    private static string TypePhrase(string phrase, GvaSettings settings) =>
        TestTypingHarness.TypePhrase(phrase, settings);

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

    // Words that the repeat-key undo used to damage ("password" -> "pasword", "different" ->
    // "diferent", "error" -> "eror") or that turned into valid Vietnamese syllables ("as" -> "á",
    // "was" -> "ứa") must come back as clean English on Space.
    [Theory]
    [InlineData("password")]
    [InlineData("passwords")]
    [InlineData("pass")]
    [InlineData("passport")]
    [InlineData("passing")]
    [InlineData("passenger")]
    [InlineData("lesson")]
    [InlineData("message")]
    [InlineData("messages")]
    [InlineData("miss")]
    [InlineData("boss")]
    [InlineData("loss")]
    [InlineData("kiss")]
    [InlineData("possible")]
    [InlineData("assessment")]
    [InlineData("different")]
    [InlineData("difference")]
    [InlineData("difficult")]
    [InlineData("offer")]
    [InlineData("office")]
    [InlineData("official")]
    [InlineData("effect")]
    [InlineData("efficient")]
    [InlineData("effort")]
    [InlineData("coffee")]
    [InlineData("traffic")]
    [InlineData("buffer")]
    [InlineData("suffer")]
    [InlineData("sufficient")]
    [InlineData("afford")]
    [InlineData("affect")]
    [InlineData("offline")]
    [InlineData("error")]
    [InlineData("mirror")]
    [InlineData("correct")]
    [InlineData("current")]
    [InlineData("arrive")]
    [InlineData("arrange")]
    [InlineData("arrow")]
    [InlineData("narrow")]
    [InlineData("sorry")]
    [InlineData("hurry")]
    [InlineData("carry")]
    [InlineData("terrible")]
    [InlineData("surround")]
    [InlineData("irregular")]
    [InlineData("as")]
    [InlineData("is")]
    [InlineData("if")]
    [InlineData("of")]
    [InlineData("or")]
    [InlineData("us")]
    [InlineData("was")]
    [InlineData("war")]
    [InlineData("off")]
    [InlineData("here")]
    [InlineData("those")]
    [InlineData("Password")]
    public void Telex_RestoresEnglishWordsIncludingDoubleLettersAndShortWords(string word)
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableStandaloneW = true,
            EnableEnglishRestore = true,
            MacrosEnabled = false
        };
        Assert.Equal(word + " ", TypePhrase(word + " ", settings));
    }

    // Vietnamese-first rule: a raw Telex sequence that is a common standalone Vietnamese
    // syllable keeps its Vietnamese reading even if it also spells an English word.
    [Theory]
    [InlineData("test ", "tét ")]
    [InlineData("six ", "sĩ ")]
    [InlineData("this ", "thí ")]
    [InlineData("there ", "thể ")]
    [InlineData("these ", "thế ")]
    [InlineData("theme ", "thêm ")]
    [InlineData("too ", "tô ")]
    [InlineData("thus ", "thú ")]
    [InlineData("rest ", "rét ")]
    [InlineData("has ", "há ")]
    [InlineData("bacs six ", "bác sĩ ")]
    [InlineData("this sinh ", "thí sinh ")]
    public void Telex_AmbiguousTelexSyllablesStayVietnamese(string typed, string expected)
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

    [Fact]
    public void EnglishCommonWords_ListIsCuratedAndKeepsVietnameseCollisionsOut()
    {
        Assert.True(EnglishCommonWords.Count >= 500, $"Expected at least 500 curated English words, got {EnglishCommonWords.Count}");
        Assert.True(EnglishCommonWords.Contains("password"));
        Assert.True(EnglishCommonWords.Contains("PASSWORD"));
        Assert.False(EnglishCommonWords.Contains("test"));
        Assert.False(EnglishCommonWords.Contains("six"));
        Assert.False(EnglishCommonWords.Contains("there"));
        Assert.False(EnglishCommonWords.Contains("these"));
        Assert.False(EnglishCommonWords.Contains("too"));
        Assert.False(EnglishCommonWords.Contains(""));
    }

    [Fact]
    public void Telex_EnglishRestoreAlsoRunsOnPunctuationAndDigitBoundaries()
    {
        var settings = new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableStandaloneW = true,
            EnableEnglishRestore = true,
            MacrosEnabled = false
        };
        Assert.Equal("as=", TypePhrase("as=", settings));
        Assert.Equal("as=abc ", TypePhrase("as=abc ", settings));
        Assert.Equal("as1 ", TypePhrase("as1 ", settings));
        Assert.Equal("as=tét ", TypePhrase("as=test ", settings));
        Assert.Equal("password=1 ", TypePhrase("password=1 ", settings));
    }

    [Theory]
    [InlineData("seeps\b ", "sế ")]
    [InlineData("seens\b ", "sế ")]
    [InlineData("wens\b ", "wes ")]
    [InlineData("caps\bl", "casl")]
    [InlineData("seepsz\b ", "sê ")]
    public void Telex_BackspaceAfterToneKeepsToneOwnerInRawLog(string typed, string expected)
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
