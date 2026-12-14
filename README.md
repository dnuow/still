# Still

A small Windows image viewer with a graphite toolbar, a collapsible filmstrip, image-coloured margins, a crop editor and desktop wallpaper previews.

![Still viewer with a generated test picture](docs/viewer.png)

## Build and run

On x64 Windows with .NET Framework 4.8, open PowerShell in this folder.

```powershell
.\Build.ps1 -Test
.\bin\Still.exe
```

The release executable contains its layout and icon. Copy it anywhere. Starting it alone opens a file picker. Drop a photo onto its icon, pass a path, or use the editor directly.

```powershell
.\bin\Still.exe "C:\Pictures\image.png"
.\bin\Still.exe --edit "C:\Pictures\image.png"
```

## Controls

| Key | Action |
| --- | --- |
| Left / Right | Previous or next photo |
| G | Toggle the filmstrip |
| B | Switch between image glow, graphite and black |
| F11 or double click | Toggle full screen |
| Wheel / drag | Zoom / pan |
| 0 / 1 | Fit / actual pixels |
| C / W | Crop / preview wallpaper |
| Ctrl+S | Save a cropped copy in the crop editor |
| Esc | Leave full screen, return from the editor or close the viewer |

Right-click the image to move the strip, change wheel behaviour or toggle accent sync. The viewer reads the first frame of each image through Windows codecs. Extra formats such as HEIC and WebP depend on installed codecs.

## Development

- `Frame.xaml` defines the UI. `Viewer.cs` handles browsing, thumbnails, zoom and settings. `Editor.cs` handles decoding, cropping, output and wallpaper application.
- `Build.ps1 -Test` compiles both configurations and runs the off-screen smoke tests in `tests/Verify.cs`. The tests generate their own pictures and temporary theme file under `bin`. They leave the desktop wallpaper and file associations alone.
- Local preferences and applied wallpapers live under `%LOCALAPPDATA%\Still`. The optional desktop colour integration reads `--mint-desktop` from `%LOCALAPPDATA%\Vivaldi\Mint-UI\desktop.css`. Without that file, Still uses its built-in accent.
