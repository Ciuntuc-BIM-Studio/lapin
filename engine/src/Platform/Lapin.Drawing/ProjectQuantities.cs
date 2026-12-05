using System.Globalization;
using System.Text.RegularExpressions;

namespace Lapin.Drawing;

/// <summary>
/// Scales as an imperial project writes them (in-app report #229, decision 1131): architectural (1/4" = 1'-0", which is 1:48)
/// and engineering (1" = 20'-0", 1:240). A view's scale stays its number (the denominator); only how it is written and typed
/// changes, so drawings, sheets and the PDF print what was chosen. A metric project writes 1:50 as always; an imperial one
/// writes a scale of neither table as 1:n.
/// </summary>
public static partial class ScaleNotation
{
    /// <summary>The architectural scales: paper inches to a foot, and the denominator each is (12 / inches).</summary>
    public static readonly (string Paper, double Scale)[] Architectural =
    [
        ("3\"", 4), ("1 1/2\"", 8), ("1\"", 12), ("3/4\"", 16), ("1/2\"", 24), ("3/8\"", 32), ("1/4\"", 48),
        ("3/16\"", 64), ("1/8\"", 96), ("3/32\"", 128), ("1/16\"", 192),
    ];

    /// <summary>The engineering scales: 1" to so many feet, the denominator 12 × feet.</summary>
    public static readonly double[] EngineeringFeet = [10, 20, 30, 40, 50, 60, 100];

    /// <summary>The scales an imperial project's views offer when it names none of its own: the architectural and the engineering ones, by their denominators.</summary>
    public static readonly double[] ImperialDefaults = [.. new[] { 1.0 }.Concat(Architectural.Select(a => a.Scale)).Concat(EngineeringFeet.Select(f => f * 12)).Order()];

    static bool Imperial(string units) => units is "ft-in" or "in";

    /// <summary>
    /// A scale (its denominator) as the project writes it: 1:50 in a metric project; 1/4" = 1'-0" or 1" = 20'-0" in an imperial
    /// one when it is one of those, else 1:n (1:1 stays 1:1).
    /// </summary>
    public static string Text(double scale, string units)
    {
        if (Imperial(units))
        {
            foreach (var (paper, s) in Architectural) if (Math.Abs(scale - s) < 1e-6) return $"{paper} = 1'-0\"";
            foreach (var f in EngineeringFeet) if (Math.Abs(scale - f * 12) < 1e-6) return $"1\" = {f.ToString("0", CultureInfo.InvariantCulture)}'-0\"";
        }
        return "1:" + scale.ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A scale as typed, in either notation: 1:48, 48, 1/48; 1/4" = 1'-0", 1/4"=1', 1/4", 3/32"; 1" = 20', 1"=20'-0". Its
    /// denominator, or null when it is none or outside 1:1 to 1:10000.
    /// </summary>
    public static double? Parse(string? text)
    {
        if (text == null) return null;
        var t = text.Trim().Replace('″', '"').Replace('′', '\'').Replace(',', '.');
        double? result = null;
        if (Imperial().Match(t) is { Success: true } m)
        {
            var paper = Inches(m.Groups["paper"].Value);
            var feet = m.Groups["ft"].Success ? double.Parse(m.Groups["ft"].Value, CultureInfo.InvariantCulture) : 1;
            var inches = m.Groups["in"].Success && m.Groups["in"].Value.Length > 0 ? double.Parse(m.Groups["in"].Value, CultureInfo.InvariantCulture) : 0;
            var real = feet * 12 + inches;
            if (paper is > 0 && real > 0) result = real / paper.Value;
        }
        else if (Ratio().Match(t) is { Success: true } r) result = double.Parse(r.Groups["n"].Value, CultureInfo.InvariantCulture);
        return result is { } d && double.IsFinite(d) && d >= 1 - 1e-9 && d <= 10000 + 1e-9 ? Math.Round(d, 6) : null;
    }

    /// <summary>Paper inches as typed: 1/4, 1 1/2, 3, 1.5.</summary>
    static double? Inches(string s)
    {
        var parts = s.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double total = 0;
        foreach (var p in parts)
        {
            var slash = p.IndexOf('/');
            if (slash > 0)
            {
                if (!double.TryParse(p[..slash], NumberStyles.Float, CultureInfo.InvariantCulture, out var a) || !double.TryParse(p[(slash + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) || b == 0) return null;
                total += a / b;
            }
            else if (double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var w)) total += w;
            else return null;
        }
        return total;
    }

    [GeneratedRegex("""^(?<paper>\d+(?:\.\d+)?(?:\s+\d+/\d+)?|\d+/\d+)\s*"\s*(?:=\s*(?<ft>\d+(?:\.\d+)?)\s*'\s*(?:-?\s*(?<in>\d+(?:\.\d+)?)?\s*"?)?)?$""")]
    private static partial Regex Imperial();

    [GeneratedRegex(@"^(?:1\s*[:/]\s*)?(?<n>\d+(?:\.\d+)?)$")]
    private static partial Regex Ratio();
}

/// <summary>
/// The units areas and volumes are shown in (in-app report #229, decision 1131): square metres and cubic metres in a metric
/// project, square feet and cubic feet in an imperial one, unless the project's standards say otherwise (<see cref="StyleBook.AreaUnit"/>,
/// <see cref="StyleBook.VolumeUnit"/>; cubic yards for concrete). Presentation only: the model, quantities, IFC and every
/// computation keep SI.
/// </summary>
public static class ProjectQuantities
{
    public static readonly string[] AreaUnits = ["m2", "ft2"];
    public static readonly string[] VolumeUnits = ["m3", "ft3", "yd3"];

    public const double SquareFeet = 10.763910417, CubicFeet = 35.314666721, CubicYards = 1.307950619;

    static bool Imperial(string units) => units is "ft-in" or "in";

    /// <summary>The area unit a project shows: its own, else ft² with feet or inches, m² otherwise.</summary>
    public static string AreaUnit(StyleBook b) => AreaUnits.Contains(b.AreaUnit) ? b.AreaUnit! : Imperial(b.Units) ? "ft2" : "m2";

    /// <summary>The volume unit a project shows: its own, else ft³ with feet or inches, m³ otherwise.</summary>
    public static string VolumeUnit(StyleBook b) => VolumeUnits.Contains(b.VolumeUnit) ? b.VolumeUnit! : Imperial(b.Units) ? "ft3" : "m3";

    /// <summary>A unit's mark: m², ft², m³, ft³, yd³.</summary>
    public static string Mark(string unit) => unit switch { "ft2" => "ft²", "m3" => "m³", "ft3" => "ft³", "yd3" => "yd³", _ => "m²" };

    /// <summary>How many of the unit make one square or cubic metre.</summary>
    public static double Factor(string unit) => unit switch { "ft2" => SquareFeet, "ft3" => CubicFeet, "yd3" => CubicYards, _ => 1 };

    /// <summary>A volume (m³) in <paramref name="unit"/> to the decimals it is usually written with (m³ 0.00, ft³ 0.0, yd³ 0.00), with its mark.</summary>
    public static string VolumeText(double m3, string unit, bool withUnit = true)
    {
        var text = Standards.FormatFixed(m3 * Factor(unit), unit == "ft3" ? 1 : 2);
        return withUnit ? text + " " + Mark(unit) : text;
    }
}
