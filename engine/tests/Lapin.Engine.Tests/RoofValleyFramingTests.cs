using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The framing where a wing meets a main roof (the user's request of 22.12.2026, decisions 4310–4316): the main roof's structure
/// stays whole under the wing (decision 4301), so the wing is framed over it as a laid-on valley: a valley board flat on the main
/// rafters along each valley, the wing's rafters there jack rafters whose feet sit on the boards, its ridge beam ending on the main
/// roof; a metal valley flashing on the two coverings; Join roofs picks the main roof by hand; downpipes, roof windows, dormers and
/// cut-outs under the wing.
/// </summary>
public class RoofValleyFramingTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-valley-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    static JsonArray Corners(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    static string AddRoof(Fixture f, JsonArray points, JsonObject attrs)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = points, ["style"] = "traditional_campie" })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });
        return id;
    }

    static JsonObject Gable(double pitch, string ridge, string structure = "rafters") => new()
    {
        ["shape"] = "gable", ["pitch"] = pitch, ["overhang"] = 0.5, ["gableOverhang"] = 0.3, ["ridgeDirection"] = ridge, ["structure"] = structure,
        ["snowGuards"] = "False", ["gutterProfile"] = "none", ["downpipes"] = "none",
    };

    /// <summary>A main block 10 × 6 (ridge along x at y = 3, 45°) and a wing 4 wide (x 3–7) at 30° running into it from the south to the main ridge's line.</summary>
    static (Fixture F, string Main, string Wing) Pair(string structure = "rafters", double mainPitch = 45, double wingPitch = 30)
    {
        var f = new Fixture();
        var main = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(mainPitch, "x"));
        var wing = AddRoof(f, Corners((3, -5), (7, -5), (7, 3), (3, 3)), Gable(wingPitch, "y", structure));
        return (f, main, wing);
    }

    static List<GeometryPart> Parts(Fixture f, string roof, string prefix) => [.. f.Session.Geometry(roof)!.Parts.Where(p => p.Key?.StartsWith(prefix) == true)];

    static string Prop(GeometryPart p, string name) => p.Properties!.Single(x => x.Name == name).Value;

    static RoofJunctions.Junction Junction(Fixture f, string id)
    {
        var r = Roof.Resolve(f.Model.Get(id)!, f.Model)!;
        return RoofJunctions.Of(r, Roof.Solve(r).Shape, f.Model);
    }

    static double Q(Fixture f, string id, string set, string name) =>
        f.Session.Quantities(id).Where(s => s.Name == set).SelectMany(s => s.Quantities).Where(q => q.Name == name).Sum(q => q.Value);

    /// <summary>Whether a vertical line through <paramref name="p"/> passes through the solid.</summary>
    static bool Over(Solid s, Vec2 p)
    {
        foreach (var (a, b, c) in Measure.Triangles(s))
        {
            var (pa, pb, pc) = (s.Vertices[a].Xy, s.Vertices[b].Xy, s.Vertices[c].Xy);
            var d = Vec2.Cross(pb - pa, pc - pa);
            if (Math.Abs(d) < 1e-12) continue;
            var u = Vec2.Cross(p - pa, pc - pa) / d;
            var v = Vec2.Cross(pb - pa, p - pa) / d;
            if (u >= -1e-9 && v >= -1e-9 && u + v <= 1 + 1e-9) return true;
        }
        return false;
    }

    // The two roofs' planes, worked out by hand: both stand on plates at one height (BaseZ), the main one's south slope rising
    // from its wall line (y = 0) at 45°, the wing's west slope from its wall line (x = 3) at 30°; rafters 16 cm deep, battens
    // 4 cm, clay tiles 5 cm (the style's), so each roof is 25 cm thick square to its slope.
    const double T = 0.25, Rd = 0.16, Board = 0.04;
    static readonly double Tan30 = Math.Tan(Math.PI / 6), Cos30 = Math.Cos(Math.PI / 6), Cos45 = Math.Cos(Math.PI / 4);
    static double BaseZ(Fixture f, string id) => Roof.Resolve(f.Model.Get(id)!, f.Model)!.BaseZ;

    [Fact]
    public void The_valleys_run_where_the_coverings_meet_from_the_wing_eave_to_its_ridge()
    {
        var (f, main, wing) = Pair();
        var j = Junction(f, wing);
        Assert.Equal(2, j.Valleys.Count);
        Assert.All(j.Valleys, v => Assert.Equal(main, v.MainId));
        // The west valley: where (x − 3)·tan 30° + T / cos 30° = y + T / cos 45°, so y = 0.57735 (x − 3) − 0.06483: from the wing's
        // eave edge (x = 2.5, y = −0.3535) to its ridge (x = 5, y = 1.0899), 30° off the main eave in plan.
        var west = j.Valleys.Single(v => v.A.X < 5 - 1e-6 || v.B.X < 5 - 1e-6);
        double Y(double x) => Tan30 * (x - 3) + T / Cos30 - T / Cos45;
        Assert.Equal(2.5, west.A.X, 3);
        // (The line where the wing's top is 1 mm over the main one's, so the two coverings close: 1 mm lower in plan.)
        Assert.InRange(west.A.Y, Y(2.5) - 0.0015, Y(2.5));
        Assert.InRange(west.A.Y, -0.3550, -0.3535);
        Assert.Equal(5, west.B.X, 3);
        Assert.InRange(west.B.Y, 1.0884, 1.0899);
        // Its length on the coverings: 2.887 m in plan, rising 1.443 m with the main slope: 3.227 m.
        var plan = new Vec2(2.5, 1.0899 + 0.3535).Length;
        Assert.Equal(Math.Sqrt(plan * plan + 1.4434 * 1.4434), west.Length, 2);
        Assert.Equal(3.227, west.Length, 2);
        // The flashing along both is as long as they are.
        Assert.Equal(2 * west.Length, Q(f, wing, "Lapin_RoofValleyQuantities", "ValleyLength"), 6);
        Assert.Equal(2 * west.Length, Q(f, wing, "Lapin_RoofValleyQuantities", "ValleyFlashingLength"), 6);
        Assert.Equal(2 * west.Length * 0.5, Q(f, wing, "Lapin_RoofValleyQuantities", "ValleyFlashingArea"), 6);
        // The main roof has no valleys of its own here: it is never cut.
        Assert.Empty(Junction(f, main).Valleys);
    }

    [Fact]
    public void A_valley_board_lies_flat_on_the_main_rafters_along_each_valley()
    {
        var (f, main, wing) = Pair();
        var z0 = BaseZ(f, main);
        var boards = Parts(f, wing, RoofJunctions.ValleyBoardKey);
        Assert.Equal(2, boards.Count);
        var west = Junction(f, wing).Valleys.Single(v => Math.Min(v.A.X, v.B.X) < 4);
        var u = (west.B - west.A).Normalized();
        var board = boards.Single(b => Measure.Bounds(b.Solid)!.Value.Min.X < 4);
        Assert.Equal("Valley board", Prop(board, "Role"));
        // 24 cm wide, the least width given (the jacks' heels, 18.9 cm in, fit on it), 4 cm thick: on the main rafters' tops, its
        // top 4 cm over them, between the valley line and 24 cm in towards the wing.
        Assert.Equal("240x40 mm", Prop(board, "Section"));
        foreach (var v in board.Solid.Vertices)
        {
            var rafterTop = z0 + v.Y + Rd / Cos45;
            Assert.InRange(v.Z, rafterTop - 0.001, rafterTop + Board / Cos45 + 0.001);
            var s = Vec2.Dot(v.Xy - west.A, west.Into);
            Assert.InRange(s, -0.001, 0.241);
        }
        // From the main eave (y = −0.5) or the wing's eave edge (x = 2.5) to the wing's ridge (x = 5).
        var box = Measure.Bounds(board.Solid)!.Value;
        Assert.Equal(5, box.Max.X, 3);
        Assert.True(box.Min.X >= 2.5 - 1e-6 && box.Min.Y >= -0.5 - 1e-6);
        // Its length: its longest point along the valley, within the valley's.
        var length = double.Parse(Prop(board, "Length"), System.Globalization.CultureInfo.InvariantCulture);
        // Down to the main eave it runs a little past the valley's low end, under the wing's overhang there.
        Assert.InRange(length, west.Length - 0.45, west.Length + 0.15);
        Assert.Equal(Measure.Volume(board.Solid), length * 0.24 * Board / Cos45, 1);
        // In the main roof's attic it is the wing's: the main roof's rafters are whole under it.
        Assert.Empty(Parts(f, main, RoofJunctions.ValleyBoardKey));
    }

    [Theory]
    [InlineData("rafters")]
    [InlineData("collar")]
    [InlineData("trusses")]
    public void The_jack_rafters_sit_on_the_valley_boards(string structure)
    {
        var (f, main, wing) = Pair(structure);
        var z0 = BaseZ(f, main);
        var j = Junction(f, wing);
        double Seat(Vec2 p) => z0 + p.Y + (Rd + Board) / Cos45;
        var boards = Parts(f, wing, RoofJunctions.ValleyBoardKey);
        var jacks = f.Session.Geometry(wing)!.Parts.Where(p => p.Properties?.Any(x => x.Name == "Role" && x.Value == "Jack rafter") == true).ToList();
        // On each slope the rafters at y = 0.16 and y = 0.94 cross the valley (the eleven bays from the south rake at 0.774 m).
        Assert.Equal(4, jacks.Count);
        foreach (var jack in jacks)
        {
            var vs = jack.Solid.Vertices;
            // Never under the board's top where it lies over the main roof: nothing of it in the main roof's rafters.
            foreach (var v in vs.Where(v => v.Y > -0.5 + 1e-6))
                Assert.True(v.Z >= Seat(v.Xy) - 0.001, $"{jack.Key} at ({v.X:0.###}, {v.Y:0.###}, {v.Z:0.###}) is {Seat(v.Xy) - v.Z:0.####} m under the board's top");
            // Its foot lies on it: the seat's corners within 1 mm of the board's top, over a board.
            var seat = vs.Where(v => v.Y > -0.5 && Math.Abs(v.Z - Seat(v.Xy)) < 0.001).ToList();
            Assert.True(seat.Count >= 3, $"{jack.Key} has no seat on the board");
            Assert.All(seat, v => Assert.True(boards.Any(b => Over(b.Solid, v.Xy)), $"{jack.Key}'s seat at ({v.X:0.###}, {v.Y:0.###}) is off the boards"));
            // It stops at its valley's line (the plumb cut), never past it.
            var valley = j.Valleys.MinBy(v => vs.Min(p => Math.Abs(Vec2.Dot(p.Xy - v.A, v.Into))))!;
            Assert.True(vs.Min(p => Vec2.Dot(p.Xy - valley.A, valley.Into)) >= -0.003, $"{jack.Key} runs past its valley");
            // Its length in the cutting list is its longest point: from its top end to the long point of its foot.
            var length = double.Parse(Prop(jack, "Length"), System.Globalization.CultureInfo.InvariantCulture);
            // Shorter than the common rafter from the eave (2.5 m in plan: 2.887 m), from the ridge to its seat on the board.
            var foot = seat.MinBy(v => Math.Abs(v.X - 5))!;
            Assert.InRange(length, 0.2, 2.887 - 0.3);
            Assert.InRange(length, Math.Abs(foot.X - 5) / Cos30 - 0.02, Math.Abs(vs.Where(v => v.Z >= Seat(v.Xy) - 0.002 && v.Y > -0.5).Max(v => Math.Abs(v.X - 5))) / Cos30 + 0.02);
        }
        // No truss's bottom chord, web or collar tie goes through the main roof's rafters: under the seats there is none of the wing's timber.
        foreach (var part in f.Session.Geometry(wing)!.Parts.Where(p => PlanRoofs.Framing(p.Key) && p.Key!.StartsWith(RoofJunctions.ValleyBoardKey) == false))
            foreach (var v in part.Solid.Vertices.Where(v => v.Y > 0.05 && v.X > 3.05 && v.X < 6.95))
                Assert.True(v.Z >= Seat(v.Xy) - 0.001, $"{part.Key} at ({v.X:0.###}, {v.Y:0.###}, {v.Z:0.###}) is in the main roof");
        // The main roof's rafters are whole (decision 4301).
        var alone = new Fixture();
        var m2 = AddRoof(alone, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(45, "x"));
        Assert.Equal(Parts(alone, m2, "timber:").Sum(p => Measure.Volume(p.Solid)), Parts(f, main, "timber:").Sum(p => Measure.Volume(p.Solid)), 6);
    }

    [Fact]
    public void The_wing_ridge_beam_ends_on_the_main_roof()
    {
        var (f, main, wing) = Pair();
        var z0 = BaseZ(f, main);
        var ridge = Parts(f, wing, "timber:ridge:").Single();
        // Its top (the wing's planes at the ridge, 1.1547 m over the plates) meets the board's level over the main rafters,
        // y + 0.2828 m over them, at y = 0.8719: there it ends, its end cut to the main slope.
        var box = Measure.Bounds(ridge.Solid)!.Value;
        Assert.Equal(2 * Tan30 - (Rd + Board) / Cos45, box.Max.Y, 3);
        Assert.Equal(0.8719, box.Max.Y, 3);
        foreach (var v in ridge.Solid.Vertices.Where(v => v.Y > 0))
            Assert.True(v.Z >= z0 + v.Y + (Rd + Board) / Cos45 - 0.001);
        var end = ridge.Solid.Vertices.Where(v => v.Y > 0.3).ToList();
        Assert.Contains(end, v => Math.Abs(v.Z - (z0 + v.Y + (Rd + Board) / Cos45)) < 0.001);
        Assert.Equal(0.8719 + 0.3, double.Parse(Prop(ridge, "Length"), System.Globalization.CultureInfo.InvariantCulture) - 5, 2);
    }

    [Fact]
    public void The_valley_flashing_lies_on_the_coverings_along_the_valley()
    {
        var (f, _, wing) = Pair();
        var j = Junction(f, wing);
        var sheets = Parts(f, wing, RoofJunctions.FlashingKey);
        Assert.Equal(2, sheets.Count);
        Assert.All(sheets, s => Assert.Equal(new PartIfcClass("IfcCovering", "USERDEFINED", "Valley flashing"), s.Ifc));
        Assert.Equal("Valley flashing 500 mm", sheets[0].Name);
        foreach (var (v, sheet) in j.Valleys.Zip(sheets))
        {
            // Along the whole valley, on both sides of it, up to 25 cm along each slope, over the coverings' tops.
            var u = (v.B - v.A).Normalized();
            var along = sheet.Solid.Vertices.Select(p => Vec2.Dot(p.Xy - v.A, u)).ToList();
            Assert.Equal(0, along.Min(), 3);
            Assert.Equal((v.B - v.A).Length, along.Max(), 3);
            var across = sheet.Solid.Vertices.Select(p => Vec2.Dot(p.Xy - v.A, v.Into)).ToList();
            Assert.True(across.Min() < -0.15 && across.Max() > 0.15);
            Assert.True(across.Min() > -0.25 && across.Max() < 0.25);
            foreach (var p in sheet.Solid.Vertices)
                Assert.True(p.Z >= v.MainTopAt(p.Xy) - 1e-6 || Vec2.Dot(p.Xy - v.A, v.Into) > 0);
        }
        // Off: no flashing, and none in the takeoff.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { [RoofJunctions.ValleySpec.FlashingOnKey] = "none" } });
        Assert.Empty(Parts(f, wing, RoofJunctions.FlashingKey));
        Assert.Equal(0, Q(f, wing, "Lapin_RoofValleyQuantities", "ValleyFlashingLength"));
    }

    [Fact]
    public void The_timber_schedule_lists_the_jacks_and_the_boards_as_cut()
    {
        var (f, _, wing) = Pair();
        var name = f.Model.Get(wing)!.Name;
        var rows = RoofTimberSchedule.Rows(f.Model).Where(x => x.Roof == name).ToList();
        var jacks = rows.Where(x => x.Role == "Jack rafter").ToList();
        Assert.Equal(4, jacks.Sum(x => x.Count));
        var boards = rows.Where(x => x.Role == "Valley board").ToList();
        Assert.Equal(2, boards.Sum(x => x.Count));
        Assert.All(boards, x => Assert.Equal("240x40 mm", x.Section));
        // The parts say the same lengths as the list.
        var parts = f.Session.Geometry(wing)!.Parts.Where(p => p.Properties?.Any(x => x.Name == "Role" && x.Value is "Jack rafter" or "Valley board") == true)
            .Select(p => double.Parse(Prop(p, "Length"), System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(parts.Sum(), jacks.Concat(boards).Sum(x => x.Total), 2);
        // The common rafters left whole past the main roof keep their length, and those over the main roof are gone.
        // Eleven bays a slope, twelve rafters: seven left whole past the main roof (south of y = −0.5), two jacks, three gone into it.
        var whole = rows.Where(x => x.Role == "Rafter").Sum(x => x.Count);
        Assert.Equal(2 * 7, whole);
        Assert.Equal(whole, f.Session.Geometry(wing)!.Parts.Count(p => p.Properties?.Any(x => x.Name == "Role" && x.Value == "Rafter") == true));
        Assert.True(Q(f, wing, "Lapin_RoofStructureQuantities", "ValleyBoardLength") > 5);
        Assert.Equal(4, Q(f, wing, "Lapin_RoofStructureQuantities", "JackRafterCount"));
    }

    [Fact]
    public void The_boards_and_flashings_go_out_to_IFC_with_ids_that_stay()
    {
        var (f, _, wing) = Pair();
        var a = Path.Combine(_dir, "a.ifc");
        IfcExport.Write(f.Session, a);
        var file = StepFile.Read(a);
        Assert.Equal(2, file.OfType("IFCMEMBER").Count(e => e[4] is "Valley board"));
        Assert.Equal(2, file.OfType("IFCCOVERING").Count(e => e[4] is "Valley flashing"));
        Assert.Equal(4, file.OfType("IFCMEMBER").Count(e => e[2] is string s && s.StartsWith("Jack rafter", StringComparison.Ordinal)));
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { [RoofJunctions.ValleySpec.BoardWidthKey] = 0.3 } });
        f.Session.Undo();
        var b = Path.Combine(_dir, "b.ifc");
        IfcExport.Write(f.Session, b);
        static IEnumerable<string> Lines(string p) => File.ReadAllLines(p).Where(l => !l.StartsWith("FILE_NAME", StringComparison.Ordinal));
        Assert.Equal(Lines(a), Lines(b));
    }

    [Fact]
    public void A_wider_board_or_a_thicker_one_follows_and_the_jacks_sit_on_it()
    {
        var (f, main, wing) = Pair();
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { [RoofJunctions.ValleySpec.BoardWidthKey] = 0.3, [RoofJunctions.ValleySpec.BoardThicknessKey] = 0.05 } });
        Assert.All(Parts(f, wing, RoofJunctions.ValleyBoardKey), b => Assert.Equal("300x50 mm", Prop(b, "Section")));
        var z0 = BaseZ(f, main);
        foreach (var jack in f.Session.Geometry(wing)!.Parts.Where(p => p.Properties?.Any(x => x.Value == "Jack rafter") == true))
            Assert.Contains(jack.Solid.Vertices, v => v.Y > -0.5 && Math.Abs(v.Z - (z0 + v.Y + (Rd + 0.05) / Cos45)) < 0.001);
        // Equal pitches: the heels come 28.3 cm in from the valley, so a 24 cm board is widened to 31 cm.
        var (g, _, w2) = Pair("rafters", 30, 30);
        g.Run("architecture.updateRoof", new JsonObject { ["id"] = w2, ["attrs"] = new JsonObject { [RoofJunctions.ValleySpec.BoardWidthKey] = 0.24 } });
        Assert.All(Parts(g, w2, RoofJunctions.ValleyBoardKey), b => Assert.Equal("310x40 mm", Prop(b, "Section")));
    }

    /// <summary>Join roofs (decision 4314): the main roof picked by hand overrides the automatic pick, in one undo step.</summary>
    [Fact]
    public void Join_roofs_picks_the_main_roof_by_hand()
    {
        var (f, main, wing) = Pair();
        // The wing ranked over the main roof: the automatic pick makes it the main one.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { ["cutPriority"] = 80 } });
        Assert.Empty(Junction(f, wing).Cuts);
        Assert.NotEmpty(Junction(f, main).Cuts);
        // Joined by hand to the main roof: trimmed to it again, with its valleys and boards.
        f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = wing, ["mainId"] = main });
        Assert.Equal(main, f.Model.Get(wing)!.Str(RoofJunctions.JoinKey));
        Assert.NotEmpty(Junction(f, wing).Cuts);
        Assert.Empty(Junction(f, main).Cuts);
        Assert.Equal(2, Parts(f, wing, RoofJunctions.ValleyBoardKey).Count);
        // The other way round: the main roof joined to the wing, and the wing's join to it goes.
        f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = main, ["mainId"] = wing });
        Assert.Null(f.Model.Get(wing)!.Str(RoofJunctions.JoinKey));
        Assert.NotEmpty(Junction(f, main).Cuts);
        Assert.Empty(Junction(f, wing).Cuts);
        // Each one undo step.
        f.Session.Undo();
        Assert.Equal(main, f.Model.Get(wing)!.Str(RoofJunctions.JoinKey));
        Assert.Null(f.Model.Get(main)!.Str(RoofJunctions.JoinKey));
        // No main given: the automatic pick again (the wing's cut priority).
        f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = wing });
        Assert.Null(f.Model.Get(wing)!.Str(RoofJunctions.JoinKey));
        Assert.Empty(Junction(f, wing).Cuts);
        // Refused: a roof joined to itself, or to one it does not meet; a join switches Meets other roofs on again.
        var far = AddRoof(f, Corners((20, 0), (24, 0), (24, 4), (20, 4)), Gable(30, "x"));
        Assert.Throws<CommandException>(() => f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = wing, ["mainId"] = wing }));
        Assert.Throws<CommandException>(() => f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = far, ["mainId"] = main }));
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = wing, ["attrs"] = new JsonObject { [RoofJunctions.MeetsKey] = false } });
        f.Run("architecture.joinRoofs", new JsonObject { ["roofId"] = wing, ["mainId"] = main });
        Assert.True(RoofJunctions.Meets(f.Model.Get(wing)!));
        Assert.NotEmpty(Junction(f, wing).Cuts);
    }

    /// <summary>Decision 4315: an automatic downpipe whose gutter the wing took away goes to what is left of its gutter, or is left out.</summary>
    [Fact]
    public void A_downpipe_under_the_wing_is_moved_to_what_is_left_of_its_gutter_or_left_out()
    {
        // Unit: a gutter 8 m long, its one outlet 0.3 m from its end, the wing over its last 3.5 m: moved 0.3 m in from where it stops.
        var gutter = new RoofParts.Gutter(new Vec3(0, 0, 3), new Vec3(8, 0, 3), new Vec2(0, -1));
        var cut = new RoofJunctions.Cut(0, [new Vec2(4.5, -1), new Vec2(9, -1), new Vec2(9, 1), new Vec2(4.5, 1)], 1);
        var moved = RoofJunctions.Drained([(0, 7.7, null)], [gutter], [cut]);
        Assert.Equal(4.5 - 0.001 - 0.3, Assert.Single(moved).Station, 6);
        // With another outlet on what is left, it is left out: that part is drained.
        var two = RoofJunctions.Drained([(0, 0.3, null), (0, 7.7, null)], [gutter], [cut]);
        Assert.Equal(0.3, Assert.Single(two).Station, 9);
        // What is left too short (under 0.6 m) takes none.
        var cutAll = new RoofJunctions.Cut(0, [new Vec2(0.4, -1), new Vec2(9, -1), new Vec2(9, 1), new Vec2(0.4, 1)], 1);
        Assert.Empty(RoofJunctions.Drained([(0, 7.7, null)], [gutter], [cutAll]));

        // In the model: the main roof's east end under a wing; its south gutter's outlet there goes, its west one drains what is left.
        var f = new Fixture();
        var attrs = Gable(45, "x");
        attrs["gutterProfile"] = "half_round";
        attrs["downpipes"] = "auto";
        var main = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), attrs);
        var alone = Parts(f, main, "downpipe:").Count;
        Assert.Equal(alone, Q(f, main, "Lapin_RoofDrainageQuantities", "DownpipeCount"));
        AddRoof(f, Corners((7, -5), (10, -5), (10, 2), (7, 2)), Gable(30, "y"));
        var pipes = Parts(f, main, "downpipe:");
        Assert.Equal(alone - 1, pipes.Count);
        Assert.Equal(alone - 1, Q(f, main, "Lapin_RoofDrainageQuantities", "DownpipeCount"));
        Assert.DoesNotContain(pipes, p => Measure.Bounds(p.Solid)!.Value is var b && b.Max.X > 6.5 && b.Min.Y < 0);
        Assert.Contains(f.Session.Geometry(main)!.Diagnostics ?? [], d => d.Contains("downpipe", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Decision 4316: a roof window under the wing is left out of the main roof's body (the roof keeps it); one partly under is built whole.</summary>
    [Fact]
    public void A_roof_window_under_the_wing_is_left_out_and_kept()
    {
        var f = new Fixture();
        // Both 30°: the valleys meet at y = 2, so a window at y = 0.6 is wholly under the wing.
        var main = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(30, "x"));
        f.Run("architecture.addRoofOpening", new JsonObject { ["roofId"] = main, ["kind"] = "window", ["x"] = 5, ["y"] = 0.6, ["width"] = 0.8 });
        f.Run("architecture.addRoofOpening", new JsonObject { ["roofId"] = main, ["kind"] = "window", ["x"] = 1.5, ["y"] = 0.6, ["width"] = 0.8 });
        var trimmers = Parts(f, main, "timber:trimmer").Count;
        var alone = Measure.Volume(Parts(f, main, "roof-windows").Single().Solid);
        AddRoof(f, Corners((3, -5), (7, -5), (7, 3), (3, 3)), Gable(30, "y"));
        // The one under the wing is gone from the body, the other built as before; the roof keeps both.
        Assert.Equal(2, RoofOpenings.Of(f.Model.Get(main)!).Count);
        var left = Parts(f, main, "roof-windows").Single();
        Assert.Equal(alone / 2, Measure.Volume(left.Solid), 4);
        Assert.False(Over(left.Solid, new Vec2(5, 0.6)));
        Assert.Contains(f.Session.Geometry(main)!.Diagnostics ?? [], d => d.Contains("left out of the roof"));
        // Its rafters are not trimmed round it any more: the structure is whole there.
        Assert.Equal(trimmers / 2, Parts(f, main, "timber:trimmer").Count);
        Assert.Equal(1, Q(f, main, "Lapin_RoofOpeningQuantities", "RoofWindows"));
    }

    [Fact]
    public void A_dormer_partly_under_the_wing_is_built_whole_and_said()
    {
        var f = new Fixture();
        var main = AddRoof(f, Corners((0, 0), (10, 0), (10, 6), (0, 6)), Gable(40, "x"));
        f.Run("architecture.addRoofOpening", new JsonObject { ["roofId"] = main, ["kind"] = "dormer", ["x"] = 3.6, ["y"] = 0.6, ["width"] = 1.4, ["wallHeight"] = 0.9 });
        var alone = Measure.Volume(Parts(f, main, "dormer-walls").Single().Solid);
        AddRoof(f, Corners((3, -5), (7, -5), (7, 3), (3, 3)), Gable(30, "y"));
        Assert.Equal(alone, Measure.Volume(Parts(f, main, "dormer-walls").Single().Solid), 6);
        Assert.Contains(f.Session.Geometry(main)!.Diagnostics ?? [], d => d.Contains("partly under"));
        Assert.Equal(1, Q(f, main, "Lapin_RoofOpeningQuantities", "Dormers"));
    }
}
