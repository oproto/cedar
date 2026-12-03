# Snippets that must compile

A statement snippet:

```csharp
var text = "cedar";
Console.WriteLine(text.Length);
```

An `await` fragment:

```csharp
var numbers = new List<int> { 1, 2, 3 };
await Task.Delay(1);
var total = numbers.Sum();
```

A type-only block:

```csharp
using Oproto.Cedar;

[CedarEnum(CedarEnumRepresentation.String)]
public enum WidgetKind { A }
```

A members-only block:

```csharp
public string Nickname { get; set; } = string.Empty;

public int Score() => 42;
```

A block that declares its own type and uses it:

```csharp
public class Gadget
{
    public string GadgetId { get; set; } = string.Empty;
}

var gadget = new Gadget { GadgetId = "g-1" };
```

An expression without its closing semicolon is accepted:

```csharp
Enumerable.Range(1, 3).Select(x => x * 2)
```

Valid JSON, with a comment and a trailing comma:

```json
{
    // comment
    "name": "value",
}
```
