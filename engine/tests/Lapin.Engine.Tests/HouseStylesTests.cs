using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Model;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The built-in <c>Traditional</c> and <c>Brick</c> layout styles and the frames' colour rule (docs/plan-shell-simple.md item 7,
/// decision 3849): offered beside Modern with the colour their frames build (the cards' field); built, their shell walls, roof and
/// window frames as stated, inside doors and everything else Lapin's defaults; without <c>frame</c> the types are as before.
/// </summary>
public class HouseStylesTests
{
    const string House = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation 6 "Hall"
        stair   = stair
        wc      = room WC 3
        bed1    = room Bedroom 14 "Bedroom 1"
        bath    = room Bath 5
        deck    = outdoor terrace

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        P edge kitchen|living: open
        E: x@B [ y@2 [bed1, deck], y@2.40,4.80 [bath, hall, stair] ]
        """;

    static JsonObject Build(Fixture f, JsonObject rules) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = House, ["rules"] = rules.DeepClone() })!.AsObject();

    static string TypeName(Fixture f, Entity e) => f.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType)!.Name;

    [Fact]
    public void Traditional_and_Brick_are_offered_with_the_colour_their_frames_build()
    {
        var f = new Fixture(new ArchitectureModule());
        JsonArray Styles() => f.Session.Query("architecture.layoutStyles", new JsonObject())!["styles"]!.AsArray();
        var by = Styles().ToDictionary(x => (string)x!["name"]!, x => x!.AsObject());
        Assert.Equal(HouseStyles.TraditionalFrame, (string)by["Traditional"]["frame"]!);
        Assert.Equal(HouseStyles.BrickFrame, (string)by["Brick"]["frame"]!);
        Assert.Equal(ModernStyle.Frame, (string)by["Modern"]["frame"]!);
        Assert.Equal("gable", (string)by["Traditional"]["rules"]!["roof"]!["kind"]!);
        Assert.Equal("hipped", (string)by["Brick"]["rules"]!["roof"]!["kind"]!);
        // A project's style says its own frame, else Lapin's default; a copy of a built-in one keeps the built-in one's.
        f.Run("architecture.saveLayoutStyle", new JsonObject { ["name"] = "Mine", ["rules"] = new JsonObject { ["types"] = new JsonObject { ["shell"] = 0.4 } } });
        f.Run("architecture.saveLayoutStyle", new JsonObject { ["id"] = "builtin:modern", ["name"] = "Modern", ["rules"] = new JsonObject { ["roof"] = "hipped" } });
        by = Styles().ToDictionary(x => (string)x!["name"]!, x => x!.AsObject());
        Assert.Equal(LayoutStyles.DefaultFrame, (string)by["Mine"]["frame"]!);
        Assert.Equal(ModernStyle.Frame, (string)by["Modern"]["frame"]!);
    }

    [Fact]
    public void Built_Traditional_takes_its_walls_its_gable_roof_and_white_frames_inside_doors_kept()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, new JsonObject { ["style"] = "Traditional" });
        var walls = f.Model.OfClass(IfcClass.Wall).Where(w => w.Attrs[LayoutBuild.Key] != null).ToList();
        Assert.Contains(walls, w => TypeName(f, w) == "Rendered clay block 435");
        var roof = Assert.Single(f.Model.OfClass(IfcClass.Roof));
        Assert.Equal("gable", roof.Str("shape"));
        Assert.Equal(40, roof.Num("pitch"), 6);
        var windows = f.Model.OfClass(IfcClass.Window).Where(w => w.Attrs[LayoutBuild.Key] != null).ToList();
        Assert.NotEmpty(windows);
        Assert.All(windows, w =>
        {
            var type = f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!;
            Assert.EndsWith(" · " + HouseStyles.TraditionalFrame, type.Name);
            Assert.Equal(HouseStyles.TraditionalFrame, JoinerySpec.From(type.Attrs["spec"])!.Colors.Frame);
        });
        // Inside doors keep Lapin's.
        var doors = f.Model.OfClass(IfcClass.Door).Where(d => d.Attrs[LayoutBuild.Key] != null).Select(d => f.Model.RelatingOf(d.Id, IfcClass.RelDefinesByType)!).ToList();
        Assert.Contains(doors, t => !JoinerySpec.From(t.Attrs["spec"])!.IsExternal && !t.Name.Contains(" · ", StringComparison.Ordinal));
        // Built again: the same elements, no type made twice.
        var ids = f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList();
        var types = f.Model.OfClass(IfcClass.WindowType).Count();
        Build(f, new JsonObject { ["style"] = "Traditional" });
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList());
        Assert.Equal(types, f.Model.OfClass(IfcClass.WindowType).Count());
    }

    [Fact]
    public void Built_Brick_takes_facing_brick_a_hipped_roof_and_brown_frames_and_without_frame_the_types_are_as_before()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, new JsonObject { ["style"] = "Brick" });
        Assert.Contains(f.Model.OfClass(IfcClass.Wall), w => w.Attrs[LayoutBuild.Key] != null && TypeName(f, w) == "Facing brick wall 460");
        Assert.Equal("hip", Assert.Single(f.Model.OfClass(IfcClass.Roof)).Str("shape"));
        Assert.All(f.Model.OfClass(IfcClass.Window).Where(w => w.Attrs[LayoutBuild.Key] != null),
            w => Assert.Equal(HouseStyles.BrickFrame, JoinerySpec.From(f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!.Colors.Frame));
        var g = new Fixture(new ArchitectureModule());
        Build(g, new JsonObject());
        Assert.DoesNotContain(g.Model.OfClass(IfcClass.WindowType), t => t.Name.Contains(" · ", StringComparison.Ordinal));
    }
}
