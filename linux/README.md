# Still for Linux · 2.4.7 preview 1

This build compiles the Windows application's C# sources with Linux adapters.
The earlier Qt prototype has been retired. Target: Ubuntu 24.04 amd64,
X11 or a Wayland session with XWayland.

## Install

[Download Still-Linux-amd64.deb](https://github.com/dnuow/still/releases/latest/download/Still-Linux-amd64.deb) for Ubuntu 24.04 amd64. The package includes D-DIN and IBM Plex Sans. From the folder containing the download, run

    sudo apt install ./Still-Linux-amd64.deb

Launch Still from Applications, use Open With or run `still /path/to/image-or-folder`.
F1 opens the shortcut guide. F2 opens settings. Keep your original pictures
when testing the editor. Remove the package with `sudo apt remove still`.
Preferences live in the user's local application data directory (normally
~/.local/share/Still). No Windows installation or Wine is required.

## Differences from Windows

- Mono and libgdiplus render the same UI using software. System fonts,
  DPI, file dialogs, window snapping and desktop integration vary. Install
  fonts-noto-cjk for Japanese glyphs. There is no Direct2D on Linux.
- The shared GIF, APNG, WebP, TGA, QOI and embedded RAW preview paths are
  included. JPEG and noninterlaced PNG previews use a native row reader.
  Unsupported encodings fall back to libgdiplus. Windows codec extensions,
  including HEIC, AVIF and JXL, do not carry over.
- GNOME wallpaper detection runs on activation. Desktop changes target all
  displays together. Lock screen behaviour depends on GNOME version.
  Other desktops can use custom images and accents within Still.
- Use the Releases link and your package manager for upgrades. The Linux
  package never runs a Windows installer or performs privileged updates.
- Memory use differs from Windows. The Windows launch benchmark does not
  apply to this preview.

## Build and test

Install gcc, libc6-dev, libjpeg-turbo8-dev, libpng-dev, libexif-dev,
mono-mcs, mono-runtime, libmono-system-windows-forms4.0-cil,
libmono-system-web-extensions4.0-cil, libmono-system-io-compression4.0-cil,
libgdiplus, libwebp7, fonts-liberation2, fontconfig, xvfb, xauth and dpkg.
For a source build, register the bundled fonts before running the Mono UI
tests. From the repository root, run

    sudo install -Dm644 -t /usr/local/share/fonts/still vendor/fonts/*.ttf
    sudo fc-cache -f /usr/local/share/fonts/still
    sh linux/build.sh test

Outputs are in
bin/linux, including test screenshots inside verify-*.
The optional bin/Still-sky.jpg is included when present.
The shared test suite exercises the software canvas on Linux and Direct2D
on Windows. Desktop wallpaper changes are simulated in tests.
