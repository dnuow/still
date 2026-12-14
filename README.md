# Still

A small Windows picture viewer and copy editor. Open a file, drop a folder, paste from the clipboard or browse a collection of favourites. Still runs in one process. Closing the last window leaves no Still service or tray agent.

![Still](docs/mark.png)

## Install and update

Run `Still-Setup-x64.exe` on x64 Windows 10 or 11 with .NET Framework 4.8. The setup installs for the current user under `%LOCALAPPDATA%\Programs\Still`. It adds a Start menu entry, an optional desktop shortcut and the Explorer commands **View with Still** and **Edit with Still**. It keeps Windows' existing default image associations. Close Still and run a newer installer to update in place. The installer has a fixed application ID. Windows Settings → Apps can uninstall it.

The executable also runs directly. Preferences, favourites, optional history, the wallpaper accent cache and any applied desktop pictures are kept in `%LOCALAPPDATA%\Still`. Recent history is off by default. Favourites store local paths. File contents are never uploaded. The app has no network updater.

## Start picture

Click the picture on the left of the start screen to choose a local image, the desktop wallpaper (default), or Stripes only. Drag the image in Fill mode to frame it. Fit shows the entire picture. Fine dither is the default. You can also choose 2, 3, 4 or 6 pixel blocks or Smooth. The sky behind the controls can follow the active accent, stay blue or be replaced with plain graphite. The three cutouts in the preview expose the backing without modifying the source. With the stock Windows wallpaper or no wallpaper, desktop mode shows stripes on a dark square. Explicit picture choices take priority. The panel and sky have separate pixel settings. You can also right-click a picture in the viewer and select Use as start picture. Still saves the selected source path and framing in start-picture.txt in its settings folder. If the source moves, click the empty panel to choose a replacement.

The start screen's Pixel button applies a 16-level brightness dither to the background. It starts off. Open Background and turn Pixel on to reveal the size button. Click it to cycle from 1 to 4 px. Save keeps the setting. The Sky preset lifts midtones and follows the desktop accent. Custom photos keep their own exposure.

Animated GIFs play in the viewer using their frame delays and loop counts. The transport buttons step through frames, pause or replay. Editing and copying use the current frame. Exporting a PNG or JPEG saves one still image.

To supply personal sky artwork for a local build, run tools/PrepareSky.ps1 -Source <picture> after building and before compiling the installer. This writes bin/Still-sky.jpg, which is included in the local installer and excluded from Git. Without it, Still uses a gradient.

## Icon colour

The window icon follows the accent, including live colour previews. The installed app publishes saved colours to Still-stripes.ico for the desktop, Start menu, Explorer commands and taskbar shortcut. Windows may cache old icons. The executable retains a fixed fallback icon. Portable builds update only their own window. Still does not install a resident service.

For this workstation the existing wallpaper helper also calls ShellIcon.WallpaperChanged(accent) when it publishes a desktop palette. This optional integration uses src/StripeIcon.cs and src/ShellIcon.cs in the helper build, respects sync=Off and works when Still is closed.

## Viewer and editor controls

Press F1 to open the in-window shortcut guide. Esc closes it. Click the zoom readout to toggle fit and actual size. The two comparison labels identify the pinned image and the current image. Drag the ridged divider to change the split.

Click the filename display to reveal the file in Explorer. The title bar shows the current mode and folder. The settings key opens the F2 panel. Click a setting with a down arrow to choose its value directly.

Use the gallery scrollbar to jump or drag through a folder. The plus and minus buttons change grid density while keeping the selected tile or first visible item in view. Clear the filename filter with the cross at its right end.

In the editor, drag a tone slider to adjust brightness, contrast or saturation. Click the corresponding number to reset only that adjustment. Hold Before to preview the image without tone adjustments. Crop and orientation stay in place.

## Select and export

In the gallery, press Select to mark pictures with ordinary clicks, or use Ctrl+click to toggle a picture and Shift+click to add a range. Space marks the focused tile when the filter is empty or Select mode is on. Ctrl+A adds all current matches. Picks survive filtering and sorting, including hidden picks. Esc dismisses export options or clears the selection. Leaving the gallery ends the selection.

Enter opens only the picks. Use Space in the viewer to play them as a slideshow. Copy files (Ctrl+C) places the original files on the clipboard for Explorer. Favourite adds the group without duplicating entries.

Export (Ctrl+S) creates copies in a chosen folder. Click the format and size buttons to cycle between PNG or JPEG and longest edges of 640, 1280, 1920, 2560, 3840 or original size. Smaller pictures stay small. JPEG flattens transparency on white and uses the quality set in F2. Existing files get left alone and duplicate names receive numbered suffixes. Conversion uses the original files and processes one image at a time. Metadata and animation are not preserved. Cancel or Esc stops after the current file and leaves completed copies intact.

## Controls

| Action | Key |
| --- | --- |
| Show shortcuts or customise | F1 or F2 |
| Open pictures or a folder | Ctrl+O or Ctrl+Shift+O |
| Paste a bitmap or file selection | Ctrl+V |
| Show the gallery | Tab, then type a filename filter |
| Browse the gallery | Arrows, Page Up/Down, Enter, Esc |
| Switch photos | Left/Right, Home/End, side mouse buttons |
| Toggle filmstrip or cycle the surround | G or B |
| Star the current image | F |
| Favourites or recent pictures | Ctrl+L or Ctrl+H |
| Play or pause a slideshow | Space or Shift+Space on a GIF |
| Play, pause or replay a GIF | P or Space |
| Previous or next GIF frame | Comma or period |
| Fit or actual pixels | 0 or 1 |
| Zoom and pan | Wheel or +/−, then drag |
| Compare against the current picture | A, change picture, drag the divider, A to clear |
| Inspect a pixel or copy its hex colour | I or Ctrl+click |
| Edit or preview wallpaper | C or W |
| Rotate right or left | R or Shift+R |
| Copy the picture or editor result | Ctrl+C |
| Save a new file | Ctrl+S |
| Reload from disk | F5 |
| Full screen | F11, Enter or double-click |
| Back or close | Esc |

To crop, choose a ratio and drag the corners or scroll over the selection. Arrow keys nudge by one pixel. Hold Shift for ten. Enter a width to resize proportionally. Brightness, contrast, saturation, monochrome and mirror affect the exported copy. Click a numeric adjustment to reset it. Save a new PNG or JPEG to keep edits. Existing files are never overwritten. Leaving the editor or opening another picture discards unexported adjustments. In wallpaper mode Ctrl+S applies the preview to the Windows desktop using the primary screen resolution.

## Build

Run from the repository root in PowerShell. The project uses the Windows .NET Framework compiler and no downloaded NuGet packages. Packaging is optional and requires Inno Setup 6 with ISCC on PATH.

```powershell
.\Build.ps1 -Test
.\bin\Still.exe
.\bin\Still.exe --edit "C:\Pictures\example.png"
ISCC.exe .\Still.iss
```

The tests use a temporary directory under bin, generated fixtures and an off-screen window. The test build cannot apply a system wallpaper. Pass `-Picture` for a custom sample. The test harness writes renderings and timings under bin. The installed-build probe in `tests\Installed.ps1` loads the installed assembly off-screen with isolated settings, reads the real desktop accent and reports working set and private memory. Pass folders or files with `-Pictures` and optionally set `-Exe` to compare another build. A folder run draws each page, awaits the thumbnail queue, counts failed decodes and measures memory again after Back. It does not write to the sample folder. For a release, update the assembly versions in `src\Version.cs`, rerun the tests and recompile the installer without changing AppId.

## Implementation

- C# and Windows Forms provide the window and input. GDI+ draws the controls on demand. Windows Imaging Component decodes and scales the first frame of each image. Still uses a bundled x64 libwebp 1.6.0 decoder for static WebP when Windows cannot open it. Keep libwebpdecoder.dll and libwebp-LICENSE.txt beside the executable for portable use. HEIC and AVIF require Windows codecs. Gallery and filmstrip previews can use the DC coefficients of progressive JPEGs for lower peak memory. Viewing and editing use the regular decoder. Animation, RAW development and metadata-preserving export are outside this version.
- Fit previews use roughly 1.55 million pixels at most by default. The original is decoded for zoom, pixel inspection, edits and copying. The gallery uses a matching embedded preview when available. Its worker keeps the visible grid plus up to six extra thumbnails while scrolling. Back releases the thumbnail cache and the start screen releases the viewer buffer. A newer navigation request supersedes queued work. Extremely large sources above 135 megapixels are refused.
- The 50 MB target covers ordinary fit-view use. Full-resolution operations, large displays, decoders and two-image comparisons can require more memory. One 6000 × 4000 32-bit bitmap alone takes 96 MB.
- The desktop watcher samples Windows' TranscodedWallpaper with the shared 68 × 42 HSL algorithm and stores a small timestamped colour cache. The custom accent works independently. No browser integration is required.
- The original WPF prototype is preserved at commit 67e52b9. The active build compiles only src and the icon tool.
