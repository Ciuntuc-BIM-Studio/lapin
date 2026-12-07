using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.ProfileLibraries;

namespace Lapin.Architecture;

/// <summary>
/// What a curtain system type holds beside the curtain wall's spec (docs/plan-curtain-systems.md): its <see cref="Use"/> (what it is
/// in IFC: <c>glazing</c> a roof, <c>shading</c> and <c>pergola</c> a shading device, <c>screen</c> a curtain wall), how its members
/// meet (<see cref="Join"/>: <c>butt</c> as a curtain wall's, flush; <c>stacked</c> as a pergola's, the members along the slope under
/// those across it), which directions carry members (<see cref="Grid"/>: <c>both</c>, <c>u</c> only, <c>v</c> only), the infill
/// (<c>glass</c>, <c>opaque</c>, <c>empty</c>), the louvre turn of the members across the slope (degrees about their own axis) and
/// the posts (a square section at the boundary's corners, down to the storey's floor).
/// </summary>
public sealed record CurtainSystemSettings(string Use = "glazing", string Join = "butt", string Grid = "both", string Panel = "glass", double Louvre = 0, double? Posts = null)
{
    public static readonly string[] Uses = ["glazing", "shading", "pergola", "screen"], Joins = ["butt", "stacked"], Grids = ["both", "u", "v"], Panels = ["glass", "opaque", "empty"];

    public static CurtainSystemSettings From(JsonNode? n)
    {
        var d = new CurtainSystemSettings();
        if (n is not JsonObject o) return d;
        static string Pick(JsonNode? x, string[] from, string f) => (string?)x is { } s && from.Contains(s) ? s : f;
        var posts = o["posts"] is JsonObject po && Json.Number(po["size"]) is > 0 and var size ? size : (double?)null;
        return new CurtainSystemSettings(Pick(o["use"], Uses, d.Use), Pick(o["join"], Joins, d.Join), Pick(o["grid"], Grids, d.Grid), Pick(o["panel"], Panels, d.Panel),
            Json.Number(o["louvre"]) is { } l && double.IsFinite(l) ? Math.Clamp(l, -90, 90) : 0, posts);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["use"] = Use, ["join"] = Join, ["grid"] = Grid, ["panel"] = Panel };
        if (Math.Abs(Louvre) > 1e-9) o["louvre"] = Math.Round(Louvre, 6);
        if (Posts is { } p) o["posts"] = new JsonObject { ["size"] = p };
        return o;
    }

    public string? Problem() => Posts is { } p && (p < 0.02 || p > 1) ? "A post is 20 mm to 1 m across." : null;
}

/// <summary>
/// A curtain system's plane (docs/plan-curtain-systems.md): through its reference edge at its base height, rising away from it at its
/// pitch. <see cref="U"/> runs along the reference edge, <see cref="V"/> up the slope, <see cref="N"/> out of the plane (upwards); a
/// plan point is (u, v) in it by true lengths, so the grid divides the glass as it is cut.
/// </summary>
public sealed record CurtainPlane(Vec2 A, Vec2 Along, Vec2 In, double Z, double Pitch)
{
    double Cos => Math.Cos(Pitch * Math.PI / 180);
    double Tan => Math.Tan(Pitch * Math.PI / 180);
    public Vec3 U => new(Along.X, Along.Y, 0);
    public Vec3 V => new(In.X * Cos, In.Y * Cos, Math.Sin(Pitch * Math.PI / 180));
    public Vec3 N => Vec3.Cross(U, V);

    /// <summary>A plan point in the plane's terms.</summary>
    public Vec2 ToPlane(Vec2 q) => new(Vec2.Dot(q - A, Along), Vec2.Dot(q - A, In) / Cos);

    /// <summary>The point (u, v) of the plane moved <paramref name="n"/> out of it.</summary>
    public Vec3 At(double u, double v, double n = 0) => new Vec3(A.X, A.Y, Z) + U * u + V * v + N * n;

    /// <summary>The plane's height over a plan point.</summary>
    public double ZAt(Vec2 q) => Z + Vec2.Dot(q - A, In) * Tan;

    /// <summary>How much higher than a plane's thickness measured square to it the same thickness stands upright.</summary>
    public double Upright(double across) => across / Cos;
}

/// <summary>One member, panel, boundary member or post of a curtain system laid out, in its plane's terms (posts in plan).</summary>
/// <remarks>
/// A member runs from <see cref="From"/> to <see cref="To"/> (u, v), its section <see cref="Section"/> turned by <see cref="Place"/>,
/// its centre <see cref="Offset"/> out of the plane. A panel or a boundary member is its <see cref="Outline"/> (u, v), as thick as
/// <see cref="Depth"/>, its middle at <see cref="Offset"/>. A post is its square <see cref="Outline"/> in plan, up from the floor to <see cref="Top"/>. A panel's <see cref="Infill"/>: glass or opaque.
/// </remarks>
public sealed record CurtainSystemPiece(string Role, string Key, Vec2 From = default, Vec2 To = default, CurtainSection Section = default, MemberPlace? Place = null,
    IReadOnlyList<Vec2>? Outline = null, double Depth = 0, double Offset = 0, double Top = 0, string? Infill = null)
{
    public double Length => (To - From).Length;
}

/// <summary>A curtain system laid out: its grid lines (u, v in the plane), their labels, its pieces, the boundary in the plane.</summary>
public sealed record CurtainSystemLayout(IReadOnlyList<double> U, IReadOnlyList<double> V, IReadOnlyList<string> ULabels, IReadOnlyList<string> VLabels,
    IReadOnlyList<CurtainSystemPiece> Pieces, IReadOnlyList<Vec2> Ring, IReadOnlyList<string> Problems);

/// <summary>
/// Curtain systems (forum topics 345 and 332, docs/plan-curtain-systems.md): a curtain grid on a horizontal or sloped plane, drawn as
/// an outline in plan. Its plane passes through the reference edge at the base height and rises away from it at the pitch (0 flat);
/// the same grid engine as curtain walls (<see cref="CurtainWalls.Axis"/>: rules, divisions, labels) divides it in two directions
/// measured in the plane, members (mullions up the slope, transoms across it, boundary members along the outline) and panels
/// (glass, opaque or open) clipped to the outline. Its type says its use, which IFC class it is written as: a glazed roof or a
/// skylight an IfcRoof, a louvre canopy or a pergola an IfcShadingDevice, a sloped screen an IfcCurtainWall; its parts an IfcMember,
/// IfcBeam, IfcPlate or IfcColumn each, aggregated, with GlobalIds from the system's id and their keys.
/// </summary>
public static class CurtainSystems
{
    public const string Class = "LapinCurtainSystem";
    public const string TypeClass = "LapinCurtainSystemType";
    public const string CellsKey = "cells";
    const double MinCell = 0.02;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Curtain system",
        [
            new("baseHeight", "Base height", "length"),
            new("pitch", "Pitch", "angle", Min: 0, Max: 80),
            new("refEdge", "Reference edge", "number", Min: 0),
        ], "#9cc3e6"));
        r.Class(new(TypeClass, "Curtain system type", [], "#9cc3e6", Kind: "type"));
        r.Geometry(Class, (e, m, _) => Geometry(e, m));
        r.Quantities(Class, (e, g, m) => Quantities(e, g, m));
        r.Service<IIfcExportKind>(new ExportKind());
        r.Catalog("curtainSystemPresets", new JsonArray(Presets.Select(p => (JsonNode)new JsonObject
        {
            ["id"] = p.Id, ["name"] = p.Name, ["spec"] = p.Spec.ToJson(), ["system"] = p.System.ToJson(), ["pitch"] = p.Pitch,
        }).ToArray()));

        // {storeyId, points: [[x, y], …] (the outline in plan, three corners at least), refEdge? (the edge the plane rises from, 0),
        // baseHeight? (over the storey, at the reference edge; 3 m), pitch? (degrees, 0 flat), typeId?}.
        r.Command("addCurtainSystem", "Curtain system", (ctx, a) =>
        {
            var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
            var type = (string?)a["typeId"] is { } tid ? Spatial.Require(ctx.Model, tid, TypeClass) : EnsureType(ctx);
            var pts = Outline(a["points"]);
            var attrs = new JsonObject
            {
                ["contour"] = Pairs(pts),
                ["refEdge"] = (int)Math.Clamp(Json.Number(a["refEdge"]) ?? 0, 0, pts.Count - 1),
                ["baseHeight"] = Json.Number(a["baseHeight"]) ?? 3,
                ["pitch"] = Json.Number(a["pitch"]) ?? 0,
            };
            var e = new Entity(ctx.NewId(), Class, type.Name, attrs, null);
            Check(ctx.Model, e, type);
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // {id, points?, refEdge?, baseHeight?, pitch?}: the outline (its grips send arcs too, which a curtain system does not take: its
        // edges are straight), the reference edge, the base height and the pitch.
        r.Command("updateCurtainSystem", "Change curtain system", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var attrs = e.CloneAttrs();
            if (a["points"] != null) attrs["contour"] = Pairs(Outline(a["points"]));
            var n = ((JsonArray)attrs["contour"]!).Count;
            if (Json.Number(a["refEdge"]) is { } re) attrs["refEdge"] = (int)Math.Clamp(re, 0, n - 1);
            else if ((int)(Json.Number(attrs["refEdge"]) ?? 0) >= n) attrs["refEdge"] = 0;
            if (Json.Number(a["baseHeight"]) is { } bh) attrs["baseHeight"] = bh;
            if (Json.Number(a["pitch"]) is { } p) attrs["pitch"] = p;
            var next = e.With(attrs: attrs);
            Check(ctx.Model, next, ctx.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType));
            ctx.Replace(next);
            return null;
        });

        // {name?, spec?, system?, preset?}: a new curtain system type, from a preset (Presets: indicative) or the spec and settings given.
        r.Command("createCurtainSystemType", "New curtain system type", (ctx, a) =>
        {
            var preset = (string?)a["preset"] is { } pid ? Presets.FirstOrDefault(p => p.Id == pid) ?? throw new CommandException($"No curtain system preset „{pid}”.") : null;
            var spec = a["spec"] != null ? Checked(a["spec"]) : preset?.Spec ?? CurtainSpec.Default;
            var system = a["system"] != null ? CurtainSystemSettings.From(a["system"]) : preset?.System ?? new CurtainSystemSettings();
            if (system.Problem() is { } sp) throw new CommandException(sp);
            if (preset != null || a["spec"] == null) spec = WithMaterials(ctx, spec, system);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : preset?.Name ?? $"Curtain system {Numbering.Next(ctx.Model.OfClass(TypeClass))}";
            var type = new Entity(ctx.NewId(), TypeClass, name, new JsonObject { ["spec"] = spec.ToJson(), ["system"] = system.ToJson() }, null);
            ctx.Add(type);
            return new JsonObject { ["id"] = type.Id };
        });

        r.Command("updateCurtainSystemType", "Change curtain system type", (ctx, a) =>
        {
            var type = Spatial.Require(ctx.Model, (string?)a["id"], TypeClass);
            var attrs = type.CloneAttrs();
            if (a["spec"] != null) attrs["spec"] = Checked(a["spec"]).ToJson();
            if (a["system"] != null)
            {
                var s = CurtainSystemSettings.From(a["system"]);
                if (s.Problem() is { } sp) throw new CommandException(sp);
                attrs["system"] = s.ToJson();
            }
            var next = type.With(name: ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null, attrs: attrs);
            foreach (var e in ctx.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(x => x.Class == Class)) Check(ctx.Model, e, next);
            ctx.Replace(next);
            return null;
        });

        r.Command("setCurtainSystemType", "Change type", (ctx, a) =>
        {
            var type = Spatial.Require(ctx.Model, (string?)a["typeId"], TypeClass);
            foreach (var id in Args.Ids(a))
            {
                var e = Spatial.Require(ctx.Model, id, Class);
                Check(ctx.Model, e, type);
                var named = e.Name == ctx.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Name;
                ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
                if (named) ctx.Replace(e.With(name: type.Name));
            }
            return null;
        });

        // {id, keys: ["panel:1:2", …], kind: glass | opaque | empty | null}: chosen cells' infill, by their stable keys; null: the type's.
        r.Command("setCurtainSystemPanels", "Curtain system panels", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (keys.Count == 0) throw new CommandException("Which panels?");
            var kind = (string?)a["kind"];
            if (kind != null && !CurtainSystemSettings.Panels.Contains(kind)) throw new CommandException("A panel is glass, opaque or empty.");
            var known = LayoutOf(ctx.Model, e)?.Pieces.Where(p => p.Role == "panel").Select(p => CellOf(p.Key)).ToHashSet() ?? [];
            if (keys.FirstOrDefault(k => !known.Contains(k)) is { } bad) throw new CommandException($"The curtain system has no panel „{bad}”.");
            var attrs = e.CloneAttrs();
            var cells = attrs[CellsKey] as JsonObject ?? new JsonObject();
            attrs.Remove(CellsKey);
            foreach (var k in keys) { cells.Remove(k); if (kind != null) cells[k] = kind; }
            if (cells.Count > 0) attrs[CellsKey] = cells;
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });

        // The configurator's preview (the engine's, as the element's): a length × width rectangle at the pitch, its pieces in plan.
        r.Query("curtainSystemPreview", (q, a) =>
        {
            var spec = CurtainSpec.From(a["spec"]);
            if (spec.Problem() is { } problem) return new JsonObject { ["problem"] = problem };
            var system = CurtainSystemSettings.From(a["system"]);
            var (length, width) = (Math.Max(0.2, Json.Number(a["length"]) ?? 4), Math.Max(0.2, Json.Number(a["width"]) ?? 3));
            var pitch = Math.Clamp(Json.Number(a["pitch"]) ?? 0, 0, 80);
            var ring = new List<Vec2> { new(0, 0), new(length, 0), new(length, width), new(0, width) };
            var plane = PlaneOf(ring, 0, 0, pitch);
            var l = Lay(spec, system, plane, ring, null);
            return new JsonObject
            {
                ["problem"] = l.Problems.FirstOrDefault(),
                ["pieces"] = new JsonArray(l.Pieces.Select(p => (JsonNode)new JsonObject
                {
                    ["role"] = p.Role, ["key"] = p.Key,
                    ["points"] = new JsonArray(PlanOutline(plane, p).Select(v => (JsonNode)new JsonArray(Math.Round(v.X, 6), Math.Round(v.Y, 6))).ToArray()),
                }).ToArray()),
            };
        });
    }

    // ─── Presets (indicative: sizes to start from, never a manufacturer's) ─────────────────

    public sealed record Preset(string Id, string Name, CurtainSpec Spec, CurtainSystemSettings System, double Pitch);

    static CurtainSpec Spec(CurtainGrid u, CurtainGrid v, CurtainSection mullion, CurtainSection transom, bool edge, string panel = "glass", string frame = "#3f3f46") =>
        CurtainSpec.Default with { U = u, V = v, Mullion = mullion, Transom = transom, Edge = edge, PanelKind = panel == "opaque" ? "opaque" : "glass", FrameColor = frame,
            PanelThickness = Math.Min(CurtainSpec.Default.PanelThickness, Math.Max(mullion.Depth, transom.Depth)) };

    public static readonly IReadOnlyList<Preset> Presets =
    [
        new("skylight", "Glazed roof", Spec(new("max", Spacing: 1.5), new("max", Spacing: 1.5), new(0.06, 0.16), new(0.06, 0.12), true), new("glazing"), 15),
        new("canopy", "Glass canopy", Spec(new("max", Spacing: 1.2), new("count", 1), new(0.06, 0.16), new(0.06, 0.12), true), new("glazing", Grid: "u"), 5),
        new("pergola", "Timber pergola", Spec(new("max", Spacing: 4), new("spacing", Spacing: 0.45, Justify: "center"), new(0.08, 0.2), new(0.05, 0.15), false, frame: "#9a6b3f"),
            new("pergola", Join: "stacked", Panel: "empty", Posts: 0.12), 0),
        new("louvred", "Louvred pergola", Spec(new("max", Spacing: 4), new("spacing", Spacing: 0.16, Justify: "center"), new(0.1, 0.2), new(0.18, 0.03), false, frame: "#52525b"),
            new("pergola", Join: "stacked", Panel: "empty", Louvre: 45, Posts: 0.12), 0),
        new("brise", "Brise-soleil canopy", Spec(new("max", Spacing: 3), new("spacing", Spacing: 0.25, Justify: "center"), new(0.06, 0.12), new(0.2, 0.03), false, frame: "#a1a1aa"),
            new("shading", Join: "stacked", Panel: "empty", Louvre: 30), 0),
        new("slats", "Timber slatted screen", Spec(new("max", Spacing: 1.2), new("spacing", Spacing: 0.1, Justify: "center"), new(0.05, 0.1), new(0.07, 0.02), false, frame: "#9a6b3f"),
            new("screen", Join: "stacked", Panel: "empty"), 0),
    ];

    /// <summary>The project's first curtain system type, made (the glazed roof) when it has none.</summary>
    public static Entity EnsureType(IEdit edit)
    {
        if (edit.Model.OfClass(TypeClass).FirstOrDefault() is { } t) return t;
        var p = Presets[0];
        var type = new Entity(edit.NewId(), TypeClass, p.Name, new JsonObject { ["spec"] = WithMaterials(edit, p.Spec, p.System).ToJson(), ["system"] = p.System.ToJson() }, null);
        edit.Add(type);
        return type;
    }

    /// <summary>A spec's frame and glass as materials of their own (as curtain walls take theirs, report #76).</summary>
    static CurtainSpec WithMaterials(IEdit edit, CurtainSpec s, CurtainSystemSettings system) => s with
    {
        FrameMaterial = s.FrameMaterial ?? Openings.EnsureMaterial(edit, s.FrameColor == "#9a6b3f" ? "Pergola timber" : "Curtain wall frame", s.FrameColor,
            s.FrameColor == "#9a6b3f" ? null : new JsonObject { ["roughness"] = 0.3, ["metalness"] = 1 }),
        GlassMaterial = s.GlassMaterial ?? (system.Panel == "glass" ? Openings.EnsureMaterial(edit, "Glass", s.GlassColor, Openings.GlassLook()) : null),
    };

    static CurtainSpec Checked(JsonNode? n)
    {
        var spec = CurtainSpec.From(n);
        if (spec.Problem() is { } p) throw new CommandException(p);
        return spec;
    }

    static List<Vec2> Outline(JsonNode? n)
    {
        var pts = (n as JsonArray ?? throw new CommandException("A curtain system needs its outline: points [[x, y], …].")).Select(p => Args.TryPoint(p) ?? throw new CommandException("An outline is a list of [x, y] points.")).ToList();
        if (pts.Count > 3 && (pts[0] - pts[^1]).Length < 1e-6) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) throw new CommandException("A curtain system's outline has three corners at least.");
        if (Math.Abs(Polygon2.SignedArea(pts)) < 0.01) throw new CommandException("A curtain system's outline encloses no area.");
        return pts;
    }

    static JsonArray Pairs(IEnumerable<Vec2> pts) => new(pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9))).ToArray());

    /// <summary>Refuses a system its type cannot lay: a spec that does not stand, an outline too small for its boundary members, a pitch out of range.</summary>
    static void Check(IModelView m, Entity e, Entity? type)
    {
        var pitch = e.Num("pitch");
        if (!(pitch >= 0 && pitch <= 80)) throw new CommandException("A curtain system's pitch is 0° to 80°.");
        var spec = CurtainSpec.From(type?.Attrs["spec"]);
        if (spec.Problem() is { } p) throw new CommandException(p);
        var l = Lay(spec, CurtainSystemSettings.From(type?.Attrs["system"]), PlaneOf(m, e), Contour(e), null);
        if (l.Problems.Count > 0) throw new CommandException(l.Problems[0]);
    }

    // ─── The plane and the layout ───────────────────────────────────────────

    public static List<Vec2> Contour(Entity e) => Args.StoredPoints(e.Attrs["contour"]);

    /// <summary>A system's plane: through its reference edge at its base height over its storey, rising into the outline at its pitch.</summary>
    public static CurtainPlane PlaneOf(IModelView m, Entity e) => PlaneOf(Contour(e), (int)e.Num("refEdge"), Spatial.Base(m, e) + e.Num("baseHeight", 3), e.Num("pitch"));

    public static CurtainPlane PlaneOf(IReadOnlyList<Vec2> ring, int refEdge, double z, double pitch)
    {
        var n = ring.Count;
        var i = Math.Clamp(refEdge, 0, Math.Max(0, n - 1));
        var (a, b) = (ring[i], ring[(i + 1) % n]);
        var along = (b - a).Length > 1e-9 ? (b - a).Normalized() : new Vec2(1, 0);
        // Into the outline: the left of a counter-clockwise outline's edges, the right of a clockwise one's.
        var inward = Polygon2.SignedArea(ring) >= 0 ? along.Perp : -along.Perp;
        return new CurtainPlane(a, along, inward, z, Math.Clamp(pitch, 0, 80));
    }

    /// <summary>A system's layout as its geometry lays it (null: it has no type).</summary>
    public static CurtainSystemLayout? LayoutOf(IModelView m, Entity e)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        if (type == null) return null;
        return Lay(CurtainSpec.From(type.Attrs["spec"]), CurtainSystemSettings.From(type.Attrs["system"]), PlaneOf(m, e), Contour(e), e.Attrs[CellsKey] as JsonObject);
    }

    /// <summary>A panel's cell key (<c>panel:1:2</c>), without the stretch it is of when the outline cuts the cell in two (<c>panel:1:2/1</c>).</summary>
    public static string CellOf(string key) => key.Split('/')[0];

    /// <summary>
    /// The layout: the outline in the plane's terms; the grid in its box by the type's rules (labels as a curtain wall's: the edges 0
    /// and n + 1, a further division's lines by its id); the boundary members along the outline's edges, inside it, mitred
    /// (<c>edge:e</c>, by the outline's edge); members on the grid lines clipped to what the boundary members leave (<c>mullion:i</c>
    /// up the slope on line i, <c>transom:i:j</c> across between mullions when butted, <c>transom:j</c> whole when stacked; a second
    /// stretch of one line, where the outline is concave, <c>/1</c>); a panel in each cell clipped to it (<c>panel:i:j</c>), a cell under
    /// 20 mm across dropped; posts at the outline's corners when the type has them (<c>post:k</c>).
    /// </summary>
    public static CurtainSystemLayout Lay(CurtainSpec spec, CurtainSystemSettings s, CurtainPlane plane, IReadOnlyList<Vec2> contour, JsonObject? cells)
    {
        var problems = new List<string>();
        var ring = contour.Select(plane.ToPlane).ToList();
        var ccw = Polygon2.SignedArea(ring) >= 0;
        var (u0, u1, v0, v1) = (ring.Min(p => p.X), ring.Max(p => p.X), ring.Min(p => p.Y), ring.Max(p => p.Y));
        var stacked = s.Join == "stacked";
        var boundary = spec.Boundary ?? spec.Mullion;
        // Inside the boundary members (a counter-clockwise ring's outward is its right: inwards is a negative distance).
        var inner = spec.Edge ? Polygon2.Offset(ring, [ccw ? -boundary.Width : boundary.Width]) : [.. ring];
        if (spec.Edge && (Math.Sign(Polygon2.SignedArea(inner)) != Math.Sign(Polygon2.SignedArea(ring)) || Math.Abs(Polygon2.SignedArea(inner)) < 1e-3))
            return new([u0, u1], [v0, v1], ["0", "1"], ["0", "1"], [], ring, ["The outline is too small for its boundary members."]);
        var (alongU, alongV) = (s.Grid != "v", s.Grid != "u");
        // The grid lines in the box, the rule's, labelled as a curtain wall's are (the same engine, decisions 1175, 1253).
        var ua = alongU ? CurtainWalls.Axis("u", spec.U, u1 - u0, null, spec.Mullion.Width) : GridAxis.Plain([0, u1 - u0]);
        var va = alongV ? CurtainWalls.Axis("v", spec.V, v1 - v0, null, spec.Transom.Width) : GridAxis.Plain([0, v1 - v0]);
        var u = ua.At.Select(x => x + u0).ToList();
        var v = va.At.Select(x => x + v0).ToList();
        var (uL, vL) = (ua.Labels, va.Labels);
        problems.AddRange(ua.Waiting.Concat(va.Waiting));
        // Butted, a bay narrower than its members does not stand; stacked, blades may overlap as louvres do when closed.
        for (var i = 0; i + 1 < u.Count; i++) if (alongU && !stacked && u[i + 1] - u[i] < spec.Mullion.Width * 1.01) { problems.Add("The grid along leaves bays narrower than the mullions."); break; }
        for (var j = 0; j + 1 < v.Count; j++) if (alongV && !stacked && v[j + 1] - v[j] < spec.Transom.Width * 1.01) { problems.Add("The grid up the slope leaves bays narrower than the transoms."); break; }
        var rings = new[] { inner.ToArray() };
        var pieces = new List<CurtainSystemPiece>();
        // The layers across the plane: butted, every member's middle on it; stacked, the mullions under it and the transoms over it.
        var (mullionAt, transomAt) = stacked ? (-spec.Mullion.Depth / 2, spec.Transom.Depth / 2) : (0.0, 0.0);
        var louvre = Math.Abs(s.Louvre) > 1e-9 ? (spec.Transom.Place ?? new MemberPlace()) with { Rotate = ((s.Louvre + (spec.Transom.Place?.Rotate ?? 0)) % 360 + 360) % 360 } : spec.Transom.Place;

        // A line's stretches inside the boundary members' outline, from a to b (in the plane).
        List<(Vec2 A, Vec2 B)> Inside(Vec2 a, Vec2 b)
        {
            var spans = new List<(double, double)>();
            Polygon2.InsideIntervals(rings, a, b, 0, 1, spans);
            return [.. spans.Where(x => (x.Item2 - x.Item1) * (b - a).Length > 1e-3).Select(x => (a + (b - a) * x.Item1, a + (b - a) * x.Item2))];
        }
        static string K(string key, int k) => k == 0 ? key : $"{key}/{k}";

        // Mullions: on every inner line along (stacked: on the edge lines too, set in by half their width), up the slope.
        var mullions = new Dictionary<int, List<(double V0, double V1)>>();
        if (alongU)
            for (var i = 0; i < u.Count; i++)
            {
                var edgeLine = i == 0 || i == u.Count - 1;
                if (edgeLine && !stacked) continue;
                var x = edgeLine ? (i == 0 ? u[i] + spec.Mullion.Width / 2 : u[i] - spec.Mullion.Width / 2) : u[i];
                var section = CurtainWalls.MemberOf(spec, "mullion", uL[i]);
                var runs = Inside(new Vec2(x, v0 - 1), new Vec2(x, v1 + 1));
                mullions[i] = [.. runs.Select(r => (r.A.Y, r.B.Y))];
                for (var k = 0; k < runs.Count; k++)
                    pieces.Add(new("mullion", K($"mullion:{uL[i]}", k), runs[k].A, runs[k].B, section, section.Place, Offset: mullionAt + section.Offset));
            }
        // Whether a mullion stands at line i where level y crosses it (a transom butts against it there).
        bool MullionCrosses(int i, double y) => mullions.TryGetValue(i, out var runs) && runs.Any(r => y >= r.V0 - 1e-9 && y <= r.V1 + 1e-9);

        // Transoms: on every inner level up the slope (stacked: the edge levels too, set in), butted between mullions or whole.
        if (alongV)
            for (var j = 0; j < v.Count; j++)
            {
                var edgeLevel = j == 0 || j == v.Count - 1;
                if (edgeLevel && !stacked) continue;
                var y = edgeLevel ? (j == 0 ? v[j] + spec.Transom.Width / 2 : v[j] - spec.Transom.Width / 2) : v[j];
                var section = CurtainWalls.MemberOf(spec, "transom", vL[j]);
                if (stacked || !alongU)
                {
                    var runs = Inside(new Vec2(u0 - 1, y), new Vec2(u1 + 1, y));
                    for (var k = 0; k < runs.Count; k++)
                        pieces.Add(new("transom", K($"transom:{vL[j]}", k), runs[k].A, runs[k].B, section, louvre, Offset: transomAt + section.Offset));
                    continue;
                }
                for (var i = 0; i + 1 < u.Count; i++)
                {
                    var a = u[i] + (i > 0 && MullionCrosses(i, y) ? CurtainWalls.MemberOf(spec, "mullion", uL[i]).Width / 2 : 0);
                    var b = u[i + 1] - (i + 1 < u.Count - 1 && MullionCrosses(i + 1, y) ? CurtainWalls.MemberOf(spec, "mullion", uL[i + 1]).Width / 2 : 0);
                    if (i == 0) a = u0 - 1;
                    if (i + 1 == u.Count - 1) b = u1 + 1;
                    if (b - a < 1e-3) continue;
                    var runs = Inside(new Vec2(a, y), new Vec2(b, y));
                    for (var k = 0; k < runs.Count; k++)
                        pieces.Add(new("transom", K($"transom:{uL[i]}:{vL[j]}", k), runs[k].A, runs[k].B, section, louvre, Offset: section.Offset));
                }
            }

        // Panels: each cell between its members' faces (butted) or its grid lines (stacked: over the members), clipped to the outline inside the boundary members.
        var thickness = spec.PanelThickness;
        var panelAt = stacked ? (alongV ? spec.Transom.Depth : 0) + thickness / 2 : 0;
        for (var i = 0; i + 1 < u.Count; i++)
            for (var j = 0; j + 1 < v.Count; j++)
            {
                var key = $"panel:{uL[i]}:{vL[j]}";
                var kind = (string?)cells?[key] is { } own && CurtainSystemSettings.Panels.Contains(own) ? own : s.Panel;
                if (kind == "empty") continue;
                double Half(int line, bool along) => !along || stacked ? 0 : along == alongU && line > 0 && line < u.Count - 1 ? CurtainWalls.MemberOf(spec, "mullion", uL[line]).Width / 2 : 0;
                double HalfV(int level) => !alongV || stacked || level == 0 || level == v.Count - 1 ? 0 : CurtainWalls.MemberOf(spec, "transom", vL[level]).Width / 2;
                var (x0, x1) = (u[i] + Half(i, alongU), u[i + 1] - Half(i + 1, alongU));
                var (y0, y1) = (v[j] + HalfV(j), v[j + 1] - HalfV(j + 1));
                var cut = Polygon2.ClipBox(inner, x0, y0, x1, y1);
                if (cut.Count < 3 || Math.Abs(Polygon2.SignedArea(cut)) < 1e-6) continue;
                if (cut.Max(p => p.X) - cut.Min(p => p.X) < MinCell || cut.Max(p => p.Y) - cut.Min(p => p.Y) < MinCell) continue;
                pieces.Add(new("panel", key, Outline: Polygon2.SignedArea(cut) >= 0 ? cut : [.. Enumerable.Reverse(cut)], Depth: thickness, Offset: panelAt, Infill: kind));
            }

        // The boundary members: along each edge of the outline, between it and the inner outline (mitred where they meet).
        if (spec.Edge)
            for (var k = 0; k < ring.Count; k++)
            {
                var n = ring.Count;
                var quad = new List<Vec2> { ring[k], ring[(k + 1) % n], inner[(k + 1) % n], inner[k] };
                if (Math.Abs(Polygon2.SignedArea(quad)) < 1e-6) continue;
                pieces.Add(new("edge", $"edge:{k}", ring[k], ring[(k + 1) % n], boundary, Outline: Polygon2.SignedArea(quad) >= 0 ? quad : [.. Enumerable.Reverse(quad)], Depth: boundary.Depth, Offset: boundary.Offset));
            }

        // Posts: at the outline's corners (in plan, set in by half their size), down to the storey's floor; their top under the members.
        if (s.Posts is { } size)
        {
            var below = stacked ? (alongU ? spec.Mullion.Depth : spec.Transom.Depth) : Math.Max(Math.Max(spec.Mullion.Depth, spec.Transom.Depth), spec.Edge ? boundary.Depth : 0) / 2;
            var planCcw = Polygon2.SignedArea(contour) >= 0;
            var at = Polygon2.Offset(contour, [planCcw ? -size / 2 : size / 2]);
            for (var k = 0; k < at.Length; k++)
            {
                var c = at[k];
                var (d, w) = (plane.Along * (size / 2), plane.Along.Perp * (size / 2));
                var square = new List<Vec2> { c - d - w, c + d - w, c + d + w, c - d + w };
                var top = square.Min(plane.ZAt) - plane.Upright(below);
                pieces.Add(new("post", $"post:{k}", Section: new CurtainSection(size, size), Outline: square, Top: top));
            }
        }
        return new CurtainSystemLayout(u, v, uL, vL, pieces, ring, problems);
    }

    // ─── Geometry ───────────────────────────────────────────────────────────

    /// <summary>A member's bodies: its section (a library profile's outline, else its rectangle) placed as its place says, swept along it.</summary>
    static Solid? Member(CurtainPlane plane, CurtainSystemPiece p)
    {
        if (p.Length < 1e-4) return null;
        var outlines = MemberOutline.Of(p.Section.Profile);
        var (w, d) = (p.Section.Width, p.Section.Depth);
        if (outlines.Count == 0) outlines = [new MemberOutline([new(-w / 2, -d / 2), new(w / 2, -d / 2), new(w / 2, d / 2), new(-w / 2, d / 2)], [])];
        if (p.Place is { IsDefault: false } place) outlines = place.Apply(outlines);
        var t = (p.To - p.From) * (1 / p.Length);
        var start = plane.At(p.From.X, p.From.Y, p.Offset);
        // Its section's x across it in the plane, its y out of the plane.
        var along = plane.U * t.X + plane.V * t.Y;
        var across = plane.U * -t.Y + plane.V * t.X;
        var solids = new List<Solid>();
        foreach (var o in outlines)
        {
            Vec3 At(Vec2 q) => start + across * q.X + plane.N * q.Y;
            if (Prism.Extrude(o.Outer.Select(At).ToList(), o.Holes.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList(), along * p.Length, p.Role) is { } solid) solids.Add(solid);
        }
        return solids.Count > 0 ? Openings.Combine(solids, p.Role) : null;
    }

    /// <summary>A piece's body: a member swept, a panel or boundary member its outline as thick as it is, a post up from the floor.</summary>
    internal static Solid? Body(CurtainPlane plane, CurtainSystemPiece p, double floor) => p.Role switch
    {
        "mullion" or "transom" => Member(plane, p),
        "post" => p.Top - floor > 0.05 ? Prism.ExtrudeFootprint(p.Outline!, floor, p.Top - floor, "post") : null,
        _ => Prism.Extrude(p.Outline!.Select(q => plane.At(q.X, q.Y, p.Offset - p.Depth / 2)).ToList(), null, plane.N * p.Depth, p.Role),
    };

    /// <summary>A piece's outline in plan (a member's box, a panel's polygon), for the preview.</summary>
    static IReadOnlyList<Vec2> PlanOutline(CurtainPlane plane, CurtainSystemPiece p)
    {
        if (p.Role == "post") return p.Outline!;
        if (p.Outline != null) return p.Outline.Select(q => plane.At(q.X, q.Y).Xy).ToList();
        var t = p.Length > 1e-9 ? (p.To - p.From) * (1 / p.Length) : new Vec2(1, 0);
        var c = t.Perp * (p.Section.Width / 2);
        return new[] { p.From - c, p.To - c, p.To + c, p.From + c }.Select(q => plane.At(q.X, q.Y).Xy).ToList();
    }

    /// <summary>What a piece is in IFC, by its role and its system's use (docs/plan-curtain-systems.md, IFC mapping).</summary>
    public static PartIfcClass PartKind(string role, CurtainSystemSettings s) => (role, s.Use) switch
    {
        ("post", _) => new("IfcColumn", "COLUMN"),
        ("panel", "glazing" or "screen") => new("IfcPlate", "CURTAIN_PANEL"),
        ("panel", _) => new("IfcPlate", "SHEET"),
        ("mullion", "pergola") or ("edge", "pergola") => new("IfcBeam", "BEAM"),
        ("mullion", "shading") or ("edge", "shading") => new("IfcMember", "MEMBER"),
        ("transom", "pergola") => Math.Abs(s.Louvre) > 1e-9 ? new("IfcMember", "USERDEFINED", "LOUVRE") : new("IfcMember", "RAFTER"),
        ("transom", "shading") => new("IfcMember", "USERDEFINED", "LOUVRE"),
        ("mullion", _) => new("IfcMember", "MULLION"),
        ("transom", _) => new("IfcMember", "USERDEFINED", "TRANSOM"),
        _ => new("IfcMember", "USERDEFINED", "Boundary"),
    };

    static string NameOf(string role, CurtainSystemSettings s, string panelKind) => role switch
    {
        "mullion" => s.Use == "pergola" ? "Beam" : s.Use == "shading" ? "Carrier" : "Mullion",
        "transom" => Math.Abs(s.Louvre) > 1e-9 || s.Use == "shading" ? "Louvre blade" : s.Use == "pergola" ? "Rafter" : "Transom",
        "edge" => "Boundary member",
        "post" => "Post",
        _ => panelKind == "glass" ? "Glass panel" : "Panel",
    };

    public static ElementGeometry Geometry(Entity e, IModelView m)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        var contour = Contour(e);
        if (type == null || contour.Count < 3) return new ElementGeometry([], Diagnostics: ["The curtain system has no outline or no type."]);
        var spec = CurtainSpec.From(type.Attrs["spec"]);
        var s = CurtainSystemSettings.From(type.Attrs["system"]);
        var plane = PlaneOf(m, e);
        var cells = e.Attrs[CellsKey] as JsonObject;
        var layout = Lay(spec, s, plane, contour, cells);
        var floor = Spatial.Base(m, e);
        string? Mat(string? name) => name != null ? Materials.Find(m, name)?.Id : null;
        var frameMat = Mat(spec.FrameMaterial);
        var frameColor = frameMat != null ? Materials.ColorOf(m, frameMat) : spec.FrameColor;
        var glassMat = Mat(spec.GlassMaterial);
        var opaqueMat = Mat(spec.OpaqueMaterial);
        var parts = new List<GeometryPart>();
        var plan = new List<PlanItem>();
        var cut = floor + Openings.PlanCut;
        foreach (var p in layout.Pieces)
        {
            if (Body(plane, p, floor) is not { } solid) continue;
            var kind = p.Role == "panel" ? p.Infill : null;
            var (mat, color) = kind switch
            {
                "glass" => (glassMat, glassMat != null ? Materials.ColorOf(m, glassMat) : spec.GlassColor),
                "opaque" => (opaqueMat, opaqueMat != null ? Materials.ColorOf(m, opaqueMat) : spec.OpaqueColor),
                _ => (frameMat, frameColor),
            };
            parts.Add(new GeometryPart(NameOf(p.Role, s, kind ?? ""), color, solid, mat, p.Key) { Ifc = PartKind(p.Role, s) });
            // In plan, from the body: what the plan's cut crosses as cut, what lies under it as seen, what is over it as overhead.
            var (z0, z1) = (solid.Vertices.Min(q => q.Z), solid.Vertices.Max(q => q.Z));
            var hull = p.Role == "panel" || p.Role == "edge" ? p.Outline!.Select(q => plane.At(q.X, q.Y).Xy).ToArray() : Polygon2.ConvexHull(solid.Vertices.Select(q => q.Xy));
            if (hull.Length < 3) continue;
            plan.Add(new PlanItem(z0 <= cut && z1 >= cut ? "heavy" : z1 < cut ? "symbol" : "overhead", true, hull) { Heights = null });
        }
        // The outline, where a click picks it; the slope arrow with its pitch, up from the reference edge's middle.
        plan.Insert(0, new PlanItem("hit", true, contour));
        var pitch = e.Num("pitch");
        if (pitch > 0.01 && layout.Ring.Count >= 3)
        {
            var (lo, hi) = (layout.Ring.Min(q => q.Y), layout.Ring.Max(q => q.Y));
            var r = (int)e.Num("refEdge") % contour.Count;
            var mid = (contour[r] + contour[(r + 1) % contour.Count]) * 0.5;
            var length = Math.Min(1.5, (hi - lo) * Math.Cos(pitch * Math.PI / 180) * 0.6);
            var tip = mid + plane.In * (length + 0.1);
            var tail = mid + plane.In * 0.1;
            var kind = plane.ZAt(mid) > cut ? "overhead" : "symbol";
            plan.Add(new PlanItem(kind, false, [tail, tip]));
            plan.Add(new PlanItem(kind, false, [tip - plane.In * 0.15 + plane.Along * 0.06, tip, tip - plane.In * 0.15 - plane.Along * 0.06]));
            plan.Add(new PlanItem("text", false, [tail + plane.Along * 0.12]) { Text = $"{Math.Round(pitch, 1)}°", TextHeight = 0.15, TextAngle = Math.Atan2(plane.In.Y, plane.In.X) * 180 / Math.PI });
        }
        var problems = layout.Problems.Count > 0 ? layout.Problems.ToList() : null;
        return new ElementGeometry(parts, plan, contour, problems);
    }

    // ─── Quantities ─────────────────────────────────────────────────────────

    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var contour = Contour(e);
        if (contour.Count < 3 || m.RelatingOf(e.Id, IfcClass.RelDefinesByType) is not { } type) yield break;
        var spec = CurtainSpec.From(type.Attrs["spec"]);
        var s = CurtainSystemSettings.From(type.Attrs["system"]);
        var plane = PlaneOf(m, e);
        var layout = Lay(spec, s, plane, contour, e.Attrs[CellsKey] as JsonObject);
        var planArea = Math.Abs(Polygon2.SignedArea(contour));
        var pitch = e.Num("pitch");
        var trueArea = Math.Abs(Polygon2.SignedArea(layout.Ring));
        // Lapin's own set: IFC has none for a curtain system (and the Qto_ prefix is IFC's).
        yield return new QuantitySet("Lapin_CurtainSystemQuantities",
        [
            new("PlanArea", planArea, "AREA", "Plan area"),
            new("TrueArea", trueArea, "AREA", "True area"),
            new("Perimeter", Polygon2.Perimeter(contour), "LENGTH"),
            new("Pitch", pitch, "REAL", "Pitch (°)"),
        ]);
        var floor = Spatial.Base(m, e);
        var members = layout.Pieces.Where(p => p.Role is "mullion" or "transom").ToList();
        var panels = layout.Pieces.Where(p => p.Role == "panel").ToList();
        var posts = layout.Pieces.Where(p => p.Role == "post" && p.Top - floor > 0.05).ToList();
        var edges = layout.Pieces.Where(p => p.Role == "edge").ToList();
        double PanelArea(CurtainSystemPiece p) => Math.Abs(Polygon2.SignedArea(p.Outline!));
        var panelArea = panels.Sum(PanelArea);
        // Open: the area no panel covers, less what the members cover seen square to the plane (a louvre blade turned θ covers its width × cos θ).
        double Cover(CurtainSystemPiece p)
        {
            var turn = (p.Place?.Rotate ?? 0) * Math.PI / 180;
            var (w, d) = (p.Section.Width, p.Section.Depth);
            return p.Length * (Math.Abs(w * Math.Cos(turn)) + Math.Abs(d * Math.Sin(turn)));
        }
        // Where members cross (stacked), the shadow of one falls on the other: counted once by the cells between the lines.
        var covered = panelArea + edges.Sum(PanelArea) + members.Sum(Cover);
        if (s.Join == "stacked" && s.Grid == "both") covered -= Overlaps(members, Cover);
        var open = trueArea > 1e-9 ? Math.Clamp(1 - covered / trueArea, 0, 1) : 0;
        var q = new List<Quantity>
        {
            new("Mullions", members.Count(p => p.Role == "mullion"), "COUNT"),
            new("MullionLength", members.Where(p => p.Role == "mullion").Sum(p => p.Length), "LENGTH", "Mullion length"),
            new("Transoms", members.Count(p => p.Role == "transom"), "COUNT"),
            new("TransomLength", members.Where(p => p.Role == "transom").Sum(p => p.Length), "LENGTH", "Transom length"),
            new("BoundaryLength", edges.Sum(p => p.Length), "LENGTH", "Boundary member length"),
            new("Panels", panels.Count, "COUNT"),
            new("GlassArea", panels.Where(p => p.Infill == "glass").Sum(PanelArea), "AREA", "Glass area"),
            new("OpaqueArea", panels.Where(p => p.Infill == "opaque").Sum(PanelArea), "AREA", "Opaque panel area"),
            new("Posts", posts.Count, "COUNT"),
            new("PostLength", posts.Sum(p => p.Top - floor), "LENGTH", "Post length"),
            new("OpenAreaRatio", open, "REAL", "Open area ratio"),
        };
        yield return new QuantitySet("Lapin_CurtainSystemParts", q);
        // The members by profile: a cutting list's lines (count and total length per section).
        var byProfile = members.GroupBy(p => (p.Role, Name: (string?)p.Section.Profile?["name"] ?? $"{Math.Round(p.Section.Width * 1000)}×{Math.Round(p.Section.Depth * 1000)}"))
            .Select(gr => new Quantity($"{gr.Key.Role}:{gr.Key.Name}", gr.Sum(p => p.Length), "LENGTH", $"{gr.Count()} × {gr.Key.Name}")).ToList();
        if (byProfile.Count > 0) yield return new QuantitySet("Lapin_CurtainSystemMembers", byProfile);
        // The IFC class's own base quantities, so a takeoff by class sees it.
        if (s.Use == "glazing")
            yield return new QuantitySet("Qto_RoofBaseQuantities", [new("GrossArea", trueArea, "AREA"), new("ProjectedArea", planArea, "AREA")]);
        else if (s.Use is "shading" or "pergola")
            yield return new QuantitySet("Qto_ShadingDeviceBaseQuantities", [new("ProjectedArea", planArea, "AREA")]);
    }

    static bool Crosses(CurtainSystemPiece a, CurtainSystemPiece b) =>
        Math.Min(b.From.X, b.To.X) <= a.From.X && a.From.X <= Math.Max(b.From.X, b.To.X) && Math.Min(a.From.Y, a.To.Y) <= b.From.Y && b.From.Y <= Math.Max(a.From.Y, a.To.Y);

    /// <summary>Where a mullion and a transom of a stacked grid cross, the cover counted twice: each crossing's mullion width × the transom's cover across.</summary>
    static double Overlaps(List<CurtainSystemPiece> members, Func<CurtainSystemPiece, double> cover)
    {
        var total = 0.0;
        foreach (var mu in members.Where(p => p.Role == "mullion"))
            foreach (var t in members.Where(p => p.Role == "transom"))
                if (Crosses(mu, t)) total += mu.Section.Width * cover(t) / Math.Max(t.Length, 1e-9);
        return total;
    }

    /// <summary>A curtain system is written as the class of its use (docs/plan-curtain-systems.md), over its parts.</summary>
    sealed class ExportKind : IIfcExportKind
    {
        public IfcExportKind? KindOf(IModelView m, Entity e)
        {
            if (e.Class != Class) return null;
            var s = CurtainSystemSettings.From(m.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Attrs["system"]);
            return s.Use switch
            {
                "glazing" => new("IfcRoof", e.Num("pitch") < 2 ? "FLAT_ROOF" : "SHED_ROOF", null, true),
                "shading" => new("IfcShadingDevice", s.Panel != "empty" && Math.Abs(s.Louvre) < 1e-9 ? "AWNING" : "LOUVER", null, true),
                "pergola" => new("IfcShadingDevice", "USERDEFINED", "PERGOLA", true),
                _ => new("IfcCurtainWall", "USERDEFINED", "CurtainSystem", true),
            };
        }
    }
}
