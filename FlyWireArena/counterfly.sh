#!/usr/bin/env bash
# Counterfly / FlyWire Arena on Linux. Builds the same src/*.cs as Build.cmd and runs it with Mono,
# so every change to the Windows version reaches Linux on the next launch.
#
#   ./counterfly.sh            pull the repo, redo whatever setup step is out of date, play Bomb Defusal
#   ./counterfly.sh arena      open the map menu (FlyWireArena.exe with no arguments)
#   ./counterfly.sh city       Market Square control point   (Launch City Control.cmd)
#   ./counterfly.sh trenches   Silt Crossing control point   (Launch Silt Crossing.cmd)
#   ./counterfly.sh setup      everything Setup-Counterfly.cmd does, plus app launcher entries
#   ./counterfly.sh build      compile only (Build.cmd)
#   ./counterfly.sh update     pull + setup, no game
#   ./counterfly.sh validate   the checks from Validate.cmd (slow, uses every core)
#   ./counterfly.sh -- ARGS    pass ARGS straight to FlyWireArena.exe
#
# COUNTERFLY_NO_PULL=1 skips the git pull. COUNTERFLY_NOTIFY=1 adds desktop notifications. Needs: mono (pacman -S mono), python 3.10+, git.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
here=$PWD
# The app launcher entries set COUNTERFLY_NOTIFY=1, so messages also show as desktop notifications.
say(){ if [ -t 2 ]; then printf '\033[1;33mcounterfly:\033[0m %s\n' "$*" >&2; else printf 'counterfly: %s\n' "$*" >&2; fi
       if [ "${COUNTERFLY_NOTIFY:-0}" = 1 ] && command -v notify-send >/dev/null; then notify-send -a Counterfly Counterfly "$*" || true; fi; }
die(){ say "$*"; exit 1; }

need(){
    command -v mono >/dev/null && command -v csc >/dev/null || die "Mono is missing. Install it with: sudo pacman -S mono  (Debian/Ubuntu: sudo apt install mono-complete)"
    python=$(command -v python3 || true)
    [ -n "$python" ] && "$python" -c 'import sys; sys.exit(sys.version_info < (3, 10))' || die "Install Python 3.10 or later."
}

# true when $1 is missing or any later path is newer than it
stale(){ local out=$1; shift; [ -e "$out" ] || return 0; [ -n "$(find "$@" -newer "$out" -print -quit 2>/dev/null)" ]; }

pull(){
    [ "${COUNTERFLY_NO_PULL:-0}" = 1 ] && return 0
    git -C .. rev-parse --git-dir >/dev/null 2>&1 || return 0
    local before; before=$(git -C .. rev-parse HEAD)
    if timeout 20 git -C .. pull --ff-only --no-rebase --quiet 2>/tmp/counterfly-pull.$$; then
        [ "$before" != "$(git -C .. rev-parse HEAD)" ] && say "updated to $(git -C .. log -1 --format='%h %s')"
    else
        say "could not pull the latest version ($(head -1 /tmp/counterfly-pull.$$)); starting the copy on disk"
    fi
    rm -f /tmp/counterfly-pull.$$
}

build(){
    say "compiling src/*.cs with Mono"
    csc -nologo -utf8output -codepage:65001 -optimize+ -platform:x64 -target:winexe \
        -win32manifest:src/app.manifest -out:FlyWireArena.exe \
        -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll src/*.cs
}

# Same steps and order as Setup-Counterfly.cmd; each runs only when its inputs changed.
ensure(){
    need
    stale FlyWireArena.exe src/*.cs src/app.manifest && build
    if stale maps/de_dust2_cs2.arena src/import_counter_map.py ../de_dust2_c2/cstrike/maps/de_dust2_cs2.bsp; then
        say "importing the dust2 map"
        "$python" src/import_counter_map.py ../de_dust2_c2/cstrike/maps/de_dust2_cs2.bsp maps
    fi
    if stale data/fly-model/fly.mesh src/import_fly_model.py ../models/fly_lowpoly; then
        say "importing the fly model"
        "$python" src/import_fly_model.py ../models/fly_lowpoly data/fly-model/fly.mesh
    fi
    if stale maps/de_dust2_cs2.routes FlyWireArena.exe maps/de_dust2_cs2.arena; then
        say "building bot routes"
        mono FlyWireArena.exe --build-counter-routes || { cat validation/last-error.txt 2>/dev/null; die "building routes failed"; }
    fi
    if [ ! -e data/graph.bin ] || [ ! -e data/manifest.json ] || stale data/graph.bin src/prepare.py; then
        say "preparing FlyWire data (first time downloads about 215 MB)"
        "$python" src/prepare.py --download
    fi
    # The steps above mirror Setup-Counterfly.cmd. If that file changes, the Windows setup may have
    # gained a step this script does not know yet.
    local sum; sum=$(sha256sum Setup-Counterfly.cmd | cut -d' ' -f1)
    if [ -e .linux-setup ] && [ "$(cat .linux-setup)" != "$sum" ]; then
        say "note: Setup-Counterfly.cmd changed since the last Linux setup; check counterfly.sh still covers every step"
    fi
    echo "$sum" > .linux-setup
}

install_launchers(){
    local apps="${XDG_DATA_HOME:-$HOME/.local/share}/applications"; mkdir -p "$apps"
    entry(){ cat > "$apps/$1.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=$2
Comment=$3
Exec=env COUNTERFLY_NOTIFY=1 "$here/counterfly.sh" $4
Path=$here
Icon=applications-games
Terminal=false
Categories=Game;Simulation;
EOF
    }
    entry counterfly "Counterfly" "Play Bomb Defusal (FlyWire Arena)" ""
    entry flywire-arena "FlyWire Arena" "FlyWire Arena map menu" "arena"
    say "added Counterfly and FlyWire Arena to the app launcher"
}

run(){ exec mono FlyWireArena.exe "$@"; }

case "${1:-play}" in
    play)     pull; ensure; run --counterfly --watch ;;
    arena)    pull; ensure; run ;;
    city)     pull; ensure; run --city ;;
    trenches) pull; ensure; run --trenches ;;
    setup)    ensure; install_launchers; say "ready: ./counterfly.sh (or Counterfly in the app launcher)" ;;
    build)    need; build ;;
    update)   pull; ensure ;;
    validate) ensure
              for c in --counter-check --pickup-check --hiding-check --check --city-check --state-check \
                       --trench-check --equipment-check --learning-check; do
                  say "validate $c"; mono FlyWireArena.exe "$c" || { cat validation/last-error.txt 2>/dev/null; die "$c failed"; }
              done; say "all checks passed; results are in validation/" ;;
    --)       shift; ensure; run "$@" ;;
    -h|--help|help) awk 'NR>1 && /^#/ {sub(/^# ?/,""); print; next} NR>1 {exit}' "$0" ;;
    *)        die "unknown command '$1' (try: ./counterfly.sh help)" ;;
esac
