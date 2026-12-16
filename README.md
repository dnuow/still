# Still

Lightweight Windows image viewer, gallery, and copy editor built with pure .NET Framework 4.8 + GDI+ / WIC.

## Features

- **Fast & Lightweight:** ~40 MB working set, 0 ms idle CPU, 1-image background lookahead pre-decoding, and streaming animation playback.
- **Wide Format Support:** PNG, APNG, JPEG (with progressive preview), GIF, static & animated WebP, HEIC/HEIF/AVIF/JXL (via WIC), QOI, TGA, ICO/CUR, BMP, TIFF, and Camera RAW embedded JPEG previews (`.cr2`, `.nef`, `.arw`, `.dng`, `.orf`, `.rw2`).
- **Tactile Viewer:** Frameless reference mode (`M`), Always on Top (`T`), A/B split-screen comparison (`A`), pixel colour inspector (`I`), pixel grid at ≥ 800% zoom, EXIF/PNG metadata HUD (`O`), one-click EXIF-stripped conversion, rename (`F3`), and Move/Copy to folder.
- **Gallery:** Sharp / Full / Fast thumbnail quality, natural sorting (Name / Date / Size), instant type-to-filter, multi-select batch export, and 2-image A/B compare (`A`).
- **Non-Destructive Copy Editor (`C` / `W`):** Crop/resize presets, Brightness / Contrast / Saturation / Temperature sliders, RGB/Luma oscilloscope histogram, Privacy Pixelate/Redact tool, Undo/Redo (`Ctrl+Z` / `Ctrl+Y`), and Desktop / Lock Screen / Both wallpaper targeting (including per-monitor display selection).
- **Dynamic Accent Sync:** Matches your desktop wallpaper or start-screen background, including the app and shortcut icons.

## Build & Test

Requires Windows 10/11 with .NET Framework 4.8 (`csc.exe`).

```powershell
# Build Still.exe
.\Build.ps1

# Build and run the automated test suite (in-memory storage)
.\Build.ps1 -Test
```

To build the Inno Setup installer:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Still.iss
```
