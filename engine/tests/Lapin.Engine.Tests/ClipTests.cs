using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Copy and paste between projects (forum topic 435, docs/plan-copy-between-projects.md, S1): the selection written as a clip
/// (<c>lapin-clip</c>, version 1) by clip.copy and pasted into another project by clip.paste: walls with their doors and windows,
/// a slab, a room and a text with its text style; types and materials by the type pack rules; new GlobalIds; one undo step.
/// </summary>
public sealed class ClipTests
{
    static Fixture F(params ILapinModule[] modules) => new(modules.Length == 0 ? [new ArchitectureModule(), new DraftingModule()] : modules);

    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    static string Copy(Fixture f, params string[] ids) => (string)f.Session.Query("clip.copy", new JsonObject { ["ids"] = Ids(ids) })!["text"]!;

    static JsonObject Paste(Fixture f, string text, JsonObject? more = null)
    {
        var a = new JsonObject { ["text"] = text };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (JsonObject)f.Run("clip.paste", a)!;
    }

    static List<Entity> Of(Fixture f, string cls) => f.Model.OfClass(cls).ToList();

    /// <summary>A room of four walls of one type, with a door and a window, a slab under it and the room in it; the walls, the slab and the room.</summary>
    static (string[] Walls, string Door, string Window, string Slab, string Room, string Type) House(Fixture f)
    {
        var type = f.Type("Brick 25", ("Plaster", 0.02, false), ("Brick", 0.25, true));
        string[] walls = [f.Wall(0, 0, 6, 0, type), f.Wall(6, 0, 6, 4, type), f.Wall(6, 4, 0, 4, type), f.Wall(0, 4, 0, 0, type)];
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[0], ["along"] = 1.5 })!["id"]!;
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[1], ["along"] = 2 })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)) })!["id"]!;
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2 })!["id"]!;
        return (walls, door, window, slab, room, type);
    }

    [Fact]
    public void Walls_with_a_door_and_a_window_a_slab_and_a_room_go_into_another_project_with_their_type_and_materials()
    {
        var from = F();
        var (walls, door, window, slab, room, _) = House(from);
        var text = Copy(from, [.. walls, slab, room]);
        // A clip: one JSON line, its header saying what it is.
        Assert.StartsWith("{\"format\":\"lapin-clip\",\"version\":1", text);
        Assert.True(Clips.IsClip(text));
        Assert.DoesNotContain('\n', text);
        Assert.False(Clips.IsClip("Living room"));

        var to = F();
        var before = to.Model.Entities.Count();
        var r = Paste(to, text);
        Assert.Empty(r["leftOut"]!.AsArray());
        var pasted = Of(to, IfcClass.Wall);
        Assert.Equal(4, pasted.Count);
        // New GlobalIds, on the target's storey (its ground floor has the same name), with the type and its layers.
        Assert.All(pasted, w => Assert.True(GlobalId.IsValid(w.Id) && !walls.Contains(w.Id)));
        Assert.All(pasted, w => Assert.Equal(to.Storey, Spatial.StoreyOf(to.Model, w.Id)!.Id));
        var type = Assert.Single(to.Model.OfClass(IfcClass.WallType), t => t.Name == "Brick 25");
        Assert.All(pasted, w => Assert.Equal(type.Id, to.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!.Id));
        Assert.Equal(["Plaster", "Brick"], LayerSets.LayersOf(to.Model, type.Id).Select(l => to.Model.Get(l.Material)!.Name));
        // Each wall with its own layer usage, not the original's.
        Assert.All(pasted, w => Assert.NotNull(Walls.UsageOf(to.Model, w.Id)));
        Assert.Equal(4, pasted.Select(w => Walls.UsageOf(to.Model, w.Id)!.Id).Distinct().Count());
        // The door and the window in their walls; the walls joined at their corners as before.
        var d = Assert.Single(Of(to, IfcClass.Door));
        var win = Assert.Single(Of(to, IfcClass.Window));
        Assert.Contains(StoreyMove.Host(to.Model, d)!.Id, pasted.Select(w => w.Id));
        Assert.Contains(StoreyMove.Host(to.Model, win)!.Id, pasted.Select(w => w.Id));
        Assert.Equal(from.Model.Relations.Count(x => x.Class == Joins.Class), to.Model.Relations.Count(x => x.Class == Joins.Class));
        // The slab and the room, where they were (pasted in place).
        var s = Assert.Single(Of(to, IfcClass.Slab));
        Assert.Equal(from.Bounds(slab).Min.X, to.Bounds(s.Id).Min.X, 6);
        Assert.Single(Of(to, IfcClass.Space));
        Assert.Equal(from.Bounds(walls[0]).Max.Y, to.Bounds(pasted[0].Id).Max.Y, 6);
        // One undo step takes it all away.
        to.Session.Undo();
        Assert.Equal(before, to.Model.Entities.Count());
        Assert.Empty(Of(to, IfcClass.Wall));
        Assert.DoesNotContain(to.Model.OfClass(IfcClass.WallType), t => t.Name == "Brick 25");
    }

    [Fact]
    public void A_paste_at_a_point_moves_the_clip_s_base_there()
    {
        var from = F();
        var w = from.Wall(2, 3, 7, 3);
        var clip = JsonNode.Parse(Copy(from, w))!.AsObject();
        // The base is the clip's lowest corner in plan (the wall's body: its axis less half its thickness).
        var bx = (double)clip["base"]![0]!;
        var by = (double)clip["base"]![1]!;
        Assert.Equal(from.Bounds(w).Min.X, bx, 6);
        Assert.Equal(from.Bounds(w).Min.Y, by, 6);
        var to = F();
        var r = Paste(to, clip.ToJsonString(), new JsonObject { ["at"] = new JsonArray(10, 20) });
        var id = (string)r["ids"]![0]!;
        Assert.Equal(10, to.Bounds(id).Min.X, 6);
        Assert.Equal(20, to.Bounds(id).Min.Y, 6);
    }

    [Fact]
    public void An_identical_type_is_reused_one_that_differs_comes_in_as_name_2_and_a_material_of_the_same_name_is_the_project_s()
    {
        var from = F();
        var type = from.Type("Brick 25", ("Plaster", 0.02, false), ("Brick", 0.25, true));
        var w = from.Wall(0, 0, 5, 0, type);
        var text = Copy(from, w);

        var same = F();
        var own = same.Type("Brick 25", ("Plaster", 0.02, false), ("Brick", 0.25, true));
        var bricks = same.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Brick");
        Paste(same, text);
        Assert.Equal(own, same.Model.RelatingOf(Of(same, IfcClass.Wall).Single().Id, IfcClass.RelDefinesByType)!.Id);
        Assert.Single(same.Model.OfClass(IfcClass.WallType), t => t.Name.StartsWith("Brick 25"));
        Assert.Equal(bricks, same.Model.OfClass(IfcClass.Material).Count(m => m.Name == "Brick"));

        var other = F();
        other.Type("Brick 25", ("Brick", 0.30, true));
        Paste(other, text);
        var pastedType = other.Model.RelatingOf(Of(other, IfcClass.Wall).Single().Id, IfcClass.RelDefinesByType)!;
        Assert.Equal("Brick 25 (2)", pastedType.Name);
    }

    [Fact]
    public void A_text_with_its_text_style_comes_onto_the_target_s_plan_and_brings_its_style()
    {
        var from = F();
        var styleId = (string)from.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["name"] = "Title", ["height"] = 5, ["bold"] = true } })!["id"]!;
        var text = (string)from.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + from.Storey, ["at"] = new JsonArray(1, 2), ["text"] = "Living room", ["textStyle"] = styleId })!["id"]!;
        var clip = Copy(from, text);

        var to = F();
        Paste(to, clip);
        var t = Assert.Single(to.Model.OfClass(IfcClass.Annotation), x => x.PredefinedType == "TEXT");
        Assert.Equal("plan:" + to.Storey, t.Str("viewId"));
        Assert.NotEqual(text, t.Id);
        var book = (JsonObject)to.Session.Query("standards.get", [])!;
        var style = Assert.Single(book["textStyles"]!.AsArray().OfType<JsonObject>(), s => (string)s["name"]! == "Title");
        Assert.Equal((string)style["id"]!, t.Str("textStyle"));
        Assert.Equal(5, (double)style["height"]!);
        // Pasted again, the project's style of that name is used, not a second one.
        Paste(to, clip);
        book = (JsonObject)to.Session.Query("standards.get", [])!;
        Assert.Single(book["textStyles"]!.AsArray().OfType<JsonObject>(), s => (string)s["name"]! == "Title");
        Assert.All(to.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TEXT"), x => Assert.Equal((string)style["id"]!, x.Str("textStyle")));
    }

    [Fact]
    public void Onto_the_storey_of_the_same_name_from_another_project_onto_the_active_one_within_the_same_project()
    {
        var from = F();
        var first = (string)from.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var w = (string)from.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var text = Copy(from, w);

        // Another project with a first floor at another level: the wall goes onto it, at the same height over it.
        var to = F();
        var theirs = (string)to.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.5, ["height"] = 3.0 })!["id"]!;
        var id = (string)Paste(to, text, new JsonObject { ["storeyId"] = to.Storey })["ids"]![0]!;
        Assert.Equal(theirs, Spatial.StoreyOf(to.Model, id)!.Id);
        Assert.Equal(3.5, to.Bounds(id).Min.Z, 6);
        // Asked for the active storey, there.
        id = (string)Paste(to, text, new JsonObject { ["storeyId"] = to.Storey, ["storeys"] = "active" })["ids"]![0]!;
        Assert.Equal(to.Storey, Spatial.StoreyOf(to.Model, id)!.Id);
        // A project with no storey of that name: the active one.
        var plain = F();
        id = (string)Paste(plain, text)["ids"]![0]!;
        Assert.Equal(plain.Storey, Spatial.StoreyOf(plain.Model, id)!.Id);
        // Within the same project, onto the active storey (the ground floor here), beside the original.
        id = (string)Paste(from, text, new JsonObject { ["storeyId"] = from.Storey })["ids"]![0]!;
        Assert.Equal(from.Storey, Spatial.StoreyOf(from.Model, id)!.Id);
        Assert.NotEqual(w, id);
        Assert.NotNull(from.Model.Get(w));
    }

    [Fact]
    public void What_the_target_edition_has_no_module_for_is_left_out_and_named()
    {
        var from = F();
        var w = from.Wall(0, 0, 4, 0);
        var note = (string)from.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + from.Storey, ["at"] = new JsonArray(1, 1), ["text"] = "Note" })!["id"]!;
        var text = Copy(from, w, note);

        var drafting = F(new DraftingModule());
        var r = Paste(drafting, text);
        Assert.Single(drafting.Model.OfClass(IfcClass.Annotation), x => x.PredefinedType == "TEXT");
        Assert.Empty(Of(drafting, IfcClass.Wall));
        var left = Assert.Single(r["leftOut"]!.AsArray());
        Assert.Equal(IfcClass.Wall, (string?)left!["class"]);
        // Nothing left to paste: refused, with what was left out.
        var walls = Copy(from, w);
        var e = Assert.Throws<CommandException>(() => Paste(drafting, walls));
        Assert.Contains(IfcClass.Wall, e.Message);
    }

    [Fact]
    public void A_door_alone_is_copied_with_its_wall_and_a_bad_clip_is_refused()
    {
        var f = F();
        var w = f.Wall(0, 0, 5, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["along"] = 1.5 })!["id"]!;
        Assert.Throws<CommandException>(() => Copy(f, door));
        Assert.Throws<CommandException>(() => Copy(f));
        Assert.Throws<CommandException>(() => Paste(f, "hello"));
        Assert.Throws<CommandException>(() => Paste(f, "{\"format\":\"lapin-type-pack\",\"version\":1}"));
        Assert.Throws<CommandException>(() => Paste(f, "{\"format\":\"lapin-clip\",\"version\":99,\"entities\":[]}"));
    }

    /// <summary>
    /// Forum topic 619: a level's drafted details copied and pasted into a drafting view (to keep them as reusable details) land
    /// on the drafting view, at the place clicked, not back on the level's plan; the storey sent with them may be stale.
    /// </summary>
    [Fact]
    public void Drafted_shapes_copied_from_a_plan_paste_onto_the_active_drafting_view()
    {
        var f = F();
        var line = (string)((JsonArray)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = "plan:" + f.Storey, ["shape"] = new JsonObject { ["type"] = "polyline", ["closed"] = true, ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(1.2, 0), new JsonArray(1.2, 1.2), new JsonArray(0, 1.2)) },
        })!["ids"]!)[0]!;
        var note = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["at"] = new JsonArray(1, 1), ["text"] = "Footing F1" })!["id"]!;
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Foundation details" })!["id"]!;
        var text = Copy(f, line, note);

        var r = Paste(f, text, new JsonObject { ["viewId"] = detail, ["storeyId"] = f.Storey, ["at"] = new JsonArray(10, 20) });
        var made = r["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
        Assert.Equal(2, made.Count);
        Assert.All(made, e => Assert.Equal(detail, e.Str("viewId")));
        // The originals stay where they were, on the level's plan.
        Assert.Equal("plan:" + f.Storey, f.Model.Get(line)!.Str("viewId"));

        // A storey id the interface held that is no storey (a drafting view has none of its own): pasted all the same.
        var again = Paste(f, text, new JsonObject { ["viewId"] = detail, ["storeyId"] = "0TrwMbAaL1zQsJCCRM9wo5" });
        Assert.All(again["ids"]!.AsArray(), x => Assert.Equal(detail, f.Model.Get((string)x!)!.Str("viewId")));

        // Pasted onto another level's plan they go onto that level's plan as before: onto their own level's plan.
        var back = Paste(f, text, new JsonObject { ["viewId"] = "plan:" + f.Storey, ["storeyId"] = f.Storey });
        Assert.All(back["ids"]!.AsArray(), x => Assert.Equal("plan:" + f.Storey, f.Model.Get((string)x!)!.Str("viewId")));
    }

    /// <summary>
    /// Forum topic 619 (posts 5–6): the rest of a level's 2D drawing (a hatch bound to its outline, a free dimension, a symbol)
    /// copied from the plan pastes onto a drafting view, the hatch still bound to the pasted outline.
    /// </summary>
    [Fact]
    public void A_plans_hatch_dimension_and_symbol_paste_onto_a_drafting_view()
    {
        var f = F();
        var plan = "plan:" + f.Storey;
        var outline = (string)((JsonArray)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "polyline", ["closed"] = true, ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(2, 0), new JsonArray(2, 1), new JsonArray(0, 1)) },
        })!["ids"]!)[0]!;
        var hatch = (string)f.Run("drafting.hatch", new JsonObject { ["viewId"] = plan, ["at"] = new JsonArray(1, 0.5), ["pattern"] = "LINES45" })!["id"]!;
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = new JsonArray(0, -0.5), ["b"] = new JsonArray(2, -0.5), ["at"] = new JsonArray(1, -1) })!["id"]!;
        var arrow = (string)f.Run("drafting.placeSymbol", new JsonObject { ["viewId"] = plan, ["symbolId"] = BuiltinSymbols.Prefix + "north-arrow", ["at"] = new JsonArray(3, 3) })!["id"]!;
        var detail = (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Foundation details" })!["id"]!;

        var r = Paste(f, Copy(f, outline, hatch, dim, arrow), new JsonObject { ["viewId"] = detail, ["at"] = new JsonArray(10, 20) });
        var made = r["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
        Assert.Equal(4, made.Count);
        Assert.All(made, e => Assert.Equal(detail, e.Str("viewId")));
        var pastedHatch = made.Single(e => e.Attrs["hatch"] is JsonObject);
        var pastedOutline = made.Single(e => e.Attrs["hatch"] is null && e.Str("symbolId") == null && e.Attrs["shape"] is JsonObject);
        Assert.Contains(pastedOutline.Id, Lapin.Drafting.Cad.Drafts.BoundIds((JsonObject)pastedHatch.Attrs["hatch"]!));
        // The originals stay on the level's plan.
        Assert.All(new[] { outline, hatch, dim, arrow }, x => Assert.Equal(plan, f.Model.Get(x)!.Str("viewId")));
    }
}
