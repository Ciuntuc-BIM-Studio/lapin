using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Escape routes, stage E1 (docs/plan-escape-routes.md, decisions 1672 and 1870–1876; forum topic 410): the rule pack's section
/// <c>egress</c> (occupant densities by room function, the clear width the occupants need — per person and in steps —, the least
/// clear width of an escape door and of a protected stair, the doors of a large room, how the exits are counted, the project's
/// classes and the travel limits they read); exits on doors, protected stairs, safe rooms; the project's fire class and route
/// category; the occupant load of each room derived on every ask; per storey the occupants against the clear width of its exits,
/// the largest exit taken as blocked by default; findings, the schedules, IFC. Lapin's own pack checks nothing.
/// </summary>
public class EscapeRouteTests
{
    static string Copy(Fixture f, string name = "Mine") =>
        (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = name, ["activate"] = true })!["id"]!;

    /// <summary>Example values (not any code's): offices 10 m² a person, assembly 0.5, the width in steps of 1.2 m to 100 persons, 0.6 m for each 100 begun after.</summary>
    static JsonObject Example() => new()
    {
        ["uses"] = new JsonArray(
            new JsonObject { ["function"] = "Office", ["areaPerPerson"] = 10 },
            new JsonObject { ["function"] = "Assembly", ["areaPerPerson"] = 0.5 },
            new JsonObject { ["function"] = "Plant", ["persons"] = 2 }),
        ["widthBase"] = 1.2, ["widthBaseUpTo"] = 100, ["widthStep"] = 0.6, ["widthStepPersons"] = 100,
        ["doorClearWidth"] = 0.9,
    };

    static JsonObject WithDiscount(string d) { var o = Example(); o["discount"] = d; return o; }

    static JsonObject Capacities(Fixture f) => f.Session.Query("egress.capacities", [])!.AsObject();

    static List<RuleFinding> Findings(Fixture f) =>
        f.Session.Query("rules.check", [])!["findings"]!.AsArray()
            .Select(x => new RuleFinding((string)x!["module"]!, (string?)x["element"], (string)x["severity"]!, (string)x["message"]!))
            .Where(x => x.Message.EndsWith("(escape routes).")).ToList();

    static string Door(Fixture f, string wall, double along, double width)
    {
        var spec = JoinerySpec.DefaultDoor($"Door {width}") with { Width = width, Frame = new JoineryFrame(0.1, 0.06, 0.06, 0.06, 0) };
        var type = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = along, ["typeId"] = type })!["id"]!;
    }

    static string Room(Fixture f, string storey, string fn, params (double X, double Y)[] p) => (string)f.Run("architecture.addRoom", new JsonObject
    {
        ["storeyId"] = storey, ["points"] = new JsonArray(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray()), ["name"] = fn, ["function"] = fn,
    })!["id"]!;

    sealed record Plan(Fixture F, string Upper, string Wide, string Narrow, string Inner, string Assembly, string Office, string Store, string UpperOffice);

    /// <summary>
    /// The ground floor: an assembly hall 10 × 5 (50 m²: 100 persons at 0.5) and an office 10 × 10 (100 m²: 10 persons) behind an
    /// outside wall along y = 0, with a door 1200 (clear 1080) into the hall and one 900 (clear 780) into the office; an inner door
    /// 900 between them; a store of no function listed. Above, a storey with an office 10 × 10 and no exit.
    /// </summary>
    static Plan Project()
    {
        var f = LoadCaseTests.F();
        var ground = f.Storey;
        var outside = f.Wall(0, 0, 20, 0);
        var inner = f.Wall(10, 0, 10, 10);
        var wide = Door(f, outside, 5, 1.2);
        var narrow = Door(f, outside, 15, 0.9);
        var innerDoor = Door(f, inner, 2.5, 0.9);
        var assembly = Room(f, ground, "Assembly", (0, 0), (10, 0), (10, 5), (0, 5));
        var office = Room(f, ground, "Office", (10, 0), (20, 0), (20, 10), (10, 10));
        var store = Room(f, ground, "Store", (0, 20), (2, 20), (2, 22), (0, 22));
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var upperOffice = Room(f, upper, "Office", (0, 0), (10, 0), (10, 10), (0, 10));
        return new Plan(f, upper, wide, narrow, innerDoor, assembly, office, store, upperOffice);
    }

    static double Clear(Fixture f, string door) => Joinery.ClearOpening(Openings.SpecOf(f.Model, door)!).Width;

    // ─── The section ─────────────────────────────────────────────────────────

    [Fact]
    public void The_egress_section_refuses_a_wrong_value_with_why_and_fills_a_missing_one()
    {
        var s = EgressRuleSection.Instance;
        JsonObject Use(JsonObject u) => new() { ["uses"] = new JsonArray(u) };
        Assert.Throws<CommandException>(() => s.Check(Use(new JsonObject { ["function"] = "Office", ["areaPerPerson"] = 0 })));
        Assert.Throws<CommandException>(() => s.Check(Use(new JsonObject { ["function"] = "Office", ["areaPerPerson"] = "ten" })));
        Assert.Throws<CommandException>(() => s.Check(Use(new JsonObject { ["function"] = "Office" })));
        Assert.Throws<CommandException>(() => s.Check(Use(new JsonObject { ["function"] = " ", ["persons"] = 3 })));
        Assert.Throws<CommandException>(() => s.Check(Use(new JsonObject { ["function"] = "Office", ["persons"] = -1 })));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["uses"] = new JsonArray(new JsonObject { ["function"] = "Office", ["persons"] = 1 }, new JsonObject { ["function"] = "office", ["persons"] = 2 }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["uses"] = new JsonObject() }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["doorClearWidth"] = 0.2 }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["widthPerPerson"] = 0.5 }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["discount"] = "smallest" }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["distanceMethod"] = "flying" }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["distanceFactor"] = 5 }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["fireClasses"] = "A" }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["travel"] = new JsonArray(new JsonObject { ["fireClass"] = "C" }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonObject { ["travel"] = new JsonArray(new JsonObject { ["fireClass"] = "C", ["oneWay"] = 900 }) }));
        Assert.Throws<CommandException>(() => s.Check(new JsonArray()));

        // Nothing given: nothing checked, walking distance, the largest exit taken as blocked, a clearance of 0.3 m from the walls.
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check((JsonNode?)null)));
        Assert.True(JsonNode.DeepEquals(s.Default, s.Check(new JsonObject())));
        Assert.Empty(s.Default["uses"]!.AsArray());
        Assert.Null(s.Default["doorClearWidth"]);
        Assert.Null(s.Default["widthPerPerson"]);
        Assert.Equal("largest", (string)s.Default["discount"]!);
        Assert.Equal("walking", (string)s.Default["distanceMethod"]!);
        Assert.Equal(0.3, (double)s.Default["clearance"]!);
        var c = s.Check(Example());
        Assert.Equal("Office", (string)c["uses"]![0]!["function"]!);
        Assert.Equal(2, (int)c["uses"]![2]!["persons"]!);
        Assert.True(JsonNode.DeepEquals(c, s.Check(c)));

        // Through the command: refused with why, the pack unchanged.
        var f = LoadCaseTests.F();
        var pack = Copy(f);
        var e = Assert.Throws<CommandException>(() => f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "egress", ["values"] = new JsonObject { ["discount"] = "smallest" } }));
        Assert.Contains("largest", e.Message);
    }

    [Fact]
    public void The_width_the_occupants_need_per_person_and_in_steps()
    {
        double? W(JsonObject rules, int n) => EgressRuleSection.RequiredWidth(EgressRuleSection.Instance.Check(rules), n);
        // Steps: 1.2 m to 100 persons, then 0.6 m more for each 100 begun.
        var steps = Example();
        Assert.Equal(0, W(steps, 0));
        Assert.Equal(1.2, W(steps, 40)!.Value, 9);
        Assert.Equal(1.2, W(steps, 100)!.Value, 9);
        Assert.Equal(1.8, W(steps, 101)!.Value, 9);
        Assert.Equal(1.8, W(steps, 200)!.Value, 9);
        Assert.Equal(2.4, W(steps, 201)!.Value, 9);
        // Per person (5 mm): the larger of the two rules.
        Assert.Equal(1.0, W(new JsonObject { ["widthPerPerson"] = 0.005 }, 200)!.Value, 9);
        steps["widthPerPerson"] = 0.015;
        Assert.Equal(3.015, W(steps, 201)!.Value, 9);
        Assert.Equal(2.4, W(new JsonObject { ["widthPerPerson"] = 0.005, ["widthBase"] = 1.2, ["widthBaseUpTo"] = 100, ["widthStep"] = 0.6, ["widthStepPersons"] = 100 }, 201)!.Value, 9);
        // No rule: nothing to check.
        Assert.Null(W(new JsonObject(), 50));
    }

    // ─── The project ─────────────────────────────────────────────────────────

    [Fact]
    public void Lapin_s_own_pack_checks_nothing_and_counts_no_one()
    {
        var p = Project();
        Assert.Empty(Findings(p.F));
        var cap = Capacities(p.F);
        Assert.Equal(2, cap["storeys"]!.AsArray().Count);
        Assert.All(cap["storeys"]!.AsArray(), s => Assert.Equal("notChecked", (string)s!["status"]!));
        Assert.All(cap["rooms"]!.AsArray(), r => Assert.Null(r!["occupants"]));
        Copy(p.F);
        Assert.Empty(Findings(p.F));
    }

    [Fact]
    public void Each_room_s_occupants_come_from_its_function_s_density_typed_or_safe_and_are_never_stored()
    {
        var p = Project();
        var f = p.F;
        f.Run("rules.update", new JsonObject { ["id"] = Copy(f), ["section"] = "egress", ["values"] = Example() });
        JsonObject Row(string id) => Capacities(f)["rooms"]!.AsArray().Single(r => (string?)r!["id"] == id)!.AsObject();
        Assert.Equal(100, (int)Row(p.Assembly)["occupants"]!);
        Assert.Equal("density", (string)Row(p.Assembly)["source"]!);
        Assert.Equal(10, (int)Row(p.Office)["occupants"]!);
        Assert.Null(Row(p.Store)["occupants"]);
        // A room's function changed: its occupants follow at once (nothing was stored).
        f.Run("element.update", new JsonObject { ["id"] = p.Store, ["attrs"] = new JsonObject { ["function"] = "Plant" } });
        Assert.Equal(2, (int)Row(p.Store)["occupants"]!);
        Assert.Equal("fixed", (string)Row(p.Store)["source"]!);
        Assert.Null(f.Model.Get(p.Assembly)!.Attrs["occupants"]);

        // Typed: the room's own count, one undo step; a safe room counts no one.
        f.Run("egress.setRoom", new JsonObject { ["ids"] = new JsonArray(p.Office, p.Store), ["occupants"] = 7 });
        Assert.Equal(7, (int)Row(p.Office)["occupants"]!);
        Assert.Equal("typed", (string)Row(p.Store)["source"]!);
        f.Session.Undo();
        Assert.Equal(10, (int)Row(p.Office)["occupants"]!);
        Assert.Equal(2, (int)Row(p.Store)["occupants"]!);
        f.Run("egress.setRoom", new JsonObject { ["id"] = p.Store, ["safe"] = true });
        Assert.Equal(0, (int)Row(p.Store)["occupants"]!);
        Assert.Equal("safe", (string)Row(p.Store)["source"]!);
        Assert.Throws<CommandException>(() => f.Run("egress.setRoom", new JsonObject { ["id"] = p.Office, ["occupants"] = -3 }));
        Assert.Throws<CommandException>(() => f.Run("egress.setRoom", new JsonObject { ["id"] = p.Wide, ["occupants"] = 3 }));
    }

    [Fact]
    public void A_storey_s_exits_against_its_occupants_the_largest_taken_as_blocked_and_the_doors_against_their_least_width()
    {
        var p = Project();
        var f = p.F;
        var pack = Copy(f, "Example");
        f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "egress", ["values"] = Example() });
        // Exits marked, one undo step for both.
        f.Run("egress.setExit", new JsonObject { ["ids"] = new JsonArray(p.Wide, p.Narrow), ["exit"] = "storey" });
        f.Run("egress.setExit", new JsonObject { ["id"] = p.Narrow, ["exit"] = "final" });
        Assert.Equal("final", f.Model.Get(p.Narrow)!.Str("egressExit"));
        Assert.Throws<CommandException>(() => f.Run("egress.setExit", new JsonObject { ["id"] = p.Wide, ["exit"] = "window" }));
        Assert.Throws<CommandException>(() => f.Run("egress.setExit", new JsonObject { ["id"] = p.Assembly, ["exit"] = "storey" }));

        var ground = Capacities(f)["storeys"]!.AsArray().Single(s => (string?)s!["id"] == f.Storey)!;
        Assert.Equal(110, (int)ground["occupants"]!);
        Assert.Equal(1, (int)ground["unknownRooms"]!);
        Assert.Equal(1.8, (double)ground["required"]!, 9);
        var (wide, narrow) = (Clear(f, p.Wide), Clear(f, p.Narrow));
        Assert.Equal(1.08, wide, 9);
        Assert.Equal(0.78, narrow, 9);
        // Two exits: the widest taken as blocked, 780 left of 1800.
        Assert.Equal(narrow, (double)ground["available"]!, 9);
        Assert.Equal(wide, (double)ground["discounted"]!, 9);
        Assert.Equal("short", (string)ground["status"]!);
        Assert.Contains("not verified", (string)ground["note"]!);
        var upper = Capacities(f)["storeys"]!.AsArray().Single(s => (string?)s!["id"] == p.Upper)!;
        Assert.Equal(10, (int)upper["occupants"]!);
        Assert.Equal("noExits", (string)upper["status"]!);

        var found = Findings(f);
        Assert.Contains(found, x => x.ElementId == f.Storey && x.Message.Contains("780 mm") && x.Message.Contains("1800 mm") && x.Message.Contains("110"));
        Assert.Contains(found, x => x.ElementId == p.Upper && x.Message.Contains("no exit"));
        // Every escape door against 900: the narrow exit and the inner door; the wide one passes.
        Assert.Contains(found, x => x.ElementId == p.Narrow && x.Message.Contains("780 mm") && x.Message.Contains("900 mm"));
        Assert.Contains(found, x => x.ElementId == p.Inner && x.Message.Contains("780 mm"));
        Assert.DoesNotContain(found, x => x.ElementId == p.Wide);
        // The disclaimer: one per storey checked.
        Assert.Contains(found, x => x.ElementId == f.Storey && x.Severity == "info" && x.Message.Contains("exit independence not verified"));

        // A door that is not an escape door is left out; every exit counted whole when the pack says so.
        f.Run("egress.setExit", new JsonObject { ["id"] = p.Inner, ["exit"] = "none" });
        Assert.DoesNotContain(Findings(f), x => x.ElementId == p.Inner);
        f.Run("rules.update", new JsonObject { ["id"] = pack, ["section"] = "egress", ["values"] = WithDiscount("none") });
        ground = Capacities(f)["storeys"]!.AsArray().Single(s => (string?)s!["id"] == f.Storey)!;
        Assert.Equal(wide + narrow, (double)ground["available"]!, 9);
        Assert.Equal("ok", (string)ground["status"]!);
        Assert.DoesNotContain(Findings(f), x => x.ElementId == f.Storey && x.Severity == "warning");
        // Nothing is refused or changed: the doors are as they were.
        Assert.Equal(1.08, Clear(f, p.Wide), 9);
    }

    [Fact]
    public void A_large_room_s_doors_together_and_their_clear_height()
    {
        var p = Project();
        var f = p.F;
        var rules = Example();
        rules["roomDoorsFrom"] = 50;
        rules["largeRoomPersons"] = 50;
        rules["largeRoomDoorHeight"] = 2.5;
        f.Run("rules.update", new JsonObject { ["id"] = Copy(f), ["section"] = "egress", ["values"] = rules.DeepClone() });
        var found = Findings(f);
        // The hall's 100 persons need 1200; its doors (the wide one and the inner one, which no rule marks out) give less than that
        // with the widest taken as blocked; each of them is lower than 2500. The office (10 persons) is not asked.
        Assert.Contains(found, x => x.ElementId == p.Assembly && x.Message.Contains("1200 mm") && x.Message.Contains("100 persons"));
        Assert.Contains(found, x => x.ElementId == p.Wide && x.Message.Contains("2500 mm"));
        Assert.DoesNotContain(found, x => x.ElementId == p.Office);
        rules["largeRoomDoorHeight"] = 1.95;
        rules["discount"] = "none";
        f.Run("rules.update", new JsonObject { ["id"] = RulePacks.ActiveId(f.Model), ["section"] = "egress", ["values"] = rules.DeepClone() });
        Assert.DoesNotContain(Findings(f), x => x.ElementId == p.Assembly || x.Message.Contains("high"));
    }

    [Fact]
    public void A_protected_stair_against_its_least_width()
    {
        var f = LoadCaseTests.F();
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var rules = new JsonObject { ["stairClearWidth"] = 3.0 };
        f.Run("rules.update", new JsonObject { ["id"] = Copy(f), ["section"] = "egress", ["values"] = rules });
        Assert.Empty(Findings(f));
        f.Run("egress.setStair", new JsonObject { ["id"] = stair, ["protected"] = true });
        Assert.True(f.Model.Get(stair)!.Bool("egressProtected"));
        Assert.Contains(Findings(f), x => x.ElementId == stair && x.Message.Contains("3000 mm"));
        f.Session.Undo();
        Assert.Empty(Findings(f));
    }

    // ─── The project's classification ────────────────────────────────────────

    [Fact]
    public void The_project_s_fire_class_and_route_category_pick_the_pack_s_travel_limits()
    {
        var f = LoadCaseTests.F();
        var pack = Copy(f);
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "egress",
            ["values"] = new JsonObject
            {
                ["fireClasses"] = new JsonArray("A", "B", "C", "D", "E"), ["routeCategories"] = new JsonArray("1", "2"),
                ["travel"] = new JsonArray(
                    new JsonObject { ["fireClass"] = "C", ["oneWay"] = 25, ["moreWays"] = 50, ["note"] = "example" },
                    new JsonObject { ["fireClass"] = "C", ["routeCategory"] = "2", ["oneWay"] = 20, ["moreWays"] = 40, ["deadEnd"] = 10 }),
            },
        });
        Assert.Null(Capacities(f)["classification"]!["fireClass"]);
        Assert.Null(Capacities(f)["classification"]!["travel"]);

        f.Run("egress.setClassification", new JsonObject { ["fireClass"] = "C" });
        var c = Capacities(f)["classification"]!;
        Assert.Equal("C", (string)c["fireClass"]!);
        Assert.Equal(25, (double)c["travel"]!["oneWay"]!);
        // The route category too: the row that names both.
        f.Run("egress.setClassification", new JsonObject { ["routeCategory"] = "2", ["sprinklers"] = true });
        c = Capacities(f)["classification"]!;
        Assert.Equal("C", (string)c["fireClass"]!);
        Assert.True((bool)c["sprinklers"]!);
        Assert.Equal(20, (double)c["travel"]!["oneWay"]!);
        Assert.Equal(10, (double)c["travel"]!["deadEnd"]!);
        Assert.Equal("C", (string)f.Model.Get(Spatial.Project(f.Model)!.Id)!.Attrs["egress"]!["fireClass"]!);
        // One undo step each.
        f.Session.Undo();
        Assert.Null(Capacities(f)["classification"]!["routeCategory"]);
        // A class the pack does not list: kept, and said.
        f.Run("egress.setClassification", new JsonObject { ["fireClass"] = "X" });
        Assert.Contains(Findings(f), x => x.ElementId == null && x.Message.Contains("„X”"));
        // Cleared.
        f.Run("egress.setClassification", new JsonObject { ["fireClass"] = "" });
        Assert.Null(Capacities(f)["classification"]!["fireClass"]);
        Assert.Throws<CommandException>(() => f.Run("egress.setClassification", new JsonObject { ["fireClass"] = new string('x', 41) }));
    }

    // ─── Schedules, IFC, the shipped pack ────────────────────────────────────

    [Fact]
    public void The_escape_capacities_and_occupant_loads_schedules()
    {
        var p = Project();
        var f = p.F;
        f.Run("rules.update", new JsonObject { ["id"] = Copy(f), ["section"] = "egress", ["values"] = Example() });
        f.Run("egress.setExit", new JsonObject { ["ids"] = new JsonArray(p.Wide, p.Narrow), ["exit"] = "storey" });
        var kinds = f.Session.Query("schedule.kinds", [])!.AsArray().Select(k => (string)k!["kind"]!).ToList();
        Assert.Contains("escapeCapacities", kinds);
        Assert.Contains("occupantLoads", kinds);
        var grid = new EscapeCapacitySchedule().Grid(f.Session.Reader);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal("110 (+1 unknown)", grid.Rows[0][2]);
        Assert.Equal("1.80", grid.Rows[0][5]);
        var loads = new OccupantLoadSchedule().Grid(f.Session.Reader);
        Assert.Equal(4, loads.Rows.Count);
        Assert.Contains(loads.Rows, r => r[1] == "Assembly" && r[5] == "100");
    }

    [Fact]
    public void IFC_writes_the_exits_the_protected_stairs_and_the_rooms_occupants()
    {
        var p = Project();
        var f = p.F;
        f.Run("rules.update", new JsonObject { ["id"] = Copy(f), ["section"] = "egress", ["values"] = Example() });
        f.Run("egress.setExit", new JsonObject { ["id"] = p.Narrow, ["exit"] = "final" });
        f.Run("egress.setRoom", new JsonObject { ["id"] = p.Store, ["safe"] = true });
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("'FireExit',$,IFCBOOLEAN(.T.)", ifc);
        Assert.Contains("'Lapin_Egress'", ifc);
        Assert.Contains("'ExitKind',$,IFCLABEL('final')", ifc);
        Assert.Contains("'Pset_SpaceOccupancyRequirements'", ifc);
        Assert.Contains("'OccupancyNumber',$,IFCCOUNTMEASURE(100)", ifc);
        Assert.Contains("'SafeArea',$,IFCBOOLEAN(.T.)", ifc);
        Assert.DoesNotContain("Pset_Lapin", ifc);
    }

    static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", ".."));

    [Fact]
    public void The_indicative_Hungarian_pack_reads_and_sizes_the_exits_as_its_table_says()
    {
        var text = File.ReadAllText(Path.Combine(Root(), "docs", "examples", "escape-routes", "hu-otsz-egress.lapinrules"));
        var file = JsonNode.Parse(text)!;
        Assert.True((bool)file["indicative"]!);
        Assert.Equal("HU", (string)file["country"]!);
        Assert.NotEmpty(file["sources"]!.AsArray());

        var f = LoadCaseTests.F();
        var id = (string)f.Run("rules.import", new JsonObject { ["text"] = text, ["activate"] = true })!["id"]!;
        var rules = f.Session.Query("rules.get", new JsonObject { ["id"] = id })!["sections"]!["egress"]!.AsObject();
        Assert.Equal(["A", "B", "C", "D", "E"], rules["fireClasses"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.Equal(0.9, (double)rules["doorClearWidth"]!, 9);
        Assert.Equal(1.95, (double)rules["largeRoomDoorHeight"]!, 9);
        Assert.Equal(1.2, EgressRuleSection.RequiredWidth(rules, 50)!.Value, 9);
        Assert.Equal(1.2, EgressRuleSection.RequiredWidth(rules, 100)!.Value, 9);
        Assert.Equal(1.8, EgressRuleSection.RequiredWidth(rules, 150)!.Value, 9);
        Assert.Equal(2.4, EgressRuleSection.RequiredWidth(rules, 300)!.Value, 9);
        Assert.Equal("walking", (string)rules["distanceMethod"]!);
        Assert.Equal("largest", (string)rules["discount"]!);
    }
}
