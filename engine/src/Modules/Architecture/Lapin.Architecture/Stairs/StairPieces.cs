using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Stairs;

/// <summary>
/// A stair's treads and risers as pieces to order (in-app report #213, decision 1302): the tread and riser finishes are made by
/// the piece to fit the stair, not bought by the square metre, so a schedule lists each piece with its size as made, its material
/// and the step number the plan writes beside it (the drawing reference: the stair's mark and that number). Worked out from the
/// stair as it is now (<see cref="StairBuilder.FinishOf"/>, decision 1087), never stored.
/// <list type="bullet">
/// <item>A flight's tread: as long as the flight is wide, as deep as the going plus the nosing modelled on it and the riser
/// finish it runs under (the board as made), the tread finish thick; the top tread (decision 1051) the going plus the nosing.</item>
/// <item>A riser (when the type has a riser finish): as long as the flight is wide, the riser less the tread finish high.</item>
/// <item>A winder's, a spiral's or a sketched stair's tread: its shape (<c>shaped</c>), sized by the board it is cut from (the
/// box along its longest edge).</item>
/// </list>
/// The parts' source is <c>stairPieces</c>; the shipped "Treads and risers" schedule groups them by stair, kind, size and material.
/// </summary>
public static class StairPieces
{
    public const string Source = "stairPieces";

    /// <summary>A piece: its kind (tread, top tread, winder, riser), its step number, its flight (0: none), its size (m) and material.</summary>
    public sealed record Piece(string Kind, int Step, int Flight, double Length, double Depth, double Thickness, string Material, bool Shaped, double Nosing)
    {
        public string Key => $"{Kind}:{Flight}:{Step}";
    }

    /// <summary>The pieces of <paramref name="stair"/>, from the foot up; none for anything that is not a stair, or a stair with no tread finish.</summary>
    public static List<Piece> Of(IModelView m, Entity stair)
    {
        var o = new List<Piece>();
        if (stair.Class != IfcClass.Stair || StairBuilder.Resolve(m, stair) is not var (r, _, spec) || spec.IsRamp) return o;
        var fin = StairBuilder.FinishOf(r, spec);
        var (nosing, riser, setBack) = (fin.Nosing, fin.Riser, fin.TreadBack);
        // Archicad's clad stairs (decision 981) carry their boards themselves.
        if (spec.Finish.Clad is { } clad) (nosing, riser, setBack) = (clad.Nosing, clad.RiserThickness, clad.RiserThickness + clad.RiserBed);
        var tread = fin.Tread;
        var treadMaterial = spec.Finish.TreadMaterial;
        var riserMaterial = spec.Finish.RiserMaterialName;
        int N(double z) => (int)Math.Round(z / r.RiserHeight);
        var riserHigh = r.RiserHeight - tread;
        for (var f = 0; f < r.Flights.Count; f++)
        {
            var fl = r.Flights[f];
            var w = r.WidthOf(fl);
            var z = N(fl.Z0);
            if (tread > 0)
            {
                for (var i = 1; i < fl.Risers; i++) o.Add(new("tread", z + i, f + 1, w, r.Tread + nosing + setBack, tread, treadMaterial, false, nosing));
                if (r.EndsWithTread(fl)) o.Add(new("topTread", z + fl.Risers, f + 1, w, r.Tread + nosing, tread, treadMaterial, false, nosing));
            }
            if (riser > 0 && fl.Risers >= 2 && riserHigh > 0)
                for (var i = 1; i <= fl.Risers; i++) o.Add(new("riser", z + i, f + 1, w, riserHigh, riser, riserMaterial, false, 0));
        }
        if (tread > 0)
        {
            foreach (var wd in r.Winders) o.Add(Shaped("winder", N(wd.Z), wd.Outline, tread, treadMaterial));
            if (r.Arc is { } arc)
                for (var k = 0; k < arc.Steps; k++)
                {
                    var (a0, a1) = (arc.Angle(k), arc.Angle(k + 1));
                    o.Add(Shaped("winder", k + 1, [arc.At(a0, arc.Inner), arc.At(a0, arc.Outer), arc.At((a0 + a1) / 2, arc.Outer), arc.At(a1, arc.Outer), arc.At(a1, arc.Inner)], tread, treadMaterial));
                }
        }
        return o.OrderBy(p => p.Step).ThenBy(p => p.Kind == "riser" ? 0 : 1).ToList();
    }

    /// <summary>A shaped tread: the board it is cut from, along its longest edge.</summary>
    static Piece Shaped(string kind, int step, IReadOnlyList<Vec2> outline, double thickness, string material)
    {
        var dir = new Vec2(1, 0);
        var best = 0.0;
        for (var i = 0; i < outline.Count; i++)
        {
            var e = outline[(i + 1) % outline.Count] - outline[i];
            if (e.Length > best) (best, dir) = (e.Length, e.Normalized());
        }
        var across = dir.Perp;
        var us = outline.Select(p => Vec2.Dot(p, dir)).ToList();
        var vs = outline.Select(p => Vec2.Dot(p, across)).ToList();
        return new(kind, step, 0, us.Max() - us.Min(), vs.Max() - vs.Min(), thickness, material, true, 0);
    }

    static string KindName(string kind) => kind switch { "riser" => "Riser", "topTread" => "Top tread", "winder" => "Shaped tread", _ => "Tread" };

    /// <summary>The piece as a part of its stair: its fields for schedules and tags.</summary>
    public static ElementPart Part(IModelView m, Entity stair, Piece p) => ElementPart.Of(p.Key,
        ("stairPiece", KindName(p.Kind)), ("stairPieceStep", p.Step), ("stairPieceFlight", p.Flight),
        ("stairPieceLength", p.Length), ("stairPieceDepth", p.Depth), ("stairPieceThickness", p.Thickness),
        ("stairPieceMaterial", p.Material), ("stairPieceNosing", p.Nosing), ("stairPieceArea", p.Length * p.Depth),
        ("stairPieceShaped", p.Shaped), ("stairPieceCount", 1),
        ("stairPieceRef", $"{TagText.Mark(m, stair)}/{p.Step}"),
        ("partLabel", $"{KindName(p.Kind)} {p.Step}: {Numbers.Mm(p.Length)} × {Numbers.Mm(p.Depth)} × {Numbers.Mm(p.Thickness)}{(string.IsNullOrWhiteSpace(p.Material) ? "" : " · " + p.Material.Trim())}"));

    /// <summary>The pieces as parts (the <c>stairPieces</c> source) and the shipped "Treads and risers" schedule.</summary>
    public static void Register(IModuleRegistry r)
    {
        r.Service<IPartSource>(new Parts());
        r.Service(ShippedScheduleTemplate.Of("stairTreadsRisers", "Treads and risers", Source, TemplateFields));
    }

    /// <summary>
    /// The treads and risers to order: a row per stair and kind of piece of one size and material, the step numbers it covers
    /// (from and to, as the plan numbers them), how many, and their area; sorted by stair, kind and size.
    /// </summary>
    public const string TemplateFields = """
        {
          "source": "stairPieces", "totals": "always",
          "groupBy": ["mark", "stairPiece", "stairPieceMaterial", "stairPieceLength", "stairPieceDepth", "stairPieceThickness"], "groupColumns": false, "count": false,
          "sort": ["mark", "stairPiece", "stairPieceStep"],
          "columns": [
            { "field": "mark", "heading": "Stair", "aggregate": "first" },
            { "field": "stairPiece", "heading": "Piece", "aggregate": "first" },
            { "field": "stairPieceStep", "heading": "From step", "aggregate": "min", "decimals": 0 },
            { "field": "stairPieceStep", "heading": "To step", "aggregate": "max", "decimals": 0 },
            { "formula": "stairPieceLength * 1000", "heading": "Length (mm)", "aggregate": "first", "decimals": 0 },
            { "formula": "stairPieceDepth * 1000", "heading": "Depth / height (mm)", "aggregate": "first", "decimals": 0 },
            { "formula": "stairPieceThickness * 1000", "heading": "Thickness (mm)", "aggregate": "first", "decimals": 0 },
            { "formula": "stairPieceNosing * 1000", "heading": "Nosing (mm)", "aggregate": "first", "decimals": 0 },
            { "field": "stairPieceMaterial", "heading": "Finish", "aggregate": "first" },
            { "field": "stairPieceCount", "heading": "Count", "aggregate": "sum", "decimals": 0 },
            { "field": "stairPieceArea", "heading": "Area (m²)", "aggregate": "sum", "decimals": 2 }
          ]
        }
        """;

    sealed class Parts : IPartSource
    {
        public string Source => StairPieces.Source;
        public string Label => "Stair treads and risers";
        public IReadOnlyList<(string Key, string Label)> Fields =>
        [
            ("stairPiece", "Piece (tread, top tread, shaped tread, riser)"), ("stairPieceStep", "Step number, as the plan numbers it"),
            ("stairPieceFlight", "Flight (0: a shaped tread)"), ("stairPieceLength", "Length across the stair (m)"),
            ("stairPieceDepth", "Depth of a tread, height of a riser (m)"), ("stairPieceThickness", "Thickness (m)"),
            ("stairPieceMaterial", "Finish material"), ("stairPieceNosing", "Nosing on the tread (m)"), ("stairPieceArea", "Area, length × depth (m²)"),
            ("stairPieceShaped", "Shaped (a winder's, a spiral's), sized by its board"), ("stairPieceCount", "Count"),
            ("stairPieceRef", "Drawing reference: the stair's mark and the step number"), ("partLabel", "Piece in a few words"),
        ];

        public IEnumerable<ElementPart> PartsOf(IQueryContext query, Entity element) =>
            element.Class == IfcClass.Stair ? StairPieces.Of(query.Model, element).Select(p => Part(query.Model, element, p)) : [];
    }
}
