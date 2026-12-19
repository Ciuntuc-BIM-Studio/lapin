using System.Globalization;
using System.Text.RegularExpressions;

namespace Lapin.Platform;

/// <summary>
/// The name of a storey made over another, after the project's own convention (the shell's *Add storey above*, decision 3885):
/// the app's English words go on ("Ground floor" → "First floor" → "Second floor"…, as new projects and the start screen's
/// templates name storeys), the Romanian ones too ("Parter" → "Etaj 1", "P" → "E1"), and a number in the name is counted up
/// ("Level 1" → "Level 2", "Etaj 1" → "Etaj 2", "E1" → "E2", "+1" → "+2", "L01" → "L02"). Null when none applies or the name is
/// taken already: the caller falls back to <c>storey.create</c>'s "Level N". Pure.
/// </summary>
public static partial class StoreyNames
{
    static readonly string[] Ordinals =
    [
        "ground", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth",
        "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth", "nineteenth", "twentieth",
    ];

    [GeneratedRegex(@"^(\p{L}+)(\s+)(floor|storey|story)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Words();

    // An integer that is not part of a decimal (3.00, 2,80) and not a negative sign's (a basement's -1).
    [GeneratedRegex(@"(?<![\d.,])(?<!(?:^|\s)-)\d+(?![\d]|[.,]\d)")]
    private static partial Regex Integer();

    /// <summary>The name for the storey over one named <paramref name="below"/>, or null (none, or one in <paramref name="taken"/>).</summary>
    public static string? Above(string? below, IEnumerable<string>? taken = null)
    {
        var name = Next(below?.Trim());
        if (name == null) return null;
        return taken != null && taken.Any(t => string.Equals(t?.Trim(), name, StringComparison.OrdinalIgnoreCase)) ? null : name;
    }

    static string? Next(string? below)
    {
        if (string.IsNullOrEmpty(below)) return null;
        if (Words().Match(below) is { Success: true } w)
        {
            var at = Array.IndexOf(Ordinals, w.Groups[1].Value.ToLowerInvariant());
            if (at >= 0 && at + 1 < Ordinals.Length) return CaseAs(w.Groups[1].Value, Ordinals[at + 1]) + w.Groups[2].Value + w.Groups[3].Value;
        }
        if (string.Equals(below, "parter", StringComparison.OrdinalIgnoreCase)) return CaseAs(below, "etaj") + " 1";
        if (below is "P" or "p") return below == "P" ? "E1" : "e1";
        var ints = Integer().Matches(below);
        if (ints.Count == 0) return null;
        var m = ints[^1];
        if (!long.TryParse(m.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n == long.MaxValue) return null;
        var up = (n + 1).ToString(CultureInfo.InvariantCulture).PadLeft(m.Value.Length, '0');
        return below[..m.Index] + up + below[(m.Index + m.Length)..];
    }

    /// <summary><paramref name="word"/> written in <paramref name="like"/>'s case: all capitals, a capital first, or lower case.</summary>
    static string CaseAs(string like, string word)
    {
        if (like.Length > 1 && like.All(c => !char.IsLetter(c) || char.IsUpper(c))) return word.ToUpperInvariant();
        return char.IsUpper(like[0]) ? char.ToUpperInvariant(word[0]) + word[1..] : word;
    }
}
