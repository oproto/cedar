using System.Text.Json;

namespace Oproto.Cedar.Merge.Internal;

/// <summary>Raised when a fragment file is not valid JSON in the strict form that the merge reads.</summary>
internal sealed class FragmentFormatException : Exception
{
    public FragmentFormatException(string message)
        : base(message)
    {
    }
}

/// <summary>Builds a <see cref="JNode"/> tree from JSON text. Strict: no comments, no trailing commas, no duplicate member names.</summary>
internal static class JsonReader
{
    private const int MaxDepth = 64;

    public static JNode Parse(string json)
    {
        var options = new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = MaxDepth,
        };

        try
        {
            using var document = JsonDocument.Parse(json, options);
            return Convert(document.RootElement);
        }
        catch (JsonException exception)
        {
            throw new FragmentFormatException(exception.Message);
        }
        catch (ArgumentException exception)
        {
            throw new FragmentFormatException(exception.Message);
        }
    }

    private static JNode Convert(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var node = JNode.Object();
                foreach (var property in element.EnumerateObject())
                {
                    // JsonDocument keeps duplicate members (and rejects them only from .NET 9, with
                    // AllowDuplicateProperties = false), so the check is made here for every target framework.
                    if (node.Has(property.Name))
                    {
                        throw new FragmentFormatException($"Duplicate member name '{property.Name}'.");
                    }
                    node.Set(property.Name, Convert(property.Value));
                }

                return node;
            case JsonValueKind.Array:
                var array = JNode.Array();
                foreach (var item in element.EnumerateArray())
                {
                    array.Add(Convert(item));
                }

                return array;
            case JsonValueKind.String:
                return JNode.String(element.GetString() ?? string.Empty);
            case JsonValueKind.Number:
                return JNode.Number(element.GetRawText());
            case JsonValueKind.True:
                return JNode.Bool(true);
            case JsonValueKind.False:
                return JNode.Bool(false);
            default:
                return JNode.Null();
        }
    }
}
