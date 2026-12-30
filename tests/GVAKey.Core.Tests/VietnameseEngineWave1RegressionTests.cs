using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class VietnameseEngineWave1RegressionTests
{
    private static GvaSettings CreateSettings(
        VietnameseInputMethod method = VietnameseInputMethod.Telex,
        bool modernTone = true,
        bool enableEnglishRestore = true) => new()
    {
        ActiveMode = InputMode.Vietnamese,
        VietnameseMethod = method,
        EnableStandaloneW = true,
        ModernTonePlacement = modernTone,
        EnableEnglishRestore = enableEnglishRestore,
        MacrosEnabled = false
    };

    private static string TypeOnEngine(
        VietnameseEngine engine,
        string sequence,
        GvaSettings settings,
        List<char>? existingBuffer = null)
    {
        var buffer = existingBuffer ?? new List<char>(sequence.Length);
        foreach (char ch in sequence)
        {
            if (ch == '\b')
            {
                var bsRes = engine.HandleBackspaceWithResult(settings.ModernTonePlacement);
                if (!bsRes.Handled)
                {
                    if (buffer.Count > 0)
                        buffer.RemoveAt(buffer.Count - 1);
                }
                else
                {
                    TestTypingHarness.ApplyResult(buffer, ch, bsRes);
                }
                continue;
            }

            if (InputSessionCoordinator.IsWordBoundary(ch) &&
                !(settings.VietnameseMethod == VietnameseInputMethod.Vni && char.IsDigit(ch)))
            {
                var boundaryRes = engine.TryRestoreInvalidWordOnBoundary(ch, settings);
                engine.Reset();
                TestTypingHarness.ApplyResult(buffer, ch, boundaryRes);
                continue;
            }

            TestTypingHarness.ApplyResult(buffer, ch, engine.ProcessChar(ch, settings));
        }

        return new string(buffer.ToArray());
    }

    // -------------------------------------------------------------------------
    // H-06: Standalone đ/Đ preserved when EnableEnglishRestore = true
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("dd ", "đ ")]
    [InlineData("DD ", "Đ ")]
    [InlineData("Dd ", "Đ ")]
    [InlineData("dD ", "đ ")]
    [InlineData("dd,", "đ,")]
    [InlineData("(dd)", "(đ)")]
    [InlineData("dduwocj\b\b\b ", "đ ")]
    public void H06_Telex_StandaloneDStrokePreservedWithEnglishRestore(string typed, string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    [Theory]
    [InlineData("d9 ", "đ ")]
    [InlineData("D9 ", "Đ ")]
    [InlineData("d9u7o7c5\b\b\b ", "đ ")]
    public void H06_Vni_StandaloneDStrokePreservedWithEnglishRestore(string typed, string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Vni, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    [Fact]
    public void H06_MultiCharVowellessDStrokeStillRestoresAsInvalid()
    {
        var settings = CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true);
        Assert.Equal("ddb ", TestTypingHarness.TypePhrase("ddb ", settings));
    }

    // -------------------------------------------------------------------------
    // H-07: Repeat-key undo preserved when another diacritic remains + double z/0
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("ddass ", "đas ")]
    [InlineData("tieengss ", "tiêngs ")]
    [InlineData("truwowngff ", "trươngf ")]
    [InlineData("dduocwjj ", "đươcj ")]
    [InlineData("Vieejtj ", "Viêtj ")]
    [InlineData("ddaaa ", "đaa ")]
    [InlineData("dduww ", "đuw ")]
    [InlineData("wss ", "ưs ")]
    [InlineData("awsw ", "áw ")]
    [InlineData("tieense ", "tiéne ")]
    [InlineData("tieengszz ", "tiêngz ")]
    [InlineData("doongdd ", "dôngd ")]
    [InlineData("ddungwss ", "đưngs ")]
    public void H07_Telex_RepeatKeyUndoWithRemainingDiacriticPreserved(string typed, string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    [Theory]
    [InlineData("tie6ng11 ", "tiêng1 ")]
    [InlineData("d9a11 ", "đa1 ")]
    [InlineData("tru7o7ng22 ", "trương2 ")]
    [InlineData("to6i11 ", "tôi1 ")]
    [InlineData("a616 ", "á6 ")]
    [InlineData("a818 ", "á8 ")]
    [InlineData("o717 ", "ó7 ")]
    [InlineData("u717 ", "ú7 ")]
    [InlineData("tie6ng100 ", "tiêng0 ")]
    public void H07_Vni_RepeatKeyUndoWithRemainingDiacriticPreserved(string typed, string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Vni, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    [Theory]
    [InlineData("tieengsz ", "tiêng ")]
    [InlineData("zero ", "zero ")]
    [InlineData("size ", "size ")]
    [InlineData("password ", "password ")]
    [InlineData("different ", "different ")]
    [InlineData("error ", "error ")]
    [InlineData("coffee ", "coffee ")]
    [InlineData("off ", "off ")]
    public void H07_Telex_SingleToneRemovalAndKnownEnglishWordsRemainIntact(string typed, string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    [Theory]
    [InlineData("tomorrow ", "tomorrow ")]
    [InlineData("necessary ", "necessary ")]
    [InlineData("asss ", "ass ")]
    public void H07_ContinuationAfterMidWordUndo_PreservesEnglishRestoreAndNoDiacriticLock(
        string typed,
        string expected)
    {
        var settings = CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, settings));
    }

    // -------------------------------------------------------------------------
    // H-08: uu + w/7 places horn on the first u (ưu, not uư)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("luuw ", "lưu ")]
    [InlineData("cuuws ", "cứu ")]
    [InlineData("huuwx ", "hữu ")]
    [InlineData("suuw ", "sưu ")]
    [InlineData("muuw ", "mưu ")]
    [InlineData("uuw ", "ưu ")]
    [InlineData("UUW ", "ƯU ")]
    [InlineData("Luuw ", "Lưu ")]
    [InlineData("cuusw ", "cứu ")]
    [InlineData("luwu ", "lưu ")]
    [InlineData("luuww ", "luuw ")]
    [InlineData("quuw ", "quư ")]
    public void H08_Telex_UuHornAppliesToFirstU(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: true)));
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, CreateSettings(VietnameseInputMethod.Telex, enableEnglishRestore: false)));
    }

    [Theory]
    [InlineData("luu7 ", "lưu ")]
    [InlineData("cuu71 ", "cứu ")]
    [InlineData("huu74 ", "hữu ")]
    [InlineData("suu7 ", "sưu ")]
    [InlineData("muu7 ", "mưu ")]
    [InlineData("luu77 ", "luu7 ")]
    public void H08_Vni_UuHornAppliesToFirstU(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, CreateSettings(VietnameseInputMethod.Vni, enableEnglishRestore: true)));
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, CreateSettings(VietnameseInputMethod.Vni, enableEnglishRestore: false)));
    }

    // -------------------------------------------------------------------------
    // H-09: _rawLog tracks moved tone owners and ươ horn owners across Backspace
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(VietnameseInputMethod.Telex, false, "hoans\b\b", "hó", "hos", "k ", "hosk ", "hók ")]
    [InlineData(VietnameseInputMethod.Vni, false, "hoan2\b\b", "hò", "ho2", "k ", "ho2k ", "hòk ")]
    [InlineData(VietnameseInputMethod.Telex, true, "truowngf\b\b\b", "trư", "truw", "k ", "truwk ", "trưk ")]
    [InlineData(VietnameseInputMethod.Telex, true, "dduowcj\b\b", "đư", "dduw", "k ", "dduwk ", "đưk ")]
    [InlineData(VietnameseInputMethod.Telex, true, "uowfn\b\b", "ư", "uw", "k ", "uwk ", "ưk ")]
    public void H09_RawLogPreservesMovedToneAndUoHornAcrossBackspace(
        VietnameseInputMethod method,
        bool modernTone,
        string prefixWithBackspaces,
        string expectedMidDisplayed,
        string expectedMidRaw,
        string suffix,
        string expectedOutputWithRestore,
        string expectedOutputWithoutRestore)
    {
        var restoreSettings = CreateSettings(method, modernTone, enableEnglishRestore: true);
        var engine = new VietnameseEngine();
        var buffer = new List<char>();
        string mid = TypeOnEngine(engine, prefixWithBackspaces, restoreSettings, buffer);
        Assert.Equal(expectedMidDisplayed, mid);
        Assert.Equal(expectedMidDisplayed, engine.DisplayedWord);
        Assert.Equal(expectedMidRaw, engine.RawWord);

        string fullWithRestore = TypeOnEngine(engine, suffix, restoreSettings, buffer);
        Assert.Equal(expectedOutputWithRestore, fullWithRestore);
        Assert.Equal(expectedOutputWithRestore, TestTypingHarness.TypePhrase(prefixWithBackspaces + suffix, restoreSettings));

        var noRestoreSettings = CreateSettings(method, modernTone, enableEnglishRestore: false);
        Assert.Equal(expectedOutputWithoutRestore, TestTypingHarness.TypePhrase(prefixWithBackspaces + suffix, noRestoreSettings));
    }

    // -------------------------------------------------------------------------
    // H-10: Backspace resets _lockedRaw and leaves no stray undo keys in _rawWord
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(VietnameseInputMethod.Telex, "ass\b", "a", "a", " ", "a ")]
    [InlineData(VietnameseInputMethod.Telex, "tieengss\b", "tiêng", "tieeng", " ", "tiêng ")]
    [InlineData(VietnameseInputMethod.Telex, "tieengss\b", "tiêng", "tieeng", "s ", "tiếng ")]
    [InlineData(VietnameseInputMethod.Telex, "ddd\b", "d", "d", " ", "d ")]
    [InlineData(VietnameseInputMethod.Vni, "d9a11\b", "đa", "d9a", "1 ", "đá ")]
    [InlineData(VietnameseInputMethod.Telex, "aaa\b", "a", "a", "aa ", "aa ")]
    [InlineData(VietnameseInputMethod.Telex, "dd\b", "", "", "dd ", "đ ")]
    [InlineData(VietnameseInputMethod.Telex, "ddd\b", "d", "d", "dd ", "dd ")]
    [InlineData(VietnameseInputMethod.Telex, "ddd\b", "d", "d", "d ", "đ ")]
    public void H10_BackspaceResetsLockedRawAndCleansStrayUndoKeys(
        VietnameseInputMethod method,
        string prefixWithBackspaces,
        string expectedMidDisplayed,
        string expectedMidRaw,
        string suffix,
        string expectedFinalOutput)
    {
        var settings = CreateSettings(method, modernTone: true, enableEnglishRestore: true);
        var engine = new VietnameseEngine();
        var buffer = new List<char>();

        string mid = TypeOnEngine(engine, prefixWithBackspaces, settings, buffer);
        Assert.Equal(expectedMidDisplayed, mid);
        Assert.Equal(expectedMidDisplayed, engine.DisplayedWord);
        Assert.Equal(expectedMidRaw, engine.RawWord);

        string full = TypeOnEngine(engine, suffix, settings, buffer);
        Assert.Equal(expectedFinalOutput, full);
        Assert.Equal(expectedFinalOutput, TestTypingHarness.TypePhrase(prefixWithBackspaces + suffix, settings));
    }
}
