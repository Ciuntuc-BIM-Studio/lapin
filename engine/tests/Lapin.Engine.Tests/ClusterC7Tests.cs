using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Cluster C7: Plan Regions, Scope Boxes, Free-Direction Elevations, Frozen Views, Sheet Layout Presets.</summary>
public sealed class ClusterC7Tests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    [Fact]
    public void PlanRegions_CutSplitLevelWallAtRegionHeightAndRefuseOverlap()
    {
        var f = new Fixture();
        var planId = $"plan:{f.Storey}";

        // Add a low wall (height 1.0 m, below default 1.2 m cut) inside x=[0..4]
        f.Wall(0, 0, 4, 0, height: 1.0);

        // Add a plan region covering x=[-1..5], y=[-1..1] with cutHeight = 0.5 m
        var rRes = (JsonObject)f.Run("view.addPlanRegion", new JsonObject
        {
            ["viewId"] = planId,
            ["name"] = "Low Cut Zone",
            ["cutHeight"] = 0.5,
            ["outline"] = new JsonArray(
                new JsonArray(-1.0, -1.0),
                new JsonArray(5.0, -1.0),
                new JsonArray(5.0, 1.0),
                new JsonArray(-1.0, 1.0)),
        })!;
        var rId = (string)rRes["id"]!;
        Assert.NotNull(rId);

        // Overlapping plan region must be refused.
        Assert.Throws<CommandException>(() => f.Run("view.addPlanRegion", new JsonObject
        {
            ["viewId"] = planId,
            ["cutHeight"] = 0.8,
            ["outline"] = new JsonArray(
                new JsonArray(2.0, -0.5),
                new JsonArray(6.0, -0.5),
                new JsonArray(6.0, 0.5),
                new JsonArray(2.0, 0.5)),
        }));

        // Generate the plan drawing: the low wall should now produce cut polygons inside the region!
        var view = Views.Find(f.Model, planId)!;
        var (drawing, _, problem) = Views.Generate(new Q(f), view);
        Assert.Null(problem);
        Assert.NotNull(drawing);
        Assert.NotEmpty(drawing!.Cuts);

        // Query + update + remove
        var qRes = (JsonObject)f.Session.Query("view.planRegions", new JsonObject { ["viewId"] = planId })!;
        Assert.Single(qRes["regions"]!.AsArray());

        f.Run("view.updatePlanRegion", new JsonObject { ["id"] = rId, ["cutHeight"] = 0.6 });
        Assert.Equal(0.6, f.Model.Get(rId)!.NumOrNull("cutHeight"));

        f.Run("view.removePlanRegion", new JsonObject { ["id"] = rId });
        Assert.Null(f.Model.Get(rId));
    }

    [Fact]
    public void ScopeBoxes_AddClipAssignAndCleanUpOnRemove()
    {
        var f = new Fixture();

        var res = (JsonObject)f.Run("scopeBox.add", new JsonObject
        {
            ["name"] = "Wing A",
            ["min"] = new JsonArray(0.0, 0.0, 0.0),
            ["max"] = new JsonArray(10.0, 6.0, 4.0),
            ["rotation"] = 0.0,
        })!;
        var boxId = (string)res["id"]!;

        // Clip a long horizontal grid line against the scope box.
        var clipped = ScopeBoxes.ClipLine(f.Model, boxId, new Vec2(-5, 3), new Vec2(20, 3));
        Assert.NotNull(clipped);
        Assert.Equal(0.0, clipped!.Value.A.X, 4);
        Assert.Equal(10.0, clipped!.Value.B.X, 4);

        // Assign to a wall/entity and verify cleanup on remove.
        var wallId = f.Wall(0, 0, 3, 0, height: 3.0);
        f.Run("scopeBox.assign", new JsonObject { ["id"] = boxId, ["targetId"] = wallId });
        Assert.Equal(boxId, f.Model.Get(wallId)!.Str("scopeBoxId"));

        var listRes = (JsonObject)f.Session.Query("scopeBox.list", new JsonObject())!;
        Assert.Single(listRes["scopeBoxes"]!.AsArray());

        f.Run("scopeBox.remove", new JsonObject { ["id"] = boxId });
        Assert.Null(f.Model.Get(boxId));
        Assert.Null(f.Model.Get(wallId)!.Str("scopeBoxId"));
    }

    [Fact]
    public void FreeElevation_AndFrozenView_WorkEndToEnd()
    {
        var f = new Fixture();
        f.Wall(0, 0, 5, 5, height: 3.0);

        var eRes = (JsonObject)f.Run("view.addFreeElevation", new JsonObject
        {
            ["name"] = "Diagonal Facade",
            ["start"] = new JsonArray(0.0, 0.0),
            ["end"] = new JsonArray(4.0, 4.0),
            ["depth"] = 12.0,
        })!;
        var viewId = (string)eRes["id"]!;
        var view = Views.Find(f.Model, viewId)!;
        var look = Views.Look(view);
        Assert.NotNull(look);
        Assert.True(Math.Abs(look!.Value.X - (-Math.Sqrt(0.5))) < 1e-4);
        Assert.True(Math.Abs(look!.Value.Y - Math.Sqrt(0.5)) < 1e-4);

        var (drawing, _, problem) = Views.Generate(new Q(f), view);
        Assert.Null(problem);
        Assert.NotNull(drawing);

        // Freeze + refresh + unfreeze
        f.Run("view.setFrozen", new JsonObject { ["id"] = viewId, ["frozen"] = true });
        Assert.True(f.Model.Get(viewId)!.Attrs["frozen"]!.GetValue<bool>());
        f.Run("view.refreshFrozen", new JsonObject { ["id"] = viewId });
        f.Run("view.setFrozen", new JsonObject { ["id"] = viewId, ["frozen"] = false });
        Assert.Null(f.Model.Get(viewId)!.Attrs["frozen"]);
    }

    [Fact]
    public void SheetLayoutPresets_SaveAndApplyAcrossSheets()
    {
        var f = new Fixture();
        var planId = $"plan:{f.Storey}";

        var s1Res = (JsonObject)f.Run("sheet.create", new JsonObject { ["name"] = "Sheet 1", ["paper"] = "A2", ["orientation"] = "landscape" })!;
        var s1Id = (string)s1Res["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s1Id, ["viewId"] = planId, ["x"] = 120.0, ["y"] = 150.0, ["width"] = 200.0, ["height"] = 140.0 });

        f.Run("sheet.saveLayoutPreset", new JsonObject { ["id"] = s1Id, ["name"] = "Standard A2" });
        var listRes = (JsonObject)f.Session.Query("sheet.listLayoutPresets", new JsonObject())!;
        Assert.Single(listRes["presets"]!.AsArray());

        // Create second sheet with a different paper and viewport position, then apply preset.
        var v2Res = (JsonObject)f.Run("view.addFreeElevation", new JsonObject { ["name"] = "Elev 1", ["start"] = new JsonArray(0.0, 0.0), ["end"] = new JsonArray(5.0, 0.0) })!;
        var v2Id = (string)v2Res["id"]!;
        var s2Res = (JsonObject)f.Run("sheet.create", new JsonObject { ["name"] = "Sheet 2", ["paper"] = "A1", ["orientation"] = "portrait" })!;
        var s2Id = (string)s2Res["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s2Id, ["viewId"] = v2Id, ["x"] = 50.0, ["y"] = 50.0 });

        var applyRes = (JsonObject)f.Run("sheet.applyLayoutPreset", new JsonObject { ["id"] = s2Id, ["name"] = "Standard A2" })!;
        Assert.Equal(1, applyRes["applied"]!.GetValue<int>());

        var s2 = f.Model.Get(s2Id)!;
        Assert.Equal("A2", s2.Str("paper"));
        Assert.Equal("landscape", s2.Str("orientation"));
        var vp = Sheets.Viewports(s2).First();
        Assert.Equal(120.0, vp.X, 3);
        Assert.Equal(150.0, vp.Y, 3);
    }
}
