# Publishing Guide (GitHub, Microsoft Store & Command Palette Gallery)

## 1. Before Pushing to GitHub
1. Update the copyright line in `LICENSE` with your preferred GitHub handle or display name.
2. Confirm no `.pfx`, `.cer`, or `.msix` files exist in your working tree (`.gitignore` excludes them by default).
3. Push the repository to GitHub; the included `.github/workflows/build.yml` workflow will verify `x64` and `ARM64` builds automatically on `windows-latest`.

## 2. Publishing to the Microsoft Store (Recommended for End Users)
Microsoft offers **free individual developer accounts** (identity verification required, no registration fee) and signs your `.msix` package automatically so users can install it in one click without Developer Mode or self-signed certificates.

1. Register at [Microsoft Partner Center](https://partner.microsoft.com/) and reserve your app name (e.g., `AGY CLI Companion (Unofficial)`).
2. In Partner Center → **Product Identity**, copy your assigned:
   - `Package/Identity/Name`
   - `Package/Identity/Publisher`
   - `Package/Properties/PublisherDisplayName`
3. Update those three values in `src/AgyCliCompanion/Package.appxmanifest`.
4. Build the unsigned `.msix` packages for `x64` (and optionally `arm64`):
   ```powershell
   .\scripts\build-msix.ps1 -Architecture x64
   .\scripts\build-msix.ps1 -Architecture arm64
   ```
   *(Do **not** pass `-SelfSign` for Microsoft Store uploads; the Store signs packages with Microsoft's Store certificate.)*
5. Upload the generated `.msix` file(s) in Partner Center, link to your `PRIVACY.md` URL on GitHub as the Privacy Policy, and include in the Store certification notes:
   > This is an unofficial PowerToys Command Palette extension (`com.microsoft.commandpalette`) that invokes the user's locally installed `agy` CLI (`runFullTrust` is required to launch the local CLI and Windows Terminal). It is not affiliated with Google.

## 3. Listing in the PowerToys Command Palette Extension Gallery
Once your package is live on the Microsoft Store (or published via WinGet with the `windows-commandpalette-extension` tag):
1. Follow the submission instructions in [microsoft/CmdPal-Extensions](https://github.com/microsoft/CmdPal-Extensions) to open a pull request listing your extension in the community gallery.
