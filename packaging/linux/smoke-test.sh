#!/bin/bash
# Runs an installed MnknDPI for real: packaging/linux/smoke-test.sh [PROGRAM]
# Settings are kept in a temporary folder, so nothing changes for the user who runs this.
set -euo pipefail

program="${1:-mnkndpi}"
XDG_CONFIG_HOME="$(mktemp -d)"
XDG_RUNTIME_DIR="$(mktemp -d)"
export XDG_CONFIG_HOME XDG_RUNTIME_DIR GSETTINGS_BACKEND=keyfile XDG_CURRENT_DESKTOP=GNOME LANG=C.UTF-8
port=18881
pid=""
trap '[ -z "$pid" ] || kill -9 "$pid" 2>/dev/null || true; rm -rf "$XDG_CONFIG_HOME" "$XDG_RUNTIME_DIR"' EXIT

fail() { echo "FAILED: $1"; exit 1; }
mode() { gsettings get org.gnome.system.proxy mode; }
start() {
    "$program" --console --port $port "$@" &
    pid=$!
    for _ in $(seq 50); do
        curl -fs -o /dev/null "http://127.0.0.1:$port/mnkn.pac" && return
        sleep 0.2
    done
    fail "the proxy did not start"
}
stop() { kill -"$1" "$pid"; wait "$pid" 2>/dev/null || true; pid=""; }

[ "$(mode)" = "'none'" ] || fail "unexpected setting before the test: $(mode)"

for method in light balanced records strong auto; do
    start --method $method
    sleep 0.5
    [ "$(mode)" = "'auto'" ] || fail "the desktop was not pointed at the proxy"
    curl -fsS -m 20 -o /dev/null -x "http://127.0.0.1:$port" https://example.com/ || fail "no answer with $method"
    if "$program" --console --port 18882 >/dev/null 2>&1; then fail "a second copy started"; fi
    stop TERM
    [ "$(mode)" = "'none'" ] || fail "the setting was not restored after $method"
    echo "ok: $method"
done

# After a crash, the next start and stop bring the setting back.
start
sleep 0.5
stop KILL
[ "$(mode)" = "'auto'" ] || fail "expected a leftover after a crash"
start
stop TERM
[ "$(mode)" = "'none'" ] || fail "the setting was not restored after a crash"
echo "ok: crash"
