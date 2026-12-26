using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

public sealed class GermanDictionaryService
{
    private sealed record IndexedEntry(
        GermanDictEntry Entry,
        string WordAscii,
        string WordStripped,
        string PluralClean,
        string PluralAscii,
        string PluralStripped,
        string MeaningViStripped,
        string MeaningEnLower);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] ArticlePrefixes =
    [
        "der ", "die ", "das ", "ein ", "eine ", "den ", "dem ", "des "
    ];

    private readonly List<IndexedEntry> _indexed;
    private readonly Dictionary<string, GermanDictEntry> _exactMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _asciiMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _pluralMap;

    public int Count => _indexed.Count;

    public GermanDictionaryService(IEnumerable<GermanDictEntry>? entries = null)
    {
        var source = entries ?? LoadEmbeddedEntries();

        _indexed = [];
        _exactMap = new Dictionary<string, GermanDictEntry>(StringComparer.OrdinalIgnoreCase);
        _asciiMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);
        _pluralMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in source)
        {
            if (raw is null || string.IsNullOrWhiteSpace(raw.Word))
                continue;

            raw.Article ??= string.Empty;
            raw.Plural ??= string.Empty;
            raw.MeaningVi ??= string.Empty;
            raw.MeaningEn ??= string.Empty;
            raw.Example ??= string.Empty;
            raw.Level ??= "A1";

            string wordAscii = NormalizeAscii(raw.Word);
            string wordStripped = StripDiacritics(raw.Word);

            string pluralClean = string.IsNullOrWhiteSpace(raw.Plural) || raw.Plural.Trim() == "-"
                ? string.Empty
                : CleanQuery(raw.Plural);
            string pluralAscii = pluralClean.Length > 0 ? NormalizeAscii(pluralClean) : string.Empty;
            string pluralStripped = pluralClean.Length > 0 ? StripDiacritics(pluralClean) : string.Empty;

            var item = new IndexedEntry(
                raw,
                wordAscii,
                wordStripped,
                pluralClean,
                pluralAscii,
                pluralStripped,
                StripDiacritics(raw.MeaningVi),
                raw.MeaningEn.ToLowerInvariant());

            _indexed.Add(item);
            _exactMap.TryAdd(raw.Word, raw);

            AddToIndex(_asciiMap, wordAscii, raw);
            if (!string.Equals(wordStripped, wordAscii, StringComparison.OrdinalIgnoreCase))
                AddToIndex(_asciiMap, wordStripped, raw);

            if (pluralClean.Length > 0)
            {
                AddToIndex(_pluralMap, pluralClean, raw);
                AddToIndex(_pluralMap, pluralAscii, raw);
                AddToIndex(_pluralMap, pluralStripped, raw);
            }
        }
    }

    public IReadOnlyList<GermanDictEntry> Search(string rawQuery, int maxResults = 12)
    {
        if (maxResults <= 0)
            return [];

        if (string.IsNullOrWhiteSpace(rawQuery))
            return _indexed.Take(maxResults).Select(i => i.Entry).ToList();

        string cleaned = CleanQuery(rawQuery);
        if (cleaned.Length == 0)
            return [];

        var results = new List<GermanDictEntry>(Math.Min(maxResults, _indexed.Count));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddEntry(GermanDictEntry e)
        {
            if (results.Count < maxResults && seen.Add($"{e.Article}:{e.Word}"))
                results.Add(e);
        }

        void AddFromMap(Dictionary<string, List<GermanDictEntry>> map, string key)
        {
            if (results.Count < maxResults && key.Length > 0 && map.TryGetValue(key, out var hits))
            {
                foreach (var hit in hits)
                    AddEntry(hit);
            }
        }

        string queryAscii = NormalizeAscii(cleaned);
        string querySzFolded = FoldSmartTelexSz(queryAscii);
        string queryStripped = StripDiacritics(cleaned);
        string queryStrippedSz = FoldSmartTelexSz(queryStripped);

        // Tier 1: Exact singular word match
        if (_exactMap.TryGetValue(cleaned, out var exact))
            AddEntry(exact);

        // Tier 2: Ascii / Smart-Telex sz / diacritic-stripped exact word match
        AddFromMap(_asciiMap, queryAscii);
        if (!string.Equals(querySzFolded, queryAscii, StringComparison.Ordinal))
            AddFromMap(_asciiMap, querySzFolded);
        AddFromMap(_asciiMap, queryStripped);
        if (!string.Equals(queryStrippedSz, queryStripped, StringComparison.Ordinal))
            AddFromMap(_asciiMap, queryStrippedSz);

        // Tier 3: Exact plural match (German, ASCII umlaut, sz-folded, stripped)
        AddFromMap(_pluralMap, cleaned);
        AddFromMap(_pluralMap, queryAscii);
        if (!string.Equals(querySzFolded, queryAscii, StringComparison.Ordinal))
            AddFromMap(_pluralMap, querySzFolded);
        AddFromMap(_pluralMap, queryStripped);

        // Tier 4: Word prefix match (always ranked above meaning substrings!)
        if (results.Count < maxResults)
        {
            foreach (var item in _indexed)
            {
                if (item.Entry.Word.StartsWith(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    item.WordAscii.StartsWith(queryAscii, StringComparison.Ordinal) ||
                    item.WordAscii.StartsWith(querySzFolded, StringComparison.Ordinal) ||
                    item.WordStripped.StartsWith(queryStripped, StringComparison.Ordinal))
                {
                    AddEntry(item.Entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        // Tier 5: Plural prefix match
        if (results.Count < maxResults)
        {
            foreach (var item in _indexed)
            {
                if (item.PluralClean.Length > 0 &&
                    (item.PluralClean.StartsWith(cleaned, StringComparison.OrdinalIgnoreCase) ||
                     item.PluralAscii.StartsWith(queryAscii, StringComparison.Ordinal) ||
                     item.PluralAscii.StartsWith(querySzFolded, StringComparison.Ordinal) ||
                     item.PluralStripped.StartsWith(queryStripped, StringComparison.Ordinal)))
                {
                    AddEntry(item.Entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        // Tier 6: Word substring match
        if (results.Count < maxResults)
        {
            foreach (var item in _indexed)
            {
                if (item.Entry.Word.Contains(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    item.WordAscii.Contains(queryAscii, StringComparison.Ordinal) ||
                    item.WordAscii.Contains(querySzFolded, StringComparison.Ordinal) ||
                    item.WordStripped.Contains(queryStripped, StringComparison.Ordinal))
                {
                    AddEntry(item.Entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        // Tier 7: Meaning substring match (Vietnamese exact & diacritic-stripped, plus English)
        if (results.Count < maxResults)
        {
            string queryLower = cleaned.ToLowerInvariant();
            foreach (var item in _indexed)
            {
                if (item.Entry.MeaningVi.Contains(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    item.MeaningViStripped.Contains(queryStripped, StringComparison.Ordinal) ||
                    item.MeaningEnLower.Contains(queryLower, StringComparison.Ordinal))
                {
                    AddEntry(item.Entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        return results;
    }

    public static string CleanQuery(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string trimmed = input.Trim().Trim('.', ',', ';', ':', '!', '?', '"', '\'', '„', '“', '(', ')', '[', ']');
        string lower = trimmed.ToLowerInvariant();
        foreach (string art in ArticlePrefixes)
        {
            if (lower.StartsWith(art, StringComparison.Ordinal))
                return trimmed[art.Length..].Trim();
        }
        return trimmed;
    }

    public static string NormalizeAscii(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length + 4);
        foreach (char c in text.ToLowerInvariant())
        {
            switch (c)
            {
                case 'ä': sb.Append("ae"); break;
                case 'ö': sb.Append("oe"); break;
                case 'ü': sb.Append("ue"); break;
                case 'ß':
                case 'ẞ': sb.Append("ss"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    public static string StripDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        string decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            char lower = char.ToLowerInvariant(c);
            switch (lower)
            {
                case 'đ': sb.Append('d'); break;
                case 'ß':
                case 'ẞ': sb.Append('s'); break;
                default: sb.Append(lower); break;
            }
        }
        return sb.ToString();
    }

    private static string FoldSmartTelexSz(string lowerAscii) =>
        lowerAscii.Contains("sz", StringComparison.Ordinal)
            ? lowerAscii.Replace("sz", "ss", StringComparison.Ordinal)
            : lowerAscii;

    private static void AddToIndex(Dictionary<string, List<GermanDictEntry>> map, string key, GermanDictEntry entry)
    {
        if (string.IsNullOrEmpty(key))
            return;

        if (!map.TryGetValue(key, out var list))
        {
            list = [];
            map[key] = list;
        }
        if (!list.Contains(entry))
            list.Add(entry);
    }

    private static List<GermanDictEntry> LoadEmbeddedEntries()
    {
        var asm = Assembly.GetExecutingAssembly();
        const string resourceName = "GVAKey.Core.Data.german_nouns.json";
        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null)
            return [];

        return JsonSerializer.Deserialize<List<GermanDictEntry>>(stream, JsonOptions) ?? [];
    }
}
