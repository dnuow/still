<div align="center">

<img src="docs/mark.png" alt="Still" width="76" />

# STILL

**Lightweight, GPU-accelerated Windows image viewer, gallery, and copy editor.**

*Tactile graphite hardware UI · ~40 MB RAM · 0 ms idle CPU · Zero bloat*

[![Latest Release](https://img.shields.io/github/v/release/dnuow/still?style=flat-square&color=BDC59B&labelColor=18191C)](https://github.com/dnuow/still/releases/latest)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-18191C?style=flat-square&labelColor=232528)
![Runtime](https://img.shields.io/badge/.NET-4.8%20%2B%20Direct2D-18191C?style=flat-square&labelColor=232528)

[**Download Installer (`Still-Setup-x64.exe`)**](https://github.com/dnuow/still/releases/latest) · [**Download Portable (`Still-Portable-x64.zip`)**](https://github.com/dnuow/still/releases/latest)

</div>

---

<p align="center">
  <img src="docs/start.png" alt="Still Start Screen" width="100%" />
</p>

## Highlights

- **Direct2D GPU Acceleration** — native `d2d1.dll` viewer canvas with VRAM texture caching, zero-alloc surround glow, in-place animation updates, and automatic GDI+ fallback.
- **Instant Browsing** — 1-image background lookahead pre-decoding, streaming animated GIF / WebP / APNG playback, and bicubic gallery thumbnails (`Sharp` / `Full` / `Fast`).
- **Wide Format Support** — PNG, APNG, JPEG (progressive preview), GIF, static & animated WebP, HEIC/HEIF/AVIF/JXL (via WIC), QOI, TGA, ICO/CUR, BMP, TIFF, and Camera RAW embedded JPEG previews (`.cr2`, `.nef`, `.arw`, `.dng`, `.orf`, `.rw2`).
- **Non-Destructive Copy Editor** — screen-fitted high-FPS live preview, `Crop` / `Draw` / `Arrow` / `Box` / `Redact` markup tools, RGB/Luma oscilloscope histogram, `Brightness` / `Contrast` / `Saturation` / `Temperature` / `Sharpen` / `Vignette` / `Straighten`, 1-click Looks, Undo/Redo, Quick Save, and Desktop / Lock Screen / Both per-monitor wallpaper targeting.
- **Dynamic Accent Sync** — derives its accent colour and taskbar/shortcut icon directly from your desktop wallpaper or start-screen background.
- **Portable Ready** — place `portable.txt` next to `Still.exe` (included in `Still-Portable-x64.zip`) to store all settings, favourites, and caches inside a local `Data\` folder.

---

## Screenshots

### Viewer & Filmstrip
<p align="center">
  <img src="docs/viewer.png" alt="Still Viewer" width="100%" />
</p>

### Pro Copy Editor & Histogram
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
| **Editor** | Tools (`Crop` / `Draw` / `Arrow` / `Box` / `Redact`) | `1` – `5` |
| **Editor** | Rotate / Flip H / Flip V | `R` / `H` / `V` |
| **Editor** | Undo / Redo · Save / Quick save | `Ctrl+Z` / `Ctrl+Y` · `Ctrl+S` / `Ctrl+Shift+S` |
| **App** | Shortcuts / Customise | `F1` / `F2` |

---

## Build & Test

Requires Windows 10/11 with the built-in .NET Framework 4.8 compiler (`csc.exe`). No external SDKs or NuGet packages required.

```powershell
# Build Still.exe
.\Build.ps1

# Build and run the full automated test suite (in-memory storage)
.\Build.ps1 -Test
```

To package the Inno Setup installer:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Still.iss
```
