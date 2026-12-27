using TokyoNightInstaller.Models;

namespace TokyoNightInstaller.Services;

public sealed record InstallProgress(int Percent, string StepKey, string Message);

public sealed record OperationResult(bool Success, string? ErrorMessage, IReadOnlyList<string> Logs, bool HasWarnings = false);

public sealed class InstallOrchestrator
{
    private readonly AppInstallService _appInstallService;
    private readonly ProfileThemeService _profileService;
    private readonly ConsoleRegistryService _consoleService;
    private readonly ConsoleShortcutService _shortcutService;
    private readonly WindowsTerminalService _wtService;

    public InstallOrchestrator()
        : this(new AppInstallService(), new ProfileThemeService(), new ConsoleRegistryService(), new ConsoleShortcutService(), new WindowsTerminalService())
    {
    }

    public InstallOrchestrator(
        AppInstallService appInstallService,
        ProfileThemeService profileService,
        ConsoleRegistryService consoleService,
        WindowsTerminalService wtService)
        : this(appInstallService, profileService, consoleService, new ConsoleShortcutService(), wtService)
    {
    }

    public InstallOrchestrator(
        AppInstallService appInstallService,
        ProfileThemeService profileService,
        ConsoleRegistryService consoleService,
        ConsoleShortcutService shortcutService,
        WindowsTerminalService wtService)
    {
        _appInstallService = appInstallService;
        _profileService = profileService;
        _consoleService = consoleService;
        _shortcutService = shortcutService;
        _wtService = wtService;
    }

    public Task<OperationResult> InstallAndApplyAsync(
        InstallEnvironment env,
        SelectedTargets targets,
        string sourceExePath,
        IProgress<InstallProgress>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var logs = new List<string>();
            void Log(string msg) => logs.Add(msg);

            try
            {
                ct.ThrowIfCancellationRequested();
                var state = _appInstallService.LoadState(env);
                state.AppVersion = "1.1.0";
                state.InstalledAtUtc = DateTimeOffset.UtcNow;
                state.SelectedTargets = targets.Clone();

                progress?.Report(new InstallProgress(15, "Register", "Installing application & registering uninstaller..."));
                _appInstallService.RegisterInstallation(env, sourceExePath, Log);

                ct.ThrowIfCancellationRequested();
                if (targets.Profiles)
                {
                    progress?.Report(new InstallProgress(40, "Profiles", "Configuring PowerShell 7 & 5.1 profiles..."));
                    _profileService.Apply(env.DocumentRoots, targets.CreateBackups, Log);
                }
                else
                {
                    Log("Skipped PowerShell profiles (unchecked).");
                }

                ct.ThrowIfCancellationRequested();
                if (targets.ConsoleRegistry)
                {
                    progress?.Report(new InstallProgress(68, "Console", "Updating Windows Console color tables & shortcuts..."));
                    _consoleService.Apply(env.RegistryHiveRoot, env.ConsoleRegistryBasePath, state, Log);
                    if (env.PowerShellShortcutPaths is { Count: > 0 })
                    {
                        _shortcutService.Apply(env.PowerShellShortcutPaths, state, Log);
                    }
                }
                else
                {
                    Log("Skipped Windows Console registry (unchecked).");
                }

                ct.ThrowIfCancellationRequested();
                if (targets.WindowsTerminal)
                {
                    progress?.Report(new InstallProgress(88, "WindowsTerminal", "Checking Windows Terminal settings..."));
                    var existingWtPaths = env.WindowsTerminalPaths.Where(System.IO.File.Exists).ToArray();
                    if (existingWtPaths.Length > 0)
                    {
                        _wtService.Apply(existingWtPaths, targets.CreateBackups, state, Log);
                    }
                    else
                    {
                        Log("Windows Terminal not detected (native console configured).");
                    }
                }
                else
                {
                    Log("Skipped Windows Terminal integration (unchecked).");
                }

                _appInstallService.SaveState(env, state);
                var hasWarnings = logs.Any(l => l.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase));
                progress?.Report(new InstallProgress(100, "Done", hasWarnings
                    ? "Completed with warnings — check activity log."
                    : "Tokyo Night theme installed and applied."));
                return new OperationResult(true, null, logs, hasWarnings);
            }
            catch (Exception ex)
            {
                Log($"Error: {ex.Message}");
                return new OperationResult(false, ex.Message, logs, HasWarnings: true);
            }
        }, ct);
    }

    public Task<OperationResult> UninstallAsync(
        InstallEnvironment env,
        bool scheduleSelfDelete,
        IProgress<InstallProgress>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var logs = new List<string>();
            void Log(string msg) => logs.Add(msg);

            try
            {
                ct.ThrowIfCancellationRequested();
                var state = _appInstallService.LoadState(env);

                progress?.Report(new InstallProgress(25, "Profiles", "Restoring PowerShell profiles..."));
                if (state.SelectedTargets.Profiles || !_appInstallService.IsInstalled(env))
                {
                    _profileService.Restore(env.DocumentRoots, Log);
                }

                ct.ThrowIfCancellationRequested();
                progress?.Report(new InstallProgress(55, "Console", "Restoring Windows Console registry..."));
                if (state.SelectedTargets.ConsoleRegistry || state.ConsoleSnapshots.Count > 0 || !_appInstallService.IsInstalled(env))
                {
                    _consoleService.Restore(env.RegistryHiveRoot, env.ConsoleRegistryBasePath, state, Log);
                    if (env.PowerShellShortcutPaths is { Count: > 0 })
                    {
                        _shortcutService.Restore(env.PowerShellShortcutPaths, state, Log);
                    }
                }

                ct.ThrowIfCancellationRequested();
                progress?.Report(new InstallProgress(80, "WindowsTerminal", "Reverting Windows Terminal settings..."));
                var existingWtPaths = env.WindowsTerminalPaths.Where(System.IO.File.Exists).ToArray();
                if (existingWtPaths.Length > 0 && (state.SelectedTargets.WindowsTerminal || state.WindowsTerminalBackups.Count > 0))
                {
                    _wtService.Restore(existingWtPaths, state, Log);
                }

                ct.ThrowIfCancellationRequested();
                progress?.Report(new InstallProgress(95, "Unregister", "Removing app registration & shortcut..."));
                _appInstallService.UnregisterInstallation(env, scheduleSelfDelete, Log);

                var hasWarnings = logs.Any(l => l.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase));
                progress?.Report(new InstallProgress(100, "Done", hasWarnings
                    ? "Uninstalled with warnings — check activity log."
                    : "Tokyo Night theme uninstalled cleanly."));
                return new OperationResult(true, null, logs, hasWarnings);
            }
            catch (Exception ex)
            {
                Log($"Error: {ex.Message}");
                return new OperationResult(false, ex.Message, logs, HasWarnings: true);
            }
        }, ct);
    }
}
