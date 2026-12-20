using Lapin.Architecture.SpaceLayout;

namespace Lapin.Engine.Tests;

/// <summary>
/// A layout's own words for functions (<c>function soverom = Bedroom</c>, docs/plan-space-layout.md §1.12): read on programme
/// lines, in ids named only on a storey, in the brief and in requirements, written back, and wrong ones said. Lapin knows no
/// language's words but English; the user's are the layout's.
/// </summary>
public class SpaceLayoutWordsTests
{
    const string Text = """
        function soverom = Bedroom
        function bad = bath
        function trapp = stair
        function balkong = balcony
        function gang = hall
        x: A=0, B=+4, C=+4
        y: S=0, N=+4
        stue = room Living 16
        sov1 = room soverom 12
        balk = balkong 4
        P: x@B [stue, y@2 [bad, trapp]]
        E: x@B [sov1, y@2 [soverom2, gang]]
        E + balk: C..C+1.5, S..N
        brief E: 2 soverom, gang
        need soverom ~ gang
        """;

    [Fact]
    public void A_layout_s_own_words_mean_their_functions_everywhere()
    {
        var l = LayoutText.Parse(Text);
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        Assert.Equal("Bedroom", l.Space("sov1")!.Function);
        Assert.Equal("Bedroom", l.Space("soverom2")!.Function);
        Assert.Equal("Bath", l.Space("bad")!.Function);
        Assert.Equal(SpaceKinds.Stair, l.Space("trapp")!.Kind);
        Assert.Equal("Circulation", l.Space("gang")!.Function);
        Assert.Equal(SpaceKinds.Outdoor, l.Space("balk")!.Kind);
        Assert.Equal("balcony", l.Space("balk")!.Function);
        var brief = l.Brief.Single().Items;
        Assert.Equal(("Bedroom", 2), (brief[0].Function, brief[0].Count));
        Assert.Equal("Circulation", brief[1].Function);
        // No warning that soverom is unusual; the requirement finds both bedrooms.
        Assert.DoesNotContain(l.Diagnostics, d => d.Message.Contains("not a usual function"));
        var plan = LayoutPlan.Of(l);
        Assert.Equal(2, LayoutChecks.Resolve(l, "soverom").Count);
        var checks = LayoutChecks.Of(plan, 0, null);
        Assert.Contains(checks, c => c.Ok && c.Need.Contains("soverom"));
        Assert.Contains(checks, c => c.Ok && c.Need == "brief E: 2 soverom");
        Assert.Contains(checks, c => c.Ok && c.Need == "brief E: gang");
    }

    [Fact]
    public void Its_words_are_written_back()
    {
        var w = LayoutText.Write(LayoutText.Parse(Text));
        Assert.Contains("function soverom = Bedroom\n", w);
        Assert.Contains("function balkong = balcony\n", w);
        Assert.Equal(w, LayoutText.Write(LayoutText.Parse(w)));
    }

    [Fact]
    public void A_wrong_word_line_is_said()
    {
        Assert.Contains(LayoutText.Parse("function soverom Bedroom\n").Errors, d => d.Message.Contains("function soverom = Bedroom"));
        Assert.Contains(LayoutText.Parse("function sov = Bedroom\nfunction sov = Bath\n").Errors, d => d.Message.Contains("two meanings"));
        Assert.Contains(LayoutText.Parse("function sov = Bedroom\nfunction rom = sov\n").Errors, d => d.Message.Contains("not another word"));
    }
}
