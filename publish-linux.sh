#!/usr/bin/env bash
# Builds the Linux release, publish/BfresStudio-<version>-linux-x64.tar.gz. It uploads nothing: attach the file to a release by hand.
# The version is the one in Directory.Build.props, and the release's tag has to match it for the updater to take it.
# Run it on Linux (or WSL): the programs it builds are for the system it runs on.
set -euo pipefail

[ "$(uname -s)" = Linux ] || { echo "Run this on Linux." >&2; exit 1; }
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
out="$root/publish/linux-x64"
rm -rf "$out"

dotnet publish "$root/src/BfresStudio.App" -c Release -r linux-x64 --self-contained false -o "$out/BfresStudio" --artifacts-path "$out/obj" \
    -p:StudioRelease=true -p:DebugType=none -p:DebugSymbols=false "-p:PathMap=$root=/_/"

version="$(head -n 1 "$out/BfresStudio/release-files.txt" | tr -d '\r')"
tarball="$root/publish/BfresStudio-$version-linux-x64.tar.gz"
tar -C "$out" -czf "$tarball" BfresStudio
echo "Made $tarball"
