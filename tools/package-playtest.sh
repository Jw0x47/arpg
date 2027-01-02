#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(awk '$1=="bundleVersion:" {print $2}' ProjectSettings/ProjectSettings.asset)
name="Ashenfall-$version"
out="${1:-$PWD/Builds/Playtest}"
mkdir -p "$out"
out=$(realpath "$out")
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
for target in Linux64 Win64; do
  src="Builds/$target"
  dest="$stage/$target/$name"
  mkdir -p "$dest"
  files=(Ashenfall_Data)
  if [[ $target == Linux64 ]]; then
    files+=(Ashenfall.x86_64 UnityPlayer.so libdecor-0.so.0 libdecor-cairo.so)
  else
    files+=(Ashenfall.exe UnityPlayer.dll UnityCrashHandler64.exe MonoBleedingEdge D3D12)
  fi
  for part in "${files[@]}"; do cp -a "$src/$part" "$dest/"; done
  cp docs/PLAYTEST.txt "$dest/START HERE.txt"
  cp docs/LiberationSans-LICENSE.txt "$dest/"
  test -s "$dest/Ashenfall_Data/Managed/Ashenfall.Game.dll"
  if find "$dest" \( -type l -o -iname '*.pdb' -o -iname '*.log' -o -iname 'slot-*.json' -o -name 'stash.json' \) | grep .; then exit 1; fi
done
linux="$name-Linux-x64.tar.gz"
win="$name-Windows-x64.zip"
tar --owner=0 --group=0 -C "$stage/Linux64" -czf "$out/$linux" "$name"
(cd "$stage/Win64"; python3 -m zipfile -c "$out/$win" "$name")
cp docs/PLAYTEST.txt "$out/"
(cd "$out"; unzip -tq "$win"; tar tzf "$linux" >/dev/null; sha256sum "$linux" "$win" >SHA256SUMS; sha256sum -c SHA256SUMS)
