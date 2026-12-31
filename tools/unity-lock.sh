#!/usr/bin/env bash
set -euo pipefail
UNITY_BIN="/home/jerbs/.local/share/adventure-unity/6000.3.30f1/Editor/Unity"
exec flock -w 1800 /tmp/arpg-unity.lock "$UNITY_BIN" "$@"
