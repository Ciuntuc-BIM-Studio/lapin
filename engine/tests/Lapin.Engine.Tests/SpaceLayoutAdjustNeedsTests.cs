using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Adjust aimed at the layout's requirements (docs/plan-space-layout.md §1.8, stages 3–4): the `need` lines geometry can meet are
/// in its score, those it cannot are said ("needs a different cut"), and its answer carries the checks before and after.
/// </summary>
public class SpaceLayoutAdjustNeedsTests(ITestOutputHelper output)
{
    static AdjustOptions Thick() =>
        AdjustOptions.From(null, new JsonObject { ["types"] = new JsonObject { ["shell"] = 0.38, ["structural"] = 0.25, ["partition"] = 0.10 } }, null);

    static AdjustResult Adjust(string text, AdjustOptions? o = null)
    {
        var r = LayoutAdjust.Run(text, null, o ?? Thick());
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.NotNull(r.Text);
        Assert.True(r.SameTopology);
        return r;
    }

    static LayoutPlan Plan(string text)
    {
        var p = LayoutPlan.Of(text);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    static LayoutCheck NeedCheck(string text, string need) =>
        LayoutChecks.Of(Plan(text), 0, Thick().Thickness).Single(c => c.Level == LayoutChecks.LevelNeed && c.Need == need);

    /// <summary>
    /// The WC north of the hall shares only 0.50 m of the line between them: `need wc door hall` fails by 0.40 m. The WC has no
    /// target, a width of its own of 0.30 m, so only the need asks it to grow.
    /// </summary>
    const string ShortDoor = """
        x: A=0, B=+6
        y: S=0, N=+6
        hall  = room Circulation
        store = room Storage
        wc    = room WC width=0.3 ratio=99
        bed   = room Bedroom
        need wc door hall
        P: y@3 [ x@1.50 [hall, store], x@0.50 [wc, bed] ]
        """;

    [Fact]
    public void A_door_need_short_by_40_cm_is_met_by_moving_a_line()
    {
        Assert.False(NeedCheck(ShortDoor, "wc door hall").Ok);
        var r = Adjust(ShortDoor);
        var after = NeedCheck(r.Text!, "wc door hall");
        output.WriteLine(after.Why);
        Assert.True(after.Ok, after.Why);
        Assert.Contains(r.Checks.Fixed, c => c.Need == "wc door hall");
        foreach (var c in r.Checks.Broken) output.WriteLine($"BROKEN: {c.Need} ({c.Why})");
        Assert.Empty(r.Checks.Broken);
        Assert.DoesNotContain(r.Unmet, u => u.Need == "wc door hall");
    }

    /// <summary>
    /// An L bedroom: a 6 × 3 m bar along the south and a 1.60 m leg up the west side. Its largest rectangle is wide enough;
    /// its leg is 1.30 m net, under a bedroom's 2.40 m.
    /// </summary>
    const string NarrowLeg = """
        x: A=0, B=+6
        y: S=0, N=+6
        bed   = room Bedroom
        store = room Storage
        P + bed: A..B, S..3
        P + bed: A..1.60, 3..N
        P + store: 1.60..B, 3..N
        """;

    [Fact]
    public void The_narrow_leg_of_an_L_is_widened_to_its_functions_minimum()
    {
        var before = Adjust(NarrowLeg.Replace("room Bedroom", "room Bedroom locked"));
        var bedBefore = before.Spaces.Single(s => s.Id == "bed");
        Assert.True(bedBefore.WidthBefore < 2.4, $"{bedBefore.WidthBefore}");   // read on the leg, not on the largest rectangle
        var r = Adjust(NarrowLeg);
        var bed = r.Spaces.Single(s => s.Id == "bed");
        output.WriteLine($"bed's least width: {bed.WidthBefore} → {bed.WidthAfter}; moved {string.Join(", ", r.Moved.Select(m => $"{m.Dir} {m.From}→{m.To}"))}");
        Assert.True(bed.WidthAfter >= 2.4 - 1e-6, $"{bed.WidthAfter}");
        Assert.Contains(r.Moved, m => m.Dir == 'x' && m.From == 1.6);
        Assert.Empty(r.Checks.Broken);
        Assert.DoesNotContain(r.Checks.StillFailing, c => c.Spaces.Contains("bed") && c.Kind == NeedKinds.Width);
    }

    const string Touching = """
        x: A=0, B=+4, C=+4
        y: S=0, N=+4
        kitchen = room Kitchen
        bed1    = room Bedroom
        need bed1 !~ kitchen
        need bed1 facade N
        P: x@B [kitchen, bed1]
        """;

    [Fact]
    public void Requirements_moving_lines_cannot_meet_are_said_as_needing_a_different_cut()
    {
        var r = Adjust(Touching);
        foreach (var u in r.Unmet) output.WriteLine($"{u.Kind} {u.Need}: {u.Message}");
        var apart = Assert.Single(r.Unmet, u => u.Need == "bed1 !~ kitchen");
        Assert.Equal("cut", apart.Kind);
        Assert.Contains("needs a different cut", apart.Message);
        Assert.Contains(r.Checks.StillFailing, c => c.Need == "bed1 !~ kitchen");
        // bed1 has a north side: it is met, nothing said.
        Assert.DoesNotContain(r.Unmet, u => u.Need == "bed1 facade N");
        // A missing adjacency, too.
        var far = Adjust(Touching.Replace("need bed1 !~ kitchen", "need bed1 ~ hall").Replace("bed1    = room Bedroom", "bed1    = room Bedroom\nhall = room Circulation")
            .Replace("P: x@B [kitchen, bed1]", "P: x@B [ x@2 [hall, kitchen], bed1]"));
        var adj = Assert.Single(far.Unmet, u => u.Need == "bed1 ~ hall");
        Assert.Equal("cut", adj.Kind);
        Assert.Contains("needs a different cut", adj.Message);
    }

    /// <summary>The P+1E house of python/examples/house_p1e.py, its numbers written out, with its requirements.</summary>
    const string House = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 16 "Living room"
        kitchen = room Kitchen 13
        hall    = room Circulation 7.5 "Hall"
        wc      = room Bath 7 "Shower room"
        stair   = stair locked
        bed1    = room Bedroom 13 "Bedroom 1"
        bed2    = room Bedroom 9.5 "Bedroom 2"
        bath    = room Bath 7
        terrace = outdoor terrace

        need kitchen ~ living: open
        need hall ~ stair: open
        need wc door hall
        need bedroom door hall
        need bath over wc
        need hall width 1.20

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        P edge kitchen|living: open
        P edge hall|stair: open

        E: x@B [ y@2 [bed1, y@6.40 [bed2, terrace]], y@2.40,4.80 [bath, hall, stair] ]
        E edge hall|stair: open
        """;

    [Fact]
    public void Adjust_breaks_no_requirement_of_the_example_house_and_stays_fast()
    {
        var r = Adjust(House);
        foreach (var c in r.Checks.Fixed) output.WriteLine($"fixed: {c.Need} ({c.Why})");
        foreach (var c in r.Checks.StillFailing) output.WriteLine($"still failing: {c.Need} ({c.Why})");
        foreach (var c in r.Checks.Broken) output.WriteLine($"BROKEN: {c.Need} ({c.Why})");
        Assert.Empty(r.Checks.Broken);
        Assert.DoesNotContain(r.Checks.StillFailing, c => c.Level == LayoutChecks.LevelNeed);
        // A rough drawing of the same house, its targets far off: still nothing broken.
        var rough = Adjust(House.Replace("Living 16", "Living 20").Replace("Kitchen 13", "Kitchen 9").Replace("Circulation 7.5", "Circulation 11").Replace("Bedroom 9.5", "Bedroom 11"));
        foreach (var c in rough.Checks.Broken) output.WriteLine($"BROKEN (rough): {c.Need} ({c.Why})");
        Assert.Empty(rough.Checks.Broken);
        var times = new List<double>();
        for (var i = 0; i < 7; i++)
        {
            var w = Stopwatch.StartNew();
            Adjust(House);
            times.Add(w.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"Adjust of the P+1E house with its checks: median {times[3]:0.0} ms, max {times[^1]:0.0} ms");
        Assert.True(times[3] < 300, $"median {times[3]} ms");
    }

    [Fact]
    public void An_area_need_is_aimed_at()
    {
        const string text = """
            x: A=0, B=+8
            y: S=0, N=+4
            kitchen = room Kitchen
            living  = room Living
            need kitchen area 9..10
            P: x@4 [kitchen, living]
            """;
        Assert.False(NeedCheck(text, "kitchen area 9..10").Ok);
        var r = Adjust(text);
        Assert.True(NeedCheck(r.Text!, "kitchen area 9..10").Ok, NeedCheck(r.Text!, "kitchen area 9..10").Why);
        Assert.Contains(r.Checks.Fixed, c => c.Need == "kitchen area 9..10");
    }

    [Fact]
    public void AdjustLayout_answers_the_checks_before_and_after()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = f.Session.Query("architecture.adjustLayout", new JsonObject { ["text"] = ShortDoor })!.AsObject();
        Assert.True((bool)r["ok"]!);
        var checks = r["checks"]!.AsObject();
        Assert.Contains(checks["fixed"]!.AsArray(), c => (string?)c!["need"] == "wc door hall");
        Assert.NotNull(checks["stillFailing"]);
        Assert.Empty(checks["broken"]!.AsArray());
        Assert.NotNull(checks["before"]!["failed"]);
        Assert.NotNull(checks["after"]!["passed"]);
    }
}
