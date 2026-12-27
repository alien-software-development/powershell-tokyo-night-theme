using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TokyoNightInstaller.Models;

namespace TokyoNightInstaller.Services;

public sealed class WindowsTerminalService
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonDocumentOptions ParseDocOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
    private static readonly JsonSerializerOptions WriteJsonOptions = new()
    {
        WriteIndented = true
    };

    public static IReadOnlyList<string> GetCandidateSettingsPaths()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            return [];
        }

        return
        [
            Path.Combine(localAppData, "Packages", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "LocalState", "settings.json"),
            Path.Combine(localAppData, "Packages", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe", "LocalState", "settings.json"),
            Path.Combine(localAppData, "Microsoft", "Windows Terminal", "settings.json")
        ];
    }

    public IReadOnlyList<string> DetectInstalledSettingsPaths() =>
        GetCandidateSettingsPaths().Where(File.Exists).ToArray();

    public int Apply(IEnumerable<string> settingsPaths, bool createBackup, InstallState state, Action<string>? log = null)
    {
        var updatedCount = 0;
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

        foreach (var wtPath in settingsPaths.Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p)))
        {
            try
            {
                var rawJson = File.ReadAllText(wtPath, Encoding.UTF8);
                var rootNode = JsonNode.Parse(rawJson, nodeOptions: null, ParseDocOptions);
                if (rootNode is not JsonObject root)
                {
                    log?.Invoke($"Warning: Windows Terminal settings is not a JSON object: {wtPath}");
                    continue;
                }

                var schemes = EnsureArray(root, "schemes");
                var profiles = EnsureObject(root, "profiles");
                var defaults = EnsureObject(profiles, "defaults");

                if (!state.WindowsTerminalBackups.ContainsKey(wtPath))
                {
                    var hadScheme = schemes.Any(s =>
                        string.Equals(TryGetSchemeName(s), ThemeDefinitions.WindowsTerminalSchemeName, StringComparison.Ordinal));
                    var hadDefaultColorScheme = defaults.TryGetPropertyValue("colorScheme", out var prevSchemeNode) &&
                                                prevSchemeNode is not null;
                    string? prevSchemeString = null;
                    if (prevSchemeNode is JsonValue pv)
                    {
                        pv.TryGetValue(out prevSchemeString);
                    }

                    state.WindowsTerminalBackups[wtPath] = new WindowsTerminalBackupState
                    {
                        HadSchemeBefore = hadScheme,
                        HadDefaultsColorSchemeBefore = hadDefaultColorScheme,
                        PreviousDefaultColorScheme = prevSchemeString,
                        PreviousDefaultColorSchemeJson = prevSchemeNode?.ToJsonString()
                    };

                    if (createBackup)
                    {
                        var backupPath = $"{wtPath}.bak_{timestamp}";
                        File.Copy(wtPath, backupPath, overwrite: true);
                        log?.Invoke($"Windows Terminal backup created: {backupPath}");
                    }
                }

                for (var i = schemes.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(TryGetSchemeName(schemes[i]), ThemeDefinitions.WindowsTerminalSchemeName, StringComparison.Ordinal))
                    {
                        schemes.RemoveAt(i);
                    }
                }

                schemes.Add(ThemeDefinitions.TokyoNightSchemeJson());
                defaults["colorScheme"] = ThemeDefinitions.WindowsTerminalSchemeName;

                var updatedJson = root.ToJsonString(WriteJsonOptions);
                File.WriteAllText(wtPath, updatedJson, Utf8NoBom);
                log?.Invoke($"Windows Terminal theme injected: {wtPath}");
                updatedCount++;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not update Windows Terminal settings {wtPath}: {ex.Message}");
            }
        }

        return updatedCount;
    }

    public int Restore(IEnumerable<string> settingsPaths, InstallState state, Action<string>? log = null)
    {
        var restoredCount = 0;

        foreach (var wtPath in settingsPaths.Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p)))
        {
            try
            {
                var rawJson = File.ReadAllText(wtPath, Encoding.UTF8);
                var rootNode = JsonNode.Parse(rawJson, nodeOptions: null, ParseDocOptions);
                if (rootNode is not JsonObject root)
                {
                    continue;
                }

                state.WindowsTerminalBackups.TryGetValue(wtPath, out var backupState);

                if (root["profiles"] is JsonObject profiles &&
                    profiles["defaults"] is JsonObject defaults &&
                    defaults["colorScheme"] is JsonValue currentScheme &&
                    currentScheme.TryGetValue<string>(out var currentName) &&
                    string.Equals(currentName, ThemeDefinitions.WindowsTerminalSchemeName, StringComparison.Ordinal))
                {
                    if (backupState is { HadDefaultsColorSchemeBefore: true })
                    {
                        if (!string.IsNullOrEmpty(backupState.PreviousDefaultColorSchemeJson))
                        {
                            defaults["colorScheme"] = JsonNode.Parse(backupState.PreviousDefaultColorSchemeJson);
                        }
                        else if (!string.IsNullOrEmpty(backupState.PreviousDefaultColorScheme))
                        {
                            defaults["colorScheme"] = backupState.PreviousDefaultColorScheme;
                        }
                        else
                        {
                            defaults.Remove("colorScheme");
                        }
                    }
                    else
                    {
                        defaults.Remove("colorScheme");
                    }
                }

                if (root["schemes"] is JsonArray schemes && (backupState is null || !backupState.HadSchemeBefore))
                {
                    for (var i = schemes.Count - 1; i >= 0; i--)
                    {
                        if (string.Equals(TryGetSchemeName(schemes[i]), ThemeDefinitions.WindowsTerminalSchemeName, StringComparison.Ordinal))
                        {
                            schemes.RemoveAt(i);
                        }
                    }
                }

                var updatedJson = root.ToJsonString(WriteJsonOptions);
                File.WriteAllText(wtPath, updatedJson, Utf8NoBom);
                log?.Invoke($"Windows Terminal settings restored: {wtPath}");
                restoredCount++;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Warning: Could not restore Windows Terminal settings {wtPath}: {ex.Message}");
            }
        }

        return restoredCount;
    }

    private static string? TryGetSchemeName(JsonNode? node)
    {
        if (node is JsonObject obj &&
            obj["name"] is JsonValue nameVal &&
            nameVal.TryGetValue<string>(out var name))
        {
            return name;
        }

        return null;
    }

    private static JsonArray EnsureArray(JsonObject parent, string propertyName)
    {
        if (parent[propertyName] is JsonArray existing)
        {
            return existing;
        }

        var array = new JsonArray();
        parent[propertyName] = array;
        return array;
    }

    private static JsonObject EnsureObject(JsonObject parent, string propertyName)
    {
        if (parent[propertyName] is JsonObject existing)
        {
            return existing;
        }

        var obj = new JsonObject();
        parent[propertyName] = obj;
        return obj;
    }
}
