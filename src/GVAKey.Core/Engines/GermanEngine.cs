using GVAKey.Core.Models;

namespace GVAKey.Core.Engines;

public sealed class GermanEngine
{
    private readonly record struct LastTransform(
        char FirstOriginal,
        char SecondOriginal,
        char OutputChar);

    // Lowercase stems where "ue" / "oe" / "ae" are pronounced separately and must NOT become umlauts.
    private static readonly string[] ExceptionSuffixes =
    [
        "aktue", "manue", "eventue", "virtue", "visue", "ritue", "individue",
        "intellektue", "sexue", "spiritue", "kontextue", "konzeptue", "gradue",
        "zuer", "zuein", "abenteue", "poet", "poes", "koeff", "koex",
        "israe", "michae", "raphae", "aero", "maestro"
    ];

    private string _rawWord = string.Empty;
    private string _displayedWord = string.Empty;
    private LastTransform? _lastTransform;
    private bool _justUndone;

    public string RawWord => _rawWord;
    public string DisplayedWord => _displayedWord;

    public void Reset()
    {
        _rawWord = string.Empty;
        _displayedWord = string.Empty;
        _lastTransform = null;
        _justUndone = false;
    }

    public void HandleBackspace()
    {
        if (_displayedWord.Length > 0)
            _displayedWord = _displayedWord[..^1];
        if (_rawWord.Length > 0)
            _rawWord = _rawWord[..^1];
        _lastTransform = null;
        _justUndone = false;
    }

    public static bool TryGlobalRightAlt(char keyChar, bool shift, out string output)
    {
        char lower = char.ToLowerInvariant(keyChar);
        output = lower switch
        {
            'a' => shift ? "Ä" : "ä",
            'o' => shift ? "Ö" : "ö",
            'u' => shift ? "Ü" : "ü",
            's' => shift ? "ẞ" : "ß",
            'e' => "€",
            ',' => "„",
            '.' => "“",
            _ => string.Empty
        };
        return output.Length > 0;
    }

    public KeyStrokeResult ProcessChar(char ch, GvaSettings settings, bool rightAltHeld)
    {
        if (settings.GermanLayout == GermanLayoutMode.GermanKeymapUsSafe)
            return ProcessGermanKeymap(ch, settings, rightAltHeld);

        if (rightAltHeld && settings.EnableRightAltGlobal &&
            TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
        {
            _rawWord += ch;
            _displayedWord += altOut;
            _lastTransform = null;
            _justUndone = false;
            return KeyStrokeResult.Replace(0, altOut);
        }

        return settings.GermanLayout switch
        {
            GermanLayoutMode.SmartTelex => ProcessSmartTelex(ch, settings),
            GermanLayoutMode.VietTelex => ProcessVietTelex(ch),
            _ => KeyStrokeResult.PassThrough
        };
    }

    private KeyStrokeResult ProcessGermanKeymap(char ch, GvaSettings settings, bool rightAltHeld)
    {
        // Right Alt on displaced US punctuation keys passes through raw US punctuation (E-Mail, U-Bahn, quotes).
        if (rightAltHeld && ch is '[' or '{' or ';' or ':' or '\'' or '"' or '-' or '_')
        {
            _rawWord += ch;
            _displayedWord += ch;
            _lastTransform = null;
            _justUndone = false;
            return KeyStrokeResult.Replace(0, ch.ToString());
        }

        if (rightAltHeld && settings.EnableRightAltGlobal &&
            TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
        {
            _rawWord += ch;
            _displayedWord += altOut;
            _lastTransform = null;
            _justUndone = false;
            return KeyStrokeResult.Replace(0, altOut);
        }

        char? mapped = ch switch
        {
            '[' => 'ü',
            '{' => 'Ü',
            ';' => 'ö',
            ':' => 'Ö',
            '\'' => 'ä',
            '"' => 'Ä',
            '-' => 'ß',
            '_' => 'ẞ',
            'y' when settings.SwapYZInGermanKeymap => 'z',
            'Y' when settings.SwapYZInGermanKeymap => 'Z',
            'z' when settings.SwapYZInGermanKeymap => 'y',
            'Z' when settings.SwapYZInGermanKeymap => 'Y',
            _ => null
        };

        _rawWord += ch;
        _lastTransform = null;
        _justUndone = false;

        if (mapped.HasValue)
        {
            _displayedWord += mapped.Value;
            return KeyStrokeResult.Replace(0, mapped.Value.ToString());
        }

        _displayedWord += ch;
        return KeyStrokeResult.PassThrough;
    }

    private KeyStrokeResult ProcessSmartTelex(char ch, GvaSettings settings)
    {
        char lowerCh = char.ToLowerInvariant(ch);

        // Repeat-key undo: aee -> ae, oee -> oe, uee -> ue, szz -> sz, sss -> ss
        if (_lastTransform is { } prev &&
            _displayedWord.Length > 0 &&
            _displayedWord[^1] == prev.OutputChar &&
            lowerCh == char.ToLowerInvariant(prev.SecondOriginal))
        {
            string restored = new([prev.FirstOriginal, prev.SecondOriginal]);
            _displayedWord = _displayedWord[..^1] + restored;
            _rawWord += ch;
            _lastTransform = null;
            _justUndone = true;
            return KeyStrokeResult.Replace(1, restored);
        }

        if (_justUndone)
        {
            _rawWord += ch;
            _displayedWord += ch;
            _justUndone = false;
            return KeyStrokeResult.PassThrough;
        }

        // Retroactive exception restoration: e.g. "Pö" + "t" -> "Poet", "Pö" + "s" -> "Poes" (for Poesie)
        if (_lastTransform is { } restorePrev &&
            _displayedWord.Length > 0 &&
            _displayedWord[^1] == restorePrev.OutputChar)
        {
            string candidateWithNext = (_rawWord + ch).ToLowerInvariant();
            if (IsExceptionStem(candidateWithNext))
            {
                string restoredWithNext = new([restorePrev.FirstOriginal, restorePrev.SecondOriginal, ch]);
                _displayedWord = _displayedWord[..^1] + restoredWithNext;
                _rawWord += ch;
                _lastTransform = null;
                _justUndone = false;
                return KeyStrokeResult.Replace(1, restoredWithNext);
            }
        }

        if (_displayedWord.Length > 0)
        {
            char prevChar = _displayedWord[^1];
            char prevLower = char.ToLowerInvariant(prevChar);
            char beforePrevLower = _displayedWord.Length >= 2
                ? char.ToLowerInvariant(_displayedWord[^2])
                : '\0';

            // 1. Vowel + e -> ä / ö / ü
            if (lowerCh == 'e' && prevLower is 'a' or 'o' or 'u')
            {
                bool blockedByDiphthong = prevLower == 'u' && beforePrevLower is 'a' or 'e' or 'q';
                string candidateRawLower = (_rawWord + ch).ToLowerInvariant();
                bool blockedByException = IsExceptionStem(candidateRawLower);

                if (!blockedByDiphthong && !blockedByException)
                {
                    char umlaut = (prevLower, char.IsUpper(prevChar)) switch
                    {
                        ('a', true) => 'Ä',
                        ('a', false) => 'ä',
                        ('o', true) => 'Ö',
                        ('o', false) => 'ö',
                        ('u', true) => 'Ü',
                        _ => 'ü'
                    };

                    _displayedWord = _displayedWord[..^1] + umlaut;
                    _rawWord += ch;
                    _lastTransform = new LastTransform(prevChar, ch, umlaut);
                    return KeyStrokeResult.Replace(1, umlaut.ToString());
                }
            }

            // 2. s + z -> ß / ẞ (and optional s + s -> ß)
            if (prevLower == 's' && (lowerCh == 'z' || (settings.EnableSsToEszett && lowerCh == 's')))
            {
                char eszett = char.IsUpper(prevChar) && char.IsUpper(ch) ? 'ẞ' : 'ß';
                _displayedWord = _displayedWord[..^1] + eszett;
                _rawWord += ch;
                _lastTransform = new LastTransform(prevChar, ch, eszett);
                return KeyStrokeResult.Replace(1, eszett.ToString());
            }
        }

        _rawWord += ch;
        _displayedWord += ch;
        _lastTransform = null;
        return KeyStrokeResult.PassThrough;
    }

    private KeyStrokeResult ProcessVietTelex(char ch)
    {
        char lowerCh = char.ToLowerInvariant(ch);

        // Repeat-key undo: aww -> aw, oww -> ow, uww -> uw, szz -> sz
        if (_lastTransform is { } prev &&
            _displayedWord.Length > 0 &&
            _displayedWord[^1] == prev.OutputChar &&
            lowerCh == char.ToLowerInvariant(prev.SecondOriginal))
        {
            string restored = new([prev.FirstOriginal, prev.SecondOriginal]);
            _displayedWord = _displayedWord[..^1] + restored;
            _rawWord += ch;
            _lastTransform = null;
            _justUndone = true;
            return KeyStrokeResult.Replace(1, restored);
        }

        if (_justUndone)
        {
            _rawWord += ch;
            _displayedWord += ch;
            _justUndone = false;
            return KeyStrokeResult.PassThrough;
        }

        if (_displayedWord.Length > 0)
        {
            char prevChar = _displayedWord[^1];
            char prevLower = char.ToLowerInvariant(prevChar);

            if (lowerCh == 'w' && prevLower is 'a' or 'o' or 'u')
            {
                char umlaut = (prevLower, char.IsUpper(prevChar)) switch
                {
                    ('a', true) => 'Ä',
                    ('a', false) => 'ä',
                    ('o', true) => 'Ö',
                    ('o', false) => 'ö',
                    ('u', true) => 'Ü',
                    _ => 'ü'
                };
                _displayedWord = _displayedWord[..^1] + umlaut;
                _rawWord += ch;
                _lastTransform = new LastTransform(prevChar, ch, umlaut);
                return KeyStrokeResult.Replace(1, umlaut.ToString());
            }

            if (prevLower == 's' && lowerCh == 'z')
            {
                char eszett = char.IsUpper(prevChar) && char.IsUpper(ch) ? 'ẞ' : 'ß';
                _displayedWord = _displayedWord[..^1] + eszett;
                _rawWord += ch;
                _lastTransform = new LastTransform(prevChar, ch, eszett);
                return KeyStrokeResult.Replace(1, eszett.ToString());
            }
        }

        _rawWord += ch;
        _displayedWord += ch;
        _lastTransform = null;
        return KeyStrokeResult.PassThrough;
    }

    private static bool IsExceptionStem(string lowerRawCandidate)
    {
        foreach (string stem in ExceptionSuffixes)
        {
            if (lowerRawCandidate.EndsWith(stem, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
