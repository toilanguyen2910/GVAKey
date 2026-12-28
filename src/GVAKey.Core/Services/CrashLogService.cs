using System.Text;

namespace GVAKey.Core.Services;

/// <summary>
/// Writes lightweight, keystroke-free crash entries locally and builds a concise diagnostic
/// summary suitable for pasting into GitHub bug reports.
/// </summary>
public static class CrashLogService
{
    private const int MaxLogBytes = 128 * 1024;
    private const int RetainLogBytes = 64 * 1024;
    private static readonly object LogLock = new();

    public static string GetCrashLogPath()
    {
        string? dir = Path.GetDirectoryName(SettingsStore.GetSettingsPath());
        if (string.IsNullOrWhiteSpace(dir))
            dir = AppContext.BaseDirectory;
        return Path.Combine(dir, "crash.log");
    }

    public static string FormatCrashEntry(string source, Exception? ex, string appVersion)
    {
        var sb = new StringBuilder(512);
        sb.Append('[').Append(DateTimeOffset.UtcNow.ToString("O")).Append("] ");
        sb.Append("v").Append(string.IsNullOrWhiteSpace(appVersion) ? "unknown" : appVersion);
        sb.Append(" | ").Append(string.IsNullOrWhiteSpace(source) ? "Unhandled" : source).AppendLine();
        sb.Append("OS: ").AppendLine(Environment.OSVersion.ToString());
        sb.Append(".NET: ").AppendLine(Environment.Version.ToString());

        if (ex is null)
        {
            sb.AppendLine("Exception: (null)");
        }
        else
        {
            sb.Append("Exception: ").Append(ex.GetType().FullName).Append(": ").AppendLine(ex.Message);
            if (!string.IsNullOrWhiteSpace(ex.StackTrace))
                sb.AppendLine(ex.StackTrace);
        }

        sb.AppendLine("---");
        return sb.ToString();
    }

    public static bool TryLogException(string source, Exception? ex, string appVersion, string? customPath = null)
    {
        try
        {
            string path = customPath ?? GetCrashLogPath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string entry = FormatCrashEntry(source, ex, appVersion);
            lock (LogLock)
            {
                File.AppendAllText(path, entry, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                TrimIfOversized(path);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string ReadRecentCrashTail(int maxChars = 1200, string? customPath = null)
    {
        try
        {
            string path = customPath ?? GetCrashLogPath();
            if (!File.Exists(path) || maxChars <= 0)
                return string.Empty;

            string text = File.ReadAllText(path, Encoding.UTF8);
            if (text.Length <= maxChars)
                return text.Trim();

            int start = text.Length - maxChars;
            // Do not start the tail on a low surrogate (would leave a broken pair).
            if (char.IsLowSurrogate(text[start]))
                start++;
            return "...\n" + text[start..].Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string BuildDiagnosticsReport(
        string appVersion,
        string activeMode,
        string germanLayout,
        string vietnameseMethod,
        bool isAdmin,
        int activeWindowsLangId,
        IReadOnlyList<string> conflictingImes,
        int excludedAppsCount,
        bool autoCheckUpdates,
        string? customCrashLogPath = null)
    {
        var sb = new StringBuilder(640);
        sb.AppendLine("GVAKey Diagnostics (keystroke-free)");
        sb.AppendLine("-----------------------------------");
        sb.Append("Version: v").AppendLine(string.IsNullOrWhiteSpace(appVersion) ? "unknown" : appVersion);
        sb.Append("OS: ").AppendLine(Environment.OSVersion.ToString());
        sb.Append(".NET: ").AppendLine(Environment.Version.ToString());
        sb.Append("Privilege: ").AppendLine(isAdmin ? "Admin" : "Standard");
        sb.Append("Mode: ").Append(activeMode)
            .Append(" | DE: ").Append(germanLayout)
            .Append(" | VI: ").AppendLine(vietnameseMethod);
        sb.Append("Windows Layout LANGID: 0x").AppendLine((activeWindowsLangId & 0xFFFF).ToString("X4"));
        sb.Append("Conflicting IMEs: ").AppendLine(conflictingImes is { Count: > 0 } ? string.Join(", ", conflictingImes) : "none");
        sb.Append("Excluded Apps Count: ").AppendLine(excludedAppsCount.ToString());
        sb.Append("AutoCheckUpdates: ").AppendLine(autoCheckUpdates ? "true" : "false");

        string tail = ReadRecentCrashTail(maxChars: 1200, customPath: customCrashLogPath);
        if (tail.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Recent crash.log:");
            sb.AppendLine(tail);
        }

        return sb.ToString().TrimEnd();
    }

    private static void TrimIfOversized(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length <= MaxLogBytes)
            return;

        byte[] all = File.ReadAllBytes(path);
        int start = Math.Max(0, all.Length - RetainLogBytes);
        // Advance past UTF-8 continuation bytes so the file never starts mid-character.
        while (start < all.Length && (all[start] & 0xC0) == 0x80)
            start++;
        File.WriteAllBytes(path, all[start..]);
    }
}
