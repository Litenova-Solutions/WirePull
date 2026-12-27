# WirePull Vision

WirePull is a lightweight, native, Ahead-of-Time download manager for Linux (and later Windows), written in C# on `.NET 11` and rendered directly through DirectPixels. It focuses on the essential daily download workflow: saturating your connection with dynamic parallel segments, pausing and resuming cleanly across crashes, adding batches of links, browsing download history in a calm Islands UI, and capturing links from Chromium browsers via right-click.

## Core Engineering Goals

- **Line-rate parallel transfer:** Probe via the first ranged `GET` (no wasted `HEAD` round-trip), ramp up bounded parallel workers, and use dynamic work-stealing bisection so fast workers split remaining ranges from slower lanes until completion.
- **Zero wasted file copying:** Preallocate a single `.wirepull.part` file and write segments concurrently at their exact offsets with `RandomAccess.WriteAsync`. Finishing a multi-gigabyte file is an atomic rename, not a second disk-copy assembly pass.
- **Zero-allocation hot path:** Pool socket read and disk-coalesce buffers via `ArrayPool<byte>`, track byte progress with lock-free `Interlocked` counters, and sample telemetry at UI cadence rather than firing per-packet events.
- **Crash-safe resume:** Persist segment progress and remote validators (`ETag`, `Last-Modified`) in a tiny CRC32-checksummed binary `.wirepull.state` sidecar written atomically, and verify with `If-Range` on resume so remote file changes never cause silent corruption.
- **Single small Native AOT binary:** One `wirepull` executable handles GUI mode, CLI submission (`wirepull add <url>`), Chromium Native Messaging (`wirepull --native-messaging`), and browser host registration (`wirepull --install-browser-host`).
