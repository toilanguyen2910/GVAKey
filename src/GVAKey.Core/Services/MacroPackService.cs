using System.Text.Json;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

public sealed class MacroPack
{
    public int SchemaVersion { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<MacroEntry> Macros { get; set; } = [];
}

public sealed record MacroPackImportResult(
    string PackName,
    IReadOnlyList<MacroEntry> Macros,
    int AddedCount,
    int DuplicateCount);

public static class MacroPackService
{
    public const int MaxJsonCharacters = 1_000_000;
    public const int MaxMacros = 500;
    private const int MaxTriggerLength = 64;
    private const int MaxReplacementLength = 2_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static bool IsValidTrigger(string? trigger) =>
        !string.IsNullOrEmpty(trigger) &&
        trigger.Length <= MaxTriggerLength &&
        trigger.All(char.IsAsciiLetter);

    public static MacroPackImportResult Import(string json, IEnumerable<MacroEntry>? existingMacros)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaxJsonCharacters)
            throw new InvalidDataException($"Macro pack exceeds {MaxJsonCharacters} characters.");

        MacroPack pack;
        try
        {
            pack = JsonSerializer.Deserialize<MacroPack>(json, JsonOptions)
                ?? throw new InvalidDataException("Macro pack is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Macro pack is not valid JSON.", ex);
        }

        if (pack.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported macro pack schema version: {pack.SchemaVersion}.");
        if (string.IsNullOrWhiteSpace(pack.Name))
            throw new InvalidDataException("Macro pack must have a name.");
        if (pack.Macros is null || pack.Macros.Count == 0 || pack.Macros.Count > MaxMacros)
            throw new InvalidDataException($"Macro pack must contain between 1 and {MaxMacros} macros.");

        var merged = existingMacros?.Where(m => m is not null).ToList() ?? [];
        var triggers = new HashSet<string>(
            merged.Select(m => m.Trigger ?? string.Empty),
            StringComparer.OrdinalIgnoreCase);
        int added = 0;
        int duplicates = 0;

        foreach (var macro in pack.Macros)
        {
            if (macro is null || !IsValidTrigger(macro.Trigger))
            {
                throw new InvalidDataException("Each macro must have a 1-64 character ASCII letter trigger (A-Z, a-z).");
            }

            if (string.IsNullOrWhiteSpace(macro.Replacement) ||
                macro.Replacement.Length > MaxReplacementLength)
            {
                throw new InvalidDataException("Each macro must have a non-empty replacement of at most 2,000 characters.");
            }

            string trigger = macro.Trigger.Trim();
            if (!triggers.Add(trigger))
            {
                duplicates++;
                continue;
            }

            merged.Add(new MacroEntry
            {
                Trigger = trigger,
                Replacement = macro.Replacement,
                CaseSensitive = macro.CaseSensitive,
                Enabled = macro.Enabled
            });
            added++;
        }

        return new MacroPackImportResult(pack.Name.Trim(), merged, added, duplicates);
    }
}
