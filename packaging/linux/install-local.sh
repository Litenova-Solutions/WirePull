#!/usr/bin/env bash
set -euo pipefail

# Build, publish, and atomically install or upgrade WirePull for the current Linux user:
# binary, Wayland desktop entry, hicolor icons, and Chromium-family Native Messaging hosts.
# Optional extra arguments are passed as additional unpacked Chromium extension IDs.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

ARCH="$(uname -m)"
case "$ARCH" in
  x86_64)  RID="linux-x64" ;;
  aarch64) RID="linux-arm64" ;;
  *)
    echo "Unsupported architecture: $ARCH" >&2
    exit 1
    ;;
esac

PUBLISH_DIR="$REPO_ROOT/artifacts/publish/$RID"
BIN_DIR="${XDG_BIN_HOME:-$HOME/.local/bin}"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"
APP_DIR="$DATA_HOME/applications"
ICON_ROOT="$DATA_HOME/icons/hicolor"

echo "Publishing WirePull (Native AOT, $RID)..."
dotnet publish "$REPO_ROOT/src/WirePull.Linux/WirePull.Linux.csproj" -r "$RID" -c Release -o "$PUBLISH_DIR"

mkdir -p "$BIN_DIR" "$APP_DIR" "$ICON_ROOT/scalable/apps"

# Atomic replace so upgrades succeed even while WirePull is running.
install -m 755 "$PUBLISH_DIR/wirepull" "$BIN_DIR/wirepull.new"
mv -f "$BIN_DIR/wirepull.new" "$BIN_DIR/wirepull"

install -m 644 "$SCRIPT_DIR/solutions.litenova.wirepull.svg" "$ICON_ROOT/scalable/apps/solutions.litenova.wirepull.svg"
for SIZE in 16 32 48 128 256 512; do
  if [ -f "$SCRIPT_DIR/icons/wirepull-${SIZE}.png" ]; then
    install -d -m 755 "$ICON_ROOT/${SIZE}x${SIZE}/apps"
    install -m 644 "$SCRIPT_DIR/icons/wirepull-${SIZE}.png" "$ICON_ROOT/${SIZE}x${SIZE}/apps/solutions.litenova.wirepull.png"
  fi
done

sed "s|^Exec=wirepull|Exec=$BIN_DIR/wirepull|" "$SCRIPT_DIR/solutions.litenova.wirepull.desktop" > "$APP_DIR/solutions.litenova.wirepull.desktop"

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database -q "$APP_DIR" || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
  gtk-update-icon-cache -q -t -f "$ICON_ROOT" >/dev/null 2>&1 || true
fi
if command -v kbuildsycoca6 >/dev/null 2>&1; then
  kbuildsycoca6 --noincremental >/dev/null 2>&1 || true
fi

# Register or refresh Chromium-family Native Messaging host manifests (official CWS ID + any extra dev IDs).
"$BIN_DIR/wirepull" --install-browser-host "$@"

echo "Installed/upgraded: $BIN_DIR/wirepull ($(du -h "$BIN_DIR/wirepull" | awk '{print $1}'))"
echo "Desktop entry:      $APP_DIR/solutions.litenova.wirepull.desktop"
