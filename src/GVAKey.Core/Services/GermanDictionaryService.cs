using System.Reflection;
using System.Text;
using System.Text.Json;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

public sealed class GermanDictionaryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly List<GermanDictEntry> _entries;
    private readonly Dictionary<string, GermanDictEntry> _exactMap;
    private readonly Dictionary<string, List<GermanDictEntry>> _asciiMap;

    public int Count => _entries.Count;

    public GermanDictionaryService(IEnumerable<GermanDictEntry>? entries = null)
    {
        _entries = entries is not null
            ? [.. entries]
            : LoadEmbeddedEntries();

        _exactMap = new Dictionary<string, GermanDictEntry>(StringComparer.OrdinalIgnoreCase);
        _asciiMap = new Dictionary<string, List<GermanDictEntry>>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in _entries)
        {
            _exactMap.TryAdd(entry.Word, entry);

            string folded = NormalizeAscii(entry.Word);
            if (!_asciiMap.TryGetValue(folded, out var list))
            {
                list = [];
                _asciiMap[folded] = list;
            }
            list.Add(entry);

            string stripped = StripDiacritics(entry.Word);
            if (!string.Equals(stripped, folded, StringComparison.OrdinalIgnoreCase))
            {
                if (!_asciiMap.TryGetValue(stripped, out var stripList))
                {
                    stripList = [];
                    _asciiMap[stripped] = stripList;
                }
                if (!stripList.Contains(entry))
                    stripList.Add(entry);
            }
        }
    }

    public IReadOnlyList<GermanDictEntry> Search(string rawQuery, int maxResults = 12)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
            return _entries.Take(maxResults).ToList();

        string cleaned = CleanQuery(rawQuery);
        if (cleaned.Length == 0)
            return [];

        var results = new List<GermanDictEntry>(maxResults);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddEntry(GermanDictEntry e)
        {
            if (results.Count < maxResults && seen.Add($"{e.Article}:{e.Word}"))
                results.Add(e);
        }

        if (_exactMap.TryGetValue(cleaned, out var exact))
            AddEntry(exact);

        string queryAscii = NormalizeAscii(cleaned);
        if (_asciiMap.TryGetValue(queryAscii, out var asciiHits))
        {
            foreach (var hit in asciiHits)
                AddEntry(hit);
        }

        string queryStripped = StripDiacritics(cleaned);
        if (_asciiMap.TryGetValue(queryStripped, out var stripHits))
        {
            foreach (var hit in stripHits)
                AddEntry(hit);
        }

        if (results.Count < maxResults)
        {
            foreach (var entry in _entries)
            {
                if (entry.Word.StartsWith(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    NormalizeAscii(entry.Word).StartsWith(queryAscii, StringComparison.OrdinalIgnoreCase) ||
                    StripDiacritics(entry.Word).StartsWith(queryStripped, StringComparison.OrdinalIgnoreCase))
                {
                    AddEntry(entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        if (results.Count < maxResults)
        {
            foreach (var entry in _entries)
            {
                if (entry.Word.Contains(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    entry.MeaningVi.Contains(cleaned, StringComparison.OrdinalIgnoreCase) ||
                    entry.MeaningEn.Contains(cleaned, StringComparison.OrdinalIgnoreCase))
                {
                    AddEntry(entry);
                    if (results.Count >= maxResults)
                        break;
                }
            }
        }

        return results;
    }

    public static string CleanQuery(string input)
    {
        string trimmed = input.Trim().Trim('.', ',', ';', ':', '!', '?', '"', '\'', '„', '“', '(', ')', '[', ']');
        string lower = trimmed.ToLowerInvariant();
        foreach (string art in new[] { "der ", "die ", "das ", "ein ", "eine ", "den ", "dem ", "des " })
        {
            if (lower.StartsWith(art, StringComparison.Ordinal))
                return trimmed[art.Length..].Trim();
        }
        return trimmed;
    }

    public static string NormalizeAscii(string text)
    {
        var sb = new StringBuilder(text.Length + 4);
        foreach (char c in text.ToLowerInvariant())
        {
            switch (c)
            {
                case 'ä': sb.Append("ae"); break;
                case 'ö': sb.Append("oe"); break;
                case 'ü': sb.Append("ue"); break;
                case 'ß': sb.Append("ss"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    public static string StripDiacritics(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text.ToLowerInvariant())
        {
            switch (c)
            {
                case 'ä': sb.Append('a'); break;
                case 'ö': sb.Append('o'); break;
                case 'ü': sb.Append('u'); break;
                case 'ß': sb.Append('s'); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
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
