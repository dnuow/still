<div align="center">

<img src="docs/wordmark.svg" alt="STILL" height="56" />

<br/>

**Lightweight, GPU-accelerated Windows image viewer, gallery, and copy editor.**

*About 40 MB at launch · Windows x64*

[![Latest Release](https://img.shields.io/github/v/release/dnuow/still?style=flat-square&color=BDC59B&labelColor=18191C)](https://github.com/dnuow/still/releases/latest)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-18191C?style=flat-square&labelColor=232528)
![Runtime](https://img.shields.io/badge/.NET-4.8%20%2B%20Direct2D-18191C?style=flat-square&labelColor=232528)

[**Download Installer (`Still-Setup-x64.exe`)**](https://github.com/dnuow/still/releases/latest) · [**Download Portable (`Still-Portable-x64.zip`)**](https://github.com/dnuow/still/releases/latest)

[**Download Linux preview (.deb)**](https://github.com/dnuow/still/releases/latest/download/Still-Linux-amd64.deb) · [Ubuntu 24.04 amd64 installation](linux/README.md#install)

</div>

---

<p align="center">
  <img src="docs/start.png" alt="Still Start Screen" width="100%" />
</p>

**Language** · Press **F2 → Appearance → Language** for English, Português (Brasil) or 日本語. Choose **Save** to keep your selection.

## Highlights

- **Direct2D GPU Acceleration** — native `d2d1.dll` viewer canvas with VRAM texture caching, zero-alloc surround glow, in-place animation updates, and automatic GDI+ fallback.
- **Instant Browsing** — 1-image background lookahead pre-decoding, streaming animated GIF / WebP / APNG playback, and bicubic gallery thumbnails (`Sharp` / `Full` / `Fast`).
- **Wide Format Support** — PNG, APNG, JPEG (progressive preview), GIF, static & animated WebP, HEIC/HEIF/AVIF/JXL (via WIC), QOI, TGA, ICO/CUR, BMP, TIFF, and Camera RAW embedded JPEG previews (`.cr2`, `.nef`, `.arw`, `.dng`, `.orf`, `.rw2`).
- **Non-Destructive Copy Editor** — screen-fitted high-FPS live preview, `Crop` / `Draw` / `Arrow` / `Box` / `Redact` / `Pixelate` / `Blur`, RGB/Luma oscilloscope histogram, `Brightness` / `Contrast` / `Saturation` / `Temperature` / `Sharpen` / `Vignette` / `Straighten`, 1-click Looks, Undo/Redo, Quick Save, and Desktop / Lock Screen / Both per-monitor wallpaper targeting.
- **Dynamic Accent Sync** — derives its accent colour and taskbar/shortcut icon directly from your desktop wallpaper or start-screen background.
- **Portable Ready** — place `portable.txt` next to `Still.exe` (included in `Still-Portable-x64.zip`) to store all settings, favourites, and caches inside a local `Data\` folder.

---

## Quick controls

- Press **Tab** for the gallery. Mark two images with **Ctrl+click** and press **A** to compare them.
- Press **C** to edit. Use Redact for an opaque cover. Pixelate and Blur are visual effects and may leave details recognisable. **Ctrl+Z** and **Ctrl+Y** undo and redo edits.
- **Ctrl+Shift+S** saves an edited copy beside the original. Check the final framing before sharing a redacted image.
- Press **F2** to customise the viewer. The Start tab opens background settings. Choose a picture or sky to try Dither, ASCII, Halftone or Scanlines.

## Screenshots

### Viewer & Filmstrip
<p align="center">
  <img src="docs/viewer.png" alt="Still Viewer" width="100%" />
</p>

### Copy Editor & Histogram
<p align="center">
  <img src="docs/editor.png" alt="Still Editor" width="100%" />
</p>

### Folder Gallery
<p align="center">
  <img src="docs/gallery.png" alt="Still Gallery" width="100%" />
</p>

### Live Customise Drawer
<p align="center">
  <img src="docs/settings.png" alt="Still Customise" width="100%" />
</p>

---

## Keyboard Shortcuts

| Scope | Action | Shortcut |
| :--- | :--- | :--- |
| **Open** | Open image / folder / paste | `Ctrl+O` / `Ctrl+Shift+O` / `Ctrl+V` |
| **Viewer** | Previous / next photo | `Left` / `Right` |
| **Viewer** | Gallery / filmstrip / fit / 1:1 | `Tab` / `G` / `0` / `1` |
| **Viewer** | Fullscreen / Frameless / Always on top | `F11` / `M` / `T` |
| **Viewer** | A/B Compare / Inspect colour / EXIF HUD | `A` / `I` / `O` |
| **Viewer** | Star / Rename / Recycle | `F` / `F3` / `Del` |
| **Animation** | Play / pause · step frames · speed | `P` (or `Space`) · `,` `.` · `[` `]` |
| **Editor** | Crop / Wallpaper mode | `C` / `W` |
| **Editor** | Tools (`Crop` / `Draw` / `Arrow` / `Box` / `Redact` / `Pixelate` / `Blur`) | `1` – `7` |
| **Editor** | Rotate / Flip H / Flip V | `R` / `H` / `V` |
| **Editor** | Undo / Redo · Save / Quick save | `Ctrl+Z` / `Ctrl+Y` · `Ctrl+S` / `Ctrl+Shift+S` |
| **App** | Shortcuts / Customise | `F1` / `F2` |

---

## Customising Still

Use the colour picker for accents, backgrounds, sky tint, drawing ink and **Appearance → Surround → Custom…**. In the wallpaper editor, choose **Fit** and click the swatch beside it to colour the margins. Click **Original** in the picker to restore the starting colour.

Press **F2** to open Customise. Save and Cancel apply across all six tabs. The F1 guide shows the factory shortcuts.

- **Keys & mouse** — select a screen and an action, then choose Set key or Mouse. Reset shortcuts restores the selected screen. Text entry and standard interface controls retain their normal behaviour.
- **Buttons** — choose which controls to show and use the arrows to move them. The top right group starts at the right edge.
- **Appearance** — import or export a .stilltheme file. Themes carry colours, typography, control styling and effects. Image paths, favourites, history and bindings stay local.
- **System → Check now** downloads the correct package directly. Turn on **Auto update on exit** to check for newer releases at startup and apply verified downloads after closing Still. [Update instructions](SUPPORT.md#install-or-update).
- **System → DPI scaling** — Windows display scaling takes effect after restart. Leave this off for native pixel coordinates. The wallpaper editor uses physical monitor sizes.
- **Opening files** — F2 → System → Single window lets Explorer reuse an existing window. A folder already in memory can be reused without another scan.
- **Drag out** — drag a gallery thumbnail, the viewer filename, or Alt-drag the picture to copy the original file to another app. Dragging a selected thumbnail includes all selected files.
- **JPEG** — right-click for a rotated copy of the original using the Windows JPEG transform. Both pixel dimensions must be multiples of 16 and orientation must be normal. This operation ignores editor adjustments and can preserve metadata. For edited images use Save a copy. Adaptive JPEG quality under System is optional and respects the selected quality ceiling.

## Support

Open **F2 → System → About Still** to check your build, copy diagnostics or open local crash logs. [Troubleshooting and codec support](SUPPORT.md) · [Report a bug](https://github.com/dnuow/still/issues/new?template=bug_report.yml)

## Licence

Still's original code is available under the [MIT licence](LICENSE). The [WebP decoder](vendor/libwebp-LICENSE.txt) has its own licence. Third-party images, screenshots and artwork are excluded from the code licence.

## Build & Test

Requires Windows 10/11 with the built-in .NET Framework 4.8 compiler (`csc.exe`). No external SDKs or NuGet packages required.

```powershell
# Build Still.exe
.\Build.ps1

# Build and run the full automated test suite (in-memory storage)
.\Build.ps1 -Test

# Include 10,000 synthetic files and rapid navigation in a fresh bin directory
.\Build.ps1 -Stress
```

To package the Inno Setup installer:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Still.iss
```

On Ubuntu 24.04 amd64, [download the Linux preview](https://github.com/dnuow/still/releases/latest/download/Still-Linux-amd64.deb) and run `sudo apt install ./Still-Linux-amd64.deb` from your download folder. See the [Linux guide](linux/README.md) for compatibility and build instructions.

[Historical Windows measurements](docs/benchmarks.md) describe specific runs, not a memory ceiling.
