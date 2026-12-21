using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A tester's report #143 (0.1.814, Windows): a plan drew the whole stair, and the step numbers sat on the walking line.
/// A plan now cuts the stair at its cut plane (a break line where the nosings reach the cut, the part over it dashed or
/// hidden, the walking line on to the top) and writes the numbers beside the walking line.
/// </summary>
public class StairPlanCutTests
{
    static Fixture TwoStoreys()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 });
        return f;
    }

    static string Place(Fixture f, StairSpec spec)
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
    }

    static string Pens(Fixture f) => ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = f.Storey })!)["pens"]!.ToJsonString();

    static double Distance(Vec2 p, Vec2 a, Vec2 b)
    {
        var ab = b - a;
        var t = ab.Length < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / Vec2.Dot(ab, ab), 0, 1);
        return (p - (a + ab * t)).Length;
    }

    static bool Near(Vec2 a, Vec2 b) => (a - b).Length < 1e-6;

    [Fact]
    public void A_straight_stair_through_the_cut_breaks_where_its_nosings_reach_the_cut_and_draws_the_rest_dashed()
    {
        // The tester's stair: straight, 18 risers up 3 m; a plan cuts at 1.20 m.
        var r = StairSolver.Resolve(StairSpec.Default(), 3.0);
        Assert.Equal(18, r.Risers);
        var (h, b) = (r.RiserHeight, r.Tread);
        var s = StairPlan.Of(r, 1.2);
        // One break line, a zigzag, through the centre line where the nosings' line is at 1.20 m, slanted across the flight.
        var br = Assert.Single(s.Breaks);
        Assert.Equal(6, br.Length);
        var mid = (br[0] + br[^1]) * 0.5;
        Assert.Equal((1.2 - h) * b / h, mid.X, 6);
        Assert.Equal(0, mid.Y, 6);
        Assert.Equal(-0.5, Math.Min(br[0].Y, br[^1].Y), 6);
        Assert.Equal(0.5, Math.Max(br[0].Y, br[^1].Y), 6);
        Assert.True(Math.Abs(br[^1].X - br[0].X) > 0.3, "slanted, not square across");
        // The risers wholly under the cut are seen, those wholly over it dashed; the ones the break crosses are both.
        foreach (var k in Enumerable.Range(1, r.Risers))
        {
            var u = (k - 1) * b;
            var on = s.Lines.Where(l => !l.Closed && l.Points.All(p => Math.Abs(p.X - u) < 1e-9)).ToList();
            Assert.NotEmpty(on);
            if (u < mid.X - 0.3) Assert.All(on, l => Assert.False(l.Above, $"riser {k}"));
            if (u > mid.X + 0.3) Assert.All(on, l => Assert.True(l.Above, $"riser {k}"));
        }
        // The flight's sides: seen up to the break, dashed past it.
        Assert.Contains(s.Lines, l => !l.Above && l.Points.Any(p => Math.Abs(p.Y + 0.5) < 1e-9) && l.Points.Max(p => p.X) < mid.X);
        Assert.Contains(s.Lines, l => l.Above && l.Points.Any(p => Math.Abs(p.Y - 0.5) < 1e-9) && l.Points.Min(p => p.X) > mid.X);
        // The walking line seen up to the break, dashed on to the top with its arrow there.
        Assert.Contains(s.Walk, w => !w.Above && Math.Abs(w.Points[^1].X - mid.X) < 1e-6);
        Assert.Contains(s.Walk, w => w.Above && Math.Abs(w.Points[0].X - mid.X) < 1e-6 && Math.Abs(w.Points[^1].X - (r.Risers - 1) * b) < 1e-6);
        Assert.Contains(s.Walk, w => w.Above && w.Points.Length == 3 && Math.Abs(w.Points[1].X - (r.Risers - 1) * b) < 1e-6);

        // Hidden: nothing over the cut, the arrow at the break.
        var hidden = StairPlan.Of(r, 1.2, "hidden");
        Assert.DoesNotContain(hidden.Lines.Concat(hidden.Walk), l => l.Above);
        Assert.Contains(hidden.Walk, w => w.Points.Length == 3 && Math.Abs(w.Points[1].X - mid.X) < 1e-6);
        Assert.Single(hidden.Breaks);
        // Whole: the stair entire, no break (as the plan drew it before).
        var whole = StairPlan.Of(r, 1.2, "whole");
        Assert.Empty(whole.Breaks);
        Assert.DoesNotContain(whole.Lines.Concat(whole.Walk), l => l.Above);
        // Double: two parallel lines.
        Assert.Equal(2, StairPlan.Of(r, 1.2, breakStyle: "double").Breaks.Count);
    }

    [Fact]
    public void A_stair_under_the_cut_draws_whole_and_one_over_it_all_dashed()
    {
        var r = StairSolver.Resolve(StairSpec.Default(), 3.0);
        var below = StairPlan.Of(r, 3.5);
        Assert.Empty(below.Breaks);
        Assert.DoesNotContain(below.Lines.Concat(below.Walk), l => l.Above);
        // The same lines as with no cut at all.
        Assert.Equal(StairPlan.Of(r, null).Lines.Count, below.Lines.Count);
        var over = StairPlan.Of(r, 0.05);
        Assert.Empty(over.Breaks);
        Assert.All(over.Lines, l => Assert.True(l.Above));
    }

    [Fact]
    public void Turning_winding_and_round_stairs_break_where_the_walking_line_reaches_the_cut()
    {
        foreach (var spec in new[]
        {
            StairSpec.Default() with { Shape = "u" },
            StairSpec.Default() with { Shape = "l" },
            StairSpec.Default() with { Shape = "l", Turn = "winders", Winders = 3 },
            StairSpec.Library["winder-u"](),
            StairSpec.Library["spiral"](),
            StairSpec.Library["curved"](),
            StairSpec.Library["split"](),
        })
            foreach (var cut in new[] { 0.6, 1.2, 1.5, 1.8, 2.4 })
            {
                var r = StairSolver.Resolve(spec, 3.0);
                var s = StairPlan.Of(r, cut);
                var what = $"{spec.Name} at {cut}";
                Assert.True(s.Lines.Any(l => !l.Above), what);
                Assert.True(s.Lines.Any(l => l.Above), what);
                Assert.True(s.Breaks.Count >= 1, what);
                // Landings and winders under the cut are seen, edge by edge; those over it dashed (but for an edge shared with one under it).
                foreach (var (outline, z) in r.Landings.Select(x => (x.Outline, x.Z)).Concat(r.Winders.Select(x => (x.Outline, x.Z))))
                {
                    var edges = Enumerable.Range(0, outline.Length).Select(i => (outline[i], outline[(i + 1) % outline.Length])).Where(e => (e.Item2 - e.Item1).Length > 1e-9)
                        .Select(e => s.Lines.First(l => l.Points.Length == 2 && ((Near(l.Points[0], e.Item1) && Near(l.Points[1], e.Item2)) || (Near(l.Points[0], e.Item2) && Near(l.Points[1], e.Item1))))).ToList();
                    if (z <= cut) Assert.All(edges, l => Assert.False(l.Above, what));
                    else Assert.Contains(edges, l => l.Above);
                    // Each edge once.
                    Assert.All(edges, l => Assert.Single(s.Lines, x => x.Points.Length == 2 && ((Near(x.Points[0], l.Points[0]) && Near(x.Points[1], l.Points[1])) || (Near(x.Points[0], l.Points[1]) && Near(x.Points[1], l.Points[0])))));
                }
                // The walking line seen up to the cut, then dashed on: once from one to the other (its polylines come before its arrow and its foot's dot).
                if (spec.Shape != "split")
                {
                    var flags = s.Walk.Take(s.Walk.Count - 2).Select(w => w.Above).ToList();
                    Assert.Equal(flags.OrderBy(x => x), flags);
                    Assert.Contains(false, flags);
                    Assert.Contains(true, flags);
                }
            }
    }

    [Fact]
    public void The_step_numbers_stand_beside_the_walking_line_never_on_it()
    {
        foreach (var spec in new[]
        {
            StairSpec.Default(),
            StairSpec.Default() with { Shape = "u" },
            StairSpec.Default() with { Shape = "l", Turn = "winders", Winders = 3 },
            StairSpec.Library["winder-u"](),
            StairSpec.Library["spiral"](),
            StairSpec.Library["curved"](),
            StairSpec.Library["split"](),
        })
        {
            var r = StairSolver.Resolve(spec, 3.0);
            var paths = StairPlan.Of(r, null).Paths;
            // At 1:50 and 1:100, a figure 2.5 mm high.
            foreach (var mm in new[] { 0.05, 0.1 })
            {
                var (radius, gap) = StairMarks.NumberSize(r, 2.5 * mm * 0.9, 0.6 * mm);
                var spots = StairMarks.NumberSpots(r, radius, gap, paths);
                Assert.Equal(Enumerable.Range(1, r.Risers), spots.Select(x => x.Number).Distinct().Order());
                foreach (var (at, n) in spots)
                    foreach (var path in paths)
                        for (var i = 0; i + 1 < path.Length; i++)
                            Assert.True(Distance(at, path[i], path[i + 1]) >= radius + gap / 2, $"{spec.Name}: number {n} on the walking line");
            }
        }
        // A straight stair's numbers on the right going up (the tester's drawing: under the line of a stair climbing to the right), within the flight.
        var straight = StairSolver.Resolve(StairSpec.Default(), 3.0);
        var (rad, g) = StairMarks.NumberSize(straight, 0.16, 0.06);
        Assert.All(StairMarks.NumberSpots(straight, rad, g, StairPlan.Of(straight, null).Paths), x => Assert.InRange(x.At.Y, -0.5 + rad - 1e-9, -rad));
    }

    [Fact]
    public void The_plan_draws_the_stair_cut_at_its_own_cut_plane_and_a_stair_under_it_whole()
    {
        var f = TwoStoreys();
        var id = Place(f, StairSpec.Default() with { Symbols = new StairPlanSymbols(Numbers: true) });
        var pens = Pens(f);
        Assert.Contains("\"STAIR\"", pens);
        Assert.Contains("\"STAIR-OVERHEAD\"", pens);
        Assert.Contains("\"STAIR-NUMBERS\"", pens);
        // The element's own plan lines are what a plan picks; the drawing leaves them to the marks.
        Assert.All(f.Session.Geometry(id)!.Plan!, i => Assert.Equal("outline", i.Kind));

        // The type's choice: nothing over the cut, or the stair whole.
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type, ["spec"] = (StairSpec.Default() with { Symbols = new StairPlanSymbols(AboveCut: "whole") }).ToJson() });
        Assert.DoesNotContain("\"STAIR-OVERHEAD\"", Pens(f));
        Assert.Contains("\"STAIR\"", Pens(f));

        // Entrance steps climb from 0.45 m under the level to it: wholly under the cut, drawn whole.
        var g = new Fixture(new ArchitectureModule());
        Place(g, StairSpec.Entrance());
        var steps = Pens(g);
        Assert.Contains("\"STAIR\"", steps);
        Assert.DoesNotContain("\"STAIR-OVERHEAD\"", steps);
    }

    [Fact]
    public void The_upper_floor_plan_draws_the_stair_arrival_and_numbers()
    {
        var f = new Fixture(new ArchitectureModule());
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        Place(f, StairSpec.Default() with { Symbols = new StairPlanSymbols(Numbers: true, Up: true) });
        var json = ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = upper })!)["pens"]!.ToJsonString();
        Assert.Contains("\"STAIR\"", json);
        Assert.Contains("\"STAIR-NUMBERS\"", json);
        Assert.Contains("\"DN\"", json);
        Assert.DoesNotContain("\"UP\"", json);
    }

    /// <summary>
    /// Forum topic 501: a plan of the storey above draws the flight coming up from the lower storey (under the lower plan's cut,
    /// before the break) as the type says: continuous (a type saved before: the stair whole, as it was), dashed or halftone.
    /// A new type is dashed; one command sets every stair type of the project at once.
    /// </summary>
    [Fact]
    public void The_upper_plan_draws_the_flight_from_the_lower_storey_as_the_type_says()
    {
        var f = new Fixture(new ArchitectureModule());
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        string UpperPens() => ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = upper })!)["pens"]!.ToJsonString();

        // A new type: dashed under the break, the rest seen, the break line drawn.
        Assert.Equal("dashed", StairSpec.Default().LowerFlight);
        var id = Place(f, StairSpec.Default());
        var dashed = UpperPens();
        Assert.Contains("\"STAIR-BELOW\"", dashed);
        Assert.Contains("\"STAIR\"", dashed);
        Assert.Contains("\"DN\"", dashed);
        // Its own storey's plan is as it was.
        Assert.DoesNotContain("\"STAIR-BELOW\"", Pens(f));

        // A type saved before (no lowerFlight): continuous, the stair whole as before.
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
        var old = StairSpec.Default().ToJson();
        old.Remove("lowerFlight");
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type, ["spec"] = old });
        Assert.Equal("continuous", StairSpec.From(f.Model.Get(type)!.Attrs["spec"])!.LowerFlightStyle);
        Assert.DoesNotContain("\"STAIR-BELOW\"", UpperPens());

        // Every stair type at once: halftone, in the project's halftone grey; a ramp type left alone.
        var ramp = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = StairSpec.Ramp().ToJson() })!["id"]!;
        var r = f.Run("architecture.setStairLowerFlight", new JsonObject { ["style"] = "halftone" })!;
        Assert.Equal(1, (int)r["changed"]!);
        Assert.Equal("halftone", StairSpec.From(f.Model.Get(type)!.Attrs["spec"])!.LowerFlight);
        Assert.Null(StairSpec.From(f.Model.Get(ramp)!.Attrs["spec"])!.LowerFlight);
        var half = UpperPens();
        Assert.Contains("\"STAIR-BELOW\"", half);
        Assert.Contains(Lapin.Platform.Links.Halftone, half);
        // Undone in one step.
        f.Session.Undo();
        Assert.Null(StairSpec.From(f.Model.Get(type)!.Attrs["spec"])!.LowerFlight);
        Assert.Throws<CommandException>(() => f.Run("architecture.setStairLowerFlight", new JsonObject { ["style"] = "dotted" }));
    }
    /// <summary>
    /// Forum topic 594 (Sahrul): the plan of the storey above drew the whole stair coming up from below, though the floor's
    /// opening over it is shorter than the stair (it holds only what comes within the headroom). The floor hides what lies under
    /// it: the plan above draws only the part seen through the opening; its own storey's plan is as it was.
    /// </summary>
    [Fact]
    public void The_upper_plan_draws_only_the_part_of_the_stair_seen_through_the_floor_opening()
    {
        var f = new Fixture(new ArchitectureModule());
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        static JsonArray J(double x, double y) => new(x, y);
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(J(-3, -3), J(9, -3), J(9, 3), J(-3, 3)) });
        foreach (var style in new[] { "dashed", "continuous" })
        {
            var id = Place(f, StairSpec.Default() with { LowerFlight = style, Symbols = new StairPlanSymbols(Up: true, Numbers: true) });
            var opening = StairBuilder.OpeningOf(f.Model, id);
            Assert.NotNull(opening);
            var hole = Slabs.HoleContour(f.Model, opening!).ToArray();
            var (x0, x1) = (hole.Min(p => p.X), hole.Max(p => p.X));
            Assert.True(x0 > 0.5, "the opening is shorter than the stair: it starts well after the foot");

            List<(Vec2 A, Vec2 B, string Layer)> LinesOf(string storeyId)
            {
                var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = storeyId, ["scale"] = 50 })!["id"]!;
                var ctx = new ViewContext(f.Model, Views.Find(f.Model, view)!, "plan", new ViewFrame(new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, -1)), 50, DraftingResources.Book(f.Model), default!, f.Session.Geometry) { Services = f.Session.Catalog };
                return StairMarks.Marks(ctx).Where(mk => mk.Owner != null && mk.Owner.StartsWith(id)).SelectMany(mk => mk.Lines).Select(l => (l.A, l.B, l.Layer)).ToList();
            }
            // Below: the foot drawn, as before.
            var own = LinesOf(f.Storey);
            Assert.Contains(own, l => Math.Min(l.A.X, l.B.X) < 0.3);
            // Above: lines only where the opening is (the slab hides the rest), and the part through the opening drawn.
            var above = LinesOf(upper);
            Assert.NotEmpty(above);
            Assert.All(above, l => Assert.True(Math.Min(l.A.X, l.B.X) >= x0 - 1e-6 && Math.Max(l.A.X, l.B.X) <= x1 + 1e-6,
                $"{style}: {l.Layer} line {l.A}–{l.B} lies under the floor (opening {x0:0.###}–{x1:0.###})"));
            Assert.Contains(above, l => Math.Abs(l.A.X - l.B.X) < 1e-6 && l.A.X > x0 + 1e-6);
            f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        }
    }

    /// <summary>
    /// Forum topic 501 (post #5): the "UP" at the foot of the arrow and the "DN" an upper plan writes followed no language. They are
    /// now written in the project's drawing language (the drafting standards' <c>drawingLang</c>, English by default), every
    /// drawing language with its words, and a type may write words of its own instead (a local notation).
    /// </summary>
    [Fact]
    public void Up_and_down_are_written_in_the_drawing_language_or_the_type_s_own_words()
    {
        var f = new Fixture(new ArchitectureModule());
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        string UpperPens() => ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = upper })!)["pens"]!.ToJsonString();
        var id = Place(f, StairSpec.Default() with { Symbols = new StairPlanSymbols(Up: true) });

        // English by default, as before.
        Assert.Contains("\"UP\"", Pens(f));
        Assert.Contains("\"DN\"", UpperPens());

        // Spanish drawings: SUBE and BAJA.
        f.Run("standards.options", new JsonObject { ["drawingLang"] = "es" });
        Assert.Contains("\"SUBE\"", Pens(f));
        Assert.DoesNotContain("\"UP\"", Pens(f));
        Assert.Contains("\"BAJA\"", UpperPens());
        Assert.DoesNotContain("\"DN\"", UpperPens());

        // Every drawing language has both words.
        foreach (var lang in DrawingWords.Languages.Where(l => l != "en"))
        {
            Assert.NotEqual("UP", DrawingWords.Of("UP", lang));
            Assert.NotEqual("DN", DrawingWords.Of("DN", lang));
        }

        // The type's own words win over the language's.
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!.Id;
        var own = StairSpec.Default() with { Symbols = new StairPlanSymbols(Up: true, UpText: "SUBIR", DownText: "BAJAR") };
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = type, ["spec"] = own.ToJson() });
        Assert.Contains("\"SUBIR\"", Pens(f));
        Assert.Contains("\"BAJAR\"", UpperPens());
        Assert.DoesNotContain("\"BAJA\"", UpperPens());
    }
}
