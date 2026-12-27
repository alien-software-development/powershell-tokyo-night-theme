using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using TokyoNightInstaller.Models;

namespace TokyoNightInstaller.Services;

public sealed record InstallEnvironment(
    string InstallDir,
    string InstalledExePath,
    string StateFilePath,
    string ShortcutPath,
    string UninstallRegistryKeyPath,
    RegistryKey RegistryHiveRoot,
    string ConsoleRegistryBasePath,
    IReadOnlyList<string> DocumentRoots,
    IReadOnlyList<string> WindowsTerminalPaths,
    IReadOnlyList<string>? PowerShellShortcutPaths = null)
{
    public static InstallEnvironment CreateDefault()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var installDir = Path.Combine(localAppData, "TokyoNightPowerShellTheme");

        return new InstallEnvironment(
            InstallDir: installDir,
            InstalledExePath: Path.Combine(installDir, "TokyoNightTheme.exe"),
            StateFilePath: Path.Combine(installDir, "install-state.json"),
            ShortcutPath: Path.Combine(appData, "Microsoft", "Windows", "Start Menu", "Programs", "Tokyo Night PowerShell Theme.lnk"),
            UninstallRegistryKeyPath: @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TokyoNightPowerShellTheme",
            RegistryHiveRoot: Registry.CurrentUser,
            ConsoleRegistryBasePath: "Console",
            DocumentRoots: ProfileThemeService.GetDefaultDocumentRoots(),
            WindowsTerminalPaths: WindowsTerminalService.GetCandidateSettingsPaths(),
            PowerShellShortcutPaths: ConsoleShortcutService.GetCandidateShortcutPaths());
    }
}

public sealed class AppInstallService
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public bool IsInstalled(InstallEnvironment env) =>
        File.Exists(env.InstalledExePath) && File.Exists(env.StateFilePath);

    public InstallState LoadState(InstallEnvironment env)
    {
        if (!File.Exists(env.StateFilePath))
        {
            return new InstallState();
        }

        try
        {
            var json = File.ReadAllText(env.StateFilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<InstallState>(json, JsonOptions) ?? new InstallState();
        }
        catch
        {
            return new InstallState();
        }
    }

    public void SaveState(InstallEnvironment env, InstallState state)
    {
        Directory.CreateDirectory(env.InstallDir);
        var tempPath = env.StateFilePath + ".tmp";
        var json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(tempPath, json, Utf8NoBom);
        File.Move(tempPath, env.StateFilePath, overwrite: true);
    }

    public void RegisterInstallation(InstallEnvironment env, string sourceExePath, Action<string>? log = null)
    {
        Directory.CreateDirectory(env.InstallDir);

        if (!string.IsNullOrWhiteSpace(sourceExePath) && File.Exists(sourceExePath))
        {
            var fullSrc = Path.GetFullPath(sourceExePath);
            var fullDst = Path.GetFullPath(env.InstalledExePath);
            if (!string.Equals(fullSrc, fullDst, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(fullSrc, fullDst, overwrite: true);
                log?.Invoke($"Installed binary copied to: {fullDst}");
            }
            else
            {
                log?.Invoke($"Running from installed location: {fullDst}");
            }
        }

        CreateStartMenuShortcut(env.ShortcutPath, env.InstalledExePath, env.InstallDir);
        log?.Invoke($"Start Menu shortcut created: {env.ShortcutPath}");

        using var key = env.RegistryHiveRoot.CreateSubKey(env.UninstallRegistryKeyPath, writable: true);
        if (key is not null)
        {
            key.SetValue("DisplayName", "Tokyo Night PowerShell Theme", RegistryValueKind.String);
            key.SetValue("DisplayVersion", "1.1.0", RegistryValueKind.String);
            key.SetValue("Publisher", "Alien Software Development", RegistryValueKind.String);
            key.SetValue("URLInfoAbout", "https://aliensoftwaredevelopment.com", RegistryValueKind.String);
            key.SetValue("DisplayIcon", $"\"{env.InstalledExePath}\",0", RegistryValueKind.String);
            key.SetValue("InstallLocation", env.InstallDir, RegistryValueKind.String);
            key.SetValue("UninstallString", $"\"{env.InstalledExePath}\" --uninstall", RegistryValueKind.String);
            key.SetValue("QuietUninstallString", $"\"{env.InstalledExePath}\" --uninstall --silent", RegistryValueKind.String);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            log?.Invoke($"Registered in Windows Installed Apps: HKCU\\{env.UninstallRegistryKeyPath}");
        }
    }

    public void UnregisterInstallation(InstallEnvironment env, bool scheduleSelfDelete, Action<string>? log = null)
    {
        if (File.Exists(env.ShortcutPath))
        {
            File.Delete(env.ShortcutPath);
            log?.Invoke($"Removed Start Menu shortcut: {env.ShortcutPath}");
        }

        env.RegistryHiveRoot.DeleteSubKeyTree(env.UninstallRegistryKeyPath, throwOnMissingSubKey: false);
        log?.Invoke($"Removed Windows Installed Apps entry: HKCU\\{env.UninstallRegistryKeyPath}");

        if (File.Exists(env.StateFilePath))
        {
            File.Delete(env.StateFilePath);
        }

        if (!Directory.Exists(env.InstallDir))
        {
            return;
        }

        if (scheduleSelfDelete)
        {
            ScheduleDirectoryRemoval(env.InstallDir);
            log?.Invoke($"Scheduled cleanup of {env.InstallDir} on exit.");
        }
        else
        {
            try
            {
                if (File.Exists(env.InstalledExePath))
                {
                    File.Delete(env.InstalledExePath);
                }

                if (!Directory.EnumerateFileSystemEntries(env.InstallDir).Any())
                {
                    Directory.Delete(env.InstallDir, recursive: false);
                }
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not remove install directory {env.InstallDir}: {ex.Message}");
            }
        }
    }

    private static void CreateStartMenuShortcut(string shortcutPath, string targetExePath, string workingDir)
    {
        var dir = Path.GetDirectoryName(shortcutPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
        {
            throw new InvalidOperationException("WScript.Shell COM automation is unavailable.");
        }

        var shell = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("Failed to instantiate WScript.Shell.");
        var shortcut = shellType.InvokeMember(
            "CreateShortcut",
            BindingFlags.InvokeMethod,
            binder: null,
            target: shell,
            args: [shortcutPath])
            ?? throw new InvalidOperationException("Failed to create shortcut object.");

        var shortcutType = shortcut.GetType();
        shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, [targetExePath]);
        shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, [workingDir]);
        shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, ["Tokyo Night PowerShell Theme Manager"]);
        shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, [$"{targetExePath},0"]);
        shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
    }

    public static ProcessStartInfo CreateDirectoryRemovalStartInfo(string installDir, int processId)
    {
        var fullDir = Path.GetFullPath(installDir);
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            WorkingDirectory = Path.GetTempPath(),
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add($"Wait-Process -Id {processId} -ErrorAction SilentlyContinue; Remove-Item -LiteralPath '{fullDir.Replace("'", "''")}' -Recurse -Force -ErrorAction SilentlyContinue");
        return psi;
    }

    private static void ScheduleDirectoryRemoval(string installDir)
    {
        var psi = CreateDirectoryRemovalStartInfo(installDir, Environment.ProcessId);
        Process.Start(psi);
    }
}
