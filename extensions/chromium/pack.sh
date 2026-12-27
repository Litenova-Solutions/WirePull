#!/bin/sh
set -e

SCRIPT_DIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
REPO_ROOT=$(CDPATH= cd -- "$SCRIPT_DIR/../.." && pwd)
OUT_ZIP="${1:-$REPO_ROOT/artifacts/wirepull-chromium-extension.zip}"

mkdir -p "$(dirname "$OUT_ZIP")"
rm -f "$OUT_ZIP"

cd "$SCRIPT_DIR"
python3 -c '
import os, sys, zipfile

out_zip = sys.argv[1]
files = [
    "manifest.json",
    "background.js",
    "popup.html",
    "popup.js",
    "icons/icon-16.png",
    "icons/icon-32.png",
    "icons/icon-48.png",
    "icons/icon-128.png",
]

with zipfile.ZipFile(out_zip, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
    for rel in files:
        if not os.path.isfile(rel):
            raise SystemExit(f"Missing extension file: {rel}")
        zf.write(rel, rel)

print(f"Packed {len(files)} files -> {out_zip}")
' "$OUT_ZIP"
