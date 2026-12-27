<p align="center">
  <img src="assets/banner.png" alt="Tokyo Night PowerShell Theme Banner" width="100%" />
</p>

<h1 align="center">🌃 Tokyo Night PowerShell Theme</h1>

<p align="center">
  <strong>An aesthetic, cohesive, and modern Tokyo Night dark theme designed for PowerShell 7+ & Windows PowerShell 5.1.</strong>
</p>

<p align="center">
  <a href="https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest"><img src="https://img.shields.io/github/v/release/alien-software-development/powershell-tokyo-night-theme?color=7AA2F7&label=Release" alt="Latest Release" /></a>
  <a href="https://github.com/alien-software-development/powershell-tokyo-night-theme/actions"><img src="https://img.shields.io/github/actions/workflow/status/alien-software-development/powershell-tokyo-night-theme/ci-release.yml?label=CI" alt="CI Status" /></a>
  <a href="https://github.com/alien-software-development/powershell-tokyo-night-theme"><img src="https://img.shields.io/badge/PowerShell-5.1%20%7C%207%2B-blue?logo=powershell&logoColor=white" alt="PowerShell Version" /></a>
  <a href="https://github.com/alien-software-development/powershell-tokyo-night-theme"><img src="https://img.shields.io/badge/Windows-x64%20%7C%20x86-0078D6?logo=windows&logoColor=white" alt="Platform Architecture" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-green.svg" alt="License" /></a>
  <a href="https://github.com/alien-software-development/powershell-tokyo-night-theme/stargazers"><img src="https://img.shields.io/github/stars/alien-software-development/powershell-tokyo-night-theme?style=flat&color=yellow" alt="Stars" /></a>
</p>

---

## 📥 Direct Download (Offline C# Installer)

| Platform | File | Direct Download URL |
| :--- | :--- | :--- |
| **Windows 64-bit (`x64`)** | `TokyoNightSetup-x64.exe` | [Download x64](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x64.exe) (`https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x64.exe`) |
| **Windows 32-bit (`x86`)** | `TokyoNightSetup-x86.exe` | [Download x86](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x86.exe) (`https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x86.exe`) |
| **Checksums** | `SHA256SUMS.txt` | [Download SHA256SUMS.txt](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/SHA256SUMS.txt) |
| **All Releases** | Release Page | [github.com/.../releases/latest](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest) |

Or download and auto-apply via PowerShell in one command:

```powershell
# 64-bit (x64)
iwr https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x64.exe -OutFile "$env:TEMP\TokyoNightSetup-x64.exe"; & "$env:TEMP\TokyoNightSetup-x64.exe" --install

# 32-bit (x86)
iwr https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x86.exe -OutFile "$env:TEMP\TokyoNightSetup-x86.exe"; & "$env:TEMP\TokyoNightSetup-x86.exe" --install
```

---

## ✨ Overview

Transform your bland blue or grey PowerShell terminal into a sleek, eye-pleasing **Tokyo Night** development environment with a single click.

This repository provides an automated, self-contained configuration installer that configures syntax highlighting, intelligent autocomplete styling, console registries, and optional Windows Terminal color schemes without requiring administrative privileges or tedious manual editing.

---

## ⚡ Features

- 🎨 **24-bit TrueColor Syntax Highlighting**: Custom ANSI escapes tuned for commands, parameters, strings, keywords, numbers, and errors.
- 🔍 **Interactive Selection**: Deep navy selection background (`#33467C`) with crystal white text for crystal clear visibility.
- 💡 **Predictive IntelliSense & History**: Inline and list prediction colors with arrow-key history search (`UpArrow`/`DownArrow`) and tab completion.
- 🌿 **Git-Aware Prompt**: Displays your current directory, active Git branch (highlighted in golden yellow), and status-coded exit indicators.
- 🖥️ **Windows Console & Registry Sync**: Configures `HKCU:\Console` 16-color tables so standard console windows (`conhost.exe`, `powershell.exe`, `pwsh.exe`) inherit true Tokyo Night colors.
- 🪟 **Windows Terminal Integration**: Automatically detects and injects the Tokyo Night color scheme into your Windows Terminal `settings.json`.
- 📦 **1-Click Offline Portability**: Zero dependencies. Runs on any Windows PC via double-click.

---

## 🚀 Quick Start & Installation

### Option 0: Offline C# WPF Installer (64-bit & 32-bit)

Download the self-contained offline executable from [GitHub Releases](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest) (no .NET runtime download or Admin rights required):

- **64-bit Windows:** [`TokyoNightSetup-x64.exe`](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x64.exe)
- **32-bit Windows:** [`TokyoNightSetup-x86.exe`](https://github.com/alien-software-development/powershell-tokyo-night-theme/releases/latest/download/TokyoNightSetup-x86.exe)

1. Run the installer and click **Install & Apply Theme** (automatically configures PowerShell profiles, `HKCU\Console`, Start Menu PowerShell `.lnk` shortcuts, and Windows Terminal).
2. Built-in **Automatic Update** checks GitHub Releases for newer versions and lets you update in one click (or via `--update`).
3. Re-run anytime from the Start Menu to manage or cleanly uninstall via **Windows Settings → Installed Apps** (all backups and shortcuts are restored).

```powershell
# Auto-install & apply theme via GUI
.\dist\TokyoNightSetup-x64.exe --install

# Silent headless install (no window)
.\dist\TokyoNightSetup-x64.exe --install --silent

# Check & apply latest GitHub Release silently
.\dist\TokyoNightSetup-x64.exe --update

# Silent uninstall & restore backups
.\dist\TokyoNightSetup-x64.exe --uninstall --silent
```

To rebuild both 64-bit (`win-x64`) and 32-bit (`win-x86`) single-file installers from source (`.NET 10 SDK`):

```powershell
.\tools\Build-Release.ps1
```

---

### Option 1: One-Line Remote Install (Fastest)

Open any PowerShell prompt and run:

```powershell
irm https://raw.githubusercontent.com/alien-software-development/powershell-tokyo-night-theme/main/Apply-Theme.ps1 | iex
```

---

### Option 2: 1-Click Offline Batch (Portable)

1. Clone or download this repository:
   ```cmd
   git clone https://github.com/alien-software-development/powershell-tokyo-night-theme.git
   ```
2. Double-click **`Apply-PowerShell-Theme.bat`** (or `Apply-Theme.bat`).
3. Open a new PowerShell window to enjoy your new theme!

---

### Option 3: Manual PowerShell Script with Advanced Options

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass

# Standard installation with automatic backup and live visual swatch preview
.\Apply-Theme.ps1

# Silent installation (no banner or preview)
.\Apply-Theme.ps1 -Quiet

# Revert and restore your previous original profile
.\Apply-Theme.ps1 -Uninstall
```

---

## ⚡ Instant GitHub Auto-Sync Engine (For Maintainers)

This repository includes a built-in automated Git synchronization engine:

* **1-Click Sync**: Double-click `sync.bat` to automatically recompile standalone installers, stage, commit, and push all updates to GitHub.
* **Live File Watcher**: Double-click `auto-watch.bat` (or run `.\Sync-Git.ps1 -Watch`) to start a background watcher that monitors your files and automatically commits and pushes to GitHub within seconds of saving any change!

---

## 🎨 Palette Reference

| Role | Color Preview | Hex Code | Purpose |
| :--- | :--- | :--- | :--- |
| **Background** | `rgb(22, 22, 30)` | `#16161E` | Terminal background |
| **Foreground / Text** | `rgb(192, 202, 245)` | `#C0CAF5` | Default text & punctuation |
| **Selection** | `rgb(51, 70, 124)` | `#33467C` | Highlighted text background |
| **Command** | `rgb(122, 162, 247)` | `#7AA2F7` | Cmdlets, functions, binaries |
| **Parameter** | `rgb(187, 154, 247)` | `#BB9AF7` | Flags (`-Path`, `-Force`) |
| **String** | `rgb(158, 206, 106)` | `#9ECE6A` | Single & double quoted strings |
| **Number** | `rgb(224, 175, 104)` | `#E0AF68` | Numeric literals & Git branch |
| **Variable** | `rgb(255, 158, 100)` | `#FF9E64` | Variables (`$profile`, `$host`) |
| **Type** | `rgb(42, 195, 222)` | `#2AC3DE` | Class types (`[System.Text]`) |
| **Comment** | `rgb(110, 115, 141)` | `#6E738D` | Inline & block comments |
| **Error** | `rgb(247, 118, 142)` | `#F7768E` | Syntax error & failed commands |

---

## 📁 Repository Structure

```text
powershell-tokyo-night-theme/
├── .github/
│   ├── ISSUE_TEMPLATE/                # Bug report & feature request forms
│   └── workflows/ci-release.yml       # Automated .NET 10 tests & Release publisher
├── assets/
│   ├── app-icon.ico                   # Multi-size Tokyo Night application icon (16-256 px)
│   └── banner.png                     # Header graphic
├── installer/
│   ├── TokyoNightInstaller.sln        # .NET 10 WPF solution
│   ├── TokyoNightInstaller/           # Custom Tokyo Night C# WPF installer (x64 & x86)
│   └── TokyoNightInstaller.Tests/     # xUnit test suite
├── tools/
│   ├── Build-Release.ps1              # Runs tests & builds x64 + x86 offline binaries
│   └── Generate-AppIcon.ps1           # Multi-frame PNG-in-ICO generator
├── Apply-PowerShell-Theme.bat         # Single-file self-contained batch launcher
├── Apply-Theme.bat                    # Standard companion batch runner
├── Apply-Theme.ps1                    # Main PowerShell installer script
├── CHANGELOG.md                       # Release history
├── LICENSE                            # MIT License
└── README.md                          # Documentation
```

---

## 🔧 What Gets Modified?

The installer creates or updates the following paths on your machine:

1. **PowerShell 7 Profile**:
   `$HOME\Documents\PowerShell\Microsoft.PowerShell_profile.ps1`
2. **Windows PowerShell 5.1 Profile**:
   `$HOME\Documents\WindowsPowerShell\Microsoft.PowerShell_profile.ps1`
3. **User Console Registry**:
   `HKCU:\Console` & application subkeys (`ColorTable00` - `ColorTable15`, `CursorColor`, `ScreenColors`)
4. **Windows Terminal (Optional)**:
   `%LOCALAPPDATA%\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json`

> **Note**: Your existing profile files will be safely updated. No administrative permissions (`Run as Administrator`) are required.

---

## 🛠️ Uninstallation / Reset

If you ever wish to revert:
1. Delete or clear the lines inside:
   * `Documents\PowerShell\Microsoft.PowerShell_profile.ps1`
   * `Documents\WindowsPowerShell\Microsoft.PowerShell_profile.ps1`
2. In PowerShell, delete registry subkeys:
   ```powershell
   Remove-Item "HKCU:\Console\PowerShell" -ErrorAction SilentlyContinue
   Remove-Item "HKCU:\Console\pwsh" -ErrorAction SilentlyContinue
   ```

---

## 🤝 Contributing

Contributions, feature requests, and suggestions are welcome!
Feel free to open an issue or submit a Pull Request.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE).

---

## 📞 24/7 Enterprise Sales & Technical Support

- **🌐 Official Website:** [https://aliensoftwaredevelopment.com](https://aliensoftwaredevelopment.com)
- **📱 Direct Hotline / WhatsApp:** **`+8801710978997`** (👉 [Click to Chat on WhatsApp](https://wa.me/8801710978997))
- **💻 Instant Live Demo:** Available daily via AnyDesk / TeamViewer.

---

<div align="center">

**Developed with ❤️ by [Alien Software Development](https://aliensoftwaredevelopment.com)**  
*Transforming Businesses with Intelligent Software & Enterprise Automation.*

</div>
