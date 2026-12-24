using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 625 (Lapinevi), decisions 4570–4573: dimensions as German drawings write them, in metres with two decimals and the
/// millimetre raised (2,13⁵), rounded once to whole millimetres then split; under a metre in centimetres when asked (88⁵); a
/// decimal comma. Drawn as smaller raised digits (as a formatted text's superscript), written to DXF's DIMENSION as MTEXT's
/// superscript stack; a style that asks for none of it writes as before.
/// </summary>
public sealed class RaisedMillimetreTests
{
    static DimStyle Style(string unit = "m", string? mm = "superscript", bool? cm = null, string? sep = "comma", int precision = -1) =>
        Standards.DefaultDim with { Unit = unit, Precision = precision, Zeros = "keep", Millimetres = mm, CmBelowOne = cm, DecimalSeparator = sep };

    [Theory]
    [InlineData(2.135, "2,13⁵")]
    [InlineData(2.250, "2,25")]
    [InlineData(2.1357, "2,13⁶")]
    [InlineData(1.000, "1,00")]
    [InlineData(2.1996, "2,20")]
    [InlineData(0.885, "0,88⁵")]
    [InlineData(0.005, "0,00⁵")]
    [InlineData(-2.135, "-2,13⁵")]
    [InlineData(12.0004, "12,00")]
    [InlineData(0.0004, "0,00")]
    public void Metres_with_the_millimetre_raised_round_once_then_split(double metres, string expected) =>
        Assert.Equal(expected, Standards.FormatDimension(metres, Style()));

    [Theory]
    [InlineData(0.885, "88⁵")]
    [InlineData(0.115, "11⁵")]
    [InlineData(0.250, "25")]
    [InlineData(0.005, "0⁵")]
    [InlineData(0.9996, "1,00")]
    [InlineData(1.005, "1,00⁵")]
    [InlineData(-0.885, "-88⁵")]
    public void Under_a_metre_in_centimetres_when_asked(double metres, string expected) =>
        Assert.Equal(expected, Standards.FormatDimension(metres, Style(cm: true)));

    [Fact]
    public void The_point_stays_unless_a_comma_is_asked_and_other_units_ignore_the_raised_millimetre()
    {
        Assert.Equal("2.13⁵", Standards.FormatDimension(2.135, Style(sep: null)));
        // Not in metres: as before, the comma still asked.
        Assert.Equal("213,5", Standards.FormatDimension(2.135, Style(unit: "cm")));
        Assert.Equal("2135", Standards.FormatDimension(2.135, Style(unit: "mm")));
        Assert.Equal("2135.5", Standards.FormatDimension(2.1355, Style(unit: "mm", mm: null, sep: null, precision: 1)));
        Assert.Equal("2135,5", Standards.FormatDimension(2.1355, Style(unit: "mm", mm: null, precision: 1)));
        // Feet and inches have no decimal point to change.
        Assert.Equal(Standards.FormatDimension(2.135, "ft-in", -1), Standards.FormatDimension(2.135, Style(unit: "ft-in")));
        // A style asking for nothing writes exactly as the unit, decimals and zeros say.
        Assert.Equal("2.14", Standards.FormatDimension(2.135, Style(mm: null, sep: null)));
        Assert.Equal(Standards.FormatDimension(2.135, "m", -1), Standards.FormatDimension(2.135, Standards.DefaultDim with { Unit = "m" }));
    }

    [Fact]
    public void A_text_is_cut_into_plain_and_raised_runs()
    {
        Assert.Equal([("2,13", false), ("5", true)], RaisedDigits.Runs("2,13⁵"));
        Assert.Equal([("h=", false), ("1", true), ("/", false), ("23", true)], RaisedDigits.Runs("h=¹/²³"));
        Assert.Equal("2,13\\S5^;", RaisedDigits.ForMText("2,13⁵"));
        Assert.True(RaisedDigits.Width("2,13⁵", 2.5) < TextMeasure.Width("2,135", 2.5));
    }

    [Fact]
    public void The_style_reads_its_choices_and_leaves_them_out_when_not_asked()
    {
        var raw = new JsonObject
        {
            ["dimStyles"] = new JsonArray(
                new JsonObject { ["id"] = "de", ["name"] = "DE", ["unit"] = "m", ["millimetres"] = "superscript", ["cmBelowOne"] = true, ["decimalSeparator"] = "comma" },
                new JsonObject { ["id"] = "plain", ["name"] = "Plain", ["unit"] = "m", ["millimetres"] = "normal", ["cmBelowOne"] = false, ["decimalSeparator"] = "point" }),
        };
        var book = Standards.Read(raw);
        var de = Standards.DimOf(book, "de");
        Assert.Equal(("superscript", true, "comma"), (de.Millimetres, de.CmBelowOne, de.DecimalSeparator));
        var plain = Standards.DimOf(book, "plain");
        Assert.Equal((null, null, null), (plain.Millimetres, plain.CmBelowOne, plain.DecimalSeparator));
        // Written back: a style that asks for none of it has none of the keys, as a project saved before.
        var back = (JsonArray)Standards.ToJson(book)["dimStyles"]!;
        var p = back.OfType<JsonObject>().Single(x => (string?)x["id"] == "plain");
        Assert.False(p.ContainsKey("millimetres") || p.ContainsKey("cmBelowOne") || p.ContainsKey("decimalSeparator"));
        // A dimension's own choice goes before its style's.
        var own = Standards.ResolveDim(book, new JsonObject { ["dimStyle"] = "de", ["o.millimetres"] = "normal", ["o.decimalSeparator"] = "point" });
        Assert.Equal("0.89", Standards.FormatDimension(0.885, own));
    }

    static (Fixture F, string Plan, string Dim) German(params double[] xs)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = "plan:" + f.Storey;
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject
        {
            ["id"] = "de", ["name"] = "DE", ["unit"] = "m", ["millimetres"] = "superscript", ["cmBelowOne"] = true, ["decimalSeparator"] = "comma",
        } });
        var id = (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = plan, ["pts"] = new JsonArray(xs.Select(x => (JsonNode)new JsonArray(x, 0)).ToArray()),
            ["at"] = new JsonArray(0, 1), ["dir"] = new JsonArray(1, 0),
        })!["id"]!;
        f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["dimStyle"] = "de" } });
        return (f, plan, id);
    }

    [Fact]
    public void A_drawing_writes_the_raised_digit_smaller_and_lifted_after_the_others()
    {
        var (f, plan, id) = German(0, 2.135, 3.02);
        var mark = Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!, false).Marks.Single(m => m.Owner == id);
        var texts = mark.Texts.Select(t => t.Text).ToList();
        var main = texts.Single(t => t.Text == "2,13");
        var raised = texts.Single(t => t.Text == "5" && t.Dimension == main.Dimension);
        var small = texts.Single(t => t.Text == "88" && t.Dimension != main.Dimension);
        Assert.Contains(texts, t => t.Text == "5" && t.Dimension == small.Dimension);
        Assert.Equal(main.Height * RaisedDigits.Size, raised.Height, 9);
        // At 1:100 a paper mm is 0.1 m: the raised digit stands 0.33 of the height over the value's foot, just after it.
        Assert.Equal(main.At.Y + RaisedDigits.Raise * main.Height * 0.1, raised.At.Y, 6);
        Assert.Equal(main.At.X + TextMeasure.Width("2,13", main.Height, main.Font) * 0.1, raised.At.X, 6);
        // The two together centred on the segment's middle, as the one value was.
        var total = TextMeasure.Width("2,13", main.Height, main.Font) + TextMeasure.Width("5", raised.Height, main.Font);
        Assert.Equal(2.135 / 2, main.At.X + total * 0.1 / 2, 6);
        Assert.All(texts.Where(t => t.Dimension != null), t => Assert.Equal("start", t.Anchor));
    }

    [Fact]
    public void An_opening_height_under_the_line_is_written_the_same_way()
    {
        var o = new WallOpening("o", null, "w", null, [], new Vec3(0, 0, 0), new Vec3(1, 0, 0), 1, 2.135, 0.885);
        var style = Style(cm: true) with { OpeningHeight = "hp" };
        Assert.Equal(["h=2,13⁵", "p=88⁵"], OpeningHeights.Rows(o, style));
        Assert.Equal(["h=2.14", "p=0.89"], OpeningHeights.Rows(o, style with { Millimetres = null, CmBelowOne = null, DecimalSeparator = null }));
    }

    [Fact]
    public void DXF_writes_the_raised_digit_as_an_MTEXT_superscript_stack()
    {
        var (f, plan, _) = German(0, 2.135, 3.02);
        var native = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", "coordination"));
        var dims = native.Entities.OfType<DxfDimension>().OrderBy(d => d.P13.X).ToList();
        Assert.Equal(["2,13\\S5^;", "88\\S5^;"], dims.Select(d => d.Text!));
        // Its block draws the value as the view does: the digits, and the raised one smaller.
        var block = native.Blocks[dims[0].Block!].Entities.OfType<DxfText>().ToList();
        Assert.Contains(block, t => t.Value == "2,13");
        Assert.Contains(block, t => t.Value == "5");
        // The classic DXF: the two texts, loose.
        var classic = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", null));
        Assert.Contains(classic.Entities.OfType<DxfText>(), t => t.Value == "2,13");
        Assert.DoesNotContain(classic.Entities.OfType<DxfText>(), t => t.Value.Contains('⁵') || t.Value.Contains('?'));
    }
}
