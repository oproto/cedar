# Oproto.Cedar

Oproto.Cedar lets .NET code be the source of truth for Cedar schema and policies, primarily for Amazon Verified Permissions. Repositories emit partial schema and policy fragments at build time, and a central merge step combines and validates them in CI/CD.

## Status

**Pre-release, design in progress.** The schema side works: attributes declare Cedar entity types, and a source generator, shipped inside this package, emits a Cedar JSON schema fragment at build time. Actions, policies and the merge tool are not implemented.

## Example
```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity(MemberOf = "Identity::Tenant")]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    [CedarAttribute] public decimal Total { get; set; }
}
```

The build generates `Oproto.Cedar.Generated.CedarFragment` with the constants `Namespace`, `SchemaJson` and `ExternalsJson`, and the build task in the package writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json` to `bin/cedar`. See the [schema documentation](https://github.com/oproto/cedar/blob/main/docs/schema/README.md).

## Requirements

- .NET 10

## Links

- [Repository](https://github.com/oproto/cedar)
- [Documentation](https://TODO-cedar-docs-domain.example) (placeholder)
- [Issues](https://github.com/oproto/cedar/issues)
- [License (MIT)](https://github.com/oproto/cedar/blob/main/LICENSE)

---

Built by [Oproto Inc](https://oproto.com)
