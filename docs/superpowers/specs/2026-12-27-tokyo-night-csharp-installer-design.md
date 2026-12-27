# Tokyo Night PowerShell Theme — C# Offline Installer Design

**Date:** 2026-12-27
**Status:** Approved
**Target Platform:** Windows 10 / Windows 11 (x64, per-user, no UAC elevation)
**Toolchain:** .NET 10 SDK (`net10.0-windows`, WPF, self-contained single-file publish)

---

## 1. Intent & Why

Turn the existing PowerShell/Batch Tokyo Night theme engine ([Apply-Theme.ps1](../../../Apply-Theme.ps1)) into a polished, **100% offline C# WPF installer executable** (`TokyoNightSetup.exe`) with a custom Tokyo Night interface and a professional multi-resolution `.ico` icon.

When a user installs the application, it **automatically applies** the Tokyo Night theme across all detected PowerShell environments without requiring manual script execution, ExecutionPolicy changes, internet connectivity, or a pre-installed .NET runtime.

---

## 2. Approaches Considered

1. **Approach 1 (Selected): Standalone Self-Contained C# WPF Installer (`.exe`)**
   - A single self-contained `.NET 10` WPF executable (`TokyoNightSetup.exe`) that acts as both the custom installer and (once installed) the theme manager/uninstaller.
   - **Pros:** Zero external wrapper UI (full Tokyo Night aesthetic from first launch to finish), 100% offline single `.exe`, native C# implementation of all theme tasks, built-in Windows *Installed Apps* integration.
   - **Cons:** Self-contained `.NET 10` single-file binary is larger (~70–90 MB) because the .NET Desktop Runtime is embedded.
2. **Approach 2: C# WPF App + Inno Setup Offline Wrapper (`Setup.exe`)**
   - Packages the C# app inside Inno Setup (`ISCC.exe`) for LZMA2 compression (~45–55 MB).
   - **Pros:** Smaller download, built-in Inno wizard scaffolding.
   - **Cons:** Users see a generic Windows installer wizard before/around the custom Tokyo Night UI, diluting the custom installer design.

---

## 3. Goals, Non-Goals, and Anti-Goals

### Goals
- **100% Offline Single-File `.exe`:** Self-contained `win-x64` publish (`PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true`, `SelfContained=true`). Works on clean Windows 10/11 machines.
- **Automatic Theme Application on Install:** Installing automatically applies:
  1. PowerShell 7+ and Windows PowerShell 5.1 profiles (`Microsoft.PowerShell_profile.ps1`) with automatic timestamped backups (`.bak_yyyyMMdd_HHmmss`).
  2. Windows Console `HKCU\Console` 16-color palette, cursor color, and screen/popup colors.
  3. Windows Terminal `settings.json` `"Tokyo Night"` scheme injection and default profile assignment (Stable, Preview, and Unpackaged).
- **Pro Custom Installer Design:** Frameless, dark rounded WPF window styled with the exact Tokyo Night palette (`#16161E` base, `#1A1B26` cards, `#292E42` borders, `#7AA2F7` / `#BB9AF7` / `#9ECE6A` / `#C0CAF5` accents), live syntax-highlighted PowerShell preview, component toggles, step-by-step progress feedback, and post-install launch option.
- **Pro Application Icon:** Custom multi-resolution `.ico` (`16, 24, 32, 48, 64, 128, 256` px) matching the dark terminal + Tokyo Night gradient aesthetic in `assets/banner.png`, embedded as the `.exe` icon, window icon, Start Menu shortcut icon, and Windows *Installed Apps* icon.
- **Clean Install / Re-apply / Uninstall Lifecycle:** Installs to `%LOCALAPPDATA%\TokyoNightPowerShellTheme\`, registers a per-user Start Menu shortcut and Windows Uninstall entry, and cleanly restores backups / reverts registry & Windows Terminal changes on uninstall.

### Non-Goals & Anti-Goals
- **No UAC / Admin Requirement:** Never write to `HKLM` or `Program Files`. All installation and theme operations are strictly per-user (`HKCU`, `Documents`, `%LOCALAPPDATA%`, `%APPDATA%`).
- **No Network Calls:** No telemetry, update checks, or runtime downloads.
- **Do Not Break Existing Scripts:** Leave `Apply-Theme.ps1`, `Apply-Theme.bat`, and `Sync-Git.ps1` intact in the repository root.

---

## 4. Architecture & Project Layout

All C# source code lives in a dedicated `installer/` directory inside the repository, with compiled output placed in `dist/`:

```text
powershell-tokyo-night-theme-main/
├── assets/
│   ├── banner.png                         # Existing banner
│   └── app-icon.ico                       # Generated pro multi-size icon (source asset)
├── installer/
│   ├── TokyoNightInstaller.sln
│   ├── TokyoNightInstaller/
│   │   ├── TokyoNightInstaller.csproj     # net10.0-windows, UseWPF=true, ApplicationIcon
│   │   ├── App.xaml / App.xaml.cs         # CLI arg parsing (--install, --uninstall, --silent)
│   │   ├── Assets/
│   │   │   └── app-icon.ico               # Embedded application & window icon
│   │   ├── Services/
│   │   │   ├── ThemeDefinitions.cs        # Exact profile template, palette, WT scheme JSON
│   │   │   ├── ProfileThemeService.cs     # PS 7 & PS 5.1 profile backup/write/restore
│   │   │   ├── ConsoleRegistryService.cs  # HKCU\Console color tables write/cleanup
│   │   │   ├── WindowsTerminalService.cs  # settings.json scheme injection/revert
│   │   │   ├── AppInstallService.cs       # Self-copy, Start Menu .lnk, HKCU Uninstall key, self-delete
│   │   │   └── InstallOrchestrator.cs     # Coordinates install/uninstall steps + progress events
│   │   ├── ViewModels/
│   │   │   └── MainViewModel.cs           # State machine (Ready / Installing / Installed / Uninstalling / Error)
│   │   └── Views/
│   │       └── MainWindow.xaml / .cs      # Custom frameless Tokyo Night WPF UI
│   └── TokyoNightInstaller.Tests/
│       └── ...                            # xUnit tests using isolated temp dirs / test registry/JSON
├── tools/
│   └── Generate-AppIcon.ps1 (or C# tool)  # Reproducible generator for multi-size app-icon.ico
└── dist/
    └── TokyoNightSetup.exe                # Published single-file offline installer
```

---

## 5. Detailed Behavior Specifications

### 5.1 CLI Modes & Launch Behavior
`App.xaml.cs` parses command-line arguments on startup:
- **No arguments (double-click):**
  - Launches the custom WPF window.
  - Detects current state via `%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe` and `install-state.json` *(design call)*: if present, starts in **Manager Mode** (showing "Installed", pre-populated with previously selected targets, with **Re-apply Theme**, **Open PowerShell**, and **Uninstall** actions). Otherwise starts in **Installer Mode** with **Install & Apply Theme** ready.
- **`--install` / `--auto`:**
  - Launches the WPF window and **immediately starts** the install + theme-apply sequence automatically (showing live progress, then the completion screen).
- **`--install --silent` (or `--silent`):**
  - Runs headless without showing a window: installs to `%LOCALAPPDATA%\TokyoNightPowerShellTheme\`, registers Uninstall/Start Menu, applies all theme targets, and exits `0` on success (`1` on error).
- **`--uninstall` (plus optional `--silent`):**
  - Triggered from Windows *Installed Apps* (`UninstallString`) or CLI.
  - **In GUI mode (`--uninstall` without `--silent`)** *(design call)*: opens the Tokyo Night window directly on a clean **Uninstall Confirmation** prompt (*"Restore your previous PowerShell settings and remove Tokyo Night?"* with **Confirm Uninstall** / **Cancel**), then runs uninstall and shows completion.
  - **In Silent mode (`--uninstall --silent`, used by `QuietUninstallString`)**: runs immediately without UI, exits `0` on success (`1` on error).
  - Reverts profile backups, restores `HKCU\Console` from the saved snapshot (or deletes subkeys created during install), reverts Windows Terminal `colorScheme` from `install-state.json`, removes Start Menu shortcut & Uninstall registry key, and schedules deletion of `%LOCALAPPDATA%\TokyoNightPowerShellTheme\` after process exit.

### 5.2 Theme Engine Parity with `Apply-Theme.ps1`
1. **`ProfileThemeService`**
   - Targets `[Environment.GetFolderPath(SpecialFolder.MyDocuments)]` and `%USERPROFILE%\Documents` (deduplicated case-insensitively).
   - For each root, updates `PowerShell\Microsoft.PowerShell_profile.ps1` and `WindowsPowerShell\Microsoft.PowerShell_profile.ps1`.
   - Backup: if the file exists, backup is enabled, and the existing file does **not** contain `"Tokyo Night Cohesive Dark Theme"`, copies to `<file>.bak_yyyyMMdd_HHmmss`.
   - Writes the exact profile template from `Apply-Theme.ps1` encoded as UTF-8 (`new UTF8Encoding(true)`).
   - Uninstall: finds the newest `<leaf>.bak*` in the profile directory and restores it, or deletes the profile file if no backup exists.
2. **`ConsoleRegistryService`**
   - Before writing, snapshots any existing `HKCU\Console` and PowerShell subkey existence + prior DWORD values into `install-state.json` *(design call — cleaner than leaving `HKCU\Console` and `%SystemRoot%` keys permanently modified on uninstall)*.
   - Writes the exact 16 `ColorTable00`–`ColorTable15`, `ScreenColors` (`7`), `PopupColors` (`7`), and `CursorColor` (`16228986`) `REG_DWORD` values under `HKCU\Console` and the 6 PowerShell subkeys:
     - `Console`
     - `Console\%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe`
     - `Console\%SystemRoot%_SysWOW64_WindowsPowerShell_v1.0_powershell.exe`
     - `Console\Windows PowerShell`
     - `Console\PowerShell`
     - `Console\pwsh`
     - `Console\pwsh.exe`
   - Important: registry subkey names use literal `%SystemRoot%` (not expanded).
   - Uninstall: restores previously existing values from the snapshot (or removes properties/subkeys that did not exist before install), and removes the 4 named PowerShell subkeys (`Windows PowerShell`, `PowerShell`, `pwsh`, `pwsh.exe`).
3. **`WindowsTerminalService`**
   - Checks Stable (`Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json`), Preview (`Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json`), and Unpackaged (`Microsoft\Windows Terminal\settings.json`) under `%LOCALAPPDATA%`.
   - Parses with `System.Text.Json.Nodes.JsonNode.Parse` allowing comments and trailing commas (`JsonCommentHandling.Skip`, `AllowTrailingCommas = true`).
   - Records prior `profiles.defaults.colorScheme` (if any) in `install-state.json` and creates a timestamped backup `settings.json.bak_yyyyMMdd_HHmmss` (when backup is enabled), ensures `schemes` array exists, replaces/inserts the `"Tokyo Night"` color scheme, and sets `profiles.defaults.colorScheme = "Tokyo Night"`.
   - Uninstall: restores prior `profiles.defaults.colorScheme` (or removes it if none existed) when currently set to `"Tokyo Night"`, and removes the `"Tokyo Night"` scheme if added by this installer.

### 5.3 App Self-Installation, State Manifest & Windows Registration (`AppInstallService`)
- **Install Folder:** `%LOCALAPPDATA%\TokyoNightPowerShellTheme\`
- **Installed Binary:** `%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe` (copied from `Environment.ProcessPath`).
- **Install State Manifest (`install-state.json`)** *(design call)*: stored in `%LOCALAPPDATA%\TokyoNightPowerShellTheme\install-state.json` to persist which targets were enabled (Profiles, Console Registry, Windows Terminal), pre-install `HKCU\Console` registry snapshots, and prior Windows Terminal `colorScheme` state so partial selections, Manager Mode re-apply, and clean Uninstall work accurately.
- **Start Menu Shortcut:** `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Tokyo Night PowerShell Theme.lnk` created via native COM `IShellLinkW` / `IPersistFile` (no third-party NuGet dependencies).
- **Windows Installed Apps Entry:** `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\TokyoNightPowerShellTheme`
  - `DisplayName`: `Tokyo Night PowerShell Theme`
  - `DisplayVersion`: `1.0.0`
  - `Publisher`: `Alien Software Development`
  - `DisplayIcon`: `"%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe",0`
  - `InstallLocation`: `%LOCALAPPDATA%\TokyoNightPowerShellTheme`
  - `UninstallString`: `"%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe" --uninstall`
  - `QuietUninstallString`: `"%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe" --uninstall --silent`
  - `NoModify`: `1` (DWORD), `NoRepair`: `1` (DWORD)

### 5.4 Pro Custom WPF UI Design (`MainWindow.xaml`)
- **Window Chrome:** `WindowStyle="None"`, `AllowsTransparency="True"`, `Background="Transparent"`, `ResizeMode="CanMinimize"`, ~`860×540` px rounded container (`CornerRadius="14"`, `#16161E` background, `1px` `#292E42` border, subtle drop shadow).
- **Custom Title Bar:** App icon (`20×20`), title `Tokyo Night PowerShell Theme` + version pill `v1.0 • Offline`, draggable header, custom minimize (`─`) and close (`✕`) buttons.
- **Two-Column Layout:**
  - **Left Column (Controls & Targets):**
    - Brand subtitle (`Alien Software Development`).
    - Checkboxes with clean custom styling:
      - PowerShell 7 & 5.1 Profiles (`PSReadLine`, `$PSStyle`, Git prompt)
      - Windows Console Registry (`HKCU\Console` 16-color palette)
      - Windows Terminal Integration (auto-detected badge)
      - Create safety backups before modifying
    - Step-by-step live status list / animated progress bar during install or uninstall.
    - Primary gradient CTA button (`Install & Apply Theme` in Installer mode; `Re-apply Theme` + `Uninstall` in Manager mode).
  - **Right Column (Live Terminal Preview):**
    - Mock Windows Terminal / PowerShell card (`#1A1B26` surface, `#292E42` border, macOS/WT-style window dots + `PowerShell` tab).
    - Live syntax-colored sample mirroring `Apply-Theme.ps1` preview (`~/projects (main)` + `Get-ChildItem -Path "C:\Projects" | Where-Object { $_.Length -gt 1000 } # Filter files`).
    - 8-swatch Tokyo Night color strip (`#16161E`, `#7AA2F7`, `#BB9AF7`, `#2AC3DE`, `#9ECE6A`, `#E0AF68`, `#FF9E64`, `#F7768E`) with hover hex tooltips.
    - Activity summary card showing affected paths / backup status once complete, plus **Open PowerShell** button (`pwsh.exe` if available, else `powershell.exe`).

### 5.5 Pro Multi-Size `.ico` Icon (`app-icon.ico`)
- Generated via a reproducible build/asset script (`tools/Generate-AppIcon.ps1` using `System.Drawing` / GDI+ high-DPI anti-aliased rendering with PNG-compressed `.ico` frames) into `assets/app-icon.ico` and copied to `installer/TokyoNightInstaller/Assets/app-icon.ico`.
- **Visual Design:**
  - Rounded squircle dark obsidian tile (`#16161E` to `#1F2335` subtle vertical gradient) with a crisp `1.5px` Tokyo Night gradient rim (`#7AA2F7 → #BB9AF7`).
  - Centered bold `>_` terminal prompt glyph: `>` in vibrant Tokyo Night Blue (`#7AA2F7` → `#7DCFFF`) and `_` cursor block in Neon Green (`#9ECE6A`), with a subtle purple glow accent (`#BB9AF7`).
- **Embedded Sizes:** `16×16`, `24×24`, `32×32`, `48×48`, `64×64`, `128×128`, `256×256` (32-bit ARGB PNG-in-ICO format for crisp scaling across taskbar, Explorer, Start Menu, and Installed Apps).

---

## 6. Verification Plan

1. **Unit Tests (`TokyoNightInstaller.Tests`):**
   - `ProfileThemeService`: verify backup creation on non-Tokyo-Night profiles, idempotency (no duplicate backup if already Tokyo Night), UTF-8 output, and clean restore on uninstall.
   - `WindowsTerminalService`: verify JSON with comments/trailing commas parses cleanly, `"Tokyo Night"` scheme is inserted without overwriting other schemes, `profiles.defaults.colorScheme` is set, and uninstall removes `"Tokyo Night"` cleanly.
   - `ConsoleRegistryService`: verify all 19 DWORD color/screen values map accurately to the exact constants from `Apply-Theme.ps1` (and test against a scratch `HKCU\Software\TokyoNightTest\...` hive key so tests stay isolated).
2. **Build & Publish Verification:**
   - `dotnet test` passes 100%.
   - `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true` produces `dist/TokyoNightSetup.exe` with embedded multi-size icon and zero runtime warnings.
3. **End-to-End Smoke Verification:**
   - Run `dist/TokyoNightSetup.exe --install --silent` (or inspect icon frames + verify `--uninstall --silent` restores original state cleanly, or test against isolated/verified state).
