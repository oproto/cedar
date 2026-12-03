---
title: "Getting Started"
category: "getting-started"
order: 1
keywords: ["getting started", "quick start", "schema", "build", "test", "status"]
---

[Documentation](../README.md) > Getting Started

# Getting Started

## Status

Oproto.Cedar is **pre-release and the design is in progress**. Nothing is published to NuGet, so there is nothing to install yet. The schema side exists: attributes declare Cedar entity types, and a source generator emits a Cedar JSON schema fragment at build time. Actions, policies and the merge tool are not implemented. See [Design Decisions](../design/README.md) for what is decided and what exists.

## Declare a schema
Reference `Oproto.Cedar`, which ships the source generator as an analyzer and the build task that writes the output files. The package import wires the task. Until a package is published, `examples/Oproto.Cedar.Examples/Oproto.Cedar.Examples.csproj` shows the in-repo wiring: project references to `Oproto.Cedar`, `Oproto.Cedar.SourceGenerator` (with `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`) and `Oproto.Cedar.Build`, plus an import of `Oproto.Cedar/build/Oproto.Cedar.targets`.

Declare the Cedar namespace once, then mark entities and the properties to export:

```csharp
using Oproto.Cedar;
using Oproto.Cedar.Generated;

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

The build generates `CedarFragment`. Its `SchemaJson` is a Cedar JSON schema with `Billing::Invoice`, a member of `Identity::Tenant`. `Notes` is optional because it is nullable. `Identity::Tenant` is a reference only: another project defines it. See [Cedar Schema](../schema/README.md) for the output files and the other attributes.

To see the whole flow, build the example and read the files that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar`:

```bash
dotnet build examples/Oproto.Cedar.Examples
cat examples/Oproto.Cedar.Examples/bin/cedar/Oproto.Cedar.Examples.cedarschema.json
```

`dotnet run --project examples/Oproto.Cedar.Examples` prints the same schema.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/oproto/cedar.git
cd cedar
dotnet restore
dotnet build
```

To produce the NuGet packages locally, build in Release first, because the packable projects use `GeneratePackageOnBuild`:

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

- [Roadmap](../ROADMAP.md)
- [Contributing](../../CONTRIBUTING.md)
