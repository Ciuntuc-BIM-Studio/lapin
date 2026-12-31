using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 633 (Edem), decision 4693: a dimension style rounds its values to a step of its unit (5, 10, 25 or any), as
/// Revit's rounding increment; only what is written, a half up; a dimension may round otherwise or not at all (0). With raised
/// millimetres and centimetres under a metre, a step of 0.005 m writes DIN 1356's values (11⁵, 80, 2,13⁵; GitHub #375).
/// </summary>
public sealed class DimensionRoundingTests
{
    static DimStyle Style(string unit, double? step, int precision = -1) =>
        Standards.DefaultDim with { Unit = unit, Precision = precision, Zeros = "keep", Rounding = step };

    [Theory]
    [InlineData(1.234, 5.0, "1235")]
    [InlineData(1.232, 5.0, "1230")]
    [InlineData(1.2325, 5.0, "1235")]
    [InlineData(1.234, 10.0, "1230")]
    [InlineData(1.238, 25.0, "1250")]
    [InlineData(1.2374, 25.0, "1225")]
    [InlineData(1.234, null, "1234")]
    [InlineData(-1.234, 5.0, "-1235")]
    public void Millimetres_round_to_the_step(double metres, double? step, string expected) =>
        Assert.Equal(expected, Standards.FormatDimension(metres, Style("mm", step)));

    [Fact]
    public void Other_units_round_in_their_own_step()
    {
        Assert.Equal("123.5", Standards.FormatDimension(1.2337, Style("cm", 0.5)));
        Assert.Equal("1.25", Standards.FormatDimension(1.2337, Style("m", 0.05)));
        // Feet and inches: the step in inches (1/2"): 1.2337 m = 48.57" → 48 1/2" = 4'-0 1/2".
        Assert.Equal(Standards.FormatDimension(48.5 * 0.0254, "ft-in", -1), Standards.FormatDimension(1.2337, Style("ft-in", 0.5)));
    }

    [Theory]
    [InlineData(0.113, "11⁵")]
    [InlineData(0.8, "80")]
    [InlineData(0.6349, "63⁵")]
    [InlineData(0.637, "63⁵")]
    [InlineData(2.133, "2,13⁵")]
    [InlineData(2.138, "2,14")]
    [InlineData(1.25, "1,25")]
    public void Din_1356_is_raised_millimetres_centimetres_under_a_metre_and_a_half_centimetre_step(double metres, string expected) =>
        Assert.Equal(expected, Standards.FormatDimension(metres, Standards.DefaultDim with
        {
            Unit = "m", Millimetres = "superscript", CmBelowOne = true, DecimalSeparator = "comma", Rounding = 0.005,
        }));

    [Fact]
    public void The_style_keeps_its_step_and_a_dimension_overrides_it()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        f.Run("standards.set", new JsonObject { ["kind"] = "dim", ["entry"] = new JsonObject { ["id"] = Standards.Standard, ["unit"] = "mm", ["rounding"] = 5 } });
        var book = DraftingResources.Book(f.Model);
        Assert.Equal(5, Standards.DimOf(book, Standards.Standard).Rounding);
        // Nonsense is no step.
        Assert.Null(Standards.RoundingOf(JsonValue.Create(-5)));
        Assert.Null(Standards.RoundingOf(JsonValue.Create("abc")));
        var plan = "plan:" + f.Storey;
        var dim = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = plan, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(1.234, 0), ["at"] = new JsonArray(0.5, 1) })!["id"]!;
        string Written() => Lapin.Platform.Views.Render(f.Session.Reader, Lapin.Platform.Views.Find(f.Model, plan)!).Marks.Single(m => m.Owner == dim).Texts.Single().Text.Text;
        Assert.Equal("1235", Written());
        // A dimension's own step, then none (0).
        Assert.Equal(10, Standards.ResolveDim(book, new JsonObject { ["o.rounding"] = 10 }).Rounding);
        Assert.Null(Standards.ResolveDim(book, new JsonObject { ["o.rounding"] = 0 }).Rounding);
        Assert.Equal("1234", Standards.FormatDimension(1.234, Standards.ResolveDim(book, new JsonObject { ["o.rounding"] = 0 })));
    }
}
