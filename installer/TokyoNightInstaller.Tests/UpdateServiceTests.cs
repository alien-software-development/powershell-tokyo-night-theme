using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class UpdateServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public UpdateServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightUpdateTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData(true, "TokyoNightSetup-x64.exe")]
    [InlineData(false, "TokyoNightSetup-x86.exe")]
    public async Task CheckForUpdateAsync_SelectsMatchingArchitectureAsset_WhenNewerReleaseExists(bool is64BitOs, string expectedAssetName)
    {
        const string json = """
        {
          "tag_name": "v1.2.0",
          "html_url": "https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/tag/v1.2.0",
          "body": "Release notes",
          "assets": [
            { "name": "TokyoNightSetup-x64.exe", "browser_download_url": "https://example.com/TokyoNightSetup-x64.exe" },
            { "name": "TokyoNightSetup-x86.exe", "browser_download_url": "https://example.com/TokyoNightSetup-x86.exe" }
          ]
        }
        """;

        using var client = new HttpClient(new StubHandler(HttpStatusCode.OK, json));
        var service = new UpdateService(client);

        var update = await service.CheckForUpdateAsync(new Version(1, 1, 0), is64BitOs);

        Assert.NotNull(update);
        Assert.Equal(new Version(1, 2, 0), update!.LatestVersion);
        Assert.Equal($"https://example.com/{expectedAssetName}", update.DownloadUrl);
        Assert.Equal(expectedAssetName, update.AssetName);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNull_WhenAlreadyOnLatestOrNewer()
    {
        const string json = """
        {
          "tag_name": "v1.1.0",
          "html_url": "https://example.com/rel",
          "assets": [
            { "name": "TokyoNightSetup-x64.exe", "browser_download_url": "https://example.com/x64.exe" }
          ]
        }
        """;

        using var client = new HttpClient(new StubHandler(HttpStatusCode.OK, json));
        var service = new UpdateService(client);

        var update = await service.CheckForUpdateAsync(new Version(1, 1, 0), is64BitOs: true);
        Assert.Null(update);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNull_WhenNetworkOrHttpErrorOccurs()
    {
        using var client = new HttpClient(new StubHandler(HttpStatusCode.NotFound, "{}"));
        var service = new UpdateService(client);

        var update = await service.CheckForUpdateAsync(new Version(1, 0, 0), is64BitOs: true);
        Assert.Null(update);
    }

    [Fact]
    public void IsValidWindowsExecutable_ChecksMinimumSizeAndMzHeader()
    {
        var invalidPath = Path.Combine(_tempRoot, "bad.exe");
        File.WriteAllText(invalidPath, "not an exe", Encoding.UTF8);
        Assert.False(UpdateService.IsValidWindowsExecutable(invalidPath, minBytes: 10));

        var validPath = Path.Combine(_tempRoot, "good.exe");
        var bytes = new byte[128];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        File.WriteAllBytes(validPath, bytes);
        Assert.True(UpdateService.IsValidWindowsExecutable(validPath, minBytes: 64));
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
