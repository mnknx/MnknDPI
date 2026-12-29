#!/bin/bash
# Builds the packages for 64-bit Linux: packaging/linux/package.sh VERSION [OUTPUT FOLDER]
set -euo pipefail

version="$1"
cd "$(dirname "$0")/../.."
mkdir -p "${2:-artifacts}"
out="$(cd "${2:-artifacts}" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# One program file; the graphics libraries stay next to it and need no unpacking at start.
dotnet publish src/MnknDpi.Linux -c Release -r linux-x64 --self-contained \
    -p:PublishSingleFile=true -p:DebugType=none -p:Version="$version" -o "$work/program"
cp LICENSE "$work/program/LICENSE.txt"
cp packaging/linux/THIRD-PARTY.txt "$work/program/"
chmod 755 "$work/program/mnkndpi"

# For every distribution
tar="$work/tar/MnknDPI"
mkdir -p "$tar"
cp "$work/program"/* packaging/linux/mnkndpi.desktop packaging/linux/install.sh "$tar/"
cp src/MnknDpi.Linux/Assets/app.png "$tar/mnkndpi.png"
chmod 755 "$tar/install.sh"
tar -C "$work/tar" --owner=0 --group=0 -czf "$out/MnknDPI-$version-linux-x64.tar.gz" MnknDPI

# For Debian, Ubuntu, Mint and relatives
deb="$work/deb"
mkdir -p "$deb/DEBIAN" "$deb/opt/mnkndpi" "$deb/usr/bin" "$deb/usr/share/applications" "$deb/usr/share/icons/hicolor/256x256/apps"
cp "$work/program"/* "$deb/opt/mnkndpi/"
ln -s /opt/mnkndpi/mnkndpi "$deb/usr/bin/mnkndpi"
cp packaging/linux/mnkndpi.desktop "$deb/usr/share/applications/"
cp src/MnknDpi.Linux/Assets/app.png "$deb/usr/share/icons/hicolor/256x256/apps/mnkndpi.png"
cat > "$deb/DEBIAN/control" <<CONTROL
Package: mnkndpi
Version: $version
Section: net
Priority: optional
Architecture: amd64
Installed-Size: $(du -sk "$deb/opt" | cut -f1)
Depends: libc6 (>= 2.27), libgcc-s1, libstdc++6, ca-certificates, libssl3t64 | libssl3 | libssl1.1, libicu78 | libicu77 | libicu76 | libicu75 | libicu74 | libicu72 | libicu70 | libicu67, libx11-6, libxext6, libxrandr2, libxi6, libxcursor1, libice6, libsm6, libfontconfig1
Recommends: libglib2.0-bin, libnotify-bin
Maintainer: MnknDPI contributors <noreply@github.com>
Homepage: https://github.com/mnknx/MnknDPI
Description: Opens sites blocked by deep packet inspection or DNS
 One switch, no root rights. Runs a small proxy on this computer that sends
 the first request of a connection in pieces, and encrypts DNS queries.
CONTROL
find "$deb" -type d -exec chmod 755 {} +
dpkg-deb --root-owner-group --build "$deb" "$out/mnkndpi_${version}_amd64.deb"

cd "$out"
for file in "MnknDPI-$version-linux-x64.tar.gz" "mnkndpi_${version}_amd64.deb"; do
    sha256sum "$file" > "$file.sha256"
done
