using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Energy;

/// <summary>A layer's material as the energy model writes it: its thickness (m), λ (W/mK), ρ (kg/m³), c (J/kgK), R (m²K/W), and where each came from.</summary>
/// <remarks><see cref="Source"/>: declared (the R declared for the layer in its build-up, λ = d/R; PR #247), material (the material's own λ), indicative (Lapin's by its name), air (an unventilated cavity, R only), none (no λ: missing).
/// <see cref="MassIndicative"/>: ρ and c are Lapin's indicative ones by name; both null: none known (written without mass).</remarks>
public sealed record EnergyMaterial(string Id, string Name, string? MaterialId, double Thickness, double? Lambda, double? Density, double? SpecificHeat, double? R,
    string Source, string? As, bool MassIndicative)
{
    public bool Air => Source == "air";
    public bool Missing => Source == "none";
    /// <summary>Written as a layer with no thermal mass (EnergyPlus Material:NoMass): λ known, ρ or c not.</summary>
    public bool NoMass => !Air && !Missing && (Density == null || SpecificHeat == null);
}

/// <summary>A build-up, its layers' materials from outside to inside, its U-value (W/m²K) with the surface resistances of <see cref="Case"/>; null when a layer has no λ.</summary>
public sealed record EnergyConstruction(string Id, string Name, IReadOnlyList<string> Materials, string Case, double Rsi, double Rse, double RLayers, double? U, bool Indicative, string? ElementId)
{
    /// <summary>A construction whose element has no layers or materials (no build-up to write).</summary>
    public bool Empty => Materials.Count == 0;
}

/// <summary>A window's (or glazed door's) glazing: its U-value (W/m²K) and g-value (solar heat gain coefficient); indicative when Lapin's defaults stand in.</summary>
public sealed record EnergyWindowType(string Id, string Name, double U, double G, bool Indicative);

/// <summary>A window or door on a surface: its gbXML opening type, its corners (counter-clockwise from outside, as its surface's), its glazing or its construction.</summary>
public sealed record EnergyOpening(string Id, string ElementId, string Name, string Type, IReadOnlyList<Vec3> Points, string? WindowTypeId, string? ConstructionId)
{
    public double Area => EnergyGeometry.Area(Points);
    public bool Glazed => WindowTypeId != null;
}

/// <summary>
/// A second-level space boundary: one face of a space against one thing on the other side (outside air, the ground, another space).
/// <see cref="Spaces"/>: the first is the space the outward normal points away from (gbXML's rule); a second when another space is
/// across. <see cref="Boundary"/> is EnergyPlus's outside boundary condition: Outdoors, Ground, Surface.
/// </summary>
public sealed record EnergySurface(string Id, string Type, string? ElementId, string Name, IReadOnlyList<string> Spaces, IReadOnlyList<Vec3> Points, string ConstructionId,
    string Boundary, List<EnergyOpening> Openings)
{
    public double Area => EnergyGeometry.Area(Points);
    public Vec3 Normal => EnergyGeometry.Normal(Points);
}

/// <summary>A room as a thermal space: its outline (counter-clockwise), from its floor (<see cref="Z0"/>) to its top (<see cref="Z1"/>: the floor of the room above it, else its own height).</summary>
public sealed record EnergySpace(string Id, string RoomId, string Name, string StoreyId, IReadOnlyList<Vec2> Outer, IReadOnlyList<IReadOnlyList<Vec2>> Islands, double Z0, double Z1)
{
    public double Area => Math.Abs(Polygon2.SignedArea(Outer)) - Islands.Sum(i => Math.Abs(Polygon2.SignedArea(i)));
    public double Volume => Area * (Z1 - Z0);
    public bool Holds(Vec2 p) => Polygon2.Contains(Outer, p) && !Islands.Any(i => Polygon2.Contains(i, p));
}

/// <summary>What the pre-flight check found: its kind (roomOpen, noRooms, noMaterial, noThermal, noMass, indicative, opening, note), the element, its name, the text.</summary>
public sealed record EnergyIssue(string Kind, string? Id, string Name, string Text, bool Blocking = false);

/// <summary>The energy model of a project, as <see cref="EnergyModel.Build"/> works it out from its rooms; written by <see cref="GbXml"/> and <see cref="EnergyIdf"/>.</summary>
public sealed class EnergyModel
{
    public string Name { get; init; } = "Lapin project";
    public double NorthAxis { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double Elevation { get; init; }
    public List<(string Id, string EntityId, string Name, double Level)> Storeys { get; } = [];
    public List<EnergySpace> Spaces { get; } = [];
    public List<EnergySurface> Surfaces { get; } = [];
    public List<EnergyConstruction> Constructions { get; } = [];
    public List<EnergyMaterial> Materials { get; } = [];
    public List<EnergyWindowType> WindowTypes { get; } = [];
    public List<EnergyIssue> Issues { get; } = [];

    public EnergyConstruction Construction(string id) => Constructions.First(c => c.Id == id);
    public EnergyMaterial Material(string id) => Materials.First(c => c.Id == id);

    /// <summary>Lapin's indicative glazing when a window names none (a double-glazed unit with a warm edge, typical; not normative).</summary>
    public const double DefaultWindowU = 1.3, DefaultWindowG = 0.6;
    /// <summary>Lapin's indicative U-value of an opaque door that names none.</summary>
    public const double DefaultDoorU = 2.0;
    /// <summary>The id of the construction surfaces without a build-up point to (no layers): written with no layers, listed by the check.</summary>
    public const string MissingConstruction = "con-missing";
    /// <summary>The open side between rooms on a room separation line (gbXML Air, EnergyPlus Construction:AirBoundary).</summary>
    public const string AirBoundary = "con-air";

    /// <summary>The check and the counts, as the dialog shows them.</summary>
    public JsonObject Report()
    {
        var blocking = Issues.Any(i => i.Blocking);
        return new JsonObject
        {
            ["counts"] = new JsonObject
            {
                ["spaces"] = Spaces.Count,
                ["surfaces"] = Surfaces.Count,
                ["openings"] = Surfaces.Sum(s => s.Openings.Count),
                ["constructions"] = Constructions.Count(c => !c.Empty),
                ["materials"] = Materials.Count,
                ["windowTypes"] = WindowTypes.Count,
                ["floorArea"] = Math.Round(Spaces.Sum(s => s.Area), 2),
                ["volume"] = Math.Round(Spaces.Sum(s => s.Volume), 2),
                ["exteriorArea"] = Math.Round(Surfaces.Where(s => s.Boundary != "Surface").Sum(s => s.Area), 2),
                ["glazedArea"] = Math.Round(Surfaces.SelectMany(s => s.Openings).Where(o => o.Glazed).Sum(o => o.Area), 2),
            },
            ["issues"] = new JsonArray([.. Issues.Select(i => (JsonNode)new JsonObject { ["kind"] = i.Kind, ["id"] = i.Id, ["name"] = i.Name, ["text"] = i.Text, ["blocking"] = i.Blocking })]),
            ["ready"] = !blocking && !Issues.Any(i => i.Kind is "roomOpen" or "noMaterial" or "noThermal"),
            ["blocking"] = blocking,
        };
    }

    // ───────────────────────────────────────────────────────────── building it

    /// <summary>Which storeys' rooms go in (null: all).</summary>
    public sealed record Options(IReadOnlySet<string>? Storeys = null);

    public static EnergyModel Build(IQueryContext q, Options? options = null) => new Builder(q, options ?? new Options()).Run();

    sealed class Builder(IQueryContext q, Options options)
    {
        readonly IModelView m = q.Model;
        EnergyModel model = null!;
        readonly Dictionary<string, EnergyMaterial> materials = new(StringComparer.Ordinal);
        readonly Dictionary<string, EnergyConstruction> constructions = new(StringComparer.Ordinal);
        readonly Dictionary<string, EnergyWindowType> windows = new(StringComparer.Ordinal);
        readonly HashSet<string> told = new(StringComparer.Ordinal);
        readonly HashSet<string> placedOpenings = new(StringComparer.Ordinal);
        int surfaceCount, openingCount;
        // Each space's storey and loops, by its index.
        readonly List<Entity> rooms = [];

        const double Probe = 0.01, Tol = 1e-3;

        public EnergyModel Run()
        {
            var project = Spatial.Project(m);
            var b = Location.Base(m);
            var north = ((b.NorthAngle ?? 0) % 360 + 360) % 360;
            model = new EnergyModel
            {
                Name = q.Title ?? project?.Name ?? "Lapin project",
                NorthAxis = Math.Round(north, 6),
                Latitude = b.Latitude, Longitude = b.Longitude, Elevation = b.Elevation,
            };
            var storeys = Spatial.Storeys(m).ToList();
            for (var i = 0; i < storeys.Count; i++) model.Storeys.Add(($"st-{i + 1}", storeys[i].Id, storeys[i].Name ?? $"Storey {i + 1}", storeys[i].Num("elevation")));
            model.Constructions.Add(new EnergyConstruction(MissingConstruction, "Missing build-up", [], "wall", 0, 0, 0, null, false, null));

            Spaces();
            if (model.Spaces.Count == 0)
            {
                model.Issues.Insert(0, new EnergyIssue("noRooms", null, "", "The project has no rooms: place rooms (Architecture → Room) inside the walls, the energy model is made from them.", true));
                return model;
            }
            foreach (var s in model.Spaces.ToList()) Walls(s);
            foreach (var s in model.Spaces.ToList()) Horizontal(s);
            if (model.Surfaces.Any(x => x.ConstructionId == AirBoundary)) model.Constructions.Add(new EnergyConstruction(AirBoundary, "Air boundary", [], "wallUnheated", 0, 0, 0, null, false, null));
            model.Constructions.AddRange(constructions.Values);
            model.Materials.AddRange(materials.Values);
            model.WindowTypes.AddRange(windows.Values);
            Check();
            return model;
        }

        // ── spaces

        void Spaces()
        {
            var list = new List<(Entity Room, Rooms.Outline O, string Storey, double Z0, double H)>();
            foreach (var room in m.OfClass(Rooms.Class).OrderBy(r => m.Order(r.Id)))
            {
                var storey = Spatial.StoreyOf(m, room.Id);
                if (storey == null || options.Storeys != null && !options.Storeys.Contains(storey.Id)) continue;
                var name = RoomName(room);
                var o = Rooms.Of(room, m, q.Geometry);
                if (o == null || o.Outer.Count < 3)
                {
                    model.Issues.Add(new EnergyIssue("roomOpen", room.Id, name, "The room has no outline: nothing closes round its point. Close it with walls, or draw its outline (left out)."));
                    continue;
                }
                if (o.Lost) model.Issues.Add(new EnergyIssue("roomOpen", room.Id, name, "Nothing closes round the room's point any more: the outline it last had is written. Close it with walls."));
                list.Add((room, o, storey.Id, Spatial.Base(m, room), Rooms.HeightOf(room, m)));
            }
            // A space reaches up to the floor of the rooms over it, so the floor between them is one surface both share.
            for (var i = 0; i < list.Count; i++)
            {
                var (room, o, storey, z0, h) = list[i];
                var outer = Ccw(o.Outer);
                var islands = o.Islands.Select(Cw).ToList();
                var top = z0 + h;
                var above = list.Where((x, j) => j != i && x.Z0 >= top - 0.05 && x.Z0 <= top + 1.0 && Overlap(outer, Ccw(x.O.Outer)) > 0.01).Select(x => x.Z0).ToList();
                var z1 = above.Count > 0 ? above.Min() : top;
                rooms.Add(room);
                model.Spaces.Add(new EnergySpace($"sp-{model.Spaces.Count + 1}", room.Id, RoomName(room), $"st-{model.Storeys.FindIndex(s => s.EntityId == storey) + 1}", outer, islands, z0, z1));
            }
        }

        static string RoomName(Entity room)
        {
            var name = room.Name is { Length: > 0 } n ? n : "Room";
            return room.Str("number") is { Length: > 0 } num ? $"{num} {name}" : name;
        }

        static IReadOnlyList<Vec2> Ccw(IReadOnlyList<Vec2> pts) => Polygon2.SignedArea(pts) < 0 ? [.. pts.Reverse()] : [.. pts];
        static IReadOnlyList<Vec2> Cw(IReadOnlyList<Vec2> pts) => Polygon2.SignedArea(pts) > 0 ? [.. pts.Reverse()] : [.. pts];

        static double Overlap(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b) =>
            Regions([a], [b], RegionBooleans.Op.Intersect).Sum(r => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts))));

        /// <summary>The regions of a boolean between a shape (its loops) and others (each a list of loops).</summary>
        static List<RegionBooleans.Region> Regions(IReadOnlyList<IReadOnlyList<Vec2>> first, IReadOnlyList<IReadOnlyList<Vec2>> others, RegionBooleans.Op op)
        {
            var segs = new List<RegionBooleans.Seg>();
            void Add(IReadOnlyList<Vec2> loop, int operand)
            {
                for (var i = 0; i < loop.Count; i++) segs.Add(new RegionBooleans.Seg(loop[i], loop[(i + 1) % loop.Count], 0, operand));
            }
            foreach (var l in first) Add(l, 0);
            var k = 1;
            foreach (var l in others) Add(l, k++);
            if (op == RegionBooleans.Op.Intersect && others.Count > 1) throw new ArgumentException("one shape at a time");
            return RegionBooleans.Apply(segs, op == RegionBooleans.Op.Subtract && others.Count == 0 ? 1 : k, op, 1e-6);
        }

        static IReadOnlyList<IReadOnlyList<Vec2>> Loops(EnergySpace s) => [s.Outer, .. s.Islands];

        // ── walls

        sealed record Piece(double T0, double T1, Entity? Wall, EnergySpace? Other, double Thickness);

        void Walls(EnergySpace s)
        {
            var room = rooms[model.Spaces.IndexOf(s)];
            var storey = Spatial.StoreyOf(m, room.Id)?.Id;
            var walls = m.OfClass(IfcClass.Wall).Where(w => Spatial.StoreyOf(m, w.Id)?.Id == storey).ToList();
            // The spaces that may be across a wall: those whose height overlaps this one's.
            var near = model.Spaces.Where(o => o != s && o.Z0 < s.Z1 - 0.05 && o.Z1 > s.Z0 + 0.05).ToList();
            foreach (var loop in Loops(s))
                for (var i = 0; i < loop.Count; i++)
                {
                    var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                    var len = (b - a).Length;
                    if (len < Tol) continue;
                    var d = (b - a) * (1 / len);
                    var n = new Vec2(d.Y, -d.X);
                    // Where what is across may change: the other spaces' corners and the walls' ends near the edge.
                    var cuts = new List<double> { 0, len };
                    void Cut(Vec2 p)
                    {
                        var t = Vec2.Dot(p - a, d);
                        if (t > Tol && t < len - Tol && Math.Abs(Vec2.Dot(p - a, n)) < 1.2) cuts.Add(t);
                    }
                    foreach (var o in near) foreach (var l in Loops(o)) foreach (var p in l) Cut(p);
                    foreach (var w in walls) { Cut(Lapin.Architecture.Walls.Start(w)); Cut(Lapin.Architecture.Walls.End(w)); }
                    cuts.Sort();
                    var pieces = new List<Piece>();
                    for (var k = 0; k + 1 < cuts.Count; k++)
                    {
                        var (t0, t1) = (cuts[k], cuts[k + 1]);
                        if (t1 - t0 < Tol) continue;
                        var mid = a + d * ((t0 + t1) / 2);
                        var wall = WallAt(walls, mid + n * Probe, n, out var thickness);
                        var across = mid + n * (thickness + 0.02);
                        var other = near.FirstOrDefault(o => o.Holds(across));
                        if (pieces.Count > 0 && pieces[^1] is var last && last.Wall?.Id == wall?.Id && last.Other == other) pieces[^1] = last with { T1 = t1 };
                        else pieces.Add(new Piece(t0, t1, wall, other, thickness));
                    }
                    foreach (var p in pieces) WallPiece(s, a, d, n, p);
                }
        }

        /// <summary>The wall whose body holds a point (straight or curved), and how deep it is across the edge's normal.</summary>
        Entity? WallAt(List<Entity> walls, Vec2 p, Vec2 n, out double thickness)
        {
            Entity? best = null;
            var bestOff = double.MaxValue;
            thickness = 0;
            foreach (var w in walls)
            {
                var c = PathCurve.Of(w);
                if (c.Length < Tol) continue;
                var bands = Lapin.Architecture.Walls.Section(m, w);
                var (yMin, yMax) = (bands.Min(x => x.From), bands.Max(x => x.To));
                var t = c.Project(p);
                var y = Vec2.Dot(p - c.PointAt(t), c.TangentAt(Math.Clamp(t, 0, c.Length)).Perp);
                var depth = yMax - yMin;
                if (y < yMin - 0.005 || y > yMax + 0.005 || t < -depth - 0.01 || t > c.Length + depth + 0.01) continue;
                var off = t < 0 ? -t : t > c.Length ? t - c.Length : 0;
                if (off >= bestOff) continue;
                var cos = Math.Abs(Vec2.Dot(n, c.TangentAt(Math.Clamp(t, 0, c.Length)).Perp));
                (best, bestOff, thickness) = (w, off, depth / Math.Max(cos, 0.2));
            }
            return best;
        }

        void WallPiece(EnergySpace s, Vec2 a, Vec2 d, Vec2 n, Piece p)
        {
            // Shared with another space: written once, by the one first in the list, its normal away from it.
            if (p.Other != null && model.Spaces.IndexOf(p.Other) < model.Spaces.IndexOf(s)) return;
            var (pa, pb) = (a + d * p.T0, a + d * p.T1);
            var spans = new List<(double Lo, double Hi, EnergySpace? Other)>();
            if (p.Other is { } o)
            {
                var (lo, hi) = (Math.Max(s.Z0, o.Z0), Math.Min(s.Z1, o.Z1));
                if (lo > s.Z0 + 0.01) spans.Add((s.Z0, lo, null));
                spans.Add((lo, hi, o));
                if (hi < s.Z1 - 0.01) spans.Add((hi, s.Z1, null));
            }
            else spans.Add((s.Z0, s.Z1, null));
            foreach (var (lo, hi, other) in spans)
            {
                if (hi - lo < Tol) continue;
                List<Vec3> pts = [pa.At(hi), pa.At(lo), pb.At(lo), pb.At(hi)];
                string type, boundary, caseId;
                if (other != null)
                {
                    (type, boundary, caseId) = (p.Wall == null ? "Air" : "InteriorWall", "Surface", "wallUnheated");
                }
                else if (p.Wall != null && WallCase(p.Wall) == "wallGround") (type, boundary, caseId) = ("UndergroundWall", "Ground", "wallGround");
                else (type, boundary, caseId) = ("ExteriorWall", "Outdoors", "wall");
                string con;
                if (p.Wall == null)
                {
                    con = other != null ? AirBoundary : MissingConstruction;
                    if (other == null) Tell("noMaterial", rooms[model.Spaces.IndexOf(s)].Id, s.Name, "A side of the room has no wall: written as an exterior wall with no build-up. Close it with a wall.");
                }
                else con = WallConstruction(p.Wall, (pa + pb) * 0.5, n, caseId);
                var surface = new EnergySurface($"su-{++surfaceCount}", type, p.Wall?.Id, $"{s.Name} {TypeLabel(type)} {surfaceCount}",
                    other != null ? [s.Id, other.Id] : [s.Id], pts, con, boundary, []);
                if (p.Wall != null) Openings(surface, p.Wall, pa, d, p.T1 - p.T0, lo, hi);
                model.Surfaces.Add(surface);
            }
        }

        static string TypeLabel(string type) => type switch
        {
            "ExteriorWall" => "wall", "InteriorWall" => "interior wall", "UndergroundWall" => "wall against the ground", "Air" => "open side",
            "Roof" => "roof", "InteriorFloor" => "floor", "SlabOnGrade" => "floor on the ground", "RaisedFloor" => "floor over outside air", _ => type,
        };

        string WallCase(Entity wall) => Thermal.Of(m, wall)?.Case ?? "wall";

        void Tell(string kind, string? id, string name, string text)
        {
            if (told.Add($"{kind}|{id}|{text}")) model.Issues.Add(new EnergyIssue(kind, id, name, text));
        }

        // ── openings

        void Openings(EnergySurface surface, Entity wall, Vec2 pa, Vec2 d, double len, double lo, double hi)
        {
            var c = PathCurve.Of(wall);
            foreach (var opening in Lapin.Architecture.Openings.Of(m, wall.Id))
            {
                var placed = Lapin.Architecture.Openings.Place(m, opening);
                var fill = placed.Fill;
                var key = (fill ?? opening).Id;
                if (placedOpenings.Contains(key)) continue;
                var centre = c.PointAt(placed.Along);
                var t = Vec2.Dot(centre - pa, d);
                if (t < -Tol || t > len + Tol) continue;
                var f = Lapin.Architecture.Openings.FrameOf(m, wall, placed.Along);
                var (z0, z1) = (f.Base + placed.Sill, f.Base + placed.Sill + placed.Height);
                if (z1 <= lo + Tol || z0 >= hi - Tol) continue;
                var name = fill?.Name is { Length: > 0 } fn ? fn : opening.Name ?? "Opening";
                var (x0, x1) = (t - placed.Width / 2, t + placed.Width / 2);
                var (cx0, cx1, cz0, cz1) = (Math.Max(x0, 0), Math.Min(x1, len), Math.Max(z0, lo), Math.Min(z1, hi));
                if (cx1 - cx0 < Tol || cz1 - cz0 < Tol) continue;
                if (cx0 > x0 + 0.01 || cx1 < x1 - 0.01 || cz0 > z0 + 0.01 || cz1 < z1 - 0.01)
                    Tell("opening", key, name, "The opening reaches past the room's side it is in: written as much of it as is on that side.");
                placedOpenings.Add(key);
                List<Vec3> pts = [(pa + d * cx0).At(cz1), (pa + d * cx0).At(cz0), (pa + d * cx1).At(cz0), (pa + d * cx1).At(cz1)];
                var id = $"op-{++openingCount}";
                if (fill == null)
                {
                    surface.Openings.Add(new EnergyOpening(id, opening.Id, name, "Air", pts, null, null));
                    continue;
                }
                var u = JoineryData.Parse(JoineryData.Get(m, fill, "uValue"));
                var g = JoineryData.Parse(JoineryData.Get(m, fill, "gValue"));
                var typeName = m.RelatingOf(fill.Id, IfcClass.RelDefinesByType)?.Name ?? name;
                if (fill.Class == IfcClass.Window || g is { } && g <= 1)
                {
                    var win = Window(typeName, u, g is { } gv && gv <= 1 ? gv : null, name, fill.Id);
                    var kind = fill.Class == IfcClass.Window ? "OperableWindow" : "NonSlidingDoor";
                    surface.Openings.Add(new EnergyOpening(id, fill.Id, name, kind, pts, win.Id, null));
                }
                else surface.Openings.Add(new EnergyOpening(id, fill.Id, name, "NonSlidingDoor", pts, null, Door(typeName, u, name, fill.Id).Id));
            }
        }

        EnergyWindowType Window(string typeName, double? u, double? g, string name, string id)
        {
            var noU = u is not { } || u <= 0;
            var indicative = noU || g == null;
            if (noU) Tell("indicative", id, name, $"No U-value in the window's data: Lapin's indicative {Num(DefaultWindowU)} W/m²K written.");
            if (g == null) Tell("indicative", id, name, $"No g-value in the window's data: Lapin's indicative {Num(DefaultWindowG)} written.");
            var (uv, gv) = (noU ? DefaultWindowU : u!.Value, g ?? DefaultWindowG);
            var key = $"{typeName}|{uv:R}|{gv:R}";
            if (!windows.TryGetValue(key, out var w)) windows[key] = w = new EnergyWindowType($"win-{windows.Count + 1}", typeName, uv, gv, indicative);
            return w;
        }

        EnergyConstruction Door(string typeName, double? u, string name, string id)
        {
            if (u is not { } || u <= 0) Tell("indicative", id, name, $"No U-value in the door's data: Lapin's indicative {Num(DefaultDoorU)} W/m²K written.");
            var uv = u is { } x && x > 0 ? x : DefaultDoorU;
            var (rsi, rse, _) = Thermal.Resistances(m, "wall");
            var key = $"door|{typeName}|{uv:R}";
            if (constructions.TryGetValue(key, out var c)) return c;
            // A door's own U holds its build-up whole: one layer without mass, its R what is left of 1/U past the surface resistances.
            var r = Math.Max(1 / uv - rsi - rse, 0.01);
            var mkey = $"door|{r:R}";
            if (!materials.TryGetValue(mkey, out var mat))
                materials[mkey] = mat = new EnergyMaterial($"mat-{materials.Count + 1}", $"{typeName} (U {Num(uv)})", null, 0, null, null, null, r, "material", null, false);
            return constructions[key] = new EnergyConstruction($"con-{constructions.Count + 1}", typeName, [mat.Id], "wall", rsi, rse, r, uv, u is not { } || u <= 0, null);
        }

        // ── constructions

        /// <summary>A layer as a construction takes it: its name, material, thickness (m) and the R declared for it in its build-up (m²K/W; null: d/λ; PR #247).</summary>
        sealed record LayerIn(string Name, string? MaterialId, double Thickness, double? Declared = null);

        /// <summary>The layers of an element's own layer set (through its usage), by index, as the bands of <c>Section</c> name them; empty without one.</summary>
        IReadOnlyList<MaterialLayer> SetLayers(Entity e) =>
            LayerSets.UsageOf(m, e.Id) is { } u && Layers.ReadUsage(u) is { } usage && m.Get(usage.ForLayerSet) is { } set ? Layers.Read(set) : [];

        /// <summary>The R declared for the layer at <paramref name="index"/> (PR #247, issue #124), as Thermal takes it over d/λ; null without one.</summary>
        static double? DeclaredAt(IReadOnlyList<MaterialLayer> layers, int index) =>
            index >= 0 && index < layers.Count && layers[index].ThermalResistance is { } r && r > 0 ? r : null;

        string WallConstruction(Entity wall, Vec2 at, Vec2 n, string caseId)
        {
            // A layer of no thickness with a declared R (a membrane) counts, as in Thermal.
            var own = SetLayers(wall);
            var bands = Lapin.Architecture.Walls.Section(m, wall).Where(b => b.To - b.From > 1e-9 || DeclaredAt(own, b.Index) != null).OrderBy(b => b.From).ToList();
            var c = PathCurve.Of(wall);
            // The outward normal along the wall's left (+y): the far side is its last band, so outside to inside runs from it back.
            var t = Math.Clamp(c.Project(at), 0, c.Length);
            if (Vec2.Dot(n, c.TangentAt(t).Perp) > 0) bands.Reverse();
            var layers = bands.Select(b => new LayerIn(b.Name, b.Material, b.To - b.From, DeclaredAt(own, b.Index))).ToList();
            return Construction(wall, layers, caseId, "wall", NameOf(wall));
        }

        string NameOf(Entity e) => m.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Name is { Length: > 0 } t ? t : e.Name is { Length: > 0 } n ? n : e.Class;

        string Construction(Entity element, IReadOnlyList<LayerIn> layers, string caseId, string flowKind, string name)
        {
            if (layers.Count == 0 || layers.All(l => l.MaterialId == null))
            {
                Tell("noMaterial", element.Id, name, "No layers with materials: the surfaces it bounds are written with no build-up. Give it a type with layers.");
                return MissingConstruction;
            }
            var flow = Thermal.Cases.First(x => x.Id == caseId).Flow;
            var key = $"{caseId}|{string.Join(";", layers.Select(l => $"{l.MaterialId ?? l.Name}:{Math.Round(l.Thickness, 5):R}:{l.Declared:R}"))}";
            if (constructions.TryGetValue(key, out var have)) return have.Id;
            var (rsi, rse, own) = Thermal.Resistances(m, caseId);
            var ids = new List<string>();
            var sum = 0.0;
            var missing = false;
            var indicative = !own;
            foreach (var l in layers)
            {
                if (l.Thickness <= 1e-9 && l.Declared == null) continue;
                var mat = Material(element, l, flow, name);
                ids.Add(mat.Id);
                if (mat.R is { } r) sum += r; else missing = true;
                if (mat.Source is "indicative" or "air") indicative = true;
            }
            var total = rsi + sum + rse;
            var con = new EnergyConstruction($"con-{constructions.Count + 1}", $"{name} ({Thermal.Cases.First(x => x.Id == caseId).Label.ToLowerInvariant()})", ids, caseId, rsi, rse, sum,
                missing ? null : 1 / total, indicative, element.Id);
            constructions[key] = con;
            return con.Id;
        }

        EnergyMaterial Material(Entity element, LayerIn l, string flow, string owner)
        {
            var mat = l.MaterialId != null ? m.Get(l.MaterialId) : null;
            var name = mat?.Name is { Length: > 0 } mn ? mn : l.Name;
            var key = $"{l.MaterialId ?? l.Name}|{Math.Round(l.Thickness, 5):R}|{flow}|{l.Declared:R}";
            if (materials.TryGetValue(key, out var have)) return have;
            double? lambda = null, r = null;
            string source;
            string? what = null;
            // A declared R (PR #247) wins over d/λ, as in Thermal: written with the conductivity it implies (d/R), so a writer
            // that takes thickness and conductivity gets the same R; a layer of no thickness is R alone.
            if (l.Declared is { } declared) (r, source, lambda) = (declared, "declared", l.Thickness > 1e-9 ? l.Thickness / declared : null);
            else if (Thermal.OwnLambda(mat) is { } own) (lambda, source) = (own, "material");
            else if (Thermal.IsAir(mat?.Name) || Thermal.IsAir(l.Name)) (r, source, what) = (Thermal.AirResistance(l.Thickness, flow), "air", "unventilated air layer");
            else if (Thermal.UsesIndicative(m) && (Thermal.IndicativeLambda(mat?.Name) ?? Thermal.IndicativeLambda(l.Name)) is { } ind) (lambda, source, what) = (ind.Lambda, "indicative", ind.As);
            else source = "none";
            if (source != "declared" && lambda is { } lv) r = l.Thickness / lv;
            double? rho = null, cp = null;
            var massIndicative = false;
            if (source != "air")
            {
                (rho, cp) = (OwnNumber(mat, "Pset_MaterialCommon.MassDensity", "MassDensity", "Density", "ρ", "rho"), OwnNumber(mat, Thermal.SpecificHeatKeys));
                if ((rho == null || cp == null) && IndicativeMass(what ?? (Thermal.IndicativeLambda(mat?.Name) ?? Thermal.IndicativeLambda(l.Name))?.As) is { } im && Thermal.UsesIndicative(m))
                {
                    massIndicative = true;
                    rho ??= im.Density;
                    cp ??= im.SpecificHeat;
                }
            }
            var e = new EnergyMaterial($"mat-{materials.Count + 1}", name, mat?.Id, l.Thickness, lambda, rho, cp, r, source, what, massIndicative);
            materials[key] = e;
            if (e.Missing) Tell("noThermal", mat?.Id ?? element.Id, name, $"No thermal conductivity (λ): give the material one (Manage → Materials, Pset_MaterialThermal.ThermalConductivity). In {owner}; the U-value is not given.");
            else if (e.NoMass) Tell("noMass", mat?.Id ?? element.Id, name, "No density or specific heat: written as a layer without thermal mass (EnergyPlus Material:NoMass).");
            if (source == "indicative") Tell("indicative", mat?.Id ?? element.Id, name, $"λ {Num(lambda!.Value)} W/mK is Lapin's indicative value for {what}; give the material its own.");
            return e;
        }

        static double? OwnNumber(Entity? material, params string[] keys)
        {
            if (material == null) return null;
            var f = MaterialFields.Of(material);
            foreach (var k in keys)
                if (f.Param(k) is { } p && Number(p.Value) is { } v && v > 0 && double.IsFinite(v)) return v;
            return null;
        }

        static double? Number(JsonNode? v)
        {
            if (v is JsonValue jv && jv.TryGetValue<double>(out var d)) return d;
            if (v is JsonValue sv && sv.TryGetValue<string>(out var s))
            {
                var t = new string(s.Trim().Replace(',', '.').TakeWhile(ch => char.IsDigit(ch) || ch is '.' or '-' or 'e' or 'E' or '+').ToArray());
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : null;
            }
            return null;
        }

        // ── floors, ceilings, roofs

        void Horizontal(EnergySpace s)
        {
            var loops = Loops(s);
            // Floors shared with the spaces under this one (the floor of the upper space, its normal down, away from it).
            var below = model.Spaces.Where(o => o != s && s.Z0 >= o.Z1 - 0.05 && s.Z0 <= o.Z1 + 1.0).ToList();
            var shared = new List<IReadOnlyList<IReadOnlyList<Vec2>>>();
            foreach (var o in below)
            {
                foreach (var r in Regions(loops, [o.Outer], RegionBooleans.Op.Intersect))
                {
                    var outer = r.Outer.Pts;
                    if (Math.Abs(Polygon2.SignedArea(outer)) < 0.01) continue;
                    shared.Add([outer]);
                    Floor(s, outer, r.Holes.Count, "InteriorFloor", "Surface", o);
                }
            }
            // The rest of the floor: on the ground, or over outside air.
            foreach (var r in shared.Count == 0 ? Regions(loops, [], RegionBooleans.Op.Subtract) : Subtract(loops, shared))
            {
                if (Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) < 0.01) continue;
                Floor(s, r.Outer.Pts, r.Holes.Count, null, null, null);
            }
            // The rest of its top (what no space above takes): a roof.
            var above = model.Spaces.Where(o => o != s && o.Z0 >= s.Z1 - 0.05 && o.Z0 <= s.Z1 + 1.0).ToList();
            var covered = above.Select(o => (IReadOnlyList<IReadOnlyList<Vec2>>)[o.Outer]).ToList();
            foreach (var r in covered.Count == 0 ? Regions(loops, [], RegionBooleans.Op.Subtract) : Subtract(loops, covered))
            {
                if (Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) < 0.01) continue;
                Top(s, r.Outer.Pts, r.Holes.Count);
            }
        }

        static List<RegionBooleans.Region> Subtract(IReadOnlyList<IReadOnlyList<Vec2>> loops, List<IReadOnlyList<IReadOnlyList<Vec2>>> cut)
        {
            var segs = new List<RegionBooleans.Seg>();
            void Add(IReadOnlyList<Vec2> loop, int operand)
            {
                for (var i = 0; i < loop.Count; i++) segs.Add(new RegionBooleans.Seg(loop[i], loop[(i + 1) % loop.Count], 0, operand));
            }
            foreach (var l in loops) Add(l, 0);
            for (var k = 0; k < cut.Count; k++) foreach (var l in cut[k]) Add(l, k + 1);
            return RegionBooleans.Apply(segs, cut.Count + 1, RegionBooleans.Op.Subtract, 1e-6);
        }

        void Floor(EnergySpace s, IReadOnlyList<Vec2> ring, int holes, string? type, string? boundary, EnergySpace? other)
        {
            var at = Inside(ring);
            var slab = SlabUnder(at, s.Z0);
            if (type == null)
            {
                var lowest = model.Spaces.Min(x => x.Z0);
                var ground = slab != null ? Thermal.Of(m, slab)?.Case == "floorGround" || Slabs.KindOf(m.RelatingOf(slab.Id, IfcClass.RelDefinesByType)) == "BASESLAB" || slab.PredefinedType == "BASESLAB"
                    : s.Z0 <= lowest + 0.05;
                (type, boundary) = ground ? ("SlabOnGrade", "Ground") : ("RaisedFloor", "Outdoors");
            }
            var caseId = type switch { "SlabOnGrade" => "floorGround", "RaisedFloor" => "floor", _ => "floorUnheated" };
            string con;
            if (slab == null)
            {
                con = MissingConstruction;
                Tell("noMaterial", rooms[model.Spaces.IndexOf(s)].Id, s.Name, "No floor under the room: its floor is written with no build-up. Draw the floor (Architecture → Floor).");
            }
            else
            {
                // Outside to inside: from the floor's underside up to the room.
                var own = SetLayers(slab);
                var layers = Slabs.Section(m, slab).Where(l => l.To - l.From > 1e-9 || DeclaredAt(own, l.Index) != null).OrderBy(l => l.From)
                    .Select(l => new LayerIn(l.Name, l.Material, l.To - l.From, DeclaredAt(own, l.Index))).ToList();
                con = Construction(slab, layers, caseId, "floor", NameOf(slab));
            }
            if (holes > 0) Tell("note", rooms[model.Spaces.IndexOf(s)].Id, s.Name, "A floor or roof with an island in it: written whole, the island not taken out.");
            // Its normal down, away from the space: the ring clockwise seen from above.
            var pts = ring.Reverse().Select(p => p.At(s.Z0)).ToList();
            model.Surfaces.Add(new EnergySurface($"su-{++surfaceCount}", type, slab?.Id, $"{s.Name} {TypeLabel(type)} {surfaceCount}", other != null ? [s.Id, other.Id] : [s.Id], pts, con, boundary!, []));
        }

        void Top(EnergySpace s, IReadOnlyList<Vec2> ring, int holes)
        {
            var at = Inside(ring);
            var (element, layers, name) = Over(at, s.Z1);
            string con;
            if (element == null)
            {
                con = MissingConstruction;
                Tell("noMaterial", rooms[model.Spaces.IndexOf(s)].Id, s.Name, "Nothing over the room: its top is written as a roof with no build-up. Draw the floor or roof over it.");
            }
            else con = Construction(element, layers, "roof", "roof", name);
            if (holes > 0) Tell("note", rooms[model.Spaces.IndexOf(s)].Id, s.Name, "A floor or roof with an island in it: written whole, the island not taken out.");
            var pts = ring.Select(p => p.At(s.Z1)).ToList();
            model.Surfaces.Add(new EnergySurface($"su-{++surfaceCount}", "Roof", element?.Id, $"{s.Name} roof {surfaceCount}", [s.Id], pts, con, "Outdoors", []));
        }

        /// <summary>The floor under a point whose top is at the room's floor (within half a metre below it, a finish above the structure), the highest.</summary>
        Entity? SlabUnder(Vec2 p, double z)
        {
            Entity? best = null;
            var bestTop = double.MinValue;
            foreach (var slab in m.OfClass(IfcClass.Slab))
            {
                var top = Slabs.Top(m, slab);
                if (top > z + 0.05 || top < z - 0.6 || top <= bestTop) continue;
                var contour = Slabs.Contour(slab);
                if (contour.Count < 3 || !Polygon2.Contains(contour, p)) continue;
                (best, bestTop) = (slab, top);
            }
            return best;
        }

        /// <summary>The floor or roof over a point whose underside is at or above the room's top (within a metre), the lowest; its layers outside (top) to inside.</summary>
        (Entity? Element, List<LayerIn> Layers, string Name) Over(Vec2 p, double z)
        {
            Entity? best = null;
            var bestBottom = double.MaxValue;
            List<LayerIn> layers = [];
            foreach (var slab in m.OfClass(IfcClass.Slab))
            {
                var section = Slabs.Section(m, slab);
                var top = Slabs.Top(m, slab);
                var bottom = top + section.Min(l => l.From);
                if (bottom < z - 0.05 || bottom > z + 1.0 || bottom >= bestBottom) continue;
                var contour = Slabs.Contour(slab);
                if (contour.Count < 3 || !Polygon2.Contains(contour, p)) continue;
                (best, bestBottom) = (slab, bottom);
                var own = SetLayers(slab);
                layers = [.. section.Where(l => l.To - l.From > 1e-9 || DeclaredAt(own, l.Index) != null).OrderByDescending(l => l.To).Select(l => new LayerIn(l.Name, l.Material, l.To - l.From, DeclaredAt(own, l.Index)))];
            }
            foreach (var roof in m.OfClass(IfcClass.Roof))
            {
                if (q.Geometry(roof.Id) is not { } g || Measure.Bounds(g.Parts.Select(x => x.Solid).OfType<Solid>()) is not { } bb) continue;
                if (p.X < bb.Min.X || p.X > bb.Max.X || p.Y < bb.Min.Y || p.Y > bb.Max.Y || bb.Max.Z < z || bb.Min.Z > z + 3.0 || bb.Min.Z >= bestBottom) continue;
                (best, bestBottom) = (roof, bb.Min.Z);
                // A roof's own layers run bottom to top: outside (its covering) first is their reverse.
                layers = [.. Roofs.Roof.LayersOf(roof).Reverse().Select(l => new LayerIn(l.DisplayName, l.Material.Length > 0 ? Lapin.Platform.Materials.Find(m, l.Material)?.Id : null, l.Thickness))];
            }
            return (best, layers, best == null ? "" : NameOf(best));
        }

        /// <summary>A point inside a ring: its centroid when that is in it, else just inside the middle of its longest side.</summary>
        static Vec2 Inside(IReadOnlyList<Vec2> ring)
        {
            var c = new Vec2(ring.Average(p => p.X), ring.Average(p => p.Y));
            if (Polygon2.Contains(ring, c)) return c;
            var ccw = Polygon2.SignedArea(ring) > 0;
            var best = 0;
            for (var i = 1; i < ring.Count; i++) if ((ring[(i + 1) % ring.Count] - ring[i]).Length > (ring[(best + 1) % ring.Count] - ring[best]).Length) best = i;
            var (a, b) = (ring[best], ring[(best + 1) % ring.Count]);
            var d = (b - a).Normalized();
            var left = ccw ? d.Perp : d.Perp * -1;
            return (a + b) * 0.5 + left * 0.01;
        }

        // ── the check

        void Check()
        {
            var openings = m.OfClass(IfcClass.Window).Concat(m.OfClass(IfcClass.Door))
                .Where(f => !placedOpenings.Contains(f.Id) && Lapin.Architecture.Openings.OpeningOf(m, f.Id) is { } o && Lapin.Architecture.Openings.WallOf(m, o.Id) is { } w
                    && (options.Storeys == null || Spatial.StoreyOf(m, w.Id) is { } st && options.Storeys.Contains(st.Id))).ToList();
            var outside = openings.Count(f => f.Class == IfcClass.Window);
            if (outside > 0)
                model.Issues.Add(new EnergyIssue("opening", null, "", $"{outside} window(s) in walls no room touches: left out (rooms bound the energy model)."));
            if (model.Surfaces.Any(s => s.Type == "Air"))
                model.Issues.Add(new EnergyIssue("note", null, "", "Rooms meeting on a room separation line share an open side (gbXML Air, EnergyPlus Construction:AirBoundary)."));
        }

        static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Lapin's indicative density (kg/m³) and specific heat (J/kgK) by what <see cref="Thermal.IndicativeLambda"/> took a material
    /// for (typical tabulated values after EN ISO 10456; not normative), null for what it does not know.
    /// </summary>
    public static (double Density, double SpecificHeat)? IndicativeMass(string? what) => what switch
    {
        "gypsum board" => (900, 1000),
        "gypsum plaster" => (1200, 1000),
        "reinforced concrete" => (2400, 1000),
        "autoclaved aerated concrete" => (500, 1000),
        "cement screed" => (2000, 1000),
        "concrete" => (2300, 1000),
        "hollow brick masonry" => (1200, 1000),
        "ceramic block masonry" => (800, 1000),
        "solid brick masonry" => (1800, 1000),
        "extruded polystyrene (XPS)" => (35, 1450),
        "graphite EPS" => (20, 1450),
        "expanded polystyrene (EPS)" => (20, 1450),
        "PIR / PUR board" => (30, 1400),
        "mineral wool" => (50, 1030),
        "wood fibre board" => (160, 2100),
        "softwood timber" => (500, 1600),
        "hardwood" => (700, 1600),
        "laminate flooring" => (900, 1600),
        "ceramic tiles" => (2300, 840),
        "carpet" => (200, 1300),
        "lime-cement plaster" => (1800, 1000),
        "polyethylene foil" => (980, 1800),
        "bitumen" => (1100, 1000),
        "glass" => (2500, 750),
        "aluminium" => (2700, 880),
        "stainless steel" => (7900, 460),
        "steel" => (7800, 450),
        _ => null,
    };
}

/// <summary>Plane polygons in space: their area and their normal by Newell's method (the right-hand rule of their order).</summary>
public static class EnergyGeometry
{
    public static Vec3 Newell(IReadOnlyList<Vec3> pts)
    {
        double x = 0, y = 0, z = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
            x += (a.Y - b.Y) * (a.Z + b.Z);
            y += (a.Z - b.Z) * (a.X + b.X);
            z += (a.X - b.X) * (a.Y + b.Y);
        }
        return new Vec3(x, y, z);
    }

    public static double Area(IReadOnlyList<Vec3> pts) => Newell(pts).Length / 2;

    public static Vec3 Normal(IReadOnlyList<Vec3> pts)
    {
        var n = Newell(pts);
        var l = n.Length;
        return l < 1e-12 ? Vec3.Zero : new Vec3(n.X / l, n.Y / l, n.Z / l);
    }

    /// <summary>The azimuth of an outward normal, degrees clockwise from the plan's +Y (0 for a horizontal surface).</summary>
    public static double Azimuth(Vec3 n) => Math.Abs(n.X) < 1e-9 && Math.Abs(n.Y) < 1e-9 ? 0 : (Math.Atan2(n.X, n.Y) * 180 / Math.PI + 360) % 360;

    /// <summary>The tilt of an outward normal from straight up, degrees (0 a roof, 90 a wall, 180 a floor).</summary>
    public static double Tilt(Vec3 n) => Math.Acos(Math.Clamp(n.Z, -1, 1)) * 180 / Math.PI;
}
