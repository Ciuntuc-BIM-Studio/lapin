using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Platform.Cde;

namespace Lapin.Engine.Tests;

/// <summary>
/// Text never runs out of its cell in a title block (forum topic 499, decision 3450): a text item wraps at a box width when asked
/// (<c>wrap</c>, with <c>maxLines</c> and <c>grow</c>), <c>fit</c> still shrinks a text to its width, and the built-ins shrink or wrap
/// a long project name, sheet name, client... inside their cells while a short one draws exactly as before.
/// </summary>
public sealed class TitleBlockTextFitTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => new(x, y);

    static List<PenText> Preview(Fixture f, params JsonObject[] items)
    {
        var template = TitleBlockTemplate.Parse(new JsonObject { ["w"] = 100, ["h"] = 40, ["anchor"] = "bottomRight", ["items"] = new JsonArray(items) });
        return TitleBlocks.Preview(f.Session.Reader, template, null).Pens.SelectMany(p => p.Texts).ToList();
    }

    const string Long = "Residential building with ground floor and two upper floors, underground parking and landscaping";

    // ------------------------------------------------------------ the text item

    [Fact]
    public void Fit_still_shrinks_a_text_to_its_width_and_leaves_a_short_one_alone()
    {
        var f = F();
        var shrunk = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 10), ["text"] = Long, ["h"] = 3, ["fit"] = 60 }).Single();
        Assert.Equal(60, TextMeasure.Width(Long, shrunk.Height), 6);
        var shortOne = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 10), ["text"] = "Casa", ["h"] = 3, ["fit"] = 60 }).Single();
        Assert.Equal(3, shortOne.Height);
    }

    [Fact]
    public void A_wrapped_text_breaks_at_its_box_width_into_rows_down_from_its_first()
    {
        var f = F();
        var rows = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 30), ["text"] = Long, ["h"] = 2.5, ["wrap"] = 40 });
        Assert.True(rows.Count >= 3);
        // The first row at `at` (the block's bottom at 40 mm on paper, y down), the others under it by the line pitch, all at their height.
        Assert.Equal(2, rows[0].At.X, 9);
        Assert.Equal(40 - 30, rows[0].At.Y, 9);
        for (var i = 1; i < rows.Count; i++) Assert.Equal(rows[0].At.Y + i * 2.5 * TextMeasure.LinePitch, rows[i].At.Y, 9);
        Assert.All(rows, r => Assert.Equal(2.5, r.Height));
        Assert.All(rows, r => Assert.True(TextMeasure.Width(r.Text, r.Height) <= 40 + 1e-9, r.Text));
        Assert.Equal(Long, string.Join(" ", rows.Select(r => r.Text)));
        // A text that fits draws as one row, as without wrap.
        var one = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 30), ["text"] = "Casa", ["h"] = 2.5, ["wrap"] = 40 }).Single();
        Assert.Equal(new Vec2(2, 10), one.At);
        Assert.Equal(2.5, one.Height);
    }

    [Fact]
    public void A_wrapped_text_growing_up_keeps_its_last_row_at_its_point()
    {
        var f = F();
        var rows = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 10), ["text"] = Long, ["h"] = 2.5, ["wrap"] = 60, ["grow"] = "up" });
        Assert.True(rows.Count >= 2);
        Assert.Equal(40 - 10, rows[^1].At.Y, 9);
        for (var i = 1; i < rows.Count; i++) Assert.Equal(rows[i - 1].At.Y + 2.5 * TextMeasure.LinePitch, rows[i].At.Y, 9);
    }

    [Fact]
    public void More_rows_than_max_lines_shrink_the_text_until_it_wraps_into_them()
    {
        var f = F();
        var rows = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 30), ["text"] = Long, ["h"] = 3, ["wrap"] = 50, ["maxLines"] = 2 });
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].Height < 3);
        Assert.All(rows, r => Assert.True(TextMeasure.Width(r.Text, r.Height) <= 50 + 1e-6, r.Text));
        // Not shrunk more than it needs: a little taller and it would take a third row or run over the box.
        var taller = rows[0].Height * 1.01;
        Assert.True(TextWrap.Lines(Long, s => TextMeasure.Width(s, taller), 50).Count > 2 || TextWrap.Lines(Long, s => TextMeasure.Width(s, taller), 50).Any(l => TextMeasure.Width(l, taller) > 50));
        // A single word wider than the box shrinks the text to it (never over the box), with or without a number of rows.
        var word = Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 30), ["text"] = "Donaudampfschifffahrtsgesellschaft", ["h"] = 3, ["wrap"] = 30 }).Single();
        Assert.Equal(30, TextMeasure.Width(word.Text, word.Height), 6);
        // Its own lines stay its own: two lines and maxLines 1 keep the two.
        Assert.Equal(2, Preview(f, new JsonObject { ["type"] = "text", ["at"] = J(2, 30), ["text"] = "A\nB", ["h"] = 3, ["wrap"] = 30, ["maxLines"] = 1 }).Count);
    }

    [Fact]
    public void A_template_s_wrap_options_are_checked()
    {
        JsonObject T(JsonObject extra)
        {
            var item = new JsonObject { ["type"] = "text", ["at"] = J(2, 2), ["text"] = "x" };
            foreach (var (k, v) in extra) item[k] = v?.DeepClone();
            return new JsonObject { ["w"] = 100, ["h"] = 40, ["items"] = new JsonArray(item) };
        }
        Assert.Throws<CommandException>(() => TitleBlockTemplate.Parse(T(new JsonObject { ["wrap"] = -5 })));
        Assert.Throws<CommandException>(() => TitleBlockTemplate.Parse(T(new JsonObject { ["maxLines"] = 0 })));
        Assert.Throws<CommandException>(() => TitleBlockTemplate.Parse(T(new JsonObject { ["grow"] = "sideways" })));
        TitleBlockTemplate.Parse(T(new JsonObject { ["wrap"] = 40, ["maxLines"] = 2, ["grow"] = "up" }));
    }

    // ------------------------------------------------------------ the built-ins

    static void Values(Fixture f, string sheet, bool longOnes)
    {
        string V(string shortOne, string what) => longOnes ? $"{what} {Long}" : shortOne;
        f.Run("project.setInfo", new JsonObject
        {
            ["name"] = V("Casa Popescu", "Project"), ["number"] = V("24/2026", "No."), ["client"] = V("SC Popescu SRL", "Client"),
            ["address"] = V("Str. Florilor 3, Huși", "Site"), ["designer"] = V("Ciuntuc BIM Studio SRL", "Designer"),
            ["designerAddress"] = V("Huși, Vaslui", "Address"), ["designerRegistration"] = V("J2025031471009", "Registration"),
            ["projectManager"] = V("I. Ciuntuc", "Manager"), ["chiefArchitect"] = V("A. Pop", "Architect"),
        });
        f.Run("sheet.titleBlock", new JsonObject
        {
            ["id"] = sheet, ["fields"] = new JsonObject
            {
                ["drawnBy"] = V("IC", "Drawn"), ["checkedBy"] = V("MV", "Checked"), ["approvedBy"] = V("AP", "Approved"), ["date"] = "01.11.2026",
                ["revision"] = V("P01", "Revision"), ["status"] = V("S2", "Status"), ["phase"] = V("DTAC", "Phase"),
            },
        });
    }

    static string Sheet(Fixture f, string? titleBlock, bool longOnes)
    {
        var create = new JsonObject { ["name"] = longOnes ? "Sheet " + Long : "Plans", ["paper"] = "A3" };
        if (longOnes) create["number"] = "A-101-" + Long[..30];
        var s = (string)f.Run("sheet.create", create)!["id"]!;
        if (titleBlock != null)
        {
            var id = titleBlock == "copy" ? (string)f.Run("titleBlock.create", new JsonObject { ["from"] = BuiltinTitleBlocks.Standard })!["id"]! : titleBlock;
            f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = id });
        }
        return s;
    }

    static string PensHash(Fixture f, string sheet)
    {
        var sb = new StringBuilder();
        foreach (var pen in Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens) sb.Append(Regex.Replace(pen.ToJson().ToJsonString(), "\"viewport\":\"[^\"]*\",", "")).Append('\n');
        return CdeTransmittal.Sha256(sb.ToString());
    }

    public static IEnumerable<object?[]> Blocks() =>
        [[null], ["copy"], [BuiltinTitleBlocks.Cartus], [BuiltinTitleBlocks.Iso7200]];

    [Theory]
    [MemberData(nameof(Blocks))]
    public void A_built_in_with_short_values_draws_exactly_as_before(string? titleBlock)
    {
        // The pens as main drew them before decision 3450 (captured on a81b28bc9).
        var expected = new Dictionary<string, string>
        {
            ["standard"] = "6f824cad6cad7cf997f0c6c03be13cdcae9c61e0c92537803af213655a284390",
            ["copy"] = "8617063ab1be122279e647076a1b7a9dddde96b93a0720481b473c694256e972",
            [BuiltinTitleBlocks.Cartus] = "1c4ce4915ad4dd2bfab0fc2d5bb5c49dffa589c09ca19b244a07edae0eaf0fd1",
            [BuiltinTitleBlocks.Iso7200] = "9de0e828dcfd858977302a8a44b82a2b1fc0c0467e2b982a4ab94c0543d60c42",
        };
        var f = F();
        var s = Sheet(f, titleBlock, longOnes: false);
        Values(f, s, longOnes: false);
        Assert.Equal(expected[titleBlock ?? "standard"], PensHash(f, s));
    }

    [Theory]
    [MemberData(nameof(Blocks))]
    public void A_built_in_keeps_long_values_inside_their_cells(string? titleBlock)
    {
        var f = F();
        var s = Sheet(f, titleBlock, longOnes: true);
        Values(f, s, longOnes: true);
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
        var (bx0, by0, bx1, by1) = TitleBlocks.Layout(f.Model, f.Model.Get(s)!).Block;
        var rules = page.Pens.Where(p => p.Layer is "FRAME" or "TITLE").SelectMany(p => p.Segments).ToList();
        var texts = page.Pens.SelectMany(p => p.Texts).Where(t => t.At.X > bx0 - 1e-6 && t.At.X < bx1 + 1e-6 && t.At.Y > by0 && t.At.Y < by1 + 1e-6).ToList();
        Assert.Contains(texts, t => t.Text.Contains("Residential"));
        // The cartuș's titles wrap onto two rows (growing up from the value's place), the other values shrink on their one row.
        if (titleBlock == BuiltinTitleBlocks.Cartus)
            foreach (var tag in new[] { "project_name", "sheet_name" })
                Assert.Equal([tag + "_1", tag + "_2"], texts.Where(t => t.Tag?.StartsWith(tag + "_", StringComparison.Ordinal) == true).Select(t => t.Tag!).Order());
        foreach (var t in texts)
        {
            var w = TextMeasure.Width(t.Text, t.Height, t.Font, t.Bold, t.Italic);
            var x0 = t.Anchor switch { "middle" => t.At.X - w / 2, "end" => t.At.X - w, _ => t.At.X };
            double x1 = x0 + w, top = t.At.Y - t.Height, bottom = t.At.Y;
            // Inside the block, and no rule of the block runs through the text's box (its cap height above its baseline).
            Assert.True(x0 >= bx0 - 1e-6 && x1 <= bx1 + 1e-6, $"'{t.Text}' runs out of the block");
            foreach (var (a, b) in rules)
            {
                var crosses = Math.Abs(a.X - b.X) < 1e-9
                    ? a.X > x0 + 1e-6 && a.X < x1 - 1e-6 && Math.Min(a.Y, b.Y) < bottom - 1e-6 && Math.Max(a.Y, b.Y) > top + 1e-6
                    : Math.Abs(a.Y - b.Y) < 1e-9 && a.Y > top + 1e-6 && a.Y < bottom - 1e-6 && Math.Min(a.X, b.X) < x1 - 1e-6 && Math.Max(a.X, b.X) > x0 + 1e-6;
                Assert.False(crosses, $"'{t.Text}' ({t.Height:0.###} mm at {t.At.X:0.##}, {t.At.Y:0.##}) runs over a rule from {a} to {b}");
            }
        }
        // Texts of a cell do not run over each other either: no two boxes overlap.
        var boxes = texts.Select(t =>
        {
            var w = TextMeasure.Width(t.Text, t.Height, t.Font, t.Bold, t.Italic);
            var x0 = t.Anchor switch { "middle" => t.At.X - w / 2, "end" => t.At.X - w, _ => t.At.X };
            return (t.Text, X0: x0, X1: x0 + w, Top: t.At.Y - t.Height, Bottom: t.At.Y);
        }).ToList();
        for (var i = 0; i < boxes.Count; i++)
            for (var j = i + 1; j < boxes.Count; j++)
                Assert.False(boxes[i].X0 < boxes[j].X1 - 1e-6 && boxes[j].X0 < boxes[i].X1 - 1e-6 && boxes[i].Top < boxes[j].Bottom - 1e-6 && boxes[j].Top < boxes[i].Bottom - 1e-6,
                    $"'{boxes[i].Text}' and '{boxes[j].Text}' overlap");
    }
}
