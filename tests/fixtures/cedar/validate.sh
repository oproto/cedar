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
mergedManifest="$out/merged.cedarpolicies.json"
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
jq -e '.formatVersion == 1 and .assembly == "Oproto.Cedar.Examples"' "$externals" >/dev/null
jq -e '.formatVersion == 1 and .assembly == "Oproto.Cedar.Examples"' "$manifest" >/dev/null
jq -e 'has("formatVersion") | not' "$schema" >/dev/null
jq -e 'has("assembly") | not' "$schema" >/dev/null
jq -e '.namespace == "Billing"' "$manifest" >/dev/null
jq -e '[.policies[].name] == ["ApproversNeedMfa", "DelegatedRead", "NobodyVoidsPaidInvoices", "TenantReadsSentInvoices", "finance-can-read-invoices"]' "$manifest" >/dev/null
jq -e '[.policies[] | select(.kind == "template") | .name] == ["DelegatedRead"]' "$manifest" >/dev/null
jq -e 'all(.policies[]; (.statement | contains("@")) | not)' "$manifest" >/dev/null
jq -e 'all(.policies[]; .statement | contains("Billing::Action"))' "$manifest" >/dev/null
echo "== Build the merge tool"
dotnet build "$repo/Oproto.Cedar.Merge.Tool" -c Release -maxcpucount:1 -nologo
merge_tool() {
    dotnet "$repo/Oproto.Cedar.Merge.Tool/bin/Release/net10.0/Oproto.Cedar.Merge.Tool.dll" "$@"
}
# Two sources: the generated files of the example and the hand-written files of the owner of the Identity types.
mkdir -p "$out/fragments/billing" "$out/fragments/identity"
cp "$schema" "$externals" "$manifest" "$out/fragments/billing/"
cp "$fixtures"/identity/* "$out/fragments/identity/"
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

echo "== Positive: the merge tool merges both sources and the generated policies validate against the merged schema"
merge_tool merge --input "$out/fragments" --output-dir "$out" --cedar-validate --cedar-path "$(command -v cedar)"
# The statements of the merged manifest, static and template, are one Cedar policy file.
jq -r '[.policies[].statement] | join("\n\n")' "$mergedManifest" > "$policies"
echo "== Negative 1: the generated source without the Identity source must not merge"
mkdir -p "$out/fragments-billing-only/billing"
cp "$schema" "$externals" "$manifest" "$out/fragments-billing-only/billing/"
expect_failure "unresolved external reference" 1 "Identity::Tenant" \
    merge_tool merge --input "$out/fragments-billing-only" --output-dir "$out/billing-only"
if [ -e "$out/billing-only/merged.cedarschema.json" ]; then
    echo "FAIL (unresolved external reference): the tool wrote a merged schema" >&2
    exit 1
fi
echo "== Negative 2: a policy that uses an unknown attribute must not validate"
expect_failure "invalid policy" 3 "Nope" \
    cedar validate --schema "$merged" --schema-format json --policies "$fixtures/policies-invalid.cedar"
echo "== Negative 3: a schema without the actions must not validate the generated policies"
jq '.Billing.actions = {}' "$merged" > "$out/merged-without-actions.cedarschema.json"
expect_failure "schema without the actions" 3 "readInvoice" \
    cedar validate --schema "$out/merged-without-actions.cedarschema.json" --schema-format json --policies "$policies"
echo "== Probe: the example, the identity fixture and the probe for empty appliesTo arrays merge and validate"
# The probe has actions with an empty principalTypes or resourceTypes array. The merge must keep them and the Cedar CLI must accept them.
# Whether Verified Permissions accepts them is not known: see docs/merge/verify-with-verified-permissions.md.
mkdir -p "$out/fragments-with-probe"
cp -R "$out/fragments/." "$out/fragments-with-probe/"
cp -R "$fixtures/probe-empty-applies-to" "$out/fragments-with-probe/probe"
merge_tool merge --input "$out/fragments-with-probe" --output-dir "$out/with-probe" \
    --put-schema-out "$out/with-probe/put-schema.json" --cedar-validate --cedar-path "$(command -v cedar)"
probe_schema="$out/with-probe/merged.cedarschema.json"
jq -e 'keys == ["Billing", "Identity", "Probe"]' "$probe_schema" >/dev/null
jq -e '.Probe.actions.probeNoPrincipalNoResource.appliesTo == {"principalTypes": [], "resourceTypes": []}' "$probe_schema" >/dev/null
jq -e '.Probe.actions.probeNoResource.appliesTo == {"principalTypes": ["Probe::Subject"], "resourceTypes": []}' "$probe_schema" >/dev/null
jq -e '[.policies[].name] | length == 5' "$out/with-probe/merged.cedarpolicies.json" >/dev/null
jq -e '.cedarJson | fromjson | .Probe.actions | keys == ["probeNoPrincipalNoResource", "probeNoResource"]' "$out/with-probe/put-schema.json" >/dev/null
echo "ok (probe): the merge with the probe succeeded and the Cedar CLI validated the merged result"
echo "All Cedar validation checks passed."
