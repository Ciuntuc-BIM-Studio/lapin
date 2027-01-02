using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.SiteWorks;

/// <summary>
/// Excavations for foundations (decision 5253): the earth dug out so the foundations can be cast, an element of its own laid
/// out from the footings it serves and followed as they change (never stored: its body is worked out on every ask, so a footing
/// moved moves its trench and the excavation keeps its id).
///
/// <para>Each footing's sole (its lowest part) gives a piece: a strip's the rectangle along its axis over the sole's whole
/// extent (an L's sole reaches the outer corner, so two pieces meet square there; a T's stem stops at the run's face, inside
/// the run's trench), a pad's the sole's outline; each widened by the working space and dug from the sole's underside (less the
/// blinding) up to the top, its sides battered outward by the slope (horizontal per vertical; vertical when shored). The pieces
/// are united (manifold) into one body per house.</para>
///
/// <para>A trench or a general pit: <c>auto</c> digs one pit when the ground left between two trenches that do not meet (their
/// tops' distance) would be narrower than <c>minBerm</c>, trenches otherwise. A pit is the convex hull of the pieces' bottoms at
/// the shallowest underside, battered up to the top, with the deeper footings' trenches dug on below it.</para>
///
/// <para>The top: its own (<c>top</c>, a height in the model), else the ground there (the terrain's average over the pieces),
/// else the level of the storey nearest ±0,00; less the topsoil stripped first (<c>topsoil</c>). A topsoil strip
/// (<c>kind: topsoil</c>, IFC TOPSOILREMOVAL) is the footings' hull widened by <c>margin</c>, <c>depth</c> deep.</para>
///
/// <para>Volumes (Lapin_EarthworkQuantities): the cut in the bank; loose, times the swell factor; what the foundations take of
/// it (their parts below the top, the blinding); the backfill (the rest); the spoil to haul (what the foundations displace,
/// loose). The values Lapin ships (working space 0,30 m, slope 0,5, swell 1,25, berm 0,60 m, topsoil margin 1,50 m) are
/// indicative samples, each the element's own and editable.</para>
///
/// IFC: an IfcEarthworksCut TRENCH, EXCAVATION or TOPSOILREMOVAL (a proxy before IFC 4.3), in the execution phase (dug and
/// backfilled there, so the finished building does not show it).
/// </summary>
public static class Excavations
{
    public const string Class = "LapinExcavation";
    public const string Color = "#9c7a54";
    public const string MaterialName = "Excavation";
    public static readonly string[] Kinds = ["auto", "trench", "pit", "topsoil"];

    // Indicative samples (decision 5253): each the element's own attribute, editable in Properties.
    public const double WorkingSpace = 0.3, Batter = 0.5, Swell = 1.25, MinBerm = 0.6, Margin = 1.5, TopsoilDepth = 0.2;

    /// <summary>What an excavation is dug by: read from its attributes over the samples.</summary>
    public sealed record Spec(string Kind, double WorkingSpace, double Batter, bool Shoring, double Swell, double Blinding, double MinBerm, double? Top, double Topsoil, double Depth, double Margin);

    public static Spec SpecOf(Entity e)
    {
        var kind = Kinds.Contains(e.Str("kind")) ? e.Str("kind")! : "auto";
        var shoring = e.Bool("shoring");
        return new(kind, Math.Max(0, e.NumOrNull("workingSpace") ?? WorkingSpace), shoring ? 0 : Math.Clamp(e.NumOrNull("batter") ?? Batter, 0, 5), shoring,
            Math.Clamp(e.NumOrNull("swell") ?? Swell, 1, 3), Math.Max(0, e.NumOrNull("blinding") ?? 0), Math.Max(0, e.NumOrNull("minBerm") ?? MinBerm), e.NumOrNull("top"),
            Math.Max(0, e.NumOrNull("topsoil") ?? 0), Math.Max(0.01, e.NumOrNull("depth") ?? TopsoilDepth), Math.Max(0, e.NumOrNull("margin") ?? Margin));
    }

    /// <summary>A slope given as a batter (horizontal per vertical) or an angle from the horizontal (degrees; 90 vertical).</summary>
    public static double? BatterFrom(JsonObject a)
    {
        if (Json.Number(a["slope"]) is { } s) return s >= 0 ? s : throw new CommandException("A slope is how far the side goes out per metre down: 0 or more.");
        if (Json.Number(a["slopeAngle"]) is { } deg)
        {
            if (!(deg > 0 && deg <= 90)) throw new CommandException("A slope's angle is from the horizontal, more than 0° and at most 90° (vertical).");
            return deg >= 90 - 1e-9 ? 0 : Math.Round(1 / Math.Tan(deg * Math.PI / 180), 6);
        }
        return null;
    }

    /// <summary>The footings an excavation serves (those still there).</summary>
    public static List<Entity> FootingsOf(IModelView m, Entity e) =>
        (e.Attrs["footings"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Select(m.Get).OfType<Entity>().Where(f => f.Class == IfcClass.Footing).ToList() ?? [];

    // ─────────────────────────────────────────────────────────── the pieces

    /// <summary>One footing's dig: its bottom outline (counter-clockwise, widened by the working space) at its underside; the footing's sole, parts and their bottom area.</summary>
    public sealed record Piece(string Footing, Vec2[] Bottom, double Z, IReadOnlyList<Solid> Bodies, double SoleArea);

    static ElementGeometry? ElementBody(Entity f, IModelView m, IServices s)
    {
        try { return (StoredBodies.Has(f) ? new GeometryProducer(StoredBodies.Geometry) : s.Get<IGeometryProducers>()?.Geometry(f.Class))?.Invoke(f, m, s); }
        catch (CommandException) { return null; }
    }

    /// <summary>The pieces of the footings: one per footing (a curved strip's one per chord of its axis).</summary>
    public static List<Piece> Pieces(IModelView m, IServices s, IReadOnlyList<Entity> footings, double ws, double blinding, List<string> problems)
    {
        var o = new List<Piece>();
        foreach (var f in footings)
        {
            if (ElementBody(f, m, s) is not { Parts.Count: > 0 } g) { problems.Add($"{f.Name} has no body to dig for."); continue; }
            var bodies = g.Parts.Select(p => p.Solid).Where(x => x.Vertices.Length > 0).ToList();
            if (bodies.Count == 0) continue;
            var sole = bodies.MinBy(b => b.Vertices.Min(v => v.Z))!;
            var z = sole.Vertices.Min(v => v.Z) - blinding;
            var soleArea = Enumerable.Range(0, sole.Faces.Length).Where(i => sole.Faces[i].Normal.Z < -0.99).Sum(i => Measure.FaceArea(sole, i));
            if (f.Attrs["start"] is JsonArray && f.Attrs["end"] is JsonArray)
            {
                var c = PathCurve.Of(f);
                if (c.Chord < 1e-3) continue;
                // The sole's extent along and across its axis.
                var (s0, s1, y0, y1) = (double.PositiveInfinity, double.NegativeInfinity, double.PositiveInfinity, double.NegativeInfinity);
                foreach (var v in sole.Vertices)
                {
                    var p = v.Xy;
                    var at = c.Project(p);
                    var y = Vec2.Dot(p - c.PointAt(at), c.TangentAt(at).Perp);
                    (s0, s1, y0, y1) = (Math.Min(s0, at), Math.Max(s1, at), Math.Min(y0, y), Math.Max(y1, y));
                }
                var stations = c.IsArc ? Stations(c, s0, s1) : [s0, s1];
                // Between chords of an arc, each runs on past its neighbour's joint far enough to close the outer side's gap.
                var reach = Math.Max(Math.Abs(y0), Math.Abs(y1)) + ws;
                for (var k = 0; k + 1 < stations.Count; k++)
                {
                    var (pa, pb) = (c.PointAt(stations[k]), c.PointAt(stations[k + 1]));
                    var dir = (pb - pa).Normalized();
                    var left = dir.Perp;
                    var joint = c.IsArc ? reach * Math.Tan((stations[k + 1] - stations[k]) / c.Radius / 2) + 1e-3 : 0;
                    var (a, b) = (pa - dir * (k == 0 ? ws : joint), pb + dir * (k + 2 == stations.Count ? ws : joint));
                    var bottom = new[] { a + left * (y0 - ws), b + left * (y0 - ws), b + left * (y1 + ws), a + left * (y1 + ws) };
                    o.Add(new Piece(f.Id, [.. Polygon2.EnsureCcw(bottom)], z, k == 0 ? bodies : [], k == 0 ? soleArea : 0));
                }
            }
            else
            {
                var hull = Hull(sole.Vertices.Select(v => v.Xy));
                if (hull.Count < 3) continue;
                o.Add(new Piece(f.Id, ws > 0 ? Polygon2.Offset(hull, [ws]) : [.. hull], z, bodies, soleArea));
            }
        }
        return o;
    }

    /// <summary>Stations along an arc from <paramref name="s0"/> to <paramref name="s1"/>, in chords (the one rule for curves).</summary>
    static List<double> Stations(PathCurve c, double s0, double s1)
    {
        var n = Chords.Count(c.Radius, Math.Abs(s1 - s0) / c.Radius);
        return Enumerable.Range(0, n + 1).Select(i => s0 + (s1 - s0) * i / n).ToList();
    }

    /// <summary>A convex hull, counter-clockwise (Andrew's monotone chain).</summary>
    public static List<Vec2> Hull(IEnumerable<Vec2> points)
    {
        var p = points.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
        if (p.Count < 3) return p;
        var h = new List<Vec2>();
        for (var pass = 0; pass < 2; pass++)
        {
            var start = h.Count;
            foreach (var q in pass == 0 ? p : Enumerable.Reverse(p))
            {
                while (h.Count >= start + 2 && Vec2.Cross(h[^1] - h[^2], q - h[^2]) <= 1e-12) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
        }
        return h;
    }

    /// <summary>The distance between two convex outlines; 0 when they overlap.</summary>
    public static double Distance(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        if (a.Any(p => Polygon2.Contains(b, p)) || b.Any(p => Polygon2.Contains(a, p))) return 0;
        var d = double.PositiveInfinity;
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
                d = Math.Min(d, Polyline2.SegmentsDistance(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]));
        return d;
    }

    /// <summary>A piece's top outline: its bottom widened by the batter over the depth.</summary>
    static Vec2[] TopOf(Vec2[] bottom, double depth, double batter) => depth * batter > 1e-9 ? Polygon2.Offset(bottom, [depth * batter]) : bottom;

    /// <summary>
    /// Whether the pieces make a pit: two pieces of different footings whose bottoms do not meet (they would, at a corner or
    /// a T) and whose tops come within <paramref name="minBerm"/> of each other.
    /// </summary>
    public static bool MakesPit(IReadOnlyList<Piece> pieces, double top, double batter, double minBerm)
    {
        for (var i = 0; i < pieces.Count; i++)
            for (var j = i + 1; j < pieces.Count; j++)
            {
                if (pieces[i].Footing == pieces[j].Footing || Distance(pieces[i].Bottom, pieces[j].Bottom) <= 1e-6) continue;
                if (Distance(TopOf(pieces[i].Bottom, top - pieces[i].Z, batter), TopOf(pieces[j].Bottom, top - pieces[j].Z, batter)) < minBerm - 1e-9) return true;
            }
        return false;
    }

    /// <summary>The level the dig starts from: its own, else the ground's average over the pieces, else the storey nearest ±0,00; less the topsoil.</summary>
    public static double TopLevel(IModelView m, IServices s, Spec spec, IEnumerable<Vec2> at)
    {
        if (spec.Top is { } own) return own - spec.Topsoil;
        var ground = s.Get<IGround>();
        var zs = ground == null ? [] : at.Select(p => ground.ElevationAt(m, p.X, p.Y)).OfType<double>().ToList();
        var level = zs.Count > 0 ? zs.Average() : Spatial.Storeys(m).MinBy(x => Math.Abs(x.Num("elevation")))?.Num("elevation") ?? 0;
        return level - spec.Topsoil;
    }

    // ─────────────────────────────────────────────────────────── the body

    /// <summary>
    /// What a build worked out, for its quantities, the terrain it is dug out of and the work schedule: its kind, its top (the
    /// ground's average over it, or its own) and bottom, the cut, what stands in it, its areas; the solid it takes out of the terrain
    /// (<see cref="Cutter"/>, its sides raised through the ground) and that terrain; the elements standing in it (<see cref="Occupiers"/>).
    /// </summary>
    public sealed record Dig(string Kind, double Top, double Bottom, double Cut, double Occupied, double TopArea, double BottomArea, double SideArea, double Swell, bool Shoring)
    {
        public Solid? Cutter { get; init; }
        public string? Terrain { get; init; }
        public IReadOnlyList<string> Occupiers { get; init; } = [];
        /// <summary>The lowest and highest ground along its top (the same as <see cref="Top"/> on a flat top).</summary>
        public double TopMin { get; init; }
        public double TopMax { get; init; }
    }

    static readonly ConditionalWeakTable<ElementGeometry, Dig> Built = new();

    public static Dig? DigOf(ElementGeometry? g) => g != null && Built.TryGetValue(g, out var d) ? d : null;

    /// <summary>The kind a build digs: its own, else (auto) a pit or trenches by the berm rule.</summary>
    public static string Resolve(Spec spec, IReadOnlyList<Piece> pieces, double top) =>
        spec.Kind != "auto" ? spec.Kind : MakesPit(pieces, top, spec.Batter, spec.MinBerm) ? "pit" : "trench";

    /// <summary>The IFC predefined type of a kind.</summary>
    public static string Predefined(string kind) => kind switch { "pit" => "EXCAVATION", "topsoil" => "TOPSOILREMOVAL", _ => "TRENCH" };

    public static string NameOf(string kind) => kind switch { "pit" => "Foundation pit", "topsoil" => "Topsoil strip", _ => "Foundation trench" };

    /// <summary>How far over the highest ground sampled a dig's raised sides go, so they come out of the ground everywhere (m).</summary>
    public const double Clearance = 1.0;

    static readonly RevisionCache<ElementGeometry> Builds = new();

    /// <summary>The excavation's body, worked out once a model revision (its own build, the terrain it is dug out of and the schedule ask it).</summary>
    public static ElementGeometry Geometry(Entity e, IModelView m, IServices s) => Builds.Get(e, m, v => Build(e, v, s));

    /// <summary>What an excavation's build worked out (<see cref="Dig"/>), or null when it digs nothing.</summary>
    public static Dig? DigOf(Entity e, IModelView m, IServices s) => DigOf(Geometry(e, m, s));

    /// <summary>
    /// What an excavation digs, before what stands in it is measured: its body, the solid it takes out of the terrain and that
    /// terrain, its kind, top and bottom, its pieces; or why it digs nothing (<see cref="Shaped.Body"/> null). The terrain reads
    /// this alone, so an edit of what stands in the dig (a wall over it) does not build the terrain again.
    /// </summary>
    public sealed record Shaped(Solid? Body, Solid? Cutter, string? Terrain, string Kind, double Top, double Bottom, IReadOnlyList<Piece> Pieces, IReadOnlyList<Entity> Footings, Spec Spec, IReadOnlyList<string> Problems);

    static readonly RevisionCache<Shaped> Shapes = new();

    /// <summary>The excavation's shape (<see cref="Shaped"/>), worked out once a model revision.</summary>
    public static Shaped ShapeOf(Entity e, IModelView m, IServices s) => Shapes.Get(e, m, v => Shape(e, v, s));

    static Shaped Shape(Entity e, IModelView m, IServices s)
    {
        Shaped None(Spec sp, params IReadOnlyList<string> why) => new(null, null, null, sp.Kind, 0, 0, [], [], sp, why);
        var footings = FootingsOf(m, e);
        var spec = SpecOf(e);
        if (footings.Count == 0) return None(spec, "The footings this excavation was dug for are gone.");
        var problems = new List<string>();
        var pieces = Pieces(m, s, footings, spec.Kind == "topsoil" ? 0 : spec.WorkingSpace, spec.Kind == "topsoil" ? 0 : spec.Blinding, problems);
        if (pieces.Count == 0) return None(spec, problems.Count > 0 ? problems : ["The footings have no body to dig for."]);
        var top = TopLevel(m, s, spec, pieces.SelectMany(p => p.Bottom));
        var booleans = s.Get<ISolidBooleans>();
        // On a terrain, with no top of its own (decision 5289): the dig's sides go on up through the ground and the ground's body
        // cuts it, so its top is the ground's surface, facet by facet, however the site slopes.
        var ground = spec.Top == null && booleans != null && s.Get<IGround>() is { } gs && Centre(pieces) is var at ? gs.BodyUnder(m, s, at.X, at.Y) : null;
        var raised = ground != null ? RaisedTop(m, s, spec, pieces, top) : top;
        var solids = new List<Solid>();
        string kind;
        double bottom;
        if (spec.Kind == "topsoil")
        {
            kind = "topsoil";
            var hull = Hull(pieces.SelectMany(p => p.Bottom));
            var ring = spec.Margin > 0 ? Polygon2.Offset(hull, [spec.Margin]) : [.. hull];
            bottom = top - spec.Depth;
            if (ground != null)
            {
                // Everything over the ground let down by the depth, inside the ring: the earth stripped is that within the ground.
                var low = LowestGround(m, s, ring, out var highest) - spec.Depth - 0.5;
                if (double.IsFinite(highest)) raised = Math.Max(raised, highest + Clearance);
                if (Prism.ExtrudeFootprint(ring, Math.Min(low, bottom - 0.5), raised - Math.Min(low, bottom - 0.5), "topsoil") is { } prism
                    && Try(() => booleans!.Difference(prism, [SolidBuilder.Translate(ground.Body, new Vec3(0, 0, -spec.Depth))], "topsoil")) is { } over)
                    solids.Add(over);
            }
            else if (Prism.ExtrudeFootprint(ring, bottom, spec.Depth, "topsoil") is { } slab) solids.Add(slab);
        }
        else
        {
            var deep = pieces.Where(p => p.Z < top - 1e-3).ToList();
            if (deep.Count < pieces.Count) problems.Add("A footing stands above the top of the dig: nothing is dug for it.");
            if (deep.Count == 0) return None(spec, problems);
            kind = Resolve(spec, deep, top);
            bottom = deep.Min(p => p.Z);
            if (kind == "pit")
            {
                // The whole at the shallowest underside, the deeper footings' trenches on below it.
                var floor = deep.Max(p => p.Z);
                var hull = Hull(deep.SelectMany(p => p.Bottom)).ToArray();
                if (Loft(hull, floor, TopOf(hull, raised - floor, spec.Batter), raised) is { } pit) solids.Add(pit);
                foreach (var p in deep.Where(p => p.Z < floor - 1e-3))
                    if (Loft(p.Bottom, p.Z, TopOf(p.Bottom, raised - p.Z, spec.Batter), raised) is { } t) solids.Add(t);
            }
            else
                foreach (var p in deep)
                    if (Loft(p.Bottom, p.Z, TopOf(p.Bottom, raised - p.Z, spec.Batter), raised) is { } t) solids.Add(t);
        }
        if (solids.Count == 0) return None(spec, "Nothing is left to dig.");
        Solid body;
        if (solids.Count == 1) body = solids[0];
        else if (booleans != null)
        {
            try { body = booleans.Union(solids, "excavation") ?? Parts.Combine(solids, "excavation"); }
            catch (InvalidOperationException ex) { problems.Add($"The pieces could not be united ({ex.Message}): the volume counts their overlaps twice."); body = Parts.Combine(solids, "excavation"); }
        }
        else { problems.Add("The pieces need the boolean library (manifold) to be united: the volume counts their overlaps twice."); body = Parts.Combine(solids, "excavation"); }

        // The raised dig cut by the ground (less the topsoil stripped first): what is dug, its top the ground's own facets. The dig
        // goes on below a terrain's base as it was drawn.
        Solid? cutter = null;
        string? terrain = null;
        if (ground != null)
        {
            var earth = spec.Topsoil > 0 && kind != "topsoil" ? SolidBuilder.Translate(ground.Body, new Vec3(0, 0, -spec.Topsoil)) : ground.Body;
            if (Try(() => booleans!.Intersection(body, earth, "excavation")) is { Faces.Length: > 0 } dug)
            {
                cutter = body;
                terrain = ground.Terrain;
                var baseZ = earth.Vertices.Min(v => v.Z);
                if (body.Vertices.Min(v => v.Z) < baseZ - 1e-6 && Measure.Bounds(body) is { } bb
                    && Prism.ExtrudeFootprint([new(bb.Min.X - 1, bb.Min.Y - 1), new(bb.Max.X + 1, bb.Min.Y - 1), new(bb.Max.X + 1, bb.Max.Y + 1), new(bb.Min.X - 1, bb.Max.Y + 1)], bb.Min.Z - 1, baseZ - bb.Min.Z + 1) is { } under
                    && Try(() => booleans!.Intersection(body, under, "excavation")) is { Faces.Length: > 0 } deeper)
                    dug = Try(() => booleans!.Union([dug, deeper], "excavation")) ?? dug;
                body = dug;
            }
            else problems.Add("The dig does not reach into the terrain under it: it starts from the level drawn.");
        }
        else if (spec.Top != null && s.Get<IGround>() is { } own && Centre(pieces) is var c2 && own.BodyUnder(m, s, c2.X, c2.Y) is { } under2)
        {
            // A top of its own: dug as drawn, and taken out of the terrain so (a top under the ground leaves the earth over it).
            cutter = body;
            terrain = under2.Terrain;
            if (own.ElevationAt(m, c2.X, c2.Y) is { } g0 && g0 > top + spec.Topsoil + 0.05) problems.Add("Its own top is under the ground: the earth over it is not dug.");
        }
        return new Shaped(body, cutter, terrain, kind, top, bottom, pieces, footings, spec, problems);
    }

    static ElementGeometry Build(Entity e, IModelView m, IServices s)
    {
        var sh = ShapeOf(e, m, s);
        if (sh.Body is not { } body) return new ElementGeometry([], Diagnostics: [.. sh.Problems]);
        var (kind, top, bottom, pieces, footings, spec, cutter, terrain) = (sh.Kind, sh.Top, sh.Bottom, sh.Pieces, sh.Footings, sh.Spec, sh.Cutter, sh.Terrain);
        var problems = sh.Problems.ToList();
        var booleans = s.Get<ISolidBooleans>();

        // What stands in the dig: the foundations, and what else is below its top inside it (basement walls, a slab's bottom layers, pipes).
        var occupied = 0.0;
        var occupiers = new List<string>();
        if (kind != "topsoil")
        {
            if (booleans != null) occupied = Occupied(m, s, booleans, e, body, footings, occupiers);
            else
                foreach (var p in pieces) foreach (var b in p.Bodies) occupied += VolumeBelow(b, top);
            foreach (var p in pieces) occupied += p.SoleArea * spec.Blinding;
        }
        var (topArea, bottomArea, sideArea) = (0.0, 0.0, 0.0);
        var (topMin, topMax) = (double.PositiveInfinity, double.NegativeInfinity);
        for (var i = 0; i < body.Faces.Length; i++)
        {
            var f = body.Faces[i];
            var area = Measure.FaceArea(body, i);
            // Up: the top (the ground's facets on a terrain); a battered side, wider up, looks outward and down.
            if (f.Normal.Z > 1e-3)
            {
                topArea += area;
                foreach (var k in f.Outer) (topMin, topMax) = (Math.Min(topMin, body.Vertices[k].Z), Math.Max(topMax, body.Vertices[k].Z));
            }
            else if (f.Normal.Z < -0.99) bottomArea += area;
            else sideArea += area;
        }
        if (!double.IsFinite(topMin)) (topMin, topMax) = (top, top);
        var plan = TopOutline(body).Select(loop => new PlanItem("dashed", true, loop)).ToList();
        var material = e.Str("material") is { } mid && m.Get(mid) != null ? mid : null;
        var part = new GeometryPart(NameOf(kind), material != null ? Materials.ColorOf(m, material) : Color, body, material, "excavation");
        var g = new ElementGeometry([part], plan, null, problems.Count > 0 ? problems : null);
        Built.AddOrUpdate(g, new Dig(kind, top, bottom, Measure.Volume(body), occupied, topArea, bottomArea, sideArea, spec.Swell, spec.Shoring)
        {
            Cutter = cutter, Terrain = terrain, Occupiers = occupiers, TopMin = topMin, TopMax = topMax,
        });
        return g;
    }

    static Solid? Try(Func<Solid?> f)
    {
        try { return f(); }
        catch (InvalidOperationException) { return null; }
    }

    static Vec2 Centre(IReadOnlyList<Piece> pieces)
    {
        var pts = pieces.SelectMany(p => p.Bottom).ToList();
        return new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
    }

    /// <summary>
    /// How high a dig's raised sides go on a terrain: <see cref="Clearance"/> over the highest ground sampled at its pieces' corners
    /// and their tops' (battered out to the average ground, then to that height again). A hill rising more than the clearance
    /// between the corners sampled would be cut flat there; trenches and pits are seldom so wide.
    /// </summary>
    static double RaisedTop(IModelView m, IServices s, Spec spec, IReadOnlyList<Piece> pieces, double top)
    {
        var ground = s.Get<IGround>()!;
        var high = top + spec.Topsoil;
        double Sample(double level)
        {
            var max = double.NegativeInfinity;
            foreach (var p in pieces)
                foreach (var q in p.Bottom.Concat(TopOf(p.Bottom, Math.Max(0, level - p.Z), spec.Batter)).Append(Polygon2.Centroid(p.Bottom)))
                    if (ground.ElevationAt(m, q.X, q.Y) is { } z) max = Math.Max(max, z);
            return max;
        }
        var first = Sample(high);
        if (double.IsFinite(first)) high = Math.Max(high, first);
        var second = Sample(high + Clearance);
        if (double.IsFinite(second)) high = Math.Max(high, second);
        return high + Clearance;
    }

    /// <summary>The lowest ground at an outline's corners (for a topsoil strip's prism to start under), and the highest; ±∞ when none is under it.</summary>
    static double LowestGround(IModelView m, IServices s, IReadOnlyList<Vec2> ring, out double highest)
    {
        var ground = s.Get<IGround>()!;
        var zs = ring.Select(p => ground.ElevationAt(m, p.X, p.Y)).OfType<double>().ToList();
        highest = zs.Count > 0 ? zs.Max() : double.NegativeInfinity;
        return zs.Count > 0 ? zs.Min() : double.PositiveInfinity;
    }

    /// <summary>The classes of what may stand in a dig (decision 5289): foundations, walls, floors, columns, piles, beams and the networks' runs.</summary>
    public static readonly string[] StandIn =
        [IfcClass.Footing, IfcClass.Wall, IfcClass.Slab, IfcClass.Column, IfcClass.Pile, IfcClass.Beam, "IfcPipeSegment", "IfcPipeFitting", "IfcDuctSegment", "IfcCableCarrierSegment", "IfcDistributionChamberElement"];

    /// <summary>
    /// The volume the elements standing in the dig take of it: each part's common volume with the dig's body (manifold), for the
    /// elements of <see cref="StandIn"/> round its box (read near, <see cref="NearReads"/>: an element added elsewhere does not build
    /// the excavation again), its own footings always; the elements that take some listed in <paramref name="occupiers"/>.
    /// </summary>
    static double Occupied(IModelView m, IServices s, ISolidBooleans booleans, Entity excavation, Solid body, IReadOnlyList<Entity> footings, List<string> occupiers)
    {
        if (Measure.Bounds(body) is not { } box) return 0;
        var near = (box.Min - new Vec3(1, 1, 1), box.Max + new Vec3(1, 1, 1));
        var seen = new HashSet<string>();
        var candidates = new List<Entity>(footings);
        foreach (var cls in StandIn)
            foreach (var c in NearReads.Candidates(m, cls, near))
            {
                if (footings.Any(f => f.Id == c.Id)) continue;
                // Sorted by the place in their attributes first, an axis's box with a metre round it; the rest by their bodies.
                if (c.Attrs["start"] is JsonArray && c.Attrs["end"] is JsonArray)
                {
                    var (a, b) = (Joins.Start(c), Joins.End(c));
                    var arc = Math.Abs(c.NumOrNull(PathCurve.Key) ?? 0) + 2;
                    if (Math.Max(a.X, b.X) + arc < near.Item1.X || Math.Min(a.X, b.X) - arc > near.Item2.X || Math.Max(a.Y, b.Y) + arc < near.Item1.Y || Math.Min(a.Y, b.Y) - arc > near.Item2.Y) continue;
                }
                if (Spatial.StoreyOf(m, c.Id) is { } st && st.Num("elevation") > box.Max.Z + 1e-6) continue;
                if (m.Get(c.Id) is { } got) candidates.Add(got);
            }
        var total = 0.0;
        foreach (var c in candidates)
        {
            if (c.Id == excavation.Id || !seen.Add(c.Id) || ElementBody(c, m, s) is not { Parts.Count: > 0 } g) continue;
            var mine = 0.0;
            foreach (var p in g.Parts)
            {
                if (!p.HasSolid || Measure.Bounds(p.Solid) is not { } pb || pb.Min.X > box.Max.X || pb.Max.X < box.Min.X || pb.Min.Y > box.Max.Y || pb.Max.Y < box.Min.Y || pb.Min.Z > box.Max.Z || pb.Max.Z < box.Min.Z) continue;
                if (Try(() => booleans.Intersection(body, p.Solid, "occupied")) is { Faces.Length: > 0 } common) mine += Measure.Volume(common);
            }
            if (mine > 1e-6) { total += mine; occupiers.Add(c.Id); }
        }
        return total;
    }

    /// <summary>
    /// The outline of a body's top in plan: the loops its up-facing faces leave once the edges two of them share are taken away (a
    /// terrain's facets make one top of many), each counter-clockwise round the top, clockwise round a hole.
    /// </summary>
    public static List<List<Vec2>> TopOutline(Solid body)
    {
        static (long, long, long) K(Vec3 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6), (long)Math.Round(p.Z * 1e6));
        var edges = new Dictionary<((long, long, long) A, (long, long, long) B), (Vec3 A, Vec3 B)>();
        foreach (var f in body.Faces)
        {
            if (f.Normal.Z <= 1e-3) continue;
            foreach (var loop in f.Holes.Prepend(f.Outer))
                for (var i = 0; i < loop.Length; i++)
                {
                    var (a, b) = (body.Vertices[loop[i]], body.Vertices[loop[(i + 1) % loop.Length]]);
                    var (ka, kb) = (K(a), K(b));
                    if (ka == kb) continue;
                    if (!edges.Remove((kb, ka))) edges[(ka, kb)] = (a, b);
                }
        }
        var from = edges.GroupBy(x => x.Key.A).ToDictionary(g => g.Key, g => new Queue<((long, long, long) B, Vec3 A)>(g.Select(x => (x.Key.B, x.Value.A))));
        var loops = new List<List<Vec2>>();
        foreach (var start in from.Keys.ToList())
            while (from.TryGetValue(start, out var q) && q.Count > 0)
            {
                var loop = new List<Vec2>();
                var at = start;
                for (var guard = 0; guard < edges.Count + 1 && from.TryGetValue(at, out var next) && next.Count > 0; guard++)
                {
                    var (b, a) = next.Dequeue();
                    loop.Add(a.Xy);
                    at = b;
                    if (at == start) break;
                }
                if (loop.Count >= 3) loops.Add(Simplify(loop));
            }
        return loops;
    }

    /// <summary>A loop with its corners in line (the facets' shared corners along a straight side) left out.</summary>
    static List<Vec2> Simplify(List<Vec2> loop)
    {
        var o = new List<Vec2>(loop.Count);
        for (var i = 0; i < loop.Count; i++)
        {
            var (a, p, b) = (loop[(i + loop.Count - 1) % loop.Count], loop[i], loop[(i + 1) % loop.Count]);
            if (Math.Abs(Vec2.Cross(p - a, b - p)) > 1e-9 * Math.Max(1, (b - a).Length) || Vec2.Dot(p - a, b - p) < 0) o.Add(p);
        }
        return o.Count >= 3 ? o : loop;
    }

    /// <summary>The solid between an outline at <paramref name="z0"/> and the same count of points at <paramref name="z1"/>, its sides planar (each outline's edges parallel).</summary>
    public static Solid? Loft(IReadOnlyList<Vec2> bottom, double z0, IReadOnlyList<Vec2> top, double z1)
    {
        if (bottom.Count < 3 || bottom.Count != top.Count || !(z1 - z0 > 1e-6)) return null;
        var n = bottom.Count;
        var (lo, hi) = Polygon2.SignedArea(bottom) > 0 ? (bottom, top) : ((IReadOnlyList<Vec2>)[.. bottom.Reverse()], (IReadOnlyList<Vec2>)[.. top.Reverse()]);
        var verts = lo.Select(p => p.At(z0)).Concat(hi.Select(p => p.At(z1))).ToList();
        var faces = new List<FaceInput>
        {
            new([.. Enumerable.Range(0, n).Reverse()], null, new Vec3(0, 0, -1), "bottom"),
            new([.. Enumerable.Range(n, n)], null, new Vec3(0, 0, 1), "top"),
        };
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            faces.Add(new FaceInput([i, j, n + j, n + i], null, Vec3.Cross(verts[j] - verts[i], verts[n + i] - verts[i]), "side"));
        }
        return SolidBuilder.Make(verts, faces, "excavation");
    }

    /// <summary>
    /// The volume of a closed solid below the level <paramref name="z"/>, exact, with no boolean: by the divergence theorem with
    /// the field (0, 0, z' − z), whose divergence is 1 and which is nought on the cutting plane, so only the faces' parts below
    /// it count, each ∫(z' − z) n_z dA (its triangles clipped at the level).
    /// </summary>
    public static double VolumeBelow(Solid s, double z)
    {
        var v = 0.0;
        foreach (var (ia, ib, ic) in Measure.Triangles(s))
        {
            var poly = Clip([s.Vertices[ia], s.Vertices[ib], s.Vertices[ic]], z);
            for (var k = 1; k + 1 < poly.Count; k++)
            {
                var (a, b, c) = (poly[0], poly[k], poly[k + 1]);
                var nz = Vec3.Cross(b - a, c - a).Z / 2;           // the triangle's area times its normal's z
                v += nz * ((a.Z + b.Z + c.Z) / 3 - z);
            }
        }
        return Math.Abs(v);
    }

    /// <summary>A polygon's part at or below the level (Sutherland–Hodgman).</summary>
    static List<Vec3> Clip(IReadOnlyList<Vec3> poly, double z)
    {
        var o = new List<Vec3>(poly.Count + 2);
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            var (ina, inb) = (a.Z <= z, b.Z <= z);
            if (ina) o.Add(a);
            if (ina != inb) o.Add(a + (b - a) * ((z - a.Z) / (b.Z - a.Z)));
        }
        return o;
    }

    // ─────────────────────────────────────────────────────────── quantities

    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        if (DigOf(g) is not { } d) yield break;
        var backfill = d.Kind == "topsoil" ? 0 : Math.Max(0, d.Cut - d.Occupied);
        var spoil = d.Cut - backfill;
        var q = new List<Quantity>
        {
            new("CutVolume", d.Cut, "VOLUME", "Cut (bank)"),
            new("LooseVolume", d.Cut * d.Swell, "VOLUME", "Cut (loose)"),
            new("OccupiedVolume", d.Kind == "topsoil" ? 0 : Math.Min(d.Cut, d.Occupied), "VOLUME", "Taken by the foundations"),
            new("BackfillVolume", backfill, "VOLUME", "Backfill"),
            new("SpoilVolume", spoil, "VOLUME", "Spoil (bank)"),
            new("SpoilLooseVolume", spoil * d.Swell, "VOLUME", "Spoil to haul (loose)"),
            new("Depth", d.Top - d.Bottom, "LENGTH", "Depth"),
            new("TopArea", d.TopArea, "AREA", "Area at the top"),
            new("BottomArea", d.BottomArea, "AREA", "Area at the bottom"),
        };
        if (d.Shoring) q.Add(new("ShoringArea", d.SideArea, "AREA", "Shoring"));
        yield return new QuantitySet("Lapin_EarthworkQuantities", q);
    }

    public static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>The excavation schedule: each excavation with its kind, depth, areas and volumes, then the totals.</summary>
public sealed class ExcavationSchedule : IScheduleSource
{
    public string Kind => "excavation";
    public string Label => "Excavation schedule";

    static readonly (string Quantity, string Heading)[] Measures =
        [("Depth", "Depth (m)"), ("TopArea", "Top area (m²)"), ("CutVolume", "Cut, bank (m³)"), ("LooseVolume", "Cut, loose (m³)"), ("OccupiedVolume", "Foundations (m³)"),
         ("BackfillVolume", "Backfill (m³)"), ("SpoilLooseVolume", "Spoil to haul, loose (m³)")];

    public ScheduleGrid Grid(IQueryContext q)
    {
        var rows = new List<IReadOnlyList<string>>();
        var totals = new double[Measures.Length];
        foreach (var e in q.Model.OfClass(Excavations.Class).OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            var g = q.Geometry(e.Id);
            var sets = Excavations.Quantities(e, g, q.Model).ToList();
            var row = new List<string> { e.Name, Excavations.DigOf(g)?.Kind ?? Excavations.SpecOf(e).Kind, Excavations.FootingsOf(q.Model, e).Count.ToString(CultureInfo.InvariantCulture) };
            for (var i = 0; i < Measures.Length; i++)
            {
                var v = sets.SelectMany(s => s.Quantities).FirstOrDefault(x => x.Name == Measures[i].Quantity)?.Value;
                row.Add(v is { } x ? Excavations.N(x) : "");
                if (i > 0 && v is { } t) totals[i] += t;
            }
            rows.Add(row);
        }
        if (rows.Count > 0) rows.Add(["Total", "", "", "", .. totals.Skip(1).Select(Excavations.N)]);
        return new ScheduleGrid(Label, ["Excavation", "Kind", "Footings", .. Measures.Select(x => x.Heading)], rows);
    }
}
