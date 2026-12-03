using System.Globalization;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Stairs;

/// <summary>
/// A stair's numbers as fields (in-app report #218, decision 1052): what a tag, live text, a schedule or a formula reads of a stair,
/// worked out from the stair as it is now (<see cref="DerivedField"/>, never stored): {stairRisers}, {stairRiserHeight},
/// {stairTread}, {stairTreads}, {stairWidth}, {stairHeight}; lengths in whole millimetres, as the plan's label writes them. Its fire
/// rating is the standard set's ({Pset_StairCommon.FireRating}) or the user's own parameter ({FireRating}), as any element's.
/// The tag type <see cref="TagId"/> (a project's tag types, <see cref="Standards.DefaultTagTypes"/>) writes today's label by
/// default (<see cref="LabelTemplate"/>); the plan's label (the type's <c>Label</c>) writes that tag type's template, so the
/// office edits it once for both.
/// </summary>
public static class StairFields
{
    /// <summary>The tag type of stairs.</summary>
    public const string TagId = "stair";

    /// <summary>The plan's label as it always was: the risers and the riser, the tread, the width, a line each.</summary>
    public const string LabelTemplate = "Risers {stairRisers} × {stairRiserHeight}|Tread {stairTread}|Width {stairWidth}";

    public static readonly (string Key, string Label)[] Fields =
    [
        ("stairRisers", "Stair: risers"),
        ("stairRiserHeight", "Stair: riser height (mm)"),
        ("stairTread", "Stair: tread going (mm)"),
        ("stairTreads", "Stair: treads"),
        ("stairWidth", "Stair: width (mm)"),
        ("stairHeight", "Stair: height it climbs (mm)"),
    ];

    /// <summary>The stair's value of a field (null when it is not a stair standing on a storey).</summary>
    public static string? Value(IModelView m, Entity stair, string key)
    {
        if (stair.Class != IfcClass.Stair || StairBuilder.Resolve(m, stair) is not var (r, _, _)) return null;
        return key switch
        {
            "stairRisers" => r.Risers.ToString(CultureInfo.InvariantCulture),
            "stairRiserHeight" => Numbers.Mm(r.RiserHeight),
            "stairTread" => Numbers.Mm(r.Tread),
            "stairTreads" => (r.Flights.Sum(f => Math.Max(0, f.Risers - 1) + (r.EndsWithTread(f) ? 1 : 0)) + r.Winders.Count).ToString(CultureInfo.InvariantCulture),
            "stairWidth" => Numbers.Mm(r.Width),
            "stairHeight" => Numbers.Mm(r.Height),
            _ => null,
        };
    }

    public static void Register()
    {
        foreach (var (key, label) in Fields)
        {
            var k = key;
            DerivedFields.Add(IfcClass.Stair, new(k, label, (m, e) => Value(m, e, k)));
        }
    }

    /// <summary>The plan label's lines for <paramref name="stair"/>: the project's stair tag type's template, else today's label.</summary>
    public static IReadOnlyList<string> LabelLines(IModelView m, StyleBook book, Entity stair, string units = "mm") =>
        TagText.Lines(Standards.TagTypeOf(book, TagId) is { Shape: not "buildup" } t ? t.Written : LabelTemplate, m, stair, null, units);
}
