# Privacy Policy — AGY CLI Companion (Unofficial)

**Last updated:** 2026-12-30

**AGY CLI Companion (Unofficial)** is a local utility extension for Microsoft PowerToys Command Palette.

## Data Collection
- This extension **does not collect, store, transmit, or share** any personal data, prompts, conversation history, usage metrics, crash reports, or telemetry with the developer or any third party.
- This extension **does not access, read, or extract** authentication credentials or OAuth tokens.

## How It Works Locally
- All AI requests, quota lookups, and conversation operations are executed exclusively by invoking your own locally installed official `agy` CLI (`agy.exe`) on your device.
- To make views open instantaneously without background polling, the extension stores small local cache files (last quota snapshot, conversation list metadata, and your selected model preference) inside your Windows user app data folder (`%LOCALAPPDATA%\AgyCliCompanion`). These files never leave your machine and are removed automatically when you uninstall the extension.

## Third-Party Services
- Prompts and account quota requests processed by `agy.exe` are governed solely by Google's Antigravity Terms of Service and Privacy Policy.

## Contact
- For questions or privacy inquiries, please open an issue in the project's GitHub repository.
