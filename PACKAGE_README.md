# Oproto.Cedar

**Define your Cedar schema and policies in C#, next to the code that depends on them.** Oproto.Cedar is a source generator and merge tool that turns annotated .NET types into the [Cedar](https://www.cedarpolicy.com/) schema and policies that Amazon Verified Permissions needs, at build time.

## The problem

Amazon Verified Permissions needs a schema (entity types, attributes and actions) and a set of policies. They usually live somewhere else: a JSON file, the console or infrastructure code. Nothing ties them to the C# that builds the authorization requests.

- **They drift.** Rename a property in your code and the schema and policies still describe the old shape.
- **Nobody owns the whole schema.** In a system of several services, one policy store holds one schema, but each service owns some of its types.
- **Cedar JSON is verbose.** A hand-written schema repeats facts your code already states.

With Oproto.Cedar, each repository declares the entities, actions and policies it uses. The build writes them as fragments, and a merge tool combines the fragments of all repositories into one schema and one policy set, checking that every reference resolves and that the result fits Verified Permissions limits.

## Packages

| Package | Use it for |
|---------|------------|
| `Oproto.Cedar` | The attributes, the typed policy builder, the source generator and the build task. Reference it from every project that declares schema or policies. |
| `Oproto.Cedar.Merge` | The merge library, for a CI program that merges fragments in code. |
| `Oproto.Cedar.Merge.Tool` | The `cedar-merge` command-line tool, for a CI step that merges fragments from a folder. |

```bash
dotnet add package Oproto.Cedar --prerelease
dotnet tool install --global Oproto.Cedar.Merge.Tool --prerelease
```

## Quick start

`Invoice` is yours. `Identity::User` belongs to another team, so you reference it with a stub, which adds no definition to your schema:

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

// Defined by another repository. Only a reference is emitted here.
[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute] public InvoiceStatus Status { get; set; }
    public string CustomerTaxId { get; set; } = "";   // not marked, so it is never exported
}

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    // A typed policy. The generator turns the expression into Cedar text and checks it against your types.
    [CedarPolicy]
    public static Policy FinanceReadsUnpaidInvoices => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => p.Department == "finance" && r.Status != InvoiceStatus.Paid);
}
```

The build writes `<AssemblyName>.cedarschema.json`, `<AssemblyName>.cedarexternals.json` and `<AssemblyName>.cedarpolicies.json` to `bin/cedar`. The policy in the manifest is:

```cedar
permit (
    principal is Identity::User,
    action == Billing::Action::"readInvoice",
    resource is Billing::Invoice
)
when { principal.Department == "finance" && resource.Status != "Paid" };
```

A policy can also be raw Cedar text in a `const string`. Both forms go through the same manifest.

## Merge the fragments of several repositories

Each repository uploads its `bin/cedar` files. A pipeline puts them in one folder, one subfolder per repository, and merges:

```bash
cedar-merge merge --input fragments --output-dir merged --cedar-validate
```

The tool resolves `Identity::User` against the repository that defines it, checks that the attributes you declared match, rejects two repositories that define the same type differently (naming both), and enforces the Verified Permissions limits. On any error it writes only a report and exits non-zero. `--cedar-validate` also runs the [Cedar CLI](https://github.com/cedar-policy/cedar) on the result.

## Status

**Pre-release.** The schema side, actions, policies and the merge tool work and are tested. The merged output of the example project was accepted by Amazon Verified Permissions in manual runs, but that check is not part of CI. Attribute names, diagnostic IDs and file formats may still change before 1.0. A Native AOT smoke test covers `Oproto.Cedar` and `Oproto.Cedar.Merge`. The `cedar-merge` tool is a regular .NET tool.

Oproto.Cedar exports and merges. It does not deploy anything to Verified Permissions.

## Requirements

- .NET 8 or .NET 10. The libraries and the `cedar-merge` tool target `net8.0` and `net10.0`.
- `net8.0` is transitional. It is there for services that still run on .NET 8, and it will be removed when .NET 8 is no longer supported in AWS Lambda. Plan the move to .NET 10.
- The source generator works with the C# 12 of the .NET 8 SDK.

## Links

- [Repository and full documentation](https://github.com/oproto/cedar)
- [Schema documentation](https://github.com/oproto/cedar/blob/main/docs/schema/README.md)
- [Actions and policies documentation](https://github.com/oproto/cedar/blob/main/docs/policies/README.md)
- [Merge tool documentation](https://github.com/oproto/cedar/blob/main/docs/merge/README.md)
- [Issues](https://github.com/oproto/cedar/issues)
- [License (MIT)](https://github.com/oproto/cedar/blob/main/LICENSE)

---

Built by [Oproto Inc](https://oproto.com)
