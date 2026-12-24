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
public sealed record CurtainSystemSettings(string Use = "glazing", string Join = "butt", string Grid = "both", string Panel = "glass", double Louvre = 0, double? Posts = null, int PostEvery = 0)
{
    public static readonly string[] Uses = ["glazing", "shading", "pergola", "screen"], Joins = ["butt", "stacked"], Grids = ["both", "u", "v"], Panels = ["glass", "opaque", "empty"];

    public static CurtainSystemSettings From(JsonNode? n)
    {
        var d = new CurtainSystemSettings();
        if (n is not JsonObject o) return d;
        static string Pick(JsonNode? x, string[] from, string f) => (string?)x is { } s && from.Contains(s) ? s : f;
        var posts = o["posts"] is JsonObject po && Json.Number(po["size"]) is > 0 and var size ? size : (double?)null;
        var every = o["posts"] is JsonObject pe && Json.Number(pe["every"]) is >= 1 and var ev ? (int)Math.Min(ev, 100) : 0;
        return new CurtainSystemSettings(Pick(o["use"], Uses, d.Use), Pick(o["join"], Joins, d.Join), Pick(o["grid"], Grids, d.Grid), Pick(o["panel"], Panels, d.Panel),
            Json.Number(o["louvre"]) is { } l && double.IsFinite(l) ? Math.Clamp(l, -90, 90) : 0, posts, posts != null ? every : 0);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["use"] = Use, ["join"] = Join, ["grid"] = Grid, ["panel"] = Panel };
        if (Math.Abs(Louvre) > 1e-9) o["louvre"] = Math.Round(Louvre, 6);
        if (Posts is { } p)
        {
            o["posts"] = new JsonObject { ["size"] = p };
            if (PostEvery > 0) o["posts"]!["every"] = PostEvery;
        }
        return o;
    }

    public string? Problem() => Posts is { } p && (p < 0.02 || p > 1) ? "A post is 20 mm to 1 m across." : null;
}

/// <summary>
/// A curtain system's plane (docs/plan-curtain-systems.md): through its reference edge at its base height, rising away from it at its
/// pitch. <see cref="U"/> runs along the reference edge, <see cref="V"/> up the slope, <see cref="N"/> out of the plane (upwards); a
/// plan point is (u, v) in it by true lengths, so the grid divides the glass as it is cut.
/// </summary>
/// <para>The grid's own frame (S5): turned <see cref="GridAngle"/> degrees in the plane from the reference edge and, when
/// <see cref="GridOrigin"/> is given (u, v in the plane), laid from that point; the layout's (x, y) are the grid's.</para>
public sealed record CurtainPlane(Vec2 A, Vec2 Along, Vec2 In, double Z, double Pitch, double GridAngle = 0, Vec2? GridOrigin = null)
{
    double Cos => Math.Cos(Pitch * Math.PI / 180);
    double Tan => Math.Tan(Pitch * Math.PI / 180);
    double Ca => Math.Cos(GridAngle * Math.PI / 180);
    double Sa => Math.Sin(GridAngle * Math.PI / 180);
    Vec2 O => GridOrigin ?? new Vec2(0, 0);
    public Vec3 U => new(Along.X, Along.Y, 0);
    public Vec3 V => new(In.X * Cos, In.Y * Cos, Math.Sin(Pitch * Math.PI / 180));
    public Vec3 N => Vec3.Cross(U, V);
    /// <summary>The grid's directions in space: its x (along its first lines' normal) and its y.</summary>
    public Vec3 GU => U * Ca + V * Sa;
    public Vec3 GV => U * -Sa + V * Ca;

    /// <summary>A plan point in the plane's terms (u along the reference edge, v up the slope, true lengths).</summary>
    public Vec2 Uv(Vec2 q) => new(Vec2.Dot(q - A, Along), Vec2.Dot(q - A, In) / Cos);

    /// <summary>A plan point in the grid's terms.</summary>
    public Vec2 ToPlane(Vec2 q)
    {
        var d = Uv(q) - O;
        return new(d.X * Ca + d.Y * Sa, -d.X * Sa + d.Y * Ca);
    }

    /// <summary>The point (x, y) of the grid moved <paramref name="n"/> out of the plane.</summary>
    public Vec3 At(double u, double v, double n = 0) => new Vec3(A.X, A.Y, Z) + U * O.X + V * O.Y + GU * u + GV * v + N * n;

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
/// <para>
/// <see cref="Swept"/> (forum topic 420, U1): a boundary member or a post with a style of its own (a profile, a place), swept as a member is
/// (a boundary member along its band's middle line, a post up from the floor) instead of its band or square. <see cref="PanelSpec"/> (U2):
/// the curtain panel type a cell takes; its <see cref="Infill"/> then <c>louvre</c> for a louvre bank.
/// </para>
public sealed record CurtainSystemPiece(string Role, string Key, Vec2 From = default, Vec2 To = default, CurtainSection Section = default, MemberPlace? Place = null,
    IReadOnlyList<Vec2>? Outline = null, double Depth = 0, double Offset = 0, double Top = 0, string? Infill = null,
    IReadOnlyList<IReadOnlyList<Vec2>>? Holes = null, bool Swept = false, CurtainPanelSpec? PanelSpec = null)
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
            new("gridAngle", "Grid angle", "angle", Min: -90, Max: 90),
        ], "#9cc3e6"));
        r.Class(new(TypeClass, "Curtain system type", [], "#9cc3e6", Kind: "type"));
        r.Geometry(Class, (e, m, services) => Geometry(e, m, services));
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
            GridArgs(attrs, a);
            ArcOutline.Write(attrs, ArcOutline.RisesArg(a[ArcOutline.Key], pts.Count));
            OutlineHoles.Apply(attrs, a);
            var e = new Entity(ctx.NewId(), Class, type.Name, attrs, null);
            Check(ctx.Model, e, type);
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // {id, points?, arcs?, holes?, holeArcs?, refEdge?, baseHeight?, pitch?, gridAngle?, gridOrigin? ([x, y] in plan, null: none)}: the
        // outline (its edges may be arcs, laid in chords by the one rule; holes in it), the reference edge, the base height, the pitch and
        // the grid's own frame (S5).
        r.Command("updateCurtainSystem", "Change curtain system", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var attrs = e.CloneAttrs();
            if (a["points"] != null)
            {
                var pts = Outline(a["points"]);
                var was = ArcOutline.RisesOf(e);
                attrs["contour"] = Pairs(pts);
                ArcOutline.Write(attrs, ArcOutline.RisesArg(a[ArcOutline.Key], pts.Count, was));
            }
            else if (a[ArcOutline.Key] != null) ArcOutline.Write(attrs, ArcOutline.RisesArg(a[ArcOutline.Key], ((JsonArray)attrs["contour"]!).Count));
            OutlineHoles.Apply(attrs, a);
            GridArgs(attrs, a);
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

        // {id, keys: ["panel:1:2", …], kind: glass | opaque | empty | null, typeId? (a curtain panel type, as a curtain wall's cells take;
        // forum topic 420, U2)}: chosen cells' infill, by their stable keys; null: the type's.
        r.Command("setCurtainSystemPanels", "Curtain system panels", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (keys.Count == 0) throw new CommandException("Which panels?");
            var kind = (string?)a["kind"];
            if (kind != null && !CurtainSystemSettings.Panels.Contains(kind)) throw new CommandException("A panel is glass, opaque or empty.");
            if ((string?)a["typeId"] is { } typeId)
                kind = CurtainCells.PanelSpecOf(ctx.Model, typeId) != null ? typeId : throw new CommandException("There is no such curtain panel type.");
            // Every cell of the grid counts, an emptied one (or one of a type with empty panels) too, so it can be given a panel again.
            var known = AllCellsOf(ctx.Model, e)?.Pieces.Where(p => p.Role == "panel").Select(p => CellOf(p.Key)).ToHashSet() ?? [];
            if (keys.FirstOrDefault(k => !known.Contains(k)) is { } bad) throw new CommandException($"The curtain system has no panel „{bad}”.");
            var attrs = e.CloneAttrs();
            var cells = attrs[CellsKey] as JsonObject ?? new JsonObject();
            attrs.Remove(CellsKey);
            foreach (var k in keys) { cells.Remove(k); if (kind != null) cells[k] = kind; }
            if (cells.Count > 0) attrs[CellsKey] = cells;
            var next = e.With(attrs: attrs);
            // A louvre panel only where its bank stands (two blades at least).
            foreach (var p in LayoutOf(ctx.Model, next)?.Pieces.Where(p => p.Infill == "louvre" && keys.Contains(CellOf(p.Key))) ?? [])
                if (LouvreLaid(p).Problem is { } why) throw new CommandException($"{p.Key}: {why}");
            ctx.Replace(next);
            return null;
        });

        // {id, keys: ["mullion:2", "transom", …] (by piece or by role), profile? (a section's JSON), plain?, place?, clear?}: chosen members
        // with a profile or place of their own, or back to their type's (S5, as a curtain wall's members, report #128).
        r.Command("setCurtainSystemMembers", "Curtain system members", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (keys.Count == 0) throw new CommandException("Which members?");
            // By piece or role; the boundary members (edge:e, hole:h:k) and posts too (forum topic 420, U1), and their roles edge and post.
            var known = (LayoutOf(ctx.Model, e)?.Pieces.Where(p => p.Role is "mullion" or "transom" or "edge" or "post").Select(p => p.Key) ?? []).Concat(["mullion", "transom", "edge", "post"]).ToHashSet();
            if (keys.FirstOrDefault(k => !known.Contains(k)) is { } bad) throw new CommandException($"The curtain system has no member „{bad}”.");
            var attrs = e.CloneAttrs();
            var styles = attrs[StylesKey] as JsonObject ?? new JsonObject();
            attrs.Remove(StylesKey);
            var clear = a["clear"] is JsonValue cv && cv.TryGetValue<bool>(out var cl) && cl;
            foreach (var key in keys)
            {
                if (clear) { styles.Remove(key); continue; }
                var entry = styles[key] as JsonObject ?? new JsonObject();
                styles.Remove(key);
                if (a["profile"] is JsonObject prof)
                {
                    if (Json.Number(prof["width"]) is not > 0 || Json.Number(prof["depth"]) is not > 0) throw new CommandException("A profile needs a width and a depth.");
                    entry["profile"] = prof.DeepClone();
                    entry.Remove("plain");
                }
                else if (a["plain"] is JsonValue pv && pv.TryGetValue<bool>(out var plain) && plain) { entry.Remove("profile"); entry["plain"] = true; }
                if (a["place"] is JsonObject place)
                {
                    var mp = MemberPlace.From(place);
                    if (mp.IsDefault) entry.Remove("place"); else entry["place"] = mp.ToJson();
                }
                if (entry.Count > 0) styles[key] = entry;
            }
            if (styles.Count > 0) attrs[StylesKey] = styles;
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["members"] = keys.Count };
        });

        // On a face (S6): {hostId, x, y (a plan point on the face), storeyId?, typeId?, offset? (out of the face to the members' axis
        // plane; the deepest member's half by default, so they sit on it)}: the upward face of the host's body under the point (a roof
        // plane, a slab's top, a Studio solid's planar face), its outline and holes copied in plan, its pitch, the plane rising from its
        // lowest edge level along the slope. Copied once: the system does not follow the face when it changes.
        r.Command("addCurtainSystemOnFace", "Curtain system on a face", (ctx, a) =>
        {
            var host = ctx.Model.Get((string?)a["hostId"] ?? "") ?? throw new CommandException("On which element's face?");
            var at = Args.Point(a, "x", "y");
            var tris = BodySampler.TrianglesOf(host, ctx.Model, ctx.Services);
            var face = FaceAt(tris, at) ?? throw new CommandException($"„{host.Name}” has no face looking up at that point.");
            var storeyId = (string?)a["storeyId"] ?? Spatial.StoreyOf(ctx.Model, host.Id)?.Id ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
            var type = (string?)a["typeId"] is { } tid ? Spatial.Require(ctx.Model, tid, TypeClass) : EnsureType(ctx);
            var spec = CurtainSpec.From(type.Attrs["spec"]);
            var offset = Json.Number(a["offset"]) ?? Math.Max(spec.Mullion.Depth, spec.Transom.Depth) / 2;
            var (outline, holes, n, zOf) = face;
            var pitch = Math.Acos(Math.Clamp(n.Z, -1, 1)) * 180 / Math.PI;
            if (pitch > 80) throw new CommandException("The face is steeper than 80°: a curtain system lies on a face of 80° at most.");
            // The reference edge: level, the slope rising from it into the outline (flat: the first edge).
            var refEdge = 0;
            if (pitch > 0.01)
            {
                var up = -new Vec2(n.X, n.Y).Normalized();
                var ccw = Polygon2.SignedArea(outline) >= 0;
                var best = double.PositiveInfinity;
                for (var i = 0; i < outline.Count; i++)
                {
                    var d = outline[(i + 1) % outline.Count] - outline[i];
                    if (d.Length < 0.05) continue;
                    var dir = d.Normalized();
                    var inward = ccw ? dir.Perp : -dir.Perp;
                    var score = Math.Abs(Vec2.Dot(dir, up)) + (Vec2.Dot(inward, up) > 0 ? 0 : 10);
                    if (score < best) (best, refEdge) = (score, i);
                }
                if (best > 0.02) throw new CommandException("The face has no level edge to rise from: draw the curtain system's outline instead.");
            }
            var zEdge = zOf(outline[refEdge]);
            var cos = Math.Cos(pitch * Math.PI / 180);
            var storeyZ = ctx.Model.Get(storeyId)?.Num("elevation") ?? 0;
            var args = new JsonObject
            {
                ["storeyId"] = storeyId, ["typeId"] = type.Id, ["points"] = Pairs(outline), ["refEdge"] = refEdge,
                ["baseHeight"] = Math.Round(zEdge + offset / cos - storeyZ, 9), ["pitch"] = Math.Round(pitch, 9),
            };
            if (holes.Count > 0) args[OutlineHoles.Key] = new JsonArray([.. holes.Select(h => (JsonNode)Pairs(h))]);
            var attrs = new JsonObject
            {
                ["contour"] = args["points"]!.DeepClone(), ["refEdge"] = refEdge, ["baseHeight"] = args["baseHeight"]!.DeepClone(), ["pitch"] = args["pitch"]!.DeepClone(),
                ["onFace"] = host.Id,
            };
            OutlineHoles.Apply(attrs, args);
            var e = new Entity(ctx.NewId(), Class, type.Name, attrs, null);
            Check(ctx.Model, e, type);
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
            return new JsonObject { ["id"] = e.Id, ["pitch"] = pitch };
        });

        // A system's pieces as its geometry lays them, in plan, for its panels and members dialog: {id} → {pieces: [{role, key, cell?,
        // infill?, own, points}]}; `cell`: a panel's cell key (what setCurtainSystemPanels takes), `own`: its cell or its member styled
        // on the system itself, not by its type.
        r.Query("curtainSystemCells", (q, a) =>
        {
            var e = Spatial.Require(q.Model, (string?)a["id"], Class);
            var layout = LayoutOf(q.Model, e) ?? throw new CommandException($"„{e.Name}” has no type.");
            var plane = PlaneOf(q.Model, e);
            var cells = e.Attrs[CellsKey] as JsonObject;
            var styles = e.Attrs[StylesKey] as JsonObject;
            // The panels from every cell of the grid (an emptied one keeps its place, its infill "empty"), the members as laid.
            var infill = layout.Pieces.Where(p => p.Role == "panel").GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Infill);
            var all = AllCellsOf(q.Model, e)!.Pieces.Where(p => p.Role == "panel").Concat(layout.Pieces.Where(p => p.Role != "panel"));
            return new JsonObject
            {
                ["problem"] = layout.Problems.FirstOrDefault(),
                ["pieces"] = new JsonArray(all.Select(p =>
                {
                    var o = new JsonObject { ["role"] = p.Role, ["key"] = p.Key };
                    var own = p.Role == "panel" ? cells?.ContainsKey(CellOf(p.Key)) == true : styles?.ContainsKey(p.Key) == true;
                    if (p.Role == "panel") { o["cell"] = CellOf(p.Key); o["infill"] = infill.TryGetValue(p.Key, out var f) ? f : "empty"; }
                    o["own"] = own;
                    o["points"] = new JsonArray(PlanOutline(plane, p).Select(v => (JsonNode)new JsonArray(Math.Round(v.X, 6), Math.Round(v.Y, 6))).ToArray());
                    return (JsonNode)o;
                }).ToArray()),
            };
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
        var (ring, labels) = Built(e);
        var l = Lay(spec, CurtainSystemSettings.From(type?.Attrs["system"]), PlaneOf(m, e), ring, null, Holes(e), null, labels);
        if (l.Problems.Count > 0) throw new CommandException(l.Problems[0]);
    }

    // ─── The plane and the layout ───────────────────────────────────────────

    /// <summary>The outline's corners (its edges may be arcs: <see cref="Built"/>).</summary>
    public static List<Vec2> Contour(Entity e) => Args.StoredPoints(e.Attrs["contour"]);

    /// <summary>The outline as built: its arcs laid in chords by the one rule (<see cref="Chords"/>), each chord's label (<c>2</c>, <c>2.1</c>…: the corner edge it lies on).</summary>
    public static (List<Vec2> Ring, List<string> Labels) Built(Entity e)
    {
        var corners = Contour(e);
        var rises = ArcOutline.RisesOf(e);
        if (rises == null) return (corners, [.. corners.Select((_, i) => $"{i}")]);
        var edgeOf = new List<int>();
        var pts = ArcOutline.Points(corners, rises, edgeOf);
        var labels = new List<string>();
        var chord = 0;
        for (var i = 0; i < edgeOf.Count; i++)
        {
            chord = i > 0 && edgeOf[i - 1] == edgeOf[i] ? chord + 1 : 0;
            labels.Add(chord == 0 ? $"{edgeOf[i]}" : $"{edgeOf[i]}.{chord}");
        }
        for (var i = 0; i < edgeOf.Count; i++) { var k = i == 0 || edgeOf[i - 1] != edgeOf[i] ? 0 : int.Parse(labels[^1].Contains('.') ? labels[^1].Split('.')[1] : "0") + 1; labels.Add(k == 0 ? $"{edgeOf[i]}" : $"{edgeOf[i]}.{k}"); }
        return (pts, labels);
    }

    /// <summary>The holes in the outline, as built.</summary>
    public static List<IReadOnlyList<Vec2>> Holes(Entity e) => OutlineHoles.Built(e);

    /// <summary>The grid's own frame given to a command (S5): <c>gridAngle</c> (degrees), <c>gridOrigin</c> ([x, y] in plan; null takes it away).</summary>
    static void GridArgs(JsonObject attrs, JsonObject a)
    {
        if (Json.Number(a["gridAngle"]) is { } ang)
        {
            if (!(ang >= -90 && ang <= 90)) throw new CommandException("A grid turns −90° to 90°.");
            if (Math.Abs(ang) > 1e-9) attrs["gridAngle"] = ang; else attrs.Remove("gridAngle");
        }
        if (a.ContainsKey("gridOrigin"))
        {
            if (Args.TryPoint(a["gridOrigin"]) is { } o) attrs["gridOrigin"] = new JsonArray(Math.Round(o.X, 9), Math.Round(o.Y, 9));
            else attrs.Remove("gridOrigin");
        }
    }

    /// <summary>A system's plane: through its reference edge at its base height over its storey, rising into the outline at its pitch; its grid's own frame.</summary>
    public static CurtainPlane PlaneOf(IModelView m, Entity e)
    {
        var p = PlaneOf(Contour(e), (int)e.Num("refEdge"), Spatial.Base(m, e) + e.Num("baseHeight", 3), e.Num("pitch"));
        var origin = Args.TryPoint(e.Attrs["gridOrigin"]) is { } o ? p.Uv(o) : (Vec2?)null;
        return p with { GridAngle = e.Num("gridAngle"), GridOrigin = origin };
    }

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
        var (ring, labels) = Built(e);
        return Lay(CurtainSpec.From(type.Attrs["spec"]), CurtainSystemSettings.From(type.Attrs["system"]), PlaneOf(m, e), ring, e.Attrs[CellsKey] as JsonObject,
            Holes(e), e.Attrs[StylesKey] as JsonObject, labels, id => CurtainCells.PanelSpecOf(m, id));
    }

    /// <summary>
    /// Every cell of a system's grid, each laid as a panel whatever its infill (an emptied cell, or a type whose panels are empty, keeps
    /// its place and key), the members as laid: what the cells can be picked from (null: it has no type).
    /// </summary>
    public static CurtainSystemLayout? AllCellsOf(IModelView m, Entity e)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        if (type == null) return null;
        var (ring, labels) = Built(e);
        var s = CurtainSystemSettings.From(type.Attrs["system"]) with { Panel = "glass" };
        return Lay(CurtainSpec.From(type.Attrs["spec"]), s, PlaneOf(m, e), ring, null, Holes(e), e.Attrs[StylesKey] as JsonObject, labels);
    }

    /// <summary>The key a curtain system keeps its chosen members' own styles under (S5): by piece key or by role, as a curtain wall's.</summary>
    public const string StylesKey = "memberStyles";

    /// <summary>A panel's cell key (<c>panel:1:2</c>), without the stretch it is of when the outline cuts the cell in two (<c>panel:1:2/1</c>).</summary>
    public static string CellOf(string key) => key.Split('/')[0];

    /// <summary>
    /// A direction's grid lines over [lo, hi] (grid terms): laid by the rule over the box as a curtain wall's (labels 0 … n + 1), or,
    /// with the grid's own origin (S5), from 0 both ways: the rule over [0, hi] as is, over [lo, 0] mirrored (its lines labelled
    /// <c>-1</c>, <c>-2</c>…); the box's ends then edges of their own (<c>lo</c>, <c>hi</c>) where no line of the rule falls on them.
    /// </summary>
    static GridAxis AxisOf(string dir, CurtainGrid grid, double lo, double hi, double width, bool laid, bool fromOrigin)
    {
        if (!laid) return GridAxis.Plain([lo, hi]);
        if (!fromOrigin)
        {
            var a = CurtainWalls.Axis(dir, grid, hi - lo, null, width);
            return a with { At = [.. a.At.Select(x => x + lo)] };
        }
        var at = new List<double>();
        var labels = new List<string>();
        var waiting = new List<string>();
        // Measured from the origin: a fixed spacing's rest falls at the far ends, away from it.
        if (grid.Mode == "spacing") grid = grid with { Justify = "end" };
        if (lo < -1e-9)
        {
            var neg = CurtainWalls.Axis(dir, grid, -lo, null, width);
            waiting.AddRange(neg.Waiting);
            for (var k = neg.At.Count - 1; k >= 1; k--) { at.Add(-neg.At[k]); labels.Add(k == neg.At.Count - 1 ? "lo" : $"-{neg.Labels[k]}"); }
        }
        if (hi > 1e-9)
        {
            var pos = CurtainWalls.Axis(dir, grid, hi, null, width);
            waiting.AddRange(pos.Waiting);
            for (var k = 0; k < pos.At.Count; k++) { at.Add(pos.At[k]); labels.Add(k == pos.At.Count - 1 ? "hi" : pos.Labels[k]); }
        }
        else { at.Add(0); labels.Add("hi"); }
        // The origin beyond the box: the rule's lines from it, those outside the box left out, the box's end an edge.
        var keep = Enumerable.Range(0, at.Count).Where(i => at[i] > lo + 1e-9 && at[i] < hi - 1e-9).ToList();
        var o = new List<double> { lo };
        var ol = new List<string> { "lo" };
        foreach (var i in keep) { o.Add(at[i]); ol.Add(labels[i] is "lo" or "hi" ? "0" : labels[i]); }
        o.Add(hi);
        ol.Add("hi");
        return new GridAxis(o, ol, [.. ol.Select((_, i) => i == 0 || i == ol.Count - 1 ? "edge" : "rule")], waiting);
    }

    static IEnumerable<RegionBooleans.Seg> Segs(IReadOnlyList<Vec2> ring, int operand)
    {
        for (var i = 0; i < ring.Count; i++) yield return new(ring[i], ring[(i + 1) % ring.Count], 0, operand);
    }

    /// <summary>
    /// The layout: the outline (and its holes) in the grid's terms; the grid in its box by the type's rules (labels as a curtain wall's:
    /// the edges 0 and n + 1, a further division's lines by its id; from the grid's own origin, both ways); the boundary members along
    /// the outline's edges, inside it, mitred (<c>edge:e</c>, by the outline's edge; an arc's chords <c>edge:e.k</c>), and round each hole
    /// outside it (<c>hole:h:e</c>); members on the grid lines clipped to what the boundary members leave (<c>mullion:i</c> up the slope on
    /// line i, <c>transom:i:j</c> across between mullions when butted, <c>transom:j</c> whole when stacked; a second stretch of one line,
    /// where the outline is concave or holed, <c>/1</c>), each with its own style when the system gives it one; a panel in each cell
    /// clipped to it, its holes cut out (<c>panel:i:j</c>), a cell under 20 mm across dropped; posts at the outline's corners and, every
    /// n-th line, at the ends of the members along it (<c>post:k</c>, <c>post:i:k</c>), their tops following the slope.
    /// </summary>
    public static CurtainSystemLayout Lay(CurtainSpec spec, CurtainSystemSettings s, CurtainPlane plane, IReadOnlyList<Vec2> contour, JsonObject? cells,
        IReadOnlyList<IReadOnlyList<Vec2>>? holes = null, JsonObject? styles = null, IReadOnlyList<string>? edgeLabels = null, Func<string, CurtainPanelSpec?>? panelTypes = null)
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
        // The holes, in the grid's terms, counter-clockwise; with boundary members, grown by them (the members round a hole stand outside it).
        var holeRings = (holes ?? []).Where(h => h.Count >= 3).Select(h => (IReadOnlyList<Vec2>)Polygon2.EnsureCcw([.. h.Select(plane.ToPlane)])).ToList();
        var holeOuter = holeRings.Select(h => spec.Edge ? (IReadOnlyList<Vec2>)Polygon2.Offset(h, [boundary.Width]) : h).ToList();
        var (alongU, alongV) = (s.Grid != "v", s.Grid != "u");
        // The grid lines in the box, the rule's, labelled as a curtain wall's are (the same engine, decisions 1175, 1253).
        var fromOrigin = plane.GridOrigin != null;
        var ua = AxisOf("u", spec.U, u0, u1, spec.Mullion.Width, alongU, fromOrigin);
        var va = AxisOf("v", spec.V, v0, v1, spec.Transom.Width, alongV, fromOrigin);
        var (u, v) = (ua.At.ToList(), va.At.ToList());
        var (uL, vL) = (ua.Labels, va.Labels);
        problems.AddRange(ua.Waiting.Concat(va.Waiting));
        // Butted, a bay narrower than its members does not stand; stacked, blades may overlap as louvres do when closed.
        for (var i = 0; i + 1 < u.Count; i++) if (alongU && !stacked && u[i + 1] - u[i] < spec.Mullion.Width * 1.01 && !fromOrigin) { problems.Add("The grid along leaves bays narrower than the mullions."); break; }
        for (var j = 0; j + 1 < v.Count; j++) if (alongV && !stacked && v[j + 1] - v[j] < spec.Transom.Width * 1.01 && !fromOrigin) { problems.Add("The grid up the slope leaves bays narrower than the transoms."); break; }
        var rings = new List<Vec2[]> { inner.ToArray() };
        rings.AddRange(holeOuter.Select(h => h.ToArray()));
        var pieces = new List<CurtainSystemPiece>();
        // The layers across the plane: butted, every member's middle on it; stacked, the mullions under it and the transoms over it.
        var (mullionAt, transomAt) = stacked ? (-spec.Mullion.Depth / 2, spec.Transom.Depth / 2) : (0.0, 0.0);
        var louvre = Math.Abs(s.Louvre) > 1e-9 ? (spec.Transom.Place ?? new MemberPlace()) with { Rotate = ((s.Louvre + (spec.Transom.Place?.Rotate ?? 0)) % 360 + 360) % 360 } : spec.Transom.Place;

        // Whether a member has a style of its own on the system (by its key, its line's first stretch, its role).
        bool HasStyle(string role, string key) => styles != null && new[] { key, key.Split('/')[0], role }.Any(k => styles[k] != null);
        // A member's own style on the system (by its key, else its line's first stretch, else its role), over its type's.
        (CurtainSection, MemberPlace?) Styled(string role, string key, CurtainSection section, MemberPlace? place)
        {
            if (styles == null) return (section, place);
            var style = new[] { key, key.Split('/')[0], role }.Select(k => styles[k]).FirstOrDefault(x => x != null) as JsonObject;
            if (style == null) return (section, place);
            if (style["plain"] is JsonValue pl && pl.TryGetValue<bool>(out var plain) && plain) section = new CurtainSection(section.Width, section.Depth, null, null, section.Offset);
            else if (style["profile"] is JsonObject prof) section = new CurtainSection(Json.Number(prof["width"]) ?? section.Width, Json.Number(prof["depth"]) ?? section.Depth, prof, null, section.Offset);
            if (style["place"] is JsonObject po) place = MemberPlace.From(po);
            return (section, place);
        }

        // A line's stretches inside the boundary members' outline and outside the holes, from a to b (in the plane).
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
                var typeSection = CurtainWalls.MemberOf(spec, "mullion", uL[i]);
                var runs = Inside(new Vec2(x, v0 - 1), new Vec2(x, v1 + 1));
                mullions[i] = [.. runs.Select(r => (r.A.Y, r.B.Y))];
                for (var k = 0; k < runs.Count; k++)
                {
                    var key = K($"mullion:{uL[i]}", k);
                    var (section, place) = Styled("mullion", key, typeSection, typeSection.Place);
                    pieces.Add(new("mullion", key, runs[k].A, runs[k].B, section, place, Offset: mullionAt + section.Offset));
                }
            }
        // Whether a mullion stands at line i where level y crosses it (a transom butts against it there).
        bool MullionCrosses(int i, double y) => mullions.TryGetValue(i, out var runs) && runs.Any(r => y >= r.V0 - 1e-9 && y <= r.V1 + 1e-9);

        // Transoms: on every inner level up the slope (stacked: the edge levels too, set in), butted between mullions or whole.
        void Transom(string key, (Vec2 A, Vec2 B) run, CurtainSection typeSection, double at)
        {
            var (section, place) = Styled("transom", key, typeSection, louvre);
            pieces.Add(new("transom", key, run.A, run.B, section, place, Offset: at + section.Offset));
        }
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
                    for (var k = 0; k < runs.Count; k++) Transom(K($"transom:{vL[j]}", k), runs[k], section, transomAt);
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
                    for (var k = 0; k < runs.Count; k++) Transom(K($"transom:{uL[i]}:{vL[j]}", k), runs[k], section, 0);
                }
            }

        // Panels: each cell between its members' faces (butted) or its grid lines (stacked: over the members), clipped to the outline
        // inside the boundary members, the holes (with their members) cut out.
        var thickness = spec.PanelThickness;
        var panelAt = stacked ? (alongV ? spec.Transom.Depth : 0) + thickness / 2 : 0;
        // A convex outline without holes is clipped cell by cell as is; else by the region booleans (concave outlines, holes).
        var exact = holeOuter.Count > 0 || !Convex(inner);
        for (var i = 0; i + 1 < u.Count; i++)
            for (var j = 0; j + 1 < v.Count; j++)
            {
                var key = $"panel:{uL[i]}:{vL[j]}";
                // The cell's own infill: a kind, or a curtain panel type (forum topic 420, U2) by its id; else the type's.
                var own = cells?[key] is JsonValue ov && ov.TryGetValue<string>(out var ovs) ? ovs : null;
                var ps = own != null && !CurtainSystemSettings.Panels.Contains(own) ? panelTypes?.Invoke(own) : null;
                var kind = own != null && CurtainSystemSettings.Panels.Contains(own) ? own
                    : ps != null ? ps.Kind switch { "empty" => "empty", "louvre" => "louvre", "solid" => "opaque", "framed" => ps.Infill == "solid" ? "opaque" : "glass", _ => "glass" }
                    : s.Panel;
                if (kind == "empty") continue;
                double Half(int line) => !alongU || stacked || line == 0 || line == u.Count - 1 ? 0 : CurtainWalls.MemberOf(spec, "mullion", uL[line]).Width / 2;
                double HalfV(int level) => !alongV || stacked || level == 0 || level == v.Count - 1 ? 0 : CurtainWalls.MemberOf(spec, "transom", vL[level]).Width / 2;
                var (x0, x1) = (u[i] + Half(i), u[i + 1] - Half(i + 1));
                var (y0, y1) = (v[j] + HalfV(j), v[j + 1] - HalfV(j + 1));
                if (x1 - x0 < MinCell || y1 - y0 < MinCell) continue;
                List<(List<Vec2> Outer, List<IReadOnlyList<Vec2>> Holes)> made = [];
                if (!exact)
                {
                    var cut = Polygon2.ClipBox(inner, x0, y0, x1, y1);
                    if (cut.Count >= 3 && Math.Abs(Polygon2.SignedArea(cut)) >= 1e-6) made.Add((Polygon2.SignedArea(cut) >= 0 ? cut : [.. Enumerable.Reverse(cut)], []));
                }
                else
                {
                    var box = new List<Vec2> { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };
                    var inCell = RegionBooleans.Apply([.. Segs(inner, 0), .. Segs(box, 1)], 2, RegionBooleans.Op.Intersect);
                    foreach (var region in inCell)
                    {
                        var segs = new List<RegionBooleans.Seg>(Segs(region.Outer.Pts, 0));
                        foreach (var h in region.Holes) segs.AddRange(Segs(h.Pts, 0));
                        var op = 1;
                        foreach (var h in holeOuter) if (Polygon2.ClipBox(h, x0, y0, x1, y1).Count >= 3) segs.AddRange(Segs(h, op++));
                        var left = op == 1 ? [region] : RegionBooleans.Apply(segs, op, RegionBooleans.Op.Subtract);
                        foreach (var l in left) made.Add((l.Outer.Pts, [.. l.Holes.Select(h => (IReadOnlyList<Vec2>)h.Pts)]));
                    }
                }
                var n = 0;
                foreach (var (outer, inside) in made.OrderBy(x => x.Outer.Min(q => q.Y)).ThenBy(x => x.Outer.Min(q => q.X)))
                {
                    if (outer.Max(p => p.X) - outer.Min(p => p.X) < MinCell || outer.Max(p => p.Y) - outer.Min(p => p.Y) < MinCell) continue;
                    if (Math.Abs(Polygon2.SignedArea(outer)) - inside.Sum(h => Math.Abs(Polygon2.SignedArea(h))) < 1e-6) continue;
                    pieces.Add(new("panel", K(key, n++), Outline: outer, Depth: ps != null && ps.Kind != "louvre" ? ps.Thickness : thickness, Offset: panelAt + (ps?.Offset ?? 0), Infill: kind,
                        Holes: inside.Count > 0 ? inside : null, PanelSpec: ps));
                }
            }

        // The boundary members: along each edge of the outline, between it and the inner outline (mitred where they meet); round each hole.
        if (spec.Edge)
        {
            void Band(string key, IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b, int k)
            {
                var n = a.Count;
                var quad = new List<Vec2> { a[k], a[(k + 1) % n], b[(k + 1) % n], b[k] };
                if (Math.Abs(Polygon2.SignedArea(quad)) < 1e-6) return;
                var outline = Polygon2.SignedArea(quad) >= 0 ? quad : [.. Enumerable.Reverse(quad)];
                // With a style of its own (U1: a profile, a place), swept along its band's middle line as a member.
                if (HasStyle("edge", key))
                {
                    var (sec, place) = Styled("edge", key, boundary, boundary.Place);
                    pieces.Add(new("edge", key, (a[k] + b[k]) * 0.5, (a[(k + 1) % n] + b[(k + 1) % n]) * 0.5, sec, place, Outline: outline, Depth: boundary.Depth, Offset: boundary.Offset, Swept: true));
                    return;
                }
                pieces.Add(new("edge", key, a[k], a[(k + 1) % n], boundary, Outline: outline, Depth: boundary.Depth, Offset: boundary.Offset));
            }
            for (var k = 0; k < ring.Count; k++) Band($"edge:{(edgeLabels != null && k < edgeLabels.Count ? edgeLabels[k] : $"{k}")}", ring, inner, k);
            for (var h = 0; h < holeRings.Count; h++)
                for (var k = 0; k < holeRings[h].Count; k++) Band($"hole:{h}:{k}", holeOuter[h], holeRings[h], k);
        }

        // Posts: at the outline's corners (in plan, set in by half their size) and, every n-th line along, under the ends of its members;
        // down to the storey's floor, their tops under the members, following the slope.
        if (s.Posts is { } size)
        {
            var below = stacked ? (alongU ? spec.Mullion.Depth : spec.Transom.Depth) : Math.Max(Math.Max(spec.Mullion.Depth, spec.Transom.Depth), spec.Edge ? boundary.Depth : 0) / 2;
            var placed = new List<Vec2>();
            void Post(string key, Vec2 c)
            {
                if (placed.Any(q => (q - c).Length < size)) return;
                placed.Add(c);
                var (d, w) = (plane.Along * (size / 2), plane.Along.Perp * (size / 2));
                var square = new List<Vec2> { c - d - w, c + d - w, c + d + w, c - d + w };
                // A post with a style of its own (U1): its profile or place, up from the floor.
                var swept = HasStyle("post", key);
                var (sec, place) = swept ? Styled("post", key, new CurtainSection(size, size), null) : (new CurtainSection(size, size), null);
                pieces.Add(new("post", key, Section: sec, Place: place, Outline: square, Top: plane.ZAt(c) - plane.Upright(below), Depth: below, Swept: swept));
            }
            var planCcw = Polygon2.SignedArea(contour) >= 0;
            var at = Polygon2.Offset(contour, [planCcw ? -size / 2 : size / 2]);
            for (var k = 0; k < at.Length; k++) Post($"post:{k}", at[k]);
            if (s.PostEvery > 0)
                foreach (var m in pieces.Where(p => p.Role == "mullion").ToList())
                {
                    var line = m.Key.Split(':')[1].Split('/')[0];
                    var i = uL.ToList().IndexOf(line);
                    if (i < 0 || i % s.PostEvery != 0 || m.Length < size) continue;
                    var t = (m.To - m.From) * (1 / m.Length);
                    var ends = new[] { m.From + t * (size / 2), m.To - t * (size / 2) };
                    for (var k = 0; k < 2; k++) Post($"post:{m.Key[8..]}:{k}", plane.At(ends[k].X, ends[k].Y).Xy);
                }
        }
        return new CurtainSystemLayout(u, v, uL, vL, pieces, ring, problems);
    }

    /// <summary>
    /// A body's upward planar face under a plan point (S6): the highest triangle looking up there, and every triangle looking up in its
    /// plane (within a millimetre) that touches it, joined into the face's outline and holes in plan; its normal and its height.
    /// </summary>
    public static (List<Vec2> Outline, List<List<Vec2>> Holes, Vec3 Normal, Func<Vec2, double> Z)? FaceAt(IReadOnlyList<BodySampler.Tri> tris, Vec2 at)
    {
        BodySampler.Tri? top = null;
        var best = double.NegativeInfinity;
        foreach (var t in tris)
            if (t.Up && BodySampler.ZAt(t, at) is { } z && z > best) (best, top) = (z, t);
        if (top == null) return null;
        var n = Vec3.Cross(top.B - top.A, top.C - top.A);
        n = n * (1 / n.Length);
        if (n.Z < 0) n = -n;
        if (n.Z < 0.17) return null;
        var d = Vec3.Dot(n, top.A);
        bool Coplanar(BodySampler.Tri t)
        {
            if (!t.Up) return false;
            var m = Vec3.Cross(t.B - t.A, t.C - t.A);
            if (m.Length < 1e-12) return false;
            m = m * (1 / m.Length);
            if (m.Z < 0) m = -m;
            return Vec3.Dot(m, n) > 1 - 1e-6 && Math.Abs(Vec3.Dot(n, t.A) - d) < 1e-3;
        }
        var flat = tris.Where(Coplanar).ToList();
        var segs = new List<RegionBooleans.Seg>();
        for (var k = 0; k < flat.Count; k++)
        {
            var (p, q, r) = (flat[k].A.Xy, flat[k].B.Xy, flat[k].C.Xy);
            if (Math.Abs(Vec2.Cross(q - p, r - p)) < 1e-10) continue;
            segs.Add(new(p, q, 0, k)); segs.Add(new(q, r, 0, k)); segs.Add(new(r, p, 0, k));
        }
        var regions = RegionBooleans.Apply(segs, flat.Count, RegionBooleans.Op.Union, 1e-6);
        var region = regions.FirstOrDefault(g => Polygon2.Contains(g.Outer.Pts, at, 1e-6) && !g.Holes.Any(h => Polygon2.Contains(h.Pts, at))) ?? regions.FirstOrDefault();
        if (region == null) return null;
        static List<Vec2> Clean(List<Vec2> r)
        {
            // Corners in a straight line (the triangles' seams) dropped.
            var o = new List<Vec2>(r);
            for (var changed = true; changed && o.Count > 3;)
            {
                changed = false;
                for (var i = 0; i < o.Count && o.Count > 3; i++)
                {
                    var (a, b, c) = (o[(i + o.Count - 1) % o.Count], o[i], o[(i + 1) % o.Count]);
                    if (Math.Abs(Vec2.Cross(b - a, c - b)) < 1e-9 * Math.Max(1, (c - a).Length)) { o.RemoveAt(i); changed = true; break; }
                }
            }
            return o;
        }
        double Z(Vec2 q) => (d - n.X * q.X - n.Y * q.Y) / n.Z;
        return (Clean(region.Outer.Pts), [.. region.Holes.Select(h => Clean(h.Pts))], n, Z);
    }

    /// <summary>Whether a ring turns one way at every corner.</summary>
    static bool Convex(IReadOnlyList<Vec2> r)
    {
        var sign = 0;
        for (var i = 0; i < r.Count; i++)
        {
            var c = Vec2.Cross(r[(i + 1) % r.Count] - r[i], r[(i + 2) % r.Count] - r[(i + 1) % r.Count]);
            if (Math.Abs(c) < 1e-12) continue;
            var sg = Math.Sign(c);
            if (sign != 0 && sg != sign) return false;
            sign = sg;
        }
        return true;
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
        var along = plane.GU * t.X + plane.GV * t.Y;
        var across = plane.GU * -t.Y + plane.GV * t.X;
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
        "edge" when p.Swept => Member(plane, p),
        "post" when p.Swept => StyledPost(plane, p, floor),
        "post" => Post(plane, p, floor),
        _ => Prism.Extrude(p.Outline!.Select(q => plane.At(q.X, q.Y, p.Offset - p.Depth / 2)).ToList(),
            p.Holes?.Select(h => (IReadOnlyList<Vec3>)h.Select(q => plane.At(q.X, q.Y, p.Offset - p.Depth / 2)).ToList()).ToList(), plane.N * p.Depth, p.Role),
    };

    /// <summary>
    /// A post: its square in plan from the floor up to the members' underside, its top following the slope (S5): its side seen along
    /// the reference edge (the slope's fall across it) swept along that edge by its size. Null when it would stand under 50 mm.
    /// </summary>
    static Solid? Post(CurtainPlane plane, CurtainSystemPiece p, double floor)
    {
        var sq = p.Outline!;
        var c = new Vec2(sq.Average(q => q.X), sq.Average(q => q.Y));
        var size = p.Section.Width;
        double Top(Vec2 q) => plane.ZAt(q) - plane.Upright(p.Depth);
        var (w0, w1) = (c - plane.In * (size / 2), c + plane.In * (size / 2));
        if (Math.Min(Top(w0), Top(w1)) - floor < 0.05) return null;
        var start = -plane.Along * (size / 2);
        Vec3 At(Vec2 q, double z) => new(q.X + start.X, q.Y + start.Y, z);
        var side = new List<Vec3> { At(w0, floor), At(w1, floor), At(w1, Top(w1)), At(w0, Top(w0)) };
        return Prism.Extrude(side, null, new Vec3(plane.Along.X, plane.Along.Y, 0) * size, "post");
    }

    /// <summary>
    /// A post with a style of its own (forum topic 420, U1): its profile (else its square) placed as its place says, x along the reference
    /// edge and y into the outline, up from the floor to the members' underside at its lower side.
    /// </summary>
    static Solid? StyledPost(CurtainPlane plane, CurtainSystemPiece p, double floor)
    {
        var sq = p.Outline!;
        var c = new Vec2(sq.Average(q => q.X), sq.Average(q => q.Y));
        var size = (sq[1] - sq[0]).Length;
        double Top(Vec2 q) => plane.ZAt(q) - plane.Upright(p.Depth);
        var height = Math.Min(Top(c - plane.In * (size / 2)), Top(c + plane.In * (size / 2))) - floor;
        if (height < 0.05) return null;
        var (w, d) = (p.Section.Width, p.Section.Depth);
        var outlines = MemberOutline.Of(p.Section.Profile);
        if (outlines.Count == 0) outlines = [new MemberOutline([new(-w / 2, -d / 2), new(w / 2, -d / 2), new(w / 2, d / 2), new(-w / 2, d / 2)], [])];
        if (p.Place is { IsDefault: false } place) outlines = place.Apply(outlines);
        Vec3 At(Vec2 q) { var o = c + plane.Along * q.X + plane.In * q.Y; return new Vec3(o.X, o.Y, floor); }
        var solids = outlines.Select(o => Prism.Extrude(o.Outer.Select(At).ToList(), o.Holes.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList(), new Vec3(0, 0, height), "post")).OfType<Solid>().ToList();
        return solids.Count > 0 ? Openings.Combine(solids, "post") : null;
    }

    /// <summary>A louvre panel in a system's cell (forum topic 420, U2): laid in the cell's bounding rectangle in the grid's terms, its blades cut to its outline.</summary>
    internal static CurtainLouvres.Laid LouvreLaid(CurtainSystemPiece p)
    {
        var o = p.Outline!;
        return CurtainLouvres.Lay(p.PanelSpec!, new CellRect(o.Min(q => q.X), o.Max(q => q.X), o.Min(q => q.Y), o.Max(q => q.Y)), o);
    }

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

    public static ElementGeometry Geometry(Entity e, IModelView m, IServices? services = null)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        var contour = Contour(e);
        if (type == null || contour.Count < 3) return new ElementGeometry([], Diagnostics: ["The curtain system has no outline or no type."]);
        var spec = CurtainSpec.From(type.Attrs["spec"]);
        var s = CurtainSystemSettings.From(type.Attrs["system"]);
        var plane = PlaneOf(m, e);
        var cells = e.Attrs[CellsKey] as JsonObject;
        var (built, labels) = Built(e);
        var layout = Lay(spec, s, plane, built, cells, Holes(e), e.Attrs[StylesKey] as JsonObject, labels, id => CurtainCells.PanelSpecOf(m, id));
        var problems = layout.Problems.ToList();
        var floor = Spatial.Base(m, e);
        string? Mat(string? name) => name != null ? Materials.Find(m, name)?.Id : null;
        var frameMat = Mat(spec.FrameMaterial);
        var frameColor = frameMat != null ? Materials.ColorOf(m, frameMat) : spec.FrameColor;
        var glassMat = Mat(spec.GlassMaterial);
        var opaqueMat = Mat(spec.OpaqueMaterial);
        var parts = new List<GeometryPart>();
        var plan = new List<PlanItem>();
        var cut = floor + Openings.PlanCut;
        void Plan(Solid solid, IReadOnlyList<Vec2>? outline = null, IReadOnlyList<IReadOnlyList<Vec2>>? holes = null)
        {
            // In plan, from the body: what the plan's cut crosses as cut, what lies under it as seen, what is over it as overhead.
            var (z0, z1) = (solid.Vertices.Min(q => q.Z), solid.Vertices.Max(q => q.Z));
            var hull = outline != null ? outline.Select(q => plane.At(q.X, q.Y).Xy).ToArray() : Polygon2.ConvexHull(solid.Vertices.Select(q => q.Xy));
            if (hull.Length < 3) return;
            var planKind = z0 <= cut && z1 >= cut ? "heavy" : z1 < cut ? "symbol" : "overhead";
            plan.Add(new PlanItem(planKind, true, hull));
            foreach (var h in holes ?? []) plan.Add(new PlanItem(planKind, true, [.. h.Select(q => plane.At(q.X, q.Y).Xy)]));
        }
        foreach (var p in layout.Pieces)
        {
            // A louvre panel (forum topic 420, U2): its blades and carriers, laid by LouvreBanks in the cell, up the slope.
            if (p.Role == "panel" && p.Infill == "louvre" && p.PanelSpec is { } louvre)
            {
                var laid = LouvreLaid(p);
                if (laid.Problem != null) { problems.Add($"{p.Key}: {laid.Problem}"); continue; }
                var at = p.Offset - louvre.Offset;
                var glassBlade = louvre.LouvreOf.Blade == "glass";
                var bladeMat = glassBlade ? Mat(louvre.Material) ?? glassMat : Mat(louvre.Material) ?? frameMat;
                var bladeColor = bladeMat != null ? Materials.ColorOf(m, bladeMat) : glassBlade ? spec.GlassColor : frameColor;
                foreach (var (role, k, body) in CurtainLouvres.Solids(laid, (x, y, up) => plane.At(x, up, at + y)))
                {
                    parts.Add(new GeometryPart(role == "blade" ? "Louvre blade" : "Louvre carrier", role == "blade" ? bladeColor : frameColor, body, role == "blade" ? bladeMat : frameMat,
                        $"{p.Key}:{role}:{k}") { Ifc = CurtainLouvres.IfcOf(role) });
                    Plan(body);
                }
                continue;
            }
            if (Body(plane, p, floor) is not { } solid) continue;
            var kind = p.Role == "panel" ? p.Infill : null;
            var (mat, color) = kind switch
            {
                "glass" => (glassMat, glassMat != null ? Materials.ColorOf(m, glassMat) : spec.GlassColor),
                "opaque" => (opaqueMat, opaqueMat != null ? Materials.ColorOf(m, opaqueMat) : spec.OpaqueColor),
                _ => (frameMat, frameColor),
            };
            // A panel of a curtain panel type with a material of its own (U2).
            if (p.PanelSpec?.Material is { } own && Mat(own) is { } ownMat) (mat, color) = (ownMat, Materials.ColorOf(m, ownMat));
            parts.Add(new GeometryPart(NameOf(p.Role, s, kind ?? ""), color, solid, mat, p.Key) { Ifc = PartKind(p.Role, s) });
            Plan(solid, p.Role == "panel" || p.Role == "edge" ? p.Outline : null, p.Holes);
        }
        // The outline, where a click picks it; the slope arrow with its pitch, up from the reference edge's middle.
        plan.Insert(0, new PlanItem("hit", true, built));
        var pitch = e.Num("pitch");
        if (pitch > 0.01 && layout.Ring.Count >= 3)
        {
            var depth = built.Max(q => Vec2.Dot(q - plane.A, plane.In)) - built.Min(q => Vec2.Dot(q - plane.A, plane.In));
            var r = (int)e.Num("refEdge") % contour.Count;
            var length = Math.Min(1.5, depth * 0.6);
            var mid = ArrowAt(contour[r], contour[(r + 1) % contour.Count], plane, layout, length);
            var tip = mid + plane.In * (length + 0.1);
            var tail = mid + plane.In * 0.1;
            var kind = plane.ZAt(mid) > cut ? "overhead" : "symbol";
            plan.Add(new PlanItem(kind, false, [tail, tip]));
            plan.Add(new PlanItem(kind, false, [tip - plane.In * 0.15 + plane.Along * 0.06, tip, tip - plane.In * 0.15 - plane.Along * 0.06]));
            plan.Add(new PlanItem("text", false, [tail + plane.Along * 0.12]) { Text = $"{Math.Round(pitch, 1)}°", TextHeight = 0.15, TextAngle = Math.Atan2(plane.In.Y, plane.In.X) * 180 / Math.PI });
        }
        return new ElementGeometry(parts, plan, contour, problems.Count > 0 ? problems : null);
    }

    /// <summary>
    /// Where along the reference edge the slope arrow stands: off the members' lines (decision 1466), the place near the edge's middle
    /// farthest from every member up the slope that the arrow would run along (in plan), so no mullion hides it.
    /// </summary>
    static Vec2 ArrowAt(Vec2 a, Vec2 b, CurtainPlane plane, CurtainSystemLayout layout, double length)
    {
        var lines = layout.Pieces.Where(p => p.Role is "mullion" or "transom" or "edge").Select(p => (plane.At(p.From.X, p.From.Y).Xy, plane.At(p.To.X, p.To.Y).Xy, p.Section.Width / 2)).ToList();
        static double Dist(Vec2 q, Vec2 s, Vec2 t)
        {
            var d = t - s;
            var l2 = Vec2.Dot(d, d);
            var k = l2 < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(q - s, d) / l2, 0, 1);
            return (q - (s + d * k)).Length;
        }
        Vec2 best = (a + b) * 0.5;
        var score = double.NegativeInfinity;
        for (var k = 0; k <= 30; k++)
        {
            var f = 0.2 + 0.6 * k / 30;
            var at = a + (b - a) * f;
            var clear = double.PositiveInfinity;
            foreach (var x in new[] { 0.1, 0.1 + length / 2, 0.1 + length })
            {
                var q = at + plane.In * x;
                foreach (var (s, t, half) in lines) clear = Math.Min(clear, Dist(q, s, t) - half);
            }
            // Clear of the members by 50 mm is enough; then the nearer the middle the better.
            var sc = Math.Min(clear, 0.05) - Math.Abs(f - 0.5) * 1e-3;
            if (sc > score) (score, best) = (sc, at);
        }
        return best;
    }

    // ─── Quantities ─────────────────────────────────────────────────────────

    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var contour = Contour(e);
        if (contour.Count < 3 || m.RelatingOf(e.Id, IfcClass.RelDefinesByType) is not { } type) yield break;
        var spec = CurtainSpec.From(type.Attrs["spec"]);
        var s = CurtainSystemSettings.From(type.Attrs["system"]);
        var plane = PlaneOf(m, e);
        var (built, labels) = Built(e);
        var holes = Holes(e);
        var layout = Lay(spec, s, plane, built, e.Attrs[CellsKey] as JsonObject, holes, e.Attrs[StylesKey] as JsonObject, labels, id => CurtainCells.PanelSpecOf(m, id));
        var planArea = ArcOutline.AreaOf(e) - holes.Sum(h => Math.Abs(Polygon2.SignedArea(h)));
        var pitch = e.Num("pitch");
        // In the plane: the plan's area over the cosine of the pitch (the plane's projection).
        var trueArea = planArea / Math.Cos(Math.Clamp(pitch, 0, 80) * Math.PI / 180);
        // Lapin's own set: IFC has none for a curtain system (and the Qto_ prefix is IFC's).
        yield return new QuantitySet("Lapin_CurtainSystemQuantities",
        [
            new("PlanArea", planArea, "AREA", "Plan area"),
            new("TrueArea", trueArea, "AREA", "True area"),
            new("Perimeter", ArcOutline.PerimeterOf(e) + holes.Sum(h => Polygon2.Perimeter(h)), "LENGTH"),
            new("Pitch", pitch, "REAL", "Pitch (°)"),
        ]);
        var floor = Spatial.Base(m, e);
        var members = layout.Pieces.Where(p => p.Role is "mullion" or "transom").ToList();
        var panels = layout.Pieces.Where(p => p.Role == "panel" && p.Infill != "louvre").ToList();
        var louvres = layout.Pieces.Where(p => p.Role == "panel" && p.Infill == "louvre" && p.PanelSpec != null).Select(LouvreLaid).Where(x => x.Problem == null).ToList();
        var posts = layout.Pieces.Where(p => p.Role == "post" && p.Top - floor > 0.05).ToList();
        var edges = layout.Pieces.Where(p => p.Role == "edge").ToList();
        double PanelArea(CurtainSystemPiece p) => Math.Abs(Polygon2.SignedArea(p.Outline!)) - (p.Holes ?? []).Sum(h => Math.Abs(Polygon2.SignedArea(h)));
        var panelArea = panels.Sum(PanelArea);
        // Open: the area no panel covers, less what the members cover seen square to the plane (a louvre blade turned θ covers its width × cos θ).
        double Cover(CurtainSystemPiece p)
        {
            var turn = (p.Place?.Rotate ?? 0) * Math.PI / 180;
            var (w, d) = (p.Section.Width, p.Section.Depth);
            return p.Length * (Math.Abs(w * Math.Cos(turn)) + Math.Abs(d * Math.Sin(turn)));
        }
        // Where members cross (stacked), the shadow of one falls on the other: counted once by the cells between the lines.
        var covered = panelArea + edges.Sum(PanelArea) + members.Sum(Cover) + louvres.Sum(x => (x.Bank.Cell.X1 - x.Bank.Cell.X0) * (x.Bank.Cell.Z1 - x.Bank.Cell.Z0) - x.FreeArea);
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
        // Louvre panels (forum topic 420, U2): their blades, length, area and free ventilation area.
        if (louvres.Count > 0)
        {
            q.Add(new("LouvrePanels", louvres.Count, "COUNT", "Louvre panels"));
            q.Add(new("LouvreBlades", louvres.Sum(x => x.Blades.Count), "COUNT", "Louvre blades"));
            q.Add(new("LouvreBladeLength", louvres.Sum(x => x.BladeLength), "LENGTH", "Louvre blade length"));
            q.Add(new("LouvreBladeArea", louvres.Sum(x => x.BladeArea), "AREA", "Louvre blade area"));
            q.Add(new("LouvreFreeArea", louvres.Sum(x => x.FreeArea), "AREA", "Louvre free area"));
        }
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
