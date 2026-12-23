using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>One layer in a roof's custom compound buildup (bottom-to-top above the rafters or base plane).</summary>
public sealed record RoofLayer(string Material, double Thickness, string? Role = null, string? Name = null)
{
    public string DisplayName => Name is { Length: > 0 } n ? n : Material is { Length: > 0 } m ? m : Role is { Length: > 0 } r ? r : "Layer";
}

/// <summary>
/// A roof (adapted from BubbleBIM Pro's): an IfcRoof is its outline (the wall
/// line, storey-local, counter-clockwise) at the top of its storey, and its
/// rules. A shape (hip, gable, half-hip, shed, mansard, barrel, flat) gives each edge its kind;
/// the roof's pitch and overhang apply to every eave; <c>edges</c> (one entry
/// per edge, optional) overrides an edge's kind, pitch or overhang. A style
/// from the catalogue fills them all in. Everything else (planes, ridges,
/// hips, valleys, gables, the timber structure, gutters, downpipes, snow
/// guards) is derived from it, never stored.
/// </summary>
public static class Roof
{
    /// <summary>The fixed sections of the structure (m): wall plate, ridge beam, hip and valley rafters, purlins.</summary>
    public static readonly (double W, double D) WallPlate = (0.14, 0.14), RidgeBeam = (0.14, 0.20), HipRafter = (0.10, 0.20), Purlin = (0.14, 0.16);
    /// <summary>Battens and counter-battens between the rafters and the covering.</summary>
    public const double Battens = 0.04;
    /// <summary>
    /// Purlins on top of the rafters (forum topic 481, <c>purlinPosition: over</c>): rows this far apart up each slope
    /// (<c>purlinSpacing</c>), the first this far up from the eave (<c>purlinOffset</c>), both along the slope.
    /// </summary>
    public const double PurlinSpacing = 1.0, PurlinOffset = 0.1;

    /// <summary>The pitch (degrees) a roof takes when it says none.</summary>
    public const double DefaultPitch = 30;
    /// <summary>A roof without a structure: a solid deck under the covering, this thick unless the roof says (<c>deckThickness</c>).</summary>
    public const double Deck = 0.16;
    /// <summary>Rafter and chord sections: the old ones in cm, the Nordic ones in mm (said so).</summary>
    public static readonly string[] RafterSections = ["8x16", "10x16", "10x18", "10x20", "12x22", "45x95 mm", "45x120 mm", "45x145 mm", "45x170 mm", "45x195 mm", "45x220 mm", "45x245 mm", "70x220 mm"];
    /// <summary>Sections for purlins, ridge beams, and wall plates (cm, or mm); the small ones for purlins over the rafters (forum topic 481).</summary>
    public static readonly string[] BeamSections = ["6x8", "8x10", "10x16", "10x18", "10x20", "12x22", "14x14", "14x16", "14x20", "16x24", "45x70 mm", "45x95 mm", "45x145 mm", "45x170 mm", "45x195 mm", "45x220 mm", "45x245 mm", "70x220 mm"];
    /// <summary>The framing systems (decision 229): rafters on purlins, couples with collar ties, prefabricated trusses, or none (a deck).</summary>
    public static readonly string[] Structures = ["rafters", "collar", "trusses", "none"];
    public static readonly string[] TimberGrades = ["C14", "C16", "C18", "C24", "C30", "GL24h", "GL28h", "GL30c"];

    /// <summary>A section written "8x16" (cm) or "45x195 mm": its width and depth in metres; the fallback when it reads as neither.</summary>
    public static (double W, double D) Section(string? text, (double W, double D) fallback)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"^(\d+)x(\d+)( mm)?$");
        if (!m.Success) return fallback;
        var unit = m.Groups[3].Success ? 0.001 : 0.01;
        // Digits past an int's range ("99999999999x16") read as a number too large for a section: the fallback.
        if (!long.TryParse(m.Groups[1].Value, out var w) || !long.TryParse(m.Groups[2].Value, out var d) || w > 100_000 || d > 100_000) return fallback;
        return (w * unit, d * unit);
    }

    /// <summary>A section as laid: on edge as written (width across, depth up), or flat, turned 90° (the two swapped).</summary>
    public static (double W, double D) Laid((double W, double D) section, bool flat) => flat ? (section.D, section.W) : section;

    /// <summary>
    /// A roof read from the model: its outline, its rules, the height of its
    /// wall plates' underside (the storey's top + the eave offset). Its planes
    /// are the rafters' underside, which rests on the plates.
    /// </summary>
    public sealed record Resolved(Entity Roof, IReadOnlyList<Vec2> Outline, IReadOnlyList<EdgeRule> Rules, double PlateZ, IReadOnlyList<int>? EdgeOf = null)
    {
        public int LogicalEdge(int i) => EdgeOf != null && i >= 0 && i < EdgeOf.Count ? EdgeOf[i] : i;
        public bool Flat => Roof.Str("shape") == "flat";
        /// <summary>A barrel vault: a circular arc between its two eaves, <see cref="Rise"/> high at the crown (a quarter of the span when not said).</summary>
        public bool Barrel => Roof.Str("shape") == "barrel";
        public double? Rise => Roof.NumOrNull("rise");
        /// <summary>A mansard's upper tier: from where the steep eaves have come in by the inset, at the upper pitch.</summary>
        public Mansard? Mansard => Roof.Str("shape") != "mansard" ? null : new Mansard(
            Roof.NumOrNull("upperPitch") ?? 30,
            (Roof.NumOrNull("mansardInset") ?? 1.0) * Math.Tan((Roof.NumOrNull("pitch") ?? DefaultPitch) * Math.PI / 180));
        /// <summary>Whether it has a timber structure (rafters on plates); otherwise a deck under the covering (a vault is always a deck).</summary>
        public bool Framed => !Flat && !Barrel && Roof.Str("structure") != "none";
        /// <summary>The framing system: rafters (on purlins, with a ridge beam), collar (couples with collar ties) or trusses.</summary>
        public string Scheme => Roof.Str("structure") is "collar" or "trusses" ? Roof.Str("structure")! : "rafters";
        public string Grade => Roof.Str("timberGrade") is { Length: > 0 } g ? g : "C24";
        /// <summary>The trusses' webs.</summary>
        public (double W, double D) Web => Section(Roof.Str("webSection"), (Rafter.W, 0.095));
        /// <summary>The covering chosen, as thick as the roof says (<c>coveringThickness</c>, a foreign roof's, decision 334), else the catalogue's.</summary>
        public RoofCatalog.Covering Covering => RoofCatalog.CoveringOf(Roof.Str("covering")) is var c && Roof.NumOrNull("coveringThickness") is { } t && t > 0.001 ? c with { Thickness = t } : c;
        public (double W, double D) Rafter => Section(Roof.Str("rafterSection"), (0.08, 0.16));
        /// <summary>
        /// Configurable sections for wall plates, ridge beams, purlins, and collar ties (defaulting to the standard sections), each
        /// as it is laid: on edge, or flat when the roof says so (<c>plateFlat</c>, <c>ridgeFlat</c>, <c>purlinFlat</c>,
        /// <c>collarFlat</c>; forum round 26.11.2026, R1), its width and depth then swapped for every use of it.
        /// </summary>
        public (double W, double D) WallPlateSection => Laid(Section(Roof.Str("plateSection"), WallPlate), Roof.Bool("plateFlat"));
        public (double W, double D) RidgeBeamSection => Laid(Section(Roof.Str("ridgeSection"), RidgeBeam), Roof.Bool("ridgeFlat"));
        public (double W, double D) PurlinSection => Laid(Section(Roof.Str("purlinSection"), Purlin), Roof.Bool("purlinFlat"));
        public (double W, double D) CollarSection => Laid(Section(Roof.Str("collarSection"), Rafter), Roof.Bool("collarFlat"));
        /// <summary>
        /// Purlins on top of the rafters, chords or couples (forum topic 481): the covering rests on them, in place of the battens;
        /// under (the default), they carry the rafters as before.
        /// </summary>
        public bool PurlinsOver => Framed && Roof.Str("purlinPosition") == "over";
        /// <summary>What lies on the rafters under the covering or the layers: the purlins over them, else nothing of the frame.</summary>
        double OverRafters => PurlinsOver ? PurlinSection.D : 0;
        /// <summary>The planes' height over the wall line: on the plates when framed.</summary>
        public double BaseZ => PlateZ + (Framed ? WallPlateSection.D : 0);
        /// <summary>A roof without framing: its deck's thickness (decision 329), the roof's own, else 16 cm.</summary>
        public double DeckThickness => Roof.NumOrNull("deckThickness") is { } t && t > 0.005 ? t : Deck;
        /// <summary>Custom multi-layer buildup (bottom-to-top above the rafters or base plane); empty for legacy covering + structure roofs.</summary>
        public IReadOnlyList<RoofLayer> Layers { get; } = LayersOf(Roof);
        public bool HasLayers => Layers.Count > 0;
        /// <summary>Where the first custom layer starts along the slope normal: above the rafters when framed, else on the base plane.</summary>
        public double BaseLayerOffset => Framed ? Rafter.D + OverRafters : 0;
        /// <summary>From the planes to the covering's underside: rafters and battens, or the deck (or rafters alone when custom layers are present).</summary>
        public double StructureDepth => HasLayers ? (Framed ? Rafter.D + OverRafters : Layers.Sum(l => l.Thickness)) : (Framed ? Rafter.D + (PurlinsOver ? OverRafters : Battens) : DeckThickness);
        public double Thickness => HasLayers ? BaseLayerOffset + Layers.Sum(l => l.Thickness) : StructureDepth + Covering.Thickness;
    }

    /// <summary>Custom layers on a roof (bottom-to-top above the rafters or base plane); empty for a standard covering + structure roof.</summary>
    public static IReadOnlyList<RoofLayer> LayersOf(Entity roof)
    {
        if (roof.Attrs["layers"] is not JsonArray arr || arr.Count == 0) return [];
        var o = new List<RoofLayer>(arr.Count);
        foreach (var item in arr.OfType<JsonObject>())
        {
            if (Json.Number(item["thickness"]) is not { } t || !double.IsFinite(t) || t <= 1e-6) continue;
            var mat = ((string?)item["material"] ?? "").Trim();
            var role = ((string?)item["role"])?.Trim();
            var name = ((string?)item["name"])?.Trim();
            o.Add(new RoofLayer(mat, t, string.IsNullOrEmpty(role) ? null : role, string.IsNullOrEmpty(name) ? null : name));
        }
        return o;
    }

    /// <summary>A roof's logical corners (its <c>contour</c>); curved edges are kept in <c>arcs</c> (<see cref="ArcOutline"/>) and discretized in <see cref="Resolve"/>.</summary>
    public static IReadOnlyList<Vec2> Contour(Entity roof) => Slabs.Corners(roof);

    public static Resolved? Resolve(Entity roof, IModelView m)
    {
        var corners = Contour(roof);
        if (corners.Count < 3) return null;
        var storey = Spatial.StoreyOf(m, roof.Id);
        var plateZ = (storey?.Num("elevation") ?? 0) + WallTop.StoreyHeight(storey) + roof.Num("eaveOffset");
        var logicalRules = Rules(roof, corners);
        if (Slabs.Rises(roof) is not { } rises)
            return new Resolved(roof, corners, logicalRules, plateZ);
        var edgeOf = new List<int>();
        var outline = ArcOutline.Points(corners, rises, edgeOf);
        var rules = edgeOf.Select(i => logicalRules[i]).ToList();
        return new Resolved(roof, outline, rules, plateZ, edgeOf);
    }

    /// <summary>
    /// How the eaves are cut (decision 882, A4): <c>plumb</c> (the default, a vertical fascia face) or <c>square</c> to the slope
    /// (Archicad's Perpendicular edge), the roof's own or an edge's (<c>edges[i].eaveCut</c>). Only the roof's planes and their
    /// layers are cut so; a framed roof's rafters keep their own tails.
    /// </summary>
    public const string EaveCutKey = "eaveCut";

    /// <summary>The rule of every edge: the shape's kinds, the roof's pitch and overhang, each edge's overrides.</summary>
    public static List<EdgeRule> Rules(Entity roof, IReadOnlyList<Vec2> outline)
    {
        var n = outline.Count;
        var shape = roof.Str("shape") ?? "hip";
        var pitch = roof.NumOrNull("pitch") ?? DefaultPitch;
        var overhang = roof.NumOrNull("overhang") ?? 0.5;
        var rake = roof.NumOrNull("gableOverhang") ?? 0.3;
        var kinds = Kinds(shape, outline, roof.Str("ridgeDirection") ?? "auto", (int)(roof.NumOrNull("lowEdge") ?? -1), roof.Bool("shedFlip"));
        var overrides = roof.Attrs["edges"] as JsonArray;
        // A half-hip roof's gables are half-hipped: the hip at its own pitch (the roof's when not said), its height from foot to ridge.
        var halfHip = shape == HalfHipShape;
        var hipPitch = roof.NumOrNull(HipPitchKey) ?? pitch;
        var hipHeight = roof.NumOrNull(HipHeightKey);
        return Enumerable.Range(0, n).Select(i =>
        {
            var o = overrides is { } arr && i < arr.Count ? arr[i] as JsonObject : null;
            var named = (string?)o?["kind"];
            var kind = named switch { "gable" or HalfHipShape => EdgeKind.Gable, "eave" => EdgeKind.Eave, _ => kinds[i] };
            var p = Json.Number(o?["pitch"]) ?? pitch;
            var oh = Json.Number(o?["overhang"]) ?? (kind == EdgeKind.Gable ? rake : overhang);
            // An eave square by its own say or the roof's; a gable only by its own (decision 1402: a free leaning plate's high end, square to its slope).
            var square = kind == EdgeKind.Eave ? ((string?)o?["eaveCut"] ?? roof.Str(EaveCutKey)) == "square" : (string?)o?["eaveCut"] == "square";
            // An edge is half-hipped when it says so, or is a gable of a half-hip roof it does not say is a plain gable.
            var hip = kind == EdgeKind.Gable && (named == HalfHipShape || (halfHip && named != "gable"))
                ? new HalfHip(Json.Number(o?[HipPitchKey]) ?? hipPitch, Json.Number(o?[HipHeightKey]) ?? hipHeight)
                : null;
            return new EdgeRule(kind, p, oh, square, hip);
        }).ToList();
    }

    /// <summary>The half-hip shape (Krüppelwalm), also an edge's kind in <c>edges</c>; its hips' pitch and height (foot to ridge).</summary>
    public const string HalfHipShape = "halfhip", HipPitchKey = "hipPitch", HipHeightKey = "hipHeight";

    /// <summary>
    /// The kind of every edge for a shape. Hip: all eaves. Shed: one eave (the
    /// low edge: chosen, else the longest of the edges along the ridge direction
    /// when it is x or y, else the longest), gables elsewhere; flipped, the edge
    /// across from it (the parallel one farthest off). Gable: an edge is a
    /// gable when it is an END — both its corners convex and it is no longer than
    /// either neighbour (a rectangle's short sides, an L's arm ends); on a quad
    /// the ridge direction can pick the pair.
    /// </summary>
    public static EdgeKind[] Kinds(string shape, IReadOnlyList<Vec2> outline, string ridgeDirection = "auto", int lowEdge = -1, bool flip = false)
    {
        var n = outline.Count;
        double Len(int i) => (outline[(i + 1) % n] - outline[i]).Length;
        var kinds = Enumerable.Repeat(EdgeKind.Eave, n).ToArray();
        switch (shape)
        {
            case "shed":
                var low = lowEdge >= 0 && lowEdge < n ? lowEdge : ShedLow(outline, ridgeDirection);
                if (flip) low = Across(outline, low);
                for (var i = 0; i < n; i++) if (i != low) kinds[i] = EdgeKind.Gable;
                break;
            case "gable":
            case HalfHipShape:
            case "barrel":
                var ccw = Polygon2.SignedArea(outline) > 0;
                bool Convex(int v)
                {
                    var (a, b, c) = (outline[(v + n - 1) % n], outline[v], outline[(v + 1) % n]);
                    return Vec2.Cross(b - a, c - b) > 0 == ccw;
                }
                if (n == 4 && ridgeDirection is "x" or "y")
                {
                    for (var i = 0; i < n; i++)
                    {
                        var d = outline[(i + 1) % n] - outline[i];
                        var alongY = Math.Abs(d.Y) > Math.Abs(d.X);
                        if (alongY == (ridgeDirection == "x")) kinds[i] = EdgeKind.Gable;
                    }
                    break;
                }
                for (var i = 0; i < n; i++)
                    if (Convex(i) && Convex((i + 1) % n) && Len(i) <= Len((i + n - 1) % n) + 1e-9 && Len(i) <= Len((i + 1) % n) + 1e-9)
                        kinds[i] = EdgeKind.Gable;
                // A square: one pair, not all four.
                if (kinds.All(k => k == EdgeKind.Gable)) for (var i = 1; i < n; i += 2) kinds[i] = EdgeKind.Eave;
                break;
        }
        return kinds;
    }

    /// <summary>
    /// A shed's low edge by itself: with the ridge along x (or y), the longest edge running that way, the
    /// lowest of equals (falling towards −y, or −x); otherwise the longest edge.
    /// </summary>
    static int ShedLow(IReadOnlyList<Vec2> outline, string ridgeDirection)
    {
        var n = outline.Count;
        Vec2 D(int i) => outline[(i + 1) % n] - outline[i];
        var all = Enumerable.Range(0, n).ToList();
        if (ridgeDirection is not ("x" or "y")) return all.MaxBy(i => D(i).Length);
        var alongX = ridgeDirection == "x";
        var along = all.Where(i => alongX ? Math.Abs(D(i).X) > Math.Abs(D(i).Y) : Math.Abs(D(i).Y) > Math.Abs(D(i).X)).ToList();
        if (along.Count == 0) return all.MaxBy(i => D(i).Length);
        var longest = along.Max(i => Math.Abs(alongX ? D(i).X : D(i).Y));
        return along.Where(i => Math.Abs(alongX ? D(i).X : D(i).Y) >= longest - 1e-6)
            .MinBy(i => alongX ? outline[i].Y + D(i).Y / 2 : outline[i].X + D(i).X / 2);
    }

    /// <summary>The edge across the outline from edge <paramref name="i"/>: of those parallel to it (within 10°), the one farthest from its line; itself when there is none.</summary>
    static int Across(IReadOnlyList<Vec2> outline, int i)
    {
        var n = outline.Count;
        var a = outline[i];
        var u = (outline[(i + 1) % n] - a).Normalized();
        var best = i;
        var far = 1e-6;
        for (var j = 0; j < n; j++)
        {
            if (j == i) continue;
            var d = outline[(j + 1) % n] - outline[j];
            if (d.Length < 1e-9 || Math.Abs(Vec2.Cross(u, d.Normalized())) > Math.Sin(10 * Math.PI / 180)) continue;
            var off = Math.Abs(Vec2.Cross(u, outline[j] + d * 0.5 - a));
            if (off > far) { far = off; best = j; }
        }
        return best;
    }

    /// <summary>A timber member's section as the schedule writes it: width × depth in mm.</summary>
    public static string TimberSection(RoofParts.Member m) => $"{Math.Round(m.Width * 1000)}x{Math.Round(m.Depth * 1000)} mm";

    /// <summary>Why the roof's rules do not build (the solver's reason), or null.</summary>
    public static string? Problem(Resolved r) =>
        r.Flat ? null
        // A barrel's ends are plain gables (its solve has no hips): a half-hipped edge is refused, not dropped.
        : r.Barrel && r.Rules.Any(x => x.Hip != null) ? "A barrel roof's ends are gables; a half-hip needs a pitched roof."
        // A mansard's break is inset from the rules as given: a half-hip is refused there too.
        : r.Mansard != null && r.Rules.Any(x => x.Hip != null) ? RoofSolver.MansardHalfHip
        : r.Barrel ? RoofSolver.BarrelProblem(r.Outline, r.Rules, r.Rise) : RoofSolver.Problem(r.Outline, r.Rules);

    /// <summary>The solved roof in the world: planes, gables and lines lifted to the wall plate. Null with a problem when the rules do not build.</summary>
    public static (RoofShape? Shape, string? Problem) Solve(Resolved r)
    {
        if (r.Flat) return (null, null);
        try { return (RoofCurves.WithoutCreases(r, SolveShapeOnly(r.Outline, r.Rules, r.BaseZ, r.Barrel, r.Rise, r.Mansard)), null); }
        catch (ArgumentException e) { return (null, e.Message); }
    }

    static RoofShape SolveShapeOnly(IReadOnlyList<Vec2> outline, IReadOnlyList<EdgeRule> rules, double baseZ, bool barrel, double? rise, Mansard? mansard)
    {
        var s = barrel ? RoofSolver.SolveBarrel(outline, rules, rise) : RoofSolver.Solve(outline, rules, mansard);
        Vec3 Up(Vec3 p) => p with { Z = p.Z + baseZ };
        return new RoofShape(
            s.Planes.Select(p => p with { Points = p.Points.Select(Up).ToArray() }).ToList(),
            s.Gables.Select(x => (x.Edge, x.Points.Select(Up).ToArray())).ToList(),
            s.Lines.Select(l => l with { A = Up(l.A), B = Up(l.B) }).ToList(),
            s.Outline, s.Rules, s.Arc is { } arc ? arc with { Zc = arc.Zc + baseZ } : null);
    }

    /// <summary>
    /// Per-edge extension offsets for layer <paramref name="layerIndex"/> in oriented outline order (matching <see cref="RoofShape.Outline"/>).
    /// Null when every edge has zero offset.
    /// </summary>
    public static double[]? LayerOffsets(Resolved r, int layerIndex)
    {
        var extents = LayerExtents.Of(r.Roof);
        if (extents.Count == 0) return null;
        // An extent names the roof's own edge: a curved edge's chords all take its offset (decision 741).
        var logical = r.EdgeOf != null ? Contour(r.Roof).Count : r.Outline.Count;
        var dl = LayerExtents.SlabDistances(extents, layerIndex, logical, x => x.Offset);
        if (dl == null) return null;
        var d = Enumerable.Range(0, r.Outline.Count).Select(k => r.LogicalEdge(k) is var l && l >= 0 && l < dl.Length ? dl[l] : 0).ToArray();
        var pts = r.Outline.ToList();
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
        var n = pts.Count;
        if (n >= 3 && Polygon2.SignedArea(pts) < 0)
            d = Enumerable.Range(0, n).Select(j => d[(2 * n - 2 - j) % n]).ToArray();
        return d;
    }

    /// <summary>A flat roof layer's footprint in plan after applying its unlocked edge extensions; null if degenerate.</summary>
    public static Vec2[]? LayerEaveOutline(Resolved r, int layerIndex)
    {
        var (pts, rules) = RoofSolver.Orient(r.Outline, r.Rules);
        var d = LayerOffsets(r, layerIndex);
        var oh = d == null ? rules.Select(x => x.Overhang).ToArray() : Enumerable.Range(0, pts.Count).Select(i => rules[i].Overhang + d[i]).ToArray();
        var poly = RoofSolver.OffsetEdges(pts, oh);
        return Polygon2.SignedArea(poly) > 1e-6 && LayerExtents.Simple(poly) ? poly : null;
    }

    /// <summary>
    /// The solved roof shape for a single layer after applying its unlocked edge extensions (<c>layerExtents</c>).
    /// Returns <paramref name="baseShape"/> when the layer has no extensions.
    /// </summary>
    public static RoofShape LayerShape(Resolved r, RoofShape baseShape, int layerIndex, List<string>? diags = null)
    {
        if (LayerOffsets(r, layerIndex) is not { } d) return baseShape;
        var n = baseShape.Outline.Count;
        var rules = baseShape.Rules;
        var extRules = Enumerable.Range(0, n).Select(i => rules[i] with { Overhang = Math.Max(0, rules[i].Overhang + d[i]) }).ToList();
        RoofShape? solved = null;
        var problem = r.Barrel ? RoofSolver.BarrelProblem(baseShape.Outline, extRules, r.Rise) : RoofSolver.Problem(baseShape.Outline, extRules);
        if (problem == null)
        {
            try { solved = SolveShapeOnly(baseShape.Outline, extRules, r.BaseZ, r.Barrel, r.Rise, r.Mansard); }
            catch (ArgumentException) { solved = null; }
        }
        if (solved == null)
        {
            diags?.Add($"Layer {layerIndex + 1}: its edge extensions could not be built; using the roof's outline.");
            return baseShape;
        }
        var planes = solved.Planes.ToList();
        for (var i = 0; i < n; i++)
        {
            var netOh = rules[i].Overhang + d[i];
            if (netOh >= -1e-9) continue;
            var a = solved.Outline[i];
            var b = solved.Outline[(i + 1) % n];
            var nIn = (b - a).Normalized().Perp;
            for (var pi = 0; pi < planes.Count; pi++)
            {
                if (rules[i].Kind == EdgeKind.Eave && planes[pi].Edge != i) continue;
                var clipped = RoofSolver.ClipHalf(planes[pi].Points, q => Vec2.Dot(q.Xy - a, nIn) + netOh);
                planes[pi] = planes[pi] with { Points = clipped };
            }
        }
        return solved with { Planes = planes };
    }

    /// <summary>A barrel roof's span: between the two eaves the shape gives the outline; null when it has no such pair.</summary>
    public static double? BarrelSpan(IReadOnlyList<Vec2> outline)
    {
        var (pts, rs) = RoofSolver.Orient(outline, Kinds("barrel", outline).Select(k => new EdgeRule(k, 30, 0)).ToList());
        if (RoofSolver.BarrelProblem(pts, rs, null) != null) return null;
        var i = Enumerable.Range(0, 4).First(k => rs[k].Kind == EdgeKind.Eave);
        return Vec2.Dot(pts[i + 2] - pts[i], (pts[i + 1] - pts[i]).Normalized().Perp);
    }

    /// <summary>Where the roof stops in plan: each eave at its overhang, each gable at its rake (counter-clockwise).</summary>
    public static Vec2[] EaveOutline(Resolved r)
    {
        var (pts, rules) = RoofSolver.Orient(r.Outline, r.Rules);
        return RoofSolver.OffsetEdges(pts, rules.Select(x => x.Overhang).ToArray());
    }

    /// <summary>Gutters, downpipes and snow guards share a colour: the gutters' own, else their material's.</summary>
    static string MetalColor(Entity roof) => roof.Str("gutterColor") is { Length: > 0 } c ? c : roof.Str("gutterMaterial") switch
    {
        "copper" => "#b87333", "zinc_titanium" => "#8c9399", "painted" => "#3c4247", _ => "#a9b0b6",
    };

    /// <summary>
    /// The roof's body: <see cref="Whole"/>, less where it meets another roof (<see cref="RoofJunctions"/>, decision 847), which
    /// takes the boolean library; without services (what the roof cuts walls with) it is whole.
    /// </summary>
    public static ElementGeometry? Geometry(Entity roof, IModelView m, IServices? services = null)
    {
        // Where it meets the other roofs, worked out once (decisions 847, 4230, 4310): what they take from it, what of it a roof
        // trimmed to it covers, and where it is trimmed to a main roof, its seats and valleys.
        var resolved = Resolve(roof, m);
        var solved = resolved == null || resolved.Flat ? null : Solve(resolved).Shape;
        var j = resolved == null ? RoofJunctions.Junction.None : RoofJunctions.Of(resolved, solved, m);
        var g = Whole(roof, m, services, j);
        if (g == null || g.Parts.Count == 0 || services == null || resolved is not { } r) return g;
        var shape = solved;
        var cuts = j.Cuts;
        // What a roof trimmed to this one covers (decision 4230): its lines there hidden in plan, and what lies over its structure
        // taken away there (the user's choice of 22.12.2026, decision 4301), its structure whole under the wing.
        var covered = j.Covered;
        // Its cut-outs across a ridge, a hip or a valley (decision 4201): the roof opened through over each one's outline.
        var through = shape == null || r.Barrel ? [] : RoofCutouts.ThroughOf(roof, shape, m);
        if (cuts.Count == 0 && through.Count == 0 && covered.Count == 0 && j.Seats.Count == 0) return g;
        var plan = g.Plan == null ? null : RoofJunctions.Plan(g.Plan, r, shape, [.. cuts, .. covered, .. RoofCutouts.ThroughCuts(through)]);
        if (services.Get<ISolidBooleans>() is not { } booleans)
            return g with { Plan = plan, Diagnostics = [.. g.Diagnostics ?? [], cuts.Count + covered.Count > 0 ? "Where it meets another roof it needs the boolean library (manifold), missing here." : "A cut-out across a ridge, a hip or a valley needs the boolean library (manifold), missing here."] };
        var diags = new List<string>();
        var parts = RoofJunctions.Apply(g.Parts, cuts, booleans, diags);
        // Its framing over a main roof sits on it (decision 4310): the jacks' feet on the valley boards, the ridge beam's end on its slope.
        parts = RoofJunctions.Seated(parts, j.Seats, booleans, diags);
        parts = RoofJunctions.Uncover(parts, r, covered, booleans, diags);
        if (through.Count > 0) parts = RoofCutouts.Open(parts, through, booleans, diags);
        return g with { Parts = parts, Plan = plan, Diagnostics = diags.Count > 0 ? [.. g.Diagnostics ?? [], .. diags] : g.Diagnostics };
    }

    /// <summary>The roof's body by itself, as if no other roof were near.</summary>
    static ElementGeometry? Whole(Entity roof, IModelView m, IServices? services, RoofJunctions.Junction j)
    {
        var diags = new List<string>();
        var r = Resolve(roof, m);
        if (r == null) return new ElementGeometry([], Diagnostics: ["A roof needs at least 3 corners."]);
        var parts = new List<GeometryPart>();
        var plan = new List<PlanItem>();
        var eaves = EaveOutline(r);
        plan.Add(new PlanItem("overhead", true, eaves));
        // The covering's material (decision 328): elevations and sections hatch it, IFC and the takeoff carry it; its colour in 3D.
        var coveringMaterial = RoofCoverings.MaterialOf(roof, m);
        var coveringColor = RoofCoverings.ColorOf(roof, m, r.Covering);
        // Without framing the deck is a part of its own under the covering (decision 329), each of its material.
        GeometryPart DeckPart(Solid s) => new("Deck", RoofCoverings.DeckColorOf(roof, m), s, RoofCoverings.DeckMaterialOf(roof, m), "deck");
        if (r.Flat)
        {
            if (r.HasLayers)
            {
                var from = r.BaseZ;
                // Falls (decision 1153): the falls layer laid to its grade, the layers over it riding on it; the rest level as before.
                var falls = RoofFalls.Solve(r, diags);
                var meshes = new Dictionary<IReadOnlyList<Vec2>, PlanMesh?>(ReferenceEqualityComparer.Instance);
                for (var li = 0; li < r.Layers.Count; li++)
                {
                    var layer = r.Layers[li];
                    var footprint = LayerEaveOutline(r, li) ?? eaves;
                    var matId = layer.Material.Length > 0 ? Materials.Find(m, layer.Material)?.Id ?? layer.Material : null;
                    var color = layer.Material.Length > 0 ? Materials.ColorOf(m, matId) : "#c9ced6";
                    var mesh = falls != null && li >= falls.Spec.Layer ? meshes.TryGetValue(footprint, out var known) ? known : meshes[footprint] = falls.Mesh(footprint) : null;
                    var (z0, lj) = (from, li);
                    var solid = mesh != null
                        ? mesh.Body(i => z0 + falls!.Shift(lj, false, mesh.Values[i][0]), i => z0 + layer.Thickness + falls!.Shift(lj, true, mesh.Values[i][0]), $"layer:{li}")
                        : Prism.ExtrudeFootprint(footprint, from, layer.Thickness, $"layer:{li}");
                    if (solid != null) parts.Add(new GeometryPart(layer.DisplayName, color, solid, matId, $"layer:{li}"));
                    from += layer.Thickness;
                }
            }
            else
            {
                if (Prism.ExtrudeFootprint(eaves, r.BaseZ, r.StructureDepth, "deck") is { } deck) parts.Add(DeckPart(deck));
                if (Prism.ExtrudeFootprint(eaves, r.BaseZ + r.StructureDepth, r.Covering.Thickness, "covering") is { } slab) parts.Add(new GeometryPart("Covering", coveringColor, slab, coveringMaterial, "covering"));
            }
            return diags.Count > 0 ? new ElementGeometry(parts, plan, r.Outline, diags) : new ElementGeometry(parts, plan, r.Outline);
        }
        var (shape, problem) = Solve(r);
        if (shape == null) return new ElementGeometry([], plan, r.Outline, [problem ?? "The roof cannot be solved."]);
        // The covering's least pitch: the project's rule pack's, else the catalogue's (docs/plan-user-extensibility.md §5.4).
        var minPitch = RoofRuleSection.MinPitch(m, r.Covering);
        if (!r.HasLayers && !r.Barrel && r.Rules.Any(x => x.Kind == EdgeKind.Eave && x.Pitch < minPitch))
            diags.Add($"{r.Covering.Id} needs a pitch of at least {minPitch:0}°.");

        // Each plane as the covering's body, over the rafters and battens (or the deck), vertically, so planes of one pitch share their hips and ridges.
        // A vault's strips go out along the circle's radius instead, so they meet on their shared edges.
        // Those a roof trimmed to this one covers wholly left out (decision 4316): they would open into the wing's attic.
        IReadOnlyList<RoofOpenings.Placed> openings = r.Barrel ? [] : j.Built(RoofOpenings.Place(roof, shape, m, diags), diags);
        if (r.Barrel && RoofOpenings.Of(roof).Any()) diags.Add("A barrel roof takes no roof windows, dormers or cut-outs yet: they are left out.");
        if (r.HasLayers)
        {
            var from = r.BaseLayerOffset;
            for (var li = 0; li < r.Layers.Count; li++)
            {
                var layer = r.Layers[li];
                var lShape = LayerShape(r, shape, li, diags);
                var tag = $"layer:{li}";
                var matId = layer.Material.Length > 0 ? Materials.Find(m, layer.Material)?.Id ?? layer.Material : null;
                var color = layer.Material.Length > 0 ? Materials.ColorOf(m, matId) : "#c9ced6";
                var band = Slopes(r, lShape, openings, from, layer.Thickness, tag);
                if (band.Count > 0)
                    parts.Add(new GeometryPart(layer.DisplayName, color, Openings.Combine([.. band.Select(x => x.Solid)], tag), matId, tag) { Pieces = Pieces(r, band, layer.DisplayName) });
                from += layer.Thickness;
            }
        }
        else
        {
            if (!r.Framed && Slopes(r, shape, openings, 0, r.StructureDepth, "deck") is { Count: > 0 } deckBody)
                parts.Add(DeckPart(Openings.Combine([.. deckBody.Select(x => x.Solid)], "deck")) with { Pieces = Pieces(r, deckBody, "Deck") });
            var covering = Slopes(r, shape, openings, r.StructureDepth, r.Covering.Thickness, "covering");
            if (covering.Count > 0)
                parts.Add(new GeometryPart("Covering", coveringColor, Openings.Combine([.. covering.Select(x => x.Solid)], "covering"), coveringMaterial, "covering") { Pieces = Pieces(r, covering, "Covering") });
        }

        // Its roof windows and dormers, as parts of it.
        var (frames, glass, dormerWalls, dormerRoofs) = (new List<Solid>(), new List<Solid>(), new List<Solid>(), new List<Solid>());
        foreach (var o in openings)
        {
            if (o.Opening.Kind == RoofOpening.Window)
            {
                var (f, g, pi) = RoofOpenings.WindowGeometry(o, r.Framed ? r.StructureDepth + r.Covering.Thickness : r.Thickness);
                frames.AddRange(f); glass.AddRange(g); plan.Add(pi);
            }
            else if (o.Opening.Kind == RoofOpening.Dormer)
            {
                var (w, rf, g, pi) = RoofOpenings.DormerGeometry(o, r.Covering.Thickness);
                dormerWalls.AddRange(w); dormerRoofs.AddRange(rf); glass.AddRange(g); plan.Add(pi);
            }
        }
        // Its cut-outs (decision 1155): each one's floor, cheeks, parapet, railing, flashing (and back wall, when not a wall of its own).
        foreach (var o in openings.Where(x => x.Cutout != null))
        {
            var (cp, pi) = RoofCutouts.Geometry(o, roof, m);
            parts.AddRange(cp);
            plan.Add(pi);
        }
        // Those across a ridge, a hip or a valley (decision 4200): no balcony, their outline in plan.
        foreach (var o in openings.Where(x => x.Outline != null)) plan.Add(new PlanItem("overhead", true, [.. o.Outline!]));
        if (frames.Count > 0) parts.Add(new GeometryPart("Roof windows", "#3c4247", Openings.Combine(frames, "roof-windows"), null, "roof-windows"));
        if (dormerWalls.Count > 0) parts.Add(new GeometryPart("Dormer walls", "#ece8df", Openings.Combine(dormerWalls, "dormer-walls"), null, "dormer-walls"));
        if (dormerRoofs.Count > 0) parts.Add(new GeometryPart("Dormer roofs", coveringColor, Openings.Combine(dormerRoofs, "dormer-roofs"), coveringMaterial, "dormer-roofs"));
        if (glass.Count > 0) parts.Add(new GeometryPart("Glass", "#9cc7e6", Openings.Combine(glass, "glass"), null, "glass"));

        // Every timber member a part of its own (decision 229): a truss's under "truss:<n>:", the rest under "timber:". Where the roof
        // is trimmed to a main roof (decision 4310), its jack rafters, the valley boards, each member as long as what is left of it.
        foreach (var (mb, key, body) in RoofJunctions.Framing(r, shape, m, openings, j))
        {
            var label = RoofParts.LabelOf(mb);
            parts.Add(new GeometryPart($"{label} {TimberSection(mb)}", "#b98a5a", body, null, key)
            {
                PropertySet = "Lapin_Timber",
                Properties = [("Role", label), ("Section", TimberSection(mb)), ("Grade", r.Grade), ("Length", Math.Round(mb.Length, 3).ToString(System.Globalization.CultureInfo.InvariantCulture))],
            });
        }
        // A metal valley along each valley where it meets a main roof (decision 4312), lying on the two coverings.
        var valleys = RoofJunctions.ValleySpec.Of(roof);
        if (valleys.Flashing)
            for (var k = 0; k < j.Valleys.Count; k++)
                if (RoofJunctions.Flashing(j.Valleys[k], valleys, "valley-flashing") is { Count: > 0 } sheet)
                    parts.Add(new GeometryPart($"Valley flashing {Math.Round(valleys.FlashingWidth * 1000)} mm", MetalColor(roof), Openings.Combine(sheet, "valley-flashing"), null, $"{RoofJunctions.FlashingKey}{k + 1}")
                    { Ifc = new PartIfcClass("IfcCovering", "USERDEFINED", "Valley flashing") });

        // The boards closing the overhangs (forum topic 482): fascias, soffits, bargeboards, each a part of its material.
        if (RoofParts.EavesBoards(r, shape, openings) is { Count: > 0 } boards)
        {
            var es = RoofParts.EavesSpec.Of(r);
            var bc = new Dictionary<string, int>();
            foreach (var b in boards)
            {
                if (b.Body is not { } body) continue;
                var k = bc[b.Role] = bc.GetValueOrDefault(b.Role) + 1;
                var (field, label, color, ifc) = b.Role switch
                {
                    "fascia" => ("fasciaMaterial", $"Fascia board {Math.Round(es.T * 1000)}x{Math.Round(es.H * 1000)} mm", "#b98a5a", new PartIfcClass("IfcMember", "USERDEFINED", "Fascia board")),
                    "barge" => ("fasciaMaterial", $"Bargeboard {Math.Round(es.T * 1000)}x{Math.Round(es.H * 1000)} mm", "#b98a5a", new PartIfcClass("IfcMember", "USERDEFINED", "Bargeboard")),
                    _ => ("soffitMaterial", $"Soffit {Math.Round(es.SoffitT * 1000)} mm", "#e6e0d4", new PartIfcClass("IfcCovering", "CEILING", "Soffit")),
                };
                var mat = roof.Str(field) is { Length: > 0 } name ? Materials.Find(m, name)?.Id : null;
                parts.Add(new GeometryPart(label, mat != null ? Materials.ColorOf(m, mat) : color, body, mat, $"{b.Role}:{k}") { Ifc = ifc });
            }
        }

        // Gutters with their parameters, each a part (IfcPipeSegment GUTTER); the automatic downpipes, each a part, until they
        // are made elements of their own (decision 235), which then draw themselves.
        var metal = MetalColor(roof);
        var gutters = RoofParts.Gutters(r, shape);
        var spec = Drainage.Spec.Of(roof);
        // Under a roof trimmed to this one its gutter is gone: a downpipe there moves to what is left of it, or goes (decision 4315).
        var outlets = RoofJunctions.Drained(Drainage.Outlets(m, r, gutters), gutters, j.Covered, diags);
        // A curved eave's chords are one run: each falls to the run's outlets (decision 741).
        var runs = Drainage.RunPlaces(gutters, r, outlets.Select(x => (x.Gutter, x.Station)));
        // A run one gutter part, however many chords it lies on, named by its first (a straight roof's gutters are runs of one, as before).
        foreach (var run in Drainage.Runs(gutters, r))
        {
            var body = run.SelectMany(gi => Drainage.Gutter(gutters[gi], spec, runs[gi], "gutter")).ToList();
            if (body.Count > 0) parts.Add(new GeometryPart(spec.Box ? "Box gutter" : "Half-round gutter", metal, Openings.Combine(body, "gutter"), null, $"gutter:{run[0] + 1}"));
        }
        var ground = Drainage.GroundAt(m, services);
        var auto = 0;
        foreach (var (gi, station, element) in outlets)
        {
            if (element != null) continue;
            var g = gutters[gi];
            var outlet = Drainage.OutletAt(g, station, runs[gi], spec);
            var chain = Drainage.Chain(outlet, g.Out, Drainage.DefaultRoute(Drainage.OutFromWall(r, g, spec)), ground, false, Drainage.PipeDiameterOf(roof) / 2);
            var pipe = Drainage.PipeSolids(chain, Drainage.PipeDiameterOf(roof) / 2, "downpipe");
            if (pipe.Count > 0) parts.Add(Drainage.PipePart("Downpipe", metal, Openings.Combine(pipe, "downpipe"), $"downpipe:{++auto}", chain));
            var foot = chain[^1].Xy;
            plan.Add(new PlanItem("symbol", true, Enumerable.Range(0, 12).Select(k => foot + new Vec2(Math.Cos(k * Math.PI / 6), Math.Sin(k * Math.PI / 6)) * 0.05).ToArray()));
        }

        var guards = RoofParts.SnowGuards(r, shape, openings).Select(x => RoofParts.Tube(x.A, x.B, 0.015, 0, "snow")).OfType<Solid>().ToList();
        if (guards.Count > 0) parts.Add(new GeometryPart("Snow guards", metal, Openings.Combine(guards, "snow"), null, "snow"));

        foreach (var l in shape.Lines.Where(l => l.Kind is LineKind.Ridge or LineKind.Hip or LineKind.Valley or LineKind.Break))
            plan.Add(new PlanItem(l.Kind.ToString().ToLowerInvariant(), false, [l.A.Xy, l.B.Xy]));
        return new ElementGeometry(parts, plan, r.Outline, diags.Count > 0 ? diags : null);
    }

    /// <summary>
    /// A band of the roof's thickness over its planes, <paramref name="from"/> over them and <paramref name="depth"/> deep:
    /// on slopes measured plumb (planes of one pitch share their hips and ridges), the holes of its roof windows and dormers
    /// cut; on a vault out along the circle's radius, so its strips meet on their shared edges.
    /// </summary>
    static List<Solid> Band(Resolved r, RoofShape shape, IReadOnlyList<RoofOpenings.Placed> openings, double from, double depth, string tag) =>
        [.. Slopes(r, shape, openings, from, depth, tag).Select(x => x.Solid)];

    /// <summary>
    /// A band's bodies by its slopes (issue #139): each with the index of its plane, in the planes' order, so its pieces keep
    /// their keys (and their GlobalIds) while the roof keeps its shape.
    /// </summary>
    static List<(int Plane, Solid Solid)> Slopes(Resolved r, RoofShape shape, IReadOnlyList<RoofOpenings.Placed> openings, double from, double depth, string tag)
    {
        var o = new List<(int, Solid)>();
        if (r.Barrel)
        {
            if (shape.Arc is { } arc)
                for (var i = 0; i < shape.Planes.Count; i++)
                {
                    var p = shape.Planes[i];
                    if (Shell(from == 0 ? p.Points : p.Points.Select(q => arc.Out(q, from)).ToList(), p.Points.Select(q => arc.Out(q, from + depth)).ToList(), tag) is { } s) o.Add((i, s));
                }
            return o;
        }
        for (var i = 0; i < shape.Planes.Count; i++)
        {
            var p = shape.Planes[i];
            var cos = Math.Cos(p.Pitch * Math.PI / 180);
            var below = from / cos;
            Vec3 Lift(Vec3 q) => q with { Z = q.Z + below };
            var holes = openings.Where(x => x.Host.PlaneIndex == i && !x.Notch && !x.Through).Select(x => (IReadOnlyList<Vec3>)x.Hole.Select(Lift).ToArray()).ToList();
            var profile = p.Points.Select(Lift).ToArray();
            // A roof cut-out at the eave (decision 1155): a notch in the plane's outline, the slope opened down to the eave.
            var notches = openings.Where(x => x.Host.PlaneIndex == i && x.Notch).ToList();
            if (notches.Count > 0)
            {
                profile = RoofCutouts.Notched(profile, notches);
                if (Prism.Extrude(profile, holes, new Vec3(0, 0, depth / cos), tag) is { } notched) o.Add((i, notched));
                continue;
            }
            // Planes of another pitch beside it (decision 1031): the band meets theirs on its true joint, not on a plumb cut over the
            // undersides' ridge or hip, where the steeper band's top would stand above the other's.
            List<(Vec3 Point, Vec3 Normal)> square = [.. SquareGables(r, shape, p)];
            if (SquareEave(r, shape, p) is { } se) square.Add(se);
            if (holes.Count == 0 && Joined(shape, i, from, depth) is { } joined)
            {
                List<(Vec3 Point, Vec3 Normal)> cuts = [.. joined.Cuts, .. square];
                if (Prism.ExtrudeClipped(joined.Profile, new Vec3(0, 0, depth / cos), cuts, tag) is { } j) { o.Add((i, j)); continue; }
            }
            if (holes.Count == 0 && square.Count > 0)
            {
                if (Prism.ExtrudeClipped(profile, new Vec3(0, 0, depth / cos), square, tag) is { } c) o.Add((i, c));
                continue;
            }
            if (Prism.Extrude(profile, holes, new Vec3(0, 0, depth / cos), tag) is { } s) o.Add((i, s));
        }
        return o;
    }

    /// <summary>
    /// A plane's band where it meets planes of another pitch (decision 1031: Revit's extrusion roof of 43.9° and 46.1°): its profile
    /// (the plane's polygon lifted to the band's underside) carried past each edge it shares with such a plane, as far as the joint
    /// goes, and the joints that cut it. Two bands of one thickness square to their slopes meet on the plane through the line where
    /// their undersides cross and the line where their tops cross (parallel lines); of one pitch that plane is plumb over their shared
    /// edge, as every band was cut before, so a plane whose neighbours all have its pitch keeps its band as it was (null).
    /// </summary>
    static (Vec3[] Profile, List<(Vec3 Point, Vec3 Normal)> Cuts)? Joined(RoofShape shape, int i, double from, double depth)
    {
        var p = shape.Planes[i];
        var n = p.Points.Count;
        if (n < 3) return null;
        static (Vec3 N, double D)? PlaneOf(RoofPlane q)
        {
            var nn = VecMath.NewellNormal(q.Points);
            if (nn.Length < 1e-12) return null;
            nn = nn * (1 / nn.Length);
            if (nn.Z < 0) nn = -nn;
            return nn.Z < 1e-6 ? null : (nn, Vec3.Dot(nn, q.Points[0]));
        }
        if (PlaneOf(p) is not { } pi) return null;
        static double ZOn((Vec3 N, double D) q, Vec2 xy) => (q.D - q.N.X * xy.X - q.N.Y * xy.Y) / q.N.Z;
        static double Cos(RoofPlane q) => Math.Cos(q.Pitch * Math.PI / 180);
        var ring = p.Points.Select(q => q.Xy).ToList();
        var ccw = Polygon2.SignedArea(ring) > 0;
        var reach = new double[n];
        var cuts = new List<(Vec3 Point, Vec3 Normal)>();
        var any = false;
        for (var e = 0; e < n; e++)
        {
            var (a, b) = (p.Points[e], p.Points[(e + 1) % n]);
            if ((b.Xy - a.Xy).Length < 1e-9) continue;
            // The plane across this edge: one with an edge along the same line, overlapping it (a hip runs on to an eave corner of
            // its own on each side when their eaves stand at other heights).
            bool Along(Vec3 c, Vec3 dd)
            {
                var u = (b - a) * (1 / (b - a).Length);
                double Off(Vec3 x) => ((x - a) - u * Vec3.Dot(x - a, u)).Length;
                if (Off(c) > 1e-6 || Off(dd) > 1e-6) return false;
                var (t0, t1) = (Vec3.Dot(c - a, u), Vec3.Dot(dd - a, u));
                return Math.Min(Math.Max(t0, t1), (b - a).Length) - Math.Max(Math.Min(t0, t1), 0) > 1e-6;
            }
            var j = shape.Planes.ToList().FindIndex(q => q != p && q.Points.Count >= 3 && Enumerable.Range(0, q.Points.Count).Any(k => Along(q.Points[k], q.Points[(k + 1) % q.Points.Count])));
            if (j < 0) continue;
            var other = shape.Planes[j];
            if (Math.Abs(other.Pitch - p.Pitch) < 1e-9 || PlaneOf(other) is not { } pj) continue;
            // Across the edge in plan, towards the other plane (outward of this ring), and where the two surfaces cross along it.
            var along = (b.Xy - a.Xy).Normalized();
            var w = ccw ? new Vec2(along.Y, -along.X) : new Vec2(-along.Y, along.X);
            var m = (a.Xy + b.Xy) * 0.5;
            double G(double s) => ZOn(pi, m + w * s) - ZOn(pj, m + w * s);
            var g1 = G(1) - G(0);
            if (Math.Abs(g1) < 1e-9) continue;
            var (ci, cj) = (Cos(p), Cos(other));
            Vec3 Cross(double lift)
            {
                // Where this plane lifted by lift / cos and the other by the same, square to their slopes, are as high.
                var s = (lift / cj - lift / ci - G(0)) / g1;
                var xy = m + w * s;
                return xy.At(ZOn(pi, xy) + lift / ci);
            }
            var (low, high) = (Cross(from), Cross(from + depth));
            var dir = Vec3.Cross(pi.N, pj.N);
            var nrm = Vec3.Cross(dir, high - low);
            if (nrm.Length < 1e-12) continue;
            // Kept: this plane's side (its middle, well inside it: the joint may lie either side of the shared edge).
            var mid = Polygon2.Centroid(ring);
            var test = mid.At(ZOn(pi, mid) + (from + depth / 2) / ci);
            if (Vec3.Dot(test - low, nrm) < 0) nrm = -nrm;
            cuts.Add((low, nrm));
            reach[e] = Math.Max(Math.Abs(Vec2.Dot(low.Xy - m, w)), Math.Abs(Vec2.Dot(high.Xy - m, w))) + 0.05;
            any = true;
        }
        if (!any) return null;
        // The ring carried past those edges (Offset takes a counter-clockwise ring, outward positive), onto the plane lifted to the band's underside.
        var ccwRing = ccw ? ring : Enumerable.Reverse(ring).ToList();
        var dist = ccw ? reach.ToList() : Enumerable.Range(0, n).Select(k => reach[(2 * n - 2 - k) % n]).ToList();
        var grown = Polygon2.Offset(ccwRing, dist);
        if (!ccw) Array.Reverse(grown);
        var lift0 = from / Cos(p);
        return ([.. grown.Select(q => q.At(ZOn(pi, q) + lift0))], cuts);
    }

    /// <summary>
    /// The plane a square eave cuts a plane's band with (<see cref="EaveCutKey"/>): through the roof's top edge over the eave,
    /// square to the slope, keeping the side up the slope; null for a plumb eave, a flat or framed roof's plane.
    /// </summary>
    static (Vec3 Point, Vec3 Normal)? SquareEave(Resolved r, RoofShape shape, RoofPlane p)
    {
        if (r.Framed || r.Barrel || p.Edge < 0 || p.Edge >= shape.Rules.Count || !shape.Rules[p.Edge].Square || p.Pitch < 0.1 || p.Pitch > 89.9 || p.Points.Count < 3) return null;
        var n = VecMath.NewellNormal(p.Points);
        if (n.Z < 0) n = -n;
        var flat = new Vec2(n.X, n.Y);
        if (flat.Length < 1e-9) return null;
        // Up the slope in plan, then in the plane.
        var up = (-flat).Normalized();
        var rad = p.Pitch * Math.PI / 180;
        var along = new Vec3(up.X * Math.Cos(rad), up.Y * Math.Cos(rad), Math.Sin(rad));
        var low = p.Points.MinBy(q => q.Z);
        var top = low with { Z = low.Z + r.Thickness / Math.Cos(rad) };
        return (top, along);
    }

    /// <summary>
    /// The planes a square gable cuts a plane's band with (decision 1402): a gable edge of the outline told <c>eaveCut: square</c>, running
    /// along the plane's eave (its high end, a shed's or a free leaning plate's), cut square to the slope through the underside's
    /// highest point, keeping the side down the slope; none for a framed, vaulted or flat plane.
    /// </summary>
    static IEnumerable<(Vec3 Point, Vec3 Normal)> SquareGables(Resolved r, RoofShape shape, RoofPlane p)
    {
        if (r.Framed || r.Barrel || p.Edge < 0 || p.Edge >= shape.Outline.Count || p.Pitch < 0.1 || p.Pitch > 89.9 || p.Points.Count < 3) yield break;
        var n = shape.Outline.Count;
        var eave = (shape.Outline[(p.Edge + 1) % n] - shape.Outline[p.Edge]).Normalized();
        var normal = VecMath.NewellNormal(p.Points);
        if (normal.Z < 0) normal = -normal;
        var flat = new Vec2(normal.X, normal.Y);
        if (flat.Length < 1e-9) yield break;
        var up = (-flat).Normalized();
        var rad = p.Pitch * Math.PI / 180;
        var along = new Vec3(up.X * Math.Cos(rad), up.Y * Math.Cos(rad), Math.Sin(rad));
        var high = p.Points.MaxBy(q => q.Z);
        for (var j = 0; j < n && j < shape.Rules.Count; j++)
        {
            if (shape.Rules[j].Kind != EdgeKind.Gable || !shape.Rules[j].Square) continue;
            var d = shape.Outline[(j + 1) % n] - shape.Outline[j];
            if (d.Length < 1e-9 || Math.Abs(Vec2.Cross(d.Normalized(), eave)) > 0.02) continue;
            yield return (high, -along);
        }
    }

    /// <summary>
    /// A band's slopes as its part's pieces ("slope:1", "slope:2" by plane, issue #139), null with one slope; a vault's strips
    /// are one curved surface, never pieces.
    /// </summary>
    static List<PartPiece>? Pieces(Resolved r, List<(int Plane, Solid Solid)> band, string name) =>
        r.Barrel || band.Count < 2 ? null : [.. band.Select(x => new PartPiece($"slope:{x.Plane + 1}", $"{name}, slope {x.Plane + 1}", x.Solid))];

    /// <summary>
    /// What a roof cuts walls and Studio solids with (the cut order): its covering, and without framing its deck with it, as
    /// one body the roof's whole thickness, as before the deck was a part of its own (decision 329).
    /// </summary>
    public static Solid? Envelope(Entity roof, IModelView m)
    {
        if (Resolve(roof, m) is not { } r) return null;
        if (r.Framed)
        {
            var g = Geometry(roof, m);
            if (!r.HasLayers) return g?.Parts.FirstOrDefault(p => p.Key == "covering")?.Solid;
            var layers = g?.Parts.Where(p => p.Key?.StartsWith("layer:") == true).Select(p => p.Solid).ToList() ?? [];
            return layers.Count == 0 ? null : Openings.Combine(layers, "covering");
        }
        if (r.Flat)
        {
            // With falls (decision 1153) its top is the falls' top: the whole build-up over them.
            if (RoofFalls.Solve(r) is { } falls && falls.Mesh(EaveOutline(r)) is { } mesh)
                return mesh.Body(_ => r.BaseZ, i => r.BaseZ + r.Thickness + mesh.Values[i][0], "covering");
            return Prism.ExtrudeFootprint(EaveOutline(r), r.BaseZ, r.Thickness, "covering");
        }
        var (shape, _) = Solve(r);
        if (shape == null) return null;
        var body = Band(r, shape, r.Barrel ? [] : RoofOpenings.Place(roof, shape, m, []), 0, r.Thickness, "covering");
        return body.Count == 0 ? null : Openings.Combine(body, "covering");
    }

    public static IEnumerable<QuantitySet> Quantities(Entity roof, ElementGeometry? geometry, IModelView m)
    {
        var r = Resolve(roof, m);
        if (r == null) yield break;
        if (r.Flat)
        {
            // Less what another roof takes away where they meet (decision 847), and less what a roof trimmed to it covers, there
            // the covering and the layers over the structure only (decision 4301).
            var outline = Math.Abs(Polygon2.SignedArea(EaveOutline(r)));
            var built = Math.Max(0, outline - RoofJunctions.Cuts(r, null, m).Sum(c => c.ProjectedArea));
            var flat = Math.Max(0, built - RoofJunctions.Covered(r, null, m).Sum(c => c.ProjectedArea));
            // Its plan area too (IFC 4's ProjectedArea, which a sloped roof writes): a flat roof's is its gross area.
            yield return new QuantitySet("Qto_RoofBaseQuantities", [new("GrossArea", flat, "AREA", "Covering"), new("ProjectedArea", flat, "AREA", "In plan")]);
            if (r.HasLayers) { foreach (var ls in LayerQuantities(r, m, (flat, flat), (built, built), geometry)) yield return ls; }
            else
            {
                if (CoveringSet(roof, r, m, flat, flat) is { } fc) yield return fc;
                if (DeckSet(roof, r, m, built, built, geometry) is { } fd) yield return fd;
            }
            yield break;
        }
        var (shape, _) = Solve(r);
        if (shape == null) yield break;
        // The true sloped area less its openings, and the lines that get their own flashing, caps and gutters.
        // The areas and lines less what another roof takes away where they meet (decision 847), as the body is built, and less
        // what a roof trimmed to this one covers (decision 4230), as the covering is laid; its openings under such a roof left out (decision 4316).
        var j = RoofJunctions.Of(r, shape, m);
        var holes = j.Built(RoofOpenings.Place(roof, shape, m, []));
        var own = j.Cuts;
        var covered = j.Covered;
        List<RoofJunctions.Cut> cuts = [.. own, .. covered];
        var sloped = shape.Planes.Sum(p => VecMath.NewellNormal(p.Points).Length);
        var gross = Math.Max(0, sloped - cuts.Sum(c => c.Area));
        // Its structure's (the deck, the structure layer and those under it): whole under a roof trimmed to it (decision 4301).
        var holed = holes.Sum(h => VecMath.NewellNormal(h.Hole.ToList()).Length);
        var structure = Math.Max(0, sloped - own.Sum(c => c.Area));
        // What lies over the structure along the main roof's eave goes where a roof trimmed to it covers it (decision 4301).
        var uncovered = RoofJunctions.Rings(covered);
        // A cut-out across a ridge, a hip or a valley takes those lines with it (decision 4202); its area is in the holes'.
        List<RoofJunctions.Cut> lineCuts = [.. cuts, .. RoofCutouts.ThroughCuts(holes)];
        var q = new List<Quantity>
        {
            new("GrossArea", gross, "AREA", r.HasLayers ? "Roof area" : $"Covering ({r.Covering.Id})"),
            new("NetArea", Math.Max(0, gross - holed), "AREA", r.HasLayers ? "Roof area, net" : "Covering, net"),
            new("ProjectedArea", Math.Max(0, shape.Planes.Sum(p => Math.Abs(Polygon2.SignedArea(p.Points.Select(x => x.Xy).ToList()))) - cuts.Sum(c => c.ProjectedArea)), "AREA", "In plan"),
        };
        foreach (var (kind, name, label) in new[]
        {
            (LineKind.Ridge, "RidgeLength", "Ridge"), (LineKind.Hip, "HipLength", "Hips"), (LineKind.Valley, "ValleyLength", "Valleys"),
            (LineKind.Eave, "EaveLength", "Eaves"), (LineKind.Verge, "VergeLength", "Verges (gables)"), (LineKind.Break, "BreakLength", "Mansard break"),
        })
        {
            var len = shape.Lines.Where(l => l.Kind == kind).Sum(l => l.Length * RoofJunctions.ShareKept(r, shape, lineCuts, l.A.Xy, l.B.Xy));
            if (len > 1e-6) q.Add(new(name, len, "LENGTH", label));
        }
        yield return new QuantitySet("Qto_RoofBaseQuantities", q);
        (double Gross, double Net) bare = (structure, Math.Max(0, structure - holed));
        if (r.HasLayers) { foreach (var ls in LayerQuantities(r, m, (q[0].Value, q[1].Value), bare, geometry)) yield return ls; }
        else
        {
            if (CoveringSet(roof, r, m, q[0].Value, q[1].Value) is { } cs) yield return cs;
            if (!r.Framed && DeckSet(roof, r, m, bare.Gross, bare.Net, geometry) is { } ds) yield return ds;
        }
        if (DormerSet(roof, r, m, holes) is { } dr) yield return dr;
        if (RoofOpenings.Quantities(holes).ToList() is { Count: > 0 } oq) yield return new QuantitySet("Lapin_RoofOpeningQuantities", oq, "openings", "Roof windows, dormers and cut-outs");

        // As built (decision 4310): what is left of each member where the roof is trimmed to a main roof, and its valley boards.
        var members = RoofJunctions.Framing(r, shape, m, holes, j).Select(x => x.Member).ToList();
        if (members.Count > 0)
        {
            var t = new List<Quantity>
            {
                new("TimberVolume", members.Sum(x => x.Volume), "VOLUME", "Sawn timber"),
                new("RafterCount", members.Count(x => x.Role == "rafter"), "COUNT", $"Rafters {roof.Str("rafterSection") ?? "8x16"}"),
            };
            if (members.Any(x => x.Truss >= 0)) t.Add(new("TrussCount", members.Where(x => x.Truss >= 0).Select(x => x.Truss).Distinct().Count(), "COUNT", $"Trusses ({r.Grade})"));
            if (members.Count(x => x.Jack) is > 0 and var jacks) t.Add(new("JackRafterCount", jacks, "COUNT", "Jack rafters"));
            if (members.Count(x => x.Role == "collar") is > 0 and var collars) t.Add(new("CollarTieCount", collars, "COUNT", "Collar ties"));
            foreach (var (role, name, label) in new[] { ("plate", "WallPlateLength", "Wall plates"), ("ridge", "RidgeBeamLength", "Ridge beam"), ("purlin", "PurlinLength", "Purlins"), ("hip", "HipRafterLength", "Hip rafters"), ("valley", "ValleyRafterLength", "Valley rafters"), ("trimmer", "TrimmerLength", "Trimmers"),
                ("rafter", "RafterLength", "Rafters"), ("collar", "CollarTieLength", "Collar ties"), ("topChord", "TopChordLength", "Top chords"), ("bottomChord", "BottomChordLength", "Bottom chords"), ("web", "WebLength", "Truss webs"),
                ("valleyBoard", "ValleyBoardLength", "Valley boards") })
            {
                var len = members.Where(x => x.Role == role).Sum(x => x.Length);
                if (len > 1e-6) t.Add(new(name, len, "LENGTH", label));
            }
            yield return new QuantitySet("Lapin_RoofStructureQuantities", t, "timber", "Timber structure");
        }
        // The gutters, and the automatic downpipes (the elements count themselves): from what is built.
        var gutters = RoofParts.Gutters(r, shape);
        if (gutters.Count > 0)
        {
            var spec = Drainage.Spec.Of(roof);
            // The automatic downpipes as they were built (to the terrain, when there is one), else to the ground floor.
            var ground = Drainage.GroundAt(m, null);
            var all = RoofJunctions.Drained(Drainage.Outlets(m, r, gutters), gutters, covered);
            var built = geometry?.Parts.Where(p => p.Key?.StartsWith("downpipe:") == true).Select(Drainage.BuiltLength).ToList();
            var autos = all.Where(x => x.Element == null).Select((x, k) =>
            {
                if (built != null && k < built.Count && built[k] is { } len) return len;
                var g = gutters[x.Gutter];
                var outlet = Drainage.OutletAt(g, x.Station, all.Where(y => y.Gutter == x.Gutter).Select(y => y.Station).ToList(), spec);
                return Drainage.LengthOf(Drainage.Chain(outlet, g.Out, Drainage.DefaultRoute(Drainage.OutFromWall(r, g, spec)), ground, false, Drainage.PipeDiameterOf(roof) / 2));
            }).ToList();
            var q2 = new List<Quantity>
            {
                new("GutterLength", gutters.Sum(x => x.Length * RoofJunctions.ShareOutside(uncovered, x.A.Xy, x.B.Xy)), "LENGTH", $"{(spec.Box ? "Box gutter" : "Half-round gutter")} {Math.Round(spec.Width * 1000)}"),
            };
            if (spec.Ends)
            {
                var ends = gutters.Sum(x => (x.CapStart ? 1 : 0) + (x.CapEnd ? 1 : 0));
                if (ends > 0) q2.Add(new("GutterEndCount", ends, "COUNT", "Gutter end caps"));
            }
            if (autos.Count > 0) { q2.Add(new("DownpipeCount", autos.Count, "COUNT", "Downpipes")); q2.Add(new("DownpipeLength", autos.Sum(), "LENGTH", $"Downpipe Ø{Math.Round(Drainage.PipeDiameterOf(roof) * 1000)}")); }
            yield return new QuantitySet("Lapin_RoofDrainageQuantities", q2, "drainage", "Gutters and downpipes");
        }
        // The boards closing the overhangs (forum topic 482): the fascias' and bargeboards' lengths, the soffits' area.
        if (RoofParts.EavesBoards(r, shape, holes) is { Count: > 0 } boards)
        {
            var eq = new List<Quantity>();
            foreach (var (role, name, label, area) in new[] { ("fascia", "FasciaLength", "Fascia boards", false), ("barge", "BargeboardLength", "Bargeboards", false), ("soffit", "SoffitArea", "Soffits", true) })
                if (boards.Where(b => b.Role == role).ToList() is { Count: > 0 } bs)
                    eq.Add(new(name, bs.Sum(b => (area ? b.Area : b.Length) * RoofJunctions.AreaShareOutside(uncovered, b.Footprint)), area ? "AREA" : "LENGTH", label));
            yield return new QuantitySet("Lapin_RoofEavesQuantities", eq, "eaves", "Fascias, soffits and bargeboards");
        }
        // The valleys where it meets a main roof (decisions 4310, 4312): their length, and the flashing laid along them.
        if (j.Valleys.Count > 0)
        {
            var length = j.Valleys.Sum(v => v.Length);
            var vq = new List<Quantity> { new("ValleyLength", length, "LENGTH", "Valleys where it meets another roof") };
            if (RoofJunctions.ValleySpec.Of(roof) is { Flashing: true } vs)
            {
                vq.Add(new("ValleyFlashingLength", length, "LENGTH", $"Valley flashing {Math.Round(vs.FlashingWidth * 1000)} mm"));
                vq.Add(new("ValleyFlashingArea", length * vs.FlashingWidth, "AREA", "Valley flashing, sheet"));
            }
            yield return new QuantitySet("Lapin_RoofValleyQuantities", vq, "valleys", "Valleys");
        }
        var rows = RoofParts.SnowGuards(r, shape, holes);
        if (rows.Count > 0) yield return new QuantitySet("Lapin_RoofSnowGuardQuantities", [new("Length", rows.Sum(x => (x.B - x.A).Length * RoofJunctions.ShareOutside(uncovered, x.A.Xy, x.B.Xy)), "LENGTH", "Snow guards")], "snow", "Snow guards");
    }

    /// <summary>
    /// The covering as a part of its material (decision 328): its thickness and its sloped areas, gross and less the openings,
    /// so the takeoff by material and an article ruled by the material measure it (the roof's own areas stay its whole's, never
    /// added to it); none without a material.
    /// </summary>
    static QuantitySet? CoveringSet(Entity roof, Resolved r, IModelView m, double gross, double net)
    {
        if (RoofCoverings.MaterialOf(roof, m) is not { } material) return null;
        return new QuantitySet("Lapin_RoofCoveringQuantities",
        [
            new("Width", r.Covering.Thickness, "LENGTH", "Thickness"),
            new("GrossArea", gross, "AREA", "Gross area"),
            new("NetArea", net, "AREA", "Net area"),
        ], "covering", $"Covering ({RoofCoverings.NameOf(roof)})", material);
    }

    /// <summary>
    /// The dormers' covering as a part of the covering's material (decision 335): its thickness, the dormers' roof planes'
    /// sloped area and their count, so the takeoff by material and an article ruled by the material measure it beside the
    /// roof's covering (the roof's covering set holds the main slopes only, less the dormers' notches: each once); none
    /// without dormers or without a material.
    /// </summary>
    static QuantitySet? DormerSet(Entity roof, Resolved r, IModelView m, IReadOnlyList<RoofOpenings.Placed> holes)
    {
        if (RoofCoverings.MaterialOf(roof, m) is not { } material || RoofOpenings.DormerRoofs(holes) is not { Count: > 0 } d) return null;
        return new QuantitySet("Lapin_RoofDormerCoveringQuantities",
        [
            new("Width", r.Covering.Thickness, "LENGTH", "Thickness"),
            new("GrossArea", d.Area, "AREA", "Gross area"),
            new("NetArea", d.Area, "AREA", "Net area"),
            new("Count", d.Count, "COUNT", "Dormers"),
        ], "dormer-roofs", $"Dormer covering ({RoofCoverings.NameOf(roof)})", material);
    }

    /// <summary>
    /// The deck of a roof without framing as a part of its material (decision 329): its thickness, its areas (sloped, as the
    /// covering's) and its volume, the built part's when there is one (a vault's shell), else the net area times the
    /// thickness; none without a material.
    /// </summary>
    static QuantitySet? DeckSet(Entity roof, Resolved r, IModelView m, double gross, double net, ElementGeometry? geometry)
    {
        if (RoofCoverings.DeckMaterialOf(roof, m) is not { } material) return null;
        var t = r.StructureDepth;
        var built = geometry?.Parts.FirstOrDefault(p => p.Key == "deck") is { } part ? Measure.Volume(part.Solid) : (double?)null;
        return new QuantitySet("Lapin_RoofDeckQuantities",
        [
            new("Width", t, "LENGTH", "Thickness"),
            new("GrossArea", gross, "AREA", "Gross area"),
            new("NetArea", net, "AREA", "Net area"),
            new("GrossVolume", r.Barrel && built is { } bg ? bg : gross * t, "VOLUME", "Gross volume"),
            new("NetVolume", built ?? net * t, "VOLUME", "Net volume"),
        ], "deck", $"Deck ({RoofCoverings.DeckNameOf(roof)})", material);
    }

    /// <summary>
    /// Each layer's quantities: over <paramref name="covering"/>'s areas (gross, net) when it lies over the structure, else over
    /// <paramref name="structure"/>'s, which a roof trimmed to this one leaves whole (decision 4301).
    /// </summary>
    static IEnumerable<QuantitySet> LayerQuantities(Resolved r, IModelView m, (double Gross, double Net) covering, (double Gross, double Net) structure, ElementGeometry? geometry)
    {
        // The falls layer (decision 1153): its volume as built, and its least, greatest and average thickness.
        var falls = RoofFalls.Solve(r);
        for (var li = 0; li < r.Layers.Count; li++)
        {
            var layer = r.Layers[li];
            var matId = layer.Material.Length > 0 ? Materials.Find(m, layer.Material)?.Id ?? layer.Material : null;
            var key = $"layer:{li}";
            var (gross, net) = RoofJunctions.OverStructure(r, key) ? covering : structure;
            var built = geometry?.Parts.FirstOrDefault(p => p.Key == key) is { } part ? Measure.Volume(part.Solid) : (double?)null;
            var tapered = falls != null && li == falls.Spec.Layer;
            List<Quantity> qs =
            [
                new("Width", layer.Thickness, "LENGTH", "Thickness"),
                new("GrossArea", gross, "AREA", "Gross area"),
                new("NetArea", net, "AREA", "Net area"),
                new("GrossVolume", tapered && built is { } bv ? bv : gross * layer.Thickness, "VOLUME", "Gross volume"),
                new("NetVolume", built ?? net * layer.Thickness, "VOLUME", "Net volume"),
            ];
            if (tapered)
            {
                qs.Add(new("MinThickness", layer.Thickness, "LENGTH", "Least thickness"));
                qs.Add(new("MaxThickness", layer.Thickness + falls!.Fall, "LENGTH", "Greatest thickness"));
                if (built is { } v && gross > 1e-9) qs.Add(new("AverageThickness", v / gross, "LENGTH", "Average thickness"));
            }
            yield return new QuantitySet("Lapin_RoofLayerQuantities", qs, key, layer.DisplayName, matId);
        }
        if (falls != null)
            yield return new QuantitySet("Lapin_RoofFallsQuantities",
            [
                new("Slope", falls.Spec.Grade, "RATIO", "Falls"),
                new("Fall", falls.Fall, "LENGTH", "Fall"),
            ]);
    }

    /// <summary>The body between a strip of the vault's underside and the same strip moved out: 8 corners, 6 faces.</summary>
    static Solid? Shell(IReadOnlyList<Vec3> inner, IReadOnlyList<Vec3> outer, string tag)
    {
        var n = inner.Count;
        var v = inner.Concat(outer).ToList();
        var t = new List<(int A, int B, int C)>();
        for (var i = 1; i + 1 < n; i++) { t.Add((0, i + 1, i)); t.Add((n, n + i, n + i + 1)); }
        for (var i = 0; i < n; i++) { var j = (i + 1) % n; t.Add((i, j, n + j)); t.Add((i, n + j, n + i)); }
        double vol = 0;
        foreach (var (a, b, c) in t) vol += Vec3.Dot(v[a], Vec3.Cross(v[b], v[c])) / 6;
        if (Math.Abs(vol) < 1e-12) return null;
        return SolidFromMesh.Build(v, vol < 0 ? t.Select(x => (x.A, x.C, x.B)).ToList() : t, tag);
    }

    /// <summary>A new roof's attributes in a style (the structure is the project's: the usual one).</summary>
    public static JsonObject Attrs(RoofCatalog.Style s, IEnumerable<Vec2> contour)
    {
        var o = new JsonObject
        {
            ["contour"] = Slabs.ContourJson(contour), ["style"] = s.Id, ["shape"] = s.Shape, ["ridgeDirection"] = "auto", ["pitch"] = s.Pitch,
            ["overhang"] = s.Overhang, ["gableOverhang"] = s.GableOverhang, ["covering"] = s.Covering, [RoofCoverings.Key] = s.Covering, ["gutterProfile"] = s.GutterProfile,
            ["gutterMaterial"] = s.GutterMaterial, ["snowGuards"] = (s.SnowGuards ?? RoofCatalog.CoveringOf(s.Covering).SnowGuards) ? "True" : "False",
            ["structure"] = s.Structure ?? "rafters", ["rafterSection"] = s.RafterSection ?? "8x16", ["rafterSpacing"] = s.RafterSpacing ?? 0.8,
            ["purlins"] = s.Structure is null or "rafters" ? 1 : 0, ["eaveOffset"] = 0.0, ["timberGrade"] = s.TimberGrade ?? "C24",
            ["rafterTail"] = "plumb", ["rafterSeat"] = "birdsmouth",
        };
        if (s.WebSection != null) o["webSection"] = s.WebSection;
        if (s.GutterColor.Length > 0) o["gutterColor"] = s.GutterColor;
        if (s.Shape == "mansard") { o["upperPitch"] = s.UpperPitch; o["mansardInset"] = s.MansardInset; }
        if (s.Shape == "barrel" && BarrelSpan(contour.ToList()) is { } span) o["rise"] = Math.Round(span * s.BarrelRise, 3);
        // A style's own build-up (decision 1153): its layers bottom up, and the falls one of them takes.
        if (s.Layers is { Count: > 0 } layers)
            o["layers"] = new JsonArray([.. layers.Select(l =>
            {
                var lo = new JsonObject { ["material"] = l.Material, ["thickness"] = l.Thickness };
                if (l.Role != null) lo["role"] = l.Role;
                if (l.Name != null) lo["name"] = l.Name;
                return (JsonNode)lo;
            })]);
        if (s.Falls is { } falls)
        {
            o[RoofFalls.Key] = falls;
            o[RoofFalls.GradeKey] = s.FallsGrade;
            if (s.FallsLayer is { } fl) o[RoofFalls.LayerKey] = fl;
        }
        return o;
    }

    /// <summary>
    /// Explodes a parametric <see cref="IfcClass.Roof"/> into editable Studio 3D solids (one per current
    /// <see cref="GeometryPart"/>), placed on the roof's storey with matching names, materials, and colours,
    /// and removes the original roof (and any hosted <see cref="Drainage.DownpipeClass"/> elements) in one undo step.
    /// </summary>
    public static List<string> Explode(ICommandContext ctx, Entity roof)
    {
        if (ctx.Services.Get<IGeometryProducers>()?.Geometry(IfcClass.BuildingElementProxy) == null)
            throw new CommandException("Exploding a roof into editable 3D solids requires the Studio module.");
        var storey = Spatial.StoreyOf(ctx.Model, roof.Id) ?? throw new CommandException("The roof is not on a storey.");
        var parts = ((ctx.Query.Geometry(roof.Id) ?? Geometry(roof, ctx.Model, ctx.Services))?.Parts ?? []).ToList();
        var downpipes = ctx.Model.OfClass(Drainage.DownpipeClass).Where(p => p.Str("roofId") == roof.Id).ToList();
        foreach (var dp in downpipes)
            if (ctx.Query.Geometry(dp.Id)?.Parts is { Count: > 0 } dpParts) parts.AddRange(dpParts);
        parts = parts.Where(p => p.Solid.Vertices.Count() > 0).ToList();
        if (parts.Count == 0) throw new CommandException("The roof has no 3D geometry to explode.");

        var made = new List<string>(parts.Count);
        foreach (var part in parts)
        {
            var vs = part.Solid.Vertices;
            var at = new Vec3(
                (vs.Min(v => v.X) + vs.Max(v => v.X)) / 2,
                (vs.Min(v => v.Y) + vs.Max(v => v.Y)) / 2,
                vs.Min(v => v.Z));
            var body = StoredBodies.Write([(
                part.Name,
                part.Color,
                vs.Select(v => v - at).ToList(),
                Measure.Triangles(part.Solid).ToList())]);
            var (cls, predefined) = part.Key switch
            {
                "covering" or "deck" or "dormer-roofs" => ("IfcCovering", "ROOFING"),
                { } k when k.StartsWith("timber:", StringComparison.Ordinal) || k.StartsWith("truss:", StringComparison.Ordinal) => ("IfcMember", "RAFTER"),
                _ => (IfcClass.BuildingElementProxy, "ELEMENT"),
            };
            var attrs = new JsonObject
            {
                ["operation"] = "body",
                [StoredBodies.SolidBodyKey] = body,
                ["at"] = new JsonArray(at.X, at.Y, at.Z),
                ["rotation"] = 0,
            };
            if (part.Material is { Length: > 0 } mat) attrs["material"] = mat;
            if (part.Color is { Length: > 0 } col) attrs["color"] = col;
            var name = string.IsNullOrWhiteSpace(part.Name) ? roof.Name : part.Name;
            var solid = new Entity(ctx.NewId(), cls, name, attrs, predefined);
            ctx.Add(solid);
            Spatial.Contain(ctx, storey.Id, solid.Id);
            made.Add(solid.Id);
        }

        foreach (var dp in downpipes) ctx.Remove(dp.Id);
        ctx.Remove(roof.Id);
        return made;
    }
}
