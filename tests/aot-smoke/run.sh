#!/usr/bin/env bash
# Native AOT smoke test: publishes tests/aot-smoke with PublishAot for the platform of this machine, runs the native
# binary and checks its output and exit code. See README.md in this directory.
# Usage: run.sh [net8.0]. Without an argument the smoke test is published for net10.0. With net8.0 it is published for the
# transitional net8.0 target of the libraries.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
framework="${1:-net10.0}"
case "$framework" in
    net10.0) out="$here/bin/aot-publish"; framework_args=() ;;
    net8.0) out="$here/bin/aot-publish-net8.0"; framework_args=(-p:AotTargetFramework=net8.0) ;;
    *)
        echo "error: the framework must be net10.0 or net8.0, not '$framework'" >&2
        exit 2
        ;;
esac
if ! command -v dotnet >/dev/null 2>&1; then
    echo "error: 'dotnet' is not on PATH" >&2
    exit 2
fi
echo "== Platform: $(uname -s) $(uname -m), framework $framework"
dotnet --version
rm -rf "$out"
echo "== Publish with PublishAot. A trim or AOT warning in the project or in a referenced library fails this step."
dotnet publish "$here/Oproto.Cedar.AotSmoke.csproj" -c Release ${framework_args[@]+"${framework_args[@]}"} -o "$out" -nologo -tl:off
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
