using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Engine.Tests;

/// <summary>
/// The brief, summarised (docs/plan-space-layout.md, stage 6 follow-up): <c>brief …</c> lines say what each storey is asked to
/// hold; the layout is checked against them, so a prompt's answer that ignores the brief (bedrooms downstairs, no stair, a room
/// kept from the worked example) is caught and repaired from what the brief asked.
/// </summary>
public class SpaceLayoutBriefTests
{
    /// <summary>P: kitchen and living west of B; WC, hall and stair east of it. E: bath and bedroom west, WC, hall and stair east.</summary>
    const string TwoStoreys = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation
        stair   = stair
        wc      = room WC
        bath    = room Bath
        bed1    = room Bedroom

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        E: x@B [ y@2 [bath, bed1], y@2.40,4.80 [wc, hall, stair] ]
        """;

    static LayoutPlan Plan(string text)
    {
        var p = LayoutPlan.Of(text);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    static List<LayoutCheck> Brief(string text, string brief) =>
        [.. LayoutChecks.Of(Plan(text + "\n" + brief + "\n")).Where(c => c.Level == LayoutChecks.LevelBrief)];

    [Fact]
    public void Brief_lines_are_read_and_written_back_the_same()
    {
        var l = LayoutText.Parse(TwoStoreys + "\nbrief P: living 28, kitchen, 2 shower, hall, stair\nbrief E: bedrooms x3, bath 6.5, terrace, outdoor\nbrief roof: Hipped\n");
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        Assert.Equal(["P", "E"], l.Brief.Select(b => b.Storey));
        var p = l.Brief[0].Items;
        Assert.Equal(("Living", 28.0), (p[0].Function, p[0].Area!.Value));
        Assert.Equal(("Bath", 2), (p[2].Function, p[2].Count));
        Assert.True(p[3].AtLeast);
        Assert.Equal(SpaceKinds.Stair, p[4].Kind);
        var e = l.Brief[1].Items;
        Assert.Equal(("Bedroom", 3), (e[0].Function, e[0].Count));
        Assert.Equal((SpaceKinds.Outdoor, "terrace"), (e[2].Kind, e[2].Function));
        Assert.Equal((SpaceKinds.Outdoor, (string?)null), (e[3].Kind, e[3].Function));
        Assert.Equal("hipped", l.BriefRoof);
        var text = LayoutText.Write(l);
        Assert.Contains("brief P: living 28, kitchen, 2 shower, hall, stair\n", text);
        Assert.Contains("brief E: 3 bedrooms, bath 6.5, terrace, outdoor\n", text);
        Assert.Contains("brief roof: hipped\n", text);
        Assert.Equal(text, LayoutText.Write(LayoutText.Parse(text)));
    }

    [Fact]
    public void A_bad_brief_item_is_an_error_and_an_unusual_word_a_warning()
    {
        var bad = LayoutText.Parse(TwoStoreys + "\nbrief P: living (big)\n");
        Assert.Contains(bad.Errors, d => d.Message.Contains("Not a brief item"));
        var twice = LayoutText.Parse(TwoStoreys + "\nbrief P: living\nbrief P: kitchen\n");
        Assert.Contains(twice.Errors, d => d.Message.Contains("given twice"));
        var sauna = LayoutText.Parse(TwoStoreys + "\nbrief P: sauna\n");
        Assert.True(sauna.Ok);
        Assert.Contains(sauna.Warnings, d => d.Message.Contains("Sauna"));
        // "brief = room …" stays a programme entry, as "need = …" does.
        var entry = LayoutText.Parse(TwoStoreys + "\nbrief = room Office\n");
        Assert.True(entry.Ok);
        Assert.Contains(entry.Programme, s => s.Id == "brief");
    }

    [Fact]
    public void A_layout_that_matches_its_brief_meets_every_brief_check()
    {
        var checks = Brief(TwoStoreys, "brief P: living, kitchen, wc, hall, stair\nbrief E: bedroom, bath, wc, stair");
        Assert.NotEmpty(checks);
        Assert.All(checks, c => Assert.True(c.Ok, $"{c.Need}: {c.Why}"));
        // The storeys, five items on P and four on E, nothing else on each, the stair on both.
        Assert.Equal(1 + 5 + 1 + 4 + 1 + 1, checks.Count);
        Assert.Contains(checks, c => c.Need == "brief stair on every storey");
    }

    [Fact]
    public void Missing_and_extra_rooms_say_what_the_brief_asked_and_what_the_layout_has()
    {
        var checks = Brief(TwoStoreys, "brief P: living, kitchen, wc\nbrief E: 2 bedroom, bath");
        var beds = checks.Single(c => c.Need == "brief E: 2 bedroom");
        Assert.False(beds.Ok);
        Assert.Equal("the brief asks for 2 bedroom on E; the layout has 1 (bed1) there", beds.Why);
        Assert.Contains("bed1", beds.Spaces);
        var extra = checks.Single(c => c.Need == "brief E: nothing else");
        Assert.False(extra.Ok);
        Assert.Equal("not in the brief for E: wc (WC)", extra.Why);
        Assert.Equal(["wc"], extra.Spaces);
        // The hall (circulation) and the stair of a brief with storeys are never "not asked for".
        Assert.True(checks.Single(c => c.Need == "brief P: nothing else").Ok);
    }

    [Fact]
    public void A_room_on_the_wrong_storey_fails_and_says_where_it_is()
    {
        var checks = Brief(TwoStoreys, "brief P: living, kitchen, wc, bedroom, stair\nbrief E: bath, wc, stair");
        var bed = checks.Single(c => c.Need == "brief P: bedroom");
        Assert.False(bed.Ok);
        Assert.Equal("the brief asks for 1 bedroom on P; the layout has none there; on E: bed1", bed.Why);
        Assert.Contains("bed1", bed.Spaces);
        Assert.Contains("E", bed.Storeys);
        Assert.Contains("bed1 (Bedroom)", checks.Single(c => c.Need == "brief E: nothing else").Why);
    }

    [Fact]
    public void A_room_named_for_the_brief_but_of_another_function_is_said_with_its_mend()
    {
        var text = TwoStoreys.Replace("wc      = room WC", "shower  = room WC").Replace("[wc, hall, stair]", "[shower, hall, stair]");
        var c = Brief(text, "brief P: living, kitchen, shower, hall, stair").Single(c => c.Need == "brief P: shower");
        Assert.False(c.Ok);
        Assert.Equal("the brief asks for 1 shower (function Bath) on P; the layout has none there; on E: bath; shower is a WC (write shower = room Bath)", c.Why);
    }

    [Fact]
    public void The_storeys_and_the_stair_on_each_are_checked()
    {
        var one = Brief(TwoStoreys, "brief P: living, kitchen, wc, stair");
        var storeys = one.Single(c => c.Need == "brief storeys P");
        Assert.False(storeys.Ok);
        Assert.Contains("E not in the brief", storeys.Why);
        Assert.DoesNotContain(one, c => c.Need == "brief stair on every storey");

        var three = Brief(TwoStoreys, "brief P: living, kitchen\nbrief E: bedroom\nbrief E2: bedroom");
        Assert.Contains("E2 missing", three.Single(c => c.Need.StartsWith("brief storeys")).Why);
        Assert.Contains("the layout has no storey E2", three.Single(c => c.Need == "brief E2: bedroom").Why);

        var noStair = TwoStoreys.Replace("E: x@B [ y@2 [bath, bed1], y@2.40,4.80 [wc, hall, stair] ]", "E: x@B [ y@2 [bath, bed1], y@2.40 [wc, hall] ]");
        var stair = Brief(noStair, "brief P: living, kitchen, wc\nbrief E: bedroom, bath, wc").Single(c => c.Need == "brief stair on every storey");
        Assert.False(stair.Ok);
        Assert.Equal("the brief has 2 storeys, so a stair on each; the layout has no stair on E", stair.Why);
    }

    [Fact]
    public void Areas_are_net_within_fifteen_percent_of_the_brief()
    {
        var p = Plan(TwoStoreys);
        var net = LayoutChecks.Of(p).Single(c => c.Level == LayoutChecks.LevelTarget && c.Spaces.Contains("living"));
        // Its target check says the net area: the brief's tolerance is 15 % around the brief's own area.
        var living = double.Parse(net.Why.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        var near = Brief(TwoStoreys, $"brief P: living {LayoutText.Num(Math.Round(living * 1.12, 1))}").Single(c => c.Need.StartsWith("brief P: living"));
        Assert.True(near.Ok, near.Why);
        var far = Brief(TwoStoreys, "brief P: living 28").Single(c => c.Need == "brief P: living 28");
        Assert.False(far.Ok);
        Assert.Contains("the brief asks for about 28 m²; living is", far.Why);
        Assert.Contains("more than 15 %", far.Why);
    }

    [Fact]
    public void ReadLayout_answers_the_brief_and_its_checks()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = TwoStoreys + "\nbrief P: living, kitchen\nbrief E: 2 bedroom\nbrief roof: gable\n" })!.AsObject();
        var brief = r["brief"]!.AsObject();
        Assert.Equal("gable", (string?)brief["roof"]);
        var e = brief["storeys"]!.AsArray()[1]!.AsObject();
        Assert.Equal("brief E: 2 bedroom", (string?)e["text"]);
        Assert.Equal(2, (int)e["items"]![0]!["count"]!);
        Assert.Equal("Bedroom", (string?)e["items"]![0]!["function"]);
        var checks = r["checks"]!.AsArray().Select(c => c!.AsObject()).Where(c => (string?)c["level"] == "brief").ToList();
        Assert.Contains(checks, c => (string?)c["need"] == "brief E: 2 bedroom" && !(bool)c["ok"]!);
        // The text written back keeps the brief.
        Assert.Contains("brief E: 2 bedroom", (string?)r["text"]);
    }
}
