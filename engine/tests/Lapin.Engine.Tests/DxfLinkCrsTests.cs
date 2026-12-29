using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// File → Link DXF… by the map's coordinates asks for the drawing's coordinate system as the DXF import does (forum topic 645,
/// decision 4912): the same check (<see cref="GeoChecks.Assess"/>), refused until the user confirms (<c>confirm: true</c>, with
/// <c>crs</c>) when the drawing names no system or lands more than 50 km from the survey point; a named neighbouring system is
/// converted with no question; a link placed by its origin asks nothing. The system is kept on the link, so a reload, a change
/// and Import it now lay it the same; the project's location is never changed.
/// </summary>
public class DxfLinkCrsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    static string Dxf(string entities) => string.Join("\n", new[]
    {
        "0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1015", "9", "$INSUNITS", "70", "6", "0", "ENDSEC",
        "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF",
    });

    static string Line(double x0, double y0, double x1, double y1) =>
        FormattableString.Invariant($"0\nLINE\n8\nCADASTRU\n10\n{x0}\n20\n{y0}\n11\n{x1}\n21\n{y1}");

    static JsonObject Args(string view, string dxf, Action<JsonObject>? more = null)
    {
        var a = new JsonObject { ["viewId"] = view, ["name"] = "survey.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(dxf)) };
        more?.Invoke(a);
        return a;
    }

    /// <summary>A project in ETRS89 / UTM 30N tied at Madrid, turned 20° from true north.</summary>
    static Fixture Madrid()
    {
        var f = F();
        f.Run("project.location", new JsonObject
        {
            ["crs"] = "EPSG:25830",
            ["base"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["elevation"] = 650, ["northAngle"] = 20 },
            ["survey"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["easting"] = 440000, ["northing"] = 4474000, ["elevation"] = 650 },
        });
        return f;
    }

    static string Where(IModelView m) => Spatial.Project(m)?.Attrs["location"]?.ToJsonString() ?? "";
    static IEnumerable<Entity> Xrefs(Fixture f) => DxfXrefs.All(f.Model);
    static (Vec2 Min, Vec2 Max) Bounds(Fixture f, string id) => DxfXrefs.StoreOf(f.Model, f.Model.Get(id)!, null).Bounds!.Value;

    /// <summary>The link's box is the segment's from <paramref name="a"/> to <paramref name="b"/>, within <paramref name="tol"/>.</summary>
    static void Lies(Fixture f, string id, Vec2 a, Vec2 b, double tol)
    {
        var (min, max) = Bounds(f, id);
        var (lo, hi) = (new Vec2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)), new Vec2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)));
        Assert.True((min - lo).Length < tol && (max - hi).Length < tol, $"{min} {max} vs {lo} {hi}");
    }

    [Fact]
    public void A_link_placed_by_its_origin_asks_nothing()
    {
        var f = F();
        var plan = Plan(f);
        var id = (string)f.Run("drafting.linkDxf", Args(plan, Dxf(Line(0, 0, 10, 0))))!["id"]!;
        Lies(f, id, new Vec2(0, 0), new Vec2(10, 0), 1e-6);
        Assert.False(GeoRef.Georeferenced(f.Model));
    }

    [Fact]
    public void A_map_link_of_a_drawing_that_names_no_system_is_refused_until_confirmed_and_keeps_its_system()
    {
        var f = Madrid();
        var plan = Plan(f);
        var dxf = Dxf(Line(440100, 4474050, 440130, 4474050));
        var before = Where(f.Model);
        var refused = Assert.Throws<CommandException>(() => f.Run("drafting.linkDxf", Args(plan, dxf, a => a["map"] = true)));
        Assert.Contains("confirm", refused.Message);
        Assert.Empty(Xrefs(f));
        var id = (string)f.Run("drafting.linkDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25830"; a["confirm"] = true; }))!["id"]!;
        Assert.Equal("EPSG:25830", DxfXrefs.PlacingOf(f.Model.Get(id)!).Crs);
        Lies(f, id, GeoRef.ToPlan(f.Model, 440100, 4474050), GeoRef.ToPlan(f.Model, 440130, 4474050), 1e-3);
        Assert.Equal(before, Where(f.Model));
    }

    [Fact]
    public void A_map_link_named_in_a_neighbouring_zone_is_converted_with_no_question_and_imported_at_the_same_place()
    {
        var f = Madrid();
        var plan = Plan(f);
        var (e30, n30) = (440100.0, 4474050.0);
        var (e29, n29) = GeoRef.Convert("EPSG:25830", "EPSG:25829", e30, n30);
        var (f29, g29) = GeoRef.Convert("EPSG:25830", "EPSG:25829", e30 + 30, n30);
        var dxf = Dxf(Line(e29, n29, f29, g29));
        var before = Where(f.Model);
        var id = (string)f.Run("drafting.linkDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; }))!["id"]!;
        var (a, b) = (GeoRef.ToPlan(f.Model, e30, n30), GeoRef.ToPlan(f.Model, e30 + 30, n30));
        Lies(f, id, a, b, 0.01);
        // Import it now: the drawing as the project's drafting where the link showed it, with no question asked again.
        f.Run("drafting.importXref", new JsonObject { ["id"] = id });
        Assert.Empty(Xrefs(f));
        var lines = Views.Render(f.Session.Reader, f.Model.Get(plan)!).Marks.SelectMany(m => m.Lines).Where(l => l.Layer != "PICK").ToList();
        Assert.Contains(lines, l => (l.A - a).Length < 0.01 && (l.B - b).Length < 0.01 || (l.A - b).Length < 0.01 && (l.B - a).Length < 0.01);
        Assert.Equal(before, Where(f.Model));
    }

    [Fact]
    public void A_map_link_that_lands_far_from_the_project_is_refused_until_confirmed()
    {
        var f = Madrid();
        var plan = Plan(f);
        var dxf = Dxf(Line(440100, 4474050, 440130, 4474050));
        var refused = Assert.Throws<CommandException>(() => f.Run("drafting.linkDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; })));
        Assert.Contains("km", refused.Message);
        Assert.Empty(Xrefs(f));
        f.Run("drafting.linkDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; a["confirm"] = true; }));
        Assert.Single(Xrefs(f));
    }

    [Fact]
    public void A_link_turned_to_the_map_later_asks_the_same()
    {
        var f = Madrid();
        var plan = Plan(f);
        var dxf = Dxf(Line(440100, 4474050, 440130, 4474050));
        var id = (string)f.Run("drafting.linkDxf", Args(plan, dxf))!["id"]!;
        // What the box asks is the same check the import's dialog reads (dxfInfo's map.geo).
        var geo = (JsonObject)f.Session.Query("drafting.xrefGeo", new JsonObject { ["id"] = id })!;
        Assert.Equal("unknown", (string?)geo["status"]);
        Assert.Equal("EPSG:25830", (string?)geo["from"]);
        Assert.Throws<CommandException>(() => f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["map"] = true }));
        Assert.False(DxfXrefs.PlacingOf(f.Model.Get(id)!).Map);
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["map"] = true, ["crs"] = "EPSG:25830", ["confirm"] = true });
        Assert.True(DxfXrefs.PlacingOf(f.Model.Get(id)!).Map);
        Lies(f, id, GeoRef.ToPlan(f.Model, 440100, 4474050), GeoRef.ToPlan(f.Model, 440130, 4474050), 1e-3);
        // Its other settings changed afterwards ask nothing again.
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["print"] = false });
    }
}
