using Microsoft.Win32;
using TokyoNightInstaller.Models;

namespace TokyoNightInstaller.Services;

public sealed class ConsoleRegistryService
{
    public bool IsApplied(RegistryKey hiveRoot, string consoleRootPath)
    {
        using var key = hiveRoot.OpenSubKey(consoleRootPath, writable: false);
        if (key is null)
        {
            return false;
        }

        var bg = key.GetValue("ColorTable00");
        var cursor = key.GetValue("CursorColor");
        return bg is not null &&
               cursor is not null &&
               Convert.ToInt32(bg) == ThemeDefinitions.ConsoleColorTableValues["ColorTable00"] &&
               Convert.ToInt32(cursor) == ThemeDefinitions.ConsoleColorTableValues["CursorColor"];
    }

    public void Apply(RegistryKey hiveRoot, string consoleRootPath, InstallState state, Action<string>? log = null)
    {
        foreach (var relative in ThemeDefinitions.ConsoleSubkeys)
        {
            var fullPath = GetFullSubkeyPath(consoleRootPath, relative);
            try
            {
                CaptureSnapshotIfMissing(hiveRoot, fullPath, relative, state);

                using var key = hiveRoot.CreateSubKey(fullPath, writable: true);
                if (key is null)
                {
                    log?.Invoke($"Warning: Could not open or create registry key {fullPath}");
                    continue;
                }

                foreach (var (name, value) in ThemeDefinitions.ConsoleColorTableValues)
                {
                    key.SetValue(name, value, RegistryValueKind.DWord);
                }

                log?.Invoke($"Registry synchronized: {fullPath}");
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not update {fullPath}: {ex.Message}");
            }
        }
    }

    public void Restore(RegistryKey hiveRoot, string consoleRootPath, InstallState state, Action<string>? log = null)
    {
        if (state.ConsoleSnapshots.Count > 0)
        {
            // Process child subkeys before the root Console key so root emptiness check sees cleaned children.
            foreach (var relative in ThemeDefinitions.ConsoleSubkeys.Reverse())
            {
                var fullPath = GetFullSubkeyPath(consoleRootPath, relative);
                if (!state.ConsoleSnapshots.TryGetValue(relative, out var snapshot))
                {
                    continue;
                }

                try
                {
                    if (!snapshot.ExistedBefore)
                    {
                        if (!string.IsNullOrEmpty(relative))
                        {
                            hiveRoot.DeleteSubKeyTree(fullPath, throwOnMissingSubKey: false);
                            log?.Invoke($"Removed registry key: {fullPath}");
                            continue;
                        }

                        var isEmptyAfterCleanup = false;
                        using (var rootKey = hiveRoot.OpenSubKey(fullPath, writable: true))
                        {
                            if (rootKey is null)
                            {
                                continue;
                            }

                            foreach (var prop in ThemeDefinitions.ConsoleColorTableValues.Keys)
                            {
                                rootKey.DeleteValue(prop, throwOnMissingValue: false);
                            }

                            isEmptyAfterCleanup = rootKey.ValueCount == 0 && rootKey.SubKeyCount == 0;
                        }

                        if (isEmptyAfterCleanup)
                        {
                            hiveRoot.DeleteSubKey(fullPath, throwOnMissingSubKey: false);
                            log?.Invoke($"Removed registry key: {fullPath}");
                        }
                        else
                        {
                            log?.Invoke($"Removed Tokyo Night values from: {fullPath}");
                        }

                        continue;
                    }

                    using var key = hiveRoot.OpenSubKey(fullPath, writable: true);
                    if (key is null)
                    {
                        continue;
                    }

                    foreach (var (prop, originalVal) in snapshot.OriginalValues)
                    {
                        if (originalVal.HasValue)
                        {
                            key.SetValue(prop, originalVal.Value, RegistryValueKind.DWord);
                        }
                        else
                        {
                            key.DeleteValue(prop, throwOnMissingValue: false);
                        }
                    }

                    log?.Invoke($"Restored registry values: {fullPath}");
                }
                catch (Exception ex)
                {
                    log?.Invoke($"Warning: Could not restore {fullPath}: {ex.Message}");
                }
            }

            return;
        }

        // Fallback when no snapshot is present (parity with Apply-Theme.ps1 -Uninstall)
        foreach (var relative in ThemeDefinitions.ConsoleUninstallSubkeys)
        {
            var fullPath = GetFullSubkeyPath(consoleRootPath, relative);
            try
            {
                using var existing = hiveRoot.OpenSubKey(fullPath, writable: false);
                if (existing is not null)
                {
                    existing.Dispose();
                    hiveRoot.DeleteSubKeyTree(fullPath, throwOnMissingSubKey: false);
                    log?.Invoke($"Removed registry key: {fullPath}");
                }
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not remove {fullPath}: {ex.Message}");
            }
        }
    }

    private static string GetFullSubkeyPath(string consoleRootPath, string relative) =>
        string.IsNullOrEmpty(relative) ? consoleRootPath : $@"{consoleRootPath}\{relative}";

    private static void CaptureSnapshotIfMissing(RegistryKey hiveRoot, string fullPath, string relative, InstallState state)
    {
        if (state.ConsoleSnapshots.ContainsKey(relative))
        {
            return;
        }

        using var existing = hiveRoot.OpenSubKey(fullPath, writable: false);
        if (existing is null)
        {
            state.ConsoleSnapshots[relative] = new ConsoleKeySnapshot { ExistedBefore = false };
            return;
        }

        var snapshot = new ConsoleKeySnapshot { ExistedBefore = true };
        foreach (var prop in ThemeDefinitions.ConsoleColorTableValues.Keys)
        {
            var val = existing.GetValue(prop, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            snapshot.OriginalValues[prop] = val is null ? null : Convert.ToInt32(val);
        }

        state.ConsoleSnapshots[relative] = snapshot;
    }
}
