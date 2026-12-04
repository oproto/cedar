#!/usr/bin/env bash
# Native AOT smoke test: publishes tests/aot-smoke with PublishAot for the platform of this machine, runs the native
# binary and checks its output and exit code. See README.md in this directory.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
out="$here/bin/aot-publish"
if ! command -v dotnet >/dev/null 2>&1; then
    echo "error: 'dotnet' is not on PATH" >&2
    exit 2
fi
echo "== Platform: $(uname -s) $(uname -m)"
dotnet --version
rm -rf "$out"
echo "== Publish with PublishAot. A trim or AOT warning in the project or in a referenced library fails this step."
dotnet publish "$here/Oproto.Cedar.AotSmoke.csproj" -c Release -o "$out" -nologo -tl:off
binary="$out/Oproto.Cedar.AotSmoke"
if [ ! -x "$binary" ]; then
    echo "error: the publish did not write the native binary $binary" >&2
    exit 1
fi
echo "== Run the native binary"
status=0
output="$("$binary" 2>&1)" || status=$?
printf '%s\n' "$output"
if [ "$status" -ne 0 ]; then
    echo "error: the native binary exited with code $status" >&2
    exit 1
fi
expected="AOT smoke test PASS: generated fragment and merge ran as a native binary"
if ! printf '%s\n' "$output" | grep -qxF "$expected"; then
    echo "error: the output has no line '$expected'" >&2
    exit 1
fi
echo "== PASS: the native binary ran and passed its checks"
