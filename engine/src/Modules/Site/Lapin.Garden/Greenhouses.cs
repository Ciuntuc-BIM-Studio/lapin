using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// A polytunnel or a simple greenhouse (docs/plan-garden.md, G2a, decision 1137): a <c>LapinGreenhouse</c> of a type of the greenhouse
/// library (<see cref="GreenhouseTypes"/>), drawn in plan as a rectangle: its first end's middle <c>start</c>, the direction its length
/// runs (<c>angle</c>, degrees), its <c>length</c> and <c>width</c>; its type's values, and any of its own over them (<c>own</c>). Its
/// frames (hoops), purlins, bracing, doors, vents, covering and anchors are built from them on every ask, standing on the terrain
/// (IGround, else the storey). Written to IFC as an IfcElementAssembly USERDEFINED of IfcMember, IfcCovering or IfcPlate, IfcDoor,
/// IfcWindow, IfcDiscreteAccessory and IfcFooting parts (<see cref="GeometryPart.Ifc"/>), each part's GlobalId from
/// the greenhouse's and the part's key (hoop:3), so they stay when a value changes. What it measures is worked out, never stored.
/// </summary>
public static class Greenhouses
{
    public const string Class = "LapinGreenhouse";
    public const string SteelMaterial = "Galvanised steel (greenhouse)", TimberMaterial = "Timber (greenhouse)", FilmMaterial = "Greenhouse film (polyethylene)",
        PolycarbonateMaterial = "Polycarbonate (greenhouse)", GlassMaterial = "Greenhouse glass", ConcreteMaterial = "Concrete (greenhouse footing)";
    const string SteelColor = "#a9b0b6", TimberColor = "#b08a5a", FilmColor = "#e6f0f2", PolycarbonateColor = "#dcecf0", GlassColor = "#cfe5ec", ConcreteColor = "#a8a8a8";

    /// <summary>The film widths sold (m, indicative): the narrowest that covers the arch with its burial is the one to order.</summary>
    public static readonly double[] FilmWidths = [4, 6, 8, 9, 10, 12, 14, 16];

    // ---- Placement ----

    /// <summary>Where a greenhouse stands: its first end's middle, the direction its length runs (radians), its length and width.</summary>
    public sealed record Placement(Vec2 Start, double Angle, double Length, double Width)
    {
        public Vec2 U => new(Math.Cos(Angle), Math.Sin(Angle));
        public Vec2 V => new(-Math.Sin(Angle), Math.Cos(Angle));
        /// <summary>A point s along the length, t across it (left of the direction positive).</summary>
        public Vec2 At(double s, double t) => Start + U * s + V * t;
        /// <summary>The footprint, counter-clockwise from the first end's right corner.</summary>
        public IReadOnlyList<Vec2> Corners => [At(0, -Width / 2), At(Length, -Width / 2), At(Length, Width / 2), At(0, Width / 2)];
    }

    public static Placement PlacementOf(Entity e) =>
        new(Args.PointOf(e.Attrs["start"]), e.Num("angle") * Math.PI / 180, Math.Max(1, e.Num("length", 20)), Math.Max(1, e.Num("width", 6)));

    /// <summary>The greenhouse's values: its type's (the shipped tunnel when the type is gone), its own over them, its own size.</summary>
    public static GreenhouseSpec SpecOf(IModelView m, Entity e)
    {
        var basis = GreenhouseTypes.Find(m, e.Str("type")) ?? GreenhouseTypes.OfKind(null);
        var spec = e.Attrs["own"] is JsonObject own ? GreenhouseTypes.Read(own, basis) ?? basis : basis;
        return spec with { Width = Math.Max(1, e.Num("width", spec.Width)), Length = Math.Max(1, e.Num("length", spec.Length)) };
    }

    // ---- The frame's section ----

    /// <summary>
    /// The greenhouse across (t across, z up), its frame's centreline from its right foot (t = −W/2) over the top to its left foot
    /// (t = +W/2): a tunnel's legs and its semi-ellipse (a semicircle when its rise is half its width), a gothic tunnel's legs and two
    /// arcs meeting at its apex, a greenhouse's walls and its two pitches, a lean-to's low front wall, its pitch and its high back
    /// against the wall (left). Curves in chords by <see cref="Chords"/>.
    /// </summary>
    public static List<Vec2> Section(GreenhouseSpec s)
    {
        double w = s.Width / 2, side = Math.Min(s.Side, s.Height - 0.05), rise = s.Height - side;
        var o = new List<Vec2> { new(-w, 0) };
        if (side > 1e-6) o.Add(new Vec2(-w, side));
        switch (s.Kind)
        {
            case "tunnel":
                // P(θ) = (0, side) + (w, 0)·cos θ + (0, rise)·sin θ, θ from π to 0 (the foot at −W/2 over the top to +W/2), a quarter at a
                // time so the top is one of its points.
                foreach (var p in Chords.EllipseArc(new Vec2(0, side), new Vec2(w, 0), rise / w, Math.PI, -Math.PI / 2, 4).Skip(1)) o.Add(p);
                foreach (var p in Chords.EllipseArc(new Vec2(0, side), new Vec2(w, 0), rise / w, Math.PI / 2, -Math.PI / 2, 4).Skip(1)) o.Add(p);
                break;
            case "gothic":
            {
                // The right arc from its foot F to the apex A, its centre C on the normal to its tangent at A (pitched by apex°).
                Vec2 f = new(-w, side), a = new(0, s.Height);
                var alpha = Math.Min(s.Apex * Math.PI / 180, Math.Atan2(rise, w) - 0.02);
                if (alpha < 0) alpha = 0;
                Vec2 n = new(Math.Sin(alpha), -Math.Cos(alpha));
                var fa = f - a;
                var r = Vec2.Dot(fa, fa) / (2 * Vec2.Dot(fa, n));
                var c = a + n * r;
                double from = Math.Atan2(f.Y - c.Y, f.X - c.X), to = Math.Atan2(a.Y - c.Y, a.X - c.X);
                var sweep = to - from;
                while (sweep > Math.PI) sweep -= 2 * Math.PI;
                while (sweep <= -Math.PI) sweep += 2 * Math.PI;
                var arc = Chords.Arc(c, r, from, sweep, 4);
                foreach (var p in arc.Skip(1)) o.Add(p);
                for (var i = arc.Count - 2; i >= 0; i--) o.Add(new Vec2(-arc[i].X, arc[i].Y));
                break;
            }
            case "leanto":
                o.Add(new Vec2(w, s.Height));
                break;
            default:
                o.Add(new Vec2(0, s.Height));
                if (side > 1e-6) o.Add(new Vec2(w, side));
                break;
        }
        if (s.Kind == "leanto" || side > 1e-6) o.Add(new Vec2(w, 0));
        else if ((o[^1] - new Vec2(w, 0)).Length > 1e-9) o.Add(new Vec2(w, 0));
        else o[^1] = new Vec2(w, 0);
        return o;
    }

    /// <summary>How many of the section's points the covering runs over: all but a lean-to's back, which stands against its wall.</summary>
    public static int CoverPoints(GreenhouseSpec s, IReadOnlyList<Vec2> section) => s.Kind == "leanto" ? section.Count - 1 : section.Count;

    static double Length(IReadOnlyList<Vec2> pts, int count = -1)
    {
        var n = count < 0 ? pts.Count : count;
        var l = 0.0;
        for (var i = 0; i + 1 < n; i++) l += (pts[i + 1] - pts[i]).Length;
        return l;
    }

    /// <summary>The point <paramref name="along"/> metres along a polyline, and its segment's index.</summary>
    static (Vec2 P, int Seg) PointAlong(IReadOnlyList<Vec2> pts, double along)
    {
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var l = (pts[i + 1] - pts[i]).Length;
            if (along <= l + 1e-12 || i + 2 == pts.Count) return (pts[i] + (pts[i + 1] - pts[i]) * (l > 0 ? Math.Clamp(along / l, 0, 1) : 0), i);
            along -= l;
        }
        return (pts[^1], Math.Max(0, pts.Count - 2));
    }

    /// <summary>The outward normal of the section's segment i: the section runs from t = −W/2 up, over the top, down to +W/2, so outward is its left.</summary>
    static Vec2 Outward(IReadOnlyList<Vec2> pts, int i)
    {
        var d = pts[i + 1] - pts[i];
        var l = d.Length;
        return l > 0 ? new Vec2(-d.Y / l, d.X / l) : new Vec2(0, 1);
    }

    /// <summary>The section's outward normal at point j (the mitre of its two segments) and how far it stretches (1 / cos of half the turn).</summary>
    static (Vec2 N, double Stretch) MitreAt(IReadOnlyList<Vec2> pts, int j)
    {
        if (j == 0) return (Outward(pts, 0), 1);
        if (j == pts.Count - 1) return (Outward(pts, j - 1), 1);
        Vec2 a = Outward(pts, j - 1), b = Outward(pts, j);
        var m = a + b;
        if (m.Length < 1e-9) return (a, 1);
        m *= 1 / m.Length;
        return (m, 1 / Math.Max(0.3, Vec2.Dot(m, a)));
    }

    /// <summary>The section's height over t (its upper part, the covering's line), or null outside it.</summary>
    public static double? HeightAt(IReadOnlyList<Vec2> pts, double t)
    {
        double? best = null;
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            Vec2 a = pts[i], b = pts[i + 1];
            if (Math.Abs(b.X - a.X) < 1e-12) { if (Math.Abs(a.X - t) < 1e-9) best = Math.Max(best ?? 0, Math.Max(a.Y, b.Y)); continue; }
            if (t < Math.Min(a.X, b.X) - 1e-9 || t > Math.Max(a.X, b.X) + 1e-9) continue;
            var z = a.Y + (b.Y - a.Y) * (t - a.X) / (b.X - a.X);
            best = Math.Max(best ?? z, z);
        }
        return best;
    }

    /// <summary>The section's area (the end wall's, the air's across).</summary>
    public static double SectionArea(IReadOnlyList<Vec2> pts) => Math.Abs(Polygon2.SignedArea(pts));

    // ---- Layout ----

    /// <summary>The frames' places along the length: both ends, no further apart than the spacing (a 20 m tunnel at 1.5 m: 15 hoops 1.43 m apart).</summary>
    public static List<double> Frames(double length, double spacing)
    {
        var bays = Math.Max(1, (int)Math.Ceiling(length / spacing - 1e-9));
        return [.. Enumerable.Range(0, bays + 1).Select(i => length * i / bays)];
    }

    /// <summary>A purlin: where it runs across the section (its point on the frame's centreline), and what it is.</summary>
    public sealed record PurlinAt(Vec2 At, Vec2 N, string Name);

    /// <summary>
    /// The purlins: a tunnel's spread evenly over its arch (the middle one its ridge when their count is odd); a greenhouse's eaves and
    /// ridge (a lean-to's eaves front and back) and the count given between them on each pitch.
    /// </summary>
    public static List<PurlinAt> Purlins(GreenhouseSpec s, IReadOnlyList<Vec2> section)
    {
        var o = new List<PurlinAt>();
        var total = Length(section);
        if (s.Tunnel)
        {
            for (var i = 0; i < s.Purlins; i++)
            {
                var (p, seg) = PointAlong(section, total * (i + 1) / (s.Purlins + 1));
                o.Add(new PurlinAt(p, Outward(section, seg), s.Purlins % 2 == 1 && i == s.Purlins / 2 ? "Ridge purlin" : "Purlin"));
            }
            return o;
        }
        // The eaves and the ridge (a lean-to's eaves and its wall plate), then the purlins between on each pitch (not on the walls).
        for (var j = 1; j + 1 < section.Count; j++)
            o.Add(new PurlinAt(section[j], MitreAt(section, j).N,
                section[j].Y < s.Height - 1e-9 ? "Eave purlin" : s.Kind == "leanto" ? "Wall plate" : "Ridge purlin"));
        for (var i = 0; i + 1 < CoverPoints(s, section); i++)
        {
            Vec2 a = section[i], b = section[i + 1];
            if (Math.Abs(b.X - a.X) < 1e-6) continue;
            for (var k = 0; k < s.Purlins; k++) o.Add(new PurlinAt(a + (b - a) * ((k + 1.0) / (s.Purlins + 1)), Outward(section, i), "Purlin"));
        }
        return o;
    }

    /// <summary>A door in an end: which end, its number there, its middle across (t), its width and height (the height held under the frame).</summary>
    public sealed record DoorAt(string End, int Index, double T, double Width, double Height);

    public static List<DoorAt> Doors(GreenhouseSpec s, IReadOnlyList<Vec2> section, List<string>? notes = null)
    {
        var o = new List<DoorAt>();
        foreach (var (end, count) in new[] { ("front", s.DoorsFront), ("back", s.DoorsBack) })
        {
            if (count <= 0) continue;
            var dw = Math.Min(s.DoorWidth, s.Width * 0.9 / count);
            if (dw < s.DoorWidth - 1e-9) notes?.Add($"The doors are narrowed to {dw:0.00} m to fit the end.");
            for (var k = 0; k < count; k++)
            {
                var t = -s.Width / 2 + s.Width * (k + 1) / (count + 1);
                var room = Math.Min(HeightAt(section, t - dw / 2) ?? 0, HeightAt(section, t + dw / 2) ?? 0) - 0.1;
                var h = Math.Min(s.DoorHeight, room);
                if (h < s.DoorHeight - 1e-9) notes?.Add($"A door is lowered to {h:0.00} m to fit under the frame.");
                if (h >= 1.0) o.Add(new DoorAt(end, k + 1, t, dw, h));
            }
        }
        return o;
    }

    // ---- Geometry ----

    /// <summary>A world point: s along, t across, z over the greenhouse's ground.</summary>
    sealed class Frame3(Placement p, double z0)
    {
        public readonly Placement P = p;
        public readonly double Z0 = z0;
        public Vec3 At(double s, double t, double z) { var q = P.At(s, t); return new Vec3(q.X, q.Y, Z0 + z); }
        public Vec3 U => new(P.U.X, P.U.Y, 0);
        /// <summary>A direction in the section's plane (t across, z up) in the world.</summary>
        public Vec3 Across(Vec2 n) => new(P.V.X * n.X, P.V.Y * n.X, n.Y);
    }

    /// <summary>A profile's ring about a centre: B along <paramref name="e1"/>, H along <paramref name="e2"/> (stretched by a mitre); a round tube in chords.</summary>
    static List<Vec3> Ring(Profile p, Vec3 c, Vec3 e1, Vec3 e2, double stretch = 1)
    {
        if (p.IsRound)
        {
            var r = p.D / 2;
            var n = Chords.Count(r, 2 * Math.PI, 6, Math.PI / 3);
            return [.. Enumerable.Range(0, n).Select(k => { var a = 2 * Math.PI * k / n; return c + e1 * (r * Math.Cos(a)) + e2 * (r * Math.Sin(a) * stretch); })];
        }
        double b = p.B / 2, h = p.H / 2 * stretch;
        return [c - e1 * b - e2 * h, c + e1 * b - e2 * h, c + e1 * b + e2 * h, c - e1 * b + e2 * h];
    }

    /// <summary>A straight member from a to b of a profile, its H along <paramref name="hint"/> (made square to the member).</summary>
    static Solid? Bar(Vec3 a, Vec3 b, Profile p, Vec3 hint)
    {
        var d = b - a;
        if (d.Length < 1e-6) return null;
        d *= 1 / d.Length;
        var e1 = Vec3.Cross(hint, d);
        if (e1.Length < 1e-6) e1 = Vec3.Cross(new Vec3(0, 0, 1), d);
        if (e1.Length < 1e-6) e1 = new Vec3(1, 0, 0);
        e1 *= 1 / e1.Length;
        var e2 = Vec3.Cross(d, e1);
        return Lofts.Rings([Ring(p, a, e1, e2), Ring(p, b, e1, e2)], "member");
    }

    /// <summary>A frame (a hoop) along the section at s: rings at its points, square to it, mitred at its corners.</summary>
    static Solid? Hoop(Frame3 f, IReadOnlyList<Vec2> section, double s, Profile p, double offset = 0)
    {
        var rings = new List<IReadOnlyList<Vec3>>();
        for (var j = 0; j < section.Count; j++)
        {
            var (n, stretch) = MitreAt(section, j);
            var at = section[j] + n * (offset * stretch);
            rings.Add(Ring(p, f.At(s, at.X, at.Y), f.U, f.Across(n), stretch));
        }
        return Lofts.Rings(rings, "member");
    }

    /// <summary>The section's points offset outward by d (mitred), from index 0 to count.</summary>
    static List<Vec2> Offset(IReadOnlyList<Vec2> section, int count, double d)
    {
        var sub = section.Take(count).ToList();
        return [.. sub.Select((p, j) => { var (n, stretch) = MitreAt(sub, j); return p + n * (d * stretch); })];
    }

    /// <summary>Everything a greenhouse is made of, laid out: its values, where it stands, its section, frames, purlins, doors.</summary>
    public sealed record Layout(GreenhouseSpec Spec, Placement Place, List<Vec2> Section, int Cover, List<double> Frames, List<PurlinAt> Purlins, List<DoorAt> Doors, List<string> Notes);

    public static Layout LayoutOf(IModelView m, Entity e)
    {
        var s = SpecOf(m, e);
        var section = Section(s);
        var notes = new List<string>();
        return new Layout(s, PlacementOf(e), section, CoverPoints(s, section), Frames(s.Length, s.Spacing), Purlins(s, section), Doors(s, section, notes), notes);
    }

    /// <summary>The ground the greenhouse stands on: the lowest of the terrain's under its corners (IGround), else its storey's.</summary>
    public static double GroundOf(IModelView m, Entity e, IServices? services, Placement p)
    {
        var ground = services?.Get<IGround>();
        var storey = Spatial.Elevation(m, e);
        if (ground == null) return storey;
        var hs = p.Corners.Select(c => ground.ElevationAt(m, c.X, c.Y)).OfType<double>().ToList();
        return hs.Count > 0 ? hs.Min() : storey;
    }

    static string FrameMaterialOf(Profile p) => p.Shape == "timber" ? TimberMaterial : SteelMaterial;
    static string FrameColorOf(Profile p) => p.Shape == "timber" ? TimberColor : SteelColor;
    static (string Material, string Color) CoverLook(GreenhouseSpec s) => s.Covering switch
    {
        "glass" => (GlassMaterial, GlassColor),
        "polycarbonate" => (PolycarbonateMaterial, PolycarbonateColor),
        _ => (FilmMaterial, FilmColor),
    };

    /// <summary>The covering drawn: its own thickness, at least 2 mm so the screen draws it (the quantities take its own).</summary>
    static double DrawnThickness(GreenhouseSpec s) => Math.Max(0.002, s.Thickness * s.Layers);

    /// <summary>A part in its material (by the material's id, when the project has it: the commands make it) and its own IFC kind.</summary>
    static GeometryPart Part(IModelView m, string name, string color, Solid solid, string material, string key, PartIfcClass ifc) =>
        new(name, color, solid, Materials.Find(m, material)?.Id, key) { Ifc = ifc };

    /// <summary>
    /// The greenhouse's geometry: in plan its footprint, its frames across it, its ridge, its doors with their swings (a sliding
    /// door's leaf and the way it slides) and its roof vents; its body: a part per frame (hoop:n, frame:n), per purlin, per brace,
    /// per door frame and vent, the base rails and roll-up bars, the covering (its arch or roof and sides, each end), the ground
    /// anchors or the strip footing.
    /// </summary>
    public static ElementGeometry? Geometry(Entity e, IModelView m, IServices? services)
    {
        var l = LayoutOf(m, e);
        var s = l.Spec;
        var f = new Frame3(l.Place, GroundOf(m, e, services, l.Place));
        var parts = new List<GeometryPart>();
        var (fm, fc) = (FrameMaterialOf(s.Frame), FrameColorOf(s.Frame));
        var (pm, pc) = (FrameMaterialOf(s.Purlin), FrameColorOf(s.Purlin));
        var (bm, bc) = (FrameMaterialOf(s.Brace), FrameColorOf(s.Brace));
        var section = l.Section;
        var L = s.Length;

        // Frames.
        var frameName = s.Tunnel ? "Hoop" : "Frame";
        for (var i = 0; i < l.Frames.Count; i++)
            if (Hoop(f, section, l.Frames[i], s.Frame) is { } hoop)
                parts.Add(Part(m, $"{frameName} {i + 1}", fc, hoop, fm, $"{(s.Tunnel ? "hoop" : "frame")}:{i + 1}", new("IfcMember", "USERDEFINED", frameName)));

        // Purlins, under the frames (inward by half of both).
        var inward = -(s.Frame.Depth + s.Purlin.Depth) / 2;
        for (var k = 0; k < l.Purlins.Count; k++)
        {
            var pu = l.Purlins[k];
            var n = pu.N;
            var at = pu.At + n * inward;
            if (Bar(f.At(-s.Frame.Width / 2, at.X, at.Y), f.At(L + s.Frame.Width / 2, at.X, at.Y), s.Purlin, f.Across(n)) is { } bar)
                parts.Add(Part(m, $"{pu.Name} {k + 1}", pc, bar, pm, $"purlin:{k + 1}", new("IfcMember", "PURLIN")));
        }

        // Bracing: in the end bays, on each side (a lean-to's front only), from near a frame's foot up to the next frame.
        var total = Length(section);
        var bays = l.Frames.Count - 1;
        var braced = Enumerable.Range(0, Math.Min(s.Bracing, bays)).Concat(Enumerable.Range(Math.Max(0, bays - s.Bracing), Math.Min(s.Bracing, bays))).Distinct().OrderBy(x => x).ToList();
        var lowAt = Math.Min(0.15, total * 0.05);
        var highAt = Math.Min(total * 0.3, s.Tunnel ? total * 0.3 : Math.Max(s.Side * 0.85, total * 0.15));
        var braceNo = 0;
        foreach (var bay in braced)
            foreach (var right in s.Kind == "leanto" ? [true] : new[] { true, false })
            {
                var path = right ? section : [.. section.AsEnumerable().Reverse()];
                var (p0, g0) = PointAlong(path, lowAt);
                var (p1, _) = PointAlong(path, highAt);
                var n0 = right ? Outward(section, g0) : Outward(section, section.Count - 2 - g0);
                var off = n0 * (-(s.Frame.Depth + s.Brace.Depth) / 2);
                var (sa, sb) = bay < bays / 2.0 ? (l.Frames[bay], l.Frames[bay + 1]) : (l.Frames[bay + 1], l.Frames[bay]);
                if (Bar(f.At(sa, p0.X + off.X, p0.Y + off.Y), f.At(sb, p1.X + off.X, p1.Y + off.Y), s.Brace, f.Across(n0)) is { } br)
                    parts.Add(Part(m, $"Brace {++braceNo}", bc, br, bm, $"brace:{braceNo}", new("IfcMember", "BRACE")));
            }

        // Base rails and roll-up bars along the sides.
        if (s.Anchor == "baseRail")
            foreach (var (side, t) in new[] { ("right", -s.Width / 2), ("left", s.Width / 2) })
                if (Bar(f.At(-s.Frame.Width / 2, t, s.Purlin.Depth / 2), f.At(L + s.Frame.Width / 2, t, s.Purlin.Depth / 2), s.Purlin, new Vec3(0, 0, 1)) is { } rail)
                    parts.Add(Part(m, "Base rail", pc, rail, pm, $"rail:{side}", new("IfcMember", "USERDEFINED", "Base rail")));
        var cover = Offset(section, l.Cover, s.Frame.Depth / 2 + 0.001);
        var th = DrawnThickness(s);
        if (s.RollUp > 0)
            foreach (var (side, t) in s.Kind == "leanto" ? [("right", -1.0)] : new[] { ("right", -1.0), ("left", 1.0) })
                if (SideAt(section, s.RollUp, t) is { } at)
                {
                    var r = s.Purlin.Depth / 2 + th + s.Frame.Depth / 2;
                    if (Bar(f.At(0, at.X + t * r, at.Y), f.At(L, at.X + t * r, at.Y), s.Purlin, new Vec3(0, 0, 1)) is { } bar)
                        parts.Add(Part(m, "Roll-up bar", pc, bar, pm, $"rollup:{side}", new("IfcMember", "USERDEFINED", "Roll-up bar")));
                }

        // Doors: their frames (jambs up to the end frame, a head at the door's height), in the end's plane.
        foreach (var d in l.Doors)
        {
            var sEnd = d.End == "front" ? 0 : L;
            var solids = new List<Solid>();
            double t0 = d.T - d.Width / 2, t1 = d.T + d.Width / 2;
            var up = f.U;
            foreach (var t in new[] { t0, t1 })
                if (Bar(f.At(sEnd, t, 0), f.At(sEnd, t, (HeightAt(section, t) ?? d.Height) - s.Frame.Depth / 2), s.Purlin, up) is { } jamb) solids.Add(jamb);
            if (Bar(f.At(sEnd, t0, d.Height), f.At(sEnd, t1, d.Height), s.Purlin, up) is { } head) solids.Add(head);
            if (solids.Count > 0)
                parts.Add(Part(m, $"Door {(d.End == "front" ? "front" : "back")} {d.Index}", pc, Beds.Combine(solids, "door"), pm, $"door:{d.End}:{d.Index}", new(IfcClass.Door, "DOOR")));
        }

        // Vents: roof vents in the bays along the top (alternating sides), end vents high in the ends.
        foreach (var (key, corners) in RoofVents(l))
        {
            var pts = corners.Select(c => f.At(c.S, c.P.X, c.P.Y)).ToList();
            var solids = new List<Solid>();
            for (var k = 0; k < 4; k++) if (Bar(pts[k], pts[(k + 1) % 4], s.Brace, new Vec3(0, 0, 1)) is { } b) solids.Add(b);
            if (solids.Count > 0) parts.Add(Part(m, "Roof vent", bc, Beds.Combine(solids, "vent"), bm, key, new(IfcClass.Window, "SKYLIGHT")));
        }
        foreach (var (key, sEnd, rect) in EndVents(l))
        {
            var pts = rect.Select(c => f.At(sEnd, c.X, c.Y)).ToList();
            var solids = new List<Solid>();
            for (var k = 0; k < 4; k++) if (Bar(pts[k], pts[(k + 1) % 4], s.Brace, f.U) is { } b) solids.Add(b);
            if (solids.Count > 0) parts.Add(Part(m, "End vent", bc, Beds.Combine(solids, "vent"), bm, key, new(IfcClass.Window, "WINDOW")));
        }

        // The covering: over the frames (a lean-to's front and roof), and each end, outside the end frames.
        var (cm, cc) = CoverLook(s);
        var film = s.Covering == "film";
        var outer = Offset(section, l.Cover, s.Frame.Depth / 2 + 0.001 + th);
        var ribbon = cover.Concat(Enumerable.Reverse(outer)).ToList();
        var e0 = -s.Frame.Width / 2 - th;
        var e1 = L + s.Frame.Width / 2 + th;
        if (Lofts.Rings([ribbon.Select(p => f.At(e0, p.X, p.Y)).ToList(), ribbon.Select(p => f.At(e1, p.X, p.Y)).ToList()], "cover") is { } roof)
            parts.Add(Part(m, s.Tunnel ? "Covering over the hoops" : "Roof and sides covering", cc, roof, cm, "cover:roof",
                film ? new("IfcCovering", "ROOFING") : new("IfcPlate", "SHEET", s.Covering == "glass" ? "Glazing" : "Polycarbonate sheet")));
        var end = EndOutline(l);
        foreach (var (key, a, b) in new[] { ("cover:front", e0, -s.Frame.Width / 2), ("cover:back", L + s.Frame.Width / 2, e1) })
            if (Lofts.Rings([end.Select(p => f.At(a, p.X, p.Y)).ToList(), end.Select(p => f.At(b, p.X, p.Y)).ToList()], "cover") is { } wall)
                parts.Add(Part(m, key == "cover:front" ? "Front end covering" : "Back end covering", cc, wall, cm, key,
                    film ? new("IfcCovering", "CLADDING") : new("IfcPlate", "SHEET", s.Covering == "glass" ? "Glazing" : "Polycarbonate sheet")));

        // Anchors: a stake under each foot of each frame, or a concrete strip under its sides and ends.
        if (s.Anchor == "footing")
        {
            double fw = s.FootingWidth, fd = s.FootingDepth, w2 = s.Width / 2;
            var boxes = new List<Solid>();
            void Box(double s0, double s1, double t0, double t1)
            {
                Vec2[] fp = [l.Place.At(s0, t0), l.Place.At(s1, t0), l.Place.At(s1, t1), l.Place.At(s0, t1)];
                if (Prism.ExtrudeFootprint(Polygon2.EnsureCcw(fp).ToList(), f.Z0 - fd, fd, "footing") is { } b) boxes.Add(b);
            }
            Box(-fw / 2, L + fw / 2, -w2 - fw / 2, -w2 + fw / 2);
            Box(-fw / 2, L + fw / 2, w2 - fw / 2, w2 + fw / 2);
            Box(-fw / 2, fw / 2, -w2 + fw / 2, w2 - fw / 2);
            Box(L - fw / 2, L + fw / 2, -w2 + fw / 2, w2 - fw / 2);
            if (boxes.Count > 0) parts.Add(Part(m, "Strip footing", ConcreteColor, Beds.Combine(boxes, "footing"), ConcreteMaterial, "footing", new(IfcClass.Footing, "STRIP_FOOTING")));
        }
        else
        {
            var stake = new Profile("round", D: s.Frame.Width + 0.01, T: 0.002);
            var stakes = new List<Solid>();
            foreach (var sf in l.Frames)
                foreach (var t in new[] { -s.Width / 2, s.Width / 2 })
                    if (Bar(f.At(sf, t, -s.StakeDepth), f.At(sf, t, 0.15), stake, f.U) is { } st) stakes.Add(st);
            if (stakes.Count > 0) parts.Add(Part(m, "Ground anchors", SteelColor, Beds.Combine(stakes, "anchor"), SteelMaterial, "anchors", new("IfcDiscreteAccessory", "USERDEFINED", "Ground anchor")));
        }

        return new ElementGeometry(parts, Plan(l), l.Place.Corners, l.Notes.Count > 0 ? l.Notes.Distinct().ToList() : null);
    }

    /// <summary>The point of the section's side (right: −1, left: +1) at height z, on the frame's centreline.</summary>
    static Vec2? SideAt(IReadOnlyList<Vec2> section, double z, double side)
    {
        var half = side < 0 ? section.Take(section.Count / 2 + 1).ToList() : section.Skip(section.Count / 2).Reverse().ToList();
        for (var i = 0; i + 1 < half.Count; i++)
        {
            Vec2 a = half[i], b = half[i + 1];
            if ((a.Y <= z && z <= b.Y) || (b.Y <= z && z <= a.Y))
            {
                var k = Math.Abs(b.Y - a.Y) < 1e-12 ? 0 : (z - a.Y) / (b.Y - a.Y);
                return a + (b - a) * k;
            }
        }
        return null;
    }

    /// <summary>The end wall's outline (t, z): the covered section closed along the ground (a lean-to's back down its wall).</summary>
    static List<Vec2> EndOutline(Layout l)
    {
        var pts = l.Section.ToList();
        if ((pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
        return pts;
    }

    /// <summary>The roof vents: in bays spread along the length, near the top, alternating sides; each its four corners (s, section point).</summary>
    static List<(string Key, (double S, Vec2 P)[] Corners)> RoofVents(Layout l)
    {
        var s = l.Spec;
        var o = new List<(string, (double, Vec2)[])>();
        if (s.RoofVents <= 0) return o;
        var outer = Offset(l.Section, l.Cover, s.Frame.Depth / 2 + DrawnThickness(s) + s.Brace.Depth / 2 + 0.002);
        var total = Length(outer);
        // The top: a tunnel's or a greenhouse's ridge halfway over, a lean-to's high back at the covering's end.
        var top = s.Kind == "leanto" ? total : total / 2;
        var along = Math.Min(1.2, s.Spacing * 0.8);
        for (var j = 0; j < s.RoofVents; j++)
        {
            var mid = s.Length * (j + 0.5) / s.RoofVents;
            // 0.6 m down the slope from 0.12 m under the top: on the first side, then the other, in turn (a lean-to's one pitch only).
            var first = s.Kind == "leanto" || j % 2 == 0;
            var (a0, a1) = first ? (Math.Max(0, top - 0.72), top - 0.12) : (top + 0.12, Math.Min(total, top + 0.72));
            Vec2 p0 = PointAlong(outer, a0).P, p1 = PointAlong(outer, a1).P;
            o.Add(($"vent:roof:{j + 1}", [(mid - along / 2, p0), (mid + along / 2, p0), (mid + along / 2, p1), (mid - along / 2, p1)]));
        }
        return o;
    }

    /// <summary>The end vents: high in each end, side by side, 0.6 × 0.4 m, under the frame; each its rectangle (t, z) in its end's plane.</summary>
    static List<(string Key, double S, Vec2[] Rect)> EndVents(Layout l)
    {
        var s = l.Spec;
        var o = new List<(string, double, Vec2[])>();
        if (s.EndVents <= 0) return o;
        const double w = 0.6, h = 0.4;
        foreach (var (end, sEnd) in new[] { ("front", 0.0), ("back", s.Length) })
            for (var k = 0; k < s.EndVents; k++)
            {
                var t = -s.Width / 2 + s.Width * (k + 1) / (s.EndVents + 1);
                var top = Math.Min(HeightAt(l.Section, t - w / 2) ?? 0, HeightAt(l.Section, t + w / 2) ?? 0) - s.Frame.Depth;
                var bottom = top - h;
                var doors = l.Doors.Where(d => d.End == end && Math.Abs(d.T - t) < (d.Width + w) / 2).Select(d => d.Height + s.Purlin.Depth).DefaultIfEmpty(0).Max();
                if (bottom < Math.Max(0.5, doors)) continue;
                o.Add(($"vent:{end}:{k + 1}", sEnd, [new(t - w / 2, bottom), new(t + w / 2, bottom), new(t + w / 2, top), new(t - w / 2, top)]));
            }
        return o;
    }

    /// <summary>The plan: the footprint, the frames across it, a greenhouse's ridge, the doors and their swings, the roof vents dashed.</summary>
    static List<PlanItem> Plan(Layout l)
    {
        var s = l.Spec;
        var p = l.Place;
        var o = new List<PlanItem> { new("symbol", true, p.Corners) };
        foreach (var sf in l.Frames.Skip(1).Take(l.Frames.Count - 2))
            o.Add(new PlanItem("symbol", false, [p.At(sf, -s.Width / 2), p.At(sf, s.Width / 2)], PlanDetail.Medium, PlanDetail.Fine, new Lapin.Drawing.LineStyleSpec(Color: "#7d8790")));
        if (s.Kind == "gable" || s.Kind == "gothic") o.Add(new PlanItem("dashed", false, [p.At(0, 0), p.At(s.Length, 0)], PlanDetail.Medium, PlanDetail.Fine));
        if (s.Kind == "leanto") o.Add(new PlanItem("symbol", false, [p.At(0, s.Width / 2 - 0.05), p.At(s.Length, s.Width / 2 - 0.05)], PlanDetail.Medium, PlanDetail.Fine));
        foreach (var d in l.Doors)
        {
            // Outward: before the front end, past the back one.
            var (sEnd, dir) = d.End == "front" ? (0.0, -1.0) : (s.Length, 1.0);
            double t0 = d.T - d.Width / 2, t1 = d.T + d.Width / 2;
            if (s.DoorKind == "sliding")
            {
                var off = dir * 0.08;
                o.Add(new PlanItem("symbol", false, [p.At(sEnd + off, t0), p.At(sEnd + off, t1)]));
                // The way it slides: an arrow along the end.
                var a = sEnd + off * 2;
                o.Add(new PlanItem("symbol", false, [p.At(a, d.T - d.Width * 0.3), p.At(a, d.T + d.Width * 0.3), p.At(a + dir * 0.06, d.T + d.Width * 0.22)], PlanDetail.Medium, PlanDetail.Fine));
            }
            else
            {
                // A leaf hinged at its right jamb, opening out, and its swing.
                var hinge = p.At(sEnd, t0);
                var leaf = p.At(sEnd + dir * d.Width, t0);
                o.Add(new PlanItem("symbol", false, [hinge, leaf]));
                var start = Math.Atan2((leaf - hinge).Y, (leaf - hinge).X);
                var to = p.At(sEnd, t1) - hinge;
                var sweep = Math.Atan2(to.Y, to.X) - start;
                while (sweep > Math.PI) sweep -= 2 * Math.PI;
                while (sweep < -Math.PI) sweep += 2 * Math.PI;
                o.Add(new PlanItem("symbol", false, Chords.Arc(hinge, d.Width, start, sweep, 4), PlanDetail.Coarse, PlanDetail.Fine, new Lapin.Drawing.LineStyleSpec(Color: "#7d8790")));
            }
        }
        foreach (var (_, corners) in RoofVents(l))
            o.Add(new PlanItem("dashed", true, [.. corners.Select(c => p.At(c.S, c.P.X))], PlanDetail.Medium, PlanDetail.Fine));
        return o;
    }

    // ---- What it measures ----

    /// <summary>A role's members of one profile: how many, their whole length and weight.</summary>
    public sealed record Members(string Role, Profile Profile, int Count, double Length)
    {
        public double Weight => Length * Profile.MassPerMetre;
    }

    /// <summary>
    /// What a greenhouse measures, worked out on every ask: its frames and their length, its members by role and profile with their
    /// weight, its covering (film: the sheet over the arch with its burial and the wrap round the end frames, and the ends, by layers;
    /// panels: the pieces each face is cut into and the sheets they come from), doors, vents, anchors, footing, its footprint, covered
    /// area and volume of air, and the garden beds under it.
    /// </summary>
    public sealed record Takeoff(
        GreenhouseSpec Spec, int Frames, double FrameLength, List<Members> Members,
        double CoverLength, double EndArea, double CoverNet, double FilmSheetWidth, double? FilmRoll, double FilmArea, int Panels, int Sheets,
        int Doors, int RoofVents, int EndVents, double RollUpLength, int Stakes, double RailLength, double FootingLength, double FootingVolume,
        double Footprint, double Volume)
    {
        public double Weight => Members.Sum(x => x.Weight);
    }

    public static Takeoff Measure(IModelView m, Entity e) => Measure(LayoutOf(m, e));

    public static Takeoff Measure(Layout l)
    {
        var s = l.Spec;
        var section = l.Section;
        var frameLength = Length(section);
        var coverLength = Length(section, l.Cover);
        var endArea = SectionArea(EndOutline(l));
        var members = new List<Members> { new(s.Tunnel ? "Hoops" : "Frames", s.Frame, l.Frames.Count, l.Frames.Count * frameLength) };
        if (l.Purlins.Count > 0) members.Add(new("Purlins", s.Purlin, l.Purlins.Count, l.Purlins.Count * (s.Length + s.Frame.Width)));
        // Braces as the geometry lays them (their count and length from the same points).
        var bays = l.Frames.Count - 1;
        var braced = Enumerable.Range(0, Math.Min(s.Bracing, bays)).Concat(Enumerable.Range(Math.Max(0, bays - s.Bracing), Math.Min(s.Bracing, bays))).Distinct().Count();
        var sides = s.Kind == "leanto" ? 1 : 2;
        if (braced > 0)
        {
            var lowAt = Math.Min(0.15, frameLength * 0.05);
            var highAt = Math.Min(frameLength * 0.3, s.Tunnel ? frameLength * 0.3 : Math.Max(s.Side * 0.85, frameLength * 0.15));
            var (p0, _) = PointAlong(section, lowAt);
            var (p1, _) = PointAlong(section, highAt);
            var bay = s.Length / bays;
            var one = Math.Sqrt(bay * bay + (p1 - p0).Length * (p1 - p0).Length);
            members.Add(new("Bracing", s.Brace, braced * sides, braced * sides * one));
        }
        var rails = s.Anchor == "baseRail" ? 2 * (s.Length + s.Frame.Width) : 0;
        if (rails > 0) members.Add(new("Base rails", s.Purlin, 2, rails));
        var rollSides = s.RollUp > 0 ? Enumerable.Range(0, sides).Count(k => SideAt(section, s.RollUp, k == 0 ? -1 : 1) != null) : 0;
        if (rollSides > 0) members.Add(new("Roll-up bars", s.Purlin, rollSides, rollSides * s.Length));
        var doorFrames = l.Doors.Sum(d => (HeightAt(section, d.T - d.Width / 2) ?? d.Height) + (HeightAt(section, d.T + d.Width / 2) ?? d.Height) - s.Frame.Depth + d.Width);
        if (l.Doors.Count > 0) members.Add(new("Door frames", s.Purlin, l.Doors.Count, doorFrames));
        var vents = RoofVents(l).Count + EndVents(l).Count;
        if (vents > 0) members.Add(new("Vent frames", s.Brace, vents, RoofVents(l).Sum(v => 2 * (v.Corners[1].S - v.Corners[0].S) + 2 * (v.Corners[2].P - v.Corners[1].P).Length) + EndVents(l).Sum(v => 2 * (0.6 + 0.4))));
        // Merged by role and profile: two roles of one profile stay apart (the schedule lists both), the totals add.

        // The covering.
        var coverNet = coverLength * s.Length + 2 * endArea;
        double sheetWidth = 0, filmArea = 0; double? roll = null; int panels = 0, sheets = 0;
        if (s.Covering == "film")
        {
            // Across: the arch (or roof and walls) and its burial at each foot (a lean-to: its front foot, the back's edge lapped on the wall).
            sheetWidth = coverLength + (s.Kind == "leanto" ? s.Bury + s.Overlap : 2 * s.Bury);
            var roof = sheetWidth * (s.Length + 2 * s.Overlap);
            var ends = 2 * (endArea + s.Width * s.Bury);
            filmArea = (roof + ends) * s.Layers;
            roll = FilmWidths.Cast<double?>().FirstOrDefault(w => w >= sheetWidth - 1e-9);
        }
        else
        {
            var pieces = new List<double>();
            void Face(double width, double height)
            {
                var cols = (int)Math.Ceiling(width / s.SheetWidth - 1e-9);
                for (var c = 0; c < cols; c++) Column(height);
            }
            void Column(double height)
            {
                var rows = (int)Math.Ceiling(height / s.SheetLength - 1e-9);
                for (var r = 0; r < rows; r++) pieces.Add(Math.Min(s.SheetLength, height - r * s.SheetLength));
            }
            // A tunnel's sheets bent over its arch; a greenhouse's each flat face (a wall, a pitch).
            if (s.Tunnel) Face(s.Length, coverLength);
            else for (var i = 0; i + 1 < l.Cover; i++) Face(s.Length, (section[i + 1] - section[i]).Length);
            // The ends: columns across, each as tall as the end is over it.
            var end = EndOutline(l);
            var endCols = (int)Math.Ceiling(s.Width / s.SheetWidth - 1e-9);
            for (var k = 0; k < 2; k++)
                for (var c = 0; c < endCols; c++)
                {
                    double t0 = -s.Width / 2 + c * s.SheetWidth, t1 = Math.Min(s.Width / 2, t0 + s.SheetWidth);
                    var h = end.Where(p => p.X >= t0 - 1e-9 && p.X <= t1 + 1e-9).Select(p => p.Y).Concat([HeightAt(section, t0) ?? 0, HeightAt(section, t1) ?? 0]).Max();
                    Column(h);
                }
            panels = pieces.Count;
            // Glass panes are cut to size; polycarbonate pieces come from whole sheets, the longest first, each into the first with room.
            if (s.Covering == "glass") sheets = panels;
            else
            {
                var bins = new List<double>();
                foreach (var p in pieces.OrderByDescending(x => x))
                {
                    var i = bins.FindIndex(b => b + p <= s.SheetLength + 1e-9);
                    if (i < 0) bins.Add(p); else bins[i] += p;
                }
                sheets = bins.Count;
            }
        }

        var stakes = s.Anchor == "footing" ? 0 : 2 * l.Frames.Count;
        var footing = s.Anchor == "footing" ? 2 * (s.Length + s.Width) : 0;
        return new Takeoff(s, l.Frames.Count, frameLength, members, coverLength, endArea, coverNet, sheetWidth, roll, filmArea, panels, sheets,
            l.Doors.Count, RoofVents(l).Count, EndVents(l).Count, rollSides * s.Length, stakes, rails, footing, footing * s.FootingWidth * s.FootingDepth,
            s.Width * s.Length, endArea * s.Length);
    }

    /// <summary>The garden beds under a greenhouse: those whose middle is inside its footprint.</summary>
    public static List<Entity> BedsUnder(IModelView m, Entity gh)
    {
        var corners = PlacementOf(gh).Corners;
        return [.. m.OfClass(Beds.Class).Where(b => Beds.KindOf(b) != "row" && MiddleOf(b) is { } c && Polygon2.Contains(corners, c, 1e-6))];
    }

    /// <summary>The greenhouse a bed stands under (its middle inside the footprint), or null: what makes a bed protected.</summary>
    public static Entity? CoverOf(IModelView m, Entity bed)
    {
        if (MiddleOf(bed) is not { } c) return null;
        return m.OfClass(Class).FirstOrDefault(g => Polygon2.Contains(PlacementOf(g).Corners, c, 1e-6));
    }

    static Vec2? MiddleOf(Entity bed)
    {
        var pts = Beds.Contour(bed, Beds.KindOf(bed) == "row" ? "path" : "contour");
        if (pts.Count == 0) return null;
        var area = pts.Count >= 3 ? Polygon2.SignedArea(pts) : 0;
        if (Math.Abs(area) < 1e-9) return pts.Aggregate(new Vec2(0, 0), (a, p) => a + p) * (1.0 / pts.Count);
        double cx = 0, cy = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            Vec2 a = pts[i], b = pts[(i + 1) % pts.Count];
            var k = a.X * b.Y - b.X * a.Y;
            cx += (a.X + b.X) * k; cy += (a.Y + b.Y) * k;
        }
        return new Vec2(cx / (6 * area), cy / (6 * area));
    }

    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var q = Measure(m, e);
        var s = q.Spec;
        var under = BedsUnder(m, e);
        var list = new List<Quantity>
        {
            new("Frames", q.Frames, "COUNT", s.Tunnel ? "Hoops" : "Frames"),
            new("FrameLength", q.FrameLength, "LENGTH", s.Tunnel ? "Hoop length" : "Frame length"),
            new("Weight", q.Weight, "WEIGHT", "Members' weight"),
            new("Footprint", q.Footprint, "AREA", "Footprint"),
            new("CoveredArea", q.Footprint, "AREA", "Covered area"),
            new("Volume", q.Volume, "VOLUME", "Air volume"),
            new("CoverArea", q.CoverNet, "AREA", "Covered surface"),
            new("Doors", q.Doors, "COUNT", "Doors"),
            new("RoofVents", q.RoofVents, "COUNT", "Roof vents"),
            new("EndVents", q.EndVents, "COUNT", "End vents"),
            new("BedArea", under.Sum(b => { try { return Beds.LayoutOf(m, b).Area; } catch (CommandException) { return 0; } }), "AREA", "Beds under cover"),
        };
        if (s.Covering == "film") list.Add(new("FilmArea", q.FilmArea, "AREA", "Film, with burial and overlaps"));
        else { list.Add(new("Panels", q.Panels, "COUNT", "Panels")); list.Add(new("Sheets", q.Sheets, "COUNT", s.Covering == "glass" ? "Panes" : "Sheets")); }
        if (q.Stakes > 0) list.Add(new("Anchors", q.Stakes, "COUNT", "Ground anchors"));
        if (q.FootingVolume > 0) list.Add(new("FootingVolume", q.FootingVolume, "VOLUME", "Footing concrete"));
        yield return new QuantitySet("Lapin_GreenhouseQuantities", list);
        foreach (var x in q.Members)
            yield return new QuantitySet("Lapin_GreenhouseQuantities",
                [new("Count", x.Count, "COUNT", "Members"), new("Length", x.Length, "LENGTH", "Length"), new("Weight", x.Weight, "WEIGHT", "Weight")],
                $"members:{x.Role}", $"{x.Role}, {x.Profile.Label}", FrameMaterialOf(x.Profile));
    }

    /// <summary>What the properties panel shows of a greenhouse: its values, what it measures, the beds under it.</summary>
    public static JsonObject Summary(IModelView m, Entity e)
    {
        var l = LayoutOf(m, e);
        var q = Measure(l);
        var s = q.Spec;
        static double R(double v, int d = 3) => Math.Round(v, d);
        var under = BedsUnder(m, e);
        return new JsonObject
        {
            ["id"] = e.Id, ["type"] = e.Str("type"), ["spec"] = GreenhouseTypes.ToJson(s), ["kindLabel"] = s.KindLabel,
            ["frames"] = q.Frames, ["frameLength"] = R(q.FrameLength), ["spacing"] = R(l.Frames.Count > 1 ? l.Frames[1] - l.Frames[0] : 0),
            ["weight"] = R(q.Weight, 1), ["footprint"] = R(q.Footprint, 2), ["volume"] = R(q.Volume, 2), ["coverNet"] = R(q.CoverNet, 2),
            ["coverLength"] = R(q.CoverLength), ["endArea"] = R(q.EndArea),
            ["filmArea"] = R(q.FilmArea, 2), ["filmSheetWidth"] = R(q.FilmSheetWidth, 2), ["filmRoll"] = q.FilmRoll, ["panels"] = q.Panels, ["sheets"] = q.Sheets,
            ["doors"] = q.Doors, ["roofVents"] = q.RoofVents, ["endVents"] = q.EndVents, ["rollUpLength"] = R(q.RollUpLength, 2),
            ["stakes"] = q.Stakes, ["railLength"] = R(q.RailLength, 2), ["footingLength"] = R(q.FootingLength, 2), ["footingVolume"] = R(q.FootingVolume, 3),
            ["members"] = new JsonArray([.. q.Members.Select(x => (JsonNode)new JsonObject
            {
                ["role"] = x.Role, ["profile"] = x.Profile.Label, ["count"] = x.Count, ["length"] = R(x.Length, 2), ["weight"] = R(x.Weight, 1),
            })]),
            ["beds"] = new JsonArray([.. under.Select(b => (JsonNode)new JsonObject
            {
                ["id"] = b.Id, ["name"] = b.Name, ["area"] = R(SafeArea(m, b), 2),
            })]),
            ["notes"] = new JsonArray([.. l.Notes.Distinct().Select(n => (JsonNode)n)]),
        };
    }

    static double SafeArea(IModelView m, Entity b) { try { return Beds.LayoutOf(m, b).Area; } catch (CommandException) { return 0; } }

    // ---- Commands' helpers ----

    /// <summary>The materials a greenhouse's parts name, made when the project has none: its covering seen through (a material's own look).</summary>
    public static void EnsureMaterials(IEdit edit, GreenhouseSpec s)
    {
        foreach (var p in new[] { s.Frame, s.Purlin, s.Brace }) Materials.Ensure(edit, FrameMaterialOf(p), FrameColorOf(p));
        if (s.Anchor != "footing") Materials.Ensure(edit, SteelMaterial, SteelColor);
        else Materials.Ensure(edit, ConcreteMaterial, ConcreteColor);
        var (cm, cc) = CoverLook(s);
        if (Materials.Find(edit.Model, cm) == null)
        {
            var made = Materials.Ensure(edit, cm, cc);
            var attrs = made.CloneAttrs();
            // Seen through: film the most, polycarbonate milky, glass clear (the 3D view reads a material's own look first).
            attrs["transparency"] = s.Covering switch { "film" => 0.7, "polycarbonate" => 0.55, _ => 0.75 };
            attrs["roughness"] = s.Covering switch { "film" => 0.35, "polycarbonate" => 0.3, _ => 0.05 };
            if (s.Covering == "glass") attrs["transmission"] = 0.9;
            edit.Replace(made.With(attrs: attrs));
        }
    }
}
