# SCUM MiniMap v2.3.30

SCUM MiniMap is an external map overlay and road-navigation utility for SCUM, built for the Skynett community. This fork ([`NobodySan97/MiniMap`](https://github.com/NobodySan97/MiniMap), forked from [`Mike-Rafone-SCUM/MiniMap`](https://github.com/Mike-Rafone-SCUM/MiniMap)) includes a WPF tactical map, compact minimap HUD, Settings, first-time setup guide, Squad GPS, and Zone Creator.

## Highlights

- **60 FPS compact HUD motion:** Smooth position and heading interpolation on the compact WPF minimap with cached terrain geometry.
- **24 Squad GPS colours:** High-contrast 24-colour member swatch palette for clear distinction in larger squads.
- **Reliable hooks & focus handling:** Seamless keyboard/mouse hook replacement without unhooked gaps, fast `QueryFullProcessImageName` foreground process checks, session-aware hotkey dispatch between SCUM and MiniMap windows, guaranteed Settings toggle access, and automatic clearing of stale WPF text-editing focus.
- **Window & lifecycle safety:** Restores a minimized HUD via `SW_SHOWNOACTIVATE` without stealing SCUM focus, keeps update and admin confirmation dialogs above topmost WPF windows, avoids re-showing the HUD or sending extra map keys on exit, and guards async shutdown/disposal races across POI streaming, auto-launch settings, and relay groups.
- **Fork auto-updater:** Configured for [`NobodySan97/MiniMap`](https://github.com/NobodySan97/MiniMap/releases) with automated tag-based GitHub Releases.

## Install & Setup

1. Download and extract the **complete release ZIP** from [GitHub Releases](https://github.com/NobodySan97/MiniMap/releases). Keep the `assets` folder beside `SkynettMiniMap.exe` (the `.exe` alone is not a complete installation).
2. Run `SkynettMiniMap.exe` and approve the administrator UAC prompt so input/hooks can interact with an elevated SCUM process.
3. Run SCUM in **Windowed** or **Borderless Window** mode (exclusive fullscreen blocks external desktop overlays).
4. In SCUM Controls, bind **Copy Location** to **NumPad /** (without Ctrl, Shift, or Alt), or set the exact same single key in both SCUM and MiniMap.
5. Complete the first-time setup checklist by confirming your **Copy Location** key in-game, then click **Done** (or continue through optional appearance, map layer, zoom, and Squad GPS pages).

- **Upgrading from an older EXE-only release:** Extract the full ZIP and run `Update-MiniMap.cmd`. Subsequent automatic updates download and verify the complete package automatically (`update.txt` + `SkynettMiniMap.zip`, SHA-256 checked before replacing `SkynettMiniMap.exe` and `assets/`).
- **Profiles & data:** Release settings, zones, presets, and kits are stored in `%LOCALAPPDATA%\ScumMiniMap` (`%LOCALAPPDATA%\ScumMiniMap-ResponsivenessTest` for Test builds). Installation assets are checksum-verified at startup; re-extract the full ZIP if modified or missing.
- **MusicalScumbag users:** Use the updated **F10** auto-walk build so it does not conflict with MiniMap's default `NumPad /` binding.

## Automatic Launch with SCUM

In **Settings > General**, enable **Start MiniMap with SCUM and close it when SCUM exits** (disabled by default):

- Registers a Windows Task Scheduler watcher (`%LOCALAPPDATA%\ScumMiniMap\auto-launch\watch-scum.ps1`) for your current Windows account (no password stored).
- Checks the local Windows session for `SCUM.exe` / `SCUM-Win64-Shipping.exe` every `2s`, launches MiniMap (`--auto-scum`) when the game starts, and saves and closes MiniMap `10s` after the game exits.
- Closing MiniMap manually pauses auto-relaunch until the next SCUM session.
- **Disable this option before moving or deleting the application folder**, then re-enable it from the new folder. Errors are logged in `auto-launch/watcher.log`.

## Controls & Input Protection

| Default key | Action |
|---|---|
| `M` (or your SCUM Map key) | Open / close the tactical map |
| `Home` | Open / close Settings |
| `Insert` | Save a named waypoint |
| `Delete` | Search places or grid sectors |
| `End` | Show / hide the compact minimap HUD |
| `PageUp` / `PageDown` | Zoom in / out |
| `Down Arrow` | Add a death marker |
| `NumPad +` | Open the player directory |

All shortcuts can be rebound or unbound in **Settings > Shortcuts** (plus optional bindings for reset zoom, clear route, Zone Creator, setup guide, admin tools, and Squad pings). Coordinate copying automatically pauses while SCUM chat is open (press `Esc` to end the chat session; `Enter` keeps chat protection active), while inventory/navigation menus are open, or when SCUM loses focus.

## Tactical Map & Compact Minimap (HUD)

- **Tactical map:** Transparent overlay around the world map with a collapsible sidebar and floating quick-action rail (close, collapse/expand, Settings, setup guide, clear death markers). Terrain opacity is automatic (`0%` at `1×` zoom, `100%` above `1×`); compact HUD opacity is configured independently.
- **Positioning & recovery:** Under **Settings > Appearance > Positioning**, choose **Main map position and size** (*Fit to SCUM window* or *Manual* pixel coordinates / *Move and resize preview* with 1-pixel nudge controls) or **Move minimap** for the HUD. Multi-monitor and negative coordinates are supported, off-screen positions recover onto connected monitors, and restoring a minimized HUD never steals keyboard focus from SCUM.
- **Bottom toolbar:** Drag the left handle to move controls, drag the right handle to resize (`70%`–`160%`), or right-click to reset for the current session.

## Navigation, POIs, Wildlife & Custom Zones

- **Search & click-to-navigate:** Search by POI name or grid sector, or click anywhere on the world map (terrain or water, even at `0%` opacity) to plot a road route. Solid lines follow calculated roads; dashed segments give direct guidance when no road exists. Off-screen destinations display a directional arrow at the viewport edge.
- **POIs & wildlife:** Toggle POI groups/types and inspect location details plus active fish/animal species by hovering markers or wildlife polygons.
- **Zone packs & Zone Creator:** Place custom pack folders beside the executable (e.g. `zones/<pack>/zones.tsv`) for automatic background detection and live reload, or open **Zone Creator** to draw polygons, rectangles, and circles, align screenshots with 2 landmarks, multi-select (`Ctrl`/`Shift` click or match colour), edit independent outline/fill colours & opacity, and import `.tsv` files via **Enable opening zone TSV files**.
- **Death markers:** Tracked automatically (red tombstone with age) or added via hotkey; recovery auto-clears after leaving `50 m`, returning within `25 m`, and moving `100 m` away, or delete manually from right-click / floating rail.

## Squad GPS, Routes & Map Presets

- **Squad GPS groups:** Host a squad (squad name + leader name) or join with an invite code through the encrypted relay without home port forwarding. Group credentials are encrypted with Windows account protection and reconnect automatically on launch. **Leave group** pauses auto-reconnect while keeping the code; **Forget on this PC** removes local membership only; owners can rotate codes, save shared group names, or **Delete group** for everyone.
- **Member colours & teammate tools:** Pick from **24 high-contrast member colours** applied to your arrow, shared routes, and markers. View live teammate connection status, toggle per-player visibility, **Follow teammate**, or send **Danger**, **Loot**, and **Pick me up** pings (60s lifetime, 2s cooldown).
- **Ordered routes:** Add up to `16` ordered stops via map right-click, search results, or **Routes**, and switch between **Solo route** and **Shared route** (stops advance within `40 m`).
- **Map presets:** Save up to `24` per-map presets storing categories, custom zones, layers, zoom, rotation, clustering, and HUD opacity.

## Settings, Languages & Compatibility

- **Settings categories:** Organized into 6 categories (*General*, *Appearance*, *Tracking and voice*, *Shortcuts*, *Groups and routes*, *Tools and data*). Navigate via mouse or `Ctrl+Tab` / `Ctrl+Shift+Tab`.
- **Languages & voice:** Supports 22 UI languages and local voice navigation packs (add custom MP3 folders under `%LOCALAPPDATA%\ScumMiniMap\voice-navigation`).
- **Admin & legacy mode:** Admin commands, player directory, spawn kit catalog, and profiles remain accessible via Settings, tray, and shortcuts (requires matching SCUM admin permissions). Launch `SkynettMiniMap.exe --legacy-ui` to use the original WinForms frontend when full directional cones, arbitrary custom terrain images, history hover timestamps, or admin-player overlays are needed.

## Troubleshooting & Persistence

| Symptom | Resolution |
|---|---|
| Missing or modified assets | Re-extract the complete release ZIP; keep `assets` beside `SkynettMiniMap.exe`. |
| Unreadable presets | Use **Back up and reset** in Map presets; the previous file is preserved as a recovery backup. |
| Save failed | Verify folder permissions and free disk space, then retry before closing Settings. |
| Group code rejected | Ask the squad owner for the current invite code (it may have been rotated). |
| Group limit reached | Use **Forget on this PC** on an unused group locally. |
| Host disconnected you | Reconnect manually in **Squad GPS** or restart MiniMap. |
| Sharing unavailable | Verify internet connectivity; solo map features remain available offline. |

Settings, bindings, waypoints, custom zones, presets, and Squad GPS memberships persist in your Windows profile (`%LOCALAPPDATA%\ScumMiniMap`). Route drafts, pings, per-player visibility toggles, and death-recovery progress are session-local.

## Source, Build & Credits

- **Releases & Changelog:** [GitHub Releases](https://github.com/NobodySan97/MiniMap/releases) · [CHANGELOG.md](CHANGELOG.md)
- **Upstream project:** [`Mike-Rafone-SCUM/MiniMap`](https://github.com/Mike-Rafone-SCUM/MiniMap)
- **Building from source:** Run `Build.ps1 -Configuration Release` or `Build.ps1 -Configuration Test` (published output directories are immutable).
- **Credits & Disclaimer:** Map datasets, wildlife regions, fonts, and third-party resources keep their credits in [ATTRIBUTION.md](ATTRIBUTION.md). SCUM MiniMap is an independent community tool, does not read game memory or inject DLLs, and is not affiliated with or endorsed by the developers of SCUM.
