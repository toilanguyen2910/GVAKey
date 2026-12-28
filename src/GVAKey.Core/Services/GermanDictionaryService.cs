using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

public sealed class GermanDictionaryService
{
    private readonly record struct IndexedTerm(string Clean, string Ascii, string Stripped)
    {
        public bool IsEmpty => Clean.Length == 0;
    }

    private readonly record struct SearchQuery(
        string Clean,
        string Ascii,
        string SzFolded,
        string Stripped,
        string StrippedSz);

    public sealed record DictionarySearchPage(IReadOnlyList<GermanDictEntry> Entries, int TotalMatches);

    private sealed record IndexedEntry(
        GermanDictEntry Entry,
        IndexedTerm Word,
        IReadOnlyList<IndexedTerm> Plurals,
        IReadOnlyList<IndexedTerm> DativePlurals,
        string MeaningViStripped,
        string MeaningEnLower);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] ArticlePrefixes =
    [
        "der ", "die ", "das ", "den ", "dem ", "des ",
        "einen ", "einem ", "einer ", "eines ", "eine ", "ein ",
        "keinen ", "keinem ", "keiner ", "keines ", "keine ", "kein "
    ];

    private readonly List<IndexedEntry> _indexed;
    private readonly Dictionary<string, GermanDictEntry> _exactMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _asciiMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _pluralMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _dativePluralMap;

    public int Count => _indexed.Count;

    public GermanDictionaryService(IEnumerable<GermanDictEntry>? entries = null)
    {
        var source = entries ?? LoadEmbeddedEntries();

        _indexed = [];
        _exactMap = new Dictionary<string, GermanDictEntry>(StringComparer.OrdinalIgnoreCase);
        _asciiMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);
        _pluralMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);
        _dativePluralMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);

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

            var wordTerm = BuildTerm(raw.Word);
            var (plurals, dativePlurals) = ParsePlurals(raw.Plural);

            _indexed.Add(new IndexedEntry(
                raw,
                wordTerm,
                plurals,
                dativePlurals,
                StripDiacritics(raw.MeaningVi),
                raw.MeaningEn.ToLowerInvariant()));

            _exactMap.TryAdd(raw.Word, raw);
            AddToIndex(_asciiMap, wordTerm.Ascii, raw);
            if (!string.Equals(wordTerm.Stripped, wordTerm.Ascii, StringComparison.OrdinalIgnoreCase))
                AddToIndex(_asciiMap, wordTerm.Stripped, raw);

            foreach (var p in plurals)
                AddTermToIndex(_pluralMap, p, raw);
            foreach (var dp in dativePlurals)
                AddTermToIndex(_dativePluralMap, dp, raw);
        }
    }

    public IReadOnlyList<GermanDictEntry> Search(string rawQuery, int maxResults = 12) =>
        SearchPage(rawQuery, maxResults).Entries;

    /// <summary>
    /// Searches the dictionary and returns the result page and the total number of distinct
    /// matches. The article filter runs before truncation, so entries of other genders can never
    /// push matching entries out of the page. A null or "all" article means no filter.
    /// </summary>
    public DictionarySearchPage SearchPage(string rawQuery, int maxResults = 12, string? article = null)
    {
        if (maxResults <= 0)
            return new DictionarySearchPage([], 0);

        string? articleFilter = article?.Trim();
        if (string.IsNullOrEmpty(articleFilter) ||
            string.Equals(articleFilter, "all", StringComparison.OrdinalIgnoreCase))
        {
            articleFilter = null;
        }

        bool MatchesArticle(GermanDictEntry e) =>
            articleFilter is null ||
            string.Equals(e.Article, articleFilter, StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(rawQuery))
        {
            var page = new List<GermanDictEntry>(Math.Min(maxResults, _indexed.Count));
            int total = 0;
            foreach (var item in _indexed)
            {
                if (!MatchesArticle(item.Entry))
                    continue;
                total++;
                if (page.Count < maxResults)
                    page.Add(item.Entry);
            }
            return new DictionarySearchPage(page, total);
        }

        string cleaned = CleanQuery(rawQuery);
        if (cleaned.Length == 0)
            return new DictionarySearchPage([], 0);

        var results = new List<GermanDictEntry>(Math.Min(maxResults, _indexed.Count));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int totalMatches = 0;

        void AddEntry(GermanDictEntry e)
        {
            if (!MatchesArticle(e))
                return;
            if (!seen.Add($"{e.Article}:{e.Word}"))
                return;
            totalMatches++;
            if (results.Count < maxResults)
                results.Add(e);
        }

        void AddFromMap(Dictionary<string, List<GermanDictEntry>> map, string key)
        {
            if (key.Length > 0 && map.TryGetValue(key, out var hits))
            {
                foreach (var hit in hits)
                    AddEntry(hit);
            }
        }

        void AddAllQueryForms(Dictionary<string, List<GermanDictEntry>> map, in SearchQuery q, bool includeClean)
        {
            if (includeClean)
                AddFromMap(map, q.Clean);
            AddFromMap(map, q.Ascii);
            if (!string.Equals(q.SzFolded, q.Ascii, StringComparison.Ordinal))
                AddFromMap(map, q.SzFolded);
            AddFromMap(map, q.Stripped);
            if (!string.Equals(q.StrippedSz, q.Stripped, StringComparison.Ordinal))
                AddFromMap(map, q.StrippedSz);
        }

        string queryAscii = NormalizeAscii(cleaned);
        string queryStripped = StripDiacritics(cleaned);
        var query = new SearchQuery(
            cleaned,
            queryAscii,
            FoldSmartTelexSz(queryAscii),
            queryStripped,
            FoldSmartTelexSz(queryStripped));

        // Tier 1: Exact singular word match
        if (_exactMap.TryGetValue(cleaned, out var exact))
            AddEntry(exact);

        // Tier 2: Ascii / Smart-Telex sz / diacritic-stripped exact singular word match
        AddAllQueryForms(_asciiMap, query, includeClean: false);

        // Tier 3: Exact plural match (German, ASCII umlaut, Smart-Telex sz, diacritic-stripped)
        AddAllQueryForms(_pluralMap, query, includeClean: true);

        // Tier 3b: Exact German dative plural (-n) match (e.g. Häusern, Büchern, Kindern, Städten)
        AddAllQueryForms(_dativePluralMap, query, includeClean: true);

        // Tier 4: Word prefix match (always ranked above meaning substrings!)
        foreach (var item in _indexed)
        {
            if (MatchesPrefix(item.Word, query))
                AddEntry(item.Entry);
        }

        // Tier 5: Plural prefix match (nominative and dative plural forms)
        foreach (var item in _indexed)
        {
            if (AnyMatchesPrefix(item.Plurals, query) || AnyMatchesPrefix(item.DativePlurals, query))
                AddEntry(item.Entry);
        }

        // Tier 6: Word and plural substring match
        foreach (var item in _indexed)
        {
            if (MatchesSubstring(item.Word, query) ||
                AnyMatchesSubstring(item.Plurals, query) ||
                AnyMatchesSubstring(item.DativePlurals, query))
                AddEntry(item.Entry);
        }

        // Tier 7: Meaning substring match (Vietnamese exact & diacritic-stripped, plus English)
        string queryLower = cleaned.ToLowerInvariant();
        foreach (var item in _indexed)
        {
            if (item.Entry.MeaningVi.Contains(cleaned, StringComparison.OrdinalIgnoreCase) ||
                item.MeaningViStripped.Contains(query.Stripped, StringComparison.Ordinal) ||
                item.MeaningEnLower.Contains(queryLower, StringComparison.Ordinal))
                AddEntry(item.Entry);
        }

        return new DictionarySearchPage(results, totalMatches);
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

    private static IndexedTerm BuildTerm(string clean) =>
        new(clean, NormalizeAscii(clean), StripDiacritics(clean));

    private static (List<IndexedTerm> Plurals, List<IndexedTerm> DativePlurals) ParsePlurals(string rawPlural)
    {
        var plurals = new List<IndexedTerm>();
        var dativePlurals = new List<IndexedTerm>();
        if (string.IsNullOrWhiteSpace(rawPlural) || rawPlural.Trim() == "-")
            return (plurals, dativePlurals);

        foreach (string part in rawPlural.Split(['/', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            string clean = CleanQuery(part);
            if (clean.Length == 0 || clean == "-")
                continue;

            plurals.Add(BuildTerm(clean));

            // German dative plural appends -n unless the plural already ends in -n or -s.
            char lastChar = char.ToLowerInvariant(clean[^1]);
            if (lastChar is not ('n' or 's'))
                dativePlurals.Add(BuildTerm(clean + "n"));
        }

        return (plurals, dativePlurals);
    }

    private static bool AnyMatchesPrefix(IReadOnlyList<IndexedTerm> terms, in SearchQuery q)
    {
        foreach (var term in terms)
        {
            if (MatchesPrefix(term, q))
                return true;
        }
        return false;
    }

    private static bool AnyMatchesSubstring(IReadOnlyList<IndexedTerm> terms, in SearchQuery q)
    {
        foreach (var term in terms)
        {
            if (MatchesSubstring(term, q))
                return true;
        }
        return false;
    }

    private static bool MatchesPrefix(in IndexedTerm term, in SearchQuery q) =>
        !term.IsEmpty && (
            term.Clean.StartsWith(q.Clean, StringComparison.OrdinalIgnoreCase) ||
            term.Ascii.StartsWith(q.Ascii, StringComparison.Ordinal) ||
            term.Ascii.StartsWith(q.SzFolded, StringComparison.Ordinal) ||
            term.Stripped.StartsWith(q.Stripped, StringComparison.Ordinal) ||
            term.Stripped.StartsWith(q.StrippedSz, StringComparison.Ordinal));

    private static bool MatchesSubstring(in IndexedTerm term, in SearchQuery q) =>
        !term.IsEmpty && (
            term.Clean.Contains(q.Clean, StringComparison.OrdinalIgnoreCase) ||
            term.Ascii.Contains(q.Ascii, StringComparison.Ordinal) ||
            term.Ascii.Contains(q.SzFolded, StringComparison.Ordinal) ||
            term.Stripped.Contains(q.Stripped, StringComparison.Ordinal) ||
            term.Stripped.Contains(q.StrippedSz, StringComparison.Ordinal));

    private static string FoldSmartTelexSz(string lowerAscii) =>
        lowerAscii.Contains("sz", StringComparison.Ordinal)
            ? lowerAscii.Replace("sz", "ss", StringComparison.Ordinal)
            : lowerAscii;

    private static void AddTermToIndex(Dictionary<string, List<GermanDictEntry>> map, in IndexedTerm term, GermanDictEntry entry)
    {
        AddToIndex(map, term.Clean, entry);
        AddToIndex(map, term.Ascii, entry);
        AddToIndex(map, term.Stripped, entry);
    }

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
        var entries = LoadEmbeddedResource(asm, "GVAKey.Core.Data.german_nouns.json");
        entries.AddRange(LoadEmbeddedResource(asm, "GVAKey.Core.Data.german_nouns_wiktionary.json"));
        return entries;
    }

    private static List<GermanDictEntry> LoadEmbeddedResource(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            return [];

        return JsonSerializer.Deserialize<List<GermanDictEntry>>(stream, JsonOptions) ?? [];
    }
}
