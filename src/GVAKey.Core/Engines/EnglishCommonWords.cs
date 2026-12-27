using System.Reflection;

namespace GVAKey.Core.Engines;

/// <summary>
/// Curated list of common English words that Vietnamese auto-restore treats as English on a
/// word boundary. It covers words whose raw Telex keystrokes are not valid Vietnamese at all
/// (already restored structurally) plus words whose keystrokes would otherwise turn into
/// Vietnamese diacritics or lose a doubled letter to repeat-key undo (for example
/// "password" -> "pasword", "different" -> "diferent", "error" -> "eror", "as" -> "á").
/// <para>
/// Words that are also very common standalone Vietnamese Telex syllables are deliberately
/// excluded so Vietnamese typing stays stable: "test" (tét), "this" (thí), "six" (sĩ),
/// "there" (thể), "these" (thế), "theme" (thêm), "too" (tô), "thus" (thú), "rest" (rét),
/// "has" (há), "his" (hí), "list" (lít), "bus" (bú), "its" (ít).
/// </para>
/// </summary>
public static class EnglishCommonWords
{
    private const string ResourceName = "GVAKey.Core.Data.english_common_words.txt";

    private static readonly Lazy<HashSet<string>> Words = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    public static int Count => Words.Value.Count;

    public static bool Contains(string? rawWord) =>
        !string.IsNullOrEmpty(rawWord) && Words.Value.Contains(rawWord);

    private static HashSet<string> Load()
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(ResourceName);
        if (stream is null)
            return words;

        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            string word = line.Trim();
            if (word.Length == 0 || word.StartsWith('#'))
                continue;

            words.Add(word);
        }

        return words;
    }
}
