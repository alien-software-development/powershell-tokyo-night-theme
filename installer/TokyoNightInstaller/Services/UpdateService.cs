using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace TokyoNightInstaller.Services;

public sealed record UpdateInfo(
    Version LatestVersion,
    string TagName,
    string AssetName,
    string DownloadUrl,
    string ReleasePageUrl);

public sealed class UpdateService : IDisposable
{
    public const string LatestReleaseApiUrl =
        "https://api.github.com/repos/alien-software-development/powershell-tokyo-night-theme/releases/latest";

    private static readonly Version FallbackCurrentVersion = new(1, 1, 0);
    private readonly HttpClient _httpClient;
    private readonly bool _ownsClient;

    public UpdateService()
        : this(CreateDefaultClient(), ownsClient: true)
    {
    }

    public UpdateService(HttpClient httpClient, bool ownsClient = false)
    {
        _httpClient = httpClient;
        _ownsClient = ownsClient;
    }

    public static Version GetCurrentVersion()
    {
        var v = typeof(UpdateService).Assembly.GetName().Version;
        return v is null ? FallbackCurrentVersion : new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync(
        Version currentVersion,
        bool is64BitOs,
        CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            if (!req.Headers.UserAgent.Any())
            {
                req.Headers.UserAgent.ParseAdd("TokyoNightInstaller/1.1.0");
            }

            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            if (!TryParseVersion(tagName, out var latestVersion) || latestVersion <= currentVersion)
            {
                return null;
            }

            var htmlUrl = root.TryGetProperty("html_url", out var htmlProp)
                ? htmlProp.GetString() ?? string.Empty
                : string.Empty;

            if (!root.TryGetProperty("assets", out var assetsProp) || assetsProp.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var preferredAsset = is64BitOs ? "TokyoNightSetup-x64.exe" : "TokyoNightSetup-x86.exe";
            string? selectedName = null;
            string? selectedUrl = null;

            foreach (var asset in assetsProp.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() : null;
                var url = asset.TryGetProperty("browser_download_url", out var uProp) ? uProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                if (string.Equals(name, preferredAsset, StringComparison.OrdinalIgnoreCase))
                {
                    selectedName = name;
                    selectedUrl = url;
                    break;
                }

                if (selectedUrl is null && string.Equals(name, "TokyoNightSetup.exe", StringComparison.OrdinalIgnoreCase))
                {
                    selectedName = name;
                    selectedUrl = url;
                }
            }

            if (string.IsNullOrWhiteSpace(selectedName) || string.IsNullOrWhiteSpace(selectedUrl))
            {
                return null;
            }

            return new UpdateInfo(latestVersion, tagName!, selectedName, selectedUrl, htmlUrl);
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> DownloadAndLaunchInstallerAsync(
        UpdateInfo update,
        bool silent,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        var tempFile = Path.Combine(
            Path.GetTempPath(),
            $"TokyoNightSetup-update-{update.LatestVersion}-{Guid.NewGuid():N}.exe");

        using var resp = await _httpClient.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var totalBytes = resp.Content.Headers.ContentLength;
        await using (var source = await resp.Content.ReadAsStreamAsync(ct))
        await using (var target = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920];
            long readTotal = 0;
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(buffer, ct)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                readTotal += bytesRead;
                if (totalBytes is > 0)
                {
                    progress?.Report((int)Math.Clamp((readTotal * 100L) / totalBytes.Value, 1, 99));
                }
            }
        }

        if (!IsValidWindowsExecutable(tempFile, minBytes: 1_000_000))
        {
            try { File.Delete(tempFile); } catch { }
            return null;
        }

        progress?.Report(100);

        Process.Start(new ProcessStartInfo
        {
            FileName = tempFile,
            Arguments = silent ? "--install --silent" : "--install",
            UseShellExecute = true
        });

        return tempFile;
    }

    public static bool IsValidWindowsExecutable(string filePath, long minBytes = 1_000_000)
    {
        if (!File.Exists(filePath))
        {
            return false;
        }

        var info = new FileInfo(filePath);
        if (info.Length < minBytes)
        {
            return false;
        }

        Span<byte> header = stackalloc byte[2];
        using var fs = File.OpenRead(filePath);
        return fs.Read(header) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
    }

    private static bool TryParseVersion(string? rawTag, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(rawTag))
        {
            return false;
        }

        var cleaned = rawTag.Trim().TrimStart('v', 'V');
        var dashIndex = cleaned.IndexOf('-');
        if (dashIndex >= 0)
        {
            cleaned = cleaned[..dashIndex];
        }

        return Version.TryParse(cleaned, out var parsed) && (version = parsed) is not null;
    }

    private static HttpClient CreateDefaultClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TokyoNightInstaller/1.1.0");
        return client;
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _httpClient.Dispose();
        }
    }
}
