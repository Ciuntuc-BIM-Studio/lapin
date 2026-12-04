using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Complex line types (forum topic 372, decision 1110; docs/plan-complex-line-types.md): AutoCAD's text and shape elements read
/// from a .lin file (acadiso.lin's GAS_LINE, HOT_WATER_SUPPLY, BATTING and ZIGZAG, after AutoCAD's documented syntax) and written
/// back; the pattern laid along a straight line, round a polyline's corner and along an arc; drafted lines and the standards file
/// carrying them; line types of dashes alone drawn exactly as before.
/// </summary>
public sealed class ComplexLineTypeTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    // acadiso.lin (mm), as AutoCAD documents them; and one shape no AutoCAD has.
    const string Acadiso = """
        *GAS_LINE,Gas line ----GAS----GAS----GAS----GAS----GAS----GAS--
        A,12.7,-5.08,["GAS",STANDARD,S=2.54,R=0.0,X=-2.54,Y=-1.27],-6.35
        *HOT_WATER_SUPPLY,Hot water supply ---- HW ---- HW ---- HW ----
        A,12.7,-5.08,["HW",STANDARD,S=2.54,R=0.0,X=-2.54,Y=-1.27],-5.08
        *BATTING,Batting SSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSS
        A,.0001,-2.54,[BAT,ltypeshp.shx,x=-2.54,s=-2.54],-5.08,[BAT,ltypeshp.shx,r=180,x=2.54,s=2.54],-2.54
        *ZIGZAG,Zig zag /\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/\/
        A,.0001,-5.08,[ZIG,ltypeshp.shx,x=-5.08,s=5.08],-10.16,[ZIG,ltypeshp.shx,r=180,x=5.08,s=5.08],-5.08
        *FENCELINE1,Fenceline circle ----0-----0----0-----0----0-----0--
        A,6.35,-2.54,[CIRC1,ltypeshp.shx,x=-2.54,s=2.54],-2.54,25.4
        *MINE,A shape of the office's
        A,10,-3,[SQUIGGLE,office.shx,s=2],-3
        """;

    [Fact]
    public void A_lin_file_keeps_texts_and_maps_autocad_s_own_shapes()
    {
        var read = LinFile.Parse(Acadiso, 1);
        Assert.Equal(["GAS_LINE", "HOT_WATER_SUPPLY", "BATTING", "ZIGZAG", "FENCELINE1", "MINE"], read.Select(r => r.Name).ToArray());

        var gas = read[0];
        Assert.Equal([12.7, 11.43], gas.Dashes);
        var text = Assert.Single(gas.Elements!);
        Assert.Equal(("text", "GAS", 17.78, 2.54, -2.54, -1.27, "relative"), (text.Kind, text.Text, text.At, text.Size, text.X, text.Y, text.Rotate));

        var hw = read[1];
        Assert.Equal([12.7, 10.16], hw.Dashes);
        Assert.Equal("HW", Assert.Single(hw.Elements!).Text);

        // BATTING and ZIGZAG: runs along the whole line, no dashes.
        var batting = Assert.Single(read[2].Elements!);
        Assert.Empty(read[2].Dashes);
        Assert.Equal(("batting", 10.16), (batting.Kind, batting.Size));
        var zig = Assert.Single(read[3].Elements!);
        Assert.Equal(("zigzag", 5.08, 10.16), (zig.Kind, zig.Size, zig.Length!.Value));

        Assert.Equal(("circle", 34.29, 2.54), (read[4].Elements![0].Kind, read[4].Elements![0].At, read[4].Elements![0].Size));

        // A shape Lapin has no drawing for: named, its type kept as its dashes.
        Assert.Equal(["SQUIGGLE"], read[5].Unknown);
        Assert.Null(read[5].Elements);
        Assert.Equal([10, 6], read[5].Dashes);

        // In inches (acad.lin), the text's height and offsets too.
        var inch = LinFile.Parse("*GAS_LINE,Gas\nA,.5,-.2,[\"GAS\",STANDARD,S=.1,U=0.0,X=-0.1,Y=-.05],-.25", 25.4)[0];
        Assert.Equal((2.54, -2.54, -1.27, "upright"), (inch.Elements![0].Size, inch.Elements[0].X, inch.Elements[0].Y, inch.Elements[0].Rotate));

        // Written and read again: the same patterns, texts and runs.
        var again = LinFile.Parse(LinFile.Write(read.Select(r => r.Def(r.Name))), 1);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(read[i].Dashes, again[i].Dashes);
            Assert.Equal(read[i].Elements!.Select(e => e.ToJson().ToJsonString()), again[i].Elements!.Select(e => e.ToJson().ToJsonString()));
        }
        Assert.Contains("[\"GAS\",STANDARD,S=2.54,R=0,X=-2.54,Y=-1.27]", LinFile.Write([read[0].Def("GAS_LINE")]));
        Assert.Contains("[ZIG,ltypeshp.shx,", LinFile.Write([read[3].Def("ZIGZAG")]));
    }

    [Fact]
    public void Dashes_and_texts_are_laid_along_a_straight_line_each_text_readable()
    {
        var gas = LinFile.Parse(Acadiso, 1)[0].Def("GAS_LINE");
        var laid = LinePatterns.Lay([new Vec2(0, 0), new Vec2(100, 0)], gas, 1);
        // Dashes as strokes: 0–12.7, 24.13–36.83…
        Assert.Equal(new Vec2(0, 0), laid.Strokes[0][0]);
        Assert.Equal(12.7, laid.Strokes[0][^1].X, 6);
        Assert.Equal(24.13, laid.Strokes[1][0].X, 6);
        Assert.Equal(5, laid.Strokes.Count);
        // A text per repeat, from 17.78 − 2.54 along, its baseline 1.27 under the line.
        Assert.Equal(4, laid.Texts.Count);
        Assert.Equal(15.24, laid.Texts[0].At.X, 6);
        Assert.Equal(-1.27, laid.Texts[0].At.Y, 6);
        Assert.Equal(("GAS", 0.0, "start"), (laid.Texts[0].Text, laid.Texts[0].Angle, laid.Texts[0].Anchor));

        // Drawn right to left: the text turned over on its footprint, still reading left to right.
        var back = LinePatterns.Lay([new Vec2(100, 0), new Vec2(0, 0)], gas, 1);
        Assert.All(back.Texts, t => Assert.True(Lapin.Drawing.Views.Turning.Readable(t.Angle)));
        Assert.Equal("end", back.Texts[0].Anchor);
        Assert.Equal(100 - 15.24, back.Texts[0].At.X, 6);
        Assert.Equal(-1.27, back.Texts[0].At.Y, 6);

        // A zigzag: whole cycles, from the line and back to it at both ends, its peaks half its width across.
        var zig = LinePatterns.Builtin.Single(b => b.Name == "zigzag") with { Elements = [new LineElement("zigzag", Size: 2, Length: 10)] };
        var z = Assert.Single(LinePatterns.Lay([new Vec2(0, 0), new Vec2(98, 0)], zig, 1).Strokes);
        Assert.Equal(new Vec2(0, 0), z[0]);
        Assert.Equal(98, z[^1].X, 9); Assert.Equal(0, z[^1].Y, 9);
        Assert.Equal(1, z.Max(p => p.Y), 9);
        Assert.Equal(31, z.Count);

        // At 1:100 (0.1 m a paper mm): the same pattern ten times larger in metres.
        var scaled = LinePatterns.Lay([new Vec2(0, 0), new Vec2(10, 0)], gas, 0.1);
        Assert.Equal(1.524, scaled.Texts[0].At.X, 6);
        Assert.Equal(2.54, scaled.Texts[0].Height);
    }

    [Fact]
    public void A_band_turns_a_polyline_s_corner_and_a_wave_follows_an_arc()
    {
        var band = new LineTypeDef("wp", "wp", []) { Elements = [new LineElement("band", Size: 2, Length: 10)] };
        var laid = LinePatterns.Lay([new Vec2(0, 0), new Vec2(50, 0), new Vec2(50, 50)], band, 1);
        // Its left edge goes through the inner corner, its right through the outer one: mitred, unbroken.
        Assert.Contains(laid.Strokes[0], p => (p - new Vec2(49, 1)).Length < 1e-9);
        Assert.Contains(laid.Strokes[1], p => (p - new Vec2(51, -1)).Length < 1e-9);
        Assert.Equal(new Vec2(49, 50), laid.Strokes[0][^1]);
        // Ten cycles over 100 mm, each half filled.
        Assert.Equal(10, laid.Fills.Count);

        // A wave round a quarter circle's chords: every point within its half width of the arc.
        var arc = Chords.Arc(new Vec2(0, 0), 40, 0, Math.PI / 2);
        var wave = new LineTypeDef("w", "w", []) { Elements = [new LineElement("wave", Size: 2, Length: 5)] };
        var w = Assert.Single(LinePatterns.Lay(arc, wave, 1).Strokes);
        Assert.All(w, p => Assert.InRange(p.Length, 40 - 1.01, 40 + 1.01));
        Assert.True(w.Count > 100);

        // Batting: the BATT hatch's loops, between faces 5 either side of the line.
        var batt = LinePatterns.Lay([new Vec2(0, 0), new Vec2(100, 0)], LinePatterns.Builtin.Single(b => b.Name == "batting"), 1);
        Assert.True(batt.Strokes.Count >= 8);
        Assert.All(batt.Strokes.SelectMany(s => s), p => Assert.InRange(p.Y, -5.0001, 5.0001));

        // An element's plan lines in no order chain into one line round its corner.
        var chained = Assert.Single(LinePatterns.Chain([(new Vec2(10, 0), new Vec2(10, 10)), (new Vec2(0, 0), new Vec2(10, 0))]));
        Assert.Equal(3, chained.Count);
    }

    static List<JsonObject> Pens(Fixture f, string view) =>
        [.. f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!["pens"]!.AsArray().OfType<JsonObject>()];

    [Fact]
    public void A_drafted_line_draws_its_complex_type_and_one_of_dashes_alone_as_before()
    {
        var f = F();
        f.Run("standards.importLin", new JsonObject { ["text"] = Acadiso });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "P-GAS", ["lineType"] = "GAS_LINE" });
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-DASH", ["lineType"] = "dashed" });
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-INS", ["lineType"] = "batting" });
        JsonObject Line(double y) => new() { ["type"] = "line", ["a"] = new JsonArray(0, y), ["b"] = new JsonArray(10, y) };
        f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["layer"] = "P-GAS", ["shapes"] = new JsonArray(Line(0)) });
        f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["layer"] = "A-DASH", ["shapes"] = new JsonArray(Line(2)) });
        f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["layer"] = "A-INS", ["shapes"] = new JsonArray(Line(4)) });
        var pens = Pens(f, plan);

        // Dashes alone: one segment, the renderer's dashes, as before.
        var dashed = pens.Single(p => (string?)p["layer"] == "A-DASH");
        Assert.Equal([3, 1.5], dashed["dash"]!.AsArray().Select(x => (double)x!).ToArray());
        Assert.Equal(4, dashed["segments"]!.AsArray().Count);

        // GAS_LINE at 1:100: its dashes as strokes, its texts on the drawing.
        var gas = pens.Single(p => (string?)p["layer"] == "P-GAS");
        Assert.Null(gas["dash"]);
        Assert.True(gas["segments"]!.AsArray().Count / 4 >= 4);
        Assert.Contains(pens, p => p["texts"] is JsonArray t && t.Any(x => (string?)x!["text"] == "GAS"));
        // Batting: loops, no dashes.
        var ins = pens.Single(p => (string?)p["layer"] == "A-INS");
        Assert.Null(ins["dash"]);
        Assert.True(ins["segments"]!.AsArray().Count / 4 > 50);

        // DXF: the laid lines and the text go out as themselves; the dashed layer keeps its dashes.
        var dxf = System.Text.Encoding.Latin1.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!));
        Assert.Contains("GAS", dxf);
        Assert.Contains("A-INS", dxf);
        Assert.Contains("\nLAPIN1\n", dxf);
    }

    [Fact]
    public void An_object_style_lays_a_complex_type_along_an_element_s_lines()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        f.Wall(6, 0, 6, 4);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var before = Pens(f, plan).Where(p => (string?)p["layer"] == "CUT").Sum(p => p["segments"]!.AsArray().Count);
        f.Run("view.objectStyle", new JsonObject { ["category"] = "walls", ["role"] = "cut", ["spec"] = new JsonObject { ["pattern"] = "zigzag" } });
        var cut = Pens(f, plan).Where(p => (string?)p["layer"] == "CUT").ToList();
        Assert.All(cut, p => Assert.Null(p["dash"]));
        Assert.True(cut.Sum(p => p["segments"]!.AsArray().Count) > 10 * before);
    }

    [Fact]
    public void A_complex_line_type_is_made_in_lapin_and_goes_to_another_project_in_the_standards_file()
    {
        var a = F();
        a.Run("standards.setLineType", new JsonObject
        {
            ["name"] = "Gas main", ["dashes"] = new JsonArray(12, 8),
            ["elements"] = new JsonArray(new JsonObject { ["kind"] = "text", ["text"] = "G", ["at"] = 14, ["size"] = 2.5, ["y"] = -1.25 }),
        });
        a.Run("standards.setLineType", new JsonObject { ["name"] = "Membrane", ["dashes"] = new JsonArray(), ["elements"] = new JsonArray(new JsonObject { ["kind"] = "band", ["size"] = 1.5, ["length"] = 6 }) });
        Assert.Throws<CommandException>(() => a.Run("standards.setLineType", new JsonObject { ["name"] = "Bad", ["dashes"] = new JsonArray() }));
        Assert.Throws<CommandException>(() => a.Run("standards.setLineType", new JsonObject { ["name"] = "Bad", ["dashes"] = new JsonArray(), ["elements"] = new JsonArray(new JsonObject { ["kind"] = "squiggle" }) }));
        var mine = DraftingResources.Book(a.Model).LineTypes!;
        Assert.Equal("G", mine.Single(l => l.Name == "Gas main").Elements![0].Text);
        // The editor's preview: laid as it prints.
        var preview = a.Session.Query("standards.lineTypePreview", new JsonObject { ["name"] = "Gas main", ["length"] = 60 })!;
        Assert.Equal(3, preview["texts"]!.AsArray().Count);
        Assert.Equal(6, a.Session.Query("standards.lineTypePreview", new JsonObject { ["name"] = "Membrane", ["length"] = 36 })!["fills"]!.AsArray().Count);

        var text = (string)a.Session.Query("standards.export", new JsonObject { ["name"] = "Office" })!["text"]!;
        var b = F();
        b.Run("standards.importFrom", new JsonObject { ["text"] = text });
        var theirs = DraftingResources.Book(b.Model).LineTypes!;
        Assert.Equal(mine.Select(l => Standards.LineTypeJson(l).ToJsonString()), theirs.Select(l => Standards.LineTypeJson(l).ToJsonString()));
        // Read again: the same, nothing to ask.
        var read = b.Session.Query("standards.readPack", new JsonObject { ["text"] = text })!["entries"]!.AsArray().OfType<JsonObject>();
        Assert.All(read.Where(e => (string?)e["kind"] == "lineType"), e => Assert.True((bool)e["same"]!));
        // And as a .lin file: the text in AutoCAD's syntax, read back the same.
        var lin = (string)a.Session.Query("standards.exportLin", new JsonObject())!["text"]!;
        var back = LinFile.Parse(lin, 1).Single(l => l.Name == "Gas main");
        Assert.Equal("G", back.Elements![0].Text);
        Assert.Equal(14, back.Elements[0].At, 6);
        // Lapin's own complex types are offered with the others.
        var builtin = a.Session.Query("standards.lineTypes", new JsonObject())!["builtin"]!.AsArray().Select(x => (string)x!["name"]!).ToList();
        Assert.Contains("batting", builtin); Assert.Contains("waterproofing", builtin); Assert.Contains("zigzag", builtin);
    }
}
