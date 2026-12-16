# Historical Windows memory measurements

These are individual runs of the installed x64 viewer, not current release targets. The [installed probe](../tests/Installed.ps1) measured decimal MB of process working set including shared pages, off screen at 1170 × 744 with isolated defaults and live desktop colour. Empty and gallery tests used separate processes. The same 249 files were scrolled a page at a time after each batch loaded. Back was sampled after one second.

| Stage | 1.2.0 | 1.2.1 | 1.2.1 repeat | 1.2.2 |
| --- | ---: | ---: | ---: | ---: |
| Empty (MB) | 38.44 | 34.57 | 34.55 | 34.45 |
| First 18 (MB) | 40.36 | 36.66 | 36.65 | 36.81 |
| First 18 ready (ms) | 912 | 652 | 696 | 617 |
| End of scroll (MB) | 49.55 | 44.21 | 44.60 | 46.13 |
| Peak (MB) | 104.66 | 71.22 | 71.49 | 46.60 |
| After Back (MB) | 49.65 | 42.67 | 43.07 | 44.45 |
| Failed thumbnails | 4 | 4 | 4 | 0 |

Back retained 48 thumbnails in 1.2.0 and none in either 1.2.1 run. An independent earlier empty reading was 39.3 MB. Display buffers, full resolution work and file caching affect results.

All four previously failing static WebP images decoded at full resolution in 1.2.2. A 2400 × 1350 WebP opened in 310 ms at 45.61 MB. Across 22 eligible JPEGs the approximate preview differed from a full GDI+ resize by a mean absolute 3.55 RGB levels out of 255.

Run `.\tests\Installed.ps1 -Pictures @("$env:USERPROFILE\Pictures\wallpaper")` from the root with a suitable test folder.
