namespace Oproto.Cedar.Merge.Internal;

/// <summary>
/// Structural equality of two JSON trees. Objects are equal when they have the same member names with equal values,
/// whatever the order. Arrays compare in order. Strings, booleans and numbers (raw text) compare by value.
/// There is no name normalisation: <c>Tenant</c> and <c>Billing::Tenant</c> differ.
/// </summary>
internal static class StructuralEquality
{
    public static bool AreEqual(JNode left, JNode right)
    {
        if (left.Kind != right.Kind)
        {
            return false;
        }

        switch (left.Kind)
        {
            case JKind.Object:
                if (left.Keys.Count != right.Keys.Count)
                {
                    return false;
                }

                foreach (var key in left.Keys)
                {
                    var other = right.Get(key);
                    if (other == null || !AreEqual(left.Get(key)!, other))
                    {
                        return false;
                    }
                }

                return true;
            case JKind.Array:
                if (left.Items.Count != right.Items.Count)
                {
                    return false;
                }

                for (var i = 0; i < left.Items.Count; i++)
                {
                    if (!AreEqual(left.Items[i], right.Items[i]))
                    {
                        return false;
                    }
                }

                return true;
            case JKind.String:
            case JKind.Number:
                return string.Equals(left.Text, right.Text, StringComparison.Ordinal);
            case JKind.Bool:
                return left.Boolean == right.Boolean;
            default:
                return true;
        }
    }
}
