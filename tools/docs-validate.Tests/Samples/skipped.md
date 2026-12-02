# Skipped blocks are not compiled

```csharp skip
var text = "cedar";
var length = text.NoSuchMember("c");
```

<!-- docs-test: skip -->
```csharp
this is not even C#
```

```json skip
{ "name": }
```
