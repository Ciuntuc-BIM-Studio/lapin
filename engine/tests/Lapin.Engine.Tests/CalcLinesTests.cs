using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Calculation cells (docs/plan-python-notebook-2.md §5.1, stage 7, decision 3506): the formulas' language with units. Units are
/// read after numbers, checked when added or compared, held in SI and shown in the unit the value was made of (or one asked for
/// after a bar); a line is shown with its values put in. Formulas without units give what they always gave (<see cref="Expr"/>,
/// unchanged): the same cases through both.
/// </summary>
public sealed class CalcLinesTests
{
    static CalcLines.Result Run(string source, Dictionary<string, UnitValue>? inputs = null) => CalcLines.Evaluate(source, inputs);

    static CalcLines.Line Last(string source) => Run(source).Lines.Last(l => l.Kind != "blank");

    [Fact]
    public void The_plan_example_reads_computes_and_shows_its_values()
    {
        var r = Run("L = 6.0 m\nq = 12 kN/m\nM = q·L²/8");
        Assert.Equal(0, r.Errors);
        var m = r.Lines[2];
        Assert.Equal("M", m.Name);
        Assert.Equal(54000, m.Value!.Value.Si, 9);
        Assert.Equal("kNm", m.Value!.Value.Shown.ToString());
        Assert.Equal("M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm", m.Text);
        // A literal shows as typed; its value as the cell's values say it.
        Assert.Equal("L = 6.0 m", r.Lines[0].Text);
        Assert.Equal("q = 12 kN/m", r.Lines[1].Text);
        Assert.Equal(6, r.Values["L"].Value.Si);
        Assert.Equal("kNm", r.Values["M"].Unit.ToString());
    }

    [Fact]
    public void Units_read_in_unicode_and_ascii()
    {
        double Si(string f) => CalcLines.EvalQuantity(f).Si;
        Assert.Equal(0.3, Si("30 cm"), 12);
        Assert.Equal(0.3, Si("300mm"), 12);
        Assert.Equal(2500, Si("2.5 kN/m²"), 9);
        Assert.Equal(2500, Si("2.5 kN/m^2"), 9);
        Assert.Equal(2500, Si("2.5 kN/m2"), 9);
        Assert.Equal(1e6, Si("1 N/mm²"), 6);
        Assert.Equal(1e6, Si("1 MPa"), 6);
        Assert.Equal(Math.PI / 6, Si("30°"), 12);
        Assert.Equal(0.05, Si("5 %"), 12);
        Assert.Equal(1.0, Si("1 cm⁴") * 1e8, 12);
        Assert.Equal(1.0, Si("1 mm^4") * 1e12, 12);
        Assert.Equal(54000, Si("12 kN/m * (6 m)^2 / 8"), 9);
        Assert.Equal(54000, Si("12 kN/m × (6 m)² ÷ 8"), 9);
        Assert.Equal(3, Si("√9"), 12);
        Assert.Equal(-1, Si("2 − 3"), 12);
        Assert.Equal(1, Si("2 m ≤ 3 m"), 12);
        Assert.Equal(1000, Si("1 t"), 12);
        Assert.Equal(3600, Si("1 h"), 12);
        Assert.Equal(25000, Si("25 kN/m³ * 1 m"), 9);
        // What follows / is all under it, as engineers write it.
        Assert.Equal(CalcUnits.Parse("W/(m·K)")!.Dim, CalcUnits.Parse("W/m·K")!.Dim);
    }

    [Fact]
    public void Adding_different_kinds_fails_saying_both()
    {
        var e = Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("2 m + 3 kN"));
        Assert.Contains("a length (m)", e.Message);
        Assert.Contains("a force (kN)", e.Message);
        Assert.Contains("do not match", e.Message);
        Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("2 m < 3 s"));
        Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("min(2 m; 3 kN)"));
        Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("2 m ^ (1 m)"));
        Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("30° + 2 m"));
        var bad = Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("6 meters"));
        Assert.Contains("not a unit", bad.Message);
    }

    [Fact]
    public void A_line_that_fails_says_where_and_the_next_lines_go_on()
    {
        var r = Run("a = 2 m\nb = 3 kN\nc = a + b\nd = a * 2\ne = c * 2");
        Assert.Equal(2, r.Errors);
        var c = r.Lines[2];
        Assert.Equal("error", c.Kind);
        Assert.Equal(7, c.Column);                       // at the +
        Assert.Equal("d = a·2 = 2 m · 2 = 4.0 m", r.Lines[3].Text);
        Assert.Contains("its line failed", r.Lines[4].Error);
        Assert.False(r.Values.ContainsKey("c"));
    }

    [Fact]
    public void A_result_is_shown_in_the_unit_it_was_made_of_or_the_one_asked_for()
    {
        Assert.Equal("kN/m²", CalcLines.EvalQuantity("12 kN / (2 m * 3 m)").Shown.ToString());
        Assert.Equal("m²", CalcLines.EvalQuantity("2 m * 30 cm").Shown.ToString());
        Assert.Equal(0.6, CalcLines.EvalQuantity("2 m * 30 cm").Value, 12);
        Assert.Equal("N", CalcLines.EvalQuantity("2 N/mm² * 100 mm * 50 mm").Shown.ToString());
        Assert.Equal(10000, CalcLines.EvalQuantity("2 N/mm² * 100 mm * 50 mm").Value, 9);
        // Asked for: | kN, -> kN or → kN, with a format too.
        Assert.Equal("F = σ·A = 2 N/mm² · 5000 mm² = 10.0 kN", Last("σ = 2 N/mm²\nA = 5000 mm²\nF = σ·A | kN").Text);
        Assert.Equal("F = σ·A = 2 N/mm² · 5000 mm² = 10.00 kN", Last("σ = 2 N/mm²\nA = 5000 mm²\nF = σ·A -> kN 0.00").Text);
        Assert.Equal("L = 6000 mm = 6.0 m", Last("L = 6000 mm | m").Text);
        var wrong = Last("q = 12 kN/m\nx = q | kNm");
        Assert.Equal("error", wrong.Kind);
        Assert.Contains("a force per length", wrong.Error);
        // Cancelled units leave a number; a plain unit (%) stays only alone.
        Assert.True(CalcLines.EvalQuantity("6 m / 2 m").Shown.IsEmpty);
        Assert.Equal("%", CalcLines.EvalQuantity("70 %").Shown.ToString());
        Assert.Equal("kN", CalcLines.EvalQuantity("70 % * 10 kN").Shown.ToString());
        Assert.Equal(7000, CalcLines.EvalQuantity("70 % * 10 kN").Si, 9);
        // A unit of the same kind is written as the first: cm³ · m is cm⁴.
        Assert.Equal("cm⁴", CalcLines.EvalQuantity("(30 cm)^3 * 2 m").Shown.ToString());
        Assert.Equal(5.4e6, CalcLines.EvalQuantity("(30 cm)^3 * 2 m").Value, 6);
        // Nothing to go by: SI.
        Assert.Equal("N/m", CalcLines.EvalQuantity("sqrt(4 N² / m²)").Shown.ToString());
    }

    [Fact]
    public void Numbers_are_shown_with_four_significant_digits()
    {
        Assert.Equal("54.0", CalcLines.FormatNumber(54));
        Assert.Equal("0.1667", CalcLines.FormatNumber(1.0 / 6));
        Assert.Equal("12.35", CalcLines.FormatNumber(12.3456));
        Assert.Equal("1250", CalcLines.FormatNumber(1250));
        Assert.Equal("2.1·10⁸", CalcLines.FormatNumber(2.1e8));
        Assert.Equal("1.5·10⁻⁵", CalcLines.FormatNumber(1.5e-5));
        Assert.Equal("0", CalcLines.FormatNumber(0));
        Assert.Equal("3", CalcLines.FormatNumber(3, null, oneDecimal: false));
        Assert.Equal("0.5", CalcLines.FormatNumber(0.5, null, oneDecimal: false));
        Assert.Equal("3.14", CalcLines.FormatNumber(Math.PI, "0.00"));
    }

    [Fact]
    public void Angles_and_trigonometry()
    {
        // A plain number is degrees, as in formulas; an angle is what it says.
        Assert.Equal(0.5, CalcLines.EvalQuantity("sin(30)").Si, 12);
        Assert.Equal(0.5, CalcLines.EvalQuantity("sin(30°)").Si, 12);
        Assert.Equal(0.5, CalcLines.EvalQuantity("sin(0.5235987756 rad)").Si, 9);
        Assert.Throws<ExprException>(() => CalcLines.EvalQuantity("sin(2 m)"));
        Assert.Equal(45, CalcLines.EvalQuantity("atan2(1; 1)").Si, 12);
        var a = CalcLines.EvalQuantity("atan2(1 m; 1 m)");
        Assert.Equal(Math.PI / 4, a.Si, 12);
        Assert.Equal("°", a.Shown.ToString());
        Assert.Equal(45, a.Value, 9);
        // An angle times a length is a length (a rotation times a span).
        var d = CalcLines.EvalQuantity("0.01 rad * 6 m");
        Assert.Equal(0.06, d.Si, 12);
        Assert.Equal("m", d.Shown.ToString());
    }

    [Fact]
    public void Rounding_is_in_the_unit_shown()
    {
        Assert.Equal(54100, CalcLines.EvalQuantity("round(54.06 kN*m; 1)").Si, 6);
        Assert.Equal(54000, CalcLines.EvalQuantity("floor(54.6 kN)").Si, 6);
        Assert.Equal(55000, CalcLines.EvalQuantity("ceil(54.1 kN)").Si, 6);
    }

    [Fact]
    public void Notes_comments_and_bare_formulas()
    {
        var r = Run("# Loads on the beam\n\n\"Dead load\nq = 12 kN/m  # from the slab\n2 * q");
        Assert.Equal("text", r.Lines[0].Kind);
        Assert.Equal("Loads on the beam", r.Lines[0].Text);
        Assert.Equal("blank", r.Lines[1].Kind);
        Assert.Equal("Dead load", r.Lines[2].Text);
        Assert.Equal("from the slab", r.Lines[3].Comment);
        Assert.Equal("expr", r.Lines[4].Kind);
        Assert.Equal("2·q = 2 · 12 kN/m = 24.0 kN/m", r.Lines[4].Text);
        // A name is letters, digits and _ ; a function's name is not one.
        Assert.Equal("error", Last("2x = 3").Kind);
        Assert.Equal("error", Last("sin = 3").Kind);
        Assert.Equal("σ_Ed = 3 MPa", Last("σ_Ed = 3 MPa").Text);
        Assert.Equal("x = 5 %", Last("x = 5 %").Text);
        Assert.Equal("x = 30°", Last("x = 30°").Text);
        Assert.Equal("x = −5 kN", Last("x = -5 kN").Text);
    }

    [Fact]
    public void Given_values_are_read_and_a_word_that_is_a_unit_gives_one()
    {
        var inputs = CalcLines.Inputs(new JsonObject
        {
            ["Lp"] = 6.0,                                              // a Python float: a plain number
            ["q"] = new JsonObject { ["si"] = 12000.0, ["unit"] = "kN/m" },
            ["h"] = new JsonObject { ["value"] = 30.0, ["unit"] = "cm" },
            ["not a name"] = 1, ["bad"] = "text",
        });
        Assert.Equal(3, inputs.Count);
        var r = Run("L = Lp · m\nM = q·L²/8\nW = h²/6", inputs);
        Assert.Equal(0, r.Errors);
        Assert.Equal("L = Lp·m = 6 · m = 6.0 m", r.Lines[0].Text);
        Assert.Equal("M = q·L²/8 = 12.0 kN/m · (6.0 m)² / 8 = 54.0 kNm", r.Lines[1].Text);
        Assert.Equal(0.015, r.Values["W"].Value.Si, 12);
        Assert.Equal("cm²", r.Values["W"].Unit.ToString());
        Assert.Contains("has no value here", Last("y = nothing * 2").Error);
        // A cell's values passed on to the next one, with their units.
        var next = Run("M2 = M * 2", CalcLines.AsInputs(r));
        Assert.Equal("M2 = M·2 = 54.0 kNm · 2 = 108.0 kNm", next.Lines[0].Text);
    }

    [Fact]
    public void Parts_are_given_for_the_window_to_lay_out()
    {
        var json = Run("L = 6.0 m\nM = L²").ToJson();
        var line = (JsonObject)((JsonArray)json["lines"]!)[1]!;
        var parts = ((JsonArray)line["parts"]!).Select(p => ((string)p!["t"]!, (string)p["s"]!)).ToList();
        Assert.Contains(("sup", "2"), parts);
        Assert.Contains(("name", "M"), parts);
        Assert.Equal("m²", (string?)line["unit"]);
        Assert.Equal(36, (double)line["si"]!);
        Assert.Equal("36.0 m²", (string?)line["display"]);
        Assert.Equal("m", (string?)json["values"]!["L"]!["unit"]);
        Assert.Equal(0, (int)json["errors"]!);
        var err = (JsonObject)((JsonArray)Run("x = 2 m + 1").ToJson()["lines"]!)[0]!;
        Assert.Equal("error", (string?)err["kind"]);
        Assert.Equal(9, (int)err["error"]!["column"]!);
    }

    /// <summary>The formulas without units the application has always read: the calculation language gives the same numbers.</summary>
    static readonly string[] Plain =
    [
        "1 + 2 * 3", "(1 + 2) * 3", "2 ^ 3 ^ 2", "-2 ^ 2", "10 % 3", "-7 % 3", "7 / 2", "1e3 + 2.5E-1", ".5 * 4",
        "width * 2 + height", "attr.width / 1000", "min(3; 1; 2)", "max(1, 5, 2)", "abs(-3.5)", "round(2.5)", "round(2.345; 2)",
        "round(7.3; 0.5)", "floor(-2.5)", "ceil(2.1)", "sqrt(16)", "sin(30)", "cos(60)", "tan(45)", "atan2(1; 1)",
        "if(width > 0.8; 1; 2)", "if(0; 1; 2)", "clamp(15; 0; 10)", "clamp(5; 10; 0)", "1 < 2", "2 <= 2", "3 > 4", "3 >= 3",
        "1 == 1", "1 != 2", "1 and 0", "1 or 0", "not 0", "not width", "pi * 2", "PI", "true + false", "sum(1; 2; 3)",
        "average(2; 4)", "count(1; 2; 3)", "width - -height", "+3", "2*pi*width", "height^2/8", "width*height/2",
        "if(width >= 0.9 and height < 4; width; height)",
    ];

    [Fact]
    public void Formulas_without_units_give_what_they_always_gave()
    {
        var names = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["width"] = 0.9, ["height"] = 3.2, ["attr.width"] = 1250 };
        foreach (var f in Plain)
        {
            var expected = Expr.Eval(f, n => names.TryGetValue(n, out var v) ? v : null);
            var got = CalcLines.EvalQuantity(f, n => names.TryGetValue(n, out var v) ? UnitValue.Plain(v) : null);
            Assert.True(got.Dim.IsNone, f);
            Assert.True(Math.Abs(expected - got.Si) < 1e-12, $"{f}: {expected} vs {got.Si}");
        }
    }

    [Fact]
    public void Formulas_elsewhere_read_no_units_as_before()
    {
        // Units are the calculation cells' own: a formula with one fails in parameters and live text as it always did.
        Assert.NotNull(Expr.TryEval("6 m", _ => null).Error);
        Assert.NotNull(Expr.TryEval("12 kN/m", _ => null).Error);
        Assert.Equal(1, Expr.Eval("10 % 3", _ => null));
        Assert.Equal("<6 m * 2>", LiveText.Formulas("{= 6 m * 2}", _ => null, null));
        Assert.Equal("12", LiveText.Formulas("{= 6 * 2}", _ => null, null));
    }

    [Fact]
    public void The_query_evaluates_a_cell_with_its_inputs()
    {
        var f = new Fixture();
        var r = (JsonObject)f.Session.Query("calc.evaluate", new JsonObject
        {
            ["source"] = "M = q·L²/8 | kNm",
            ["inputs"] = new JsonObject { ["q"] = new JsonObject { ["value"] = 12.0, ["unit"] = "kN/m" }, ["L"] = new JsonObject { ["si"] = 6.0, ["unit"] = "m" } },
        })!;
        Assert.Equal(0, (int)r["errors"]!);
        Assert.Equal(54000, (double)r["values"]!["M"]!["si"]!, 9);
        Assert.Equal("54.0 kNm", (string?)r["values"]!["M"]!["display"]);
        var lines = (JsonObject)f.Session.Query("calc.evaluate", new JsonObject { ["lines"] = new JsonArray("a = 2 m", "b = a * 3") })!;
        Assert.Equal(6, (double)lines["values"]!["b"]!["si"]!, 12);
    }
}
