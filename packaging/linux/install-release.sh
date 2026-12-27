#!/usr/bin/env bash
set -euo pipefail

# Install or upgrade WirePull atomically from an unpacked Linux release tarball.
# Optional extra arguments are passed as additional unpacked Chromium extension IDs.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN_DIR="${XDG_BIN_HOME:-$HOME/.local/bin}"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"
APP_DIR="$DATA_HOME/applications"
ICON_ROOT="$DATA_HOME/icons/hicolor"

if [ ! -f "$SCRIPT_DIR/wirepull" ]; then
  echo "Expected binary at $SCRIPT_DIR/wirepull" >&2
  exit 1
fi

mkdir -p "$BIN_DIR" "$APP_DIR" "$ICON_ROOT/scalable/apps"

# Atomic replace so upgrades succeed even while WirePull is running.
install -m 755 "$SCRIPT_DIR/wirepull" "$BIN_DIR/wirepull.new"
mv -f "$BIN_DIR/wirepull.new" "$BIN_DIR/wirepull"

if [ -f "$SCRIPT_DIR/solutions.litenova.wirepull.svg" ]; then
  install -m 644 "$SCRIPT_DIR/solutions.litenova.wirepull.svg" "$ICON_ROOT/scalable/apps/solutions.litenova.wirepull.svg"
fi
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

"$BIN_DIR/wirepull" --install-browser-host "$@"

echo "Installed/upgraded WirePull at $BIN_DIR/wirepull"
echo "Desktop entry: $APP_DIR/solutions.litenova.wirepull.desktop"
