# Still 1.2.1 memory check

Off-screen x64 Windows Forms probe, 1170 × 744, default settings in isolated folders, live desktop accent. All MB are decimal process working set, including shared pages. Each measurement uses a fresh process for empty and folder tests. The first grid is 18 items. Scroll advances by a page and waits for each thumbnail batch. Back is sampled after one second. Timings are individual runs and can vary with the file cache.

| Stage | 1.2.0 | 1.2.1 | 1.2.1 installed repeat |
| --- | ---: | ---: | ---: |
| Empty | 38.44 MB | 34.57 MB | 34.55 MB |
| First grid | 40.36 MB | 36.66 MB | 36.65 MB |
| First grid ready | 912 ms | 652 ms | 696 ms |
| End of scroll | 49.55 MB | 44.21 MB | 44.60 MB |
| Peak during folder run | 104.66 MB | 71.22 MB | 71.49 MB |
| After Back | 49.65 MB | 42.67 MB | 43.07 MB |
| Thumbnails retained on Back | 48 | 0 | 0 |

The folder contained 249 items. The same four WebP files failed to decode on all three runs. The totals include those attempts. The previous independent empty measurement was 39.3 MB. Peak memory includes transient decoder allocations. A visible window can use more memory for display buffers, and zoom, editing or comparing full-sized pictures can exceed these values.

Run from the repository root with an image folder of your choice.

~~~powershell
.\tests\Installed.ps1 -Pictures @("$env:USERPROFILE\Pictures\wallpaper")
~~~
