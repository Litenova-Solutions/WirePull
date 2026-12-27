<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/png/lockup-on-dark-480h.png">
    <source media="(prefers-color-scheme: light)" srcset="assets/logo/png/lockup-on-light-480h.png">
    <img src="assets/logo/png/lockup-on-light-480h.png" alt="WirePull" height="72">
  </picture>

  <p><strong>Native AOT parallel download manager for Linux built on <a href="https://github.com/Litenova-Solutions/DirectPixels">DirectPixels</a>.</strong></p>

  <p>
    <a href="https://github.com/Litenova-Solutions/WirePull/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/Litenova-Solutions/WirePull/ci.yml?branch=main&label=CI&labelColor=0F1B33" alt="CI"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-0F1B33.svg" alt="License: MIT"></a>
    <a href="#installation"><img src="https://img.shields.io/badge/Platform-Linux%20Wayland-0F1B33.svg" alt="Platform: Linux Wayland"></a>
    <a href="#architecture"><img src="https://img.shields.io/badge/.NET%2011-Native%20AOT-EFA73A.svg?labelColor=0F1B33" alt=".NET 11 Native AOT"></a>
  </p>

  <p>
    <a href="#features">Features</a> &middot;
    <a href="#screenshots">Screenshots</a> &middot;
    <a href="#installation">Installation</a> &middot;
    <a href="#browser-extension">Browser Extension</a> &middot;
    <a href="#keyboard-shortcuts">Keyboard Shortcuts</a> &middot;
    <a href="#architecture">Architecture</a>
  </p>
</div>

<br>

WirePull is a standalone `.NET 11` Native AOT executable combining a work-stealing multi-segment HTTP/HTTPS engine, crash-safe resume sidecars, a direct Wayland desktop UI rendered through `DirectPixels` (`libwayland-client`, `wl_shm`, SIMD 2D composition, FreeType/Fontconfig), focused single-download windows, zero-idle background keep-alive with native system tray and notifications, and Chromium-family browser integration.

## Features

- **Parallel work-stealing HTTP/HTTPS engine:** Probes metadata on the first ranged `GET` request (no extra `HEAD` round-trip), uses independent TCP/TLS lanes to avoid HTTP/2 head-of-line blocking, dynamically bisects active ranges across lanes, coalesces writes through `ArrayPool<byte>` and `RandomAccess.WriteAsync`, and tracks EWMA speed and 60-second throughput history with lock-free counters.
- **Crash-safe pause and resume:** Stores segment boundaries in CRC32-checksummed binary `.wirepull.state` sidecars alongside preallocated `.wirepull.part` files, validates resumes with `If-Range`, and finalizes via atomic `File.Move`.
- **Focused single-download windows:** Right-clicking a link in Chromium or running `wirepull add <url>` opens a compact focused transfer window showing live segment lanes, speed, and ETA, then transitions in-place on completion to **Open File**, **Show in Folder** (`org.freedesktop.FileManager1.ShowItems`), and **Close**. Batch captures (2+ URLs) open directly in the full Workbench.
- **Zero-idle lifecycle with native tray and notifications:** Uses 0 processes and 0 RAM while idle. Closing a window mid-download keeps transfers running headlessly with a zero-dependency D-Bus `StatusNotifierItem` system tray icon (live hover speed, left-click to restore, right-click menu) and clickable desktop notifications (**Open File** / **Show in Folder**), exiting cleanly once all transfers finish. Optional login autostart is available via `--enable-autostart`.
- **Native Wayland Workbench UI:** Renders directly to `wl_shm` with a borderless custom top bar, Dark (Kohl Night) and Light (Paper) themes, Views sidebar, tabular download table, collapsible Inspector with live segment range map and sparkline, batch Add URLs modal, clipboard paste, and drag-and-drop.
- **Chromium browser integration:** Uses a single-instance Unix domain socket (`$XDG_RUNTIME_DIR/wirepull.sock`), built-in Chromium Native Messaging stdio host (`solutions.litenova.wirepull`), and Manifest V3 extension (`extensions/chromium/`) with cookies and referer handoff.

## Screenshots

### Focused Single-Download Window (Downloading and Complete)

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/wirepull-dialog-active-dark.png" alt="WirePull focused single-download window showing live progress, parallel work-stealing lanes, speed, ETA, and Pause/Cancel controls"></td>
    <td width="50%"><img src="docs/screenshots/wirepull-dialog-completed-dark.png" alt="WirePull focused transfer window in-place completion view with saved path, average speed, Open File, Show in Folder, and Close actions"></td>
  </tr>
</table>

### Workbench (Dark Theme)

![WirePull in Dark theme showing the Views sidebar, parallel download table, live segment range map, and 60-second throughput sparkline](docs/screenshots/wirepull-dark.png)

### Workbench (Light Theme)

![WirePull in Light theme showing the Paper and Kohl Navy palette with live segment range map and throughput sparkline](docs/screenshots/wirepull-light.png)

## Installation

### From Release Packages (`.deb`, `.rpm`, `.tar.gz`)

Download the latest Linux `x64` or `arm64` package from [GitHub Releases](https://github.com/Litenova-Solutions/WirePull/releases):

- **Debian / Ubuntu:** `sudo apt install ./wirepull_<version>_amd64.deb`
- **Fedora / RHEL / openSUSE:** `sudo dnf install ./wirepull-<version>-1.x86_64.rpm`
- **User tarball (no root required):** extract `wirepull-<version>-linux-x64.tar.gz` and run `./install.sh`

### Build and Install from Source

Build, publish, and atomically install or upgrade WirePull for the current user (binary in `~/.local/bin/wirepull`, Wayland `.desktop` entry, `hicolor` icons, and Chromium-family Native Messaging host manifests):

```bash
./packaging/linux/install-local.sh
```

Build local release packages (`.tar.gz`, plus `.deb` and `.rpm` when `nfpm` is installed):

```bash
./packaging/linux/build-packages.sh
```

Remove a user-level installation (preserving downloads and catalog):

```bash
./packaging/linux/uninstall-user.sh
```

### CLI Usage

```bash
wirepull                                       # Open or focus the full Workbench
wirepull add https://example.com/archive.tar.xz # Open focused transfer dialog and start immediately
wirepull --enable-autostart                    # Opt-in XDG login autostart (resident background host)
wirepull --disable-autostart                   # Remove XDG login autostart entry
```

## Browser Extension

Works with Chrome, Chromium, Brave, Vivaldi, and Edge.

If installed from the Chrome Web Store (extension ID `gelojoplgdnholgoehmidliobjbpfakp`), register the Native Messaging host once with no arguments (already run automatically by `.deb`/`.rpm` postinstall and `install-local.sh`):

```bash
wirepull --install-browser-host
```

For local unpacked development:

1. Open `chrome://extensions` (or your browser's extensions page), enable **Developer mode**, and click **Load unpacked** pointing at `extensions/chromium/`.
2. Copy the extension ID shown on the card (or click **Copy Cmd** in the WirePull toolbar popup).
3. Register the Native Messaging host manifest once:

```bash
wirepull --install-browser-host <extension-id>
```

Right-click any link, image, video, audio element, or highlighted list of URLs and choose **Download with WirePull**.

## Keyboard Shortcuts

### Workbench

| Shortcut | Action |
| --- | --- |
| `Ctrl+N` | Open Add URLs dialog |
| `Ctrl+V` | Paste clipboard URLs into Add URLs dialog |
| `Space` | Pause or resume selected download |
| `Up` / `Down` | Move selection |
| `O` | Reveal completed file in folder or open download folder |
| `Delete` / `Shift+Delete` | Remove from list / remove and delete file |
| `/` or `Ctrl+F` | Focus search filter |
| `Ctrl+B` | Toggle Views sidebar |
| `Ctrl+I` | Toggle bottom Inspector |
| `Ctrl+Shift+T` | Toggle Dark / Light theme |

### Focused Transfer Window

| Shortcut | Action |
| --- | --- |
| `Space` | Pause or resume active download |
| `Enter` | Open File (when completed) |
| `F` | Show in Folder (when completed) |
| `M` | Open full WirePull Manager focused on this download |
| `Esc` | Close window (active transfer continues in background tray) |

## Architecture

| Component | Responsibility |
| --- | --- |
| `src/WirePull.Transfers` | OS-agnostic parallel segmented HTTP/HTTPS transfer engine and CRC32 `.wirepull.state` persistence |
| `src/WirePull.Catalog` | Source-generated `System.Text.Json` atomic persistence for `$XDG_DATA_HOME/wirepull/catalog.json` and settings |
| `src/WirePull.Bridge` | Unix domain socket IPC, Chromium Native Messaging stdio host, and browser manifest installer |
| `src/WirePull.Workbench` | OS-agnostic UI state machine, URL list parser, and tabular formatting |
| `src/WirePull.Linux` | Single Native AOT executable (`wirepull`) combining `DirectPixels` Wayland Workbench, focused transfer dialogs, D-Bus `StatusNotifierItem` tray, desktop notifications, CLI, and Native Messaging modes |
| `extensions/chromium` | Manifest V3 browser extension for Chromium-family browsers |
| `packaging/linux` | Freedesktop `.desktop` entry, scalable and raster `hicolor` icons, user installer, and `nfpm` package spec |
| `tests/WirePull.Tests` | Local loopback HTTP/1.1 range-server, resume/CRC32, IPC, Native Messaging, and workbench integration tests |

Build and run the test suite:

```bash
dotnet build WirePull.slnx -c Release
dotnet test tests/WirePull.Tests/WirePull.Tests.csproj -c Release --no-build
```

## License

MIT. See [LICENSE](LICENSE). See also [PRIVACY.md](PRIVACY.md), [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md), and [CHANGELOG.md](CHANGELOG.md).
