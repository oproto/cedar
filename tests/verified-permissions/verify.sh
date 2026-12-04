#!/usr/bin/env bash
# Manual check of the merged Cedar output against the real Amazon Verified Permissions service.
# For the maintainer to run by hand. It is never run in CI. See docs/merge/verify-with-verified-permissions.md.
#
# It creates a temporary policy store (validation mode STRICT, deletion protection disabled), puts the schema,
# creates every static policy and every policy template of the merged manifest, reports each result, and deletes
# the policy store when the script ends, also after a failure or an interrupt.
set -euo pipefail

usage() {
    cat <<'EOF'
Usage: verify.sh [options] <merged-folder>

<merged-folder> is the output folder of `cedar-merge merge`. It must hold
  put-schema.json            written with --put-schema-out <folder>/put-schema.json
  merged.cedarpolicies.json  the merged policy manifest

Options:
  --profile <name>   AWS CLI profile. Without it, AWS_PROFILE or the AWS_ACCESS_KEY_ID variable must be set.
  --region <name>    AWS region. Without it, AWS_REGION or AWS_DEFAULT_REGION must be set.
  --schema <file>    The put-schema file. Default: <merged-folder>/put-schema.json
  --policies <file>  The merged policy manifest. Default: <merged-folder>/merged.cedarpolicies.json
  --yes              Do not ask for confirmation. Without --yes the script asks on the terminal.
  --dry-run          Print the commands that would run. Nothing calls AWS and no confirmation is needed.
  -h, --help         Show this help.

The script creates and deletes a policy store in the account that the credentials belong to. It prints the account id
and the region first and does nothing without confirmation.
EOF
}

die() {
    echo "error: $*" >&2
    exit 2
}

profile=""
region=""
schema_file=""
policies_file=""
assume_yes=0
dry_run=0
folder=""

while [ $# -gt 0 ]; do
    case "$1" in
        --profile) [ $# -ge 2 ] || die "--profile needs a value"; profile="$2"; shift 2 ;;
        --region) [ $# -ge 2 ] || die "--region needs a value"; region="$2"; shift 2 ;;
        --schema) [ $# -ge 2 ] || die "--schema needs a value"; schema_file="$2"; shift 2 ;;
        --policies) [ $# -ge 2 ] || die "--policies needs a value"; policies_file="$2"; shift 2 ;;
        --yes) assume_yes=1; shift ;;
        --dry-run) dry_run=1; shift ;;
        -h|--help) usage; exit 0 ;;
        -*) usage >&2; die "unknown option '$1'" ;;
        *)
            [ -z "$folder" ] || die "more than one folder given"
            folder="$1"
            shift
            ;;
    esac
done

[ -n "$folder" ] || { usage >&2; die "the merged folder is missing"; }
[ -d "$folder" ] || die "'$folder' is not a folder"
[ -n "$schema_file" ] || schema_file="$folder/put-schema.json"
[ -n "$policies_file" ] || policies_file="$folder/merged.cedarpolicies.json"
[ -f "$schema_file" ] || die "the put-schema file '$schema_file' does not exist. Run cedar-merge with --put-schema-out"
[ -f "$policies_file" ] || die "the policy manifest '$policies_file' does not exist"
command -v jq >/dev/null 2>&1 || die "'jq' is not on PATH"
jq -e '.cedarJson | type == "string"' "$schema_file" >/dev/null 2>&1 || die "'$schema_file' has no string member 'cedarJson'"
jq -e '.policies | type == "array"' "$policies_file" >/dev/null 2>&1 || die "'$policies_file' has no 'policies' array"

# The region and the credentials come from the arguments or from the standard variables. The script never reads or prints
# the values of the credentials. The AWS CLI resolves them.
[ -n "$region" ] || region="${AWS_REGION:-${AWS_DEFAULT_REGION:-}}"
[ -n "$region" ] || die "no region. Pass --region or set AWS_REGION"
if [ -z "$profile" ]; then
    profile="${AWS_PROFILE:-}"
fi
if [ -z "$profile" ] && [ -z "${AWS_ACCESS_KEY_ID:+set}" ]; then
    die "no credentials selected. Pass --profile (use 'default' for the default profile) or set AWS_PROFILE"
fi

# --cli-error-format json prints the field list of a ValidationException instead of "<complex value>".
aws_base=(aws --region "$region" --no-cli-pager --output json --cli-error-format json)
if [ -n "$profile" ]; then
    aws_base+=(--profile "$profile")
fi

work="$(mktemp -d)"
store_id=""
store_created=0
failures=0
successes=0

# Runs one AWS CLI call. In a dry run it prints the command and returns 0 without calling AWS.
# Output goes to the variable aws_output, the exit status is the return value.
aws_output=""
aws_call() {
    if [ "$dry_run" -eq 1 ]; then
        printf 'DRY RUN:'
        printf ' %q' "${aws_base[@]}" "$@"
        printf '\n'
        aws_output=""
        return 0
    fi
    local status=0
    aws_output="$("${aws_base[@]}" "$@" 2>&1)" || status=$?
    return "$status"
}

# The service requires a policy name to start with "name/" ("Name must start with 'name/' prefix"). The name that the
# service stores and that a lookup uses is therefore "name/<policy name from the manifest>".
call_with_name() {
    local policy_name="$1"
    shift
    used_name="name/$policy_name"
    aws_call "$@" --name "$used_name"
}
used_name=""

cleanup() {
    local status=$?
    trap - EXIT INT TERM
    if [ "$store_created" -eq 1 ] && [ -n "$store_id" ]; then
        echo "== Delete the policy store $store_id"
        if aws_call verifiedpermissions delete-policy-store --policy-store-id "$store_id"; then
            echo "deleted policy store $store_id"
        else
            echo "ERROR: the policy store $store_id was NOT deleted: $aws_output" >&2
            echo "Delete it by hand: aws --region $region verifiedpermissions delete-policy-store --policy-store-id $store_id" >&2
            status=1
        fi
    fi
    rm -rf "$work"
    exit "$status"
}
trap cleanup EXIT
trap 'echo "interrupted" >&2; exit 130' INT TERM

echo "== Target"
echo "region:   $region"
echo "profile:  ${profile:-(credentials from the environment)}"
echo "schema:   $schema_file ($(jq -r '.cedarJson' "$schema_file" | wc -c | tr -d ' ') bytes in the cedarJson string)"
echo "policies: $policies_file ($(jq '[.policies[] | select(.kind == "static")] | length' "$policies_file") static, $(jq '[.policies[] | select(.kind == "template")] | length' "$policies_file") template)"
if [ "$dry_run" -eq 1 ]; then
    echo "account:  (dry run: not looked up)"
    echo "mode:     DRY RUN. No AWS call is made."
else
    aws --version
    account=""
    if ! account="$("${aws_base[@]}" sts get-caller-identity --query Account --output text 2>&1)"; then
        die "cannot get the account id: $account"
    fi
    echo "account:  $account"
    echo "This creates a temporary policy store in this account and deletes it at the end."
    if [ "$assume_yes" -ne 1 ]; then
        if [ ! -t 0 ]; then
            die "no terminal to ask on. Pass --yes to confirm"
        fi
        read -r -p "Type 'yes' to continue: " answer
        if [ "$answer" != "yes" ]; then
            die "not confirmed, nothing was done"
        fi
    fi
fi

echo "== Create the policy store (validation STRICT, deletion protection disabled)"
description="oproto-cedar-verify-$(date -u +%Y%m%dT%H%M%SZ)"
if [ "$dry_run" -eq 1 ]; then
    store_id="<policy-store-id>"
fi
# The store may exist even when this call is interrupted before it returns its id. Look for the description in the console.
if aws_call verifiedpermissions create-policy-store \
        --validation-settings mode=STRICT \
        --deletion-protection DISABLED \
        --description "$description"; then
    if [ "$dry_run" -ne 1 ]; then
        store_id="$(jq -r '.policyStoreId' <<<"$aws_output")"
    fi
    store_created=1
    echo "policy store $store_id ($description)"
else
    echo "FAIL create-policy-store: $aws_output" >&2
    exit 1
fi

echo "== Put the schema"
if aws_call verifiedpermissions put-schema --policy-store-id "$store_id" --definition "file://$schema_file"; then
    echo "ok put-schema"
    if [ "$dry_run" -ne 1 ]; then
        jq -c '{namespaces, createdDate}' <<<"$aws_output" || true
    fi
else
    echo "FAIL put-schema: $aws_output" >&2
    echo "The policies are not created, because STRICT validation needs the schema."
    exit 1
fi

echo "== Create the policies"
count="$(jq '.policies | length' "$policies_file")"
index=0
duplicate_checked=0
while [ "$index" -lt "$count" ]; do
    name="$(jq -r ".policies[$index].name" "$policies_file")"
    kind="$(jq -r ".policies[$index].kind" "$policies_file")"
    # A policy description is at most 150 characters. It carries the name, so the policy can be found in the store.
    desc="$(jq -r ".policies[$index] | if .description then .name + \": \" + .description else .name end | .[0:150]" "$policies_file")"
    statement_file="$work/policy-$index.cedar"
    jq -j ".policies[$index].statement" "$policies_file" > "$statement_file"
    if [ "$dry_run" -eq 1 ]; then
        echo "-- statement of $name (the file below is deleted when the script ends):"
        sed 's/^/     /' "$statement_file"
        echo
    fi
    case "$kind" in
        static)
            definition_file="$work/policy-$index.json"
            jq -n --arg d "$desc" --rawfile s "$statement_file" '{static: {description: $d, statement: $s}}' > "$definition_file"
            echo "-- $name (static)"
            if call_with_name "$name" verifiedpermissions create-policy --policy-store-id "$store_id" --definition "file://$definition_file"; then
                echo "ok   $name"
                successes=$((successes + 1))
                # The name is meant to identify the policy in the store. Look it up by name, with the prefix "name/".
                if aws_call verifiedpermissions get-policy --policy-store-id "$store_id" --policy-id "$used_name"; then
                    echo "ok   lookup by name of $name"
                else
                    echo "FAIL lookup by name of $name: $aws_output" >&2
                    failures=$((failures + 1))
                fi
                # A second policy with the same name must be rejected. Check it once, with the first static policy.
                if [ "$duplicate_checked" -eq 0 ]; then
                    duplicate_checked=1
                    if aws_call verifiedpermissions create-policy --policy-store-id "$store_id" --name "$used_name" --definition "file://$definition_file"; then
                        if [ "$dry_run" -eq 1 ]; then
                            echo "DRY RUN: a second policy named $name must be rejected with a ConflictException"
                        else
                            echo "FAIL duplicate name $name: the service created a second policy with the same name" >&2
                            failures=$((failures + 1))
                        fi
                    else
                        echo "ok   duplicate name rejected: $aws_output"
                    fi
                fi
            else
                echo "FAIL $name: $aws_output" >&2
                failures=$((failures + 1))
            fi
            ;;
        template)
            echo "-- $name (template)"
            if call_with_name "$name" verifiedpermissions create-policy-template --policy-store-id "$store_id" \
                    --description "$desc" --statement "file://$statement_file"; then
                echo "ok   $name"
                successes=$((successes + 1))
                if aws_call verifiedpermissions get-policy-template --policy-store-id "$store_id" --policy-template-id "$used_name"; then
                    echo "ok   lookup by name of template $name"
                else
                    echo "FAIL lookup by name of template $name: $aws_output" >&2
                    failures=$((failures + 1))
                fi
            else
                echo "FAIL $name: $aws_output" >&2
                failures=$((failures + 1))
            fi
            ;;
        *)
            echo "FAIL $name: unknown kind '$kind'" >&2
            failures=$((failures + 1))
            ;;
    esac
    index=$((index + 1))
done

echo "== Result"
if [ "$dry_run" -eq 1 ]; then
    echo "dry run: $count policies would be created"
else
    echo "policies created: $successes of $count, failed: $failures"
fi
if [ "$failures" -gt 0 ]; then
    exit 1
fi
if [ "$dry_run" -eq 1 ]; then
    echo "Dry run finished. Nothing was sent to AWS."
else
    echo "All checks passed. The policy store is deleted next."
fi
