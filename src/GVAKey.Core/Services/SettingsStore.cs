using System.Text.Json;
using GVAKey.Core.Models;

namespace GVAKey.Core.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string GetSettingsPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string portableFlag = Path.Combine(baseDir, "portable.flag");
        if (File.Exists(portableFlag))
            return Path.Combine(baseDir, "settings.json");

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string folder = Path.Combine(appData, "GVAKey");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "settings.json");
    }

    public static GvaSettings Load(string? customPath = null)
    {
        string path = customPath ?? GetSettingsPath();
        if (!File.Exists(path))
            return new GvaSettings();

        try
        {
            string json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<GvaSettings>(json, JsonOptions);
            if (loaded is null)
            {
                TryBackupCorruptFile(path);
                return new GvaSettings();
            }

            return Sanitize(loaded);
        }
        catch (JsonException)
        {
            TryBackupCorruptFile(path);
            return new GvaSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return new GvaSettings();
        }
    }

    public static bool TrySave(GvaSettings settings, string? customPath = null)
    {
        if (settings is null)
            return false;

        string? tmpPath = null;
        try
        {
            string path = customPath ?? GetSettingsPath();
            if (string.IsNullOrWhiteSpace(path) || Directory.Exists(path))
                return false;

            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            if (tmpPath is not null)
            {
                try
                {
                    if (File.Exists(tmpPath))
                        File.Delete(tmpPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return false;
        }
    }

    public static void Save(GvaSettings settings, string? customPath = null)
    {
        _ = TrySave(settings, customPath);
    }

    private static GvaSettings Sanitize(GvaSettings loaded)
    {
        if (!Enum.IsDefined(loaded.ActiveMode))
            loaded.ActiveMode = InputMode.German;
        if (!Enum.IsDefined(loaded.GermanLayout))
            loaded.GermanLayout = GermanLayoutMode.SmartTelex;
        if (!Enum.IsDefined(loaded.VietnameseMethod))
            loaded.VietnameseMethod = VietnameseInputMethod.Telex;
        if (!Enum.IsDefined(loaded.SwitchHotkey))
            loaded.SwitchHotkey = SwitchHotkeyMode.CtrlShift;
        if (!Enum.IsDefined(loaded.UiLanguage))
            loaded.UiLanguage = UiLanguageMode.Auto;

        if (string.IsNullOrWhiteSpace(loaded.SelectedWallpaper))
            loaded.SelectedWallpaper = "01-braun-studio";
        loaded.CustomWallpaperPath ??= string.Empty;

        loaded.WallpaperScrimOpacity = double.IsFinite(loaded.WallpaperScrimOpacity)
            ? Math.Clamp(loaded.WallpaperScrimOpacity, 0.30, 0.95)
            : 0.78;
        loaded.WallpaperBlurRadius = double.IsFinite(loaded.WallpaperBlurRadius)
            ? Math.Clamp(loaded.WallpaperBlurRadius, 0.0, 24.0)
            : 4.0;

        loaded.ExcludedApps = loaded.ExcludedApps is null
            ? []
            : loaded.ExcludedApps
                .Where(app => !string.IsNullOrWhiteSpace(app))
                .Select(app => app.Trim())
                .ToList();

        if (loaded.Macros is null)
        {
            loaded.Macros = GvaSettings.CreateDefaultMacros();
        }
        else
        {
            loaded.Macros = loaded.Macros
                .Where(m => m is not null && !string.IsNullOrWhiteSpace(m.Trigger))
                .Select(m =>
                {
                    m.Replacement ??= string.Empty;
                    return m;
                })
                .ToList();
        }

        return loaded;
    }

    private static void TryBackupCorruptFile(string path)
    {
        try
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
        }
    }
}
