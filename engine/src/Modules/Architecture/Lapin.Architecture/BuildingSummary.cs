using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture.Roofs;
using Lapin.Drawing;
using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The building summary (docs/plan-building-summary.md, forum topic 200; stage 1): one set of figures for the project's building
/// that a permit submission asks for, worked out on every ask from the model as it is (never stored) and shown three ways: the
/// schedule <see cref="BuildingSummarySchedule"/> (<c>buildingSummary</c>), the query <c>architecture.buildingSummary</c> the
/// Project → Building summary panel reads, and <c>Lapin_BuildingSummary</c> on the IfcBuilding of an IFC export. What the project
/// stores (<see cref="Key"/> on the project) is only how to measure (the switches, the reference ground level, which roof point
/// the height goes to, the functions not counted usable, the site) and the figures typed over the measured ones.
/// <list type="bullet">
/// <item><b>Footprint</b> (PN-ISO 9836): the vertical projection of the storeys above ground, each storey's outer outline of walls,
/// curtain walls and columns (its rooms and courtyards in it), one union; parts below ground, steps and ramps, and open balconies
/// left out unless their switch is on. The area schemes' footprint (<see cref="AreaPlans.FootprintOf"/>) beside it; which one is
/// <i>the</i> footprint the coverage ratio reads is a setting.</item>
/// <item><b>Gross floor area</b>: each counted storey's outer outline (to the outside face of its walls), summed; basements, attics
/// and underground garages in unless switched off, terraces and balconies out unless switched on.</item>
/// <item><b>Usable floor area</b>: the rooms (not the outdoor spaces) marked usable, to their finished faces; a room's <c>usable</c>
/// is yes, no, or absent: by its function, those of <see cref="DefaultNotUsable"/> (the user's list) not usable.</item>
/// <item><b>Outdoor areas</b>: the outdoor spaces by kind (terraces, balconies, loggias, porches) and the balconies Lapin builds.</item>
/// <item><b>Gross volume</b>: each storey's outer outline up to the next storey (the top one its own height; one a pitched roof
/// stands on up to the roof's wall plate), plus the space under each pitched roof's planes above its plate.</item>
/// <item><b>Heights</b> from the reference ground level (typed, or a door picked: its foot): to the ridge (the highest point of
/// the roofs), the cornice (a pitched roof's lowest edge, a flat roof's top) and the parapet (the highest top of the walls of
/// type parapet); the height is one of them, chosen.</item>
/// <item><b>Storeys</b> above and below ground: a storey more than half under the reference level is below.</item>
/// <item><b>Roof pitch</b>, least and greatest: each roof's eave pitches (a flat roof 0°), an imported roof's from its faces.</item>
/// <item><b>Site area</b> (the summary's own, else the first area scheme's with one, else the first parcel) and the
/// <b>coverage ratio</b>, footprint / site.</item>
/// </list>
/// Every figure says how it was measured; a value typed over it (<c>overrides</c>) is shown as typed, the measured one kept beside
/// it. The area schemes' formulas read the figures as <c>building.&lt;key&gt;</c> (<c>building.coverage &lt;= maxCoverage</c>).
/// An imported IFC's elements are read as they are; nothing is added to them.
/// </summary>
public static partial class BuildingSummary
{
    public const string Key = "buildingSummary";
    /// <summary>A room's own say on whether it counts in the usable area: <c>yes</c>, <c>no</c>; absent, by its function.</summary>
    public const string UsableKey = "usable";
    public static readonly string[] UsableChoices = ["yes", "no"];

    /// <summary>The functions a room is not usable by, unless marked so (indicative: the user's list in the settings).</summary>
    public static readonly string[] DefaultNotUsable = ["Technical", "Circulation", "Shaft"];

    /// <summary>The roof points the height may go to.</summary>
    public static readonly string[] HeightTos = ["ridge", "cornice", "parapet"];
    /// <summary>Which footprint the coverage ratio reads: the projection (PN-ISO 9836) or the area schemes'.</summary>
    public static readonly string[] FootprintFroms = ["projection", "scheme"];

    /// <summary>The switches and their defaults: what each figure takes in or leaves out.</summary>
    public static readonly IReadOnlyList<(string Key, string Label, bool Default)> Switches =
    [
        ("footprintBelowGround", "Footprint: parts below ground", false),
        ("footprintStairs", "Footprint: outside steps and ramps", false),
        ("footprintBalconies", "Footprint: open balconies", false),
        ("grossBasements", "Gross area: basements", true),
        ("grossAttics", "Gross area: attics", true),
        ("grossGarages", "Gross area: underground garages", true),
        ("grossTerraces", "Gross area: terraces", false),
        ("grossBalconies", "Gross area: balconies and loggias", false),
    ];

    /// <summary>The outdoor kinds, in the order the summary lists them.</summary>
    public static readonly string[] OutdoorKinds = ["terrace", "balcony", "loggia", "porch"];

    /// <summary>What the footprint and the gross area say they left out when a storey has walls that are not the building's (decision 5308).</summary>
    public const string NotBuildingWalls = "walls enclosing no room (a fence, a garden wall)";

    /// <summary>The figures in order: key (what formulas read after <c>building.</c>), label, unit (m2, m3, m, count, ratio, deg), whether a value may be typed.</summary>
    public static readonly IReadOnlyList<(string Key, string Label, string Unit, bool Typed)> Figures =
    [
        ("footprint", "Footprint", "m2", true),
        ("footprintProjection", "Footprint, vertical projection", "m2", true),
        ("footprintScheme", "Footprint, area schemes", "m2", true),
        ("grossArea", "Gross floor area", "m2", true),
        ("usableArea", "Usable floor area", "m2", true),
        ("outdoorArea", "Outdoor areas", "m2", true),
        ("terraceArea", "Terraces", "m2", true),
        ("balconyArea", "Balconies", "m2", true),
        ("loggiaArea", "Loggias", "m2", true),
        ("porchArea", "Porches", "m2", true),
        ("volume", "Gross volume", "m3", true),
        ("referenceLevel", "Reference ground level", "m", false),
        ("height", "Building height", "m", true),
        ("ridgeHeight", "Ridge height", "m", true),
        ("corniceHeight", "Cornice height", "m", true),
        ("parapetHeight", "Parapet height", "m", true),
        ("storeysAbove", "Storeys above ground", "count", true),
        ("storeysBelow", "Storeys below ground", "count", true),
        ("roofPitchMin", "Least roof pitch", "deg", true),
        ("roofPitchMax", "Greatest roof pitch", "deg", true),
        ("siteArea", "Site area", "m2", true),
        ("coverage", "Coverage ratio", "ratio", true),
    ];

    public static bool Known(string key) => Figures.Any(f => f.Key == key);

    [GeneratedRegex(@"garage|garaj|garaż|parking|parcare", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GarageName();

    // ─── Settings ────────────────────────────────────────────────────────

    /// <summary>How the project measures its summary: the switches, which footprint counts, the reference ground level (typed, or a door's foot), where the height goes to, the functions not usable, the site, and the figures typed.</summary>
    public sealed record Settings(IReadOnlyDictionary<string, bool> On, string FootprintFrom, double Reference, string? ReferenceDoor, string HeightTo,
        IReadOnlyList<string> NotUsable, AreaSite? Site, IReadOnlyDictionary<string, double> Overrides)
    {
        public bool this[string key] => On.TryGetValue(key, out var v) ? v : Switches.First(s => s.Key == key).Default;
    }

    public static Settings Read(IModelView m)
    {
        var o = Spatial.Project(m)?.Attrs[Key] as JsonObject ?? [];
        var on = new Dictionary<string, bool>();
        foreach (var (k, _, d) in Switches)
            on[k] = (o["switches"] as JsonObject)?[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : d;
        var overrides = new Dictionary<string, double>();
        if (o["overrides"] is JsonObject ov)
            foreach (var (k, v) in ov)
                if (Json.Number(v) is { } x && double.IsFinite(x) && Known(k)) overrides[k] = x;
        var notUsable = o["notUsable"] is JsonArray nu ? nu.Select(x => ((string?)x)?.Trim()).OfType<string>().Where(x => x.Length > 0).ToList() : [.. DefaultNotUsable];
        AreaSite? site = o["site"] is JsonObject so ? new AreaSite(Json.Number(so["area"]), ((string?)so["parcel"])?.Trim() is { Length: > 0 } p ? p : null) : null;
        return new Settings(on, (string?)o["footprintFrom"] is { } ff && FootprintFroms.Contains(ff) ? ff : "projection",
            Json.Number(o["reference"]) is { } r && double.IsFinite(r) ? r : 0, ((string?)o["referenceDoor"])?.Trim() is { Length: > 0 } door ? door : null,
            (string?)o["heightTo"] is { } ht && HeightTos.Contains(ht) ? ht : "ridge", notUsable, site, overrides);
    }

    /// <summary>
    /// The settings changed by <paramref name="a"/> (<c>switches</c> {key: bool}, <c>footprintFrom</c>, <c>reference</c> (m),
    /// <c>referenceDoor</c> (a door's id, null: the typed level), <c>heightTo</c>, <c>notUsable</c> [functions], <c>site</c> {area?,
    /// parcel?} or null, <c>overrides</c> {figure: value, null clears it}), each checked; written on the project in one step.
    /// </summary>
    public static void Update(ICommandContext ctx, JsonObject a)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var o = (project.Attrs[Key] as JsonObject)?.DeepClone() as JsonObject ?? [];
        if (a["switches"] is JsonObject sw)
        {
            var into = o["switches"] as JsonObject ?? [];
            foreach (var (k, v) in sw)
            {
                if (Switches.All(s => s.Key != k)) throw new CommandException($"The building summary has no switch „{k}”.");
                if (v is not JsonValue jv || !jv.TryGetValue<bool>(out var b)) throw new CommandException($"The switch „{k}” is on or off (true or false).");
                into[k] = b;
            }
            o["switches"] = into;
        }
        if (a.ContainsKey("footprintFrom"))
            o["footprintFrom"] = (string?)a["footprintFrom"] is { } ff && FootprintFroms.Contains(ff) ? ff : throw new CommandException("The footprint the coverage reads is the projection or the area schemes'.");
        if (a.ContainsKey("reference"))
        {
            if (a["reference"] is null) o.Remove("reference");
            else o["reference"] = Json.Number(a["reference"]) is { } r && double.IsFinite(r) && Math.Abs(r) < 1000 ? r : throw new CommandException("The reference ground level is a level in metres from ±0.00.");
        }
        if (a.ContainsKey("referenceDoor"))
        {
            if (((string?)a["referenceDoor"])?.Trim() is { Length: > 0 } door)
                o["referenceDoor"] = ctx.Model.Get(door) is { Class: IfcClass.Door } d ? d.Id : throw new CommandException("The reference is a door's foot: pick a door.");
            else o.Remove("referenceDoor");
        }
        if (a.ContainsKey("heightTo"))
            o["heightTo"] = (string?)a["heightTo"] is { } ht && HeightTos.Contains(ht) ? ht : throw new CommandException("The height goes to the ridge, the cornice or the parapet.");
        if (a.ContainsKey("notUsable"))
        {
            if (a["notUsable"] is null) o.Remove("notUsable");
            else if (a["notUsable"] is JsonArray nu) o["notUsable"] = new JsonArray(nu.Select(x => ((string?)x)?.Trim()).OfType<string>().Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Select(x => (JsonNode)x).ToArray());
            else throw new CommandException("The functions not usable are a list of names.");
        }
        if (a.ContainsKey("site"))
        {
            if (a["site"] is not JsonObject so) o.Remove("site");
            else
            {
                var site = new JsonObject();
                if (Json.Number(so["area"]) is { } area)
                    site["area"] = double.IsFinite(area) && area >= 0 ? area : throw new CommandException("A site's area is a number of square metres, 0 or more.");
                if (((string?)so["parcel"])?.Trim() is { Length: > 0 } parcel)
                    site["parcel"] = parcel == "auto" || AreaPlans.Parcels(ctx.Model).Any(x => x.Terrain.Id == parcel) ? parcel : throw new CommandException("There is no such parcel: draw the parcel on a terrain first (Site → Parcel).");
                o["site"] = site;
            }
        }
        if (a["overrides"] is JsonObject ovs)
        {
            var into = o["overrides"] as JsonObject ?? [];
            foreach (var (k, v) in ovs)
            {
                if (v is null) { into.Remove(k); continue; }
                into[k] = CheckTyped(k, Json.Number(v));
            }
            o["overrides"] = into;
        }
        var attrs = project.CloneAttrs();
        attrs[Key] = o;
        ctx.Replace(project.With(attrs: attrs));
    }

    /// <summary>A value typed over a figure, checked: a figure the summary has and that may be typed, a number that fits it.</summary>
    public static double CheckTyped(string key, double? value)
    {
        if (Figures.FirstOrDefault(f => f.Key == key) is not { Key: not null } fig) throw new CommandException($"The building summary has no figure „{key}”.");
        if (!fig.Typed) throw new CommandException($"„{fig.Label}” is a setting of the summary, not a figure to type: set it under Reference ground level.");
        if (value is not { } v || !double.IsFinite(v)) throw new CommandException($"„{fig.Label}” takes a number.");
        if (v < 0) throw new CommandException($"„{fig.Label}” cannot be negative.");
        if (fig.Unit == "count" && Math.Abs(v - Math.Round(v)) > 1e-9) throw new CommandException($"„{fig.Label}” is a whole number of storeys.");
        if (fig.Unit == "ratio" && v > 1) throw new CommandException($"„{fig.Label}” is a share of the site, from 0 to 1.");
        if (fig.Unit == "deg" && v > 90) throw new CommandException($"„{fig.Label}” is an angle from 0° to 90°.");
        return v;
    }

    // ─── The figures ─────────────────────────────────────────────────────

    /// <summary>A figure: the value measured (null: nothing to measure), the one typed over it, and how it was measured.</summary>
    /// <remarks><see cref="How"/> is one fixed sentence (the interface has it in every language); <see cref="Out"/> and <see cref="In"/> what the switches leave out and take in.</remarks>
    public sealed record Figure(string Key, string Label, string Unit, double? Measured, double? Typed, string How, bool CanType, IReadOnlyList<string>? Out = null, IReadOnlyList<string>? In = null)
    {
        public double? Value => Typed ?? Measured;
        public bool IsTyped => Typed != null;
        /// <summary>How it was measured in one line, what is left out and taken in after it (the schedule's).</summary>
        public string HowText => How + (Out is { Count: > 0 } o ? "; left out: " + string.Join(", ", o) : "") + (In is { Count: > 0 } i ? "; with " + string.Join(", ", i) : "");
    }

    /// <summary>A storey as the summary counts it: its level and height (to the next storey), below ground or not, an attic, a garage, its gross area, and whether the gross floor area counts it.</summary>
    public sealed record StoreyRow(Entity Storey, double Elevation, double Height, bool Below, bool Attic, bool Garage, double Gross, bool Counted, double Usable);

    public sealed record Summary(Settings Settings, IReadOnlyList<Figure> Figures, IReadOnlyList<StoreyRow> Storeys)
    {
        public Figure this[string key] => Figures.First(f => f.Key == key);
        public double? Value(string key) => Figures.FirstOrDefault(f => f.Key == key)?.Value;
    }

    /// <summary>The storeys that count: those with walls, curtain walls, columns or rooms, bottom up.</summary>
    static readonly string[] Content = [IfcClass.Wall, CurtainWalls.Class, IfcClass.Column, Rooms.Class];

    /// <summary>Whether a room is an outdoor space (IfcSpace EXTERNAL, or one of the outdoor kinds).</summary>
    public static bool Outdoor(Entity room) => room.PredefinedType == "EXTERNAL" || SpaceLayout.SpaceKinds.OutdoorKinds.Contains(room.Str(SpaceLayout.OutdoorSpaces.KindKey) ?? "");

    /// <summary>Whether a room counts in the usable area: its own yes or no, else by its function (not one of <paramref name="notUsable"/>).</summary>
    public static bool Usable(Entity room, IReadOnlyList<string> notUsable) => room.Str(UsableKey) switch
    {
        "yes" => true,
        "no" => false,
        _ => !Outdoor(room) && !notUsable.Contains(room.Str("function")?.Trim() ?? "", StringComparer.OrdinalIgnoreCase),
    };

    /// <summary>
    /// A storey's outer outlines: the clockwise loops round the material of its walls, curtain walls and columns (the storey's
    /// cached room bounds) that stand in no room, each the outline of one building's storey with what it closes inside. Cut where
    /// rooms are found (<see cref="RoomBounds.Height"/>), or at half a storey lower than twice that (an attic's knee walls, 1 m high).
    /// </summary>
    public static List<IReadOnlyList<Vec2>> OuterLoops(IModelView m, IServices services, string storeyId, double? storeyHeight = null) =>
        OuterLoops(m, services, storeyId, storeyHeight, out _);

    /// <summary>
    /// The storey's outer outlines of the building's walls (<see cref="AreaPlans.BuildingSpace"/>: a fence or a garden wall left
    /// out, decision 5308); <paramref name="leftOut"/>: the walls left out.
    /// </summary>
    public static List<IReadOnlyList<Vec2>> OuterLoops(IModelView m, IServices services, string storeyId, double? storeyHeight, out IReadOnlyList<string> leftOut)
    {
        var plane = storeyHeight is { } h && h > 0 && h / 2 < RoomBounds.Height ? RoomBounds.Plane(h / 2) : null;
        var building = AreaPlans.BuildingSpace(m, services, storeyId, plane);
        leftOut = building.LeftOut;
        if (building.Space is not { } free) return [];
        var loops = free.Loops.Select(l => (Loop: l, Area: Polygon2.SignedArea(l))).ToList();
        var o = new List<IReadOnlyList<Vec2>>();
        foreach (var (loop, area) in loops.Where(x => x.Area < 0))
        {
            var probe = (loop[0] + loop[1]) * 0.5;
            if (loops.Any(c => c.Area > 0 && c.Area > -area && Polygon2.Contains(c.Loop, probe))) continue;
            o.Add(loop);
        }
        return o;
    }

    /// <summary>The area the outlines cover together (one union: what overlaps counted once, what they close inside in it).</summary>
    public static double UnionArea(IReadOnlyList<IReadOnlyList<Vec2>> outlines)
    {
        var shapes = outlines.Where(l => l.Count >= 3 && Math.Abs(Polygon2.SignedArea(l)) > 1e-9).ToList();
        if (shapes.Count == 0) return 0;
        if (shapes.Count == 1) return Math.Abs(Polygon2.SignedArea(shapes[0]));
        // One planar arrangement of every outline (RegionBooleans): what lies inside any of them, its holes taken off.
        var segs = new List<RegionBooleans.Seg>();
        for (var i = 0; i < shapes.Count; i++)
            for (var k = 0; k < shapes[i].Count; k++)
                segs.Add(new RegionBooleans.Seg(shapes[i][k], shapes[i][(k + 1) % shapes[i].Count], 0, i));
        double total = 0;
        foreach (var r in RegionBooleans.Apply(segs, shapes.Count, RegionBooleans.Op.Union, 1e-6))
            total += Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts)));
        return total;
    }

    /// <summary>An element's print in plan: the faces of its body that face up, each as its outline seen from above.</summary>
    public static List<IReadOnlyList<Vec2>> UpFaces(ElementGeometry? g, double minUp = 0.2)
    {
        var o = new List<IReadOnlyList<Vec2>>();
        foreach (var p in g?.Parts ?? [])
            foreach (var face in p.Solid.Faces)
            {
                if (face.Normal.Z < minUp || face.Outer.Length < 3) continue;
                var pts = face.Outer.Select(i => p.Solid.Vertices[i].Xy).ToList();
                if (Math.Abs(Polygon2.SignedArea(pts)) > 1e-6) o.Add(Polygon2.EnsureCcw(pts));
            }
        return o;
    }

    static (Vec3 Min, Vec3 Max)? Bounds(ElementGeometry? g)
    {
        (Vec3 Min, Vec3 Max)? o = null;
        foreach (var p in g?.Parts ?? [])
            if (Measure.Bounds(p.Solid) is { } b)
                o = o is { } c ? (new Vec3(Math.Min(c.Min.X, b.Min.X), Math.Min(c.Min.Y, b.Min.Y), Math.Min(c.Min.Z, b.Min.Z)), new Vec3(Math.Max(c.Max.X, b.Max.X), Math.Max(c.Max.Y, b.Max.Y), Math.Max(c.Max.Z, b.Max.Z))) : b;
        return o;
    }

    static bool Parapet(IModelView m, Entity wall) => (wall.PredefinedType ?? Types.Of(m, wall)?.PredefinedType) == "PARAPET";

    /// <summary>A planar polygon in space kept where it is at or above <paramref name="z0"/>.</summary>
    static List<Vec3> ClipAbove(IReadOnlyList<Vec3> poly, double z0)
    {
        var o = new List<Vec3>();
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            bool ina = a.Z >= z0 - 1e-9, inb = b.Z >= z0 - 1e-9;
            if (ina) o.Add(a);
            if (ina != inb) { var t = (z0 - a.Z) / (b.Z - a.Z); o.Add(a + (b - a) * t); }
        }
        return o;
    }

    /// <summary>A planar polygon in space kept on the left of the plan edge a→b.</summary>
    static List<Vec3> ClipLeft(IReadOnlyList<Vec3> poly, Vec2 a, Vec2 b)
    {
        var o = new List<Vec3>();
        double Side(Vec3 p) => Vec2.Cross(b - a, p.Xy - a);
        for (var i = 0; i < poly.Count; i++)
        {
            var (p, q) = (poly[i], poly[(i + 1) % poly.Count]);
            double sp = Side(p), sq = Side(q);
            if (sp >= -1e-9) o.Add(p);
            if ((sp >= -1e-9) != (sq >= -1e-9)) { var t = sp / (sp - sq); o.Add(p + (q - p) * t); }
        }
        return o;
    }

    static bool Convex(IReadOnlyList<Vec2> ccw)
    {
        for (var i = 0; i < ccw.Count; i++)
        {
            var (a, b, c) = (ccw[i], ccw[(i + 1) % ccw.Count], ccw[(i + 2) % ccw.Count]);
            if (Vec2.Cross(b - a, c - b) < -1e-9) return false;
        }
        return true;
    }

    /// <summary>
    /// The volume between a pitched roof's wall plate and its planes (the rafters' underside), inside its outline when the outline is
    /// convex (the overhangs left out): over each plane, its plan area above the plate times its mean height there.
    /// </summary>
    static double UnderRoof(Roof.Resolved r)
    {
        if (Roof.Solve(r) is not { Shape: { } shape }) return 0;
        var outline = Polygon2.EnsureCcw(r.Outline);
        var convex = Convex(outline);
        double total = 0;
        foreach (var plane in shape.Planes)
        {
            var poly = ClipAbove(plane.Points, r.PlateZ);
            if (convex)
                for (var i = 0; i < outline.Count && poly.Count >= 3; i++) poly = ClipLeft(poly, outline[i], outline[(i + 1) % outline.Count]);
            if (poly.Count < 3) continue;
            var plan = poly.Select(p => p.Xy).ToList();
            var area = Polygon2.SignedArea(plan);
            if (Math.Abs(area) < 1e-9) continue;
            // The plane's height over its plan centroid: a plane's mean height over a region is its height at the region's centroid.
            double cx = 0, cy = 0;
            for (var i = 0; i < plan.Count; i++)
            {
                var (p, q) = (plan[i], plan[(i + 1) % plan.Count]);
                var w = Vec2.Cross(p, q);
                cx += (p.X + q.X) * w; cy += (p.Y + q.Y) * w;
            }
            var centroid = new Vec2(cx / (6 * area), cy / (6 * area));
            var n = VecMath.NewellNormal(poly);
            if (Math.Abs(n.Z) < 1e-9) continue;
            var zc = poly[0].Z - (n.X * (centroid.X - poly[0].X) + n.Y * (centroid.Y - poly[0].Y)) / n.Z;
            total += Math.Abs(area) * Math.Max(0, zc - r.PlateZ);
        }
        return total;
    }

    /// <summary>A roof's pitches (°): its eaves' (and a mansard's upper tier), a flat roof's 0; one that does not resolve (imported, a stored body) by its faces facing up.</summary>
    static IEnumerable<double> Pitches(IModelView m, Entity roof, ElementGeometry? g)
    {
        if (!StoredBodies.Has(roof) && Roof.Resolve(roof, m) is { } r)
        {
            if (r.Flat) { yield return 0; yield break; }
            if (r.Barrel) yield break;
            foreach (var rule in r.Rules.Where(x => x.Kind == EdgeKind.Eave)) yield return Math.Round(rule.Pitch, 1);
            if (r.Mansard is { } mansard) yield return Math.Round(mansard.UpperPitch, 1);
            yield break;
        }
        // Read from its body: the faces facing up, each pitch that covers a twentieth of its plan or more.
        var faces = new List<(double Pitch, double Area)>();
        foreach (var p in g?.Parts ?? [])
            foreach (var face in p.Solid.Faces)
            {
                if (face.Normal.Z < 0.05 || face.Outer.Length < 3) continue;
                var pts = face.Outer.Select(i => p.Solid.Vertices[i].Xy).ToList();
                faces.Add((Math.Round(Math.Acos(Math.Clamp(face.Normal.Z, -1, 1)) * 180 / Math.PI, 1), Math.Abs(Polygon2.SignedArea(pts))));
            }
        var sum = faces.Sum(f => f.Area);
        foreach (var grp in faces.GroupBy(f => f.Pitch))
            if (grp.Sum(f => f.Area) >= sum * 0.05) yield return grp.Key;
    }

    /// <summary>The summary worked out now (<paramref name="geometry"/>: the elements' bodies as the views have them).</summary>
    // One summary per model revision (audit P3: each area scheme naming building.* worked out a whole summary of its own), kept per
    // project with what it read, for each source of bodies (a query's, an export's) and one for none.
    static readonly RevisionCache<Summary> NoBodies = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, System.Collections.Concurrent.ConcurrentDictionary<System.Reflection.MethodInfo, RevisionCache<Summary>>> ByBodies = new();
    static readonly object Static = new();

    /// <summary>
    /// The building's figures (<see cref="Summary"/>), the elements' bodies read through <paramref name="geometry"/> (null: none, the
    /// figures that need them read without), worked out once per model revision and source of bodies.
    /// </summary>
    public static Summary Evaluate(IModelView m, IServices services, Func<string, ElementGeometry?>? geometry)
    {
        if (Spatial.Project(m) is not { } project) return Compute(m, services, geometry ?? (_ => null));
        var cache = geometry == null ? NoBodies : ByBodies.GetOrCreateValue(geometry.Target ?? Static).GetOrAdd(geometry.Method, _ => new());
        return cache.Get(project, m, t => Compute(t, services, geometry ?? (_ => null)));
    }

    static Summary Compute(IModelView m, IServices services, Func<string, ElementGeometry?> geometry)
    {
        var settings = Read(m);
        var book = DraftingResources.Book(m);
        var unit = ProjectQuantities.AreaUnit(book);
        var step = book.AreaRounding;
        double A(double v) => AreaRounding.Shown(v, step, unit);
        double ASum(IEnumerable<double> v) => AreaRounding.Sum(v, step, unit);

        // The reference ground level: a door picked (its foot), else the level typed.
        var (zRef, refHow) = (settings.Reference, "The level typed in the settings");
        if (settings.ReferenceDoor is { } doorId && m.Get(doorId) is { Class: IfcClass.Door } door)
        {
            if (Bounds(geometry(door.Id)) is { } db) (zRef, refHow) = (db.Min.Z, "The foot of the door picked");
            else if ((Spatial.StoreyOf(m, door.Id) ?? HostStorey(m, door)) is { } ds) (zRef, refHow) = (ds.Num("elevation") + (door.NumOrNull("sill") ?? 0), "The foot of the door picked");
        }

        // The storeys that count, bottom up, each with its height to the next one (the top one its own).
        var all = Spatial.Storeys(m).OrderBy(s => s.Num("elevation")).ToList();
        var counting = all.Where(s => m.RelatedOf(s.Id, IfcClass.RelContainedInSpatialStructure).Any(e => Content.Contains(e.Class))).ToList();
        var rooms = m.OfClass(Rooms.Class).ToList();
        var roomsBy = rooms.GroupBy(r => Spatial.StoreyOf(m, r.Id)?.Id ?? "").ToDictionary(g => g.Key, g => g.ToList());
        var netOf = rooms.ToDictionary(r => r.Id, r => Rooms.NetAreaOf(r, m, geometry));
        var roofs = m.OfClass(IfcClass.Roof).ToList();
        var resolved = roofs.Select(r => (Roof: r, Resolved: StoredBodies.Has(r) ? null : Roof.Resolve(r, m))).ToList();
        // A storey a pitched roof stands on goes up to the roof's wall plate (the space over the plate is the roof's).
        var plates = resolved.Where(x => x.Resolved is { Flat: false } rr && Roof.Solve(rr).Shape != null)
            .GroupBy(x => Spatial.StoreyOf(m, x.Roof.Id)?.Id ?? "").ToDictionary(g => g.Key, g => g.Min(x => x.Resolved!.PlateZ));

        var rows = new List<StoreyRow>();
        var outer = new Dictionary<string, List<IReadOnlyList<Vec2>>>();
        // Whether a storey's walls that enclose no room (a fence, a garden wall) were left out of its outline (decision 5308).
        var notBuilding = false;
        foreach (var s in counting)
        {
            var elev = s.Num("elevation");
            var i = all.IndexOf(s);
            var height = i + 1 < all.Count ? all[i + 1].Num("elevation") - elev : WallTop.StoreyHeight(s);
            var loops = outer[s.Id] = OuterLoops(m, services, s.Id, height, out var wallsLeft);
            if (wallsLeft.Count > 0) notBuilding = true;
            var below = elev + height / 2 < zRef - 1e-6;
            var attic = DocumentFields.IsAttic(s);
            var its = roomsBy.GetValueOrDefault(s.Id) ?? [];
            var inside = its.Where(r => !Outdoor(r)).ToList();
            var garageArea = inside.Where(r => GarageName().IsMatch(r.Str("function") ?? "") || GarageName().IsMatch(r.Name)).Sum(r => netOf[r.Id]);
            var garage = below && inside.Count > 0 && garageArea > inside.Sum(r => netOf[r.Id]) / 2;
            var counted = !(below && !settings["grossBasements"]) && !(attic && !settings["grossAttics"]) && !(garage && !settings["grossGarages"]);
            var usable = ASum(inside.Where(r => Usable(r, settings.NotUsable)).Select(r => netOf[r.Id]));
            rows.Add(new StoreyRow(s, elev, height, below, attic, garage, A(loops.Sum(l => Math.Abs(Polygon2.SignedArea(l)))), counted, usable));
        }

        // Outdoor areas: the outdoor spaces by kind, the balconies Lapin builds with the balconies.
        var outdoor = OutdoorKinds.ToDictionary(k => k, _ => 0.0);
        var outdoorRooms = rooms.Where(Outdoor).ToList();
        foreach (var r in outdoorRooms)
        {
            var kind = r.Str(SpaceLayout.OutdoorSpaces.KindKey) is { } k && outdoor.ContainsKey(k) ? k : "terrace";
            outdoor[kind] += A(netOf[r.Id]);
        }
        var balconies = m.OfClass(Balconies.BalconyModule.Class).ToList();
        foreach (var b in balconies)
            if (Balconies.BalconyBuilder.Build(m, b) is { } l) outdoor["balcony"] += A(l.Area);

        var figures = new List<Figure>();
        void Add(string key, double? measured, string how, IReadOnlyList<string>? outs = null, IReadOnlyList<string>? ins = null)
        {
            var f = Figures.First(x => x.Key == key);
            figures.Add(new Figure(key, f.Label, f.Unit, measured is { } v && double.IsFinite(v) ? v : null, f.Typed && settings.Overrides.TryGetValue(key, out var t) ? t : null, how, f.Typed,
                outs is { Count: > 0 } ? outs : null, ins is { Count: > 0 } ? ins : null));
        }
        double? V(string key) => figures.FirstOrDefault(f => f.Key == key)?.Value;

        // Footprint: the projection of the storeys above ground (and what the switches take in), one union.
        var prints = new List<IReadOnlyList<Vec2>>();
        foreach (var row in rows.Where(r => !r.Below || settings["footprintBelowGround"])) prints.AddRange(outer[row.Storey.Id]);
        if (settings["footprintBalconies"])
        {
            foreach (var b in balconies)
                if (geometry(b.Id)?.Plan?.FirstOrDefault(p => p.Kind == "outline") is { Points.Count: >= 3 } pl) prints.Add(pl.Points);
            foreach (var r in outdoorRooms.Where(r => r.Str(SpaceLayout.OutdoorSpaces.KindKey) == "balcony"))
                if (Rooms.Of(r, m, geometry) is { } ro) prints.Add(ro.Outer);
        }
        if (settings["footprintStairs"])
            foreach (var st in m.OfClass(IfcClass.Stair).Concat(m.OfClass(IfcClass.Ramp)))
                prints.AddRange(UpFaces(geometry(st.Id)));
        var left = new List<string>();
        if (!settings["footprintBelowGround"]) left.Add("parts below ground");
        if (!settings["footprintStairs"]) left.Add("outside steps and ramps");
        if (!settings["footprintBalconies"]) left.Add("open balconies");
        if (notBuilding) left.Add(NotBuildingWalls);
        var projection = A(UnionArea(prints));
        var (scheme, schemeSource) = AreaPlans.FootprintOf(m, services, step, unit);
        const string projectionHow = "The vertical projection of the storeys above ground, to the outside face of their walls (PN-ISO 9836)";
        var schemeHow = schemeSource switch { "areas" => "The areas of the types marked Footprint in the area schemes", "walls" => "The outline of the walls on the ground storey (as the area schemes take it)", _ => "No walls on the ground storey yet" };
        Add("footprintProjection", projection, projectionHow, left);
        Add("footprintScheme", scheme, schemeHow);
        var useScheme = settings.FootprintFrom == "scheme";
        figures.Insert(0, new Figure("footprint", "Footprint", "m2", useScheme ? V("footprintScheme") : V("footprintProjection"),
            settings.Overrides.TryGetValue("footprint", out var tf) ? tf : null, useScheme ? "The area schemes' footprint" : "The vertical projection (PN-ISO 9836)", true, useScheme ? null : left.Count > 0 ? left : null));

        // Gross floor area: the counted storeys' outer outlines, and the terraces and balconies switched on.
        var gross = rows.Where(r => r.Counted).Sum(r => r.Gross);
        var grossLeft = new List<string>();
        var grossIn = new List<string>();
        if (!settings["grossBasements"]) grossLeft.Add("basements");
        if (!settings["grossAttics"]) grossLeft.Add("attics");
        if (!settings["grossGarages"]) grossLeft.Add("underground garages");
        if (notBuilding) grossLeft.Add(NotBuildingWalls);
        if (settings["grossTerraces"]) { gross += outdoor["terrace"]; grossIn.Add("terraces"); }
        if (settings["grossBalconies"]) { gross += outdoor["balcony"] + outdoor["loggia"]; grossIn.Add("balconies and loggias"); }
        Add("grossArea", gross, "Each storey to the outside face of its walls, summed", grossLeft, grossIn);
        Add("usableArea", rows.Sum(r => r.Usable), "The rooms marked usable, or usable by their function, to their finished faces");
        Add("outdoorArea", outdoor.Values.Sum(), "The outdoor spaces and the balconies, apart from the usable area");
        Add("terraceArea", outdoor["terrace"], "The outdoor spaces of kind terrace");
        Add("balconyArea", outdoor["balcony"], "The balconies and the outdoor spaces of kind balcony");
        Add("loggiaArea", outdoor["loggia"], "The outdoor spaces of kind loggia");
        Add("porchArea", outdoor["porch"], "The outdoor spaces of kind porch");

        // Gross volume: each storey's outline up to the next (one under a pitched roof up to its plate), and the space under the roofs.
        double volume = 0;
        foreach (var row in rows)
        {
            var top = row.Elevation + row.Height;
            if (plates.TryGetValue(row.Storey.Id, out var plate) && plate > row.Elevation && plate < top) top = plate;
            volume += row.Gross * (top - row.Elevation);
        }
        foreach (var (_, rr) in resolved)
            if (rr is { Flat: false, Barrel: false } pitched) volume += UnderRoof(pitched);
        Add("volume", volume, "Each storey's outline up to the next storey (the top one its own height, one under a pitched roof up to its wall plate), and the space under the pitched roofs' planes");

        // Heights from the reference ground level.
        figures.Add(new Figure("referenceLevel", "Reference ground level", "m", zRef, null, refHow, false));
        double? ridge = null, cornice = null, parapet = null;
        foreach (var (roof, rr) in resolved)
        {
            if (Bounds(geometry(roof.Id)) is not { } b) continue;
            ridge = Math.Max(ridge ?? double.MinValue, b.Max.Z);
            // The cornice: where a pitched roof's planes meet the outside face of the walls (its plate's top); a flat roof's top;
            // an imported roof's lowest point.
            var eave = rr is { Flat: true } ? b.Max.Z : rr is { Barrel: false } ? rr.BaseZ : b.Min.Z;
            cornice = Math.Max(cornice ?? double.MinValue, eave);
        }
        foreach (var w in m.OfClass(IfcClass.Wall))
            if (Parapet(m, w) && Bounds(geometry(w.Id)) is { } wb) parapet = Math.Max(parapet ?? double.MinValue, wb.Max.Z);
        Add("ridgeHeight", ridge - zRef, ridge == null ? "No roof" : "To the highest point of the roofs");
        Add("corniceHeight", cornice - zRef, cornice == null ? "No roof" : "To where the roof meets the outside face of the walls at the eaves (a flat roof's top)");
        Add("parapetHeight", parapet - zRef, parapet == null ? "No wall of type parapet" : "To the highest top of the walls of type parapet");
        var chosen = settings.HeightTo switch { "cornice" => V("corniceHeight"), "parapet" => V("parapetHeight"), _ => V("ridgeHeight") };
        var heightHow = settings.HeightTo switch { "cornice" => "From the reference ground level to the cornice", "parapet" => "From the reference ground level to the parapet", _ => "From the reference ground level to the ridge" };
        if (chosen == null)
        {
            // Nothing there to measure to: the highest of the others, else the top of the walls of the top storey.
            chosen = new[] { V("ridgeHeight"), V("parapetHeight"), V("corniceHeight") }.Where(x => x != null).Max();
            heightHow = "Nothing there to measure to: from the reference ground level to the highest point of the roofs or parapets";
            if (chosen == null && counting.LastOrDefault() is { } topStorey)
            {
                double? wallTop = null;
                foreach (var w in m.RelatedOf(topStorey.Id, IfcClass.RelContainedInSpatialStructure).Where(e => e.Class is IfcClass.Wall or CurtainWalls.Class))
                    if (Bounds(geometry(w.Id)) is { } wb) wallTop = Math.Max(wallTop ?? double.MinValue, wb.Max.Z);
                chosen = wallTop - zRef;
                heightHow = "No roof: from the reference ground level to the top of the top storey's walls";
            }
        }
        Add("height", chosen, heightHow);

        // Storeys above and below ground.
        Add("storeysAbove", rows.Count(r => !r.Below), "The storeys with walls or rooms, less those below ground");
        Add("storeysBelow", rows.Count(r => r.Below), "The storeys more than half their height under the reference ground level");

        // Roof pitch.
        var pitches = roofs.SelectMany(r => Pitches(m, r, geometry(r.Id))).ToList();
        Add("roofPitchMin", pitches.Count > 0 ? pitches.Min() : null, pitches.Count > 0 ? "Each roof's eave pitches (a flat roof 0°)" : "No roof");
        Add("roofPitchMax", pitches.Count > 0 ? pitches.Max() : null, pitches.Count > 0 ? "Each roof's eave pitches (a flat roof 0°)" : "No roof");

        // The site and the coverage ratio.
        var (site, siteHow) = SiteOf(m, settings);
        Add("siteArea", site, siteHow);
        var footprint = V("footprint");
        Add("coverage", V("siteArea") is > 0 && footprint is { } fp ? fp / V("siteArea")!.Value : null, V("siteArea") is > 0 ? "The footprint over the site area" : "No site area");
        // In the order of Figures.
        var order = Figures.Select((f, i) => (f.Key, i)).ToDictionary(x => x.Key, x => x.i);
        return new Summary(settings, figures.OrderBy(f => order[f.Key]).ToList(), rows);
    }

    static Entity? HostStorey(IModelView m, Entity door) =>
        m.RelatingOf(door.Id, IfcClass.RelFillsElement) is { } opening && m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) is { } host ? Spatial.StoreyOf(m, host.Id) : null;

    /// <summary>The site's area: the summary's own (a parcel's or typed), else the first area scheme's that has one, else the first parcel's.</summary>
    static (double? Area, string How) SiteOf(IModelView m, Settings s)
    {
        var parcels = AreaPlans.Parcels(m);
        if (s.Site is { } own)
        {
            if (own.Parcel != null && parcels.FirstOrDefault(p => own.Parcel == "auto" || p.Terrain.Id == own.Parcel) is { Terrain: not null } parcel)
                return (parcel.Area, "The parcel picked in the settings");
            if (own.Area is { } a) return (a, "The area typed in the settings");
        }
        foreach (var scheme in AreaPlans.Of(m).Where(x => x.Site != null))
            if (AreaPlans.SiteOf(m, scheme) is { Source: not "none" } ss)
                return (ss.Area, "An area scheme's site");
        if (parcels.Count > 0) return (parcels[0].Area, "The project's first parcel");
        return (null, "No site: type it, or draw a parcel (Site → Parcel)");
    }

    // ─── Writing it out ──────────────────────────────────────────────────

    /// <summary>A figure's value as the summary writes it (no unit): areas to the project's step, the rest to two decimals, counts whole, ratios to three, angles to one.</summary>
    public static string Text(Figure f, StyleBook book)
    {
        if (f.Value is not { } v) return "—";
        return f.Unit switch
        {
            "m2" => AreaRounding.Text(v, book.AreaRounding, ProjectQuantities.AreaUnit(book), withUnit: false),
            "count" => Math.Round(v).ToString(CultureInfo.InvariantCulture),
            "ratio" => v.ToString("0.000", CultureInfo.InvariantCulture),
            "deg" => v.ToString("0.0", CultureInfo.InvariantCulture),
            "m" when f.Key == "referenceLevel" => (v >= 0 ? (Math.Abs(v) < 5e-4 ? "±" : "+") : "") + v.ToString("0.00", CultureInfo.InvariantCulture),
            _ => v.ToString("0.00", CultureInfo.InvariantCulture),
        };
    }

    public static string UnitMark(string unit, StyleBook book) => unit switch
    {
        "m2" => ProjectQuantities.Mark(ProjectQuantities.AreaUnit(book)),
        "m3" => "m³",
        "m" => "m",
        "deg" => "°",
        "ratio" => "",
        _ => "",
    };

    /// <summary>The summary as the panel reads it: its settings, its figures, its storeys.</summary>
    public static JsonObject ToJson(Summary s, IModelView m)
    {
        var book = DraftingResources.Book(m);
        var st = s.Settings;
        return new JsonObject
        {
            ["settings"] = new JsonObject
            {
                ["switches"] = new JsonObject(Switches.Select(x => KeyValuePair.Create(x.Key, (JsonNode?)st[x.Key]))),
                ["footprintFrom"] = st.FootprintFrom, ["reference"] = st.Reference, ["referenceDoor"] = st.ReferenceDoor, ["heightTo"] = st.HeightTo,
                ["notUsable"] = new JsonArray(st.NotUsable.Select(x => (JsonNode)x).ToArray()),
                ["site"] = st.Site is { } site ? new JsonObject { ["area"] = site.Area, ["parcel"] = site.Parcel } : null,
            },
            ["switches"] = new JsonArray(Switches.Select(x => (JsonNode)new JsonObject { ["key"] = x.Key, ["label"] = x.Label, ["default"] = x.Default }).ToArray()),
            ["figures"] = new JsonArray(s.Figures.Select(f => (JsonNode)new JsonObject
            {
                ["key"] = f.Key, ["label"] = f.Label, ["unit"] = f.Unit, ["mark"] = UnitMark(f.Unit, book), ["text"] = Text(f, book),
                ["value"] = f.Value is { } v ? Math.Round(v, 6) : null, ["measured"] = f.Measured is { } ms ? Math.Round(ms, 6) : null,
                ["typed"] = f.IsTyped, ["canType"] = f.CanType, ["how"] = f.How,
                ["out"] = f.Out is { } fo ? new JsonArray(fo.Select(x => (JsonNode)x).ToArray()) : null, ["in"] = f.In is { } fi ? new JsonArray(fi.Select(x => (JsonNode)x).ToArray()) : null,
            }).ToArray()),
            ["storeys"] = new JsonArray(s.Storeys.Select(r => (JsonNode)new JsonObject
            {
                ["id"] = r.Storey.Id, ["name"] = r.Storey.Name, ["elevation"] = Math.Round(r.Elevation, 4), ["height"] = Math.Round(r.Height, 4),
                ["below"] = r.Below, ["attic"] = r.Attic, ["garage"] = r.Garage, ["gross"] = Math.Round(r.Gross, 4), ["counted"] = r.Counted, ["usable"] = Math.Round(r.Usable, 4),
            }).ToArray()),
            ["doors"] = new JsonArray(EntranceDoors(m, s).Select(d => (JsonNode)new JsonObject { ["id"] = d.Id, ["name"] = d.Name }).ToArray()),
            ["parcels"] = new JsonArray(AreaPlans.Parcels(m).Select(p => (JsonNode)new JsonObject { ["id"] = p.Terrain.Id, ["name"] = p.Terrain.Name, ["area"] = Math.Round(p.Area, 4) }).ToArray()),
        };
    }

    /// <summary>The doors the reference may be the foot of: those of the lowest storey above ground, and the one picked wherever it is.</summary>
    static List<Entity> EntranceDoors(IModelView m, Summary s)
    {
        var ground = s.Storeys.FirstOrDefault(r => !r.Below)?.Storey.Id;
        return m.OfClass(IfcClass.Door).Where(d => d.Id == s.Settings.ReferenceDoor || ground != null && (Spatial.StoreyOf(m, d.Id) ?? HostStorey(m, d))?.Id == ground)
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The figures as IFC writes them on the IfcBuilding (Lapin_BuildingSummary): each one that has a value, in its measure; the typed ones named.</summary>
    public static List<IfcZoneValue> IfcValues(Summary s)
    {
        var names = new Dictionary<string, (string Name, string Measure)>
        {
            ["footprint"] = ("Footprint", "IFCAREAMEASURE"), ["footprintProjection"] = ("FootprintProjection", "IFCAREAMEASURE"), ["footprintScheme"] = ("FootprintAreaSchemes", "IFCAREAMEASURE"),
            ["grossArea"] = ("GrossFloorArea", "IFCAREAMEASURE"), ["usableArea"] = ("UsableFloorArea", "IFCAREAMEASURE"), ["outdoorArea"] = ("OutdoorArea", "IFCAREAMEASURE"),
            ["terraceArea"] = ("TerraceArea", "IFCAREAMEASURE"), ["balconyArea"] = ("BalconyArea", "IFCAREAMEASURE"), ["loggiaArea"] = ("LoggiaArea", "IFCAREAMEASURE"), ["porchArea"] = ("PorchArea", "IFCAREAMEASURE"),
            ["volume"] = ("GrossVolume", "IFCVOLUMEMEASURE"), ["referenceLevel"] = ("ReferenceGroundLevel", "IFCLENGTHMEASURE"), ["height"] = ("Height", "IFCLENGTHMEASURE"),
            ["ridgeHeight"] = ("RidgeHeight", "IFCLENGTHMEASURE"), ["corniceHeight"] = ("CorniceHeight", "IFCLENGTHMEASURE"), ["parapetHeight"] = ("ParapetHeight", "IFCLENGTHMEASURE"),
            ["storeysAbove"] = ("StoreysAboveGround", "IFCCOUNTMEASURE"), ["storeysBelow"] = ("StoreysBelowGround", "IFCCOUNTMEASURE"),
            ["roofPitchMin"] = ("RoofPitchMin", "IFCPLANEANGLEMEASURE"), ["roofPitchMax"] = ("RoofPitchMax", "IFCPLANEANGLEMEASURE"),
            ["siteArea"] = ("SiteArea", "IFCAREAMEASURE"), ["coverage"] = ("CoverageRatio", "IFCRATIOMEASURE"),
        };
        var o = new List<IfcZoneValue>();
        foreach (var f in s.Figures)
            if (f.Value is { } v && names.TryGetValue(f.Key, out var n))
                // The file's plane angles are in radians.
                o.Add(new(n.Name, n.Measure == "IFCPLANEANGLEMEASURE" ? v * Math.PI / 180 : v, null, n.Measure));
        o.Add(new("HeightTo", null, s.Settings.HeightTo, "IFCLABEL"));
        if (s.Figures.Where(f => f.IsTyped).Select(f => names.TryGetValue(f.Key, out var n) ? n.Name : f.Key).ToList() is { Count: > 0 } typed)
            o.Add(new("Typed", null, string.Join(", ", typed), "IFCLABEL"));
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Service<IScheduleSource>(new BuildingSummarySchedule());
        r.Service<IIfcBuildingValues>(new BuildingSummaryIfc());

        // The summary's settings and typed figures ({switches?, footprintFrom?, reference?, referenceDoor?, heightTo?, notUsable?, site?, overrides?}): one undo step.
        r.Command("updateBuildingSummary", "Building summary", (ctx, a) => { Update(ctx, a); return null; });

        r.Query("buildingSummary", (q, a) => ToJson(Evaluate(q.Model, q.Services, q.Geometry), q.Model));
    }
}

/// <summary>
/// The Building summary schedule (decision 5011): the summary's figures a row each (its value, unit, how it was measured, typed or
/// not), the gross floor area storey by storey after its total. A value typed in the Value column is typed over the figure;
/// emptied, the measured one is back.
/// </summary>
public sealed class BuildingSummarySchedule : IScheduleSource
{
    public const string KindId = "buildingSummary";
    public string Kind => KindId;
    public string Label => "Building summary";

    public ScheduleGrid Grid(IQueryContext q) => Table(q);

    public static ScheduleGrid Table(IQueryContext q)
    {
        var m = q.Model;
        var book = DraftingResources.Book(m);
        var s = BuildingSummary.Evaluate(m, q.Services, q.Geometry);
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var f in s.Figures)
        {
            rows.Add([f.Label, BuildingSummary.Text(f, book), BuildingSummary.UnitMark(f.Unit, book), f.HowText, f.IsTyped ? "typed" : ""]);
            keys.Add(f.CanType ? f.Key : null);
            if (f.Key != "grossArea") continue;
            foreach (var r in s.Storeys)
            {
                var note = r.Counted ? r.Below ? "below ground" : r.Attic ? "attic" : "" : r.Garage ? "underground garage, left out" : r.Below ? "basement, left out" : "attic, left out";
                rows.Add(["  " + r.Storey.Name, AreaRounding.Text(r.Gross, book.AreaRounding, ProjectQuantities.AreaUnit(book), withUnit: false), BuildingSummary.UnitMark("m2", book), note, ""]);
                keys.Add(null);
            }
        }
        return new ScheduleGrid("Building summary", ["Figure", "Value", "Unit", "How it is measured", "Typed"], rows, keys);
    }

    /// <summary>A value typed in the Value column types the figure over (empty: measured again), one undo step.</summary>
    public bool Write(ICommandContext ctx, string key, string column, string? text)
    {
        if (column != "Value" || !BuildingSummary.Known(key)) return false;
        var t = text?.Trim().Replace(',', '.') ?? "";
        JsonNode? value = t.Length == 0 ? null
            : double.TryParse(t.TrimEnd('°', '%').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? BuildingSummary.CheckTyped(key, v)
            : throw new CommandException("Type a number, or leave it empty for the measured value.");
        BuildingSummary.Update(ctx, new JsonObject { ["overrides"] = new JsonObject { [key] = value } });
        return true;
    }
}

/// <summary>The summary on the IfcBuilding: <c>Lapin_BuildingSummary</c> (never a <c>Pset_</c> name).</summary>
sealed class BuildingSummaryIfc : IIfcBuildingValues
{
    public const string SetName = "Lapin_BuildingSummary";

    public IEnumerable<IfcBuildingSet> Sets(IModelView m, IServices services, Func<string, ElementGeometry?> geometry)
    {
        // Nothing to say of a project with no storey that has walls or rooms.
        var s = BuildingSummary.Evaluate(m, services, geometry);
        if (s.Storeys.Count == 0) yield break;
        yield return new IfcBuildingSet(SetName, BuildingSummary.IfcValues(s));
    }
}
