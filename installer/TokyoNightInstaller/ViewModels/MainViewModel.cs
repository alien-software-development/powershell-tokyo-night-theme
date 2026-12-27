using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;

namespace TokyoNightInstaller.ViewModels;

public sealed record PaletteSwatch(string Name, string Hex, string ForegroundHex);

public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class AsyncRelayCommand(Func<Task> executeAsync, Func<bool>? canExecute = null) : ICommand
{
    private bool _isExecuting;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isExecuting && (canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isExecuting = true;
        RaiseCanExecuteChanged();
        try
        {
            await executeAsync();
        }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly InstallEnvironment _env;
    private readonly AppInstallService _appInstallService;
    private readonly InstallOrchestrator _orchestrator;
    private readonly UpdateService _updateService;
    private readonly AppLaunchMode _initialMode;
    private readonly string _sourceExePath;

    private bool _isInstalled;
    private bool _isCompleted;
    private bool _isUninstalled;
    private bool _isBusy;
    private bool _isUninstallConfirm;
    private bool _applyProfiles = true;
    private bool _applyConsoleRegistry = true;
    private bool _applyWindowsTerminal = true;
    private bool _createBackups = true;
    private bool _autoCheckUpdates = true;
    private int _progressPercent;
    private string _statusText = "Ready to install & apply Tokyo Night theme";
    private UpdateInfo? _availableUpdate;
    private string _updateStatusText = "Up to date";

    public MainViewModel(
        InstallEnvironment env,
        AppInstallService appInstallService,
        InstallOrchestrator orchestrator,
        AppLaunchMode initialMode,
        string sourceExePath,
        UpdateService? updateService = null)
    {
        _env = env;
        _appInstallService = appInstallService;
        _orchestrator = orchestrator;
        _updateService = updateService ?? new UpdateService();
        _initialMode = initialMode;
        _sourceExePath = sourceExePath;

        _isInstalled = _appInstallService.IsInstalled(_env);
        _isUninstallConfirm = initialMode == AppLaunchMode.UninstallConfirm;

        if (_isInstalled)
        {
            var state = _appInstallService.LoadState(_env);
            _applyProfiles = state.SelectedTargets.Profiles;
            _applyConsoleRegistry = state.SelectedTargets.ConsoleRegistry;
            _applyWindowsTerminal = state.SelectedTargets.WindowsTerminal;
            _createBackups = state.SelectedTargets.CreateBackups;
            _autoCheckUpdates = state.SelectedTargets.AutoCheckUpdates;
            _statusText = "Theme is installed on this machine";
        }

        WindowsTerminalDetected = _env.WindowsTerminalPaths.Any(File.Exists);
        WindowsTerminalBadge = WindowsTerminalDetected ? "DETECTED" : "NOT FOUND";

        PrimaryActionCommand = new AsyncRelayCommand(ExecutePrimaryAsync, () => !IsBusy);
        RequestUninstallCommand = new RelayCommand(EnterUninstallConfirm, () => !IsBusy && IsInstalled);
        CancelUninstallCommand = new RelayCommand(ExitUninstallConfirm, () => !IsBusy);
        OpenPowerShellCommand = new RelayCommand(OpenPowerShell, () => !IsBusy);
        CheckForUpdatesCommand = new AsyncRelayCommand(() => CheckForUpdatesAsync(manual: true), () => !IsBusy);
        ApplyUpdateCommand = new AsyncRelayCommand(ApplyAvailableUpdateAsync, () => !IsBusy && HasAvailableUpdate);

        SeedInitialLogs();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CloseRequested;

    public IReadOnlyList<PaletteSwatch> PaletteSwatches { get; } =
    [
        new("BgDark", "#16161E", "#C0CAF5"),
        new("Blue",   "#7AA2F7", "#16161E"),
        new("Purple", "#BB9AF7", "#16161E"),
        new("Cyan",   "#2AC3DE", "#16161E"),
        new("Green",  "#9ECE6A", "#16161E"),
        new("Yellow", "#E0AF68", "#16161E"),
        new("Orange", "#FF9E64", "#16161E"),
        new("Red",    "#F7768E", "#16161E")
    ];

    public ObservableCollection<string> LogLines { get; } = [];

    public AsyncRelayCommand PrimaryActionCommand { get; }
    public RelayCommand RequestUninstallCommand { get; }
    public RelayCommand CancelUninstallCommand { get; }
    public RelayCommand OpenPowerShellCommand { get; }
    public AsyncRelayCommand CheckForUpdatesCommand { get; }
    public AsyncRelayCommand ApplyUpdateCommand { get; }

    public bool WindowsTerminalDetected { get; }
    public string WindowsTerminalBadge { get; }
    public string VersionBadge => $"v{UpdateService.GetCurrentVersion().ToString(3)} • {(RuntimeInformation.ProcessArchitecture == Architecture.X86 ? "32-bit" : "64-bit")}";

    public bool IsInstalled
    {
        get => _isInstalled;
        private set
        {
            if (SetField(ref _isInstalled, value))
            {
                NotifyStateChanged();
            }
        }
    }

    public bool IsCompleted
    {
        get => _isCompleted;
        private set
        {
            if (SetField(ref _isCompleted, value))
            {
                NotifyStateChanged();
            }
        }
    }

    public bool IsUninstalled
    {
        get => _isUninstalled;
        private set
        {
            if (SetField(ref _isUninstalled, value))
            {
                NotifyStateChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetField(ref _isBusy, value))
            {
                PrimaryActionCommand.RaiseCanExecuteChanged();
                RequestUninstallCommand.RaiseCanExecuteChanged();
                CancelUninstallCommand.RaiseCanExecuteChanged();
                OpenPowerShellCommand.RaiseCanExecuteChanged();
                CheckForUpdatesCommand.RaiseCanExecuteChanged();
                ApplyUpdateCommand.RaiseCanExecuteChanged();
                NotifyStateChanged();
            }
        }
    }

    public bool IsUninstallConfirm
    {
        get => _isUninstallConfirm;
        private set
        {
            if (SetField(ref _isUninstallConfirm, value))
            {
                NotifyStateChanged();
            }
        }
    }

    public bool ApplyProfiles
    {
        get => _applyProfiles;
        set => SetField(ref _applyProfiles, value);
    }

    public bool ApplyConsoleRegistry
    {
        get => _applyConsoleRegistry;
        set => SetField(ref _applyConsoleRegistry, value);
    }

    public bool ApplyWindowsTerminal
    {
        get => _applyWindowsTerminal;
        set => SetField(ref _applyWindowsTerminal, value);
    }

    public bool CreateBackups
    {
        get => _createBackups;
        set => SetField(ref _createBackups, value);
    }

    public bool AutoCheckUpdates
    {
        get => _autoCheckUpdates;
        set => SetField(ref _autoCheckUpdates, value);
    }

    public bool HasAvailableUpdate => _availableUpdate is not null;

    public string UpdateBannerText => _availableUpdate is null
        ? _updateStatusText
        : $"Update available: v{_availableUpdate.LatestVersion.ToString(3)} ({_availableUpdate.AssetName})";

    public int ProgressPercent
    {
        get => _progressPercent;
        private set => SetField(ref _progressPercent, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string Headline => IsUninstalled
        ? "Uninstall Complete"
        : IsUninstallConfirm
            ? "Uninstall Tokyo Night?"
            : IsInstalled
                ? "Tokyo Night Installed"
                : "Install Tokyo Night";

    public string Subtitle => IsUninstalled
        ? "Tokyo Night has been removed and your previous PowerShell settings have been restored."
        : IsUninstallConfirm
            ? "Your previous PowerShell profiles, console colors, and Windows Terminal scheme will be restored."
            : IsInstalled
                ? "Manage your active Tokyo Night theme or re-apply settings anytime."
                : "Offline setup installs locally and automatically applies the theme across PowerShell.";

    public string PrimaryActionText => IsBusy
        ? (IsUninstallConfirm ? "Uninstalling..." : "Applying Theme...")
        : IsUninstalled
            ? "Close"
            : IsUninstallConfirm
                ? "Confirm Uninstall"
                : IsInstalled
                    ? "Re-apply Theme"
                    : "Install & Apply Theme";

    public bool IsTargetSelectionVisible => !IsUninstallConfirm && !IsUninstalled;
    public bool ShowUninstallButton => !IsUninstallConfirm && !IsUninstalled && IsInstalled;
    public bool ShowCancelUninstallButton => IsUninstallConfirm && !IsUninstalled;
    public bool ShowOpenShellButton => !IsUninstallConfirm && !IsUninstalled && (IsInstalled || IsCompleted);

    public async Task InitializeAsync()
    {
        if (_initialMode == AppLaunchMode.AutoInstall)
        {
            await RunInstallAsync();
        }

        if (_autoCheckUpdates && _initialMode != AppLaunchMode.UninstallConfirm)
        {
            _ = CheckForUpdatesAsync(manual: false);
        }
    }

    public async Task ExecutePrimaryAsync()
    {
        if (IsUninstalled)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (IsUninstallConfirm)
        {
            await RunUninstallAsync();
        }
        else
        {
            await RunInstallAsync();
        }
    }

    private async Task RunInstallAsync()
    {
        IsBusy = true;
        IsCompleted = false;
        ProgressPercent = 5;
        LogLines.Clear();
        LogLines.Add("Starting offline installation & theme application...");

        var targets = new SelectedTargets
        {
            Profiles = ApplyProfiles,
            ConsoleRegistry = ApplyConsoleRegistry,
            WindowsTerminal = ApplyWindowsTerminal,
            CreateBackups = CreateBackups,
            AutoCheckUpdates = AutoCheckUpdates
        };

        var progress = new Progress<InstallProgress>(p =>
        {
            ProgressPercent = p.Percent;
            StatusText = p.Message;
        });

        var result = await _orchestrator.InstallAndApplyAsync(_env, targets, _sourceExePath, progress);
        foreach (var line in result.Logs)
        {
            LogLines.Add(line);
        }

        if (result.Success)
        {
            IsInstalled = true;
            IsUninstalled = false;
            IsCompleted = true;
            StatusText = result.HasWarnings
                ? "Completed with warnings — check activity log."
                : "Installation complete! Open a new PowerShell window to enjoy.";
        }
        else
        {
            StatusText = $"Failed: {result.ErrorMessage}";
        }

        IsBusy = false;
    }

    private async Task RunUninstallAsync()
    {
        IsBusy = true;
        ProgressPercent = 10;
        LogLines.Clear();
        LogLines.Add("Restoring backups and uninstalling Tokyo Night theme...");

        var runningFromInstallDir = !string.IsNullOrWhiteSpace(_sourceExePath) &&
            string.Equals(
                Path.GetDirectoryName(Path.GetFullPath(_sourceExePath)),
                Path.GetFullPath(_env.InstallDir),
                StringComparison.OrdinalIgnoreCase);

        var progress = new Progress<InstallProgress>(p =>
        {
            ProgressPercent = p.Percent;
            StatusText = p.Message;
        });

        var result = await _orchestrator.UninstallAsync(_env, scheduleSelfDelete: runningFromInstallDir, progress);
        foreach (var line in result.Logs)
        {
            LogLines.Add(line);
        }

        if (result.Success)
        {
            IsInstalled = false;
            IsUninstallConfirm = false;
            IsCompleted = false;
            IsUninstalled = true;
            StatusText = result.HasWarnings
                ? "Uninstalled with warnings — check activity log."
                : "Theme uninstalled and previous configuration restored.";
        }
        else
        {
            StatusText = $"Uninstall error: {result.ErrorMessage}";
        }

        IsBusy = false;
    }

    private void EnterUninstallConfirm()
    {
        IsUninstallConfirm = true;
        StatusText = "Confirm uninstall to restore your previous PowerShell settings.";
    }

    private void ExitUninstallConfirm()
    {
        IsUninstallConfirm = false;
        StatusText = IsInstalled ? "Theme is installed on this machine" : "Ready to install & apply Tokyo Night theme";
    }

    public static string ResolvePowerShellExecutable(
        Func<string, bool>? fileExists = null,
        string? pathEnv = null)
    {
        fileExists ??= File.Exists;
        pathEnv ??= Environment.GetEnvironmentVariable("PATH");

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programW6432 = Environment.GetEnvironmentVariable("ProgramW6432");
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var pwshCandidates = new List<string>();
        foreach (var pf in new[] { programW6432, programFiles, programFilesX86 }
                     .Where(s => !string.IsNullOrWhiteSpace(s))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            pwshCandidates.Add(Path.Combine(pf!, "PowerShell", "7", "pwsh.exe"));
        }

        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            pwshCandidates.Add(Path.Combine(localAppData, "Microsoft", "WindowsApps", "pwsh.exe"));
        }

        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                pwshCandidates.Add(Path.Combine(dir, "pwsh.exe"));
            }
        }

        foreach (var candidate in pwshCandidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (fileExists(candidate))
            {
                return candidate;
            }
        }

        var systemWinPs = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");

        return fileExists(systemWinPs) ? systemWinPs : "powershell.exe";
    }

    private void OpenPowerShell()
    {
        var exe = ResolvePowerShellExecutable();
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                UseShellExecute = true
            });
            LogLines.Add($"Launched PowerShell: {exe}");
        }
        catch (Exception ex)
        {
            StatusText = $"Could not launch {exe}: {ex.Message}";
            LogLines.Add($"Warning: Could not launch {exe}: {ex.Message}");
        }
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (manual)
        {
            _updateStatusText = "Checking GitHub Releases...";
            OnPropertyChanged(nameof(UpdateBannerText));
        }

        var update = await _updateService.CheckForUpdateAsync(
            UpdateService.GetCurrentVersion(),
            Environment.Is64BitOperatingSystem);

        _availableUpdate = update;
        _updateStatusText = update is null
            ? (manual ? $"Up to date (v{UpdateService.GetCurrentVersion().ToString(3)})" : "Up to date")
            : $"Update available: v{update.LatestVersion.ToString(3)}";

        OnPropertyChanged(nameof(HasAvailableUpdate));
        OnPropertyChanged(nameof(UpdateBannerText));
        ApplyUpdateCommand.RaiseCanExecuteChanged();

        if (update is not null)
        {
            LogLines.Add($"Update available on GitHub: v{update.LatestVersion.ToString(3)} ({update.AssetName})");
        }
        else if (manual)
        {
            LogLines.Add($"Update check: running latest version (v{UpdateService.GetCurrentVersion().ToString(3)}).");
        }
    }

    private async Task ApplyAvailableUpdateAsync()
    {
        if (_availableUpdate is null)
        {
            return;
        }

        IsBusy = true;
        ProgressPercent = 5;
        StatusText = $"Downloading v{_availableUpdate.LatestVersion.ToString(3)}...";
        LogLines.Add($"Downloading {_availableUpdate.DownloadUrl}...");

        try
        {
            var progress = new Progress<int>(p => ProgressPercent = p);
            var launched = await _updateService.DownloadAndLaunchInstallerAsync(_availableUpdate, silent: false, progress);
            if (launched is not null)
            {
                StatusText = "Launching updated installer...";
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                StatusText = "Update verification failed (invalid executable).";
                LogLines.Add("Warning: Downloaded update failed PE validation.");
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Update download failed: {ex.Message}";
            LogLines.Add($"Warning: Update failed: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SeedInitialLogs()
    {
        LogLines.Clear();
        LogLines.Add($"Install Path: {_env.InstallDir}");
        foreach (var profilePath in ProfileThemeService.GetTargetProfilePaths(_env.DocumentRoots))
        {
            LogLines.Add($"Target Profile: {profilePath}");
        }

        LogLines.Add(@"Target Registry: HKCU\Console (+6 PowerShell subkeys)");
        if (WindowsTerminalDetected)
        {
            foreach (var wt in _env.WindowsTerminalPaths.Where(File.Exists))
            {
                LogLines.Add($"Target Terminal: {wt}");
            }
        }
        else
        {
            LogLines.Add("Windows Terminal: Not detected (native console will still be themed)");
        }
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(Headline));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(PrimaryActionText));
        OnPropertyChanged(nameof(IsTargetSelectionVisible));
        OnPropertyChanged(nameof(ShowUninstallButton));
        OnPropertyChanged(nameof(ShowCancelUninstallButton));
        OnPropertyChanged(nameof(ShowOpenShellButton));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
