using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.ProfileLibraries;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 420 (docs/plan-curtain-unified.md, decision 1690): one grid vocabulary for curtain walls and curtain systems, stages U0–U3.
/// U0 pins what exists (a louvre window in a cell, a boundary frame's own profile, a sunshade refused on a curtain window); U1 turns and
/// profiles every member role (the boundary and edge rails, the role keys boundary, sill and head, a system's edge, hole and post keys,
/// a curtain wall's own louvre angle and its open area ratio); U2 a fixed louvre bank as a cell's panel kind, laid by
/// <see cref="LouvreBanks"/>, in walls and systems; U3 operable sashes and louvres as curtain windows filling their cells, and a light of
/// any window type as a cell's window.
/// </summary>
public class CurtainUnifiedTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-cw-unified").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static JsonArray Arr(params string[] keys) => new(keys.Select(k => (JsonNode)k).ToArray());
    static JsonArray Pts(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    static string WallType(Fixture f, JsonObject spec, string name = "CW") =>
        (string)f.Run("architecture.createCurtainWallType", new JsonObject { ["name"] = name, ["spec"] = spec })!["id"]!;

    static string Wall(Fixture f, string type, double length, double height, double y = 0) =>
        (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = y, ["x2"] = length, ["y2"] = y, ["height"] = height, ["typeId"] = type })!["id"]!;

    static (Vec3 A, Vec3 B) Box(Fixture f, string id, string key) => Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == key).Solid)!.Value;
    static List<GeometryPart> Parts(Fixture f, string id, string prefix) => f.Session.Geometry(id)!.Parts.Where(p => p.Key != null && p.Key.StartsWith(prefix, StringComparison.Ordinal)).ToList();
    static double Q(Fixture f, string id, string set, string name) => f.Session.Quantities(id).Single(s => s.Name == set).Quantities.Single(q => q.Name == name).Value;

    static JsonObject Used(Fixture f, SectionProfile p) => (JsonObject)f.Run("profiles.use", new JsonObject { ["profile"] = p.ToJson(), ["library"] = "Alu" })!["section"]!.DeepClone();

    static SectionProfile Rect(string name, double b, double h) => new()
    {
        Name = name, Kind = "outline", Material = "aluminium", B = b, H = h,
        Rings = [new Vec2[] { new(-b / 2, -h / 2), new(b / 2, -h / 2), new(b / 2, h / 2), new(-b / 2, h / 2) }],
    };

    /// <summary>A channel 60 wide and 120 deep, 5 mm thick: open on one side.</summary>
    static SectionProfile Channel() => new()
    {
        Name = "U 60x120", Kind = "outline", Material = "aluminium", B = 0.06, H = 0.12,
        Rings = [new Vec2[] { new(-0.03, -0.06), new(0.03, -0.06), new(0.03, -0.055), new(-0.025, -0.055), new(-0.025, 0.055), new(0.03, 0.055), new(0.03, 0.06), new(-0.03, 0.06) }],
    };

    // ─── U0: what exists, pinned ──────────────────────────────────────────

    [Fact]
    public void U0_a_louvre_window_fills_the_lower_cell_of_a_one_bay_curtain_wall_as_a_real_ifc_window_with_its_blades()
    {
        var f = F();
        // 1.2 × 2.4 m, one bay, a transom at 1.2 m.
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[1.2]}""") });
        var id = Wall(f, type, 1.2, 2.4);
        var window = (string)f.Run("architecture.addCurtainWindow", new JsonObject
        {
            ["id"] = id, ["keys"] = Arr("panel:0:0"), ["window"] = new JsonObject { ["operation"] = "louvre" }, ["fit"] = true,
        })!["ids"]![0]!;
        Assert.Equal(IfcClass.Window, f.Model.Get(window)!.Class);
        var spec = Openings.SpecOf(f.Model, window)!;
        Assert.Equal("louvre", Assert.Single(Joinery.Normalised(spec)).Operation);
        // Its cell between the members' faces: 1.1 × 1.125 m.
        Assert.Equal(1.1, spec.Width, 6);
        Assert.Equal(1.125, spec.Height, 6);
        var parts = f.Session.Geometry(window)!.Parts;
        Assert.Contains(parts, p => p.Key == "blade");
        Assert.Contains(parts, p => p.Key == "carrier");
        Assert.DoesNotContain("panel:0:0", f.Session.Geometry(id)!.Parts.Select(p => p.Key));
        var path = Path.Combine(_dir, "u0-louvre.ifc");
        IfcExport.Write(f.Session, path);
        var text = File.ReadAllText(path);
        Assert.Contains("IFCWINDOW(", text);
        Assert.Contains(".OTHEROPERATION.", text);
        Assert.Matches("'PanelOperations',\\$,IFCLABEL\\('LOUVRE'\\)", text);
    }

    [Fact]
    public void U0_a_boundary_frame_s_own_profile_reaches_the_end_members_bodies()
    {
        var f = F();
        var mullion = Used(f, Rect("ALU 50x100", 0.05, 0.1));
        var boundary = Used(f, Rect("ALU 80x150", 0.08, 0.15));
        var type = WallType(f, new JsonObject
        {
            ["u"] = JsonNode.Parse("""{"mode":"count","count":3}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}"""),
            ["mullion"] = new JsonObject { ["profile"] = mullion }, ["boundary"] = new JsonObject { ["profile"] = boundary },
        });
        var id = Wall(f, type, 4.5, 3);
        var (a, b) = Box(f, id, "mullion:0");
        Assert.Equal(0.08, b.X - a.X, 6);
        Assert.Equal(0.15, b.Y - a.Y, 6);
        Assert.Equal(0, a.X, 6);
        var (c, d) = Box(f, id, "mullion:3");
        Assert.Equal(0.08, d.X - c.X, 6);
        Assert.Equal(4.5, d.X, 6);
        // An inner mullion keeps the mullion's.
        var (e, g) = Box(f, id, "mullion:1");
        Assert.Equal(0.05, g.X - e.X, 6);
        Assert.Equal(0.1, g.Y - e.Y, 6);
        // Its own volume: the boundary's area up the wall's height.
        Assert.Equal(0.08 * 0.15 * 3, Measure.Volume(f.Session.Geometry(id)!.Parts.Single(p => p.Key == "mullion:0").Solid), 6);
    }

    [Fact]
    public void U0_a_sunshade_on_a_curtain_window_is_refused_today()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":2}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") });
        var id = Wall(f, type, 3, 3);
        var window = (string)f.Run("architecture.addCurtainWindow", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0") })!["ids"]![0]!;
        // A curtain cell's window has no opening element: no sunshade stands on it until stage U5 teaches sunshades the cell.
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.addSunshade", new JsonObject { ["hostId"] = window, ["kind"] = "canopy" }));
        Assert.Contains("no wall", e.Message);
    }

    // ─── U1: rotation and profile on every member role ────────────────────

    [Fact]
    public void U1_a_boundary_turned_a_quarter_turn_swaps_the_end_members_width_and_depth()
    {
        var f = F();
        var type = WallType(f, new JsonObject
        {
            ["u"] = JsonNode.Parse("""{"mode":"count","count":3}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}"""),
            ["boundary"] = new JsonObject { ["width"] = 0.05, ["depth"] = 0.15, ["place"] = new JsonObject { ["rotate"] = 90 } },
        });
        var id = Wall(f, type, 4.5, 3);
        var (a, b) = Box(f, id, "mullion:0");
        Assert.Equal(0.15, b.X - a.X, 6);
        Assert.Equal(0.05, b.Y - a.Y, 6);
        // The bottom and top members (the boundary's, no edge rails) turn too; the inner mullions do not.
        var (s0, s1) = Box(f, id, "transom:0:0");
        Assert.Equal(0.15, s1.Z - s0.Z, 6);
        var (m0, m1) = Box(f, id, "mullion:1");
        Assert.Equal(0.05, m1.X - m0.X, 6);
        Assert.Equal(0.15, m1.Y - m0.Y, 6);
        // The edge rails' own place: the bottom and top turn by theirs, the end members by the boundary's.
        var spec = CurtainWalls.SpecOf(f.Model, f.Model.Get(type)!).ToJson();
        spec["edgeRails"] = new JsonObject { ["width"] = 0.05, ["depth"] = 0.15 };
        f.Run("architecture.updateCurtainWallType", new JsonObject { ["id"] = type, ["spec"] = spec });
        var (t0, t1) = Box(f, id, "transom:0:0");
        Assert.Equal(0.05, t1.Z - t0.Z, 6);
        Assert.Equal(0.15, Box(f, id, "mullion:0").B.X - Box(f, id, "mullion:0").A.X, 6);
        Assert.Equal(new JsonObject { ["width"] = 0.05, ["depth"] = 0.15, ["place"] = new JsonObject { ["rotate"] = 90 } }.ToJsonString(),
            CurtainWalls.SpecOf(f.Model, f.Model.Get(type)!).ToJson()["boundary"]!.ToJsonString());
    }

    [Fact]
    public void U1_the_boundary_role_turns_the_four_sides_and_a_key_on_one_side_wins()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":3}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":2}""") });
        var id = Wall(f, type, 4.5, 3);
        string[] sides = ["mullion:0", "mullion:3", "transom:0:0", "transom:2:2"];
        var before = sides.ToDictionary(k => k, k => Box(f, id, k));
        var inner = Box(f, id, "mullion:1");
        f.Run("architecture.setCurtainMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("boundary"), ["place"] = new JsonObject { ["rotate"] = 15 } });
        foreach (var k in sides) Assert.NotEqual(before[k], Box(f, id, k));
        // A turned mullion 50 × 150 stands 0.05 cos 15° + 0.15 sin 15° along and 0.05 sin 15° + 0.15 cos 15° across.
        var (a, b) = Box(f, id, "mullion:0");
        var r = 15 * Math.PI / 180;
        Assert.Equal(0.05 * Math.Cos(r) + 0.15 * Math.Sin(r), b.X - a.X, 6);
        Assert.Equal(0.05 * Math.Sin(r) + 0.15 * Math.Cos(r), b.Y - a.Y, 6);
        Assert.Equal(inner, Box(f, id, "mullion:1"));
        // A key on one side wins over the role.
        f.Run("architecture.setCurtainMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("mullion:3"), ["place"] = new JsonObject { ["rotate"] = 90 } });
        var (c, d) = Box(f, id, "mullion:3");
        Assert.Equal(0.15, d.X - c.X, 6);
        Assert.Equal((a, b).ToString(), Box(f, id, "mullion:0").ToString());
        // Sill and head: the bottom and the top members only.
        f.Run("architecture.setCurtainMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("boundary", "mullion:3"), ["clear"] = true });
        Assert.Equal(before["mullion:0"], Box(f, id, "mullion:0"));
        f.Run("architecture.setCurtainMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("sill"), ["place"] = new JsonObject { ["rotate"] = 90 } });
        Assert.Equal(0.15, Box(f, id, "transom:1:0").B.Z - Box(f, id, "transom:1:0").A.Z, 6);
        Assert.Equal(before["transom:2:2"], Box(f, id, "transom:2:2"));
        Assert.Equal(before["mullion:0"], Box(f, id, "mullion:0"));
        // The members' query says each piece's side and whether its style is its own.
        var q = (JsonObject)f.Session.Query("architecture.curtainMembers", new JsonObject { ["id"] = id })!;
        var pieces = q["pieces"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal("bottom", (string?)pieces.Single(p => (string)p["key"]! == "transom:1:0")["side"]);
        Assert.Equal("start", (string?)pieces.Single(p => (string)p["key"]! == "mullion:0")["side"]);
        Assert.Null(pieces.Single(p => (string)p["key"]! == "mullion:1")["side"]);
        Assert.True((bool)pieces.Single(p => (string)p["key"]! == "transom:1:0")["own"]!);
        Assert.False((bool)pieces.Single(p => (string)p["key"]! == "transom:1:2")["own"]!);
    }

    [Fact]
    public void U1_a_curtain_wall_s_own_louvre_angle_turns_its_transoms_and_gives_the_open_area_ratio()
    {
        var f = F();
        // No edge members, no inner mullion: five transoms 3 m long, 50 × 150, every cell open.
        var type = WallType(f, new JsonObject
        {
            ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[0.5,1.0,1.5,2.0,2.5]}"""), ["edge"] = false,
        });
        var id = Wall(f, type, 3, 3);
        var empty = (string)f.Run("architecture.createCurtainPanelType", new JsonObject { ["name"] = "Open", ["panel"] = new JsonObject { ["kind"] = "empty" } })!["id"]!;
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel"), ["typeId"] = empty });
        Assert.DoesNotContain(f.Session.Quantities(id).Single(s => s.Name == "Lapin_CurtainWallParts").Quantities, q => q.Name == "OpenAreaRatio" && q.Value < 0.9);
        var flat = Box(f, id, "transom:0:1");
        Assert.Equal(0.05, flat.B.Z - flat.A.Z, 6);
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["louvre"] = 30 });
        Assert.Equal(30, f.Model.Get(id)!.Num("louvre"), 9);
        var r = 30 * Math.PI / 180;
        foreach (var k in new[] { "transom:0:1", "transom:0:3", "transom:0:5" })
        {
            var (a, b) = Box(f, id, k);
            Assert.Equal(0.05 * Math.Cos(r) + 0.15 * Math.Sin(r), b.Z - a.Z, 6);
            Assert.Equal(0.05 * Math.Sin(r) + 0.15 * Math.Cos(r), b.Y - a.Y, 6);
        }
        // The system's formula: 1 − what the members cover seen square to the wall over its area.
        var cover = 5 * 3 * (0.05 * Math.Cos(r) + 0.15 * Math.Sin(r));
        Assert.Equal(1 - cover / 9, Q(f, id, "Lapin_CurtainWallParts", "OpenAreaRatio"), 6);
        // On the mullions instead; 0 takes it off.
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["louvre"] = 30, ["louvreOn"] = "mullion" });
        Assert.Equal(flat, Box(f, id, "transom:0:1"));
        f.Run("architecture.updateCurtainWall", new JsonObject { ["id"] = id, ["louvre"] = 0 });
        Assert.Null(f.Model.Get(id)!.Attrs["louvre"]);
        Assert.Null(f.Model.Get(id)!.Attrs["louvreOn"]);
    }

    [Fact]
    public void U1_a_curtain_system_s_edge_takes_a_channel_profile_and_its_posts_a_profile_of_their_own()
    {
        var f = F();
        var spec = CurtainSpec.Default with { U = new CurtainGrid("max", Spacing: 1), V = new CurtainGrid("max", Spacing: 1) };
        var type = (string)f.Run("architecture.createCurtainSystemType", new JsonObject
        {
            ["spec"] = spec.ToJson(), ["system"] = new JsonObject { ["use"] = "glazing", ["posts"] = new JsonObject { ["size"] = 0.1 } },
        })!["id"]!;
        var id = (string)f.Run("architecture.addCurtainSystem", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts((0, 0), (4, 0), (4, 3), (0, 3)), ["baseHeight"] = 3, ["typeId"] = type })!["id"]!;
        var edges = Parts(f, id, "edge:").Select(p => p.Key!).Order().ToList();
        Assert.Equal(4, edges.Count);
        var other = edges[1];
        var otherBefore = Measure.Volume(f.Session.Geometry(id)!.Parts.Single(p => p.Key == other).Solid);
        var otherBox = Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == other).Solid)!.Value;
        var channel = Used(f, Channel());
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("edge:2"), ["profile"] = channel });
        var part = f.Session.Geometry(id)!.Parts.Single(p => p.Key == "edge:2");
        // The channel's area along the edge (the edge's members' middle line, 4 m less the corners' mitres).
        var area = Math.Abs(Polygon2.SignedArea(Channel().Rings![0]));
        var length = Measure.Volume(part.Solid) / area;
        Assert.InRange(length, 3.8, 4.0);
        Assert.True(Topology.IsManifold(part.Solid));
        Assert.Equal(otherBefore, Measure.Volume(f.Session.Geometry(id)!.Parts.Single(p => p.Key == other).Solid), 9);
        // The role: every boundary member turned; a post its own profile.
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("edge"), ["place"] = new JsonObject { ["rotate"] = 90 } });
        Assert.NotEqual(otherBox, Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == other).Solid)!.Value);
        var post = Parts(f, id, "post:").First().Key!;
        var round = Used(f, Rect("SHS 80", 0.08, 0.08));
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = Arr(post), ["profile"] = round });
        var (pa, pb) = Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == post).Solid)!.Value;
        Assert.Equal(0.08, pb.X - pa.X, 6);
        Assert.Equal(0.08, pb.Y - pa.Y, 6);
        // An unknown key is refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = Arr("edge:9"), ["place"] = new JsonObject { ["rotate"] = 10 } }));
    }

    // ─── U2: a fixed louvre bank as a cell panel kind ─────────────────────

    static string LouvrePanel(Fixture f, JsonObject? louvre = null) =>
        (string)f.Run("architecture.createCurtainPanelType", new JsonObject
        {
            ["name"] = "Louvre", ["panel"] = new JsonObject { ["kind"] = "louvre", ["louvre"] = louvre ?? new JsonObject { ["blade"] = "glass", ["width"] = 0.152, ["overlap"] = 0.012 } },
        })!["id"]!;

    [Fact]
    public void U2_a_louvre_panel_lays_the_bank_louvre_banks_lays_for_the_same_rectangle()
    {
        var f = F();
        // One bay 1.1 m long, 1.3 m high: the cell 1.0 × 1.2 m between the 50 mm members' faces.
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") });
        var id = Wall(f, type, 1.1, 1.3);
        var panel = LouvrePanel(f);
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0"), ["typeId"] = panel });
        var ps = CurtainPanelSpec.From(f.Model.Get(panel)!.Attrs["panel"]);
        Assert.Equal("louvre", ps.Kind);
        var bank = LouvreBanks.Layout(CurtainLouvres.SpecFor(ps), new CellRect(0.05, 1.05, 0.05, 1.25));
        var blades = Parts(f, id, "panel:0:0:blade:");
        Assert.Equal(bank.Count, blades.Count);
        Assert.Equal(8, bank.Count);
        var pivots = blades.Select(p => { var (a, b) = Measure.Bounds(p.Solid)!.Value; return Math.Round((a.Z + b.Z) / 2, 6); }).Order().ToList();
        Assert.Equal(bank.Pivots.Select(z => Math.Round(z, 6)).ToList(), pivots);
        // Each blade its true section between the carriers.
        var one = blades.First();
        Assert.Equal(bank.Width * bank.Thickness * bank.Length, Measure.Volume(one.Solid), 6);
        Assert.Equal(2, Parts(f, id, "panel:0:0:carrier:").Count);
        Assert.DoesNotContain("panel:0:0", f.Session.Geometry(id)!.Parts.Select(p => p.Key));
        Assert.Equal(new PartIfcClass("IfcMember", "USERDEFINED", "LOUVRE"), one.Ifc);
        // The cells' read-out: its blades and free area.
        var cells = (JsonObject)f.Session.Query("architecture.curtainCells", new JsonObject { ["id"] = id })!;
        var cell = cells["cells"]!.AsArray().OfType<JsonObject>().Single(c => (string)c["key"]! == "panel:0:0");
        Assert.Equal(8, (int)cell["louvre"]!["blades"]!);
        // Quantities: the louvre panel's blades and free area, none counted as glass.
        Assert.Equal(8, Q(f, id, "Lapin_CurtainWallParts", "LouvreBlades"));
        Assert.Equal(0, Q(f, id, "Lapin_CurtainWallParts", "Panels"));
        Assert.Equal(bank.Length * 7 * bank.Gap, Q(f, id, "Lapin_CurtainWallParts", "LouvreFreeArea"), 6);
    }

    [Fact]
    public void U2_a_louvre_panel_s_plan_cuts_a_blade_through_its_section_at_lod_300()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") });
        var id = Wall(f, type, 1.1, 2.6);
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0"), ["typeId"] = LouvrePanel(f) });
        var ps = CurtainPanelSpec.From(f.Model.Get(f.Model.OfClass(CurtainCells.PanelTypeClass).Single().Id)!.Attrs["panel"]);
        var bank = LouvreBanks.Layout(CurtainLouvres.SpecFor(ps), new CellRect(0.05, 1.05, 0.05, 2.55));
        var expected = bank.Pivots.Count(z => LouvreBanks.Cut(bank, z, Openings.PlanCut) is { } c && c.Y1 - c.Y0 > 1e-9);
        Assert.True(expected >= 1);
        var plan = f.Session.Geometry(id)!.Plan!;
        var fine = plan.Where(p => p.MinDetail == PlanDetail.Fine).ToList();
        Assert.Equal(expected, fine.Count);
        // Closed glass blades: the cut is the blade's section, as deep as it stands across the wall.
        var cut = fine[0];
        var across = cut.Points.Max(q => q.Y) - cut.Points.Min(q => q.Y);
        var c0 = bank.Pivots.Select(z => LouvreBanks.Cut(bank, z, Openings.PlanCut)).OfType<(double Y0, double Y1)>().First();
        Assert.Equal(c0.Y1 - c0.Y0, across, 6);
        // Coarser: the front and back of the blades' sweep.
        Assert.Equal(2, plan.Count(p => p.MaxDetail == PlanDetail.Medium));
    }

    [Fact]
    public void U2_louvre_blades_are_ifc_members_whose_global_ids_stay_when_a_mullion_moves_elsewhere()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":4}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") });
        var id = Wall(f, type, 6, 2.4);
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0"), ["typeId"] = LouvrePanel(f) });
        static List<string> Louvres(string text) => System.Text.RegularExpressions.Regex.Matches(text, @"IFCMEMBER\('([^']+)'[^;]*\.USERDEFINED\.\)").Select(m => m.Value).Where(v => v.Contains("'LOUVRE'")).Select(v => v[11..33]).Order().ToList();
        var p1 = Path.Combine(_dir, "u2-a.ifc");
        IfcExport.Write(f.Session, p1);
        var first = Louvres(File.ReadAllText(p1));
        Assert.Equal(Parts(f, id, "panel:1:0:blade:").Count, first.Count);
        Assert.Contains("IFCMEMBER(", File.ReadAllText(p1));
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "3", ["at"] = 4.8 });
        var p2 = Path.Combine(_dir, "u2-b.ifc");
        IfcExport.Write(f.Session, p2);
        Assert.Equal(first, Louvres(File.ReadAllText(p2)));
    }

    [Fact]
    public void U2_a_gable_cell_clips_its_top_blades_and_a_system_cell_takes_the_same_panel_type()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[1.0]}""") });
        var id = Wall(f, type, 2, 3);
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["id"] = id, ["top"] = new JsonArray(new JsonArray(0, 2), new JsonArray(2, 3)) });
        var panel = LouvrePanel(f);
        var top = f.Session.Geometry(id)!.Parts.Select(p => p.Key!).First(k => k.StartsWith("panel:") && k.EndsWith(":top"));
        f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr(top), ["typeId"] = panel });
        var blades = Parts(f, id, top + ":blade:").Select(p => (Bounds: Measure.Bounds(p.Solid)!.Value, p)).OrderBy(x => x.Bounds.Min.Z).ToList();
        Assert.True(blades.Count >= 2);
        var lowest = blades[0].Bounds.Max.X - blades[0].Bounds.Min.X;
        var highest = blades[^1].Bounds.Max.X - blades[^1].Bounds.Min.X;
        Assert.True(highest < lowest - 0.1, $"the top blade ({highest}) is cut shorter than the lowest ({lowest})");
        foreach (var b in blades) Assert.True(Topology.IsManifold(b.p.Solid));

        // A curtain system's cell takes the same curtain panel type.
        var sysType = (string)f.Run("architecture.createCurtainSystemType", new JsonObject
        {
            ["spec"] = (CurtainSpec.Default with { U = new CurtainGrid("max", Spacing: 1.2), V = new CurtainGrid("max", Spacing: 1.2) }).ToJson(),
            ["system"] = new JsonObject { ["use"] = "glazing" },
        })!["id"]!;
        var sys = (string)f.Run("architecture.addCurtainSystem", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts((10, 0), (13.6, 0), (13.6, 2.4), (10, 2.4)), ["pitch"] = 20, ["typeId"] = sysType })!["id"]!;
        var cell = CurtainSystems.LayoutOf(f.Model, f.Model.Get(sys)!)!.Pieces.First(p => p.Role == "panel").Key;
        f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = sys, ["keys"] = Arr(cell), ["typeId"] = panel });
        Assert.True(Parts(f, sys, cell + ":blade:").Count >= 2);
        Assert.Equal(2, Parts(f, sys, cell + ":carrier:").Count);
        Assert.DoesNotContain(cell, f.Session.Geometry(sys)!.Parts.Select(p => p.Key));
        Assert.True(Q(f, sys, "Lapin_CurtainSystemParts", "LouvreBlades") >= 2);
        // Back to the type's infill.
        f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = sys, ["keys"] = Arr(cell), ["kind"] = null });
        Assert.Contains(cell, f.Session.Geometry(sys)!.Parts.Select(p => p.Key));
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = sys, ["keys"] = Arr(cell), ["typeId"] = "nope" }));
    }

    [Fact]
    public void U2_a_cell_too_small_for_two_blades_is_refused()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":1}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[0.3]}""") });
        var id = Wall(f, type, 1.1, 2.4);
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainPanels", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:0:0"), ["typeId"] = LouvrePanel(f) }));
        Assert.Contains("blade", e.Message);
        Assert.Throws<CommandException>(() => f.Run("architecture.createCurtainPanelType", new JsonObject { ["panel"] = new JsonObject { ["kind"] = "louvre", ["louvre"] = new JsonObject { ["width"] = 0.9 } } }));
    }

    // ─── U3: operable sashes and louvres as cell windows ──────────────────

    [Fact]
    public void U3_a_sash_in_two_cells_makes_one_window_type_and_two_windows_filling_them_that_follow_a_moved_line()
    {
        var f = F();
        var type = WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":4}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[2.2]}""") });
        var id = Wall(f, type, 6, 3);
        JsonObject Sash(string key) => new()
        {
            ["id"] = id, ["keys"] = Arr(key), ["fit"] = true, ["window"] = new JsonObject { ["lights"] = 1, ["operation"] = "side-left", ["reuse"] = true },
        };
        var w1 = (string)f.Run("architecture.addCurtainWindow", Sash("panel:1:1"))!["ids"]![0]!;
        var w2 = (string)f.Run("architecture.addCurtainWindow", Sash("panel:2:1"))!["ids"]![0]!;
        var t1 = f.Model.RelatingOf(w1, IfcClass.RelDefinesByType)!;
        Assert.Equal(t1.Id, f.Model.RelatingOf(w2, IfcClass.RelDefinesByType)!.Id);
        Assert.Single(f.Model.OfClass(IfcClass.WindowType));
        Assert.Equal("side-left", Assert.Single(JoinerySpec.From(t1.Attrs["spec"])!.Panels).Operation);
        // Filling: 1.5 m bays less the 50 mm mullions.
        Assert.Equal(1.45, Openings.SpecOf(f.Model, w1)!.Width, 6);
        // An operable louvre is a window of its own type, made once too.
        var l1 = (string)f.Run("architecture.addCurtainWindow", new JsonObject
        {
            ["id"] = id, ["keys"] = Arr("panel:0:1"), ["fit"] = true, ["window"] = new JsonObject { ["lights"] = 1, ["operation"] = "louvre", ["reuse"] = true },
        })!["ids"]![0]!;
        Assert.Equal(2, f.Model.OfClass(IfcClass.WindowType).Count());
        Assert.Contains(f.Session.Geometry(l1)!.Parts, p => p.Key == "blade");
        // A moved grid line resizes the windows that fill their cells.
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        f.Run("architecture.moveCurtainGridLine", new JsonObject { ["id"] = id, ["dir"] = "u", ["line"] = "2", ["at"] = 3.2 });
        Assert.Equal(1.65, Openings.SpecOf(f.Model, w1)!.Width, 6);
        Assert.Equal(1.25, Openings.SpecOf(f.Model, w2)!.Width, 6);
    }

    [Fact]
    public void U3_a_light_of_a_two_light_window_type_becomes_a_one_light_curtain_window_type_with_its_sash_and_glazing()
    {
        var f = F();
        var source = JoinerySpec.DefaultWindow("W2") with
        {
            Width = 1.6, Height = 1.4,
            Columns = [1, 1], Rows = [1],
            Panels = [new JoineryPanel(0, 0, "tilt-turn-left"), new JoineryPanel(1, 0, "side-right")],
            Sash = new JoinerySash(0.07, 0.08, 0.04, 0.024, Glazing: "4-16-4"),
        };
        var typeId = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = source.ToJson() })!["id"]!;
        var src = JoinerySpec.From(f.Model.Get(typeId)!.Attrs["spec"])!;
        var type = (WallType(f, new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"count","count":2}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") }));
        var id = Wall(f, type, 3, 2.4);
        var made = (JsonObject)f.Run("architecture.curtainWindowFromLight", new JsonObject { ["typeId"] = typeId, ["col"] = 1, ["row"] = 0, ["id"] = id, ["keys"] = Arr("panel:1:0") })!;
        var light = f.Model.Get((string)made["typeId"]!)!;
        Assert.True(light.Bool("curtainWindow"));
        var spec = JoinerySpec.From(light.Attrs["spec"])!;
        Assert.Equal("side-right", Assert.Single(spec.Panels).Operation);
        Assert.Equal(src.Sash, spec.Sash);
        Assert.Equal("4-16-4", spec.Sash.Glazing);
        Assert.Equal(src.Frame with { Offset = 0 }, spec.Frame);
        Assert.Equal([1.0], spec.Columns);
        // Put in the cell asked for, filling it; the source type is untouched; one undo step takes both.
        var window = (string)made["ids"]![0]!;
        Assert.Equal("panel:1:0", f.Model.Get(window)!.Str(CurtainCells.CellKey));
        // The second of two 1.5 m bays: from the inner mullion's face (25 mm) to the end member's (50 mm).
        Assert.Equal(1.425, Openings.SpecOf(f.Model, window)!.Width, 6);
        Assert.Equal(2, JoinerySpec.From(f.Model.Get(typeId)!.Attrs["spec"])!.Panels.Length);
        f.Session.Undo();
        Assert.Null(f.Model.Get(window));
        Assert.Null(f.Model.Get(light.Id));
        Assert.Throws<CommandException>(() => f.Run("architecture.curtainWindowFromLight", new JsonObject { ["typeId"] = typeId, ["col"] = 4, ["row"] = 0 }));
    }
}
