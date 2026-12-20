using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// A lintel's side is cut out of the core a millimetre wider only where it lies on a face of the wall (decision 4107): in a
/// wall whose thickness varies along its length, a side that only shares a face's place at the wall's drawn start is inside
/// the wall, and padding it took a millimetre of core beside the lintel that nothing filled.
/// </summary>
public class TaperedLintelCutTests
{
    [Fact]
    public void A_lintel_inside_a_tapered_wall_takes_no_more_core_than_itself()
    {
        var f = new Fixture();
        // One layer of brick, 0.25 m thick at its start and 0.50 m at its end, 5 m long, a window in its middle (the reviewer's case).
        // Its lintels cast 0.25 m wide, centred: at the start as wide as the wall, their sides on its faces; along it, inside.
        var type = f.Type("Brick 250", ("Brick", 0.25, true));
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = (LintelRule.Default with { Mode = "cast", Width = 0.25 }).ToJson() });
        var w = f.Wall(0, 0, 5, 0, type, height: 2.5);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(w), ["attrs"] = new JsonObject { [WallWedge.Key] = 0.5 } });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = w, ["along"] = 2.5 });
        var parts = f.Session.Geometry(w)!.Parts;
        Assert.Contains(parts, p => p.Key?.Contains("lintel") == true || p.Name.Contains("intel"));
        // What the wall's parts hold: the tapered prism less the window's hole, nothing more taken out.
        var o = Assert.Single(Openings.PlacedOn(f.Session.Model, w));
        var (ww, wh) = (o.Width, o.Height);
        Assert.True(ww > 0.3 && wh > 0.3);
        double Thick(double x) => 0.25 + 0.05 * x;
        var gross = 5 * 2.5 * (Thick(0) + Thick(5)) / 2;
        var hole = ww * wh * Thick(2.5);
        Assert.Equal(gross - hole, parts.Sum(p => Measure.Volume(p.Solid)), 5);
    }
}
