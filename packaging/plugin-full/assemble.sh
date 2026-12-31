#!/usr/bin/env bash
# Assembles the plugin that José's own catalog installs: the skill and manifest from plugin-full/,
# the launcher for every system, the release file that pins the server packages, and the MCP
# configuration that starts the launcher. The launcher downloads the server the first time it runs,
# because the server packages of every system together weigh several hundred MB.
#
# Usage: packaging/plugin-full/assemble.sh BIN_DIR SHA256SUMS VERSION OUT_DIR
#   BIN_DIR     Folder with one subfolder per runtime identifier, each with the published launcher,
#               for example BIN_DIR/linux-x64/local-whisper and BIN_DIR/win-x64/local-whisper.exe.
#   SHA256SUMS  The release's SHA256SUMS.txt.
#   VERSION     The server version that the launcher downloads, such as 1.2.0.
#   OUT_DIR     Folder to create with the assembled plugin.
set -euo pipefail

bins=$(cd "$1" && pwd)
sums=$2
version=$3
out=$4
root=$(cd "$(dirname "$0")/../.." && pwd)

rm -rf "$out"
mkdir -p "$out/server"
cp -R "$root/plugin-full/." "$out/"

for rid in linux-x64 linux-arm64 osx-x64 osx-arm64; do
  mkdir -p "$out/server/$rid"
  cp "$bins/$rid/local-whisper" "$out/server/$rid/local-whisper"
  chmod +x "$out/server/$rid/local-whisper"
done

# Windows starts the x64 launcher on both processors: Windows on arm64 runs x64 programs, and the
# MCP configuration can name only one file.
cp "$bins/win-x64/local-whisper.exe" "$out/server/local-whisper.exe"

cp "$root/packaging/plugin-full/local-whisper" "$out/server/local-whisper"
chmod +x "$out/server/local-whisper"

{
  echo "# The server release that the launcher downloads, with the SHA-256 of each package."
  echo "version $version"
  grep -E "local-whisper-mcp-$version-[a-z0-9-]+\.(zip|tar\.gz)\$" "$sums"
} > "$out/server/release.txt"

for rid in win-x64 linux-x64 linux-arm64 osx-x64 osx-arm64; do
  if ! grep -q -- "-$rid\." "$out/server/release.txt"; then
    echo "SHA256SUMS lists no package for $rid." >&2
    exit 1
  fi
done

cat > "$out/.mcp.json" <<'JSON'
{
  "mcpServers": {
    "local-whisper": {
      "command": "${CLAUDE_PLUGIN_ROOT}/server/local-whisper",
      "args": []
    }
  }
}
JSON

find "$out" -type f -exec ls -l {} + | awk '{ print $5, $NF }'
