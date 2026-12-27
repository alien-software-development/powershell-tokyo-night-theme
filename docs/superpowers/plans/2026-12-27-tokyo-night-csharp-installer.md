# Tokyo Night PowerShell Theme — C# Offline Installer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a 100% offline, self-contained single-file C# WPF installer (`dist/TokyoNightSetup.exe`) with a custom Tokyo Night UI and pro multi-resolution `.ico` icon that automatically installs, registers, and applies the Tokyo Night PowerShell theme (and cleanly uninstalls/restores backups).

**Architecture:** A `.NET 10` (`net10.0-windows`, `UseWPF=true`) solution under `installer/` with pure-C# services (`ProfileThemeService`, `ConsoleRegistryService`, `WindowsTerminalService`, `AppInstallService`, `InstallOrchestrator`) separated cleanly from the WPF `MainViewModel` and `MainWindow` so all theme, backup, registry, JSON, and manifest logic is unit-tested against isolated temp directories and scratch registry keys. A reproducible icon generator script under `tools/` produces the multi-frame PNG-in-ICO `app-icon.ico`.

**Tech Stack:** .NET 10 SDK (`10.0.404`), C# 13, WPF, `System.Text.Json.Nodes`, `Microsoft.Win32.Registry`, xUnit, PowerShell (`System.Drawing`) for `.ico` generation.

**Spec:** [2026-12-27-tokyo-night-csharp-installer-design.md](../specs/2026-12-27-tokyo-night-csharp-installer-design.md)

## Global Constraints

- Target framework: `net10.0-windows`, `UseWPF=true`, `win-x64` self-contained single-file (`PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true`, `SelfContained=true`).
- Strictly per-user (`HKCU`, `Documents`, `%LOCALAPPDATA%`, `%APPDATA%`); never require UAC / Administrator elevation or write to `HKLM` / `Program Files`.
- 100% offline; zero runtime network calls, telemetry, or external NuGet dependencies beyond test packages (`xunit`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`).
- Leave existing root scripts (`Apply-Theme.ps1`, `Apply-Theme.bat`, `Apply-PowerShell-Theme.bat`, `Sync-Git.ps1`) untouched and working.
- Exact palette/profile parity with `Apply-Theme.ps1`, plus `install-state.json` snapshot/manifest for clean partial selection, Manager Mode, and Uninstall.
- Multi-resolution `app-icon.ico` embedding `16, 24, 32, 48, 64, 128, 256` px PNG frames.

## Review Focus

- Windows Terminal `settings.json` with `//` comments, trailing commas, or missing `schemes`/`profiles`/`defaults` nodes must parse, patch, and serialize cleanly without losing user settings (tested in Task 4).
- Re-running Install when Tokyo Night is already active must not overwrite the original non-Tokyo-Night profile `.bak_*` backup or pre-install `HKCU\Console` snapshot (tested in Tasks 2 and 3).
- `HKCU\Console` subkey names containing `%SystemRoot%` must be written with literal `%SystemRoot%` characters rather than expanding `C:\Windows` (tested in Task 3).
- Corrupt `settings.json` or an unwritable target must report a clear error/warning without crashing other targets or corrupting `install-state.json` (tested in Tasks 4 and 5).
- Running Re-apply or Uninstall directly from the installed binary path (`%LOCALAPPDATA%\TokyoNightPowerShellTheme\TokyoNightTheme.exe`) must skip self-copy (no file-in-use error) and schedule post-exit directory cleanup on uninstall (tested in Task 5).

---

### Task 1: Pro Multi-Size Icon Generator & .NET 10 Solution Scaffold

**Files:**
- Create: `tools/Generate-AppIcon.ps1`
- Create: `assets/app-icon.ico`
- Create: `installer/TokyoNightInstaller.sln`
- Create: `installer/TokyoNightInstaller/TokyoNightInstaller.csproj`
- Create: `installer/TokyoNightInstaller/Assets/app-icon.ico`
- Create: `installer/TokyoNightInstaller.Tests/TokyoNightInstaller.Tests.csproj`

**Interfaces:**
- Produces: `assets/app-icon.ico`, `installer/TokyoNightInstaller/Assets/app-icon.ico`, compilable `installer/TokyoNightInstaller.sln`.

- [ ] **Step 1: Write `tools/Generate-AppIcon.ps1`**
  Create a deterministic PowerShell script using `System.Drawing` (`Graphics`, `SmoothingMode.AntiAlias`, `LinearGradientBrush`) to render the Tokyo Night rounded squircle tile (`#16161E` → `#1F2335`), gradient border (`#7AA2F7` → `#BB9AF7`), subtle glow, and crisp `>_` glyph (`#7AA2F7`/`#7DCFFF` chevron + `#9ECE6A` cursor block) at sizes `16, 24, 32, 48, 64, 128, 256`, and pack all 7 PNG frames into a standard multi-image `.ico` binary (`ICONDIR` + `ICONDIRENTRY` table + raw PNG chunks). Output to `assets/app-icon.ico` and copy to `installer/TokyoNightInstaller/Assets/app-icon.ico`.

- [ ] **Step 2: Run icon generator and verify ICO header & 7 PNG frames**
  Run:
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\Generate-AppIcon.ps1
  ```
  Verify via PowerShell byte inspection that `assets/app-icon.ico` starts with `00 00 01 00 07 00` (type `1`, count `7`) and has dimensions `16, 24, 32, 48, 64, 128, 256`.

- [ ] **Step 3: Scaffold `installer/` solution, app csproj, and test csproj**
  Use `$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe` to create:
  - `installer/TokyoNightInstaller.sln`
  - `installer/TokyoNightInstaller/TokyoNightInstaller.csproj` (`OutputType=WinExe`, `TargetFramework=net10.0-windows`, `UseWPF=true`, `Nullable=enable`, `ImplicitUsings=enable`, `ApplicationIcon=Assets\app-icon.ico`, `<Resource Include="Assets\app-icon.ico" />`, assembly metadata for `Alien Software Development`, version `1.0.0`).
  - `installer/TokyoNightInstaller.Tests/TokyoNightInstaller.Tests.csproj` (`TargetFramework=net10.0-windows`, `IsPackable=false`, `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, project reference to `TokyoNightInstaller.csproj`).
  *(Note: Keep minimal valid `App.xaml` + `MainWindow.xaml` stub only if needed for initial build check, or add a placeholder class so `dotnet build` succeeds).*

- [ ] **Step 4: Verify solution builds cleanly**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" build installer/TokyoNightInstaller.sln`
  Expected: `Build succeeded.` with 0 errors.

---

### Task 2: Theme Definitions, Install State Models & ProfileThemeService (TDD)

**Files:**
- Create: `installer/TokyoNightInstaller/Models/InstallState.cs`
- Create: `installer/TokyoNightInstaller/Services/ThemeDefinitions.cs`
- Create: `installer/TokyoNightInstaller/Services/ProfileThemeService.cs`
- Test: `installer/TokyoNightInstaller.Tests/ProfileThemeServiceTests.cs`

**Interfaces:**
- Produces:
  - `InstallState` (`SelectedTargets`, `ConsoleSnapshots`, `WindowsTerminalBackups`, `InstalledAtUtc`, `AppVersion`)
  - `SelectedTargets` (`bool Profiles`, `bool ConsoleRegistry`, `bool WindowsTerminal`, `bool CreateBackups`)
  - `ThemeDefinitions.ProfileScriptContent` (`string`, verbatim match with `Apply-Theme.ps1` `$profileContent`)
  - `ThemeDefinitions.ProfileMarker` (`"Tokyo Night Cohesive Dark Theme"`)
  - `ThemeDefinitions.ConsoleColorTableValues` (`IReadOnlyDictionary<string, int>`)
  - `ThemeDefinitions.ConsoleSubkeys` (`IReadOnlyList<string>`)
  - `ThemeDefinitions.ConsoleUninstallSubkeys` (`IReadOnlyList<string>`)
  - `ThemeDefinitions.TokyoNightSchemeJson()` (`JsonObject`)
  - `ProfileThemeService`:
    - `IReadOnlyList<string> Apply(IEnumerable<string> documentRoots, bool createBackup, Action<string>? log = null)`
    - `IReadOnlyList<string> Restore(IEnumerable<string> documentRoots, Action<string>? log = null)`
    - `static IReadOnlyList<string> GetDefaultDocumentRoots()`

- [ ] **Step 1: Write failing unit tests in `ProfileThemeServiceTests.cs`**
  Cover:
  1. `Apply_CreatesBothPowerShellProfiles_WithUtf8Bom`: given a temp document root, writes `PowerShell\Microsoft.PowerShell_profile.ps1` and `WindowsPowerShell\Microsoft.PowerShell_profile.ps1` containing `Tokyo Night Cohesive Dark Theme` and UTF-8 BOM (`EF BB BF`).
  2. `Apply_CreatesBackupForExistingCustomProfile_AndSkipsDuplicateBackupWhenAlreadyTokyoNight`: creates `.bak_*` on first apply when custom content exists; second `Apply` does not create a second `.bak_*`.
  3. `Apply_SkipsBackup_WhenCreateBackupIsFalse`: overwrites existing custom profile without creating `.bak_*`.
  4. `Restore_RestoresNewestBackup_OrDeletesProfileIfNoBackup`: restores newest `.bak_*` when present, deletes profile when no `.bak_*` exists.

- [ ] **Step 2: Run tests to verify failure**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter ProfileThemeServiceTests`
  Expected: FAIL (types not yet implemented).

- [ ] **Step 3: Implement `Models/InstallState.cs`, `Services/ThemeDefinitions.cs`, and `Services/ProfileThemeService.cs`**
  Copy the exact `$profileContent`, 19 `HKCU\Console` DWORD constants, 7 console subkeys, and `"Tokyo Night"` Windows Terminal scheme verbatim from `Apply-Theme.ps1`. Ensure `ProfileThemeService` deduplicates document roots case-insensitively and handles per-file IO errors gracefully via logging/reporting.

- [ ] **Step 4: Run tests to verify pass**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter ProfileThemeServiceTests`
  Expected: PASS (4 passed, 0 failed).

---

### Task 3: ConsoleRegistryService with Pre-Install Snapshot & Clean Restore (TDD)

**Files:**
- Create: `installer/TokyoNightInstaller/Services/ConsoleRegistryService.cs`
- Test: `installer/TokyoNightInstaller.Tests/ConsoleRegistryServiceTests.cs`

**Interfaces:**
- Consumes: `ThemeDefinitions.ConsoleColorTableValues`, `ThemeDefinitions.ConsoleSubkeys`, `ThemeDefinitions.ConsoleUninstallSubkeys`, `InstallState`, `ConsoleKeySnapshot`
- Produces:
  - `ConsoleRegistryService`:
    - `void Apply(RegistryKey hiveRoot, string consoleRootPath, InstallState state, Action<string>? log = null)`
    - `void Restore(RegistryKey hiveRoot, string consoleRootPath, InstallState state, Action<string>? log = null)`
    - `bool IsApplied(RegistryKey hiveRoot, string consoleRootPath)`

- [ ] **Step 1: Write failing unit tests in `ConsoleRegistryServiceTests.cs`**
  Using an isolated scratch path `Software\TokyoNightInstallerTests\<Guid>` under `Registry.CurrentUser` (cleaned up in `Dispose()`):
  1. `Apply_WritesAll19Dwords_AndLiteralSystemRootSubkeys`: verifies `ColorTable00` (`1971734`), `CursorColor` (`16228986`), `ScreenColors` (`7`), etc. and checks `%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe` exists literally (not expanded).
  2. `Apply_ThenRestore_RestoresPreExistingValues_AndDeletesNewlyCreatedKeys`: pre-populates `ColorTable00 = 123` on base console key, applies theme, verifies overwrite, re-applies once (asserting original snapshot `123` is NOT overwritten by `1971734`), then calls `Restore` and asserts base `ColorTable00 == 123` and created subkeys (`pwsh`, `pwsh.exe`, `%SystemRoot%...`) are deleted cleanly.

- [ ] **Step 2: Run tests to verify failure**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter ConsoleRegistryServiceTests`
  Expected: FAIL.

- [ ] **Step 3: Implement `Services/ConsoleRegistryService.cs`**
  Snapshot each subkey into `state.ConsoleSnapshots` **only if not already snapshotted** (preserving original pre-Tokyo-Night values on re-apply). Write all 19 `RegistryValueKind.DWord` values. On `Restore`, restore prior values or delete newly added properties/subkeys, plus remove `ConsoleUninstallSubkeys`.

- [ ] **Step 4: Run tests to verify pass**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter ConsoleRegistryServiceTests`
  Expected: PASS.

---

### Task 4: WindowsTerminalService (TDD)

**Files:**
- Create: `installer/TokyoNightInstaller/Services/WindowsTerminalService.cs`
- Test: `installer/TokyoNightInstaller.Tests/WindowsTerminalServiceTests.cs`

**Interfaces:**
- Consumes: `ThemeDefinitions.TokyoNightSchemeJson()`, `InstallState`, `WindowsTerminalBackupState`
- Produces:
  - `WindowsTerminalService`:
    - `IReadOnlyList<string> DetectInstalledSettingsPaths()`
    - `int Apply(IEnumerable<string> settingsPaths, bool createBackup, InstallState state, Action<string>? log = null)`
    - `int Restore(IEnumerable<string> settingsPaths, InstallState state, Action<string>? log = null)`

- [ ] **Step 1: Write failing unit tests in `WindowsTerminalServiceTests.cs`**
  1. `Apply_ParsesJsonWithCommentsAndTrailingCommas_PreservesOtherSchemes_AndSetsDefault`: verifies existing `"One Half Dark"` scheme and profiles remain intact, `"Tokyo Night"` is added once (no duplicate on re-apply), `profiles.defaults.colorScheme == "Tokyo Night"`, and backup file is created.
  2. `Apply_CreatesMissingSchemesAndDefaultsNodes`: handles minimal `{}` `settings.json`.
  3. `Apply_ThenRestore_RestoresPriorColorScheme_AndRemovesAddedScheme`: when prior `colorScheme` was `"Campbell"`, `Restore` puts `"Campbell"` back and removes `"Tokyo Night"` from `schemes`.
  4. `Apply_InvalidJson_LogsWarningAndDoesNotThrow`: malformed JSON logs warning and returns `0` without crashing.

- [ ] **Step 2: Run tests to verify failure**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter WindowsTerminalServiceTests`
  Expected: FAIL.

- [ ] **Step 3: Implement `Services/WindowsTerminalService.cs`**
  Use `JsonNode.Parse` with `JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }` and `JsonSerializerOptions { WriteIndented = true }`. Record prior `colorScheme` and whether `"Tokyo Night"` already existed in `state.WindowsTerminalBackups` before modifying.

- [ ] **Step 4: Run tests to verify pass**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter WindowsTerminalServiceTests`
  Expected: PASS.

---

### Task 5: AppInstallService, Manifest Persistence & InstallOrchestrator (TDD)

**Files:**
- Create: `installer/TokyoNightInstaller/Services/AppInstallService.cs`
- Create: `installer/TokyoNightInstaller/Services/InstallOrchestrator.cs`
- Test: `installer/TokyoNightInstaller.Tests/InstallOrchestratorTests.cs`

**Interfaces:**
- Consumes: `ProfileThemeService`, `ConsoleRegistryService`, `WindowsTerminalService`, `InstallState`
- Produces:
  - `InstallEnvironment` (record holding `InstallDir`, `InstalledExePath`, `StateFilePath`, `ShortcutPath`, `UninstallRegistryKeyPath`, `RegistryHiveRoot`, `ConsoleRegistryBasePath`, `DocumentRoots`, `WindowsTerminalPaths`)
  - `AppInstallService`:
    - `bool IsInstalled(InstallEnvironment env)`
    - `InstallState LoadState(InstallEnvironment env)`
    - `void SaveState(InstallEnvironment env, InstallState state)`
    - `void RegisterInstallation(InstallEnvironment env, string sourceExePath, Action<string>? log = null)`
    - `void UnregisterInstallation(InstallEnvironment env, bool scheduleSelfDelete, Action<string>? log = null)`
  - `InstallOrchestrator`:
    - `Task<OperationResult> InstallAndApplyAsync(InstallEnvironment env, SelectedTargets targets, string sourceExePath, IProgress<InstallProgress>? progress = null, CancellationToken ct = default)`
    - `Task<OperationResult> UninstallAsync(InstallEnvironment env, bool scheduleSelfDelete, IProgress<InstallProgress>? progress = null, CancellationToken ct = default)`

- [ ] **Step 1: Write failing unit tests in `InstallOrchestratorTests.cs`**
  Using an `InstallEnvironment` pointing strictly to temp directories + isolated `HKCU\Software\TokyoNightInstallerTests\<Guid>`:
  1. `InstallAndApplyAsync_CopiesBinary_WritesManifest_RegistersUninstallKey_AndAppliesAllTargets`: verifies exe copy, `install-state.json` persistence, `UninstallString` / `QuietUninstallString` / `DisplayIcon` registry values, Start Menu `.lnk` creation, and all 3 theme targets applied.
  2. `InstallAndApplyAsync_WhenSourceEqualsDestination_SkipsSelfCopyWithoutError`: simulates Re-apply running directly from `InstalledExePath`.
  3. `UninstallAsync_RevertsAllTargets_DeletesUninstallKeyAndShortcut`: verifies full clean teardown.
  4. `InstallAndApplyAsync_PartialSelection_OnlyAppliesSelectedTargets_AndPersistsSelection`: unchecking `WindowsTerminal` skips `settings.json` modification and persists `WindowsTerminal = false` in `install-state.json`.

- [ ] **Step 2: Run tests to verify failure**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests --filter InstallOrchestratorTests`
  Expected: FAIL.

- [ ] **Step 3: Implement `Services/AppInstallService.cs` and `Services/InstallOrchestrator.cs`**
  Implement native COM `IShellLinkW` / `IPersistFile` shortcut creator (with `[ComImport]` interfaces, no NuGet dependencies), `Path.GetFullPath` case-insensitive equality check before `File.Copy`, atomic `install-state.json` write, and detached `cmd.exe /c timeout /t 2 /nobreak >nul & rmdir /s /q "..."` when `scheduleSelfDelete == true`.

- [ ] **Step 4: Run tests to verify pass**
  Run: `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.Tests`
  Expected: ALL unit tests PASS.

---

### Task 6: Pro Custom Tokyo Night WPF UI, CLI Entrypoint & Offline Single-File Publish

**Files:**
- Create: `installer/TokyoNightInstaller/ViewModels/MainViewModel.cs`
- Create: `installer/TokyoNightInstaller/Views/MainWindow.xaml`
- Create: `installer/TokyoNightInstaller/Views/MainWindow.xaml.cs`
- Create: `installer/TokyoNightInstaller/App.xaml`
- Create: `installer/TokyoNightInstaller/App.xaml.cs`
- Create: `dist/TokyoNightSetup.exe` (build artifact)
- Modify: `README.md` (add C# Offline Installer section & build command, preserving existing sections)

**Interfaces:**
- Consumes: `InstallOrchestrator`, `AppInstallService`, `InstallEnvironment`, `SelectedTargets`, `ThemeDefinitions`
- Produces:
  - `AppMode` (`Installer`, `AutoInstall`, `SilentInstall`, `Manager`, `UninstallConfirm`, `SilentUninstall`)
  - `dist/TokyoNightSetup.exe` (self-contained single-file `win-x64` binary)

- [ ] **Step 1: Implement `ViewModels/MainViewModel.cs`**
  Implement `INotifyPropertyChanged`, lightweight `RelayCommand` / `AsyncRelayCommand`, step items (`Profiles`, `Console Registry`, `Windows Terminal`, `App Registration`), target checkboxes, status banner, activity log lines, and commands (`InstallCommand`, `UninstallCommand`, `CancelUninstallCommand`, `OpenPowerShellCommand`). Auto-trigger `InstallCommand` on loaded when `AppMode == AutoInstall`.

- [ ] **Step 2: Implement `Views/MainWindow.xaml` and `MainWindow.xaml.cs`**
  Build the pro frameless rounded Tokyo Night UI (`860×540`, `#16161E` base, `#1A1B26` cards, `#292E42` borders, `#7AA2F7 → #BB9AF7` gradient CTA & progress bar, custom draggable title bar with `Assets/app-icon.ico`, left column targets + progress + actions, right column live syntax-colored PowerShell terminal preview + 8-color Tokyo Night swatch bar + activity log/results).

- [ ] **Step 3: Implement `App.xaml` and `App.xaml.cs`**
  Parse `--install`, `--auto`, `--silent`, `--uninstall` CLI flags:
  - `--silent` with `--uninstall` -> headless `UninstallAsync` (no window, exit code `0`/`1`).
  - `--silent` (default or with `--install`) -> headless `InstallAndApplyAsync` (no window, exit code `0`/`1`).
  - GUI modes -> detect `IsInstalled` and open `MainWindow` in `Installer`, `AutoInstall`, `Manager`, or `UninstallConfirm` mode.

- [ ] **Step 4: Run full test suite and publish single-file offline `dist/TokyoNightSetup.exe`**
  Run:
  ```powershell
  & "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test installer/TokyoNightInstaller.sln -c Release
  & "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" publish installer/TokyoNightInstaller/TokyoNightInstaller.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
  Rename-Item -Path dist/TokyoNightInstaller.exe -NewName TokyoNightSetup.exe -Force
  ```
  Verify `dist/TokyoNightSetup.exe` exists, is self-contained single-file, has the embedded icon & version info (`(Get-Item dist/TokyoNightSetup.exe).VersionInfo`), and test launching/inspecting cleanly.

- [ ] **Step 5: Update `README.md` with C# Offline Installer usage & build docs**
  Document `dist/TokyoNightSetup.exe`, CLI switches (`--install`, `--silent`, `--uninstall`), and `dotnet publish` command without altering existing PowerShell/Batch sections.
