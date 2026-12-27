using GVAKey.Core.Models;

namespace GVAKey.Core.Engines;

public sealed class InputSessionCoordinator
{
    private readonly GermanEngine _german = new();
    private readonly VietnameseEngine _vietnamese = new();

    public GvaSettings Settings { get; }

    public InputSessionCoordinator(GvaSettings settings)
    {
        Settings = settings;
    }

    public void ResetWord()
    {
        _german.Reset();
        _vietnamese.Reset();
    }

    public void HandleBackspace()
    {
        _ = HandleBackspaceWithResult();
    }

    public KeyStrokeResult HandleBackspaceWithResult()
    {
        return Settings.ActiveMode switch
        {
            InputMode.German => _german.HandleBackspaceWithResult(),
            InputMode.Vietnamese => _vietnamese.HandleBackspaceWithResult(Settings.ModernTonePlacement),
            _ => KeyStrokeResult.PassThrough
        };
    }

    public InputMode CycleMode()
    {
        Settings.ActiveMode = Settings.ActiveMode switch
        {
            InputMode.German => InputMode.Vietnamese,
            InputMode.Vietnamese => InputMode.English,
            _ => InputMode.German
        };
        ResetWord();
        return Settings.ActiveMode;
    }

    public void SetMode(InputMode mode)
    {
        if (Settings.ActiveMode != mode)
        {
            Settings.ActiveMode = mode;
            ResetWord();
        }
    }

    public KeyStrokeResult ProcessChar(char ch, bool rightAltHeld = false)
    {
        // Global Right Alt German quick chord works in EN, VI, and DE.
        if (rightAltHeld && Settings.EnableRightAltGlobal && Settings.ActiveMode != InputMode.German)
        {
            if (GermanEngine.TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
            {
                ResetWord();
                return KeyStrokeResult.Replace(0, altOut);
            }
        }

        if (Settings.ActiveMode == InputMode.English)
        {
            if (IsWordBoundary(ch))
                ResetWord();
            return KeyStrokeResult.PassThrough;
        }

        bool isRemappedKey = Settings.ActiveMode switch
        {
            InputMode.German => _german.IsRemappedKey(ch, Settings, rightAltHeld),
            InputMode.Vietnamese => _vietnamese.IsRemappedKey(ch, Settings),
            _ => false
        };

        // VNI digits (1-5 tones, 0 remove tone, 6-9 modifiers) are keystrokes, not boundaries.
        bool isVniDigit = Settings.ActiveMode == InputMode.Vietnamese &&
            Settings.VietnameseMethod == VietnameseInputMethod.Vni &&
            char.IsDigit(ch);

        if (!isRemappedKey && !isVniDigit && IsWordBoundary(ch))
        {
            string? altBoundaryOutput = null;
            if (rightAltHeld &&
                Settings.EnableRightAltGlobal &&
                Settings.ActiveMode == InputMode.German &&
                GermanEngine.TryGlobalRightAlt(ch, char.IsUpper(ch), out string altQuote))
            {
                altBoundaryOutput = altQuote;
            }

            char effectiveBoundary = altBoundaryOutput is { Length: > 0 } ? altBoundaryOutput[0] : ch;
            var boundaryResult = ProcessWordBoundary(effectiveBoundary);
            ResetWord();

            if (!boundaryResult.Handled)
            {
                if (altBoundaryOutput is not null)
                    return KeyStrokeResult.Replace(0, altBoundaryOutput);

                if (rightAltHeld &&
                    Settings.ActiveMode == InputMode.German &&
                    Settings.GermanLayout == GermanLayoutMode.GermanKeymapUsSafe &&
                    GermanEngine.IsUsSafeDisplacedPunctuation(ch))
                {
                    return KeyStrokeResult.Replace(0, ch.ToString());
                }
            }

            return boundaryResult;
        }

        return Settings.ActiveMode switch
        {
            InputMode.German => _german.ProcessChar(ch, Settings, rightAltHeld),
            InputMode.Vietnamese => _vietnamese.ProcessChar(ch, Settings),
            _ => KeyStrokeResult.PassThrough
        };
    }

    private KeyStrokeResult ProcessWordBoundary(char boundaryChar)
    {
        string rawWord = Settings.ActiveMode == InputMode.German
            ? _german.RawWord
            : _vietnamese.RawWord;
        string displayedWord = Settings.ActiveMode == InputMode.German
            ? _german.DisplayedWord
            : _vietnamese.DisplayedWord;

        // 1. Macro expansion runs FIRST against rawWord before VI English-word restoration.
        bool macrosActiveHere = Settings.MacrosEnabled &&
            (Settings.ActiveMode == InputMode.German ||
             (Settings.ActiveMode == InputMode.Vietnamese && Settings.MacrosInVietnamese));

        if (macrosActiveHere && rawWord.Length > 0)
        {
            var macro = FindMatchingMacro(rawWord);
            if (macro is not null)
                return KeyStrokeResult.Replace(displayedWord.Length, (macro.Replacement ?? string.Empty) + boundaryChar);
        }

        // 2. Vietnamese invalid-syllable English auto-restore on boundary.
        if (Settings.ActiveMode == InputMode.Vietnamese)
            return _vietnamese.TryRestoreInvalidWordOnBoundary(boundaryChar, Settings);

        return KeyStrokeResult.PassThrough;
    }

    private MacroEntry? FindMatchingMacro(string rawWord)
    {
        if (Settings.Macros is null)
            return null;

        foreach (var entry in Settings.Macros)
        {
            if (entry is null || !entry.Enabled || string.IsNullOrWhiteSpace(entry.Trigger))
                continue;

            var comparison = entry.CaseSensitive
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;

            if (string.Equals(rawWord, entry.Trigger, comparison))
                return entry;
        }
        return null;
    }

    public static bool IsWordBoundary(char ch) =>
        char.IsWhiteSpace(ch) || char.IsDigit(ch) ||
        ch is '.' or ',' or '!' or '?' or ';' or ':' or '(' or ')' or '[' or ']' or '{' or '}' or
            '"' or '\'' or '/' or '\\' or '-' or '=' or '+' or '_' or '<' or '>' or '|' or '~' or '`' or
            '@' or '#' or '$' or '%' or '^' or '&' or '*' or '\r' or '\n' or '\t';
}
