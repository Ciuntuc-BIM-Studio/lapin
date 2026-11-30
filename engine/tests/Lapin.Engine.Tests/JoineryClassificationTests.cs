using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 313 (decision 943): a door's or window's classification kept apart from its geometry (category, family, code,
/// operation mode; the fields that do not apply left out), and several plan symbols per type chosen by the view's level of
/// development without touching the elements; a type made before keeps drawing and exporting as it did.
/// </summary>
public sealed class JoineryClassificationTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-joinery-class").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule(), new StructureModule());
    static string TypeOf(Fixture f, string id) => f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
    static JoinerySpec SpecOfType(Fixture f, string type) => JoinerySpec.From(f.Model.Get(type)!.Attrs["spec"])!;

    // ── Stage 1: classification ──────────────────────────────────────────

    [Fact]
    public void A_type_without_its_own_is_classified_from_its_panels()
    {
        Assert.Equal(new JoineryClass("door", "hinged", "D-01"), JoineryTaxonomy.Derive(JoinerySpec.DefaultDoor()));
        Assert.Equal(new JoineryClass("door", "hinged", "D-02"), JoineryTaxonomy.Derive(JoinerySpecs.DoubleDoor));
        Assert.Equal("D-03", JoineryTaxonomy.Derive(JoinerySpecs.DoubleDoor with { Columns = [2, 1] }).Subtype);
        Assert.Equal(new JoineryClass("door", "sliding", "D-20"), JoineryTaxonomy.Derive(JoinerySpec.DefaultDoor() with { Panels = [new(0, 0, "door-sliding-left")] }));
        Assert.Equal(new JoineryClass("door", "folding", "D-40"), JoineryTaxonomy.Derive(JoinerySpec.DefaultDoor() with { Panels = [new(0, 0, "folding-right")] }));
        Assert.Equal(new JoineryClass("door", "specialty", "D-51"), JoineryTaxonomy.Derive(JoinerySpec.DefaultDoor() with { Panels = [new(0, 0, "roller")] }));
        // Leaves of several kinds: an assembly.
        Assert.Equal(new JoineryClass("assembly", "assembly", "D-70"), JoineryTaxonomy.Derive(JoinerySpecs.DoubleDoor with { Panels = [new(0, 0, "swing-left"), new(1, 0, "door-sliding-right")] }));
        // The default window: a tilt-and-turn sash and a side-hung one.
        Assert.Equal(new JoineryClass("window", "casement", "W-12"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow()));
        Assert.Equal(new JoineryClass("window", "fixed", "W-01"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Columns = [1], Panels = [new(0, 0, "fixed")] }));
        Assert.Equal(new JoineryClass("window", "fixed", "W-02"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Panels = [new(0, 0, "fixed"), new(1, 0, "fixed")] }));
        Assert.Equal("W-13", JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Panels = [new(0, 0, "side-left"), new(1, 0, "fixed")] }).Subtype);
        Assert.Equal(new JoineryClass("window", "awning", "W-20"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Columns = [1], Panels = [new(0, 0, "top-hung")] }));
        Assert.Equal(new JoineryClass("window", "hopper", "W-30"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Columns = [1], Panels = [new(0, 0, "bottom-hung")] }));
        Assert.Equal(new JoineryClass("window", "sliding", "W-40"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Panels = [new(0, 0, "sliding-left"), new(1, 0, "fixed")] }));
        Assert.Equal("double-hung", JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Columns = [1], Rows = [1, 1], Panels = [new(0, 0, "sliding-vertical"), new(0, 1, "fixed")] }).Family);
        Assert.Equal(new JoineryClass("window", "specialty", "W-70"), JoineryTaxonomy.Derive(JoinerySpec.DefaultWindow() with { Shape = new JoineryShape("circle") }));
        // A curtain wall's door is filed under curtain walls.
        Assert.Equal(new JoineryClass("curtain-wall", "hinged", "D-01"), JoineryTaxonomy.Derive(JoinerySpec.DefaultDoor(), curtainDoor: true));
    }

    [Fact]
    public void What_applies_follows_the_taxonomys_matrix_and_the_configurator_offers_the_familys_operations()
    {
        Assert.Equal("applicable", JoineryTaxonomy.Applies(true, "hinged", "handing"));
        Assert.Equal("na", JoineryTaxonomy.Applies(true, "sliding", "handing"));
        Assert.Equal("na", JoineryTaxonomy.Applies(true, "sliding", "swingDirection"));
        Assert.Equal("applicable", JoineryTaxonomy.Applies(true, "sliding", "operationMode"));
        Assert.Equal("conditional", JoineryTaxonomy.Applies(true, "pivot", "handing"));
        Assert.Equal("na", JoineryTaxonomy.Applies(false, "fixed", "operationMode"));
        Assert.Equal("na", JoineryTaxonomy.Applies(false, "awning", "handing"));
        Assert.Equal("applicable", JoineryTaxonomy.Applies(false, "casement", "handing"));
        // A sliding door's configurator offers its sliding leaves (and a door's sidelights and transom lights), no swinging leaf.
        var sliding = JoineryTaxonomy.OperationsOf(true, "sliding")!;
        Assert.Contains("door-sliding-left", sliding);
        Assert.Contains("fixed", sliding);
        Assert.DoesNotContain("swing-left", sliding);
        Assert.Equal(["fixed"], JoineryTaxonomy.OperationsOf(false, "fixed")!);
        Assert.Null(JoineryTaxonomy.OperationsOf(true, "assembly"));
        // The interface's catalogue says the same.
        var f = F();
        var cat = (JsonObject)f.Session.Query("architecture.joineryTaxonomy", new JsonObject())!;
        var doorSliding = cat["door"]!["families"]!.AsArray().First(x => (string?)x!["key"] == "sliding")!;
        Assert.Equal("na", (string?)doorSliding["applies"]!["handing"]);
        Assert.Contains(cat["window"]!["categories"]!.AsArray(), c => (string?)c!["key"] == "curtain-wall");
    }

    [Fact]
    public void A_classification_of_the_users_is_kept_apart_from_the_geometry_and_checked()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = TypeOf(f, door);
        var before = SpecOfType(f, type);
        var style = (JsonObject)f.Session.Query("architecture.joineryStyle", new JsonObject { ["id"] = type })!;
        Assert.False((bool)style["own"]!);
        Assert.Equal("hinged", (string?)style["classification"]!["family"]);

        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "pivot", ["subtype"] = "D-10", ["operationMode"] = "automatic" } });
        var after = SpecOfType(f, type);
        Assert.Equal(new JoineryClass("door", "pivot", "D-10", "automatic"), after.Classification);
        // The type manager's list shows it as the type's own.
        var listed = ((JsonObject)f.Session.Query("architecture.joineryStyleList", new JsonObject())!)["types"]!.AsArray().Single(x => (string?)x!["id"] == type)!;
        Assert.True((bool)listed["own"]!);
        Assert.Equal("D-10", (string?)listed["classification"]!["subtype"]);
        // The geometry is untouched: the same panels, the same size.
        Assert.Equal(before.ToJson().ToJsonString(), (after with { Classification = null }).ToJson().ToJsonString());
        // One undo step; null takes it away (worked out from the panels again).
        f.Session.Undo();
        Assert.Null(SpecOfType(f, type).Classification);

        // Refused: a family not of the category, a code not of the family, an operation mode where none applies, a window category on a door.
        Assert.Throws<CommandException>(() => f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "casement" } }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "hinged", ["subtype"] = "D-20" } }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "opening", ["operationMode"] = "manual" } }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "window", ["family"] = "fixed" } }));
        // An assembly's only family.
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "assembly", ["family"] = "assembly", ["subtype"] = "D-70" } });
        Assert.Equal("assembly", SpecOfType(f, type).Classification!.Category);
    }

    [Fact]
    public void The_configurator_keeps_the_classification_when_it_saves_the_geometry()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = TypeOf(f, door);
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "hinged", ["subtype"] = "D-05" } });
        var spec = SpecOfType(f, type);
        f.Run("architecture.updateJoineryType", new JsonObject { ["id"] = type, ["spec"] = (spec with { Width = 1.0 }).ToJson() });
        Assert.Equal("D-05", SpecOfType(f, type).Classification!.Subtype);
    }

    [Fact]
    public void A_type_saved_before_reads_and_saves_as_it_did()
    {
        // A spec as a project saved before decision 943 has it: no classification, no representations.
        var old = JoinerySpec.DefaultDoor().ToJson();
        Assert.False(old.ContainsKey("classification"));
        Assert.False(old.ContainsKey("representations"));
        var read = JoinerySpec.From(old)!;
        Assert.Null(read.Classification);
        Assert.Null(read.Representations);
        Assert.Equal(old.ToJsonString(), read.ToJson().ToJsonString());
        Assert.Equal("D-01", JoineryTaxonomy.Of(read).Subtype);
    }

    [Fact]
    public void IFC_carries_the_classification_only_where_the_type_has_its_own()
    {
        var plain = JoineryIfc.Of(JoinerySpec.DefaultDoor());
        Assert.Null(plain.Properties);
        Assert.Equal("SINGLE_SWING_LEFT", plain.Operation);
        var revolving = JoineryIfc.Of(JoinerySpec.DefaultDoor() with { Classification = new("door", "specialty", "D-50", "automatic") });
        Assert.Equal("REVOLVING", revolving.Operation);
        Assert.Contains(("Family", "specialty"), revolving.Properties!);
        Assert.Contains(("ClassificationCode", "D-50"), revolving.Properties!);
        Assert.Contains(("OperationMode", "automatic"), revolving.Properties!);
        // A pivot door keeps the OperationType its leaves give.
        Assert.Equal("SINGLE_SWING_LEFT", JoineryIfc.Of(JoinerySpec.DefaultDoor() with { Classification = new("door", "pivot", "D-10") }).Operation);

        // Pset_DoorCommon's HasDrive from the operation mode, written only when the type says it.
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var path = Path.Combine(_dir, "before.ifc");
        IfcExport.Write(f.Session, path);
        Assert.DoesNotContain("'HasDrive'", File.ReadAllText(path));
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = TypeOf(f, door), ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "sliding", ["operationMode"] = "automatic" } });
        path = Path.Combine(_dir, "after.ifc");
        IfcExport.Write(f.Session, path);
        var text = File.ReadAllText(path);
        Assert.Contains("'HasDrive'", text);
        Assert.Contains("'Family'", text);
    }

    // ── Stage 2: representations ─────────────────────────────────────────

    static string Rect(Fixture f, string name, double w, double h) => (string)f.Run("symbols.create", new JsonObject
    {
        ["name"] = name, ["def"] = new JsonObject { ["scale"] = "model", ["items"] = new JsonArray(new JsonObject { ["type"] = "rect", ["x"] = -w / 2, ["y"] = 0, ["w"] = w, ["h"] = h }) },
    })!["id"]!;

    [Fact]
    public void A_symbol_of_the_users_draws_the_plan_at_the_levels_it_names_and_Lapins_stays_at_the_others()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = TypeOf(f, door);
        var before = f.Session.Geometry(door)!.Plan!.ToList();
        var symbol = Rect(f, "Door box", 600, 400);
        f.Run("architecture.setJoineryStyle", new JsonObject
        {
            ["id"] = type,
            ["representations"] = new JsonObject { ["plan"] = new JsonArray(new JsonObject { ["name"] = "Box", ["symbol"] = symbol, ["lods"] = new JsonArray(100) }) },
        });
        var after = f.Session.Geometry(door)!.Plan!.ToList();
        // At LOD 100 (Coarse) the user's rectangle, 600 mm along the wall about the opening's middle (x = 2): no swing arc.
        var coarse = after.Where(i => i.MinDetail == PlanDetail.Coarse && i.MaxDetail == PlanDetail.Coarse).ToList();
        var box = Assert.Single(coarse);
        Assert.Equal(0.6, box.Points.Max(p => p.X) - box.Points.Min(p => p.X), 6);
        Assert.Equal(2, (box.Points.Max(p => p.X) + box.Points.Min(p => p.X)) / 2, 6);
        Assert.Equal(0.4, box.Points.Max(p => p.Y) - box.Points.Min(p => p.Y), 6);
        // LOD 200 and 300 draw exactly what they drew before.
        string Key(IEnumerable<PlanItem> items) => string.Join("|", items.Where(i => i.MinDetail != PlanDetail.Coarse || i.MaxDetail != PlanDetail.Coarse)
            .Select(i => $"{i.Kind}:{i.Closed}:{i.MinDetail}-{i.MaxDetail}:{string.Join(";", i.Points.Select(p => $"{p.X:F6},{p.Y:F6}"))}"));
        Assert.Equal(Key(before), Key(after));
        // The element itself is not touched.
        Assert.Null(f.Model.Get(door)!.Attrs["representations"]);

        // The type manager's preview draws the same choice.
        var style = (JsonObject)f.Session.Query("architecture.joineryStyle", new JsonObject { ["id"] = type })!;
        var plans = style["plans"]!.AsArray();
        Assert.Equal("Box", (string?)plans[0]!["name"]);
        Assert.Single(plans[0]!["strokes"]!.AsArray());
        Assert.Null((string?)plans[1]!["name"]);

        // Taken away: Lapin's symbol at every level again, as before.
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["representations"] = null });
        Assert.Equal(Key(before), Key(f.Session.Geometry(door)!.Plan!));
        Assert.Equal(before.Count, f.Session.Geometry(door)!.Plan!.Count);
    }

    [Fact]
    public void A_symbol_follows_the_elements_hand_and_side_and_may_fit_the_opening()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = TypeOf(f, door);
        // A symbol only on one side of its axis (x 0…300, y 0…500), so a mirror shows.
        var symbol = (string)f.Run("symbols.create", new JsonObject
        {
            ["name"] = "Half", ["def"] = new JsonObject { ["scale"] = "model", ["items"] = new JsonArray(new JsonObject { ["type"] = "rect", ["x"] = 0, ["y"] = 0, ["w"] = 300, ["h"] = 500 }) },
        })!["id"]!;
        void Set(bool fit) => f.Run("architecture.setJoineryStyle", new JsonObject
        {
            ["id"] = type,
            ["representations"] = new JsonObject { ["plan"] = new JsonArray(new JsonObject { ["name"] = "Half", ["symbol"] = symbol, ["lods"] = new JsonArray(100, 200, 300), ["fit"] = fit }) },
        });
        Set(false);
        PlanItem Coarse() => f.Session.Geometry(door)!.Plan!.Single(i => i.MinDetail == PlanDetail.Coarse && i.MaxDetail == PlanDetail.Coarse);
        var plain = Coarse();
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(door), ["axis"] = "x" });
        var flipped = Coarse();
        Assert.Equal(4 - plain.Points.Average(p => p.X), flipped.Points.Average(p => p.X), 6);
        // Fit: the symbol's half-span along (300 mm from the axis) stretched to half the door's width (450 mm).
        Set(true);
        Assert.Equal(0.45, Coarse().Points.Max(p => p.X) - Coarse().Points.Min(p => p.X), 6);
    }

    [Fact]
    public void Representations_are_checked()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var type = TypeOf(f, door);
        var a = Rect(f, "A", 500, 300);
        var b = Rect(f, "B", 500, 300);
        JsonObject Rep(string name, string? symbol, params int[] lods) => new() { ["name"] = name, ["symbol"] = symbol, ["lods"] = new JsonArray([.. lods.Select(l => (JsonNode)l)]) };
        void Run(params JsonObject[] plan) => f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["representations"] = new JsonObject { ["plan"] = new JsonArray(plan) } });
        // One LOD to two symbols, a name twice, a symbol not in the project, a LOD that is not 100, 200 or 300.
        Assert.Throws<CommandException>(() => Run(Rep("A", a, 100), Rep("B", b, 100)));
        Assert.Throws<CommandException>(() => Run(Rep("A", a, 100), Rep("a", b, 200)));
        Assert.Throws<CommandException>(() => Run(Rep("A", "no-such-symbol", 100)));
        Assert.Throws<CommandException>(() => Run(Rep("A", a, 350)));
        // A named Lapin symbol (no symbol of the user's) and 3D models are data the type keeps.
        Run(Rep("A", a, 100), Rep("Lapin", null, 200, 300));
        f.Run("architecture.setJoineryStyle", new JsonObject
        {
            ["id"] = type,
            ["representations"] = new JsonObject
            {
                ["plan"] = new JsonArray(Rep("A", a, 100)),
                ["models"] = new JsonArray(new JsonObject { ["name"] = "Massing", ["source"] = "box", ["lods"] = new JsonArray(100) }),
            },
        });
        var spec = SpecOfType(f, type);
        Assert.Equal("box", JoineryTaxonomy.ModelFor(spec, 100)!.Source);
        Assert.Null(JoineryTaxonomy.ModelFor(spec, 400));
        Assert.Throws<CommandException>(() => f.Run("architecture.setJoineryStyle", new JsonObject
        {
            ["id"] = type, ["representations"] = new JsonObject { ["models"] = new JsonArray(new JsonObject { ["name"] = "X", ["source"] = "glb" }) },
        }));
        // A symbol deleted after: Lapin's symbol draws there.
        f.Run("symbols.delete", new JsonObject { ["id"] = a });
        Assert.Contains(f.Session.Geometry(door)!.Plan!, i => i.MinDetail == PlanDetail.Coarse && i.Points.Count > 8);
    }
}
