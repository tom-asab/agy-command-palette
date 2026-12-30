<div align="center">
  <img src="src/AgyCliCompanion/Assets/AppIcon.png" alt="AGY CLI Companion Icon" width="96" height="96" />
  <h1>AGY CLI Companion (Unofficial)</h1>
  <p><strong>Bring your local <code>agy</code> CLI straight into Microsoft PowerToys Command Palette.</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&logo=windows" alt="Windows 10/11" />
    <img src="https://img.shields.io/badge/PowerToys-Command%20Palette-60CDFF?style=flat-square" alt="PowerToys Command Palette" />
    <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet" alt=".NET 10" />
    <img src="https://img.shields.io/badge/License-MIT-22C55E?style=flat-square" alt="MIT License" />
  </p>
</div>

> **Disclaimer:** This is an independent, unofficial community extension for **Microsoft PowerToys Command Palette**. It is **not affiliated with, endorsed by, or sponsored by Google**. It does not bundle `agy.exe` or bypass authentication; it invokes your own locally installed, unmodified official Antigravity CLI (`agy`) via its documented CLI flags.

## Screenshots

| Main Menu (`AGY`) | Inline Markdown Answers |
| :---: | :---: |
| ![Main Menu](docs/screenshots/main-menu.png) | ![Inline Response](docs/screenshots/inline-response.png) |
| **Compact Quota Monitor (`AGY Quota`)** | **Conversation History Manager** |
| ![Quota Monitor](docs/screenshots/quota.png) | ![Conversations](docs/screenshots/conversations.png) |

## Features
- **Inline Quick Prompts (`AGY`):** Type a prompt directly in Command Palette and read clean Markdown answers with elapsed time and token counts.
- **Multi-Turn Follow-Ups:** Continue chatting inline while keeping the previous conversation visible in the side panel, or hand off to Windows Terminal (`Open in Terminal`) in one action.
- **Auto-Cleaning Ephemeral Chats:** Quick chats started in Command Palette are automatically cleaned up on exit (`agy conversations clean -y <id>`) unless you choose **Open in Terminal** (existing chats from history are never auto-deleted). A manual **Clear Chat** action is also available.
- **Dynamic Model Selector & Native PowerToys Settings:** Discovers eligible models from `agy models` on demand (72-hour local cache, zero background polling), displays the active model on every prompt, and lets you configure your default model directly in **Command Palette Settings → Extensions → AGY CLI Companion** without modifying your terminal `agy` `settings.json`.
- **Compact Quota View (`AGY Quota`):** Native zero-scroll list with color-coded availability pills and live summary in the command subtitle, backed by local disk caching (zero background timers).
- **Conversation Manager:** Search saved conversations (newest first), open in Windows Terminal, follow up inline, copy ID, or delete with confirmation (`Ctrl + Delete`).

## Prerequisites
1. Windows 10 (build 19041+) or Windows 11.
2. [Microsoft PowerToys](https://github.com/microsoft/PowerToys) with **Command Palette** enabled.
3. The official **Antigravity CLI (`agy`)** installed and signed in on your machine.
4. *(Recommended)* Windows Terminal (`wt.exe`) for opening interactive terminal sessions.

## Installation (Prebuilt — No .NET SDK Required)
> Requires **Windows Developer Mode** enabled (*Settings → System → For developers → Developer Mode*). No certificates or admin UAC prompt required.

1. Download **`AgyCliCompanion-x64-portable.zip`** from the [latest Release](https://github.com/tom-asab/agy-command-palette/releases/latest).
2. Extract the ZIP to a permanent folder (e.g., `C:\Tools\AgyCliCompanion`) — keep this folder after registering.
3. Open PowerShell inside that folder and run:
   ```powershell
   .\install.ps1
   ```
   *(Or directly: `Add-AppxPackage -Register .\AppxManifest.xml`)*
4. Open PowerToys Command Palette (`Win + Alt + Space`) and search for **`AGY`** or **`AGY Quota`**.

To uninstall later, run `.\uninstall.ps1` (or `Get-AppxPackage *AgyCliCompanion* | Remove-AppxPackage`).

## Installing with an AI Agent
If you use **AGY**, Claude Code, Codex, or another coding agent on Windows, you can ask it to install this extension automatically using the prompt below:

> Install `tom-asab/agy-command-palette` for PowerToys Command Palette from GitHub Releases. Follow the "Agent Installation Protocol" in its README.

### Agent Installation Protocol
1. **Verify prerequisites:** Confirm `agy.exe` is installed (`Get-Command agy`) and PowerToys Command Palette is present (`Get-AppxPackage Microsoft.CommandPalette*`).
2. **Check Windows Developer Mode:**
   ```powershell
   (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock" -ErrorAction SilentlyContinue).AllowDevelopmentWithoutDevLicense
   ```
3. **If Developer Mode is enabled (`1`) — fast path (no .NET SDK, no UAC):**
   - Download `AgyCliCompanion-x64-portable.zip` from the latest GitHub Release (`https://github.com/tom-asab/agy-command-palette/releases/latest`).
   - Extract to a permanent path such as `$env:LOCALAPPDATA\AgyCliCompanion`.
   - Register the package:
     ```powershell
     Add-AppxPackage -Register "$env:LOCALAPPDATA\AgyCliCompanion\AppxManifest.xml" -ForceApplicationShutdown
     ```
4. **If Developer Mode is disabled (`0` or unset) — self-signed MSIX path:**
   - Clone `https://github.com/tom-asab/agy-command-palette` to a temporary directory (requires .NET 10 SDK — can be downloaded portably with `dotnet-install.ps1 -Channel 10.0`).
   - Run `.\scripts\build-msix.ps1 -Architecture x64 -SelfSign`.
   - Import the generated `cert\LocalDev.cer` into `Cert:\LocalMachine\TrustedPeople` (requires one user-approved UAC prompt: `Start-Process certutil.exe -ArgumentList '-addstore','TrustedPeople',"<cerPath>" -Verb RunAs -Wait`).
   - Install `out\AgyCliCompanion-x64.msix` with `Add-AppxPackage -Path <msixPath> -ForceApplicationShutdown`, then delete the temporary build directory.
5. **Verify:** Confirm `Get-AppxPackage *AgyCliCompanion*` shows `Status : Ok` and `AgyCliCompanion` loads in PowerToys Command Palette (`Win + Alt + Space` → `AGY`).

## Building from Source
Requires the **.NET 10 SDK** on Windows (no full Visual Studio installation required).

```powershell
# Build portable ZIP + unsigned MSIX
.\scripts\build-msix.ps1 -Architecture x64

# Or build and self-sign an MSIX for sideloading without Developer Mode
.\scripts\build-msix.ps1 -Architecture x64 -SelfSign
```

See [PUBLISHING.md](PUBLISHING.md) for instructions on publishing to the Microsoft Store and submitting to the PowerToys Command Palette Extension Gallery.

## Privacy
Zero telemetry, zero external servers, zero credential access. See [PRIVACY.md](PRIVACY.md).

## License
MIT — see [LICENSE](LICENSE).
