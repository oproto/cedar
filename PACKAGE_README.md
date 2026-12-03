# Oproto.Cedar

Oproto.Cedar lets .NET code be the source of truth for Cedar schema and policies, primarily for Amazon Verified Permissions. Repositories emit partial schema and policy fragments at build time, and a central merge step combines and validates them in CI/CD.

## Status

**Pre-release, design in progress.** The schema side, actions and policies work: attributes declare Cedar entity types, actions and policies, and a source generator, shipped inside this package, emits a Cedar JSON schema fragment and a policy manifest at build time. The `Oproto.Cedar.Merge` library and the `cedar-merge` tool (separate packages) merge the fragments of several projects and check the result against the Verified Permissions limits. Nothing is published to NuGet yet.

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

The build generates `Oproto.Cedar.Generated.CedarFragment` with the constants `Namespace`, `SchemaJson` and `ExternalsJson` (and `PoliciesJson` when the project has policies), and the build task in the package writes `<AssemblyName>.cedarschema.json`, `<AssemblyName>.cedarexternals.json` and `<AssemblyName>.cedarpolicies.json` to `bin/cedar`. Actions are constants marked `[CedarAction]` in a `[CedarActions]` type, and policies are members marked `[CedarPolicy]`, as raw Cedar text or a typed expression. See the [schema documentation](https://github.com/oproto/cedar/blob/main/docs/schema/README.md) and the [actions and policies documentation](https://github.com/oproto/cedar/blob/main/docs/policies/README.md).

## Requirements

- .NET 10

## Links

- [Repository](https://github.com/oproto/cedar)
- [Documentation](https://TODO-cedar-docs-domain.example) (placeholder)
- [Issues](https://github.com/oproto/cedar/issues)
- [License (MIT)](https://github.com/oproto/cedar/blob/main/LICENSE)

---

Built by [Oproto Inc](https://oproto.com)
