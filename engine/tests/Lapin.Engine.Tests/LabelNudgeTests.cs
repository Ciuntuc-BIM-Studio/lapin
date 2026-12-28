using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Levelled labels that come to overlap in a rotated plan are nudged apart (forum topic 641, the follow-up decision 4812 left
/// open): only those nobody placed by hand, by small steps away from the overlap, in a stable order (by id), left in place
/// when no free spot lies within a small radius; derived when the drawing is made, never stored, the same on the screen,
/// sheets, the PDF and the plan DXF.
/// </summary>
public class LabelNudgeTests
{
    // ------------------------------------------------------------ the resolver alone

    /// <summary>A label of <paramref name="w"/> × <paramref name="h"/> centred on <paramref name="at"/> in the label frame turned <paramref name="axis"/>°.</summary>
    static ViewMark Label(string id, Vec2 at, double axis, double w = 2, double h = 1, bool byHand = false)
    {
        var turn = axis * Math.PI / 180;
        Vec2 R(Vec2 v) => new(v.X * Math.Cos(turn) - v.Y * Math.Sin(turn), v.X * Math.Sin(turn) + v.Y * Math.Cos(turn));
        ViewMark Make(Vec2 by)
        {
            var c = at + by;
            var box = new[] { new Vec2(-w / 2, -h / 2), new Vec2(w / 2, -h / 2), new Vec2(w / 2, h / 2), new Vec2(-w / 2, h / 2) }.Select(p => c + R(p)).ToArray();
            var mk = new ViewMark(id);
            mk.Text(new PenText(c, id, 2.5, axis), "#000000");
            mk.Polyline(box, true, "PICK", 0);
            mk.Label = new LabelSpot(box, byHand, Make);
            return mk;
        }
        return Make(default);
    }

    static Vec2 At(IEnumerable<ViewMark> marks, string id) => marks.Single(m => m.Owner == id).Texts[0].Text.At;

    /// <summary>The boxes, in the label frame, overlap (by more than a hair).</summary>
    static bool Overlap(ViewMark a, ViewMark b, double axis)
    {
        var turn = -axis * Math.PI / 180;
        (double X0, double Y0, double X1, double Y1) Box(ViewMark m)
        {
            var pts = m.Label!.Box.Select(p => new Vec2(p.X * Math.Cos(turn) - p.Y * Math.Sin(turn), p.X * Math.Sin(turn) + p.Y * Math.Cos(turn))).ToList();
            return (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
        }
        var (p, q) = (Box(a), Box(b));
        return p.X0 < q.X1 - 1e-9 && q.X0 < p.X1 - 1e-9 && p.Y0 < q.Y1 - 1e-9 && q.Y0 < p.Y1 - 1e-9;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(-48.6)]
    public void Two_overlapping_labels_part_the_second_by_id_moving_a_little_and_the_order_given_does_not_matter(double axis)
    {
        var marks = new List<ViewMark> { Label("a", new Vec2(0, 0), axis), Label("b", new Vec2(0.4, 0.2), axis) };
        Assert.True(Overlap(marks[0], marks[1], axis));
        Assert.Equal(1, LabelNudges.Resolve(marks, axis, 0.05));
        Assert.Equal(new Vec2(0, 0), At(marks, "a"));
        var moved = At(marks, "b") - new Vec2(0.4, 0.2);
        Assert.True(moved.Length > 0 && moved.Length <= LabelNudges.Radius(1, 2) + 1e-9, $"{moved.Length}");
        Assert.False(Overlap(marks.Single(m => m.Owner == "a"), marks.Single(m => m.Owner == "b"), axis));
        // Given the other way round, the same result: the order is the ids', not the list's.
        var again = new List<ViewMark> { Label("b", new Vec2(0.4, 0.2), axis), Label("a", new Vec2(0, 0), axis) };
        LabelNudges.Resolve(again, axis, 0.05);
        Assert.Equal(At(marks, "a"), At(again, "a"));
        Assert.Equal(At(marks, "b"), At(again, "b"));
    }

    [Fact]
    public void A_label_placed_by_hand_stays_and_the_other_one_moves()
    {
        var marks = new List<ViewMark> { Label("a", new Vec2(0, 0), 30), Label("b", new Vec2(0.4, 0.2), 30, byHand: true) };
        LabelNudges.Resolve(marks, 30, 0.05);
        Assert.Equal(new Vec2(0.4, 0.2), At(marks, "b"));
        Assert.NotEqual(new Vec2(0, 0), At(marks, "a"));
        Assert.False(Overlap(marks[0], marks[1], 30));
    }

    [Fact]
    public void A_label_with_no_free_spot_near_stays_where_it_is()
    {
        // In the middle of a big label placed by hand: getting out would take metres, far beyond a nudge.
        var marks = new List<ViewMark> { Label("big", new Vec2(0, 0), 30, 20, 20, byHand: true), Label("small", new Vec2(0.1, 0.1), 30) };
        Assert.Equal(0, LabelNudges.Resolve(marks, 30, 0.05));
        Assert.Equal(new Vec2(0.1, 0.1), At(marks, "small"));
    }

    [Fact]
    public void Labels_apart_are_left_alone_and_many_labels_resolve_quickly()
    {
        var apart = new List<ViewMark> { Label("a", new Vec2(0, 0), 30), Label("b", new Vec2(5, 5), 30) };
        Assert.Equal(0, LabelNudges.Resolve(apart, 30, 0.05));
        // 6,400 labels in rows that overlap their neighbours: a grid of cells, never every pair.
        var many = new List<ViewMark>();
        for (var i = 0; i < 80; i++)
            for (var j = 0; j < 80; j++)
                many.Add(Label($"L{i:D3}{j:D3}", new Vec2(i * 3.0 + (j % 2) * 0.3, j * 1.2), 30));
        var sw = Stopwatch.StartNew();
        LabelNudges.Resolve(many, 30, 0.05);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"{sw.ElapsedMilliseconds} ms");
    }

    // ------------------------------------------------------------ in a plan

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string Turned(Fixture f, double angle) =>
        (string)f.Run("view.setOrientation", new JsonObject { ["id"] = "plan:" + f.Storey, ["angle"] = angle })!["id"]!;

    static string Text(Fixture f, string view, string body, double x, double y) =>
        (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = view, ["at"] = new JsonArray(x, y), ["text"] = body })!["id"]!;

    static Vec2 Drawn(Fixture f, string view, string body) =>
        Views.Render(f.Session.Reader, f.Model.Get(view)!).Marks.SelectMany(m => m.Texts).First(t => t.Text.Text == body).Text.At;

    [Fact]
    public void In_a_levelled_plan_overlapping_texts_part_on_screen_and_sheet_and_the_same_after_a_rebuild()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var view = Turned(f, 30);
        var ids = new[] { Text(f, view, "Alpha", 4, 3), Text(f, view, "Bravo", 4.05, 3.02) }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var first = (string)f.Model.Get(ids[0])!.Attrs["text"]!;
        var second = (string)f.Model.Get(ids[1])!.Attrs["text"]!;
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["levelLabels"] = true });
        Assert.True(Views.NudgesLabels(f.Model.Get(view)!));
        var a = Drawn(f, view, first);
        var b = Drawn(f, view, second);
        // Switched off, both as they are: the first by id did not move, the second did, by a little.
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["nudgeLabels"] = false });
        var a0 = Drawn(f, view, first);
        var b0 = Drawn(f, view, second);
        Assert.Equal(a0, a);
        Assert.NotEqual(b0, b);
        Assert.True((b - b0).Length < 1.5, $"{(b - b0).Length}");
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["nudgeLabels"] = true });
        Assert.Equal(b, Drawn(f, view, second));
        // Nothing stored: the model's texts keep their points.
        Assert.Equal(new Vec2(4.05, 3.02), Args.PointOf(f.Model.Get(f.Model.OfClass(IfcClass.Annotation).Single(t => t.Str("text") == "Bravo").Id)!.Attrs["at"]));
        // A rebuild, and an edit elsewhere: the same places.
        f.Wall(20, 20, 24, 20);
        Assert.Equal(a, Drawn(f, view, first));
        Assert.Equal(b, Drawn(f, view, second));
        // The sheet prints them apart too, as the screen shows them.
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans" })!["id"]!;
        var vp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = view, ["x"] = 300, ["y"] = 250 })!["viewportId"]!;
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!).Pens.Where(p => p.Viewport == vp).SelectMany(p => p.Texts).ToList();
        var pa = page.First(t => t.Text == first).At;
        var pb = page.First(t => t.Text == second).At;
        // On paper (mm, 1:100), as far apart as on the screen (m).
        Assert.Equal((b - a).Length * 1000 / 100, (pb - pa).Length, 3);
    }

    [Fact]
    public void A_text_moved_by_hand_stays_put_and_the_other_one_moves_instead()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var view = Turned(f, 30);
        var ids = new[] { Text(f, view, "Alpha", 4, 3), Text(f, view, "Bravo", 4.05, 3.02) }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var first = (string)f.Model.Get(ids[0])!.Attrs["text"]!;
        var second = (string)f.Model.Get(ids[1])!.Attrs["text"]!;
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["levelLabels"] = true });
        // The second by id dragged a centimetre: from now on it is the user's, and stays where it was put.
        var was = Args.PointOf(f.Model.Get(ids[1])!.Attrs["at"]);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(ids[1]), ["op"] = "move", ["by"] = new JsonArray(0.01, 0) });
        Assert.True(f.Model.Get(ids[1])!.Bool(LabelNudges.ByHandKey));
        Assert.False(f.Model.Get(ids[0])!.Bool(LabelNudges.ByHandKey));
        var placed = Args.PointOf(f.Model.Get(ids[1])!.Attrs["at"]);
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["nudgeLabels"] = false });
        var a0 = Drawn(f, view, first);
        var b0 = Drawn(f, view, second);
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["nudgeLabels"] = true });
        Assert.Equal(b0, Drawn(f, view, second));
        Assert.NotEqual(a0, Drawn(f, view, first));
        Assert.True((placed - (was + new Vec2(0.01, 0))).Length < 1e-9);
    }

    [Fact]
    public void A_tag_dragged_is_placed_by_hand_and_tags_on_one_spot_part()
    {
        var f = F();
        var w = f.Wall(0, 0, 8, 0);
        var view = Turned(f, 30);
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["text"] = "T1", ["at"] = new JsonArray(2, -1) })!["id"]!;
        Assert.False(f.Model.Get(tag)!.Bool(LabelNudges.ByHandKey));
        f.Run("drafting.updateTag", new JsonObject { ["id"] = tag, ["at"] = new JsonArray(2.5, -1) });
        Assert.True(f.Model.Get(tag)!.Bool(LabelNudges.ByHandKey));
        // Two tags on one spot: the levelled plan parts them, as it does texts.
        var t2 = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["text"] = "T2", ["at"] = new JsonArray(5, -1) })!["id"]!;
        var t3 = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["text"] = "T3", ["at"] = new JsonArray(5.02, -1) })!["id"]!;
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["levelLabels"] = true });
        var on = (Drawn(f, view, "T2"), Drawn(f, view, "T3"));
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["nudgeLabels"] = false });
        var off = (Drawn(f, view, "T2"), Drawn(f, view, "T3"));
        Assert.NotEqual(off, on);
        Assert.True((on.Item2 - on.Item1).Length > (off.Item2 - off.Item1).Length);
        _ = (t2, t3);
    }

    // ------------------------------------------------------------ letting a label placed by hand move again (decision 4913)

    [Fact]
    public void Let_it_move_clears_placed_by_hand_on_texts_and_tags_in_one_undo_step_and_it_is_nudged_again()
    {
        var f = F();
        var w = f.Wall(0, 0, 8, 0);
        var view = Turned(f, 30);
        var ids = new[] { Text(f, view, "Alpha", 4, 3), Text(f, view, "Bravo", 4.05, 3.02) }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var second = (string)f.Model.Get(ids[1])!.Attrs["text"]!;
        f.Run("view.setOrientation", new JsonObject { ["id"] = view, ["levelLabels"] = true });
        // The second by id moved by hand: it stays where it was put, the first moves instead.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(ids[1]), ["op"] = "move", ["by"] = new JsonArray(0.01, 0) });
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["text"] = "T1", ["at"] = new JsonArray(2, -1) })!["id"]!;
        f.Run("drafting.updateTag", new JsonObject { ["id"] = tag, ["at"] = new JsonArray(2.5, -1) });
        var pinned = Drawn(f, view, second);
        var at = f.Model.Get(ids[1])!.Attrs["at"]!.ToJsonString();
        // A wall in the selection is passed over.
        var r = f.Run("drafting.letLabelsMove", new JsonObject { ["ids"] = new JsonArray(ids[1], tag, w) })!;
        Assert.Equal(2, (int)r["cleared"]!);
        Assert.False(f.Model.Get(ids[1])!.Bool(LabelNudges.ByHandKey));
        Assert.False(f.Model.Get(tag)!.Bool(LabelNudges.ByHandKey));
        // Its point is kept; the drawing parts it from the other as any label, by id again: now it is the one that moves.
        Assert.Equal(at, f.Model.Get(ids[1])!.Attrs["at"]!.ToJsonString());
        Assert.NotEqual(pinned, Drawn(f, view, second));
        // One undo step gives both back.
        f.Session.Undo();
        Assert.True(f.Model.Get(ids[1])!.Bool(LabelNudges.ByHandKey));
        Assert.True(f.Model.Get(tag)!.Bool(LabelNudges.ByHandKey));
        Assert.Equal(pinned, Drawn(f, view, second));
    }

    [Fact]
    public void Let_it_move_on_labels_none_of_which_was_placed_by_hand_changes_nothing_and_on_no_label_says_so()
    {
        var f = F();
        var w = f.Wall(0, 0, 8, 0);
        var view = Turned(f, 30);
        var t = Text(f, view, "Alpha", 4, 3);
        Assert.Equal(0, (int)f.Run("drafting.letLabelsMove", new JsonObject { ["ids"] = new JsonArray(t) })!["cleared"]!);
        Assert.Throws<CommandException>(() => f.Run("drafting.letLabelsMove", new JsonObject { ["ids"] = new JsonArray(w) }));
    }
}
