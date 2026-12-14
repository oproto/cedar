---
title: "Getting Started"
category: "getting-started"
order: 1
keywords: ["getting started", "quick start", "schema", "actions", "policies", "build", "test", "status"]
---

[Documentation](../README.md) > Getting Started

# Getting Started

## Status

Oproto.Cedar is **pre-release and the design is in progress**. Nothing is published to NuGet, so there is nothing to install yet. The schema side, actions and policies exist: attributes declare Cedar entity types, actions and policies, and a source generator emits a Cedar JSON schema fragment, a policy manifest and a file of external references at build time. The merge library and the `cedar-merge` tool combine the fragments of several projects, see [Merge Tool](../merge/README.md). See [Design Decisions](../design/README.md) for what is decided and what exists.

## Declare a schema
Reference `Oproto.Cedar`, which ships the source generator as an analyzer and the build task that writes the output files. The package import wires the task. Until a package is published, `examples/Oproto.Cedar.Examples/Oproto.Cedar.Examples.csproj` shows the in-repo wiring: project references to `Oproto.Cedar`, `Oproto.Cedar.SourceGenerator` (with `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`) and `Oproto.Cedar.Build`, plus an import of `Oproto.Cedar/build/Oproto.Cedar.targets`.

Declare the Cedar namespace once, then mark entities and the properties to export:

```csharp
using Oproto.Cedar;
using Billing.Cedar.Generated;

[assembly: CedarNamespace("Billing")]

[CedarEntity(MemberOf = "Identity::Tenant")]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute] public string? Notes { get; set; }
}

Console.WriteLine(CedarFragment.SchemaJson);
```

The build generates `CedarFragment` in the namespace `<AssemblyName>.Cedar.Generated`. The examples in this documentation assume an assembly named `Billing`, so the namespace is `Billing.Cedar.Generated`. Set the MSBuild property `CedarGeneratedNamespace` to choose another one, see [Generated classes](../schema/README.md#generated-classes). Its `SchemaJson` is a Cedar JSON schema with `Billing::Invoice`, a member of `Identity::Tenant`. `Notes` is optional because it is nullable. `Identity::Tenant` is a reference only: another project defines it. See [Cedar Schema](../schema/README.md) for the output files and the other attributes.

## Add an action and a policy

An action is a constant that carries `[CedarAction]` in a type that carries `[CedarActions]`. A policy is a member that carries `[CedarPolicy]`, either raw Cedar text or a typed expression:

```csharp
using Oproto.Cedar;
using Billing.Cedar.Generated;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef { }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public bool Locked { get; set; }
}

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy UsersReadOpenInvoices => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => !r.Locked);
}

Console.WriteLine(CedarFragment.PoliciesJson);
```

The schema now has the action `readInvoice`, and `CedarFragment.PoliciesJson` has the policy as Cedar text. See [Actions and Policies](../policies/README.md).

## See the whole flow

Build the example and read the files that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar`:

```bash
dotnet build examples/Oproto.Cedar.Examples
ls examples/Oproto.Cedar.Examples/bin/cedar
cat examples/Oproto.Cedar.Examples/bin/cedar/Oproto.Cedar.Examples.cedarpolicies.json
```

The folder holds the schema, the external references and the policy manifest. `dotnet run --project examples/Oproto.Cedar.Examples` prints the schema.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). `Oproto.Cedar` and `Oproto.Cedar.Merge` also target `net8.0`, so a project on .NET 8 can use them. `net8.0` is transitional: it is removed when .NET 8 is no longer supported in AWS Lambda. To run the tests for `net8.0` as well, install the .NET 8 runtime (`dotnet --list-runtimes` shows what is installed).

```bash
git clone https://github.com/oproto/cedar.git
cd cedar
dotnet restore
dotnet build
```

To produce the NuGet packages locally, build in Release first, because the packable projects use `GeneratePackageOnBuild`. This produces `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool`. The projects `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholders and are not packed:

```bash
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

## Run the tests

```bash
dotnet test
```

Each library project has a `<Project>.UnitTests` project. Documentation validation has its own tests:

```bash
dotnet test tools/docs-validate.Tests -c Release
```

## Next steps
- [Cedar Schema](../schema/README.md)
- [Declaring Entities](../schema/declaring-entities.md)
- [Actions and Policies](../policies/README.md)
- [Merge Tool](../merge/README.md)

- [Roadmap](../ROADMAP.md)
- [Contributing](../../CONTRIBUTING.md)
