using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class InstallOrchestratorTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _scratchRegRoot;
    private readonly InstallEnvironment _env;

    public InstallOrchestratorTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightOrchTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);

        _scratchRegRoot = $@"Software\TokyoNightInstallerTests\{Guid.NewGuid():N}";
        var installDir = Path.Combine(_tempRoot, "LocalApp", "TokyoNightPowerShellTheme");
        var docsDir = Path.Combine(_tempRoot, "Documents");
        var wtPath = Path.Combine(_tempRoot, "WinTerminal", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(wtPath)!);
        File.WriteAllText(wtPath, """{"schemes":[],"profiles":{"defaults":{"colorScheme":"Campbell"}}}""", Encoding.UTF8);

        _env = new InstallEnvironment(
            InstallDir: installDir,
            InstalledExePath: Path.Combine(installDir, "TokyoNightTheme.exe"),
            StateFilePath: Path.Combine(installDir, "install-state.json"),
            ShortcutPath: Path.Combine(_tempRoot, "StartMenu", "Tokyo Night PowerShell Theme.lnk"),
            UninstallRegistryKeyPath: $@"{_scratchRegRoot}\Uninstall\TokyoNightPowerShellTheme",
            RegistryHiveRoot: Registry.CurrentUser,
            ConsoleRegistryBasePath: $@"{_scratchRegRoot}\Console",
            DocumentRoots: [docsDir],
            WindowsTerminalPaths: [wtPath]);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_scratchRegRoot, throwOnMissingSubKey: false);
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task InstallAndApplyAsync_CopiesBinary_WritesManifest_RegistersUninstallKey_AndAppliesAllTargets()
    {
        var sourceExe = Path.Combine(_tempRoot, "SetupSource", "TokyoNightSetup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "fake-exe-bytes", Encoding.UTF8);

        var orchestrator = new InstallOrchestrator();
        var appInstall = new AppInstallService();

        var result = await orchestrator.InstallAndApplyAsync(
            _env,
            new SelectedTargets { Profiles = true, ConsoleRegistry = true, WindowsTerminal = true, CreateBackups = true },
            sourceExe);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(_env.InstalledExePath));
        Assert.True(File.Exists(_env.StateFilePath));
        Assert.True(File.Exists(_env.ShortcutPath));
        Assert.True(appInstall.IsInstalled(_env));

        using var uninstallKey = Registry.CurrentUser.OpenSubKey(_env.UninstallRegistryKeyPath);
        Assert.NotNull(uninstallKey);
        Assert.Equal("Tokyo Night PowerShell Theme", uninstallKey!.GetValue("DisplayName"));
        Assert.Equal($"\"{_env.InstalledExePath}\" --uninstall", uninstallKey.GetValue("UninstallString"));
        Assert.Equal($"\"{_env.InstalledExePath}\" --uninstall --silent", uninstallKey.GetValue("QuietUninstallString"));

        var ps7Profile = Path.Combine(_env.DocumentRoots[0], "PowerShell", "Microsoft.PowerShell_profile.ps1");
        Assert.True(File.Exists(ps7Profile));

        using var consoleKey = Registry.CurrentUser.OpenSubKey(_env.ConsoleRegistryBasePath);
        Assert.NotNull(consoleKey);
        Assert.Equal(1971734, Convert.ToInt32(consoleKey!.GetValue("ColorTable00")));

        var wtJson = JsonNode.Parse(File.ReadAllText(_env.WindowsTerminalPaths[0], Encoding.UTF8))!;
        Assert.Equal("Tokyo Night", wtJson["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public async Task InstallAndApplyAsync_WhenSourceEqualsDestination_SkipsSelfCopyWithoutError()
    {
        Directory.CreateDirectory(_env.InstallDir);
        File.WriteAllText(_env.InstalledExePath, "running-from-installed-path", Encoding.UTF8);

        var orchestrator = new InstallOrchestrator();
        var result = await orchestrator.InstallAndApplyAsync(
            _env,
            new SelectedTargets(),
            _env.InstalledExePath);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("running-from-installed-path", File.ReadAllText(_env.InstalledExePath, Encoding.UTF8));
    }

    [Fact]
    public async Task UninstallAsync_RevertsAllTargets_DeletesUninstallKeyAndShortcut()
    {
        var sourceExe = Path.Combine(_tempRoot, "SetupSource", "TokyoNightSetup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "fake-exe-bytes", Encoding.UTF8);

        var orchestrator = new InstallOrchestrator();
        await orchestrator.InstallAndApplyAsync(_env, new SelectedTargets(), sourceExe);

        var uninstallResult = await orchestrator.UninstallAsync(_env, scheduleSelfDelete: false);

        Assert.True(uninstallResult.Success, uninstallResult.ErrorMessage);
        Assert.False(File.Exists(_env.ShortcutPath));
        Assert.Null(Registry.CurrentUser.OpenSubKey(_env.UninstallRegistryKeyPath));
        Assert.False(File.Exists(Path.Combine(_env.DocumentRoots[0], "PowerShell", "Microsoft.PowerShell_profile.ps1")));

        var wtJson = JsonNode.Parse(File.ReadAllText(_env.WindowsTerminalPaths[0], Encoding.UTF8))!;
        Assert.Equal("Campbell", wtJson["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public async Task InstallAndApplyAsync_PartialSelection_OnlyAppliesSelectedTargets_AndPersistsSelection()
    {
        var sourceExe = Path.Combine(_tempRoot, "SetupSource", "TokyoNightSetup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "fake-exe-bytes", Encoding.UTF8);

        var orchestrator = new InstallOrchestrator();
        var appInstall = new AppInstallService();

        var result = await orchestrator.InstallAndApplyAsync(
            _env,
            new SelectedTargets { Profiles = true, ConsoleRegistry = false, WindowsTerminal = false, CreateBackups = true },
            sourceExe);

        Assert.True(result.Success, result.ErrorMessage);
        var state = appInstall.LoadState(_env);
        Assert.True(state.SelectedTargets.Profiles);
        Assert.False(state.SelectedTargets.ConsoleRegistry);
        Assert.False(state.SelectedTargets.WindowsTerminal);

        Assert.Null(Registry.CurrentUser.OpenSubKey(_env.ConsoleRegistryBasePath));
        var wtJson = JsonNode.Parse(File.ReadAllText(_env.WindowsTerminalPaths[0], Encoding.UTF8))!;
        Assert.Equal("Campbell", wtJson["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public async Task InstallAndApplyAsync_WhenTargetLogsWarning_SetsHasWarningsTrue()
    {
        var sourceExe = Path.Combine(_tempRoot, "SetupSource", "TokyoNightSetup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "fake-exe-bytes", Encoding.UTF8);
        File.WriteAllText(_env.WindowsTerminalPaths[0], "{ broken json", Encoding.UTF8);

        var orchestrator = new InstallOrchestrator();
        var result = await orchestrator.InstallAndApplyAsync(_env, new SelectedTargets(), sourceExe);

        Assert.True(result.Success);
        Assert.True(result.HasWarnings);
    }

    [Fact]
    public void CreateDirectoryRemovalStartInfo_UsesTempWorkingDirectory_AndWaitsForProcessId()
    {
        var psi = AppInstallService.CreateDirectoryRemovalStartInfo(@"C:\Temp\TokyoNightTest", 4242);

        Assert.Equal(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(psi.WorkingDirectory));
        var cmdArg = psi.ArgumentList[^1];
        Assert.Contains("Wait-Process -Id 4242", cmdArg);
        Assert.Contains("Remove-Item -LiteralPath", cmdArg);
    }
}
