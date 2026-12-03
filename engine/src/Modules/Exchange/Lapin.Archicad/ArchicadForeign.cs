using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Archicad;

/// <summary>A skin of a composite (or a basic element's one): its thickness, its building material's name, whether it is a core skin.</summary>
public sealed record ArchicadSkin(double Thickness, string Material, bool Core);

/// <summary>
/// Where a wall's skins lie across its reference line and where Lapin's axis goes (docs/plan-archicad.md §3, Lapin's layer rules):
/// <see cref="Bands"/> each skin's extent across the reference line (left of its direction positive), from Archicad's outside face
/// in; <see cref="Axis"/> the core's middle, across (Lapin's axis runs through the middle of the core); <see cref="Layers"/> the
/// skins in Archicad's order, outside first (so one composite is one type whichever way its walls are flipped), the core marked;
/// <see cref="Offset"/> the outside face's offset from Lapin's axis and <see cref="Negative"/> whether the layers run from it to the
/// right (an unflipped wall, its outside face on its left).
/// </summary>
public sealed record ArchicadWallSection(IReadOnlyList<(double From, double To)> Bands, double Axis, IReadOnlyList<LayerSpec> Layers, double Offset, bool Negative, double Thickness)
{
    public double Right => Bands.Min(b => Math.Min(b.From, b.To));
    public double Left => Bands.Max(b => Math.Max(b.From, b.To));
}

/// <summary>
/// Archicad's elements as the foreign elements Lapin's recognisers take (<see cref="ForeignElement"/>, the same the IFC import offers
/// them), built from their own parameters (Tapir's details), never from their triangles: a wall from its reference line, skins,
/// height and openings; a slab from its outline, holes and thickness; a column and a beam from their sections; a zone from its
/// outline and height. What a recogniser does not take, or the fidelity gate finds other than Archicad's own body, stays a reference.
/// </summary>
public static class ArchicadForeign
{
    const double HalfPi = Math.PI / 2;

    static Vec2 P(JsonNode? n) => new(Json.Number(n?["x"]) ?? 0, Json.Number(n?["y"]) ?? 0);

    static double N(JsonObject d, string key, double fallback = 0) => Json.Number(d[key]) ?? fallback;

    static bool B(JsonObject d, string key) => d[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    static string? S(JsonObject d, string key) => (string?)d[key];

    /// <summary>A polygon as Archicad lists it (its first point again at its end), without the repeat.</summary>
    public static List<Vec2> Polygon(JsonNode? list)
    {
        var o = (list as JsonArray ?? []).Select(P).ToList();
        if (o.Count > 1 && (o[0] - o[^1]).Length < 1e-9) o.RemoveAt(o.Count - 1);
        return o;
    }

    /// <summary>An element's skins: its composite's, outside (or top) first; a basic element's one, of its building material.</summary>
    public static List<ArchicadSkin>? Skins(ArchicadModel m, JsonObject d, double basicThickness)
    {
        var structure = S(d, "structureType");
        if (structure == "Composite")
        {
            if ((string?)d["compositeId"]?["guid"] is not { } cg || !m.Composites.TryGetValue(cg, out var comp)) return null;
            return CompositeSkins(m, comp);
        }
        if (structure == "Basic")
            return [new(basicThickness, (string?)d["buildingMaterialId"]?["guid"] is { } g && m.BuildingMaterials.TryGetValue(g, out var mat) ? mat : "Building material", true)];
        return null;
    }

    /// <summary>A composite's skins with their thickness, outside (or top) first, their building materials' names; null when it has none.</summary>
    public static List<ArchicadSkin>? CompositeSkins(ArchicadModel m, JsonObject comp)
    {
        var skins = (comp["skins"] as JsonArray ?? []).OfType<JsonObject>().Select(s => new ArchicadSkin(N(s, "thickness"),
            (string?)s["buildingMaterialId"]?["attributeId"]?["guid"] is { } bm && m.BuildingMaterials.TryGetValue(bm, out var name) ? name : "Building material",
            S(s, "type") == "Core")).Where(s => s.Thickness > 0).ToList();
        return skins.Count > 0 ? skins : null;
    }

    /// <summary>
    /// An element's skins' building-material intersection priorities (<see cref="ArchicadModel.MaterialPriorities"/>), outside (or
    /// top) first: a composite's skins', a basic element's one; empty when Archicad gave none.
    /// </summary>
    public static List<int> SkinPriorities(ArchicadModel m, JsonObject d)
    {
        int? Of(string? guid) => guid != null && m.MaterialPriorities.TryGetValue(guid, out var p) ? p : null;
        if (S(d, "structureType") == "Composite")
            return (string?)d["compositeId"]?["guid"] is { } cg && m.Composites.TryGetValue(cg, out var comp)
                ? [.. (comp["skins"] as JsonArray ?? []).OfType<JsonObject>().Where(s => N(s, "thickness") > 0).Select(s => Of((string?)s["buildingMaterialId"]?["attributeId"]?["guid"])).OfType<int>()]
                : [];
        return Of((string?)d["buildingMaterialId"]?["guid"]) is { } one ? [one] : [];
    }

    /// <summary>The composite's (or basic material's) name, for the type Lapin makes of it.</summary>
    public static string? CompositeName(ArchicadModel m, JsonObject d) =>
        (string?)d["compositeId"]?["guid"] is { } cg && m.Composites.TryGetValue(cg, out var comp) ? (string?)comp["name"] : null;

    /// <summary>
    /// The distance of a wall's reference line from its outside face, from its location (<c>referenceLineLocation</c>) and offset,
    /// when Archicad does not give it (<c>offsetFromOutside</c>): the outside face, the middle, the inside face, or the core's
    /// outside face, middle or inside face, the offset added inwards.
    /// </summary>
    public static double FromOutside(string? location, double offset, IReadOnlyList<ArchicadSkin> given)
    {
        var skins = given.ToList();
        var total = skins.Sum(s => s.Thickness);
        var first = skins.FindIndex(s => s.Core);
        var last = skins.FindLastIndex(s => s.Core);
        double coreFrom = first < 0 ? 0 : skins.Take(first).Sum(s => s.Thickness), coreTo = last < 0 ? total : skins.Take(last + 1).Sum(s => s.Thickness);
        var at = location switch
        {
            "Outside" => 0,
            "Center" => total / 2,
            "Inside" => total,
            "CoreOutside" => coreFrom,
            "CoreCenter" => (coreFrom + coreTo) / 2,
            "CoreInside" => coreTo,
            _ => 0,
        };
        return at + offset;
    }

    static List<ArchicadSkin> Skins(IEnumerable<ArchicadSkin> skins) => [.. skins];

    /// <summary>
    /// A straight wall's section: its skins across its reference line, from Archicad's outside face — on the left of its direction
    /// unflipped, on the right flipped — at <paramref name="fromOutside"/> from the line, inwards; Lapin's axis through the middle
    /// of its core (the thickest core skin, else the thickest skin), its layers in Archicad's order from the outside face, the one core marked.
    /// </summary>
    public static ArchicadWallSection Section(IReadOnlyList<ArchicadSkin> skins, double fromOutside, bool flipped)
    {
        // Across (left positive): the outside face, and the way into the wall.
        var into = flipped ? 1.0 : -1.0;
        var outside = -into * fromOutside;
        var bands = new List<(double, double)>();
        var at = outside;
        foreach (var s in skins)
        {
            var next = at + into * s.Thickness;
            bands.Add((Math.Min(at, next), Math.Max(at, next)));
            at = next;
        }
        var core = skins.Select((s, i) => (s, i)).Where(x => x.s.Core).OrderByDescending(x => x.s.Thickness).Select(x => x.i).DefaultIfEmpty(-1).First();
        if (core < 0) core = skins.Select((s, i) => (s, i)).OrderByDescending(x => x.s.Thickness).First().i;
        var axis = (bands[core].Item1 + bands[core].Item2) / 2;
        var layers = skins.Select((s, i) => new LayerSpec(s.Material, Math.Round(s.Thickness, 4), i == core)).ToList();
        return new(bands, axis, layers, Math.Round(outside - axis, 6), !flipped, skins.Sum(s => s.Thickness));
    }

    /// <summary>A rectangle in plan along a line: from <paramref name="a"/> to <paramref name="b"/>, from <paramref name="right"/> to <paramref name="left"/> across it.</summary>
    static List<Vec2> Strip(Vec2 a, Vec2 b, double right, double left)
    {
        var d = (b - a).Normalized();
        var n = new Vec2(-d.Y, d.X);
        return [a + n * right, b + n * right, b + n * left, a + n * left];
    }

    static List<Vec3> At(IEnumerable<Vec2> plan, double z) => [.. plan.Select(p => new Vec3(p.X, p.Y, z))];

    /// <summary>
    /// A wall offered natively, or why it is not: a straight, plumb wall of one thickness, basic or composite; a curved one (its
    /// arc, A4) or a slanted one (leaning, A4) without doors or windows.
    /// </summary>
    public static (ForeignElement? Element, string? Why) Wall(ArchicadModel m, ArchicadElement w, string id, string storeyId, double storeyLevel, IReadOnlyList<(ArchicadElement El, string Id)> fills, Vec3 shift)
    {
        var d = w.Details;
        var arc = N(d, "arcAngle");
        var curved = Math.Abs(arc) > 1e-9;
        if (S(d, "geometryType") is { } g && g != "Straight" && !(curved && g is "Arc" or "Curved")) return (null, $"a {(g == "Polygonal" ? "polygonal" : g == "Trapezoid" ? "trapezoid" : "curved")} wall (in a later stage)");
        var profile = S(d, "profileType") ?? "Normal";
        if (profile is not ("Normal" or "Slanted")) return (null, profile == "Trapez" ? "a wall slanted differently on its two faces (Lapin's taper keeps one face plumb; in a later stage)" : "a wall of a complex profile (in a later stage)");
        var slanted = profile == "Slanted" && Math.Abs(N(d, "slantAlpha", HalfPi) - HalfPi) > 1e-6;
        if (slanted && curved) return (null, "a curved slanted wall (in a later stage)");
        if (curved && fills.Count > 0) return (null, "a curved wall with doors or windows (in a later stage)");
        if (slanted && fills.Count > 0) return (null, "a slanted wall with doors or windows (in a later stage)");
        if (Math.Abs(N(d, "begThickness") - N(d, "endThickness")) > 1e-4) return (null, "a wall whose thickness changes along it (in a later stage)");
        if (S(d, "structureType") is not ("Basic" or "Composite")) return (null, "a wall of a complex profile (in a later stage)");
        var skins = Skins(m, d, N(d, "begThickness"));
        if (skins == null) return (null, "a wall whose composite Archicad did not give");
        var beg = P(d["begCoordinate"]) + shift.Xy;
        var end = P(d["endCoordinate"]) + shift.Xy;
        if ((end - beg).Length < 1e-3) return (null, "a wall without a length");
        var fromOutside = d["offsetFromOutside"] is JsonValue ? N(d, "offsetFromOutside") : FromOutside(S(d, "referenceLineLocation"), N(d, "offset"), skins);
        var section = Section(skins, fromOutside, B(d, "flipped"));
        if (Math.Abs(section.Thickness - N(d, "begThickness", section.Thickness)) > 1e-3) return (null, "a wall whose skins do not add up to its thickness");
        var dir = (end - beg).Normalized();
        var n = new Vec2(-dir.Y, dir.X);
        var a = beg + n * section.Axis;
        var b = end + n * section.Axis;
        var baseZ = storeyLevel + N(d, "bottomOffset") + shift.Z;
        var height = N(d, "height");
        if (!(height > 0)) return (null, "a wall without a height");
        if (curved) return CurvedWall(m, w, id, storeyId, d, beg, end, section, skins, baseZ, height, shift);
        if (slanted) return SlantedWall(m, w, id, storeyId, d, beg, end, section, skins, baseZ, height, shift);
        // Its footprint as Archicad cuts it at its junctions (each skin's polygon, joined); its strip where they do not join into one.
        var skinPolys = (d["floorPlanPolygons"] as JsonArray ?? []).OfType<JsonObject>().Select(p => Polygon(p["coordinates"]).Select(q => q + shift.Xy).ToList()).Where(p => p.Count >= 3).ToList();
        // Without them (Tapir gives none for most walls), where its body ends at the corners: run on past its reference line's ends,
        // cut short of them, at a slant, or each skin its own way (Archicad's composite corners, decision 955).
        var bodyEnds = skinPolys.Count == 0 ? BodyEnds(w, shift, beg, dir, section) : null;
        List<Vec2> footprint = skinPolys.Count == 0 ? bodyEnds?.Footprint ?? Strip(beg, end, section.Right, section.Left)
            : skinPolys.Count == 1 ? skinPolys[0]
            : OutlineUnion.Of([.. skinPolys.Select(p => new OutlineUnion.Loop(p, null))])?.Single?.Corners ?? Strip(beg, end, section.Right, section.Left);
        var prism = new ShapePrism(At(footprint, baseZ), [], new Vec3(0, 0, height), false, "archicad");
        var openings = new List<ForeignOpening>();
        foreach (var (f, fid) in fills)
        {
            var fd = f.Details;
            var width = N(fd, "width"); var h = N(fd, "height");
            if (!(width > 0 && h > 0)) continue;
            var along = N(fd, "centerOffset");
            // Its sill over the wall's base, however it is linked (measured on Hillside House, decision 1001: walls set off their story
            // by bottomOffset, sills linked to the story, to the wall's bottom and heads to it, each body at the wall's base plus
            // sillHeight): Tapir gives Archicad's `lower`, the link only how the user anchored it. Casa Verde's walls stand on their
            // stories, so reading it from the story gave the same there.
            var sill = baseZ + N(fd, "sillHeight");
            var c = beg + dir * along;
            var outline = Strip(c - dir * (width / 2), c + dir * (width / 2), section.Right - 0.01, section.Left + 0.01);
            var cls = f.Type == "Door" ? IfcClass.Door : IfcClass.Window;
            // The way it opens (decision 973): towards the wall's left or right (Archicad's oSide). Lapin places one opening towards the
            // wall's left as it is, and one opening towards the right flipped, its exterior then the wall's left face: so its body is read
            // from the face that is its exterior, mirrored across the reference line when it opens to the right.
            var opensLeft = ArchicadGdl.OpensLeft(fd);
            var (fn, fr, fl) = opensLeft ? (n, section.Right, section.Left) : (-n, -section.Left, -section.Right);
            // Its frame, sash or leaf and glass read from its body (decision 970, AC1), in the wall's frame.
            var fit = JoineryFits.Read([.. f.Bodies.Select(b => (IReadOnlyList<Vec3>)[.. b.Vertices.Select(v => v + shift)])], beg, dir, fn, fr, f.Type == "Door", fl);
            // How it opens and whether it has a handle, from its GDL parameters (decision 973): what the body cannot say.
            if (fit != null && f.Gdl is { } gdl) fit = fit with { Operation = ArchicadGdl.Operation(gdl, f.Type == "Door"), Handle = ArchicadGdl.Handle(gdl, f.Type == "Door") };
            var fill = new ForeignFill(fid, cls, f.IdText is { Length: > 0 } nm ? nm : null, width, h, null, (string?)fd["libPart"]?["name"], null, new JsonObject(), OpensTowards: opensLeft ? n : -n, Fit: fit);
            openings.Add(new ForeignOpening(Derived(fid, "opening"), null, [new ShapePrism(At(outline, sill), [], new Vec3(0, 0, h), false, "archicad")], fill,
                Floor: HoleFloor(w, shift, beg, dir, along, width, section, baseZ, sill)));
        }
        var e = new ForeignElement(id, IfcClass.Wall, "STANDARD", w.IdText is { Length: > 0 } t ? t : null, null, storeyId, [prism], null, openings,
            CompositeName(m, d) ?? (section.Layers.Count == 1 ? section.Layers[0].Material : null), null,
            [.. section.Layers.Select(l => (l.Material, l.Thickness, l.Core))], skins.Count == 1 ? skins[0].Material : null, new JsonObject(),
            Axis: [new Vec3(a.X, a.Y, baseZ), new Vec3(b.X, b.Y, baseZ)], Usage: (section.Negative, section.Offset), Footprint: [footprint],
            Intent: WallIntent(bodyEnds?.LayerEnds, TopPlanes(w, shift, a, dir)));
        return (e, null);
    }

    static JsonObject? WallIntent(JsonArray? layerEnds, JsonArray? topPlanes)
    {
        if (layerEnds == null && topPlanes == null) return null;
        var o = new JsonObject();
        if (layerEnds != null) o["layerEnds"] = layerEnds;
        if (topPlanes != null) o["topPlanes"] = topPlanes;
        return o;
    }

    /// <summary>
    /// A wall's top where Archicad trims it under a roof (AC6, Hillside House: 36 of its walls): the planes of its body's sloped faces
    /// that look up, each once, with the stretch of the wall it covers ([x, y, z, nx, ny, nz, u0, u1, w0, w1]: a point, the normal out
    /// of the material, and the face's reach along and across the axis from <paramref name="axisFrom"/> along <paramref name="dir"/>,
    /// null where it reaches the body's end or face and runs on; a composite's skins each stop under their own layer of the roof), for
    /// Lapin's wall top planes (<c>WallTopPlanes</c>); null when its top has none (flat, or stepped: the gate measures it as it is).
    /// </summary>
    static JsonArray? TopPlanes(ArchicadElement w, Vec3 shift, Vec2 axisFrom, Vec2 dir)
    {
        const double tol = 1e-3;
        var left = dir.Perp;
        (double U, double W) Frame(Vec2 q) => (Vec2.Dot(q - axisFrom, dir), Vec2.Dot(q - axisFrom, left));
        var all = w.Bodies.SelectMany(b => b.Vertices).Select(v => Frame(v.Xy + shift.Xy)).ToList();
        if (all.Count == 0) return null;
        var (uMin, uMax, wMin, wMax) = (all.Min(x => x.U), all.Max(x => x.U), all.Min(x => x.W), all.Max(x => x.W));
        var planes = new List<(Vec3 P, Vec3 N, double U0, double U1, double W0, double W1)>();
        foreach (var b in w.Bodies)
            foreach (var f in b.Faces)
            {
                if (f.Outer.Length < 3) continue;
                var ring = f.Outer.Select(i => b.Vertices[i] + shift).ToList();
                var raw = VecMath.NewellNormal(ring);
                if (raw.Length < 1e-9) continue;
                var n = raw * (1 / raw.Length);
                if (n.Z < 0.05 || Math.Sqrt(n.X * n.X + n.Y * n.Y) < 1e-3) continue;
                var c = ring.Aggregate(Vec3.Zero, (s, v) => s + v) * (1.0 / ring.Count);
                var fr = ring.Select(v => Frame(v.Xy)).ToList();
                var (u0, u1, w0, w1) = (fr.Min(x => x.U), fr.Max(x => x.U), fr.Min(x => x.W), fr.Max(x => x.W));
                // One plane in several faces (Archicad splits a face where its edges meet others): their stretches joined.
                var k = planes.FindIndex(q => (q.N - n).Length < 1e-4 && Math.Abs(Vec3.Dot(q.N, c - q.P)) < 1e-4);
                if (k >= 0) planes[k] = planes[k] with { U0 = Math.Min(planes[k].U0, u0), U1 = Math.Max(planes[k].U1, u1), W0 = Math.Min(planes[k].W0, w0), W1 = Math.Max(planes[k].W1, w1) };
                else planes.Add((c, n, u0, u1, w0, w1));
            }
        if (planes.Count == 0) return null;
        static JsonNode R(double x) => Math.Round(x, 9);
        JsonNode? Bound(double x, double edge, bool low) => (low ? x <= edge + tol : x >= edge - tol) ? null : R(x);
        return new JsonArray([.. planes.Select(q => (JsonNode)new JsonArray(R(q.P.X), R(q.P.Y), R(q.P.Z), R(q.N.X), R(q.N.Y), R(q.N.Z),
            Bound(q.U0, uMin, true), Bound(q.U1, uMax, false), Bound(q.W0, wMin, true), Bound(q.W1, wMax, false)))]);
    }

    /// <summary>
    /// Where a straight wall's body ends at each end, read from its base in plan (Archicad's 3D: its body as its junctions leave
    /// it, decision 955). Each skin is sampled just inside each of its two faces: how far the body reaches there past the reference
    /// line's start and end. When every sample at an end lies on one straight line across the wall (square, or cut at a slant;
    /// run on into a corner or stopping short of it), the footprint ends there and the joins read it (<see cref="FoundJoins"/>);
    /// when the skins end each their own way (a composite's corner, where Archicad turns its outer skins and mitres its core),
    /// <c>LayerEnds</c> gives each skin's reach at its two faces (Lapin's <c>layerEnds</c>, as for ArchiCAD's IFC parts), and the
    /// wall takes no join there. Null when the body cannot be read so (no base face across a skin).
    /// </summary>
    static (List<Vec2> Footprint, JsonArray? LayerEnds)? BodyEnds(ArchicadElement w, Vec3 shift, Vec2 beg, Vec2 dir, ArchicadWallSection section)
    {
        const double eps = 1e-4, tol = 1e-3;
        var left = new Vec2(-dir.Y, dir.X);
        var all = w.Bodies.SelectMany(b => b.Vertices).ToList();
        if (all.Count == 0) return null;
        // The level faces' edges, in the wall's frame (along from beg, across left positive), by height: a skin is read at the lowest
        // that crosses it, its base, which is the body's base unless something took the skin's foot (Hillside House: a footing
        // where the insulation would stand, decision 1008).
        var levels = new SortedDictionary<double, List<((double U, double V) P, (double U, double V) Q)>>();
        (double U, double V) Frame(Vec3 v) { var q = v.Xy + shift.Xy - beg; return (Vec2.Dot(q, dir), Vec2.Dot(q, left)); }
        foreach (var b in w.Bodies)
            foreach (var f in b.Faces)
            {
                if (f.Outer.Length < 3) continue;
                var z = b.Vertices[f.Outer[0]].Z;
                if (f.Outer.Any(i => Math.Abs(b.Vertices[i].Z - z) > eps)) continue;
                var at = levels.Keys.FirstOrDefault(k => Math.Abs(k - z) <= eps, double.NaN);
                if (double.IsNaN(at)) levels[at = z] = [];
                foreach (var ring in f.Holes.Prepend(f.Outer))
                    for (var i = 0; i < ring.Length; i++) levels[at].Add((Frame(b.Vertices[ring[i]]), Frame(b.Vertices[ring[(i + 1) % ring.Length]])));
            }
        if (levels.Count == 0) return null;
        // Its whole reach over every level: a foot notched by what took a corner (a slab's edge under a partition running on into its
        // junction, a partition through an outer wall's brick, decision 1010) is the cutters' to take, not the wall's end.
        (double Min, double Max)? Reach(double y)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var edges in levels.Values)
                foreach (var (p, q) in edges)
                {
                    if ((p.V - y) * (q.V - y) > 0 || Math.Abs(q.V - p.V) < 1e-12) continue;
                    var u = p.U + (q.U - p.U) * (y - p.V) / (q.V - p.V);
                    lo = Math.Min(lo, u); hi = Math.Max(hi, u);
                }
            return lo <= hi ? (lo, hi) : null;
        }
        var length = Vec2.Dot((w.Details["endCoordinate"] is { } ec ? P(ec) + shift.Xy : beg) - beg, dir);
        // Each skin's two faces, just inside it: (across, reach past the start, reach past the end).
        var samples = new List<(double Y, double Start, double End)>();
        foreach (var (from, to) in section.Bands)
            foreach (var y in new[] { from + eps, to - eps })
            {
                if (Reach(y) is not { } r) return null;
                samples.Add((y, -r.Min, r.Max - length));
            }
        var (yMin, yMax) = (samples.Min(s => s.Y), samples.Max(s => s.Y));
        bool Straight(Func<(double Y, double Start, double End), double> reach)
        {
            var (a, b) = (reach(samples.First(s => s.Y == yMin)), reach(samples.First(s => s.Y == yMax)));
            return samples.All(s => Math.Abs(reach(s) - (a + (b - a) * (s.Y - yMin) / (yMax - yMin))) <= tol);
        }
        double At(Func<(double Y, double Start, double End), double> reach, double y) => reach(samples.First(s => s.Y == y));
        Vec2 Pt(double u, double v) => beg + dir * u + left * v;
        var (right, leftFace) = (section.Right, section.Left);
        var footprint = new List<Vec2>
        {
            Pt(-At(s => s.Start, yMin), right), Pt(length + At(s => s.End, yMin), right),
            Pt(length + At(s => s.End, yMax), leftFace), Pt(-At(s => s.Start, yMax), leftFace),
        };
        if (Straight(s => s.Start) && Straight(s => s.End)) return (footprint, null);
        // Each skin, in Archicad's order (Lapin's layers): [start at its lower face, start at its upper, end at its lower, end at its upper].
        var ends = new JsonArray();
        for (var k = 0; k < section.Bands.Count; k++)
        {
            var (lo, hi) = (samples[2 * k], samples[2 * k + 1]);
            ends.Add((JsonNode)new JsonArray(Math.Round(lo.Start, 6), Math.Round(hi.Start, 6), Math.Round(lo.End, 6), Math.Round(hi.End, 6)));
        }
        return (footprint, ends);
    }

    /// <summary>
    /// Where the wall's body takes an opening's hole down to, when lower than its sill: both jambs (the planes across the wall at the
    /// opening's sides) have a corner of the body under the sill, the lowest the hole's floor. Archicad gives a door on a finished
    /// floor (its sill 0.1 m) in a partition standing in the slab (from 0) a hole down to the partition's base, the slab whole
    /// under it (measured on Casa Verde, decision 955). Null when the hole starts at the sill.
    /// </summary>
    static double? HoleFloor(ArchicadElement w, Vec3 shift, Vec2 beg, Vec2 dir, double along, double width, ArchicadWallSection section, double baseZ, double sill)
    {
        const double tol = 1e-3;
        var left = new Vec2(-dir.Y, dir.X);
        double? Lowest(double at)
        {
            double? low = null;
            foreach (var v in w.Bodies.SelectMany(b => b.Vertices))
            {
                var p = v + shift;
                var q = p.Xy - beg;
                if (Math.Abs(Vec2.Dot(q, dir) - at) > tol) continue;
                var across = Vec2.Dot(q, left);
                if (across < section.Right - tol || across > section.Left + tol) continue;
                if (p.Z < baseZ - tol || p.Z > sill - tol) continue;
                low = low is { } l ? Math.Min(l, p.Z) : p.Z;
            }
            return low;
        }
        if (Lowest(along - width / 2) is not { } a || Lowest(along + width / 2) is not { } b) return null;
        var floor = Math.Max(a, b);
        return floor < sill - 5e-4 ? Math.Round(floor, 6) : null;
    }

    /// <summary>
    /// A curved wall (A4): its reference line the arc Archicad's <c>arcAngle</c> turns through from its start to its end, the side it
    /// bulges to read from its body (the angle's sign is not relied on); Lapin's axis the concentric arc through the middle of its
    /// core, its rise (<see cref="PathCurve"/>) scaled with its chord. Built by the wall recogniser from <see cref="ForeignElement.Intent"/>.
    /// </summary>
    static (ForeignElement?, string?) CurvedWall(ArchicadModel m, ArchicadElement w, string id, string storeyId, JsonObject d, Vec2 beg, Vec2 end, ArchicadWallSection section,
        List<ArchicadSkin> skins, double baseZ, double height, Vec3 shift)
    {
        var turn = Math.Abs(N(d, "arcAngle"));
        if (turn >= 2 * Math.PI - 1e-6) return (null, "a wall curved into a full circle");
        var chord = (end - beg).Length;
        var dir = (end - beg).Normalized();
        var left = new Vec2(-dir.Y, dir.X);
        var verts = w.Bodies.SelectMany(b => b.Vertices).Select(v => v.Xy + shift.Xy).ToList();
        if (verts.Count == 0) return (null, "a curved wall without a body");
        var side = verts.Average(v => Vec2.Dot(v - (beg + end) * 0.5, left));
        var rise = Math.Sign(side == 0 ? 1 : side) * chord / 2 * Math.Tan(turn / 4);
        var reference = new PathCurve(beg, end, rise);
        var a = reference.At(0, section.Axis);
        var b = reference.At(reference.Length, section.Axis);
        var axisRise = rise * (b - a).Length / chord;
        var intent = new JsonObject { ["rise"] = Math.Round(axisRise, 9), ["base"] = Math.Round(baseZ, 6), ["height"] = Math.Round(height, 6) };
        var e = new ForeignElement(id, IfcClass.Wall, "STANDARD", w.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [],
            CompositeName(m, d) ?? (section.Layers.Count == 1 ? section.Layers[0].Material : null), null,
            [.. section.Layers.Select(l => (l.Material, l.Thickness, l.Core))], skins.Count == 1 ? skins[0].Material : null, new JsonObject(),
            Axis: [new Vec3(a.X, a.Y, baseZ), new Vec3(b.X, b.Y, baseZ)], Usage: (section.Negative, section.Offset), Intent: intent);
        return (e, null);
    }

    /// <summary>
    /// A slanted wall (A4): leaning by <c>90° − slantAlpha</c>, to the side its body's top stands over (the angle's sense is not
    /// relied on); its base footprint and its thicknesses as its body has them at its base (Lapin's skins normal to the faces), so
    /// the wall recogniser reads it as a leaning wall (<see cref="WallLean"/>-like: an oblique prism) and the gate measures it.
    /// </summary>
    static (ForeignElement?, string?) SlantedWall(ArchicadModel m, ArchicadElement w, string id, string storeyId, JsonObject d, Vec2 beg, Vec2 end, ArchicadWallSection section,
        List<ArchicadSkin> skins, double baseZ, double height, Vec3 shift)
    {
        var deg = 90 - N(d, "slantAlpha", HalfPi) * 180 / Math.PI;
        var verts = w.Bodies.SelectMany(b => b.Vertices).Select(v => v + shift).ToList();
        if (verts.Count == 0) return (null, "a slanted wall without a body");
        var dir = (end - beg).Normalized();
        var left = new Vec2(-dir.Y, dir.X);
        double Across(Vec3 v) => Vec2.Dot(v.Xy - beg, left);
        var z0 = verts.Min(v => v.Z); var z1 = verts.Max(v => v.Z);
        var bottom = verts.Where(v => v.Z < z0 + 1e-4).Select(Across).ToList();
        var top = verts.Where(v => v.Z > z1 - 1e-4).Select(Across).ToList();
        var sign = top.Average() - bottom.Average() >= 0 ? 1 : -1;
        var rad = Math.Abs(deg) * Math.PI / 180;
        var cos = Math.Cos(rad);
        var (bMin, bMax) = (bottom.Min(), bottom.Max());
        if (Math.Abs((bMax - bMin) * cos - section.Thickness) > 1e-3) return (null, "a slanted wall whose thickness its body does not have normal to its faces");
        // Its skins at the base, horizontally, from its outside face in.
        var outside = section.Negative ? bMax : bMin;
        var into = section.Negative ? -1.0 : 1.0;
        var at = outside;
        double axis = 0;
        var core = section.Layers.Select((l, i) => (l, i)).FirstOrDefault(x => x.l.Core).i;
        for (var i = 0; i < skins.Count; i++)
        {
            var next = at + into * skins[i].Thickness / cos;
            if (i == core) axis = (at + next) / 2;
            at = next;
        }
        var a = beg + left * axis; var b = end + left * axis;
        var footprint = Strip(beg, end, bMin, bMax);
        var sweep = new Vec3(left.X * sign * height * Math.Tan(rad), left.Y * sign * height * Math.Tan(rad), height);
        var prism = new ShapePrism(At(footprint, baseZ), [], sweep, false, "archicad");
        var e = new ForeignElement(id, IfcClass.Wall, "STANDARD", w.IdText is { Length: > 0 } t ? t : null, null, storeyId, [prism], null, [],
            CompositeName(m, d) ?? (section.Layers.Count == 1 ? section.Layers[0].Material : null), null,
            [.. section.Layers.Select(l => (l.Material, l.Thickness, l.Core))], skins.Count == 1 ? skins[0].Material : null, new JsonObject(),
            Axis: [new Vec3(a.X, a.Y, baseZ), new Vec3(b.X, b.Y, baseZ)], Usage: (section.Negative, Math.Round((outside - axis) * cos, 6)), Footprint: [footprint]);
        return (e, null);
    }

    /// <summary>A slab offered natively, or why not: a flat outline (no arcs) with its holes, of one thickness, basic or composite.</summary>
    public static (ForeignElement? Element, string? Why) Slab(ArchicadModel m, ArchicadElement s, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = s.Details;
        if (d["polygonArcs"] is JsonArray { Count: > 0 } || (d["holes"] as JsonArray ?? []).OfType<JsonObject>().Any(h => h["polygonArcs"] is JsonArray { Count: > 0 }))
            return (null, "a slab with curved edges (in a later stage)");
        if (S(d, "structureType") is not ("Basic" or "Composite")) return (null, "a slab of a complex profile (in a later stage)");
        var thickness = N(d, "thickness");
        var skins = Skins(m, d, thickness);
        if (skins == null) return (null, "a slab whose composite Archicad did not give");
        if (Math.Abs(skins.Sum(x => x.Thickness) - thickness) > 1e-3) return (null, "a slab whose skins do not add up to its thickness");
        var outline = Polygon(d["polygonOutline"]).Select(p => p + shift.Xy).ToList();
        if (outline.Count < 3) return (null, "a slab without an outline");
        var top = storeyLevel + N(d, "level") + N(d, "offsetFromTop") + shift.Z;
        var bottom = top - thickness;
        var holes = (d["holes"] as JsonArray ?? []).OfType<JsonObject>().Select(h => Polygon(h["polygonOutline"] ?? h["polygonCoordinates"]).Select(p => p + shift.Xy).ToList())
            .Where(h => h.Count >= 3).Select(h => (IReadOnlyList<Vec3>)At(h, bottom)).ToList();
        var prism = new ShapePrism(At(outline, bottom), holes, new Vec3(0, 0, thickness), false, "archicad");
        var e = new ForeignElement(id, IfcClass.Slab, "FLOOR", s.IdText is { Length: > 0 } t ? t : null, null, storeyId, [prism], null, [],
            CompositeName(m, d), null, [.. OneCore(skins).Select(x => (x.Material, x.Thickness, x.Core))], skins[0].Material, new JsonObject());
        return (e, null);
    }

    /// <summary>
    /// The skins with one core at most, as a Lapin layer set has it: the thickest of Archicad's core skins (the first of equals).
    /// Archicad lets a composite mark several skins as core (Ecodimora's floors: the screed and the slab both core); a Lapin type
    /// with two refused the whole slab ("Only one layer can be the core") and left it a reference. The core marks the bearing
    /// layer only: the slab's body, its top and its thickness are the same whichever skin carries it.
    /// </summary>
    internal static List<ArchicadSkin> OneCore(List<ArchicadSkin> skins)
    {
        if (skins.Count(x => x.Core) <= 1) return skins;
        var core = skins.Select((x, i) => (x, i)).Where(t => t.x.Core).OrderByDescending(t => t.x.Thickness).ThenBy(t => t.i).First().i;
        return [.. skins.Select((x, i) => x with { Core = i == core })];
    }

    /// <summary>The offset of an anchor on Archicad's 3×3 grid from a section's centre: (across or x, up or y) in halves of its sides.</summary>
    static (double X, double Y) Anchor(string? anchor) => anchor switch
    {
        "TopLeft" => (-1, 1), "TopCenter" => (0, 1), "TopRight" => (1, 1),
        "MiddleLeft" => (-1, 0), "MiddleRight" => (1, 0),
        "BottomLeft" => (-1, -1), "BottomCenter" => (0, -1), "BottomRight" => (1, -1),
        _ => (0, 0),
    };

    /// <summary>Whether a column's or beam's one segment is a basic one (a profile's or a complex one is read from its body instead).</summary>
    public static bool Basic(JsonObject d) =>
        d["segments"] is not JsonArray segs || segs.Count <= 1 && segs.OfType<JsonObject>().All(s => (S(s, "structureType") ?? S(s["geometry"] as JsonObject ?? s, "structureType")) is null or "Basic");

    /// <summary>A column offered natively from its section, or why not: one plumb basic segment, rectangular or round, no veneer.</summary>
    public static (ForeignElement? Element, string? Why) Column(ArchicadModel m, ArchicadElement c, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = c.Details;
        if (B(d, "isSlanted")) return (null, "a slanted column (in a later stage)");
        if (!Basic(d)) return (null, "a column of several segments or a profile");
        if (d["veneer"] is JsonObject v && N(v, "thickness") > 1e-6) return (null, "a column with a veneer (in a later stage)");
        if ((d["segments"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault()?["taper"] is JsonObject taper && !B(taper, "isHomogeneous")) return (null, "a tapered column (in a later stage)");
        var width = N(d, "width"); var depth = N(d, "depth");
        if (!(width > 0 && depth > 0)) return (null, "a column without a section");
        var origin = P(d["origin"]) + shift.Xy;
        var turn = N(d, "axisRotationAngle");
        // Archicad's origin is the column's centre whatever its anchor (`coreAnchor` is where the user picked it; measured on Hillside
        // House's corner-anchored footing, its body centred on the origin): moving it by the anchor put that footing half its size off.
        var u = new Vec2(Math.Cos(turn), Math.Sin(turn)); var vv = new Vec2(-u.Y, u.X);
        var centre = origin;
        List<Vec2> plan;
        if (B(d, "circleBased"))
        {
            const int Sides = 72;
            plan = [.. Enumerable.Range(0, Sides).Select(i => centre + new Vec2(Math.Cos(2 * Math.PI * i / Sides), Math.Sin(2 * Math.PI * i / Sides)) * (width / 2))];
        }
        else plan = [centre - u * (width / 2) - vv * (depth / 2), centre + u * (width / 2) - vv * (depth / 2), centre + u * (width / 2) + vv * (depth / 2), centre - u * (width / 2) + vv * (depth / 2)];
        var baseZ = storeyLevel + N(d, "bottomOffset") + shift.Z;
        var height = N(d, "height");
        if (!(height > 0)) return (null, "a column without a height");
        var material = (string?)d["buildingMaterialId"]?["guid"] is { } g && m.BuildingMaterials.TryGetValue(g, out var mat) ? mat : null;
        var prism = new ShapePrism(At(plan, baseZ), [], new Vec3(0, 0, height), false, "archicad");
        return (new ForeignElement(id, IfcClass.Column, "COLUMN", c.IdText is { Length: > 0 } t ? t : null, null, storeyId, [prism], null, [], null, null, null, material, new JsonObject()), null);
    }

    /// <summary>A beam offered natively from its section, or why not: straight, level, one basic rectangular segment, no holes.</summary>
    public static (ForeignElement? Element, string? Why) Beam(ArchicadModel m, ArchicadElement bm, string id, string storeyId, Vec3 shift)
    {
        var d = bm.Details;
        if (B(d, "isSlanted") || Math.Abs(N(d, "slantAngle")) > 1e-6) return (null, "a sloping beam (in a later stage)");
        if (Math.Abs(N(d, "arcAngle")) > 1e-9 || Math.Abs(N(d, "verticalCurveHeight")) > 1e-9 || S(d, "beamShape") is { } shape && shape != "Straight") return (null, "a curved beam (in a later stage)");
        if (!Basic(d)) return (null, "a beam of several segments or a profile");
        if (d["holes"] is JsonArray { Count: > 0 }) return (null, "a beam with holes (in a later stage)");
        if (B(d, "circleBased")) return (null, "a round beam");
        if (Math.Abs(N(d, "profileAngle")) > 1e-6) return (null, "a beam turned about its axis");
        var width = N(d, "width"); var height = N(d, "height");
        if (!(width > 0 && height > 0)) return (null, "a beam without a section");
        var beg = P(d["begCoordinate"]) + shift.Xy; var end = P(d["endCoordinate"]) + shift.Xy;
        if ((end - beg).Length < 1e-3) return (null, "a beam without a length");
        var dir = (end - beg).Normalized(); var n = new Vec2(-dir.Y, dir.X);
        // Its reference axis at zCoordinate (absolute), the anchor on the section; offset across it.
        var (ax, ay) = Anchor(S(d, "anchorPoint"));
        if (B(d, "isFlipped")) ax = -ax;
        var z = N(d, "zCoordinate") + shift.Z;
        var centreAcross = -ax * width / 2 + N(d, "offset");
        var zc = z - ay * height / 2;
        var c0 = beg + n * centreAcross;
        var section = new List<Vec3>
        {
            new(c0.X - n.X * width / 2, c0.Y - n.Y * width / 2, zc - height / 2), new(c0.X + n.X * width / 2, c0.Y + n.Y * width / 2, zc - height / 2),
            new(c0.X + n.X * width / 2, c0.Y + n.Y * width / 2, zc + height / 2), new(c0.X - n.X * width / 2, c0.Y - n.Y * width / 2, zc + height / 2),
        };
        var material = (string?)d["buildingMaterialId"]?["guid"] is { } g && m.BuildingMaterials.TryGetValue(g, out var mat) ? mat : null;
        var sweep = end - beg;
        var prism = new ShapePrism(section, [], new Vec3(sweep.X, sweep.Y, 0), false, "archicad");
        return (new ForeignElement(id, IfcClass.Beam, "BEAM", bm.IdText is { Length: > 0 } t ? t : null, null, storeyId, [prism], null, [], null, null, null, material, new JsonObject()), null);
    }

    /// <summary>A zone as a space (a room): its outline and holes, its height and base, its name and number.</summary>
    public static (ForeignElement? Element, string? Why) Zone(ArchicadElement z, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = z.Details;
        if (d["polygonArcs"] is JsonArray { Count: > 0 }) return (null, "a zone with curved edges (in a later stage)");
        var outline = Polygon(d["polygonOutline"]).Select(p => p + shift.Xy).ToList();
        if (outline.Count < 3) return (null, "a zone without an outline");
        var baseZ = storeyLevel + N(d, "bottomOffset") + shift.Z;
        var height = N(d, "height");
        if (!(height > 0)) return (null, "a zone without a height");
        var holes = (d["holes"] as JsonArray ?? []).OfType<JsonObject>().Select(h => Polygon(h["polygonOutline"] ?? h["polygonCoordinates"]).Select(p => p + shift.Xy).ToList())
            .Where(h => h.Count >= 3).Select(h => (IReadOnlyList<Vec3>)At(h, baseZ)).ToList();
        var prism = new ShapePrism(At(outline, baseZ), holes, new Vec3(0, 0, height), false, "archicad");
        var number = S(d, "numberStr") is { Length: > 0 } num ? num : null;
        var name = S(d, "name") is { Length: > 0 } nm ? nm : null;
        // Name is the number and LongName the name, as Archicad's IFC export writes a space.
        return (new ForeignElement(id, IfcClass.Space, null, number ?? name, null, storeyId, [prism], null, [], null, null, null, null, new JsonObject(), LongName: name), null);
    }

    /// <summary>
    /// An object (a library part placed: furniture, a fixture, equipment) as a mesh to be placed (docs/plan-bim-bridge.md AC2, decision
    /// 975): Archicad's body turned back by its angle about its origin into its own frame, centred there in plan and standing from its
    /// lowest point; placed where that centre lies, at that height, turned as Archicad turns it. Its pieces by surface. Its key is its
    /// library part's and its shape's, so objects of one part with the same parameters share one model whatever their place and turn.
    /// </summary>
    public static (ForeignElement? Element, string? Why) Object(ArchicadModel m, ArchicadElement o, string id, string storeyId, Vec3 shift)
    {
        var d = o.Details;
        if (d["origin"] is not JsonObject org) return (null, "an object without its origin");
        var origin = new Vec2(N(org, "x"), N(org, "y")) + shift.Xy;
        var angle = N(d, "angle");
        var (c, s) = (Math.Cos(angle), Math.Sin(angle));
        var tri = ArchicadRead.Triangulate(o.Bodies, shift).Where(p => p.Triangles.Count > 0).ToList();
        if (tri.Count == 0) return (null, "an object without a body");
        Vec3 Local(Vec3 v) { var q = v.Xy - origin; return new Vec3(q.X * c + q.Y * s, -q.X * s + q.Y * c, v.Z); }
        var local = tri.Select(p => (p.Surface, V: p.Vertices.Select(Local).ToList(), p.Triangles)).ToList();
        var all = local.SelectMany(p => p.V).ToList();
        double x0 = all.Min(v => v.X), x1 = all.Max(v => v.X), y0 = all.Min(v => v.Y), y1 = all.Max(v => v.Y), z0 = all.Min(v => v.Z);
        var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
        static double R6(double x) => Math.Round(x, 6);
        var pieces = local.Select(p => new ForeignMeshPiece(
            p.Surface != null && m.Surfaces.TryGetValue(p.Surface, out var sf) ? sf.Name : "body",
            [.. p.V.Select(v => new Vec3(R6(v.X - cx), R6(v.Y - cy), R6(v.Z - z0)))], p.Triangles)).ToList();
        // Its shape's key: the library part and the shape in its own frame (to a tenth of a millimetre).
        var sb = new System.Text.StringBuilder((string?)d["libPart"]?["name"] ?? "");
        foreach (var p in pieces)
        {
            sb.Append('|').Append(p.Slot);
            foreach (var v in p.Vertices) sb.Append(';').Append(Math.Round(v.X, 4)).Append(',').Append(Math.Round(v.Y, 4)).Append(',').Append(Math.Round(v.Z, 4));
            foreach (var t in p.Triangles) sb.Append(':').Append(t.A).Append(',').Append(t.B).Append(',').Append(t.C);
        }
        var key = Hashes.Sha256Hex(sb.ToString())[..24];
        var at = origin + new Vec2(cx * c - cy * s, cx * s + cy * c);
        var libPart = (string?)d["libPart"]?["name"];
        var mesh = new ForeignMesh(pieces, at, z0, angle * 180 / Math.PI, key, o.IfcType is { Length: > 0 } ? ArchicadReceive.ClassOf(o) : null, libPart);
        return (new ForeignElement(id, "IfcFurniture", null, o.IdText is { Length: > 0 } idText ? idText : libPart, null, storeyId, [], null, [], libPart, null, null, null, new JsonObject(), Mesh: mesh), null);
    }

    /// <summary>
    /// A morph as a solid of Lapin's own (docs/plan-bim-bridge.md AC2, decision 985): its body's triangles welded into one closed mesh,
    /// given to the module that makes solids of meshes (<see cref="ForeignMesh.SolidClass"/>: Studio, which makes a plain box its
    /// box, anything else a solid of that body), with its building material and Archicad's IFC class. Null, with why, without a body.
    /// </summary>
    public static (ForeignElement? Element, string? Why) Morph(ArchicadModel m, ArchicadElement mo, string id, string storeyId, Vec3 shift)
    {
        var tri = ArchicadRead.Triangulate(mo.Bodies, shift).Where(p => p.Triangles.Count > 0).ToList();
        if (tri.Count == 0) return (null, "a morph without a body");
        // One mesh, its points welded (to a hundredth of a millimetre): Archicad gives one piece per surface.
        var verts = new List<Vec3>();
        var index = new Dictionary<(long, long, long), int>();
        var tris = new List<(int A, int B, int C)>();
        int Weld(Vec3 v)
        {
            var k = ((long)Math.Round(v.X * 1e5), (long)Math.Round(v.Y * 1e5), (long)Math.Round(v.Z * 1e5));
            if (!index.TryGetValue(k, out var i)) { i = verts.Count; verts.Add(v); index[k] = i; }
            return i;
        }
        foreach (var p in tri)
            foreach (var (a, b, c) in p.Triangles)
            {
                var (ia, ib, ic) = (Weld(p.Vertices[a]), Weld(p.Vertices[b]), Weld(p.Vertices[c]));
                if (ia != ib && ib != ic && ia != ic) tris.Add((ia, ib, ic));
            }
        if (tris.Count == 0) return (null, "a morph without a body");
        double x0 = verts.Min(v => v.X), x1 = verts.Max(v => v.X), y0 = verts.Min(v => v.Y), y1 = verts.Max(v => v.Y), z0 = verts.Min(v => v.Z);
        var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
        var material = (string?)mo.Details["buildingMaterialId"]?["guid"] is { } g && m.BuildingMaterials.TryGetValue(g, out var mat) ? mat : null;
        var piece = new ForeignMeshPiece(material ?? "body", [.. verts.Select(v => new Vec3(v.X - cx, v.Y - cy, v.Z - z0))], tris);
        var mesh = new ForeignMesh([piece], new Vec2(cx, cy), z0, 0, mo.Guid, mo.IfcType is { Length: > 0 } ? ArchicadReceive.ClassOf(mo) : null, null);
        return (new ForeignElement(id, ForeignMesh.SolidClass, null, mo.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [], null, null, null, material, new JsonObject(), Mesh: mesh), null);
    }

    /// <summary>
    /// A curtain wall as Lapin's (docs/plan-bim-bridge.md AC3, decision 979), from its frames and panels as Archicad details them: a
    /// straight, plumb curtain wall's panels' plane is Lapin's axis, its grid the lines its vertical frames stand on (along) and its
    /// horizontal frames lie on (up), the outer ones its boundary; its boundary frames, mullions and transoms each a section of their
    /// own: width a1 + a2 (centred on its line), depth b1 + b2, standing off the panels' plane as Archicad's (b1 towards the frame's
    /// orientation, b2 away), the panels running into each as deep as its panel connection hole. Lapin's edge members lie inside its
    /// extent, so the axis runs half a boundary frame past Archicad's end lines and the base and top likewise. Null, with why, for a
    /// curtain wall Lapin's cannot be (curved or polygonal, slanted, frames of an uneven width, no frames given).
    /// </summary>
    public static (ForeignElement? Element, string? Why) CurtainWall(ArchicadModel m, ArchicadElement cw, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = cw.Details;
        if (d["referenceLine"] is not JsonArray { Count: 2 } rl) return (null, "a curtain wall along more than one straight segment (in a later stage)");
        if (Math.Abs(N(d, "angle", 90) - 90) > 1e-6) return (null, "a slanted curtain wall (in a later stage)");
        var r0 = P(rl[0]!) + shift.Xy;
        var r1 = P(rl[1]!) + shift.Xy;
        var dir = (r1 - r0).Normalized();
        var length = (r1 - r0).Length;
        var left = new Vec2(-dir.Y, dir.X);
        // Its frames: on its line (within its depth across, its length along), within its height.
        var height = N(d, "height");
        var z0 = N(d, "zCoordinate");
        static Vec3 V3(JsonNode? n) => new(Json.Number(n?["x"]) ?? 0, Json.Number(n?["y"]) ?? 0, Json.Number(n?["z"]) ?? 0);
        var frames = new List<(Vec3 A, Vec3 B, Vec2 O, JsonObject C, double Hole, string Kind)>();
        foreach (var sub in m.Subelements.Where(x => x.Type == "CurtainWallFrame"))
        {
            var fd = sub.Details;
            var (a, b) = (V3(fd["begCoordinate"]) + shift, V3(fd["endCoordinate"]) + shift);
            double Along(Vec3 p) => Vec2.Dot(p.Xy - r0, dir);
            double Across(Vec3 p) => Vec2.Dot(p.Xy - r0, left);
            if (Math.Abs(Across(a)) > 1 || Math.Abs(Across(b)) > 1 || Along(a) < -0.01 || Along(a) > length + 0.01 || Along(b) < -0.01 || Along(b) > length + 0.01) continue;
            if (Math.Min(a.Z, b.Z) - shift.Z < z0 - 0.01 || Math.Max(a.Z, b.Z) - shift.Z > z0 + height + 0.01) continue;
            if (fd["frameContour"] is not JsonObject contour) continue;
            var ov = V3(fd["orientationVector"]).Xy;
            var vertical = Math.Abs(a.Z - b.Z) > 1e-6 && (a.Xy - b.Xy).Length < 1e-6;
            var kind = (string?)fd["type"] == "Boundary" ? "boundary" : vertical ? "mullion" : "transom";
            frames.Add((a, b, ov, contour, Json.Number(fd["panelConnectionHole"]?["d"]) ?? 0, kind));
        }
        if (frames.Count == 0) return (null, "a curtain wall whose frames Archicad did not give");
        // The panels' plane: where the frames' lines lie across.
        var plane = frames.Average(f => Vec2.Dot(f.A.Xy - r0, left));
        if (frames.Any(f => Math.Abs(Vec2.Dot(f.A.Xy - r0, left) - plane) > 1e-4 || Math.Abs(Vec2.Dot(f.B.Xy - r0, left) - plane) > 1e-4))
            return (null, "a curtain wall whose frames do not stand in one plane");
        // Each kind's section (the first frame of the kind): width, depth, its centre out of the building (Lapin's: the axis's right), its panels' hold.
        var outward = -left;
        // As Lapin's curtain wall spec writes a section (Lapin.Architecture's CurtainSection): {width, depth, offset, engage}.
        JsonObject? Section(string kind)
        {
            if (frames.FirstOrDefault(f => f.Kind == kind) is not { C: not null } f) return null;
            double C(string k) => Json.Number(f.C[k]) ?? 0;
            if (Math.Abs(C("a1") - C("a2")) > 1e-6) return null;
            var s = Vec2.Dot(f.O, outward) >= 0 ? 1 : -1;
            return new JsonObject
            {
                ["width"] = Math.Round(C("a1") + C("a2"), 6), ["depth"] = Math.Round(C("b1") + C("b2"), 6),
                ["offset"] = Math.Round(s * (C("b1") - C("b2")) / 2, 6), ["engage"] = Math.Round(f.Hole, 6),
            };
        }
        if (Section("boundary") is not { } boundary) return (null, "a curtain wall without boundary frames, or with frames of an uneven width");
        var mullion = Section("mullion") ?? (JsonObject)boundary.DeepClone();
        var transom = Section("transom") ?? (JsonObject)boundary.DeepClone();
        var half = (double)boundary["width"]! / 2;
        // Its grid: the vertical frames' lines along, the horizontal frames' heights up, the outer ones its ends.
        var ts = frames.Where(f => (f.A.Xy - f.B.Xy).Length < 1e-6).Select(f => Math.Round(Vec2.Dot(f.A.Xy - r0, dir), 5)).Distinct().Order().ToList();
        var zs = frames.Where(f => Math.Abs(f.A.Z - f.B.Z) < 1e-6).Select(f => Math.Round(f.A.Z - shift.Z, 5)).Distinct().Order().ToList();
        if (ts.Count < 2 || zs.Count < 2) return (null, "a curtain wall without frames at both its ends, its bottom and its top");
        var (t0, t1, zb, zt) = (ts[0] - half, ts[^1] + half, zs[0] - half, zs[^1] + half);
        var spec = new JsonObject
        {
            ["u"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray([.. ts.Skip(1).SkipLast(1).Select(t => (JsonNode)Math.Round(t - t0, 6))]) },
            ["v"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray([.. zs.Skip(1).SkipLast(1).Select(z => (JsonNode)Math.Round(z - zb, 6))]) },
            ["mullion"] = mullion, ["transom"] = transom, ["boundary"] = boundary, ["edge"] = true,
            ["panel"] = new JsonObject { ["thickness"] = PanelThickness(cw) ?? 0.024, ["kind"] = "glass" },
        };
        var origin = r0 + left * plane;
        var intent = new JsonObject
        {
            ["kind"] = "curtainWall", ["spec"] = spec,
            ["start"] = new JsonArray((origin + dir * t0).X, (origin + dir * t0).Y), ["end"] = new JsonArray((origin + dir * t1).X, (origin + dir * t1).Y),
            ["base"] = Math.Round(storeyLevel + zb + shift.Z, 6), ["height"] = Math.Round(zt - zb, 6),
        };
        return (new ForeignElement(id, "IfcCurtainWall", null, cw.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [], null, null, null, null, new JsonObject(), Intent: intent), null);
    }

    /// <summary>
    /// A stair as Lapin's (docs/plan-bim-bridge.md AC3, decision 981): a straight flight of one run (no landing, no winders, no arc) on a
    /// visible monolithic structure under it, no side stringers. Its risers, tread, width, height and base Archicad's; its first nose on
    /// its baseline's start, so the foot of Lapin's first riser (its concrete riser's line) the tread's nosing, the riser board and its
    /// bed behind it; the boards' thicknesses and beds Archicad's tread and riser settings; the slab's thickness its structure's; the
    /// foot's depth and the first riser's set back read from its structure's body. Null, with why, for any other stair.
    /// </summary>
    public static (ForeignElement? Element, string? Why) Stair(ArchicadElement st, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = st.Details;
        if (d["baseLinePoints"] is not JsonArray { Count: 2 } bl || d["baseLineEdges"] is JsonArray { Count: > 1 } || d["baseLineArcs"] is JsonArray { Count: > 0 })
            return (null, "a stair of more than one straight flight (in a later stage)");
        var structures = (d["structures"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var under = structures.FirstOrDefault(x => (string?)x["side"] == "UnderSide" && (string?)x["role"] == "Run");
        if (under == null || !(under["visible"] is JsonValue uv && uv.TryGetValue<bool>(out var vis) && vis) || (string?)under["structureType"] != "Monolith")
            return (null, "a stair without a monolithic structure under it (in a later stage)");
        if (structures.Any(x => (string?)x["side"] is "LeftSide" or "RightSide" && x["visible"] is JsonValue sv && sv.TryGetValue<bool>(out var side) && side))
            return (null, "a stair with stringers at its sides (in a later stage)");
        var tread = (d["treads"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["role"] == "Run");
        var riser = (d["risers"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["role"] == "Run");
        if (tread == null || riser == null) return (null, "a stair without its tread and riser settings");
        var risers = (int)N(d, "stepNum");
        var (going, width, height) = (N(d, "treadDepth"), N(d, "flightWidth"), N(d, "totalHeight"));
        if (risers < 2 || !(going > 0 && width > 0 && height > 0)) return (null, "a stair without its risers, tread, width and height");
        var p0 = P(bl[0]) + shift.Xy;
        var dir = (P(bl[1]) - P(bl[0])).Normalized();
        // Its centre line: halfway between its boundaries at its start.
        if (d["leftBoundary"]?["points"] is JsonArray { Count: > 0 } lb && d["rightBoundary"]?["points"] is JsonArray { Count: > 0 } rb)
            p0 = (P(lb[0]) + P(rb[0])) * 0.5 + shift.Xy;
        bool On(JsonObject o, string k) => o[k] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        var nosing = On(tread, "visible") ? N(tread, "nosingValue") : 0;
        var treadT = On(tread, "visible") ? N(tread, "thickness") : 0;
        var bed = N(tread, "offset");
        var riserT = On(riser, "visible") ? N(riser, "thickness") : 0;
        var riserBed = N(riser, "offset");
        var q = riserBed + riserT + nosing;
        var at = p0 + dir * q;
        var baseZ = storeyLevel + N(d, "zCoordinate") + shift.Z;
        // The structure's body (the largest): how far its foot goes under the floor, how far its first riser stands back.
        var body = st.Bodies.Where(b => b.Vertices.Count > 0).MaxBy(b => b.Vertices.Count);
        if (body == null) return (null, "a stair without a body");
        var verts = body.Vertices.Select(v => v + shift).ToList();
        var foot = Math.Round(baseZ - verts.Min(v => v.Z), 6);
        var setBack = Math.Round(Math.Max(0, verts.Min(v => Vec2.Dot(v.Xy - at, dir))), 6);
        var intent = new JsonObject
        {
            ["kind"] = "stair", ["at"] = new JsonArray(Math.Round(at.X, 6), Math.Round(at.Y, 6)), ["rotation"] = Math.Round(Math.Atan2(dir.Y, dir.X) * 180 / Math.PI, 6),
            ["risers"] = risers, ["tread"] = going, ["width"] = width, ["base"] = Math.Round(baseZ, 6), ["height"] = height,
            ["waist"] = N(under, "thickness"), ["treadThickness"] = treadT,
            ["clad"] = new JsonObject
            {
                ["bed"] = bed, ["riserThickness"] = riserT, ["riserBed"] = riserBed, ["nosing"] = nosing,
                ["topTread"] = On(d, "extraTopTread"), ["foot"] = foot, ["firstRiserSetBack"] = setBack,
            },
        };
        return (new ForeignElement(id, IfcClass.Stair, null, st.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [], null, null, null, null, new JsonObject(), Intent: intent), null);
    }

    /// <summary>
    /// A railing as Lapin's built of its parts (docs/plan-bim-bridge.md AC3, decision 982): one straight segment, upright, not on a stair
    /// or ramp (its nodes at its base); its parts read from its body along its line (<see cref="RailingFits"/>): top rail, handrail,
    /// bottom rail, their extensions, posts and balusters; its line the posts' centres. Null, with why, for any other railing.
    /// </summary>
    public static (ForeignElement? Element, string? Why) Railing(ArchicadElement ra, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = ra.Details;
        if (d["referenceLine"] is not JsonArray { Count: 2 } rl || d["referenceLineArcs"] is JsonArray { Count: > 0 })
            return (null, "a railing of more than one straight segment (in a later stage)");
        var segs = (d["segments"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        if (segs.Count != 1 || Math.Abs(N(segs[0], "verticalOffset")) > 1e-6 || Math.Abs(N(segs[0], "slantAngle") - Math.PI / 2) > 1e-6 || Math.Abs(N(segs[0], "skewAngle") - Math.PI / 2) > 1e-6)
            return (null, "a railing slanted, skewed or of several segments (in a later stage)");
        if ((d["nodes"] as JsonArray ?? []).OfType<JsonObject>().Any(n => Math.Abs(N(n, "elevation")) > 1e-6))
            return (null, "a railing that rises along a stair or ramp (in a later stage)");
        var dir = (P(rl[1]) - P(rl[0])).Normalized();
        if (!(dir.Length > 0.5)) return (null, "a railing without a line");
        var baseZ = storeyLevel + N(d, "zCoordinate") + N(d, "bottomOffset") + shift.Z;
        var (fit, why) = RailingFits.Read([.. ra.Bodies.Select(b => (IReadOnlyList<Vec3>)[.. b.Vertices.Select(v => v + shift)])], dir, baseZ);
        if (fit == null) return (null, why);
        var height = Math.Max(N(d, "height"), Json.Number(fit.Parts["posts"]?["top"]) ?? 0);
        var intent = new JsonObject
        {
            ["kind"] = "railing",
            ["points"] = new JsonArray(new JsonArray(Math.Round(fit.From.X, 6), Math.Round(fit.From.Y, 6)), new JsonArray(Math.Round(fit.To.X, 6), Math.Round(fit.To.Y, 6))),
            ["base"] = Math.Round(baseZ, 6), ["height"] = Math.Round(height, 6), ["parts"] = fit.Parts,
        };
        return (new ForeignElement(id, "IfcRailing", null, ra.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [], null, null, null, null, new JsonObject(), Intent: intent), null);
    }

    /// <summary>A curtain wall's panels' thickness: its thinnest bodies' across its line (Archicad's panels), null when none reads.</summary>
    static double? PanelThickness(ArchicadElement cw)
    {
        if (cw.Details["referenceLine"] is not JsonArray { Count: 2 } rl) return null;
        var dir = (P(rl[1]!) - P(rl[0]!)).Normalized();
        var left = new Vec2(-dir.Y, dir.X);
        var across = cw.Bodies.Where(b => b.Vertices.Count > 0).Select(b => b.Vertices.Max(v => Vec2.Dot(v.Xy, left)) - b.Vertices.Min(v => Vec2.Dot(v.Xy, left))).Where(x => x > 1e-4).ToList();
        return across.Count == 0 ? null : Math.Round(across.Min(), 6);
    }

    /// <summary>The intersection of two lines in plan (each a point and a direction); null when they are parallel.</summary>
    static Vec2? Meet(Vec2 a, Vec2 da, Vec2 b, Vec2 db)
    {
        var c = Vec2.Cross(da, db);
        if (Math.Abs(c) < 1e-12) return null;
        return a + da * (Vec2.Cross(b - a, db) / c);
    }

    /// <summary>A roof's skins bottom up (Archicad lists a roof's composite from its top), or why not.</summary>
    static (List<ArchicadSkin>? Skins, string? Why) RoofSkins(ArchicadModel m, JsonObject d)
    {
        if (S(d, "structureType") is not ("Basic" or "Composite")) return (null, "a roof of a complex profile");
        var thickness = N(d, "thickness");
        if (!(thickness > 0)) return (null, "a roof without a thickness");
        var skins = Skins(m, d, thickness);
        if (skins == null) return (null, "a roof whose composite Archicad did not give");
        if (Math.Abs(skins.Sum(x => x.Thickness) - thickness) > 1e-3) return (null, "a roof whose skins do not add up to its thickness");
        skins.Reverse();
        return (skins, null);
    }

    /// <summary>An edge's cut as Lapin's roof makes it: Archicad's Perpendicular is square, Vertical plumb; null for another.</summary>
    static string? Cut(JsonNode? trim) => (string?)trim?["trimType"] switch { null or "Vertical" => "plumb", "Perpendicular" => "square", _ => null };

    /// <summary>
    /// A roof offered natively from its planes (decision 882, A4), or why not: a multi-plane roof of one level, straight pivot
    /// edges and no holes, its contour the pivot polygon offset by each edge's overhang (Archicad's Offset overhang), each eave cut
    /// vertical or square to its slope, each gable vertical; or a single-plane roof whose outline has its low edge along the pivot
    /// line's direction, its other edges vertical. Its layers are its skins bottom up. The plan as Lapin's roof (<see cref="ForeignElement.Intent"/>).
    /// </summary>
    public static (ForeignElement? Element, string? Why) Roof(ArchicadModel m, ArchicadElement r, string id, string storeyId, double storeyLevel, Vec3 shift)
    {
        var d = r.Details;
        var (skins, why) = RoofSkins(m, d);
        if (skins == null) return (null, why);
        if ((d["holes"] as JsonArray)?.Count > 0) return (null, "a roof with holes (in a later stage)");
        if (d["polygonArcs"] is JsonArray { Count: > 0 } || d["pivotPolygonArcs"] is JsonArray { Count: > 0 }) return (null, "a roof with curved edges (in a later stage)");
        var z = storeyLevel + N(d, "level") + shift.Z;
        var outline = Polygon(d["polygonOutline"]).Select(p => p + shift.Xy).ToList();
        var trims = d["edgeTrims"] as JsonArray ?? [];
        var edges = new JsonArray();
        List<Vec2> contour;
        if (S(d, "roofClass") == "MultiPlane")
        {
            if ((d["levels"] as JsonArray)?.Count is not 1) return (null, "a roof of several levels (in a later stage)");
            contour = Polygon(d["pivotPolygonOutline"]).Select(p => p + shift.Xy).ToList();
            var pivot = d["pivotEdges"] as JsonArray ?? [];
            if (contour.Count < 3 || pivot.Count != contour.Count) return (null, "a roof whose planes Archicad did not give edge by edge");
            var ccw = Polygon2.SignedArea(contour) > 0;
            var n = contour.Count;
            var rules = new List<(bool Gable, double Pitch, double Overhang)>();
            for (var i = 0; i < n; i++)
            {
                var levels = pivot[i]?["levels"] as JsonArray;
                if (levels is not { Count: 1 } || levels[0] is not JsonObject lv) return (null, "a roof of several levels (in a later stage)");
                rules.Add((S(lv, "angleType") == "Gable", N(lv, "angle") * 180 / Math.PI, N(lv, "eavesOverhang")));
            }
            // The contour as Lapin's overhangs make it, matched to Archicad's corner by corner (its edges' cuts follow them).
            Vec2 Out(int i) { var dir = (contour[(i + 1) % n] - contour[i]).Normalized(); return ccw ? new Vec2(dir.Y, -dir.X) : new Vec2(-dir.Y, dir.X); }
            var made = new List<Vec2>();
            for (var i = 0; i < n; i++)
            {
                var j = (i + n - 1) % n;
                var a = contour[j] + Out(j) * rules[j].Overhang;
                var b = contour[i] + Out(i) * rules[i].Overhang;
                if (Meet(a, contour[i] - contour[j], b, contour[(i + 1) % n] - contour[i]) is not { } corner) return (null, "a roof whose contour Lapin's overhangs do not make");
                made.Add(corner);
            }
            if (outline.Count != n) return (null, "a roof whose contour is not its pivot polygon offset by its overhangs (edited by hand)");
            var at = made.Select(c => outline.FindIndex(o => (o - c).Length < 1e-3)).ToList();
            if (at.Any(k => k < 0)) return (null, "a roof whose contour is not its pivot polygon offset by its overhangs (edited by hand)");
            for (var i = 0; i < n; i++)
            {
                // Archicad's contour edge over pivot edge i: from the corner at i to the one at i + 1.
                var k = at[i];
                var trim = at[(i + 1) % n] == (k + 1) % n ? trims.ElementAtOrDefault(k) : at[(i + 1) % n] == (k + n - 1) % n ? trims.ElementAtOrDefault((k + n - 1) % n) : null;
                var cut = Cut(trim);
                if (cut == null) return (null, "a roof edge cut at an angle or horizontally (Lapin cuts its eaves plumb or square)");
                var (gable, pitch, overhang) = rules[i];
                if (!gable && pitch is < 1 or > 75) return (null, "a roof plane steeper than 75° or flatter than 1°");
                edges.Add((JsonNode)new JsonObject { ["kind"] = gable ? "gable" : "eave", ["pitch"] = Math.Round(pitch, 6), ["overhang"] = Math.Round(overhang, 6), ["cut"] = gable ? "plumb" : cut });
            }
        }
        else
        {
            // One plane: about its pivot line, rising to the side its body is higher on; its low edge the outline's along the line.
            if (outline.Count < 3) return (null, "a roof without an outline");
            var pl = d["pivotLine"];
            var p0 = P(pl?["begin"]) + shift.Xy; var p1 = P(pl?["end"]) + shift.Xy;
            if ((p1 - p0).Length < 1e-6) return (null, "a roof without a pivot line");
            var dir = (p1 - p0).Normalized();
            var left = new Vec2(-dir.Y, dir.X);
            var pitch = N(d, "angle") * 180 / Math.PI;
            if (pitch is < 1 or > 75) return (null, "a roof plane steeper than 75° or flatter than 1°");
            var verts = r.Bodies.SelectMany(b => b.Vertices).Select(v => v + shift).ToList();
            if (verts.Count == 0) return (null, "a roof without a body");
            // The side the plane rises on: where the body's points stand higher.
            var slope = verts.Select(v => (Vec2.Dot(v.Xy - p0, left), v.Z)).ToList();
            var meanS = slope.Average(x => x.Item1); var meanZ = slope.Average(x => x.Item2);
            var cov = slope.Sum(x => (x.Item1 - meanS) * (x.Item2 - meanZ));
            var up = cov >= 0 ? left : -left;
            var n = outline.Count;
            var low = Enumerable.Range(0, n).Where(i => Math.Abs(Vec2.Cross((outline[(i + 1) % n] - outline[i]).Normalized(), dir)) < 1e-6)
                .Select(i => (i, s: Vec2.Dot(outline[i] - p0, up))).OrderBy(x => x.s).Select(x => (int?)x.i).FirstOrDefault();
            var minS = outline.Min(q => Vec2.Dot(q - p0, up));
            if (low is not { } li || Math.Abs(Vec2.Dot(outline[li] - p0, up) - minS) > 1e-6) return (null, "a single-plane roof whose low edge does not run along its pivot line");
            contour = outline;
            // Lapin's plane rests on the contour's low edge: the pivot line's level moved down the slope to it.
            z += minS * Math.Tan(pitch * Math.PI / 180);
            for (var i = 0; i < n; i++)
            {
                var cut = Cut(trims.ElementAtOrDefault(i));
                var e = (outline[(i + 1) % n] - outline[i]).Normalized();
                if (i == li)
                {
                    if (cut == null) return (null, "a roof edge cut at an angle or horizontally (Lapin cuts its eaves plumb or square)");
                    edges.Add((JsonNode)new JsonObject { ["kind"] = "eave", ["pitch"] = Math.Round(pitch, 6), ["overhang"] = 0, ["cut"] = cut });
                    continue;
                }
                // Lapin's other edges are vertical: Archicad's must be, or square to the slope along it (vertical too).
                var vertical = cut == "plumb" || cut == "square" && Math.Abs(Vec2.Dot(e, dir)) < 1e-6;
                if (!vertical) return (null, "a single-plane roof with an edge other than its eave cut square to its slope");
                edges.Add((JsonNode)new JsonObject { ["kind"] = "gable", ["pitch"] = 0, ["overhang"] = 0 });
            }
        }
        var intent = new JsonObject
        {
            ["kind"] = "roof", ["z"] = Math.Round(z, 6),
            ["contour"] = new JsonArray([.. contour.Select(c => (JsonNode)new JsonArray(Math.Round(c.X, 9), Math.Round(c.Y, 9)))]),
            ["edges"] = edges,
            ["layers"] = new JsonArray([.. skins.Select(x => (JsonNode)new JsonObject { ["material"] = x.Material, ["thickness"] = x.Thickness })]),
        };
        var e2 = new ForeignElement(id, IfcClass.Roof, null, r.IdText is { Length: > 0 } t ? t : null, null, storeyId, [], null, [], CompositeName(m, d), null,
            [.. OneCore(skins).Select(x => (x.Material, x.Thickness, x.Core))], skins[^1].Material, new JsonObject(), Intent: intent);
        return (e2, null);
    }

    /// <summary>A GlobalId derived from another and a word (an opening's, from its door's), the same every time.</summary>
    public static string Derived(string from, string what) => GlobalId.FromGuid(new Guid(Md5.HashData(System.Text.Encoding.UTF8.GetBytes(from + "\n" + what))));
}
