# Still 1.2.2 memory check

Same installed probe and 249-image folder as [1.2.1](benchmark-1.2.1.md). Off-screen 1170 x 744. Decimal MB of process working set. Timings vary with file cache.

| Stage | 1.2.1 | 1.2.2 |
| --- | ---: | ---: |
| Empty | 34.55 | 34.45 |
| First 18 | 36.65 | 36.81 |
| First 18 ready (ms) | 696 | 617 |
| End of scroll | 44.60 | 46.13 |
| Peak | 71.49 | 46.60 |
| After Back | 43.07 | 44.45 |
| Failed thumbnails | 4 | 0 |

The installed build also opened a 2400 x 1350 WebP in 310 ms at 45.61 MB. All four static WebP images decoded at full resolution in a separate probe. The JPEG preview is approximate. Across 22 eligible files, mean absolute RGB channel difference averaged 3.55 levels out of 255 versus full images resized using GDI+. These results do not impose a memory cap on the viewer, edits or other folders.

The x64 decoder in vendor was sourced from calibre's Windows distribution (libwebp 1.6.0, SHA256 A7CB3C3D998E77B4F3552075EB020044B4E3A06D4A4E5E7C0908E34227A7D754). See vendor/libwebp-LICENSE.txt. No calibre installation is needed at runtime.
