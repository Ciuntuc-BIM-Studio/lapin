using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Model;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>Adjust, the space layout's numeric finish (docs/plan-space-layout.md §1.8, decision 3588, stage 3).</summary>
public class SpaceLayoutAdjustTests(ITestOutputHelper output)
{
    /// <summary>The P+1E house of python/examples/house_p1e.py, its numbers written out, its targets as the example has them.</summary>
    const string House = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 16 "Living room"
        kitchen = room Kitchen 13
        hall    = room Circulation 7.5 "Hall"
        wc      = room Bath 7 "Shower room"
        stair   = stair
        bed1    = room Bedroom 13 "Bedroom 1"
        bed2    = room Bedroom 8 "Bedroom 2"
        bath    = room Bath 7
        terrace = outdoor terrace

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        P edge kitchen|living: open

        E: x@B [ y@2 [bed1, y@6.00 [bed2, terrace]], y@2.40,4.80 [bath, hall, stair] ]
        """;

    /// <summary>The same house drawn roughly: its targets far from what the cuts give.</summary>
    const string Rough = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 20 "Living room"
        kitchen = room Kitchen 9
        hall    = room Circulation 11 "Hall"
        wc      = room Bath 4.5 "Shower room"
        stair   = stair
        bed1    = room Bedroom 11 "Bedroom 1"
        bed2    = room Bedroom 10 "Bedroom 2"
        bath    = room Bath 5
        terrace = outdoor terrace

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        P edge kitchen|living: open

        E: x@B [ y@2 [bed1, y@6.00 [bed2, terrace]], y@2.40,4.80 [bath, hall, stair] ]
        """;

    static AdjustOptions Thick(double shell = 0.38, double structural = 0.25, double partition = 0.10) =>
        AdjustOptions.From(null, new JsonObject { ["types"] = new JsonObject { ["shell"] = shell, ["structural"] = structural, ["partition"] = partition } }, null);

    static AdjustResult Adjust(string text, AdjustOptions? o = null)
    {
        var r = LayoutAdjust.Run(text, null, o ?? Thick());
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.NotNull(r.Text);
        return r;
    }

    static LayoutPlan Plan(string text)
    {
        var p = LayoutPlan.Of(text);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    static SpacePlan Space(LayoutPlan p, string storey, string id) => p.Storeys.Single(s => s.Name == storey).Spaces.Single(x => x.Space.Id == id);

    [Fact]
    public void Areas_move_toward_their_targets()
    {
        var r = Adjust(Rough);
        var targeted = r.Spaces.Where(s => s.Target != null).ToList();
        double Err(Func<AdjustSpace, double> net) => targeted.Sum(s => Math.Abs(net(s) - s.Target!.Value));
        var (before, after) = (Err(s => s.Before), Err(s => s.After));
        output.WriteLine($"Σ|net − target|: {before:0.00} → {after:0.00} m², score {r.ScoreBefore} → {r.ScoreAfter}, {r.Ms} ms");
        foreach (var s in r.Spaces) output.WriteLine($"{s.Storey} {s.Id}: {s.Before} → {s.After} (target {s.Target})");
        foreach (var u in r.Unmet) output.WriteLine(u.Message);
        output.WriteLine(r.Text);
        Assert.True(after < before * 0.5, $"{before} → {after}");
        Assert.True(r.ScoreAfter < r.ScoreBefore);
        // The kitchen–living line goes south (a smaller kitchen), the WC–hall line too (a bigger hall).
        var p = Plan(r.Text!);
        Assert.True(Space(p, "P", "kitchen").Area < 4.2 * 3.6);
        Assert.True(Space(p, "P", "hall").Area > 3.6 * 2.4);
        Assert.NotEmpty(r.Moved);
    }

    [Fact]
    public void The_topology_is_the_same_before_and_after()
    {
        foreach (var text in new[] { House, Rough })
        {
            var r = Adjust(text);
            Assert.True(r.SameTopology);
            Assert.Equal(LayoutAdjust.Topology(Plan(text)), LayoutAdjust.Topology(Plan(r.Text!)));
            // Each storey's grid the same size, each cell the same owner.
            var (a, b) = (Plan(text), Plan(r.Text!));
            for (var s = 0; s < a.Storeys.Count; s++)
            {
                Assert.Equal(a.Storeys[s].Owner.Cast<int>(), b.Storeys[s].Owner.Cast<int>());
                Assert.Equal(a.Storeys[s].Spaces.Select(x => x.Space.Id), b.Storeys[s].Spaces.Select(x => x.Space.Id));
            }
        }
    }

    [Fact]
    public void Shell_and_structural_lines_stay_on_their_axes_and_partitions_go_onto_the_module()
    {
        var r = Adjust(Rough);
        var (a, b) = (Plan(Rough), Plan(r.Text!));
        for (var s = 0; s < a.Storeys.Count; s++)
        {
            var (sa, sb) = (a.Storeys[s], b.Storeys[s]);
            foreach (var (pa, pb) in sa.Pieces.Zip(sb.Pieces))
            {
                Assert.Equal(pa.Role, pb.Role);
                if (pa.Role is SegmentRoles.Shell or SegmentRoles.Structural && (pa.Vertical ? a.AxesX : a.AxesY).Any(x => x.At == pa.C))
                    Assert.Equal(pa.C, pb.C);
            }
            foreach (var x in sb.Xs.Concat(sb.Ys)) Assert.Equal(0, x % 100);
        }
        // The one shell line drawn on no axis (bed2|terrace on E, y = 6.00) may go on the module, and is said; no other.
        var offAxis = Assert.Single(r.Unmet, u => u.Kind == "axis");
        Assert.Contains("on E lies on no axis", offAxis.Message);
        // Axis B, between the bays, is structural: it stays.
        Assert.All(r.Moved, m => Assert.NotEqual(4.2, m.From));
    }

    [Fact]
    public void Locked_spaces_keep_their_lines()
    {
        var o = Thick();
        o.Locked.Add("wc");
        var r = Adjust(Rough, o);
        Assert.Equal(Space(Plan(Rough), "P", "wc").Rects, Space(Plan(r.Text!), "P", "wc").Rects);
        Assert.True(r.Spaces.Single(s => s.Id == "wc").Locked);
        Assert.DoesNotContain(r.Unmet, u => u.Space == "wc");
        // Locked in the programme line, the same.
        var text = Rough.Replace("wc      = room Bath 4.5 \"Shower room\"", "wc      = room Bath 4.5 locked \"Shower room\"");
        var r2 = Adjust(text);
        Assert.Equal(Space(Plan(Rough), "P", "wc").Rects, Space(Plan(r2.Text!), "P", "wc").Rects);
        Assert.Contains("wc      = room Bath 4.5 locked \"Shower room\"", r2.Text);
    }

    [Fact]
    public void The_stair_stays_one_block_through_the_storeys()
    {
        // The hall on P wants more room south of the stair, the landing on E less: the stair's lines move together or not at all.
        var r = Adjust(Rough);
        var p = Plan(r.Text!);
        Assert.Equal(Space(p, "P", "stair").Rects, Space(p, "E", "stair").Rects);
        Assert.DoesNotContain(p.Diagnostics, d => d.Message.Contains("not in the same place"));
        Assert.DoesNotContain(r.Unmet, u => u.Kind == "stair");
    }

    [Fact]
    public void It_is_deterministic_and_adjusted_again_it_stays()
    {
        var a = Adjust(Rough);
        var b = Adjust(Rough);
        Assert.Equal(a.Text, b.Text);
        Assert.Equal(a.Moved, b.Moved);
        var again = Adjust(a.Text!);
        Assert.Empty(again.Moved);
        Assert.Equal(a.Text, again.Text);
    }

    [Fact]
    public void A_two_storey_house_is_adjusted_in_well_under_200_ms()
    {
        Adjust(Rough);   // warm up
        var times = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            var w = Stopwatch.StartNew();
            Adjust(Rough);
            times.Add(w.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"Adjust of the P+1E house: median {times[2]:0.0} ms, max {times[^1]:0.0} ms");
        Assert.True(times[2] < 200, $"median {times[2]} ms");
    }

    [Fact]
    public void The_net_area_is_what_the_build_measures()
    {
        var f = new Fixture(new ArchitectureModule());
        var rules = new JsonObject { ["types"] = new JsonObject { ["shell"] = 0.38, ["structural"] = 0.25, ["partition"] = 0.10 } };
        var built = f.Run("architecture.buildLayout", new JsonObject { ["text"] = House, ["rules"] = rules })!.AsObject();
        var r = Adjust(House);
        foreach (var a in built["areas"]!.AsArray())
        {
            if (Json.Number(a!["net"]) is not { } net) continue;
            var s = r.Spaces.Single(x => x.Storey == (string?)a["storey"] && x.Id == (string?)a["space"]);
            output.WriteLine($"{s.Storey} {s.Id}: built {net:0.000}, adjust {s.Before:0.000}");
            Assert.Equal(net, s.Before, 1);   // to 0.05 m²: rounded to 0.01
        }
    }

    /// <summary>A room (a function with no indicative minimum) that touches the hall only along its own width, its target small: the door keeps it wide enough.</summary>
    const string Narrow = """
        x: A=0, B=+6
        y: 1=0, 2=+6
        hall  = room Circulation 10.3
        bed   = room Garage 2 width=0.3 ratio=99
        store = room Storage 20
        P: y@2.00 [ hall, x@3.00 [bed, store] ]
        """;

    [Fact]
    public void A_room_keeps_a_doors_width_on_its_wall_with_the_hall()
    {
        var with = AdjustOptions.From(new JsonObject { ["maxMove"] = 3 }, null, null);
        var without = AdjustOptions.From(new JsonObject { ["maxMove"] = 3, ["door"] = 0 }, null, null);
        double BedWidth(AdjustResult r) => Space(Plan(r.Text!), "P", "bed").Rects.Single() is var b ? (b.X2 - b.X1) / 1000.0 : 0;
        var (a, b) = (Adjust(Narrow, with), Adjust(Narrow, without));
        output.WriteLine($"bed's width on the lines: with a door {BedWidth(a)}, without {BedWidth(b)}");
        Assert.True(BedWidth(a) - 2 * 0.05 >= 0.9 - 1e-9);
        Assert.True(BedWidth(b) - 2 * 0.05 < 0.9);
        Assert.DoesNotContain(a.Unmet, u => u.Kind == "door");
    }

    [Fact]
    public void What_cannot_be_met_is_said_with_why()
    {
        // Every line held on axes: the kitchen cannot reach 30 m².
        const string Held = """
            x: A=0, B=+4.20
            y: 1=0, 2=+3.60
            kitchen = room Kitchen 30
            P: kitchen
            """;
        var r = Adjust(Held);
        var u = Assert.Single(r.Unmet, x => x.Kind == "area");
        Assert.Equal("kitchen", u.Space);
        Assert.Contains("held", u.Message);
        Assert.Empty(r.Moved);
        // The storey too small for its programme.
        var big = Adjust(Rough.Replace("living  = room Living 20", "living  = room Living 40"));
        Assert.Contains(big.Unmet, x => x.Kind == "area" && x.Space == "living");
    }

    [Fact]
    public void Width_ratio_and_lock_are_read_and_written_on_the_programme_line()
    {
        var l = LayoutText.Parse("bed1 = room Bedroom 13 width=2.70 ratio=1.8 locked \"Bedroom 1\"");
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        var s = l.Programme.Single();
        Assert.Equal((13.0, 2.7, 1.8, true, "Bedroom 1"), (s.Target!.Value, s.MinWidth!.Value, s.MaxRatio!.Value, s.Locked, s.Name!));
        Assert.Equal("bed1 = room Bedroom 13 width=2.7 ratio=1.8 locked \"Bedroom 1\"", LayoutText.Entry(s));
        Assert.False(LayoutText.Parse("bed1 = room Bedroom width=wide").Ok);
        // The options' own limits win over the programme's and the function's.
        var o = AdjustOptions.From(new JsonObject { ["spaces"] = new JsonObject { ["bed1"] = new JsonObject { ["width"] = 3.0 } } }, null, null);
        Assert.Equal(3.0, LayoutAdjust.RulesOf(s, o).Width);
        Assert.Equal(2.4, LayoutAdjust.RulesOf(s with { MinWidth = null }, new AdjustOptions()).Width);
    }

    [Fact]
    public void AdjustLayout_answers_the_proposal_without_applying_it()
    {
        var f = new Fixture(new ArchitectureModule());
        var before = f.Model.Entities.Count();
        var r = f.Session.Query("architecture.adjustLayout", new JsonObject
        {
            ["text"] = Rough, ["rules"] = new JsonObject { ["types"] = new JsonObject { ["shell"] = 0.38 } }, ["options"] = new JsonObject { ["locked"] = new JsonArray("wc") },
        })!.AsObject();
        Assert.True((bool)r["ok"]!);
        Assert.True((bool)r["sameTopology"]!);
        Assert.NotEmpty(r["moved"]!.AsArray());
        Assert.Contains(r["spaces"]!.AsArray(), s => (string?)s!["id"] == "kitchen" && Json.Number(s["after"]) < Json.Number(s["before"]));
        Assert.Equal(before, f.Model.Entities.Count());
        var bad = f.Session.Query("architecture.adjustLayout", new JsonObject { ["text"] = "P: x@1 [a" })!.AsObject();
        Assert.False((bool)bad["ok"]!);
        Assert.NotEmpty(bad["errors"]!.AsArray());
    }
}
