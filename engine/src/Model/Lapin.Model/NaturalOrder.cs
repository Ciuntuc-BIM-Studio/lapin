namespace Lapin.Model;

/// <summary>
/// Text compared with its runs of digits as whole numbers (W2 before W10, 1, 2, 10, 11; A-9 before A-10), the rest
/// character by character as ordinal comparison does. The engine runs with invariant globalization (Directory.Build.props),
/// where <c>CompareOptions.NumericOrdering</c> is not honoured and culture comparison is ordinal, so every list that means
/// "natural order" uses this one (decision 1360). Outside runs of digits the order is the ordinal one it replaces; two texts
/// equal as numbers ("07" and "7") are told apart ordinally, so the order is total and stable. A decimal fraction is read
/// as a number of its own (1.5 before 1.25), as marks like W1.9 and W1.10 want: numbers known as numbers are compared as
/// numbers by their callers before they reach text.
/// </summary>
public sealed class NaturalOrder : StringComparer
{
    /// <summary>Letters compared without case (as <see cref="StringComparer.OrdinalIgnoreCase"/>); equal only when equal without case.</summary>
    public static readonly NaturalOrder IgnoreCase = new(true);

    /// <summary>Letters compared by their codes (as <see cref="StringComparer.Ordinal"/>); equal only when equal.</summary>
    public static new readonly NaturalOrder Ordinal = new(false);

    readonly bool _ignoreCase;
    NaturalOrder(bool ignoreCase) => _ignoreCase = ignoreCase;

    public override int Compare(string? a, string? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a == null) return -1;
        if (b == null) return 1;
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsAsciiDigit(a[i]) && char.IsAsciiDigit(b[j]))
            {
                var si = i; while (i < a.Length && char.IsAsciiDigit(a[i])) i++;
                var sj = j; while (j < b.Length && char.IsAsciiDigit(b[j])) j++;
                var na = a.AsSpan(si, i - si).TrimStart('0');
                var nb = b.AsSpan(sj, j - sj).TrimStart('0');
                var c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : na.SequenceCompareTo(nb);
                if (c != 0) return c;
                continue;
            }
            var (x, y) = _ignoreCase ? (char.ToUpperInvariant(a[i]), char.ToUpperInvariant(b[j])) : (a[i], b[j]);
            if (x != y) return x.CompareTo(y);
            i++; j++;
        }
        var rest = (a.Length - i).CompareTo(b.Length - j);
        if (rest != 0) return rest;
        // Equal as numbers ("07", "7"): told apart as ordinal comparison would.
        return _ignoreCase ? string.Compare(a, b, StringComparison.OrdinalIgnoreCase) : string.CompareOrdinal(a, b);
    }

    public override bool Equals(string? a, string? b) => _ignoreCase ? string.Equals(a, b, StringComparison.OrdinalIgnoreCase) : string.Equals(a, b, StringComparison.Ordinal);

    public override int GetHashCode(string obj) => _ignoreCase ? StringComparer.OrdinalIgnoreCase.GetHashCode(obj) : StringComparer.Ordinal.GetHashCode(obj);
}
