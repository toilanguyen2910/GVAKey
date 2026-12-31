using System.Text.Json;
using System.Text.Json.Serialization;

namespace GVAKey.Core.Models;

public enum InputMode
{
    English = 0,
    German = 1,
    Vietnamese = 2
}

public enum GermanLayoutMode
{
    SmartTelex = 0,
    GermanKeymapUsSafe = 1,
    VietTelex = 2
}

public enum VietnameseInputMethod
{
    Telex = 0,
    Vni = 1
}

public enum SwitchHotkeyMode
{
    CtrlShift = 0,
    AltZ = 1,
    CtrlAltG = 2
}

[JsonConverter(typeof(UiLanguageModeJsonConverter))]
public enum UiLanguageMode
{
    Auto = 0,
    English = 1,
    Vietnamese = 2
}

public sealed class UiLanguageModeJsonConverter : JsonConverter<UiLanguageMode>
{
    public override UiLanguageMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return UiLanguageMode.Auto;
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out int num) && Enum.IsDefined((UiLanguageMode)num))
                    return (UiLanguageMode)num;
                return UiLanguageMode.Auto;
            case JsonTokenType.String:
                string raw = (reader.GetString() ?? string.Empty).Trim().ToLowerInvariant();
                if (raw is "en" or "english" || raw.StartsWith("en-", StringComparison.Ordinal))
                    return UiLanguageMode.English;
                if (raw is "vi" or "vietnamese" || raw.StartsWith("vi-", StringComparison.Ordinal))
                    return UiLanguageMode.Vietnamese;
                return UiLanguageMode.Auto;
            default:
                reader.Skip();
                return UiLanguageMode.Auto;
        }
    }

    public override void Write(Utf8JsonWriter writer, UiLanguageMode value, JsonSerializerOptions options)
    {
        string text = value switch
        {
            UiLanguageMode.English => "en",
            UiLanguageMode.Vietnamese => "vi",
            _ => "auto"
        };
        writer.WriteStringValue(text);
    }
}

public readonly record struct KeyStrokeResult(
    bool Handled,
    int Backspaces,
    string OutputText)
{
    public static KeyStrokeResult PassThrough => new(false, 0, string.Empty);

    public static KeyStrokeResult Replace(int backspaces, string outputText) =>
        new(true, backspaces, outputText);
}

public sealed class MacroEntry
{
    public string Trigger { get; set; } = string.Empty;
    public string Replacement { get; set; } = string.Empty;
    public bool CaseSensitive { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class GermanDictEntry
{
    public string Word { get; set; } = string.Empty;
    public string Article { get; set; } = string.Empty;
    public string Plural { get; set; } = string.Empty;
    public string MeaningVi { get; set; } = string.Empty;
    public string MeaningEn { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
    public string Level { get; set; } = "A1";
}

public sealed class GvaSettings
{
    public InputMode ActiveMode { get; set; } = InputMode.German;
    public GermanLayoutMode GermanLayout { get; set; } = GermanLayoutMode.SmartTelex;
    public bool SwapYZInGermanKeymap { get; set; }
    public bool EnableSsToEszett { get; set; }
    public bool EnableRightAltGlobal { get; set; } = true;

    public VietnameseInputMethod VietnameseMethod { get; set; } = VietnameseInputMethod.Telex;
    public bool ModernTonePlacement { get; set; } = true;
    public bool EnableEnglishRestore { get; set; } = true;
    public bool EnableStandaloneW { get; set; } = true;
    public bool EnableBracketsViet { get; set; }

    public bool MacrosEnabled { get; set; } = true;
    public bool MacrosInVietnamese { get; set; } = true;

    public SwitchHotkeyMode SwitchHotkey { get; set; } = SwitchHotkeyMode.CtrlShift;
    public UiLanguageMode UiLanguage { get; set; } = UiLanguageMode.Auto;
    public bool ShowOsdOnSwitch { get; set; } = true;
    public bool PerAppExclusionEnabled { get; set; } = true;
    public bool RunAtStartup { get; set; }
    public bool StartMinimizedToTray { get; set; }
    public bool AutoCheckUpdates { get; set; } = true;
    public bool DismissedImeConflictWarning { get; set; }
    public bool EnableNewYear2027Effect { get; set; } = true;
    public bool HasSeenNewYear2027Intro { get; set; }

    public string SelectedWallpaper { get; set; } = "01-braun-studio";
    public string CustomWallpaperPath { get; set; } = string.Empty;
    public double WallpaperScrimOpacity { get; set; } = 0.78;
    public double WallpaperBlurRadius { get; set; } = 4.0;

    public List<string> ExcludedApps { get; set; } =
    [
        "Code.exe",
        "WindowsTerminal.exe",
        "cmd.exe",
        "powershell.exe",
        "pwsh.exe",
        "devenv.exe"
    ];

    public List<MacroEntry> Macros { get; set; } = CreateDefaultMacros();

    public static List<MacroEntry> CreateDefaultMacros() =>
    [
        new() { Trigger = "mfg", Replacement = "Mit freundlichen Grüßen", CaseSensitive = false, Enabled = true },
        new() { Trigger = "lg", Replacement = "Liebe Grüße", CaseSensitive = false, Enabled = true },
        new() { Trigger = "zB", Replacement = "zum Beispiel", CaseSensitive = false, Enabled = true },
        new() { Trigger = "dh", Replacement = "das heißt", CaseSensitive = false, Enabled = true },
        new() { Trigger = "vdiv", Replacement = "Vielen Dank im Voraus", CaseSensitive = false, Enabled = true },
        new() { Trigger = "ggf", Replacement = "gegebenenfalls", CaseSensitive = false, Enabled = true },
        new() { Trigger = "bzw", Replacement = "beziehungsweise", CaseSensitive = false, Enabled = true },
        new() { Trigger = "usw", Replacement = "und so weiter", CaseSensitive = false, Enabled = true }
    ];
}
