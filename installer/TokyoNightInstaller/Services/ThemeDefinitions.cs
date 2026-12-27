using System.Text.Json.Nodes;

namespace TokyoNightInstaller.Services;

public static class ThemeDefinitions
{
    public const string ProfileMarker = "Tokyo Night Cohesive Dark Theme";
    public const string WindowsTerminalSchemeName = "Tokyo Night";

    public const string ProfileScriptContent = """
# ==============================================================================
# Tokyo Night Cohesive Dark Theme - Permanent Configuration
# Developed by Alien Software Development (https://aliensoftwaredevelopment.com)
# ==============================================================================

# Ensure UTF-8 Encoding
try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    $OutputEncoding = [System.Text.Encoding]::UTF8
} catch {}

# Force Console Background to Dark (Index 0) and Foreground to Crisp (Index 7)
if ($Host.UI -and $Host.UI.RawUI) {
    try {
        $Host.UI.RawUI.BackgroundColor = 'Black'
        $Host.UI.RawUI.ForegroundColor = 'Gray'
        [Console]::ResetColor()
    } catch {}
}

# ------------------------------------------------------------------------------
# 1. PSReadLine Syntax Highlighting & Predictive IntelliSense
# ------------------------------------------------------------------------------
if (Get-Module -ListAvailable -Name PSReadLine) {
    Import-Module PSReadLine -ErrorAction SilentlyContinue

    $e = [char]27

    # Tokyo Night 24-bit TrueColor Palette:
    # Command: #7aa2f7, Parameter: #bb9af7, Operator: #89ddff, Variable: #ff9e64
    # String: #9ece6a, Number: #e0af68, Type: #2ac3de, Comment: #6e738d
    # Error: #f7768e, Default: #c0caf5, Selection: #33467c / #ffffff
    $desiredColors = @{
        Command                     = "$e[38;2;122;162;247m"
        Parameter                   = "$e[38;2;187;154;247m"
        Operator                    = "$e[38;2;137;221;255m"
        Variable                    = "$e[38;2;255;158;100m"
        String                      = "$e[38;2;158;206;106m"
        Number                      = "$e[38;2;224;175;104m"
        Type                        = "$e[38;2;42;195;222m"
        Comment                     = "$e[38;2;110;115;141m"
        Keyword                     = "$e[38;2;187;154;247m"
        Member                      = "$e[38;2;125;207;255m"
        Emphasis                    = "$e[38;2;255;158;100m"
        Error                       = "$e[38;2;247;118;142m"
        Selection                   = "$e[48;2;51;70;124;38;2;255;255;255m"
        Default                     = "$e[38;2;192;202;245m"
        ContinuationPrompt          = "$e[38;2;110;115;141m"
        InlinePrediction            = "$e[38;2;86;95;137m"
        ListPredictionColor         = "$e[38;2;192;202;245m"
        ListPredictionSelectedColor = "$e[48;2;51;70;124;38;2;255;255;255m"
    }

    $supportedProps = (Get-PSReadLineOption).PSObject.Properties.Name
    $safeColors = @{}
    foreach ($entry in $desiredColors.GetEnumerator()) {
        $candidateName = $entry.Key + "Color"
        $isDefaultToken = ($entry.Key -eq 'Default') -and ($supportedProps -contains 'DefaultTokenColor')
        if ($supportedProps -contains $candidateName -or $supportedProps -contains $entry.Key -or $isDefaultToken) {
            $safeColors[$entry.Key] = $entry.Value
        }
    }

    try {
        Set-PSReadLineOption -Colors $safeColors -ErrorAction SilentlyContinue
    } catch {}

    try {
        Set-PSReadLineKeyHandler -Key UpArrow -Function HistorySearchBackward -ErrorAction SilentlyContinue
        Set-PSReadLineKeyHandler -Key DownArrow -Function HistorySearchForward -ErrorAction SilentlyContinue
        Set-PSReadLineKeyHandler -Key Tab -Function Complete -ErrorAction SilentlyContinue
    } catch {}

    try {
        if ($supportedProps -contains 'PredictionSource') {
            Set-PSReadLineOption -PredictionSource HistoryAndPlugin -ErrorAction Ignore
        }
        if ($supportedProps -contains 'PredictionViewStyle') {
            Set-PSReadLineOption -PredictionViewStyle InlineView -ErrorAction Ignore
        }
    } catch {}
}

# ------------------------------------------------------------------------------
# 2. Host Console Output & Error Theme ($Host.PrivateData)
# ------------------------------------------------------------------------------
if ($Host.PrivateData) {
    try {
        $Host.PrivateData.ErrorForegroundColor    = 'Red'
        $Host.PrivateData.ErrorBackgroundColor    = 'Black'
        $Host.PrivateData.WarningForegroundColor  = 'Yellow'
        $Host.PrivateData.WarningBackgroundColor  = 'Black'
        $Host.PrivateData.DebugForegroundColor    = 'DarkCyan'
        $Host.PrivateData.DebugBackgroundColor    = 'Black'
        $Host.PrivateData.VerboseForegroundColor  = 'DarkGray'
        $Host.PrivateData.VerboseBackgroundColor  = 'Black'
        $Host.PrivateData.ProgressForegroundColor = 'White'
        $Host.PrivateData.ProgressBackgroundColor = 'DarkBlue'
    } catch {}
}

# ------------------------------------------------------------------------------
# 3. PSStyle Formatting (PowerShell 7.2+)
# ------------------------------------------------------------------------------
if (Get-Variable -Name PSStyle -ErrorAction Ignore) {
    try {
        $e = [char]27
        $PSStyle.Formatting.TableHeader = "$e[38;2;187;154;247;1m"
        $PSStyle.Formatting.FormatAccent = "$e[38;2;125;207;255m"
        $PSStyle.Formatting.Error = "$e[38;2;247;118;142m"
        $PSStyle.Formatting.Warning = "$e[38;2;224;175;104m"
        $PSStyle.Formatting.Verbose = "$e[38;2;110;115;141m"
        $PSStyle.Formatting.Debug = "$e[38;2;42;195;222m"

        $PSStyle.FileInfo.Directory = "$e[38;2;122;162;247;1m"
        $PSStyle.FileInfo.SymbolicLink = "$e[38;2;42;195;222m"
        $PSStyle.FileInfo.Executable = "$e[38;2;158;206;106m"
    } catch {}
}

# ------------------------------------------------------------------------------
# 4. Clean & Professional Dark Prompt
# ------------------------------------------------------------------------------
function prompt {
    $e = [char]27
    $reset = "$e[0m"

    $path = ($pwd.Path).Replace($HOME, "~")
    $pathColor = "$e[38;2;122;162;247m"

    $gitBranch = ""
    try {
        $branch = (git branch --show-current 2>$null)
        if ($branch) {
            $gitColor = "$e[38;2;224;175;104m"
            $gitBranch = " $gitColor($branch)$reset"
        }
    } catch {}

    $statusColor = if ($?) { "$e[38;2;158;206;106m" } else { "$e[38;2;247;118;142m" }
    $symbol = ">"

    "$pathColor$path$reset$gitBranch`n$statusColor$symbol$reset "
}

0 -eq 0 | Out-Null
""";

    public static IReadOnlyDictionary<string, int> ConsoleColorTableValues { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["ColorTable00"] = 1971734,   // #16161E (Dark Background)
        ["ColorTable01"] = 10574141,  // #3D59A1
        ["ColorTable02"] = 6999710,   // #9ECE6A
        ["ColorTable03"] = 14598954,  // #2AC3DE
        ["ColorTable04"] = 9336567,   // #F7768E
        ["ColorTable05"] = 1971734,   // #16161E
        ["ColorTable06"] = 16108224,  // #C0CAF5
        ["ColorTable07"] = 16108224,  // #C0CAF5 (Default Foreground Text)
        ["ColorTable08"] = 6834241,   // #414868
        ["ColorTable09"] = 16228986,  // #7AA2F7
        ["ColorTable10"] = 6999710,   // #9ECE6A
        ["ColorTable11"] = 16764797,  // #7DCFFF
        ["ColorTable12"] = 9665279,   // #FF7A93
        ["ColorTable13"] = 16751040,  // #C099FF
        ["ColorTable14"] = 6594303,   // #FF9E64
        ["ColorTable15"] = 16777215,  // #FFFFFF
        ["ScreenColors"] = 7,
        ["PopupColors"] = 7,
        ["CursorColor"] = 16228986,   // #7AA2F7
        ["VirtualTerminalLevel"] = 1
    };

    /// <summary>
    /// Subkeys relative to HKCU\Console. Empty string targets the root Console key itself.
    /// %SystemRoot% is intentionally literal (unexpanded), matching Windows console registry convention.
    /// </summary>
    public static IReadOnlyList<string> ConsoleSubkeys { get; } =
    [
        string.Empty,
        @"%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe",
        @"%SystemRoot%_SysWOW64_WindowsPowerShell_v1.0_powershell.exe",
        "Windows PowerShell",
        "PowerShell",
        "pwsh",
        "pwsh.exe"
    ];

    public static IReadOnlyList<string> ConsoleUninstallSubkeys { get; } =
    [
        "Windows PowerShell",
        "PowerShell",
        "pwsh",
        "pwsh.exe"
    ];

    public static JsonObject TokyoNightSchemeJson() => new()
    {
        ["name"] = WindowsTerminalSchemeName,
        ["background"] = "#16161E",
        ["foreground"] = "#C0CAF5",
        ["cursorColor"] = "#7AA2F7",
        ["selectionBackground"] = "#33467C",
        ["black"] = "#16161E",
        ["blue"] = "#3D59A1",
        ["cyan"] = "#2AC3DE",
        ["green"] = "#9ECE6A",
        ["purple"] = "#8E76F7",
        ["red"] = "#F7768E",
        ["white"] = "#C0CAF5",
        ["yellow"] = "#C0CAF5",
        ["brightBlack"] = "#414868",
        ["brightBlue"] = "#7AA2F7",
        ["brightCyan"] = "#7DCFFF",
        ["brightGreen"] = "#9ECE6A",
        ["brightPurple"] = "#C099FF",
        ["brightRed"] = "#FF7A93",
        ["brightWhite"] = "#FFFFFF",
        ["brightYellow"] = "#FF9E64"
    };
}
