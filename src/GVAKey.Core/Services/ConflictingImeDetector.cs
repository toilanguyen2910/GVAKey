using System.Diagnostics;

namespace GVAKey.Core.Services;

/// <summary>
/// Detects other Vietnamese keyboard-hook IME utilities (such as EVKey or UniKey) running
/// alongside GVAKey so the UI can surface a non-intrusive warning before dual-hook conflicts occur.
/// </summary>
public static class ConflictingImeDetector
{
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

    public static string FormatBannerMessage(IReadOnlyList<string> detectedNames)
    {
        if (detectedNames is null || detectedNames.Count == 0)
            return string.Empty;

        string list = string.Join(", ", detectedNames);
        return $"Đang phát hiện {list} chạy song song — có thể gây xung đột gõ tiếng Việt ở chế độ DE hoặc nhảy chữ. Hãy thoát {list} ở khay hệ thống khi dùng GVAKey.";
    }

    private static bool IsMatch(string processName, string prefix)
    {
        if (!processName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return processName.Length == prefix.Length
            || AllowedSuffixes.Contains(processName[prefix.Length..]);
    }
}
