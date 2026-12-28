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
/// The drafting DXF import by the map's coordinates goes through the same check as the Site tab's imports (forum topic 645,
/// the follow-up decision 4819 left open): a drawing that names no system, or one that would land more than 50 km from the
/// project's survey point, is refused until the user confirms its system (<c>confirm: true</c>, with <c>crs</c>); a plain
/// drawing placed by its origin comes in as before, with no question. The project's system, base point, true north and
/// heights are never changed beyond what the user confirms.
/// </summary>
public class DxfImportCrsTests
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

    static List<(Vec2 A, Vec2 B)> Drawn(Fixture f, string plan) =>
        Views.Render(f.Session.Reader, f.Model.Get(plan)!).Marks.SelectMany(m => m.Lines).Where(l => l.Layer != "PICK").Select(l => (l.A, l.B)).ToList();

    static bool Has(List<(Vec2 A, Vec2 B)> lines, Vec2 a, Vec2 b, double tol) =>
        lines.Any(l => (l.A - a).Length < tol && (l.B - b).Length < tol || (l.A - b).Length < tol && (l.B - a).Length < tol);

    /// <summary>A project in ETRS89 / UTM 30N tied at Madrid, turned 20° from true north, its ±0.00 at 650 m.</summary>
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

    [Fact]
    public void A_drawing_in_local_coordinates_comes_in_by_its_origin_with_no_question()
    {
        var f = F();
        var plan = Plan(f);
        var dxf = Dxf(Line(0, 0, 10, 0));
        var info = (JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf))!;
        Assert.False((bool)info["map"]!["likely"]!);
        Assert.Equal("local", (string?)info["map"]!["geo"]!["status"]);
        f.Run("drafting.importDxf", Args(plan, dxf));
        Assert.True(Has(Drawn(f, plan), new Vec2(0, 0), new Vec2(10, 0), 1e-9));
        Assert.False(GeoRef.Georeferenced(f.Model));
        Assert.Null(Location.Crs(f.Model));
    }

    [Fact]
    public void An_untied_project_is_tied_by_a_map_drawing_only_once_its_system_is_confirmed()
    {
        var f = F();
        var plan = Plan(f);
        var dxf = Dxf(Line(587010, 326020, 587030, 326020));
        var info = (JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf))!;
        var geo = (JsonObject)info["map"]!["geo"]!;
        // A DXF names no system: what the numbers look like is offered, and the user is asked.
        Assert.Equal("unknown", (string?)geo["status"]);
        Assert.Equal("EPSG:3844", (string?)geo["from"]);
        Assert.False((bool)geo["tied"]!);
        var before = Where(f.Model);
        var refused = Assert.Throws<CommandException>(() => f.Run("drafting.importDxf", Args(plan, dxf, a => a["map"] = true)));
        Assert.Contains("confirm", refused.Message);
        Assert.Empty(Drafts.On(f.Model, plan));
        Assert.False(GeoRef.Georeferenced(f.Model));
        Assert.Equal(before, Where(f.Model));
        // Confirmed in Stereo 70: tied on the drawing's lower-left corner, as before.
        f.Run("drafting.importDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:3844"; a["confirm"] = true; }));
        Assert.Equal((587010.0, 326020.0), GeoRef.ToMap(f.Model, new Vec2(0, 0)));
        Assert.Equal("EPSG:3844", Location.Crs(f.Model));
        Assert.True(Has(Drawn(f, plan), new Vec2(0, 0), new Vec2(20, 0), 1e-6));
    }

    [Fact]
    public void A_tied_project_asks_for_a_drawing_that_names_no_system_and_keeps_its_place()
    {
        var f = Madrid();
        var plan = Plan(f);
        var dxf = Dxf(Line(440100, 4474050, 440130, 4474050));
        var geo = (JsonObject)((JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf))!)["map"]!["geo"]!;
        Assert.Equal("unknown", (string?)geo["status"]);
        Assert.Equal("EPSG:25830", (string?)geo["from"]);
        Assert.True((double)geo["distanceKm"]! < 1);
        var before = Where(f.Model);
        Assert.Throws<CommandException>(() => f.Run("drafting.importDxf", Args(plan, dxf, a => a["map"] = true)));
        Assert.Empty(Drafts.On(f.Model, plan));
        // Confirmed in the project's own system: laid through the survey point and true north; nothing of the location changed.
        f.Run("drafting.importDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25830"; a["confirm"] = true; }));
        var lines = Drawn(f, plan);
        Assert.True(Has(lines, GeoRef.ToPlan(f.Model, 440100, 4474050), GeoRef.ToPlan(f.Model, 440130, 4474050), 1e-4),
            $"{GeoRef.ToPlan(f.Model, 440100, 4474050)} {GeoRef.ToPlan(f.Model, 440130, 4474050)} vs {string.Join("; ", lines.Take(6))}");
        Assert.Equal(before, Where(f.Model));
    }

    [Fact]
    public void A_drawing_named_in_a_neighbouring_zone_is_converted_with_no_question()
    {
        var f = Madrid();
        var plan = Plan(f);
        var (e30, n30) = (440100.0, 4474050.0);
        var (e29, n29) = GeoRef.Convert("EPSG:25830", "EPSG:25829", e30, n30);
        var (f29, g29) = GeoRef.Convert("EPSG:25830", "EPSG:25829", e30 + 30, n30);
        var dxf = Dxf(Line(e29, n29, f29, g29));
        var geo = (JsonObject)((JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf, a => a["crs"] = "EPSG:25829"))!)["map"]!["geo"]!;
        Assert.Equal("ok", (string?)geo["status"]);
        var before = Where(f.Model);
        var r = (JsonObject)f.Run("drafting.importDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; }))!;
        Assert.Equal("EPSG:25829", (string?)r["crs"]);
        // Where zone 30 puts the same place, to the centimetre.
        Assert.True(Has(Drawn(f, plan), GeoRef.ToPlan(f.Model, e30, n30), GeoRef.ToPlan(f.Model, e30 + 30, n30), 0.01));
        Assert.Equal(before, Where(f.Model));
    }

    [Fact]
    public void A_drawing_that_lands_far_from_the_project_is_refused_until_confirmed()
    {
        var f = Madrid();
        var plan = Plan(f);
        // Zone 30's numbers said to be zone 29's: read so they land hundreds of kilometres away.
        var dxf = Dxf(Line(440100, 4474050, 440130, 4474050));
        var geo = (JsonObject)((JsonObject)f.Session.Query("drafting.dxfInfo", Args(plan, dxf, a => a["crs"] = "EPSG:25829"))!)["map"]!["geo"]!;
        Assert.Equal("inconsistent", (string?)geo["status"]);
        Assert.True((double)geo["distanceKm"]! > GeoChecks.FarKm);
        var refused = Assert.Throws<CommandException>(() => f.Run("drafting.importDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; })));
        Assert.Contains("km", refused.Message);
        Assert.Empty(Drafts.On(f.Model, plan));
        var before = Where(f.Model);
        f.Run("drafting.importDxf", Args(plan, dxf, a => { a["map"] = true; a["crs"] = "EPSG:25829"; a["confirm"] = true; }));
        Assert.NotEmpty(Drafts.On(f.Model, plan));
        Assert.Equal(before, Where(f.Model));
    }
}
