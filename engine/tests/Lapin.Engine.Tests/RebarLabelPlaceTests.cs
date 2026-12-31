using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A label's place is the view's (GitHub #334, #337; decisions 4750, 4751): the text's direction turned in one view leaves the
/// others as the bar's style has them; a string's text slides along its string or stands beside it, the string or a leader with a
/// shoulder reaching it.
/// </summary>
public class RebarLabelPlaceTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonArray Pens(JsonObject d) => (JsonArray)d["pens"]!;
    static JsonObject Mark(JsonObject d, string id) => (JsonObject)((JsonArray)d["marks"]!).First(m => (string?)m!["id"] == id)!;
    static JsonObject TextOf(JsonObject d, string text) => Pens(d).SelectMany(p => (p!["texts"] as JsonArray)?.OfType<JsonObject>() ?? []).FirstOrDefault(t => (string?)t["text"] == text) ?? throw new Xunit.Sdk.XunitException("no " + text + " in: " + string.Join(" | ", Pens(d).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? [])));
    static double Mm(JsonObject d) => (double)d["scale"]! / 1000;
    static (double X, double Y) XY(JsonNode? l) => ((double)l![0]!, (double)l[1]!);
    static List<((double X, double Y) A, (double X, double Y) B)> Thin(JsonObject d) =>
        Pens(d).Where(p => (string?)p!["layer"] == RebarShapes.AnnotationLayer && Math.Abs((double)p["width"]! - RebarLabels.LeaderWidth) < 1e-9)
            .SelectMany(p => (p!["segments"] as JsonArray ?? []).Chunk(4).Select(s => (((double)s[0]!, (double)s[1]!), ((double)s[2]!, (double)s[3]!)))).ToList();

    [Fact]
    public void A_bar_s_label_is_turned_in_one_view_and_its_other_views_keep_their_own()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var top = Beams.Top(f.Model, f.Model.Get(beam)!);
        var along = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, 0), ["end"] = new JsonArray(7, 0), ["scale"] = 50 })!["id"]!;
        // A bar along the beam in its longitudinal section, seen end on in a cross-section: its text horizontal in both views.
        var bar = (string)f.Run("rebar.add", new JsonObject { ["viewId"] = along, ["shape"] = "straight", ["at"] = new JsonArray(1, top - 0.36), ["params"] = new JsonObject { ["length"] = 4 }, ["diameter"] = 0.012 })!["id"]!;
        var across = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["across"] = beam, ["station"] = 2 })!["id"]!;
        Assert.Equal(beam, f.Model.Get(bar)!.Str("host"));
        const string text = "1Ø12 L=4000";
        Assert.Equal(0, (double)TextOf(Drawing(f, along), text)["angle"]!, 6);
        var seen = Drawing(f, across);
        Assert.Equal(0, (double)TextOf(seen, text)["angle"]!, 6);
        // The handle to turn it, past the text's end, and the bars' direction told for snapping.
        var label = (JsonObject)Mark(Drawing(f, along), bar)["data"]!["label"]!;
        Assert.Equal(0, (double)label["angle"]!, 6);
        Assert.Equal(0, (double)label["along"]!, 6);
        Assert.True(XY(label["turn"]).X > XY(label["at"]).X);
        // Turned in its own view (one undo step): there only.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["label"] = new JsonObject { ["direction"] = "angle:45" } });
        Assert.Equal(45, (double)TextOf(Drawing(f, along), text)["angle"]!, 6);
        Assert.Equal(0, (double)TextOf(Drawing(f, across), text)["angle"]!, 6);
        Assert.Equal("angle:45", (string?)((JsonObject)Mark(Drawing(f, along), bar)["data"]!["label"]!)["direction"]);
        // Turned in the cross-section by its own place on that view; an angle is kept as it reads (-90..90).
        f.Run("rebar.placeLabel", new JsonObject { ["viewId"] = across, ["owner"] = bar, ["key"] = "projection", ["direction"] = "angle:210" });
        Assert.Equal("{\"direction\":\"angle:30\"}", f.Model.Get(across)!.Attrs["rebarLabels"]![$"{bar}:projection"]!.ToJsonString());
        Assert.Equal(30, (double)TextOf(Drawing(f, across), text)["angle"]!, 6);
        Assert.Equal(45, (double)TextOf(Drawing(f, along), text)["angle"]!, 6);
        f.Session.Undo();
        Assert.Equal(0, (double)TextOf(Drawing(f, across), text)["angle"]!, 6);
        // Put back to the bar's own (null), and a direction that is none refused.
        f.Run("rebar.update", new JsonObject { ["id"] = bar, ["label"] = new JsonObject { ["direction"] = null } });
        Assert.Null(f.Model.Get(bar)!.Attrs["label"]);
        Assert.Throws<CommandException>(() => f.Run("rebar.update", new JsonObject { ["id"] = bar, ["label"] = new JsonObject { ["direction"] = "diagonal" } }));
    }

    [Fact]
    public void A_string_s_text_slides_along_it_the_string_drawn_on_under_it_or_stands_beside_it_on_a_shoulder()
    {
        var f = F();
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0), ["scale"] = 50 })!["id"]!;
        var run = (string)f.Run("rebar.addRun", new JsonObject { ["viewId"] = view, ["start"] = new JsonArray(1, 0.3), ["end"] = new JsonArray(3, 0.3), ["step"] = 0.2, ["params"] = new JsonObject { ["a"] = 0.25, ["b"] = 0.4 } })!["id"]!;
        const string text = "11Ø8/200";
        var d = Drawing(f, view);
        var mm = Mm(d);
        var y = (double)TextOf(d, text)["y"]!;
        var lines = Thin(d).Count;
        var s = (JsonObject)((JsonObject)Mark(d, run)["data"]!["label"]!)["string"]!;
        Assert.Equal((1, 0), XY(s["along"]));
        Assert.Equal(0, (double)s["slide"]!);
        // Slid 10 mm on paper to the right: still on the string, the line under it unchanged (2 m long, the text within it).
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["label"] = new JsonObject { ["slide"] = 10 } });
        d = Drawing(f, view);
        Assert.Equal(2 + 10 * mm, (double)TextOf(d, text)["x"]!, 9);
        Assert.Equal(y, (double)TextOf(d, text)["y"]!, 9);
        Assert.Equal(lines, Thin(d).Count);
        // Past the string's end: the string drawn on under the text's far end.
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["label"] = new JsonObject { ["slide"] = 40 } });
        d = Drawing(f, view);
        Assert.Equal(lines + 1, Thin(d).Count);
        var on = Thin(d).Single(l => Math.Abs(l.A.X - 3) < 1e-9 && Math.Abs(l.A.Y - l.B.Y) < 1e-9 && l.B.X > 3);
        Assert.Equal(2 + 40 * mm + 8 * 2.5 * 0.3 * mm, on.B.X, 9);
        // Beside it: the text from its point, horizontal, on a shoulder as long as it, a leader from the string's nearest point.
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["label"] = new JsonObject { ["slide"] = null, ["text"] = new JsonArray(4, -1) } });
        d = Drawing(f, view);
        var t = TextOf(d, text);
        Assert.Equal(4, (double)t["x"]!, 9);
        Assert.Equal(-1 + 1 * mm, (double)t["y"]!, 9);
        Assert.Equal("start", (string?)t["anchor"]);
        var shoulder = Thin(d).Single(l => Math.Abs(l.A.X - 4) < 1e-9 && Math.Abs(l.A.Y + 1) < 1e-9 && Math.Abs(l.B.Y + 1) < 1e-9);
        Assert.Equal(4 + 2 * 8 * 2.5 * 0.3 * mm, shoulder.B.X, 9);
        Assert.Contains(Thin(d), l => Math.Abs(l.B.X - 4) < 1e-9 && Math.Abs(l.B.Y + 1) < 1e-9 && Math.Abs(l.A.X - 3) < 1e-9);
        var label = (JsonObject)Mark(d, run)["data"]!["label"]!;
        Assert.Equal((4, -1), XY(label["text"]));
        // Turned there, and back on the string with null.
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["label"] = new JsonObject { ["direction"] = "angle:90" } });
        Assert.Equal(90, (double)TextOf(Drawing(f, view), text)["angle"]!, 6);
        f.Run("rebar.updateRun", new JsonObject { ["id"] = run, ["label"] = new JsonObject { ["text"] = null, ["direction"] = null } });
        Assert.Equal(2, (double)TextOf(Drawing(f, view), text)["x"]!, 9);
        Assert.Null(f.Model.Get(run)!.Attrs["label"]);
    }

    [Fact]
    public void A_generated_string_s_text_is_slid_on_its_view_only()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = f.Model.RelatingOf(beam, IfcClass.RelDefinesByType)!.Id, ["enabled"] = true, ["step"] = 0.15 });
        var along = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, -2), ["end"] = new JsonArray(7, -2), ["scale"] = 50 })!["id"]!;
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, -3), ["end"] = new JsonArray(7, -3), ["scale"] = 50 })!["id"]!;
        const string text = "41Ø8/150";
        var x0 = (double)TextOf(Drawing(f, along), text)["x"]!;
        f.Run("rebar.placeLabel", new JsonObject { ["viewId"] = along, ["owner"] = beam, ["key"] = "stirrups", ["slide"] = -30 });
        var d = Drawing(f, along);
        Assert.Equal(x0 - 30 * Mm(d), (double)TextOf(d, text)["x"]!, 9);
        Assert.Equal(x0, (double)TextOf(Drawing(f, other), text)["x"]!, 9);
    }
}
