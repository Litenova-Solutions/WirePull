#!/usr/bin/env bash
set -euo pipefail

# Cleanly remove user-level WirePull installation (binary, desktop entry, hicolor icons,
# and Chromium-family Native Messaging host manifests). Preserves downloads and user catalog.

BIN_DIR="${XDG_BIN_HOME:-$HOME/.local/bin}"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"
CONFIG_HOME="${XDG_CONFIG_HOME:-$HOME/.config}"
APP_DIR="$DATA_HOME/applications"
ICON_ROOT="$DATA_HOME/icons/hicolor"

rm -f "$BIN_DIR/wirepull" "$APP_DIR/solutions.litenova.wirepull.desktop" "$ICON_ROOT/scalable/apps/solutions.litenova.wirepull.svg"

for SIZE in 16 32 48 128 256 512; do
  rm -f "$ICON_ROOT/${SIZE}x${SIZE}/apps/solutions.litenova.wirepull.png"
done

for SUBDIR in \
  "google-chrome/NativeMessagingHosts" \
  "chromium/NativeMessagingHosts" \
  "BraveSoftware/Brave-Browser/NativeMessagingHosts" \
  "vivaldi/NativeMessagingHosts" \
  "microsoft-edge/NativeMessagingHosts"; do
  rm -f "$CONFIG_HOME/$SUBDIR/solutions.litenova.wirepull.json"
done

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database -q "$APP_DIR" || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
  gtk-update-icon-cache -q -t -f "$ICON_ROOT" >/dev/null 2>&1 || true
fi
if command -v kbuildsycoca6 >/dev/null 2>&1; then
  kbuildsycoca6 --noincremental >/dev/null 2>&1 || true
fi

echo "Removed user-level WirePull installation. Catalog and downloaded files were preserved."
