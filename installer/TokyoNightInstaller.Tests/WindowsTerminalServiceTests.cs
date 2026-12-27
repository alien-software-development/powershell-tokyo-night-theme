using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class WindowsTerminalServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public WindowsTerminalServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightWTTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Apply_ParsesJsonWithCommentsAndTrailingCommas_PreservesOtherSchemes_AndSetsDefault()
    {
        var settingsPath = Path.Combine(_tempRoot, "settings.json");
        var initialJson = """
        {
            // User comment
            "schemes": [
                { "name": "One Half Dark", "background": "#282C34", },
            ],
            "profiles": {
                "defaults": {
                    "colorScheme": "One Half Dark",
                    "font": { "face": "Cascadia Code" },
                },
            },
        }
        """;
        File.WriteAllText(settingsPath, initialJson, Encoding.UTF8);

        var service = new WindowsTerminalService();
        var state = new InstallState();

        var updatedCount = service.Apply([settingsPath], createBackup: true, state);
        Assert.Equal(1, updatedCount);

        // Second apply should remain idempotent (only one Tokyo Night scheme, backup state keeps One Half Dark)
        service.Apply([settingsPath], createBackup: true, state);

        var parsed = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8))!.AsObject();
        var schemes = parsed["schemes"]!.AsArray();
        Assert.Equal(2, schemes.Count);
        Assert.Single(schemes, s => s?["name"]?.GetValue<string>() == ThemeDefinitions.WindowsTerminalSchemeName);
        Assert.Single(schemes, s => s?["name"]?.GetValue<string>() == "One Half Dark");
        Assert.Equal(
            ThemeDefinitions.WindowsTerminalSchemeName,
            parsed["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
        Assert.Equal(
            "Cascadia Code",
            parsed["profiles"]!["defaults"]!["font"]!["face"]!.GetValue<string>());

        var backups = Directory.GetFiles(_tempRoot, "settings.json.bak_*");
        Assert.NotEmpty(backups);
        Assert.Equal("One Half Dark", state.WindowsTerminalBackups[settingsPath].PreviousDefaultColorScheme);
    }

    [Fact]
    public void Apply_CreatesMissingSchemesAndDefaultsNodes()
    {
        var settingsPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(settingsPath, "{}", Encoding.UTF8);

        var service = new WindowsTerminalService();
        var state = new InstallState();

        var updatedCount = service.Apply([settingsPath], createBackup: false, state);
        Assert.Equal(1, updatedCount);

        var parsed = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8))!.AsObject();
        Assert.Single(parsed["schemes"]!.AsArray());
        Assert.Equal(
            ThemeDefinitions.WindowsTerminalSchemeName,
            parsed["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public void Apply_ThenRestore_RestoresPriorColorScheme_AndRemovesAddedScheme()
    {
        var settingsPath = Path.Combine(_tempRoot, "settings.json");
        var initialJson = """
        {
            "schemes": [],
            "profiles": {
                "defaults": {
                    "colorScheme": "Campbell"
                }
            }
        }
        """;
        File.WriteAllText(settingsPath, initialJson, Encoding.UTF8);

        var service = new WindowsTerminalService();
        var state = new InstallState();

        service.Apply([settingsPath], createBackup: false, state);
        service.Restore([settingsPath], state);

        var parsed = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8))!.AsObject();
        Assert.Empty(parsed["schemes"]!.AsArray());
        Assert.Equal("Campbell", parsed["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public void Apply_InvalidJson_LogsWarningAndDoesNotThrow()
    {
        var settingsPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(settingsPath, "{ invalid json", Encoding.UTF8);

        var service = new WindowsTerminalService();
        var state = new InstallState();
        var logs = new List<string>();

        var updatedCount = service.Apply([settingsPath], createBackup: true, state, logs.Add);

        Assert.Equal(0, updatedCount);
        Assert.Contains(logs, m => m.Contains("Warning", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("{ invalid json", File.ReadAllText(settingsPath, Encoding.UTF8));
    }

    [Fact]
    public void Apply_ThenRestore_PreservesObjectColorScheme_AndHandlesNonObjectSchemeEntry()
    {
        var settingsPath = Path.Combine(_tempRoot, "settings.json");
        var initialJson = """
        {
            "schemes": [ 123, { "name": "One Half Dark", "background": "#282C34" } ],
            "profiles": {
                "defaults": {
                    "colorScheme": { "dark": "One Half Dark", "light": "One Half Light" }
                }
            }
        }
        """;
        File.WriteAllText(settingsPath, initialJson, Encoding.UTF8);

        var service = new WindowsTerminalService();
        var state = new InstallState();

        var updated = service.Apply([settingsPath], createBackup: false, state);
        Assert.Equal(1, updated);

        service.Restore([settingsPath], state);

        var parsed = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8))!.AsObject();
        var colorSchemeObj = parsed["profiles"]!["defaults"]!["colorScheme"]!.AsObject();
        Assert.Equal("One Half Dark", colorSchemeObj["dark"]!.GetValue<string>());
        Assert.Equal("One Half Light", colorSchemeObj["light"]!.GetValue<string>());
    }
}
