using System.IO;
using TokyoNightInstaller.Models;

namespace TokyoNightInstaller.Services;

public sealed class ConsoleShortcutService
{
    private const uint NtConsolePropsSignature = 0xA0000002u;
    private const int MinNtConsolePropsSize = 204;

    public static IReadOnlyList<string> GetCandidateShortcutPaths()
    {
        var candidates = new List<string>();
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        AddMatchingShortcuts(Path.Combine(appData, "Microsoft", "Windows", "Start Menu", "Programs", "Windows PowerShell"), "*.lnk", candidates);
        AddMatchingShortcuts(Path.Combine(appData, "Microsoft", "Windows", "Start Menu", "Programs", "PowerShell"), "*.lnk", candidates);
        AddMatchingShortcuts(Path.Combine(appData, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar"), "*PowerShell*.lnk", candidates);
        AddMatchingShortcuts(Path.Combine(appData, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar"), "*pwsh*.lnk", candidates);
        AddMatchingShortcuts(desktop, "*PowerShell*.lnk", candidates);
        AddMatchingShortcuts(desktop, "*pwsh*.lnk", candidates);

        return candidates
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public int Apply(IEnumerable<string> shortcutPaths, InstallState state, Action<string>? log = null)
    {
        var patchedCount = 0;

        foreach (var path in shortcutPaths.Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p)))
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                var offset = FindNtConsolePropsOffset(bytes, out var blockSize);
                if (offset < 0)
                {
                    continue;
                }

                if (!state.ShortcutConsoleSnapshots.ContainsKey(path))
                {
                    var originalBlock = new byte[blockSize];
                    Buffer.BlockCopy(bytes, offset, originalBlock, 0, blockSize);
                    state.ShortcutConsoleSnapshots[path] = Convert.ToBase64String(originalBlock);
                }

                // FillAttributes = Color 7 on Color 0 (0x0007), PopupFillAttributes = 0x0007
                BitConverter.GetBytes((ushort)0x0007).CopyTo(bytes, offset + 8);
                BitConverter.GetBytes((ushort)0x0007).CopyTo(bytes, offset + 10);

                for (var i = 0; i < 16; i++)
                {
                    var key = $"ColorTable{i:D2}";
                    var color = (uint)ThemeDefinitions.ConsoleColorTableValues[key];
                    BitConverter.GetBytes(color).CopyTo(bytes, offset + 140 + (i * 4));
                }

                File.WriteAllBytes(path, bytes);
                log?.Invoke($"Console shortcut synchronized: {path}");
                patchedCount++;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not update shortcut {path}: {ex.Message}");
            }
        }

        return patchedCount;
    }

    public int Restore(IEnumerable<string> shortcutPaths, InstallState state, Action<string>? log = null)
    {
        var restoredCount = 0;

        foreach (var path in shortcutPaths.Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p)))
        {
            if (!state.ShortcutConsoleSnapshots.TryGetValue(path, out var base64))
            {
                continue;
            }

            try
            {
                var originalBlock = Convert.FromBase64String(base64);
                var bytes = File.ReadAllBytes(path);
                var offset = FindNtConsolePropsOffset(bytes, out var blockSize);
                if (offset < 0 || blockSize != originalBlock.Length)
                {
                    continue;
                }

                Buffer.BlockCopy(originalBlock, 0, bytes, offset, blockSize);
                File.WriteAllBytes(path, bytes);
                log?.Invoke($"Restored console shortcut: {path}");
                restoredCount++;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not restore shortcut {path}: {ex.Message}");
            }
        }

        return restoredCount;
    }

    private static int FindNtConsolePropsOffset(byte[] bytes, out int blockSize)
    {
        blockSize = 0;
        for (var i = 0; i <= bytes.Length - MinNtConsolePropsSize; i++)
        {
            var sig = BitConverter.ToUInt32(bytes, i + 4);
            if (sig != NtConsolePropsSignature)
            {
                continue;
            }

            var size = BitConverter.ToUInt32(bytes, i);
            if (size >= MinNtConsolePropsSize && i + size <= bytes.Length)
            {
                blockSize = (int)size;
                return i;
            }
        }

        return -1;
    }

    private static void AddMatchingShortcuts(string dir, string pattern, List<string> results)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly))
        {
            results.Add(file);
        }
    }
}
