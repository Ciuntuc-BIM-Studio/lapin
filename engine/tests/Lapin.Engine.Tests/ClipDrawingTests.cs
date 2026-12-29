using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 619: a level's foundation details kept and reused in a drafting view. Model elements copied in a plan (a section, an
/// elevation) carry that view's drawing of them in the clip (<see cref="ClipDrawings"/>); pasted into a drafting view, of this project
/// or another, they come in as that drawing made drafting (cut lines, seen lines, hatches of their patterns, each with its pen), one
/// group, one undo step; a dimension between them stays, a free one. Pasted into a plan, they are elements as before.
/// </summary>
public sealed class ClipDrawingTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    static JsonArray J(double x, double y) => new(x, y);

    /// <summary>A strip foundation from (0, 0) to (4, 0), its foundation plan, a dimension across its cut stem; the clip copied in that plan.</summary>
    static (string Strip, string Plan, string Dim, string Text) Foundation(Fixture f)
    {
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["foundation"] = true })!["id"]!;
        var r = f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = J(2, -0.275), ["b"] = J(2, 0.15), ["at"] = J(2.5, 0), ["holds"] = new JsonArray(strip, strip) })!;
        Assert.All(r["associated"]!.AsArray(), x => Assert.True((bool)x!));
        var text = (string)f.Session.Query("clip.copy", new JsonObject { ["ids"] = new JsonArray(strip), ["viewId"] = plan })!["text"]!;
        return (strip, plan, (string)r["id"]!, text);
    }

    static List<Entity> On(Fixture f, string view) => [.. f.Model.OfClass(IfcClass.Annotation).Where(e => e.Str("viewId") == view)];

    static (double X0, double Y0, double X1, double Y1) Box(JsonArray loop)
    {
        var pts = loop.Select(p => Args.PointOf(p)).ToList();
        return (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
    }

    [Fact]
    public void A_strip_foundation_copied_in_its_plan_pastes_into_a_drafting_view_as_its_drawing()
    {
        var f = F();
        var (strip, _, _, text) = Foundation(f);
        var drawing = JsonNode.Parse(text)!["drawing"]!.AsObject();
        // The drawing's base is its lowest corner in the plan: the footing's edge, 0.30 to the side of its axis.
        Assert.Equal(new Vec2(0, -0.3), ClipDrawings.Base(drawing));

        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Foundation details" })!["id"]!;
        var footings = f.Model.OfClass(IfcClass.Footing).Count();
        var r = (JsonObject)f.Run("clip.paste", new JsonObject { ["text"] = text, ["viewId"] = detail, ["storeyId"] = f.Storey, ["at"] = J(10, 20) })!;
        // No footing more: its drawing, on the drafting view, its base where it was clicked.
        Assert.Equal(footings, f.Model.OfClass(IfcClass.Footing).Count());
        var made = On(f, detail);
        Assert.True((int)r["drawn"]! >= 5);
        Assert.Empty(r["undrawn"]!.AsArray());
        var by = new Vec2(10, 20.3);
        // The stem's concrete, hatched with its pattern where it was cut (y −0.15 to 0.15 along 0 to 4).
        var concrete = Assert.Single(made, e => (string?)e.Attrs["hatch"]?["pattern"] == "CONCRETE");
        var box = Box(concrete.Attrs["hatch"]!["loops"]![0]!.AsArray());
        Assert.Equal((10, 20.15, 14, 20.45), (Math.Round(box.X0, 6), Math.Round(box.Y0, 6), Math.Round(box.X1, 6), Math.Round(box.Y1, 6)));
        Assert.Equal("paper", (string?)concrete.Attrs["hatch"]!["units"]);
        // The waterproofing's own pattern beside it.
        Assert.Single(made, e => (string?)e.Attrs["hatch"]?["pattern"] == "RIGID");
        // The cut's outline in the cut pen (0.50 mm) on a CUT layer; the footing seen below in the projection pen.
        var cut = made.Where(e => e.Str("layer") == "CUT" && e.NumOrNull("weight") is 0.5).ToList();
        Assert.NotEmpty(cut);
        Assert.Contains(made, e => e.Str("layer") == "SEEN");
        Assert.Contains(Drafts.Layers(f.Model), l => l.Name == "CUT");
        // The cut stem's outline one closed polyline, its corners 4 apart along the axis (y −0.275 to 0.15).
        var outline = Assert.Single(cut, e => (string?)e.Attrs["shape"]?["type"] == "polyline" && e.Attrs["shape"]!["closed"]?.GetValue<bool>() == true);
        var corners = outline.Attrs["shape"]!["pts"]!.AsArray().Select(p => Args.PointOf(p)).ToList();
        Assert.Equal(4, corners.Count);
        Assert.Equal((10, 20.025, 14, 20.45), (Math.Round(corners.Min(p => p.X), 6), Math.Round(corners.Min(p => p.Y), 6), Math.Round(corners.Max(p => p.X), 6), Math.Round(corners.Max(p => p.Y), 6)));
        // One group, which moves the detail as one.
        var group = Assert.Single(Groups.All(f.Model));
        Assert.StartsWith("Drawing from", group.Name);
        Assert.Equal(made.Select(e => e.Id).Order(), Groups.MembersOf(f.Model, group.Id).Order());
        // The dimension across the stem came too, a free one measuring the drawing.
        var dim = Assert.Single(made, e => ClipDrawings.IsDimension(e));
        Assert.Null(dim.Attrs["refs"]);
        var dp = dim.Attrs["pts"]!.AsArray().Select(p => Args.PointOf(p)).ToList();
        Assert.Equal(0.425, (dp[1] - dp[0]).Length, 6);
        Assert.Equal(2 + by.X, dp[0].X, 6);
        // The copied footing stays a footing on its level; nothing else of it was pasted.
        Assert.NotNull(f.Model.Get(strip));

        // One undo step takes it all away.
        f.Session.Undo();
        Assert.Empty(On(f, detail));
        Assert.Empty(Groups.All(f.Model));
    }

    [Fact]
    public void The_drawing_goes_into_another_projects_drafting_view_and_a_plan_still_takes_the_elements()
    {
        var from = F();
        var (_, _, _, text) = Foundation(from);
        var to = F();
        var detail = (string)to.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Details" })!["id"]!;
        var (types, materials) = (to.Model.OfClass(IfcClass.FootingType).Count(), to.Model.OfClass(IfcClass.Material).Count());
        var r = (JsonObject)to.Run("clip.paste", new JsonObject { ["text"] = text, ["viewId"] = detail })!;
        Assert.True((int)r["drawn"]! >= 5);
        Assert.Empty(to.Model.OfClass(IfcClass.Footing));
        var made = On(to, detail);
        Assert.Single(made, e => (string?)e.Attrs["hatch"]?["pattern"] == "CONCRETE");
        // In place (no point given): where it was drawn in the plan.
        var concrete = made.Single(e => (string?)e.Attrs["hatch"]?["pattern"] == "CONCRETE");
        Assert.Equal(-0.15, Math.Round(Box(concrete.Attrs["hatch"]!["loops"]![0]!.AsArray()).Y0, 6));
        // No type or material of the footing came with its drawing.
        Assert.Equal((types, materials), (to.Model.OfClass(IfcClass.FootingType).Count(), to.Model.OfClass(IfcClass.Material).Count()));

        // Into a plan: the footing itself, as before.
        to.Run("clip.paste", new JsonObject { ["text"] = text, ["storeyId"] = to.Storey, ["viewId"] = "plan:" + to.Storey });
        Assert.Single(to.Model.OfClass(IfcClass.Footing));
    }

    [Fact]
    public void Model_elements_copied_in_no_drawn_view_are_refused_by_a_drafting_view_with_why()
    {
        var f = F();
        var strip = (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        // Copied in the 3D view: no drawing comes with it.
        var text = (string)f.Session.Query("clip.copy", new JsonObject { ["ids"] = new JsonArray(strip), ["viewId"] = "3d" })!["text"]!;
        Assert.Null(JsonNode.Parse(text)!["drawing"]);
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Details" })!["id"]!;
        var e = Assert.Throws<CommandException>(() => f.Run("clip.paste", new JsonObject { ["text"] = text, ["viewId"] = detail }));
        Assert.Contains("plan, a section or an elevation", e.Message);
    }

    [Fact]
    public void A_pens_dashes_are_named_by_the_line_type_they_are()
    {
        var book = Lapin.Drawing.Standards.Read(null);
        Assert.Null(ClipDrawings.LineTypeOf(null, book));
        Assert.Equal("hidden", ClipDrawings.LineTypeOf([1.5, 1], book));
        Assert.Equal("center", ClipDrawings.LineTypeOf([6, 1.5, 1, 1.5], book));
        Assert.Equal("dashed", ClipDrawings.LineTypeOf([5, 2], book));
    }
}
