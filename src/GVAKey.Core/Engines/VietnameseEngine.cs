using System.Text;
using GVAKey.Core.Models;

namespace GVAKey.Core.Engines;

public sealed class VietnameseEngine
{
    private enum CharModifier
    {
        None = 0,
        Circumflex = 1,
        Breve = 2,
        Horn = 3,
        Stroke = 4
    }

    private enum ToneMark
    {
        Remove = -1,
        None = 0,
        Acute = 1,
        Grave = 2,
        Hook = 3,
        Tilde = 4,
        DotBelow = 5
    }

    private enum RawKeystrokeKind
    {
        Literal = 0,
        Modifier = 1,
        Tone = 2
    }

    private readonly record struct RhymeRule(bool AllowOpen, string[] AllowedCodas);
    private readonly record struct RawKeystroke(int OwnerCharIndex, char Key, RawKeystrokeKind Kind);

    private sealed class SyllableChar
    {
        public char BaseChar { get; set; }
        public bool IsUpper { get; set; }
        public CharModifier Modifier { get; set; }
        public ToneMark Tone { get; set; }
        public bool CreatedByStandaloneW { get; set; }
        public bool CreatedByBracket { get; set; }
        public char SourceBracket { get; set; }

        public bool IsVowel => BaseChar is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';
    }

    private static readonly Dictionary<(char Base, CharModifier Mod), string> VowelMap = new()
    {
        [('a', CharModifier.None)] = "aáàảãạ",
        [('a', CharModifier.Circumflex)] = "âấầẩẫậ",
        [('a', CharModifier.Breve)] = "ăắằẳẵặ",
        [('e', CharModifier.None)] = "eéèẻẽẹ",
        [('e', CharModifier.Circumflex)] = "êếềểễệ",
        [('i', CharModifier.None)] = "iíìỉĩị",
        [('o', CharModifier.None)] = "oóòỏõọ",
        [('o', CharModifier.Circumflex)] = "ôốồổỗộ",
        [('o', CharModifier.Horn)] = "ơớờởỡợ",
        [('u', CharModifier.None)] = "uúùủũụ",
        [('u', CharModifier.Horn)] = "ưứừửữự",
        [('y', CharModifier.None)] = "yýỳỷỹỵ"
    };

    private static readonly HashSet<string> ValidOnsets = new(StringComparer.Ordinal)
    {
        "", "b", "c", "ch", "d", "đ", "g", "gh", "gi", "h", "k", "kh",
        "l", "m", "n", "ng", "ngh", "nh", "p", "ph", "qu", "r", "s",
        "t", "th", "tr", "v", "x"
    };

    private static readonly HashSet<string> ValidCodas = new(StringComparer.Ordinal)
    {
        "", "c", "ch", "m", "n", "ng", "nh", "p", "t"
    };

    private static readonly HashSet<string> StopCodas = new(StringComparer.Ordinal)
    {
        "c", "ch", "p", "t"
    };

    private static readonly string[] NoCodas = [];
    private static readonly string[] AllCodas = ["c", "ch", "m", "n", "ng", "nh", "p", "t"];
    private static readonly string[] VelarLabialDentalCodas = ["c", "m", "n", "ng", "p", "t"];
    private static readonly string[] PalatalCodas = ["ch", "m", "n", "nh", "p", "t"];

    private static readonly Dictionary<string, RhymeRule> ValidRhymes = new(StringComparer.Ordinal)
    {
        // Single vowels
        ["a"] = new(true, AllCodas),
        ["ă"] = new(false, VelarLabialDentalCodas),
        ["â"] = new(false, VelarLabialDentalCodas),
        ["e"] = new(true, VelarLabialDentalCodas),
        ["ê"] = new(true, PalatalCodas),
        ["i"] = new(true, PalatalCodas),
        ["o"] = new(true, VelarLabialDentalCodas),
        ["ô"] = new(true, VelarLabialDentalCodas),
        ["ơ"] = new(true, ["m", "n", "p", "t"]),
        ["u"] = new(true, VelarLabialDentalCodas),
        ["ư"] = new(true, VelarLabialDentalCodas),
        ["y"] = new(true, NoCodas),

        // Open-only diphthongs
        ["ai"] = new(true, NoCodas),
        ["ao"] = new(true, NoCodas),
        ["au"] = new(true, NoCodas),
        ["âu"] = new(true, NoCodas),
        ["ay"] = new(true, NoCodas),
        ["ây"] = new(true, NoCodas),
        ["eo"] = new(true, NoCodas),
        ["êu"] = new(true, NoCodas),
        ["ia"] = new(true, NoCodas),
        ["iu"] = new(true, NoCodas),
        ["oi"] = new(true, NoCodas),
        ["ôi"] = new(true, NoCodas),
        ["ơi"] = new(true, NoCodas),
        ["ua"] = new(true, NoCodas),
        ["ưa"] = new(true, NoCodas),
        ["ui"] = new(true, NoCodas),
        ["ưi"] = new(true, NoCodas),
        ["ưu"] = new(true, NoCodas),

        // Coda-taking / mixed diphthongs
        ["iê"] = new(false, VelarLabialDentalCodas),
        ["yê"] = new(false, ["m", "n", "ng", "t"]),
        ["oa"] = new(true, AllCodas),
        ["oă"] = new(false, VelarLabialDentalCodas),
        ["oe"] = new(true, ["n", "t"]),
        ["uâ"] = new(false, ["n", "ng", "t"]),
        ["uê"] = new(true, ["ch", "n", "nh", "t"]),
        ["uô"] = new(false, VelarLabialDentalCodas),
        ["uơ"] = new(true, NoCodas),
        ["ươ"] = new(false, VelarLabialDentalCodas),
        ["uy"] = new(true, ["ch", "n", "nh", "p", "t"]),

        // Triphthongs
        ["iêu"] = new(true, NoCodas),
        ["yêu"] = new(true, NoCodas),
        ["oai"] = new(true, NoCodas),
        ["oay"] = new(true, NoCodas),
        ["oao"] = new(true, NoCodas),
        ["oeo"] = new(true, NoCodas),
        ["uay"] = new(true, NoCodas),
        ["uây"] = new(true, NoCodas),
        ["uôi"] = new(true, NoCodas),
        ["ươi"] = new(true, NoCodas),
        ["ươu"] = new(true, NoCodas),
        ["uya"] = new(true, NoCodas),
        ["uyu"] = new(true, NoCodas),
        ["uyê"] = new(false, ["n", "t"])
    };

    private static readonly HashSet<string> LabialMedialRhymes = new(StringComparer.Ordinal)
    {
        "oa", "oă", "oe", "oai", "oay", "oao", "oeo",
        "uâ", "uê", "uơ", "uy", "uay", "uây", "uya", "uyu", "uyê"
    };

    private readonly List<SyllableChar> _chars = [];
    private readonly List<RawKeystroke> _rawLog = [];
    private string _rawWord = string.Empty;
    private string _displayedWord = string.Empty;
    private bool _lockedRaw;
    private bool _explicitUndo;
    private bool _justRemovedTone;
    private bool _lastModernTone = true;

    public string RawWord => _rawWord;
    public string DisplayedWord => _displayedWord;

    public void Reset()
    {
        _chars.Clear();
        _rawLog.Clear();
        _rawWord = string.Empty;
        _displayedWord = string.Empty;
        _lockedRaw = false;
        _explicitUndo = false;
        _justRemovedTone = false;
    }

    public bool IsRemappedKey(char ch, GvaSettings settings) =>
        settings.EnableBracketsViet &&
        settings.VietnameseMethod == VietnameseInputMethod.Telex &&
        ch is '[' or '{' or ']' or '}';

    public void HandleBackspace()
    {
        _ = HandleBackspaceWithResult();
    }

    public KeyStrokeResult HandleBackspaceWithResult() =>
        HandleBackspaceWithResult(_lastModernTone);

    public KeyStrokeResult HandleBackspaceWithResult(bool modernTone)
    {
        _lastModernTone = modernTone;
        if (_chars.Count == 0)
            return KeyStrokeResult.PassThrough;

        string before = _displayedWord;
        _chars.RemoveAt(_chars.Count - 1);
        _rawLog.RemoveAll(e => e.OwnerCharIndex >= _chars.Count);

        if (_chars.Count == 0)
        {
            _rawLog.Clear();
            _rawWord = string.Empty;
            _displayedWord = string.Empty;
            _lockedRaw = false;
            _explicitUndo = false;
            _justRemovedTone = false;
            return KeyStrokeResult.PassThrough;
        }

        _lockedRaw = false;
        _explicitUndo = false;
        _justRemovedTone = false;
        if (HasAnyTone())
            ReapplyTonePosition(modernTone);

        RebuildRawWord();
        string after = Render(_chars);
        _displayedWord = after;

        if (before.Length > 0 && after == before[..^1])
            return KeyStrokeResult.PassThrough;

        return BuildDiff(before);
    }

    public KeyStrokeResult ProcessChar(char ch, GvaSettings settings)
    {
        _lastModernTone = settings.ModernTonePlacement;
        string before = _displayedWord;

        if (settings.EnableBracketsViet && settings.VietnameseMethod == VietnameseInputMethod.Telex &&
            ch is '[' or '{' or ']' or '}')
        {
            return ProcessBracketShortcut(ch, before, settings.ModernTonePlacement);
        }

        if (_lockedRaw)
        {
            _explicitUndo = false;
            _justRemovedTone = false;
            AppendLiteral(ch);
            RebuildRawWord();
            return BuildDiffOrPass(before);
        }

        bool transformed = settings.VietnameseMethod == VietnameseInputMethod.Telex
            ? TryApplyTelex(ch, settings)
            : TryApplyVni(ch, settings);

        if (!transformed)
        {
            _explicitUndo = false;
            _justRemovedTone = false;
            AppendLiteral(ch);
            TryAutoCompoundUoAfterAppend(ch, settings.ModernTonePlacement);
            if (HasAnyTone())
                ReapplyTonePosition(settings.ModernTonePlacement);

            if (settings.EnableEnglishRestore &&
                HasAnyVietnameseDiacritic() &&
                IsPermanentlyInvalidVietnameseStructure())
            {
                RestoreRawInPlace();
            }
        }

        RebuildRawWord();
        string after = Render(_chars);
        if (after == before + ch)
        {
            _displayedWord = after;
            return KeyStrokeResult.PassThrough;
        }

        return BuildDiff(before);
    }

    public KeyStrokeResult TryRestoreInvalidWordOnBoundary(char boundaryChar, GvaSettings settings)
    {
        if (!settings.EnableEnglishRestore)
            return KeyStrokeResult.PassThrough;

        if (_displayedWord.Length == 0 || _displayedWord == _rawWord)
            return KeyStrokeResult.PassThrough;

        bool isKnownEnglish = EnglishCommonWords.Contains(_rawWord);

        // Explicit repeat-key undo ("ass" -> "as", "www" -> ...) stays literal, except when
        // the raw keystrokes spell a known English word ("pass" -> "pass", "off" -> "off").
        if (_explicitUndo && !isKnownEnglish)
            return KeyStrokeResult.PassThrough;

        // A repeat-key undo (e.g. "ass" -> "as") consumes one letter. Locked raw words stay
        // literal unless they are a known English word that lost a letter that way
        // (e.g. "password" -> "pasword", "different" -> "diferent", "error" -> "eror").
        if (_lockedRaw && !HasAnyVietnameseDiacritic() && !isKnownEnglish)
            return KeyStrokeResult.PassThrough;

        // Vietnamese-first rule: valid Vietnamese syllables stay Vietnamese even when the raw
        // keystrokes spell an English word (e.g. "test" -> "tét", "six" -> "sĩ").
        if (!isKnownEnglish && IsValidVietnameseSyllable())
            return KeyStrokeResult.PassThrough;

        return KeyStrokeResult.Replace(_displayedWord.Length, _rawWord + boundaryChar);
    }

    private KeyStrokeResult ProcessBracketShortcut(char ch, string before, bool modernTone)
    {
        _justRemovedTone = false;
        if (_chars.Count > 0 &&
            _chars[^1].CreatedByBracket &&
            _chars[^1].SourceBracket == ch)
        {
            int idx = _chars.Count - 1;
            _chars[idx] = new SyllableChar
            {
                BaseChar = ch,
                IsUpper = false
            };
            _rawLog.Add(new RawKeystroke(idx, ch, RawKeystrokeKind.Literal));
            _lockedRaw = true;
            _explicitUndo = true;
            RebuildRawWord();
            return BuildDiff(before);
        }

        if (_lockedRaw)
        {
            _explicitUndo = false;
            AppendLiteral(ch);
            RebuildRawWord();
            return BuildDiffOrPass(before);
        }

        _explicitUndo = false;
        int newIdx = _chars.Count;
        _chars.Add(new SyllableChar
        {
            BaseChar = ch is '[' or '{' ? 'o' : 'u',
            IsUpper = ch is '{' or '}',
            Modifier = CharModifier.Horn,
            CreatedByBracket = true,
            SourceBracket = ch
        });
        _rawLog.Add(new RawKeystroke(newIdx, ch, RawKeystrokeKind.Literal));
        ReapplyTonePosition(modernTone);
        RebuildRawWord();
        return BuildDiff(before);
    }

    private bool TryApplyTelex(char ch, GvaSettings settings)
    {
        char lower = char.ToLowerInvariant(ch);

        // Standalone-w double-key undo (ww -> w, WW -> W) works even before onset validation.
        if (lower == 'w' &&
            _chars.Count > 0 &&
            _chars[^1].CreatedByStandaloneW &&
            _chars[^1].BaseChar == 'u' &&
            _chars[^1].Modifier == CharModifier.Horn)
        {
            int idx = _chars.Count - 1;
            bool wasUpper = _chars[idx].IsUpper;
            _chars[idx] = new SyllableChar
            {
                BaseChar = 'w',
                IsUpper = wasUpper
            };
            _rawLog.Add(new RawKeystroke(idx, ch, RawKeystrokeKind.Literal));
            _lockedRaw = true;
            _explicitUndo = true;
            _justRemovedTone = false;
            RebuildRawWord();
            return true;
        }

        if (!HasValidVietnameseStructureSoFar())
            return false;

        ToneMark tone = lower switch
        {
            's' => ToneMark.Acute,
            'f' => ToneMark.Grave,
            'r' => ToneMark.Hook,
            'x' => ToneMark.Tilde,
            'j' => ToneMark.DotBelow,
            'z' => ToneMark.Remove,
            _ => ToneMark.None
        };
        if (tone != ToneMark.None && HasAnyVowel())
            return ApplyTone(tone, ch, settings.ModernTonePlacement);

        if (lower == 'd')
            return ApplyDStroke(ch);

        if (lower is 'a' or 'e' or 'o')
        {
            int vIdx = FindLastVowel(lower);
            if (vIdx >= 0)
            {
                // Preserve Vietnamese oao / oeo triphthongs (ôa and ôe never exist).
                if (lower == 'o' && HasInterveningVowel(vIdx, 'a', 'e'))
                    return false;

                var target = _chars[vIdx];
                if (target.Modifier == CharModifier.Circumflex)
                {
                    target.Modifier = CharModifier.None;
                    AppendLiteral(ch);
                    MoveRawLogEntriesInPlace(vIdx, RawKeystrokeKind.Modifier, _chars.Count - 1);
                    _lockedRaw = true;
                    _explicitUndo = true;
                    _justRemovedTone = false;
                    RebuildRawWord();
                    return true;
                }

                target.Modifier = CharModifier.Circumflex;
                _rawLog.Add(new RawKeystroke(vIdx, ch, RawKeystrokeKind.Modifier));
                _justRemovedTone = false;
                ReapplyTonePosition(settings.ModernTonePlacement);
                return true;
            }
            return false;
        }

        if (lower == 'w')
            return ApplyHornOrBreve(ch, settings.EnableStandaloneW, settings.ModernTonePlacement);

        return false;
    }

    private bool TryApplyVni(char ch, GvaSettings settings)
    {
        if (!HasValidVietnameseStructureSoFar())
            return false;

        ToneMark tone = ch switch
        {
            '1' => ToneMark.Acute,
            '2' => ToneMark.Grave,
            '3' => ToneMark.Hook,
            '4' => ToneMark.Tilde,
            '5' => ToneMark.DotBelow,
            '0' => ToneMark.Remove,
            _ => ToneMark.None
        };
        if (tone != ToneMark.None && HasAnyVowel())
            return ApplyTone(tone, ch, settings.ModernTonePlacement);

        if (ch == '6')
        {
            int idx = FindLastVowelIn('a', 'e', 'o');
            if (idx >= 0)
            {
                var target = _chars[idx];
                if (target.Modifier == CharModifier.Circumflex)
                {
                    target.Modifier = CharModifier.None;
                    AppendLiteral(ch);
                    MoveRawLogEntriesInPlace(idx, RawKeystrokeKind.Modifier, _chars.Count - 1);
                    _lockedRaw = true;
                    _explicitUndo = true;
                    _justRemovedTone = false;
                    RebuildRawWord();
                    return true;
                }

                target.Modifier = CharModifier.Circumflex;
                _rawLog.Add(new RawKeystroke(idx, ch, RawKeystrokeKind.Modifier));
                _justRemovedTone = false;
                ReapplyTonePosition(settings.ModernTonePlacement);
                return true;
            }
            return false;
        }

        if (ch == '7')
            return TryApplyUoPairHorn(ch, settings.ModernTonePlacement) ||
                   TryApplySingleHornOrBreve(ch, allowBreve: false, settings.ModernTonePlacement);

        if (ch == '8')
        {
            int idx = FindLastVowel('a');
            if (idx >= 0)
            {
                var target = _chars[idx];
                if (target.Modifier == CharModifier.Breve)
                {
                    target.Modifier = CharModifier.None;
                    AppendLiteral(ch);
                    MoveRawLogEntriesInPlace(idx, RawKeystrokeKind.Modifier, _chars.Count - 1);
                    _lockedRaw = true;
                    _explicitUndo = true;
                    _justRemovedTone = false;
                    RebuildRawWord();
                    return true;
                }

                target.Modifier = CharModifier.Breve;
                _rawLog.Add(new RawKeystroke(idx, ch, RawKeystrokeKind.Modifier));
                _justRemovedTone = false;
                ReapplyTonePosition(settings.ModernTonePlacement);
                return true;
            }
            return false;
        }

        if (ch == '9')
            return ApplyDStroke(ch);

        return false;
    }

    private bool ApplyDStroke(char literalKey)
    {
        if (_chars.Count == 0 || _chars[0].BaseChar != 'd')
            return false;

        var target = _chars[0];
        if (target.Modifier == CharModifier.Stroke)
        {
            target.Modifier = CharModifier.None;
            AppendLiteral(literalKey);
            MoveRawLogEntriesInPlace(0, RawKeystrokeKind.Modifier, _chars.Count - 1);
            _lockedRaw = true;
            _explicitUndo = true;
            _justRemovedTone = false;
            RebuildRawWord();
            return true;
        }

        target.Modifier = CharModifier.Stroke;
        _rawLog.Add(new RawKeystroke(0, literalKey, RawKeystrokeKind.Modifier));
        _justRemovedTone = false;
        return true;
    }

    private bool ApplyHornOrBreve(char literalKey, bool allowStandaloneW, bool modernTone)
    {
        if (TryApplyUoPairHorn(literalKey, modernTone))
            return true;

        // ua + w -> ưa (except qu + a + w -> quă)
        int uaIndex = FindPairIndex('u', 'a');
        if (uaIndex >= 0 && !(uaIndex > 0 && _chars[uaIndex - 1].BaseChar == 'q'))
        {
            var uChar = _chars[uaIndex];
            if (uChar.Modifier == CharModifier.Horn)
            {
                uChar.Modifier = CharModifier.None;
                AppendLiteral(literalKey);
                MoveRawLogEntriesInPlace(uaIndex, RawKeystrokeKind.Modifier, _chars.Count - 1);
                _lockedRaw = true;
                _explicitUndo = true;
                _justRemovedTone = false;
                RebuildRawWord();
                return true;
            }

            uChar.Modifier = CharModifier.Horn;
            _rawLog.Add(new RawKeystroke(uaIndex, literalKey, RawKeystrokeKind.Modifier));
            _justRemovedTone = false;
            ReapplyTonePosition(modernTone);
            return true;
        }

        int oaIndex = FindPairIndex('o', 'a');
        if (oaIndex >= 0)
        {
            var aChar = _chars[oaIndex + 1];
            if (aChar.Modifier == CharModifier.Breve)
            {
                aChar.Modifier = CharModifier.None;
                AppendLiteral(literalKey);
                MoveRawLogEntriesInPlace(oaIndex + 1, RawKeystrokeKind.Modifier, _chars.Count - 1);
                _lockedRaw = true;
                _explicitUndo = true;
                _justRemovedTone = false;
                RebuildRawWord();
                return true;
            }

            aChar.Modifier = CharModifier.Breve;
            _rawLog.Add(new RawKeystroke(oaIndex + 1, literalKey, RawKeystrokeKind.Modifier));
            _justRemovedTone = false;
            ReapplyTonePosition(modernTone);
            return true;
        }

        if (TryApplySingleHornOrBreve(literalKey, allowBreve: true, modernTone))
            return true;

        // Standalone w -> ư only when no vowel precedes it (or right after "gi" onset).
        if (allowStandaloneW && (!HasAnyVowel() || IsExactGiOnset()))
        {
            int newIdx = _chars.Count;
            _chars.Add(new SyllableChar
            {
                BaseChar = 'u',
                IsUpper = char.IsUpper(literalKey),
                Modifier = CharModifier.Horn,
                CreatedByStandaloneW = true
            });
            _rawLog.Add(new RawKeystroke(newIdx, literalKey, RawKeystrokeKind.Literal));
            _justRemovedTone = false;
            ReapplyTonePosition(modernTone);
            return true;
        }

        return false;
    }

    private bool TryApplyUoPairHorn(char literalKey, bool modernTone)
    {
        int uoIndex = FindPairIndex('u', 'o');
        if (uoIndex < 0 || (uoIndex > 0 && _chars[uoIndex - 1].BaseChar == 'q'))
            return false;

        var uChar = _chars[uoIndex];
        var oChar = _chars[uoIndex + 1];
        bool hasTrailing = uoIndex + 1 < _chars.Count - 1;

        if (uChar.Modifier == CharModifier.Horn && oChar.Modifier == CharModifier.Horn)
        {
            uChar.Modifier = CharModifier.None;
            oChar.Modifier = CharModifier.None;
            AppendLiteral(literalKey);
            int undoIdx = _chars.Count - 1;
            MoveRawLogEntriesInPlace(uoIndex, RawKeystrokeKind.Modifier, undoIdx);
            MoveRawLogEntriesInPlace(uoIndex + 1, RawKeystrokeKind.Modifier, undoIdx);
            _lockedRaw = true;
            _explicitUndo = true;
            _justRemovedTone = false;
            RebuildRawWord();
            return true;
        }

        if (uChar.Modifier == CharModifier.None && oChar.Modifier == CharModifier.Horn && !hasTrailing)
        {
            oChar.Modifier = CharModifier.None;
            AppendLiteral(literalKey);
            MoveRawLogEntriesInPlace(uoIndex + 1, RawKeystrokeKind.Modifier, _chars.Count - 1);
            _lockedRaw = true;
            _explicitUndo = true;
            _justRemovedTone = false;
            RebuildRawWord();
            return true;
        }

        if (uChar.Modifier == CharModifier.Horn && oChar.Modifier == CharModifier.None)
        {
            oChar.Modifier = CharModifier.Horn;
            _rawLog.Add(new RawKeystroke(uoIndex + 1, literalKey, RawKeystrokeKind.Modifier));
            _justRemovedTone = false;
            ReapplyTonePosition(modernTone);
            return true;
        }

        if (hasTrailing)
        {
            uChar.Modifier = CharModifier.Horn;
            oChar.Modifier = CharModifier.Horn;
        }
        else
        {
            // Open syllable (thuơ, thuở, huơ, khuơ): horn only 'o' until a coda/glide follows.
            oChar.Modifier = CharModifier.Horn;
        }

        _rawLog.Add(new RawKeystroke(hasTrailing ? uoIndex : uoIndex + 1, literalKey, RawKeystrokeKind.Modifier));
        _justRemovedTone = false;
        ReapplyTonePosition(modernTone);
        return true;
    }

    private bool TryApplySingleHornOrBreve(char literalKey, bool allowBreve, bool modernTone)
    {
        for (int i = _chars.Count - 1; i >= 0; i--)
        {
            var c = _chars[i];
            if (c.BaseChar == 'u' && i > 0 && _chars[i - 1].BaseChar == 'q')
                continue;

            bool matches = allowBreve
                ? c.BaseChar is 'a' or 'o' or 'u'
                : c.BaseChar is 'o' or 'u';
            if (!matches)
                continue;

            int targetIdx = i;
            if (c.BaseChar == 'u' &&
                i > 0 &&
                _chars[i - 1].BaseChar == 'u' &&
                !(i - 1 > 0 && _chars[i - 2].BaseChar == 'q') &&
                c.Modifier == CharModifier.None)
            {
                targetIdx = i - 1;
                c = _chars[targetIdx];
            }

            CharModifier desired = c.BaseChar == 'a' ? CharModifier.Breve : CharModifier.Horn;
            if (c.Modifier == desired)
            {
                c.Modifier = CharModifier.None;
                AppendLiteral(literalKey);
                MoveRawLogEntriesInPlace(targetIdx, RawKeystrokeKind.Modifier, _chars.Count - 1);
                _lockedRaw = true;
                _explicitUndo = true;
                _justRemovedTone = false;
                RebuildRawWord();
                return true;
            }

            c.Modifier = desired;
            _rawLog.Add(new RawKeystroke(targetIdx, literalKey, RawKeystrokeKind.Modifier));
            _justRemovedTone = false;
            ReapplyTonePosition(modernTone);
            return true;
        }

        return false;
    }

    private void TryAutoCompoundUoAfterAppend(char appendedChar, bool modernTone)
    {
        if (char.ToLowerInvariant(appendedChar) is not ('c' or 'm' or 'n' or 'p' or 't' or 'i' or 'u'))
            return;

        int uoIndex = FindPairIndex('u', 'o');
        if (uoIndex < 0 || uoIndex + 2 != _chars.Count - 1)
            return;
        if (uoIndex > 0 && _chars[uoIndex - 1].BaseChar == 'q')
            return;

        var uChar = _chars[uoIndex];
        var oChar = _chars[uoIndex + 1];

        // uơ + coda/glide -> ươ (e.g. thuowng -> thương, huowu -> hươu)
        if (uChar.Modifier == CharModifier.None && oChar.Modifier == CharModifier.Horn)
        {
            uChar.Modifier = CharModifier.Horn;
            bool uHasModifier = _rawLog.Any(e =>
                e.OwnerCharIndex == uoIndex &&
                e.Kind == RawKeystrokeKind.Modifier &&
                (char.ToLowerInvariant(e.Key) == 'w' || e.Key == '7'));
            if (!uHasModifier)
                MoveRawLogEntriesInPlace(uoIndex + 1, RawKeystrokeKind.Modifier, uoIndex);
            ReapplyTonePosition(modernTone);
            return;
        }

        // ưo + coda/glide -> ươ when ư came from explicit u+w / u+7 (not standalone w like "won")
        if (uChar.Modifier == CharModifier.Horn &&
            !uChar.CreatedByStandaloneW &&
            oChar.Modifier == CharModifier.None)
        {
            oChar.Modifier = CharModifier.Horn;
            ReapplyTonePosition(modernTone);
        }
    }

    private bool ApplyTone(ToneMark newTone, char literalKey, bool modernTone)
    {
        ToneMark existingTone = GetCurrentTone();
        if (newTone == ToneMark.Remove)
        {
            if (existingTone == ToneMark.None)
            {
                if (!_justRemovedTone)
                    return false;

                AppendLiteral(literalKey);
                MoveAllToneLogEntriesInPlace(_chars.Count - 1);
                _lockedRaw = true;
                _explicitUndo = true;
                _justRemovedTone = false;
                RebuildRawWord();
                return true;
            }

            int toneIndex = FindCurrentToneIndex();
            ClearAllTones();
            _rawLog.Add(new RawKeystroke(toneIndex >= 0 ? toneIndex : _chars.Count - 1, literalKey, RawKeystrokeKind.Tone));
            _justRemovedTone = true;
            return true;
        }

        if (existingTone == newTone)
        {
            ClearAllTones();
            AppendLiteral(literalKey);
            MoveAllToneLogEntriesInPlace(_chars.Count - 1);
            _lockedRaw = true;
            _explicitUndo = true;
            _justRemovedTone = false;
            RebuildRawWord();
            return true;
        }

        int oldIdx = FindCurrentToneIndex();
        ClearAllTones();
        int targetIndex = FindToneTargetIndex(modernTone);
        if (targetIndex < 0)
        {
            _justRemovedTone = false;
            return false;
        }

        if (oldIdx >= 0 && oldIdx != targetIndex)
            MoveRawLogEntriesInPlace(oldIdx, RawKeystrokeKind.Tone, targetIndex);

        _chars[targetIndex].Tone = newTone;
        _rawLog.Add(new RawKeystroke(targetIndex, literalKey, RawKeystrokeKind.Tone));
        _justRemovedTone = false;
        return true;
    }

    private void ReapplyTonePosition(bool modernTone)
    {
        ToneMark tone = GetCurrentTone();
        if (tone == ToneMark.None)
            return;

        int oldIdx = FindCurrentToneIndex();
        ClearAllTones();
        int idx = FindToneTargetIndex(modernTone);
        if (idx >= 0)
        {
            _chars[idx].Tone = tone;
            if (oldIdx >= 0 && idx != oldIdx)
                MoveRawLogEntriesInPlace(oldIdx, RawKeystrokeKind.Tone, idx);
        }
    }

    private int FindToneTargetIndex(bool modernTone)
    {
        int firstVowel = -1;
        int lastVowel = -1;
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].IsVowel)
            {
                if (firstVowel < 0) firstVowel = i;
                lastVowel = i;
            }
        }

        if (firstVowel < 0)
            return -1;

        int vowelCount = lastVowel - firstVowel + 1;
        int nucleusStart = GetNucleusStart(firstVowel, vowelCount);

        List<int> vowels = [];
        for (int i = nucleusStart; i <= lastVowel; i++)
        {
            if (_chars[i].IsVowel)
                vowels.Add(i);
        }

        if (vowels.Count == 0)
            return -1;
        if (vowels.Count == 1)
            return vowels[0];

        int modifiedIdx = -1;
        foreach (int idx in vowels)
        {
            if (_chars[idx].Modifier is CharModifier.Circumflex or CharModifier.Breve or CharModifier.Horn)
                modifiedIdx = idx;
        }
        if (modifiedIdx >= 0)
            return modifiedIdx;

        if (vowels.Count >= 3)
            return vowels[1];

        int firstIdx = vowels[0];
        int secondIdx = vowels[1];
        bool hasCoda = secondIdx < _chars.Count - 1;
        if (hasCoda)
            return secondIdx;

        char firstBase = _chars[firstIdx].BaseChar;
        char secondBase = _chars[secondIdx].BaseChar;
        if ((firstBase == 'o' && secondBase is 'a' or 'e') || (firstBase == 'u' && secondBase == 'y'))
            return modernTone ? secondIdx : firstIdx;

        return firstIdx;
    }

    public bool IsValidVietnameseSyllable()
    {
        if (_chars.Count == 0)
            return true;

        if (_chars.Any(c => c.BaseChar is 'f' or 'j' or 'w' or 'z' || !char.IsLetter(c.BaseChar)))
            return false;

        if (_chars.Count == 1 && _chars[0].BaseChar == 'd' && _chars[0].Modifier == CharModifier.Stroke)
            return true;

        if (!TryLocateVowelSpan(out int firstVowel, out int lastVowel))
            return false;

        int vowelCount = lastVowel - firstVowel + 1;
        if (vowelCount > 3)
            return false;

        int nucleusStart = GetNucleusStart(firstVowel, vowelCount);
        string onset = BuildOnset(nucleusStart);
        if (!ValidOnsets.Contains(onset))
            return false;

        string coda = BuildCoda(lastVowel);
        if (!ValidCodas.Contains(coda))
            return false;

        if (StopCodas.Contains(coda))
        {
            ToneMark tone = GetCurrentTone();
            if (tone is not (ToneMark.Acute or ToneMark.DotBelow))
                return false;
        }

        string rhyme = BuildUnmarkedRhyme(nucleusStart, lastVowel);
        if (!IsValidOnsetRhymeCombination(onset, rhyme, coda))
            return false;

        return IsValidRhymeAndCoda(onset, rhyme, coda);
    }

    private bool HasValidVietnameseStructureSoFar()
    {
        if (_chars.Count == 0)
            return true;

        int firstVowel = -1;
        int lastVowel = -1;
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].IsVowel)
            {
                if (firstVowel < 0) firstVowel = i;
                lastVowel = i;
            }
        }

        if (firstVowel < 0)
        {
            string partialOnset = BuildOnset(_chars.Count);
            return ValidOnsets.Contains(partialOnset) || partialOnset == "q";
        }

        for (int i = firstVowel; i <= lastVowel; i++)
        {
            if (!_chars[i].IsVowel)
                return false;
        }

        if (ContainsImpossibleVietnameseVowelPair())
            return false;

        int vowelCount = lastVowel - firstVowel + 1;
        int nucleusStart = GetNucleusStart(firstVowel, vowelCount);
        string onset = BuildOnset(nucleusStart);
        if (!ValidOnsets.Contains(onset))
            return false;

        string coda = BuildCoda(lastVowel);
        return ValidCodas.Contains(coda);
    }

    private bool IsValidOnsetRhymeCombination(string onset, string rhyme, string coda)
    {
        if (rhyme.Length == 0)
            return false;

        char firstRhymeChar = rhyme[0];
        bool isFrontVowel = firstRhymeChar is 'e' or 'ê' or 'i' or 'y';
        bool isLabialMedial = LabialMedialRhymes.Contains(rhyme);

        switch (onset)
        {
            case "c":
                if (isFrontVowel || isLabialMedial)
                    return false;
                break;
            case "k":
                if (!isFrontVowel || isLabialMedial)
                    return false;
                break;
            case "gh":
            case "ngh":
                if (firstRhymeChar is not ('e' or 'ê' or 'i'))
                    return false;
                break;
            case "g":
                if (firstRhymeChar is 'e' or 'ê' or 'y')
                    return false;
                break;
            case "ng":
                if (isFrontVowel)
                    return false;
                break;
            case "b":
                if (isLabialMedial && !(rhyme == "uy" && coda.Length > 0))
                    return false;
                break;
            case "m":
            case "ph":
            case "v":
            case "p":
                if (isLabialMedial)
                    return false;
                break;
        }

        return true;
    }

    private static bool IsValidRhymeAndCoda(string onset, string rhyme, string coda)
    {
        // Special orthographic fusions with qu- and gi-:
        // qu + y + (ch/nh/p/t) = quỳnh, quýt, quỵt, quých, quỵp; qu + yu = quỵu
        if (onset == "qu")
        {
            if (rhyme == "y")
                return coda.Length == 0 || coda is "ch" or "n" or "nh" or "p" or "t";
            if (rhyme == "yu")
                return coda.Length == 0;
        }

        // gi + ê + (c/ng) represents fused gi + iê (giếng, giềng, giêng, giếc)
        if (onset == "gi" && rhyme == "ê" && coda is "c" or "ng")
            return true;

        if (!ValidRhymes.TryGetValue(rhyme, out var rule))
            return false;

        return coda.Length == 0
            ? rule.AllowOpen
            : Array.IndexOf(rule.AllowedCodas, coda) >= 0;
    }

    private bool TryLocateVowelSpan(out int firstVowel, out int lastVowel)
    {
        firstVowel = -1;
        lastVowel = -1;
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].IsVowel)
            {
                if (firstVowel < 0) firstVowel = i;
                lastVowel = i;
            }
        }

        if (firstVowel < 0)
            return false;

        for (int i = firstVowel; i <= lastVowel; i++)
        {
            if (!_chars[i].IsVowel)
                return false;
        }

        return true;
    }

    private int GetNucleusStart(int firstVowel, int vowelCount)
    {
        if (vowelCount >= 2 && firstVowel == 1)
        {
            if (_chars[firstVowel].BaseChar == 'u' && _chars[0].BaseChar == 'q')
                return firstVowel + 1;
            if (_chars[firstVowel].BaseChar == 'i' && _chars[0].BaseChar == 'g')
                return firstVowel + 1;
        }

        return firstVowel;
    }

    private string BuildOnset(int nucleusStart)
    {
        var sb = new StringBuilder(nucleusStart);
        for (int i = 0; i < nucleusStart; i++)
        {
            sb.Append(_chars[i].BaseChar == 'd' && _chars[i].Modifier == CharModifier.Stroke
                ? 'đ'
                : _chars[i].BaseChar);
        }
        return sb.ToString();
    }

    private string BuildCoda(int lastVowel)
    {
        var sb = new StringBuilder(_chars.Count - lastVowel);
        for (int i = lastVowel + 1; i < _chars.Count; i++)
            sb.Append(_chars[i].BaseChar);
        return sb.ToString();
    }

    private string BuildUnmarkedRhyme(int nucleusStart, int lastVowel)
    {
        var sb = new StringBuilder(lastVowel - nucleusStart + 1);
        for (int i = nucleusStart; i <= lastVowel; i++)
        {
            var c = _chars[i];
            if (VowelMap.TryGetValue((c.BaseChar, c.Modifier), out string? table))
                sb.Append(table[0]);
            else
                sb.Append(c.BaseChar);
        }
        return sb.ToString();
    }

    private bool IsExactGiOnset() =>
        _chars.Count == 2 && _chars[0].BaseChar == 'g' && _chars[1].BaseChar == 'i';

    private bool HasInterveningVowel(int startIdx, char v1, char v2)
    {
        for (int i = startIdx + 1; i < _chars.Count; i++)
        {
            if (_chars[i].BaseChar == v1 || _chars[i].BaseChar == v2)
                return true;
        }
        return false;
    }

    private void AppendLiteral(char ch)
    {
        int newIdx = _chars.Count;
        _chars.Add(new SyllableChar
        {
            BaseChar = char.ToLowerInvariant(ch),
            IsUpper = char.IsUpper(ch)
        });
        _rawLog.Add(new RawKeystroke(newIdx, ch, RawKeystrokeKind.Literal));
    }

    private void MoveRawLogEntriesInPlace(int fromOwnerIndex, RawKeystrokeKind kind, int toOwnerIndex)
    {
        for (int k = 0; k < _rawLog.Count; k++)
        {
            if (_rawLog[k].Kind == kind && _rawLog[k].OwnerCharIndex == fromOwnerIndex)
                _rawLog[k] = _rawLog[k] with { OwnerCharIndex = toOwnerIndex };
        }
    }

    private void MoveAllToneLogEntriesInPlace(int toOwnerIndex)
    {
        for (int k = 0; k < _rawLog.Count; k++)
        {
            if (_rawLog[k].Kind == RawKeystrokeKind.Tone)
                _rawLog[k] = _rawLog[k] with { OwnerCharIndex = toOwnerIndex };
        }
    }

    private void RebuildRawWord()
    {
        if (_rawLog.Count == 0)
        {
            _rawWord = string.Empty;
            return;
        }

        var sb = new StringBuilder(_rawLog.Count);
        foreach (var entry in _rawLog)
            sb.Append(entry.Key);
        _rawWord = sb.ToString();
    }

    private KeyStrokeResult BuildDiffOrPass(string before)
    {
        string after = Render(_chars);
        _displayedWord = after;
        if (after.Length == before.Length + 1 && after.StartsWith(before, StringComparison.Ordinal))
            return KeyStrokeResult.PassThrough;
        return BuildDiff(before);
    }

    private KeyStrokeResult BuildDiff(string before)
    {
        string after = Render(_chars);
        _displayedWord = after;
        int commonPrefixLength = 0;
        int maxLen = Math.Min(before.Length, after.Length);
        while (commonPrefixLength < maxLen && before[commonPrefixLength] == after[commonPrefixLength])
            commonPrefixLength++;

        int backspaces = before.Length - commonPrefixLength;
        string suffix = after[commonPrefixLength..];
        return KeyStrokeResult.Replace(backspaces, suffix);
    }

    private static string Render(List<SyllableChar> chars)
    {
        var sb = new StringBuilder(chars.Count);
        foreach (var c in chars)
        {
            char rendered;
            if (c.BaseChar == 'd' && c.Modifier == CharModifier.Stroke)
            {
                rendered = c.IsUpper ? 'Đ' : 'đ';
            }
            else if (VowelMap.TryGetValue((c.BaseChar, c.Modifier), out string? table))
            {
                rendered = table[(int)c.Tone];
                if (c.IsUpper)
                    rendered = char.ToUpperInvariant(rendered);
            }
            else
            {
                rendered = c.IsUpper ? char.ToUpperInvariant(c.BaseChar) : c.BaseChar;
            }
            sb.Append(rendered);
        }
        return sb.ToString();
    }

    private bool HasAnyVietnameseDiacritic() =>
        _chars.Any(c => c.Modifier != CharModifier.None || c.Tone != ToneMark.None);

    private bool ContainsImpossibleVietnameseVowelPair()
    {
        for (int i = 0; i < _chars.Count - 1; i++)
        {
            char a = _chars[i].BaseChar;
            char b = _chars[i + 1].BaseChar;
            if ((a == 'e' && b is 'a' or 'i') ||
                (a == 'a' && b == 'e') ||
                (a == 'i' && b == 'i') ||
                (a == 'y' && b == 'y'))
                return true;

            if (a == 'o' && b == 'u' && !(i > 0 && _chars[i - 1].BaseChar == 'u'))
                return true;
        }
        return false;
    }

    private bool IsPermanentlyInvalidVietnameseStructure()
    {
        if (!HasAnyVowel())
            return false;

        if (!TryLocateVowelSpan(out _, out int lastVowel))
            return true;

        if (ContainsImpossibleVietnameseVowelPair())
            return true;

        string coda = BuildCoda(lastVowel);
        return coda.Length > 0 && !ValidCodas.Contains(coda);
    }

    private void RestoreRawInPlace()
    {
        RebuildRawWord();
        string raw = _rawWord;
        _chars.Clear();
        _rawLog.Clear();
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            _chars.Add(new SyllableChar
            {
                BaseChar = char.ToLowerInvariant(c),
                IsUpper = char.IsUpper(c)
            });
            _rawLog.Add(new RawKeystroke(i, c, RawKeystrokeKind.Literal));
        }
        _lockedRaw = true;
        _explicitUndo = false;
        _justRemovedTone = false;
    }

    private bool HasAnyVowel() => _chars.Any(c => c.IsVowel);
    private bool HasAnyTone() => _chars.Any(c => c.Tone != ToneMark.None);
    private ToneMark GetCurrentTone() => _chars.FirstOrDefault(c => c.Tone != ToneMark.None)?.Tone ?? ToneMark.None;

    private int FindCurrentToneIndex()
    {
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].Tone != ToneMark.None)
                return i;
        }
        return -1;
    }

    private void ClearAllTones()
    {
        foreach (var c in _chars)
            c.Tone = ToneMark.None;
    }

    private int FindLastVowel(char lowerBase)
    {
        for (int i = _chars.Count - 1; i >= 0; i--)
        {
            if (_chars[i].BaseChar == lowerBase)
                return i;
        }
        return -1;
    }

    private int FindLastVowelIn(params char[] candidates)
    {
        for (int i = _chars.Count - 1; i >= 0; i--)
        {
            if (Array.IndexOf(candidates, _chars[i].BaseChar) >= 0)
                return i;
        }
        return -1;
    }

    private int FindPairIndex(char first, char second)
    {
        for (int i = 0; i < _chars.Count - 1; i++)
        {
            if (_chars[i].BaseChar == first && _chars[i + 1].BaseChar == second)
                return i;
        }
        return -1;
    }
}
