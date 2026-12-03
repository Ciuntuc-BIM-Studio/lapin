using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A 2D view made from a face of the 3D view's section box (in-app report #217, decision 1058): right-click a face's
/// handle → a section on a side face looking into the box, as deep as the box and cropped to its face; an elevation on a
/// side face that looks north, south, east or west, its marker on the face, as far as the face reaches and as deep as the
/// box; a plan cut at the top face seeing down to the bottom, or a ceiling plan cut at the bottom face seeing up to the
/// top, each on the storey the face stands in (its level's offset), turned the way the box is and cropped to it. One
/// undo step; the views are ordinary ones (their line, range and crop edited as any other's), the box is not kept on them.
/// </summary>
public static class SectionBoxViews
{
    /// <summary>A view made from the box: never a level's own floor plan (<see cref="StoreyPlans.IsFloorPlan"/>), whatever it is the first of.</summary>
    public const string Key = "fromSectionBox";

    public static readonly string[] Faces = ["x0", "x1", "y0", "y1", "z0", "z1"];
    public static readonly string[] Kinds = ["section", "elevation", "plan"];

    /// <summary>A box as a command gives it ({min, max, rot}, <see cref="Views.SectionBox"/>), with its corners in its own axes.</summary>
    public static View3dDrawings.Box BoxOf(JsonNode? n)
    {
        var o = Views.SectionBox(n);
        static Vec3 V(JsonNode? a) => new(Json.Number(a![0]) ?? 0, Json.Number(a[1]) ?? 0, Json.Number(a[2]) ?? 0);
        return new View3dDrawings.Box(V(o["min"]), V(o["max"]), Json.Number(o["rot"]) ?? 0);
    }

    static double At(Vec3 v, int k) => k switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    /// <summary>
    /// A side face's line in plan (its two ends, ordered so that a section drawn from the first to the second looks into
    /// the box), the plan direction it looks along, and the box's extent along it.
    /// </summary>
    public static (Vec2 A, Vec2 B, Vec2 Look, double Depth) SideOf(View3dDrawings.Box box, string face)
    {
        var k = face[0] == 'x' ? 0 : face[0] == 'y' ? 1 : throw new CommandException("A section or an elevation stands on a side face of the box.");
        var j = 1 - k;
        var onMax = face[1] == '1';
        var c = onMax ? At(box.Max, k) : At(box.Min, k);
        Vec3 P(double t) => k == 0 ? new Vec3(c, t, 0) : new Vec3(t, c, 0);
        var (p, q) = (box.ToWorld(P(At(box.Min, j))), box.ToWorld(P(At(box.Max, j))));
        var axis = box.ToWorld(k == 0 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0));
        var look = new Vec2(axis.X, axis.Y) * (onMax ? -1 : 1);
        // A section looks to the left of its line: its line runs along the look turned clockwise.
        var along = new Vec2(look.Y, -look.X);
        var (a, b) = (new Vec2(p.X, p.Y), new Vec2(q.X, q.Y));
        if (Vec2.Dot(b - a, along) < 0) (a, b) = (b, a);
        return (a, b, look, At(box.Max, k) - At(box.Min, k));
    }

    /// <summary>The compass side an elevation looking along <paramref name="look"/> is named for; null when it looks along none.</summary>
    public static string? DirectionOf(Vec2 look)
    {
        const double Tol = 1e-6;
        if (Math.Abs(look.X) < Tol) return look.Y > 0 ? "south" : "north";
        if (Math.Abs(look.Y) < Tol) return look.X > 0 ? "west" : "east";
        return null;
    }

    /// <summary>The storey a height stands in: the highest at or under it, else the lowest.</summary>
    static Entity StoreyAt(IModelView m, double z)
    {
        var storeys = Spatial.Storeys(m).OrderBy(s => s.Num("elevation")).ToList();
        if (storeys.Count == 0) throw new CommandException("The project has no storey.");
        return storeys.LastOrDefault(s => s.Num("elevation") <= z + 1e-6) ?? storeys[0];
    }

    static JsonObject CropOf(Vec2 min, Vec2 max) =>
        new ViewCrops.Crop(true, true, min, max, false, [ViewCrops.DefaultOffset, ViewCrops.DefaultOffset, ViewCrops.DefaultOffset, ViewCrops.DefaultOffset]).ToJson();

    static double Scale(IModelView m, string kind, JsonObject a) =>
        Json.Number(a["scale"]) ?? Standards.DefaultScaleOf(DraftingResources.Book(m), kind) ?? 100;

    /// <summary>The view a face makes, not yet in the model: its attributes and name.</summary>
    public static Entity Make(ICommandContext ctx, View3dDrawings.Box box, string face, string kind, JsonObject a)
    {
        var m = ctx.Model;
        if (!Faces.Contains(face)) throw new CommandException("A face of the box is x0, x1, y0, y1, z0 or z1.");
        var attrs = new JsonObject { ["kind"] = kind, ["scale"] = Scale(m, kind, a), [Key] = true };
        var name = (string?)a["name"] is { Length: > 0 } given ? given : null;
        var (z0, z1) = (box.Min.Z, box.Max.Z);
        switch (kind)
        {
            case "section":
            {
                var (p, q, _, depth) = SideOf(box, face);
                attrs[SectionPaths.LimitEndsKey] = true;
                SectionPaths.Set(m, ctx.Services, attrs, new JsonObject { ["start"] = new JsonArray(p.X, p.Y), ["end"] = new JsonArray(q.X, q.Y) }, create: true);
                attrs["depth"] = Math.Round(depth, 6);
                // The drawing's x runs along the line from its start, its y is the height (ViewSpec.Section).
                attrs[ViewCrops.Key] = CropOf(new Vec2(0, z0), new Vec2((q - p).Length, z1));
                name ??= $"Section {m.OfClass(Views.Class).Count(v => v.Str("kind") == "section") + 1}";
                break;
            }
            case "elevation":
            {
                var (p, q, look, depth) = SideOf(box, face);
                var dir = DirectionOf(look) ?? throw new CommandException("An elevation looks north, south, east or west: turn the box square to them, or make a section here.");
                attrs["direction"] = dir;
                // Its drawing's x measured along its right from the model's origin (originX 0), so the crop and the reach stay put.
                var right = new Vec2(look.Y, -look.X);
                var (lo, hi) = (Math.Min(Vec2.Dot(p, right), Vec2.Dot(q, right)), Math.Max(Vec2.Dot(p, right), Vec2.Dot(q, right)));
                attrs["originX"] = 0.0;
                attrs[ElevationMarkers.MinKey] = Math.Round(lo, 6);
                attrs[ElevationMarkers.MaxKey] = Math.Round(hi, 6);
                // Its marker on the face: inside the building it starts seeing there (decision 460).
                var faceAt = Vec2.Dot(p, look);
                attrs[ElevationMarkers.DepthKey] = Math.Round(faceAt, 6);
                attrs[ViewCrops.Key] = CropOf(new Vec2(lo, z0), new Vec2(hi, z1));
                name ??= $"{char.ToUpperInvariant(dir[0])}{dir[1..]} elevation (section box)";
                var draft = new Entity("", Views.Class, name, attrs);
                // Its depth from where it starts seeing: the face, or the model's front when the face stands before it.
                var from = Views.ModelFront(ctx.Query, draft) is { } front && front > faceAt ? front : faceAt;
                attrs["depth"] = Math.Round(Math.Max(faceAt + depth - from, 0.05), 6);
                break;
            }
            case "plan":
            {
                if (face is not ("z0" or "z1")) throw new CommandException("A plan is made from the top face of the box, a ceiling plan from its bottom face.");
                var up = face == "z0";
                var storey = StoreyAt(m, up ? z0 : z1);
                var elevation = storey.Num("elevation");
                attrs["storeyId"] = storey.Id;
                // Top face: cut there, seeing down to the bottom; bottom face: a ceiling plan cut there, seeing up to the top.
                var (cut, top, bottom) = up ? (z0 - elevation, z1 - elevation, z0 - elevation) : (z1 - elevation, z1 - elevation, z0 - elevation);
                attrs["cutHeight"] = Math.Round(cut, 6);
                attrs["viewRange"] = new ViewRange(new("self", Math.Round(top, 6)), new("self", Math.Round(bottom, 6)), new("self", Math.Round(bottom, 6))).ToJson();
                if (up) attrs["look"] = "up";
                // Turned the way the box is (decision 526), so its crop, square to the screen, is the box's own outline.
                var deg = Math.Round(Turning.Normalize(box.Rot * 180 / Math.PI), 9);
                if (Math.Abs(deg) > 1e-9) attrs["orientation"] = deg;
                attrs[ViewCrops.Key] = CropOf(new Vec2(box.Min.X, box.Min.Y), new Vec2(box.Max.X, box.Max.Y));
                name ??= up ? $"{storey.Name} ceiling (section box)" : $"{storey.Name} (section box)";
                break;
            }
            default: throw new CommandException("A face of the box makes a section, an elevation or a plan.");
        }
        if ((string?)a["discipline"] is { Length: > 0 } discipline) attrs["discipline"] = discipline;
        return new Entity(ctx.NewId(), Views.Class, name, attrs);
    }

    /// <summary>
    /// <c>view.fromSectionBox</c> {box: {min, max, rot}, face: x0|x1|y0|y1|z0|z1, kind: section|elevation|plan, name?, scale?}:
    /// the view made and added in one step; answers its id, kind and (a plan) its storey.
    /// </summary>
    public static void Register(IModuleRegistry r)
    {
        r.Command("view.fromSectionBox", "View from section box", (ctx, a) =>
        {
            var box = BoxOf(a["box"]);
            var face = (string?)a["face"] ?? throw new CommandException("Which face of the box?");
            var kind = (string?)a["kind"] ?? (face[0] == 'z' ? "plan" : "section");
            var v = Make(ctx, box, face, kind, a);
            ctx.Add(v);
            var o = new JsonObject { ["id"] = v.Id, ["kind"] = kind };
            if (v.Str("storeyId") is { } sid) o["storeyId"] = sid;
            return o;
        });
    }
}
