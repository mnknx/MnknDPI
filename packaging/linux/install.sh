#!/bin/sh
# Installs MnknDPI for the current user, without root rights. "./install.sh --remove" takes it away again.
set -eu

data="${XDG_DATA_HOME:-$HOME/.local/share}"
bin="$HOME/.local/bin"
here="$(cd "$(dirname "$0")" && pwd)"

if [ "${1:-}" = "--remove" ]; then
    rm -rf "$data/mnkndpi"
    rm -f "$bin/mnkndpi" "$data/applications/mnkndpi.desktop" "$data/icons/hicolor/256x256/apps/mnkndpi.png"
    rm -f "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/mnkndpi.desktop"
    echo "MnknDPI was removed."
    exit 0
fi

mkdir -p "$data/mnkndpi" "$bin" "$data/applications" "$data/icons/hicolor/256x256/apps"
# Replaced instead of overwritten, because a running program cannot be written to.
rm -f "$data/mnkndpi/mnkndpi"
cp "$here/mnkndpi" "$here"/*.so "$here"/*.txt "$data/mnkndpi/"
ln -sf "$data/mnkndpi/mnkndpi" "$bin/mnkndpi"
cp "$here/mnkndpi.png" "$data/icons/hicolor/256x256/apps/"
# The full path, because not every desktop looks for programs in ~/.local/bin.
sed "s|^Exec=.*|Exec=\"$data/mnkndpi/mnkndpi\"|" "$here/mnkndpi.desktop" > "$data/applications/mnkndpi.desktop"
echo "MnknDPI was installed. You can find it in your application menu."
