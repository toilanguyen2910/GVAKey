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
                return new GvaSettings();

            loaded.ExcludedApps ??= [];
            loaded.Macros ??= GvaSettings.CreateDefaultMacros();
            loaded.WallpaperScrimOpacity = Math.Clamp(loaded.WallpaperScrimOpacity, 0.30, 0.95);
            loaded.WallpaperBlurRadius = Math.Clamp(loaded.WallpaperBlurRadius, 0.0, 24.0);
            return loaded;
        }
        catch
        {
            return new GvaSettings();
        }
    }

    public static void Save(GvaSettings settings, string? customPath = null)
    {
        string path = customPath ?? GetSettingsPath();
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }
}
