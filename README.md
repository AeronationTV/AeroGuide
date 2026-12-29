# AeroGuide v5.2.0 — Steam companion for CORSAIR XENEON EDGE

<img src="assets/AeroGuide_Logo.png" alt="AeroGuide compass logo" width="96" />

**[Download the latest Windows release](https://github.com/AeronationTV/AeroGuide/releases/latest)** · [View release history](https://github.com/AeronationTV/AeroGuide/releases)

AeroGuide is a standalone fullscreen Windows 11 x64 gaming companion designed for the 2560 × 720 EDGE display.

## Getting started

1. Close older AeroGuide versions. Set Windows to **Extend these displays** and run AeroGuide.exe. On first start the native launcher uses Windows' built-in .NET Framework C# compiler and caches the compiled app under `%LOCALAPPDATA%\AeroGuide\bin-v5.2.0`. No admin access or new .NET runtime is required on a standard Windows 11 system.
2. AeroGuide automatically selects a 2560 × 720 display; if necessary, choose it in Settings. F11 switches between fullscreen and windowed mode with the app focused.
3. Launch a Steam game or select one in the library. Auto-follow switches the displayed game when a running game is detected. Manual selection pins the game until Auto-follow is reenabled.
4. The Overview is arranged in three panels: Steam achievements, interactive YouTube guides, and an installed-game case carousel.

Existing profiles, notes and measured playtime remain under `%LOCALAPPDATA%\AeroGuide\profiles.json`. The former Collectibles tab and tracker controls have been removed; old saved collectible and mission fields remain in storage for compatibility, and are not displayed.

## Steam achievements and images

The left panel shows Steam achievement progress, three browsable achievements, and the game's completion percentage. The Achievements tab shows more achievements with All / Locked / Unlocked filters. Both use Steam's actual achievement icons, including the locked icon where provided. Missing images have a labeled status fallback. Spoiler-safe mode hides the title, description and icon of locked secret achievements (or achievements whose secret flag is unavailable).

- Open **Connect Steam** or Settings → Set account. Use your SteamID64 and personal user Web API key. The API key registration button opens Steam's official page. Never share the key or enter your Steam password into AeroGuide.
- If you choose to remember the connection, the key is encrypted with Windows DPAPI (current user) in `%LOCALAPPDATA%\AeroGuide\steam-key.dpapi`. Otherwise it stays in memory. Forget key deletes stored credentials and clears in-memory achievement data.
- The app uses Steam's GetPlayerAchievements and GetSchemaForGame endpoints. Achievement status refreshes when the selected game changes, roughly every minute while playing, or every five minutes when idle. Sync requests an immediate update. Steam privacy settings and API support can prevent access; failed refreshes identify old results as cached. Some games have no Steam achievements.
- Spoiler-safe mode can be toggled in Settings. The app never changes your achievement unlock state.

## Automatic YouTube guides

The center pane is a real Microsoft Edge WebView2 browser, not an image or external-window shortcut. It supports normal YouTube browsing, search, scrolling and playback.

- **Enable YouTube** requests consent before downloading the official WebView2 SDK (pinned 1.0.3719.77) from NuGet. The app reuses the same SDK binaries from AeroGuide v5.1, v5, v4 or v3 when available. Windows' installed Evergreen WebView2 runtime provides the browser engine.
- **Auto** is on by default. Whenever a new running Steam title is detected, AeroGuide searches YouTube for `<game name> guide`, even if the dashboard is manually pinned to another game. This replaces the previous guide page, so turn Auto off if you want to keep watching an existing video. If you have not enabled the browser, the search is queued until it is ready.
- **Guides** searches for the dashboard's selected game. Search allows a custom query. Back, reload and external-browser actions are available. Expand grows the browser into the case-wheel space; Shrink restores the three-panel view.
- If the runtime is missing, use the official Microsoft installation shortcut. If a YouTube page or playback is unsupported in the embedded browser, use the open-in-browser option. No YouTube API key is required, and no account or playback restrictions are bypassed.

The separate browser profile is at `%LOCALAPPDATA%\AeroGuide\youtube-webview-profile`. No Steam credentials are shared with it. The SDK installer extracts only expected x64 and .NET Framework binaries from the official HTTPS NuGet package. Embedded navigation is restricted to HTTPS YouTube and Google consent/account hosts. The app does not import external browser cookies, expose native host objects, or allow unnecessary site permissions/downloads.

If automatic SDK retrieval fails, obtain the official package at https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3719.77 and extract the .NET Framework Core/WinForms assemblies (`Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.WinForms.dll`) and x64 `WebView2Loader.dll` next to `AeroGuide.Core.exe` in `%LOCALAPPDATA%\AeroGuide\bin-v5.2.0`. Copy the loader from `runtimes/win-x64/native` or the SDK's x64 native folder. Reopen AeroGuide. Use only the official package.

## Installed-game case wheel and reviews

- Swipe the carousel to browse, use the arrow buttons or mouse wheel, or tap a neighboring case to bring it to the center. The wheel wraps around and animates between cases. Each case is an original projected 3D box with visible depth, a top edge, spine and shadow. Off-center cases have a subtle moving cover reflection; the focused case stays steady and bright.
- When you stop interacting for about one second, the focused game's short Steam Store description appears automatically, with the overall percentage of positive reviews and the review count. The percentage is positive reviews divided by positive plus negative reviews, rounded to a whole percent. The query requests all languages, all-time Steam-purchaser reviews, and Steam's default off-topic review exclusion. Other Steam store filters may yield a different score. Unrated or unavailable titles show a clear fallback, not a fabricated score.
- The public review endpoint requires no personal API key. Descriptions use Steam Store's public app-details endpoint, which is not a guaranteed official Steamworks API. Games without public store pages or data may not have descriptions, ratings or art. Review values are cached for 30 minutes.
- Select game switches the dashboard to the centered title. Launch uses the normal Steam launch URI, and All games opens the library. AeroGuide reads local Steam installation manifests, including additional drive libraries. Some software tools also have manifests. Nonstandard installations, remote-play titles and games launched through other services may need manual selection.
- Case artwork is read from your active Steam account's custom grid art, current and older local library-cache layouts (including content-hash subdirectories), and the successful-download cache. When missing, the app queries Steam Store asset metadata for the exact versioned portrait URL, tries Steam CDN alternatives, and falls back to a genuine uncropped landscape header when there is no vertical cover. Only games with no available art show a title-only case. The selected game's real cover/hero art and dominant-color accent personalize the dashboard. The app does not create imitation game artwork.
- Successful remote art is cached for up to 14 days under `%LOCALAPPDATA%\AeroGuide\artwork-v5`. Failed loads retry automatically; use **Settings → Retry missing artwork** to reset the retry timers and return to Overview. The app does not change your Steam artwork files. Opening Steam's Library may populate its local cache for titles that lack public art. Region-restricted, delisted, offline, and unpublished titles can still lack available images. Achievement image downloads also retry on failure and use alternate Steam asset hosts when appropriate.

The Intel tab retains game artwork, session time, observed playtime, editable notes, and store/guide shortcuts. Observed playtime is measured while AeroGuide is open, not Steam lifetime playtime. The app reads Steam metadata and public services only; it does not modify game files, inject code into games, or read game memory.

## Automatic updates

AeroGuide checks the latest stable public release of [AeronationTV/AeroGuide](https://github.com/AeronationTV/AeroGuide/releases) shortly after startup and every six hours. The automatic check can be disabled in Settings, and Check updates performs an immediate manual check. When an update is available the footer and Settings show an Install button. Approve the download and restart at your convenience. The app does not force a restart during a game.

The updater only fetches the canonical GitHub repository's stable release metadata and the exact AeroGuide.exe release asset over HTTPS. It requires the published GitHub SHA-256 digest, matching size, a native x64 PE and the AeroGuide launcher marker. It refuses unknown mirrors, unsupported tags, drafts, prereleases, downgrades or incomplete verification. This is integrity checking against the trusted public GitHub repository, not independent code signing. After validation it uses an atomic file replacement in the launcher folder, retains a .previous-version executable backup, then closes and restarts the app after the single-instance mutex is released. Settings in the existing LocalAppData folder remain untouched. Launch from a writable extracted folder; if updating fails, the existing executable remains and the GitHub release page is available for manual downloads.

## Publish another release

Maintainers bump version.txt, ReleaseUpdater.Current in src/AeroGuide.cs and the bin-v version strings in src/launcher.c and src/test_launcher.c to the same three-part version. Commit to main. The GitHub Actions workflow compiles the core and tests the updater on Windows, builds and tests the launcher, packages the release, and publishes a new version's release assets (AeroGuide.exe, portable ZIP, SHA256SUMS.txt). It never overwrites an existing published release; bump the version for a correction. The workflow uses the repository's GitHub Actions token only, and no token is built into the app. Actions must be enabled and allowed to write release contents. For a manual release, build with the provided scripts and upload AeroGuide.exe to a published stable release tagged vX.Y.Z.

## Included brand

The original teal compass / A logo is embedded as the launcher's multi-resolution Windows icon and the dashboard's form icon and header mark. The editable source package includes the PNG and multi-resolution ICO in assets/, and the PE resource utility in src/embed_icon.py.

## Source and compilation

`Build-Core.cmd` builds the WinForms app from source using the in-box .NET Framework compiler, with no compile-time NuGet dependencies. The native launcher source, build script, and test harness are included. If first-run compilation fails, preserve `%LOCALAPPDATA%\AeroGuide\bin-v5.2.0\build.log`. The launcher was tested using Win32 test doubles on Linux; projected case geometry and asset-path validation were checked using static and modeled tests. The included Windows updater test suite exercises version gating and release integrity. The actual Windows UI, live Steam asset requests, connected Steam account, and embedded YouTube playback have not been tested on physical EDGE hardware.
