<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/png/lockup-on-dark-480h.png">
    <source media="(prefers-color-scheme: light)" srcset="assets/logo/png/lockup-on-light-480h.png">
    <img src="assets/logo/png/lockup-on-light-480h.png" alt="WirePull" height="72">
  </picture>

  <p><strong>Maximum-speed Native AOT download manager for Linux: multi-lane work-stealing HTTP/HTTPS, 7.5 MiB single binary, ~21 ms launch, and 0 MB idle RAM.</strong></p>

  <p>
    <a href="https://github.com/Litenova-Solutions/WirePull/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/Litenova-Solutions/WirePull/ci.yml?branch=main&label=CI&labelColor=0F1B33" alt="CI"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-0F1B33.svg" alt="License: MIT"></a>
    <a href="#installation"><img src="https://img.shields.io/badge/Platform-Linux%20Wayland-0F1B33.svg" alt="Platform: Linux Wayland"></a>
    <a href="#architecture"><img src="https://img.shields.io/badge/.NET%2011-Native%20AOT-EFA73A.svg?labelColor=0F1B33" alt=".NET 11 Native AOT"></a>
  </p>

  <p>
    <a href="#features">Features</a> &middot;
    <a href="#performance">Performance</a> &middot;
    <a href="#screenshots">Screenshots</a> &middot;
    <a href="#installation">Installation</a> &middot;
    <a href="#browser-extension">Browser Extension</a> &middot;
    <a href="#keyboard-shortcuts">Keyboard Shortcuts</a> &middot;
    <a href="#architecture">Architecture</a>
  </p>
</div>

<br>

WirePull is built to pull files from HTTP and HTTPS servers at maximum line speed without Electron, JVM, Python, Qt, GTK, or an external `aria2c` daemon sitting in RAM. Instead of a single browser stream or static fixed-chunk splits that stall at 95%, one `7.5 MiB` standalone Native AOT binary (linking only `libc` and `libm`) opens independent TCP/TLS lanes on the first `GET`, dynamically steals work from slow tail connections, writes directly to preallocated disk offsets with zero 99% chunk-merge delay, wakes in `~21 ms` on browser right-click, and exits back to `0 MB` RAM when idle.

## Features

- **Maximum-throughput HTTP/HTTPS engine:** Probes size, filename, and `Accept-Ranges` on the first `GET` request (no wasted `HEAD` round-trip), isolates each worker lane on its own TCP/TLS connection pool to avoid HTTP/2 single-socket throttling, and dynamically bisects active ranges (`SegmentPlanner`) so fast lanes steal remaining bytes from slow tail connections.
- **Zero-copy-merge disk I/O and crash-safe resume:** Coalesces `128 KiB` socket reads into `512 KiB` pooled buffers and writes directly to exact file offsets via `RandomAccess.WriteAsync` into a preallocated `.wirepull.part` file, then finalizes atomically with `File.Move`. Segment boundaries persist every second in CRC32-checksummed `.wirepull.state` sidecars validated with `If-Range`.
- **Single-download dialog + full Workbench:** Right-clicking a link in Chromium or running `wirepull add <url>` starts immediately in a compact progress dialog that transitions in-place to **Open File** and **Show in Folder** (`org.freedesktop.FileManager1.ShowItems`) when done. Batch captures (2+ URLs) and app launches open the full Workbench with Dark (Kohl Night) and Light (Paper) themes, live segment range map, and 60-second throughput sparkline.
- **Zero-idle lifecycle with native D-Bus tray and notifications:** Uses `0` processes and `0 MB` RAM when idle. Closing a window mid-download keeps transfers running headlessly with a zero-dependency `libdbus-1` `StatusNotifierItem` tray icon (live speed tooltip, click to restore, right-click menu) and clickable desktop notifications (**Open File** / **Show in Folder**), exiting cleanly once all transfers finish. Optional login autostart is available via `--enable-autostart`.
- **Chromium browser capture:** Ships a Manifest V3 extension (`extensions/chromium/`) and built-in Chromium Native Messaging host (`solutions.litenova.wirepull`) forwarding page referer and session cookies strictly over local IPC.

## Performance

Measured on Linux (`Ubuntu 26.04.1 LTS`, `AMD Ryzen Threadripper PRO 5955WX`, `.NET 11.0.1`, `linux-x64`).

### Native AOT Footprint and Startup

| Metric | Measured |
| --- | --- |
| Stripped standalone Native AOT binary (`linux-x64`) | `7.48 MiB` (`7,847,272` bytes) |
| Link-time ELF shared libraries (`ldd`) | `libc.so.6`, `libm.so.6` only |
| Idle footprint (default zero-idle lifecycle) | `0` processes, `0 B` RAM |
| Resident background + D-Bus tray host (`wirepull --background`, `VmRSS`) | `10.5 MiB` (`10,716 kB`) |
| Cold launch to rendered single-download dialog | `21.3 ms` median (`19.4-23.3 ms`) |
| Cold launch to rendered full Workbench (`1220x760`) | `26.5 ms` median (`25.2-29.2 ms`) |

### Reproducible Local Loopback Engine Benchmarks

Measured against an in-process HTTP/1.1 range server writing real files to disk via `DownloadEngine`:

| Scenario | Measured |
| --- | --- |
| `512 MiB` 8-lane loopback saturation + atomic finalization | `1,941.8 MiB/s` (`1.90 GiB/s`) median (`263.7 ms`, zero chunk-merge stall) |
| `128 MiB` slow-tail straggler (lane 0 capped at `8 MiB/s`, 7 fast lanes) | `201.9 ms` vs `>= 2,000 ms` fixed-split lower bound (**`9.9x` faster**) |
| `64 MiB` crash-safe pause and `If-Range` resume | Paused at `44.0 MiB`, resumed to completion in `10.5 ms`, `SHA-256` verified |

Reproduce locally:

```bash
dotnet run --project benchmarks/WirePull.Benchmarks/WirePull.Benchmarks.csproj -c Release
```

## Screenshots

### Single-Download Dialog (Downloading and Complete)

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/wirepull-dialog-active-dark.png" alt="WirePull single-download dialog showing live progress, parallel work-stealing lanes, speed, ETA, and Pause/Cancel controls"></td>
    <td width="50%"><img src="docs/screenshots/wirepull-dialog-completed-dark.png" alt="WirePull single-download dialog completion view with saved path, average speed, Open File, Show in Folder, and Close actions"></td>
  </tr>
</table>

### Workbench (Dark Theme)

![WirePull in Dark theme showing the Views sidebar, parallel download table, live segment range map, and 60-second throughput sparkline](docs/screenshots/wirepull-dark.png)

### Workbench (Light Theme)

![WirePull in Light theme showing the Paper and Kohl Navy palette with live segment range map and throughput sparkline](docs/screenshots/wirepull-light.png)

## Installation

### Ubuntu, Kubuntu, and Debian (APT)

Add the signed LiteNova repository once and install natively. Future releases update automatically through `sudo apt upgrade` and desktop updaters like KDE Discover:

```bash
curl -fsSL https://packages.litenova.solutions/apt/setup.sh | sudo sh
sudo apt install wirepull
```

<details>
<summary>Manual APT setup (Deb822)</summary>

```bash
curl -fsSL https://packages.litenova.solutions/gpg.asc \
  | sudo gpg --dearmor -o /usr/share/keyrings/litenova-archive-keyring.gpg

cat << 'EOF' | sudo tee /etc/apt/sources.list.d/litenova.sources
Types: deb
URIs: https://packages.litenova.solutions/apt
Suites: stable
Components: main
Architectures: amd64 arm64
Signed-By: /usr/share/keyrings/litenova-archive-keyring.gpg
EOF

sudo apt update && sudo apt install wirepull
```

</details>

### Fedora and RHEL (DNF)

```bash
sudo curl -fsSL https://packages.litenova.solutions/rpm/litenova.repo \
  -o /etc/yum.repos.d/litenova.repo
sudo dnf install wirepull
```

### Direct Packages and Tarball

Download `.deb`, `.rpm`, or `.tar.gz` archives (`x64` and `arm64`) directly from [GitHub Releases](https://github.com/Litenova-Solutions/WirePull/releases):

- **Debian / Ubuntu (`.deb`):** `sudo apt install ./wirepull_<version>_amd64.deb`
- **Fedora / RHEL (`.rpm`):** `sudo dnf install ./wirepull-<version>-1.x86_64.rpm`
- **Tarball (`.tar.gz`, no root required):** Extract and run `./install.sh` to install into `~/.local/bin/wirepull` with desktop entry, hicolor icons, and Chromium Native Messaging host manifests.

### Build from Source

Prerequisites: `.NET 11` SDK (`dotnet --version`) and Linux Native AOT build tools (`clang` or `gcc`, `zlib1g-dev`, `libfreetype6`, `libfontconfig1`).

```bash
./packaging/linux/install-local.sh
```

Build local release packages (`.tar.gz`, plus `.deb` and `.rpm` when `nfpm` is installed), or uninstall a user-level install (preserving downloads and catalog):

```bash
./packaging/linux/build-packages.sh
./packaging/linux/uninstall-user.sh
```

### CLI Usage

```bash
wirepull                                        # Open or focus the full Workbench
wirepull add https://example.com/archive.tar.xz # Start immediately in the single-download dialog
wirepull --enable-autostart                     # Opt-in XDG login autostart (resident background host)
wirepull --disable-autostart                    # Remove XDG login autostart entry
```

## Browser Extension

Works with Chrome, Chromium, Brave, Vivaldi, and Edge.

Native packages (`.deb`, `.rpm`, and `install-local.sh`) register the official Chrome Web Store extension ID (`gelojoplgdnholgoehmidliobjbpfakp`) automatically. To refresh registration manually:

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

### Single-Download Dialog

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
| `src/WirePull.Transfers` | OS-agnostic parallel work-stealing HTTP/HTTPS engine and CRC32 `.wirepull.state` persistence |
| `src/WirePull.Catalog` | Source-generated `System.Text.Json` atomic persistence for `$XDG_DATA_HOME/wirepull/catalog.json` and settings |
| `src/WirePull.Bridge` | Unix domain socket IPC, Chromium Native Messaging stdio host, and browser manifest installer |
| `src/WirePull.Workbench` | OS-agnostic UI state machine, URL list parser, and tabular formatting |
| `src/WirePull.Linux` | Single Native AOT executable (`wirepull`) combining `DirectPixels` Wayland UI, D-Bus `StatusNotifierItem` tray, desktop notifications, CLI, and Native Messaging modes |
| `extensions/chromium` | Manifest V3 browser extension for Chromium-family browsers |
| `packaging/linux` | Freedesktop `.desktop` entry, scalable and raster `hicolor` icons, user installer, and `nfpm` package spec |
| `benchmarks/WirePull.Benchmarks` | Reproducible local loopback saturation, work-stealing straggler, and pause/resume benchmark suite |
| `tests/WirePull.Tests` | Local loopback HTTP/1.1 range-server, resume/CRC32, IPC, Native Messaging, and workbench integration tests |

Build and run the test suite:

```bash
dotnet build WirePull.slnx -c Release
dotnet test tests/WirePull.Tests/WirePull.Tests.csproj -c Release --no-build
```

## License

MIT. See [LICENSE](LICENSE). See also [PRIVACY.md](PRIVACY.md), [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md), and [CHANGELOG.md](CHANGELOG.md).
