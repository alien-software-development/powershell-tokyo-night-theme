using System.IO;
using System.Text;
using Microsoft.Win32;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using TokyoNightInstaller.ViewModels;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _scratchRegRoot;
    private readonly InstallEnvironment _env;

    public MainViewModelTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightVmTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _scratchRegRoot = $@"Software\TokyoNightInstallerTests\{Guid.NewGuid():N}";

        var installDir = Path.Combine(_tempRoot, "LocalApp", "TokyoNightPowerShellTheme");
        _env = new InstallEnvironment(
            InstallDir: installDir,
            InstalledExePath: Path.Combine(installDir, "TokyoNightTheme.exe"),
            StateFilePath: Path.Combine(installDir, "install-state.json"),
            ShortcutPath: Path.Combine(_tempRoot, "StartMenu", "Tokyo Night PowerShell Theme.lnk"),
            UninstallRegistryKeyPath: $@"{_scratchRegRoot}\Uninstall\TokyoNightPowerShellTheme",
            RegistryHiveRoot: Registry.CurrentUser,
            ConsoleRegistryBasePath: $@"{_scratchRegRoot}\Console",
            DocumentRoots: [Path.Combine(_tempRoot, "Documents")],
            WindowsTerminalPaths: []);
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
    public async Task UninstallFromConfirmMode_TransitionsToUninstallCompleteState()
    {
        var sourceExe = Path.Combine(_tempRoot, "Setup", "TokyoNightSetup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "exe", Encoding.UTF8);

        var appInstall = new AppInstallService();
        var orchestrator = new InstallOrchestrator();
        await orchestrator.InstallAndApplyAsync(_env, new SelectedTargets(), sourceExe);

        var vm = new MainViewModel(_env, appInstall, orchestrator, AppLaunchMode.UninstallConfirm, sourceExe);
        await vm.ExecutePrimaryAsync();

        Assert.True(vm.IsUninstalled);
        Assert.Equal("Uninstall Complete", vm.Headline);
        Assert.Equal("Close", vm.PrimaryActionText);
        Assert.False(vm.IsTargetSelectionVisible);
        Assert.False(vm.ShowUninstallButton);
    }

    [Fact]
    public void ResolvePowerShellExecutable_FallsBackToWindowsPowerShell_WhenPwshNotInstalled()
    {
        var winPs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var resolved = MainViewModel.ResolvePowerShellExecutable(
            fileExists: p => string.Equals(p, winPs, StringComparison.OrdinalIgnoreCase),
            pathEnv: @"C:\Windows\System32");

        Assert.Equal(winPs, resolved);
    }

    [Fact]
    public void ResolvePowerShellExecutable_PrefersPwshFromPath_WhenAvailable()
    {
        var customPwsh = @"D:\Tools\pwsh\pwsh.exe";
        var resolved = MainViewModel.ResolvePowerShellExecutable(
            fileExists: p => string.Equals(p, customPwsh, StringComparison.OrdinalIgnoreCase),
            pathEnv: @"C:\Windows\System32;D:\Tools\pwsh");

        Assert.Equal(customPwsh, resolved);
    }
}
