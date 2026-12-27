using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 634 (Edem, decision 4664): rooms tagged in a section as on plans. Tag by category offers Rooms in a section; each room
/// the section's plane cuts gets the room tag type's tag (name, number, area) without a leader, in the middle of its cut; a room
/// tagged there already is left alone; a plan does not offer it (its rooms have their stamps).
/// </summary>
public sealed class RoomSectionTagTests
{
    [Fact]
    public void Tag_by_category_tags_the_rooms_a_section_cuts_in_the_middle_of_their_cut()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var type = f.Type("Brick 25", ("Brick", 0.25, true));
        foreach (var (x1, y1, x2, y2) in new[] { (0.0, 0.0, 10.0, 0.0), (10, 0, 10, 6), (10, 6, 0, 6), (0, 6, 0, 0), (6, 0, 6, 6) }) f.Wall(x1, y1, x2, y2, type);
        var living = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 3, ["name"] = "Living" })!["id"]!;
        var bed = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 8, ["y"] = 3, ["name"] = "Bedroom" })!["id"]!;
        // Across the living room only, along x = 3.
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 8), ["name"] = "A-A" })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

        string[] Cats(string view) => [.. f.Session.Query("view.tagCategories", new JsonObject { ["viewId"] = view })!.AsArray().Select(c => (string)c!["id"]!)];
        Assert.Contains("rooms", Cats(section));
        Assert.DoesNotContain("rooms", Cats(plan));

        var r = f.Run("view.tagByCategory", new JsonObject { ["viewId"] = section, ["categories"] = new JsonArray("rooms") })!;
        Assert.Equal(1, (int)r["tagged"]!);
        // One step.
        f.Session.Undo();
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Annotation), a => a.PredefinedType == "TAG");
        f.Session.Redo();
        var tag = Assert.Single(f.Model.OfClass(IfcClass.Annotation), a => a.PredefinedType == "TAG" && a.Str("viewId") == section);
        Assert.Equal(living, tag.Str("element"));
        Assert.False(tag.Bool("leader"));
        Assert.Equal("room", tag.Str("tagType"));
        // In the middle of its cut: across the room's inside (0.125 … 5.875 from the walls' inner faces, the section's own axis), at half its height.
        var at = Args.PointOf(tag.Attrs["at"]);
        var g = f.Session.Geometry(living)!.Parts.Single();
        var b = Lapin.Geometry.Measure.Bounds(g.Solid)!.Value;
        Assert.Equal((b.Min.Z + b.Max.Z) / 2, at.Y, 6);
        var drawn = Views.Render(f.Session.Reader, Views.Find(f.Model, section)!);
        var lo = drawn.Frame!.Map(new Lapin.Geometry.Vec3(3, b.Min.Y, 0)).X;
        var hi = drawn.Frame.Map(new Lapin.Geometry.Vec3(3, b.Max.Y, 0)).X;
        Assert.Equal((lo + hi) / 2, at.X, 6);
        // It reads the room: its name among its lines.
        Assert.Contains("Living", Tags.LinesOf(f.Model, tag, f.Model.Get(living), Lapin.Drawing.Standards.TagTypeOf(DraftingResources.Book(f.Model), "room"), "mm"));
        // Again: nothing new; the bedroom is not cut.
        Assert.Equal(0, (int)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = section, ["categories"] = new JsonArray("rooms") })!["tagged"]!);
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Annotation), a => a.Str("element") == bed);
    }
}
