using System.Globalization;
using System.Text;

namespace Oproto.Cedar.Merge.Internal;

/// <summary>
/// A small JSON writer ported from the source generator's writer, so the merge output has the same layout:
/// two-space indent, "\n" line endings, empty objects as <c>{}</c>, empty arrays as <c>[]</c>, no trailing newline.
/// Compact mode writes no whitespace at all.
/// </summary>
internal sealed class JsonTextWriter
{
    private readonly StringBuilder _builder = new StringBuilder();

    // One entry per open object or array: how many members or elements it has so far.
    private readonly List<int> _counts = new List<int>();
    private readonly bool _compact;
    private bool _afterName;

    public JsonTextWriter(bool compact)
    {
        _compact = compact;
    }

    /// <summary>Writes a tree. With <paramref name="sortKeys"/> every object's members are in ordinal order at every depth.</summary>
    public static string Serialize(JNode node, bool compact, bool sortKeys)
    {
        var writer = new JsonTextWriter(compact);
        writer.WriteNode(node, sortKeys);
        return writer.ToString();
    }

    public void StartObject()
    {
        BeforeValue();
        _builder.Append('{');
        _counts.Add(0);
    }

    public void EndObject() => End('}');

    public void StartArray()
    {
        BeforeValue();
        _builder.Append('[');
        _counts.Add(0);
    }

    public void EndArray() => End(']');

    public void WritePropertyName(string name)
    {
        Separate();
        WriteQuoted(name);
        _builder.Append(_compact ? ":" : ": ");
        _afterName = true;
    }

    public void WriteString(string value)
    {
        BeforeValue();
        WriteQuoted(value);
    }

    public void WriteBoolean(bool value)
    {
        BeforeValue();
        _builder.Append(value ? "true" : "false");
    }

    public void WriteNull()
    {
        BeforeValue();
        _builder.Append("null");
    }

    public void WriteRawNumber(string rawText)
    {
        BeforeValue();
        _builder.Append(rawText);
    }

    public void WriteString(string name, string value)
    {
        WritePropertyName(name);
        WriteString(value);
    }

    public void WriteStringOrNull(string name, string? value)
    {
        WritePropertyName(name);
        if (value == null)
        {
            WriteNull();
        }
        else
        {
            WriteString(value);
        }
    }

    public void WriteBoolean(string name, bool value)
    {
        WritePropertyName(name);
        WriteBoolean(value);
    }

    public void WriteInteger(string name, int value)
    {
        WritePropertyName(name);
        BeforeValue();
        _builder.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    public void WriteStringArray(string name, IEnumerable<string> values)
    {
        WritePropertyName(name);
        StartArray();
        foreach (var value in values)
        {
            WriteString(value);
        }

        EndArray();
    }

    public override string ToString() => _builder.ToString();

    private void WriteNode(JNode node, bool sortKeys)
    {
        switch (node.Kind)
        {
            case JKind.Object:
                StartObject();
                IEnumerable<string> keys = node.Keys;
                if (sortKeys)
                {
                    var sorted = new List<string>(node.Keys);
                    sorted.Sort(StringComparer.Ordinal);
                    keys = sorted;
                }

                foreach (var key in keys)
                {
                    WritePropertyName(key);
                    WriteNode(node.Get(key)!, sortKeys);
                }

                EndObject();
                break;
            case JKind.Array:
                StartArray();
                foreach (var item in node.Items)
                {
                    WriteNode(item, sortKeys);
                }

                EndArray();
                break;
            case JKind.String:
                WriteString(node.Text!);
                break;
            case JKind.Number:
                WriteRawNumber(node.Text!);
                break;
            case JKind.Bool:
                WriteBoolean(node.Boolean);
                break;
            default:
                WriteNull();
                break;
        }
    }

    private void BeforeValue()
    {
        if (_afterName)
        {
            _afterName = false;
            return;
        }

        if (_counts.Count > 0)
        {
            Separate();
        }
    }

    private void Separate()
    {
        var last = _counts.Count - 1;
        if (_counts[last] > 0)
        {
            _builder.Append(',');
        }

        _counts[last]++;
        if (!_compact)
        {
            _builder.Append('\n');
            _builder.Append(' ', _counts.Count * 2);
        }
    }

    private void End(char closing)
    {
        var last = _counts.Count - 1;
        var hadMembers = _counts[last] > 0;
        _counts.RemoveAt(last);
        if (hadMembers && !_compact)
        {
            _builder.Append('\n');
            _builder.Append(' ', _counts.Count * 2);
        }

        _builder.Append(closing);
    }

    private void WriteQuoted(string value)
    {
        _builder.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    _builder.Append("\\\"");
                    break;
                case '\\':
                    _builder.Append("\\\\");
                    break;
                case '\n':
                    _builder.Append("\\n");
                    break;
                case '\r':
                    _builder.Append("\\r");
                    break;
                case '\t':
                    _builder.Append("\\t");
                    break;
                default:
                    if (c < ' ' || (c >= '\u007f' && c <= '\u009f') || c == '\u2028' || c == '\u2029')
                    {
                        _builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        _builder.Append(c);
                    }

                    break;
            }
        }

        _builder.Append('"');
    }
}
