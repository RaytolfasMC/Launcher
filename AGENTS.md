# Raytolfas Launcher — Agent & Contributor Guidelines

## Architecture
- `Views/` — Avalonia `.axaml` windows, dialogs, and code-behind files.
- `Styles/` — Shared Avalonia styles (`Styles.axaml`).
- `Models/` — Data models (`LauncherSettings`, `AccountData`, `ModpackInfo`, etc.).
- `Managers/` — Core managers (`LocalizationManager`, `ModpackManager`).
- `Services/` — External API & analysis services (`ModrinthCatalogService`, `SmartCrashAnalyzer`).
- `Helpers/` — Utilities (`PlatformHelper`, `MicrosoftWebUI`, `SkinAvatarHelper`, `ModrinthIconHelper`, `ImageBlurHelper`).
- `Assets/` — Icons (`logo.png`, `logo.ico`), background, SVG icons.
- `Installer/` — Windows Inno Setup (`setup.iss`) and Linux installer/updater (`update.sh`).

## Strict Code Rules
1. **No comments in code.** Only keep standard file copyright headers (`// Copyright (C) 2026 Raytolfas` / `// This file is part of Raytolfas Launcher.`). Never add inline or block comments.
2. **Zero warnings, zero errors.** Always verify with `dotnet build -c Release` before finishing.
3. **Full localization.** Every user-facing string must be added to `Managers/LocalizationManager.cs` for all three supported languages: `ru`, `en`, and `uk`.
4. **Safe file paths.** Never write runtime data, settings, crash reports, or temporary update files to `AppDomain.CurrentDomain.BaseDirectory` (the app may be installed in a read-only directory such as `Program Files`). Use `%AppData%\RaytolfasLauncher` for persistent data and `%TEMP%\RaytolfasLauncher` for temporary files.

## UI & Design Polish (No AI Slop)
- Keep the existing dark neutral palette (`#101217`, `#14161C`, `#16181F`, `#1E2028`) with `#A250FF` as the single primary accent.
- Avoid neon glows, gradient text, decorative blobs, emojis in UI labels, and inconsistent spacing.
- Match existing control heights, corner radii, and alignment across all windows and dialogs.

## Repository & Git
- Target GitHub repository: `https://github.com/RaytolfasMC/Launcher`.
- Never commit `.agents/`, `bin/`, `obj/`, or temporary test directories.
