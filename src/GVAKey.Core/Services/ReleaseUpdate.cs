using System.Text.Json;

namespace GVAKey.Core.Services;

public static class UpdateVersion
{
    public static Version Normalize(Version version) =>
        new(Math.Max(version.Major, 0), Math.Max(version.Minor, 0), Math.Max(version.Build, 0));

    public static bool TryParseTag(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
            text = text[1..];
        int dash = text.IndexOf('-');
        if (dash >= 0)
            text = text[..dash];

        if (!Version.TryParse(text, out Version? parsed))
            return false;

        version = Normalize(parsed);
        return true;
    }

    public static bool IsNewer(string? latestTag, Version current)
    {
        if (!TryParseTag(latestTag, out Version latest))
            return false;
        return latest > Normalize(current);
    }

    public static string Format(Version version) =>
        $"{Math.Max(version.Major, 0)}.{Math.Max(version.Minor, 0)}.{Math.Max(version.Build, 0)}";
}

public sealed record ReleaseAsset(string Name, string DownloadUrl, long Size);

public sealed record ReleaseInfo(
    string Tag,
    string VersionText,
    string ReleaseUrl,
    IReadOnlyDictionary<string, ReleaseAsset> Assets)
{
    public ReleaseAsset? FindAsset(string name) =>
        Assets.TryGetValue(name, out ReleaseAsset? asset) ? asset : null;
}

public static class GitHubReleaseParser
{
    public const string PortableAssetName = "GVAKey-win-x64-portable.exe";
    public const string StandaloneAssetName = "GVAKey-win-x64-standalone.exe";
    public const string ChecksumsAssetName = "SHA256SUMS.txt";

    public static ReleaseInfo? ParseLatestRelease(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            JsonElement root = doc.RootElement;
            string tag = ReadString(root, "tag_name");
            if (!UpdateVersion.TryParseTag(tag, out Version version))
                return null;

            string releaseUrl = ReadString(root, "html_url");
            if (!IsSafeHttpsUrl(releaseUrl))
                releaseUrl = string.Empty;

            var assets = new Dictionary<string, ReleaseAsset>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("assets", out JsonElement assetsElement) &&
                assetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in assetsElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                        continue;

                    string name = ReadString(item, "name");
                    string url = ReadString(item, "browser_download_url");
                    if (name.Length == 0 || !IsSafeHttpsUrl(url))
                        continue;

                    long size = 0;
                    if (item.TryGetProperty("size", out JsonElement sizeElement) &&
                        sizeElement.TryGetInt64(out long parsedSize) &&
                        parsedSize > 0)
                    {
                        size = parsedSize;
                    }

                    assets[name] = new ReleaseAsset(name, url, size);
                }
            }

            return new ReleaseInfo(tag, UpdateVersion.Format(version), releaseUrl, assets);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IReadOnlyDictionary<string, string> ParseChecksums(string? text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
            return result;

        foreach (string rawLine in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = rawLine.Trim().Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0].Length != 64 || !IsHex(parts[0]))
                continue;

            string name = parts[^1].TrimStart('*');
            if (name.Length > 0)
                result[name] = parts[0].ToUpperInvariant();
        }

        return result;
    }

    private static bool IsHex(string text)
    {
        foreach (char c in text)
        {
            bool isHex = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!isHex)
                return false;
        }
        return true;
    }

    public static bool IsSafeHttpsUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) &&
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private static string ReadString(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
}
