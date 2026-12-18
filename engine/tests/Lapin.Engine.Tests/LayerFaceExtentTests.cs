using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's outermost layer past the wall's face (forum topic 508, decisions 3709 and PLACEHOLDER-LAYERPROJ,
/// docs/plan-layer-extents.md): a layer extent at the edge <c>exterior</c> or <c>interior</c>, positive, on the type or the
/// wall; a piece of its own, one body with its layer; mitred at L corners (no notch, no overlap), flush with a wall that does
/// not project, stopped at a T by the stem's outer lines, cut by openings; the wall's own faces (its bands) stay as they are.
/// </summary>
public sealed class LayerFaceExtentTests
{
    const double Height = 3, Plaster = 0.015, Brick = 0.25, D = 0.03;

    static JsonObject L(string material, double thickness, bool core = false) => new() { ["material"] = material, ["thickness"] = thickness, ["core"] = core };

    static string WallType(Fixture f) =>
        (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Plastered brick", ["layers"] = new JsonArray(L("Plaster", Plaster), L("Brick", Brick, true), L("Plaster", Plaster)) })!["id"]!;

    static void Set(Fixture f, string id, int layer, string edge, double offset, bool? cuts = null)
    {
        var a = new JsonObject { ["id"] = id, ["layer"] = layer, ["edge"] = edge, ["offset"] = offset };
        if (cuts != null) a["cuts"] = cuts;
        f.Run("architecture.setLayerExtent", a);
    }

    static List<GeometryPart> Parts(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).ToList();
    static double Volume(Fixture f, string id, string key) => Parts(f, id, key).Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static ISolidBooleans Booleans(Fixture f) => f.Session.Catalog.Get<ISolidBooleans>()!;

    static (double YMin, double YMax) Faces(Fixture f, string wall)
    {
        var bands = Walls.Section(f.Model, f.Model.Get(wall)!);
        return (bands.Min(b => b.From), bands.Max(b => b.To));
    }

    /// <summary>The side (-1 the face at the smallest offset, +1 the other) the type's first layer lies on.</summary>
    static int ExteriorSide(Fixture f, string wall)
    {
        var bands = Walls.Section(f.Model, f.Model.Get(wall)!);
        return Math.Abs(bands.First(b => b.Index == 0).From - bands.Min(b => b.From)) < 1e-9 ? -1 : 1;
    }

    static Solid Body(Fixture f, string id) => Booleans(f).Union([.. f.Session.Geometry(id)!.Parts.Select(p => p.Solid)])!;

    static double Common(Fixture f, Solid a, Solid b) => Booleans(f).Intersection(a, b) is { } s ? Measure.Volume(s) : 0;

    /// <summary>A box in plan [x0, x1] × [y0, y1] from 1 m to 2 m up.</summary>
    static Solid Probe(double x0, double y0, double x1, double y1, double z0 = 1, double z1 = 2) =>
        Prism.ExtrudeFootprint([new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1)], z0, z1 - z0, "probe")!;

    static double ProbeVolume(double x0, double y0, double x1, double y1, double z0 = 1, double z1 = 2) => (x1 - x0) * (y1 - y0) * (z1 - z0);

    static void Covered(Fixture f, Solid body, double x0, double y0, double x1, double y1) =>
        Assert.Equal(ProbeVolume(x0, y0, x1, y1), Common(f, body, Probe(x0, y0, x1, y1)), 7);

    static void Empty(Fixture f, Solid body, double x0, double y0, double x1, double y1) =>
        Assert.Equal(0, Common(f, body, Probe(x0, y0, x1, y1)), 7);

    [Fact]
    public void A_free_walls_outer_layer_projects_past_its_face_as_one_body_with_the_layer()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 5, 0, WallType(f), height: Height);
        var (yMin, yMax) = Faces(f, wall);
        var side = ExteriorSide(f, wall);
        var planBefore = f.Session.Geometry(wall)!.Plan!.Count(p => p.Kind == "cut");
        Set(f, wall, 0, WallFaceExtents.Exterior, D);
        // One body: the piece past the face joined to the layer; its volume the layer's and the piece's.
        Assert.Single(Parts(f, wall, "layer:0"));
        Assert.Equal(5 * Height * (Plaster + D), Volume(f, wall, "layer:0"), 6);
        Assert.Equal(5 * Height * Brick, Volume(f, wall, "layer:1"), 6);
        Assert.Equal(5 * Height * Plaster, Volume(f, wall, "layer:2"), 6);
        var ys = Parts(f, wall, "layer:0").SelectMany(p => p.Solid.Vertices).Select(v => v.Y).ToList();
        if (side < 0) Assert.Equal(yMin - D, ys.Min(), 6); else Assert.Equal(yMax + D, ys.Max(), 6);
        // Measured with its layer.
        Assert.Equal(5 * Height * (Plaster + D), f.Session.Quantities(wall).Single(q => q.Part == "layer:0").Quantities.Single(x => x.Name == "NetVolume").Value, 6);
        // In plan, the layer's cut reaches past the face, drawn with it as one outline (no more outlines than before).
        var cut = f.Session.Geometry(wall)!.Plan!.Where(p => p.Kind == "cut").ToList();
        Assert.Equal(planBefore, cut.Count);
        Assert.Contains(cut.SelectMany(p => p.Points), p => Math.Abs(p.Y - (side < 0 ? yMin - D : yMax + D)) < 1e-6);
        // The wall's faces (rooms, hosts, dimensions read them) stay where they were.
        Assert.Equal((yMin, yMax), Faces(f, wall));
        // The interior too.
        Set(f, wall, 2, WallFaceExtents.Interior, 0.05);
        Assert.Equal(5 * Height * (Plaster + 0.05), Volume(f, wall, "layer:2"), 6);
        Assert.Equal(5 * Height * (2 * Plaster + Brick + D + 0.05), All(f, wall), 6);
    }

    [Fact]
    public void Only_the_outermost_layer_past_its_face_on_a_straight_wall_and_never_short_or_cutting()
    {
        var f = new Fixture();
        var type = WallType(f);
        var wall = f.Wall(0, 0, 5, 0, type, height: Height);
        Assert.Throws<CommandException>(() => Set(f, wall, 1, WallFaceExtents.Exterior, D));
        Assert.Throws<CommandException>(() => Set(f, wall, 0, WallFaceExtents.Interior, D));
        Assert.Throws<CommandException>(() => Set(f, wall, 0, WallFaceExtents.Exterior, -D));
        Assert.Throws<CommandException>(() => Set(f, wall, 0, WallFaceExtents.Exterior, D, cuts: true));
        Assert.Throws<CommandException>(() => Set(f, wall, 0, WallFaceExtents.Exterior, 1.5));
        Assert.Throws<CommandException>(() => Set(f, type, 1, WallFaceExtents.Interior, D));
        Set(f, type, 2, WallFaceExtents.Interior, D);
        var curved = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 6, ["x2"] = 6, ["y2"] = 6, ["arc"] = 1, ["typeId"] = type, ["height"] = Height })!["id"]!;
        Assert.Throws<CommandException>(() => Set(f, curved, 0, WallFaceExtents.Exterior, D));
        // The type's on a curved wall: not built, said on the wall.
        Assert.Contains(f.Session.Geometry(curved)!.Diagnostics ?? [], d => d.Contains("past the wall's face"));
        Assert.Null(f.Model.Get(wall)!.Attrs[LayerExtents.Key]);
    }

    /// <summary>An L: a along x from 0 to 5, b from (5, 0) up to (5, 4); one type, both faces past by D on the type.</summary>
    static (Fixture F, string A, string B) Corner(bool bothProject)
    {
        var f = new Fixture();
        var type = WallType(f);
        var a = f.Wall(0, 0, 5, 0, type, height: Height);
        var b = f.Wall(5, 0, 5, 4, type, height: Height);
        Assert.Equal("L", (string?)Joins.Between(f.Model, a, b)?.Attrs?["kind"]);
        if (bothProject)
        {
            Set(f, type, 0, WallFaceExtents.Exterior, D);
            Set(f, type, 2, WallFaceExtents.Interior, D);
        }
        else
        {
            Set(f, a, 0, WallFaceExtents.Exterior, D);
            Set(f, a, 2, WallFaceExtents.Interior, D);
        }
        return (f, a, b);
    }

    [Fact]
    public void At_an_L_corner_two_projections_mitre_with_no_notch_and_no_overlap()
    {
        var (f, a, b) = Corner(bothProject: true);
        var (ayMin, ayMax) = Faces(f, a);
        var (byMin, byMax) = Faces(f, b);
        var (ba, bb) = (Body(f, a), Body(f, b));
        Assert.Equal(0, Common(f, ba, bb), 7);
        var both = Booleans(f).Union([ba, bb])!;
        // b runs up: across it, left is -x, so its faces are at x = 5 - y. The outer corner is at a's face yMin and b's x = 5 - yMin.
        var (ox, oy) = (5 - byMin, ayMin);
        Covered(f, both, ox, oy - D, ox + D, oy);
        // The inner corner: a's face yMax and b's x = 5 - yMax; the projections fill it once.
        var (ix, iy) = (5 - byMax, ayMax);
        Covered(f, both, ix - D, iy, ix, iy + D);
        // Past the outer lines, nothing.
        Empty(f, both, ox + D + 0.001, oy - D, ox + D + 0.05, oy);
        // Each wall's share: its strip to the mitre (the outer corner's square split on its diagonal).
        Assert.Equal(ProbeVolume(ox, oy - D, ox + D, oy) / 2, Common(f, ba, Probe(ox, oy - D, ox + D, oy)), 6);
    }

    [Fact]
    public void At_an_L_corner_a_projection_stops_flush_with_a_wall_that_does_not_project()
    {
        var f0 = new Fixture();
        var type0 = WallType(f0);
        var a0 = f0.Wall(0, 0, 5, 0, type0, height: Height);
        var b0 = f0.Wall(5, 0, 5, 4, type0, height: Height);
        _ = a0;
        var (bVolume, bBounds) = (All(f0, b0), f0.Bounds(b0));

        var (f, a, b) = Corner(bothProject: false);
        // b is built as it was.
        Assert.Equal(bVolume, All(f, b), 9);
        Assert.Equal(bBounds, f.Bounds(b));
        var (ayMin, ayMax) = Faces(f, a);
        var (byMin, byMax) = Faces(f, b);
        var (ba, bb) = (Body(f, a), Body(f, b));
        Assert.Equal(0, Common(f, ba, bb), 7);
        // Outside: a's strip runs to b's outer face line and no further.
        var (ox, oy) = (5 - byMin, ayMin);
        Covered(f, ba, ox - 0.1, oy - D, ox, oy);
        Empty(f, ba, ox, oy - D, ox + D, oy);
        // Inside: it stops at b's inner face.
        var (ix, iy) = (5 - byMax, ayMax);
        Covered(f, ba, ix - 0.1, iy, ix, iy + D);
        // b given its own projection: a is built again and now mitres with it (it read b's extents).
        Set(f, b, 0, WallFaceExtents.Exterior, D);
        Set(f, b, 2, WallFaceExtents.Interior, D);
        (ba, bb) = (Body(f, a), Body(f, b));
        Assert.Equal(0, Common(f, ba, bb), 7);
        Assert.Equal(ProbeVolume(ox, oy - D, ox + D, oy) / 2, Common(f, ba, Probe(ox, oy - D, ox + D, oy)), 6);
        Covered(f, Booleans(f).Union([ba, bb])!, ix - D, iy, ix, iy + D);
        // b's exterior taken away again: a stops flush with it there.
        f.Run("architecture.setLayerExtent", new JsonObject { ["id"] = b, ["layer"] = 0, ["edge"] = WallFaceExtents.Exterior, ["offset"] = 0 });
        Assert.Equal(0, Common(f, Body(f, a), Probe(ox, oy - D, ox + D, oy)), 7);
    }

    [Fact]
    public void At_a_T_the_through_walls_projection_stops_at_the_stems_outer_lines_and_the_stems_runs_to_its_face()
    {
        var f = new Fixture();
        var type = WallType(f);
        var a = f.Wall(0, 0, 6, 0, type, height: Height);
        var s = f.Wall(3, 0, 3, 4, type, height: Height);
        Assert.Equal("T", (string?)Joins.Between(f.Model, a, s)?.Attrs?["kind"]);
        Set(f, type, 0, WallFaceExtents.Exterior, D);
        Set(f, type, 2, WallFaceExtents.Interior, D);
        var (ayMin, ayMax) = Faces(f, a);
        var (syMin, syMax) = Faces(f, s);
        var (ba, bs) = (Body(f, a), Body(f, s));
        Assert.Equal(0, Common(f, ba, bs), 7);
        var both = Booleans(f).Union([ba, bs])!;
        // The stem goes up (+y): its faces at x = 3 - y. Each corner it makes with a's upper face is filled.
        var (xr, xl) = (3 - syMin, 3 - syMax);
        Covered(f, both, xr, ayMax, xr + D, ayMax + D);
        Covered(f, both, xl - D, ayMax, xl, ayMax + D);
        // a's own strip on that side stops at the stem's outer lines (its faces moved by its projections).
        Empty(f, ba, xl - D + 0.001, ayMax + 0.001, xr + D - 0.001, ayMax + D - 0.001);
        // On the other face a's strip runs on whole.
        Covered(f, ba, 2.5, ayMin - D, 3.5, ayMin);
    }

    [Fact]
    public void At_a_crossing_the_projections_neither_overlap_nor_leave_a_notch()
    {
        var f = new Fixture();
        var type = WallType(f);
        var a = f.Wall(0, 0, 6, 0, type, height: Height);
        var c = f.Wall(3, -3, 3, 3, type, height: Height);
        var join = Joins.Between(f.Model, a, c);
        Assert.NotNull(join);
        Set(f, type, 0, WallFaceExtents.Exterior, D);
        Set(f, type, 2, WallFaceExtents.Interior, D);
        var (ba, bc) = (Body(f, a), Body(f, c));
        Assert.Equal(0, Common(f, ba, bc), 7);
        var both = Booleans(f).Union([ba, bc])!;
        var (ayMin, ayMax) = Faces(f, a);
        var (cyMin, cyMax) = Faces(f, c);
        // c runs up: its faces at x = 3 - y. The four corners between the faces are filled.
        var (xr, xl) = (3 - cyMin, 3 - cyMax);
        Covered(f, both, xr, ayMax, xr + D, ayMax + D);
        Covered(f, both, xl - D, ayMax, xl, ayMax + D);
        Covered(f, both, xr, ayMin - D, xr + D, ayMin);
        Covered(f, both, xl - D, ayMin - D, xl, ayMin);
    }

    [Fact]
    public void An_opening_cuts_the_projection_and_its_ifc_void_reaches_past_the_face()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 5, 0, WallType(f), height: Height);
        Set(f, wall, 0, WallFaceExtents.Exterior, D);
        Set(f, wall, 2, WallFaceExtents.Interior, D);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["x"] = 2.5, ["y"] = 0 });
        var e = f.Model.Get(wall)!;
        var w = Openings.PlacedOn(f.Model, wall).Single();
        var (yMin, yMax) = Faces(f, wall);
        var body = Body(f, wall);
        var (zm0, zm1) = (w.Sill + w.Height / 2 - 0.05, w.Sill + w.Height / 2 + 0.05);
        Assert.Equal(0, Common(f, body, Probe(w.Along - 0.1, yMin - D, w.Along + 0.1, yMin, zm0, zm1)), 7);
        Assert.Equal(0, Common(f, body, Probe(w.Along - 0.1, yMax, w.Along + 0.1, yMax + D, zm0, zm1)), 7);
        // Beside the opening the projection is there.
        Covered(f, body, 0.2, yMin - D, 0.4, yMin);
        // IFC's void goes through it too.
        var hole = Measure.Bounds(Openings.CutterIn(f.Model, e, w)!)!.Value;
        Assert.True(hole.Min.Y < yMin - D && hole.Max.Y > yMax + D);
    }

    [Fact]
    public void A_project_without_face_extents_builds_as_before_and_ids_stay()
    {
        var f = new Fixture();
        var type = WallType(f);
        var a = f.Wall(0, 0, 5, 0, type, height: Height);
        var b = f.Wall(5, 0, 5, 4, type, height: Height);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = a, ["x"] = 2.5, ["y"] = 0 });
        Dictionary<string, double> Shape(string id) => f.Session.Geometry(id)!.Parts.GroupBy(p => p.Key ?? "").ToDictionary(g => g.Key, g => g.Sum(p => Measure.Volume(p.Solid)));
        List<Vec2> PlanOf(string id) => [.. f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").SelectMany(p => p.Points)];
        var (sa, sb, pa, pb) = (Shape(a), Shape(b), PlanOf(a), PlanOf(b));
        var ids = f.Model.Entities.Select(e => e.Id).Order(StringComparer.Ordinal).ToList();
        // A projection set, then taken away (offset 0): nothing stays stored and both walls build as they did.
        Set(f, a, 0, WallFaceExtents.Exterior, D);
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).Order(StringComparer.Ordinal).ToList());
        Assert.NotEqual(sa["layer:0"], Shape(a)["layer:0"], 6);
        Set(f, a, 0, WallFaceExtents.Exterior, 0);
        Assert.Null(f.Model.Get(a)!.Attrs[LayerExtents.Key]);
        Assert.Equal(sa.Keys.Order(), Shape(a).Keys.Order());
        foreach (var (k, v) in sa) Assert.Equal(v, Shape(a)[k], 9);
        foreach (var (k, v) in sb) Assert.Equal(v, Shape(b)[k], 9);
        Assert.Equal(pa, PlanOf(a));
        Assert.Equal(pb, PlanOf(b));
        // Old extents only (an end, a bottom): no face extent is read from them.
        Set(f, a, 0, "bottom", 0.02);
        Assert.Empty(WallFaceExtents.Extents(f.Model.Get(a)!, f.Model));
        // The same ids all along: the wall and its window are the same entities, rebuilt.
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void Undo_takes_a_projection_away_in_one_step()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 5, 0, WallType(f), height: Height);
        var before = All(f, wall);
        Set(f, wall, 0, WallFaceExtents.Exterior, D);
        Assert.Equal(before + 5 * Height * D, All(f, wall), 6);
        f.Session.Undo();
        Assert.Equal(before, All(f, wall), 9);
    }
}
