using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Curtain walls attached to roofs (forum topic 332, docs/plan-curtain-wall-attach.md C1 and the parts of C2 that keep every key,
/// decisions 1494-1495): the boundary derived from the roof's underside along both faces, the panels, mullions and head following
/// it; nothing stored; detaching and deleting the roof; the host wall's cut under the boundary; a curtain wall not attached unchanged.
/// </summary>
public class CurtainWallAttachTests
{
    static JsonArray P(double x, double y) => new(x, y);

    /// <summary>A 10 × 6 m gable roof on the attic (+3.00), its ridge along x at y 3; a 5 m curtain wall across under it at x 1, 3 m high.</summary>
    static (Fixture F, string Roof, string Cw) Gable(bool attach = true)
    {
        var f = new Fixture();
        var attic = (string)f.Run("storey.create", new JsonObject { ["name"] = "Attic" })!["id"]!;
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = attic, ["points"] = new JsonArray(P(0, 0), P(10, 0), P(10, 6), P(0, 6)) })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "gable", ["ridgeDirection"] = "x", ["pitch"] = 30 } });
        var cw = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 1, ["y1"] = 0.5, ["x2"] = 1, ["y2"] = 5.5, ["height"] = 3 })!["id"]!;
        if (attach) f.Run("architecture.attachToRoof", new JsonObject { ["ids"] = new JsonArray(cw), ["roofIds"] = new JsonArray(roof) });
        return (f, roof, cw);
    }

    static List<BodySampler.Tri> Tris(Fixture f, string id) => BodySampler.TrianglesOf(f.Model.Get(id)!, f.Model, f.Session.Catalog);

    [Fact]
    public void Attached_under_a_gable_it_rises_to_the_slopes_with_a_line_under_the_ridge_and_nothing_through_the_roof()
    {
        var (f, roof, cw) = Gable();
        var w = f.Model.Get(cw)!;
        var profile = CurtainWalls.ProfileOf(f.Model, w, f.Session.Catalog)!;
        Assert.NotNull(profile);
        Assert.True(profile.Max(p => p.V) > 4, $"top {profile.Max(p => p.V)}");
        // The ridge over u 2.5: a grid line there.
        var layout = CurtainWalls.Layout(CurtainWalls.SpecOf(f.Model, w), PathCurve.Of(w).Length, 3, profile);
        Assert.Contains(layout.U, u => Math.Abs(u - 2.5) < 0.1);
        Assert.Contains(layout.Pieces, p => p.Key.EndsWith(":top", StringComparison.Ordinal));
        // No higher than a wall attached to the same roof along the same line (the roof's slopes as walls take them, both faces).
        var parts = f.Session.Geometry(cw)!.Parts;
        var wall = f.Wall(1, 0.5, 1, 5.5, height: 3);
        f.Run("architecture.attachToRoof", new JsonObject { ["ids"] = new JsonArray(wall), ["roofIds"] = new JsonArray(roof) });
        var wallTop = WallTops.Profile(f.Model.Get(wall)!, new Lapin.Architecture.Roofs.RoofTop.WallAxis(new Vec2(1, 0.5), new Vec2(0, 1), 5, 0, 3, 0.2), f.Model, f.Session.Catalog)!;
        foreach (var v in parts.SelectMany(p => p.Solid.Vertices))
            Assert.True(v.Z <= BodySampler.Eval(wallTop, v.Y - 0.5) + 0.002, $"{v} over the roof's slopes {BodySampler.Eval(wallTop, v.Y - 0.5)}");
        // Mullions under the slopes reach them (within the profile's level-across-the-depth rule: their lower face's).
        Assert.True(parts.Where(p => p.Key!.StartsWith("mullion:")).Max(p => p.Solid.Vertices.Max(v => v.Z)) > 4);
    }

    [Fact]
    public void A_steeper_roof_moves_its_top_on_the_next_ask_with_the_same_keys_and_nothing_stored()
    {
        var (f, roof, cw) = Gable();
        var attrs = f.Model.Get(cw)!.Attrs.ToJsonString();
        var keys = f.Session.Geometry(cw)!.Parts.Select(p => p.Key).ToList();
        var top = f.Session.Geometry(cw)!.Parts.Max(p => p.Solid.Vertices.Max(v => v.Z));
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["pitch"] = 35 } });
        Assert.Equal(attrs, f.Model.Get(cw)!.Attrs.ToJsonString());
        Assert.Equal(keys, f.Session.Geometry(cw)!.Parts.Select(p => p.Key).ToList());
        Assert.True(f.Session.Geometry(cw)!.Parts.Max(p => p.Solid.Vertices.Max(v => v.Z)) > top + 0.1);
    }

    [Fact]
    public void Not_attached_a_curtain_wall_under_a_roof_is_as_it_was()
    {
        var (f, _, cw) = Gable(attach: false);
        var w = f.Model.Get(cw)!;
        Assert.Null(CurtainWalls.ProfileOf(f.Model, w, f.Session.Catalog));
        Assert.Equal(3, f.Session.Geometry(cw)!.Parts.Max(p => p.Solid.Vertices.Max(v => v.Z)), 9);
        // detach with auto is a wall's, not a curtain wall's.
        Assert.Throws<CommandException>(() => f.Run("architecture.detachFromRoof", new JsonObject { ["ids"] = new JsonArray(cw), ["mode"] = "auto" }));
    }

    [Fact]
    public void Detached_or_its_roof_deleted_it_stands_at_its_own_height_again()
    {
        var (f, roof, cw) = Gable();
        f.Run("architecture.detachFromRoof", new JsonObject { ["ids"] = new JsonArray(cw) });
        Assert.Equal(3, f.Session.Geometry(cw)!.Parts.Max(p => p.Solid.Vertices.Max(v => v.Z)), 9);
        f.Run("architecture.attachToRoof", new JsonObject { ["ids"] = new JsonArray(cw), ["roofIds"] = new JsonArray(roof) });
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(roof) });
        var w = f.Model.Get(cw)!;
        Assert.Null(w.Attrs["roofIds"]);
        Assert.Equal("none", w.Str("roofTop"));
        Assert.Equal(3, f.Session.Geometry(cw)!.Parts.Max(p => p.Solid.Vertices.Max(v => v.Z)), 9);
        Assert.Contains(f.Session.Geometry(cw)!.Diagnostics ?? [], d => d.Contains("deleted"));
    }

    [Fact]
    public void ElementAttachTo_writes_what_attachToRoof_writes_and_a_curved_one_is_refused()
    {
        var (f, roof, a) = Gable();
        var b = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 2, ["y1"] = 0.5, ["x2"] = 2, ["y2"] = 5.5, ["height"] = 3 })!["id"]!;
        f.Run("element.attachTo", new JsonObject { ["ids"] = new JsonArray(b), ["end"] = "top", ["targets"] = new JsonArray(roof) });
        Assert.Equal(f.Model.Get(a)!.Attrs["roofIds"]!.ToJsonString(), f.Model.Get(b)!.Attrs["roofIds"]!.ToJsonString());
        Assert.Equal("attach", f.Model.Get(b)!.Str("roofTop"));
        var arc = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 3, ["y1"] = 0.5, ["x2"] = 3, ["y2"] = 5.5, ["x3"] = 3.5, ["y3"] = 3, ["height"] = 3 })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("architecture.attachToRoof", new JsonObject { ["ids"] = new JsonArray(arc), ["roofIds"] = new JsonArray(roof) }));
    }

    [Fact]
    public void In_a_wall_it_cuts_the_wall_under_its_boundary_only()
    {
        var (f, _, cw) = Gable();
        var e = CurtainWalls.Envelope(f.Model.Get(cw)!, f.Model)!;
        var top = CurtainWalls.ProfileOf(f.Model, f.Model.Get(cw)!)!;
        // Over the ridge as high as the boundary, near the ends lower: no hole above the slopes.
        Assert.True(e.Vertices.Max(v => v.Z) > 4);
        Assert.True(e.Vertices.Where(v => Math.Abs(v.Y - 0.5) < 1e-6).Max(v => v.Z) < top.Max(p => p.V) - 0.5);
    }
}
