using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Joints between a part's panels and the edge that leads a panel's grain (decisions 3187, 3188; stages S2 and S3 of
/// docs/plan-studio-furniture-panels.md): a butt joint at any angle ends on the other panel's plane through the whole thickness and
/// the panel that runs through closes the corner (convex or concave); a mitre cuts both on the plane through the lines their outer
/// and inner planes meet on, with different thicknesses too; each is one undo step and flips; the grain follows the edge picked into
/// the part list.
/// </summary>
public sealed class PartPanelJointsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    const double T = 0.02;
    static readonly double L = Math.Sqrt(1.25);

    static string Part(Fixture f, JsonObject driving, params JsonObject[] parms) => (string)f.Run("studio.createPart", O(("name", "Piece"), ("def", O(
        ("params", new JsonArray([.. parms.Select(p => (JsonNode)p)])), ("bodies", J(driving))))))!["id"]!;

    /// <summary>A wedge 0.6 across (x), 1.0 deep (y), 0.5 high: its base (Bottom) and its slope (Side 3) meet along y = 0, z = 0 at atan(0.5) = 26.57°.</summary>
    static string Wedge(Fixture f) => Part(f, O(("name", "Driving body"), ("mode", "driving"), ("plane", "yz"), ("points", J(J(0, 0), J(1.0, 0), J(1.0, 0.5))), ("depth", 0.6)));

    static string Place(Fixture f, string part) =>
        (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;

    static string Key(Fixture f, string part, string label) =>
        (string)f.Session.Query("studio.drivingFaces", O(("partId", part)))!["faces"]!.AsArray().Single(x => (string?)x!["label"] == label)!["key"]!;

    static string Panel(Fixture f, string part, string face, double t, params (string K, JsonNode? V)[] more) =>
        (string)f.Run("studio.addPartPanel", O([("partId", part), ("face", face), ("thickness", t), ("limits", J()), .. more]))!["name"]!;

    static Solid Body(Fixture f, string id, string body) => f.Session.Geometry(id)!.Parts.Single(x => x.Key == "part:" + body).Solid;
    static bool Has(Solid s, Vec3 p) => s.Vertices.Any(v => (v - p).Length < 1e-7);

    [Fact]
    public void A_mitre_at_a_sharp_corner_cuts_both_panels_on_one_plane()
    {
        var f = F();
        var part = Wedge(f);
        var id = Place(f, part);
        var bottom = Panel(f, part, Key(f, part, "Bottom"), T);
        var slope = Panel(f, part, Key(f, part, "Side 3"), T);
        f.Run("studio.partPanelJoint", O(("partId", part), ("a", bottom), ("b", slope), ("kind", "mitre")));
        // From the edge to where the two inner planes meet: z = T, y = T (L + 1) / 0.5.
        var inner = T * (L + 1) / 0.5;
        var (sb, ss) = (Body(f, id, bottom), Body(f, id, slope));
        foreach (var x in new[] { 0.0, 0.6 })
        {
            Assert.True(Has(sb, new(x, 0, 0)) && Has(ss, new(x, 0, 0)));
            Assert.True(Has(sb, new(x, inner, T)) && Has(ss, new(x, inner, T)));
        }
        // Neither crosses the mitre: the bottom lies on the far side of it from the slope.
        var mitre = Vec3.Cross(new Vec3(1, 0, 0), new Vec3(0, inner, T)).Normalized();
        Assert.All(sb.Vertices, v => Assert.True(Vec3.Dot(v, mitre) < 1e-9));
        Assert.All(ss.Vertices, v => Assert.True(Vec3.Dot(v, mitre) > -1e-9));
        var joints = f.Session.Query("studio.partPanelJoints", O(("partId", part)))!.AsArray();
        Assert.Equal("mitre", (string)joints.Single()!["kind"]!);
        // One undo step: back to two square panels.
        f.Session.Undo();
        Assert.Empty(f.Session.Query("studio.partPanelJoints", O(("partId", part)))!.AsArray());
        Assert.True(Has(Body(f, id, bottom), new(0.6, 0, T)));
    }

    [Fact]
    public void A_mitre_between_panels_of_different_thicknesses()
    {
        var f = F();
        var part = Wedge(f);
        var id = Place(f, part);
        var bottom = Panel(f, part, Key(f, part, "Bottom"), 0.02);
        var slope = Panel(f, part, Key(f, part, "Side 3"), 0.03);
        f.Run("studio.partPanelJoint", O(("partId", part), ("a", bottom), ("b", slope), ("kind", "mitre")));
        // The inner planes meet at z = 0.02 on the slope's plane 0.03 in: y = (0.02 + 0.03 L) / 0.5.
        var p = new Vec3(0.6, (0.02 + 0.03 * L) / 0.5, 0.02);
        Assert.True(Has(Body(f, id, bottom), p) && Has(Body(f, id, slope), p));
    }

    [Fact]
    public void A_butt_at_a_sharp_corner_ends_on_the_other_panel_and_flips()
    {
        var f = F();
        var part = Wedge(f);
        var id = Place(f, part);
        var bottom = Panel(f, part, Key(f, part, "Bottom"), T);
        var slope = Panel(f, part, Key(f, part, "Side 3"), T);
        // The slope stops at the bottom (a's default): the bottom runs through, flush with the slope's face (y = 0.04 at its top);
        // the slope's end lies on the bottom's inner face through its whole thickness.
        var r = f.Run("studio.partPanelJoint", O(("partId", part), ("a", slope), ("b", bottom), ("kind", "butt")))!;
        Assert.Equal(bottom, (string)r["through"]!);
        var (sb, ss) = (Body(f, id, bottom), Body(f, id, slope));
        Assert.True(Has(sb, new(0.6, 0, 0)) && Has(sb, new(0.6, 0.04, T)));
        Assert.True(Has(ss, new(0.6, 0.04, T)) && Has(ss, new(0.6, T * (L + 1) / 0.5, T)));
        Assert.Equal(T, Measure.Bounds(ss)!.Value.Min.Z, 9);
        // Flipped: the slope runs down to the bottom's face, the bottom stops on the slope's inner face.
        f.Run("studio.partPanelJoint", O(("partId", part), ("a", slope), ("b", bottom), ("flip", true)));
        (sb, ss) = (Body(f, id, bottom), Body(f, id, slope));
        Assert.Equal(0, Measure.Bounds(ss)!.Value.Min.Z, 9);
        Assert.True(Has(ss, new(0.6, 0, 0)));
        Assert.True(Has(sb, new(0.6, T * L / 0.5, 0)) && Has(sb, new(0.6, T * (L + 1) / 0.5, T)));
        // The same joint as the form's Stops at keeps it: the bottom names the slope in its limits now.
        var defBodies = f.Model.Get(part)!.Attrs["def"]!["bodies"]!.AsArray();
        Assert.Equal(slope, (string)defBodies.Single(b => (string?)b!["name"] == bottom)!["limits"]![0]!);
        // None: both square again; parallel panels are refused.
        f.Run("studio.partPanelJoint", O(("partId", part), ("a", slope), ("b", bottom), ("kind", "none")));
        Assert.True(Has(Body(f, id, bottom), new(0.6, 0, T)));
        var end = Panel(f, part, Key(f, part, "Left"), T);
        var end2 = Panel(f, part, Key(f, part, "Right"), T);
        Assert.Throws<CommandException>(() => f.Run("studio.partPanelJoint", O(("partId", part), ("a", end), ("b", end2), ("kind", "mitre"))));
    }

    [Fact]
    public void The_panel_that_runs_through_closes_a_concave_corner()
    {
        var f = F();
        // An L in plan, 0.5 high: its inner corner at (0.3, 0.3).
        var part = Part(f, O(("name", "Driving body"), ("mode", "driving"), ("plane", "xy"),
            ("points", J(J(0, 0), J(0.6, 0), J(0.6, 0.3), J(0.3, 0.3), J(0.3, 0.6), J(0, 0.6))), ("depth", 0.5)));
        var id = Place(f, part);
        var a = Panel(f, part, "side:2", T);
        var b = Panel(f, part, "side:3", T);
        Assert.Equal(0.3, Measure.Bounds(Body(f, id, a))!.Value.Min.X, 9);
        // b stops at a: a runs through, past the inner corner to b's inner plane.
        f.Run("studio.partPanelJoint", O(("partId", part), ("a", b), ("b", a), ("kind", "butt")));
        Assert.Equal(0.3 - T, Measure.Bounds(Body(f, id, a))!.Value.Min.X, 9);
        Assert.Equal((0.3 + T) * 0.5 * T, Measure.Volume(Body(f, id, a)), 9);
        Assert.Equal(0.3, Measure.Bounds(Body(f, id, b))!.Value.Min.Y, 9);
    }

    /// <summary>The new part's box (600 × 560 × 720) as main's carcass: a driving body W × D × H.</summary>
    static string Carcass(Fixture f) => Part(f, O(("name", "Driving body"), ("mode", "driving"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", "D"), J(0, "D"))), ("depth", "H")),
        O(("key", "W"), ("default", 0.6)), O(("key", "D"), ("default", 0.56)), O(("key", "H"), ("default", 0.72)));

    [Fact]
    public void The_grain_follows_the_edge_picked_into_the_part_list()
    {
        var f = F();
        var part = Carcass(f);
        var id = Place(f, part);
        var left = Panel(f, part, Key(f, part, "Left"), 0.018);
        Dictionary<string, string> Row()
        {
            var grid = new PartListSchedule().Grid(f.Session.Reader);
            var row = grid.Rows.Single(r => r[Array.IndexOf(PartListSchedule.Columns, "Board")] == left);
            return PartListSchedule.Columns.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => row[x.i]);
        }
        // Along the longest side at first: 720 high.
        Assert.Equal(("720", "560", "18"), (Row()["Length (mm)"], Row()["Width (mm)"], Row()["Thickness (mm)"]));
        Assert.Equal("Longest side", Row()["Grain"]);
        // The hover names the edge nearest the cursor: the bottom one.
        var hover = f.Session.Query("studio.panelGrainAt", O(("id", id), ("point", J(0.0, 0.3, 0.01)), ("normal", J(-1, 0, 0))))!;
        Assert.Equal(left, (string)hover["body"]!);
        Assert.Equal("bottom", (string)hover["side"]!);
        Assert.Equal(3, hover["arrow"]!.AsArray().Count);
        // Along its bottom edge: 560 along the grain, 720 across; the 3D texture runs along y.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", left), ("grainEdge", "bottom")));
        Assert.Equal(("560", "720"), (Row()["Length (mm)"], Row()["Width (mm)"]));
        // The Grain column names the edge as the panel's form does, not the vector it leads to.
        Assert.Equal("Along its bottom edge", Row()["Grain"]);
        Assert.Equal(1, Math.Abs(f.Session.Geometry(id)!.Parts.Single(p => p.Key == "part:" + left).Grain!.Value.Y), 9);
        // The carcass made deeper: the grain stays on that edge.
        f.Run("studio.setPartValues", O(("ids", J(id)), ("values", O(("D", 0.6)))));
        Assert.Equal(("600", "720"), (Row()["Length (mm)"], Row()["Width (mm)"]));
        Assert.Equal("Along its bottom edge", Row()["Grain"]);
        // Cleared (one undo step each): the longest side again.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", left), ("grainEdge", null)));
        Assert.Equal("720", Row()["Length (mm)"]);
        Assert.Equal("Longest side", Row()["Grain"]);
        f.Session.Undo();
        Assert.Equal("600", Row()["Length (mm)"]);
        Assert.Throws<CommandException>(() => f.Run("studio.updatePartBody", O(("partId", part), ("name", left), ("grainEdge", "diagonal"))));
    }
}
