# Changelog

All notable changes to **Tokyo Night PowerShell Theme** are documented here.

## [v1.1.0] - 2026-12-27

### Added
- **64-bit & 32-bit Offline Installers:** Self-contained single-file builds (`TokyoNightSetup-x64.exe` and `TokyoNightSetup-x86.exe`) with `SHA256SUMS.txt` verification via `tools/Build-Release.ps1`.
- **Automatic Update Engine:** Background & on-demand GitHub Releases check (`UpdateService`), PE executable verification, architecture-aware asset selection, and `--update` CLI support.
- **Start Menu / Shortcut Console Sync:** `ConsoleShortcutService` patches `NT_CONSOLE_PROPS` inside PowerShell `.lnk` shortcuts (`Start Menu`, `TaskBar`, `Desktop`) so native console launches apply `#16161E` Tokyo Night colors immediately, and restores original bytes on uninstall.
- **Pro Custom UI Polish:** Custom Tokyo Night rounded `ScrollBar` and `ProgressBar` templates, version & architecture badges, and an inline update notification banner.
- **GitHub Actions CI/CD:** Automated `.NET 10` test runner and release asset publisher (`.github/workflows/ci-release.yml`).

### Fixed
- **Open PowerShell Button:** Fixed `ResolvePowerShellExecutable` checking `!Path.IsPathRooted("pwsh.exe")`, which previously attempted to launch `pwsh.exe` on systems with only Windows PowerShell 5.1 installed.
- **PowerShell 5.1 Profile Compatibility:** Mapped `Default` to `DefaultTokenColor` in `PSReadLine 2.0.0`, guarded `PredictionSource`/`PredictionViewStyle`, eliminated startup `$Error` entries (`PSStyle` `-ErrorAction Ignore`), and ensured `$?` initializes cleanly (`#9ECE6A` green prompt).
- **VirtualTerminalLevel Sync:** Explicitly writes `VirtualTerminalLevel = 1` under `HKCU\Console` subkeys for 24-bit TrueColor rendering.

## [v1.0.0] - 2026-12-27

### Added
- Initial C# WPF offline installer (`TokyoNightInstaller`) with frameless Tokyo Night UI, live terminal preview, multi-size PNG-in-ICO icon (`16–256 px`), Windows *Installed Apps* registration, `install-state.json` manifest, and unit test suite.
