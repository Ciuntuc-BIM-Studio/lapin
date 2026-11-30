using System.IO.Compression;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 325 (decision 957): the style manager's classification and the type's geometry linked both ways by explicit
/// actions, never silently. A classification its panels do not make is reported (the class the panels make beside the one
/// chosen), changing nothing; "Apply its geometry" rebuilds the panels to a code where the code says them unambiguously, one
/// undo step, the rest of the type kept.
/// </summary>
public sealed class JoineryStyleLinkTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-joinery-link").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule(), new StructureModule());
    static string TypeOf(Fixture f, string id) => f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
    static JoinerySpec SpecOfType(Fixture f, string type) => JoinerySpec.From(f.Model.Get(type)!.Attrs["spec"])!;
    static JsonObject Style(Fixture f, string type) => (JsonObject)f.Session.Query("architecture.joineryStyle", new JsonObject { ["id"] = type })!;
    static JsonObject Listed(Fixture f, string type) => (JsonObject)((JsonObject)f.Session.Query("architecture.joineryStyleList", new JsonObject())!)["types"]!.AsArray().Single(x => (string?)x!["id"] == type)!;
    static JsonObject Cls(string category, string family, string? subtype = null) => new() { ["category"] = category, ["family"] = family, ["subtype"] = subtype };

    static (Fixture F, string Door, string Type) Door()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        return (f, door, TypeOf(f, door));
    }

    static (Fixture F, string Window, string Type) Window()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        return (f, window, TypeOf(f, window));
    }

    // ── (A) the mismatch, reported, nothing changed ──────────────────────

    [Fact]
    public void A_classification_the_panels_do_not_make_is_reported_beside_what_they_make()
    {
        // D-02 (double swing) on one leaf: the panels make D-01.
        var d02 = JoinerySpec.DefaultDoor() with { Classification = new("door", "hinged", "D-02") };
        Assert.Equal(new JoineryClass("door", "hinged", "D-01"), JoineryTaxonomy.Mismatch(d02));
        // A family alone whose leaves the panels are not: sliding on a swinging leaf.
        Assert.NotNull(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("door", "sliding") }));
        // A fixed window that opens.
        Assert.Equal("casement", JoineryTaxonomy.Mismatch(JoinerySpec.DefaultWindow() with { Classification = new("window", "fixed", "W-01") })!.Family);
        // D-02 chosen, two unequal leaves: D-03.
        Assert.Equal("D-03", JoineryTaxonomy.Mismatch(JoinerySpecs.DoubleDoor with { Columns = [2, 1], Classification = new("door", "hinged", "D-02") })!.Subtype);
    }

    [Fact]
    public void No_mismatch_for_an_unclassified_type_a_matching_one_or_one_the_panels_cannot_tell()
    {
        // None of its own: worked out from the panels, nothing to compare.
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor()));
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpecs.DoubleDoor));
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultWindow()));
        // What the panels make, chosen.
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpecs.DoubleDoor with { Classification = new("door", "hinged", "D-02", "manual") }));
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultWindow() with { Classification = new("window", "casement", "W-12") }));
        // A family alone that the leaves are.
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("door", "hinged") }));
        // Glazing alone is not geometry: two glazed equal leaves (the panels make D-05) are still a double swing.
        var glazed = JoinerySpecs.DoubleDoor with { Panels = [new(0, 0, "swing-left", Infill: "glass"), new(1, 0, "swing-right", Infill: "glass")] };
        Assert.Equal("D-05", JoineryTaxonomy.Derive(glazed).Subtype);
        Assert.Null(JoineryTaxonomy.Mismatch(glazed with { Classification = new("door", "hinged", "D-02") }));
        // Codes the panels cannot tell (a centre pivot on swinging leaves, a revolving door, an assembly): their family's leaves only.
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("door", "pivot", "D-10") }));
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("door", "specialty", "D-50") }));
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("assembly", "assembly", "D-70") }));
        // A curtain wall's door filed under curtain walls: the category is a filing, not geometry.
        Assert.Null(JoineryTaxonomy.Mismatch(JoinerySpec.DefaultDoor() with { Classification = new("curtain-wall", "hinged", "D-01") }, curtainDoor: true));
    }

    [Fact]
    public void The_style_and_the_list_return_the_mismatch_and_change_nothing()
    {
        var (f, _, type) = Door();
        Assert.Null(Style(f, type)["mismatch"]);
        Assert.Null(Listed(f, type)["mismatch"]);
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = Cls("door", "hinged", "D-02") });
        var before = SpecOfType(f, type).ToJson().ToJsonString();
        var m = Style(f, type)["mismatch"]!;
        Assert.Equal("D-01", (string?)m["derived"]!["subtype"]);
        Assert.Equal("D-02", (string?)m["chosen"]!["subtype"]);
        Assert.Equal("D-01", (string?)Listed(f, type)["mismatch"]!["derived"]!["subtype"]);
        // A choice not saved yet, checked the same way (the manager's live note): D-01 matches, D-41 does not; null, none of its own.
        JsonNode? Check(JsonNode? c) => f.Session.Query("architecture.joineryMismatch", new JsonObject { ["id"] = type, ["classification"] = c })!["mismatch"];
        Assert.Null(Check(Cls("door", "hinged", "D-01")));
        Assert.Equal("D-01", (string?)Check(Cls("door", "folding", "D-41"))!["derived"]!["subtype"]);
        Assert.Null(Check(null));
        // The classification stays the user's; the panels stay one leaf.
        Assert.Equal("D-02", (string?)Style(f, type)["classification"]!["subtype"]);
        Assert.Equal(before, SpecOfType(f, type).ToJson().ToJsonString());
    }

    [Fact]
    public void A_project_saved_before_saves_byte_for_byte_when_nothing_is_applied()
    {
        var (f, _, type) = Door();
        f.Run("architecture.setJoineryStyle", new JsonObject { ["id"] = type, ["classification"] = Cls("door", "hinged", "D-02") });
        var first = Path.Combine(_dir, "first.lapin");
        var files = PackageFiles.Create();
        files.Save(f.Session, first);

        var g = F();
        files.Open(g.Session, first);
        // The style manager opened on it: the list, the style, its mismatch read.
        Assert.NotNull(Style(g, type)["mismatch"]);
        Assert.NotNull(Listed(g, type)["mismatch"]);
        var second = Path.Combine(_dir, "second.lapin");
        files.Save(g.Session, second);

        static Dictionary<string, byte[]> Entries(string path)
        {
            using var zip = ZipFile.OpenRead(path);
            return zip.Entries.ToDictionary(e => e.FullName, e => { using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray(); });
        }
        var a = Entries(first);
        var b = Entries(second);
        Assert.Equal(a.Keys.Order(), b.Keys.Order());
        foreach (var (name, bytes) in a.Where(e => e.Key.StartsWith("model/", StringComparison.Ordinal))) Assert.Equal(bytes, b[name]);
    }

    // ── (B) Apply its geometry ───────────────────────────────────────────

    static List<JoineryPanel> Leaves(JoinerySpec s) => [.. Joinery.Normalised(s).Where(p => p.Operation != "fixed").OrderBy(p => p.Row).ThenBy(p => p.Col)];

    [Fact]
    public void Apply_its_geometry_makes_a_double_swing_two_equal_leaves_one_undo_step_the_rest_kept()
    {
        var (f, door, type) = Door();
        var symbol = (string)f.Run("symbols.create", new JsonObject
        {
            ["name"] = "Box", ["def"] = new JsonObject { ["scale"] = "model", ["items"] = new JsonArray(new JsonObject { ["type"] = "rect", ["x"] = -300, ["y"] = 0, ["w"] = 600, ["h"] = 400 }) },
        })!["id"]!;
        f.Run("architecture.setJoineryStyle", new JsonObject
        {
            ["id"] = type, ["classification"] = new JsonObject { ["category"] = "door", ["family"] = "hinged", ["subtype"] = "D-02", ["operationMode"] = "manual" },
            ["representations"] = new JsonObject { ["plan"] = new JsonArray(new JsonObject { ["name"] = "Box", ["symbol"] = symbol, ["lods"] = new JsonArray(100) }) },
        });
        var before = SpecOfType(f, type);
        var arcsBefore = f.Session.Geometry(door)!.Plan!.Count;
        var globalId = f.Model.Get(type)!.Id;

        f.Run("architecture.applyJoineryGeometry", new JsonObject { ["id"] = type });
        var after = SpecOfType(f, type);
        // Two equal leaves meeting with no mullion, hinged on either side, across the type's width.
        Assert.Equal([1.0, 1.0], after.Columns);
        Assert.Equal(["swing-left", "swing-right"], Leaves(after).Select(p => p.Operation));
        Assert.Equal(0, Joinery.MullionWidths(after)[0]);
        var widths = Leaves(after).Select(p => { var r = Joinery.PanelRect(after, p); return r.X1 - r.X0; }).ToList();
        Assert.Equal(widths[0], widths[1], 9);
        Assert.Equal(before.Width - 2 * before.Frame.Width, widths.Sum(), 6);
        Assert.NotNull(after.Meeting);
        Assert.Equal("D-02", JoineryTaxonomy.Derive(after).Subtype);
        Assert.Null(JoineryTaxonomy.Mismatch(after));
        Assert.Null(Style(f, type)["mismatch"]);
        // Kept: the id, the size, the frame, the classification, the representations, the name and mark.
        Assert.Equal(globalId, f.Model.Get(type)!.Id);
        Assert.Equal(before.Width, after.Width);
        Assert.Equal(before.Height, after.Height);
        Assert.Equal(before.Frame, after.Frame);
        Assert.Equal(before.Classification, after.Classification);
        Assert.Equal(before.Representations!.Plan![0].Symbol, after.Representations!.Plan![0].Symbol);
        Assert.Equal(before.Name, after.Name);
        Assert.Equal(before.Mark, after.Mark);
        // The type's door is rebuilt as any type edit rebuilds it: a second leaf, a second swing.
        Assert.NotEqual(arcsBefore, f.Session.Geometry(door)!.Plan!.Count);
        Assert.Equal(door, f.Model.Get(door)!.Id);

        // One undo step brings the single leaf back, exactly.
        f.Session.Undo();
        Assert.Equal(before.ToJson().ToJsonString(), SpecOfType(f, type).ToJson().ToJsonString());
        Assert.Equal(arcsBefore, f.Session.Geometry(door)!.Plan!.Count);
    }

    [Fact]
    public void A_code_given_with_the_call_is_stored_with_the_geometry_in_one_step()
    {
        var (f, _, type) = Door();
        var before = SpecOfType(f, type).ToJson().ToJsonString();
        f.Run("architecture.applyJoineryGeometry", new JsonObject { ["id"] = type, ["classification"] = Cls("door", "sliding", "D-20") });
        var after = SpecOfType(f, type);
        Assert.Equal(new JoineryClass("door", "sliding", "D-20"), after.Classification);
        Assert.Equal(["door-sliding-left"], Leaves(after).Select(p => p.Operation));
        f.Session.Undo();
        Assert.Equal(before, SpecOfType(f, type).ToJson().ToJsonString());
    }

    [Theory]
    [InlineData("hinged", "D-01", new[] { "swing-left" })]
    [InlineData("hinged", "D-02", new[] { "swing-left", "swing-right" })]
    [InlineData("sliding", "D-20", new[] { "door-sliding-left" })]
    [InlineData("folding", "D-40", new[] { "folding-left" })]
    [InlineData("folding", "D-41", new[] { "folding-left", "folding-right" })]
    public void Each_door_code_that_offers_it_gets_its_leaves(string family, string code, string[] leaves)
    {
        Assert.Contains(code, JoineryTaxonomy.GeometryCodes);
        var spec = JoineryTaxonomy.WithGeometry(JoinerySpecs.DoubleDoor, code);
        Assert.Equal(leaves, Leaves(spec).Select(p => p.Operation));
        Assert.Equal(family, JoineryTaxonomy.Derive(spec).Family);
        Assert.Equal(code, JoineryTaxonomy.Derive(spec).Subtype);
        Assert.Null(Joinery.Problem(spec));
        Assert.Equal(1.5, spec.Width);
    }

    [Theory]
    [InlineData("fixed", "W-01", 1, 1, new[] { "fixed" })]
    [InlineData("casement", "W-10", 1, 1, new[] { "side-left" })]
    [InlineData("casement", "W-11", 2, 1, new[] { "side-left", "side-right" })]
    [InlineData("casement", "W-12", 1, 1, new[] { "tilt-turn-left" })]
    [InlineData("awning", "W-20", 1, 1, new[] { "top-hung" })]
    [InlineData("hopper", "W-30", 1, 1, new[] { "bottom-hung" })]
    [InlineData("sliding", "W-40", 2, 1, new[] { "sliding-right", "sliding-left" })]
    [InlineData("pivot", "W-50", 1, 1, new[] { "pivot-horizontal" })]
    [InlineData("pivot", "W-51", 1, 1, new[] { "pivot-vertical" })]
    [InlineData("double-hung", "W-60", 1, 2, new[] { "sliding-vertical", "fixed" })]
    [InlineData("double-hung", "W-61", 1, 2, new[] { "sliding-vertical", "sliding-vertical" })]
    public void Each_window_code_that_offers_it_gets_its_sashes(string family, string code, int cols, int rows, string[] panels)
    {
        Assert.Contains(code, JoineryTaxonomy.GeometryCodes);
        var spec = JoineryTaxonomy.WithGeometry(JoinerySpec.DefaultWindow(), code);
        Assert.Equal(cols, spec.Columns.Length);
        Assert.Equal(rows, spec.Rows.Length);
        Assert.Equal(panels, Joinery.Normalised(spec).OrderBy(p => p.Row).ThenBy(p => p.Col).Select(p => p.Operation));
        Assert.Equal(new JoineryClass("window", family, code), JoineryTaxonomy.Derive(spec));
        Assert.Null(Joinery.Problem(spec));
        Assert.Equal(1.2, spec.Width);
        Assert.Equal(1.5, spec.Height);
    }

    [Fact]
    public void The_hand_is_kept_and_a_doors_transom_light_stays_across_the_leaves()
    {
        // A right-hand door: its single leaf stays right-handed, a bi-fold too.
        var right = JoinerySpec.DefaultDoor() with { Panels = [new(0, 0, "swing-right")] };
        Assert.Equal("swing-right", Leaves(JoineryTaxonomy.WithGeometry(right, "D-01")).Single().Operation);
        Assert.Equal("folding-right", Leaves(JoineryTaxonomy.WithGeometry(right, "D-40")).Single().Operation);
        // A door with a fanlight over its leaf: the fanlight stays, one light across both leaves.
        var fan = JoinerySpec.DefaultDoor() with { Rows = [2, 0.5], Panels = [new(0, 0, "swing-left"), new(0, 1, "fixed")] };
        var two = JoineryTaxonomy.WithGeometry(fan, "D-02");
        Assert.Equal(fan.Rows, two.Rows);
        var top = Assert.Single(Joinery.Normalised(two), p => p.Row == 1);
        Assert.Equal(("fixed", 0, 2), (top.Operation, top.Col, top.ColSpan));
        // A glazed leaf stays glazed.
        var glazed = JoinerySpec.DefaultDoor() with { Panels = [new(0, 0, "swing-left", Infill: "glass")] };
        Assert.All(Leaves(JoineryTaxonomy.WithGeometry(glazed, "D-02")), p => Assert.Equal("glass", p.Infill));
    }

    [Fact]
    public void Codes_without_one_geometry_do_not_offer_it_and_are_refused()
    {
        foreach (var code in new[] { "D-03", "D-04", "D-05", "D-10", "D-21", "D-24", "D-30", "D-42", "D-50", "D-51", "D-60", "D-70", "W-02", "W-13", "W-41", "W-70", "W-90" })
        {
            Assert.DoesNotContain(code, JoineryTaxonomy.GeometryCodes);
            Assert.Throws<CommandException>(() => JoineryTaxonomy.WithGeometry(code.StartsWith('D') ? JoinerySpec.DefaultDoor() : JoinerySpec.DefaultWindow(), code));
        }
        // A door's code on a window, a round window's sashes.
        Assert.Throws<CommandException>(() => JoineryTaxonomy.WithGeometry(JoinerySpec.DefaultWindow(), "D-01"));
        Assert.Throws<CommandException>(() => JoineryTaxonomy.WithGeometry(JoinerySpec.DefaultWindow() with { Shape = new JoineryShape("circle") }, "W-10"));
        // The catalogue says which codes offer it.
        var cat = JoineryTaxonomy.Catalogue();
        var hinged = cat["door"]!["families"]!.AsArray().First(x => (string?)x!["key"] == "hinged")!["subtypes"]!.AsArray();
        Assert.True((bool)hinged.First(s => (string?)s!["code"] == "D-02")!["geometry"]!);
        Assert.False((bool)hinged.First(s => (string?)s!["code"] == "D-03")!["geometry"]!);

        // The command: no code to work from, a code that offers none, nothing done either way.
        var (f, _, type) = Door();
        var before = SpecOfType(f, type).ToJson().ToJsonString();
        Assert.Throws<CommandException>(() => f.Run("architecture.applyJoineryGeometry", new JsonObject { ["id"] = type }));
        Assert.Throws<CommandException>(() => f.Run("architecture.applyJoineryGeometry", new JsonObject { ["id"] = type, ["classification"] = Cls("door", "specialty", "D-50") }));
        Assert.Equal(before, SpecOfType(f, type).ToJson().ToJsonString());
    }

    [Fact]
    public void A_window_type_gets_a_windows_geometry_through_the_command()
    {
        var (f, window, type) = Window();
        f.Run("architecture.applyJoineryGeometry", new JsonObject { ["id"] = type, ["classification"] = Cls("window", "double-hung", "W-61") });
        var spec = SpecOfType(f, type);
        Assert.Equal(new JoineryClass("window", "double-hung", "W-61"), JoineryTaxonomy.Derive(spec));
        Assert.Null(Style(f, type)["mismatch"]);
        Assert.NotNull(f.Session.Geometry(window));
    }
}
