---
title: "Type Mapping"
category: "schema"
order: 12
keywords: ["type mapping", "Long", "decimal", "datetime", "Ulid", "Set", "CedarType", "CedarPresence"]
---
[Documentation](../README.md) > [Cedar Schema](README.md) > Type Mapping
# Type Mapping
The target is Cedar 4. The generator maps the type of each `[CedarAttribute]` property with this table and nothing else. A type that is not in the table is [CEDAR002](diagnostics.md#cedar002), unless the attribute sets `Type`.

| .NET | Cedar | Notes |
|---|---|---|
| `string`, `Guid`, `char` | `String` | |
| `Ulid` | `String` | Matched by type name (`Ulid` or `System.Ulid`), so the generator needs no Ulid package. |
| `bool` | `Boolean` | |
| `int`, `long`, `short`, `byte`, `uint` | `Long` | |
| `ulong` | error | It can overflow `Long`. |
| `float`, `double` | error | Cedar has no floating point type. |
| `decimal` | `decimal` | Cedar keeps at most 4 fractional digits. The limit is documented, not enforced. |
| `DateTime`, `DateTimeOffset` | `datetime` | Millisecond precision. |
| `DateOnly` | `datetime` | Cedar accepts a date-only `datetime` value. |
| `TimeSpan` | `duration` | |
| `System.Net.IPAddress` | `ipaddr` | |
| arrays, `List<T>`, `HashSet<T>`, any `IEnumerable<T>` | `Set<T>` | `string` is not a collection. |
| enum | `String` or `Long` | Needs `[CedarEnum]`, see [Declaring Entities](declaring-entities.md#enums). |
| a `[CedarEntity]` or `[CedarExternal]` class | `Entity` reference | A reference, not a nested record. |
| a `[CedarRecord]` class | common type reference | `{"type": "Billing::BillingAddress"}` |
| any other class or struct of this project | inline `Record` | Its `[CedarAttribute]` properties. A type with none reports [CEDAR007](diagnostics.md#cedar007). |

These are not mapped and report [CEDAR002](diagnostics.md#cedar002): `sbyte`, `ushort`, `nint`, `object`, `TimeOnly`, dictionaries (`Dictionary<,>` and anything that implements `IDictionary<,>` or `IReadOnlyDictionary<,>`) and classes of other assemblies.

## Example
```csharp
using System.Net;
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Payment
{
    [CedarAttribute] public Ulid Id { get; set; }                  // String
    [CedarAttribute] public decimal Amount { get; set; }           // decimal
    [CedarAttribute] public bool Settled { get; set; }             // Boolean
    [CedarAttribute] public int Attempts { get; set; }             // Long
    [CedarAttribute] public DateOnly BookingDate { get; set; }     // datetime
    [CedarAttribute] public TimeSpan Timeout { get; set; }         // duration
    [CedarAttribute] public IPAddress? SourceAddress { get; set; } // ipaddr, optional
    [CedarAttribute] public List<string> Labels { get; set; } = new();   // Set<String>
}
```

## Nullable and optional
`Nullable<T>` and a nullable reference type make the attribute optional (`"required": false`). `Presence` overrides this.

- The element of a set is not checked for nullability: `List<int?>` is `Set<Long>`.
- A type that implements `IEnumerable<T>` for more than one `T` is [CEDAR002](diagnostics.md#cedar002).

## Overrides
`Type` replaces the whole inferred type. Use it for a value object that is a string or a long in Cedar. It also skips the unsupported-type error.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public readonly record struct CustomerNumber(string Value);

[CedarEntity]
public class Customer
{
    [CedarAttribute(Type = CedarType.String)] public CustomerNumber Number { get; set; }
    [CedarAttribute(Presence = CedarPresence.Optional)] public int Score { get; set; }
}
```

`CedarType` has the values `String`, `Long`, `Boolean`, `Decimal`, `Datetime`, `Duration` and `IpAddr`. `Type = CedarType.String` on a `List<X>` gives `String`, not `Set<String>`. `Presence` otherwise follows nullability. Setting `Presence = CedarPresence.Required` on a nullable property makes it required.

## Not implemented
`TimeOnly` and `Dictionary<string, T>` have no mapping. A mapping for them is an [open point](../design/README.md#open).
