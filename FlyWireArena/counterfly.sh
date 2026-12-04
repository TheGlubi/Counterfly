#!/usr/bin/env bash
# Counterfly / FlyWire Arena on Linux. Builds the same src/*.cs as Build.cmd, so every change to the
# Windows version reaches Linux on the next launch. It runs under Wine with .NET Framework 4.8 when
# "./counterfly.sh wine-setup" has been done: Direct3D on the GPU with map textures, faster brains.
# Without that it runs under Mono with the game's CPU renderer (flat colours, slower).
#
#   ./counterfly.sh            pull the repo, redo whatever setup step is out of date, play Bomb Defusal
#   ./counterfly.sh arena      open the map menu (FlyWireArena.exe with no arguments)
#   ./counterfly.sh city       Market Square control point   (Launch City Control.cmd)
#   ./counterfly.sh trenches   Silt Crossing control point   (Launch Silt Crossing.cmd)
#   ./counterfly.sh setup      everything Setup-Counterfly.cmd does, plus app launcher entries
#   ./counterfly.sh build      compile only (Build.cmd)
#   ./counterfly.sh update     pull + setup, no game
#   ./counterfly.sh wine-setup one-time: Wine prefix with .NET Framework 4.8 (about 1 GB, 5-10 min)
#   ./counterfly.sh validate   the checks from Validate.cmd (slow, uses every core)
#   ./counterfly.sh -- ARGS    pass ARGS straight to FlyWireArena.exe
#
# Counterfly Sim, training without the game window (CounterflySim.exe, like RocketSim for RL bots):
#   ./counterfly.sh train [N]  curriculum, short-match gate, then N full matches (default 3)
#   ./counterfly.sh resume     continue the last batch (Ctrl+C stops it cleanly)
#   ./counterfly.sh status     the last batch's results
#   ./counterfly.sh evaluate   last batch against its starting flies
#   ./counterfly.sh install    put the last batch's flies into the game
#   ./counterfly.sh bench      FlySim vs the managed brain step on the same match
#   (add --cores N to any of them to leave processors free)
#
# COUNTERFLY_NO_PULL=1 skips the git pull. COUNTERFLY_NOTIFY=1 adds desktop notifications.
# COUNTERFLY_RUNNER=wine|mono picks the runtime (default: wine once set up, else mono).
# Needs: mono (pacman -S mono, also used to compile), python 3.10+, git; for wine-setup: wine, winetricks.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
here=$PWD
prefix=${COUNTERFLY_WINEPREFIX:-$HOME/.local/share/counterfly-wine}
netfx=$prefix/drive_c/windows/Microsoft.NET/Framework64/v4.0.30319/clr.dll
# Started without a terminal (app launcher): keep everything in a log for troubleshooting.
log=${XDG_CACHE_HOME:-$HOME/.cache}/counterfly.log
if [ ! -t 2 ]; then mkdir -p "$(dirname "$log")"; exec >"$log" 2>&1; echo "== $(date) $0 $*"; fi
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
    say "compiling src/*.cs"
    # Build against the .NET Framework 4.8 reference assemblies with the usual default references
    # (Mono's copy of csc.rsp), like Build.cmd on Windows, so one exe runs under Wine's .NET 4.8
    # and under Mono.
    local api=/usr/lib/mono/4.8-api refs=()
    if [ -e "$api/mscorlib.dll" ]; then
        # Full paths: by bare name csc would pick Mono's own assemblies, which .NET cannot load.
        refs=(-nostdlib -noconfig "-r:$api/mscorlib.dll")
        while read -r r; do [ -e "$api/$r" ] && refs+=("-r:$api/$r"); done \
            < <(grep -oE '/r:[A-Za-z.]+[.]dll' /usr/lib/mono/4.5/csc.rsp 2>/dev/null | sed 's|^/r:||')
    else
        refs=(-r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll)
    fi
    csc -nologo -utf8output -codepage:65001 -optimize+ -platform:x64 -target:winexe -main:FlyWireArena.Program \
        -win32manifest:src/app.manifest -out:FlyWireArena.exe "${refs[@]}" src/*.cs
    csc -nologo -utf8output -codepage:65001 -optimize+ -platform:x64 -target:exe -main:FlyWireArena.SimTrainer \
        -out:CounterflySim.exe "${refs[@]}" src/*.cs
}

# FlySim (native/flysim.c): libflysim.so for Mono. Wine and Windows use the committed flysim.dll.
# Without a C compiler the game still runs, with the slower managed brain step.
build_flysim(){
    say "building the FlySim brain engine"
    native/build.sh so || say "FlySim not built; brains use the managed step (install clang or gcc for the fast one)"
}

# Same steps and order as Setup-Counterfly.cmd; each runs only when its inputs changed.
ensure(){
    need
    { stale FlyWireArena.exe src/*.cs src/app.manifest || stale CounterflySim.exe src/*.cs; } && build
    stale libflysim.so native/flysim.c && build_flysim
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

runner(){
    local r=${COUNTERFLY_RUNNER:-auto}
    if [ "$r" = auto ]; then if command -v wine >/dev/null && [ -e "$netfx" ]; then r=wine; else r=mono; fi; fi
    echo "$r"
}

wine_setup(){
    command -v wine >/dev/null && command -v winetricks >/dev/null || die "Install Wine first: sudo pacman -S wine winetricks"
    export WINEPREFIX=$prefix WINEDEBUG=-all
    # Installer windows go to a hidden X display when xvfb-run is there (pacman -S xorg-server-xvfb).
    local hide=(); command -v xvfb-run >/dev/null && hide=(env -u WAYLAND_DISPLAY xvfb-run -a -s "-screen 0 1600x900x24")
    if [ ! -e "$prefix/system.reg" ]; then
        say "creating the Wine prefix $prefix"
        WINEDLLOVERRIDES="mscoree,mshtml=" "${hide[@]}" sh -c 'wineboot -i && wineserver -w'
    fi
    if [ ! -e "$netfx" ]; then
        say "installing .NET Framework 4.8 into it (downloads from Microsoft, takes a few minutes)"
        "${hide[@]}" sh -c 'winetricks -q --unattended dotnet48 && wineserver -w'
    fi
    [ -e "$netfx" ] || die ".NET Framework 4.8 did not install"
    # Wine has no Segoe UI/Georgia/Consolas; let their stand-ins fall back to a symbol font for ▾ and friends.
    local sym; sym=$(fc-list ':family=Noto Sans Symbols 2' file 2>/dev/null | head -1 | cut -d: -f1)
    if [ -n "$sym" ]; then
        for f in "Segoe UI" Tahoma Georgia Consolas; do
            env -u DISPLAY -u WAYLAND_DISPLAY wine reg add 'HKLM\Software\Microsoft\Windows NT\CurrentVersion\FontLink\SystemLink' \
                /v "$f" /t REG_MULTI_SZ /d "$(basename "$sym"),Noto Sans Symbols 2" /f >/dev/null
        done
    fi
    say "Wine is ready; ./counterfly.sh now runs the game with Direct3D"
}

run(){
    if [ "$(runner)" = wine ]; then
        WINEPREFIX=$prefix WINEDEBUG=${WINEDEBUG:-fixme-all} exec wine FlyWireArena.exe "$@"
    fi
    exec mono FlyWireArena.exe "$@"
}

# CounterflySim.exe in this terminal, under the same runtime as the game. --cores N becomes
# taskset, because Mono ignores the exe's own processor limit.
sim(){
    [ -t 1 ] || say "Counterfly Sim output goes to $log"
    local pin=() a prev=
    for a in "$@"; do
        if [ "$prev" = --cores ] && [[ $a =~ ^[0-9]+$ ]] && [ "$a" -ge 1 ] && command -v taskset >/dev/null; then
            pin=(taskset -c "0-$(( a > $(nproc) ? $(nproc)-1 : a-1 ))")
        fi
        prev=$a
    done
    if [ "$(runner)" = wine ]; then
        WINEPREFIX=$prefix WINEDEBUG=-all exec "${pin[@]}" wine CounterflySim.exe "$@"
    fi
    exec "${pin[@]}" mono CounterflySim.exe "$@"
}

case "${1:-play}" in
    play)     pull; ensure; run --counterfly --watch ;;
    arena)    pull; ensure; run ;;
    city)     pull; ensure; run --city ;;
    trenches) pull; ensure; run --trenches ;;
    setup)    ensure; install_launchers; say "ready: ./counterfly.sh (or Counterfly in the app launcher)" ;;
    build)    need; build; build_flysim ;;
    train|resume|status|evaluate|install|bench)
              [ "$1" = train ] || [ "$1" = bench ] && pull; ensure; sim "$@" ;;
    wine-setup) wine_setup ;;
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
