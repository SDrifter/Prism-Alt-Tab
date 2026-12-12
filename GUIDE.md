# Prism Alt+Tab guide

A customizable Alt+Tab switcher for Windows 11 x64. Tap to return to your previous window or hold Alt to browse, search and preview what’s open. The app runs locally and uses Windows Desktop Window Manager for live previews.

![Studio with Fjord and eight sample windows](docs/studio.png)

## Try it

Extract `Prism-Alt-Tab-Windows-x64.zip` and open `PrismAltTab.exe`. Choose a look, then press **Alt+Tab**. Closing the settings window leaves the switcher in the notification area. Right-click the tray icon to turn custom switching off or exit.

The executable is unsigned. You can also build from source using 64-bit Windows PowerShell 5.1 and .NET Framework 4.8. No external packages, administrator account, wallpaper tool or custom shell are required.

### Install or remove Prism

For the easiest setup, run [Prism Alt+Tab Setup](https://github.com/SDrifter/Prism-Alt-Tab/releases/latest/download/Prism-Alt-Tab-Setup-x64.exe) and choose whether to start Prism when you sign in. To remove this installation, use **Settings → Apps → Installed apps → Prism Alt+Tab → Uninstall**. Local settings and any saved background remain.

Developers can instead install from the source directory with Windows PowerShell. Exit any portable copy first.

```powershell
.\Install.ps1
```

This installs to `%LOCALAPPDATA%\PrismAltTab` and creates Start menu and Startup shortcuts for the current account. For a script installation, run `.\Install.ps1 -Remove` to stop the installed app and remove those shortcuts and the executable. Preferences and the previous binary backup, if present, remain in the same folder.

## Switch windows

| Action | Control |
| --- | --- |
| Return to the previous window | Tap **Alt+Tab** |
| Browse forward or backward | Hold **Alt** and press **Tab** or **Shift+Tab** |
| Navigate | Arrow keys or mouse wheel. Up and down move between rows in Grid |
| Filter windows | Keep holding **Alt** and type letters, digits or spaces. **Backspace** edits |
| Select | Release **Alt**, press **Enter** or click a window |
| Cancel | **Esc** |
| Use the Windows switcher | **Ctrl+Alt+Tab** |
| Open settings | Click the gear, left-click the tray icon or launch Prism Alt+Tab again |

## Make it yours

The **Themes** gallery includes 24 presets. **Wallpaper** uses the Windows accent by default and follows a compatible local wallpaper picker when present. **Custom** lets you enter a hex color, choose a light or dark base and try nine original artwork styles. Press **Enter** to apply a hex value.

![Theme gallery with the Crimson palette](docs/themes.png)

| Layout | How it works |
| --- | --- |
| Studio | A list beside a large live preview |
| Compact | A list that shrinks for fewer windows |
| Grid | Tiles with icons and optional titles |
| Strip | A single row of icons with details underneath |
| Focus | A large preview above a ribbon of icons |

![Grid with the Obsidian theme](docs/grid.png)

[View Compact](docs/compact.png) · [View Strip](docs/strip.png) · [View Focus](docs/focus.png)

**Layout** controls size, vertical position, monitor, window titles and previews. **Style** changes selection markers, corner shape, surface, motion, preview backdrop and hold delay. Short taps skip the panel. Auto waits 55 ms in Smooth or Off mode and 32 ms in Snappy mode. Windows reduced-motion preferences take priority. Glass falls back to a solid surface when unavailable.

[Custom theme editor](docs/custom.png) · [Layout settings](docs/layouts.png) · [Style settings](docs/style.png)

Use **Ctrl+Tab** to move between settings pages and the arrow keys to select options. Settings save immediately. **Undo** or **Ctrl+Z** restores earlier choices in the current window, including profile imports and resets.

### Use a photo as the background

Open **Photo → Choose photo** or drop an image onto the frame. It appears behind the switcher in all five layouts. The Windows desktop wallpaper stays as it was.

![Photo settings with an illustrated sunset and the focal point over the sun](docs/photo.png)

- **Fill** crops to fit. Click the subject in the photo or use the arrow keys to move the focal point. Hold Shift for finer adjustments. **Home** or **Recenter** puts it back in the middle.
- **Fit** preserves the entire photo. **Tile** repeats a pattern. Choose **Subtle**, **Balanced** or **Bold** to control how clearly the photo shows through.
- To reveal more of the photo in Studio or Focus, set **Layout → Previews → Icon**. **Photo → Background → Theme** switches back to the theme artwork while keeping your photo available.
- **Remove** deletes the stored copy. Your original stays untouched. Replacing or removing the file is separate from Undo. Resetting your preferences hides the copy.

JPEG, PNG, BMP, GIF and TIFF files up to 64 MiB and 64 megapixels are supported, with a maximum of 32,768 pixels per side. Multi-frame files use the first frame. Prism Alt+Tab stores a resized PNG without the source metadata at `%LOCALAPPDATA%\PrismAltTab\background.png`. Its longest side is at most 2,048 pixels. The original can move after import. Remove the photo before uninstalling if you want to clear that copy.

### Share a profile

Choose **Export** to save a JSON profile. Choose **Import** to apply one. Profiles contain appearance and placement preferences, including the custom palette. Pausing the switcher, photos and photo settings stay local to your account. Importing a profile leaves your photo selection alone. Display names, personal file paths, app lists and window titles are excluded.

For example, save the following as `quiet.json` and import it to try a distraction-free setup. Omitted options use their defaults.

```json
{
  "Format": "PrismAltTab/1",
  "Theme": "Graphite",
  "Layout": "Strip",
  "Highlight": "Outline",
  "Position": "Bottom",
  "Material": "Solid",
  "ShowTitles": false,
  "Preview": false
}
```

## Privacy and compatibility

- The app uses a per-session keyboard hook for Alt+Tab. The search filter only accepts text during a switch. Window icons and captions stay in memory. Prism Alt+Tab has no network service, account, telemetry or screenshot history.
- To keep document names and window contents out of the panel, set **Window titles** to **Hide** and **Previews** to **Icon**. Search can still match titles. These options control the switcher display only.
- Minimized or protected windows may provide a previous frame or an icon. Windows controls activation of elevated windows and behavior on secure desktops. Exclusive fullscreen games and other shortcut tools may take priority.
- If a tiling window manager moves the panel, add `PrismAltTab.exe` to its ignore rules. The optional picker integration reads a six-digit hex color from `%USERPROFILE%\.glzr\komorebi-trial\widgets\sakura-dock\native\wallpaper-accent.json`.
- Local preferences live in `%LOCALAPPDATA%\PrismAltTab\settings.json`. A failed startup can leave a diagnostic stack trace in `last-error.txt`. Avoid attaching unreviewed diagnostic files to public reports.

## Develop and package

Run these commands from the source root in Windows PowerShell.

```powershell
.\Build.ps1
.\Build.ps1 -Harness .\tests\CheckSwitch.cs -Main CheckSwitch
& "$env:LOCALAPPDATA\PrismAltTabLab\SwitchReview.exe"
.\Build.ps1 -Harness .\tests\CheckPhotoStore.cs -Main CheckPhotoStore
& "$env:LOCALAPPDATA\PrismAltTabLab\SwitchReview.exe"
.\Package.ps1
```

The default build goes to `%LOCALAPPDATA%\PrismAltTabLab\PrismAltTab.exe`. The tests check layout geometry, navigation, profile validation, theme contrast, controls and rendering without registering a keyboard hook. Local timings exclude the hold delay and desktop compositor.

Packaging builds from an extracted copy of the source archive and verifies both ZIPs. The default output folder is `%LOCALAPPDATA%\PrismAltTabLab\release`. It contains `Prism-Alt-Tab-Source.zip`, `Prism-Alt-Tab-Windows-x64.zip` and `SHA256SUMS.txt`. To recheck them, run `.\tests\CheckPackage.ps1`.

To include the setup wizard, install Inno Setup 6.3 or newer and run `.\Package.ps1 -WithSetup -Destination .\release` in a fresh output folder. The setup and ZIP use the same compiled executable.

To regenerate the PNGs from synthetic windows and original vector art, run the following.

```powershell
.\Build.ps1 -Harness .\tests\RenderSamples.cs -Main RenderSamples
& "$env:LOCALAPPDATA\PrismAltTabLab\SwitchReview.exe" .\docs
```
