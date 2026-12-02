namespace DocsHarness;

/// <summary>
/// Variables a docs snippet may use without declaring them. Snippet wrapper classes derive from this class, so
/// a snippet's own locals and members shadow these fields. The values are never executed.
/// Add a variable only for an ordinary domain local that the documentation uses, never to make a nonexistent
/// library API compile. The fixture needs at least one .cs file, which is why this class exists while it is empty.
/// </summary>
public abstract class PreludeBase
{
}
