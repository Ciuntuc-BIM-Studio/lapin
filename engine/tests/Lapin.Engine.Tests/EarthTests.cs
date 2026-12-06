using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Architecture;
using Lapin.Earth;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Earth buildings, stage S1 (docs/plan-earth-buildings.md): the checks by hand-computed numbers (written out in each test), the
/// material, the project's values as one undo step each, the rules measured on a small house, and the checks over the analysis.
/// </summary>
public class EarthTests
{
    static EarthSettings S(JsonObject? o = null) => EarthSettings.Read(o ?? []);
    static WallForceSet Set(WallSection foot, WallSection? mid = null) => new("c1", "ULS 1", false, foot, mid, null);
    static double Val(Check c, string name) => c.Values.First(v => v.Name == name).Value;

    [Fact]
    public void Compression_of_a_rammed_earth_wall_by_hand_for_each_phi_method()
    {
        // A 0.45 m rammed-earth wall, 3.0 m storey, fc = 1.3 MPa, E = 195 MPa, per metre (l = 1 m), the user's γM = 2.0.
        // fd = 1.3/2.0 = 0.65 MPa; fd·l·t = 0.65 · 1000 · 1 · 0.45 = 292.5 kN. ea = t/30 = 0.015 m. hef = ρ h = 1.0 · 3.0 = 3.0 m.
        var w = new EarthWall(1, 0.45, 3.0, 1.0, 1.3, 0, 0.05, 0.5, 195, false);
        var foot = new WallSection(100, 0, 0, 2, 0);
        var mid = new WallSection(95, 0, 0, 0, 0);
        // Foot: e = m/n + ea = 2/100 + 0.015 = 0.035 m; Φ = 1 − 2·0.035/0.45 = 0.844444; NRd = 0.844444 · 292.5 = 247.000 kN.
        var notes = new List<string>();
        var c = EarthDesign.Check(w, S(new JsonObject { ["gammaM"] = 2.0, ["simpleA"] = 0.85, ["simpleB"] = 0.0011, ["phiMethod"] = "simplified" }), [Set(foot, mid)], null, notes);
        var f = c.Single(x => x.Key == "earth.vertical.foot");
        Assert.Equal(0.844444, Val(f, "Φ"), 5);
        Assert.Equal(247.0, Val(f, "NRd"), 2);
        Assert.Equal(100 / 247.0, f.Utilisation, 4);
        // Mid-height, simplified with the user's a = 0.85, b = 0.0011: hef/t = 6.6667; Φs = 0.85 − 0.0011 · 44.444 = 0.801111,
        // below 1 − 2·0.015/0.45 = 0.933333; NRd = 0.801111 · 292.5 = 234.325 kN.
        var m = c.Single(x => x.Key == "earth.vertical.middle");
        Assert.Equal(0.801111, Val(m, "Φ"), 5);
        Assert.Equal(234.325, Val(m, "NRd"), 2);
        // Table (the user's): slenderness [0, 10], e/t [0, 0.2], k [[1, 0.6], [0.8, 0.4]]; at hef/t = 6.6667, e/t = 0.033333:
        // row 0: 1 − 0.4 · 0.166667 = 0.933333; row 1: 0.8 − 0.4 · 0.166667 = 0.733333; between: 0.933333 − 0.2 · 0.666667 = 0.8.
        var table = new JsonObject { ["slenderness"] = new JsonArray(0, 10), ["eccentricity"] = new JsonArray(0, 0.2), ["k"] = new JsonArray(new JsonArray(1, 0.6), new JsonArray(0.8, 0.4)) };
        var ct = EarthDesign.Check(w, S(new JsonObject { ["phiMethod"] = "table", ["kTable"] = table }), [Set(foot, mid)], null, notes).Single(x => x.Key == "earth.vertical.middle");
        Assert.Equal(0.8, Val(ct, "Φ"), 6);
        Assert.Equal(234.0, Val(ct, "NRd"), 3);
        // The elastic-buckling reduction (Lapin's masonry Φm, by analogy): λ = (3/0.45)·√(1.3/195) = 0.544331; A1 = 0.933333;
        // u = (0.544331 − 0.063)/(0.73 − 1.17·0.033333) = 0.696572; Φ = 0.933333 · e^(−u²/2) = 0.732275; NRd = 214.190 kN.
        var cg = EarthDesign.Check(w, S(new JsonObject { ["phiMethod"] = "annexG" }), [Set(foot, mid)], null, notes).Single(x => x.Key == "earth.vertical.middle");
        Assert.Equal(0.732275, Val(cg, "Φ"), 5);
        Assert.Equal(214.190, Val(cg, "NRd"), 2);
        // The other formats: φc = 0.6 → fd = 0.78 MPa, NRd(foot) = 0.844444 · 0.78 · 450 = 296.4 kN; FS = 4 → fd = 0.325, 123.5 kN.
        Assert.Equal(296.4, Val(EarthDesign.Check(w, S(new JsonObject { ["format"] = "capacityReduction", ["phiC"] = 0.6 }), [Set(foot)], null, notes).Single(x => x.Key == "earth.vertical.foot"), "NRd"), 2);
        Assert.Equal(123.5, Val(EarthDesign.Check(w, S(new JsonObject { ["format"] = "allowable", ["fs"] = 4 }), [Set(foot)], null, notes).Single(x => x.Key == "earth.vertical.foot"), "NRd"), 2);
        // A head with almost no load and a moment: e = 1/1 + 0.015 = 1.015 m > t/2 = 0.225 m, not a compression case (the
        // out-of-plane check takes it): not done, no utilisation.
        var outside = EarthDesign.Check(w, S(), [Set(new WallSection(1, 0, 0, 1, 0))], null, notes).Single(x => x.Key == "earth.vertical.foot");
        Assert.False(outside.Done);
        Assert.Equal(0, outside.Utilisation);
        // Without its factor a format checks nothing, and says so.
        var none = new List<string>();
        Assert.Empty(EarthDesign.Check(w, S(new JsonObject { ["format"] = "allowable" }), [Set(foot)], null, none));
        Assert.Contains(none, n => n.Contains("FS"));
    }

    [Fact]
    public void The_simplified_phi_of_the_public_worked_example_on_earth_blocks()
    {
        // Rischanek 2023 (TU Wien, repositum.tuwien.at), earth-block masonry: t = 0.37 m, h = 2.75 m, hef = 0.75 h = 2.0625 m,
        // with a = 0.85 and b = 0.0011 as that example takes them: Φs = 0.85 − 0.0011 · (2.0625/0.37)² = 0.81582 ≈ 0.82, as printed.
        // Its NRd (101.5 kN/m) is pending: the thesis applies a factor this test has not read (docs/plan-earth-buildings.md §2).
        Assert.Equal(0.82, EarthDesign.PhiSimplified(0.85, 0.0011, 0.75 * 2.75 / 0.37), 2);
        Assert.Equal(0.81582, EarthDesign.PhiSimplified(0.85, 0.0011, 0.75 * 2.75 / 0.37), 4);
    }

    [Fact]
    public void Coulomb_sliding_and_the_no_tension_block_by_hand()
    {
        // L = 2 m, t = 0.4 m, c = 0.05 MPa, μ = 0.5, γM = 2.0 (fd = 0.65 MPa for fc = 1.3), N = 80 kN.
        var w = new EarthWall(2, 0.4, 3, 1, 1.3, 0, 0.05, 0.5, 195, false);
        var s = S(new JsonObject { ["gammaM"] = 2.0 });
        List<Check> Run(EarthWall x, WallSection f, EarthSettings? st = null) => EarthDesign.Check(x, st ?? s, [Set(f)], null, []);
        // M = 20 kN·m: e = 0.25 m ≤ l/6 = 0.333 → lc = 2 m; σ = 80/(2·0.4) = 100 kPa = 0.1 MPa; τ = 0.05 + 0.5·0.1 = 0.1 MPa;
        // VRd = 0.1/2.0 · 1000 · 0.4 · 2 = 40 kN.
        var a = Run(w, new WallSection(80, 10, 20, 0, 0)).Single(x => x.Key == "earth.shear");
        Assert.Equal(2, Val(a, "lc"), 6);
        Assert.Equal(40, Val(a, "VRd"), 6);
        Assert.Equal(10 / 40.0, a.Utilisation, 6);
        // M = 60 kN·m: e = 0.75 m > l/6 → lc = 3 (1 − 0.75) = 0.75 m; σ = 80/(0.75·0.4)/1000 = 0.266667 MPa; τ = 0.183333 MPa;
        // VRd = 0.183333/2 · 1000 · 0.4 · 0.75 = 27.5 kN.
        var b = Run(w, new WallSection(80, 10, 60, 0, 0)).Single(x => x.Key == "earth.shear");
        Assert.Equal(0.75, Val(b, "lc"), 6);
        Assert.Equal(27.5, Val(b, "VRd"), 6);
        // On a damp-proof course μ = 0: τ = c = 0.05 MPa, VRd = 0.05/2 · 1000 · 0.4 · 2 = 20 kN.
        Assert.Equal(20, Val(Run(w with { DpcAtFoot = true }, new WallSection(80, 10, 20, 0, 0)).Single(x => x.Key == "earth.shear"), "VRd"), 6);
        // A cap of 0.06 MPa on τ: VRd = 0.06/2 · 1000 · 0.4 · 2 = 24 kN.
        Assert.Equal(24, Val(Run(w, new WallSection(80, 10, 20, 0, 0), S(new JsonObject { ["shearCap"] = 0.06 })).Single(x => x.Key == "earth.shear"), "VRd"), 6);
        // In-plane bending: x = N/(α fd t) = 80/(0.85 · 650 · 0.4) = 0.361991 m; MRd = 80 (2 − 0.361991)/2 = 65.5204 kN·m.
        var m = Run(w, new WallSection(80, 0, 30, 0, 0)).Single(x => x.Key == "earth.bending");
        Assert.Equal(0.361991, Val(m, "x"), 5);
        Assert.Equal(65.5204, Val(m, "MRd"), 3);
        // Out of plane per metre: n = 80/2 = 40 kN/m; x = 40/(0.85 · 650) = 0.072398 m; mRd = 40 (0.4 − 0.072398)/2 = 6.55204 kN·m/m.
        var o = Run(w, new WallSection(80, 0, 0, 3, 0)).Single(x => x.Key == "earth.outOfPlane");
        Assert.Equal(6.55204, Val(o, "mRd"), 4);
        Assert.Equal(3 / 6.55204, o.Utilisation, 4);
        // With a tested ft = 1.0 MPa the user lets count: Navier mRd = 1.0/2 · 1000 · 0.16/6 + 40 · 0.4/6 = 13.3333 + 2.6667 = 16 kN·m/m.
        var ot = Run(w with { Ft = 1.0 }, new WallSection(80, 0, 0, 3, 0), S(new JsonObject { ["useFt"] = true })).Single(x => x.Key == "earth.outOfPlane");
        Assert.Equal(16, Val(ot, "mRd"), 4);
        // Bearing: a beam 0.2 m wide on the 0.4 m wall, F = 30 kN; FRd = 0.65 · 1000 · 0.2 · 0.4 = 52 kN.
        var br = EarthDesign.Check(w, s, [Set(new WallSection(80, 0, 0, 0, 0))], [new EarthDesign.Bearing("Beam 1", 0.2, new Dictionary<string, double> { ["c1"] = 30 })], []).Single(x => x.Key == "earth.bearing");
        Assert.Equal(52, Val(br, "FRd"), 6);
        Assert.Equal(30 / 52.0, br.Utilisation, 6);
    }

    internal static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new AnalysisModule(), new EarthModule());

    static Entity Material(Fixture f, string name) => Materials.Find(f.Model, name)!;

    [Fact]
    public void An_earth_material_is_known_by_its_name_or_its_set_and_set_in_one_undo_step()
    {
        var f = F();
        var wt = f.Type("Rammed earth 450", ("Rammed earth", 0.45, true));
        var mat = Material(f, "Rammed earth");
        var sm = StructuralMaterials.Of(f.Model, mat);
        Assert.Equal("earth", sm.Kind);
        // Indicative until the user gives values: fc 0.9 MPa (Bui & Morel 2014's low end), E = K_E fc = 150 · 0.9 = 135 MPa.
        Assert.Equal(0.9e6, sm.Fc!.Value, 3);
        Assert.Equal(135e6, sm.E!.Value, 3);
        Assert.Contains("indicative", sm.Fc.Source);
        // Its own values: one undo step.
        var before = f.Model.Revision;
        f.Run("earth.setMaterial", new JsonObject { ["id"] = mat.Id, ["fc"] = 1.3, ["c"] = 0.05, ["mu"] = 0.5, ["density"] = 1900, ["technique"] = "rammedEarth" });
        sm = StructuralMaterials.Of(f.Model, Material(f, "Rammed earth"));
        Assert.Equal(1.3e6, sm.Fc!.Value, 3);
        Assert.Equal(195e6, sm.E!.Value, 3);
        Assert.Equal(1900, sm.Density!.Value, 6);
        Assert.Contains(MaterialFields.Of(Material(f, "Rammed earth")).Params, p => p.Pset == "Lapin_Earth" && p.Name == "fc");
        f.Session.Undo();
        Assert.Equal(0.9e6, StructuralMaterials.Of(f.Model, Material(f, "Rammed earth")).Fc!.Value, 3);
        Assert.Throws<CommandException>(() => f.Run("earth.setMaterial", new JsonObject { ["id"] = mat.Id, ["fc"] = 500 }));
        Assert.Throws<CommandException>(() => f.Run("earth.setMaterial", new JsonObject { ["id"] = mat.Id, ["technique"] = "straw" }));
        // Other names, and what is not earth.
        foreach (var (name, kind) in new[] { ("Adobe 40", "earth"), ("Chirpici", "earth"), ("Cob wall", "earth"), ("CSEB block", "earth"), ("Brick", "masonry"), ("Concrete C25/30", "concrete") })
            Assert.Equal(kind, StructuralMaterials.Of(f.Model, new Entity("x-" + name, IfcClass.Material, name, [])).Kind);
        _ = wt; _ = before;
    }

    [Fact]
    public void An_earth_material_without_a_colour_of_its_own_is_drawn_ochre_and_the_users_colour_wins()
    {
        // The earth-house film (06.12.2026): Lapin_Earth showed pale grey-white in 3D. The ochre is read, never written.
        var f = F();
        var wt = f.Type("Rammed earth 450", ("Rammed earth", 0.45, true));
        var mat = Material(f, "Rammed earth");
        Assert.True(mat.Str("color") is null or Materials.Placeholder);
        Assert.Equal(EarthMaterial.Colour, Materials.ColorOf(f.Model, mat.Id));
        var wall = f.Wall(0, 0, 4, 0, wt);
        Assert.Contains(f.Session.Geometry(wall)!.Parts, p => p.Material == mat.Id && p.Color == EarthMaterial.Colour);
        // Known by its set alone (a name that says nothing): ochre too; a material that is no earth keeps the grey.
        var plain = (string)f.Run("material.create", new JsonObject { ["name"] = "Wall core" })!["id"]!;
        Assert.Equal(Materials.Placeholder, Materials.ColorOf(f.Model, plain));
        f.Run("earth.setMaterial", new JsonObject { ["id"] = plain, ["technique"] = "cob" });
        Assert.Equal(EarthMaterial.Colour, Materials.ColorOf(f.Model, plain));
        Assert.Equal(Materials.Placeholder, Materials.ColorOf(f.Model, null));
        // The user's colour always wins, and nothing was written.
        Assert.True(Material(f, "Rammed earth").Str("color") is null or Materials.Placeholder);
        f.Run("material.update", new JsonObject { ["id"] = mat.Id, ["color"] = "#336699" });
        Assert.Equal("#336699", Materials.ColorOf(f.Model, mat.Id));
        Assert.Contains(f.Session.Geometry(wall)!.Parts, p => p.Material == mat.Id && p.Color == "#336699");
        // A material whose name gives its colour keeps it (concrete's grey).
        Assert.Equal(Materials.DefaultColor("Concrete C25/30"), Materials.ColorOf(new Entity("c", IfcClass.Material, "Concrete C25/30", [])));
    }

    [Fact]
    public void The_project_values_are_one_undo_step_and_refused_out_of_range()
    {
        var f = F();
        f.Run("earth.setProject", new JsonObject { ["format"] = "capacityReduction", ["phiC"] = 0.6, ["limits"] = new JsonObject { ["ht"] = 8, ["thickness"] = 0.3 } });
        var s = EarthSettings.Of(f.Model);
        Assert.Equal("capacityReduction", s.Format);
        Assert.Equal(8, s.Limits["ht"]);
        f.Run("earth.setProject", new JsonObject { ["limits"] = new JsonObject { ["ht"] = null } });
        Assert.False(EarthSettings.Of(f.Model).Limits.ContainsKey("ht"));
        Assert.True(EarthSettings.Of(f.Model).Limits.ContainsKey("thickness"));
        f.Session.Undo();
        Assert.Equal(8, EarthSettings.Of(f.Model).Limits["ht"]);
        Assert.Throws<CommandException>(() => f.Run("earth.setProject", new JsonObject { ["format"] = "eurocode" }));
        Assert.Throws<CommandException>(() => f.Run("earth.setProject", new JsonObject { ["gammaM"] = 0.5 }));
        Assert.Throws<CommandException>(() => f.Run("earth.setProject", new JsonObject { ["limits"] = new JsonObject { ["nope"] = 1 } }));
        var settings = f.Session.Query("earth.settings", [])!.AsObject();
        Assert.True((bool)settings["experimental"]!);
        Assert.Contains("no responsibility", (string)settings["notice"]!);
    }

    /// <summary>A 6 × 4 m rammed-earth house: walls 0.45 m on a 0.5 m concrete plinth zone, a 0.25 m ring-beam zone, 3 m high, a cross wall at x = 3, a window, a floor.</summary>
    static (Fixture F, List<string> Walls, string Window) House()
    {
        var f = F();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Rammed earth 450 on concrete plinth",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Rammed earth", ["thickness"] = 0.45, ["core"] = true }),
            ["zones"] = new JsonArray(
                new JsonObject { ["name"] = "Plinth", ["role"] = "concrete", ["height"] = 0.5, ["material"] = "Concrete C25/30" },
                new JsonObject { ["name"] = "Earth", ["role"] = "masonry", ["height"] = "rest", ["material"] = "Rammed earth" },
                new JsonObject { ["name"] = "Bond beam", ["role"] = "ringBeam", ["height"] = 0.25, ["material"] = "Reinforced concrete" }),
        })!["id"]!;
        (double, double)[] o = [(0, 0), (6, 0), (6, 4), (0, 4)];
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(o[i].Item1, o[i].Item2, o[(i + 1) % 4].Item1, o[(i + 1) % 4].Item2, type, height: 3.0)).ToList();
        walls.Add(f.Wall(3, 0, 3, 4, type, height: 3.0));
        var win = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["x"] = 1.5, ["y"] = 0 })!["id"]!;
        var pts = new JsonArray(o.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2)).ToArray());
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts });
        return (f, walls, win);
    }

    [Fact]
    public void The_prescriptive_rules_are_measured_on_a_small_house_by_hand()
    {
        var (f, walls, _) = House();
        f.Run("earth.setProject", new JsonObject { ["bondBeam"] = true, ["limits"] = new JsonObject { ["ht"] = 6, ["lt"] = 10, ["plinth"] = 0.3, ["wallDensity"] = 10 } });
        var (rows, density, _) = EarthRules.Of(f.Model, f.Session.Reader.Services);
        Assert.Equal(5, rows.Count);
        double R(string wall, string key) => rows.Single(r => r.Id == wall).Rules.Single(x => x.Key == key).Value!.Value;
        bool? Ok(string wall, string key) => rows.Single(r => r.Id == wall).Rules.Single(x => x.Key == key).Ok;
        // h = 3.0 − 0.25 (the ring-beam zone) = 2.75 m; h/t = 2.75/0.45 = 6.1111 > 6: fails.
        Assert.Equal(6.1111, R(walls[0], "ht"), 4);
        Assert.False(Ok(walls[0], "ht"));
        // L/t: the long wall braced at its ends and by the cross wall at x = 3: L = 3 m, 3/0.45 = 6.6667; the end walls (4 m) braced at both ends: 8.8889.
        Assert.Equal(6.6667, R(walls[0], "lt"), 4);
        Assert.Equal(8.8889, R(walls[1], "lt"), 4);
        Assert.True(Ok(walls[0], "lt"));
        // The plinth zone 0.5 m ≥ 0.3; the bond beam found (its ring-beam zone).
        Assert.Equal(0.5, R(walls[0], "plinth"), 6);
        Assert.True(Ok(walls[0], "plinth"));
        Assert.Equal(1, R(walls[0], "bondBeam"));
        Assert.True(Ok(walls[0], "bondBeam"));
        // Openings on the front wall: one window centred at 1.5 m of width w: ratio w/6, to the corner 1.5 − w/2.
        var w = R(walls[0], "openingWidth");
        Assert.True(w > 0.3 && w < 3, $"{w}");
        Assert.Equal(w / 6, R(walls[0], "openingRatio"), 6);
        Assert.Equal(1.5 - w / 2, R(walls[0], "cornerDistance"), 6);
        // Wall density: X: 2 walls · 6 · 0.45 = 5.4 m², Y: 3 walls · 4 · 0.45 = 5.4 m², over the floor's 24 m²: 22.5 % each.
        var d = Assert.Single(density);
        Assert.Equal(24, d.Floor, 6);
        Assert.Equal(5.4, d.AreaX, 6);
        Assert.Equal(5.4, d.AreaY, 6);
        Assert.Equal(22.5, R(walls[0], "wallDensity"), 6);
        Assert.True(Ok(walls[1], "wallDensity"));
        // The thickness has no limit here: measured, no verdict.
        Assert.Null(Ok(walls[0], "thickness"));
    }

    [Fact]
    public void An_earth_cantilever_wall_is_checked_over_the_analysis_and_listed_in_its_walls_table()
    {
        // As the masonry cantilever (DesignRunTests): a rammed-earth wall 3 m long, 6 m high, 0.45 m, on a strip footing, its
        // own weight: at the foot N = ρ g t L H = 1900 · 9.80665 · 0.45 · 3 · H / 1000 kN.
        var f = F();
        var wt = f.Type("Rammed earth 450", ("Rammed earth", 0.45, true));
        f.Run("earth.setMaterial", new JsonObject { ["id"] = Material(f, "Rammed earth").Id, ["fc"] = 1.3, ["c"] = 0.05, ["mu"] = 0.5, ["density"] = 1900 });
        var w = f.Wall(0, 0, 3, 0, wt, height: 6);
        f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0 });
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setOptions", new JsonObject { ["meshSize"] = 0.5 });
        var a = AnalysisRun.Of(f.Session.Reader);
        Assert.True(a.Ok, string.Join("\n", a.Notes));
        Assert.Contains(a.Notes, n => n.StartsWith("Earth walls as shells"));
        var p = a.Problem.Problem;
        var shells = Enumerable.Range(0, p.Shells.Count).ToList();
        var height = shells.SelectMany(s => p.Shells[s].Nodes).Max(n => p.Nodes[n].Z) - shells.SelectMany(s => p.Shells[s].Nodes).Min(n => p.Nodes[n].Z);
        var cuts = WallForces.Cuts(p, shells, p.Shells[0].Ex);
        var ci = a.Solution!.Cases.FindIndex(c => c.Id == LoadCaseTests.IdOf(f, "G1"));
        var loads = p.Cases[ci].Surface.GroupBy(x => x.Shell).ToDictionary(x => x.Key, x => x.Aggregate(Lapin.Geometry.Vec3.Zero, (s, y) => s + y.Q));
        var foot = WallForces.Of(p, cuts[0], a.Solution.Cases[ci].U, s => loads.TryGetValue(s, out var q) ? q : default, s => p.Shells[s].GlobalStiffness());
        Assert.Equal(1900 * 9.80665 * 0.45 * 3 * height / 1000, foot.N, 4);
        // analysis.checks lists it (so the plan and 3D colour it by utilisation), analysis.walls with its resistances.
        var checks = f.Session.Query("analysis.checks", [])!.AsObject();
        var row = checks["walls"]!.AsArray().Single(x => (string?)x!["sourceId"] == w)!;
        Assert.Equal("earth", (string?)row["material"]);
        Assert.True((double)row["utilisation"]! > 0);
        var walls = f.Session.Query("analysis.walls", [])!.AsObject();
        var wr = walls["storeys"]!.AsArray()[0]!["walls"]!.AsArray()[0]!;
        Assert.True((double)wr["NRd"]! > 0 && (double)wr["VRd"]! > 0);
        // earth.check: the rules and the checks of the one wall, its foot's NRd = Φ fd l t with the user's default γM 2.0.
        var e = f.Session.Query("earth.check", new JsonObject { ["id"] = w })!.AsObject();
        Assert.Contains("no responsibility", (string)e["notice"]!);
        var ew = e["walls"]!.AsArray().Single()!;
        var vf = ew["checks"]!.AsArray().Single(x => (string?)x!["key"] == "earth.vertical.foot")!;
        double V(string n) => (double)vf["values"]!.AsArray().Single(v => (string?)v!["name"] == n)!["value"]!;
        Assert.Equal(V("Φ") * 0.65 * 1000 * 3 * 0.45, V("NRd"), 0); // Φ is rounded to 4 places in the reply
        Assert.Contains(ew["checks"]!.AsArray(), x => (string?)x!["key"] == "earth.shear");
        Assert.NotEmpty(ew["rules"]!.AsArray());
        // The schedule for sheets: one row and the notice.
        var grid = f.Session.Reader.Services.All<IScheduleSource>().Single(x => x.Kind == "earthWalls").Grid(f.Session.Reader);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Contains("no responsibility", grid.Rows[^1][0]);
    }

    [Fact]
    public void Without_the_module_an_earth_wall_is_left_unchecked_and_masonry_is_as_before()
    {
        // A product without earth: the brick wall's checks unchanged, an earth wall not in the walls checked.
        new EarthModule().Register(new NullRegistry()); // the kind registered in this process, as another session would
        var f = LoadCaseTests.F();
        var wt = f.Type("Adobe 400", ("Adobe", 0.40, true));
        var w = f.Wall(0, 0, 3, 0, wt, height: 3);
        f.Run("element.setParam", new JsonObject { ["id"] = w, ["pset"] = "Pset_WallCommon", ["name"] = "LoadBearing", ["value"] = true });
        f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 3, ["y2"] = 0 });
        f.Run("analysis.defaultCases", []);
        var checks = f.Session.Query("analysis.checks", [])!.AsObject();
        Assert.DoesNotContain(checks["walls"]!.AsArray(), x => (string?)x!["sourceId"] == w);
        Assert.Contains(checks["notes"]!.AsArray(), n => ((string?)n)!.Contains("earth"));
    }

    sealed class NullRegistry : IModuleRegistry
    {
        public void Class(ClassDescriptor descriptor) { }
        public void Command(string name, string label, CommandHandler handler) { }
        public void Query(string name, QueryHandler handler) { }
        public void Geometry(string ifcClass, GeometryProducer producer) { }
        public void Quantities(string ifcClass, QuantityProducer producer) { }
        public void Cutter(string ifcClass, int priority, EnvelopeProducer? envelope) { }
        public void PathElement(string ifcClass, PathFrame frame) { }
        public void Catalog(string name, JsonNode data) { }
        public void Service<T>(T implementation) where T : class { }
        public void Override(string command, CommandOverride handler) { }
        public void OverrideQuery(string query, QueryOverride handler) { }
        public void HostOnly(string name) { }
    }
}
