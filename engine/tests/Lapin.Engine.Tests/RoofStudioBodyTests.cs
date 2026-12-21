using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A native roof made a Studio solid (<c>studio.fromElement</c>) is one closed body (the Trei Ierarhi example's finding 4): its
/// slopes, deck and covering, which touch along ridges, hips and the covering's underside, are one manifold solid of the roof's
/// volume, so a cutter cuts it. A cutter that cannot cut what it reaches (an open body, a boolean that fails) says so, naming it,
/// and lists it uncut.
/// </summary>
public sealed class RoofStudioBodyTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StructureModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static double Built(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    internal static int OpenEdges(Solid s) => Measure.OpenEdges(s);

    static string Roof(Fixture f, string shape, double x0 = 0)
    {
        var roof = (string)f.Run("architecture.addRoof", O(("storeyId", f.Storey), ("points", J(J(x0, 0), J(x0 + 30, 0), J(x0 + 30, 10), J(x0, 10)))))!["id"]!;
        f.Run("architecture.updateRoof", O(("id", roof), ("attrs", O(("shape", shape)))));
        return roof;
    }

    /// <summary>A box 1 m along x and y through the whole height of a body's bounds, at a fraction of its length.</summary>
    static string Through(Fixture f, string id, double fx, string name)
    {
        var b = f.Bounds(id);
        var h = b.Max.Z - b.Min.Z + 1;
        return (string)f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(b.Min.X + (b.Max.X - b.Min.X) * fx, b.Min.Y + 2, b.Min.Z - 0.5)),
            ("width", 1), ("length", 1), ("height", h), ("name", name)))!["id"]!;
    }

    [Theory]
    [InlineData("gable")]
    [InlineData("hip")]
    public void A_roof_made_a_Studio_solid_is_one_closed_body_of_its_volume(string shape)
    {
        var f = F();
        var roof = Roof(f, shape);
        var volume = Built(f, roof);
        var made = (string)f.Run("studio.fromElement", O(("ids", J(roof))))!["ids"]![0]!;
        // Its GlobalId kept.
        Assert.Equal(roof, made);
        var g = f.Session.Geometry(made)!;
        var solid = Assert.Single(g.Parts).Solid;
        Assert.Equal(0, OpenEdges(solid));
        Assert.InRange(Measure.Volume(solid), volume * 0.995, volume * 1.005);
        // One undo step: the native roof back, with its id.
        f.Session.Undo();
        Assert.Null(f.Model.Get(roof)!.Str("operation"));
        Assert.Equal(volume, Built(f, roof), 6);
        f.Session.Redo();
        Assert.Equal("body", f.Model.Get(roof)!.Str("operation"));
    }

    [Theory]
    [InlineData("gable")]
    [InlineData("hip")]
    public void A_cutter_cuts_a_roof_made_a_Studio_solid(string shape)
    {
        var f = F();
        var roof = Roof(f, shape);
        f.Run("studio.fromElement", O(("ids", J(roof))));
        var whole = Built(f, roof);
        var cutter = Through(f, roof, 0.3, "Tower");
        f.Run("group.create", O(("ids", J(roof, cutter))));
        f.Run("studio.setCutter", O(("ids", J(cutter)), ("cutter", true)));
        Assert.True(Built(f, roof) < whole - 0.05, $"{whole} → {Built(f, roof)}");
        Assert.Null(f.Session.Geometry(roof)!.Diagnostics);
        Assert.Null(f.Session.Query("studio.cutters", O(("id", cutter)))!["uncut"]);
        Assert.Equal(0, OpenEdges(Assert.Single(f.Session.Geometry(roof)!.Parts).Solid));
    }

    [Fact]
    public void A_cutter_that_cannot_cut_an_open_body_says_so_and_lists_it_uncut()
    {
        var f = F();
        // A box 2 × 2 × 1 m with no top: an open mesh, made a Studio solid as it is.
        double[] p = [0, 0, 0, 2, 0, 0, 2, 2, 0, 0, 2, 0, 0, 0, 1, 2, 0, 1, 2, 2, 1, 0, 2, 1];
        int[] t = [0, 2, 1, 0, 3, 2, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7];
        var body = O(("positions", new JsonArray([.. p.Select(v => (JsonNode)v)])), ("indices", new JsonArray([.. t.Select(v => (JsonNode)v)])));
        var mesh = (string)f.Run("element.createBody", O(("ifcClass", "IfcBuildingElementProxy"), ("storey", f.Storey), ("body", body), ("name", "Tray")))!["id"]!;
        var open = (string)f.Run("studio.fromElement", O(("ids", J(mesh)), ("keep", true)))!["ids"]![0]!;
        Assert.True(OpenEdges(Assert.Single(f.Session.Geometry(open)!.Parts).Solid) > 0);
        var before = f.Session.Geometry(open)!.Parts.Sum(x => x.Solid.Faces.Length);
        var cutter = (string)f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(1, 1, -0.5)), ("width", 0.5), ("length", 0.5), ("height", 2), ("name", "Drain")))!["id"]!;
        f.Run("group.create", O(("ids", J(open, cutter))));
        f.Run("studio.setCutter", O(("ids", J(cutter)), ("cutter", true)));
        // Left whole, and said: on the body, naming it and the cutter, and on the cutter.
        Assert.Equal(before, f.Session.Geometry(open)!.Parts.Sum(x => x.Solid.Faces.Length));
        Assert.Contains(f.Session.Geometry(open)!.Diagnostics!, d => d.Contains("„Tray”") && d.Contains("„Drain”") && d.Contains("not closed"));
        Assert.Contains(f.Session.Geometry(cutter)!.Diagnostics!, d => d.Contains("„Tray”") && d.Contains("not closed"));
        var says = f.Session.Query("studio.cutters", O(("id", cutter)))!;
        var uncut = says["uncut"]!.AsArray();
        Assert.Equal(open, (string?)uncut.Single()!["id"]);
        Assert.Contains("not closed", (string?)uncut.Single()!["why"]);
        Assert.DoesNotContain(says["cuts"]!.AsArray(), x => (string?)x!["id"] == open);
    }

    [Fact]
    public void A_wall_of_layers_made_a_Studio_solid_is_one_closed_body_too()
    {
        var f = F();
        var type = f.Type("Insulated", ("Concrete", 0.2, true), ("Insulation", 0.1, false));
        var wall = f.Wall(0, 0, 5, 0, type, height: 3);
        Assert.True(f.Session.Geometry(wall)!.Parts.Count > 1);
        var volume = Built(f, wall);
        var made = (string)f.Run("studio.fromElement", O(("ids", J(wall))))!["ids"]![0]!;
        var solid = Assert.Single(f.Session.Geometry(made)!.Parts).Solid;
        Assert.Equal(0, OpenEdges(solid));
        Assert.InRange(Measure.Volume(solid), volume * 0.995, volume * 1.005);
    }
}
