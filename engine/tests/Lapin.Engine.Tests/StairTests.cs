using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Stairs (docs/spec-stairs.md, decision 120): the solver works the risers
/// and tread out of the height and the rules, the shapes lay the flights out,
/// the stair builds its parts and its plan symbol, asks the floor above for
/// its opening and follows the type; it exports as a group.
/// </summary>
public class StairTests
{
    static Fixture TwoStoreys(out string upper)
    {
        var f = new Fixture(new ArchitectureModule());
        upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        return f;
    }

    static string Stair(Fixture f, string shape, string turn = "landing", string side = "left", double x = 0, double y = 0)
    {
        var spec = StairSpec.Default() with { Shape = shape, Turn = turn, Name = $"{shape} {turn}" };
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = x, ["y"] = y, ["x2"] = x + 1, ["y2"] = y, ["turn"] = side })!["id"]!;
    }

    // As a request's arguments are parsed: names case-sensitive in the object, unlike ToJson's.
    static JsonObject AsSent(StairSpec spec) => JsonNode.Parse(spec.ToJson().ToJsonString())!.AsObject();

    [Theory]
    [InlineData("stair", "L", "landing", "not „L”")]
    [InlineData("stair", "L", "landing", "not „L”", "shape")]
    [InlineData("stair", "l", "winder", "A turn is one of landing, winders", "turn")]
    [InlineData("ramp", "spiral", "landing", "A ramp's shape is one of straight, straight-landing, l, u", "kind")]
    [InlineData("stair", "quarter", "landing", "not „quarter”")]
    [InlineData("stair", "", "landing", "not „”")]
    [InlineData("stair", "l", "winder", "A turn is one of landing, winders")]
    [InlineData("ramp", "spiral", "landing", "A ramp's shape is one of straight, straight-landing, l, u")]
    public void An_unknown_shape_or_turn_is_refused_with_the_valid_ones(string kind, string shape, string turn, string said, string? capitalised = null)
    {
        var f = TwoStoreys(out _);
        var good = kind == "ramp" ? StairSpec.Ramp() : StairSpec.Default();
        var id = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = good.ToJson() })!["id"]!;
        var bad = AsSent(good with { Shape = shape, Turn = turn });
        // The reader takes a property's name in any case, so the check must too.
        if (capitalised != null && bad.Remove(capitalised, out var value)) bad[char.ToUpperInvariant(capitalised[0]) + capitalised[1..]] = value;
        JsonObject Args() => new() { ["id"] = id, ["spec"] = bad.DeepClone() };
        Action[] calls =
        [
            () => f.Run("architecture.createStairType", Args()),
            () => f.Run("architecture.updateStairType", Args()),
            () => f.Session.Query("architecture.stairPreview", Args()),
            () => f.Session.Query("architecture.stairDrawing", Args()),
        ];
        foreach (var call in calls) Assert.Contains(said, Assert.Throws<CommandException>(call).Message);
    }

    [Fact]
    public void Of_two_spellings_of_a_property_the_later_one_is_checked_as_it_is_the_one_read()
    {
        var f = TwoStoreys(out _);
        var spec = AsSent(StairSpec.Default() with { Shape = "l" });
        spec["Shape"] = "L";
        var error = Assert.Throws<CommandException>(() => f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.DeepClone() }));
        Assert.Contains("not „L”", error.Message);

        spec["shape"] = "L";
        spec["Shape"] = "l";
        Assert.Equal("l", StairSpec.From(spec)!.Shape);
        f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.DeepClone() });
    }

    [Fact]
    public void An_unknown_library_key_lists_the_keys_and_a_stored_spec_still_reads_leniently()
    {
        var f = TwoStoreys(out _);
        var error = Assert.Throws<CommandException>(() => f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = "quarter" }));
        Assert.Contains("concrete, entrance, dogleg, winder", error.Message);
        Assert.Equal("straight", StairSpec.From((StairSpec.Default() with { Shape = "quarter" }).ToJson())!.Shape);
    }

    [Fact]
    public void The_solver_takes_the_height_and_the_rules_to_risers_and_tread()
    {
        var r = StairSolver.Resolve(StairSpec.Default(), 3.0);
        Assert.Equal(18, r.Risers);
        Assert.Equal(3.0 / 18, r.RiserHeight, 9);
        Assert.InRange(r.Tread, 0.26, 0.32);
        Assert.InRange(r.Step, 0.60, 0.64);
        Assert.True(r.Ok, string.Join("; ", r.Checks.Where(c => !c.Ok).Select(c => c.Label)));
        Assert.Single(r.Flights);
        // Fixed to 16 risers: the riser grows and the tread follows the step rule.
        var fixedN = StairSolver.Resolve(StairSpec.Default(), 3.0, new StairInputs(Risers: 16));
        Assert.Equal(16, fixedN.Risers);
        Assert.Equal(0.1875, fixedN.RiserHeight, 9);
        Assert.InRange(fixedN.Step, 0.60, 0.64);
        Assert.Contains(fixedN.Checks, c => c.Key == "riser" && !c.Ok);
        // A public stair: lower risers, more of them.
        var pub = StairSolver.Resolve(StairSpec.Default() with { Rules = StairRules.Public }, 3.0);
        Assert.True(pub.Risers >= 19);
    }

    [Fact]
    public void The_shapes_lay_the_flights_out_with_landings_or_winders()
    {
        var u = StairSolver.Resolve(StairSpec.Default() with { Shape = "u" }, 3.0);
        Assert.Equal([9, 9], u.Flights.Select(x => x.Risers));
        Assert.Single(u.Landings);
        Assert.Equal(-1, u.Flights[1].Dir.X, 9);                       // back the way it came
        Assert.Equal(1.0, u.Flights[1].Start.Y, 9);                    // one width to the left
        var l = StairSolver.Resolve(StairSpec.Default() with { Shape = "l", Turn = "winders", Winders = 3 }, 3.0, turnLeft: false);
        Assert.Equal(3, l.Winders.Count);
        // The first flight's last riser lands on the first winder (no double riser where they meet), so the flights keep one riser more.
        Assert.Equal([8, 8], l.Flights.Select(x => x.Risers));
        Assert.Equal(-1, l.Flights[1].Dir.Y, 9);                       // a right turn climbs on towards -Y
        Assert.Equal(18, l.Flights.Sum(x => x.Risers) + l.Winders.Count - 1);
        Assert.Equal(l.Flights[0].Risers * l.RiserHeight, l.Winders[0].Z, 9);
        Assert.Equal(l.Flights[1].Z0, l.Winders[^1].Z, 9);
        Assert.All(l.Winders, w => Assert.True(w.Outline.Length >= 3));
        var sl = StairSolver.Resolve(StairSpec.Default() with { Shape = "straight-landing" }, 3.0, new StairInputs(Landing: 1.5));
        Assert.Equal(1.5, sl.LandingLength, 9);
        Assert.Equal(8 * sl.Tread + 1.5, sl.Flights[1].Start.X, 9);
    }

    [Fact]
    public void A_stair_builds_its_parts_its_symbol_and_its_quantities()
    {
        var f = TwoStoreys(out _);
        var id = Stair(f, "u");
        var g = f.Session.Geometry(id)!;
        Assert.Contains(g.Parts, p => p.Key == "flight:0");
        Assert.Contains(g.Parts, p => p.Key == "flight:1");
        Assert.Contains(g.Parts, p => p.Key == "landing:0");
        Assert.Contains(g.Parts, p => p.Key == "finish");
        Assert.Contains(g.Parts, p => p.Key == "railing:left");
        Assert.All(g.Parts, p => Assert.True(Measure.Volume(p.Solid) > 1e-6, p.Name));
        // A flight of 9 risers over 1.5 m: concrete about the waist slab plus the steps.
        var flight = g.Parts.First(p => p.Key == "flight:0");
        Assert.InRange(Measure.Volume(flight.Solid), 0.35, 0.9);
        var (min, max) = (Measure.Bounds(flight.Solid)!.Value.Min, Measure.Bounds(flight.Solid)!.Value.Max);
        Assert.Equal(-0.5, min.Y, 6);
        Assert.Equal(0.5, max.Y, 6);
        Assert.Equal(1.5 - 0.03, max.Z, 6);                             // the concrete stops a finish under the landing level
        // The plan's pick lines: the risers, the sides, the landing, the walking line and its arrow (drawn cut by the plan's marks).
        Assert.True(g.Plan!.Count(i => i.Kind == "outline") >= 8);
        var q = f.Session.Quantities(id);
        Assert.Equal(2, q.Count(s => s.Name == "Qto_StairFlightBaseQuantities"));
        var own = q.Single(s => s.Name == "Lapin_StairQuantities");
        Assert.Equal(18, own.Quantities.Single(x => x.Name == "NumberOfRiser").Value, 9);
        Assert.True(own.Quantities.Single(x => x.Name == "ConcreteVolume").Value > 1);
    }

    [Fact]
    public void The_floor_above_gets_an_opening_that_follows_the_stair_and_goes_with_it()
    {
        var f = TwoStoreys(out var upper);
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-2, -2), new JsonArray(8, -2), new JsonArray(8, 6), new JsonArray(-2, 6)) })!["id"]!;
        var before = f.Session.Geometry(slab)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var id = Stair(f, "straight");
        var opening = StairBuilder.OpeningOf(f.Model, id);
        Assert.NotNull(opening);
        Assert.Equal(slab, f.Model.RelatingOf(opening.Id, IfcClass.RelVoidsElement)!.Id);
        var after = f.Session.Geometry(slab)!.Parts.Sum(p => Measure.Volume(p.Solid));
        Assert.True(after < before - 0.1, $"{before} → {after}");
        // The stair moved: the opening's outline is read from the stair, so the floor follows without a second edit.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["x"] = 1, ["y"] = 1 });
        var contour = Slabs.HoleContour(f.Model, f.Model.Get(opening.Id)!);
        Assert.True(contour.Min(p => p.Y) > 0.4);
        // Switched off, the opening goes; switched on, it comes back; deleted with the stair.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = true });
        Assert.Null(StairBuilder.OpeningOf(f.Model, id));
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = false });
        Assert.NotNull(StairBuilder.OpeningOf(f.Model, id));
        f.Run("element.delete", new JsonObject { ["id"] = id });
        Assert.Null(f.Model.Get(id));
        Assert.Empty(f.Model.OfClass(IfcClass.OpeningElement));
        Assert.Equal(before, f.Session.Geometry(slab)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
    }

    /// <summary>The floor opening keeps its GlobalId when the stair moves under another slab or the opening is switched off and on (audit 24.12.2026, E23).</summary>
    [Fact]
    public void A_stairs_opening_keeps_its_id_under_another_slab_and_when_made_again()
    {
        var f = TwoStoreys(out var upper);
        JsonArray Box(double x0, double x1) => new(new JsonArray(x0, -2), new JsonArray(x1, -2), new JsonArray(x1, 6), new JsonArray(x0, 6));
        var first = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = Box(-2, 8) })!["id"]!;
        var second = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = Box(20, 30) })!["id"]!;
        var id = Stair(f, "straight");
        var opening = StairBuilder.OpeningOf(f.Model, id)!.Id;
        Assert.Equal(first, f.Model.RelatingOf(opening, IfcClass.RelVoidsElement)!.Id);
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["x"] = 22, ["y"] = 0 });
        Assert.Equal(opening, StairBuilder.OpeningOf(f.Model, id)!.Id);
        Assert.Equal(second, f.Model.RelatingOf(opening, IfcClass.RelVoidsElement)!.Id);
        Assert.Single(f.Model.OfClass(IfcClass.OpeningElement));
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = true });
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = false });
        var again = StairBuilder.OpeningOf(f.Model, id)!.Id;
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = true });
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["noOpening"] = false });
        Assert.Equal(again, StairBuilder.OpeningOf(f.Model, id)!.Id);
        Assert.Equal(GlobalId.Derive(id, "stairOpening"), again);
    }

    [Fact]
    public void A_stair_follows_its_type_and_what_it_fixes()
    {
        var f = TwoStoreys(out _);
        var id = Stair(f, "straight");
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!;
        Assert.Single(f.Session.Geometry(id)!.Parts, p => p.Key!.StartsWith("flight:", StringComparison.Ordinal));
        var spec = StairSpec.From(type.Attrs["spec"])! with { Shape = "l", Turn = "winders" };
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type.Id, ["spec"] = spec.ToJson() });
        var g = f.Session.Geometry(id)!;
        Assert.Equal(2, g.Parts.Count(p => p.Key!.StartsWith("flight:", StringComparison.Ordinal)));
        Assert.Contains(g.Parts, p => p.Key == "winders");
        Assert.Equal("QUARTER_WINDING_STAIR", f.Model.Get(id)!.PredefinedType);
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["risers"] = 20, ["width"] = 1.2 });
        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(20, (int)check["risers"]!);
        Assert.Equal(1.2, (double)check["width"]!, 9);
        Assert.Contains(((JsonArray)check["checks"]!).OfType<JsonObject>(), c => (string?)c["key"] == "riser" && (bool)c["ok"]!);
        var preview = (JsonObject)f.Session.Query("architecture.stairPreview", new JsonObject { ["spec"] = StairSpec.Default().ToJson(), ["height"] = 2.8 })!;
        Assert.True(((JsonArray)preview["outlines"]!).Count >= 1);
        Assert.True(((JsonArray)preview["profile"]!).Count > 10);
    }

    [Fact]
    public void A_stair_exports_as_a_group_of_flights_landings_and_railings()
    {
        var f = TwoStoreys(out _);
        Stair(f, "u");
        var path = Path.Combine(Path.GetTempPath(), $"lapin-stair-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            var stair = Assert.Single(step.OfType("IFCSTAIR"));
            Assert.Equal(new StepEnum("HALF_TURN_STAIR"), stair[8]);
            Assert.Equal(2, step.OfType("IFCSTAIRFLIGHT").Count());
            Assert.Contains(step.OfType("IFCSLAB"), s => Equals(s[8], new StepEnum("LANDING")));
            Assert.Single(step.OfType("IFCRAILING"));
            Assert.Single(step.OfType("IFCSTAIRTYPE"));
            Assert.Contains(step.OfType("IFCRELAGGREGATES"), r => Equals(r[4], new StepRef(stair.Id)));
        }
        finally { File.Delete(path); }
    }

    // ─── Entrance steps (feedback report #33: a step at the porch) ─────────

    [Fact]
    public void Entrance_steps_take_a_rise_of_their_own_in_few_risers()
    {
        var spec = StairSpec.Entrance();
        Assert.Equal(0.45, spec.Rise);
        Assert.Equal("solid", spec.Construction.Kind);
        var r = StairSolver.Resolve(spec, spec.Rise!.Value);
        Assert.Equal(3, r.Risers);
        Assert.Equal(0.15, r.RiserHeight, 9);
        Assert.Equal(0.35, r.Tread, 9);
        Assert.Equal(2.0, r.Width, 9);
        Assert.True(r.Ok, string.Join("; ", r.Checks.Where(c => !c.Ok).Select(c => c.Label)));
        // One step of 150 mm: a single riser, within the entrance rules.
        var one = StairSolver.Resolve(spec, 0.15);
        Assert.Equal(1, one.Risers);
        Assert.True(one.Ok, string.Join("; ", one.Checks.Where(c => !c.Ok).Select(c => c.Label)));
        // Fixed to two risers over 300 mm.
        Assert.Equal(2, StairSolver.Resolve(spec, 0.30, new StairInputs(Risers: 2)).Risers);
        // A stair between storeys keeps at least two risers and three to a flight in its checks.
        var low = StairSolver.Resolve(StairSpec.Default(), 0.15);
        Assert.Equal(2, low.Risers);
        Assert.Contains(low.Checks, c => c.Key == "flight" && !c.Ok);
        // The spec survives its JSON, with the rule set's minimum.
        var back = StairSpec.From(spec.ToJson())!;
        Assert.Equal(0.45, back.Rise);
        Assert.Equal(1, back.Rules.MinRisers);
        Assert.Equal(3, StairSpec.From(StairSpec.Default().ToJson())!.Rules.MinRisers);
        Assert.Null(StairSpec.From(StairSpec.Default().ToJson())!.Rise);
    }

    [Fact]
    public void Entrance_steps_come_up_from_below_the_storey_to_its_level_as_solid_concrete()
    {
        var f = TwoStoreys(out var upper);
        // A floor above over the steps: they climb no storey, so they ask it for no opening.
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-3, -3), new JsonArray(3, -3), new JsonArray(3, 3), new JsonArray(-3, 3)) });
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["library"] = "entrance", ["x"] = 0, ["y"] = -1, ["x2"] = 0, ["y2"] = 0 })!["id"]!;
        var stair = f.Model.Get(id)!;
        Assert.Equal(-0.45, stair.Num("baseOffset"), 9);
        Assert.Null(StairBuilder.OpeningOf(f.Model, id));
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!;
        Assert.Equal("Entrance steps", type.Name);
        Assert.Equal("entrance", type.Str("library"));
        // Asked again, the library gives the project's copy, not a second one; a plain stair still takes a storey type.
        Assert.Equal(type.Id, (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = "entrance" })!["id"]!);
        var plain = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 10, ["y"] = 0, ["x2"] = 11, ["y2"] = 0 })!["id"]!;
        Assert.NotEqual(type.Id, f.Model.RelatingOf(plain, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal(18, (int)((JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = plain })!)["risers"]!);

        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(3, (int)check["risers"]!);
        Assert.Equal(-0.45, (double)check["fromLevel"]!, 9);
        Assert.Equal(0.0, (double)check["toLevel"]!, 9);
        Assert.Null(check["topStorey"]);
        Assert.True((bool)check["ok"]!);
        // One solid of concrete from the ground (−0.45, a finish under) to a finish under ±0.00, 2 m wide, climbing +Y.
        var g = f.Session.Geometry(id)!;
        var flight = g.Parts.Single(p => p.Key == "flight:0");
        var (min, max) = Measure.Bounds(flight.Solid)!.Value;
        Assert.Equal(-0.45 - 0.03, min.Z, 6);
        Assert.Equal(-0.03, max.Z, 6);
        Assert.Equal(-1.0, min.X, 6);
        Assert.Equal(1.0, max.X, 6);
        Assert.Equal(-1.0, min.Y, 6);
        Assert.Equal(-1.0 + 2 * 0.35, max.Y, 6);
        Assert.Equal(2.0 * 3 * 0.35 * 0.15, Measure.Volume(flight.Solid), 6);
        Assert.DoesNotContain(g.Parts, p => p.Key!.StartsWith("railing", StringComparison.Ordinal));

        // A lower rise keeps the top at ±0.00 and moves the foot up.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["rise"] = 0.30 });
        check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(2, (int)check["risers"]!);
        Assert.Equal(-0.30, (double)check["fromLevel"]!, 9);
        Assert.Equal(0.0, (double)check["toLevel"]!, 9);
        // One riser: no tread to build, the step is the porch's edge, said so.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["rise"] = 0.15 });
        g = f.Session.Geometry(id)!;
        Assert.DoesNotContain(g.Parts, p => p.Key!.StartsWith("flight:", StringComparison.Ordinal));
        Assert.NotNull(g.Diagnostics);
        Assert.Single(g.Plan!, i => i.Kind == "outline");
    }

    [Fact]
    public void A_stair_of_any_type_can_climb_a_rise_of_its_own_from_a_base_offset()
    {
        var f = TwoStoreys(out _);
        var id = Stair(f, "straight");
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["rise"] = 0.6, ["baseOffset"] = -0.6 });
        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(0.6, (double)check["height"]!, 9);
        Assert.Equal(-0.6, (double)check["fromLevel"]!, 9);
        Assert.Null(check["topStorey"]);
        // Freed, it climbs to the storey above again, from its base offset.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["rise"] = null, ["baseOffset"] = 0 });
        check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(3.0, (double)check["height"]!, 9);
        Assert.NotNull(check["topStorey"]);
        // Its type changed to entrance steps: its top comes to the storey's level.
        var entrance = (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = "entrance" })!["id"]!;
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["typeId"] = entrance });
        Assert.Equal(-0.45, f.Model.Get(id)!.Num("baseOffset"), 9);
        // The type's rise changed: its stairs keep their tops.
        var spec = StairSpec.From(f.Model.Get(entrance)!.Attrs["spec"])! with { Rise = 0.60 };
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = entrance, ["spec"] = spec.ToJson() });
        Assert.Equal(-0.60, f.Model.Get(id)!.Num("baseOffset"), 9);
    }

    [Fact]
    public void A_porch_is_a_floor_outside_the_walls_with_its_top_at_the_storey_level()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 });
        var porch = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(2, -0.2), new JsonArray(4, -0.2), new JsonArray(4, -1.7), new JsonArray(2, -1.7)) })!["id"]!;
        Assert.Equal(0.0, Slabs.Top(f.Model, f.Model.Get(porch)!), 9);
        var (min, max) = Measure.Bounds(f.Session.Geometry(porch)!.Parts[0].Solid)!.Value;
        Assert.True(max.Z <= 1e-6 && max.Z > -0.05, $"{max.Z}");
        // The steps in front of it, coming up to its edge.
        var steps = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["library"] = "entrance", ["x"] = 3, ["y"] = -1.7 - 0.7, ["x2"] = 3, ["y2"] = 0 })!["id"]!;
        var top = (JsonArray)((JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = steps })!)["top"]!;
        Assert.Equal(-1.7, (double)top[1]!, 6);
    }

    [Fact]
    public void Entrance_steps_export_their_flight_numbers_to_IFC()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["library"] = "entrance", ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 });
        var path = Path.Combine(Path.GetTempPath(), $"lapin-steps-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            Assert.Equal(new StepEnum("STRAIGHT_RUN_STAIR"), Assert.Single(step.OfType("IFCSTAIR"))[8]);
            var flight = Assert.Single(step.OfType("IFCSTAIRFLIGHT"));
            Assert.Equal(3L, flight[8]);
            Assert.Equal(2L, flight[9]);
            Assert.Equal(0.15, Convert.ToDouble(flight[10]), 6);
            Assert.Equal(0.35, Convert.ToDouble(flight[11]), 6);
            var text = File.ReadAllText(path);
            Assert.Contains("'Pset_StairCommon'", text);
            Assert.Contains("IFCPROPERTYSINGLEVALUE('NumberOfRiser',$,IFCCOUNTMEASURE(3),$)", text);
        }
        finally { File.Delete(path); }
    }

    /// <summary>
    /// The posts of a stair's railing (report #88): each stands on the tread, landing or winder under it (the highest top of
    /// the stair's own parts under its footprint), not in the air along the nosing line; and reaches the handrail.
    /// </summary>
    static List<(Vec2 At, double Bottom, double Top)> Posts(ElementGeometry g)
    {
        var posts = new List<(Vec2, double, double)>();
        foreach (var part in g.Parts.Where(p => p.Key!.StartsWith("railing:", StringComparison.Ordinal)))
        {
            // The part is its shells side by side: group the vertices by the faces that share them.
            var s = part.Solid;
            var root = Enumerable.Range(0, s.Vertices.Length).ToArray();
            int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
            foreach (var f in s.Faces) foreach (var v in f.Outer) root[Find(v)] = Find(f.Outer[0]);
            foreach (var shell in Enumerable.Range(0, s.Vertices.Length).GroupBy(Find))
            {
                var pts = shell.Select(v => s.Vertices[v]).ToList();
                var (dx, dy) = (pts.Max(p => p.X) - pts.Min(p => p.X), pts.Max(p => p.Y) - pts.Min(p => p.Y));
                if (dx > 0.06 || dy > 0.06) continue;   // a handrail or a bottom rail
                // The handrail's upright step where it meets a landing's (forum topic 104), and a post on the floor at the foot,
                // half a tread before the first riser: not on the stair.
                if (pts.Max(p => p.Z) - pts.Min(p => p.Z) < 0.3 || Math.Abs(pts.Min(p => p.Z)) < 1e-6) continue;
                posts.Add((new Vec2((pts.Max(p => p.X) + pts.Min(p => p.X)) / 2, (pts.Max(p => p.Y) + pts.Min(p => p.Y)) / 2), pts.Min(p => p.Z), pts.Max(p => p.Z)));
            }
        }
        return posts;
    }

    static double? StairTopUnder(ElementGeometry g, Vec2 at, double half)
    {
        var tops = g.Parts.Where(p => !p.Key!.StartsWith("railing", StringComparison.Ordinal))
            .SelectMany(p => p.Solid.Faces.Where(f => f.Normal.Z > 0.99).Select(f => f.Outer.Select(v => p.Solid.Vertices[v]).ToList())).ToList();
        double? best = null;
        var k = half * 0.9;
        foreach (var w in (Vec2[])[at, at + new Vec2(-k, -k), at + new Vec2(k, -k), at + new Vec2(k, k), at + new Vec2(-k, k)])
            foreach (var t in tops)
                if (Polygon2.Contains(t.Select(v => v.Xy).ToList(), w) && (best is not { } b || t[0].Z > b)) best = t[0].Z;
        return best;
    }

    static string StairOf(Fixture f, StairSpec spec, string turn = "left")
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0, ["turn"] = turn })!["id"]!;
    }

    [Fact]
    public void A_straight_stair_s_railing_posts_stand_on_the_treads_under_them()
    {
        var f = TwoStoreys(out _);
        var rail = new StairRailing("both", 0.9, 0.04, 0.03, 0.5);
        var id = StairOf(f, StairSpec.Default() with { Shape = "straight", Railing = rail, Name = "posts" });
        var g = f.Session.Geometry(id)!;
        var r = StairSolver.Resolve(StairSpec.Default(), 3.0);
        var posts = Posts(g);
        Assert.True(posts.Count >= 10, $"{posts.Count} posts");
        // The last two posts on each side stand on the floor above (not one of the stair's parts): at the top nosing, and where
        // the handrail ends half a tread past it (forum topic 104).
        Assert.Equal(4, posts.Count(p => Math.Abs(p.Bottom - 3.0) < 1e-6));
        foreach (var (at, bottom, top) in posts.Where(p => Math.Abs(p.Bottom - 3.0) >= 1e-6))
        {
            var under = StairTopUnder(g, at, rail.PostSize / 2);
            Assert.True(under != null, $"a post at {at} off the stair");
            Assert.Equal(under!.Value, bottom, 3);
            // The handrail keeps its height over the nosing line (from the first nosing to the floor above).
            var pitch = r.RiserHeight + Math.Clamp(at.X, 0, (r.Risers - 1) * r.Tread) * r.RiserHeight / r.Tread;
            Assert.Equal(pitch + rail.Height, top, 3);
        }
        // Some stand a good way under the nosing line: the treads, not the line, carry them.
        Assert.Contains(posts, p => p.Top - p.Bottom > rail.Height + r.RiserHeight / 4);
    }

    [Theory]
    [InlineData("l", "landing", "bar")]
    [InlineData("l", "winders", "balusters")]
    [InlineData("u", "landing", "glass")]
    [InlineData("curved", "landing", "bar")]
    [InlineData("square", "landing", "bar")]
    [InlineData("square", "winders", "balusters")]
    public void A_turned_stair_s_railing_posts_stand_on_its_treads_landings_and_winders(string shape, string turn, string style)
    {
        var f = TwoStoreys(out _);
        var rail = new StairRailing("both", 0.9, 0.04, 0.03, 0.5, style);
        var spec = StairSpec.Default() with { Shape = shape, Turn = turn, Winders = 3, Railing = rail, Name = $"{shape} posts" };
        if (shape == "curved") spec = spec with { InnerRadius = 1.5, Width = 1.2 };
        var g = f.Session.Geometry(StairOf(f, spec))!;
        var posts = Posts(g);
        Assert.True(posts.Count >= 10, $"{posts.Count} posts");
        // The top ones, on the floor above, between the last nosing and half a tread past it (forum topic 104).
        Assert.InRange(posts.Count(p => Math.Abs(p.Bottom - 3.0) < 1e-6), 2, 6);
        foreach (var (at, bottom, top) in posts.Where(p => Math.Abs(p.Bottom - 3.0) >= 1e-6))
        {
            var under = StairTopUnder(g, at, (style == "balusters" ? Math.Max(0.012, rail.PostSize * 0.6) : rail.PostSize) / 2);
            Assert.True(under != null, $"a post at {at} off the stair");
            Assert.Equal(under!.Value, bottom, 3);
            // Its full height over a tread or landing; over winders the handrail climbs the turn's corner in a straight line, a little under the steps.
            Assert.True(top - bottom >= rail.Height - (turn == "winders" ? 0.1 : 1e-3), $"a post at {at} {top - bottom:0.000} high");
        }
    }

    // ─── A U with winders at both corners and straight treads between (tester's report #109) ─────────

    static StairSpec WinderU(int w1 = 2, int? w2 = 2, int between = 1) =>
        StairSpec.Default("Winder U") with { Shape = "u", Turn = "winders", Winders = w1, WindersEnd = w2, Between = between, Width = 0.9 };

    /// <summary>How far the walking line (the centre of the width, round the corners through the squares' middles) runs over a polygon.</summary>
    static double GoingOn(Resolved r, IReadOnlyList<Vec2> outline)
    {
        var line = new List<Vec2>();
        foreach (var fl in r.Flights) { line.Add(fl.Start); line.Add(fl.Start + fl.Dir * ((fl.Risers - 1) * r.Tread)); }
        // Into each corner square's middle and out of it: the walking line turns a right angle there.
        var path = new List<Vec2> { line[0] };
        for (var i = 1; i < line.Count; i++)
        {
            if (i % 2 == 0)
            {
                path.Add(line[i - 1] + r.Flights[i / 2 - 1].Dir * (r.Width / 2));
            }
            path.Add(line[i]);
        }
        var length = 0.0;
        const int steps = 4000;
        for (var i = 0; i + 1 < path.Count; i++)
        {
            var (a, b) = (path[i], path[i + 1]);
            for (var k = 0; k < steps; k++)
                if (Polygon2.Contains(outline, a + (b - a) * ((k + 0.5) / steps))) length += (b - a).Length / steps;
        }
        return length;
    }

    [Fact]
    public void A_U_stair_turns_with_winders_at_each_corner_and_straight_treads_between()
    {
        var r = StairSolver.Resolve(WinderU(), 3.0);
        var (h, b, w) = (r.RiserHeight, r.Tread, r.Width);
        // Three flights: up, the short side's tread, back; two winders in each corner.
        Assert.Equal(3, r.Flights.Count);
        Assert.Equal(4, r.Winders.Count);
        Assert.Equal([2, 2], r.Corners);
        Assert.Equal(1, r.Between);
        Assert.Equal(2, r.Flights[1].Risers);
        Assert.Equal(new Vec2(0, 1), r.Flights[1].Dir);
        Assert.Equal(new Vec2(-1, 0), r.Flights[2].Dir);
        // Every riser counted once: the flights' risers and the winders less the two the corners share with the flights.
        Assert.Equal(r.Risers, r.Flights.Sum(f => f.Risers) + r.Winders.Count - 2);
        // Each step a riser up from the one before: flight, winders, the tread between, winders, flight, to the floor above.
        Assert.Equal(r.Flights[0].Risers * h, r.Winders[0].Z, 9);
        Assert.Equal(r.Winders[1].Z, r.Flights[1].Z0, 9);
        Assert.Equal(r.Flights[1].Z0 + 2 * h, r.Winders[2].Z, 9);
        Assert.Equal(r.Winders[3].Z, r.Flights[2].Z0, 9);
        Assert.Equal(3.0, r.Flights[2].Z0 + r.Flights[2].Risers * h, 9);
        Assert.Equal(Enumerable.Range(r.Flights[0].Risers, 2).Concat(Enumerable.Range(r.Flights[0].Risers + 3, 2)), r.Winders.Select(x => x.Riser));
        // Each corner a square of the width; the well between the flights as wide as the tread between the corners.
        Assert.Equal(w * w, Math.Abs(Polygon2.SignedArea(r.Winders[0].Outline)) + Math.Abs(Polygon2.SignedArea(r.Winders[1].Outline)), 9);
        Assert.Equal(w * w, Math.Abs(Polygon2.SignedArea(r.Winders[2].Outline)) + Math.Abs(Polygon2.SignedArea(r.Winders[3].Outline)), 9);
        Assert.Equal(w + b, Vec2.Dot(r.Flights[2].Start - r.Flights[0].Start, new Vec2(0, 1)), 9);
        // On the walking line each of two winders in a quarter turn goes half the width; the tread between goes a tread.
        foreach (var wd in r.Winders) Assert.Equal(w / 2, GoingOn(r, wd.Outline), 0.005);
        Assert.Equal(b, GoingOn(r, r.FlightOutline(r.Flights[1])), 0.005);
        // Three IfcStairFlights' worth of straight flights; the short one belongs to the turn, not to the risers' bounds.
        Assert.True(r.Ok, string.Join("; ", r.Checks.Where(c => !c.Ok).Select(c => $"{c.Label} {c.Value}")));
        // The step numbers run 1 … n, one each.
        Assert.Equal(Enumerable.Range(1, r.Risers), StairMarks.StepCentres(r).Select(x => x.Number).OrderBy(x => x));
    }

    [Fact]
    public void A_U_stair_with_the_same_winders_at_each_corner_and_none_between_fans_round_the_half_turn_as_before()
    {
        var before = StairSolver.Resolve(StairSpec.Default() with { Shape = "u", Turn = "winders", Winders = 3 }, 3.0);
        Assert.Equal(2, before.Flights.Count);
        Assert.Equal(6, before.Winders.Count);
        Assert.Equal(0, before.Between);
        // A different count at each corner turns at each on its own, the corners side by side.
        var uneven = StairSolver.Resolve(WinderU(2, 3, 0), 3.0);
        Assert.Equal(3, uneven.Flights.Count);
        Assert.Equal(1, uneven.Flights[1].Risers);
        Assert.Equal(5, uneven.Winders.Count);
        Assert.Equal(uneven.Risers, uneven.Flights.Sum(f => f.Risers) + uneven.Winders.Count - 2);
        // The instance's own counts come before its type's.
        var own = StairSolver.Resolve(WinderU(), 3.0, new StairInputs(Winders: 3, WindersEnd: 1, Between: 2));
        Assert.Equal([3, 1], own.Corners);
        Assert.Equal(2, own.Between);
        Assert.Equal(3, own.Flights[1].Risers);
        // An L takes its corner's count from the stair too.
        var l = StairSolver.Resolve(StairSpec.Default() with { Shape = "l", Turn = "winders", Winders = 3 }, 3.0, new StairInputs(Winders: 2));
        Assert.Equal(2, l.Winders.Count);
    }

    [Fact]
    public void A_placed_winder_U_builds_its_three_flights_and_winders_is_changed_on_the_stair_and_exports_each_flight()
    {
        var f = TwoStoreys(out _);
        var type = (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = "winder-u" })!["id"]!;
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
        Assert.Equal("HALF_WINDING_STAIR", f.Model.Get(id)!.PredefinedType);
        var g = f.Session.Geometry(id)!;
        Assert.Equal(3, g.Parts.Count(p => p.Key!.StartsWith("flight:", StringComparison.Ordinal)));
        Assert.Contains(g.Parts, p => p.Key == "winders");
        Assert.Null(g.Diagnostics);
        // The tread finish: the flights' treads, the tread between and both corners.
        var q = f.Session.Quantities(id).Single(s => s.Name == "Lapin_StairQuantities");
        var r = StairSolver.Resolve(StairSpec.Library["winder-u"](), 3.0);
        var treads = r.Flights.Sum(x => (x.Risers - 1) * r.Tread * r.Width) + 2 * r.Width * r.Width;
        Assert.Equal(treads, q.Quantities.Single(x => x.Name == "FinishArea").Value, 6);
        // The railing's posts stand on its treads and winders, both sides.
        foreach (var (at, bottom, _) in Posts(g).Where(p => Math.Abs(p.Bottom - 3.0) >= 1e-6))
            Assert.True(StairTopUnder(g, at, 0.015) is { } under && Math.Abs(under - bottom) < 1e-3, $"a post at {at} off the stair");
        // Changed on the stair: two treads between, three winders at the second corner.
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["treadsBetween"] = 2, ["windersEnd"] = 3 });
        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        Assert.Equal(2, (int)check["between"]!);
        Assert.Equal(3, (int)((JsonArray)check["corners"]!)[1]!);
        Assert.Equal(5, (int)check["winders"]!);
        var path = Path.Combine(Path.GetTempPath(), $"lapin-winder-u-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            var flights = step.OfType("IFCSTAIRFLIGHT").ToList();
            Assert.Equal(3, flights.Count(x => Equals(x[12], new StepEnum("STRAIGHT"))));
            Assert.Single(flights, x => Equals(x[12], new StepEnum("WINDER")));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void L_stair_supports_custom_landing_step_and_independent_landing_dimensions()
    {
        var f = TwoStoreys(out _);
        var id = Stair(f, "l");
        f.Run("architecture.updateStair", new JsonObject { ["id"] = id, ["landingRiser"] = 4, ["landing"] = 1.6, ["landingWidth"] = 1.3 });
        var check = (JsonObject)f.Session.Query("architecture.stairCheck", new JsonObject { ["id"] = id })!;
        var flights = ((JsonArray)check["flights"]!).Select(x => (int)x!).ToArray();
        Assert.Equal(4, flights[0]);
        Assert.True(flights[1] > 4);

        var (r, _, _) = StairBuilder.Resolve(f.Model, f.Model.Get(id)!)!.Value;
        var ld = Assert.Single(r.Landings);
        var minX = ld.Outline.Min(p => p.X);
        var maxX = ld.Outline.Max(p => p.X);
        var minY = ld.Outline.Min(p => p.Y);
        var maxY = ld.Outline.Max(p => p.Y);
        Assert.Equal(1.6, maxX - minX, 6);
        Assert.Equal(1.3, maxY - minY, 6);
    }

    // ─── Four flights round a square well (a user's question, 24.12.2026: "the library stops at three") ─────────

    static StairSpec Four(string turn = "landing", int winders = 3, double gap = 0) =>
        StairSpec.Default("Four flights") with { Shape = "square", Turn = turn, Winders = winders, Gap = gap, Railing = new StairRailing("both", 0.9, 0.04, 0.03, 1.2) };

    /// <summary>The parts' outlines meet edge to edge, never overlapping: the area of their union is the sum of theirs (sampled on a grid).</summary>
    static void AssertNoOverlap(Resolved r)
    {
        var parts = r.Footprint().ToList();
        var all = parts.SelectMany(x => x).ToList();
        var (x0, x1, y0, y1) = (all.Min(p => p.X), all.Max(p => p.X), all.Min(p => p.Y), all.Max(p => p.Y));
        const double step = 0.0137;
        for (var x = x0 + step * 0.37; x < x1; x += step)
            for (var y = y0 + step * 0.71; y < y1; y += step)
                Assert.True(parts.Count(o => Polygon2.Contains(o, new Vec2(x, y))) <= 1, $"two parts over ({x:0.000}, {y:0.000})");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_four_flight_stair_climbs_round_a_well_on_three_landings_either_way(bool left)
    {
        var r = StairSolver.Resolve(Four(), 3.0, turnLeft: left);
        var (h, b, w) = (r.RiserHeight, r.Tread, r.Width);
        var side = left ? 1.0 : -1.0;
        Assert.Equal(18, r.Risers);
        // Four flights, the risers split evenly (the first ones taking what does not divide), each a quarter turn from the last.
        Assert.Equal([5, 5, 4, 4], r.Flights.Select(f => f.Risers));
        Assert.Equal(r.Risers, r.Flights.Sum(f => f.Risers));
        Assert.Equal(new Vec2(1, 0), r.Flights[0].Dir);
        Assert.Equal(new Vec2(0, side), r.Flights[1].Dir);
        Assert.Equal(new Vec2(-1, 0), r.Flights[2].Dir);
        Assert.Equal(new Vec2(0, -side), r.Flights[3].Dir);
        Assert.Equal(3, r.Landings.Count);
        Assert.Empty(r.Winders);
        // Each landing where its flight ends, the next flight leaving from it; the last flight reaches the floor above.
        for (var i = 0; i < 3; i++)
        {
            var top = r.Flights[i].Z0 + r.Flights[i].Risers * h;
            Assert.Equal(top, r.Landings[i].Z, 9);
            Assert.Equal(top, r.Flights[i + 1].Z0, 9);
        }
        Assert.Equal(3.0, r.Flights[3].Z0 + r.Flights[3].Risers * h, 9);
        // The well: a rectangle the flights' inner sides close round, as long on each side as the longest flight along it; the
        // shorter flight's corner landing longer by the difference. The last flight arrives on the line of the first one's inner side.
        var wellX = 4 * b;
        var wellY = 4 * b;
        Assert.Equal(w * w, Math.Abs(Polygon2.SignedArea(r.Landings[0].Outline)), 9);
        Assert.Equal(w * (w + b), Math.Abs(Polygon2.SignedArea(r.Landings[1].Outline)), 9);
        Assert.Equal(w * (w + b), Math.Abs(Polygon2.SignedArea(r.Landings[2].Outline)), 9);
        var last = r.Flights[3];
        Assert.Equal(side * w / 2, (last.Start + last.Dir * ((last.Risers - 1) * b)).Y, 9);
        Assert.Equal(-w / 2 + 4 * b - wellX, last.Start.X, 9);
        Assert.Equal(side * (w / 2 + wellY), r.Flights[2].Start.Y + (left ? -w / 2 : w / 2), 9);
        // Nothing inside the well, the parts edge to edge.
        var centre = new Vec2(4 * b - wellX / 2, side * (w / 2 + wellY / 2));
        Assert.DoesNotContain(r.Footprint(), o => Polygon2.Contains(o, centre));
        AssertNoOverlap(r);
        Assert.True(r.Ok, string.Join("; ", r.Checks.Where(c => !c.Ok).Select(c => $"{c.Label} {c.Value}")));
        Assert.Equal("THREE_QUARTER_TURN_STAIR", r.Spec.PredefinedType);
        // The step numbers run 1 … n, one each.
        Assert.Equal(Enumerable.Range(1, r.Risers), StairMarks.StepCentres(r).Select(x => x.Number).OrderBy(x => x));
    }

    [Fact]
    public void A_four_flight_stair_turns_its_three_corners_by_winders_and_takes_its_well_and_first_flight_from_the_type()
    {
        var r = StairSolver.Resolve(Four("winders", 3) with { Width = 0.9 }, 3.0);
        var h = r.RiserHeight;
        // Three winders in each corner: six risers to the corners, the twelve others three to a flight.
        Assert.Equal([3, 3, 3], r.Corners);
        Assert.Equal(9, r.Winders.Count);
        Assert.Equal([3, 3, 3, 3], r.Flights.Select(f => f.Risers));
        Assert.Equal(r.Risers, r.Flights.Sum(f => f.Risers) + r.Winders.Count - 3);
        Assert.Empty(r.Landings);
        // Each step a riser up from the one before: flight, winders, flight … to the floor above.
        var expected = new List<int>();
        var riser = 0;
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(riser * h, r.Flights[i].Z0, 9);
            riser += r.Flights[i].Risers;
            if (i == 3) break;
            for (var k = 0; k < 3; k++) expected.Add(riser + k);
            riser += 2;
        }
        Assert.Equal(expected, r.Winders.Select(x => x.Riser));
        Assert.All(r.Winders, x => Assert.Equal(x.Riser * h, x.Z, 9));
        Assert.Equal(3.0, r.Flights[3].Z0 + r.Flights[3].Risers * h, 9);
        // Each corner a square of the width.
        for (var c = 0; c < 3; c++) Assert.Equal(0.81, r.Winders.Skip(3 * c).Take(3).Sum(x => Math.Abs(Polygon2.SignedArea(x.Outline))), 9);
        AssertNoOverlap(r);
        Assert.Equal(Enumerable.Range(1, r.Risers), StairMarks.StepCentres(r).Select(x => x.Number).OrderBy(x => x));
        Assert.Equal("THREE_QUARTER_WINDING_STAIR", r.Spec.PredefinedType);
        // The corners one by one, on the type and on the stair.
        var each = StairSolver.Resolve(Four("winders", 2) with { WindersMid = 3, WindersEnd = 1 }, 3.0);
        Assert.Equal([2, 3, 1], each.Corners);
        Assert.Equal(6, each.Winders.Count);
        Assert.Equal(each.Risers, each.Flights.Sum(f => f.Risers) + each.Winders.Count - 3);
        var own = StairSolver.Resolve(Four("winders", 2), 3.0, new StairInputs(Winders: 1, WindersMid: 2, WindersEnd: 3));
        Assert.Equal([1, 2, 3], own.Corners);
        AssertNoOverlap(own);
        // A well wider than the flights: each flight starts past its corner, a landing between the winders and it.
        var wide = StairSolver.Resolve(Four("winders", 3, gap: 1.5), 3.0);
        Assert.Equal(3, wide.Landings.Count);
        Assert.All(wide.Landings, l => Assert.Equal(wide.Width * (1.5 - 2 * wide.Tread), Math.Abs(Polygon2.SignedArea(l.Outline)), 9));
        AssertNoOverlap(wide);
        // The first flight's risers as the type says, the rest evenly.
        var first = StairSolver.Resolve(Four() with { LandingRiser = 6 }, 3.0);
        Assert.Equal([6, 4, 4, 4], first.Flights.Select(f => f.Risers));
        AssertNoOverlap(first);
        // Too few risers for four flights: a straight one.
        Assert.Single(StairSolver.Resolve(Four() with { Rules = StairRules.Entrance }, 0.45).Flights);
    }

    [Fact]
    public void A_four_flight_stair_s_plan_draws_every_riser_and_walks_round_its_three_corners()
    {
        var r = StairSolver.Resolve(Four(), 3.0);
        var whole = StairPlan.Of(r, null);
        // Every riser's line across its flight.
        var risers = 0;
        foreach (var fl in r.Flights)
            for (var k = 1; k <= fl.Risers; k++)
            {
                var a = fl.Start + fl.Dir * ((k - 1) * r.Tread);
                if (whole.Lines.Any(l => l.Points.Length == 2 && (l.Points[0] + l.Points[1]) * 0.5 is var m && (m - a).Length < 1e-6)) risers++;
            }
        Assert.Equal(r.Risers, risers);
        // One walking line from the foot to the top, through each flight's middle line, its arrow at the top.
        var path = Assert.Single(whole.Paths);
        Assert.Equal(r.Top.At.X, path[^1].X, 6);
        Assert.Equal(r.Top.At.Y, path[^1].Y, 6);
        foreach (var fl in r.Flights) Assert.Contains(path, p => (p - (fl.Start + fl.Dir * ((fl.Risers - 1) * r.Tread))).Length < 1e-6);
        Assert.Contains(whole.Walk, w => w.Points.Length == 3 && (w.Points[1] - r.Top.At).Length < 1e-6);
        // Cut at 1.20 m: the break across the second flight, the rest past it dashed.
        var cut = StairPlan.Of(r, 1.2);
        Assert.Single(cut.Breaks);
        Assert.Contains(cut.Lines, l => l.Above);
        Assert.Contains(cut.Lines, l => !l.Above);
        Assert.True(r.Flights[1].Z0 < 1.2 && 1.2 < r.Flights[1].Z0 + r.Flights[1].Risers * r.RiserHeight);
    }

    [Theory]
    [InlineData("four-flight", "THREE_QUARTER_TURN_STAIR", 3, 0)]
    [InlineData("four-flight-winders", "THREE_QUARTER_WINDING_STAIR", 0, 1)]
    public void A_placed_four_flight_stair_builds_its_flights_opens_the_floor_above_and_exports_four_flights(string key, string predefined, int landings, int winderFlights)
    {
        var f = TwoStoreys(out var upper);
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-3, -3), new JsonArray(5, -3), new JsonArray(5, 5), new JsonArray(-3, 5)) })!["id"]!;
        var type = (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = key })!["id"]!;
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
        Assert.Equal(predefined, f.Model.Get(id)!.PredefinedType);
        var g = f.Session.Geometry(id)!;
        Assert.Null(g.Diagnostics);
        Assert.Equal(4, g.Parts.Count(p => p.Key!.StartsWith("flight:", StringComparison.Ordinal)));
        Assert.Equal(winderFlights, g.Parts.Count(p => p.Key == "winders"));
        Assert.NotNull(StairBuilder.OpeningOf(f.Model, id));
        Assert.Equal(slab, f.Model.RelatingOf(StairBuilder.OpeningOf(f.Model, id)!.Id, IfcClass.RelVoidsElement)!.Id);
        // The railing's posts stand on its treads, landings and winders, both sides.
        foreach (var (at, bottom, _) in Posts(g).Where(p => Math.Abs(p.Bottom - 3.0) >= 1e-6))
            Assert.True(StairTopUnder(g, at, 0.015) is { } under && Math.Abs(under - bottom) < 1e-3, $"a post at {at} off the stair");
        // The tread finish: the flights' treads and the corners (landings or winders), each square of the width.
        var q = f.Session.Quantities(id).Single(s => s.Name == "Lapin_StairQuantities");
        var r = StairSolver.Resolve(StairSpec.Library[key](), 3.0);
        var finish = r.Flights.Sum(x => (x.Risers - 1) * r.Tread * r.Width) +
            r.Landings.Sum(l => Math.Abs(Polygon2.SignedArea(l.Outline))) + r.Winders.Sum(x => Math.Abs(Polygon2.SignedArea(x.Outline)));
        Assert.Equal(finish, q.Quantities.Single(x => x.Name == "FinishArea").Value, 6);
        var path = Path.Combine(Path.GetTempPath(), $"lapin-four-flight-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            var flights = step.OfType("IFCSTAIRFLIGHT").ToList();
            Assert.Equal(4, flights.Count(x => Equals(x[12], new StepEnum("STRAIGHT"))));
            Assert.Equal(winderFlights, flights.Count(x => Equals(x[12], new StepEnum("WINDER"))));
            Assert.Equal(landings, step.OfType("IFCSLAB").Count(x => Equals(x.Args[^1], new StepEnum("LANDING"))));
            Assert.Contains(step.OfType("IFCSTAIR"), x => Equals(x.Args[^1], new StepEnum(predefined)));
        }
        finally { File.Delete(path); }
    }

    /// <summary>A railing's posts on one side: where each stands in plan, its foot and its top.</summary>
    static List<(Vec2 At, double Bottom, double Top)> PostsOn(ElementGeometry g, string side)
    {
        var posts = new List<(Vec2, double, double)>();
        var s = g.Parts.Single(p => p.Key == $"railing:{side}").Solid;
        var root = Enumerable.Range(0, s.Vertices.Length).ToArray();
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        foreach (var f in s.Faces) foreach (var v in f.Outer) root[Find(v)] = Find(f.Outer[0]);
        foreach (var shell in Enumerable.Range(0, s.Vertices.Length).GroupBy(Find))
        {
            var pts = shell.Select(v => s.Vertices[v]).ToList();
            if (pts.Max(p => p.X) - pts.Min(p => p.X) > 0.06 || pts.Max(p => p.Y) - pts.Min(p => p.Y) > 0.06 || pts.Max(p => p.Z) - pts.Min(p => p.Z) < 0.3) continue;
            posts.Add((new Vec2((pts.Max(p => p.X) + pts.Min(p => p.X)) / 2, (pts.Max(p => p.Y) + pts.Min(p => p.Y)) / 2), pts.Min(p => p.Z), pts.Max(p => p.Z)));
        }
        return posts;
    }

    /// <summary>
    /// The guide's picture of a four-flight stair (27.12.2026) showed its railings round the well crowded with posts, three a few
    /// centimetres apart at each corner. Each side's railing is one line round the stair, turning the one way at each corner with no
    /// step back: the inner one along the well's edges (round a landing's corner, or across the winders by the well's corner), the
    /// outer one round the outside, the two never crossing; the line passes over itself in plan only where the top flight comes
    /// round over the foot, a storey up. No two posts on a side closer than half a tread (as at any stair's foot and top), none off the stair.
    /// </summary>
    [Theory]
    [InlineData("four-flight", "left")]
    [InlineData("four-flight", "right")]
    [InlineData("four-flight-winders", "left")]
    [InlineData("four-flight-winders", "right")]
    public void A_four_flight_stair_s_railings_go_round_its_well_and_its_outside_with_no_crowded_posts(string key, string turn)
    {
        var f = TwoStoreys(out _);
        var type = (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = key })!["id"]!;
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0, ["turn"] = turn })!["id"]!;
        var stair = f.Model.Get(id)!;
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        var (b, w) = (r.Tread, r.Width);
        const double inset = 0.05;
        var left = turn == "left";
        // The well: the rectangle the flights' inner sides close round.
        var inner = r.Flights.Select(fl => (A: fl.Start + fl.Left * ((left ? 1 : -1) * w / 2), Run: (fl.Risers - 1) * b, fl.Dir)).ToList();
        var corners = inner.SelectMany(x => new[] { x.A, x.A + x.Dir * x.Run }).ToList();
        var (x0, x1, y0, y1) = (corners.Min(p => p.X), corners.Max(p => p.X), corners.Min(p => p.Y), corners.Max(p => p.Y));
        double Ring(Vec2 p) => Math.Max(Math.Max(x0 - p.X, p.X - x1), Math.Max(y0 - p.Y, p.Y - y1));
        Assert.True(x1 - x0 > 0.3 && y1 - y0 > 0.3, $"the well {x1 - x0} × {y1 - y0}");
        var lines = new Dictionary<string, List<(Vec2 P, double Z)>>();
        foreach (var side in new[] { "left", "right" })
        {
            var line = Assert.Single(StairBuilder.RailingLines(f.Model, stair, side));
            lines[side] = line;
            var well = side == turn;
            // The pieces in plan (the upright steps left out) each turn the one way from the last, by a quarter turn at most.
            var pts = line.Select(x => x.P).Where((p, i) => i == 0 || (p - line[i - 1].P).Length > 1e-6).ToList();
            for (var i = 0; i + 2 < pts.Count; i++)
            {
                var (u, v) = ((pts[i + 1] - pts[i]).Normalized(), (pts[i + 2] - pts[i + 1]).Normalized());
                Assert.True(Vec2.Dot(u, v) > -1e-9, $"{side}: the line steps back at {pts[i + 1]}");
                Assert.True((left ? 1 : -1) * Vec2.Cross(u, v) > -1e-9, $"{side}: the line turns the wrong way at {pts[i + 1]}");
            }
            // The heights never go down.
            for (var i = 0; i + 1 < line.Count; i++) Assert.True(line[i + 1].Z >= line[i].Z - 1e-9, $"{side}: the line drops at {line[i + 1].P}");
            // Between the foot's point and the top's, the inner line keeps the inset off the well's edges and the outer one the
            // width less the inset: the inner along the well round each of its three corners, the outer round the outside.
            foreach (var p in pts.Skip(1).Take(pts.Count - 2))
                Assert.True(Math.Abs(Ring(p) - (well ? inset : w - inset)) < 1e-6, $"{side}: {p} is {Ring(p)} off the well");
            if (well)
                foreach (var c in new[] { new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1) }.Where(c => (c - inner[0].A).Length > 1e-6))
                    Assert.Contains(pts, p => (p - c).Length < 2 * inset + 1e-6);
            // The handrail never comes back on itself (pieces more than 0.3 m apart along it): where the line passes over itself in
            // plan, it is a storey up.
            for (var i = 0; i + 1 < line.Count; i++)
            {
                var between = 0.0;
                for (var j = i + 2; j + 1 < line.Count; j++)
                {
                    between += (line[j].P - line[j - 1].P).Length;
                    if (between > 0.3 && Polyline2.SegmentsDistance(line[i].P, line[i + 1].P, line[j].P, line[j + 1].P) < 0.1)
                        Assert.True(Collisions.ClosestBetweenSegments(line[i].P.At(line[i].Z), line[i + 1].P.At(line[i + 1].Z), line[j].P.At(line[j].Z), line[j + 1].P.At(line[j + 1].Z), out _, out _) > 2.0,
                            $"{side}: the line comes back on itself at {line[j].P}");
                }
            }
        }
        // The inner and outer railings never cross, nor come near.
        foreach (var a in lines["left"].Zip(lines["left"].Skip(1)))
            foreach (var c in lines["right"].Zip(lines["right"].Skip(1)))
                Assert.True(Polyline2.SegmentsDistance(a.First.P, a.Second.P, c.First.P, c.Second.P) > w / 2, "the railings cross");

        var g = f.Session.Geometry(id)!;
        foreach (var side in new[] { "left", "right" })
        {
            var posts = PostsOn(g, side);
            Assert.True(posts.Count >= 6, $"{side}: {posts.Count} posts");
            // No two posts on a level closer than half a tread.
            for (var i = 0; i < posts.Count; i++)
                for (var j = i + 1; j < posts.Count; j++)
                    if (posts[i].Bottom < posts[j].Top && posts[j].Bottom < posts[i].Top)
                        Assert.True((posts[i].At - posts[j].At).Length >= b / 2 - 1e-3, $"{side}: posts {posts[i].At} and {posts[j].At} {(posts[i].At - posts[j].At).Length:0.000} apart");
            // Each stands on the stair (its foot on the floor, its top on the floor above), never farther than the spacing from the next.
            foreach (var (at, bottom, _) in posts.Where(p => p.Bottom > 1e-6 && Math.Abs(p.Bottom - 3.0) >= 1e-6))
                Assert.True(StairTopUnder(g, at, 0.015) is { } under && Math.Abs(under - bottom) < 1e-3, $"{side}: a post at {at} off the stair");
            // Where each post stands along the line (the first piece it lies on).
            var line = lines[side];
            double Station(Vec2 at)
            {
                var along = 0.0;
                for (var i = 0; i + 1 < line.Count; i++)
                {
                    if (Polyline2.SegmentDistance(at, line[i].P, line[i + 1].P) < 1e-3) return along + (at - line[i].P).Length;
                    along += (line[i + 1].P - line[i].P).Length;
                }
                throw new InvalidOperationException($"{side}: a post at {at} off its line");
            }
            var stations = posts.Select(p => Station(p.At)).Order().ToList();
            for (var i = 0; i + 1 < stations.Count; i++) Assert.True(stations[i + 1] - stations[i] <= r.Spec.Railing.PostSpacing + b / 2, $"{side}: {stations[i + 1] - stations[i]:0.000} between posts");
        }
    }
    /// <summary>The railing's line on a side as the builder lays it, and where its pieces put each post when none is left out.</summary>
    static (List<(Vec2 P, double Z)> Line, List<Vec2> Stations) LineAndStations(Fixture f, Entity stair, string side, StairRailing rail)
    {
        var line = Assert.Single(StairBuilder.RailingLines(f.Model, stair, side));
        var stations = new List<Vec3>();
        Railings.Solids(line.Select(x => x.P.At(x.Z)).ToList(), rail, stations: stations);
        return (line, stations.Select(x => x.Xy).ToList());
    }

    /// <summary>
    /// Decision 4774 (27.12.2026, after the four-flight stair's, decision 4772): round the corners of an L and a U, on landings and by
    /// winders, the railing's short pieces stood posts a few centimetres apart (a flight's last nosing, the corner a little in, the next
    /// flight's first; a U's two flights' nosings facing each other across its narrow well). No two posts on a level stand closer than
    /// half a tread now, turning either way, on either side; each is one of those the pieces put (only some left out, none moved),
    /// stands on the stair, and is never farther than its spacing and a tread from the next along the line.
    /// </summary>
    [Theory]
    [InlineData("l", "landing", "left")]
    [InlineData("l", "landing", "right")]
    [InlineData("l", "winders", "left")]
    [InlineData("l", "winders", "right")]
    [InlineData("u", "landing", "left")]
    [InlineData("u", "landing", "right")]
    [InlineData("u", "winders", "left")]
    [InlineData("u", "winders", "right")]
    [InlineData("dogleg", "", "left")]
    [InlineData("dogleg", "", "right")]
    [InlineData("winder-u", "", "left")]
    [InlineData("winder-u", "", "right")]
    public void An_L_or_U_stair_s_railings_stand_no_posts_crowded_at_its_corners(string shape, string turn, string side)
    {
        var f = TwoStoreys(out _);
        var rail = new StairRailing("both", 0.9, 0.04, 0.03, 1.2);
        var spec = (StairSpec.Library.TryGetValue(shape, out var lib) ? lib() : StairSpec.Default() with { Shape = shape, Turn = turn, Name = $"{shape} {turn}" }) with { Railing = rail };
        var id = StairOf(f, spec, side);
        var stair = f.Model.Get(id)!;
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        var b = r.Tread;
        var g = f.Session.Geometry(id)!;
        var crowded = 0;
        foreach (var s in new[] { "left", "right" })
        {
            var posts = PostsOn(g, s);
            var (line, stations) = LineAndStations(f, stair, s, rail);
            Assert.True(posts.Count >= 6, $"{s}: {posts.Count} posts");
            // Where the pieces alone put them, the inner side's corners crowd (the reason for the rule).
            for (var i = 0; i < stations.Count; i++)
                for (var j = i + 1; j < stations.Count; j++)
                    if ((stations[i] - stations[j]).Length < b / 2 - 1e-3 && Math.Abs(i - j) <= 3) crowded++;
            for (var i = 0; i < posts.Count; i++)
                for (var j = i + 1; j < posts.Count; j++)
                    if (posts[i].Bottom < posts[j].Top && posts[j].Bottom < posts[i].Top)
                        Assert.True((posts[i].At - posts[j].At).Length >= b / 2 - 1e-3, $"{s}: posts {posts[i].At} and {posts[j].At} {(posts[i].At - posts[j].At).Length:0.000} apart");
            foreach (var (at, bottom, _) in posts)
            {
                Assert.Contains(stations, x => (x - at).Length < 1e-3);
                if (bottom > 1e-6 && Math.Abs(bottom - 3.0) >= 1e-6)
                    Assert.True(StairTopUnder(g, at, 0.015) is { } under && Math.Abs(under - bottom) < 1e-3, $"{s}: a post at {at} off the stair");
            }
            double Station(Vec2 at)
            {
                var along = 0.0;
                for (var i = 0; i + 1 < line.Count; i++)
                {
                    if (Polyline2.SegmentDistance(at, line[i].P, line[i + 1].P) < 1e-3) return along + (at - line[i].P).Length;
                    along += (line[i + 1].P - line[i].P).Length;
                }
                throw new InvalidOperationException($"{s}: a post at {at} off its line");
            }
            var along = posts.Select(p => Station(p.At)).Order().ToList();
            for (var i = 0; i + 1 < along.Count; i++) Assert.True(along[i + 1] - along[i] <= rail.PostSpacing + b, $"{s}: {along[i + 1] - along[i]:0.000} between posts");
        }
        // (A U turning by winders, with no tread between its corners, stood none closer than half a tread on a level already.)
        if (!(shape == "u" && turn == "winders")) Assert.True(crowded > 0, "the corners would crowd with every post the pieces put");
    }

    /// <summary>Decision 4774: a straight stair's posts (with or without a landing) stand where its pieces put them, every one, as before.</summary>
    [Theory]
    [InlineData("straight")]
    [InlineData("straight-landing")]
    public void A_straight_stair_s_railing_posts_are_all_where_its_pieces_put_them(string shape)
    {
        var f = TwoStoreys(out _);
        var rail = new StairRailing("both", 0.9, 0.04, 0.03, 1.2, Extension: 0.1);
        var id = StairOf(f, StairSpec.Default() with { Shape = shape, Railing = rail });
        var stair = f.Model.Get(id)!;
        var g = f.Session.Geometry(id)!;
        foreach (var s in new[] { "left", "right" })
        {
            var posts = PostsOn(g, s).Select(p => p.At).ToList();
            var (_, stations) = LineAndStations(f, stair, s, rail);
            Assert.Equal(stations.Count, posts.Count);
            foreach (var x in stations) Assert.Contains(posts, p => (p - x).Length < 1e-3);
        }
    }

    /// <summary>
    /// Decision 4796 (28.12.2026): a four-flight stair's opening in the floor above was the box round its high parts, which took in
    /// the corner over its foot where its top flight arrives, so one stepped off into the hole. The opening is that box less the floor
    /// in front of the last riser, as wide as the last flight, out to the box's side: an L round the well, the arrival corner closed,
    /// turning either way, on landings or by winders; the slab above is cut so (its volume less the L's area times its thickness),
    /// and the IfcOpeningElement exported is the L.
    /// </summary>
    [Theory]
    [InlineData("four-flight", "left")]
    [InlineData("four-flight", "right")]
    [InlineData("four-flight-winders", "left")]
    [InlineData("four-flight-winders", "right")]
    public void A_four_flight_stair_s_opening_leaves_the_floor_its_top_flight_arrives_on(string key, string turn)
    {
        var f = TwoStoreys(out var upper);
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-6, -6), new JsonArray(8, -6), new JsonArray(8, 8), new JsonArray(-6, 8)) })!["id"]!;
        var before = f.Session.Geometry(slab)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var type = (string)f.Run("architecture.stairTypeFromLibrary", new JsonObject { ["key"] = key })!["id"]!;
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0, ["turn"] = turn })!["id"]!;
        var stair = f.Model.Get(id)!;
        var (r, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        var o = StairBuilder.OpeningContour(f.Model, stair)!;
        Assert.Equal(6, o.Count);
        // The arrival corner: in front of the last riser, as wide as the last flight; closed.
        var (at, dir) = r.Top;
        var w = r.WidthOf(r.Flights[^1]);
        foreach (var p in new[] { at + dir * (w / 2), at + dir * 0.05, at + dir * (w - 0.05) + dir.Perp * (w / 2 - 0.05), at + dir * (w - 0.05) - dir.Perp * (w / 2 - 0.05) })
            Assert.False(Polygon2.Contains(o, place.World(p)), $"the arrival {p} is open");
        // The well and every high part stay open: each high tread's centre, the landings and winders over the headroom limit.
        var limit = r.Height - 0.2 - StairSpec.Default().Rules.Headroom;
        foreach (var fl in r.Flights)
            for (var i = 1; i <= fl.Risers; i++)
                if (fl.Z0 + i * r.RiserHeight > limit && i < fl.Risers)
                    Assert.True(Polygon2.Contains(o, place.World(fl.Start + fl.Dir * ((i - 0.5) * r.Tread))), $"tread {i} at {fl.Start + fl.Dir * ((i - 0.5) * r.Tread)} covered");
        foreach (var ld in r.Landings.Where(x => x.Z > limit).Select(x => x.Outline).Concat(r.Winders.Where(x => x.Z > limit).Select(x => x.Outline)))
            Assert.True(Polygon2.Contains(o, place.World(new Vec2(ld.Average(p => p.X), ld.Average(p => p.Y)))), "a landing covered");
        var mids = r.Flights.Select(fl => fl.Start + fl.Dir * (r.RunOf(fl) / 2)).ToList();
        Assert.True(Polygon2.Contains(o, place.World(new Vec2(mids.Average(p => p.X), mids.Average(p => p.Y)))), "the well covered");
        // The box less one corner: its area less the arrival's (w × w when the first flight starts beside it).
        double x0 = o.Min(p => p.X), x1 = o.Max(p => p.X), y0 = o.Min(p => p.Y), y1 = o.Max(p => p.Y);
        var area = Math.Abs(Polygon2.SignedArea(o));
        Assert.True(area < (x1 - x0) * (y1 - y0) - w * 0.5 * w, $"{area} of {(x1 - x0) * (y1 - y0)}");
        // The floor above cut so, and the opening exported as that L.
        var thickness = Slabs.Section(f.Model, f.Model.Get(slab)!).Sum(s => s.To - s.From);
        Assert.Equal(before - area * thickness, f.Session.Geometry(slab)!.Parts.Sum(p => Measure.Volume(p.Solid)), 3);
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
        var path = Path.Combine(Path.GetTempPath(), $"stair4-{Guid.NewGuid():N}.ifc");
        File.WriteAllBytes(path, ms.ToArray());
        try
        {
            var g = new Fixture(new ArchitectureModule());
            IfcImport.Run(g.Session, path, null, out _);
            var floor = g.Model.OfClass(IfcClass.Slab).Single(x => Slabs.Holes(g.Model, x.Id).Any());
            var hole = Assert.Single(Slabs.Holes(g.Model, floor.Id)).Contour;
            Assert.Equal(area, Math.Abs(Polygon2.SignedArea(hole)), 3);
            Assert.False(Polygon2.Contains(hole, place.World(at + dir * (w / 2))), "the exported opening takes the arrival");
        }
        finally { File.Delete(path); }
    }

    /// <summary>
    /// Decision 4796: the opening of every other shape of flights (whose top arrives outside the box round its high parts) is the
    /// box it was, four corners; a round stair's too.
    /// </summary>
    [Theory]
    [InlineData("straight", "landing")]
    [InlineData("straight-landing", "landing")]
    [InlineData("l", "landing")]
    [InlineData("l", "winders")]
    [InlineData("u", "landing")]
    [InlineData("u", "winders")]
    [InlineData("split", "landing")]
    [InlineData("spiral", "landing")]
    [InlineData("curved", "landing")]
    public void Other_stairs_openings_are_the_box_they_were(string shape, string turn)
    {
        foreach (var side in new[] { "left", "right" })
        {
            var f = TwoStoreys(out var upper);
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-6, -6), new JsonArray(8, -6), new JsonArray(8, 8), new JsonArray(-6, 8)) });
            var id = Stair(f, shape, turn, side);
            var o = StairBuilder.OpeningContour(f.Model, f.Model.Get(id)!)!;
            Assert.Equal(4, o.Count);
            var area = Math.Abs(Polygon2.SignedArea(o));
            Assert.Equal((o[1] - o[0]).Length * (o[2] - o[1]).Length, area, 6);
        }
        foreach (var key in new[] { "dogleg", "winder-u" })
        {
            var f = TwoStoreys(out var upper);
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-6, -6), new JsonArray(8, -6), new JsonArray(8, 8), new JsonArray(-6, 8)) });
            var id = StairOf(f, StairSpec.Library[key]());
            Assert.Equal(4, StairBuilder.OpeningContour(f.Model, f.Model.Get(id)!)!.Count);
        }
    }

    /// <summary>
    /// Decision 4797 (28.12.2026): a curved stair's outer side stood a post at every half step (about 18 cm) though its spacing is
    /// 1.2 m: its half-step pieces are one line now, its posts spaced along the arc at most the spacing apart (as a drawn railing's
    /// arc), none closer than half a tread, one at each end. The inner side keeps what decision 4774 gave it.
    /// </summary>
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void A_curved_stair_s_outer_posts_are_spaced_along_its_arc(string turn)
    {
        var f = TwoStoreys(out _);
        var rail = new StairRailing("both", 0.9, 0.04, 0.03, 1.2);
        var id = StairOf(f, StairSpec.Default() with { Shape = "curved", InnerRadius = 1.5, Width = 1.2, Railing = rail, Name = "curved posts" }, turn);
        var stair = f.Model.Get(id)!;
        var (r, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        var arc = r.Arc!;
        var centre = place.World(arc.Centre);
        var g = f.Session.Geometry(id)!;
        foreach (var side in new[] { "left", "right" })
        {
            var posts = PostsOn(g, side);
            var line = Assert.Single(StairBuilder.RailingLines(f.Model, stair, side));
            var outer = (line[0].P - centre).Length > arc.Walk;
            var radius = (line[0].P - centre).Length;
            double Along(Vec2 p) { var a = Math.Atan2(p.Y - centre.Y, p.X - centre.X) - Math.Atan2(line[0].P.Y - centre.Y, line[0].P.X - centre.X); a = Math.IEEERemainder(a, 2 * Math.PI); return Math.Abs(a) * radius; }
            var along = posts.Select(p => Along(p.At)).Order().ToList();
            var length = Along(line[^1].P);
            if (outer)
            {
                Assert.True(posts.Count <= Math.Ceiling(length / rail.PostSpacing) + 1 && posts.Count >= 3, $"{side}: {posts.Count} posts on {length:0.00} m");
                for (var i = 0; i + 1 < along.Count; i++)
                {
                    Assert.True(along[i + 1] - along[i] <= rail.PostSpacing + 1e-3, $"{side}: {along[i + 1] - along[i]:0.000} between posts");
                    Assert.True(along[i + 1] - along[i] >= r.Tread / 2, $"{side}: {along[i + 1] - along[i]:0.000} between posts");
                }
                Assert.True(along[0] < 1e-3 && Math.Abs(along[^1] - length) < 1e-3, $"{side}: the ends {along[0]:0.000}, {along[^1]:0.000} of {length:0.000}");
                // On the handrail's line (its half-step chords), within their sagitta of the arc.
                foreach (var p in posts) Assert.InRange((p.At - centre).Length, radius - 0.01, radius + 1e-3);
            }
            else Assert.True(posts.Count >= 15, $"{side}: the inner side's {posts.Count} posts (decision 4774: about 18)");
        }
    }

    /// <summary>
    /// Audit 28.12.2026: a split stair whose returns are shorter than its main flight (the landing after 12 of 24 risers) brings
    /// both returns to the top inside the box round its high parts, beside the main flight. The opening kept the floor in front
    /// of the last return only (decision 4796 looked at the last flight), so one stepped off the other return into the hole.
    /// Each return keeps its arrival: the opening is the same on both sides of the main flight.
    /// </summary>
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void A_split_stair_s_opening_leaves_the_floor_both_its_returns_arrive_on(string turn)
    {
        var f = TwoStoreys(out var upper);
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-6, -6), new JsonArray(8, -6), new JsonArray(8, 8), new JsonArray(-6, 8)) });
        var id = StairOf(f, StairSpec.Default() with { Shape = "split", LandingRiser = 12 }, turn);
        var stair = f.Model.Get(id)!;
        var (r, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        Assert.Equal([12, 6, 6], r.Flights.Select(x => x.Risers));
        var o = StairBuilder.OpeningContour(f.Model, stair)!;
        foreach (var fl in r.Flights.Skip(1))
        {
            var at = fl.Start + fl.Dir * r.RunOf(fl);
            var w = r.WidthOf(fl);
            foreach (var p in new[] { at + fl.Dir * 0.05, at + fl.Dir * 0.3, at + fl.Dir * 0.3 + fl.Dir.Perp * (w / 2 - 0.05), at + fl.Dir * 0.3 - fl.Dir.Perp * (w / 2 - 0.05) })
                Assert.False(Polygon2.Contains(o, place.World(p)), $"the arrival {p} of the return from {fl.Start} is open");
            // Its own treads stay open.
            Assert.True(Polygon2.Contains(o, place.World(fl.Start + fl.Dir * (r.RunOf(fl) / 2))), "a return covered");
        }
        // The main flight's high treads and the landing stay open; the box less the two arrivals is a T, eight corners.
        var main = r.Flights[0];
        Assert.True(Polygon2.Contains(o, place.World(main.Start + main.Dir * (r.RunOf(main) - 0.1))), "the main flight covered");
        Assert.Equal(8, o.Count);
    }

    /// <summary>
    /// Audit 28.12.2026: a stair type's own rules are typed freely in the type's dialog, a least tread and a most. With the least
    /// above the most (350 mm typed over a most of 300 mm, before the most is raised) the preview, placing a stair of the type and
    /// every stair of it already placed failed with an ArgumentException from Math.Clamp. The type reads with its most tread
    /// raised to its least, as its other values are brought into range.
    /// </summary>
    [Fact]
    public void A_stair_type_whose_least_tread_is_above_its_most_still_builds()
    {
        var f = TwoStoreys(out _);
        var d = StairSpec.Default();
        var spec = d with { Rules = d.Rules with { TreadMin = 0.35, TreadMax = 0.30 } };
        var preview = (JsonObject)f.Session.Query("architecture.stairPreview", new JsonObject { ["spec"] = spec.ToJson(), ["height"] = 3.0 })!;
        Assert.NotNull(preview);
        // A stair already placed, its type then given such rules.
        var id = Stair(f, "straight");
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type, ["spec"] = spec.ToJson() });
        var (r, _, _) = StairBuilder.Resolve(f.Model, f.Model.Get(id)!)!.Value;
        Assert.Equal(0.35, r.Tread, 6);
        Assert.NotEmpty(f.Session.Geometry(id)!.Parts);
        Assert.NotNull(StairOf(f, spec));
    }
}
