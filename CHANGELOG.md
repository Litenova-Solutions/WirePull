# Changelog

All notable changes to WirePull are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-12-27

### Added

- Parallel work-stealing HTTP/HTTPS download engine (`WirePull.Transfers`) with single-`GET` header probing, independent per-lane TCP/TLS pools, dynamic upper-half range bisection, `ArrayPool<byte>` coalesced `RandomAccess.WriteAsync` positional disk I/O, CRC32-checksummed `.wirepull.state` sidecars, `If-Range` resume validation, and atomic finalization.
- Source-generated `System.Text.Json` atomic catalog and settings store (`WirePull.Catalog`).
- Single-instance Unix domain socket IPC bridge and Chromium Native Messaging stdio host (`WirePull.Bridge`), plus Manifest V3 Chromium browser extension (`extensions/chromium/`) supporting right-click link and multi-URL selection capture with cookies and referer handoff.
- Direct Wayland Native AOT desktop Workbench (`WirePull.Linux` built on `DirectPixels.Wayland` `0.1.0`) with Kohl Night (Dark) and Paper (Light) themes, Views sidebar, live segment range map, 60-second throughput sparkline, batch Add URLs modal, standard About dialog, clipboard paste, and drag-and-drop.
- Focused single-download transfer windows (`540 x 268`) with live parallel segment lanes and in-place completion actions (`Open File`, `Show in Folder`, `Open Manager`, `Close`).
- Zero-idle background keep-alive lifecycle, zero-dependency `libdbus-1` `StatusNotifierItem` + `com.canonical.dbusmenu` system tray icon, clickable Freedesktop completion notifications (`notify-send`), `org.freedesktop.FileManager1.ShowItems` folder reveal, and opt-in XDG login autostart (`--enable-autostart` / `--disable-autostart`).
- Native Linux packaging (`packaging/nfpm.yaml`, `.deb`, `.rpm`, `.tar.gz`, Freedesktop `.desktop` entry, scalable and raster `hicolor` icons, and atomic local installer/uninstaller scripts).
