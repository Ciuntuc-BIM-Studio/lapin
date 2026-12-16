using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Billboards (in-app idea #312, decision 3727; docs/plan-visualisation.md §2.1): a picture kind that faces the camera in 3D,
/// about the upright or every way. In plan a circle as wide as the picture, face on in elevations from every side; a kind
/// without it stays the card it was.
/// </summary>
public sealed class BillboardTests
{
    const string OnePixel = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    static Fixture Project()
    {
        var f = new Fixture(new ArchitectureModule(), new CivilModule());
        f.Session.New();
        return f;
    }

    static string Ground(Fixture f) => Spatial.Storeys(f.Model).Single(s => s.Name == "Ground floor").Id;

    static string Kind(Fixture f, JsonObject a)
    {
        a["data"] = OnePixel; a["mime"] = "image/png";
        return (string)f.Run("civil.addEntourageKind", a)!["id"]!;
    }

    static string Figure(Fixture f, string kind, double rotation = 30) =>
        (string)f.Run("civil.addEntourage", new JsonObject { ["storeyId"] = Ground(f), ["kind"] = kind, ["x"] = 4, ["y"] = 2, ["rotation"] = rotation })!["id"]!;

    [Fact]
    public void A_billboard_kind_keeps_how_it_faces_and_a_tree_may_be_tall()
    {
        var f = Project();
        var tree = Kind(f, new JsonObject { ["name"] = "Birch", ["height"] = 14, ["width"] = 6, ["category"] = "plant", ["face"] = "upright" });
        var k = Entourage.Picture(f.Model.Get(tree)!);
        Assert.Equal("upright", k.Face);
        Assert.True(k.Billboard);
        Assert.Equal("plant", k.Category);
        Assert.Equal(14, k.Height);
        var plain = Kind(f, new JsonObject { ["name"] = "Sign" });
        Assert.False(Entourage.Picture(f.Model.Get(plain)!).Billboard);
        Assert.Null(f.Model.Get(plain)!.Attrs["face"]);
        Assert.Throws<CommandException>(() => Kind(f, new JsonObject { ["face"] = "sideways" }));
        // Turned the other way afterwards, as any type field.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(tree), ["attrs"] = new JsonObject { ["face"] = "camera" } });
        Assert.Equal("camera", Entourage.Picture(f.Model.Get(tree)!).Face);
    }

    [Fact]
    public void A_billboard_is_a_circle_in_plan_and_face_on_from_every_side()
    {
        var f = Project();
        var kind = Kind(f, new JsonObject { ["height"] = 1.8, ["width"] = 0.8, ["face"] = "upright" });
        var g = Entourage.Geometry(f.Model.Get(Figure(f, kind))!, f.Model)!;
        var symbol = Assert.Single(g.Plan!, p => p.In(Entourage2d.Outline));
        Assert.True(symbol.Closed);
        Assert.Equal(24, symbol.Points.Count);
        Assert.All(symbol.Points, p => Assert.Equal(0.4, Math.Sqrt((p.X - 4) * (p.X - 4) + (p.Y - 2) * (p.Y - 2)), 6));
        // Its side seen in an elevation is the picture too, not the card's edge.
        var s = g.Silhouettes!.First();
        Assert.Equal(0.8, s.Front!.SelectMany(x => x.Points).Max(p => p.X) * 2, 6);
        Assert.Equal(0.8, s.Side.SelectMany(x => x.Points).Max(p => p.X) * 2, 6);
        // The model keeps the card as placed (the IFC export and quantities read it).
        Assert.Single(g.Parts);
        Assert.True(Measure.Volume(g.Parts[0].Solid) > 0);
    }

    [Fact]
    public void A_picture_kind_without_a_face_stays_a_card_edge_on_from_the_side()
    {
        var f = Project();
        var kind = Kind(f, new JsonObject { ["height"] = 1.8, ["width"] = 0.8 });
        var g = Entourage.Geometry(f.Model.Get(Figure(f, kind))!, f.Model)!;
        Assert.Equal(4, Assert.Single(g.Plan!, p => p.In(Entourage2d.Outline)).Points.Count);
        Assert.Equal(0.04, g.Silhouettes!.First().Front!.SelectMany(x => x.Points).Max(p => p.X) * 2, 6);
    }
}
