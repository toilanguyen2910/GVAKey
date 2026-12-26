using System.Text;
using GVAKey.Core.Models;

namespace GVAKey.Core.Engines;

public sealed class VietnameseEngine
{
    private sealed class SyllableChar
    {
        public char BaseChar { get; set; }
        public bool IsUpper { get; set; }
        public int Modifier { get; set; } // 0=none, 1=circumflex(â/ê/ô), 2=breve(ă), 3=horn(ơ/ư), 4=stroke(đ)
        public int Tone { get; set; }     // 0=none, 1=sắc, 2=huyền, 3=hỏi, 4=ngã, 5=nặng
        public bool CreatedByStandaloneW { get; set; }

        public bool IsVowel => BaseChar is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';
    }

    private static readonly Dictionary<(char Base, int Mod), string> VowelMap = new()
    {
        [('a', 0)] = "aáàảãạ",
        [('a', 1)] = "âấầẩẫậ",
        [('a', 2)] = "ăắằẳẵặ",
        [('e', 0)] = "eéèẻẽẹ",
        [('e', 1)] = "êếềểễệ",
        [('i', 0)] = "iíìỉĩị",
        [('o', 0)] = "oóòỏõọ",
        [('o', 1)] = "ôốồổỗộ",
        [('o', 3)] = "ơớờởỡợ",
        [('u', 0)] = "uúùủũụ",
        [('u', 3)] = "ưứừửữự",
        [('y', 0)] = "yýỳỷỹỵ"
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

    private readonly List<SyllableChar> _chars = [];
    private string _rawWord = string.Empty;
    private string _displayedWord = string.Empty;
    private bool _lockedRaw;

    public string RawWord => _rawWord;
    public string DisplayedWord => _displayedWord;

    public void Reset()
    {
        _chars.Clear();
        _rawWord = string.Empty;
        _displayedWord = string.Empty;
        _lockedRaw = false;
    }

    public void HandleBackspace()
    {
        if (_chars.Count > 0)
            _chars.RemoveAt(_chars.Count - 1);
        if (_rawWord.Length > 0)
            _rawWord = _rawWord[..^1];
        _displayedWord = Render(_chars);
        if (_chars.Count == 0)
            _lockedRaw = false;
    }

    public KeyStrokeResult ProcessChar(char ch, GvaSettings settings)
    {
        string before = _displayedWord;
        _rawWord += ch;

        if (_lockedRaw)
        {
            AppendLiteral(ch);
            return BuildDiffOrPass(before);
        }

        if (settings.EnableBracketsViet && settings.VietnameseMethod == VietnameseInputMethod.Telex)
        {
            if (ch is '[' or '{')
            {
                _chars.Add(new SyllableChar { BaseChar = 'o', IsUpper = ch == '{', Modifier = 3 });
                ReapplyTonePosition(settings.ModernTonePlacement);
                return BuildDiff(before);
            }
            if (ch is ']' or '}')
            {
                _chars.Add(new SyllableChar { BaseChar = 'u', IsUpper = ch == '}', Modifier = 3 });
                ReapplyTonePosition(settings.ModernTonePlacement);
                return BuildDiff(before);
            }
        }

        bool transformed = settings.VietnameseMethod == VietnameseInputMethod.Telex
            ? TryApplyTelex(ch, settings)
            : TryApplyVni(ch, settings);

        if (!transformed)
        {
            AppendLiteral(ch);
            if (HasAnyTone())
                ReapplyTonePosition(settings.ModernTonePlacement);
        }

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

        if (IsValidVietnameseSyllable())
            return KeyStrokeResult.PassThrough;

        int backspaces = _displayedWord.Length;
        string restored = _rawWord + boundaryChar;
        return KeyStrokeResult.Replace(backspaces, restored);
    }

    private bool TryApplyTelex(char ch, GvaSettings settings)
    {
        char lower = char.ToLowerInvariant(ch);

        int tone = lower switch
        {
            's' => 1,
            'f' => 2,
            'r' => 3,
            'x' => 4,
            'j' => 5,
            'z' => -1,
            _ => 0
        };
        if (tone != 0 && HasAnyVowel())
            return ApplyTone(tone, ch, settings.ModernTonePlacement);

        if (lower == 'd')
        {
            int dIdx = FindFirstChar('d');
            if (dIdx == 0)
            {
                var target = _chars[0];
                if (target.Modifier == 4)
                {
                    target.Modifier = 0;
                    AppendLiteral(ch);
                    _lockedRaw = true;
                    return true;
                }
                target.Modifier = 4;
                return true;
            }
            return false;
        }

        if (lower is 'a' or 'e' or 'o')
        {
            int vIdx = FindLastVowel(lower);
            if (vIdx >= 0)
            {
                var target = _chars[vIdx];
                if (target.Modifier == 1)
                {
                    target.Modifier = 0;
                    AppendLiteral(ch);
                    _lockedRaw = true;
                    return true;
                }
                if (target.Modifier is 0 or 2 or 3)
                {
                    target.Modifier = 1;
                    ReapplyTonePosition(settings.ModernTonePlacement);
                    return true;
                }
            }
            return false;
        }

        if (lower == 'w')
            return ApplyHornOrBreve(ch, settings.EnableStandaloneW, settings.ModernTonePlacement);

        return false;
    }

    private bool TryApplyVni(char ch, GvaSettings settings)
    {
        int tone = ch switch
        {
            '1' => 1,
            '2' => 2,
            '3' => 3,
            '4' => 4,
            '5' => 5,
            '0' => -1,
            _ => 0
        };
        if (tone != 0 && HasAnyVowel())
            return ApplyTone(tone, ch, settings.ModernTonePlacement);

        if (ch == '6')
        {
            int idx = FindLastVowelIn('a', 'e', 'o');
            if (idx >= 0)
            {
                var target = _chars[idx];
                if (target.Modifier == 1)
                {
                    target.Modifier = 0;
                    AppendLiteral(ch);
                    _lockedRaw = true;
                    return true;
                }
                target.Modifier = 1;
                ReapplyTonePosition(settings.ModernTonePlacement);
                return true;
            }
            return false;
        }

        if (ch == '7')
            return ApplyHornOnly(ch, settings.ModernTonePlacement);

        if (ch == '8')
        {
            int idx = FindLastVowel('a');
            if (idx >= 0)
            {
                var target = _chars[idx];
                if (target.Modifier == 2)
                {
                    target.Modifier = 0;
                    AppendLiteral(ch);
                    _lockedRaw = true;
                    return true;
                }
                target.Modifier = 2;
                ReapplyTonePosition(settings.ModernTonePlacement);
                return true;
            }
            return false;
        }

        if (ch == '9')
        {
            int dIdx = FindFirstChar('d');
            if (dIdx == 0)
            {
                var target = _chars[0];
                if (target.Modifier == 4)
                {
                    target.Modifier = 0;
                    AppendLiteral(ch);
                    _lockedRaw = true;
                    return true;
                }
                target.Modifier = 4;
                return true;
            }
            return false;
        }

        return false;
    }

    private bool ApplyHornOrBreve(char literalKey, bool allowStandaloneW, bool modernTone)
    {
        if (_chars.Count > 0 && _chars[^1].CreatedByStandaloneW && _chars[^1].BaseChar == 'u' && _chars[^1].Modifier == 3)
        {
            bool wasUpper = _chars[^1].IsUpper;
            _chars.RemoveAt(_chars.Count - 1);
            _chars.Add(new SyllableChar { BaseChar = 'w', IsUpper = wasUpper });
            _lockedRaw = true;
            return true;
        }

        int uoIndex = FindUoPairIndex();
        if (uoIndex >= 0)
        {
            bool isQu = uoIndex > 0 && _chars[uoIndex - 1].BaseChar == 'q';
            if (!isQu)
            {
                var uChar = _chars[uoIndex];
                var oChar = _chars[uoIndex + 1];
                if (uChar.Modifier == 3 && oChar.Modifier == 3)
                {
                    uChar.Modifier = 0;
                    oChar.Modifier = 0;
                    AppendLiteral(literalKey);
                    _lockedRaw = true;
                    return true;
                }
                uChar.Modifier = 3;
                oChar.Modifier = 3;
                ReapplyTonePosition(modernTone);
                return true;
            }
        }

        int oaIndex = FindPairIndex('o', 'a');
        if (oaIndex >= 0)
        {
            var aChar = _chars[oaIndex + 1];
            if (aChar.Modifier == 2)
            {
                aChar.Modifier = 0;
                AppendLiteral(literalKey);
                _lockedRaw = true;
                return true;
            }
            aChar.Modifier = 2;
            ReapplyTonePosition(modernTone);
            return true;
        }

        for (int i = _chars.Count - 1; i >= 0; i--)
        {
            var c = _chars[i];
            if (c.BaseChar == 'u' && i > 0 && _chars[i - 1].BaseChar == 'q' && i + 1 < _chars.Count && _chars[i + 1].IsVowel)
                continue;

            if (c.BaseChar is 'a' or 'o' or 'u')
            {
                int desiredMod = c.BaseChar == 'a' ? 2 : 3;
                if (c.Modifier == desiredMod)
                {
                    c.Modifier = 0;
                    AppendLiteral(literalKey);
                    _lockedRaw = true;
                    return true;
                }
                c.Modifier = desiredMod;
                ReapplyTonePosition(modernTone);
                return true;
            }
        }

        if (allowStandaloneW)
        {
            _chars.Add(new SyllableChar
            {
                BaseChar = 'u',
                IsUpper = char.IsUpper(literalKey),
                Modifier = 3,
                CreatedByStandaloneW = true
            });
            ReapplyTonePosition(modernTone);
            return true;
        }

        return false;
    }

    private bool ApplyHornOnly(char literalKey, bool modernTone)
    {
        int uoIndex = FindUoPairIndex();
        if (uoIndex >= 0 && !(uoIndex > 0 && _chars[uoIndex - 1].BaseChar == 'q'))
        {
            var uChar = _chars[uoIndex];
            var oChar = _chars[uoIndex + 1];
            if (uChar.Modifier == 3 && oChar.Modifier == 3)
            {
                uChar.Modifier = 0;
                oChar.Modifier = 0;
                AppendLiteral(literalKey);
                _lockedRaw = true;
                return true;
            }
            uChar.Modifier = 3;
            oChar.Modifier = 3;
            ReapplyTonePosition(modernTone);
            return true;
        }

        for (int i = _chars.Count - 1; i >= 0; i--)
        {
            var c = _chars[i];
            if (c.BaseChar == 'u' && i > 0 && _chars[i - 1].BaseChar == 'q' && i + 1 < _chars.Count && _chars[i + 1].IsVowel)
                continue;

            if (c.BaseChar is 'o' or 'u')
            {
                if (c.Modifier == 3)
                {
                    c.Modifier = 0;
                    AppendLiteral(literalKey);
                    _lockedRaw = true;
                    return true;
                }
                c.Modifier = 3;
                ReapplyTonePosition(modernTone);
                return true;
            }
        }

        return false;
    }

    private bool ApplyTone(int newTone, char literalKey, bool modernTone)
    {
        int existingTone = GetCurrentTone();
        if (newTone == -1)
        {
            if (existingTone == 0)
                return false;
            ClearAllTones();
            return true;
        }

        if (existingTone == newTone)
        {
            ClearAllTones();
            AppendLiteral(literalKey);
            _lockedRaw = true;
            return true;
        }

        ClearAllTones();
        int targetIndex = FindToneTargetIndex(modernTone);
        if (targetIndex < 0)
            return false;

        _chars[targetIndex].Tone = newTone;
        return true;
    }

    private void ReapplyTonePosition(bool modernTone)
    {
        int tone = GetCurrentTone();
        if (tone == 0)
            return;

        ClearAllTones();
        int idx = FindToneTargetIndex(modernTone);
        if (idx >= 0)
            _chars[idx].Tone = tone;
    }

    private int FindToneTargetIndex(bool modernTone)
    {
        List<int> vowels = [];
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].IsVowel)
                vowels.Add(i);
        }

        if (vowels.Count == 0)
            return -1;

        if (vowels.Count >= 2)
        {
            int first = vowels[0];
            if (_chars[first].BaseChar == 'u' && first > 0 && _chars[first - 1].BaseChar == 'q')
                vowels.RemoveAt(0);
            else if (_chars[first].BaseChar == 'i' && first > 0 && _chars[first - 1].BaseChar == 'g')
                vowels.RemoveAt(0);
        }

        if (vowels.Count == 1)
            return vowels[0];

        int modifiedIdx = -1;
        foreach (int idx in vowels)
        {
            if (_chars[idx].Modifier is 1 or 2 or 3)
                modifiedIdx = idx;
        }
        if (modifiedIdx >= 0)
            return modifiedIdx;

        if (vowels.Count >= 3)
            return vowels[1];

        int v0 = vowels[0];
        int v1 = vowels[1];
        bool hasCoda = v1 < _chars.Count - 1;
        if (hasCoda)
            return v1;

        char c0 = _chars[v0].BaseChar;
        char c1 = _chars[v1].BaseChar;

        if ((c0 == 'o' && c1 is 'a' or 'e') || (c0 == 'u' && c1 == 'y'))
            return modernTone ? v1 : v0;

        return v0;
    }

    public bool IsValidVietnameseSyllable()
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
            return false;

        for (int i = firstVowel; i <= lastVowel; i++)
        {
            if (!_chars[i].IsVowel)
                return false;
        }

        int vowelCount = lastVowel - firstVowel + 1;
        if (vowelCount > 3)
            return false;

        int nucleusStart = firstVowel;
        if (vowelCount >= 2)
        {
            if (_chars[firstVowel].BaseChar == 'u' && firstVowel == 1 && _chars[0].BaseChar == 'q')
                nucleusStart = firstVowel + 1;
            else if (_chars[firstVowel].BaseChar == 'i' && firstVowel == 1 && _chars[0].BaseChar == 'g')
                nucleusStart = firstVowel + 1;
        }

        var onsetSb = new StringBuilder();
        for (int i = 0; i < nucleusStart; i++)
        {
            if (_chars[i].BaseChar == 'd' && _chars[i].Modifier == 4)
                onsetSb.Append('đ');
            else
                onsetSb.Append(_chars[i].BaseChar);
        }
        if (!ValidOnsets.Contains(onsetSb.ToString()))
            return false;

        var codaSb = new StringBuilder();
        for (int i = lastVowel + 1; i < _chars.Count; i++)
            codaSb.Append(_chars[i].BaseChar);
        string coda = codaSb.ToString();
        if (!ValidCodas.Contains(coda))
            return false;

        if (StopCodas.Contains(coda))
        {
            int tone = GetCurrentTone();
            if (tone is not (1 or 5))
                return false;
        }

        if (_chars.Any(c => c.BaseChar is 'f' or 'j' or 'w' or 'z'))
            return false;

        return true;
    }

    private void AppendLiteral(char ch)
    {
        _chars.Add(new SyllableChar
        {
            BaseChar = char.ToLowerInvariant(ch),
            IsUpper = char.IsUpper(ch)
        });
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
        int lcp = 0;
        int max = Math.Min(before.Length, after.Length);
        while (lcp < max && before[lcp] == after[lcp])
            lcp++;

        int backspaces = before.Length - lcp;
        string suffix = after[lcp..];
        return KeyStrokeResult.Replace(backspaces, suffix);
    }

    private static string Render(List<SyllableChar> chars)
    {
        var sb = new StringBuilder(chars.Count);
        foreach (var c in chars)
        {
            char rendered;
            if (c.BaseChar == 'd' && c.Modifier == 4)
            {
                rendered = c.IsUpper ? 'Đ' : 'đ';
            }
            else if (VowelMap.TryGetValue((c.BaseChar, c.Modifier), out string? table))
            {
                rendered = table[c.Tone];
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

    private bool HasAnyVowel() => _chars.Any(c => c.IsVowel);
    private bool HasAnyTone() => _chars.Any(c => c.Tone != 0);
    private int GetCurrentTone() => _chars.FirstOrDefault(c => c.Tone != 0)?.Tone ?? 0;

    private void ClearAllTones()
    {
        foreach (var c in _chars)
            c.Tone = 0;
    }

    private int FindFirstChar(char lowerBase)
    {
        for (int i = 0; i < _chars.Count; i++)
        {
            if (_chars[i].BaseChar == lowerBase)
                return i;
        }
        return -1;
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

    private int FindUoPairIndex() => FindPairIndex('u', 'o');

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
