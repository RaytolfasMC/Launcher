# Changelog

## [1.2] - 2026-12-15
### Added
- Modpack renaming support in the Modpacks window (`ModpacksWindow` & `ModpackManager.RenameModpack`), preserving folder IDs, saves, and launch profiles.
- Linux installation and update script (`Installer/update.sh`) with desktop entry and icon setup.
- GitHub issue templates (`bug_report.yml`, `feature_request.yml`), PR template, `AGENTS.md`, and `CHANGELOG.md`.

### Changed
- Updated branding with new `logo.png` and multi-resolution `logo.ico`, plus full-size sidebar logo display.
- Updated repository references and bumped launcher version to `v1.2`.

---

## [1.1] - 2026-11-25
### Fixed
- Fixed Microsoft sign-in `PlatformNotSupportedException` (`Current platform does not support to provide default WebUI`) by implementing a custom `IWebUI` and `MicrosoftLoginDialog` using the system browser.
- Fixed self-updater `Access denied` error when installed in `Program Files` by downloading updates to `%TEMP%\RaytolfasLauncher` and requesting UAC elevation only when the installation directory is not writable.
- Moved `LauncherSettings.Save()` to `%AppData%\RaytolfasLauncher\settings.json`.

---

## [1.0] - 2026-11-23
### Added
- UI scale setting (Small `85%`, Standard `100%`, Large `115%`) in Appearance settings.
- Reorganized project structure (`Views/`, `Styles/`, `Models/`, `Managers/`, `Services/`, `Helpers/`).
- Improved account list layout (avatar, username, right-aligned account type badge) and Microsoft SVG icon.
- Offline Steve avatar fallback using SkiaSharp.
