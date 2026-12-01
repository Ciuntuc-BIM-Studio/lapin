using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Xunit.Abstractions;
using static Lapin.Engine.Tests.DxfSurfaceTests;

namespace Lapin.Engine.Tests;

/// <summary>
/// A DXF's 3D surfaces made a terrain (decision 960, <c>surfacesTo: "terrain"</c>): each layer's 3D faces and meshes one terrain
/// made by <c>civil.addTerrain</c>, its triangles kept as the TIN when they are a ground's surface, otherwise triangulated from
/// their corners with the reason said; placed as the surfaces are; a terrain already there left as it is.
/// </summary>
public class DxfTerrainTests(ITestOutputHelper output)
{
    const string Layers = DxfSurfaceTests.Layers;

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new CivilModule());

    static List<Entity> TerrainsOf(Fixture f) => [.. Terrains.All(f.Model).OrderBy(e => e.Name)];

    /// <summary>A grid of cols × rows cells, two 3DFACE triangles each, on a layer, its heights z(x, y).</summary>
    static string Grid(string layer, int cols, int rows, Func<double, double, double> z, double step = 1, double x0 = 0, double y0 = 0)
    {
        var o = new List<string>();
        for (var i = 0; i < cols; i++)
            for (var k = 0; k < rows; k++)
            {
                (double, double, double) P(int a, int b) { var (x, y) = (x0 + a * step, y0 + b * step); return (x, y, z(x, y)); }
                o.Add(Face(layer, P(i, k), P(i + 1, k), P(i + 1, k + 1)));
                o.Add(Face(layer, P(i, k), P(i + 1, k + 1), P(i, k + 1)));
            }
        return string.Join("\n", o);
    }

    static double Slope(double x, double y) => 100 + 0.5 * x + 0.25 * y;

    static JsonObject ToTerrain(string plan, string dxf, Action<JsonObject>? more = null) => Args(plan, dxf, a => { a["surfacesTo"] = "terrain"; more?.Invoke(a); });

    [Fact]
    public void A_layers_3d_faces_become_a_terrain_whose_TIN_is_their_triangles()
    {
        var f = F();
        var plan = Plan(f);
        var r = (JsonObject)f.Run("drafting.importDxf", ToTerrain(plan, Dxf(Grid("TERRAIN", 3, 3, Slope), Layers)))!;
        // No reference: the faces are the terrain.
        Assert.Empty(Surfaces(f));
        var t = Assert.Single(TerrainsOf(f));
        Assert.Equal("TERRAIN", t.Name);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, t.Id)!.Id);
        Assert.Equal(16, Terrains.Points(t).Count);
        Assert.Equal(18, Terrains.FacesOf(t).Count);
        // Its datum the lowest height to the metre (100), the project's altitude made it; heights read from it.
        Assert.Equal(100, t.Num("datum"));
        Assert.Equal(100, Location.Base(f.Model).Elevation, 9);
        Assert.Equal(Slope(1.5, 2.5) - 100, Terrains.Of(t).ElevationAt(1.5, 2.5)!.Value, 9);
        // What it says: the faces read, the terrain made and how much of the file it kept.
        var counts = r["surfaces"]!.AsObject();
        Assert.Equal(18, (int)counts["faces3d"]!);
        Assert.Equal(0, (int)counts["elements"]!);
        var made = Assert.Single(counts["terrains"]!.AsArray())!.AsObject();
        Assert.Equal((t.Id, "TERRAIN", 16, 18, 18), ((string)made["id"]!, (string)made["layer"]!, (int)made["points"]!, (int)made["triangles"]!, (int)made["kept"]!));
        Assert.DoesNotContain(r["notes"]!.AsArray(), n => ((string)n!).Contains("not a ground's surface"));
    }

    [Fact]
    public void A_concave_surface_keeps_its_edge_and_its_hole()
    {
        // A 4 × 4 grid without its middle 2 × 2 cells: a hole Delaunay would fill.
        var faces = new List<string>();
        for (var i = 0; i < 4; i++)
            for (var k = 0; k < 4; k++)
            {
                if (i is 1 or 2 && k is 1 or 2) continue;
                (double, double, double) P(int a, int b) => (a, b, Slope(a, b));
                faces.Add(Face("TERRAIN", P(i, k), P(i + 1, k), P(i + 1, k + 1)));
                faces.Add(Face("TERRAIN", P(i, k), P(i + 1, k + 1), P(i, k + 1)));
            }
        var f = F();
        f.Run("drafting.importDxf", ToTerrain(Plan(f), Dxf(string.Join("\n", faces), Layers)));
        var t = Assert.Single(TerrainsOf(f));
        Assert.Equal(24, Terrains.FacesOf(t).Count);
        Assert.Null(Terrains.Of(t).ElevationAt(2, 2));
        Assert.NotNull(Terrains.Of(t).ElevationAt(0.5, 0.5));
    }

    [Fact]
    public void Meshes_and_faces_of_one_layer_make_one_terrain_and_each_layer_its_own()
    {
        var f = F();
        // The polyface is a flat square at z 2 on MESHES; two triangles on TERRAIN.
        var dxf = Dxf(string.Join("\n", Grid("TERRAIN", 1, 1, (_, _) => 3, x0: 10), Polyface), Layers);
        var r = (JsonObject)f.Run("drafting.importDxf", ToTerrain(Plan(f), dxf))!;
        Assert.Equal(["MESHES", "TERRAIN"], TerrainsOf(f).Select(t => t.Name));
        Assert.Equal(2, r["surfaces"]!["terrains"]!.AsArray().Count);
        Assert.Empty(Surfaces(f));
        // One datum for both: the first terrain's.
        Assert.Single(TerrainsOf(f).Select(t => t.Num("datum")).Distinct());
    }

    [Fact]
    public void Faces_that_are_not_a_grounds_surface_are_triangulated_from_their_corners_and_say_why()
    {
        // A vertical face beside a ground: no TIN of the file's, the corners triangulated; where the wall's two heights meet, the highest.
        var wall = Face("TERRAIN", (0, 0, 0), (3, 0, 0), (3, 0, 5), (0, 0, 5));
        var f = F();
        var r = (JsonObject)f.Run("drafting.importDxf", ToTerrain(Plan(f), Dxf(string.Join("\n", Grid("TERRAIN", 3, 3, (_, _) => 0), wall), Layers)))!;
        var t = Assert.Single(TerrainsOf(f));
        Assert.Empty(Terrains.FacesOf(t));
        Assert.Contains(r["notes"]!.AsArray(), n => ((string)n!).Contains("not a ground's surface (it has faces standing vertical (2))"));
        Assert.Equal(0, (int)r["surfaces"]!["terrains"]![0]!["kept"]!);
        Assert.Equal(5, Terrains.Points(t).Where(p => Math.Abs(p.Y) < 1e-9).Select(p => p.Z).Max(), 9);
        Assert.DoesNotContain(Terrains.Points(t), p => Math.Abs(p.Y) < 1e-9 && p.X is 0 or 3 && p.Z == 0);

        // Two squares one over the other (a slab's top and bottom, no sides): faces over one another.
        var g = F();
        var stacked = Dxf(string.Join("\n", Grid("TERRAIN", 1, 1, (_, _) => 0), Grid("TERRAIN", 1, 1, (_, _) => 0, x0: 0.5, y0: 0.25)), Layers);
        var r2 = (JsonObject)g.Run("drafting.importDxf", ToTerrain(Plan(g), stacked))!;
        Assert.Contains(r2["notes"]!.AsArray(), n => ((string)n!).Contains("two of its faces lie over one another"));
        Assert.Empty(Terrains.FacesOf(Assert.Single(TerrainsOf(g))));

        // A cube's cage: two heights at each corner in plan (the vertical sides say it first).
        var h = F();
        var r3 = (JsonObject)h.Run("drafting.importDxf", ToTerrain(Plan(h), Dxf(Cube(), Layers)))!;
        Assert.Contains(r3["notes"]!.AsArray(), n => ((string)n!).Contains("faces standing vertical (8)"));
        var cube = Assert.Single(TerrainsOf(h));
        Assert.Equal(4, Terrains.Points(cube).Count);
        Assert.All(Terrains.Points(cube), p => Assert.Equal(12, p.Z, 9));
    }

    [Fact]
    public void A_layer_whose_corners_lie_in_a_line_makes_no_terrain_and_says_so_while_the_others_do()
    {
        var wall = Face("WALL", (0, 0, 0), (3, 0, 0), (3, 0, 5), (0, 0, 5));
        var f = F();
        var r = (JsonObject)f.Run("drafting.importDxf", ToTerrain(Plan(f), Dxf(string.Join("\n", wall, Grid("TERRAIN", 1, 1, Slope)), Layers)))!;
        Assert.Equal(["TERRAIN"], TerrainsOf(f).Select(t => t.Name));
        Assert.Contains(r["notes"]!.AsArray(), n => (string)n! == "The 3D surfaces of layer WALL make no terrain: their corners lie in a line in plan.");
    }

    [Fact]
    public void The_validity_checks_name_two_heights_and_keep_a_sound_surface()
    {
        // The checks themselves: one place at two heights without any vertical face (two faces meeting at a step).
        Vec3[] pts = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)];
        var s = TerrainFaces.Of(pts, [(0, 1, 2), (3, 4, 5)]);
        Assert.Null(s.Faces);
        Assert.Contains("two heights at", s.Why);
        // Clockwise faces are turned counter-clockwise, those without area dropped, the points no face uses left out.
        Vec3[] square = [new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1), new(5, 5, 5), new(2, 2, 2)];
        var ok = TerrainFaces.Of(square, [(0, 2, 1), (0, 2, 3), (0, 0, 1)]);
        Assert.Null(ok.Why);
        Assert.Equal(4, ok.Points.Count);
        Assert.Equal(2, ok.Faces!.Count);
        Assert.All(ok.Faces, t => Assert.True(Vec2.Cross(ok.Points[t.B].Xy - ok.Points[t.A].Xy, ok.Points[t.C].Xy - ok.Points[t.A].Xy) > 0));
        Assert.Throws<CommandException>(() => TerrainFaces.Of(square, [(0, 1, 9)]));
    }

    [Fact]
    public void Units_origin_rotation_and_scale_place_the_terrain_as_they_place_the_surfaces()
    {
        var f = F();
        var plan = Plan(f);
        var mm = Dxf(Grid("TERRAIN", 2, 2, (_, _) => 250_000, step: 1000), Layers, units: 4);
        f.Run("drafting.importDxf", ToTerrain(plan, mm, a => { a["at"] = new JsonArray(10, 0); a["rotation"] = 90; a["scale"] = 2; }));
        var t = Assert.Single(TerrainsOf(f));
        // mm → m, ×2, turned 90°, then to (10, 0): the grid's far corner (2000, 2000) at (6, 4); heights 250 m × 2.
        Assert.Contains(Terrains.Points(t), p => (p - new Vec3(6, 4, 500)).Length < 1e-9);
        Assert.All(Terrains.Points(t), p => Assert.Equal(500, p.Z, 9));
        Assert.Equal(500, t.Num("datum"));
        Assert.Equal(8, Terrains.FacesOf(t).Count);
    }

    [Fact]
    public void A_terrain_already_there_is_left_as_it_was_and_the_new_one_takes_its_datum()
    {
        var f = F();
        var plan = Plan(f);
        var first = (string)f.Run("civil.addTerrain", new JsonObject
        {
            ["name"] = "Survey", ["datum"] = 95,
            ["points"] = new JsonArray(new JsonArray(-50, -50, 96), new JsonArray(-40, -50, 96), new JsonArray(-50, -40, 97)),
        })!["id"]!;
        var before = f.Model.Get(first)!;
        var r = (JsonObject)f.Run("drafting.importDxf", ToTerrain(plan, Dxf(Grid("TERRAIN", 2, 2, Slope), Layers)))!;
        Assert.True(ModelCompare.Same(before, f.Model.Get(first)!));
        var made = TerrainsOf(f).Single(t => t.Id != first);
        Assert.Equal(95, made.Num("datum"));
        Assert.Contains(r["notes"]!.AsArray(), n => ((string)n!).Contains("The project's terrain (Survey) is left as it was"));
    }

    [Fact]
    public void A_project_with_an_altitude_gives_the_terrain_its_datum()
    {
        var f = F();
        var plan = Plan(f);
        f.Run("project.location", new JsonObject { ["base"] = new JsonObject { ["elevation"] = 101.5 } });
        Assert.Equal(101.5, Location.Base(f.Model).Elevation, 9);
        f.Run("drafting.importDxf", ToTerrain(plan, Dxf(Grid("TERRAIN", 1, 1, Slope), Layers)));
        Assert.Equal(101.5, Assert.Single(TerrainsOf(f)).Num("datum"));
    }

    [Fact]
    public void The_import_with_its_terrain_is_one_undo_step_and_saved_and_opened_again_keeps_it()
    {
        var f = F();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var plan = Plan(f);
        f.Run("drafting.importDxf", ToTerrain(plan, Dxf(string.Join("\n", Grid("TERRAIN", 2, 2, Slope), "0\nLINE\n8\nWALLS\n10\n0\n20\n0\n11\n5\n21\n0"), Layers)));
        Assert.Single(TerrainsOf(f));
        f.Session.Undo();
        Assert.Empty(TerrainsOf(f));
        Assert.Equal(0, Location.Base(f.Model).Elevation, 9);
        f.Session.Redo();
        var t = Assert.Single(TerrainsOf(f));
        var dir = Directory.CreateTempSubdirectory("lapin-dxf-terrain");
        var path = Path.Combine(dir.FullName, "site.lapin");
        Call(d, "project.save", new JsonObject { ["path"] = path });
        var g = F();
        Call(new EngineDispatcher(g.Session, PackageFiles.Create()), "project.open", new JsonObject { ["path"] = path });
        var again = Assert.Single(TerrainsOf(g));
        Assert.Equal(t.Id, again.Id);
        Assert.True(ModelCompare.Same(t, again));
        Assert.Equal(8, Terrains.FacesOf(again).Count);
        Assert.Equal(Terrains.Of(t).ElevationAt(1.2, 0.7), Terrains.Of(again).ElevationAt(1.2, 0.7));
    }

    static void Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        Assert.DoesNotContain("\"error\"", Encoding.UTF8.GetString(reply));
    }

    [Fact]
    public void A_link_or_an_edition_without_terrains_refuses_the_terrain_and_proxy_stays_the_default()
    {
        var f = F();
        var plan = Plan(f);
        var dxf = Dxf(Grid("TERRAIN", 1, 1, Slope), Layers);
        var e = Assert.Throws<CommandException>(() => f.Session.Execute("drafting.importDxf", ToTerrain(plan, dxf, a => a["link"] = true), out _));
        Assert.Contains("linked DXF cannot make a terrain", e.Message);
        var g = new Fixture(new ArchitectureModule(), new DraftingModule());
        var e2 = Assert.Throws<CommandException>(() => g.Session.Execute("drafting.importDxf", ToTerrain(Plan(g), dxf), out _));
        Assert.Contains("no terrains", e2.Message);
        Assert.Throws<CommandException>(() => f.Session.Execute("drafting.importDxf", Args(plan, dxf, a => a["surfacesTo"] = "roof"), out _));
        // Not asked: references, as before.
        f.Run("drafting.importDxf", Args(plan, dxf));
        Assert.Single(Surfaces(f));
        Assert.Empty(TerrainsOf(f));
        // Surfaces off: no terrain either.
        f.Run("drafting.importDxf", ToTerrain(plan, dxf, a => a["surfaces"] = false));
        Assert.Empty(TerrainsOf(f));
    }

    [Fact]
    public void Surfaces_in_blocks_make_the_terrain_at_their_inserts_height()
    {
        var tile = ("TILE", (0.0, 0.0, 0.0), Grid("0", 1, 1, (_, _) => 1));
        var f = F();
        f.Run("drafting.importDxf", ToTerrain(Plan(f), WithBlocks([tile], string.Join("\n", Insert("TILE", "TERRAIN", (0, 0, 100), sz: 2), Insert("TILE", "TERRAIN", (1, 0, 100), sz: 2)))));
        var t = Assert.Single(TerrainsOf(f));
        Assert.All(Terrains.Points(t), p => Assert.Equal(102, p.Z, 9));
        Assert.Equal(6, Terrains.Points(t).Count);
        Assert.Equal(4, Terrains.FacesOf(t).Count);
    }

    /// <summary>The 200,000-face terrain of <see cref="DxfSurfaceTests"/>, made a terrain; measured with <c>LAPIN_DXF_PERF=1</c>, else 20,000 faces.</summary>
    [Fact]
    public void A_big_terrain_of_3d_faces_becomes_a_terrain_in_seconds()
    {
        var big = Environment.GetEnvironmentVariable("LAPIN_DXF_PERF") == "1";
        var (cols, rows) = big ? (400, 250) : (100, 100);
        static double Z(double x, double y) => 200 + Math.Sin(x * 0.05) + Math.Cos(y * 0.07);
        var bytes = Encoding.UTF8.GetBytes(Dxf(Grid("TERRAIN", cols, rows, Z), Layers));
        var f = F();
        var plan = Plan(f);
        var clock = Stopwatch.StartNew();
        var r = (JsonObject)f.Run("drafting.importDxf", new JsonObject { ["viewId"] = plan, ["name"] = "terrain.dxf", ["data"] = Convert.ToBase64String(bytes), ["surfacesTo"] = "terrain" })!;
        var importMs = clock.ElapsedMilliseconds;
        var t = Assert.Single(TerrainsOf(f));
        clock.Restart();
        var g = f.Session.Geometry(t.Id);
        var geometryMs = clock.ElapsedMilliseconds;
        output.WriteLine($"{2 * cols * rows} faces, {bytes.Length / 1e6:0.0} MB: import to terrain {importMs} ms, its geometry {geometryMs} ms");
        Assert.NotNull(g);
        Assert.Equal(2 * cols * rows, (int)r["surfaces"]!["terrains"]![0]!["kept"]!);
        Assert.Equal((cols + 1) * (rows + 1), Terrains.Points(t).Count);
        Assert.Equal(2 * cols * rows, Terrains.FacesOf(t).Count);
        Assert.True(importMs < (big ? 60_000 : 30_000), $"import took {importMs} ms");
    }
}
