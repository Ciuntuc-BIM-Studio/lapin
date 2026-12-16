using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// Entourage (docs/plan-visualisation.md, stage 4): people and cars that give a site its scale, in 3D, in plans,
/// elevations and sections, on sheets. Each is a <c>LapinEntourage</c> at a point (<c>at</c>), turned by
/// <c>rotation</c> (degrees), standing on the ground (the terrain, else its storey) raised by <c>offset</c>, of a
/// <c>kind</c>, as tall as its <c>height</c> (the kind's when not set), its clothes or body in <c>color</c>.
/// <para>
/// The figures follow BimGo's entourage (Aussie BIM Guru, MIT-0; docs/acknowledgements.md): its people's proportions
/// (the head about 1/7.5 of the height, a child's 1/5.5), their joints and stances, and its cars' side profiles, there
/// drawn as pictures and here built as low-poly bodies: a person's limbs tapered from joint to joint, the torso in
/// rings, the head an ellipsoid under its hair; a car's profile carried across its width, its cabin glass under the
/// roof, its wheels.
/// </para>
/// In the local frame x runs to the right of a person (along a car, its front at +x), a person faces −y, z is up.
/// Exported as IfcBuildingElementProxy USERDEFINED "Entourage", and left out of an IFC export unless asked for.
/// <para>
/// A project may add kinds of its own from pictures (<see cref="KindClass"/>, PR #21, decision 468): a PNG or JPEG of
/// the project (<see cref="Images"/>) its height and width, a group (person, car, other). A figure of one names the kind's
/// id as its <c>kind</c> and stands as a thin card, the picture on its faces in 3D (a PNG's see-through pixels cut out),
/// its outline in plan, a flat rectangle in elevations and sections. The kind is a resource: never written to an IFC,
/// kept in the .lapin; one in use, or the picture one uses, is not deleted (<see cref="KindDeletion"/>).
/// </para>
/// <para>
/// A picture kind may be a billboard (in-app idea #312, decision 3727; docs/plan-visualisation.md §2.1): its <c>face</c> is
/// <c>upright</c> (the 3D view turns each figure about its foot's upright to face the camera: people, trees) or <c>camera</c>
/// (turned to face the camera every way); none, the card stands as it was placed. A billboard's plan symbol is a circle as wide
/// as the picture (it faces every way), and an elevation or a section sees its picture face on. The model keeps the turn it was
/// placed with: the IFC export, quantities and clash read that card.
/// </para>
/// </summary>
public static class Entourage
{
    public const string Class = "LapinEntourage";
    public const string ObjectType = "Entourage";

    /// <summary>A kind: its key, label, category (person or car), default height, length and width (a car's; a person's from the height) and main colour.</summary>
    public sealed record Kind(string Key, string Label, string Category, double Height, double Length, double Width, string Color);

    public static readonly IReadOnlyList<Kind> Kinds =
    [
        new("man", "Man standing", "person", 1.78, 0, 0, "#3e5c7a"),
        new("woman", "Woman walking", "person", 1.66, 0, 0, "#b5483b"),
        new("child", "Child", "person", 1.15, 0, 0, "#e0a93b"),
        new("phone", "Person on the phone", "person", 1.72, 0, 0, "#6b7f5a"),
        new("car", "Car", "car", 1.45, 4.6, 1.8, "#8c96a0"),
        new("suv", "SUV / van", "car", 1.85, 4.9, 1.95, "#5c6e7e"),
        // More kinds (GitHub #13, decision 1340): bigger vehicles share the cars' side profiles; bicycles stand on two wheels.
        new("van", "Van, rear doors open", "car", 2.1, 5.3, 2.0, "#e4e5e2"),
        new("truck", "Box truck", "car", 3.3, 7.5, 2.45, "#d9dcdf"),
        new("bus", "Bus", "car", 3.1, 12.0, 2.55, "#d0a43a"),
        new("bicycle", "Bicycle", "bike", 1.05, 1.77, 0.56, "#2f6f8f"),
        new("cyclist", "Cyclist", "bike", 1.68, 1.77, 0.56, "#c0503a"),
    ];

    public static Kind KindOf(Entity e) => Kinds.FirstOrDefault(k => k.Key == e.Str("kind")) ?? Kinds[0];
    public static Kind? Find(string? key) => Kinds.FirstOrDefault(k => k.Key == key);

    /// <summary>A kind of the project's own, made from one of its pictures.</summary>
    public const string KindClass = "LapinEntourageKind";

    /// <summary>The groups a picture kind belongs to: a car's rows are spaced and turned as cars, the others as people.</summary>
    public static readonly string[] Categories = ["person", "car", "plant", "animal", "other"];

    /// <summary>How a picture kind's figures face the camera in 3D: not at all (as placed), about the upright, or every way.</summary>
    public static readonly string[] Faces = ["none", "upright", "camera"];

    public const double PictureHeight = 1.75, PictureWidth = 0.7;

    /// <summary>A picture kind as a figure reads it: its id, name, picture, height and width (metres), group.</summary>
    public sealed record PictureKind(string Id, string Label, string ImageId, double Height, double Width, string Category, string Face = "none")
    {
        /// <summary>A billboard: it turns to the camera in 3D.</summary>
        public bool Billboard => Face != "none";
    }

    /// <summary>The picture kind a figure is of, or null (a built-in kind).</summary>
    public static PictureKind? PictureOf(IModelView m, Entity e) =>
        e.Str("kind") is { Length: > 0 } id && Find(id) == null && m.Get(id) is { Class: KindClass } k ? Picture(k) : null;

    public static PictureKind Picture(Entity k) => new(k.Id, k.Name, k.Str("image") ?? "",
        k.NumOrNull("height") is { } h && h >= 0.2 ? h : PictureHeight,
        k.NumOrNull("width") is { } w && w >= 0.1 ? w : PictureWidth,
        k.Str("category") is { } c && Categories.Contains(c) ? c : "person",
        k.Str("face") is { } fc && Faces.Contains(fc) ? fc : "none");

    /// <summary>How tall a figure of a built-in kind is: its own height, else its kind's. A picture kind's figures: <see cref="HeightOf(IModelView, Entity)"/>.</summary>
    public static double HeightOf(Entity e) => e.NumOrNull("height") is { } h && h > 0.2 ? h : KindOf(e).Height;

    /// <summary>How tall a figure is: its own height, else its kind's, a picture kind's too.</summary>
    public static double HeightOf(IModelView m, Entity e) =>
        e.NumOrNull("height") is { } h && h > 0.2 ? h : PictureOf(m, e)?.Height ?? KindOf(e).Height;

    static readonly string[] Skins = ["#e0b39a", "#c68e6a", "#8d5b3e", "#f1cdb3"];
    const string Shoes = "#2a2a2a", Glass = "#2e3a44", Tyre = "#1c1c1e", Rim = "#a9afb5";

    /// <summary>Where it stands and how it is turned: the local frame's mapping to the world.</summary>
    readonly record struct Frame(Vec2 At, double Z, double Cos, double Sin)
    {
        public Vec3 P(double x, double y, double z) => new(At.X + Cos * x - Sin * y, At.Y + Sin * x + Cos * y, Z + z);
        public Vec3 D(double x, double y, double z) => new(Cos * x - Sin * y, Sin * x + Cos * y, z);
        public Vec2 Q(double x, double y) => new(At.X + Cos * x - Sin * y, At.Y + Sin * x + Cos * y);
    }

    static Frame FrameOf(IModelView m, Entity e)
    {
        var at = Args.Point(e.Attrs["at"], "the entourage");
        var terrain = Plantings.TerrainFor(m, e);
        var ground = terrain?.ElevationAt(at.X, at.Y) ?? Spatial.Elevation(m, e);
        var r = e.Num("rotation") * Math.PI / 180;
        return new Frame(at, ground + e.Num("offset"), Math.Cos(r), Math.Sin(r));
    }

    static int StableHash(string s) { unchecked { var h = 2166136261u; foreach (var c in s) h = (h ^ c) * 16777619u; return (int)(h & 0x7fffffff); } }

    public static ElementGeometry? Geometry(Entity e, IModelView m)
    {
        var f = FrameOf(m, e);
        var g = PictureOf(m, e) is { } picture ? PictureGeometry(e, m, picture, f) : BodyGeometry(e, f);
        return e.Bool("mirror") ? Mirror(g, f) : g;
    }

    static ElementGeometry BodyGeometry(Entity e, Frame f)
    {
        var kind = KindOf(e);
        var color = HexColor.Read(e.Attrs["color"], kind.Color);
        var parts = new Dictionary<string, (string Color, List<Solid> Solids)>();
        void Add(string part, string col, Solid? s)
        {
            if (s == null) return;
            if (!parts.TryGetValue(part, out var p)) parts[part] = p = (col, []);
            p.Solids.Add(s);
        }
        var plan = new List<PlanItem>();
        var silhouettes = new List<Lapin.Drawing.Views.Silhouette>();
        var foot = new Vec3(f.At.X, f.At.Y, f.Z);
        var skin = Skins[StableHash(e.Id) % Skins.Length];
        if (kind.Category == "car")
        {
            var shape = Car(f, kind, HeightOf(e), color, Add, plan);
            plan.AddRange(Entourage2d.CarPlan(shape, f.Q));
            silhouettes.AddRange(Entourage2d.CarSilhouettes(shape, foot, new Vec2(f.Cos, f.Sin)));
        }
        else if (kind.Category == "bike")
        {
            var rider = kind.Key == "cyclist";
            var k = HeightOf(e) / kind.Height;
            Bike(f, k, rider, color, skin, Add);
            plan.AddRange(Entourage2d.BikePlan(rider, k, f.Q));
            silhouettes.AddRange(Entourage2d.BikeSilhouettes(rider, k, foot, new Vec2(f.Cos, f.Sin)));
        }
        else
        {
            Person(f, kind.Key, HeightOf(e), color, skin, Add, plan);
            plan.AddRange(Entourage2d.PersonPlan(kind.Key, HeightOf(e), f.Q));
            silhouettes.AddRange(Entourage2d.PersonSilhouettes(kind.Key, HeightOf(e), foot));
        }
        var list = parts.Select(p => new GeometryPart(p.Key, p.Value.Color, Paths.Combine(p.Value.Solids, "entourage"), null, p.Key)).ToList();
        return new ElementGeometry(list, plan, [f.At], Silhouettes: silhouettes);
    }

    /// <summary>
    /// A figure mirrored (<c>mirror</c>, GitHub #13): its body, plan and silhouettes reflected in its own upright plane through its
    /// foot across its x (a person's arms swap sides, a car faces the other way), so a row or a crowd does not repeat itself.
    /// </summary>
    static ElementGeometry Mirror(ElementGeometry g, Frame f)
    {
        Vec2 M2(Vec2 p) { var d = (p.X - f.At.X) * f.Cos + (p.Y - f.At.Y) * f.Sin; return new Vec2(p.X - 2 * d * f.Cos, p.Y - 2 * d * f.Sin); }
        Vec3 M3(Vec3 p) { var q = M2(p.Xy); return new Vec3(q.X, q.Y, p.Z); }
        static IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke> Flip(IReadOnlyList<Lapin.Drawing.Views.SilhouetteStroke> strokes) =>
            [.. strokes.Select(s => s with { Points = [.. s.Points.Reverse().Select(p => new Vec2(-p.X, p.Y))] })];
        return g with
        {
            Parts = [.. g.Parts.Select(p => p with { Solid = SolidBuilder.Transform(p.Solid, M3) })],
            Plan = g.Plan == null ? null : [.. g.Plan.Select(i => i with { Points = [.. i.Points.Reverse().Select(M2)] })],
            Silhouettes = g.Silhouettes == null ? null : [.. g.Silhouettes.Select(s => s with { Side = Flip(s.Side), Front = s.Front == null ? null : Flip(s.Front) })],
        };
    }

    static ElementGeometry PictureGeometry(Entity e, IModelView m, PictureKind picture, Frame f)
    {
        var height = HeightOf(m, e);
        const double thickness = 0.04;
        var card = Box(f, 0, 0, height / 2, picture.Width, thickness, height);
        var parts = new List<GeometryPart>();
        if (card != null) parts.Add(new GeometryPart("picture", "#c8ccd2", Paths.Combine([card], "entourage"), null, "picture"));
        var half = picture.Width / 2;
        // In plan the card's outline, in every mode but none (as the built-in kinds draw their symbols); in elevations and
        // sections a flat rectangle, the picture's width seen face on, the card's thickness seen edge on. A billboard faces every
        // way: a circle as wide as the picture in plan, its picture face on from every side.
        var outline = picture.Billboard
            ? Enumerable.Range(0, 24).Select(i => f.Q(half * Math.Cos(i * Math.PI / 12), half * Math.Sin(i * Math.PI / 12))).ToArray()
            : new[] { f.Q(-half, -thickness / 2), f.Q(half, -thickness / 2), f.Q(half, thickness / 2), f.Q(-half, thickness / 2) };
        var plan = new[] { Entourage2d.Outline, Entourage2d.Abstract, Entourage2d.Detailed }
            .Select(mode => new PlanItem("symbol", true, outline, Mode: mode)).ToList();
        static List<Vec2> Rect(double hw, double h) => [new(-hw, 0), new(hw, 0), new(hw, h), new(-hw, h)];
        var silhouettes = new[] { Entourage2d.Outline, Entourage2d.Abstract }
            .Select(mode => new Lapin.Drawing.Views.Silhouette(new Vec3(f.At.X, f.At.Y, f.Z), [new(Rect(half, height))], [new(Rect(picture.Billboard ? half : thickness / 2, height))], new Vec2(f.Cos, f.Sin), mode))
            .ToList();
        return new ElementGeometry(parts, plan, [f.At], Silhouettes: silhouettes);
    }

    // ---- People ----

    /// <summary>A limb along a chain of joints [u, v, r, …] (units of the height, in the figure's plane): rings across the chain, tapered joint to joint.</summary>
    static Solid? Limb(Frame f, double k, double[] c, int sides = 6)
    {
        var n = c.Length / 3;
        if (n < 2) return null;
        var pts = Enumerable.Range(0, n).Select(i => new Vec3(c[i * 3] * k, 0, c[i * 3 + 1] * k)).ToArray();
        var rings = new List<IReadOnlyList<Vec3>>();
        for (var i = 0; i < n; i++)
        {
            var t = (pts[Math.Min(n - 1, i + 1)] - pts[Math.Max(0, i - 1)]).Normalized();
            if (t == Vec3.Zero) t = -Vec3.UnitZ;
            var a = new Vec3(0, 1, 0);
            var b = Vec3.Cross(t, a).Normalized();
            var r = Math.Max(0.004, c[i * 3 + 2] * k);
            rings.Add([.. Enumerable.Range(0, sides).Select(j =>
            {
                var w = 2 * Math.PI * j / sides;
                var p = pts[i] + b * (r * Math.Cos(w)) + a * (r * Math.Sin(w));
                return f.P(p.X, p.Y, p.Z);
            })]);
        }
        return Lofts.Rings(rings, "limb");
    }

    /// <summary>A body of rings down its side [u, v, …] (half-widths at heights, top to bottom), as deep as <paramref name="depth"/> times its width.</summary>
    static Solid? Torso(Frame f, double k, double[] side, double depth = 0.62, double y = 0, int sides = 10)
    {
        var rings = new List<IReadOnlyList<Vec3>>();
        for (var i = 0; i + 1 < side.Length; i += 2)
        {
            var hw = Math.Max(0.012, side[i]) * k;
            var hd = Math.Max(0.012, side[i] * depth) * k;
            var z = side[i + 1] * k;
            rings.Add([.. Enumerable.Range(0, sides).Select(j => { var w = 2 * Math.PI * j / sides; return f.P(hw * Math.Cos(w), y * k + hd * Math.Sin(w), z); })]);
        }
        return Lofts.Rings(rings, "torso");
    }

    /// <summary>An ellipsoid about (u, y, v), its half-sizes ru across, rd deep and rv high (units of the height).</summary>
    static Solid? Ellipsoid(Frame f, double k, double u, double y, double v, double ru, double rd, double rv, int sides = 10, int bands = 7)
    {
        var rings = new List<IReadOnlyList<Vec3>>();
        for (var i = 0; i <= bands; i++)
        {
            var th = Math.PI * (0.04 + 0.92 * i / bands);
            var s = Math.Sin(th);
            var z = (v - rv * Math.Cos(th)) * k;
            rings.Add([.. Enumerable.Range(0, sides).Select(j => { var w = 2 * Math.PI * j / sides; return f.P((u + ru * s * Math.Cos(w)) * k, (y + rd * s * Math.Sin(w)) * k, z); })]);
        }
        return Lofts.Rings(rings, "head");
    }

    /// <summary>A box in the local frame from its centre and sizes.</summary>
    static Solid? Box(Frame f, double x, double y, double z, double sx, double sy, double sz) =>
        Prism.Extrude([f.P(x - sx / 2, y - sy / 2, z - sz / 2), f.P(x + sx / 2, y - sy / 2, z - sz / 2), f.P(x + sx / 2, y + sy / 2, z - sz / 2), f.P(x - sx / 2, y + sy / 2, z - sz / 2)], null, f.D(0, 0, sz), "box");

    static void Person(Frame f, string kind, double height, string top, string skin, Action<string, string, Solid?> add, List<PlanItem> plan)
    {
        // BimGo's figures stand in units of their height, the top of the head at 0.993.
        var k = height / 0.993;
        string hair = "#2b2018", bottom = "#2e3440";
        void Shoe(double u, double lift = 0) => add("shoes", Shoes, Box(f, u * k, -0.03 * k, (0.018 + lift) * k, 0.055 * k, 0.15 * k, 0.036 * k));
        void Head(double cv, double ru, double rv, bool longHair = false)
        {
            add("skin", skin, Ellipsoid(f, k, 0, 0, cv - rv * 0.06, ru * 0.94, ru * 0.9, rv * 0.92));
            add("hair", hair, Ellipsoid(f, k, 0, ru * 0.22, cv + rv * 0.08, ru * 1.04, ru * 0.9, rv * 1.0));
            if (longHair) add("hair", hair, Torso(f, k, [ru * 0.9, cv + rv * 0.3, ru * 1.05, cv - rv * 0.4, ru * 0.95, cv - rv * 1.6], 0.45, ru * 0.55, 8));
        }
        double shoulder, chest;
        switch (kind)
        {
            case "woman":
                hair = "#5a3a22";
                add("skin", skin, Limb(f, k, [0.045, 0.5, 0.046, 0.06, 0.39, 0.04, 0.072, 0.29, 0.028, 0.082, 0.2, 0.029, 0.092, 0.1, 0.017]));
                Shoe(0.094, 0.05);
                add("skin", skin, Limb(f, k, [-0.04, 0.5, 0.047, -0.042, 0.39, 0.041, -0.04, 0.285, 0.029, -0.042, 0.19, 0.03, -0.04, 0.045, 0.018]));
                Shoe(-0.04);
                add("skin", skin, Limb(f, k, [0.1, 0.79, 0.03, 0.118, 0.70, 0.026, 0.122, 0.625, 0.02, 0.112, 0.56, 0.021, 0.098, 0.5, 0.015, 0.094, 0.465, 0.019, 0.09, 0.44, 0.012]));
                add("skin", skin, Limb(f, k, [-0.1, 0.79, 0.03, -0.122, 0.70, 0.026, -0.135, 0.625, 0.02, -0.148, 0.56, 0.021, -0.158, 0.5, 0.015, -0.162, 0.465, 0.019, -0.163, 0.44, 0.012]));
                // The dress to the knee, flaring.
                add("top", top, Torso(f, k, [0.012, 0.845, 0.03, 0.843, 0.098, 0.82, 0.116, 0.792, 0.112, 0.75, 0.1, 0.70, 0.078, 0.62, 0.098, 0.53, 0.12, 0.4, 0.135, 0.31], 0.7));
                add("skin", skin, Limb(f, k, [0.0, 0.885, 0.019, 0.0, 0.835, 0.021]));
                Head(0.93, 0.045, 0.062, longHair: true);
                shoulder = 0.116; chest = 0.07;
                break;
            case "child":
                hair = "#7a5230"; bottom = "#3a5a8a";
                add("skin", skin, Limb(f, k, [-0.055, 0.44, 0.055, -0.058, 0.33, 0.046, -0.06, 0.22, 0.036, -0.06, 0.13, 0.038, -0.06, 0.05, 0.026]));
                add("skin", skin, Limb(f, k, [0.055, 0.44, 0.055, 0.062, 0.33, 0.046, 0.07, 0.22, 0.036, 0.074, 0.13, 0.038, 0.078, 0.05, 0.026]));
                Shoe(-0.06); Shoe(0.078);
                add("bottom", bottom, Torso(f, k, [0.11, 0.53, 0.118, 0.42, 0.122, 0.32], 0.6));
                // One arm down, one waving.
                add("skin", skin, Limb(f, k, [0.11, 0.69, 0.038, 0.13, 0.6, 0.033, 0.138, 0.52, 0.027, 0.14, 0.45, 0.026, 0.141, 0.4, 0.019, 0.144, 0.36, 0.024, 0.142, 0.335, 0.015]));
                add("skin", skin, Limb(f, k, [-0.11, 0.69, 0.038, -0.15, 0.62, 0.032, -0.19, 0.58, 0.027, -0.215, 0.64, 0.026, -0.235, 0.7, 0.019, -0.245, 0.74, 0.025, -0.25, 0.77, 0.016]));
                add("top", top, Torso(f, k, [0.012, 0.76, 0.035, 0.758, 0.11, 0.735, 0.13, 0.68, 0.112, 0.645, 0.11, 0.56, 0.115, 0.5], 0.62));
                add("skin", skin, Limb(f, k, [0.0, 0.8, 0.025, 0.0, 0.75, 0.028]));
                Head(0.895, 0.078, 0.098);
                shoulder = 0.13; chest = 0.075;
                break;
            case "phone":
                hair = "#1e1a16"; bottom = "#4a4038";
                add("bottom", bottom, Limb(f, k, [-0.048, 0.53, 0.05, -0.05, 0.39, 0.044, -0.05, 0.28, 0.031, -0.052, 0.19, 0.032, -0.054, 0.05, 0.02]));
                add("bottom", bottom, Limb(f, k, [0.048, 0.53, 0.05, 0.05, 0.39, 0.044, 0.05, 0.28, 0.031, 0.052, 0.19, 0.032, 0.054, 0.05, 0.02]));
                Shoe(-0.056); Shoe(0.056);
                add("top", top, Limb(f, k, [-0.11, 0.79, 0.034, -0.128, 0.70, 0.03, -0.136, 0.62, 0.024, -0.142, 0.55, 0.025, -0.145, 0.49, 0.017]));
                add("skin", skin, Limb(f, k, [-0.145, 0.495, 0.018, -0.148, 0.45, 0.021, -0.146, 0.425, 0.013]));
                add("bag", "#6b4a33", Box(f, -0.175 * k, 0, 0.455 * k, 0.03 * k, 0.09 * k, 0.15 * k));
                add("bag", "#6b4a33", Limb(f, k, [0.06, 0.84, 0.009, -0.04, 0.7, 0.009, -0.16, 0.53, 0.009], 4));
                // The coat to mid-thigh.
                add("top", top, Torso(f, k, [0.012, 0.848, 0.034, 0.846, 0.112, 0.82, 0.132, 0.79, 0.118, 0.70, 0.104, 0.6, 0.112, 0.5, 0.118, 0.4], 0.64));
                // The hand at the ear, the phone in it.
                add("top", top, Limb(f, k, [0.11, 0.79, 0.034, 0.138, 0.71, 0.03, 0.146, 0.665, 0.026, 0.11, 0.76, 0.025, 0.07, 0.86, 0.019]));
                add("skin", skin, Limb(f, k, [0.072, 0.855, 0.02, 0.06, 0.9, 0.022, 0.05, 0.925, 0.014]));
                add("phone", Tyre, Box(f, 0.046 * k, 0, 0.91 * k, 0.012 * k, 0.03 * k, 0.07 * k));
                add("skin", skin, Limb(f, k, [0.0, 0.885, 0.021, 0.0, 0.835, 0.024]));
                Head(0.93, 0.046, 0.063);
                shoulder = 0.132; chest = 0.08;
                break;
            default:
                // Standing at ease, the weight on one leg, a hand in a pocket.
                add("bottom", bottom, Limb(f, k, [-0.05, 0.55, 0.052, -0.05, 0.40, 0.046, -0.046, 0.285, 0.032, -0.047, 0.19, 0.034, -0.046, 0.05, 0.021]));
                add("bottom", bottom, Limb(f, k, [0.05, 0.55, 0.052, 0.058, 0.40, 0.045, 0.068, 0.285, 0.031, 0.075, 0.19, 0.033, 0.083, 0.055, 0.021]));
                Shoe(-0.05); Shoe(0.088, 0.006);
                add("bottom", bottom, Torso(f, k, [0.098, 0.585, 0.103, 0.5, 0.07, 0.47], 0.6));
                add("top", top, Limb(f, k, [0.11, 0.79, 0.034, 0.124, 0.70, 0.03, 0.13, 0.615, 0.024, 0.134, 0.55, 0.025, 0.136, 0.485, 0.017]));
                add("skin", skin, Limb(f, k, [0.136, 0.49, 0.018, 0.139, 0.445, 0.021, 0.137, 0.415, 0.013]));
                add("top", top, Limb(f, k, [-0.11, 0.79, 0.034, -0.128, 0.70, 0.03, -0.138, 0.625, 0.024, -0.118, 0.585, 0.025, -0.092, 0.555, 0.02]));
                add("top", top, Torso(f, k, [0.012, 0.848, 0.032, 0.846, 0.112, 0.82, 0.132, 0.79, 0.116, 0.70, 0.097, 0.61, 0.1, 0.555], 0.6));
                add("skin", skin, Limb(f, k, [0.0, 0.885, 0.021, 0.0, 0.835, 0.024]));
                Head(0.93, 0.047, 0.063);
                shoulder = 0.132; chest = 0.08;
                break;
        }
        // In plan, detailed (decision 341: the views' simpler symbols are Entourage2d's): the shoulders seen from above and the head, the nose's side marked by a tick.
        plan.Add(new PlanItem("symbol", true, Ellipse(f, 0, 0, shoulder * k, chest * k, 16), Mode: Entourage2d.Detailed));
        plan.Add(new PlanItem("symbol", true, Ellipse(f, 0, 0, 0.05 * k, 0.05 * k, 12), Mode: Entourage2d.Detailed));
        plan.Add(new PlanItem("symbol", false, [f.Q(0, -0.05 * k), f.Q(0, -(chest + 0.03) * k)], Mode: Entourage2d.Detailed));
    }

    static List<Vec2> Ellipse(Frame f, double x, double y, double rx, double ry, int n) =>
        [.. Enumerable.Range(0, n).Select(i => { var w = 2 * Math.PI * i / n; return f.Q(x + rx * Math.Cos(w), y + ry * Math.Sin(w)); })];

    // ---- Cars ----

    /// <summary>A profile's part below (<paramref name="below"/>) or above a level (Sutherland–Hodgman on one line).</summary>
    static List<(double X, double Z)> Clip(IReadOnlyList<(double X, double Z)> poly, double level, bool below) =>
        Polygon2.ClipHalf(poly, p => below ? level - p.Z : p.Z - level, (a, b, t) => (a.X + (b.X - a.X) * t, level));

    static Solid? Across(Frame f, IReadOnlyList<(double X, double Z)> profile, double width, string tag) =>
        profile.Count < 3 ? null : Prism.Extrude([.. profile.Select(p => f.P(p.X, -width / 2, p.Z))], null, f.D(0, width, 0), tag);

    /// <summary>
    /// A vehicle's side profile (its canvas units, front to the right): its ends, roof, belt (glass above it), the glass's top and
    /// where the glass starts going forward (a van's or a truck's cabin; −∞: all along), its wheels' radius and places.
    /// </summary>
    sealed record Body(double[] Raw, double X0, double X1, double Top, double Belt, double GlassTop, double GlassFrom, double WheelR, double[] WheelX);

    static readonly Dictionary<string, Body> Bodies = new()
    {
        // BimGo's car and SUV.
        ["car"] = new([-1.55, 0.18, 1.55, 0.18, 1.6, 0.42, 1.45, 0.55, 0.75, 0.6, 0.35, 0.95, -0.75, 0.95, -1.15, 0.62, -1.58, 0.55], -1.58, 1.6, 0.95, 0.6, 0.9, double.NegativeInfinity, 0.21, [-1.0, 1.0]),
        ["suv"] = new([-1.5, 0.2, 1.5, 0.2, 1.55, 0.55, 1.35, 0.68, 0.95, 0.72, 0.62, 1.0, -1.45, 1.0, -1.55, 0.7], -1.55, 1.55, 1.0, 0.72, 0.95, double.NegativeInfinity, 0.24, [-0.95, 0.95]),
        // A panel van: glass on its cabin only.
        ["van"] = new([-1.6, 0.17, 1.6, 0.17, 1.66, 0.5, 1.5, 0.62, 1.05, 0.68, 0.72, 0.98, 0.6, 1.0, -1.6, 1.0], -1.6, 1.66, 1.0, 0.62, 0.93, 0.62, 0.17, [-1.05, 1.05]),
        // A box truck: the cab in front, the box behind it, taller.
        ["truck"] = new([-2.0, 0.2, 2.05, 0.2, 2.07, 0.45, 2.0, 0.75, 1.15, 0.78, 1.1, 1.0, -2.0, 1.0], -2.0, 2.07, 1.0, 0.45, 0.72, 1.18, 0.155, [-1.25, 1.55]),
        // A bus: a box, glass all along.
        ["bus"] = new([-3.0, 0.1, 3.0, 0.1, 3.03, 0.35, 3.0, 0.95, 2.9, 1.0, -2.95, 1.0, -3.0, 0.95], -3.0, 3.03, 1.0, 0.33, 0.9, double.NegativeInfinity, 0.155, [-1.9, 2.15]),
    };

    /// <summary>A profile's part before (<paramref name="before"/>) or from a station along it.</summary>
    static List<(double X, double Z)> ClipX(IReadOnlyList<(double X, double Z)> poly, double at, bool before) =>
        Polygon2.ClipHalf(poly, p => before ? at - p.X : p.X - at, (a, b, t) => (at, a.Z + (b.Z - a.Z) * t));

    static Entourage2d.CarShape Car(Frame f, Kind kind, double height, string body, Action<string, string, Solid?> add, List<PlanItem> plan)
    {
        var b = Bodies.TryGetValue(kind.Key, out var known) ? known : Bodies["car"];
        var raw = b.Raw;
        var scale = height / b.Top;
        var sx = kind.Length / (b.X1 - b.X0) * (height / kind.Height);
        var width = kind.Width * (height / kind.Height);
        var cx = (b.X0 + b.X1) / 2;
        var profile = Enumerable.Range(0, raw.Length / 2).Select(i => ((raw[i * 2] - cx) * sx, raw[i * 2 + 1] * scale)).ToList();
        add("body", body, Across(f, Clip(profile, b.Belt * scale, true), width, "body"));
        var cabin = Clip(profile, b.Belt * scale, false);
        var glassTop = b.GlassTop * scale;
        if (double.IsNegativeInfinity(b.GlassFrom))
        {
            add("glass", Glass, Across(f, Clip(cabin, glassTop, true), width * 0.84, "glass"));
            add("body", body, Across(f, Clip(cabin, glassTop, false), width * 0.88, "roof"));
        }
        else
        {
            // Glass on the cabin from where it starts forward; behind it the body goes on up, as wide as below.
            var from = (b.GlassFrom - cx) * sx;
            add("body", body, Across(f, ClipX(cabin, from, true), width * 0.98, "box"));
            cabin = ClipX(cabin, from, false);
            add("glass", Glass, Across(f, Clip(cabin, glassTop, true), width * 0.84, "glass"));
            add("body", body, Across(f, Clip(cabin, glassTop, false), width * 0.88, "roof"));
        }
        // The wheels, standing on the ground, a little inside the body's sides.
        var wr = b.WheelR * scale;
        var wheels = b.WheelX.Select(x => x * sx).ToArray();
        const double tread = 0.22;
        foreach (var x in wheels)
            foreach (var side in new[] { -1, 1 })
            {
                double y0 = side * (width / 2 + 0.01), y1 = side * (width / 2 - tread);
                IReadOnlyList<Vec3> Ring(double y, double r) => [.. Enumerable.Range(0, 14).Select(j => { var w = 2 * Math.PI * (j + 0.5) / 14; return f.P(x + r * Math.Cos(w), y, wr + r * Math.Sin(w)); })];
                add("tyres", Tyre, Lofts.Rings([Ring(y0, wr), Ring(y1, wr)], "tyre"));
                add("rims", Rim, Lofts.Rings([Ring(y0 + side * 0.005, wr * 0.55), Ring(y0 - side * 0.02, wr * 0.55)], "rim"));
            }
        // Head and tail lights.
        double front = (b.X1 - cx) * sx, back = (b.X0 - cx) * sx;
        // A bus's or a truck's lamps where a big vehicle has them, not halfway up its side.
        var lamp = scale > 2.5 ? 0.9 : 0.47 * scale;
        foreach (var side in new[] { -1, 1 })
        {
            add("lights", "#f2e6b0", Box(f, front - 0.05, side * (width / 2 - 0.3), lamp, 0.12, 0.3, 0.07 * Math.Min(scale, 2)));
            add("lights", "#b03028", Box(f, back + 0.04, side * (width / 2 - 0.25), lamp + 0.01, 0.1, 0.25, 0.07 * Math.Min(scale, 2)));
        }
        double hw = width / 2, ch = Math.Min(0.3, hw * 0.35);
        const string detailed = Entourage2d.Detailed;
        if (kind.Key == "van")
        {
            // Its rear doors swung open, square to its back, one on each side.
            var door = hw * 0.95;
            var doorTop = b.Top * 0.94 * scale;
            foreach (var side in new[] { -1, 1 })
            {
                add("body", body, Box(f, back - door / 2, side * (hw - 0.03), (0.2 * scale + doorTop) / 2, door, 0.04, doorTop - 0.2 * scale));
                var line = new[] { f.Q(back, side * (hw - 0.03)), f.Q(back - door, side * (hw - 0.03)) };
                foreach (var mode in new[] { Entourage2d.Outline, detailed }) plan.Add(new PlanItem("symbol", false, line, Mode: mode));
            }
        }
        // In plan, detailed: its outline with the corners rounded off, and the cabin's glass.
        plan.Add(new PlanItem("symbol", true, [f.Q(back + ch, -hw), f.Q(front - ch, -hw), f.Q(front, -hw + ch), f.Q(front, hw - ch), f.Q(front - ch, hw), f.Q(back + ch, hw), f.Q(back, hw - ch), f.Q(back, -hw + ch)], Mode: detailed));
        var glass = cabin.Count >= 3 ? (cabin.Min(p => p.X), cabin.Max(p => p.X)) : (back * 0.5, front * 0.3);
        var gh = hw * 0.84;
        plan.Add(new PlanItem("symbol", true, [f.Q(glass.Item1, -gh), f.Q(glass.Item2, -gh * 0.92), f.Q(glass.Item2, gh * 0.92), f.Q(glass.Item1, gh)], Mode: detailed));
        var roof = Clip(cabin, glassTop, false);
        if (roof.Count >= 3) plan.Add(new PlanItem("symbol", true, [f.Q(roof.Min(p => p.X), -gh * 0.9), f.Q(roof.Max(p => p.X), -gh * 0.9), f.Q(roof.Max(p => p.X), gh * 0.9), f.Q(roof.Min(p => p.X), gh * 0.9)], Mode: detailed));
        // What the drawings' simple symbols are made from (decision 341).
        return new Entourage2d.CarShape(back, front, hw, profile, profile.Min(p => p.Item2), b.Belt * scale, height, wr, wheels.Max(Math.Abs), glass.Item2) { Wheels = wheels };
    }

    // ---- Bicycles ----

    /// <summary>A tube along points [x, y, z, r, …] in metres of the local frame, times <paramref name="k"/>: rings across it, tapered point to point.</summary>
    static Solid? Tube(Frame f, double k, double[] c, int sides = 6)
    {
        var n = c.Length / 4;
        if (n < 2) return null;
        var pts = Enumerable.Range(0, n).Select(i => new Vec3(c[i * 4], c[i * 4 + 1], c[i * 4 + 2]) * k).ToArray();
        var rings = new List<IReadOnlyList<Vec3>>();
        for (var i = 0; i < n; i++)
        {
            var t = (pts[Math.Min(n - 1, i + 1)] - pts[Math.Max(0, i - 1)]).Normalized();
            var a = Vec3.Cross(t, Vec3.UnitZ);
            a = a.Length < 1e-6 ? new Vec3(1, 0, 0) : a.Normalized();
            var bb = Vec3.Cross(t, a).Normalized();
            var r = Math.Max(0.004, c[i * 4 + 3] * k);
            rings.Add([.. Enumerable.Range(0, sides).Select(j =>
            {
                var w = 2 * Math.PI * j / sides;
                var p = pts[i] + a * (r * Math.Cos(w)) + bb * (r * Math.Sin(w));
                return f.P(p.X, p.Y, p.Z);
            })]);
        }
        return Lofts.Rings(rings, "tube");
    }

    /// <summary>
    /// A bicycle (x along it, its front at +x), its wheels' tyres as rings, its frame as tubes; a cyclist rides it, leaning to the
    /// handlebar, one pedal forward. Its sizes in metres for a bicycle 1.05 m to the handlebar (a rider 1.68 m to the top of the
    /// head), scaled by <paramref name="k"/>.
    /// </summary>
    static void Bike(Frame f, double k, bool rider, string color, string skin, Action<string, string, Solid?> add)
    {
        const double R = Entourage2d.BikeWheel, t = 0.02, z = R + t;
        double[] rear = [-0.52, 0, z], front = [0.53, 0, z], bb = [-0.04, 0, 0.3], seat = [-0.2, 0, 0.82], headTop = [0.36, 0, 0.86], headLow = [0.39, 0, 0.72];
        double[] P(double[] a, double r) => [a[0], a[1], a[2], r];
        foreach (var w in new[] { rear, front })
        {
            var ring = Enumerable.Range(0, 17).SelectMany(j => { var a = 2 * Math.PI * j / 16; return new[] { w[0] + R * Math.Cos(a), 0, w[2] + R * Math.Sin(a), t }; }).ToArray();
            add("tyres", Tyre, Tube(f, k, ring, 5));
            add("frame", color, Tube(f, k, [w[0], -0.05, w[2], 0.012, w[0], 0.05, w[2], 0.012], 5));
        }
        foreach (var (a, b) in new[] { (rear, bb), (rear, seat), (seat, bb), (bb, headLow), (seat, headTop), (headLow, headTop) })
            add("frame", color, Tube(f, k, [.. P(a, 0.016), .. P(b, 0.016)]));
        // The fork either side of the front wheel, the stem and the handlebar, the saddle on its post.
        foreach (var side in new[] { -1.0, 1.0 }) add("frame", color, Tube(f, k, [headLow[0], 0, headLow[2], 0.014, front[0], side * 0.05, front[2], 0.012]));
        add("frame", color, Tube(f, k, [headTop[0], 0, headTop[2], 0.014, 0.33, 0, 1.0, 0.014]));
        add("bar", Tyre, Tube(f, k, [0.32, -0.28, 1.02, 0.014, 0.32, 0.28, 1.02, 0.014]));
        add("bar", Tyre, Tube(f, k, [-0.22, 0, 0.82, 0.012, -0.24, 0, 0.9, 0.012]));
        add("bar", Tyre, Box(f, -0.24 * k, 0, 0.915 * k, 0.24 * k, 0.11 * k, 0.04 * k));
        add("bar", Tyre, Tube(f, k, [-0.04, -0.1, 0.3, 0.02, -0.04, 0.1, 0.3, 0.02], 8));
        if (!rider) return;
        const string bottom = "#2e3440", hair = "#2b2018";
        // The legs, hip to knee to the pedals (one forward, one back), the shoes on them.
        add("bottom", bottom, Tube(f, k, [-0.22, 0.09, 0.97, 0.075, 0.08, 0.11, 0.74, 0.05, 0.12, 0.11, 0.33, 0.04]));
        add("bottom", bottom, Tube(f, k, [-0.22, -0.09, 0.97, 0.075, -0.02, -0.11, 0.66, 0.05, -0.2, -0.11, 0.3, 0.04]));
        add("shoes", Shoes, Box(f, 0.15 * k, 0.11 * k, 0.3 * k, 0.24 * k, 0.09 * k, 0.07 * k));
        add("shoes", Shoes, Box(f, -0.17 * k, -0.11 * k, 0.27 * k, 0.24 * k, 0.09 * k, 0.07 * k));
        // The body leaning forward from the saddle, the arms to the handlebar.
        add("top", color, Tube(f, k, [-0.24, 0, 0.96, 0.15, -0.08, 0, 1.2, 0.16, 0.1, 0, 1.38, 0.15, 0.14, 0, 1.42, 0.1], 10));
        foreach (var side in new[] { -1.0, 1.0 })
        {
            add("top", color, Tube(f, k, [0.1, side * 0.17, 1.37, 0.045, 0.2, side * 0.22, 1.2, 0.038]));
            add("skin", skin, Tube(f, k, [0.2, side * 0.22, 1.2, 0.035, 0.31, side * 0.25, 1.05, 0.028, 0.33, side * 0.25, 1.02, 0.03]));
        }
        add("skin", skin, Tube(f, k, [0.15, 0, 1.43, 0.045, 0.2, 0, 1.5, 0.048]));
        add("skin", skin, Ellipsoid(f, k, 0.23, 0, 1.56, 0.1, 0.09, 0.105));
        add("hair", hair, Ellipsoid(f, k, 0.21, 0, 1.585, 0.105, 0.095, 0.095));
    }

    // ---- Commands ----

    /// <summary>A small random generator of its own (SplitMix64), so a seed gives the same figures in every build.</summary>
    sealed class Dice(int seed)
    {
        ulong _s = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL);
        /// <summary>A number in [0, 1).</summary>
        public double Next()
        {
            unchecked
            {
                var z = _s += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return ((z ^ (z >> 31)) >> 11) * (1.0 / (1UL << 53));
            }
        }
        /// <summary>A number in [−1, 1).</summary>
        public double Signed() => Next() * 2 - 1;
        public int Pick(int n) => Math.Min(n - 1, (int)(Next() * n));
    }

    /// <summary>A kind asked for: a built-in one or one of the project's; its key, label, group and height.</summary>
    sealed record Asked(string Key, string Label, string Category, double Height, double Length);

    static Asked AskedKind(IModelView m, string requested)
    {
        if (Find(requested) is { } k) return new(k.Key, k.Label, k.Category, k.Height, k.Category == "person" ? 0.6 : k.Length);
        if (m.Get(requested) is { Class: KindClass } own) { var p = Picture(own); return new(own.Id, own.Name, p.Category, p.Height, p.Width); }
        throw new CommandException($"An entourage is one of {string.Join(", ", Kinds.Select(x => x.Key))}, or a kind of the project's.");
    }

    /// <summary>
    /// Points scattered inside an outline at random, none nearer another than <paramref name="spacing"/> (darts thrown and kept when
    /// they land inside and clear of the others), as many as asked or as fit.
    /// </summary>
    static List<Vec2> Scatter(IReadOnlyList<Vec2> outline, int count, double spacing, Dice dice)
    {
        var (x0, x1) = (outline.Min(p => p.X), outline.Max(p => p.X));
        var (y0, y1) = (outline.Min(p => p.Y), outline.Max(p => p.Y));
        var o = new List<Vec2>();
        var tries = count * 60;
        for (var i = 0; i < tries && o.Count < count; i++)
        {
            var p = new Vec2(x0 + (x1 - x0) * dice.Next(), y0 + (y1 - y0) * dice.Next());
            if (!Polygon2.Contains(outline, p)) continue;
            if (o.Any(q => (q - p).Length < spacing)) continue;
            o.Add(p);
        }
        return o;
    }

    public const int MostFigures = 500;

    static JsonObject AddFigures(ICommandContext ctx, JsonObject a)
    {
        var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        var kinds = a["kinds"] is JsonArray { Count: > 0 } ks
            ? ks.Select(x => AskedKind(ctx.Model, (string?)x ?? "")).ToList()
            : [AskedKind(ctx.Model, (string?)a["kind"] ?? "man")];
        var dice = new Dice((int?)Json.Number(a["seed"]) ?? 1);
        var mirror = a["mirror"] switch
        {
            JsonValue v when v.TryGetValue<bool>(out var b) => b ? "all" : "none",
            JsonValue v when v.TryGetValue<string>(out var t) && t == "random" => "random",
            null => "none",
            _ => throw new CommandException("Mirror is true, false or \"random\"."),
        };
        var heightVary = Math.Clamp(Json.Number(a["heightVary"]) ?? 0, 0, 0.25);
        var turnVary = Math.Clamp(Json.Number(a["turnVary"]) ?? 0, 0, 180);
        // The group the first kind is of sets a row's spacing and how far apart a crowd stands.
        var lead = kinds[0];
        var widest = kinds.Max(k => k.Category == "person" ? 0 : Find(k.Key)?.Width ?? 0);
        var places = new List<(Vec2 At, double Rotation)>();
        var notes = new JsonArray();
        if (a["outline"] is JsonArray { Count: > 0 } ol)
        {
            var outline = Args.Points(new JsonObject { ["points"] = ol.DeepClone() });
            if (outline.Count < 3 || Math.Abs(Polygon2.SignedArea(outline)) < 0.5) throw new CommandException("Draw the area wider: an outline of three corners at least.");
            var area = Math.Abs(Polygon2.SignedArea(outline));
            var spacing = Json.Number(a["spacing"]) is { } sp && sp > 0.2 ? sp
                : kinds.Any(k => k.Category is "car") ? Math.Max(2.5, kinds.Max(k => k.Length) * 0.75)
                : kinds.Any(k => k.Category is "bike") ? 1.6 : 0.9;
            int count;
            if (Json.Number(a["count"]) is { } c) count = (int)Math.Round(c);
            else if (Json.Number(a["density"]) is { } d && d > 0) count = (int)Math.Round(area * d / 100);
            else throw new CommandException("Say how many: a count, or a density (figures per 100 m²).");
            if (count < 1) throw new CommandException("The area holds no figure at that density: give a higher one, or a count.");
            if (count > MostFigures) throw new CommandException($"At most {MostFigures} figures at once ({count} asked): give a lower density, or a smaller area.");
            var fixedTurn = Json.Number(a["rotation"]);
            foreach (var p in Scatter(outline, count, spacing, dice)) places.Add((p, fixedTurn ?? dice.Next() * 360));
            if (places.Count == 0) throw new CommandException("No figure fits in the area at that spacing.");
            if (places.Count < count) notes.Add((JsonNode)$"Only {places.Count} of the {count} figures fit, {spacing:0.##} m apart at least.");
        }
        else if (a["points"] is JsonArray { Count: >= 2 })
        {
            var pts = Args.Points(a);
            var d = pts[^1] - pts[0];
            var length = d.Length;
            if (length < 0.1) throw new CommandException("Draw the row longer.");
            var spacing = Json.Number(a["spacing"]) is { } s && s > 0.3 ? s
                : lead.Category == "car" ? (widest >= 2.2 ? widest + 0.8 : 2.5)
                : lead.Category == "bike" ? 0.9 : 1.2;
            var dir = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
            // A car stands across the row (parked side by side, its front to the row's left); a person faces along it.
            var rot = dir + 90;
            var n = Math.Min(200, (int)Math.Floor(length / spacing) + 1);
            for (var i = 0; i < n; i++) places.Add((pts[0] + d * (i * spacing / length), rot));
        }
        else places.Add((Args.Point(a, "x", "y"), Json.Number(a["rotation"]) ?? 0));
        var ids = new JsonArray();
        var counts = new Dictionary<string, int>();
        foreach (var (at, baseRot) in places)
        {
            var kind = kinds.Count == 1 ? kinds[0] : kinds[dice.Pick(kinds.Count)];
            var rot = baseRot + (turnVary > 0 ? dice.Signed() * turnVary : 0);
            var attrs = new JsonObject
            {
                ["kind"] = kind.Key, ["at"] = new JsonArray(at.X, at.Y), ["rotation"] = Math.Round(((rot % 360) + 360) % 360, 3),
                ["exportAs"] = IfcClass.BuildingElementProxy, ["objectType"] = ObjectType,
            };
            var height = Json.Number(a["height"]) is { } h && h > 0.2 ? h : (double?)null;
            if (heightVary > 0) height = Math.Round((height ?? kind.Height) * (1 + dice.Signed() * heightVary), 3);
            if (height is { } hh) attrs["height"] = hh;
            if (mirror == "all" || (mirror == "random" && dice.Next() < 0.5)) attrs["mirror"] = true;
            if (Json.Number(a["offset"]) is { } off) attrs["offset"] = off;
            if ((string?)a["color"] is { Length: 7 } col && col[0] == '#') attrs["color"] = col;
            if (!counts.ContainsKey(kind.Key)) counts[kind.Key] = ctx.Model.OfClass(Class).Count(x => x.Str("kind") == kind.Key);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : $"{kind.Label} {++counts[kind.Key]}";
            var e = new Entity(ctx.NewId(), Class, name, attrs, "USERDEFINED");
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            ids.Add((JsonNode)e.Id);
        }
        var o = new JsonObject { ["id"] = (string?)ids[0], ["ids"] = ids };
        if (notes.Count > 0) o["notes"] = notes;
        return o;
    }

    /// <summary>The entourage schedule (GitHub #13): how many figures of each kind the project has, by group, and the total.</summary>
    public sealed class Schedule : IScheduleSource
    {
        public string Kind => "entourage";
        public string Label => "Entourage schedule";

        static readonly Dictionary<string, string> Groups = new() { ["person"] = "People", ["car"] = "Vehicles", ["bike"] = "Bicycles", ["plant"] = "Plants", ["animal"] = "Animals", ["other"] = "Other" };

        public ScheduleGrid Grid(IQueryContext q)
        {
            var m = q.Model;
            var counts = m.OfClass(Class).GroupBy(e => e.Str("kind") ?? "man").ToDictionary(g => g.Key, g => g.Count());
            var rows = new List<IReadOnlyList<string>>();
            string N(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var listed = new List<(string Group, int Order, string Label, int Count)>();
            for (var i = 0; i < Kinds.Count; i++)
                if (counts.TryGetValue(Kinds[i].Key, out var n)) listed.Add((Kinds[i].Category, i, Kinds[i].Label, n));
            foreach (var k in m.OfClass(KindClass).OrderBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase))
                if (counts.TryGetValue(k.Id, out var n)) listed.Add((Picture(k).Category, Kinds.Count, k.Name, n));
            var order = Groups.Keys.ToList();
            foreach (var x in listed.OrderBy(x => order.IndexOf(x.Group)).ThenBy(x => x.Order))
                rows.Add([x.Label, Groups.GetValueOrDefault(x.Group, "Other"), N(x.Count)]);
            rows.Add(["Total", "", N(listed.Sum(x => x.Count))]);
            return new ScheduleGrid(Label, ["Kind", "Group", "Count"], rows);
        }
    }


    public static void Register(IModuleRegistry r)
    {
        // A kind of the project's own from a picture: one of the project's images (imageId), or a PNG or JPEG brought with it
        // (data as base64, mime, made an image in the same step); {name?, height?, width?, category?: person|car|plant|animal|other,
        // face?: none|upright|camera (a billboard, decision 3727)}. One undo step.
        r.Command("addEntourageKind", "Entourage kind", (ctx, a) =>
        {
            Entity image;
            if ((string?)a["imageId"] is { } given)
                image = ctx.Model.Get(given) is { Class: Images.Class } found ? found : throw new CommandException("The picture is not one of the project's images.");
            else if (a["data"] != null)
            {
                var mime = (string?)a["mime"] ?? "";
                if (!Images.Mimes.Contains(mime)) throw new CommandException("A picture is a PNG or a JPEG.");
                byte[] bytes;
                try { bytes = Convert.FromBase64String((string?)a["data"] ?? ""); }
                catch (FormatException) { throw new CommandException("The picture's data is not base64."); }
                if (bytes.Length == 0 || bytes.Length > Images.MaxBytes) throw new CommandException($"A picture is at most {Images.MaxBytes / 1024 / 1024} MB.");
                if (Images.Sniff(bytes) != mime) throw new CommandException($"The file is not a {(mime == "image/png" ? "PNG" : "JPEG")} image.");
                image = new Entity(ctx.NewId(), Images.Class, ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : "Picture", new JsonObject { ["mime"] = mime, ["data"] = Convert.ToBase64String(bytes) });
                ctx.Add(image);
            }
            else throw new CommandException("An entourage kind needs a picture from the project.");
            var category = (string?)a["category"] ?? "person";
            if (!Categories.Contains(category)) throw new CommandException($"An entourage kind's group is one of {string.Join(", ", Categories)}.");
            var face = (string?)a["face"] ?? "none";
            if (!Faces.Contains(face)) throw new CommandException($"A picture kind faces the camera {string.Join(", ", Faces)}.");
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : image.Name;
            var attrs = new JsonObject
            {
                ["image"] = image.Id,
                ["height"] = Json.Number(a["height"]) is { } h && double.IsFinite(h) && h > 0 ? Math.Clamp(h, 0.2, 40) : PictureHeight,
                ["width"] = Json.Number(a["width"]) is { } w && double.IsFinite(w) && w > 0 ? Math.Clamp(w, 0.1, 40) : PictureWidth,
                ["category"] = category,
            };
            if (face != "none") attrs["face"] = face;
            var kind = new Entity(ctx.NewId(), KindClass, name, attrs);
            ctx.Add(kind);
            return new JsonObject { ["id"] = kind.Id, ["imageId"] = image.Id };
        });
        // People and cars: one at a point ({x, y, rotation?}), a row along a line ({points: [[x, y], [x, y]], spacing?}), cars
        // parked across it, people walking along it, or a crowd scattered inside an outline ({outline: [[x, y]…], count? | density?
        // (figures per 100 m²), spacing? (the least distance between two)}); {kind | kinds: […] (each figure one of them, picked
        // at random), height?, color?, offset?, storeyId?}; variation (GitHub #13): {mirror?: true | false | "random", heightVary?
        // (a fraction, ±, at most 0.25), turnVary? (degrees, ±), seed?}: the same arguments always give the same figures. One undo step.
        r.Command("addEntourage", "Entourage", (ctx, a) => AddFigures(ctx, a));
        r.Service<IScheduleSource>(new Schedule());
    }
}

/// <summary>
/// A picture kind is a type its figures are built with: one in use is not deleted (as a wall type in use is not), nor is the
/// picture a kind shows; a kind deleted takes its picture with it when nothing else uses it (as a material's image goes).
/// </summary>
sealed class KindDeletion : IDeletion
{
    public void Check(IModelView m, Entity e, IReadOnlySet<string> deleting)
    {
        if (e.Class == Entourage.KindClass)
        {
            var n = m.OfClass(Entourage.Class).Count(x => x.Str("kind") == e.Id && !deleting.Contains(x.Id));
            if (n > 0) throw new CommandException($"„{e.Name}” is used by {n} figure(s): give them another kind first.");
        }
        else if (e.Class == Images.Class && m.OfClass(Entourage.KindClass).FirstOrDefault(k => k.Str("image") == e.Id && !deleting.Contains(k.Id)) is { } kind)
            throw new CommandException($"„{e.Name}” is the picture of the entourage kind „{kind.Name}”: delete the kind first.");
    }

    public bool Delete(ICommandContext ctx, string id)
    {
        if (ctx.Model.Get(id) is not { Class: Entourage.KindClass } kind) return false;
        ctx.Remove(id);
        Images.DropIfUnused(ctx, kind.Str("image"), id);
        return true;
    }
}

/// <summary>A figure's kind changed in Properties is a built-in kind or one of the project's.</summary>
sealed class KindUpdate : IElementUpdate
{
    public void Updated(ICommandContext ctx, Entity before, Entity after)
    {
        if (after.Class != Entourage.Class || after.Str("kind") == before.Str("kind")) return;
        var kind = after.Str("kind");
        if (Entourage.Find(kind) == null && (kind == null || ctx.Model.Get(kind) is not { Class: Entourage.KindClass }))
            throw new CommandException($"An entourage is one of {string.Join(", ", Entourage.Kinds.Select(k => k.Key))}, or a kind of the project's.");
    }
}
