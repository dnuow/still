# Still support

Start with **F2 → System → About Still**. The build ID next to the version distinguishes builds with the same version number. **Copy diagnostics** copies just the rows you can see. **Report bug** opens a [GitHub form](https://github.com/dnuow/still/issues/new?template=bug_report.yml). Review anything you paste before submitting a public issue.

## Install or update

Use [the latest Windows x64 release](https://github.com/dnuow/still/releases/latest) on Windows 10 or 11 with .NET Framework 4.8. Close Still before updating.

- **Installer** — run Still-Setup-x64.exe again for the same Windows account. Preferences live in `%LOCALAPPDATA%\Still`.
- **Portable** — extract the entire ZIP into a writable folder. Keep `portable.txt` beside Still.exe. For an update, back up the existing `Data` folder, replace the program files and keep Data in place.
- **Coming from 2.4.5 or earlier?** Download [the latest release](https://github.com/dnuow/still/releases/latest) once in your browser. If the older checker fails to connect, use that link directly.
- **In-app downloads** — press F2 → System → Check now. Choose **Update & restart** to save your settings, download and verify the update, and reopen Still without an installer wizard. With unfinished work, choose **Update on exit** and quit when ready.
- **Automatic updates** — enable Auto update on exit and choose Save. This also enables daily startup checks. Still downloads newer releases from GitHub, checks the file against the SHA-256 digest from GitHub, then verifies it again on exit. Close all Still windows and give the installer time to finish before reopening. Portable upgrades replace only shipped files and keep Data.
- **Cancel** — close the download panel to cancel a manual download. For a background download, use the progress button. Click Ready on exit to restart now or discard a queued update. Turning off Auto update on exit and saving also cancels an automatically queued update. Daily update check by itself asks before downloading.
- **Trouble updating?** Check your connection and folder write access. If the check fails or the update is interrupted, use Check now to retry. The manual downloads above remain available.
- **Missing Open with entry** — rerun the current installer, then use F2 → System → Set as default app. Portable copies skip Windows registration. A file association alone cannot supply a missing decoder.

## When an image will not open

Try a known-good PNG first. If only one image fails, work on a copy and check that the download completed. Changing the extension does not convert the image.

| File types | What to check |
| --- | --- |
| PNG, APNG, JPG, JPEG, JPE, JFIF, GIF, BMP, DIB, TIFF, TIF, ICO, CUR | Try another file of the same type. Unusual compression and container variants may behave differently. |
| WebP | Check the WebP DLL row in About. If missing, reinstall or extract the full ZIP. |
| QOI, TGA | Still includes fallback readers for supported variants. |
| HEIC, HEIF, AVIF, JXL, JXR, WDP, HDP, DDS | Still uses [Windows Imaging Component](https://learn.microsoft.com/en-us/windows/win32/wic/-wic-about-windows-imaging-codec). A compatible Windows decoder must be installed. Codec availability depends on the machine and file variant. A browser opening the file does not verify Windows codec support. |
| CR2, NEF, ARW, DNG, ORF, RW2 | When Windows cannot decode the file, Still looks for an embedded JPEG preview. It can be smaller than the original. Files without a readable preview may need a RAW converter. |

The fallback readers for RAW previews, QOI, TGA and WebP skip inputs larger than 128 MiB. Keep originals and export a PNG or JPEG copy from a compatible editor when necessary.

## Display and settings

- **Blank viewer or graphics glitches** — turn off GPU acceleration in F2 → System, save, and reopen the image.
- **Controls too small** — enable DPI scaling in System, save, and restart Still.
- **Settings do not persist** — confirm the folder above is writable. To test clean defaults, extract a separate portable copy into a new folder and leave your existing settings intact.
- **Unexpected shortcut** — open F2 → Keys & mouse, choose the affected screen and review its bindings. Reset shortcuts applies to that screen.

## Crashes and privacy

**Local logs** opens the Diagnostics folder under the settings folder. Still writes `crash.log` on a best-effort basis for unhandled managed exceptions. Some failures can stop the process before a log is written. The log restarts after exceeding 32 KiB.

Each entry contains a UTC time, version, build ID, error category and, when available, a Still method and code offset. The logger skips messages, file paths, image contents and command-line arguments. Nothing is automatically attached to a report. In portable mode these logs travel with the Data folder.

To help reproduce a problem, include the action you took, what happened, what you expected, the file type and whether another file works. Review screenshots for private thumbnails, names and paths. Use a non-sensitive sample if you choose to share one.
