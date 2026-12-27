using System.IO;
using System.Windows;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using TokyoNightInstaller.ViewModels;
using TokyoNightInstaller.Views;

namespace TokyoNightInstaller;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var env = InstallEnvironment.CreateDefault();
        var appInstallService = new AppInstallService();
        var orchestrator = new InstallOrchestrator(
            appInstallService,
            new ProfileThemeService(),
            new ConsoleRegistryService(),
            new ConsoleShortcutService(),
            new WindowsTerminalService());

        var sourceExePath = Environment.ProcessPath ?? string.Empty;
        var mode = CliArgsParser.Parse(e.Args, appInstallService.IsInstalled(env));

        if (mode == AppLaunchMode.SilentInstall)
        {
            var result = await orchestrator.InstallAndApplyAsync(env, new SelectedTargets(), sourceExePath);
            Shutdown(result.Success ? 0 : 1);
            return;
        }

        if (mode == AppLaunchMode.SilentUninstall)
        {
            var runningFromInstallDir = !string.IsNullOrWhiteSpace(sourceExePath) &&
                string.Equals(
                    Path.GetDirectoryName(Path.GetFullPath(sourceExePath)),
                    Path.GetFullPath(env.InstallDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);

            var result = await orchestrator.UninstallAsync(env, scheduleSelfDelete: runningFromInstallDir);
            Shutdown(result.Success ? 0 : 1);
            return;
        }

        if (mode == AppLaunchMode.SilentUpdate)
        {
            using var updateService = new UpdateService();
            var update = await updateService.CheckForUpdateAsync(
                UpdateService.GetCurrentVersion(),
                Environment.Is64BitOperatingSystem);
            if (update is not null)
            {
                await updateService.DownloadAndLaunchInstallerAsync(update, silent: true);
            }

            Shutdown(0);
            return;
        }

        var vm = new MainViewModel(env, appInstallService, orchestrator, mode, sourceExePath);
        var window = new MainWindow(vm);
        MainWindow = window;
        window.Show();
    }
}
