using System.Text.Json.Nodes;
using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The face a scheme measures each role of wall to (docs/plan-area-plans.md, stage 3, R1): <c>outside</c>, <c>centre</c>,
/// <c>inside</c> or <c>ignore</c> (the wall is taken out before the outline is looked for, so it closes nothing and joins
/// nothing). The wall holds the fact (its role), the scheme the rule.
/// </summary>
public sealed record AreaFaces(string External, string Party, string Internal, string Site)
{
    /// <summary>Façades to the outside face, party or boundary walls to the centreline, interior and site walls ignored.</summary>
    public static readonly AreaFaces Default = new("outside", "centre", "ignore", "ignore");

    public string For(string role) => role switch { "party" => Party, "internal" => Internal, "site" => Site, _ => External };
}

/// <summary>
/// Area plans, stage 3, R1 (forum topic 385 post 6, Leo9idas): walls measured by their role. A wall's role (<see cref="RoleKey"/>
/// on the wall or its type: external, internal, party, site; absent or <c>auto</c>: worked out on every ask, never stored), the
/// scheme's faces per role (<see cref="AreaFaces"/>), and an area whose face is <c>scheme</c> found along each wall's own face.
/// A wall set to <c>site</c> on the wall or its type is left out of every area's outline search, whatever its face.
/// </summary>
public static partial class AreaPlans
{
    public const string RoleKey = "areaRole";
    public static readonly string[] Roles = ["auto", "external", "internal", "party", "site"];
    public static readonly string[] RoleFaces = ["outside", "centre", "inside", "ignore"];
    /// <summary>An area's face that follows the scheme's faces per role of wall.</summary>
    public const string SchemeFace = "scheme";

    static string? RoleValue(Entity? e) => e?.Str(RoleKey) is { } r && r != "auto" && Roles.Contains(r) ? r : null;

    /// <summary>The role set on the wall, else on its type; null: automatic.</summary>
    public static string? OwnRole(IModelView m, Entity wall) => RoleValue(wall) ?? RoleValue(Types.Of(m, wall));

    /// <summary>Whether the wall or its type says IsExternal (a parameter of the user's, or the set its file gave it).</summary>
    static bool? SaysExternal(IModelView m, Entity wall)
    {
        static bool? Flag(JsonNode? v) => v switch
        {
            JsonValue b when b.TryGetValue<bool>(out var x) => x,
            JsonValue s when s.TryGetValue<string>(out var t) && bool.TryParse(t, out var y) => y,
            _ => null,
        };
        static bool? In(Entity? e)
        {
            if (e == null) return null;
            if (e.Attrs["params"] is JsonArray ps)
                foreach (var p in ps.OfType<JsonObject>())
                    if (string.Equals((string?)p["name"], "IsExternal", StringComparison.OrdinalIgnoreCase) && Flag(p["value"]) is { } f) return f;
            if (e.Attrs["properties"] is JsonObject sets)
                foreach (var (_, set) in sets)
                    if (set is JsonObject o && Flag(o["IsExternal"]) is { } f) return f;
            return null;
        }
        return In(wall) ?? In(Types.Of(m, wall));
    }

    static bool SiteByType(IModelView m, Entity wall) =>
        (wall.PredefinedType ?? Types.Of(m, wall)?.PredefinedType) is "RETAININGWALL" or "PARAPET";

    static readonly RevisionCache<HashSet<string>> OpenCache = new();

    /// <summary>
    /// The walls of a storey with open ground on both sides (a fence, a garden wall): neither side is in a space closed by
    /// walls. Worked out once per model revision and storey.
    /// </summary>
    static HashSet<string> Freestanding(IModelView m, IServices services, Entity storey) => OpenCache.Get(storey, m, t =>
    {
        var set = new HashSet<string>();
        if (RoomBounds.Of(t, services, storey.Id) is not { } free || services.Get<IPathElements>() is not { } paths) return set;
        foreach (var cls in Bounding)
            foreach (var e in t.OfClass(cls))
            {
                if (Spatial.StoreyOf(t, e.Id)?.Id != storey.Id || paths.FrameOf(e, t) is not { } f || (f.End - f.Start).Length < 1e-6) continue;
                var dir = (f.End - f.Start).Normalized();
                var mid = (f.Start + f.End) * 0.5;
                var (a, b) = (mid + dir.Perp * (f.YMax + 0.02), mid + dir.Perp * (f.YMin - 0.02));
                if (!free.InMaterial(a) && !free.InMaterial(b) && free.Around(a) == null && free.Around(b) == null) set.Add(e.Id);
            }
        return set;
    });

    /// <summary>The parcels' outlines, each closed.</summary>
    static List<IReadOnlyList<Vec2>> ParcelLoops(IModelView m) =>
        m.OfClass(IfcClass.GeographicElement).Where(e => e.PredefinedType == "TERRAIN").Select(e => (IReadOnlyList<Vec2>)ArcOutline.CornersOf(e, "parcel")).Where(l => l.Count >= 3).ToList();

    /// <summary>Whether a straight wall lies along a parcel's edge: parallel to it, its axis within its thickness (and 5 cm) of it, its middle over it.</summary>
    static bool AlongParcel(JoinWall f, List<IReadOnlyList<Vec2>> parcels)
    {
        var d = f.End - f.Start;
        if (d.Length < 1e-6) return false;
        var dir = d.Normalized();
        var mid = (f.Start + f.End) * 0.5;
        var reach = Math.Abs(f.Thickness) + 0.05;
        foreach (var loop in parcels)
            for (var i = 0; i < loop.Count; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                var e = b - a;
                if (e.Length < 1e-6) continue;
                var ed = e.Normalized();
                if (Math.Abs(dir.X * ed.Y - dir.Y * ed.X) > 0.05) continue;
                var t = Vec2.Dot(mid - a, ed);
                if (t < -1e-6 || t > e.Length + 1e-6) continue;
                if (Math.Abs((a + ed * t - mid).Length) <= reach) return true;
            }
        return false;
    }

    /// <summary>
    /// The role a wall's place gives it, before the envelope of an area is known: <c>external</c> when it or its type says
    /// IsExternal, <c>site</c> for a retaining wall or parapet or one with open ground on both sides, <c>party</c> along a
    /// parcel's edge; null otherwise (external on an envelope, internal inside it).
    /// </summary>
    static string? PlaceRole(IModelView m, IServices services, Entity wall, Entity storey, List<IReadOnlyList<Vec2>> parcels)
    {
        if (SaysExternal(m, wall) == true) return "external";
        if (SiteByType(m, wall) || Freestanding(m, services, storey).Contains(wall.Id)) return "site";
        if (parcels.Count > 0 && services.Get<IPathElements>()?.FrameOf(wall, m) is { } f && AlongParcel(f, parcels)) return "party";
        return null;
    }

    /// <summary>
    /// A wall's role as its properties show it: its own or its type's, else worked out now (<see cref="PlaceRole"/>, else
    /// external when it reaches the outer edge of its storey's walls, internal otherwise). Never stored.
    /// </summary>
    public static (string Role, bool Derived, string? TypeRole) RoleOf(IModelView m, IServices services, Entity wall)
    {
        var typeRole = RoleValue(Types.Of(m, wall));
        if (RoleValue(wall) is { } own) return (own, false, typeRole);
        if (typeRole != null) return (typeRole, false, typeRole);
        if (Spatial.StoreyOf(m, wall.Id) is not { } storey) return ("internal", true, null);
        if (PlaceRole(m, services, wall, storey, ParcelLoops(m)) is { } placed) return (placed, true, null);
        var z = storey.Num("elevation") + RoomBounds.Height;
        if (Footprint(wall, m, services, z) is { Count: >= 3 } print && RoomBounds.Of(m, services, storey.Id) is { } free)
        {
            var outers = free.Loops.Where(l => Polygon2.SignedArea(l) < 0).ToList();
            if (print.Any(c => outers.Any(o => DistanceTo(o, c) < 0.005))) return ("external", true, null);
        }
        return ("internal", true, null);
    }

    /// <summary>Whether any wall of the storey is set to the site role (it is then left out of every area's search).</summary>
    static bool AnySiteWall(IModelView m, IEnumerable<Entity> walls) => walls.Any(w => OwnRole(m, w) == "site");

    /// <summary>
    /// The outline round <paramref name="seed"/> along each wall's own face (face <c>scheme</c>): the walls whose role the
    /// scheme ignores are taken out first (so a fence between two buildings joins nothing); the outer walls round the point
    /// are those reaching the outer edge of what is left; each is measured to the face its role maps to: a band from that
    /// line outwards, run on past its ends by its thickness so the bands close at the corners, and the area is the free
    /// space round the point among the bands. A wall that is not straight counts whole (its inside face), unless every outer
    /// wall is measured to its outside face, when the outer edge itself is the outline.
    /// </summary>
    static (IReadOnlyList<Vec2>? Outline, string? Problem) ByRoles(IModelView m, IServices services, Entity storey, Vec2 seed, AreaFaces faces,
        List<(Entity Element, IReadOnlyList<Vec2> Print)> prints, bool named)
    {
        var parcels = ParcelLoops(m);
        var placed = prints.ToDictionary(p => p.Element.Id, p => OwnRole(m, p.Element) ?? PlaceRole(m, services, p.Element, storey, parcels));
        var kept = prints.Where(p => placed[p.Element.Id] is not { } role || faces.For(role) != "ignore").ToList();
        if (kept.Count == 0) return (null, "Every wall round that point is ignored by the scheme's faces: check the walls' roles.");
        var all = FreeSpace.Of(kept.Select(p => (IReadOnlyList<IReadOnlyList<Vec2>>)[p.Print]));
        var outer = all.Loops.Where(l => Polygon2.SignedArea(l) < 0 && Polygon2.Contains(l, seed)).MinBy(l => Math.Abs(Polygon2.SignedArea(l)));
        if (outer == null) return (null, "No walls close round that point once the walls the scheme ignores are left out: click inside the building, or draw the area.");
        var envelope = named ? kept : kept.Where(p => p.Print.Any(c => DistanceTo(outer, c) < 0.005)).ToList();
        string FaceOf(Entity e) => faces.For(placed[e.Id] ?? "external") is var f && f != "ignore" ? f : "outside";
        var measured = envelope.Select(p => (p.Element, p.Print, Face: FaceOf(p.Element))).ToList();
        if (!named && measured.All(x => x.Face == "outside")) return (Polygon2.EnsureCcw(outer).ToList(), null);
        var inner = FreeSpace.Of(envelope.Select(p => (IReadOnlyList<IReadOnlyList<Vec2>>)[p.Print]));
        if (inner.InMaterial(seed)) return (null, "That point is inside a wall: click inside the building.");
        if (inner.Around(seed) is not { } inside) return (null, "The outer walls do not close round that point: close them, or draw the area.");
        if (measured.All(x => x.Face == "inside")) return (Polygon2.EnsureCcw(inside.Outer).ToList(), null);
        var paths = services.Get<IPathElements>();
        var bands = new List<IReadOnlyList<IReadOnlyList<Vec2>>>();
        foreach (var (e, print, face) in measured)
        {
            if (paths?.FrameOf(e, m) is not { } f || print.Count != 4 || (f.End - f.Start).Length < 1e-9) { bands.Add([print]); continue; }
            var dir = (f.End - f.Start).Normalized();
            var mid = (f.Start + f.End) * 0.5;
            var leftIn = Polygon2.Contains(inside.Outer, mid + dir.Perp * (f.YMax + 0.01));
            var rightIn = Polygon2.Contains(inside.Outer, mid + dir.Perp * (f.YMin - 0.01));
            if (leftIn == rightIn) { bands.Add([print]); continue; }
            var (p0, p1, p2, p3) = (print[0], print[1], print[2], print[3]);
            // The outer face and the inner one: the inside to the left, the right face (p0–p1) is the outer; else the left (p3–p2).
            var (o0, o1, i0, i1) = leftIn ? (p0, p1, p3, p2) : (p3, p2, p0, p1);
            var k = face switch { "centre" => 0.5, "inside" => 1.0, _ => 0.0 };
            var (a, b) = (o0 + (i0 - o0) * k, o1 + (i1 - o1) * k);
            var run = dir * Math.Abs(f.Thickness);
            var (out0, out1) = (o0 - i0, o1 - i1);
            bands.Add([[a - run, b + run, o1 + out1 + run, o0 + out0 - run]]);
        }
        var along = FreeSpace.Of(bands);
        if (along.InMaterial(seed) || along.Around(seed) is not { } region) return (null, "The walls' faces do not close round that point: draw the area.");
        return (Polygon2.EnsureCcw(region.Outer).ToList(), null);
    }
}
