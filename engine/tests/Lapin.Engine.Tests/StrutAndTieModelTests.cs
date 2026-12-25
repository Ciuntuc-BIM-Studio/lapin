using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// <c>analysis.strutAndTie</c>: a strut-and-tie model of EN 1992-1-1 6.5 checked (GitHub #120, "strut-and-tie (6.5)"). No worked
/// example of a whole model is printed by the JRC's or the CCIP's books, so every value here is worked by hand from the clause, on a
/// transfer beam 3 m between supports, 1.5 m between the chords' axes and 0.4 m thick, in C30/37: fcd = 30/1.5 = 20 MPa,
/// ν' = 1 − 30/250 = 0.88, fyd = 500/1.15 = 434.78 MPa.
/// </summary>
public class StrutAndTieModelTests
{
    static JsonObject Run(Fixture f, JsonObject model) => f.Session.Query("analysis.strutAndTie", model)!.AsObject();
    static JsonObject Run(JsonObject model) => Run(LoadCaseTests.F(), model);

    static JsonObject Item(JsonObject r, string list, string id) => r[list]!.AsArray().Select(n => n!.AsObject()).Single(n => (string?)n["id"] == id);

    static JsonObject CheckOf(JsonObject item, string key) => item["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key);

    static double Util(JsonObject r, string list, string id, string key) => (double)CheckOf(Item(r, list, id), key)["utilisation"]!;

    static double Val(JsonObject check, string name) => (double)check["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;

    static double Force(JsonObject r, string list, string id) => (double)Item(r, list, id)["force"]!;

    static JsonObject Node(string id, double x, double y, string? support = null, double bearing = 0.25, double fy = 0)
    {
        var n = new JsonObject { ["id"] = id, ["x"] = x, ["y"] = y, ["bearing"] = bearing };
        if (support != null) n["support"] = support;
        if (fy != 0) n["fy"] = fy;
        return n;
    }

    static JsonObject Strut(string id, string from, string to, double width = 0.25) => new() { ["id"] = id, ["from"] = from, ["to"] = to, ["width"] = width };

    static JsonObject Tie(string id, string from, string to, int bars = 5, double diameter = 0.020) => new() { ["id"] = id, ["from"] = from, ["to"] = to, ["bars"] = bars, ["diameter"] = diameter };

    static JsonObject Model(JsonArray nodes, JsonArray struts, JsonArray ties) => new()
    {
        ["fck"] = 30, ["thickness"] = 0.4, ["nodes"] = nodes, ["struts"] = struts, ["ties"] = ties,
    };

    /// <summary>The transfer beam with 1200 kN at midspan: a strut down to each support and a tie between them.</summary>
    static JsonObject Beam() => Model(
        [Node("A", 0, 0, "xy"), Node("B", 3, 0, "y"), Node("C", 1.5, 1.5, fy: -1200)],
        [Strut("AC", "A", "C"), Strut("BC", "B", "C")],
        [Tie("AB", "A", "B")]);

    /// <summary>600 kN hung from the bottom chord's middle: a vertical tie lifts it to the top node, two struts carry it to the supports.</summary>
    static JsonObject Hanger() => Model(
        [Node("A", 0, 0, "xy"), Node("M", 1.5, 0, fy: -600, bearing: 0.3), Node("B", 3, 0, "y"), Node("T", 1.5, 1.5)],
        [Strut("AT", "A", "T"), Strut("TB", "T", "B")],
        [Tie("AM", "A", "M", 3), Tie("MB", "M", "B", 3), Tie("MT", "M", "T", 5)]);

    [Fact]
    public void The_forces_come_from_equilibrium_and_every_strut_tie_node_and_bearing_is_checked()
    {
        var r = Run(Beam());
        // Each support takes 600 kN; the struts at 45° carry 600·√2 = 848.528 kN in compression and the tie 600 kN.
        Assert.Equal(600, (double)Item(r, "nodes", "A")["ry"]!, 3);
        Assert.Equal(0, (double)Item(r, "nodes", "A")["rx"]!, 3);
        Assert.Equal(600, (double)Item(r, "nodes", "B")["ry"]!, 3);
        Assert.Equal(-848.528, Force(r, "struts", "AC"), 3);
        Assert.Equal(-848.528, Force(r, "struts", "BC"), 3);
        Assert.Equal(600, Force(r, "ties", "AB"), 3);
        // A strut across a cracked zone takes 0.6 ν' fcd = 10.56 MPa (6.5.2(2)); 848.528 kN on 250 × 400 mm is 8.485 MPa.
        var strut = CheckOf(Item(r, "struts", "AC"), "stm.strut");
        Assert.Equal("SR EN 1992-1-1 6.5.2(2)", (string)strut["clause"]!);
        Assert.Equal(8.4853, Val(strut, "σEd"), 4);
        Assert.Equal(10.56, Val(strut, "σRd,max"), 4);
        Assert.Equal(0.8035, (double)strut["utilisation"]!, 4);
        // 600 kN at fyd asks 1380 mm²; five Ø20 give 1570.8 mm².
        var tie = CheckOf(Item(r, "ties", "AB"), "stm.tie");
        Assert.Equal(1380.0, Val(tie, "As,req"), 4);
        Assert.Equal(1570.7963, Val(tie, "As,prov"), 4);
        Assert.Equal(0.8785, (double)tie["utilisation"]!, 3);
        // C has no tie: k1 ν' fcd = 17.6 MPa. A has one direction of ties: k2 ν' fcd = 0.85 × 17.6 = 14.96 MPa (6.5.4(4)).
        Assert.Equal("CCC", (string)Item(r, "nodes", "C")["type"]!);
        Assert.Equal("CCT", (string)Item(r, "nodes", "A")["type"]!);
        Assert.Equal(17.6, Val(CheckOf(Item(r, "nodes", "C"), "stm.node"), "σRd,max"), 4);
        Assert.Equal(14.96, Val(CheckOf(Item(r, "nodes", "A"), "stm.node"), "σRd,max"), 4);
        Assert.Equal(8.4853 / 14.96, Util(r, "nodes", "A", "stm.node"), 3);
        // Under C's 250 mm bearing 1200 kN is 12 MPa; on A's, 600 kN is 6 MPa.
        Assert.Equal(12.0 / 17.6, Util(r, "nodes", "C", "stm.bearing"), 3);
        Assert.Equal(6.0 / 14.96, Util(r, "nodes", "A", "stm.bearing"), 3);
        Assert.True((bool)r["ok"]!);
    }

    [Fact]
    public void A_strut_with_no_transverse_tension_takes_fcd_and_a_node_is_raised_or_triaxial_when_it_says_so()
    {
        var model = Beam();
        model["struts"]![0]!["cracked"] = false;
        model["nodes"]![0]!["raise"] = true;
        model["nodes"]![2]!["sigma2"] = 5;
        var r = Run(model);
        // 6.5.2(1): σRd,max = fcd = 20 MPa.
        Assert.Equal(20.0, Val(CheckOf(Item(r, "struts", "AC"), "stm.strut"), "σRd,max"), 4);
        Assert.Equal(10.56, Val(CheckOf(Item(r, "struts", "BC"), "stm.strut"), "σRd,max"), 4);
        // 6.5.4(5): A's 14.96 MPa raised by 10 % is 16.456.
        Assert.Equal(16.456, Val(CheckOf(Item(r, "nodes", "A"), "stm.node"), "σRd,max"), 4);
        // 6.5.4(6) with 3.1.9's eq. 3.25 (σ2 = 5 MPa > 0.05 fck): fck,c = 30 (1.125 + 2.5 × 5/30) = 46.25, fcd,c = 30.833 MPa,
        // under the cap k4 ν' fcd = 3 × 17.6 = 52.8.
        Assert.Equal(30.8333, Val(CheckOf(Item(r, "nodes", "C"), "stm.node"), "σRd,max"), 4);
    }

    [Fact]
    public void A_strut_that_spreads_needs_a_transverse_tie()
    {
        var model = Beam();
        // The strut is 1.5·√2 = 2.1213 m long. A region 0.8 m wide (b ≤ H/2) is a partial discontinuity (eq. 6.58):
        // T = (0.8 − 0.25)/(4 × 0.8) × 848.528 = 145.841 kN, 335.43 mm² at fyd.
        model["struts"]![0]!["spread"] = new JsonObject { ["b"] = 0.8 };
        // A region 1.2 m wide (b > H/2) is a full discontinuity (eq. 6.59) with h = H/2 = 1.0607 m:
        // T = ¼ (1 − 0.7 × 0.25/1.0607) × 848.528 = 177.13 kN, 407.40 mm² at fyd, which 4 Ø12 (452.39 mm²) take at 0.9006.
        model["struts"]![1]!["spread"] = new JsonObject { ["b"] = 1.2, ["steel"] = 4 * Math.PI * 0.006 * 0.006 };
        var r = Run(model);
        var partial = CheckOf(Item(r, "struts", "AC"), "stm.transverse");
        Assert.Equal("SR EN 1992-1-1 6.5.3(3)", (string)partial["clause"]!);
        Assert.Equal(145.841, Val(partial, "T"), 3);
        Assert.Equal(335.434, Val(partial, "As,req"), 2);
        // With no steel given it is not verified, and the model is not passed.
        Assert.False((bool)partial["done"]!);
        Assert.False((bool)r["ok"]!);
        var full = CheckOf(Item(r, "struts", "BC"), "stm.transverse");
        Assert.Equal(177.13, Val(full, "T"), 2);
        Assert.Equal(0.9006, (double)full["utilisation"]!, 4);
    }

    [Fact]
    public void A_tie_is_anchored_over_the_whole_node_from_where_the_node_starts()
    {
        var model = Beam();
        model["ties"]![0]!["anchorage"] = new JsonArray(
            new JsonObject { ["node"] = "A", ["nodeLength"] = 0.30, ["barLength"] = 0.35 },
            new JsonObject { ["node"] = "B", ["nodeLength"] = 0.30, ["barLength"] = 0.25 });
        var r = Run(model);
        var checks = Item(r, "ties", "AB")["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => (string?)c["key"] == "stm.anchorage").ToList();
        // 6.5.4(7): 350 mm of bar in a 300 mm node holds, 250 mm does not (1.2 of what is there).
        Assert.Equal([true, false], checks.Select(c => (bool)c["ok"]!));
        Assert.Equal(1.2, (double)checks[1]["utilisation"]!, 4);
        Assert.False((bool)r["ok"]!);
    }

    [Fact]
    public void A_node_with_ties_in_two_directions_takes_k3()
    {
        var r = Run(Hanger());
        Assert.Equal(600, Force(r, "ties", "MT"), 3);
        Assert.Equal(300, Force(r, "ties", "AM"), 3);
        Assert.Equal(-424.264, Force(r, "struts", "AT"), 3);
        // M: ties along the chord and up, k3 ν' fcd = 0.75 × 17.6 = 13.2 MPa; A and T: one direction each.
        Assert.Equal("CTT", (string)Item(r, "nodes", "M")["type"]!);
        Assert.Equal("CCT", (string)Item(r, "nodes", "T")["type"]!);
        Assert.Equal(13.2, Val(CheckOf(Item(r, "nodes", "M"), "stm.bearing"), "σRd,max"), 4);
    }

    [Fact]
    public void A_model_that_is_in_equilibrium_under_its_loads_is_solved_and_one_that_is_not_is_refused()
    {
        // Two 500 kN loads at the third points of a 4 m span: a trapezoid of struts over a tie, a mechanism that equal loads hold.
        JsonObject Trapezoid(double right) => Model(
            [Node("A", 0, 0, "xy"), Node("B", 4, 0, "y"), Node("C", 1, 1.2, fy: -500), Node("D", 3, 1.2, fy: -right)],
            [Strut("AC", "A", "C"), Strut("CD", "C", "D"), Strut("DB", "D", "B")],
            [Tie("AB", "A", "B")]);
        var r = Run(Trapezoid(500));
        // 500 kN at atan(1.2/1): the end struts 500·√2.44/1.2 = 650.854 kN, the chords 500/1.2 = 416.667 kN.
        Assert.Equal(-650.854, Force(r, "struts", "AC"), 3);
        Assert.Equal(-416.667, Force(r, "struts", "CD"), 3);
        Assert.Equal(416.667, Force(r, "ties", "AB"), 3);
        Assert.Contains("not in equilibrium", Assert.Throws<CommandException>(() => Run(Trapezoid(300))).Message);
        // Holding the beam along x at both ends leaves the tie's force to the stiffness: equilibrium alone cannot give it.
        var held = Beam();
        held["nodes"]![1]!["support"] = "xy";
        Assert.Contains("statically indeterminate", Assert.Throws<CommandException>(() => Run(held)).Message);
    }

    [Fact]
    public void A_tie_with_no_anchorage_given_at_one_end_says_so()
    {
        // Review of pull request #364: one anchorage, even given twice, silenced the note for the other end.
        var model = Beam();
        model["ties"]![0]!["anchorage"] = new JsonArray(
            new JsonObject { ["node"] = "A", ["nodeLength"] = 0.30, ["barLength"] = 0.35 },
            new JsonObject { ["node"] = "A", ["nodeLength"] = 0.30, ["barLength"] = 0.35 });
        var r = Run(model);
        Assert.Contains("at node B", (string)Assert.Single(r["notes"]!.AsArray())!);
        Assert.True((bool)r["ok"]!);
    }

    [Fact]
    public void A_materials_strength_outside_table_3_1s_classes_is_refused()
    {
        // Review of pull request #364: a material's own strength went past the 12 to 90 MPa that a typed fck is held to; at
        // 300 MPa, ν' = 1 − 300/250 is below nought and the model passed with negative utilisations.
        var f = LoadCaseTests.F();
        var model = Beam();
        model.Remove("fck");
        model["material"] = "Concrete C25/30";
        var id = (string)f.Run("material.create", new JsonObject { ["name"] = "Concrete C25/30" })!["id"]!;
        foreach (var pascals in new[] { 8e6, 300e6 })
        {
            f.Run("material.setData", new JsonObject
            {
                ["id"] = id,
                ["params"] = new JsonArray(new JsonObject { ["name"] = "CompressiveStrength", ["pset"] = "Pset_MaterialConcrete", ["value"] = pascals }),
            });
            Assert.Contains("12 to 90", Assert.Throws<CommandException>(() => Run(f, model)).Message);
        }
    }

    [Fact]
    public void A_nodes_tie_directions_do_not_turn_on_the_order_the_ties_are_listed_in()
    {
        // Review of pull request #364. Two idle ties from A at 0.6° and 1.2° off the chord: each is within a degree of its
        // neighbour, the outer two are not, so a count that keeps the first listed gave one direction or two.
        string TypeOfA(params string[] order)
        {
            var model = Beam();
            var ties = new Dictionary<string, JsonObject> { ["AB"] = Tie("AB", "A", "B") };
            foreach (var (id, degrees) in new[] { ("P", 0.6), ("Q", 1.2) })
            {
                model["nodes"]!.AsArray().Add((JsonNode)Node(id, Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180)));
                ties["A" + id] = Tie("A" + id, "A", id);
            }
            model["ties"] = new JsonArray(order.Select(t => (JsonNode)ties[t]).ToArray());
            return (string)Item(Run(model), "nodes", "A")["type"]!;
        }
        Assert.Equal("CTT", TypeOfA("AB", "AP", "AQ"));
        Assert.Equal("CTT", TypeOfA("AP", "AB", "AQ"));
    }

    [Fact]
    public void A_strut_in_tension_fails_the_model()
    {
        var model = Model(Beam()["nodes"]!.DeepClone().AsArray(), [Strut("AC", "A", "C"), Strut("BC", "B", "C"), Strut("AB", "A", "B")], []);
        var r = Run(model);
        var check = CheckOf(Item(r, "struts", "AB"), "stm.strut");
        Assert.False((bool)check["ok"]!);
        Assert.Contains("tension", (string)check["note"]!);
        Assert.False((bool)r["ok"]!);
    }

    [Fact]
    public void A_rule_packs_profile_gives_6_5s_values()
    {
        // 6.5.2(2) and 6.5.4: ν', k1 to k4 are nationally determined, so a pack's profile sets them (issue #120: profiles are data).
        var f = LoadCaseTests.F();
        var pack = (string)f.Run("rules.create", new JsonObject { ["from"] = RulePacks.Builtin, ["name"] = "Mine", ["activate"] = true })!["id"]!;
        var values = new JsonObject { ["nuPrimeFck"] = 300, ["nodeK1"] = 0.9, ["nodeK2"] = 0.8, ["nodeK3"] = 0.7, ["nodeK4"] = 1.5 };
        f.Run("rules.update", new JsonObject
        {
            ["id"] = pack, ["section"] = "concreteNdps",
            ["values"] = new JsonObject { ["profiles"] = new JsonArray(new JsonObject { ["name"] = "office", ["values"] = values }) },
        });
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "office" });
        var model = Beam();
        model["nodes"]![2]!["sigma2"] = 20;
        var r = Run(f, model);
        // C30/37, nuPrimeFck 300: ν' = 0.9 and ν' fcd = 18 MPa; CCT 0.8 × 18 = 14.4, and the triaxial cap 1.5 × 18 = 27.
        Assert.Equal(14.4, Val(CheckOf(Item(r, "nodes", "A"), "stm.node"), "σRd,max"), 4);
        Assert.Equal(27.0, Val(CheckOf(Item(r, "nodes", "C"), "stm.node"), "σRd,max"), 4);
        // k1 (C with no lateral stress) and k3 (a node with ties two ways).
        Assert.Equal(16.2, Val(CheckOf(Item(Run(f, Beam()), "nodes", "C"), "stm.node"), "σRd,max"), 4);
        Assert.Equal(12.6, Val(CheckOf(Item(Run(f, Hanger()), "nodes", "M"), "stm.bearing"), "σRd,max"), 4);
    }

    [Fact]
    public void The_projects_material_profile_and_standard_are_the_ones_checked()
    {
        var f = LoadCaseTests.F();
        var model = Beam();
        model.Remove("fck");
        model["material"] = "Concrete C25/30";
        // The class in the material's name: fcd = 25/1.5 = 16.667 MPa, ν' = 0.9, so CCT is 0.85 × 0.9 × 16.667 = 12.75 MPa.
        Assert.Equal(12.75, Val(CheckOf(Item(Run(f, model), "nodes", "A"), "stm.node"), "σRd,max"), 4);
        // A registered profile with k2 = 0.7 moves it: 0.7 × 0.9 × 16.667 = 10.5 MPa.
        ConcreteNdp.Register(new ConcreteNdp("test-stm-k2", "Test: k2 0.7", NodeK2: 0.7));
        f.Run("analysis.setDesign", new JsonObject { ["concreteNdp"] = "test-stm-k2" });
        Assert.Equal(10.5, Val(CheckOf(Item(Run(f, model), "nodes", "A"), "stm.node"), "σRd,max"), 4);
        // The clause is EN 1992-1-1's: a project on ACI 318 is told so.
        f.Run("analysis.setDesign", new JsonObject { ["concreteStandard"] = DesignStandards.Aci318 });
        Assert.Contains("ACI", Assert.Throws<CommandException>(() => Run(f, model)).Message);
    }
}
