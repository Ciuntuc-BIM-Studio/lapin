using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// How a part's definition makes its bodies (docs/plan-parts-editor.md §2, decision 1068): each body extruded, revolved, swept or
/// lofted from the part's own sketches, then kept as a new body, joined to one before it or cut from those before it; after them the
/// part's own steps (<c>features</c>), their numbers worked out from the parameters and their picked faces and edges found again by
/// <see cref="PartAnchors"/>. All in the part's frame, in metres.
/// </summary>
public static class PartBodies
{
    public static readonly string[] Ops = ["extrude", "revolve", "sweep", "loft", PartSubD.Op, PartPanels.Op, PartMesh.Op, PartSculptural.BraidOp, PartSculptural.CarveOp, PartSculptural.ReliefOp, PartPrimitives.Sphere, PartPrimitives.Torus];
    /// <summary>The numbers of a body that may be formulas (its depth and condition aside).</summary>
    internal static readonly string[] BodyNumbers = ["angle", "taper", "twist", "scaleEnd", "twistSteps", "rise", "turns", "thickness", "strands", "pitch", "amplitude", "profileWidth", "profileHeight", "toolDiameter", "vAngle", "startDepth", "midDepth", "endDepth", "rampFraction", "width", "height", "baseThickness", "maxDepth", "borderFade", "cylinderRadius", "dogboneRadius", "radius", PartPrimitives.TubeKey];
    /// <summary>
    /// <c>cutter</c> (decision 1233, docs/plan-cutter-bodies.md): a negative body, never part of the part's own body, taken away from
    /// the other Studio solids and parts of the part's assembly (its group) that it reaches, as a door cuts its wall.
    /// </summary>
    public static readonly string[] Modes = ["new", "join", "cut", Cutter, Driving, Intersect];
    /// <summary><c>intersect</c> (decision 3803, Inventor's Intersect): only what the body shares with the one before it (or <c>of</c>) is left of that one.</summary>
    public const string Intersect = "intersect";
    public const string Cutter = "cutter";
    /// <summary>
    /// <c>driving</c> (decision 3180, docs/plan-studio-furniture-panels.md): a reference volume the part is built round, never part of
    /// its body (no quantities, IFC, part list or volume); its faces are what panels are made from (<see cref="PartPanels"/>).
    /// </summary>
    public const string Driving = PartPanels.Driving;
    /// <summary>A body's <c>holes</c> when every closed outline inside its own is one.</summary>
    public const string AutoHoles = "auto";

    /// <summary>
    /// <c>{op: "union", of?: [names]}</c> (the Sagrada Família's finding 9, decision 4367): a step of the part that unites its bodies
    /// named (every body of its own when <c>of</c> is left out) into the first of them, each touching face sunk a hair into what it
    /// joins (<see cref="Flush.Sunk"/>) so the one body comes out closed; a name united stands for that body in the steps after.
    /// Bodies built as an intersection of two (a section turned one way and the other) are united so after both were made, where a
    /// <c>join</c> would have been cut by the intersection that follows. The first body's material is the body's.
    /// </summary>
    public const string Union = "union";

    /// <summary>The numbers of a step that may be formulas.</summary>
    internal static readonly string[] StepNumbers = ["distance", "radius", "thickness", "count", "rows", "levels", "angle", "scaleX", "scaleY", "startT", "endT", "repeat", "uRepeat", "vRepeat", "heightScale"];
    /// <summary>The points and directions of a step, each number of them maybe a formula.</summary>
    internal static readonly string[] StepVectors = ["point", "normal", "a", "b", "centre", "axis", "step", "rowStep", "levelStep", "by", "bendDir", "baseStart", "baseEnd", "rectOrigin", "rectU", "rectV"];

    /// <summary>The point lists of a step (a flow's guide; a surface flow's grid, rows of points), each number maybe a formula.</summary>
    internal static readonly string[] StepPointLists = ["targetPoints", "targetGrid"];

    /// <summary>The points of a step's point list, a grid's rows flattened.</summary>
    internal static IEnumerable<JsonArray> PointsOf(JsonNode? n)
    {
        foreach (var item in (n as JsonArray ?? []).OfType<JsonArray>())
        {
            if (item.Count > 0 && item[0] is JsonArray) foreach (var p in item.OfType<JsonArray>()) yield return p;
            else yield return item;
        }
    }

    static ISolidBooleans? _booleans;

    /// <summary>The booleans the host gives, remembered: a definition is also built where no services are at hand.</summary>
    internal static void Use(IServices? services) { if (services?.Get<ISolidBooleans>() is { } b) _booleans = b; }
    internal static bool HasBooleans => _booleans != null;

    /// <summary>A body on its way: what it is called, its solid so far, and the inner body of a shell.</summary>
    internal sealed class Item(string name, string? material, Solid solid, Func<JsonObject, (Solid? Inner, string? Problem)>? inner)
    {
        public string Name { get; } = name;
        /// <summary>The body definition a piece comes from when one definition makes several (a braid's unmerged strands):
        /// a step or an operation naming the definition reaches every piece.</summary>
        public string? Group { get; init; }
        /// <summary>A cutter body (<see cref="Cutter"/>): steps may work on it, the part's own bodies never take it in.</summary>
        public bool IsCutter { get; init; }
        /// <summary>A driving body (<see cref="Driving"/>): a reference, drawn as a ghost in the editor, never a body of the part.</summary>
        public bool IsDriving { get; init; }
        public string? Material { get; } = material;
        Solid _solid = solid;
        /// <summary>The body; a free form's made into another (cut, joined, a step) stays smooth for the views (decision 1154).</summary>
        public Solid Solid { get => _solid; set => _solid = SmoothBodies.Carry(value, _solid); }
        public Func<JsonObject, (Solid? Inner, string? Problem)>? Inner { get; } = inner;
    }

    internal sealed record Result(List<Item> Items, List<string> Problems, List<PartAnchors.Corner> Corners, Dictionary<string, string> Hosts)
    {
        /// <summary>The bodies a name stands for now: its own, or the one it was joined to.</summary>
        public IEnumerable<Item> Of(string? name)
        {
            if (name == null) return Items;
            var target = Hosts.GetValueOrDefault(name, name);
            return Items.Where(i => i.Name.Equals(target, StringComparison.OrdinalIgnoreCase) || (i.Group?.Equals(target, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        /// <summary>The part's own bodies a name stands for (a cut or a join never takes a cutter in).</summary>
        public IEnumerable<Item> Own(string? name) => Of(name).Where(i => !i.IsCutter && !i.IsDriving);
    }

    static IEnumerable<JsonObject> Objects(JsonNode? n) => (n as JsonArray ?? []).OfType<JsonObject>();
    static bool Flag(JsonNode? n) => n is JsonValue v && (v.TryGetValue<bool>(out var b) ? b : Json.Number(v) is { } x && x != 0);

    /// <summary>The bodies for some values. Throws what does not read or solve; a step that fails is passed over and told.</summary>
    internal static Result Build(JsonObject def, IReadOnlyDictionary<string, double> values)
    {
        // Planes driven past each other by the values: refused, as Flex says (stage P3).
        if (PartPlanes.Crossing(def, values) is { } crossing) throw new CommandException(crossing);
        // Sketches and bodies on the part's own reference planes put on their origin planes, the planes' formulas in their offsets (P2).
        def = PartPlanes.Flatten(def);
        var r = new Result([], [], [], new(StringComparer.OrdinalIgnoreCase));
        var i = 0;
        foreach (var b in Objects(def["bodies"]))
        {
            var name = Parts.BodyName(b, ++i);
            if (b["when"] is { } when && Parts.Eval(when, values, $"{name}'s condition") == 0) continue;
            List<Item> pieces;
            var firstCorner = r.Corners.Count;
            // A panel whose driving face is gone is passed over and told, the rest of the part still built (the fallback of forum topic 491).
            if (PartPanels.Is(b))
                try { pieces = PartPanels.Pieces(def, b, values, name, r.Corners); }
                catch (CommandException ex) { r.Problems.Add(ex.Message); continue; }
            // A body of regions whose region is lost likewise (docs/plan-sketch-regions-parts.md, stage R2): told, never a silent change.
            else if (PartSketches.FromRegions(b))
                try { pieces = Pieces(def, b, values, name, r.Corners); }
                catch (CommandException ex) { r.Problems.Add(ex.Message); continue; }
            else pieces = Pieces(def, b, values, name, r.Corners);
            if (pieces.Count > 0)
            {
                ApplyBodyModifiers(pieces, b, values, name, r, firstCorner);
                Combine(r, b, name, pieces);
            }
        }
        var k = 0;
        foreach (var f in Objects(def["features"]))
        {
            k++;
            if (Features.Off(f) || f["when"] is { } when && Parts.Eval(when, values, $"Step {k}'s condition") == 0) continue;
            Step(r, f, k, values);
        }
        return r;
    }

    static void Combine(Result r, JsonObject b, string name, List<Item> pieces)
    {
        var mode = (string?)b["mode"] ?? "new";
        var of = (string?)b["of"];
        // A cutter is kept apart, as it is: the assembly's other parts take it away (Cutters), the part itself never does.
        if (mode == Cutter)
        {
            r.Items.AddRange(pieces.Select(p => new Item(p.Name, p.Material, p.Solid, p.Inner) { IsCutter = true, Group = p.Group }));
            return;
        }
        // A driving body is kept apart too: a reference the panels are made from, never a body of the part.
        if (mode == Driving)
        {
            r.Items.AddRange(pieces.Select(p => new Item(p.Name, p.Material, p.Solid, p.Inner) { IsDriving = true, Group = p.Group }));
            return;
        }
        if (mode != "new" && _booleans == null)
        {
            r.Problems.Add($"{name}: it needs the boolean library (manifold), missing here.");
            if (mode == "cut") return;
            mode = "new";
        }
        if (mode == Intersect)
        {
            if ((of == null ? r.Items.LastOrDefault(i => !i.IsCutter && !i.IsDriving) : r.Own(of).FirstOrDefault()) is not { } kept) { r.Items.AddRange(pieces); return; }
            var with = pieces.Count == 1 ? pieces[0].Solid : _booleans!.Union([.. pieces.Select(p => p.Solid)], kept.Solid.Tag);
            if (with == null || !Meet(with, kept.Solid) || _booleans!.Intersection(kept.Solid, with, kept.Solid.Tag) is not { } common) r.Items.Remove(kept);
            else kept.Solid = common;
            r.Hosts[name] = kept.Name;
            return;
        }
        if (mode == "cut")
        {
            foreach (var t in r.Own(of).ToList())
            {
                var tools = pieces.Where(p => Meet(p.Solid, t.Solid)).Select(p => Flush.Proud(p.Solid, t.Solid)).ToList();
                if (tools.Count == 0) continue;
                if (_booleans!.Difference(t.Solid, tools, t.Solid.Tag) is { } left) t.Solid = left; else r.Items.Remove(t);
            }
            return;
        }
        if (mode == "join" && (of == null ? r.Items.LastOrDefault(i => !i.IsCutter && !i.IsDriving) : r.Own(of).FirstOrDefault()) is { } host
            && _booleans!.Union([host.Solid, .. pieces.Select(p => Flush.Sunk(p.Solid, host.Solid))], host.Solid.Tag) is { } one)
        {
            host.Solid = SmoothBodies.Carry(one, [.. pieces.Select(p => p.Solid)]);
            r.Hosts[name] = host.Name;
            return;
        }
        r.Items.AddRange(pieces);
    }

    /// <summary>Whether two bodies' boxes meet (a cut far from a body leaves it as it is).</summary>
    static bool Meet(Solid a, Solid b) =>
        Measure.Bounds(a) is { } p && Measure.Bounds(b) is { } q
        && p.Min.X <= q.Max.X + 1e-6 && q.Min.X <= p.Max.X + 1e-6 && p.Min.Y <= q.Max.Y + 1e-6 && q.Min.Y <= p.Max.Y + 1e-6 && p.Min.Z <= q.Max.Z + 1e-6 && q.Min.Z <= p.Max.Z + 1e-6;

    // ------------------------------------------------------------ the operations

    static List<Item> Pieces(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, List<PartAnchors.Corner> corners)
    {
        var material = (string?)b["material"];
        var own = Parts.Offset(b["offset"], values, name);
        if (PartSubD.Is(b)) return [new(name, material, PartSubD.Build(b, values, name), null)];
        // A fixed body (decision 3805, stage U7): its triangles as kept, moved by its own offset.
        if (PartMesh.Is(b)) return [new(name, material, own.Length < 1e-12 ? PartMesh.Build(b, name) : SolidBuilder.Translate(PartMesh.Build(b, name), own), null)];
        if (PartSculptural.IsSculpturalOp(b)) return PartSculptural.BuildBody(def, b, values, name, _booleans);
        // A sphere or a torus (the Christmas model's gap 3): no outline, its numbers and its offset.
        if (PartPrimitives.Is(b)) return [new(name, material, PartPrimitives.Build(b, values, name, own), null)];
        double Number(string key, double none = 0) => b[key] == null ? none : Parts.Eval(b[key], values, $"{name}'s {key}");
        var (outlines, plane, off, sketch) = Source(def, b, values, name);
        var (u, v, n) = Parts.Frame(plane);
        Vec3 World(Vec2 p) => off + u * p.X + v * p.Y;
        List<Vec3> W(IReadOnlyList<Vec2> ring) => [.. ring.Select(World)];
        var op = (string?)b["op"] ?? "extrude";
        var o = new List<Item>();
        var piece = 0;
        foreach (var (outer, holes) in outlines)
        {
            if (outer.Count < 3) continue;
            void Corners(int end, Func<Vec3, Vec3> map)
            {
                var loop = 0;
                foreach (var ring in holes.Prepend(outer))
                {
                    for (var k = 0; k < ring.Count; k++) corners.Add(new(name, piece, loop, k, ring.Count, end, map(World(ring[k]))));
                    loop++;
                }
            }
            switch (op)
            {
                case "revolve":
                {
                    var (at, dir) = Axis(sketch, b, values, name);
                    var angle = b["angle"] == null ? 360 : Parts.Eval(b["angle"], values, $"{name}'s angle");
                    // An outline on both sides of its axis would turn through itself.
                    var across = new Vec2(-dir.Y, dir.X);
                    if (outer.Min(p => Vec2.Dot(p - at, across)) < -1e-6 && outer.Max(p => Vec2.Dot(p - at, across)) > 1e-6)
                        throw new CommandException($"{name}: its outline crosses the axis it turns about; keep it on one side.");
                    var (a3, d3) = (World(at), (u * dir.X + v * dir.Y).Normalized());
                    var turned = Solids.Revolve(W(outer), [.. holes.Select(h => (IReadOnlyList<Vec3>)W(h))], a3, d3, angle)
                        ?? throw new CommandException($"{name} could not be turned about its axis.");
                    Corners(0, p => p);
                    Corners(1, p => Features.Turn(p, a3, d3, angle * Math.PI / 180));
                    o.Add(new(name, material, turned, null));
                    break;
                }
                case "sweep":
                {
                    var (line, up) = PartPaths.Of(def, b, values, name, own);
                    var change = new Solids.SweepShape(Number("twist"), Number("scaleEnd", 1), Number("rise"), Number("turns", 1)) { Upright = Flag(b["upright"]) };
                    var swept = Solids.FollowMe(W(outer), [.. holes.Select(h => (IReadOnlyList<Vec3>)W(h))], line, change, up);
                    Corners(0, p => p);
                    o.Add(new(name, material, swept.Solid ?? throw new CommandException($"{name}: {swept.Problem}"), null));
                    break;
                }
                case "loft":
                {
                    // Every profile, inline ({points, plane?, offset?}) or a sketch, stands at the body's own offset plus its own: its
                    // offset is from the body's (Sagrada finding 8). match: "index" lines them up corner to corner, "length" by length, none
                    // (auto) corner to corner when every profile has as many corners (decisions 4352, 4354).
                    var rings = new List<IReadOnlyList<Vec2>> { outer };
                    var worlds = new List<Func<Vec2, Vec3>> { World };
                    foreach (var entry in b["profiles"] as JsonArray ?? [])
                    {
                        if (entry is JsonObject po)
                        {
                            var pPlane = (string?)po["plane"] ?? plane;
                            var (su, sv, _) = Parts.Frame(pPlane);
                            var so = own + Parts.Offset(po["offset"], values, name);
                            var pts = CornerRing(po["points"], values, $"{name}'s profile");
                            if (pts.Count < 3) throw new CommandException($"{name}: an inline profile needs at least three corners.");
                            rings.Add(pts);
                            worlds.Add(q => so + su * q.X + sv * q.Y);
                            continue;
                        }
                        var id = (string?)entry;
                        var s = PartSketches.Find(def, id) ?? throw new CommandException($"A profile of {name} is gone.");
                        var (su2, sv2, _) = Parts.Frame((string?)s["plane"] ?? "xy");
                        var so2 = own + Parts.Offset(s["offset"], values, name);
                        rings.Add(PartSketches.Outlines(PartSketches.Solved(s, values), new JsonObject { ["holes"] = AutoHoles }, name)[0].Outer);
                        worlds.Add(q => so2 + su2 * q.X + sv2 * q.Y);
                    }
                    var match = Solids.MatchOf((string?)b["match"]) ?? throw new CommandException($"{name}: {Solids.MatchProblem}");
                    var lofted = Solids.LoftThrough(rings, worlds, smooth: Flag(b["smooth"]), match: match);
                    Corners(0, p => p);
                    o.Add(new(name, material, lofted.Solid ?? throw new CommandException($"{name}: {lofted.Problem}"), null));
                    break;
                }
                default:
                {
                    var depth = Parts.Eval(b["depth"], values, $"{name}'s depth");
                    if (Math.Abs(depth) < 1e-6) continue;
                    var dogboneR = Number("dogboneRadius");
                    var dogStyle = (string?)b["dogboneStyle"] ?? "dogbone";
                    // CNC corner relief on the outline and on every cutout ring (its material outside it).
                    var effOuter = dogboneR > 1e-5 ? Carve.AddDogbones(outer, dogboneR, dogStyle) : outer;
                    var effHoles = dogboneR > 1e-5 ? holes.Select(h => Carve.AddDogbones(h, dogboneR, dogStyle, materialInside: false)).ToList() : holes;
                    var start = Flag(b["symmetric"]) ? -depth / 2 : 0;
                    Solid? Prismatic(IReadOnlyList<Vec2> ring, IEnumerable<IReadOnlyList<Vec2>> inner, double s0, double s1) =>
                        Prism.Extrude([.. W(ring).Select(p => p + n * s0)], [.. inner.Select(h => (IReadOnlyList<Vec3>)W(h).Select(p => p + n * s0).ToList())], n * (s1 - s0), "part");
                    var change = new Solids.ExtrusionChange(Number("taper"), Number("twist"), Number("scaleEnd", 1), TwistAbout(b, values, name), (int)Math.Round(Number("twistSteps")));
                    if (change.Changes)
                    {
                        if (change.Problem is { } why) throw new CommandException($"{name}: {why}");
                        var taper = change.Taper;
                        // The outline at a depth: moved in by the taper (its holes out), grown and turned about the twist's centre by their shares (decision 4348).
                        var centre = change.Centre(outer);
                        IReadOnlyList<Vec2> Section(IReadOnlyList<Vec2> ring, bool hole, double s) =>
                            Solids.ChangedSection(ring, hole, s, start, depth, change, centre)
                            ?? throw new CommandException($"{name}: the taper is too steep for its outline over this depth, its sides would meet.");
                        Solid? Changing(IReadOnlyList<Vec2> ring, IReadOnlyList<IReadOnlyList<Vec2>> inner, double s0, double s1)
                        {
                            var made = Solids.ExtrudeChanged(ring, inner, World, n, start, depth, s0, s1, change, centre);
                            return made.Solid ?? throw new CommandException($"{name}: {made.Problem}");
                        }
                        var changed = Changing(outer, [.. holes], start, start + depth) ?? throw new CommandException($"{name} could not be pushed so.");
                        var e = 0;
                        foreach (var ring in holes.Prepend(outer))
                        {
                            var top = Section(ring, e > 0, start + depth);
                            for (var k = 0; k < ring.Count; k++)
                            {
                                corners.Add(new(name, piece, e, k, ring.Count, 0, World(ring[k]) + n * start));
                                corners.Add(new(name, piece, e, k, ring.Count, 1, World(top[k]) + n * (start + depth)));
                            }
                            e++;
                        }
                        o.Add(new(name, material, changed, f =>
                        {
                            var t = Json.Number(f["thickness"]) ?? 0;
                            var open = (string?)f["open"] ?? "none";
                            var sg = Math.Sign(depth);
                            var s0 = start + sg * (open is "start" or "both" ? -1e-3 : t);
                            var s1 = start + depth - sg * (open is "end" or "both" ? -1e-3 : t);
                            if (Math.Sign(s1 - s0) != sg) return (null, "the walls are thicker than the body is deep.");
                            // The wall measured square to its leaning side.
                            var across = t / Math.Cos(taper * Math.PI / 180);
                            if (Solids.Inset(outer, across) is not { } io) return (null, "the walls are too thick for the outline.");
                            var ih = holes.Select(h => Solids.Inset(h, -across)).ToList();
                            if (ih.Any(h => h == null)) return (null, "the walls are too thick round a hole.");
                            try { return (Changing(io, [.. ih.Select(h => h!)], s0, s1), null); }
                            catch (CommandException) { return (null, "the walls are too thick where its sides come together."); }
                        }));
                        break;
                    }
                    if (Prismatic(effOuter, effHoles, start, start + depth) is not { } solid) continue;
                    Corners(0, p => p + n * start);
                    Corners(1, p => p + n * (start + depth));
                    o.Add(new(name, material, solid, f =>
                    {
                        // A shell's inner body: the outline moved in, its ends in by the thickness or open.
                        var t = Json.Number(f["thickness"]) ?? 0;
                        var open = (string?)f["open"] ?? "none";
                        const double past = 1e-3;
                        var sg = Math.Sign(depth);
                        var s0 = start + sg * (open is "start" or "both" ? -past : t);
                        var s1 = start + depth - sg * (open is "end" or "both" ? -past : t);
                        if (Math.Sign(s1 - s0) != sg) return (null, "the walls are thicker than the body is deep.");
                        if (Solids.Inset(outer, t) is not { } io) return (null, "the walls are too thick for the outline.");
                        var ih = holes.Select(h => Solids.Inset(h, -t)).ToList();
                        return ih.Any(h => h == null) ? (null, "the walls are too thick round a hole.") : (Prismatic(io, ih!, s0, s1), null);
                    }));
                    break;
                }
            }
            piece++;
        }
        return o;
    }

    /// <summary>
    /// What a body is drawn from: its closed outlines (each with its holes) on its plane, and where that plane stands (the body's own
    /// offset and its sketch's); the sketch, when it has one.
    /// </summary>
    internal static (List<(List<Vec2> Outer, List<List<Vec2>> Holes)> Outlines, string Plane, Vec3 Off, JsonObject? Sketch) Source(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var off = Parts.Offset(b["offset"], values, name);
        if (b["sketch"] != null)
        {
            var sketch = PartSketches.Find(def, (string?)b["sketch"]) ?? throw new CommandException($"{name}'s sketch is gone.");
            off += Parts.Offset(sketch["offset"], values, name);
            return ([.. PartSketches.Outlines(PartSketches.Solved(sketch, values), b, name).SelectMany(o => Holed(o.Outer, o.Holes, name))], (string?)sketch["plane"] ?? "xy", off, sketch);
        }
        var outer = CornerRing(b["points"], values, $"{name}'s corners");
        var holes = (b["holes"] as JsonArray ?? []).Select(h => CornerRing(h, values, $"{name}'s holes")).Where(h => h.Count >= 3).ToList();
        return (Holed(outer, holes, name), (string?)b["plane"] ?? "xy", off, null);
    }

    /// <summary>
    /// A body's own corners (<c>[[x, y] | [x, y, bulge]…]</c>, each number maybe a formula) as its outline: a corner's third number
    /// (the Trei Ierarhi finding 11, decision 4457) bends the side from it to the next into an arc, as a profile's or a drafted
    /// polyline's (DXF's bulge: tan of a quarter of the arc's turn, positive anticlockwise; 1 a half circle), laid by the one rule for
    /// curves (<see cref="Chords"/>, <see cref="Bulge.Points"/>).
    /// </summary>
    internal static List<Vec2> CornerRing(JsonNode? pts, IReadOnlyDictionary<string, double> values, string what)
    {
        var given = (pts as JsonArray ?? []).OfType<JsonArray>().ToList();
        var at = given.Select(p => new Vec2(Parts.Eval(p[0], values, what), Parts.Eval(p[1], values, what))).ToList();
        if (!given.Any(p => p.Count > 2)) return at;
        var o = new List<Vec2>();
        for (var i = 0; i < at.Count; i++)
        {
            var side = Bulge.Points(at[i], at[(i + 1) % at.Count], given[i].Count > 2 ? Parts.Eval(given[i][2], values, what) : 0);
            o.AddRange(side.Take(side.Count - 1));
        }
        return o;
    }

    /// <summary>Whether a corner reads: [x, y] or [x, y, bulge], the bulge a number (it is kept when the corners are made a sketch).</summary>
    internal static bool CornerReads(JsonNode? p) =>
        p is JsonArray { Count: 2 } || p is JsonArray { Count: 3 } c && c[2] is JsonValue v && v.TryGetValue<double>(out var x) && double.IsFinite(x);

    /// <summary>Whether a corner bends the side after it.</summary>
    internal static bool Bent(JsonNode? p) => p is JsonArray { Count: 3 } c && Json.Number(c[2]) is { } x && Math.Abs(x) > Bulge.Straight;

    const double HoleTol = 1e-7;

    /// <summary>
    /// An outline and its holes as solids take them (the Trei Ierarhi finding 9, decision 4455): as they are when every hole lies
    /// inside the outline clear of it and of the other holes; else the holes are taken out of the outline (a hole touching or crossing
    /// its edge is a notch: a portal's opening down to its foot makes a U), which may leave several outlines. Refused, naming the body
    /// and the hole, when nothing is left. A hole touching its outline was taken as an inner loop, and the body was not closed.
    /// </summary>
    internal static List<(List<Vec2> Outer, List<List<Vec2>> Holes)> Holed(List<Vec2> outer, List<List<Vec2>> holes, string name)
    {
        if (holes.Count == 0 || outer.Count < 3) return [(outer, holes)];
        var clear = holes.All(h => Clear(h, outer) && Polygon2.Inside([[.. outer]], h[0]));
        for (var a = 0; clear && a < holes.Count; a++)
            for (var b = a + 1; clear && b < holes.Count; b++)
                clear = Clear(holes[a], holes[b]) && !Polygon2.Inside([[.. holes[b]]], holes[a][0]) && !Polygon2.Inside([[.. holes[a]]], holes[b][0]);
        if (clear) return [(outer, holes)];
        var left = Subtract(outer, holes);
        if (left.Count > 0) return left;
        var whole = holes.FindIndex(h => Subtract(outer, [h]).Count == 0);
        throw new CommandException(whole >= 0 ? $"{name}'s hole {whole + 1} covers its whole outline: nothing of the body is left."
            : $"{name}'s holes together cover its whole outline: nothing of the body is left.");
    }

    static List<(List<Vec2> Outer, List<List<Vec2>> Holes)> Subtract(List<Vec2> outer, List<List<Vec2>> holes)
    {
        var segs = new List<RegionBooleans.Seg>();
        void Add(List<Vec2> ring, int operand)
        {
            for (var i = 0; i < ring.Count; i++) segs.Add(new(ring[i], ring[(i + 1) % ring.Count], 0, operand));
        }
        Add(outer, 0);
        for (var k = 0; k < holes.Count; k++) Add(holes[k], k + 1);
        return [.. RegionBooleans.Apply(segs, holes.Count + 1, RegionBooleans.Op.Subtract)
            .Where(r => r.Outer.Pts.Count >= 3)
            .Select(r => (r.Outer.Pts, r.Holes.Select(h => h.Pts).Where(h => h.Count >= 3).ToList()))];
    }

    /// <summary>Whether no side of one ring comes within the tolerance of a side of the other (their boxes apart, nothing to look at).</summary>
    static bool Clear(List<Vec2> p, List<Vec2> q)
    {
        static (double X0, double Y0, double X1, double Y1) Box(List<Vec2> r) => (r.Min(v => v.X), r.Min(v => v.Y), r.Max(v => v.X), r.Max(v => v.Y));
        var (a, b) = (Box(p), Box(q));
        if (a.X1 < b.X0 - HoleTol || b.X1 < a.X0 - HoleTol || a.Y1 < b.Y0 - HoleTol || b.Y1 < a.Y0 - HoleTol) return true;
        for (var i = 0; i < p.Count; i++)
        {
            var (p0, p1) = (p[i], p[(i + 1) % p.Count]);
            var (x0, x1, y0, y1) = (Math.Min(p0.X, p1.X) - HoleTol, Math.Max(p0.X, p1.X) + HoleTol, Math.Min(p0.Y, p1.Y) - HoleTol, Math.Max(p0.Y, p1.Y) + HoleTol);
            for (var j = 0; j < q.Count; j++)
            {
                var (q0, q1) = (q[j], q[(j + 1) % q.Count]);
                if (Math.Max(q0.X, q1.X) < x0 || Math.Min(q0.X, q1.X) > x1 || Math.Max(q0.Y, q1.Y) < y0 || Math.Min(q0.Y, q1.Y) > y1) continue;
                if (Meet(p0, p1, q0, q1)) return false;
            }
        }
        return true;
    }

    /// <summary>Whether two segments cross or come within the tolerance of each other.</summary>
    static bool Meet(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double O(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        var (o1, o2, o3, o4) = (O(a, b, c), O(a, b, d), O(c, d, a), O(c, d, b));
        if ((o1 > 0 && o2 < 0 || o1 < 0 && o2 > 0) && (o3 > 0 && o4 < 0 || o3 < 0 && o4 > 0)) return true;
        return Polyline2.SegmentDistance(c, a, b) <= HoleTol || Polyline2.SegmentDistance(d, a, b) <= HoleTol
            || Polyline2.SegmentDistance(a, c, d) <= HoleTol || Polyline2.SegmentDistance(b, c, d) <= HoleTol;
    }

    /// <summary>The point a changing extrusion grows and turns about, <c>twistAbout: [u, v]</c> on its sketch (decision 4348); null: its outline's middle.</summary>
    internal static Vec2? TwistAbout(JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        if (b["twistAbout"] == null) return null;
        if (b["twistAbout"] is not JsonArray { Count: 2 } at) throw new CommandException($"{name}'s twistAbout is the point it turns about, [u, v] on its sketch.");
        return new Vec2(Parts.Eval(at[0], values, $"{name}'s twistAbout"), Parts.Eval(at[1], values, $"{name}'s twistAbout"));
    }

    /// <summary>What a revolved body turns about, on its sketch: the sketch's own u or v axis, an explicit {at, dir} / axisAt+axisDir, or a line of it.</summary>
    static (Vec2 At, Vec2 Dir) Axis(JsonObject? sketch, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        Vec2 V2(JsonArray a, string what) => new(Parts.Eval(a[0], values, what), Parts.Eval(a[1], values, what));
        if (b["axis"] is JsonObject ao)
        {
            if (ao["at"] is not JsonArray { Count: 2 } aat) throw new CommandException($"{name}'s axis needs its point: {{at: [u, v], dir: [u, v]}}.");
            if (ao["dir"] is not JsonArray { Count: 2 } adir) throw new CommandException($"{name}'s axis needs its direction: {{at: [u, v], dir: [u, v]}}.");
            var d = V2(adir, $"{name}'s axis");
            if (d.Length < 1e-9) throw new CommandException($"{name}'s axis has zero length.");
            return (V2(aat, $"{name}'s axis"), d.Normalized());
        }
        if (b["axisAt"] != null || b["axisDir"] != null)
        {
            if (b["axisAt"] is not JsonArray { Count: 2 } atArr) throw new CommandException($"{name}'s axisAt is the axis's point, [u, v].");
            if (b["axisDir"] is not JsonArray { Count: 2 } dirArr) throw new CommandException($"{name}'s axisDir is the axis's direction, [u, v].");
            var d = V2(dirArr, $"{name}'s axis");
            if (d.Length < 1e-9) throw new CommandException($"{name}'s axis has zero length.");
            return (V2(atArr, $"{name}'s axis"), d.Normalized());
        }
        if (b["axis"] is not (null or JsonValue)) throw new CommandException($"{name}'s axis is u, v, a line of its sketch or {{at: [u, v], dir: [u, v]}}.");
        var axis = (string?)b["axis"] ?? "v";
        if (axis == "u") return (default, new Vec2(1, 0));
        if (axis == "v") return (default, new Vec2(0, 1));
        if (sketch == null || PartSketches.Solved(sketch, values).FirstOrDefault(s => s.Id == axis).Shape is not Line l || (l.B - l.A).Length < 1e-9)
            throw new CommandException($"{name}'s axis is not a line of its sketch.");
        return (l.A, (l.B - l.A).Normalized());
    }

    /// <summary>Per-body 3D transform (rotate, scale), smooth marking, and inline steps (array, mirror, deform…) applied before Combine.</summary>
    /// <remarks>
    /// The body's corners (what steps pick by anchor) move with its scale and rotation. Its own steps act after, as the part's steps do:
    /// a corner stays where the body put it before them.
    /// </remarks>
    static void ApplyBodyModifiers(List<Item> pieces, JsonObject b, IReadOnlyDictionary<string, double> values, string name, Result r, int firstCorner)
    {
        void Move(Func<Vec3, Vec3> map)
        {
            foreach (var p in pieces) p.Solid = SolidBuilder.Transform(p.Solid, map);
            for (var c = firstCorner; c < r.Corners.Count; c++) r.Corners[c] = r.Corners[c] with { At = map(r.Corners[c].At) };
        }
        var own = Parts.Offset(b["offset"], values, name);
        var origin = b["origin"] is JsonArray oa && oa.Count == 3
            ? new Vec3(Parts.Eval(oa[0], values, $"{name}'s origin"), Parts.Eval(oa[1], values, $"{name}'s origin"), Parts.Eval(oa[2], values, $"{name}'s origin"))
            : own;

        if (b["scale"] is { } scNode)
        {
            double sx, sy, sz;
            if (scNode is JsonArray sa && sa.Count == 3)
            {
                sx = Parts.Eval(sa[0], values, $"{name}'s scale");
                sy = Parts.Eval(sa[1], values, $"{name}'s scale");
                sz = Parts.Eval(sa[2], values, $"{name}'s scale");
            }
            else sx = sy = sz = Parts.Eval(scNode, values, $"{name}'s scale");
            if (Math.Abs(sx) > 1e-9 && Math.Abs(sy) > 1e-9 && Math.Abs(sz) > 1e-9 && (sx != 1 || sy != 1 || sz != 1))
                Move(v => new Vec3(origin.X + (v.X - origin.X) * sx, origin.Y + (v.Y - origin.Y) * sy, origin.Z + (v.Z - origin.Z) * sz));
        }

        if (b["rotate"] is JsonArray ra && ra.Count == 3)
        {
            var rx = Parts.Eval(ra[0], values, $"{name}'s rotate") * Math.PI / 180;
            var ry = Parts.Eval(ra[1], values, $"{name}'s rotate") * Math.PI / 180;
            var rz = Parts.Eval(ra[2], values, $"{name}'s rotate") * Math.PI / 180;
            if (Math.Abs(rx) > 1e-12 || Math.Abs(ry) > 1e-12 || Math.Abs(rz) > 1e-12)
            {
                var (cx, sx) = (Math.Cos(rx), Math.Sin(rx));
                var (cy, sy) = (Math.Cos(ry), Math.Sin(ry));
                var (cz, sz) = (Math.Cos(rz), Math.Sin(rz));
                Vec3 Rot(Vec3 v)
                {
                    var d = v - origin;
                    // X, then Y, then Z
                    var y1 = d.Y * cx - d.Z * sx; var z1 = d.Y * sx + d.Z * cx; var x1 = d.X;
                    var x2 = x1 * cy + z1 * sy; var z2 = -x1 * sy + z1 * cy; var y2 = y1;
                    var x3 = x2 * cz - y2 * sz; var y3 = x2 * sz + y2 * cz; var z3 = z2;
                    return new Vec3(origin.X + x3, origin.Y + y3, origin.Z + z3);
                }
                Move(Rot);
            }
        }

        if (b["steps"] is JsonArray bodySteps)
        {
            var sk = 0;
            foreach (var f in bodySteps.OfType<JsonObject>())
            {
                sk++;
                if (Features.Off(f) || (f["when"] is { } when && Parts.Eval(when, values, $"{name}'s step {sk} condition") == 0)) continue;
                var g = Evaluated(f, values, r, $"{name}'s step {sk}");
                foreach (var p in pieces)
                {
                    var (solid, why) = Features.Single(p.Solid, g, new Features.Context(_booleans, p.Inner));
                    if (solid != null) p.Solid = solid;
                    else if (why != null) r.Problems.Add($"{name} step {sk} ({Features.Label(g)}): {why}");
                }
            }
        }

        // A body that asks to be drawn smooth. A loft's smooth already says how it passes through its profiles (it shapes the
        // surface, not how it is shaded), so a loft saved before stays drawn as it was.
        if (Flag(b["smooth"]) && (string?)b["op"] != "loft")
            foreach (var p in pieces) p.Solid = SmoothBodies.Mark(p.Solid);
    }

    // ------------------------------------------------------------ the steps

    /// <summary>A step with its numbers worked out and its picks where the parameters put them.</summary>
    internal static JsonObject Evaluated(JsonObject f, IReadOnlyDictionary<string, double> values, Result? r, string what)
    {
        var o = (JsonObject)f.DeepClone();
        foreach (var key in StepNumbers) if (o[key] != null) o[key] = Parts.Eval(o[key], values, what);
        foreach (var key in StepVectors)
            if (o[key] is JsonArray v) o[key] = new JsonArray([.. v.Select(x => (JsonNode)Parts.Eval(x, values, what))]);
        foreach (var key in StepPointLists)
            if (o[key] is JsonArray list)
                o[key] = new JsonArray([.. list.Select(item => item is JsonArray row && row.Count > 0 && row[0] is JsonArray
                    ? (JsonNode)new JsonArray([.. row.OfType<JsonArray>().Select(p => (JsonNode)new JsonArray([.. p.Select(x => (JsonNode)Parts.Eval(x, values, what))]))])
                    : item is JsonArray p ? new JsonArray([.. p.Select(x => (JsonNode)Parts.Eval(x, values, what))]) : item?.DeepClone())]);
        if (r != null && o["anchors"] is JsonObject anchors) PartAnchors.Put(o, anchors, r);
        o.Remove("anchors");
        return o;
    }

    static void Step(Result r, JsonObject f, int k, IReadOnlyDictionary<string, double> values)
    {
        if ((string?)f["op"] == Union) { Unite(r, f, k); return; }
        var g = Evaluated(f, values, r, $"Step {k}");
        string? failed = null;
        var done = false;
        foreach (var t in r.Of((string?)f["on"]).ToList())
        {
            var (solid, why) = Features.Single(t.Solid, g, new Features.Context(_booleans, t.Inner));
            if (solid != null) { t.Solid = solid; done = true; }
            failed ??= why;
        }
        if (failed != null && (!done || (string?)f["on"] != null)) r.Problems.Add($"Step {k} ({Features.Label(g)}): {failed}");
    }

    /// <summary>The names a union step unites, as given (none: every body of the part's own).</summary>
    internal static List<string>? UnionOf(JsonObject f) => f["of"] is JsonArray of ? [.. of.Select(x => (string?)x ?? "")] : null;

    /// <summary>A union step done: the bodies it names (or all the part's own) made one, in the first; told when it cannot be.</summary>
    static void Unite(Result r, JsonObject f, int k)
    {
        var bodies = (UnionOf(f) is { } names ? names.SelectMany(n => r.Own(n)) : r.Items.Where(i => !i.IsCutter && !i.IsDriving)).Distinct().ToList();
        if (bodies.Count < 2) return;
        if (_booleans == null) { r.Problems.Add($"Step {k} (Union): it needs the boolean library (manifold), missing here."); return; }
        var host = bodies[0];
        // One at a time, each sunk into what is united so far: a section touching the one below it closes onto it.
        foreach (var b in bodies.Skip(1))
        {
            if (_booleans.Union([host.Solid, Flush.Sunk(b.Solid, host.Solid)], host.Solid.Tag) is not { } one)
            {
                r.Problems.Add($"Step {k} (Union): „{b.Name}” could not be united with „{host.Name}”.");
                continue;
            }
            host.Solid = SmoothBodies.Carry(one, [b.Solid]);
            r.Items.Remove(b);
            foreach (var (name, to) in r.Hosts.ToList()) if (string.Equals(to, b.Name, StringComparison.OrdinalIgnoreCase)) r.Hosts[name] = host.Name;
            r.Hosts[b.Name] = host.Name;
        }
    }

    /// <summary>
    /// A definition's steps checked: known, their numbers reading with the defaults, on a body of the part; a union (the part's own
    /// steps only, <paramref name="unions"/>) naming bodies of the part, two at least.
    /// </summary>
    internal static JsonArray CheckSteps(JsonArray given, JsonArray bodies, IReadOnlyDictionary<string, double> defaults, bool unions = true)
    {
        var names = bodies.OfType<JsonObject>().Select((b, i) => Parts.BodyName(b, i + 1)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var o = new JsonArray();
        foreach (var f in given.OfType<JsonObject>())
        {
            var op = (string?)f["op"] ?? "";
            if (op == Union && unions)
            {
                if (UnionOf(f) is { } of)
                {
                    if (of.FirstOrDefault(n => !names.Contains(n)) is { } gone) throw new CommandException($"A union names „{gone}”, which is not a body of the part.");
                    if (of.Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2) throw new CommandException("A union unites two bodies of the part at least.");
                }
                if (f["when"] is { } cond) Parts.Eval(cond, defaults, "A step's condition");
                o.Add((JsonNode)f.DeepClone());
                continue;
            }
            if (!Features.Ops.Contains(op)) throw new CommandException($"„{op}” is not a step ({string.Join(", ", unions ? [.. Features.Ops, Union] : Features.Ops)}).");
            if ((string?)f["on"] is { } on && !names.Contains(on)) throw new CommandException($"A {op} is done on „{on}”, which the part has no more: remove the step first.");
            Evaluated(f, defaults, null, Features.Label(new JsonObject { ["op"] = op }));
            if (f["when"] is { } when) Parts.Eval(when, defaults, "A step's condition");
            o.Add((JsonNode)f.DeepClone());
        }
        return o;
    }

    /// <summary>What a body says besides its outline, checked; <c>of</c> names a body before it.</summary>
    internal static void CheckFields(JsonObject b, int index, JsonArray all, JsonArray sketches)
    {
        var name = Parts.BodyName(b, index + 1);
        if ((string?)b["op"] is { } op && !Ops.Contains(op)) throw new CommandException($"{name}: a body is made by {string.Join(", ", Ops)}.");
        if ((string?)b["mode"] is { } mode && !Modes.Contains(mode)) throw new CommandException($"{name}: a body is {string.Join(", ", Modes)}.");
        bool Sketch(string? id) => sketches.OfType<JsonObject>().Any(s => (string?)s["id"] == id);
        if (b["path"] is JsonObject p && PartPaths.Sketches(p).Any(id => !Sketch(id))) throw new CommandException($"{name}'s path is not a sketch of the part.");
        foreach (var entry in b["profiles"] as JsonArray ?? [])
            if (entry is JsonValue && !Sketch((string?)entry)) throw new CommandException($"{name}: a profile is not a sketch of the part.");
        if ((string?)b["of"] is { } of && !all.OfType<JsonObject>().Take(index).Select((x, i) => Parts.BodyName(x, i + 1)).Contains(of, StringComparer.OrdinalIgnoreCase))
            throw new CommandException($"{name} acts on „{of}”, which is not a body before it.");
    }
}
