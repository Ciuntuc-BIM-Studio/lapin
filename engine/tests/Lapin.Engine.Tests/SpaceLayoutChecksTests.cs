using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Engine.Tests;

/// <summary>The space layout, stage 4 (docs/plan-space-layout.md §1.7, decision 3587): requirements in the text, read and written back, and each kind checked against the layout.</summary>
public class SpaceLayoutChecksTests
{
    /// <summary>
    /// Two bays: west of axis B the kitchen (south, 4.20 × 3.60) and the living (north, 4.20 × 4.20); east of it the WC, the hall
    /// and the stair, south to north. The kitchen and the living share axis 2 (structural); the living and the hall 1.20 m of axis B.
    /// </summary>
    const string Ground = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation
        stair   = stair
        wc      = room WC

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        """;

    /// <summary>The same ground floor with a first floor: a bathroom over the kitchen, a bedroom over the living, the WC, hall and stair again.</summary>
    const string TwoStoreys = Ground + """

        bath = room Bath
        bed1 = room Bedroom
        E: x@B [ y@2 [bath, bed1], y@2.40,4.80 [wc, hall, stair] ]
        """;

    static LayoutPlan Plan(string text)
    {
        var p = LayoutPlan.Of(text);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    /// <summary>The check of one need line added to the text.</summary>
    static LayoutCheck Need(string text, string need, double north = 0, Dictionary<string, double>? walls = null)
    {
        var p = Plan(text + "\nneed " + need + "\n");
        return LayoutChecks.Of(p, north, walls).First(c => c.Level == LayoutChecks.LevelNeed);
    }

    // ─── The text ────────────────────────────────────────────────────────

    const string AllNeeds = """
        need kitchen ~ living
        need kitchen ~ living: open
        need bed1 !~ kitchen
        need wc door hall
        need living facade S
        need living facade S,W
        need bath over bath
        need hall width 1.2
        need living area 25..30
        need kitchen area 10
        need wc area ..4
        need bed1 ratio 1.5
        """;

    [Fact]
    public void Needs_are_read_and_written_back_the_same()
    {
        var l = LayoutText.Parse(TwoStoreys + "\n" + AllNeeds);
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        Assert.Equal(12, l.Needs.Count);
        Assert.Equal([NeedKinds.Adjacent, NeedKinds.Adjacent, NeedKinds.Apart, NeedKinds.Door, NeedKinds.Facade, NeedKinds.Facade, NeedKinds.Over, NeedKinds.Width, NeedKinds.Area, NeedKinds.Area, NeedKinds.Area, NeedKinds.Ratio],
            l.Needs.Select(n => n.Kind));
        Assert.Equal("open", l.Needs[1].Role);
        Assert.Equal(["S", "W"], l.Needs[5].Facades);
        Assert.Equal((25.0, 30.0), (l.Needs[8].Min!.Value, l.Needs[8].Max!.Value));
        Assert.Null(l.Needs[10].Min);
        var first = LayoutText.Write(l);
        foreach (var line in AllNeeds.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Assert.Contains(line.Trim() + "\n", first);
        // The needs come after the programme, before the storeys.
        Assert.True(first.IndexOf("need kitchen ~ living", StringComparison.Ordinal) > first.IndexOf("wc      = room WC", StringComparison.Ordinal));
        Assert.True(first.IndexOf("need kitchen ~ living", StringComparison.Ordinal) < first.IndexOf("P: ", StringComparison.Ordinal));
        Assert.Equal(first, LayoutText.Write(LayoutText.Parse(first)));
        // Written as blocks, the needs stay.
        var p = Plan(first);
        Assert.Contains("need bath over bath\n", LayoutText.WriteBlocks(p.Layout, p));
    }

    [Fact]
    public void A_need_may_be_written_loosely()
    {
        var l = LayoutText.Parse(Ground + "\nNEED kitchen->living: Open\nneed hall FACADE se, n\nneed hall width 1.20m\nneed living area 20 m2\nneed living area 20..\n");
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        Assert.Equal(["kitchen ~ living: open", "hall facade SE,N", "hall width 1.2", "living area 20", "living area 20"], l.Needs.Select(n => n.ToString()));
    }

    [Theory]
    [InlineData("need kitchen ~~ living", "Not a requirement", 11)]
    [InlineData("need kitchen near living", "need a ~ b", 11)]
    [InlineData("need kitchen ~ living: wall", "is not a role", 11)]
    [InlineData("need kitchen !~ living: open", "takes no role", 11)]
    [InlineData("need living facade South", "is not a façade", 11)]
    [InlineData("need living area 30..20", "runs backwards", 11)]
    [InlineData("need living ratio 0.5", "1 or more", 11)]
    public void A_wrong_need_says_where_and_why(string need, string message, int line)
    {
        var l = LayoutText.Parse(Ground + "\n" + need);
        var e = l.Diagnostics.First(d => d.Error);
        Assert.Contains(message, e.Message);
        Assert.Equal(line, e.Line);
    }

    [Fact]
    public void A_programme_entry_called_need_is_still_a_programme_entry()
    {
        var l = LayoutText.Parse("need = room Storage 3");
        Assert.True(l.Ok);
        Assert.Equal("need", l.Programme.Single().Id);
        Assert.Empty(l.Needs);
    }

    [Fact]
    public void A_need_naming_no_space_fails_and_adds_none_to_the_programme()
    {
        var p = Plan(Ground + "\nneed sauna ~ living\n");
        Assert.DoesNotContain(p.Layout.Programme, s => s.Id == "sauna");
        var c = LayoutChecks.Of(p).First();
        Assert.False(c.Ok);
        Assert.Contains("No space „sauna”", c.Why);
    }

    // ─── Each kind, true and false ───────────────────────────────────────

    [Fact]
    public void Adjacent_spaces_share_a_side_and_its_role_counts_when_named()
    {
        var c = Need(Ground, "kitchen ~ living");
        Assert.True(c.Ok, c.Why);
        Assert.Contains("4.20 m (structural) on P", c.Why);
        Assert.Equal(["kitchen", "living"], c.Spaces);
        Assert.True(Need(Ground, "kitchen ~ living: structural").Ok);
        var open = Need(Ground, "kitchen ~ living: open");
        Assert.False(open.Ok);
        Assert.Contains("but structural, not open", open.Why);
        Assert.True(Need(Ground + "\nP edge kitchen|living: open", "kitchen ~ living: open").Ok);
        var far = Need(Ground, "kitchen ~ stair");
        Assert.False(far.Ok);
        Assert.Contains("kitchen touches no stair", far.Why);
        Assert.True(Need(Ground, "kitchen ~ outside").Ok);
        Assert.False(Need(Ground, "hall ~ outside: glazed").Ok);
    }

    [Fact]
    public void Apart_spaces_share_no_side()
    {
        Assert.True(Need(Ground, "kitchen !~ stair").Ok);
        var c = Need(Ground, "kitchen !~ living");
        Assert.False(c.Ok);
        Assert.Contains("kitchen and living share 4.20 m on P", c.Why);
        // A function names every space of it: the bedroom upstairs is apart from the kitchen (another storey).
        Assert.True(Need(TwoStoreys, "bedroom !~ kitchen").Ok);
        Assert.False(Need(TwoStoreys, "bedroom !~ bath").Ok);
    }

    [Fact]
    public void A_door_needs_a_side_of_90_cm()
    {
        Assert.True(Need(Ground, "wc door hall").Ok);
        Assert.True(Need(Ground, "living door hall").Ok);   // 1.20 m of axis B
        // The hall cut at 4.20 instead: it shares only 0.60 m with the living.
        var narrow = Ground.Replace("y@2.40,4.80", "y@2.40,4.20");
        Assert.True(Need(narrow, "living ~ hall").Ok);
        var c = Need(narrow, "living door hall");
        Assert.False(c.Ok);
        Assert.Contains("0.60 m: a door needs 0.90 m (indicative)", c.Why);
        Assert.False(Need(Ground, "kitchen door stair").Ok);
        Assert.True(Need(Ground, "hall door outside").Ok);
    }

    [Fact]
    public void A_facade_is_read_from_the_outside_sides_with_true_north()
    {
        Assert.True(Need(Ground, "living facade N").Ok);
        Assert.True(Need(Ground, "kitchen facade S").Ok);
        Assert.True(Need(Ground, "kitchen facade SW").Ok);
        var hall = Need(Ground, "hall facade S");
        Assert.False(hall.Ok);
        Assert.Contains("hall's outside sides are E 2.40 m", hall.Why);
        Assert.True(Need(Ground, "hall facade S,E").Ok);
        // True north turned 90° anticlockwise: north is -x, so the east sides face south and the south sides face west.
        Assert.True(Need(Ground, "hall facade S", north: 90).Ok);
        var turned = Need(Ground, "kitchen facade S", north: 90);
        Assert.False(turned.Ok);
        Assert.Contains("true north 90°", turned.Why);
        Assert.True(Need(Ground, "kitchen facade W", north: 90).Ok);
        // A side toward an outdoor space is a façade too; an inner room has none.
        var deck = Need("a = room Living\ndeck = outdoor terrace\nP + a: 0..6, 0..6\nP + deck: 6..9, 0..6\n", "a facade E");
        Assert.True(deck.Ok, deck.Why);
        var inner = Need("a = room Living\nb = room Storage\nP + a: 0..6, 0..6\nP + b: 2..4, 2..4\n", "b facade N");
        Assert.False(inner.Ok);
        Assert.Contains("b has no outside side (an inner room)", inner.Why);
    }

    [Fact]
    public void Stacked_spaces_overlap_the_one_below()
    {
        var p = TwoStoreys;
        var wc = Need(p, "wc over wc");
        Assert.True(wc.Ok, wc.Why);
        Assert.Contains("wc on E is over wc on P (8.64 m² in common)", wc.Why);
        Assert.True(Need(p, "bath over kitchen").Ok);
        Assert.False(Need(p, "bed1 over kitchen").Ok);
        var c = Need(p, "bath over wc");
        Assert.False(c.Ok);
        Assert.Contains("bath on E is not over wc on P", c.Why);
        Assert.Equal(["bath", "wc"], c.Spaces);
        Assert.Equal(["E", "P"], c.Storeys);
        // Only on the lowest storey: nothing to stack on.
        Assert.False(Need(p, "kitchen over kitchen").Ok);
    }

    [Fact]
    public void The_stair_is_checked_in_one_place_through_the_floors()
    {
        var same = LayoutChecks.Of(Plan(TwoStoreys)).Single(c => c.Level == LayoutChecks.LevelStair);
        Assert.True(same.Ok);
        Assert.Equal(["P", "E"], same.Storeys);
        var moved = LayoutChecks.Of(Plan(TwoStoreys.Replace("E: x@B [ y@2 [bath, bed1], y@2.40,4.80 [wc, hall, stair] ]", "E: x@B [ y@2 [bath, bed1], y@2.40,4.80 [wc, stair, hall] ]"))).Single(c => c.Level == LayoutChecks.LevelStair);
        Assert.False(moved.Ok);
        Assert.Contains("not in the same place on P and E", moved.Why);
    }

    // ─── Sizes, net ──────────────────────────────────────────────────────

    [Fact]
    public void Widths_and_areas_are_net_inside_the_walls()
    {
        // The hall: 3.60 × 2.40 on its lines; west axis B (structural 0.25), east the shell (0.30), partitions (0.10) south and north.
        var hall = Need(Ground, "hall width 2.30");
        Assert.True(hall.Ok, hall.Why);
        Assert.Contains("hall is 2.30 m wide at its narrowest (net)", hall.Why);
        Assert.False(Need(Ground, "hall width 2.40").Ok);
        // (3.60 − 0.125 − 0.15) × (2.40 − 0.05 − 0.05) = 3.325 × 2.30 = 7.6475 m².
        Assert.Contains("hall is 7.65 m² net (8.64 m² on its lines)", Need(Ground, "hall area 7").Why);
        Assert.True(Need(Ground, "hall area 7.6..7.7").Ok);
        Assert.False(Need(Ground, "hall area ..7.5").Ok);
        // Thicker partitions given: the hall narrower.
        Assert.False(Need(Ground, "hall width 2.30", walls: new() { ["partition"] = 0.20 }).Ok);
    }

    [Fact]
    public void An_L_room_is_inset_with_its_inner_corner_counted_once()
    {
        // No axes: the outline is the shell (0.30), the sides toward b partitions (0.10). The L inset is 7.70 × 3.80 + 3.80 × 3.90.
        var text = "a = room Living\nb = room Bedroom\nP + a: 0..8, 0..4\nP + a: 0..4, 4..8\nP + b: 4..8, 4..8\n";
        var p = Plan(text + "need a area 44.07..44.09\nneed a width 3.80\nneed a ratio 1\n");
        var checks = LayoutChecks.Of(p);
        Assert.True(checks[0].Ok, checks[0].Why);
        Assert.True(checks[1].Ok, checks[1].Why);
        Assert.Contains("3.80 m wide", checks[1].Why);
        Assert.True(checks[2].Ok, checks[2].Why);   // its box is 8 × 8
    }

    [Fact]
    public void A_ratio_is_the_long_side_over_the_short()
    {
        Assert.True(Need(Ground, "hall ratio 1.5").Ok);
        var c = Need(Ground, "hall ratio 1.4");
        Assert.False(c.Ok);
        Assert.Contains("hall is 3.60 × 2.40 m: 1.5 to 1", c.Why);
    }

    [Fact]
    public void Targets_are_net_areas_within_ten_percent()
    {
        var checks = LayoutChecks.Of(Plan(Ground));
        var kitchen = checks.Single(c => c.Level == LayoutChecks.LevelTarget && c.Spaces[0] == "kitchen");
        Assert.True(kitchen.Ok, kitchen.Why);   // 3.925 × 3.325 = 13.05 m², +9 %
        Assert.Equal("kitchen ≈ 12 m²", kitchen.Need);
        var living = checks.Single(c => c.Level == LayoutChecks.LevelTarget && c.Spaces[0] == "living");
        Assert.False(living.Ok);
        Assert.Contains("15.41 m² net, −45 % of its target (more than 10 %)", living.Why);
    }

    [Fact]
    public void Indicative_minimums_only_warn_and_a_need_replaces_them()
    {
        var text = "bed = room Bedroom\nP + bed: 0..2, 0..4\n";
        var warn = LayoutChecks.Of(Plan(text)).Where(c => c.Indicative).ToList();
        Assert.Equal(2, warn.Count);
        Assert.All(warn, w => Assert.False(w.Ok));
        Assert.Contains("1.70 m wide at its narrowest (net): Lapin's indicative minimum for bedroom is 2.40 m (not a norm)", warn[0].Why);
        Assert.Contains("indicative minimum for bedroom is 8 m²", warn[1].Why);
        var said = LayoutChecks.Of(Plan(text + "need bed width 1.5\n"));
        Assert.True(said.Single(c => c.Level == LayoutChecks.LevelNeed).Ok);
        Assert.DoesNotContain(said, c => c.Indicative && c.Kind == NeedKinds.Width);
        // A room that meets them says nothing.
        Assert.DoesNotContain(LayoutChecks.Of(Plan(Ground)), c => c.Indicative && c.Spaces.Contains("living"));
    }

    /// <summary>The worked examples the notebook's prompts are given (ui/src/modules/scripting/layoutPrompt.ts): each reads, and every check of it is met, its brief's too.</summary>
    [Theory]
    [InlineData("LAYOUT_EXAMPLE", new[] { "P", "E" }, 9)]
    [InlineData("LAYOUT_EXAMPLE_2", new[] { "P" }, 5)]
    public void The_prompts_worked_examples_meet_all_their_checks(string name, string[] storeys, int needs)
    {
        var ts = File.ReadAllText(Path.Combine(RepoRoot(), "ui", "src", "modules", "scripting", "layoutPrompt.ts"));
        var m = System.Text.RegularExpressions.Regex.Match(ts, name + @" = `([^`]*)`");
        Assert.True(m.Success);
        var p = Plan(m.Groups[1].Value);
        Assert.Equal(storeys, p.Storeys.Select(s => s.Name));
        var checks = LayoutChecks.Of(p);
        Assert.Equal(needs, checks.Count(c => c.Level == LayoutChecks.LevelNeed));
        Assert.Contains(checks, c => c.Level == LayoutChecks.LevelBrief);
        Assert.All(checks, c => Assert.True(c.Ok, $"{c.Need}: {c.Why}"));
        Assert.DoesNotContain(p.Diagnostics, d => !d.Error);
    }

    static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", ".."));

    /// <summary>A door need is honoured by the build's default openings (stage 5): a door toward that space where none goes yet.</summary>
    [Fact]
    public void A_door_need_adds_a_door_to_the_build()
    {
        static int Doors(string text)
        {
            var f = new Fixture(new ArchitectureModule());
            f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = new JsonObject() });
            return f.Model.OfClass(Lapin.Model.IfcClass.Door).Count();
        }
        var plain = Doors(Ground);
        Assert.Equal(plain + 1, Doors(Ground + "\nneed living door kitchen\n"));
        // A door the defaults already make (the WC toward the hall) is not doubled.
        Assert.Equal(plain, Doors(Ground + "\nneed wc door hall\n"));
    }

    [Fact]
    public void ReadLayout_answers_the_checks_with_the_projects_true_north()
    {
        var f = new Fixture(new ArchitectureModule());
        var text = Ground + "\nneed hall facade S\nneed kitchen ~ living\n";
        var r = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text })!.AsObject();
        var checks = r["checks"]!.AsArray();
        Assert.Equal("hall facade S", (string?)checks[0]!["need"]);
        Assert.False((bool)checks[0]!["ok"]!);
        Assert.True((bool)checks[1]!["ok"]!);
        Assert.Equal("need", (string?)checks[1]!["level"]);
        Assert.Equal(["kitchen", "living"], checks[1]!["spaces"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(2, r["needs"]!.AsArray().Count);
        f.Run("project.location", new JsonObject { ["base"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["northAngle"] = 90 } });
        var turned = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text })!.AsObject();
        Assert.True((bool)turned["checks"]![0]!["ok"]!);
        var given = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text, ["north"] = 0, ["walls"] = new JsonObject { ["partition"] = new JsonObject { ["thickness"] = 0.2 } } })!.AsObject();
        Assert.False((bool)given["checks"]![0]!["ok"]!);
        var bad = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = "need a ~" })!.AsObject();
        Assert.False((bool)bad["ok"]!);
        Assert.Empty(bad["checks"]!.AsArray());
    }
}
