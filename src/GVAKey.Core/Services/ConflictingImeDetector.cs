using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GVAKey.Core.Services;

/// <summary>
/// Detects competing Vietnamese keyboard-hook IME utilities (EVKey, UniKey, etc.) and active
/// Windows German/Vietnamese keyboard layouts so the UI can surface a non-intrusive warning.
/// </summary>
public static class ConflictingImeDetector
{
    public const int GermanGermanyLangId = 0x0407;
    public const int VietnameseLangId = 0x042A;

    private static readonly (string ProcessPrefix, string DisplayName)[] KnownImes =
    [
        ("evkey", "EVKey"),
        ("unikey", "UniKey"),
        ("gotiengviet", "GoTiengViet"),
        ("openkey", "OpenKey"),
        ("vietkey", "VietKey")
    ];

    private static readonly HashSet<string> AllowedSuffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "nt", "32", "64", "2000", "x64", "x86", "-64", "_64"
    };

    public static IReadOnlyList<string> FindConflictingNames(IEnumerable<string?> processNames)
    {
        if (processNames is null)
            return [];

        var detected = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string? rawName in processNames)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                continue;

            string name = rawName.Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name = name[..^4];

            foreach (var (prefix, display) in KnownImes)
            {
                if (IsMatch(name, prefix) && seen.Add(display))
                {
                    detected.Add(display);
                    break;
                }
            }
        }

        return detected;
    }

    public static IReadOnlyList<string> DetectRunning()
    {
        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return [];
        }

        var names = new List<string>(processes.Length);
        foreach (var proc in processes)
        {
            try
            {
                names.Add(proc.ProcessName);
            }
            catch
            {
            }
            finally
            {
                proc.Dispose();
            }
        }

        return FindConflictingNames(names);
    }

    /// <summary>
    /// Classifies a Windows HKL (keyboard layout handle) by its low-word LANGID.
    /// Returns a readable warning label for German QWERTZ locales (0x0407, 0x0807, 0x0C07, 0x1007, 0x1407)
    /// or Vietnamese (0x042A), or null otherwise.
    /// </summary>
    public static string? GetConflictingLayoutName(int langId, bool english = false)
    {
        int low = langId & 0xFFFF;
        if (english)
        {
            return low switch
            {
                GermanGermanyLangId or 0x0807 or 0x0C07 or 0x1007 or 0x1407
                    => $"Windows German keyboard (QWERTZ, 0x{low:X4})",
                VietnameseLangId => "Windows Vietnamese keyboard (0x042A)",
                _ => null
            };
        }

        return low switch
        {
            GermanGermanyLangId or 0x0807 or 0x0C07 or 0x1007 or 0x1407
                => $"bàn phím Windows German (QWERTZ, 0x{low:X4})",
            VietnameseLangId => "bàn phím Windows Vietnamese (0x042A)",
            _ => null
        };
    }

    public static int GetActiveWindowsLangId()
    {
        if (!OperatingSystem.IsWindows())
            return 0;

        try
        {
            IntPtr hwnd = GetForegroundWindow();
            // No foreground window: calling GetKeyboardLayout(0) would return our own
            // thread's layout and produce a false conflict warning, so report unknown.
            if (hwnd == IntPtr.Zero)
                return 0;

            uint threadId = GetWindowThreadProcessId(hwnd, out _);
            if (threadId == 0)
                return 0;

            IntPtr hkl = GetKeyboardLayout(threadId);
            return unchecked((int)(hkl.ToInt64() & 0xFFFF));
        }
        catch
        {
            return 0;
        }
    }

    public static string FormatBannerMessage(
        IReadOnlyList<string> detectedImes,
        string? conflictingLayoutName = null,
        bool english = false)
    {
        bool hasImes = detectedImes is { Count: > 0 };
        bool hasLayout = !string.IsNullOrWhiteSpace(conflictingLayoutName);

        if (!hasImes && !hasLayout)
            return string.Empty;

        var parts = new List<string>(2);
        if (hasImes)
        {
            string list = string.Join(", ", detectedImes);
            parts.Add(english
                ? $"{list} is running alongside GVAKey — this may cause conflicting diacritics or dropped letters (exit {list} from the system tray)"
                : $"Đang phát hiện {list} chạy song song cùng GVAKey — có thể gây xung đột gõ tiếng Việt ở chế độ DE hoặc nhảy chữ (hãy thoát {list} ở khay hệ thống)");
        }

        if (hasLayout)
        {
            parts.Add(english
                ? $"Windows is using {conflictingLayoutName} — switch to English (US) with Win + Space to avoid duplicate accents or swapped Y/Z keys"
                : $"Windows đang bật {conflictingLayoutName} — nên chuyển về English (US) bằng Win + Space để tránh gõ lặp dấu hoặc đảo phím Y/Z");
        }

        return string.Join(". ", parts) + ".";
    }

    private static bool IsMatch(string processName, string prefix)
    {
        if (!processName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return processName.Length == prefix.Length
            || AllowedSuffixes.Contains(processName[prefix.Length..]);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);
}
