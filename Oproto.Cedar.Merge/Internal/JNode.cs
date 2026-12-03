namespace Oproto.Cedar.Merge.Internal;

/// <summary>The kind of a <see cref="JNode"/>.</summary>
internal enum JKind
{
    Object,
    Array,
    String,
    Bool,
    Number,
    Null,
}

/// <summary>
/// A small JSON tree. An object keeps its members in insertion order and has a lookup by name. A number keeps its
/// raw text, so no precision is lost and no number type is needed. The tree has no dependency on reflection.
/// </summary>
internal sealed class JNode
{
    private static readonly JNode NullNode = new JNode(JKind.Null);

    private readonly List<string>? _keys;
    private readonly Dictionary<string, JNode>? _map;
    private readonly List<JNode>? _items;

    private JNode(JKind kind, string? text = null, bool boolean = false)
    {
        Kind = kind;
        Text = text;
        Boolean = boolean;
        if (kind == JKind.Object)
        {
            _keys = new List<string>();
            _map = new Dictionary<string, JNode>(StringComparer.Ordinal);
        }
        else if (kind == JKind.Array)
        {
            _items = new List<JNode>();
        }
    }

    public JKind Kind { get; }

    /// <summary>The string value, or the raw text of a number.</summary>
    public string? Text { get; }

    public bool Boolean { get; }

    public bool IsObject => Kind == JKind.Object;

    public bool IsArray => Kind == JKind.Array;

    public bool IsString => Kind == JKind.String;

    /// <summary>The member names of an object in insertion order. Empty for any other kind.</summary>
    public IReadOnlyList<string> Keys => _keys ?? (IReadOnlyList<string>)System.Array.Empty<string>();

    /// <summary>The elements of an array. Empty for any other kind.</summary>
    public IReadOnlyList<JNode> Items => _items ?? (IReadOnlyList<JNode>)System.Array.Empty<JNode>();

    public static JNode Object() => new JNode(JKind.Object);

    public static JNode Array() => new JNode(JKind.Array);

    public static JNode String(string value) => new JNode(JKind.String, value);

    public static JNode Number(string rawText) => new JNode(JKind.Number, rawText);

    public static JNode Bool(bool value) => new JNode(JKind.Bool, null, value);

    public static JNode Null() => NullNode;

    /// <summary>Returns the member with that name, or null when this is not an object or the member is absent.</summary>
    public JNode? Get(string name)
    {
        if (_map != null && _map.TryGetValue(name, out var value))
        {
            return value;
        }

        return null;
    }

    public bool Has(string name) => _map != null && _map.ContainsKey(name);

    /// <summary>Adds a member, or replaces its value in place when the name exists.</summary>
    public JNode Set(string name, JNode value)
    {
        if (_map == null || _keys == null)
        {
            throw new InvalidOperationException("Not an object.");
        }

        if (!_map.ContainsKey(name))
        {
            _keys.Add(name);
        }

        _map[name] = value;
        return this;
    }

    public JNode Add(JNode value)
    {
        if (_items == null)
        {
            throw new InvalidOperationException("Not an array.");
        }

        _items.Add(value);
        return this;
    }

    /// <summary>A shallow copy of an object without one member.</summary>
    public JNode WithoutMember(string name)
    {
        var copy = Object();
        foreach (var key in Keys)
        {
            if (!string.Equals(key, name, StringComparison.Ordinal))
            {
                copy.Set(key, _map![key]);
            }
        }

        return copy;
    }
}
