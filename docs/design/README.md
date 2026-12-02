---
title: "Design Decisions"
category: "reference"
order: 80
keywords: ["design", "decisions", "schema", "namespace", "memberOf", "external references", "merge"]
---
[Documentation](../README.md) > Design Decisions
# Design Decisions
Working record of the design discussion. Nothing here is implemented. Names in the sketches are illustrative and may change.
## Context
Several repositories each emit partial Cedar schema fragments and policy bundles at build time through a source generator. A merge tool in CI/CD combines the fragments from all repositories and validates the result. The primary target is Amazon Verified Permissions.
## Decided
### Schema entities are declared with attributes, opt-in per property
A class is a Cedar entity when it carries an entity attribute. Only properties marked with an attribute attribute are exported. A class can be a domain model or a separate schema class. A separate schema class can optionally link to a model, so the generator can check at compile time that the linked properties still exist with the same types.
```csharp skip
[CedarEntity(MemberOf = typeof(Tenant))]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; }
    public string CustomerTaxId { get; set; }   // not marked, not exported
}
```
### `memberOf` is declared on the child only
This matches Cedar's `memberOfTypes`. A parent type knows nothing about its children. The parent type does not have to exist as a C# type in the project.
### The namespace must be declared explicitly
Each project declares its Cedar namespace with an assembly-level attribute. The generator reports an error when a project declares Cedar types and no namespace. It does not fall back to the C# namespace or to an empty namespace.
Verified Permissions requires non-empty schema keys, so an empty namespace is not valid for it. Verified Permissions supports multiple namespaces per schema, with a default quota of 100. A project can use one app-wide namespace or a namespace per service. The namespace is part of every type name used in policies and in request entity data, so changing it later is a breaking change.
### References to types defined elsewhere
Three forms are supported:
- A **type reference** to a local entity or to an external stub class.
- An **external stub**, an empty marker class that names a type defined in another project. The generator emits a reference, not a definition. The merge tool checks that exactly one fragment defines the type.
- A **string** with the fully qualified name, as an escape hatch.
```csharp skip
[CedarExternal("MyApp::Tenant")]
public sealed class TenantRef;

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice { }
```
The same forms apply to entity-valued attributes and to the principal and resource types of an action.
### Referenced libraries are references only
A stub emits a reference, never a definition. A library made only of stubs contributes nothing to the output schema.
A project can also reference a library that contains real definitions, for example a shared library that depends on the project where `Tenant` is defined. The source generator can read the Cedar attributes in referenced assemblies, so the project sees the real definition. The rule is the same as for stubs: the referencing project reads those types for local validation and emits only references to them. The definition belongs to the build of the project that owns it. Because the real definition is visible, a stub does not need to declare a shape for such a type.
A project does not re-emit definitions it does not own. Two alternatives were considered and dropped until there is a use case: re-emitting every visible definition, and shipping a fragment inside a library's package for transitive collection.

### Actions are declared flexibly, and every action gets a constant
The declaration style is not fixed (for example a static class of constants, an enum or an attribute). Whatever the style, the generator emits a constant for each action so code can reference it.
### Policies are available as raw Cedar text and as a typed form
Raw text is the escape hatch. The typed form is translated to Cedar text by the source generator at compile time, from the syntax tree and semantic model of restricted lambda or builder expressions. Dynamic expressions would use raw text.
### Output
- Schema fragments use the Cedar JSON schema format, which Verified Permissions accepts natively as `cedarJson`.
- Policies are Cedar text statements, bundled in one JSON manifest with IDs and descriptions.
- The human-readable `.cedarschema` form can be derived later with the Cedar CLI.
### Merge rules
- The same type defined identically in two fragments is allowed and de-duplicated.
- The same type defined differently is an error that names both source repositories.
- There is no silent union.
### Enums need an explicit representation
An enum property must say whether it is represented as a string or a long. A missing choice is a diagnostic.
## Open
- **External stub shape.** A stub carries a name only for now. Properties on a stub, marked with the attribute attribute, would act as the shape this repository relies on. They would be checked locally and verified against the owner's definition at merge time. A stub with properties is a reference, not a definition, so it does not conflict with the owner. Not yet decided whether to support this.
- **Type mapping.** How .NET types map to Cedar types, including extension types, and which Verified Permissions limits the library enforces or only warns about.
- **Namespace strategy.** One app-wide namespace or one per service. The attribute supports either.
- **Action hierarchies.** Whether action groups are needed.
- **Policy templates and stable policy IDs.**
