using System.Text.Json.Serialization;

namespace TokyoNightInstaller.Models;

public sealed class SelectedTargets
{
    public bool Profiles { get; set; } = true;
    public bool ConsoleRegistry { get; set; } = true;
    public bool WindowsTerminal { get; set; } = true;
    public bool CreateBackups { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;

    public SelectedTargets Clone() => new()
    {
        Profiles = Profiles,
        ConsoleRegistry = ConsoleRegistry,
        WindowsTerminal = WindowsTerminal,
        CreateBackups = CreateBackups,
        AutoCheckUpdates = AutoCheckUpdates
    };
}

public sealed class ConsoleKeySnapshot
{
    public bool ExistedBefore { get; set; }
    public Dictionary<string, int?> OriginalValues { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class WindowsTerminalBackupState
{
    public bool HadSchemeBefore { get; set; }
    public bool HadDefaultsColorSchemeBefore { get; set; }
    public string? PreviousDefaultColorScheme { get; set; }
    public string? PreviousDefaultColorSchemeJson { get; set; }
}

public sealed class InstallState
{
    public string AppVersion { get; set; } = "1.1.0";
    public DateTimeOffset InstalledAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public SelectedTargets SelectedTargets { get; set; } = new();
    public Dictionary<string, ConsoleKeySnapshot> ConsoleSnapshots { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, WindowsTerminalBackupState> WindowsTerminalBackups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ShortcutConsoleSnapshots { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
