#!/usr/bin/env bash
# Render a compiled Linux64 Unity standalone player offscreen via Xvfb and run -visual-showcase.
set -euo pipefail

if [ "$#" -lt 2 ]; then
    echo "Usage: $0 <path-to-Ashenfall.x86_64> <output-dir> [width] [height]" >&2
    exit 2
fi

PLAYER="$(realpath "$1")"
OUT_DIR="$(realpath -m "$2")"
WIDTH="${3:-1600}"
HEIGHT="${4:-900}"
mkdir -p "$OUT_DIR"

if [ ! -x "$PLAYER" ]; then
    echo "Player binary is missing or not executable: $PLAYER" >&2
    exit 1
fi

GFX_ROOT="/home/jerbs/.local/share/adventure-unity/graphics-check"
export PATH="$GFX_ROOT/sys/usr/bin:$PATH"
export LD_LIBRARY_PATH="$GFX_ROOT/sys/usr/lib/x86_64-linux-gnu${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export XAUTHORITY="$(mktemp)"
DISPLAY_FILE="$(mktemp)"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

cleanup() {
    if [ -n "${PLAYER_PID:-}" ]; then
        kill "$PLAYER_PID" 2>/dev/null || true
        wait "$PLAYER_PID" 2>/dev/null || true
    fi
    if [ -n "${XVFB_PID:-}" ]; then
        kill "$XVFB_PID" 2>/dev/null || true
        wait "$XVFB_PID" 2>/dev/null || true
    fi
    rm -f "$XAUTHORITY" "$DISPLAY_FILE"
}
trap cleanup EXIT

COOKIE="$(mcookie)"
# FamilyWild cookie works with the unused display selected by Xvfb -displayfd.
xauth -f "$XAUTHORITY" add :0 . "$COOKIE"
AUTH_RECORD="$(xauth -f "$XAUTHORITY" nlist :0 | sed 's/^..../ffff/')"
xauth -f "$XAUTHORITY" nmerge - <<< "$AUTH_RECORD"
unset AUTH_RECORD

Xvfb -displayfd 3 -auth "$XAUTHORITY" -screen 0 "${WIDTH}x${HEIGHT}x24" -nolisten tcp +extension GLX 3>"$DISPLAY_FILE" >"$OUT_DIR/xvfb.log" 2>&1 &
XVFB_PID=$!

for _ in $(seq 1 50); do
    if [ -s "$DISPLAY_FILE" ]; then
        break
    fi
    sleep 0.1
done

if [ ! -s "$DISPLAY_FILE" ]; then
    echo "Xvfb failed to write a display number. See $OUT_DIR/xvfb.log" >&2
    exit 1
fi

export DISPLAY=":$(cat "$DISPLAY_FILE")"
xauth -f "$XAUTHORITY" add "$DISPLAY" . "$COOKIE"
xdpyinfo >/dev/null

# Optional isolated save directory for deterministic showcase captures.
if [ -z "${ASHENFALL_SAVE_DIR:-}" ]; then
    export ASHENFALL_SAVE_DIR="$(mktemp -d)"
fi

echo "Launching $PLAYER on DISPLAY=$DISPLAY -> $OUT_DIR"
LIBGL_ALWAYS_SOFTWARE=1 "$PLAYER" \
    -force-glcore \
    -screen-fullscreen 0 \
    -screen-width "$WIDTH" \
    -screen-height "$HEIGHT" \
    -visual-showcase "$OUT_DIR" \
    -logFile "$OUT_DIR/player.log" >"$OUT_DIR/stdout.log" 2>&1 &
PLAYER_PID=$!

# Secondary X11 framebuffer verification once window appears.
if command -v xdotool >/dev/null 2>&1 && command -v xwd >/dev/null 2>&1; then
    (
        if WIN_ID="$(timeout 60 xdotool search --sync --onlyvisible --pid "$PLAYER_PID" 2>/dev/null | head -1)" && [ -n "$WIN_ID" ]; then
            sleep 4
            if kill -0 "$PLAYER_PID" 2>/dev/null; then
                xwd -silent -root -out "$OUT_DIR/.x11-verify.xwd" 2>/dev/null && \
                    python3 "$SCRIPT_DIR/xwd_to_png.py" "$OUT_DIR/.x11-verify.xwd" "$OUT_DIR/.x11-verify.png" >/dev/null 2>&1 || true
                rm -f "$OUT_DIR/.x11-verify.xwd"
            fi
        fi
    ) &
    VERIFY_PID=$!
fi

wait "$PLAYER_PID"
PLAYER_EXIT=$?
PLAYER_PID=""

if [ -n "${VERIFY_PID:-}" ]; then
    wait "$VERIFY_PID" 2>/dev/null || true
fi

if [ "$PLAYER_EXIT" -ne 0 ]; then
    echo "Player exited with status $PLAYER_EXIT. See $OUT_DIR/player.log" >&2
    exit "$PLAYER_EXIT"
fi

echo "Visual showcase finished. Captured PNGs:"
ls -lh "$OUT_DIR"/*.png
