using System.Text;
using GVAKey.Core.Models;

namespace GVAKey.Core.Engines;

public sealed class GermanEngine
{
    private enum TransformKind
    {
        Umlaut,
        Eszett
    }

    private readonly record struct DisplayUnit(char DisplayChar, string RawText);

    private sealed class TransformRecord
    {
        public int DisplayIndex { get; set; }
        public char FirstOriginal { get; init; }
        public char SecondOriginal { get; init; }
        public char OutputChar { get; init; }
        public TransformKind Kind { get; init; }
    }

    // Lowercase stems where "ue" / "oe" / "ae" are pronounced separately (hiatus) and must NOT become umlauts.
    private static readonly string[] UmlautExceptionStems =
    [
        "aktue", "manue", "eventue", "virtue", "visue", "ritue", "individue",
        "intellektue", "sexue", "spiritue", "kontextue", "konzeptue", "gradue",
        "textue", "punktue", "prozentue", "habitue", "mutue", "sensue", "usue",
        "duell", "duett", "statue", "baguette", "influen", "aeinfl", "kongrue", "silhoue",
        "zuerst", "zuerk", "zuein", "zueig", "abenteue",
        "poet", "poes", "koeff", "koex", "koeduk", "aloe", "oboe", "goethe", "soeben",
        "israe", "michae", "raphae", "aero", "maestro", "paella", "reggae"
    ];

    // Lowercase word-initial prefixes where "sz" must NOT become ß (e.g. Szene, Szenario, szenisch, SZENE).
    private static readonly string[] SzExceptionPrefixes =
    [
        "szen"
    ];

    // Lowercase stems where vowel + "sz" crosses a morpheme/loanword boundary and must NOT become ß.
    private static readonly string[] SzExceptionStems =
    [
        "diszi", "faszi", "oszi", "eszenz", "eszett",
        "eszeit", "eszimmer", "esziel", "eszug", "eszentrum", "eszeichen",
        "auszi", "auszu", "ausza", "auszä", "auszei",
        "loszi", "loszu", "losza", "loszä", "loszei",
        "hausz"
    ];

    private readonly List<DisplayUnit> _units = [];
    private readonly List<TransformRecord> _transforms = [];
    private TransformRecord? _immediateTransform;
    private bool _justUndone;
    private string _rawWord = string.Empty;
    private string _displayedWord = string.Empty;

    public string RawWord => _rawWord;
    public string DisplayedWord => _displayedWord;

    public void Reset()
    {
        _units.Clear();
        _transforms.Clear();
        _immediateTransform = null;
        _justUndone = false;
        _rawWord = string.Empty;
        _displayedWord = string.Empty;
    }

    public void HandleBackspace()
    {
        _ = HandleBackspaceWithResult();
    }

    public KeyStrokeResult HandleBackspaceWithResult()
    {
        if (_units.Count > 0)
        {
            _units.RemoveAt(_units.Count - 1);
            int newCount = _units.Count;
            _transforms.RemoveAll(t => t.DisplayIndex >= newCount);
            RebuildStrings();
        }

        _immediateTransform = null;
        _justUndone = false;
        return KeyStrokeResult.PassThrough;
    }

    public static bool IsUsSafeDisplacedPunctuation(char ch) =>
        ch is '[' or '{' or ';' or ':' or '\'' or '"' or '-' or '_';

    public bool IsRemappedKey(char ch, GvaSettings settings, bool rightAltHeld) =>
        settings.GermanLayout == GermanLayoutMode.GermanKeymapUsSafe &&
        !rightAltHeld &&
        IsUsSafeDisplacedPunctuation(ch);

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
            AppendUnit(altOut[0], ch.ToString());
            _immediateTransform = null;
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
        if (rightAltHeld && IsUsSafeDisplacedPunctuation(ch))
        {
            AppendUnit(ch, ch.ToString());
            _immediateTransform = null;
            _justUndone = false;
            return KeyStrokeResult.Replace(0, ch.ToString());
        }

        if (rightAltHeld && settings.EnableRightAltGlobal &&
            TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
        {
            AppendUnit(altOut[0], ch.ToString());
            _immediateTransform = null;
            _justUndone = false;
            return KeyStrokeResult.Replace(0, altOut);
        }

        bool swappedYz = settings.SwapYZInGermanKeymap && ch is 'y' or 'Y' or 'z' or 'Z';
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

        _immediateTransform = null;
        _justUndone = false;

        if (mapped.HasValue)
        {
            AppendUnit(mapped.Value, (swappedYz ? mapped.Value : ch).ToString());
            return KeyStrokeResult.Replace(0, mapped.Value.ToString());
        }

        AppendUnit(ch, ch.ToString());
        return KeyStrokeResult.PassThrough;
    }

    private KeyStrokeResult ProcessSmartTelex(char ch, GvaSettings settings)
    {
        if (TryApplyRepeatUndo(ch, out var undoResult))
            return undoResult;

        if (_justUndone)
        {
            AppendUnit(ch, ch.ToString());
            _justUndone = false;
            return KeyStrokeResult.PassThrough;
        }

        if (TryRetroactiveExceptionRestore(ch, checkUmlaut: true, checkSz: true, out var restoreResult))
            return restoreResult;

        char lowerCh = char.ToLowerInvariant(ch);
        if (_units.Count > 0)
        {
            char prevChar = _units[^1].DisplayChar;
            char prevLower = char.ToLowerInvariant(prevChar);
            char beforePrevLower = _units.Count >= 2
                ? char.ToLowerInvariant(_units[^2].DisplayChar)
                : '\0';

            // 1. Vowel + e -> ä / ö / ü
            if (lowerCh == 'e' && prevLower is 'a' or 'o' or 'u')
            {
                bool blockedByDiphthong = prevLower == 'u' && beforePrevLower is 'a' or 'e' or 'q' or 'ä';
                string candidateRawLower = (_rawWord + ch).ToLowerInvariant();
                bool blockedByException = MatchesAnyStem(candidateRawLower, UmlautExceptionStems);

                if (!blockedByDiphthong && !blockedByException)
                    return ApplyUmlautTransform(prevChar, prevLower, ch);
            }

            // 2. s + z -> ß / ẞ (and optional s + s -> ß)
            if (TryApplyEszettTransform(prevChar, prevLower, ch, allowSs: settings.EnableSsToEszett, out var szResult))
                return szResult;
        }

        AppendUnit(ch, ch.ToString());
        _immediateTransform = null;
        return KeyStrokeResult.PassThrough;
    }

    private KeyStrokeResult ProcessVietTelex(char ch)
    {
        if (TryApplyRepeatUndo(ch, out var undoResult))
            return undoResult;

        if (_justUndone)
        {
            AppendUnit(ch, ch.ToString());
            _justUndone = false;
            return KeyStrokeResult.PassThrough;
        }

        if (TryRetroactiveExceptionRestore(ch, checkUmlaut: false, checkSz: true, out var restoreResult))
            return restoreResult;

        char lowerCh = char.ToLowerInvariant(ch);
        if (_units.Count > 0)
        {
            char prevChar = _units[^1].DisplayChar;
            char prevLower = char.ToLowerInvariant(prevChar);

            if (lowerCh == 'w' && prevLower is 'a' or 'o' or 'u')
                return ApplyUmlautTransform(prevChar, prevLower, ch);

            if (TryApplyEszettTransform(prevChar, prevLower, ch, allowSs: false, out var szResult))
                return szResult;
        }

        AppendUnit(ch, ch.ToString());
        _immediateTransform = null;
        return KeyStrokeResult.PassThrough;
    }

    private bool TryApplyRepeatUndo(char ch, out KeyStrokeResult result)
    {
        result = KeyStrokeResult.PassThrough;
        if (_immediateTransform is not { } prev ||
            _units.Count == 0 ||
            _units[^1].DisplayChar != prev.OutputChar ||
            char.ToLowerInvariant(ch) != char.ToLowerInvariant(prev.SecondOriginal))
        {
            return false;
        }

        int idx = _units.Count - 1;
        _units[idx] = new DisplayUnit(prev.FirstOriginal, prev.FirstOriginal.ToString());
        _units.Add(new DisplayUnit(prev.SecondOriginal, new string([prev.SecondOriginal, ch])));
        _transforms.Remove(prev);
        _immediateTransform = null;
        _justUndone = true;
        RebuildStrings();

        string restored = new([prev.FirstOriginal, prev.SecondOriginal]);
        result = KeyStrokeResult.Replace(1, restored);
        return true;
    }

    private bool TryRetroactiveExceptionRestore(
        char ch,
        bool checkUmlaut,
        bool checkSz,
        out KeyStrokeResult result)
    {
        result = KeyStrokeResult.PassThrough;
        if (_transforms.Count == 0)
            return false;

        string candidateLower = (_rawWord + ch).ToLowerInvariant();
        TransformKind? kindToRestore = null;
        int matchStart = 0;
        int matchEnd = 0;

        if (checkSz && TryMatchSzException(candidateLower, out matchStart, out matchEnd))
            kindToRestore = TransformKind.Eszett;
        else if (checkUmlaut && TryMatchStem(candidateLower, UmlautExceptionStems, out matchStart, out matchEnd))
            kindToRestore = TransformKind.Umlaut;

        if (kindToRestore is null)
            return false;

        int matchIndex = -1;
        for (int i = _transforms.Count - 1; i >= 0; i--)
        {
            var candidate = _transforms[i];
            if (candidate.Kind == kindToRestore.Value &&
                candidate.DisplayIndex < _units.Count &&
                _units[candidate.DisplayIndex].DisplayChar == candidate.OutputChar)
            {
                int rawOffset = GetRawOffset(candidate.DisplayIndex);
                if (rawOffset >= matchStart && rawOffset < matchEnd)
                {
                    matchIndex = i;
                    break;
                }
            }
        }

        if (matchIndex < 0)
            return false;

        var record = _transforms[matchIndex];
        int oldDisplayedLength = _units.Count;
        int replaceIndex = record.DisplayIndex;

        _units[replaceIndex] = new DisplayUnit(record.FirstOriginal, record.FirstOriginal.ToString());
        _units.Insert(replaceIndex + 1, new DisplayUnit(record.SecondOriginal, record.SecondOriginal.ToString()));
        _units.Add(new DisplayUnit(ch, ch.ToString()));

        _transforms.RemoveAt(matchIndex);
        foreach (var t in _transforms)
        {
            if (t.DisplayIndex > replaceIndex)
                t.DisplayIndex++;
        }

        _immediateTransform = null;
        _justUndone = false;
        RebuildStrings();

        int backspaces = oldDisplayedLength - replaceIndex;
        string replacement = _displayedWord[replaceIndex..];
        result = KeyStrokeResult.Replace(backspaces, replacement);
        return true;
    }

    private KeyStrokeResult ApplyUmlautTransform(char prevChar, char prevLower, char triggerChar)
    {
        char umlaut = MapUmlaut(prevLower, char.IsUpper(prevChar));
        int idx = _units.Count - 1;
        string combinedRaw = _units[idx].RawText + triggerChar;
        _units[idx] = new DisplayUnit(umlaut, combinedRaw);

        var record = new TransformRecord
        {
            DisplayIndex = idx,
            FirstOriginal = prevChar,
            SecondOriginal = triggerChar,
            OutputChar = umlaut,
            Kind = TransformKind.Umlaut
        };
        _transforms.Add(record);
        _immediateTransform = record;
        RebuildStrings();

        return KeyStrokeResult.Replace(1, umlaut.ToString());
    }

    private bool TryApplyEszettTransform(
        char prevChar,
        char prevLower,
        char triggerChar,
        bool allowSs,
        out KeyStrokeResult result)
    {
        result = KeyStrokeResult.PassThrough;
        char lowerCh = char.ToLowerInvariant(triggerChar);
        if (prevLower != 's' || (lowerCh != 'z' && !(allowSs && lowerCh == 's')))
            return false;

        // Mixed TitleCase "S" + lowercase "z"/"s" (e.g. "Szene", "Szenario") never becomes ß.
        if (char.IsUpper(prevChar) && !char.IsUpper(triggerChar))
            return false;

        // Duden §25: inside a word, ß only follows a vowel (standalone "sz"/"SZ" still allowed).
        if (_units.Count >= 2 && !IsGermanVowel(_units[^2].DisplayChar))
            return false;

        string candidateLower = (_rawWord + triggerChar).ToLowerInvariant();
        if (IsSzException(candidateLower))
            return false;

        char eszett = char.IsUpper(prevChar) && char.IsUpper(triggerChar) ? 'ẞ' : 'ß';
        int idx = _units.Count - 1;
        string combinedRaw = _units[idx].RawText + triggerChar;
        _units[idx] = new DisplayUnit(eszett, combinedRaw);

        var record = new TransformRecord
        {
            DisplayIndex = idx,
            FirstOriginal = prevChar,
            SecondOriginal = triggerChar,
            OutputChar = eszett,
            Kind = TransformKind.Eszett
        };
        _transforms.Add(record);
        _immediateTransform = record;
        RebuildStrings();

        result = KeyStrokeResult.Replace(1, eszett.ToString());
        return true;
    }

    private void AppendUnit(char displayChar, string rawText)
    {
        _units.Add(new DisplayUnit(displayChar, rawText));
        RebuildStrings();
    }

    private void RebuildStrings()
    {
        if (_units.Count == 0)
        {
            _displayedWord = string.Empty;
            _rawWord = string.Empty;
            return;
        }

        var disp = new StringBuilder(_units.Count);
        var raw = new StringBuilder(_units.Count + 4);
        foreach (var u in _units)
        {
            disp.Append(u.DisplayChar);
            raw.Append(u.RawText);
        }

        _displayedWord = disp.ToString();
        _rawWord = raw.ToString();
    }

    private static char MapUmlaut(char prevLower, bool isUpper) => (prevLower, isUpper) switch
    {
        ('a', true) => 'Ä',
        ('a', false) => 'ä',
        ('o', true) => 'Ö',
        ('o', false) => 'ö',
        ('u', true) => 'Ü',
        _ => 'ü'
    };

    private static bool IsGermanVowel(char ch) =>
        char.ToLowerInvariant(ch) is 'a' or 'e' or 'i' or 'o' or 'u' or 'ä' or 'ö' or 'ü';

    private int GetRawOffset(int displayIndex)
    {
        int offset = 0;
        for (int i = 0; i < displayIndex; i++)
            offset += _units[i].RawText.Length;
        return offset;
    }

    private static bool IsSzException(string lowerRawCandidate) =>
        TryMatchSzException(lowerRawCandidate, out _, out _);

    private static bool TryMatchSzException(string lowerRawCandidate, out int start, out int end)
    {
        if (TryMatchStem(lowerRawCandidate, SzExceptionStems, out start, out end))
            return true;

        foreach (string prefix in SzExceptionPrefixes)
        {
            if (lowerRawCandidate.StartsWith(prefix, StringComparison.Ordinal))
            {
                start = 0;
                end = prefix.Length;
                return true;
            }
        }

        start = 0;
        end = 0;
        return false;
    }

    private static bool MatchesAnyStem(string lowerRawCandidate, string[] stems) =>
        TryMatchStem(lowerRawCandidate, stems, out _, out _);

    private static bool TryMatchStem(string lowerRawCandidate, string[] stems, out int start, out int end)
    {
        int bestLength = 0;
        foreach (string stem in stems)
        {
            if (stem.Length > bestLength && lowerRawCandidate.EndsWith(stem, StringComparison.Ordinal))
                bestLength = stem.Length;
        }

        if (bestLength > 0)
        {
            end = lowerRawCandidate.Length;
            start = end - bestLength;
            return true;
        }

        start = 0;
        end = 0;
        return false;
    }
}
