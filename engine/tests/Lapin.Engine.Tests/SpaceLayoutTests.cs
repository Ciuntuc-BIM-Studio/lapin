using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Documents;

namespace Lapin.Engine.Tests;

/// <summary>The space layout, stage 1 (docs/plan-space-layout.md, decisions 3581–3591): its text, cells, segments and roles, silhouette, storeys compared, and the build.</summary>
public class SpaceLayoutTests
{
    /// <summary>A ground floor on two bays: kitchen and living west of axis B, a WC, the hall and the stair east of it.</summary>
    const string Ground = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation 6 "Hall"
        stair   = stair
        wc      = room WC 3

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        """;

    static LayoutPlan Plan(string text, Dictionary<string, double>? inputs = null)
    {
        var p = LayoutPlan.Of(text, inputs);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    static SpacePlan Space(StoreyPlan s, string id) => s.Spaces.Single(x => x.Space.Id == id);

    // ─── The text ────────────────────────────────────────────────────────

    [Fact]
    public void The_cut_tree_paints_each_space_its_cells()
    {
        var s = Plan(Ground).Storeys.Single();
        Assert.Equal([(0L, 0L, 4200L, 3600L)], Space(s, "kitchen").Rects);
        Assert.Equal([(0L, 3600L, 4200L, 7800L)], Space(s, "living").Rects);
        Assert.Equal([(4200L, 0L, 7800L, 2400L)], Space(s, "wc").Rects);
        Assert.Equal([(4200L, 4800L, 7800L, 7800L)], Space(s, "stair").Rects);
        Assert.Equal(4.2 * 4.2, Space(s, "living").Area, 6);
        Assert.Equal(7.8 * 7.8, s.Silhouette.Area, 6);
    }

    [Fact]
    public void Written_back_it_reads_the_same_and_writes_the_same()
    {
        var first = LayoutText.Write(LayoutText.Parse(Ground));
        var second = LayoutText.Write(LayoutText.Parse(first));
        Assert.Equal(first, second);
        Assert.Contains("P: x@B [y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair]]", first);
        Assert.Contains("living  = room Living 28 \"Living room\"", first);
        var (a, b) = (Plan(Ground).Storeys[0], Plan(first).Storeys[0]);
        Assert.Equal(a.Spaces.Select(x => (x.Space.Id, x.Rects.ToList())).ToList().Count, b.Spaces.Count);
        foreach (var sp in a.Spaces) Assert.Equal(sp.Rects, Space(b, sp.Space.Id).Rects);
    }

    [Fact]
    public void Written_as_blocks_it_makes_the_same_cells()
    {
        var plan = Plan(Ground + "\nP edge kitchen|living: open\n");
        var blocks = LayoutText.WriteBlocks(plan.Layout, plan);
        Assert.Contains("P + living: A..B, 2..3", blocks);
        Assert.Contains("P + wc: B..C, 1..2.4", blocks);
        Assert.Contains("P edge kitchen|living: open", blocks);
        var again = Plan(blocks);
        foreach (var sp in plan.Storeys[0].Spaces) Assert.Equal(sp.Rects, Space(again.Storeys[0], sp.Space.Id).Rects);
        Assert.Equal(plan.Storeys[0].Pieces, again.Storeys[0].Pieces);
        Assert.Equal(blocks, LayoutText.WriteBlocks(again.Layout, again));
    }

    [Fact]
    public void Positions_take_axes_metres_offsets_and_the_notebooks_values()
    {
        var p = Plan("""
            x: A=0, B=+bay, C=+bay
            y: 1=0, 2=+depth
            P: x@B+1.23 [a, y@-1.00 [b, c]]
            """, new() { ["bay"] = 4.0, ["depth"] = 6.0 });
        Assert.Equal([("A", 0L), ("B", 4000L), ("C", 8000L)], p.AxesX);
        var s = p.Storeys[0];
        // B + 1.23 snapped to the 10 cm module: 5.20; -1.00 from the part's end.
        Assert.Equal([(0L, 0L, 5200L, 6000L)], Space(s, "a").Rects);
        Assert.Equal([(5200L, 0L, 8000L, 5000L)], Space(s, "b").Rects);
    }

    [Fact]
    public void A_number_named_as_an_axis_is_the_axis_unless_written_otherwise()
    {
        var p = Plan("x: A=0, B=+6\ny: 1=0, 2=+3, 3=+3\nP: y@2 [a, b]\nE: y@2.0 [a, b]\n");
        Assert.Equal(3000, Space(p.Storeys[0], "a").Rects[0].Y2);
        Assert.Equal(2000, Space(p.Storeys[1], "a").Rects[0].Y2);
    }

    [Fact]
    public void A_tree_may_run_over_several_lines()
    {
        var p = Plan("""
            x: A=0, B=+4, C=+4
            y: 1=0, 2=+5
            P: x@B [
                 living,       # west
                 y@2.50 [kitchen, bath]
               ]
            """);
        Assert.Equal(3, p.Storeys[0].Spaces.Count);
    }

    [Theory]
    [InlineData("x: A=0, B=+4\ny: 1=0, 2=+4\nP: x@1 [a, b, c]", "cuts in 2 parts, but 3 are given", 3)]
    [InlineData("x: A=0, B=+4\ny: 1=0, 2=+4\nP: x@9 [a, b]", "is not inside the part it cuts", 3)]
    [InlineData("x: A=0, B=+4\ny: 1=0, 2=+4\nP: x@Q [a, b]", "„Q” in „Q” is neither an axis on x (A, B)", 3)]
    [InlineData("x: A=0, B=+4\ny: 1=0, 2=+4\n\nP: x@1 [a, b", "never closed", 4)]
    [InlineData("x: A=0, B=+4\nliving = room Living 20 30", "two areas", 2)]
    [InlineData("x: A=0\nP edge a|b: wall", "is not a role", 2)]
    [InlineData("P: x@1 [a, b]", "has a cut tree but no region", 1)]
    public void A_wrong_text_says_where_and_why(string text, string message, int line)
    {
        var p = LayoutPlan.Of(text);
        Assert.False(p.Ok);
        var e = p.Diagnostics.First(d => d.Error);
        Assert.Contains(message, e.Message);
        Assert.Equal(line, e.Line);
    }

    [Fact]
    public void Spaces_named_only_in_a_storey_are_guessed_from_their_ids()
    {
        var p = Plan("x: A=0, B=+4, C=+4\ny: 1=0, 2=+4\nP: x@B [bed2, terrace]");
        Assert.Equal("Bedroom", p.Layout.Space("bed2")!.Function);
        Assert.Equal(SpaceKinds.Outdoor, p.Layout.Space("terrace")!.Kind);
        Assert.Contains(p.Diagnostics, d => !d.Error && d.Message.Contains("„bed2” is not in the programme"));
    }

    // ─── Segments and roles ──────────────────────────────────────────────

    static Piece Between(StoreyPlan s, LayoutPlan p, string a, string b)
    {
        int I(string id) => id == "outside" ? -1 : p.Layout.Programme.Select((x, i) => (x.Id, i)).Single(x => x.Id == id).i;
        return s.Pieces.Single(x => (x.Low == I(a) && x.High == I(b)) || (x.Low == I(b) && x.High == I(a)));
    }

    [Fact]
    public void Roles_come_from_the_silhouette_and_the_axes()
    {
        var p = Plan(Ground);
        var s = p.Storeys[0];
        Assert.Equal(SegmentRoles.Structural, Between(s, p, "kitchen", "living").Role); // y = axis 2
        Assert.Equal(SegmentRoles.Structural, Between(s, p, "living", "hall").Role);    // x = axis B
        Assert.Equal(SegmentRoles.Partition, Between(s, p, "wc", "hall").Role);         // y = 2.40, off the axes
        Assert.All(s.Pieces.Where(x => x.Low == -1 || x.High == -1), x => Assert.Equal(SegmentRoles.Shell, x.Role));
        // The partitions between rooms on axis B run on as one wall: kitchen|wc, kitchen|hall, living|hall, living|stair.
        var b = s.Runs.Single(r => r.Vertical && r.C == 4200);
        Assert.Equal((0L, 7800L), (b.From, b.To));
        Assert.Equal("P|structural|hall/kitchen+hall/living+kitchen/wc+living/stair", b.Key);
        // The shell: four runs, the building on their left (counter-clockwise).
        var shell = s.Runs.Where(r => r.Role == SegmentRoles.Shell).ToList();
        Assert.Equal(4, shell.Count);
        var south = shell.Single(r => !r.Vertical && r.C == 0);
        Assert.Equal((new Pt(0, 0), new Pt(7800, 0)), (south.A, south.B));
        var north = shell.Single(r => !r.Vertical && r.C == 7800);
        Assert.Equal((new Pt(7800, 7800), new Pt(0, 7800)), (north.A, north.B));
    }

    [Fact]
    public void Edges_override_the_roles_by_spaces_or_by_a_piece_of_a_line()
    {
        var p = Plan(Ground + "\nP edge kitchen|living: open\nP edge x=A 2..2+2.00: glazed\n");
        var s = p.Storeys[0];
        Assert.Equal(SegmentRoles.Open, Between(s, p, "kitchen", "living").Role);
        var west = s.Pieces.Where(x => x.Vertical && x.C == 0).OrderBy(x => x.From).Select(x => (x.From, x.To, x.Role)).ToList();
        Assert.Equal([(0L, 3600L, "shell"), (3600L, 5600L, "glazed"), (5600L, 7800L, "shell")], west);
        Assert.Equal(1, s.Runs.Count(r => r.Role == SegmentRoles.Glazed));
        Assert.Equal(2, s.Runs.Count(r => r.Role == SegmentRoles.Shell && r.Vertical && r.C == 0));
    }

    [Fact]
    public void A_courtyard_is_a_hole_in_the_silhouette_and_an_outdoor_space_stays_out_of_it()
    {
        var p = Plan("""
            x: A=0, B=+3, C=+3, D=+3
            y: 1=0, 2=+3, 3=+3, 4=+3
            yard = outdoor terrace
            P + ring: A..D, 1..4
            P + yard: B..C, 2..3
            P + porch: D..D+2.00, 1..2
            """);
        var s = p.Storeys[0];
        Assert.Equal(2, s.Silhouette.Loops.Count);
        Assert.Single(s.Silhouette.Loops, l => l.Hole);
        Assert.Equal(81 - 9, s.Silhouette.Area, 6);
        Assert.Equal([new Pt(3000, 3000), new Pt(3000, 6000), new Pt(6000, 6000), new Pt(6000, 3000)], s.Silhouette.Loops.Single(l => l.Hole).Points);
        // The yard's sides toward the ring are shell; the porch's own outer sides are nothing.
        Assert.All(s.Pieces.Where(x => x.Low == 1 || x.High == 1), x => Assert.Equal(SegmentRoles.Shell, x.Role));
        var porch = p.Layout.Programme.Select((x, i) => (x.Id, i)).Single(x => x.Id == "porch").i;
        Assert.Equal(SpaceKinds.Outdoor, p.Layout.Programme[porch].Kind);
        Assert.Contains(s.Pieces, x => x.Vertical && x.C == 9000 && (x.Low == porch || x.High == porch) && x.Role == SegmentRoles.Shell);
        Assert.All(s.Pieces.Where(x => (x.Low == porch && x.High == -1) || (x.High == porch && x.Low == -1)), x => Assert.Equal(SegmentRoles.None, x.Role));
        Assert.Equal(9 + 6, s.OutdoorArea, 6);
    }

    [Fact]
    public void Two_parts_touching_at_a_corner_stay_two_loops()
    {
        var p = Plan("P + a: 0..3, 0..3\nP + b: 3..6, 3..6\n");
        Assert.Equal(2, p.Storeys[0].Silhouette.Loops.Count(l => !l.Hole));
    }

    [Fact]
    public void Interior_walls_meeting_the_silhouette_are_its_tees()
    {
        var s = Plan(Ground).Storeys[0];
        Assert.Contains(new Pt(4200, 0), s.Silhouette.Tees);
        Assert.Contains(new Pt(0, 3600), s.Silhouette.Tees);
        Assert.Contains(new Pt(7800, 2400), s.Silhouette.Tees);
        Assert.DoesNotContain(new Pt(0, 0), s.Silhouette.Tees);
    }

    [Fact]
    public void Storeys_compared_propose_terraces_and_flag_cantilevers()
    {
        var p = Plan(Ground + """

            bed = room Bedroom 14
            deck = outdoor terrace
            E (A..C, 2..3): x@B [bed, y@4.80 [hall, stair]]
            E + deck: A..B, 1..2
            E + bed: C..C+1.20, 2..3
            """);
        var e = p.Storeys[1];
        Assert.Equal("P", e.Comparison!.Below);
        var t = Assert.Single(e.Comparison.Terraces);
        Assert.Equal(7.8 * 3.6, t.Loop.Area, 6);
        Assert.Equal(["deck"], t.Outdoor);
        var c = Assert.Single(e.Comparison.Cantilevers);
        Assert.Equal(1.2 * 4.2, c.Area, 6);
    }

    [Fact]
    public void The_stair_moved_between_storeys_is_said()
    {
        var p = Plan(Ground + "\nE: x@B [bed, y@2.40,3.60 [wc, hall, stair]]\n");
        Assert.Contains(p.Diagnostics, d => d.Message.Contains("not in the same place on P and E"));
    }

    // ─── Building ────────────────────────────────────────────────────────

    const string House = Ground + """

        bed1    = room Bedroom 14 "Bedroom 1"
        bath    = room Bath 5
        deck    = outdoor terrace

        E: x@B [ y@2 [bed1, deck], y@2.40,4.80 [bath, hall, stair] ]
        P edge kitchen|living: open
        """;

    static JsonObject Build(Fixture f, string text, JsonObject? rules = null) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = rules ?? new JsonObject() })!.AsObject();

    static List<Entity> Made(Fixture f) => f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).ToList();

    [Fact]
    public void A_layout_builds_walls_floors_rooms_and_outdoor_spaces_in_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var before = f.Model.Entities.Count();
        // Stage 1's elements alone: no doors and windows by default, no stair element, the terrace without its own floor and edges.
        var r = Build(f, House, new JsonObject
        {
            ["types"] = new JsonObject { ["shell"] = 0.38, ["structural"] = 0.25, ["partition"] = 0.10 }, ["slab"] = 0.18,
            ["openingDefaults"] = false, ["stair"] = false, ["outdoor"] = new JsonObject { ["terrace"] = new JsonObject { ["slab"] = "none", ["edge"] = "none" } },
        });
        var plan = Plan(House);
        var walls = f.Model.OfClass(IfcClass.Wall).ToList();
        Assert.Equal(plan.Storeys.Sum(s => s.Runs.Count(x => SegmentRoles.IsWall(x.Role))), walls.Count);
        // Each role's type and thickness.
        string TypeOf(Entity w) => f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!.Name;
        var types = walls.Select(TypeOf).Distinct().OrderBy(x => x).ToList();
        Assert.Equal(["Exterior wall 380", "Partition 100", "Structural wall 250"], types);
        Assert.All(walls.Where(w => TypeOf(w) == "Exterior wall 380"), w => Assert.Equal(0.38, Walls.Section(f.Model, w).Max(b => b.To) - Walls.Section(f.Model, w).Min(b => b.From), 6));
        // Two storeys: P on the model's ground floor, E made above it.
        Assert.Equal(2, Spatial.Storeys(f.Model).Count());
        var storeyIds = r["storeys"]!.AsObject();
        Assert.Equal(Spatial.Storeys(f.Model).First().Id, (string)storeyIds["P"]!);
        // Rooms found in their walls, with the walls' faces: the kitchen 4.20 × 3.60 between axes is (4.20 − 0.19 − 0.125) × (3.60 − 0.19)
        // net, its side toward the living room open (a separation line on the layout's line).
        var rooms = f.Model.OfClass(IfcClass.Space).ToList();
        Assert.Equal(plan.Storeys.Sum(s => s.Spaces.Count), rooms.Count);
        var kitchen = rooms.Single(x => x.Str("function") == "Kitchen");
        Assert.True(kitchen.Bool("auto"));
        Assert.Equal((4.2 - 0.19 - 0.125) * (3.6 - 0.19), Rooms.Live(kitchen, f.Model, f.Session.Catalog)!.NetArea, 3);
        // The open kitchen–living side: a room separation line keeps them two rooms.
        Assert.Single(f.Model.OfClass(RoomDividers.Class));
        Assert.Equal("Living room", rooms.Single(x => x.Str("function") == "Living").Name);
        // The terrace: an outdoor space, EXTERNAL, its kind kept, counted apart.
        var deck = rooms.Single(x => x.PredefinedType == "EXTERNAL");
        Assert.Equal("terrace", deck.Str("outdoor"));
        Assert.Equal("Terrace", deck.Str("function"));
        Assert.True((double)r["outdoorArea"]! > 0);
        Assert.Equal(Rooms.Stored(deck)!.NetArea, (double)r["outdoorArea"]!, 3);
        // A floor per storey, the stair's void in the upper one.
        Assert.Equal(2, f.Model.OfClass(IfcClass.Slab).Count());
        Assert.Single(f.Model.OfClass(IfcClass.OpeningElement));
        // One undo step takes it all away.
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void The_floor_reaches_the_shells_core_and_the_stair_void_the_walls_faces()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House, new JsonObject { ["types"] = new JsonObject { ["shell"] = 0.40 } });
        var ground = f.Model.OfClass(IfcClass.Slab).Single(s => Spatial.StoreyOf(f.Model, s.Id)!.Id == Spatial.Storeys(f.Model).First().Id);
        var c = Slabs.Contour(ground);
        Assert.Equal(-0.2, c.Min(p => p.X), 6);
        Assert.Equal(7.8 + 0.2, c.Max(p => p.Y), 6);
        var opening = f.Model.OfClass(IfcClass.OpeningElement).Single(x => x.Attrs[LayoutBuild.Key] != null);
        var o = Slabs.Contour(opening);
        // The stair upstairs: x from B (the shell toward the terrace, 0.40) to C (the shell), y from 4.80 (a partition, 0.10) to axis 3 (the shell).
        Assert.Equal(4.2 + 0.2, o.Min(p => p.X), 6);
        Assert.Equal(7.8 - 0.2, o.Max(p => p.X), 6);
        Assert.Equal(4.8 + 0.05, o.Min(p => p.Y), 6);
        Assert.Equal(7.8 - 0.2, o.Max(p => p.Y), 6);
    }

    [Fact]
    public void Built_again_it_replaces_what_it_made_and_keeps_the_GlobalIds()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House);
        var first = Made(f).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);
        var count = f.Model.Entities.Count();
        var r = Build(f, House);
        var second = Made(f).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);
        Assert.Equal(first, second);
        Assert.Equal(count, f.Model.Entities.Count());
        Assert.Equal(first.Count, (int)r["replaced"]!);
        // A cut moved (the WC grows, the hall shrinks): every wall and room keeps its id, found by the spaces it lies between.
        Build(f, House.Replace("y@2.40,4.80 [wc, hall, stair]", "y@2.70,4.80 [wc, hall, stair]"));
        var moved = Made(f).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);
        Assert.Equal(first, moved);
        var wcHall = f.Model.Get(moved["P|partition|hall/wc"])!;
        Assert.Equal(2.7, Walls.Start(wcHall).Y, 6);
        // Undo goes back to the build before, ids and all.
        f.Session.Undo();
        Assert.Equal(2.4, Walls.Start(f.Model.Get(moved["P|partition|hall/wc"])!).Y, 6);
    }

    [Fact]
    public void A_wall_type_named_in_the_rules_is_used_and_doors_follow_the_rules()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 300 + EPS", ("Brick", 0.30, true), ("EPS", 0.10, false));
        var r = Build(f, Ground, new JsonObject
        {
            ["types"] = new JsonObject { ["shell"] = "Brick 300 + EPS" },
            ["openingDefaults"] = false,
            ["openings"] = new JsonObject
            {
                ["living"] = new JsonArray(new JsonObject { ["kind"] = "door", ["toward"] = "hall" }, new JsonObject { ["kind"] = "window", ["facade"] = "N", ["sill"] = 0.9 }),
                ["P/wc"] = new JsonArray(new JsonObject { ["kind"] = "door", ["toward"] = "hall" }),
            },
        });
        var shell = f.Model.OfClass(IfcClass.Wall).Where(w => f.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType)!.Id == type).ToList();
        Assert.Equal(4, shell.Count);
        // The exterior (the first layer's side, the wall's right) faces out: the north wall runs west, its right is north.
        var north = shell.Single(w => Math.Abs(Walls.Start(w).Y - 7.8) < 1e-6 && Math.Abs(Walls.End(w).Y - 7.8) < 1e-6);
        Assert.True(Walls.Start(north).X > Walls.End(north).X);
        Assert.Equal(2, f.Model.OfClass(IfcClass.Door).Count());
        var window = f.Model.OfClass(IfcClass.Window).Single();
        Assert.Equal(north.Id, Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, window.Id)!.Id)!.Id);
        Assert.Equal(2, (int)r["counts"]!["openingRules"]!);
    }

    [Fact]
    public void An_outdoor_space_is_an_external_IfcSpace_counted_apart_from_the_usable_area()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House);
        using var ms = new MemoryStream();
        Lapin.Ifc.IfcExport.Write(f.Session, ms, "house.ifc", new Lapin.Ifc.IfcExportOptions());
        var lines = System.Text.Encoding.UTF8.GetString(ms.ToArray()).Split('\n');
        Assert.Single(lines, l => l.Contains("IFCSPACE(") && l.Contains(".EXTERNAL."));
        Assert.Equal(f.Model.OfClass(IfcClass.Space).Count() - 1, lines.Count(l => l.Contains("IFCSPACE(") && l.Contains(".SPACE.")));
        var fields = DocumentFill.AllFields(f.Session.Reader, new DocFormat("en", "metric", 0.01)).ToDictionary(x => x.Key, x => x.Value);
        var usable = f.Model.OfClass(IfcClass.Space).Where(x => x.PredefinedType != "EXTERNAL").Sum(x => Rooms.NetAreaOf(x, f.Model, id => f.Session.Geometry(id)));
        Assert.Equal(DocNumbers.Area(usable, new DocFormat("en", "metric", 0.01)), fields["areas.usable"]);
    }

    [Fact]
    public void A_layout_with_errors_builds_nothing()
    {
        var f = new Fixture(new ArchitectureModule());
        var before = f.Model.Entities.Count();
        var ex = Assert.Throws<CommandException>(() => Build(f, "x: A=0, B=+4\ny: 1=0, 2=+4\nP: x@1 [a, b, c]"));
        Assert.Contains("cuts in 2 parts", ex.Message);
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void ReadLayout_answers_what_the_cell_draws()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = House })!.AsObject();
        Assert.True((bool)r["ok"]!);
        var storeys = r["storeys"]!.AsArray();
        Assert.Equal(2, storeys.Count);
        var p = storeys[0]!;
        Assert.Equal(7.8 * 7.8, (double)p["silhouette"]!["area"]!, 6);
        Assert.Contains(p["segments"]!.AsArray(), s => (string?)s!["role"] == "open");
        Assert.Equal("deck", (string?)storeys[1]!["spaces"]!.AsArray().Single(s => (string?)s!["kind"] == "outdoor")!["id"]);
        var bad = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = "P: x@1 [a" })!.AsObject();
        Assert.False((bool)bad["ok"]!);
        Assert.NotEmpty(bad["errors"]!.AsArray());
        var blocks = (string?)f.Session.Query("architecture.layoutText", new JsonObject { ["text"] = Ground, ["form"] = "blocks" })!["text"];
        Assert.Contains("P + stair: B..C, 4.8..3", blocks);
    }

    // ─── Stage 2: locks and the project's layouts ───────────────────────

    [Fact]
    public void ReadLayout_lists_the_locked_spaces_for_the_editor()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = Ground.Replace("stair   = stair", "stair   = stair locked") })!.AsObject();
        Assert.Equal("stair", (string?)r["locked"]!.AsArray().Single());
        Assert.True((bool)r["programme"]!.AsArray().Single(p => (string?)p!["id"] == "stair")!["locked"]!);
    }

    [Fact]
    public void A_project_layout_is_a_resource_each_edit_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var made = f.Run("architecture.saveLayout", new JsonObject { ["text"] = Ground })!.AsObject();
        var id = (string)made["id"]!;
        Assert.Equal("Layout 1", (string?)made["name"]);
        Assert.Equal(Ground, f.Model.Get(id)!.Str("text"));
        f.Run("architecture.saveLayout", new JsonObject { ["id"] = id, ["text"] = Ground + "\n# edited\n" });
        Assert.EndsWith("# edited\n", f.Model.Get(id)!.Str("text"));
        f.Session.Undo();
        Assert.Equal(Ground, f.Model.Get(id)!.Str("text"));
        f.Run("architecture.deleteLayout", new JsonObject { ["id"] = id });
        Assert.Null(f.Model.Get(id));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(id));
        Assert.Throws<CommandException>(() => f.Run("architecture.saveLayout", new JsonObject { ["id"] = "nope", ["text"] = "" }));
    }
}
