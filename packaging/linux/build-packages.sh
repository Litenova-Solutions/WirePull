#!/usr/bin/env bash
set -euo pipefail

# Build Linux release artifacts (.tar.gz, and .deb / .rpm when nfpm is installed)
# into artifacts/packages/ from the published Native AOT binary.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

ARCH="$(uname -m)"
case "$ARCH" in
  x86_64)  RID="linux-x64";   NFPM_ARCH="amd64"; RPM_ARCH="x86_64" ;;
  aarch64) RID="linux-arm64"; NFPM_ARCH="arm64"; RPM_ARCH="aarch64" ;;
  *)
    echo "Unsupported architecture: $ARCH" >&2
    exit 1
    ;;
esac

VERSION="${1:-$(sed -n 's|.*<VersionPrefix>\([^<]*\)</VersionPrefix>.*|\1|p' "$REPO_ROOT/src/Directory.Build.props" | head -n 1 | tr -d '[:space:]')}"
if [ -z "$VERSION" ]; then
  echo "Unable to determine WirePull version from src/Directory.Build.props" >&2
  exit 1
fi

PUBLISH_DIR="$REPO_ROOT/artifacts/publish/$RID"
OUT_DIR="$REPO_ROOT/artifacts/packages"
STAGE_TAR="$OUT_DIR/wirepull-${VERSION}-${RID}"

echo "Publishing WirePull $VERSION ($RID)..."
dotnet publish "$REPO_ROOT/src/WirePull.Linux/WirePull.Linux.csproj" -r "$RID" -c Release -p:Version="$VERSION" -o "$PUBLISH_DIR"

rm -rf "$STAGE_TAR" "$REPO_ROOT/packaging/stage"
mkdir -p "$STAGE_TAR/icons" "$OUT_DIR" "$REPO_ROOT/packaging/stage"

install -m 755 "$PUBLISH_DIR/wirepull" "$STAGE_TAR/wirepull"
install -m 644 "$SCRIPT_DIR/solutions.litenova.wirepull.desktop" "$STAGE_TAR/solutions.litenova.wirepull.desktop"
install -m 644 "$SCRIPT_DIR/solutions.litenova.wirepull.svg" "$STAGE_TAR/solutions.litenova.wirepull.svg"
install -m 644 "$SCRIPT_DIR/icons/"*.png "$STAGE_TAR/icons/"
install -m 755 "$SCRIPT_DIR/install-release.sh" "$STAGE_TAR/install.sh"
install -m 755 "$SCRIPT_DIR/uninstall-user.sh" "$STAGE_TAR/uninstall.sh"
install -m 644 "$REPO_ROOT/LICENSE" "$STAGE_TAR/LICENSE"
install -m 644 "$REPO_ROOT/PRIVACY.md" "$STAGE_TAR/PRIVACY.md"
install -m 644 "$REPO_ROOT/README.md" "$STAGE_TAR/README.md"

TAR_PATH="$OUT_DIR/wirepull-${VERSION}-${RID}.tar.gz"
tar -C "$OUT_DIR" -czf "$TAR_PATH" "wirepull-${VERSION}-${RID}"
rm -rf "$STAGE_TAR"
echo "Built tarball: $TAR_PATH"

if command -v nfpm >/dev/null 2>&1; then
  install -m 755 "$PUBLISH_DIR/wirepull" "$REPO_ROOT/packaging/stage/wirepull"
  (
    cd "$REPO_ROOT"
    WIREPULL_VERSION="$VERSION" WIREPULL_ARCH="$NFPM_ARCH" nfpm package \
      --config packaging/nfpm.yaml \
      --packager deb \
      --target "$OUT_DIR/wirepull_${VERSION}_${NFPM_ARCH}.deb"
    WIREPULL_VERSION="$VERSION" WIREPULL_ARCH="$NFPM_ARCH" nfpm package \
      --config packaging/nfpm.yaml \
      --packager rpm \
      --target "$OUT_DIR/wirepull-${VERSION}-1.${RPM_ARCH}.rpm"
  )
  rm -rf "$REPO_ROOT/packaging/stage"
  echo "Built .deb and .rpm packages in $OUT_DIR"
else
  rm -rf "$REPO_ROOT/packaging/stage"
  echo "Note: nfpm not found on PATH; skipped .deb and .rpm generation (install nfpm to build native packages)."
fi
