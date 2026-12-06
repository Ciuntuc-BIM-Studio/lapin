using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Annotations on views: section marks and levels (core), grid axes,
/// associative dimensions and texts (drafting). The dimension cases are the
/// old Lapin's associative-dims.test.ts, on real walls.
/// </summary>
public class AnnotationTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonObject Draw(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static List<JsonObject> Pens(JsonObject d, string layer) => d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string)p["layer"]! == layer).ToList();
    static List<string> Texts(JsonObject d) => Pens(d, "TEXT").SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();
    static JsonObject? Mark(JsonObject d, string id) => d["marks"]!.AsArray().OfType<JsonObject>().FirstOrDefault(m => (string)m["id"]! == id);

    // ------------------------------------------------------------ section marks and levels

    [Fact]
    public void A_plan_shows_every_section_s_line_with_its_arrows_and_name()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var s = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2), ["name"] = "A-A" })!["id"]!;
        var plan = Draw(f, "plan:" + f.Storey);
        Assert.Equal(2, Texts(plan).Count(t => t == "A-A"));
        var section = Pens(plan, "SECTION");
        Assert.Contains(section, p => p["dash"] != null);                              // the chain line
        Assert.Contains(section, p => (double)p["width"]! == Lapin.Drawing.Views.Pens.Default.Cut);         // the heavy ends
        Assert.NotNull(Mark(plan, s));                                                 // a click on it selects the section
    }

    [Fact]
    public void A_section_shows_the_levels_with_their_names_and_elevations()
    {
        var f = F();
        f.Run("storey.create", []);
        f.Wall(0, 0, 6, 0);
        var s = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2) })!["id"]!;
        var texts = Texts(Draw(f, s));
        Assert.Contains("Ground floor +0.00", texts);
        Assert.Contains("Level 1 +3.00", texts);
    }

    [Fact]
    public void A_section_s_drawing_says_where_it_lies_in_the_model_so_the_3D_can_lay_it_on_its_plane()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        // Drawn north from (3, −2): it looks west (left of its line), its x runs north from the start.
        var s = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2), ["depth"] = 4 })!["id"]!;
        var d = Draw(f, s);
        double[] V(string k) => d["frame"]![k]!.AsArray().Select(x => (double)x!).ToArray();
        Assert.Equal(new double[] { 3, -2, 0 }, V("origin"));
        Assert.Equal(new double[] { 0, 1, 0 }, V("right"));
        Assert.Equal(new double[] { 0, 0, 1 }, V("up"));
        Assert.Equal(new double[] { -1, 0, 0 }, V("dir"));
        Assert.Equal(4, (double)d["depth"]!);
        // The wall's cut lies 2 m along the line (y = 0 in the model), up from the floor.
        var xs = Pens(d, "CUT").Where(p => p["segments"] != null)
            .SelectMany(p => p["segments"]!.AsArray().Select((v, i) => (v: (double)v!, i)).Where(x => x.i % 2 == 0).Select(x => x.v)).ToList();
        Assert.NotEmpty(xs);
        Assert.InRange(xs.Min(), 1.6, 2.0);
        Assert.InRange(xs.Max(), 2.0, 2.4);
        // Unlimited: no depth.
        var deep = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2) })!["id"]!;
        Assert.Null(Draw(f, deep)["depth"]);
    }

    // ------------------------------------------------------------ grids

    [Fact]
    public void Axes_count_on_in_their_direction_letters_for_the_other_and_draw_in_the_axis_style()
    {
        Assert.Equal(["2", "10", "B", "AA", "A2", "b"], new[] { "1", "9", "A", "Z", "A1", "a" }.Select(Grids.Next));
        var f = F();
        string Tag(double x1, double y1, double x2, double y2) => (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 })!["tag"]!;
        Assert.Equal("1", Tag(0, -1, 0, 6));
        Assert.Equal("2", Tag(5, -1, 5, 6));
        Assert.Equal("A", Tag(-1, 0, 6, 0));
        Assert.Equal("B", Tag(-1, 4, 6, 4));
        Assert.Throws<CommandException>(() => f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = 0, ["x2"] = 1, ["y2"] = 0, ["tag"] = "A" }));
        var plan = Draw(f, "plan:" + f.Storey);
        // Bubbles at both ends (Standard: both), the tag in each.
        Assert.Equal(2, Texts(plan).Count(t => t == "1"));
        Assert.All(Pens(plan, "GRID").Where(p => p["dash"] != null), p => Assert.Equal(new[] { 4, 1, 0.3, 1 }, p["dash"]!.AsArray().Select(x => (double)x!)));
        // A section across the 1–2 axes sees them, one bubble on top each.
        var s = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, 2), ["end"] = new JsonArray(6, 2) })!["id"]!;
        f.Wall(0, 5, 6, 5);
        var texts = Texts(Draw(f, s));
        Assert.Contains("1", texts);
        Assert.Contains("2", texts);
        Assert.DoesNotContain("A", texts);
        // The project's default axis type changes how they look: square bubbles.
        f.Run("standards.set", new JsonObject { ["kind"] = "axis", ["entry"] = new JsonObject { ["id"] = "standard", ["bubble"] = "square", ["ends"] = "start" } });
        Assert.Equal(1, Texts(Draw(f, "plan:" + f.Storey)).Count(t => t == "1"));
        var grid = f.Model.OfClass(IfcClass.Grid).Single().Id;
        f.Run("drafting.removeAxis", new JsonObject { ["gridId"] = grid, ["tag"] = "B" });
        Assert.Equal(3, Grids.Axes(f.Model.Get(grid)!).Count);
    }

    // ------------------------------------------------------------ associative dimensions (associative-dims.test.ts)

    /// <summary>Walls 1 (x 0..0.3) and 2 (x 5..5.3), 4 m long north, centred on their axes; a dimension from wall 1's inner face to wall 2's.</summary>
    static (Fixture F, string W1, string W2, string Dim) Placed()
    {
        var f = F();
        var type = f.Type("Block 30", ("Concrete", 0.3, true));
        var w1 = f.Wall(0.15, 0, 0.15, 4, type);
        var w2 = f.Wall(5.15, 0, 5.15, 4, type);
        var r = f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = "plan:" + f.Storey, ["a"] = new JsonArray(0.3, 2), ["b"] = new JsonArray(5, 2), ["at"] = new JsonArray(2.5, 5),
        })!;
        Assert.Equal([true, true], r["associated"]!.AsArray().Select(x => (bool)x!));
        return (f, w1, w2, (string)r["id"]!);
    }

    static (Vec2 A, Vec2 B, bool Orphan) Ends(Fixture f, string dim)
    {
        var drawing = Views.Generate(f.Session.Reader, Views.Find(f.Model, "plan:" + f.Storey)!).Drawing!;
        return Dimensions.Ends(f.Model, "plan", f.Model.Get(dim)!, drawing);
    }

    static void Near(Vec2 p, double x, double y) => Assert.True((p - new Vec2(x, y)).Length < 1e-6, $"({p.X}, {p.Y}) ≉ ({x}, {y})");

    [Fact]
    public void A_dimension_measures_between_the_faces_and_reads_its_length()
    {
        var (f, _, _, dim) = Placed();
        var (a, b, orphan) = Ends(f, dim);
        Near(a, 0.3, 2); Near(b, 5, 2);
        Assert.False(orphan);
        Assert.Contains("4700", Texts(Draw(f, "plan:" + f.Storey)));
    }

    [Fact]
    public void A_wall_moved_takes_its_end_along()
    {
        var (f, _, w2, dim) = Placed();
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w2, ["x1"] = 6.15, ["y1"] = 0, ["x2"] = 6.15, ["y2"] = 4 });
        var (a, b, orphan) = Ends(f, dim);
        Near(a, 0.3, 2); Near(b, 6, 2);
        Assert.False(orphan);
    }

    [Fact]
    public void A_wall_made_thicker_keeps_the_end_on_its_face()
    {
        var (f, _, w2, dim) = Placed();
        var thick = f.Type("Block 40", ("Concrete", 0.4, true));
        f.Run("architecture.setWallType", new JsonObject { ["id"] = w2, ["typeId"] = thick });
        var (_, b, _) = Ends(f, dim);
        Near(b, 4.95, 2);
    }

    [Fact]
    public void A_wall_gone_leaves_the_end_where_it_was_and_the_dimension_an_orphan_drawn_red()
    {
        var (f, _, w2, dim) = Placed();
        f.Run("element.delete", new JsonObject { ["id"] = w2 });
        var (_, b, orphan) = Ends(f, dim);
        Near(b, 5, 2);
        Assert.True(orphan);
        Assert.Contains(Pens(Draw(f, "plan:" + f.Storey), "DIMENSION"), p => (string)p["stroke"]! == "#c0392b");
    }

    [Fact]
    public void The_standard_dimension_style_follows_the_project_units_and_a_style_with_its_own_unit_keeps_it()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(1, 0), ["at"] = new JsonArray(0, 1) });
        // In the project's units, with the unit's usual decimals.
        Assert.Contains("1000", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["units"] = "cm" });
        Assert.Contains("100.0", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["units"] = "m" });
        Assert.Contains("1.00", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        Assert.Contains("3'-3 3/8\"", Texts(Draw(f, view)));
        // Decimals given on the style are kept; a unit of its own does not follow the project.
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["unit"] = "m", ["precision"] = 3 } });
        Assert.Contains("1.000", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["units"] = "mm" });
        Assert.Contains("1.000", Texts(Draw(f, view)));
        // Back to the project's units, decimals as the unit usually has them.
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["unit"] = "project", ["precision"] = -1 } });
        Assert.Contains("1000", Texts(Draw(f, view)));
        Assert.Equal("project", Lapin.Drawing.Standards.Read(Lapin.Drawing.Standards.ToJson(Lapin.Drawing.Standards.Read(null))).DimStyles.Single().Unit);
    }

    [Fact]
    public void Trailing_zeros_are_written_unless_the_project_or_the_style_suppresses_them()
    {
        // Forum #81: 2.500 with 3 decimals is 2.5 when suppressed, 2.500 when not; a whole 3.000 is 3.
        Assert.Equal("2.500", Lapin.Drawing.Standards.FormatDimension(2.5, "m", 3));
        Assert.Equal("2.5", Lapin.Drawing.Standards.FormatDimension(2.5, "m", 3, true));
        Assert.Equal("3", Lapin.Drawing.Standards.FormatDimension(3, "m", 3, true));
        Assert.Equal("2500", Lapin.Drawing.Standards.FormatDimension(2.5, "mm", 0, true));
        Assert.Equal("0", Lapin.Drawing.Standards.FormatDimension(-0.0001, "m", 2, true));
        Assert.Equal("12'-3 1/2\"", Lapin.Drawing.Standards.FormatDimension(147.5 * 0.0254, "ft-in", 2, true));

        var f = F();
        var view = "plan:" + f.Storey;
        f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(2.5, 0), ["at"] = new JsonArray(0, 1) });
        f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 3), ["b"] = new JsonArray(3, 3), ["at"] = new JsonArray(0, 4) });
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["unit"] = "m", ["precision"] = 3 } });
        // Off by default: today's output.
        Assert.Contains("2.500", Texts(Draw(f, view)));
        Assert.Contains("3.000", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["suppressZeros"] = true });
        Assert.Contains("2.5", Texts(Draw(f, view)));
        Assert.Contains("3", Texts(Draw(f, view)));
        Assert.DoesNotContain("2.500", Texts(Draw(f, view)));
        // A style that keeps them goes before the project.
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["zeros"] = "keep" } });
        Assert.Contains("2.500", Texts(Draw(f, view)));
        f.Run("standards.options", new JsonObject { ["suppressZeros"] = false });
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["zeros"] = "suppress" } });
        Assert.Contains("2.5", Texts(Draw(f, view)));
        f.Session.Undo();
        Assert.Contains("2.500", Texts(Draw(f, view)));
        // An unknown value reads as the project's.
        Assert.Equal("project", Lapin.Drawing.Standards.Read(new JsonObject { ["dimStyles"] = new JsonArray(new JsonObject { ["id"] = "standard", ["zeros"] = "maybe" }) }).DimStyles.Single().Zeros);
    }

    [Fact]
    public void Equal_lengths_round_alike_half_up_whatever_their_floating_point_noise()
    {
        // Issue #180: the exterior dimensions of a symmetrical building, all 0.285 at three decimals, split into 0.28 and
        // 0.29 at two: 0.285 is 0.28499999999999998 in binary, and a length measured between two coordinates carries noise
        // either way. Every length is rounded half up on its shown value, its noise well below the last digit dropped first.
        foreach (var len in new[] { 0.285, 10.285 - 10.0, 3.0 - 2.715, 0.285 - 1e-9, 0.285 + 1e-9, 0.28499999, 0.28500001 })
        {
            Assert.Equal("0.285", Lapin.Drawing.Standards.FormatDimension(len, "m", 3));
            Assert.Equal("0.29", Lapin.Drawing.Standards.FormatDimension(len, "m", 2));
            Assert.Equal("28.5", Lapin.Drawing.Standards.FormatDimension(len, "cm", 1));
            Assert.Equal("285", Lapin.Drawing.Standards.FormatDimension(len, "mm", 0));
        }
        // Half up in every unit, not to the even digit; a length truly below the half still rounds down.
        Assert.Equal("2.13", Lapin.Drawing.Standards.FormatDimension(2.125, "m", 2));
        Assert.Equal("1.01", Lapin.Drawing.Standards.FormatDimension(1.005, "m", 2));
        Assert.Equal("13", Lapin.Drawing.Standards.FormatDimension(0.0125, "mm", 0));
        Assert.Equal("0.28", Lapin.Drawing.Standards.FormatDimension(0.28499, "m", 2));
        Assert.Equal("0.00", Lapin.Drawing.Standards.FormatDimension(-0.0001, "m", 2));
        Assert.Equal("1/8\"", Lapin.Drawing.Standards.FormatImperial(0.0254 / 32 * 3, false, 2)); // 3/32" to 1/16": up, not to the even 1/16
        Assert.Equal("+0.29", Lapin.Drawing.Standards.FormatLevel(0.285, 2, false));
        Assert.Equal("−0.29", Lapin.Drawing.Standards.FormatLevel(-0.285, 2, false));
        Assert.Equal("0.3°", DimensionKinds.FormatAngle(0.25));
        Assert.Equal("0.29°", DimensionKinds.FormatAngle(0.285, 2));

        // Drawn: the same lengths, one measured left to right from 10 m, one right to left towards −3 m, write alike.
        var f = F();
        var view = "plan:" + f.Storey;
        f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(10.0, 0), ["b"] = new JsonArray(10.285, 0), ["at"] = new JsonArray(10, 1) });
        f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(-2.715, 3), ["b"] = new JsonArray(-3.0, 3), ["at"] = new JsonArray(-3, 4) });
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = "standard", ["unit"] = "m", ["precision"] = 2 } });
        var texts = Texts(Draw(f, view));
        Assert.Equal(2, texts.Count(t => t == "0.29"));
        Assert.DoesNotContain("0.28", texts);
    }

    [Fact]
    public void Levels_take_the_project_s_decimals_and_trailing_zeros()
    {
        // Follow-up to forum #81: 2 decimals kept +3.00, suppressed +3; 3 decimals +3.150, suppressed +3.15; a true minus below ±0.
        Assert.Equal("+3.00", Lapin.Drawing.Standards.FormatLevel(3, 2, false));
        Assert.Equal("+3", Lapin.Drawing.Standards.FormatLevel(3, 2, true));
        Assert.Equal("+3.150", Lapin.Drawing.Standards.FormatLevel(3.15, 3, false));
        Assert.Equal("+3.15", Lapin.Drawing.Standards.FormatLevel(3.15, 3, true));
        Assert.Equal("\u22120.150", Lapin.Drawing.Standards.FormatLevel(-0.15, 3, false));
        Assert.Equal("\u22120.15", Lapin.Drawing.Standards.FormatLevel(-0.15, 3, true));
        Assert.Equal("\u22123", Lapin.Drawing.Standards.FormatLevel(-3, 2, true));
        Assert.Equal("±0.000", Lapin.Drawing.Standards.FormatLevel(0.0001, 3, false));
        Assert.Equal("±0", Lapin.Drawing.Standards.FormatLevel(0, 2, true));
        Assert.Equal("+0.00", Lapin.Drawing.Standards.FormatLevel(0, 2, false, plusAtZero: true));
        Assert.Equal("+4", Lapin.Drawing.Standards.FormatLevel(3.6, 0, false));
        Assert.Equal("+3.1500", Lapin.Drawing.Standards.FormatLevel(3.15, 4, false));
        // The default: two decimals, as before (the old formatter's output).
        Assert.Equal("+3.06", Lapin.Drawing.Standards.FormatLevel(3.06, Lapin.Drawing.StyleBook.Default));
        Assert.Equal("±0.00", Symbols.Level(0));
        Assert.Equal(2, Lapin.Drawing.StyleBook.Default.LevelDecimals);
        Assert.Equal("project", Lapin.Drawing.StyleBook.Default.LevelZeros);

        var f = F();
        f.Run("storey.create", []);
        f.Wall(0, 0, 6, 0);
        var s = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2) })!["id"]!;
        var plan = "plan:" + f.Storey;
        var level = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "level", ["a"] = new JsonArray(1, 1), ["at"] = new JsonArray(3, 1), ["z"] = -0.15 })!["id"]!;
        Assert.Contains("Level 1 +3.00", Texts(Draw(f, s)));
        Assert.Contains("\u22120.15", Texts(Draw(f, plan)));
        // The project's trailing zeros drop the levels' too, unless the levels keep theirs.
        f.Run("standards.options", new JsonObject { ["suppressZeros"] = true });
        Assert.Contains("Level 1 +3", Texts(Draw(f, s)));
        Assert.Contains("Ground floor +0", Texts(Draw(f, s)));
        f.Run("standards.options", new JsonObject { ["levelZeros"] = "keep" });
        Assert.Contains("Level 1 +3.00", Texts(Draw(f, s)));
        f.Run("standards.options", new JsonObject { ["levelDecimals"] = 3 });
        Assert.Contains("Level 1 +3.000", Texts(Draw(f, s)));
        Assert.Contains("\u22120.150", Texts(Draw(f, plan)));
        f.Run("standards.options", new JsonObject { ["levelZeros"] = "suppress", ["suppressZeros"] = false });
        Assert.Contains("Level 1 +3", Texts(Draw(f, s)));
        Assert.Contains("\u22120.15", Texts(Draw(f, plan)));
        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["levelDecimals"] = 5 }));
        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["levelZeros"] = "maybe" }));
        f.Session.Undo();
        Assert.Contains("Level 1 +3.000", Texts(Draw(f, s)));

        // A level dimension's own decimals and zeros go before the project's.
        var own = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "level", ["a"] = new JsonArray(1, 3), ["at"] = new JsonArray(3, 3), ["z"] = 2.5, ["decimals"] = 1, ["zeros"] = "keep" })!["id"]!;
        Assert.Contains("+2.5", Texts(Draw(f, plan)));
        Assert.Throws<CommandException>(() => f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["dimKind"] = "level", ["a"] = new JsonArray(1, 3), ["decimals"] = 7 }));
        Assert.NotEqual(level, own);

        // The standards file carries them.
        var text = (string)f.Session.Query("standards.export", new JsonObject())!["text"]!;
        var g = F();
        g.Run("standards.importFrom", new JsonObject { ["text"] = text, ["options"] = true });
        var book = DraftingResources.Book(g.Model);
        Assert.Equal(3, book.LevelDecimals);
        Assert.Equal("keep", book.LevelZeros);
        // Unreadable values read as the defaults.
        var odd = Lapin.Drawing.Standards.Read(new JsonObject { ["levelDecimals"] = 9, ["levelZeros"] = "maybe" });
        Assert.Equal((2, "project"), (odd.LevelDecimals, odd.LevelZeros));
    }

    [Fact]
    public void Ends_on_no_element_are_left_as_drawn_and_a_dimension_moves_its_line()
    {
        var f = F();
        var r = f.Run("drafting.addDimension", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(1, 0), ["at"] = new JsonArray(0, 1) })!;
        Assert.Equal([false, false], r["associated"]!.AsArray().Select(x => (bool)x!));
        var id = (string)r["id"]!;
        f.Run("drafting.moveDimension", new JsonObject { ["id"] = id, ["at"] = new JsonArray(0, -2) });
        var segs = Mark(Draw(f, "plan:" + f.Storey), id)!["segments"]!.AsArray().Select(x => (double)x!).ToList();
        Assert.Contains(-2.0, segs);
        Assert.Contains("1000", Texts(Draw(f, "plan:" + f.Storey)));
        // Only on its own view: the level's first plan view takes what its default plan had (decision 386), a second one nothing.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.NotNull(Mark(Draw(f, plan), id));
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        Assert.Null(Mark(Draw(f, other), id));
    }

    [Fact]
    public void A_text_is_written_in_its_style_on_its_view()
    {
        var f = F();
        f.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["id"] = "title", ["name"] = "Title", ["height"] = 5, ["bold"] = true } });
        var id = (string)f.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["at"] = new JsonArray(1, 1), ["text"] = "Living room", ["textStyle"] = "title" })!["id"]!;
        var t = Pens(Draw(f, "plan:" + f.Storey), "TEXT").SelectMany(p => p["texts"]!.AsArray()).OfType<JsonObject>().Single(x => (string)x["text"]! == "Living room");
        Assert.Equal((5.0, true), ((double)t["height"]!, (bool)t["bold"]!));
        Assert.NotNull(Mark(Draw(f, "plan:" + f.Storey), id));
        Assert.Throws<CommandException>(() => f.Run("drafting.addText", new JsonObject { ["viewId"] = "plan:" + f.Storey, ["at"] = new JsonArray(0, 0), ["text"] = " " }));
    }

    // ------------------------------------------------------------ the old Lapin's update: turns, grids, centre lines, driving, strings

    [Fact]
    public void A_wall_turned_keeps_its_end_on_the_same_face()
    {
        var (f, _, w2, dim) = Placed();
        // Turned 180° about its middle: its inner face (x 5) is the same face, now on the other side of its axis.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w2), ["op"] = "rotate", ["center"] = new JsonArray(5.15, 2), ["angle"] = 180 });
        var (_, b, orphan) = Ends(f, dim);
        Assert.False(orphan);
        Near(b, 5.3, 2);
    }

    [Fact]
    public void Ends_hold_on_grid_axes_and_on_wall_centre_lines()
    {
        var f = F();
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" });
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 6, ["y1"] = -1, ["x2"] = 6, ["y2"] = 10, ["tag"] = "2" })!["gridId"]!;
        var w = f.Wall(3, 0, 3, 4);
        var view = "plan:" + f.Storey;
        var r = f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 5), ["b"] = new JsonArray(6, 5), ["at"] = new JsonArray(3, 6) })!;
        Assert.Equal([true, true], r["associated"]!.AsArray().Select(x => (bool)x!));
        var d1 = (string)r["id"]!;
        Assert.Equal("grid", Dimensions.Stations(f.Model.Get(d1)!)[0].Ref!.Kind);
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "2", ["x1"] = 7, ["x2"] = 7 });
        Near(Ends(f, d1).B, 7, 5);
        // On the wall's centre line (well inside its thickness).
        var d2 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 1), ["b"] = new JsonArray(3, 1), ["at"] = new JsonArray(1.5, -2) })!["id"]!;
        Assert.Equal("axis", Dimensions.Stations(f.Model.Get(d2)!)[1].Ref!.Kind);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w), ["op"] = "move", ["by"] = new JsonArray(0.5, 0) });
        Near(Ends(f, d2).B, 3.5, 1);
    }

    [Fact]
    public void An_end_holds_on_the_axis_it_lies_on_not_on_a_closer_listed_one_within_reach()
    {
        // In-app report #240: two axes 0.04 m apart (closer than the 0.1 m a 1:100 plan reaches); the padlock of axis 3's
        // temporary dimension to axis 2 made a dimension held on axis 1, the first axis within reach, so it read 0.04 m more.
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["gridId"] = g, ["x1"] = 0.04, ["y1"] = -1, ["x2"] = 0.04, ["y2"] = 10, ["tag"] = "2" });
        f.Run("drafting.addAxis", new JsonObject { ["gridId"] = g, ["x1"] = 3.79, ["y1"] = -1, ["x2"] = 3.79, ["y2"] = 10, ["tag"] = "3" });
        Assert.Single(f.Model.OfClass(IfcClass.Grid));
        var view = "plan:" + f.Storey;
        var d = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0.04, 5), ["b"] = new JsonArray(3.79, 5), ["at"] = new JsonArray(2, 6) })!["id"]!;
        var st = Dimensions.Stations(f.Model.Get(d)!);
        Assert.Equal(["2", "3"], st.Select(s => s.Ref!.Tag!));
        Near(Ends(f, d).A, 0.04, 5);
        // Axis 1 moved away: the dimension stays on axis 2.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["x1"] = -1, ["x2"] = -1 });
        Near(Ends(f, d).A, 0.04, 5);
        // The other way round, a point on axis 1 holds on axis 1 although axis 2 is listed after it.
        var e = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(-1, 7), ["b"] = new JsonArray(0.04, 7), ["at"] = new JsonArray(0, 8) })!["id"]!;
        Assert.Equal(["1", "2"], Dimensions.Stations(f.Model.Get(e)!).Select(s => s.Ref!.Tag!));
        // A wall's face 0.04 m from axis 3 (a 0.2 m wall, its centre line at 3.93): a point on the axis holds on the axis,
        // one on the face on the face, one on the centre line on the centre line, whichever the plan lists first.
        f.Wall(3.93, 0, 3.93, 4);
        var w = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["pts"] = new JsonArray(new JsonArray(3.79, 2), new JsonArray(3.83, 2), new JsonArray(3.93, 2)), ["at"] = new JsonArray(3.8, 3) })!["id"]!;
        Assert.Equal(["grid", "edge", "axis"], Dimensions.Stations(f.Model.Get(w)!).Select(s => s.Ref!.Kind));
    }

    [Fact]
    public void An_end_dragged_along_a_grid_axis_or_a_wall_s_centre_line_leaves_the_dimension_where_it_was()
    {
        // Report #126: the dimension rotated when a grid line's end was dragged, because its point was held a distance from the axis's start.
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 6, ["y1"] = -1, ["x2"] = 6, ["y2"] = 10, ["tag"] = "2" });
        var w = f.Wall(3, 0, 3, 4);
        var view = "plan:" + f.Storey;
        var d1 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 5), ["b"] = new JsonArray(6, 5), ["at"] = new JsonArray(3, 6) })!["id"]!;
        var d2 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(3, 1), ["b"] = new JsonArray(6, 1), ["at"] = new JsonArray(4, -2) })!["id"]!;
        Assert.Equal("axis", Dimensions.Stations(f.Model.Get(d2)!)[0].Ref!.Kind);
        // The axis's start dragged along it, then its end.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["y1"] = -4 });
        Near(Ends(f, d1).A, 0, 5);
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["y2"] = 14 });
        Near(Ends(f, d1).A, 0, 5);
        // The wall made longer at its start.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w, ["x1"] = 3, ["y1"] = -2 });
        Near(Ends(f, d2).A, 3, 1);
        // A dimension on the wall's face likewise.
        var d3 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(3.1, 3), ["b"] = new JsonArray(6, 3), ["at"] = new JsonArray(4, 7) })!["id"]!;
        var before = Ends(f, d3).A;
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w, ["y1"] = -3 });
        Near(Ends(f, d3).A, before.X, before.Y);
        // The line moved across still takes the point with it, at the same place along.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["x1"] = 1, ["x2"] = 1 });
        Near(Ends(f, d1).A, 1, 5);
    }

    [Fact]
    public void A_driving_dimension_moves_its_element_and_a_string_pushes_what_follows()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        var w1 = f.Wall(0, 0, 0, 4);
        var w2 = f.Wall(3, 0, 3, 4);
        var w3 = f.Wall(7, 0, 7, 4);
        var d1 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(0, 2), ["b"] = new JsonArray(3, 2), ["at"] = new JsonArray(1.5, 6) })!["id"]!;
        // Going on as a string: the same dimension, one more point.
        var d2 = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(3, 2), ["b"] = new JsonArray(7, 2), ["at"] = new JsonArray(5, 6), ["after"] = d1 })!["id"]!;
        Assert.Equal(d1, d2);
        Assert.Equal(3, Dimensions.Stations(f.Model.Get(d1)!).Count);
        f.Run("drafting.setDimensionValue", new JsonObject { ["id"] = d1, ["value"] = 4, ["segment"] = 0 });
        var q = f.Session.Query("drafting.dimension", new JsonObject { ["id"] = d1 })!;
        Assert.Equal([4.0, 4.0], q["values"]!.AsArray().Select(x => Math.Round((double)x!, 6)));
        Assert.Equal(4, (double)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = d1, ["segment"] = 1 })!["value"]!, 6);
        Assert.Equal(8, f.Model.Get(w3)!.Attrs["start"]![0]!.GetValue<double>(), 6);
        Assert.Equal(0, f.Model.Get(w1)!.Attrs["start"]![0]!.GetValue<double>(), 6);
        // One undo puts both back.
        f.Session.Undo();
        Assert.Equal(3, f.Model.Get(w2)!.Attrs["start"]![0]!.GetValue<double>(), 6);
        Assert.Equal(7, f.Model.Get(w3)!.Attrs["start"]![0]!.GetValue<double>(), 6);
    }

    [Fact]
    public void Orphans_are_listed_and_freed_and_a_linear_dimension_measures_along_its_direction()
    {
        var (f, _, w2, dim) = Placed();
        var view = "plan:" + f.Storey;
        f.Run("element.delete", new JsonObject { ["id"] = w2 });
        Assert.Equal([dim], f.Session.Query("drafting.orphans", new JsonObject { ["viewId"] = view })!.AsArray().Select(x => (string)x!));
        f.Run("drafting.freeDimensions", new JsonObject { ["viewId"] = view });
        Assert.Empty(f.Session.Query("drafting.orphans", new JsonObject { ["viewId"] = view })!.AsArray());
        Assert.Null(Dimensions.Stations(f.Model.Get(dim)!)[1].Ref);
        var lin = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = view, ["a"] = new JsonArray(20, 20), ["b"] = new JsonArray(23, 24), ["at"] = new JsonArray(21, 27), ["dir"] = new JsonArray(1, 0) })!["id"]!;
        Assert.Equal(3, (double)f.Session.Query("drafting.dimension", new JsonObject { ["id"] = lin })!["value"]!, 9);
    }

    [Fact]
    public void One_grid_axis_is_selected_and_deleted_alone_and_its_bubbles_set_per_axis()
    {
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 5, ["y1"] = 0, ["x2"] = 5, ["y2"] = 10, ["tag"] = "2" });
        var marks = Draw(f, "plan:" + f.Storey)["marks"]!.AsArray().Select(m => (string)m!["id"]!).ToList();
        Assert.Contains($"{g}#1", marks);
        Assert.Contains($"{g}#2", marks);
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["ends"] = "none" });
        Assert.Equal("none", Grids.Axes(f.Model.Get(g)!)[0].Ends);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray($"{g}#2") });
        Assert.Equal(["1"], Grids.Axes(f.Model.Get(g)!).Select(a => a.Tag));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray($"{g}#1") });
        Assert.Null(f.Model.Get(g));
    }

    [Fact]
    public void A_grid_axis_moves_copies_rotates_mirrors_and_scales_on_its_own_and_with_other_elements()
    {
        // Report #28: Move and Copy left a selected axis where it was.
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 5, ["y1"] = 0, ["x2"] = 5, ["y2"] = 10, ["tag"] = "2" });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = -1, ["y1"] = 0, ["x2"] = 9, ["y2"] = 0, ["tag"] = "A" });
        Dictionary<string, Axis> Axes() => Grids.Axes(f.Model.Get(g)!).ToDictionary(a => a.Tag);

        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray($"{g}#2"), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(6, Axes()["2"].A.X, 9);
        Assert.Equal(0, Axes()["1"].A.X, 9);

        // A copy is the grid's next axis of its family: after 1, 2 comes 3; after A, B.
        var made = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray($"{g}#2", $"{g}#A"), ["op"] = "copy", ["by"] = new JsonArray(0, 4) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal([$"{g}#3", $"{g}#B"], made);
        Assert.Equal(4, Axes()["3"].A.Y, 9);
        Assert.Equal(6, Axes()["3"].A.X, 9);
        Assert.Equal(4, Axes()["B"].A.Y, 9);
        Assert.Contains($"{g}#3", Draw(f, "plan:" + f.Storey)["marks"]!.AsArray().Select(m => (string)m!["id"]!));

        // With a wall in the selection, both go.
        var type = f.Type("Block 30", ("Concrete", 0.3, true));
        var w = f.Wall(0, 2, 4, 2, type);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w, $"{g}#1"), ["op"] = "move", ["by"] = new JsonArray(-2, 0) });
        Assert.Equal(-2, Axes()["1"].A.X, 9);
        Assert.Equal(-2, Json.Number(f.Model.Get(w)!.Attrs["start"]![0]) ?? 0, 9);
        // Copied with a wall, the axis gets the next free label.
        var both = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(w, $"{g}#1"), ["op"] = "copy", ["by"] = new JsonArray(0, 1) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(2, both.Count);
        Assert.Contains($"{g}#4", both);

        // Rotated a quarter turn about its start, axis 1 runs along X.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray($"{g}#1"), ["op"] = "rotate", ["center"] = new JsonArray(-2, 0), ["angle"] = -90 });
        Assert.Equal(8, Axes()["1"].B.X, 9);
        Assert.Equal(0, Axes()["1"].B.Y, 9);
        // Mirrored as a copy about x = 10: a new label, the original stays.
        var mirrored = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray($"{g}#2"), ["op"] = "mirror", ["a"] = new JsonArray(10, 0), ["b"] = new JsonArray(10, 1), ["copy"] = true })!["ids"]!.AsArray();
        Assert.Equal($"{g}#5", (string)mirrored[0]!);
        Assert.Equal(14, Axes()["5"].A.X, 9);
        Assert.Equal(6, Axes()["2"].A.X, 9);
        // Scaled from the origin.
        f.Run("drafting.transform", new JsonObject { ["ids"] = new JsonArray($"{g}#2"), ["op"] = "scale", ["center"] = new JsonArray(0, 0), ["factor"] = 2 });
        Assert.Equal(12, Axes()["2"].A.X, 9);
        Assert.Equal(20, Axes()["2"].B.Y, 9);

        // The whole grid and one of its axes: the axis goes once.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(g, $"{g}#2"), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(13, Axes()["2"].A.X, 9);
    }

    [Fact]
    public void An_axis_cannot_be_changed_to_a_single_point()
    {
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        Assert.Throws<CommandException>(() => f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["x2"] = 0, ["y2"] = 0 }));
        var axis = Grids.Axes(f.Model.Get(g)!)[0];
        Assert.Equal(10, axis.B.Y);
        Assert.DoesNotContain("NaN", Draw(f, "plan:" + f.Storey).ToJsonString());
    }

    [Fact]
    public void Parallel_axes_line_up_their_ends_and_an_axis_drawn_backwards_keeps_its_bubble_end()
    {
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 5, ["y1"] = 0.5, ["x2"] = 5, ["y2"] = 8, ["tag"] = "2" });
        // Drawn top to bottom, its bubble at its start (the top).
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 9, ["y1"] = 12, ["x2"] = 9, ["y2"] = 2, ["tag"] = "3" });
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "3", ["ends"] = "start" });
        // Across them: an axis of the other family stays as it is.
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = -2, ["y1"] = 3, ["x2"] = 11, ["y2"] = 3, ["tag"] = "A" });

        var r = f.Run("drafting.alignAxes", new JsonObject { ["gridId"] = g });
        Assert.Equal(3, (int)r!["aligned"]!);
        var axes = Grids.Axes(f.Model.Get(g)!).ToDictionary(a => a.Tag);
        foreach (var t in new[] { "1", "2", "3" })
        {
            var (lo, hi) = (Math.Min(axes[t].A.Y, axes[t].B.Y), Math.Max(axes[t].A.Y, axes[t].B.Y));
            Assert.Equal(-1, lo, 9);
            Assert.Equal(12, hi, 9);
        }
        Assert.Equal(5, axes["2"].A.X, 9);
        // Axis 3 still runs downwards, so its bubble is still at the top.
        Assert.Equal(12, axes["3"].A.Y, 9);
        Assert.Equal("start", axes["3"].Ends);
        Assert.Equal(new[] { -2.0, 11.0 }, new[] { axes["A"].A.X, axes["A"].B.X });

        // Only some: the others stay.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "2", ["y1"] = 4 });
        f.Run("drafting.alignAxes", new JsonObject { ["gridId"] = g, ["tags"] = new JsonArray("1", "2") });
        Assert.Equal(-1, Grids.Axes(f.Model.Get(g)!).First(a => a.Tag == "2").A.Y, 9);
    }

    [Fact]
    public void Axes_line_up_to_the_one_named_and_it_stays_as_it_is()
    {
        // Forum 47, decision 531: alignAxes {to} takes that axis's start and end lines, not the family's envelope.
        var f = F();
        var g = (string)f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 10, ["tag"] = "1" })!["gridId"]!;
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 5, ["y1"] = 2, ["x2"] = 5, ["y2"] = 6, ["tag"] = "2" });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 9, ["y1"] = 12, ["x2"] = 9, ["y2"] = 3, ["tag"] = "3" });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = -2, ["y1"] = 3, ["x2"] = 11, ["y2"] = 3, ["tag"] = "A" });
        var r = f.Run("drafting.alignAxes", new JsonObject { ["gridId"] = g, ["to"] = "2" });
        Assert.Equal(2, (int)r!["aligned"]!);
        var axes = Grids.Axes(f.Model.Get(g)!).ToDictionary(a => a.Tag);
        Assert.Equal((2.0, 6.0), (axes["1"].A.Y, axes["1"].B.Y));
        Assert.Equal((5.0, 2.0, 5.0, 6.0), (axes["2"].A.X, axes["2"].A.Y, axes["2"].B.X, axes["2"].B.Y));
        // Drawn downwards: it keeps its direction.
        Assert.Equal((6.0, 2.0), (axes["3"].A.Y, axes["3"].B.Y));
        Assert.Equal((-2.0, 11.0), (axes["A"].A.X, axes["A"].B.X));
        // By its id too (the grid's id, #, the tag), and only those named with it.
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "1", ["y1"] = 0, ["y2"] = 20 });
        f.Run("drafting.updateAxis", new JsonObject { ["gridId"] = g, ["tag"] = "3", ["y1"] = 30 });
        f.Run("drafting.alignAxes", new JsonObject { ["gridId"] = g, ["to"] = $"{g}#1", ["tags"] = new JsonArray("1", "2") });
        axes = Grids.Axes(f.Model.Get(g)!).ToDictionary(a => a.Tag);
        Assert.Equal((0.0, 20.0), (axes["2"].A.Y, axes["2"].B.Y));
        Assert.Equal(30.0, axes["3"].A.Y);
        Assert.Throws<CommandException>(() => f.Run("drafting.alignAxes", new JsonObject { ["gridId"] = g, ["to"] = "Z" }));
    }

    [Fact]
    public void A_tag_reads_its_element_follows_it_and_goes_red_when_it_is_gone()
    {
        var f = F();
        var w = f.Wall(0, 0, 5, 0);
        var view = "plan:" + f.Storey;
        f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["field"] = "type", ["at"] = new JsonArray(2.5, 2) });
        List<string> Texts() => Draw(f, view)["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().Select(t => (string)t!["text"]!)).ToList();
        var typeName = f.Model.RelatingOf(w, IfcClass.RelDefinesByType)!.Name;
        Assert.Contains(typeName, Texts());
        f.Run("element.rename", new JsonObject { ["id"] = f.Model.RelatingOf(w, IfcClass.RelDefinesByType)!.Id, ["name"] = "Outer wall" });
        Assert.Contains("Outer wall", Texts());
        f.Run("element.delete", new JsonObject { ["id"] = w });
        Assert.Contains("?", Texts());
        Assert.Throws<CommandException>(() => f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = "nope", ["at"] = new JsonArray(0, 0) }));
    }

    [Fact]
    public void Multiline_and_wrapped_text_splits_into_lines_and_keeps_its_angle()
    {
        var f = F();
        var view = "plan:" + f.Storey;
        // Explicit newline + angle (e.g. rotated view alignment).
        f.Run("drafting.addText", new JsonObject { ["viewId"] = view, ["at"] = new JsonArray(1, 2), ["text"] = "Line one\nLine two", ["angle"] = -30 });
        var drawing = Draw(f, view);
        var texts = drawing["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray().OfType<JsonObject>()).ToList();
        Assert.Contains(texts, t => (string?)t["text"] == "Line one" && Math.Abs((double)t["angle"]! - (-30)) < 1e-6);
        Assert.Contains(texts, t => (string?)t["text"] == "Line two" && Math.Abs((double)t["angle"]! - (-30)) < 1e-6);

        // Width wrapping into multiple lines.
        var wrapped = Lapin.Drafting.Texts.WrapLines("One two three four", 0.15, 1.0);
        Assert.True(wrapped.Count >= 3);
        Assert.Equal("One two three four", string.Join(" ", wrapped));
    }
}
