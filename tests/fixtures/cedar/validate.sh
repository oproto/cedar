#!/usr/bin/env bash
# Validates the schema fragment that the Oproto.Cedar build task writes for examples/Oproto.Cedar.Examples
# with the real Cedar CLI. See README.md in this directory.
set -euo pipefail

fixtures="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$fixtures/../../.." && pwd)"
fragments="$repo/examples/Oproto.Cedar.Examples/bin/cedar"
out="$repo/artifacts/cedar"
assembly="Oproto.Cedar.Examples"

# A missing tool must fail the script. It must never look like an expected failure of a negative check.
for tool in cedar jq dotnet; do
    if ! command -v "$tool" >/dev/null 2>&1; then
        echo "error: '$tool' is not on PATH" >&2
        exit 2
    fi
done

cedar --version

rm -rf "$out"
mkdir -p "$out"

echo "== Build the example. The build task writes the generated fragment to $fragments"

rm -rf "$fragments"

dotnet build "$repo/examples/Oproto.Cedar.Examples" -c Release -maxcpucount:1 -nologo

schema="$fragments/$assembly.cedarschema.json"

externals="$fragments/$assembly.cedarexternals.json"

for file in "$schema" "$externals"; do
    if [ ! -f "$file" ]; then
        echo "error: the build did not write $file" >&2
        exit 1
    fi
done

merged="$out/merged.cedarschema.json"

echo "== Check the generated fragment"
jq -e '.Billing.entityTypes.Invoice.memberOfTypes == ["Identity::Tenant"]' "$schema" >/dev/null
jq -e '.Billing.entityTypes | has("Identity::Tenant") | not' "$schema" >/dev/null
jq -e '[.externalTypes[].name] | index("Identity::Tenant") != null' "$externals" >/dev/null
jq -e '.externalTypes[] | select(.name == "Identity::Tenant") | .attributes.Plan.type == "String"' "$externals" >/dev/null

# Stand-in for the merge tool: deep-merge the generated fragment with the schemas of the owners.
jq -s '.[0] * .[1] * .[2]' "$schema" "$fixtures/identity.cedarschema.json" "$fixtures/billing-actions.cedarschema.json" > "$merged"

echo "== Positive: generated fragment, merged with the owner fixtures, validates"
cedar validate --schema "$merged" --schema-format json --policies "$fixtures/policies.cedar"

# Runs a command that must fail with an exact exit code and print a message fragment.
expect_failure() {
    local label="$1" code="$2" fragment="$3"
    shift 3
    local output status
    set +e
    output="$("$@" 2>&1)"
    status=$?
    set -e
    if [ "$status" -ne "$code" ]; then
        echo "FAIL ($label): expected exit code $code, got $status" >&2
        echo "$output" >&2
        exit 1
    fi
    if ! grep -qF -- "$fragment" <<<"$output"; then
        echo "FAIL ($label): output does not mention '$fragment'" >&2
        echo "$output" >&2
        exit 1
    fi
    echo "ok ($label): exit $status, output mentions '$fragment'"
}

echo "== Negative 1: generated fragment without the Identity schema must not validate"
expect_failure "unresolved external reference" 1 "Identity::Tenant" \
    cedar validate --schema "$schema" --schema-format json --policies "$fixtures/policies.cedar"

echo "== Negative 2: a policy that uses an unknown attribute must not validate"
expect_failure "invalid policy" 3 "Nope" \
    cedar validate --schema "$merged" --schema-format json --policies "$fixtures/policies-invalid.cedar"

echo "All Cedar validation checks passed."
