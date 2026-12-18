using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A leader note's end (forum topic 560, decision PLACEHOLDER-LEADEREND): a filled arrow as before, or an open arrow, a dot,
/// a tick or nothing, set on its text style (Manage → Drafting standards → Text) and over it on the note itself; a note with
/// neither draws exactly the arrow it always drew.
/// </summary>
public class LeaderEndTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static readonly Vec2 Tip = new(1, 1);
    // 1:100: a paper millimetre is 0.1 m on the view; an end is 2.5 mm.
    const double S = 0.25;

    static string Note(Fixture f, string? end = null, string? style = null)
    {
        var a = new JsonObject { ["viewId"] = "plan:" + f.Storey, ["at"] = new JsonArray(3.0, 1.0), ["text"] = "Check on site", ["leader"] = new JsonArray(new JsonArray(Tip.X, Tip.Y)) };
        if (end != null) a["leaderEnd"] = end;
        if (style != null) a["textStyle"] = style;
        return (string)f.Run("drafting.addText", a)!["id"]!;
    }

    static List<Pen> Pens(Fixture f) => [.. Views.Render(f.Session.Reader, Views.Find(f.Model, "plan:" + f.Storey)!).Pens];
    static bool Near(Vec2 a, Vec2 b, double tol = 1e-6) => (a - b).Length < tol;

    /// <summary>What is drawn at the tip: the filled loops there, and the leader's strokes there other than its line.</summary>
    static (List<IReadOnlyList<Vec2>> Fills, List<(Vec2 A, Vec2 B)> Strokes, Vec2 Dir) AtTip(Fixture f)
    {
        var pens = Pens(f);
        var lines = pens.Where(p => p.Layer == "LEADER").SelectMany(p => p.Segments).ToList();
        var line = lines.Single(s => (Near(s.A, Tip) || Near(s.B, Tip)) && (s.B - s.A).Length > 1);
        var dir = (Near(line.A, Tip) ? line.B - line.A : line.A - line.B).Normalized();
        var strokes = lines.Where(s => s != line && (s.A - Tip).Length < 2 * S && (s.B - Tip).Length < 2 * S).ToList();
        var fills = pens.Where(p => p.Fill != null).SelectMany(p => p.Loops).Where(l => l.All(q => (q - Tip).Length < 2 * S)).ToList();
        return (fills, strokes, dir);
    }

    static void SetStyleEnd(Fixture f, string? end) =>
        f.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["id"] = Standards.Standard, ["leaderEnd"] = end } });

    [Fact]
    public void A_note_with_no_end_said_draws_the_filled_arrow_it_always_drew()
    {
        var f = F();
        Note(f);
        var (fills, strokes, d) = AtTip(f);
        Assert.Empty(strokes);
        var arrow = Assert.Single(fills);
        // The triangle of decision 620, point for point: 2.5 mm long, 1.6 mm across.
        var side = new Vec2(-d.Y, d.X);
        Assert.Equal(3, arrow.Count);
        Assert.True(Near(arrow[0], Tip));
        Assert.True(Near(arrow[1], Tip + d * S + side * 0.08));
        Assert.True(Near(arrow[2], Tip + d * S - side * 0.08));
        // An explicit "arrow" draws the same.
        var before = Pens(f).Select(p => p.ToJson().ToJsonString()).ToList();
        SetStyleEnd(f, "arrow");
        Assert.Equal(before, Pens(f).Select(p => p.ToJson().ToJsonString()).ToList());
    }

    [Fact]
    public void Each_end_is_drawn_as_a_dimension_s_terminator()
    {
        var f = F();
        var id = Note(f, "open");
        var (fills, strokes, d) = AtTip(f);
        // Open: two barbs from the tip back along the leader, nothing filled.
        Assert.Empty(fills);
        Assert.Equal(2, strokes.Count);
        Assert.All(strokes, s => Assert.True(Near(s.A, Tip)));
        Assert.All(strokes, s => Assert.Equal(S * Math.Sqrt(1 + 0.09), (s.B - s.A).Length, 6));
        Assert.All(strokes, s => Assert.True(Vec2.Dot(s.B - s.A, d) > 0));

        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = "dot" } });
        (fills, strokes, _) = AtTip(f);
        // Dot: a filled disc of 0.625 mm radius round the tip, its ring drawn too.
        var disc = Assert.Single(fills);
        Assert.Equal(12, disc.Count);
        Assert.All(disc, q => Assert.Equal(S / 4, (q - Tip).Length, 6));
        Assert.NotEmpty(strokes);

        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = "tick" } });
        (fills, strokes, d) = AtTip(f);
        // Tick: one stroke 2.5 mm long through the tip, 45° to the leader.
        Assert.Empty(fills);
        var tick = Assert.Single(strokes);
        Assert.True(Near((tick.A + tick.B) * 0.5, Tip));
        Assert.Equal(S, (tick.B - tick.A).Length, 6);
        Assert.Equal(Math.Sqrt(0.5), Math.Abs(Vec2.Dot((tick.B - tick.A).Normalized(), d)), 6);

        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = "none" } });
        (fills, strokes, _) = AtTip(f);
        // None: the leader's line alone.
        Assert.Empty(fills);
        Assert.Empty(strokes);
    }

    [Fact]
    public void The_text_style_sets_the_end_and_a_note_s_own_goes_before_it_each_change_one_undo_step()
    {
        var f = F();
        var id = Note(f);
        SetStyleEnd(f, "dot");
        Assert.Equal("dot", Standards.TextOf(DraftingResources.Book(f.Model), Standards.Standard).LeaderEnd);
        Assert.Equal(12, Assert.Single(AtTip(f).Fills).Count);
        // The note's own: a tick over the style's dot.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = "tick" } });
        Assert.Empty(AtTip(f).Fills);
        Assert.Single(AtTip(f).Strokes);
        // Taken off: the style's again; undone in one step: the tick again.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = null } });
        Assert.Null(f.Model.Get(id)!.Str("leaderEnd"));
        Assert.Equal(12, Assert.Single(AtTip(f).Fills).Count);
        f.Session.Undo();
        Assert.Equal("tick", f.Model.Get(id)!.Str("leaderEnd"));
        // The style's end changed in one step too.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(Standards.TextOf(DraftingResources.Book(f.Model), Standards.Standard).LeaderEnd);
        Assert.Equal(3, Assert.Single(AtTip(f).Fills).Count);
    }

    [Fact]
    public void An_unknown_end_is_refused_on_a_note_and_read_as_the_arrow_from_a_standards_file()
    {
        var f = F();
        var id = Note(f);
        Assert.ThrowsAny<Exception>(() => f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["leaderEnd"] = "star" } }));
        Assert.Throws<CommandException>(() => Note(f, "star"));
        SetStyleEnd(f, "star");
        Assert.Null(Standards.TextOf(DraftingResources.Book(f.Model), Standards.Standard).LeaderEnd);
        Assert.Equal(3, Assert.Single(AtTip(f).Fills).Count);
    }
}
