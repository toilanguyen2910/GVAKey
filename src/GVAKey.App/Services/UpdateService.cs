using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using GVAKey.Core.Services;

namespace GVAKey.App.Services;

public enum UpdateCheckStatus
{
    UpToDate,
    Available,
    Failed
}

public sealed record UpdateCheckResult(UpdateCheckStatus Status, ReleaseInfo? Release = null, string? Error = null);

/// <summary>
/// Checks GitHub Releases for a newer version and applies it in place: downloads the matching
/// single-file binary, verifies it against the release's SHA256SUMS.txt, then swaps the file and
/// restarts the app after the current process exits.
/// </summary>
public sealed class UpdateService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/toilanguyen2910/GVAKey/releases/latest";
    private const long StandaloneSizeThresholdBytes = 50L * 1024 * 1024;
    private static readonly TimeSpan DownloadStallTimeout = TimeSpan.FromSeconds(60);

    private static readonly HttpClient Http = CreateHttpClient();

    public Version CurrentVersion { get; }
    public string CurrentVersionText => UpdateVersion.Format(CurrentVersion);

    public UpdateService()
    {
        CurrentVersion = UpdateVersion.Normalize(typeof(UpdateService).Assembly.GetName().Version ?? new Version(1, 0, 0));
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GVAKey");
        return client;
    }

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                string message = code is 403 or 429
                    ? "GitHub đang giới hạn tần suất kiểm tra. Hãy thử lại sau ít phút."
                    : $"Máy chủ GitHub trả về lỗi HTTP {code}.";
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: message);
            }

            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            ReleaseInfo? release = GitHubReleaseParser.ParseLatestRelease(json);
            if (release is null)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "Dữ liệu bản phát hành không hợp lệ.");

            if (!UpdateVersion.IsNewer(release.Tag, CurrentVersion))
                return new UpdateCheckResult(UpdateCheckStatus.UpToDate);

            return new UpdateCheckResult(UpdateCheckStatus.Available, release);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "Hết thời gian chờ kết nối GitHub.");
        }
        catch (HttpRequestException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "Không kết nối được GitHub. Kiểm tra mạng rồi thử lại.");
        }
        catch (Exception)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "Không kiểm tra được cập nhật.");
        }
    }

    public async Task DownloadAndApplyAsync(ReleaseInfo release, IProgress<int>? progress, CancellationToken ct)
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            throw new InvalidOperationException("Không xác định được file ứng dụng đang chạy.");

        bool isStandalone = new FileInfo(exePath).Length > StandaloneSizeThresholdBytes;
        string assetName = isStandalone
            ? GitHubReleaseParser.StandaloneAssetName
            : GitHubReleaseParser.PortableAssetName;
        ReleaseAsset asset = release.FindAsset(assetName)
            ?? throw new InvalidOperationException($"Bản phát hành {release.Tag} không có file {assetName}.");
        ReleaseAsset checksumsAsset = release.FindAsset(GitHubReleaseParser.ChecksumsAssetName)
            ?? throw new InvalidOperationException("Bản phát hành thiếu SHA256SUMS.txt nên đã hủy cập nhật để an toàn.");

        var checksums = GitHubReleaseParser.ParseChecksums(await DownloadStringAsync(checksumsAsset.DownloadUrl, ct).ConfigureAwait(false));
        if (!checksums.TryGetValue(assetName, out string? expectedHash))
            throw new InvalidOperationException("SHA256SUMS.txt không có mã băm cho file cần tải.");

        string newExePath = exePath + ".new";
        try
        {
            await DownloadAndVerifyAsync(asset, expectedHash, newExePath, progress, ct).ConfigureAwait(false);
            StartApplyScript(exePath, newExePath);
        }
        catch (InvalidOperationException)
        {
            TryDelete(newExePath);
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(newExePath);
            throw new InvalidOperationException("Không ghi được file cập nhật vào thư mục ứng dụng. Hãy tải bản mới thủ công từ trang phát hành.", ex);
        }
        catch
        {
            TryDelete(newExePath);
            throw;
        }
    }

    private static async Task<string> DownloadStringAsync(string url, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(DownloadStallTimeout);
        try
        {
            using var response = await Http.GetAsync(url, timeoutCts.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("Hết thời gian chờ khi tải danh sách kiểm tra SHA-256. Hãy kiểm tra mạng rồi thử lại.");
        }
    }

    private static async Task DownloadAndVerifyAsync(
        ReleaseAsset asset,
        string expectedHash,
        string destinationPath,
        IProgress<int>? progress,
        CancellationToken ct)
    {
        try
        {
            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            readCts.CancelAfter(DownloadStallTimeout);

            using (var response = await Http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, readCts.Token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? asset.Size;
                await using var source = await response.Content.ReadAsStreamAsync(readCts.Token).ConfigureAwait(false);
                await using var destination = new FileStream(
                    destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

                byte[] buffer = new byte[81920];
                long received = 0;
                int lastPercent = -1;
                while (true)
                {
                    readCts.CancelAfter(DownloadStallTimeout);
                    int read = await source.ReadAsync(buffer, readCts.Token).ConfigureAwait(false);
                    if (read <= 0)
                        break;

                    await destination.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    received += read;
                    if (total <= 0)
                        continue;

                    int percent = (int)Math.Min(100, received * 100 / total);
                    if (percent != lastPercent)
                    {
                        lastPercent = percent;
                        progress?.Report(percent);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("Hết thời gian chờ dữ liệu khi tải bản cập nhật. Hãy kiểm tra mạng rồi thử lại.");
        }

        string actualHash;
        await using (var stream = File.OpenRead(destinationPath))
            actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));

        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("File tải về không khớp mã SHA-256. Đã hủy cập nhật.");
    }

    private static void StartApplyScript(string exePath, string newExePath)
    {
        int pid = Environment.ProcessId;
        string scriptPath = Path.Combine(Path.GetTempPath(), $"gvakey-update-{Guid.NewGuid():N}.ps1");
        string script = $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            $pidToWait = {{pid}}
            $source = '{{EscapeSingleQuotes(newExePath)}}'
            $target = '{{EscapeSingleQuotes(exePath)}}'
            for ($i = 0; $i -lt 80; $i++) {
                if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 250
            }
            Start-Sleep -Milliseconds 300
            $moved = $false
            for ($i = 0; $i -lt 40; $i++) {
                try {
                    Move-Item -LiteralPath $source -Destination $target -Force -ErrorAction Stop
                    $moved = $true
                    break
                } catch {
                    Start-Sleep -Milliseconds 250
                }
            }
            if (-not $moved) {
                # Swap failed: drop the stale .new file and start the old binary.
                Remove-Item -LiteralPath $source -Force -ErrorAction SilentlyContinue
            }
            Start-Process -FilePath $target
            for ($i = 0; $i -lt 20; $i++) {
                try {
                    Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction Stop
                    break
                } catch {
                    Start-Sleep -Milliseconds 100
                }
            }
            """;
        File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        string systemPs = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            @"WindowsPowerShell\v1.0\powershell.exe");
        string powershellExe = File.Exists(systemPs) ? systemPs : "powershell.exe";

        var startInfo = new ProcessStartInfo(
            powershellExe,
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        try
        {
            using var proc = Process.Start(startInfo);
            if (proc is null)
                throw new InvalidOperationException("Không khởi chạy được trình áp dụng cập nhật.");
        }
        catch
        {
            TryDelete(scriptPath);
            throw;
        }
    }

    private static string EscapeSingleQuotes(string path) => path.Replace("'", "''");

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }
}
