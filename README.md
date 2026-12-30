# AGY CLI Companion (Unofficial) for PowerToys Command Palette

> **Disclaimer:** This is an independent, unofficial community extension for **Microsoft PowerToys Command Palette**. It is **not affiliated with, endorsed by, or sponsored by Google**. It does not bundle `agy.exe` or bypass authentication; it invokes your own locally installed, unmodified official Antigravity CLI (`agy`) via its documented CLI flags.

Bring your local `agy` CLI straight into **PowerToys Command Palette** (`Win + Alt + Space`): run quick inline prompts with Markdown answers, check 5-hour and weekly quota at a glance, browse/delete saved conversations, and jump into Windows Terminal in one click.

## Features
- **Inline Quick Prompts (`AGY`):** Type a prompt directly in Command Palette and read clean Markdown answers with elapsed time and token counts.
- **Multi-Turn Follow-Ups:** Continue chatting inline while keeping the previous conversation visible in the side panel, or hand off to Windows Terminal (`Open in Terminal`) in one action.
- **Auto-Cleaning Ephemeral Chats:** Quick chats started in Command Palette are automatically cleaned up on exit (`agy conversations clean -y <id>`) unless you choose **Open in Terminal** (existing chats from history are never auto-deleted). A manual **Clear Chat** action is also available.
- **Dynamic Model Selector & Native PowerToys Settings:** Discovers eligible models from `agy models`, displays the active model on every prompt, and lets you configure your default model directly in **Command Palette Settings → Extensions → AGY CLI Companion** (without modifying your terminal `agy` `settings.json`).
- **Compact Quota View (`AGY Quota`):** Native zero-scroll list with color-coded availability badges and live summary in the command subtitle, backed by local disk caching (zero background timers or polling).
- **Conversation Manager:** Search saved conversations (newest first), open in Windows Terminal, follow up inline, copy ID, or delete with confirmation (`Ctrl + Delete`).

## Prerequisites
1. Windows 10 (build 19041+) or Windows 11.
2. [Microsoft PowerToys](https://github.com/microsoft/PowerToys) with **Command Palette** enabled.
3. The official **Antigravity CLI (`agy`)** installed and signed in on your machine.
4. *(Recommended)* Windows Terminal (`wt.exe`) for opening interactive terminal sessions.

## Building from Source
Requires the **.NET 10 SDK** on Windows (no full Visual Studio installation required).

```powershell
# Build and pack an unsigned MSIX (for Microsoft Store upload)
.\scripts\build-msix.ps1 -Architecture x64

# Or build and self-sign for local sideloading
.\scripts\build-msix.ps1 -Architecture x64 -SelfSign
```

See [PUBLISHING.md](PUBLISHING.md) for instructions on publishing to the Microsoft Store and submitting to the PowerToys Command Palette Extension Gallery.

## Privacy
Zero telemetry, zero external servers, zero credential access. See [PRIVACY.md](PRIVACY.md).

## License
MIT — see [LICENSE](LICENSE).
