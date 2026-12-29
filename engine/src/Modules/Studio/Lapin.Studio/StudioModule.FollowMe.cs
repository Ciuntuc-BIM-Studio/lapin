using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Stage C of the 3D sketch (docs/plan-studio-sketch.md, decision 376): Follow Me, SketchUp's sweep of a face along
/// edges, and the tape measure's guides.
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>The class of a guide: a line or a point the sketch tools snap to, kept in the project, never exported or printed.</summary>
    public const string GuideClass = "LapinGuide";

    static void RegisterFollowMe(IModuleRegistry r)
    {
        r.Class(new(GuideClass, "Guide", [], "#7a5cc2", Kind: "resource", Template: false));
        r.Command("followMe", "Follow Me", FollowMe);
        // {a: [x, y, z], b?: [x, y, z]}: a guide line through a and b (endless), or a guide point at a.
        r.Command("addGuide", "Guide", (ctx, a) =>
        {
            var p = Features.P(a["a"]) ?? throw new CommandException("A guide needs a point.");
            var attrs = new JsonObject { ["a"] = Features.J(p) };
            if (Features.P(a["b"]) is { } q)
            {
                if ((q - p).Length < 1e-6) throw new CommandException("A guide line needs two points apart.");
                attrs["b"] = Features.J(q);
            }
            var n = ctx.Model.OfClass(GuideClass).Count() + 1;
            var e = new Entity(ctx.NewId(), GuideClass, attrs["b"] != null ? $"Guide {n}" : $"Guide point {n}", attrs);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id };
        });
        r.Command("clearGuides", "Erase guides", (ctx, _) =>
        {
            var ids = ctx.Model.OfClass(GuideClass).Select(e => e.Id).ToList();
            foreach (var id in ids) ctx.Remove(id);
            return new JsonObject { ["removed"] = ids.Count };
        });
    }

    /// <summary>
    /// Follow Me: <c>{profile, path, upright?, hidePath?, class?, name?}</c>. The profile: <c>{id, point, normal}</c> a face picked
    /// (or its region), sketched on its plane; <c>{sketchId}</c> a closed drafted outline (a custom sketch, on any view); or
    /// <c>{catalog, params} | {profileId} | {section}</c> a ready-made one (the profiles' catalogue, a project profile, a steel
    /// section of the built-in library: forum topic 381, decision 1177), placed square to the path at its start, its v up, turned
    /// by <c>rotation</c> (°). The path: <c>{id}</c> a drafted line, polyline, arc, circle or spline, or a 3D path;
    /// <c>{face: {id, point, normal}}</c> the outline of that face, or of its region; <c>{edges: [[a, b]…]}</c> model edges joined
    /// end to end, or <c>{points, smooth?}</c>, made a 3D path. One Studio solid sweeps the profile along the path
    /// (<see cref="Solids.FollowMe"/>), following both; <c>upright</c> keeps the section's up the world's up all along (no twist).
    /// </summary>
    static JsonNode? FollowMe(ICommandContext ctx, JsonObject a)
    {
        var pr = a["profile"] as JsonObject ?? throw new CommandException("Pick the face to sweep, or give the profile.");
        string pathId;
        Entity? host = null;
        if (a["path"] is JsonObject path && (string?)path["id"] is { } pid && path["face"] == null)
        {
            if (ctx.Model.Get(pid) is { Class: Path3DClass } p3) pathId = p3.Id;
            else
            {
                var d = Drafts.Require(ctx.Model, pid, editable: false);
                if (Drafts.ShapeOf(d) is not (Line or Polyline or Arc or Circle or Spline)) throw new CommandException("A path is a line, a polyline, an arc, a circle or a spline, drafted or in 3D.");
                pathId = d.Id;
            }
        }
        else if (a["path"]?["face"] is JsonObject pf)
        {
            var (pe, ps, pp, pn) = RequirePick(ctx, pf, "the face whose edges are the path");
            var f2 = BrepPick.Face(ps, pp, pn) ?? throw new CommandException("There is no flat face there for the path.");
            pathId = Sketch(ctx, pe, f2, RegionOnFace(ctx.Model, f2, pp)?.Outline ?? f2.Outer.ToList()).Id;
            host = pe;
        }
        else if (a["path"] is JsonObject made && (made["edges"] is JsonArray || made["points"] is JsonArray))
            pathId = AddPath3D(ctx, made).Id;
        else throw new CommandException("Pick the path: a drafted line, a 3D path, edges of the model, or a face whose edges it follows.");

        JsonObject r;
        if (pr["catalog"] != null || pr["profileId"] != null || pr["section"] != null || pr["rings"] != null)
        {
            r = LibraryFollowMe(ctx, pr, pathId, a);
        }
        else
        {
            string profileId;
            if ((string?)pr["sketchId"] is { } sid) profileId = Drafts.Require(ctx.Model, sid, editable: false).Id;
            else
            {
                var (e, solids, p, n) = RequirePick(ctx, pr, "the face to sweep");
                var face = BrepPick.Face(solids, p, n) ?? throw new CommandException("There is no flat face there: Follow Me sweeps a flat face.");
                var outline = RegionOnFace(ctx.Model, face, p)?.Outline ?? face.Outer.ToList();
                profileId = Sketch(ctx, e, face, outline).Id;
                host = e;
            }
            var args = new JsonObject { ["profileId"] = profileId, ["pathId"] = pathId, ["name"] = a["name"]?.DeepClone(), ["class"] = a["class"]?.DeepClone() };
            if (host != null && Spatial.StoreyOf(ctx.Model, host.Id)?.Id is { } storey) args["storeyId"] = storey;
            r = Create(ctx, args, "followMe")!.AsObject();
            r["profileId"] = profileId;
            // A sketch picked that does not stand at the path's start: slid or placed there (forum topic 613); a face's stands on it.
            if (pr["sketchId"] != null) PlaceProfile(ctx, ctx.Model.Get((string)r["id"]!)!, (string?)a[ProfileAtKey]);
        }
        r["pathId"] = pathId;
        var made2 = ctx.Model.Get((string)r["id"]!)!;
        var attrs = made2.CloneAttrs();
        if (Flag(a["upright"])) attrs["upright"] = true;
        ProfileOptions(attrs, a);
        ctx.Replace(made2.With(attrs: attrs));
        if (Flag(a["hidePath"])) HidePath(ctx, made2.Id, true);
        // A section that cannot turn a corner of the path (decision 4215): the command refused, saying where, not a folded body.
        if (ctx.Query.Geometry(made2.Id) is { Parts.Count: 0, Diagnostics: { } why } && why.FirstOrDefault(x => x.StartsWith(Solids.FoldPrefix, StringComparison.Ordinal)) is { } fold)
            throw new CommandException(fold);
        return r;
    }

    /// <summary>The solid's path hidden or shown again, as the <c>hidePath</c> command does.</summary>
    static void HidePath(ICommandContext ctx, string solidId, bool hide)
    {
        var e = ctx.Model.Get(solidId)!;
        var attrs = e.CloneAttrs();
        if (hide) attrs["hidePath"] = true; else attrs.Remove("hidePath");
        ctx.Replace(e.With(attrs: attrs));
        if (ctx.Model.Get(e.Str("guide") ?? "") is not { } path) return;
        var still = hide || Classes.SelectMany(ctx.Model.OfClass).Any(s => s.Id != e.Id && s.Str("guide") == path.Id && Flag(s.Attrs["hidePath"]));
        var pa = path.CloneAttrs();
        if (still) pa[HiddenKey] = true; else pa.Remove(HiddenKey);
        ctx.Replace(path.With(attrs: pa));
    }

    /// <summary>
    /// A ready-made profile's rings (u, v; the outer first): a catalogue profile or a project profile (<see cref="Profiles.FromArgs"/>),
    /// a steel section of the built-in library by name, or rings given.
    /// </summary>
    static (string Name, List<List<Vec2>> Rings) LibraryRings(ICommandContext ctx, JsonObject pr)
    {
        if ((string?)pr["section"] is { Length: > 0 } sec)
        {
            var sp = Lapin.Platform.ProfileLibraries.BuiltInProfiles.Find(sec) ?? throw new CommandException($"The profile library has no section „{sec}”.");
            return (sp.Name, sp.Outline().Select(x => x.ToList()).ToList());
        }
        if (pr["rings"] is JsonArray given)
        {
            var rings = given.OfType<JsonArray>().Select(x => x.Select(Args.TryPoint).OfType<Vec2>().ToList()).Where(x => x.Count >= 3).ToList();
            if (rings.Count == 0) throw new CommandException("A profile's rings are [[[u, v], …], …], the outer first.");
            return ((string?)pr["name"] ?? "Profile", rings);
        }
        var (shape, _) = Profiles.FromArgs(ctx, pr) ?? throw new CommandException("Which profile?");
        return (shape.Name, [shape.Outline()]);
    }

    /// <summary>A Follow Me solid of a ready-made profile: the profile kept on it (a copy), the path its guide.</summary>
    static JsonObject LibraryFollowMe(ICommandContext ctx, JsonObject pr, string? pathId, JsonObject a, JsonArray? refs = null)
    {
        var (name, rings) = LibraryRings(ctx, pr);
        var lib = new JsonObject
        {
            ["name"] = name,
            ["rings"] = new JsonArray(rings.Select(r => (JsonNode)new JsonArray(r.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9))).ToArray())).ToArray()),
        };
        if (Json.Number(pr["rotation"]) is { } rot && Math.Abs(rot) > 1e-9) lib["rotation"] = rot;
        var (cls, exportAs) = ClassOf((string?)a["class"]);
        var attrs = new JsonObject { ["operation"] = "followMe", [LibraryKey] = lib };
        // Along edges of other elements (forum topic 613): kept and followed, as a drafted profile's sweep is.
        if (refs != null) attrs[PathRefKey] = refs.DeepClone(); else attrs["guide"] = pathId;
        if (exportAs != null) attrs["exportAs"] = exportAs;
        var label = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{name} {ctx.Model.OfClass(cls).Count() + 1}";
        var e = new Entity(ctx.NewId(), cls, label, attrs);
        ctx.Add(e);
        var path = ctx.Model.Get(refs != null ? (string?)refs[0]?["id"] ?? "" : pathId ?? "");
        var storey = (string?)a["storeyId"] ?? (path == null ? null : Spatial.StoreyOf(ctx.Model, path.Id)?.Id ?? (path.Str("viewId") is { } vid && Views.Find(ctx.Model, vid)?.Str("storeyId") is { } vs ? vs : null))
            ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        Spatial.Contain(ctx, storey, e.Id);
        return new JsonObject { ["id"] = e.Id };
    }

    /// <summary>
    /// The body of a Follow Me solid of a ready-made profile (decision 1177): the rings placed square to the path at its start (u level,
    /// across the path to its left; v up, or along the world's y when the path starts straight up), swept along the path.
    /// </summary>
    static (Solid? Solid, string? Problem) LibraryBody(Entity e, IModelView m, IServices? services)
    {
        if (e.Attrs[LibraryKey] is not JsonObject lib || lib["rings"] is not JsonArray rj) return (null, "The profile is missing.");
        var rings = rj.OfType<JsonArray>().Select(x => x.Select(Args.TryPoint).OfType<Vec2>().ToList()).Where(x => x.Count >= 3).ToList();
        if (rings.Count == 0) return (null, "The profile is missing.");
        var (path, problem) = FollowedLine(m, services, e);
        if (path == null) return (null, problem);
        // Placed since (moved with the element whose edges it runs along): the path taken back into the solid's own place first.
        if (e.Attrs[PathRefKey] is JsonArray && Placed(e) is { } xf) path = [.. path.Select(q => Unplaced(xf, q))];
        var line = new List<Vec3>();
        foreach (var p in path) if (line.Count == 0 || (p - line[^1]).Length > 1e-9) line.Add(p);
        if (line.Count < 2) return (null, "The path needs two points at least.");
        // Turned by the library's rotation and the solid's own turn, mirrored and moved as the solid says (forum topic 613).
        var place = AtStart(line, e, Json.Number(lib["rotation"]) ?? 0, new Vec2(0, 0));
        List<Vec3> W(List<Vec2> ring) => [.. ring.Select(place)];
        var shape = new Solids.SweepShape { Upright = Flag(e.Attrs["upright"]) };
        var fm = Solids.FollowMe(W(rings[0]), [.. rings.Skip(1).Select(h => (IReadOnlyList<Vec3>)W(h))], line, shape, Vec3.UnitZ);
        return (fm.Solid, fm.Problem);
    }

    /// <summary>A face's outline (or region) drafted as a closed polyline on the face's reference plane.</summary>
    static Entity Sketch(ICommandContext ctx, Entity e, BrepFace face, IReadOnlyList<Vec3> outline)
    {
        var view = PlaneOnFace(ctx, e, outline[0], face.Normal);
        var plane = RefPlanes.Of(view);
        var pts = outline.Select(q => plane.Local(q).At).ToList();
        if (Polygon2.SignedArea(pts) < 0) pts.Reverse();
        return Drafts.Add(ctx, view.Id, null, new Polyline(pts, true));
    }
}
