# Oproto.Cedar

[![Build](https://github.com/oproto/cedar/actions/workflows/build.yml/badge.svg)](https://github.com/oproto/cedar/actions/workflows/build.yml)
[![Tests](https://github.com/oproto/cedar/actions/workflows/test.yml/badge.svg)](https://github.com/oproto/cedar/actions/workflows/test.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Sponsor](https://img.shields.io/badge/Sponsor-❤-ea4aaa)](https://github.com/sponsors/dguisinger)
[![NuGet](https://img.shields.io/nuget/vpre/Oproto.Cedar.svg?label=Cedar)](https://www.nuget.org/packages/Oproto.Cedar/)
[![NuGet](https://img.shields.io/nuget/vpre/Oproto.Cedar.Merge.svg?label=Merge)](https://www.nuget.org/packages/Oproto.Cedar.Merge/)
[![NuGet](https://img.shields.io/nuget/vpre/Oproto.Cedar.Merge.Tool.svg?label=Merge.Tool)](https://www.nuget.org/packages/Oproto.Cedar.Merge.Tool/)

**Define your Cedar schema and policies in C#, next to the code that depends on them.** Oproto.Cedar is a source generator and merge tool that turns annotated .NET types into the [Cedar](https://www.cedarpolicy.com/) schema and policies that Amazon Verified Permissions needs, at build time.

## The Problem

Amazon Verified Permissions needs a schema (the entity types, their attributes and the actions) and a set of policies. Today those usually live somewhere else: a JSON file, the console, or infrastructure code. Nothing ties them to the C# that builds the authorization requests.

- **They drift.** Rename a property or change a type in your code, and the schema and policies still describe the old shape. You find out when a request is denied, or never.
- **Nobody owns the whole schema.** In a system of several services, one policy store holds one schema, but each service owns some of the types in it. Editing one shared file by hand puts every team in the same place and makes ownership unclear.
- **Cedar JSON is verbose.** A hand-written schema is long, and it repeats facts your code already states.

Oproto.Cedar makes the code the source of truth. Each repository declares the entities, actions and policies it uses, and the build writes the fragments. A merge tool combines the fragments of all repositories into one schema and one policy set, and checks that every reference resolves and that the result fits Verified Permissions limits.

## How It Works

1. **Declare** entities, actions and policies in C# with attributes. Only what you mark is exported.
2. **Build.** A source generator emits a Cedar schema fragment, a policy manifest and a list of references to types other repositories define. An MSBuild task writes them to `bin/cedar`. The generator needs no reflection, so it works with Native AOT and AWS Lambda.
3. **Merge.** In CI/CD, the `cedar-merge` tool reads the fragments of all repositories, combines them and validates the result. It can also run the real Cedar CLI over the merged output.

Oproto.Cedar exports and merges. It does not deploy or push anything to Verified Permissions. The merged files are ready for `aws verifiedpermissions put-schema` and `create-policy`.

## Quick Start

Declare what this repository knows about. `Invoice` is yours. `Identity::User` belongs to another team, so you reference it with a stub, which adds no definition to your schema:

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

The build writes this schema fragment:

```json
{
  "Billing": {
    "entityTypes": {
      "Invoice": {
        "shape": {
          "type": "Record",
          "attributes": {
            "Status": { "type": "String" },
            "Total": { "type": "Extension", "name": "decimal" }
          }
        }
      }
    },
    "actions": {
      "readInvoice": {
        "appliesTo": {
          "principalTypes": [ "Identity::User" ],
          "resourceTypes": [ "Billing::Invoice" ]
        }
      }
    }
  }
}
```

and this policy, in a manifest next to it:

```cedar
permit (
    principal is Identity::User,
    action == Billing::Action::"readInvoice",
    resource is Billing::Invoice
)
when { principal.Department == "finance" && resource.Status != "Paid" };
```

The action also gets a constant you can use in code, so the string `"readInvoice"` lives in one place. If you rename `Status` and forget the policy, the build fails instead of the request.

If you prefer to write Cedar yourself, a policy can be raw Cedar text in a `const string`. Both forms go through the same manifest.

### Merge the fragments of several repositories

Each repository uploads its `bin/cedar` files. A central pipeline puts them in one folder, one subfolder per repository, and merges:

```bash
cedar-merge merge --input fragments --output-dir merged --cedar-validate
```

```text
Merge succeeded: sources 2, namespaces 2, entity types 4, common types 3, actions 3, policies 5, warnings 0.
```

The tool resolves `Identity::User` against the repository that defines it, checks that the attributes you declared match, rejects two repositories that define the same type differently (naming both), and enforces the Verified Permissions limits. On any error it writes only a report and exits non-zero. See [Merge Tool](docs/merge/README.md).

## Key Features

- 🧩 **Code as the source of truth**: entities, actions and policies are declared in C# and exported at build time.
- ✍️ **Opt-in exports**: only properties you mark leave your code.
- 🔗 **Cross-repository references**: stubs name types that another repository owns, and the merge tool checks them.
- 🎯 **Typed policies**: write a policy as a C# expression, checked against your schema types, or as raw Cedar text.
- ♻️ **Shared context**: base classes, including ones from a shared library, flatten into action contexts.
- 🧪 **Validated output**: CI runs the generated schema and policies through the real Cedar CLI.
- ⚡ **AOT compatible**: no reflection at build or run time, for AWS Lambda and Native AOT. CI publishes a sample that uses `Oproto.Cedar` and `Oproto.Cedar.Merge` with `PublishAot` and runs it (Linux). The `cedar-merge` command is a regular .NET tool and is not covered.
- 🛡️ **Verified Permissions profile**: size and count limits are checked when you merge.

## Status

**Pre-release, design in progress. Nothing is published to NuGet yet.**

The schema side, actions, policies and the merge tool work and are tested. The schema and policies are validated with the Cedar CLI in CI. The merged output of the example project was accepted by Amazon Verified Permissions in one manual run (schema, four policies and a template), but that is not part of CI. See [Design Decisions](docs/design/README.md) for what is decided and what is proposed, and the [roadmap](docs/ROADMAP.md) for deferred work.

## Related Projects

- [Oproto.FluentDynamoDb](https://fluentdynamodb.dev): a type-safe, AOT-compatible fluent API for DynamoDB. Oproto.Cedar follows its documentation and validation conventions.
- [Oproto.Lambda.OpenApi](https://lambdaopenapi.dev): generates OpenAPI specifications from Lambda functions. Oproto.Cedar has the same source-generator-plus-merge shape, but describes authorization, not API entry points.

## Projects

`Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholders. They have no design and no implementation, they stay in the solution with their test projects, and they are not packed or published. See the [roadmap](docs/ROADMAP.md).

| Project | Packaged | Description |
|---------|----------|-------------|
| `Oproto.Cedar` | Yes | Core library with the attributes that declare Cedar schema, actions and policies (`CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarRecord`, `CedarExternal`, `CedarActions`, `CedarAction`, `CedarPolicy`) and the `Policy` builder for typed policies. |
| `Oproto.Cedar.SourceGenerator` | Inside `Oproto.Cedar` | Roslyn incremental source generator that emits the Cedar schema fragment, the external references, the action constants and the policy manifest at build time, and reports `CEDAR001` to `CEDAR013`. |
| `Oproto.Cedar.Build` | Inside `Oproto.Cedar` | MSBuild task that writes `<AssemblyName>.cedarschema.json`, `<AssemblyName>.cedarexternals.json` and, when the project has policies, `<AssemblyName>.cedarpolicies.json` to `bin/cedar` after every build. |
| `Oproto.Cedar.Merge` | Yes | Library that merges the fragments of several projects into one schema and one policy manifest, resolves references between them and checks a target profile (Verified Permissions limits). See [Merge Tool](docs/merge/README.md). |
| `Oproto.Cedar.Merge.Tool` | Yes | The `cedar-merge` command-line tool around the merge library: folder or config input, report, put-schema file, optional `cedar validate`. |
| `Oproto.Cedar.Merge.Cdk` | No | Placeholder for an AWS CDK construct that runs the merge in AWS. Not implemented and not published. |
| `Oproto.Cedar.Merge.Lambda` | No | Placeholder for a Lambda function that runs the merge. Not implemented and not published. |

## Getting Started

Nothing is installable yet. See [Getting Started](docs/getting-started/README.md) for a first declaration. The libraries target .NET 10 and, for services that still run on .NET 8, `net8.0`. `net8.0` is transitional and will be removed when .NET 8 is no longer supported in AWS Lambda. To build from source you need the [.NET 10 SDK](https://dotnet.microsoft.com/download), and the .NET 8 runtime to run the `net8.0` tests:

```bash
git clone https://github.com/oproto/cedar.git
cd cedar
dotnet restore
dotnet build
dotnet test
```

To produce the NuGet packages locally, build in Release first, then pack:

```bash
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

See [Getting Started](docs/getting-started/README.md) for details.

## Documentation Guide

- [Documentation hub](docs/README.md)
- [Getting Started](docs/getting-started/README.md): status, a first schema declaration, building from source and running the tests
- [Cedar Schema](docs/schema/README.md): declaring entities, type mapping, external references and diagnostics
- [Actions and Policies](docs/policies/README.md): declaring actions, raw and typed policies, templates and the policy manifest
- [Design Decisions](docs/design/README.md): what is decided, implemented and proposed
- [Roadmap](docs/ROADMAP.md): ideas and deferred work
- [Index](docs/INDEX.md)
- [Contributing](CONTRIBUTING.md)

Documentation site: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example) (placeholder).

## About

**Oproto.Cedar** is developed and maintained by [Oproto Inc](https://oproto.com), 
a company building modern SaaS solutions for small business finance and accounting.

### Links
- 🏢 **Company**: [oproto.com](https://oproto.com)
- 👨‍💻 **Developer Portal**: [oproto.io](https://oproto.io)
- 📚 **Documentation**: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example)

### Maintainer
- **Dan Guisinger** - [danguisinger.com](https://danguisinger.com)

## ❤ Support the Project

Oproto maintains this library as part of a broader open-source ecosystem for building AWS-native .NET applications. If it saves you time, please consider supporting ongoing development.

**👉 [GitHub Sponsors](https://github.com/sponsors/dguisinger)**: recurring support for long-term development.

**👉 [Buy Me a Coffee](https://buymeacoffee.com/danguisinger)**: a simple, one-time "thanks."

## Community & Support

- **Issues:** [GitHub Issues](https://github.com/oproto/cedar/issues)
- **Discussions:** [GitHub Discussions](https://github.com/oproto/cedar/discussions)
- **License:** [MIT License](LICENSE)

## Contributing

Contributions are welcome. Please see the [contributing guidelines](CONTRIBUTING.md).

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.
