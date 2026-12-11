using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// The sizes a structure type's automatic name is made of (in-app report #286): in the project's length unit (Drafting standards →
/// Project → Units), so a 400 × 400 column is „Column 400×400” in a project in millimetres, „Column 40×40” in centimetres (the name
/// every type had before) and „Column 0.4×0.4” in metres; a project in feet or inches names them in millimetres. A name is made
/// when a type is made or its size changes, never when the unit changes.
/// </summary>
public static class SizeNames
{
    /// <summary>The units names are made in.</summary>
    public static readonly string[] Units = ["mm", "cm", "m"];

    /// <summary>The project's length unit as names take it: mm, cm or m (mm for the imperial units).</summary>
    public static string Unit(IModelView m) =>
        Spatial.Project(m)?.Attrs["drafting"]?["units"] is JsonValue v && v.TryGetValue<string>(out var u) && Units.Contains(u) ? u : "mm";

    /// <summary>A length in <paramref name="unit"/>: whole millimetres and centimetres, metres to the millimetre.</summary>
    public static string Length(double metres, string unit) => unit switch
    {
        "cm" => (metres * 100).ToString("0", CultureInfo.InvariantCulture),
        "m" => metres.ToString("0.###", CultureInfo.InvariantCulture),
        _ => (metres * 1000).ToString("0", CultureInfo.InvariantCulture),
    };

    /// <summary>A section as a name shows it: a rectangle's width × depth in <paramref name="unit"/>, any other its <see cref="Section.Label"/>.</summary>
    public static string Of(Section s, string unit) => s.Name == null && s.Kind == "rectangle" ? $"{Length(s.Width, unit)}×{Length(s.Depth, unit)}" : s.Label;

    public static string Of(IModelView m, Section s) => Of(s, Unit(m));
}
