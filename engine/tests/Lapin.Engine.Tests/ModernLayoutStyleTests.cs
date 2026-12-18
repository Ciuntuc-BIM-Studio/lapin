using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Architecture.SpaceLayout;
using Lapin.Architecture.Stairs;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The built-in <c>Modern</c> layout style (docs/plan-shell-volume.md §2.5, decision 3812) and the rule options it needs, each an
/// extension with the build's output unchanged without it: a flat roof's parapet, the railings' look, glazed double heights, the
/// function's default doors among stated items, a list of façades for glazing, the style's own door and window types.
/// </summary>
public class ModernLayoutStyleTests
{
    /// <summary>As SpaceLayoutRulesTests.House: a kitchen open to the living room west, a WC, hall and stair east; upstairs a bedroom, a bath and a terrace over the living room.</summary>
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

    /// <summary>The same house with a double height over the living room instead of the terrace.</summary>
    static readonly string Void = House.Replace("deck    = outdoor terrace", "dh      = room Void \"Double height\"").Replace("[bed1, deck]", "[bed1, dh]");

    static JsonObject Build(Fixture f, string text, JsonObject? rules = null) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = rules?.DeepClone() ?? new JsonObject() })!.AsObject();

    static Entity Room(Fixture f, string name) => f.Model.OfClass(IfcClass.Space).First(r => r.Name == name);

    static List<(JsonObject Item, Entity? Fill)> Items(Fixture f, Entity room) =>
        [.. ((f.Model.Get(room.Id)!.Attrs[RoomOpenings.Key] as JsonObject)?["items"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(i => (i, (string?)i["fill"] is { } id ? f.Model.Get(id) : null))];

    static string TypeName(Fixture f, Entity e) => f.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType)!.Name;
    /// <summary>The model's storey a layout storey (P, E) was built on.</summary>
    static Entity Storey(Fixture f, string label) => Spatial.Storeys(f.Model).Where(s => s.Num("elevation") >= -1e-6).OrderBy(s => s.Num("elevation")).ElementAt(label == "P" ? 0 : 1);
    static List<Entity> WallsOn(Fixture f, string label) =>
        [.. f.Model.OfClass(IfcClass.Wall).Where(w => w.Attrs[LayoutBuild.Key] != null && Spatial.StoreyOf(f.Model, w.Id)?.Id == Storey(f, label).Id && w.Str(OutdoorSpaces.OfKey) == null)];

    [Fact]
    public void Modern_is_offered_beside_the_project_s_styles_and_a_project_copy_of_the_same_name_wins()
    {
        var f = new Fixture(new ArchitectureModule());
        JsonArray Styles() => f.Session.Query("architecture.layoutStyles", new JsonObject())!["styles"]!.AsArray();
        // Traditional and Brick are offered beside it (decision 3849).
        Assert.Equal(["Modern", "Traditional", "Brick"], Styles().Select(x => (string)x!["name"]!));
        var modern = Styles().Single(x => (string?)x!["name"] == "Modern");
        Assert.Equal("Modern", (string)modern!["name"]!);
        Assert.True((bool)modern["builtIn"]!);
        Assert.Equal("flat", (string)modern["rules"]!["roof"]!["kind"]!);
        Assert.Throws<CommandException>(() => f.Run("architecture.deleteLayoutStyle", new JsonObject { ["id"] = (string)modern["id"]! }));
        // Saved from the built-in one (its id): the project's own copy, which replaces it in the list and in builds.
        var copy = (string)f.Run("architecture.saveLayoutStyle", new JsonObject
        {
            ["id"] = (string)modern["id"]!, ["name"] = "Modern", ["rules"] = new JsonObject { ["roof"] = new JsonObject { ["kind"] = "gable" } },
        })!["id"]!;
        var mine = Styles().Single(x => (string?)x!["name"] == "Modern");
        Assert.Equal(copy, (string)mine!["id"]!);
        Assert.Null(mine["builtIn"]);
        Assert.Equal("gable", (string)LayoutStyles.Resolve(f.Model, new JsonObject { ["style"] = "modern" }, LayoutText.Parse(House))["roof"]!["kind"]!);
        f.Run("architecture.deleteLayoutStyle", new JsonObject { ["id"] = copy });
        Assert.Equal("flat", (string)LayoutStyles.Resolve(f.Model, new JsonObject { ["style"] = "Modern" }, LayoutText.Parse(House))["roof"]!["kind"]!);
    }

    [Fact]
    public void Built_in_the_Modern_style_a_house_takes_a_parapet_rendered_walls_large_glazing_glass_railings_and_a_canopy()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, House, new JsonObject { ["style"] = "Modern", ["entrance"] = "E" });
        // The walls: rendered thermal blocks, the render outside.
        var shell = WallsOn(f, "P").First(w => w.Bool(StructuralUsage.Key) && TypeName(f, w).StartsWith("Rendered", StringComparison.Ordinal));
        Assert.Equal("Rendered thermal block 415", TypeName(f, shell));
        // A flat roof, and the top storey's shell walls 0.60 m past its top: the parapet.
        var roof = Assert.Single(f.Model.OfClass(IfcClass.Roof));
        Assert.Equal("flat", roof.Str("shape"));
        var solved = Roof.Resolve(roof, f.Model)!;
        var top = solved.BaseZ + solved.Thickness;
        var upper = WallsOn(f, "E").Where(w => TypeName(f, w) == "Rendered thermal block 415").ToList();
        Assert.NotEmpty(upper);
        Assert.All(upper, w => Assert.Equal(top + 0.6, WallTop.Base(f.Model, w) + Walls.HeightOf(f.Model, w), 4));
        // The ground storey's walls keep the storey's height.
        Assert.All(WallsOn(f, "P"), w => Assert.Equal(Storey(f, "P").Num("height", 3), Walls.HeightOf(f.Model, w), 6));
        // The living room: floor-to-ceiling sliding windows on the first façade of the list it has (west; it has no south side),
        // its doors as the defaults give them.
        var living = Items(f, Room(f, "Living room"));
        var windows = living.Where(i => (string?)i.Item["kind"] == "window").ToList();
        Assert.NotEmpty(windows);
        Assert.All(windows, w => Assert.Equal(ModernStyle.PanoramicTypeName, TypeName(f, w.Fill!)));
        Assert.All(windows, w => Assert.InRange((double)w.Item["at"]![0]!, -0.5, 0.5));
        // The bedroom's tall windows, the bath's strip, the entrance door with its canopy.
        Assert.All(Items(f, Room(f, "Bedroom 1")).Where(i => (string?)i.Item["kind"] == "window"), w => Assert.Equal(ModernStyle.TallTypeName, TypeName(f, w.Fill!)));
        var entrance = Items(f, Room(f, "Hall")).Single(i => (string?)i.Item["key"] == "entrance").Fill!;
        Assert.Equal(ModernStyle.EntranceTypeName, TypeName(f, entrance));
        Assert.True(JoinerySpec.From(f.Model.RelatingOf(entrance.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!.Details!.Canopy!.On);
        // The terrace: glass railings, the rules' look on the space for when its settings change.
        var deck = f.Model.OfClass(IfcClass.Space).Single(x => x.PredefinedType == "EXTERNAL");
        Assert.Equal("railing", deck.Str(OutdoorSpaces.EdgeKey));
        var rails = f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id && e.Class == Railings.Class).ToList();
        Assert.NotEmpty(rails);
        Assert.All(rails, x => { Assert.Equal("glass", x.Str("style")); Assert.Equal(3, x.Num("postSpacing"), 9); });
        f.Run("element.update", new JsonObject { ["id"] = deck.Id, ["attrs"] = new JsonObject { [OutdoorSpaces.EdgeHeightKey] = 1.1 } });
        Assert.All(f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id && e.Class == Railings.Class), x => Assert.Equal("glass", x.Str("style")));
        Assert.DoesNotContain((r["warnings"] as JsonArray)!, w => ((string?)w)!.Contains("does not fit", StringComparison.Ordinal));
        // Built again: the same elements.
        var ids = f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList();
        Build(f, House, new JsonObject { ["style"] = "Modern", ["entrance"] = "E" });
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList());
    }

    [Fact]
    public void A_double_height_s_facade_is_glass_when_the_rules_glaze_it_a_wall_over_it_carrying_the_parapet()
    {
        var f = new Fixture(new ArchitectureModule());
        var rules = new JsonObject { ["doubleHeights"] = new JsonObject { ["facade"] = "glazed" }, ["roof"] = new JsonObject { ["kind"] = "flat", ["parapet"] = 0.6 } };
        var r = Build(f, Void, rules);
        // West (x = 0, from 3.60 to 7.80) and north (y = 7.80, from 0 to 4.20) of the double height: glass.
        var glass = f.Model.OfClass("IfcCurtainWall").ToList();
        Assert.Equal(2, glass.Count);
        Assert.Equal(2, (int)r["counts"]!["curtainWalls"]!);
        // The bedroom's stretch of the west façade is a wall still, and over the glass a wall stands from the storey's top.
        var west = WallsOn(f, "E").Where(w => Math.Abs(Walls.Start(w).X) < 1e-6 && Math.Abs(Walls.End(w).X) < 1e-6).ToList();
        Assert.Contains(west, w => w.Num("baseOffset") < 1e-6 && Math.Max(Walls.Start(w).Y, Walls.End(w).Y) <= 3.6 + 1e-6);
        Assert.Contains(west, w => w.Num("baseOffset") > 2.9);
        // Built again: the same ids; without the rule, walls as before.
        var ids = f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList();
        Build(f, Void, rules);
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).Order().ToList());
        Build(f, Void);
        Assert.Empty(f.Model.OfClass("IfcCurtainWall"));
    }

    [Fact]
    public void Without_the_new_options_the_build_is_as_before()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, Void, new JsonObject { ["roof"] = new JsonObject { ["kind"] = "flat" } });
        // A flat roof with no parapet leaves the walls at the storey's height; no glass; the void's railings as the tool makes them.
        Assert.All(WallsOn(f, "E"), w => Assert.Equal(Storey(f, "E").Num("height", 3), Walls.HeightOf(f.Model, w), 6));
        Assert.Empty(f.Model.OfClass("IfcCurtainWall"));
        var f2 = new Fixture(new ArchitectureModule());
        Build(f2, House, new JsonObject { ["outdoor"] = new JsonObject { ["terrace"] = new JsonObject { ["edge"] = "railing" } } });
        var deck = f2.Model.OfClass(IfcClass.Space).Single(x => x.PredefinedType == "EXTERNAL");
        Assert.Null(deck.Attrs[OutdoorSpaces.RailingKey]);
        Assert.All(f2.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id && e.Class == Railings.Class), x => Assert.Equal("bar", x.Str("style")));
        // {defaults: "doors"} gives the function's own doors: the same as the defaults' with its windows changed.
        var plain = new Fixture(new ArchitectureModule());
        Build(plain, House, new JsonObject { ["entrance"] = "E" });
        var stated = new Fixture(new ArchitectureModule());
        Build(stated, House, new JsonObject
        {
            ["entrance"] = "E",
            ["openings"] = new JsonObject
            {
                ["circulation"] = new JsonArray(new JsonObject { ["defaults"] = "doors" }),
                ["bedroom"] = new JsonArray(new JsonObject { ["defaults"] = true }),
            },
        });
        string[] Keys(Fixture x, string room, string kind) => [.. Items(x, Room(x, room)).Where(i => (string?)i.Item["kind"] == kind).Select(i => (string)i.Item["key"]!).Order()];
        Assert.Equal(Keys(plain, "Hall", "door"), Keys(stated, "Hall", "door"));
        Assert.Contains("entrance", Keys(stated, "Hall", "door"));
        Assert.Equal(Keys(plain, "Bedroom 1", "window"), Keys(stated, "Bedroom 1", "window"));
        Assert.Equal(Keys(plain, "Bedroom 1", "door"), Keys(stated, "Bedroom 1", "door"));
    }
}
