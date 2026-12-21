#!/usr/bin/env bash
# check-air-client.sh <AIR build>: fails unless the patched AIR client of this build is published.
# Players can only connect with the client of the emulator's own build, and the installers download it by build name.
set -euo pipefail
build=$1
url=https://assets.plusemu.dev/air/builds/$build.json
# The query string skips a cached answer from before the client was published.
if ! curl -fsS --retry 3 --max-time 60 "$url?release=$(date +%s)" | jq -e --arg build "$build" '.build == $build and (.client.url | startswith("https://"))' > /dev/null; then
    echo "No AIR client is published for $build ($url)." >&2
    echo "Publish it with tools/patch-air-client.py in plusemu-installer, then run the release again." >&2
    exit 1
fi
echo "AIR client for $build: published"
