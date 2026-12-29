using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class ReleaseUpdateTests
{
    [Theory]
    [InlineData("v1.1.3", 1, 1, 2, true)]
    [InlineData("v1.1.2", 1, 1, 2, false)]
    [InlineData("v1.1.10", 1, 1, 9, true)]
    [InlineData("1.1.3", 1, 1, 2, true)]
    [InlineData("v1.2", 1, 1, 9, true)]
    [InlineData("v2.0.0", 1, 9, 9, true)]
    [InlineData("v1.1.2-beta.1", 1, 1, 1, true)]
    [InlineData("v1.1.2-beta.1", 1, 1, 2, false)]
    [InlineData("", 1, 1, 2, false)]
    [InlineData("nightly", 1, 1, 2, false)]
    public void IsNewer_ComparesTagsAgainstCurrentVersion(string tag, int major, int minor, int build, bool expected)
    {
        Assert.Equal(expected, UpdateVersion.IsNewer(tag, new Version(major, minor, build, 0)));
    }

    [Fact]
    public void Format_DropsRevisionAndShowsThreeParts()
    {
        Assert.Equal("1.1.2", UpdateVersion.Format(new Version(1, 1, 2, 0)));
        Assert.Equal("2.0.0", UpdateVersion.Format(new Version(2, 0)));
    }

    [Fact]
    public void ParseLatestRelease_ReadsTagUrlAndAssets()
    {
        const string json = """
        {
          "tag_name": "v1.1.3",
          "html_url": "https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.1.3",
          "assets": [
            {
              "name": "GVAKey-win-x64-portable.exe",
              "browser_download_url": "https://github.com/toilanguyen2910/GVAKey/releases/download/v1.1.3/GVAKey-win-x64-portable.exe",
              "size": 1990000
            },
            {
              "name": "GVAKey-win-x64-standalone.exe",
              "browser_download_url": "https://github.com/toilanguyen2910/GVAKey/releases/download/v1.1.3/GVAKey-win-x64-standalone.exe",
              "size": 174000000
            },
            {
              "name": "SHA256SUMS.txt",
              "browser_download_url": "https://github.com/toilanguyen2910/GVAKey/releases/download/v1.1.3/SHA256SUMS.txt",
              "size": 190
            }
          ]
        }
        """;

        var release = GitHubReleaseParser.ParseLatestRelease(json);

        Assert.NotNull(release);
        Assert.Equal("v1.1.3", release!.Tag);
        Assert.Equal("1.1.3", release.VersionText);
        Assert.Equal("https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.1.3", release.ReleaseUrl);
        Assert.Equal(3, release.Assets.Count);
        Assert.Equal(1990000, release.FindAsset(GitHubReleaseParser.PortableAssetName)!.Size);
        Assert.NotNull(release.FindAsset(GitHubReleaseParser.StandaloneAssetName));
        Assert.NotNull(release.FindAsset(GitHubReleaseParser.ChecksumsAssetName));
        Assert.Null(release.FindAsset("missing.txt"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"tag_name\":\"nightly\"}")]
    public void ParseLatestRelease_ReturnsNullForInvalidInput(string? json)
    {
        Assert.Null(GitHubReleaseParser.ParseLatestRelease(json));
    }

    [Fact]
    public void ParseChecksums_ReadsStandardAndStarPrefixedLines()
    {
        const string text =
            "6f60db96cf7e8888f4a8b8a35daf0178c10f1b8dba6585438e167913a2934687  GVAKey-win-x64-portable.exe\r\n" +
            "86B45E2A0620A5CC023AD5797889459A9FAFA460CC59D3626995203EF3EF1C47 *GVAKey-win-x64-standalone.exe\n" +
            "not-a-hash  ignored.exe\n" +
            "ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ  bad.exe\n" +
            "\n";

        var sums = GitHubReleaseParser.ParseChecksums(text);

        Assert.Equal(2, sums.Count);
        Assert.Equal("6F60DB96CF7E8888F4A8B8A35DAF0178C10F1B8DBA6585438E167913A2934687", sums["GVAKey-win-x64-portable.exe"]);
        Assert.Equal("86B45E2A0620A5CC023AD5797889459A9FAFA460CC59D3626995203EF3EF1C47", sums["GVAKey-win-x64-standalone.exe"]);
        Assert.False(sums.ContainsKey("ignored.exe"));
        Assert.False(sums.ContainsKey("bad.exe"));
    }

    [Fact]
    public void ParseLatestRelease_RejectsNonHttpsUrls()
    {
        const string json = """
        {
          "tag_name": "v1.2.0",
          "html_url": "file:///C:/Windows/System32/calc.exe",
          "assets": [
            {
              "name": "GVAKey-win-x64-portable.exe",
              "browser_download_url": "http://example.com/insecure.exe",
              "size": 100
            },
            {
              "name": "GVAKey-win-x64-standalone.exe",
              "browser_download_url": "https://github.com/toilanguyen2910/GVAKey/releases/download/v1.2.0/GVAKey-win-x64-standalone.exe",
              "size": 200
            },
            {
              "name": "SHA256SUMS.txt",
              "browser_download_url": "javascript:alert(1)",
              "size": 50
            }
          ]
        }
        """;

        var release = GitHubReleaseParser.ParseLatestRelease(json);

        Assert.NotNull(release);
        Assert.Equal(string.Empty, release!.ReleaseUrl);
        Assert.Null(release.FindAsset(GitHubReleaseParser.PortableAssetName));
        Assert.Null(release.FindAsset(GitHubReleaseParser.ChecksumsAssetName));
        Assert.NotNull(release.FindAsset(GitHubReleaseParser.StandaloneAssetName));
    }

    [Theory]
    [InlineData("https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.2.0", true)]
    [InlineData("HTTPS://github.com/toilanguyen2910/GVAKey", true)]
    [InlineData("http://github.com/toilanguyen2910/GVAKey", false)]
    [InlineData("file:///C:/test.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSafeHttpsUrl_AllowsOnlyHttpsUrls(string? url, bool expected)
    {
        Assert.Equal(expected, GitHubReleaseParser.IsSafeHttpsUrl(url));
    }

    [Fact]
    public void UpdateApplyScript_UsesParameterizedScriptAndPreservesTrickyPathsAsArguments()
    {
        const string scriptPath = @"C:\Temp\gvakey-update.ps1";
        const string sourcePath = @"C:\Users\Jack’s; $(calc) #\GVAKey.exe.new";
        const string targetPath = @"C:\Users\Jack’s; $(calc) #\GVAKey.exe";

        Assert.StartsWith("param(", UpdateApplyScript.ScriptBody.TrimStart());
        Assert.Contains("[int]$pidToWait", UpdateApplyScript.ScriptBody);
        Assert.Contains("[string]$source", UpdateApplyScript.ScriptBody);
        Assert.Contains("[string]$target", UpdateApplyScript.ScriptBody);

        var args = UpdateApplyScript.BuildArguments(scriptPath, 4242, sourcePath, targetPath);
        Assert.Equal(
            [
                "-NoProfile",
                "-ExecutionPolicy", "Bypass",
                "-WindowStyle", "Hidden",
                "-File", scriptPath,
                "-pidToWait", "4242",
                "-source", sourcePath,
                "-target", targetPath
            ],
            args);
    }
}
