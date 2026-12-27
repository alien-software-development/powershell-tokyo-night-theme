using System.IO;
using System.Text;

namespace TokyoNightInstaller.Services;

public sealed class ProfileThemeService
{
    private static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static IReadOnlyList<string> GetDefaultDocumentRoots()
    {
        var candidates = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents")
        };

        return candidates
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.GetFullPath(p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<string> GetTargetProfilePaths(IEnumerable<string> documentRoots)
    {
        var paths = new List<string>();
        foreach (var root in documentRoots
                     .Where(r => !string.IsNullOrWhiteSpace(r))
                     .Select(r => Path.GetFullPath(r.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            paths.Add(Path.Combine(root, "PowerShell", "Microsoft.PowerShell_profile.ps1"));
            paths.Add(Path.Combine(root, "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1"));
        }

        return paths;
    }

    public IReadOnlyList<string> Apply(IEnumerable<string> documentRoots, bool createBackup, Action<string>? log = null)
    {
        var updated = new List<string>();
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

        foreach (var filePath in GetTargetProfilePaths(documentRoots))
        {
            try
            {
                var dir = Path.GetDirectoryName(filePath)!;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                if (File.Exists(filePath) && createBackup)
                {
                    var existing = File.ReadAllText(filePath, Encoding.UTF8);
                    if (!string.IsNullOrEmpty(existing) &&
                        !existing.Contains(ThemeDefinitions.ProfileMarker, StringComparison.OrdinalIgnoreCase))
                    {
                        var backupPath = $"{filePath}.bak_{timestamp}";
                        File.Copy(filePath, backupPath, overwrite: true);
                        log?.Invoke($"Backup created: {backupPath}");
                    }
                }

                File.WriteAllText(filePath, ThemeDefinitions.ProfileScriptContent, Utf8WithBom);
                log?.Invoke($"Profile configured: {filePath}");
                updated.Add(filePath);
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not write profile {filePath}: {ex.Message}");
            }
        }

        return updated;
    }

    public IReadOnlyList<string> Restore(IEnumerable<string> documentRoots, Action<string>? log = null)
    {
        var restored = new List<string>();

        foreach (var filePath in GetTargetProfilePaths(documentRoots))
        {
            if (!File.Exists(filePath))
            {
                continue;
            }

            try
            {
                var dir = Path.GetDirectoryName(filePath)!;
                var leaf = Path.GetFileName(filePath);
                var newestBackup = Directory.Exists(dir)
                    ? new DirectoryInfo(dir)
                        .GetFiles($"{leaf}.bak*")
                        .OrderByDescending(f => f.LastWriteTimeUtc)
                        .FirstOrDefault()
                    : null;

                if (newestBackup is not null)
                {
                    File.Copy(newestBackup.FullName, filePath, overwrite: true);
                    log?.Invoke($"Restored backup: {newestBackup.Name} -> {filePath}");
                }
                else
                {
                    File.Delete(filePath);
                    log?.Invoke($"Removed profile: {filePath}");
                }

                restored.Add(filePath);
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not restore profile {filePath}: {ex.Message}");
            }
        }

        return restored;
    }
}
