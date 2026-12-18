using System.Globalization;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// A roof's numbers and words as fields (decision PLACEHOLDER-ROOFNOT, docs/plan-roof-drawings.md "Later": a roof tag type): what a
/// tag, live text, a schedule or a formula reads of a roof, worked out from the roof as it is now (<see cref="DerivedField"/>, never
/// stored): {roofPitch} in the project's slope notation (<see cref="SlopeNotation"/>; several pitches "30° / 45°", a flat roof's
/// falls as a grade), {roofArea} on the slope, {roofAreaNet} less its openings, {roofAreaPlan} in plan (each in the project's area
/// unit), {roofCovering} (the covering, or the top layer's material) and {roofBuildup} (its roof type's name, else its layers top
/// to bottom, else its covering). The tag type <see cref="TagId"/> writes them (<see cref="Template"/>), the user's to edit.
/// </summary>
public static class RoofFields
{
    /// <summary>The roof tag type a project starts with.</summary>
    public const string TagId = "roof";

    /// <summary>The roof tag's text by default: its pitch, its area on the slope, its build-up, a line each.</summary>
    public static string Template => Standards.DefaultRoofTag.Template;

    public static readonly (string Key, string Label)[] Fields =
    [
        ("roofPitch", "Roof: pitch (the project's slope notation)"),
        ("roofArea", "Roof: area on the slope"),
        ("roofAreaNet", "Roof: area on the slope, less openings"),
        ("roofAreaPlan", "Roof: area in plan"),
        ("roofCovering", "Roof: covering"),
        ("roofBuildup", "Roof: type or build-up"),
    ];

    /// <summary>The roof's pitches written in <paramref name="book"/>'s notation: each eave's distinct pitch (and a mansard's upper), else a flat roof's falls; empty for a vault or a flat roof without falls.</summary>
    public static string Pitch(Roof.Resolved r, StyleBook book)
    {
        if (r.Flat) return RoofFalls.Solve(r) is { } falls ? RoofFalls.GradeText(falls.Spec.Grade) : "";
        if (r.Barrel) return "";
        var pitches = r.Rules.Where(x => x.Kind == EdgeKind.Eave).Select(x => Math.Round(x.Pitch, 1)).ToList();
        if (r.Mansard is { } mansard) pitches.Add(Math.Round(mansard.UpperPitch, 1));
        return string.Join(" / ", pitches.Distinct().OrderBy(x => x).Select(x => SlopeNotation.Text(x, book)));
    }

    /// <summary>An area in the project's unit, two decimals: 84.52 m², 909.77 ft².</summary>
    static string Area(double m2, StyleBook book)
    {
        var unit = ProjectQuantities.AreaUnit(book);
        return (m2 * ProjectQuantities.Factor(unit)).ToString("0.00", CultureInfo.InvariantCulture) + (unit == "ft2" ? " ft²" : " m²");
    }

    static double? Quantity(IModelView m, Entity roof, string name) =>
        Roof.Quantities(roof, null, m).Where(s => s.Name == "Qto_RoofBaseQuantities").SelectMany(s => s.Quantities).FirstOrDefault(q => q.Name == name)?.Value;

    /// <summary>The roof's value of a field (null when it is not a roof that resolves).</summary>
    public static string? Value(IModelView m, Entity roof, string key)
    {
        if (roof.Class != IfcClass.Roof || StoredBodies.Has(roof) || Roof.Resolve(roof, m) is not { } r) return null;
        var book = DraftingResources.Book(m);
        string? Layered(Func<IReadOnlyList<RoofLayer>, string> f) => r.HasLayers ? f(r.Layers) : null;
        string MaterialName(RoofLayer l) => l.Material.Length > 0 && Materials.Find(m, l.Material) is { } mat ? mat.Name : l.DisplayName;
        return key switch
        {
            "roofPitch" => Pitch(r, book),
            "roofArea" => Quantity(m, roof, "GrossArea") is { } a ? Area(a, book) : null,
            // A flat roof has no openings measured apart: its area.
            "roofAreaNet" => (Quantity(m, roof, "NetArea") ?? Quantity(m, roof, "GrossArea")) is { } n ? Area(n, book) : null,
            "roofAreaPlan" => (Quantity(m, roof, "ProjectedArea") ?? (r.Flat ? Quantity(m, roof, "GrossArea") : null)) is { } p ? Area(p, book) : null,
            "roofCovering" => Layered(l => MaterialName(l[^1])) ?? r.Covering.Id,
            "roofBuildup" => RoofTypes.Of(m, roof.Id)?.Name is { Length: > 0 } tn ? tn
                : Layered(l => string.Join(", ", l.Reverse().Select(MaterialName))) ?? r.Covering.Id,
            _ => null,
        };
    }

    public static void Register()
    {
        foreach (var (key, label) in Fields)
        {
            var k = key;
            DerivedFields.Add(IfcClass.Roof, new(k, label, (m, e) => Value(m, e, k)));
        }
    }
}
