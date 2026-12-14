using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Free bars anchored into neighbouring members (docs/plan-rebar-anchored.md, decisions 3485–3490): a column's bar hosted by the
/// column, standing in its footing and ending in the pier cap, is checked part by part against the member each point lies in, its
/// embedded lengths reported; it follows the column, not the footing; bars without anchors are as they were.
/// </summary>
public class FreeBarAnchorTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonObject Describe(Fixture f, string id) => (JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = id })!;

    static string[] Codes(Fixture f, string id) => [.. Describe(f, id)["issues"]!.AsArray().Select(x => (string)x!["code"]!)];

    static JsonArray Points(params Vec3[] p) => new([.. p.Select(x => (JsonNode)FreeBars.J(x))]);

    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    static Vec3 P(Fixture f, string bar, int i) => FreeBars.SpecOf(f.Model.Get(bar)!).Points[i];

    /// <summary>
    /// A pier as the bridge script builds it (bodies of a script): a footing 3 × 3 × 1.2 m under z = 0, a column 1.2 × 1.2 × 4 m on
    /// it, a cap 2 × 4 × 1 m on the column (z = 4 to 5), all centred on the origin; a column bar Ø32 at 82 mm from two of the column's
    /// faces, from 150 mm above the footing's underside to 150 mm under the cap's top.
    /// </summary>
    static (Fixture F, string Footing, string Column, string Cap, Vec3 Low, Vec3 High) Pier()
    {
        var f = F();
        string Body(string cls, JsonObject body) => (string)f.Run("element.createBody", new JsonObject { ["ifcClass"] = cls, ["storey"] = f.Storey, ["body"] = body, ["owner"] = "script:test" })!["id"]!;
        var footing = Body("IfcFooting", ExternalBodyTests.Box(3, 3, 1.2, -1.5, -1.5, -1.2));
        var column = Body("IfcColumn", ExternalBodyTests.Box(1.2, 1.2, 4, -0.6, -0.6, 0));
        var cap = Body("IfcBeam", ExternalBodyTests.Box(2, 4, 1, -1, -2, 4));
        return (f, footing, column, cap, new Vec3(-0.518, -0.518, -1.05), new Vec3(-0.518, -0.518, 4.85));
    }

    static string ColumnBar(Fixture f, string column, Vec3 low, Vec3 high, JsonNode? anchors, int count = 1)
    {
        var a = new JsonObject { ["points"] = Points(low, high), ["diameter"] = 0.032, ["host"] = column, ["cover"] = 0.05 };
        if (anchors != null) a["anchorHosts"] = anchors;
        if (count > 1) { a["count"] = count; a["spacing"] = 0.25; a["direction"] = new JsonArray(1, 0, 0); }
        return (string)f.Run("rebar.addBar", a)!["id"]!;
    }

    [Fact]
    public void A_column_bar_anchored_into_the_footing_and_the_cap_is_not_flagged_and_without_them_it_is()
    {
        var (f, footing, column, cap, low, high) = Pier();
        // One host only, as before: both points lie outside the column.
        var alone = ColumnBar(f, column, low, high, null);
        Assert.Equal(["outside", "outside"], Codes(f, alone));
        Assert.Equal("Point 1 of the bar is outside its host.", (string)Describe(f, alone)["issues"]![0]!["message"]!);
        Assert.Null(Describe(f, alone)["anchored"]);
        // Anchored into the footing and the cap: each point checked against the member it lies in.
        var anchored = ColumnBar(f, column, low, high, Ids(footing, cap));
        Assert.Empty(Codes(f, anchored));
        Assert.Equal([footing, cap], f.Model.Get(anchored)!.Attrs[FreeBarHosts.AnchorsKey]!.AsArray().Select(x => (string)x!));
        // Into the footing only: the point in the cap is outside the column and every member it is anchored into.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = anchored, ["anchorHosts"] = Ids(footing) });
        var issues = Describe(f, anchored)["issues"]!.AsArray();
        Assert.Equal(["outside"], issues.Select(x => (string)x!["code"]!));
        Assert.Equal(1, (int)issues[0]!["point"]!);
        Assert.Equal("Point 2 of the bar is outside its host and the members it is anchored into.", (string)issues[0]!["message"]!);
    }

    [Fact]
    public void The_cover_is_checked_against_the_member_each_point_lies_in()
    {
        var (f, footing, column, cap, low, high) = Pier();
        // 20 mm above the footing's underside: 4 mm of cover there (the footing's face, not the column's).
        var bar = ColumnBar(f, column, low with { Z = -1.18 }, high, Ids(footing, cap));
        var issues = Describe(f, bar)["issues"]!.AsArray();
        Assert.Equal(["cover"], issues.Select(x => (string)x!["code"]!));
        Assert.Equal("At point 1 the bar has 4 mm of cover, under the 50 mm asked.", (string)issues[0]!["message"]!);
        // 30 mm under the cap's top: 14 mm in the cap.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["points"] = Points(low, high with { Z = 4.97 }) });
        Assert.Equal("At point 2 the bar has 14 mm of cover, under the 50 mm asked.", (string)Describe(f, bar)["issues"]![0]!["message"]!);
        // A point in the column keeps the column's rule: 20 mm from its side.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["points"] = Points(low, new Vec3(-0.564, -0.518, 2), high) });
        var mid = Describe(f, bar)["issues"]!.AsArray();
        Assert.Equal(["cover"], mid.Select(x => (string)x!["code"]!));
        Assert.Equal(1, (int)mid[0]!["point"]!);
    }

    [Fact]
    public void The_lengths_embedded_in_each_member_are_reported_and_a_bar_s_own_anchorage_is_compared()
    {
        var (f, footing, column, cap, low, high) = Pier();
        var bar = ColumnBar(f, column, low, high, Ids(footing, cap));
        var anchored = Describe(f, bar)["anchored"]!.AsArray();
        Assert.Equal([footing, cap], anchored.Select(x => (string)x!["host"]!));
        Assert.Equal(1.05, (double)anchored[0]!["length"]!, 4);
        Assert.Equal(0.85, (double)anchored[1]!["length"]!, 4);
        // With a 90° hook at the foot, turned along x (its tail from the rules): the tail lies in the footing as well.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["hooks"] = new JsonObject { ["start"] = new JsonObject { ["angle"] = 90, ["length"] = 0.3, ["toward"] = new JsonArray(1, 0, 0) } } });
        // Along the bend as it is bent: the footing's, the column's 4 m and the cap's are the developed length.
        var hooked = Describe(f, bar);
        var withHook = (double)hooked["anchored"]![0]!["length"]!;
        Assert.True(withHook > 1.05 + 0.2, $"{withHook}");
        Assert.Equal((double)hooked["developedLength"]!, withHook + 4 + 0.85, 3);
        // Its own anchorage of 0.9 m: the cap's 850 mm is short, the footing's enough.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["anchorage"] = 0.9 });
        var issues = Describe(f, bar)["issues"]!.AsArray();
        Assert.Equal(["anchorage"], issues.Select(x => (string)x!["code"]!));
        Assert.Contains("850 mm", (string)issues[0]!["message"]!);
        Assert.Contains("900 mm", (string)issues[0]!["message"]!);
        // None given: none compared.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["anchorage"] = null });
        Assert.Empty(Codes(f, bar));
        Assert.Null(f.Model.Get(bar)!.Attrs[FreeBarHosts.AnchorageKey]);
    }

    [Fact]
    public void The_bar_follows_its_column_not_its_footing_and_moved_with_both_moves_once()
    {
        var (f, footing, column, cap, low, high) = Pier();
        var bar = ColumnBar(f, column, low, high, Ids(footing, cap));
        // The column moved 0.3 m along x: the bar with it, still in the footing and the cap, one undo step.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(column), ["op"] = "move", ["by"] = new JsonArray(0.3, 0) });
        Assert.Equal(low.X + 0.3, P(f, bar, 0).X, 6);
        Assert.Empty(Codes(f, bar));
        // On 1.7 m more: the foot 18 mm from the footing's side, the top out of the cap; checked again.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(column), ["op"] = "move", ["by"] = new JsonArray(1.7, 0) });
        Assert.Equal(["cover", "outside"], Codes(f, bar));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(low.X, P(f, bar, 0).X, 6);
        Assert.Empty(Codes(f, bar));
        // Only the footing moved: the bar stays where it is (a move is the user's), and is flagged as out of it.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(footing), ["op"] = "move", ["by"] = new JsonArray(2, 0) });
        Assert.Equal(low.X, P(f, bar, 0).X, 6);
        Assert.Equal(["outside"], Codes(f, bar));
        Assert.Equal(0, (double)Describe(f, bar)["anchored"]![0]!["length"]!, 6);
        f.Session.Undo();
        Assert.Empty(Codes(f, bar));
        // The whole pier moved, with the bar selected or not: the bar moves once.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(footing, column, cap), ["op"] = "move", ["by"] = new JsonArray(5, 1) });
        Assert.Equal(low.X + 5, P(f, bar, 0).X, 6);
        Assert.Equal(low.Y + 1, P(f, bar, 0).Y, 6);
        Assert.Empty(Codes(f, bar));
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(footing, column, cap, bar), ["op"] = "move", ["by"] = new JsonArray(-5, -1) });
        Assert.Equal(low.X, P(f, bar, 0).X, 6);
        Assert.Empty(Codes(f, bar));
    }

    [Fact]
    public void A_native_beam_s_bar_runs_on_into_the_next_beam()
    {
        var f = F();
        var a = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var b = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 6, ["y1"] = 0, ["x2"] = 9, ["y2"] = 0 })!["id"]!;
        var box = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(a)!)!;
        var (y, z) = ((box.Min.Y + box.Max.Y) / 2, box.Min.Z + 0.05);
        var bar = (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = Points(new Vec3(1, y, z), new Vec3(5, y, z), new Vec3(8, y, z)), ["diameter"] = 0.016, ["host"] = a, ["cover"] = 0.03,
        })!["id"]!;
        Assert.Equal(["outside"], Codes(f, bar));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["anchorHosts"] = Ids(b) });
        Assert.Empty(Codes(f, bar));
        Assert.NotNull(f.Model.Get(bar)!.Attrs[FreeBarHosts.AnchorFramesKey]![b]);
        var into = Describe(f, bar)["anchored"]!.AsArray();
        Assert.Equal(2.0, (double)into[0]!["length"]!, 4);
        // The next beam made shorter (to 7.5): the bar stays, its end now out of it.
        f.Run("structure.updatePath", new JsonObject { ["id"] = b, ["x2"] = 7.5, ["y2"] = 0 });
        Assert.Equal(8, P(f, bar, 2).X, 6);
        Assert.Equal(["outside"], Codes(f, bar));
        Assert.Equal(1.5, (double)Describe(f, bar)["anchored"]![0]!["length"]!, 4);
    }

    [Fact]
    public void Commands_take_and_drop_the_anchors_each_one_undo_step()
    {
        var (f, footing, column, cap, low, high) = Pier();
        var bar = ColumnBar(f, column, low, high, Ids(footing, cap, column, footing));
        // The host itself and the repeats left out.
        Assert.Equal([footing, cap], f.Model.Get(bar)!.Attrs[FreeBarHosts.AnchorsKey]!.AsArray().Select(x => (string)x!));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["anchorHosts"] = null });
        Assert.Null(f.Model.Get(bar)!.Attrs[FreeBarHosts.AnchorsKey]);
        Assert.Null(f.Model.Get(bar)!.Attrs[FreeBarHosts.AnchorFramesKey]);
        Assert.Equal(["outside", "outside"], Codes(f, bar));
        f.Session.Undo();
        Assert.Empty(Codes(f, bar));
        f.Session.Undo();
        Assert.Null(f.Model.Get(bar));
        // Refused: no such element, a type, a bar.
        var other = ColumnBar(f, column, low, high, null);
        Assert.Throws<CommandException>(() => f.Run("rebar.updateBar", new JsonObject { ["id"] = other, ["anchorHosts"] = Ids("nothing") }));
        Assert.Throws<CommandException>(() => f.Run("rebar.updateBar", new JsonObject { ["id"] = other, ["anchorHosts"] = Ids(other) }));
        Assert.Throws<CommandException>(() => f.Run("rebar.updateBar", new JsonObject { ["id"] = other, ["anchorage"] = 9 }));
    }

    [Fact]
    public void A_set_and_its_copy_keep_their_anchors()
    {
        var (f, footing, column, cap, low, high) = Pier();
        var set = ColumnBar(f, column, low, high, Ids(footing, cap), count: 3);
        Assert.Equal(3, (int)Describe(f, set)["count"]!);
        Assert.Empty(Codes(f, set));
        var made = f.Run("element.transform", new JsonObject { ["ids"] = Ids(set), ["op"] = "copy", ["by"] = new JsonArray(0, 0.5) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var copy = f.Model.Get(made.Single())!;
        Assert.Equal([footing, cap], copy.Attrs[FreeBarHosts.AnchorsKey]!.AsArray().Select(x => (string)x!));
        Assert.Empty(Codes(f, copy.Id));
    }

    [Fact]
    public void A_bar_without_anchors_is_as_it_was_and_anchors_are_saved()
    {
        var (f, footing, column, cap, low, high) = Pier();
        var plain = ColumnBar(f, column, low with { Z = 0.1 }, high with { Z = 3.9 }, null);
        var described = Describe(f, plain);
        Assert.Null(described["anchored"]);
        Assert.Empty(described["issues"]!.AsArray());
        Assert.Null(f.Model.Get(plain)!.Attrs[FreeBarHosts.AnchorFramesKey]);
        var anchored = ColumnBar(f, column, low, high, Ids(footing, cap));
        f.Run("rebar.updateBar", new JsonObject { ["id"] = anchored, ["anchorage"] = 0.8 });
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = Lapin.Package.LapinPackage.Read(ms);
        var g = F();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.True(JsonNode.DeepEquals(f.Model.Get(anchored)!.Attrs, g.Model.Get(anchored)!.Attrs));
        Assert.Equal(Describe(f, anchored).ToJsonString(), Describe(g, anchored).ToJsonString());
    }

    [Fact]
    public void IFC_connects_the_bar_to_its_host_and_to_each_member_it_is_anchored_into()
    {
        var (f, footing, column, cap, low, high) = Pier();
        ColumnBar(f, column, low, high, Ids(footing, cap));
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "anchored.ifc");
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Equal(1, Count(text, ",'Host',$,$,"));
        Assert.Equal(2, Count(text, ",'Anchorage',$,$,"));
        Assert.Equal(0, Count(text, "'Formwork'"));
    }

    static int Count(string text, string what)
    {
        var n = 0;
        for (var i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + what.Length, StringComparison.Ordinal)) n++;
        return n;
    }
}
