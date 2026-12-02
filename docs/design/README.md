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
Verified Permissions requires non-empty schema keys, so an empty namespace is not valid for it. Verified Permissions supports multiple namespaces per schema, with a default quota of 100. The value is the library user's choice. A system can use one namespace shared by all projects, or a namespace per service. The library supports both and does not recommend one. The namespace is part of every type name used in policies and in request entity data, so changing it later is a breaking change.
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

A stub can declare a shape: properties on the stub class, marked with the same opt-in attribute as any entity. The properties describe what this repository relies on. They are checked locally, for example when the generator checks a policy, and the merge tool verifies each one against the owner's definition (name, type and whether it is required). A stub with properties is still a reference, not a definition, so it never conflicts with the owner, and different repositories can stub different subsets of the same type.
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
### Type mapping
The target is Cedar 4 only. Verified Permissions disabled the authorization APIs for Cedar 2 policy stores in April 2026.

| .NET | Cedar | Notes |
|---|---|---|
| `string`, `Guid`, `char` | `String` | |
| `Ulid` (`Ulid` or `System.Ulid`) | `String` | Matched by type name, so the generator has no package dependency on a Ulid library. |
| `bool` | `Boolean` | |
| `int`, `long`, `short`, `byte`, `uint` | `Long` | |
| `ulong` | error | It can overflow `Long`. |
| `float`, `double` | error | Cedar has no floating point. |
| `decimal` | `decimal` | Cedar keeps at most 4 fractional digits. The limit is documented, not enforced. |
| `DateTime`, `DateTimeOffset` | `datetime` | Millisecond precision. |
| `DateOnly` | `datetime` | Cedar accepts a date-only `datetime` value. |
| `TimeSpan` | `duration` | |
| `IPAddress` | `ipaddr` | |
| `IEnumerable<T>`, arrays, `HashSet<T>` | `Set<T>` | |
| enum | `String` or `Long` | The representation must be declared. |
| property typed as a `[CedarEntity]` class | `Entity` reference | A reference, not a nested record. |
| nested class | `Record` | Inline, or a named common type when marked as a record type. Both are supported. |

- A nullable property, or a nullable reference type, is an optional attribute (`required: false`). An explicit override is available.
- A property can name its Cedar type explicitly, for custom value objects that are a string or a long in Cedar.

### Target profiles
Rules that depend on the target are grouped in a profile. The first profile is Verified Permissions. The merge tool and the generator check against a profile through one abstraction, so adding a profile (for example plain Cedar) does not require changing the checks themselves.

The Verified Permissions profile reports an error for:
- an empty namespace or empty schema key
- a merged schema above 100,000 bytes
- more than 100 namespaces
- a policy above 10,000 bytes
- more than 40 policy templates
- a policy template whose principal or resource is unconstrained

The size and count limits are configurable, because several of these quotas can be raised on request. The transitive parent limit of 100 depends on runtime data, so only a warning about deep hierarchies is possible.

### Enums need an explicit representation
An enum property must say whether it is represented as a string or a long. A missing choice is a diagnostic.
## Open
- **`decimal` precision.** The current rule accepts `decimal` and documents the 4-digit limit. Whether the lossy case needs an explicit marker is to be confirmed.
- **`TimeOnly`.** Not mapped for now. `duration` since midnight is a possible mapping.
- **`Dictionary<string, T>`.** Unsupported for now. Cedar entity tags are a string-keyed map with one value type, and could back this later.
- **Action hierarchies.** Deferred. Action groups could later be declared on the child with a member-of declaration, as for entities, so nothing decided now blocks them.
- **Policy names and templates.** See the proposal below.

## Proposed: policy names and templates
Not decided. Recorded for the discussion.

- Verified Permissions generates policy IDs on creation, so a later deploy step cannot match a policy in the store to a policy in code unless the code gives it a stable identity.
- Every policy requires an explicit name in code. The name is emitted in the policy manifest. A name collision across repositories is an error, as for types.
- Whether the name is also embedded in the policy text as a Cedar annotation depends on whether Verified Permissions accepts annotations in static policies. This has not been verified. A fallback is carrying the name in the policy description.
- A policy template is emitted as template text with `?principal` and `?resource` placeholders. Creating policies linked to a template at runtime is out of scope. The Verified Permissions default is 40 templates per policy store.
