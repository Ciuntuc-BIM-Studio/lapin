namespace Lapin.Drawing;

/// <summary>
/// How a project writes a roof's pitch (decision PLACEHOLDER-ROOFNOT, docs/plan-roof-drawings.md "Later"): a local notation, so
/// the user chooses it in the drafting standards (<see cref="StyleBook.SlopeNotation"/>) and Lapin's own output stays the default.
/// <list type="bullet">
/// <item><c>deg</c> (the default, null): 30°, 27.5°, as roof plans always wrote it;</item>
/// <item><c>percent</c>: the rise over the run, 57.7 %;</item>
/// <item><c>ratio</c>: one rise to its run, 1:1.73;</item>
/// <item><c>in12</c>: the rise in twelve of run, as imperial drawings write a pitch, 6.9:12;</item>
/// <item><c>deg-percent</c>: both, 30° (57.7 %).</item>
/// </list>
/// The roof plan's pitch arrows and the roofs' <c>{roofPitch}</c> field write it; flat roofs' and gutters' falls stay grades (0.50 %).
/// </summary>
public static class SlopeNotation
{
    public const string Degrees = "deg", Percent = "percent", Ratio = "ratio", Twelfths = "in12", DegreesAndPercent = "deg-percent";

    /// <summary>The notations a project may choose; the first is the default.</summary>
    public static readonly string[] Choices = [Degrees, Percent, Ratio, Twelfths, DegreesAndPercent];

    /// <summary>A notation as stored: one of <see cref="Choices"/> other than the default, else null (degrees, as before).</summary>
    public static string? Of(string? s) => s is { } v && Choices.Contains(v) && v != Degrees ? v : null;

    static string N(double v, int decimals) => Standards.TrimZeros(Standards.FormatFixed(v, decimals));

    /// <summary>A pitch of <paramref name="degrees"/> written in <paramref name="notation"/> (null or unknown: degrees).</summary>
    public static string Text(double degrees, string? notation)
    {
        var deg = N(degrees, 1) + "°";
        var tan = Math.Tan(Math.Clamp(degrees, 0, 89.99) * Math.PI / 180);
        string Pct() => N(tan * 100, 1) + " %";
        return Of(notation) switch
        {
            Percent => Pct(),
            // A level plane has no ratio: its degrees.
            Ratio => tan < 1e-6 ? deg : "1:" + N(1 / tan, 2),
            Twelfths => N(tan * 12, 1) + ":12",
            DegreesAndPercent => $"{deg} ({Pct()})",
            _ => deg,
        };
    }

    /// <summary>The same in the project's notation (<see cref="StyleBook.SlopeNotation"/>).</summary>
    public static string Text(double degrees, StyleBook? book) => Text(degrees, book?.SlopeNotation);
}
