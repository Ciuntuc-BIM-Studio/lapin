using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The section box's faces making 2D views (in-app report #217, decision 1058) and the exports that take only what is
/// inside it (in-app report #222, decision 1059).
/// </summary>
public sealed class SectionBoxViewTests
{
    static JsonObject Box(double[] min, double[] max, double? rot = null)
    {
        var o = new JsonObject { ["min"] = new JsonArray(min[0], min[1], min[2]), ["max"] = new JsonArray(max[0], max[1], max[2]) };
        if (rot is { } r) o["rot"] = r;
        return o;
    }

    static Entity Make(Fixture f, JsonObject box, string face, string kind)
    {
        var r = f.Run("view.fromSectionBox", new JsonObject { ["box"] = box, ["face"] = face, ["kind"] = kind })!;
        Assert.Equal(kind, (string?)r["kind"]);
        return f.Model.Get((string)r["id"]!)!;
    }

    static (double X, double Y) Pt(JsonNode? n) => ((double)n![0]!, (double)n[1]!);

    [Fact]
    public void A_side_face_makes_a_section_looking_into_the_box_as_deep_as_it_and_cropped_to_its_face()
    {
        var f = new Fixture();
        f.Wall(0, 0, 6, 0);
        var before = f.Model.OfClass(Views.Class).Count();
        var v = Make(f, Box([1, -1, 0], [4, 2, 3]), "x0", "section");
        Assert.Equal("section", v.Str("kind"));
        // On the face x = 1, drawn so that its left (where a section looks) is +x: from (1, 2) to (1, -1).
        Assert.Equal((1.0, 2.0), Pt(v.Attrs["start"]));
        Assert.Equal((1.0, -1.0), Pt(v.Attrs["end"]));
        var spec = Views.Spec(f.Model, v, []).Spec!;
        Assert.Equal(1, spec.Frame.Dir.X, 9);
        Assert.Equal(3, v.Num("depth"), 9);
        Assert.True(v.Bool(SectionPaths.LimitEndsKey));
        var crop = ViewCrops.Of(v)!;
        Assert.True(crop.On);
        Assert.Equal(new Vec2(0, 0), crop.Min);
        Assert.Equal(new Vec2(3, 3), crop.Max);
        // It draws: the wall cut where the face crosses it.
        var drawn = Views.Render(f.Session.Reader, v, print: true);
        Assert.Null(drawn.Problem);
        Assert.NotEmpty(drawn.Pens);
        // One undo step takes it away.
        f.Session.Undo();
        Assert.Equal(before, f.Model.OfClass(Views.Class).Count());
    }

    [Fact]
    public void The_far_side_and_a_turned_box_look_into_it_too()
    {
        var f = new Fixture();
        var far = Make(f, Box([1, -1, 0], [4, 2, 3]), "y1", "section");
        Assert.Equal(-1, Views.Spec(f.Model, far, []).Spec!.Frame.Dir.Y, 9);
        Assert.Equal(3, far.Num("depth"), 9);
        // Turned by 30°: the face y0 looks along the box's own +y.
        var rot = Math.PI / 6;
        var turned = Make(f, Box([0, 0, 0], [5, 2, 3], rot), "y0", "section");
        var dir = Views.Spec(f.Model, turned, []).Spec!.Frame.Dir;
        Assert.Equal(-Math.Sin(rot), dir.X, 6);
        Assert.Equal(Math.Cos(rot), dir.Y, 6);
        Assert.Equal(2, turned.Num("depth"), 9);
        Assert.Equal(5, ViewCrops.Of(turned)!.Max.X, 6);
    }

    [Fact]
    public void The_top_face_makes_a_plan_cut_there_seeing_to_the_bottom_turned_and_cropped_as_the_box()
    {
        var f = new Fixture();
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var plan = Make(f, Box([0, 0, 3.5], [6, 4, 4.4]), "z1", "plan");
        Assert.Equal(upper, plan.Str("storeyId"));
        Assert.Equal(1.4, plan.Num("cutHeight"), 6);
        var range = Views.Range(f.Model, plan);
        Assert.Equal(4.4, range.Cut, 6);
        Assert.Equal(3.5, range.Bottom, 6);
        Assert.Null(plan.Str("look"));
        Assert.Equal((new Vec2(0, 0), new Vec2(6, 4)), (ViewCrops.Of(plan)!.Min, ViewCrops.Of(plan)!.Max));
        Assert.Null(plan.Attrs["orientation"]);
        // A turned box: the plan turned the same way (its x along the box's), so the crop is the box's outline.
        var turned = Make(f, Box([0, 0, 0.2], [6, 4, 2.0], Math.PI / 4), "z1", "plan");
        Assert.NotEqual(upper, turned.Str("storeyId"));
        Assert.Equal(45, Views.Orientation(f.Model, turned), 6);
        Assert.Equal(2.0, turned.Num("cutHeight"), 6);
        // Its first plan view on the storey does not become the storey's plan: it is a view of the box.
        Assert.Null(StoreyPlans.Of(f.Model, upper));
    }

    [Fact]
    public void The_bottom_face_makes_a_ceiling_plan_cut_there_seeing_up_to_the_top()
    {
        var f = new Fixture();
        var rcp = Make(f, Box([0, 0, 0.5], [6, 4, 2.8]), "z0", "plan");
        Assert.Equal("up", rcp.Str("look"));
        var range = Views.Range(f.Model, rcp);
        Assert.Equal(0.5, range.Cut, 6);
        Assert.Equal(2.8, range.Top!.Value, 6);
        Assert.Contains("ceiling", rcp.Name);
    }

    [Fact]
    public void A_side_face_square_to_the_compass_makes_an_elevation_its_marker_on_the_face_others_are_refused()
    {
        var f = new Fixture();
        f.Wall(0, 0, 6, 0);
        f.Wall(0, 4, 6, 4);
        // The face y0 looks north (+y): the south elevation, its marker at y = 2 inside the building, as far as the face reaches.
        var v = Make(f, Box([1, 2, 0], [5, 6, 3]), "y0", "elevation");
        Assert.Equal("south", v.Str("direction"));
        Assert.Equal(2, v.Num(ElevationMarkers.DepthKey), 9);
        Assert.Equal((1.0, 5.0), (v.Num(ElevationMarkers.MinKey), v.Num(ElevationMarkers.MaxKey)));
        Assert.Equal(4, v.Num("depth"), 9);
        var crop = ViewCrops.Of(v)!;
        Assert.Equal(new Vec2(1, 0), crop.Min);
        Assert.Equal(new Vec2(5, 3), crop.Max);
        Assert.Null(Views.Render(f.Session.Reader, v, print: true).Problem);
        // The face x1 looks west: the east elevation.
        Assert.Equal("east", Make(f, Box([1, 2, 0], [5, 6, 3]), "x1", "elevation").Str("direction"));
        // A box turned off the compass: no elevation looks that way.
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("view.fromSectionBox", new JsonObject { ["box"] = Box([0, 0, 0], [2, 2, 2], 0.3), ["face"] = "x0", ["kind"] = "elevation" }));
        Assert.Contains("north, south, east or west", ex.Message);
        Assert.ThrowsAny<Exception>(() => f.Run("view.fromSectionBox", new JsonObject { ["box"] = Box([0, 0, 0], [2, 2, 2]), ["face"] = "z1", ["kind"] = "section" }));
    }

    [Fact]
    public void A_solid_is_in_the_box_when_any_of_it_is_and_not_when_it_only_touches_it()
    {
        var unit = Prism.Box(new Vec3(0.5, 0.5, 0.5), 1, 1, 1)!;
        View3dDrawings.Box B(double x0, double y0, double z0, double x1, double y1, double z1, double rot = 0) => new(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1), rot);
        Assert.True(SectionBoxSelection.Touches(unit, B(0.5, 0.5, 0.5, 3, 3, 3)));      // a corner inside
        Assert.False(SectionBoxSelection.Touches(unit, B(2, 2, 2, 3, 3, 3)));           // apart
        Assert.False(SectionBoxSelection.Touches(unit, B(1, 0, 0, 2, 1, 1)));           // face to face only
        Assert.True(SectionBoxSelection.Touches(unit, B(0.2, 0.2, 0.2, 0.4, 0.4, 0.4))); // the box wholly inside the solid
        Assert.True(SectionBoxSelection.Touches(unit, B(-1, 0.4, -1, 2, 0.6, 2)));      // a slab of the box through it, no corner of it inside
        // Turned 45°: the bounds overlap in the box's axes, but no part of the solid is in it.
        Assert.False(SectionBoxSelection.Touches(unit, B(1.3, 0.5, 0, 2.3, 0.7, 1, Math.PI / 4)));
        Assert.True(SectionBoxSelection.Touches(unit, B(0.5, -0.2, 0, 1.5, 0.2, 1, Math.PI / 4)));
    }

    [Fact]
    public void An_ifc_export_takes_only_the_elements_inside_the_box_whole()
    {
        var f = new Fixture();
        var inside = f.Wall(0, 0, 6, 0);
        var outside = f.Wall(0, 10, 6, 10);
        var box = Box([2, -1, 0], [4, 1, 2]);
        var excluded = ModelSurvey.Excluded(f.Session, new JsonObject { ["sectionBox"] = box });
        Assert.Contains(outside, excluded);
        Assert.DoesNotContain(inside, excluded);
        var (bytes, _) = IfcExport.Bytes(f.Session, "box.ifc", new IfcExportOptions(Exclude: excluded));
        var text = Encoding.ASCII.GetString(bytes);
        Assert.Contains($"'{inside}'", text);
        Assert.DoesNotContain($"'{outside}'", text);
        // Without the box, both go, as before.
        Assert.Empty(ModelSurvey.Excluded(f.Session, new JsonObject()).Intersect([inside, outside]));
    }
}
