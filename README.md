# AeroGuide v5.5.21 — Steam companion for CORSAIR XENEON EDGE

<img src="assets/AeroGuide_Logo.png" alt="AeroGuide compass logo" width="96" />

**[Download the latest Windows package](https://github.com/AeronationTV/AeroGuide/releases/latest)** · [View release history](https://github.com/AeronationTV/AeroGuide/releases)

AeroGuide is a standalone fullscreen Windows 11 x64 gaming companion designed for the 2560 × 720 EDGE display.

## Spotify playback widget (v5.5.21)

The compact Spotify widget sits immediately to the left of the clock in both top and left navigation layouts, including collapsed navigation. It displays the current track and artist and offers Previous, Play/Pause and Next controls. Open the Windows Spotify desktop or Microsoft Store app and start playback to expose its media session. Controls reflect Spotify's reported capabilities; tapping the inactive widget opens Spotify if installed. AeroGuide uses Windows' built-in per-app media transport controls, not global media keys or Spotify API credentials, so it does not send playback commands to YouTube or other apps. Spotify's browser player is not connected.

## Dockable and collapsible navigation (v5.5.20)

In Themes > Navigation, choose Top (classic labeled header) or Left (slim icon-only rail with the AeroGuide logo). Tap the arrow in the navigation edge to hide it, or the small reveal arrow to bring it back; F10 is a keyboard alternative in the dashboard. Orientation and visibility persist independently after restart. In compact layouts, the actual running game's artwork, title and running status remain at the bottom left even when navigation is hidden; if no game is running the selected game is displayed. The footer keeps follow, iCUE, update, time, fullscreen and close controls available. The content and the native YouTube browser reflow together, keeping touch, controller, achievement scrolling and case interactions aligned. Existing vertical/horizontal selection animations and the immersive Steam Store Return to Library control remain intact.

## Smoother tab motion and EDGE fullscreen protection (v5.5.19)

Tab selection now samples animation timing only when a frame is painted, so a slow first layout does not skip the press, light sweep or sliding selection rail. Selected faces crossfade, rapid clicks retarget from visible positions/colors, and the shared render timer briefly prioritizes a small navigation-only repaint over ambient and case animations. Tab contents still switch immediately. Fullscreen registration is no longer repeated on ordinary activation or taskbar overlap: native shell window-state notifications and a 125 ms fallback guard reassert AeroGuide's own nonactivating topmost z-order when a visible taskbar actually overlaps the chosen monitor. Start/Search or a game on a different monitor no longer suppresses that repair. Intentional shell/other-app interaction on the EDGE, windowed mode, dialogs, iCUE handoff and the existing topmost opt-out remain respected. No global taskbar or Windows settings are changed.

## Refreshed buttons and animated navigation (v5.5.18)

A new dark, chamfered satin button style follows the selected game or animated theme accent, including the compact YouTube and Steam Store controls. The top navigation, follow toggle, fullscreen/close controls and panel toolbars respond to clicks, taps and controller selection with a brief compression, illuminated sweep and smooth release. A sliding accent rail tracks the current tab, including rapid reversals. Navigation remains immediate, existing hit targets remain unchanged, and the animation uses the shared adaptive render clock. The Store still has the same fullscreen browser viewport.

## Scrollable achievements list (v5.5.17)

Use the List toggle in Overview or Achievements to switch from the existing paged/grid layout to a continuously scrolling vertical list. The preference is saved across restarts. Swipe or drag on the list for inertial scrolling, use the mouse wheel, drag the scrollbar, or use Top/End. Controller up/down follows achievement rows and smoothly brings offscreen rows into view. Tap without dragging to expand the existing animated, spoiler-safe description or pin/unpin a goal. Overview places all saved pins first and then lists the remaining achievements, with Top returning to the pins; the full Achievements tab keeps its pinned column fixed while the filtered browsing list scrolls. Expanded descriptions add to the actual content height and automatically scroll into view. Only visible rows are rendered and clickable; progress displays, filters, local unlock polling, celebration effects and the original paged/grid mode are preserved.

## Achievement dropdowns and pinned goals (v5.5.16)

Tap or click any achievement row to reveal its Steam description directly underneath it; tap again to collapse it. Retargeting the accordion crossfades the expansion height rather than opening pop-up Windows dialogs. Long descriptions have touch-friendly paging controls. Tap the pushpin beside a row to pin up to three goals per Steam App ID; tapping it again removes that goal. Pins are saved locally by Steam achievement API name and persist between sessions, filters and launches. The Overview panel prioritizes the pinned goals and uses any remaining slots for browsing; the full Achievements tab has a dedicated pinned column and browsable remaining goals. Locked/Unlocked filters affect the browsing list, not the pins. Pinning does not change Steam progress, and unlocked goals remain pinned until removed. Spoiler protection remains enforced in both title and dropdown, and the existing local Steam polling and achievement celebration remain unchanged. Native touch targets and controller focus follow moving rows using stable identities.

## Smooth motion (v5.5.15)

A single adaptive UI animation scheduler now targets approximately 60 frames per second when rendering fits the frame budget, with slower pacing on busy systems. Motion samples elapsed monotonic time; the installed and full-library case wheels use critically damped inertial settling, smoothly blended highlight/shimmer and fading review details. The existing partial-open lid and disc stay intact. The animated theme backdrop is cached as a lightweight raster; Prismatic and Neon Violet pause when not visible and resume from the same phase. The startup island, update celebration, achievement edge lighting and toast, and Store entry/return use eased fades. Controller, Steam detection and local achievement polling remain independent of animation scheduling; actual frame rate depends on the host, display and Windows compositor. Native WebView2 stays separate and retains its existing browser viewport and navigation position.

## Fullscreen taskbar recovery (v5.5.14)

AeroGuide explicitly marks its full-screen window with the Windows shell, restores the selected monitor's entire physical bounds (rather than its taskbar-reduced working area), and checks for a visible primary or secondary taskbar higher in the window z-order on that monitor. When Keep dashboard above other windows is enabled, a targeted, non-activating z-order repair can keep the app visible while a game is foreground on another display. It never hides or resizes the taskbar, modifies Explorer or changes global Windows settings; intentional Start/Search interaction, modal dialogs, other foreground apps on the selected display, minimization, windowed mode, updates and iCUE handoff are respected. Fullscreen marking is cleared when leaving fullscreen or closing. Physical multi-monitor/taskbar behavior still requires device testing.

## Animated UI themes (v5.5.13)

Themes adds **Prismatic**, a slow iridescent wash of cyan, violet, rose and warm highlights, and **Neon Violet**, a near-black dashboard with softly travelling ultraviolet glow. Their animated color accents, panel gradients, controls and thin header/footer rails complement the existing Steam game artwork. The game artwork itself remains cached; the animation draws lightweight native GDI+ light at 10 frames per second, does not alter WebView2 content, and skips full-canvas animation while minimized, hidden, in immersive Store mode or during startup. Select either theme from the existing preset grid; the live preview and Animation ON/PAUSED control let you freeze/resume the style. The last static fade color, animated style, pause state and transparency are saved independently. A static preset or Use static color restores the game-specific accent behavior. Panel transparency still ranges from 0–100%, with outlines hidden at 80% and above. All new motion is local SDR rendering (no HDR output, new image downloads or global system changes).

## Installer restart verification recovery (v5.5.12)

The v5.5.11 Windows Server 2022 run compiled the application, passed all app regression tests and installed the MSI, but did not observe the installed process reopening. This release selects the exact `windows-2025-vs2026` image used by the previously successful v5.5.9 release. The interactive upgrade test permits up to 45 seconds for Windows Installer's asynchronous installed-file action, verifies the exact installed executable path, and records the launch-action trace and relevant application crash events on failure. It does not manually start the application or skip the restart, uninstall, package integrity or Defender checks. The 80–100% borderless-panel feature is unchanged.

## Release runner recovery (v5.5.11)

This release includes the v5.5.10 borderless panel changes. The Windows-hosted release workflow now defaults to the explicitly supported `windows-2022` image, with `windows-2025` selectable on manual workflow dispatch. It reports the assigned runner and verifies required tools before building. Normal releases stay serialized; an explicit recovery push or manual supersede choice may replace an older stalled build. All Windows app tests, real installer lifecycle tests, integrity checks and Defender scanning remain in place. A queued run has not yet executed the app code; a runner image change is a retry, not a guarantee of runner availability.

## Borderless high-transparency panels (v5.5.10)

At 80–100% panel transparency, dashboard panel outlines and game-detail panel outlines are removed automatically, including the panel sample in Themes. Below 80% the original thin outline returns. The fill still follows the selected transparency; buttons, artwork trim, case bevels and achievement edge-light celebrations retain their original appearance.

## Larger game-title artwork and full panel transparency (v5.5.9)

The Overview header displays a 264 × 92 native-pixel artwork tile immediately beside the selected game title. It prefers the actual landscape game artwork with cover fallback, fits the complete image without stretching or cropping, and uses a subdued matching background for any unused space. Long game titles wrap beside it. The original v5.5.7 Overview carousel stage, shade, case clipping, scrolling, opening discs and shimmer are restored; the Library cases and embedded browser are unchanged.

Themes → Panel transparency now supports the full 0–100% range. At 100% the dashboard panel fill is completely transparent, leaving the underlying game artwork visible. Foreground buttons, text and native web content remain; labels brighten and gain a dark glyph halo at higher transparency. Tap the track at 0, 25, 50, 75 or 100%, or use the plus/minus controls for 5% steps. The default remains 19% and the preference persists. Automatic launch following from v5.5.8 is retained.

## Automatic game launch refresh and panel transparency (v5.5.8)

AeroGuide observes Steam’s running App ID every 250 ms, with a read-only installed-game process scan fallback. A newly detected game refreshes the selected title, local and cloud achievement requests, artwork, Intel, Overview case focus and automatic YouTube guide search. Older scans cannot replace a newer launch. Manual library browsing no longer silently turns auto-follow off or gets overwritten by unchanged launch signals. A one-time settings migration enables auto-follow; subsequently disabling it explicitly is respected. Library case browsing keeps its independent focus. Detection ultimately depends on Steam’s local signals and known games; cloud achievement data and remote artwork may still take time to arrive.

Themes → Panel transparency allows 0–40% transparency with touch/controller plus/minus steps, track presets, a live artwork-backed panel preview and saved preference. Default is 19%, matching the previous artwork panel appearance. Native YouTube and Steam Store content are unaffected. The enlarged title artwork is now independent of the case shelf and transparency extends to 100% in v5.5.9.

## Compact YouTube toolbar (v5.5.7)

The YouTube guide toolbar now uses one 22-design-pixel row with thin borders and seven distinct touch controls. The native XENEON EDGE browser gains 38 vertical pixels, from 880 × 438 to 880 × 476 in Overview and from 1712 × 438 to 1712 × 476 in expanded mode (8.7% more browser area). Auto lookup, game guide search, custom search, back, reload, external browser, and expand/shrink remain accessible with at least 44-pixel native touch targets. The browser's existing page, session, zoom and playback are preserved.

## Near-real-time local achievement detection (v5.5.6)

AeroGuide now monitors the configured, currently signed-in Steam account's local per-game statistics cache in `appcache/stats`. The small player file is checked every 250 ms on a background worker, its binary achievement masks are decoded with the local schema, and fresh unlocks update progress and trigger the existing edge lighting immediately upon detection, without waiting for the Web API. Local metadata provides the title and icon; cloud metadata supplements it. A stale cloud response cannot undo or duplicate a local unlock. No game-process hook, injected code, Steam DLL, achievement modification or new credentials are used. Local file parsing is best-effort: Steam's private cache format and when Steam writes it are not guaranteed, so exact overlay-to-AeroGuide timing cannot be guaranteed for all titles. Missing, partial, changed-format or account-mismatched files fall back to the Web API, checked every 10 seconds in a detected running game, 20 seconds when the selected achievement panel is visible even if running-game detection fails, and five minutes elsewhere. An initial read does not celebrate old achievements; a current-session local unlock timestamp or a subsequent confirmed bit transition can trigger the notification. See [Steamworks achievement behavior](https://partner.steamgames.com/doc/features/achievements) and [observed local cache format](https://github.com/Adam-Dickinson/Trophy-Locker/blob/main/docs/PROVIDERS.md#local-files-and-plan).

## Achievement edge lighting (v5.5.5)

When a previously locked Steam achievement is newly reported as unlocked, all four achievement panel edges light up with a softly animated game-accent and gold color sweep. A compact toast slides into the top of the panel with its name and real icon (or a checkmark while art is unavailable). The 3.4-second animation works in Overview and Achievements, groups simultaneous unlocks, and fades out automatically. The progress bar, achievement rows, filters and control buttons stay visible and usable throughout; the toast temporarily covers only the heading/score area. There is no achievement confetti. The first successful sync establishes a silent baseline, duplicates and stale responses cannot replay it, and switching games or accounts clears the presentation. Hidden panels can hold a pending celebration briefly without switching tabs automatically. Themes → Update confetti controls the separate, existing update-restart confetti; it does not affect achievement edge lighting. The local feed described above now detects unlocks without waiting for the Web API whenever the valid local cache is available.

## Interactive 3D game cases (v5.5.3)

The highlighted game in both Overview and Library Cases now opens its physical cover around the left spine. A reflective optical disc with the cached game artwork as its circular printed label slides partway out of the case, without leaving the existing shelf. When the selection changes, the disc retracts and the old cover closes before the next case opens. The other game cases retain their existing shimmer and stable artwork cache. The animation also works with touch, mouse and controller navigation; it does not depend on a separate disc image download.

## The Mulligans startup ident (v5.5.2)

A short, original animated tropical island ident credits **Created by The Mulligans** at startup. A palm gently sways over a golden sandbank while water ripples drift. The 2.8-second animation is resolution-independent, runs locally, and can be skipped with touch, mouse, keyboard or controller, or disabled independently in Themes. After a successful interactive update, the existing animated confetti follows the ident; normal startup goes straight to the dashboard afterward.

## Vivid color and update celebration (v5.5.1)

The CORSAIR XENEON EDGE is an SDR-only, 8-bit display. Themes offers Standard, Vivid (default), and Vivid+ SDR grades for the app's artwork, game cases, achievement icons, library tiles and accent highlights. These are HDR-inspired SDR color adjustments, not native HDR output; the embedded YouTube and Steam Store retain their own native rendering. Bright theme fade colors remain readability-limited.

After an approved interactive MSI installation or upgrade succeeds, Windows Installer launches the installed AeroGuide executable in the user session. A short, animated confetti celebration displays the new version, and can be dismissed by touch, mouse, keyboard or controller, or disabled in Themes. Silent installs, cancellation, failure and uninstall do not launch the application. Neither Windows nor the running game is restarted. If an interactive update is blocked or AeroGuide cannot reopen, use the Start menu.

## Themes and controller navigation (v5.5.0)

Open **Themes** to select one of eight fade presets, pick a custom color, or adjust RGB directly. The live preview shows the game's artwork fading into the selected tone. Very bright choices are safely darkened to retain readable text. The exact chosen RGB and controller preference are saved in the existing settings. Game-specific accents still follow the active game's artwork.

Connect an Xbox or other Windows XInput-compatible controller and activate the AeroGuide window on the EDGE. Controller navigation is enabled by default and can be disabled in Settings. The controller does not navigate AeroGuide while a game or another app has foreground focus, while iCUE widgets are active, or while a modal dialog is open. A neutral controller is required after focus changes.

| Control | App | Embedded browser mode |
|---|---|---|
| D-pad / left stick | Move the visible selection outline | Move among visible web controls |
| A | Activate selection (first press reveals focus) | Activate web control |
| B | Back / Return to Library | Exit browser mode |
| LB / RB | Previous / next tab | Previous / next tab |
| LT / RT | Rotate the game cases | Scroll page |
| Y | Enter or exit YouTube / Steam Store browser mode | Return to app controls |
| X | Browser back | Browser back |

Browser controls depend on the website's accessible DOM and may not cover custom players, embedded frames or every link. Touch/mouse and keyboard remain available, especially for text entry, native dialogs and controller types that do not expose XInput. No global controller-to-keyboard/mouse injection is used.

## v5.4.7 — stable game covers

Library and Overview Cases keep nearby artwork in a dedicated, bounded cache. Successful covers survive failed refreshes, visible neighbors cannot be evicted, and frames are composed offscreen before display. Outer cases slide beyond the rail before being culled; the 3D effect and subtle shimmer are retained.

## Getting started

1. Close older AeroGuide versions. Download the Windows x64 MSI and install it for your Windows account, then open AeroGuide from the Start menu. Alternatively, extract the complete portable ZIP and keep the supplied DLLs beside AeroGuide.exe. Set Windows to **Extend these displays**. The application is compiled on Windows before distribution and requires no first-run compiler.
2. AeroGuide automatically selects a 2560 × 720 display; if necessary, choose it in Settings. F11 switches between fullscreen and windowed mode with the app focused.
3. Launch a Steam game or select one in the library. Auto-follow switches the displayed game when a running game is detected. Manual selection lets you browse another game until the next actual launch; switch Auto-follow off explicitly if you want to keep a pinned selection.
4. The Overview is arranged in three panels: Steam achievements, interactive YouTube guides, and an installed-game case carousel.

Existing profiles, notes and measured playtime remain under `%LOCALAPPDATA%\AeroGuide\profiles.json`. The former Collectibles tab and tracker controls have been removed; old saved collectible and mission fields remain in storage for compatibility, and are not displayed.

## Switch between AeroGuide and iCUE widgets

Tap **iCUE Widgets** in the dashboard footer to request the XENEON EDGE's existing iCUE Widgets display mode. AeroGuide leaves your current game, achievement progress and browser sessions running in the background.

1. In CORSAIR iCUE, open XENEON EDGE → Screen Setup → Switch Display Mode. Enable or configure the display-mode shortcut (Corsair's default is Ctrl+Shift+D). Keep iCUE running.
2. On the first tap, confirm the same exact shortcut in AeroGuide. Change it later under Settings → iCUE shortcut. Select **L Ctrl** or **R Ctrl**, and choose the exact left/right Alt and Shift positions (or None where not used). The supported combinations remain Ctrl+Shift, Ctrl+Alt or Ctrl+Alt+Shift plus a letter, number or F1–F12. The preview shows the exact chord, such as `R Ctrl+L Shift+D`. Old unqualified shortcuts are interpreted as left modifiers, preserving their previous behavior. AeroGuide sends the distinct Windows modifier scan codes (including the extended-key flag for right Ctrl and right Alt), not just a generic Ctrl event. Right Alt may act as AltGr on some keyboard layouts.
3. To return from widgets, press that same physical shortcut, or right-click the AeroGuide notification-area icon and select **Return from iCUE widgets (toggle mode)**. If Desktop mode is already active, choose **Show AeroGuide (Desktop already active)** or double-click the tray icon to bring the dashboard back without toggling.

If the physical shortcut works but the AeroGuide button does not, v5.4.4 submits one timed press: modifier-down, 65 ms lead, mapped primary scan-code down, 145 ms hold, primary up, 35 ms release gap, modifiers up. It stops if the active window changes before the primary key, cleans up accepted key presses on partial failure, and never automatically retries. The settings dialog shows **Last attempt**, including the number of key events accepted by Windows; this is not confirmation from iCUE. You can optionally enable **Focus the iCUE window before sending** and leave the normal iCUE window open; AeroGuide asks Windows to focus it, and stops if Windows refuses. This can bring iCUE in front of your game, so it is off by default. If Windows accepts all events but iCUE does not switch, keep using the physical shortcut or the native iCUE toggle. No privilege escalation or security bypass is used.

This uses [Corsair's documented display-mode shortcut](https://www.corsair.com/us/en/explorer/diy-builder/accessories/how-to-switch-between-widgets-and-monitor-on-xeneon-edge/), not an undocumented iCUE profile editor. It only sends the selected shortcut following an explicit button/menu action and checks that iCUE is running. AeroGuide does not alter iCUE settings or detect its internal display-mode state. The iCUE widget screen belongs to iCUE; AeroGuide cannot insert a return button into that screen. If iCUE or Windows does not accept the simulated shortcut, use your physical shortcut instead; don't change Windows security settings. Live mode switching still requires physical EDGE/iCUE testing.

## Steam achievements and images

The left panel shows Steam achievement progress, three browsable achievements, and the game's completion percentage. The Achievements tab shows more achievements with All / Locked / Unlocked filters. Both use Steam's actual achievement icons, including the locked icon where provided. Missing images have a labeled status fallback. Spoiler-safe mode hides the title, description and icon of locked secret achievements (or achievements whose secret flag is unavailable).

- Open **Connect Steam** or Settings → Set account. Use your SteamID64 and personal user Web API key. The API key registration button opens Steam's official page. Never share the key or enter your Steam password into AeroGuide.
- If you choose to remember the connection, the key is encrypted with Windows DPAPI (current user) in `%LOCALAPPDATA%\AeroGuide\steam-key.dpapi`. Otherwise it stays in memory. Forget key deletes stored credentials and clears in-memory achievement data.
- The app uses Steam's GetPlayerAchievements and GetSchemaForGame endpoints. Local cache detection supplements these endpoints. Web API refreshes when the selected game changes, roughly every 10 seconds while playing, every 20 seconds while the achievement panel is visible, or every five minutes elsewhere. Sync requests an immediate update. Steam privacy settings and API support can prevent access; failed refreshes identify old results as cached. Some games have no Steam achievements.
- Spoiler-safe mode can be toggled in Settings. The app never changes your achievement unlock state.

## Automatic YouTube guides

The center pane is a real Microsoft Edge WebView2 browser, not an image or external-window shortcut. It supports normal YouTube browsing, search, scrolling and playback.

- The build includes Microsoft's official WebView2 SDK (pinned 1.0.3719.77), verified as a signed NuGet package before compilation. AeroGuide uses Windows' installed Evergreen WebView2 Runtime. There are no runtime SDK downloads, DLL installation or reuse of executable files from old versions.
- **Auto** is on by default. Whenever a new running Steam title is detected, AeroGuide searches YouTube for `<game name> guide`, even if the dashboard is manually pinned to another game. This replaces the previous guide page, so turn Auto off if you want to keep watching an existing video. If you have not enabled the browser, the search is queued until it is ready.
- **Guides** searches for the dashboard's selected game. Search allows a custom query. Back, reload and external-browser actions are available. Expand grows the browser into the case-wheel space; Shrink restores the three-panel view.
- If the runtime is missing, use the official Microsoft installation shortcut. If a YouTube page or playback is unsupported in the embedded browser, use the open-in-browser option. No YouTube API key is required, and no account or playback restrictions are bypassed.

The separate browser profile is at `%LOCALAPPDATA%\AeroGuide\youtube-webview-profile`. No Steam credentials are shared with it. Embedded navigation is restricted to HTTPS YouTube and Google consent/account hosts. The app does not import external browser cookies, expose native host objects, or allow unnecessary site permissions/downloads.

If browser files are missing, extract the complete new release package. If the Evergreen runtime is absent, use the official Microsoft runtime download link in AeroGuide. No files are downloaded into the app directory by AeroGuide itself.

## Dynamic game artwork

The selected game's existing Steam hero art (or available cover art) now forms a continuous, color-themed panorama across the navigation, content-panel gutters, and footer. The achievement panels, library, Intel and case display use additional real artwork only in available spaces; translucent dark surfaces and gradients keep text and controls readable. The YouTube browser itself stays unmodified. The panorama and artwork crops are cached per title, so the wheel shimmer does not repeatedly rescale large images. If Steam has no usable artwork, the original dark game-color theme remains. The app reuses the existing local/Steam CDN artwork cache, not new generated art.

## Library and Steam Store

The Library has two independent switches: **Installed / All Games** controls the collection, and **Tiles / Cases** controls its presentation. The original ten-tile, five-column, two-row grid retains its dimensions, selection border, paging, search and artwork. **Installed** shows local installation manifests (as does the Overview carousel); **All Games** includes the configured account's owned games returned by Steam, played free games, local installations, and explicitly labeled saved local profiles. Titles are deduplicated by App ID. Ownership and installation are separate: uninstalled account games are marked **Not installed**, not Launch. Local saved profiles remain available under All Games.

All Games reuses the existing SteamID64 and personal Steam Web API key for the official [GetOwnedGames](https://partner.steamgames.com/doc/webapi/IPlayerService#GetOwnedGames) endpoint, with names and played free titles requested without an app filter. Choose **Connect Steam** if not connected; Refresh rescans installations and requests the account library again. A session cache is refreshed at most every ten minutes while browsing All Games and cleared when the key or account changes. A failed or private response does not replace previously successful data, and the UI identifies cached or unavailable results. Without a visible account library, only local installations and saved profiles can be shown. Steam may omit private/hidden, unplayed free, shared, or otherwise unavailable licenses; the app does not claim to infer ownership from those omissions. The key remains on the PC as previously described and is sent only to Steam's API.

In **Cases** mode, the same real 3D case renderer, swipe/arrow/wheel navigation, shimmer, artwork caching, idle description and overall Steam review percentage are presented as a larger Library shelf with a separate details panel. Search and collection filters apply identically to tiles and cases. The Library shelf remembers its own focused case separately from the installed-game Overview carousel, so game auto-follow does not interrupt library browsing. **Open dashboard** selects a game for achievement tracking, **Launch** opens installed games through Steam, and **Install in Steam** explicitly requests Steam's normal install flow for an uninstalled account game. Steam handles installation and availability. Store page opens the official app page. Returning from the immersive Store retains the chosen library collection, presentation and search. Local art is still preferred and missing title art is fetched lazily for visible tiles or nearby cases only.

The main dashboard panels use one physical-pixel outlines at the current display scale, 4-design-unit side margins and inter-panel gaps, and taller frames. At native EDGE resolution that is an 8-pixel outer horizontal margin and 8-pixel gap; controls and the existing tile grid retain their hit-target sizes. The normal embedded YouTube viewport grows from 840 × 398 to 880 × 438 pixels, with the expanded view also using the reclaimed space. The immersive Store browser is unchanged.

The **Steam Store** button opens an immersive, embedded WebView2 browser displaying the official public Steam Store. AeroGuide's ordinary navigation, library panels, and footer fade out in 160 ms; the browser fills the entire client width and all space below a single compact touch toolbar. At the native 2560 × 720 EDGE resolution, the browser is 2560 × 656 (up from 2438 × 364), with default 100% zoom instead of 80%. **Return to Library** is always available at the top left, even during initialization or if the browser fails. Back, Home, Search, Reload and Open browser are kept on the same slim bar. Returning hides rather than recreates the Store and fades the original Library back in. The Library's search and page are preserved, and reentering Store keeps its browsing session. Store and YouTube use isolated WebView2 profiles. The Store confines top-level navigation to the official HTTPS Store, disables embedded downloads and unnecessary permissions, and directs sign-in, account and checkout to the regular browser. No Steam credentials or API keys are injected into the Store browser.

## Installed-game case wheel and reviews

- Swipe the carousel to browse, use the arrow buttons or mouse wheel, or tap a neighboring case to bring it to the center. The wheel wraps around and animates between cases. Each case is an original projected 3D box with visible depth, a top edge, spine and shadow. Off-center cases have a subtle moving cover reflection; the focused case stays steady and bright.
- When you stop interacting for about one second, the focused game's short Steam Store description appears automatically, with the overall percentage of positive reviews and the review count. The percentage is positive reviews divided by positive plus negative reviews, rounded to a whole percent. The query requests all languages, all-time Steam-purchaser reviews, and Steam's default off-topic review exclusion. Other Steam store filters may yield a different score. Unrated or unavailable titles show a clear fallback, not a fabricated score.
- The public review endpoint requires no personal API key. Descriptions use Steam Store's public app-details endpoint, which is not a guaranteed official Steamworks API. Games without public store pages or data may not have descriptions, ratings or art. Review values are cached for 30 minutes.
- Select game switches the dashboard to the centered title. Launch uses the normal Steam launch URI, and All games opens the library. AeroGuide reads local Steam installation manifests, including additional drive libraries. Some software tools also have manifests. Nonstandard installations, remote-play titles and games launched through other services may need manual selection.
- Case artwork is read from your active Steam account's custom grid art, current and older local library-cache layouts (including content-hash subdirectories), and the successful-download cache. When missing, the app queries Steam Store asset metadata for the exact versioned portrait URL, tries Steam CDN alternatives, and falls back to a genuine uncropped landscape header when there is no vertical cover. Only games with no available art show a title-only case. The selected game's real cover/hero art and dominant-color accent personalize the dashboard. The app does not create imitation game artwork.
- Successful remote art is cached for up to 14 days under `%LOCALAPPDATA%\AeroGuide\artwork-v5`. Failed loads retry automatically; use **Settings → Retry missing artwork** to reset the retry timers and return to Overview. The app does not change your Steam artwork files. Opening Steam's Library may populate its local cache for titles that lack public art. Region-restricted, delisted, offline, and unpublished titles can still lack available images. Achievement image downloads also retry on failure and use alternate Steam asset hosts when appropriate.

The Intel tab retains game artwork, session time, observed playtime, editable notes, and store/guide shortcuts. Observed playtime is measured while AeroGuide is open, not Steam lifetime playtime. The app reads Steam metadata and public services only; it does not modify game files, inject code into games, or read game memory.

## Manual in-app updates

AeroGuide checks the latest stable release shortly after startup and every six hours when Auto check is enabled. In Settings, select **Check updates** and explicitly approve **Install**. No download or installation starts automatically. The app downloads only the official versioned Windows x64 MSI, restricts redirects to GitHub's known HTTPS release hosts, and checks the published SHA-256, exact size, MSI compound-file header, and read-only Windows Installer product identity, version, upgrade code and per-user scope. The download can be canceled. The app calls Windows Attachment Services to enforce normal attachment policy and security scanning; if blocked or canceled, it does not launch the installer. No silent install, custom update launcher, security bypass, or self-replacement is used. Windows Installer displays its normal prompts, AeroGuide closes, and the installed AeroGuide is relaunched after successful interactive completion by the MSI's standard type-18 installed-file action. If the system suppresses the installer UI or the launch fails, reopen the app from Start. Installed releases use the same MSI UpgradeCode; Windows Installer handles major upgrades and rejects downgrades. The one-time transition from older ZIP builds requires installing the new MSI; old portable files are not overwritten. The user data folder and running Steam game are not changed.

## Security and distribution

Version 5.3.0 removed the legacy native launcher from the distributed application, first-run source compilation, runtime browser SDK installation and self-replacing updater. Version 5.4.0 adds explicitly approved installation using a conventional per-user Windows Installer package and Windows Attachment Services. This is a structural security improvement, not a promise that antivirus products will clear the release. Windows Defender reportedly flagged the older v5.2.0 download; do not restore or run a quarantined copy. AeroGuide is not Authenticode-signed. If Windows flags a file, leave protection enabled, report the detection name and hash, and request analysis from [Microsoft Security Intelligence](https://www.microsoft.com/en-us/wdsi/filesubmission). See the release's BUILD_VERIFICATION.txt for actual test results and Defender scan availability.

## Publish another release

Maintain version.txt, ReleaseUpdater.Current in src/AeroGuide.cs, assembly metadata in src/AssemblyInfo.cs, and the manifest's application version. Commit to main. GitHub Actions verifies Microsoft's signed NuGet package, compiles the app directly on a Windows runner, builds a standard per-user MSI with WiX, tests installer identity/integrity plus real installation, interactive upgrade/relaunch, and uninstall, validates the package and checksums, scans with Defender when available, and refuses publication if that scan reports a release-file detection. The workflow publishes a Windows MSI, complete portable ZIP, SHA256SUMS.txt and BUILD_VERIFICATION.txt; it never overwrites existing published assets. For a correction, bump the version. No token is built into the app.

## Included brand

The original teal compass / A logo is embedded as the compiled app's multi-resolution Windows icon and its window/header mark. Editable PNG and ICO files are in assets/.

## Source and compilation

On Windows with PowerShell 7, the .NET SDK and the in-box .NET Framework compiler, run `pwsh -File src/Build-Release.ps1` from the repository. The script verifies the signed official SDK package before compiling and places all files into build/release-VERSION. Run `pwsh -File src/Build-Installer.ps1` to build the official MSI, then `python src/package_release.py` for the portable ZIP and checksum manifest. The optional -TestInstall switch is only for a fresh, disposable CI runner. Windows updater metadata tests exercise version gating and canonical release URL validation. The Windows tests also check ultrawide artwork crop geometry, matching partial wheel-repaint coordinates, portrait fallback color, text contrast against bright artwork, exact Library tile proportions, distinct game art, hero preference Store navigation URL policy, immersive browser geometry and nonoverlapping touch targets across display sizes, fade endpoints, iCUE shortcut confirmation and validation, all 16 supported left/right combinations, exact key-down/release sequences, physical modifier and primary-key scan codes, extended flags, timed press/hold/release phases, partial failure cleanup, focus-change cancellation, and native x64 INPUT layout without dispatching keyboard events. Projected case geometry and asset paths are tested separately. Live Windows UI, Steam account access and YouTube playback on physical EDGE hardware still require device testing.
