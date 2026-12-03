#!/usr/bin/env bash
# Validates the schema and the policies that the Oproto.Cedar build task writes for examples/Oproto.Cedar.Examples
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

echo "== Build the example. The build task writes the generated files to $fragments"

rm -rf "$fragments"

dotnet build "$repo/examples/Oproto.Cedar.Examples" -c Release -maxcpucount:1 -nologo

schema="$fragments/$assembly.cedarschema.json"

externals="$fragments/$assembly.cedarexternals.json"
manifest="$fragments/$assembly.cedarpolicies.json"

for file in "$schema" "$externals" "$manifest"; do
    if [ ! -f "$file" ]; then
        echo "error: the build did not write $file" >&2
        exit 1
    fi
done

merged="$out/merged.cedarschema.json"
policies="$out/policies.cedar"
echo "== Check the generated fragment"
jq -e '.Billing.entityTypes.Invoice.memberOfTypes == ["Identity::Tenant"]' "$schema" >/dev/null
jq -e '.Billing.entityTypes | has("Identity::Tenant") | not' "$schema" >/dev/null
jq -e '[.externalTypes[].name] | index("Identity::Tenant") != null' "$externals" >/dev/null
jq -e '.externalTypes[] | select(.name == "Identity::Tenant") | .attributes.Plan.type == "String"' "$externals" >/dev/null
jq -e '.Billing.actions | keys == ["Void", "approveInvoice", "readInvoice"]' "$schema" >/dev/null
jq -e '.Billing.actions.approveInvoice.appliesTo.context.type == "Billing::RequestContext"' "$schema" >/dev/null
jq -e '.Billing.actions.readInvoice.appliesTo.context.type == "Billing::ReadContext"' "$schema" >/dev/null
# Both contexts derive from CallerContext, so the generator flattens its two attributes into each of them.
jq -e '.Billing.commonTypes.ReadContext.attributes | keys == ["MfaPresent", "RequestId"]' "$schema" >/dev/null
jq -e '.Billing.commonTypes.RequestContext.attributes | keys == ["ApprovalTicket", "MfaPresent", "RequestId"]' "$schema" >/dev/null
jq -e '.Billing.commonTypes | has("CallerContext") | not' "$schema" >/dev/null
echo "== Check the generated policy manifest"
jq -e '.namespace == "Billing"' "$manifest" >/dev/null
jq -e '[.policies[].name] == ["ApproversNeedMfa", "DelegatedRead", "NobodyVoidsPaidInvoices", "TenantReadsSentInvoices", "finance-can-read-invoices"]' "$manifest" >/dev/null
jq -e '[.policies[] | select(.kind == "template") | .name] == ["DelegatedRead"]' "$manifest" >/dev/null
jq -e 'all(.policies[]; (.statement | contains("@")) | not)' "$manifest" >/dev/null
jq -e 'all(.policies[]; .statement | contains("Billing::Action"))' "$manifest" >/dev/null
# The statements, static and template, are one Cedar policy file.
jq -r '[.policies[].statement] | join("\n\n")' "$manifest" > "$policies"
# Stand-in for the merge tool: deep-merge the generated fragment with the schema of the owner of the Identity types.
jq -s '.[0] * .[1]' "$schema" "$fixtures/identity.cedarschema.json" > "$merged"
echo "== Positive: the generated policies validate against the generated schema merged with the owner fixture"
cedar validate --schema "$merged" --schema-format json --policies "$policies"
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
    cedar validate --schema "$schema" --schema-format json --policies "$policies"
echo "== Negative 2: a policy that uses an unknown attribute must not validate"
expect_failure "invalid policy" 3 "Nope" \
    cedar validate --schema "$merged" --schema-format json --policies "$fixtures/policies-invalid.cedar"
echo "== Negative 3: a schema without the actions must not validate the generated policies"
jq '.Billing.actions = {}' "$merged" > "$out/merged-without-actions.cedarschema.json"
expect_failure "schema without the actions" 3 "readInvoice" \
    cedar validate --schema "$out/merged-without-actions.cedarschema.json" --schema-format json --policies "$policies"
echo "All Cedar validation checks passed."
