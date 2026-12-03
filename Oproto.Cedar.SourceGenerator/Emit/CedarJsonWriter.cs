using System.Globalization;
using System.Text;

namespace Oproto.Cedar.SourceGenerator.Emit;

/// <summary>
/// A small JSON writer. It is written by hand so the generator has no dependency on System.Text.Json and the
/// output is identical on every OS: two-space indent, "\n" line endings, no trailing newline, empty objects as <c>{}</c>.
/// The caller decides the order of the members, which is how the output stays deterministic.
/// </summary>
internal sealed class CedarJsonWriter
{
    private readonly StringBuilder _builder = new StringBuilder();

    // One entry per open object or array: how many members or elements it has so far.
    private readonly List<int> _counts = new List<int>();
    private bool _afterName;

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
        _builder.Append(": ");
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

    public void WriteString(string name, string value)
    {
        WritePropertyName(name);
        WriteString(value);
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

    public override string ToString() => _builder.ToString();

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
        _builder.Append('\n');
        _builder.Append(' ', _counts.Count * 2);
    }

    private void End(char closing)
    {
        var last = _counts.Count - 1;
        var hadMembers = _counts[last] > 0;
        _counts.RemoveAt(last);
        if (hadMembers)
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
