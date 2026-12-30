using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The ground in a section (decision 3882): a terrain's cut is drawn as its line and a band of earth under it
/// (<c>sectionBand</c>, 1 m unless the terrain says otherwise; 0: its whole body down to its base, as before), so a cross-section
/// of a track or a road reads its build-up and a building section its basement, not a hatched block as deep as the ground's lowest
/// point asks. The band follows the line as it rises and falls; its bottom has no line; the area's ends keep theirs.
/// </summary>
public sealed class SectionGroundBandTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new CivilModule());
    static JsonArray P(params double[] v) => new([.. v.Select(x => (JsonNode)x)]);

    /// <summary>A terrain 40 × 40 m surveyed every 2 m, rising 0.2 m a metre along y from 0 at y = −20 (8 m at y = 20); its base 2 m under the lowest.</summary>
    static string Slope(Fixture f)
    {
        var pts = new JsonArray();
        for (var i = 0; i <= 20; i++) for (var j = 0; j <= 20; j++) pts.Add(P(i * 2.0 - 20, j * 2.0 - 20, 0.2 * j * 2.0));
        return (string)f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["depth"] = 2 })!["id"]!;
    }

    /// <summary>A section along y from (0, −10) to (0, 10), looking along −x: across the slope, the ground rising 4 m over it.</summary>
    static ViewDrawing Drawn(Fixture f)
    {
        var id = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = P(0, -10), ["end"] = P(0, 10), ["depth"] = 0.5 })!["id"]!;
        var (d, _, problem) = Views.Generate(f.Session.Reader, f.Model.Get(id)!);
        Assert.True(d != null, problem);
        return d!;
    }

    static double Area(IEnumerable<Vec2[]> loops) => Math.Abs(loops.Sum(l => Polygon2.SignedArea(l)));

    [Fact]
    public void A_terrains_cut_in_a_section_is_its_ground_line_and_a_band_of_earth_under_it()
    {
        var f = F();
        var t = Slope(f);
        var d = Drawn(f);
        var cut = d.Cuts.Where(c => c.Element == t).ToList();
        Assert.NotEmpty(cut);
        var pts = cut.SelectMany(c => c.Loops).SelectMany(l => l).ToList();
        // The ground over the 20 m runs from 2 m to 6 m; the band 1 m under it, so 1 to 6 m, not down to the base at −2 m.
        Assert.Equal(6, pts.Max(p => p.Y), 2);
        Assert.Equal(1, pts.Min(p => p.Y), 2);
        // A band 1 m deep along a 20 m line: about 20 m² (the slope's own run, not 20 m × the block's 4 to 8 m).
        Assert.InRange(Area(cut.SelectMany(c => c.Loops)), 19.5, 20.5);
        // The cut lines are its ground line and its two ends; none along the band's bottom.
        var cutLines = d.Lines.Where(l => l.Element == t && l.Role == LineRole.Cut).ToList();
        Assert.NotEmpty(cutLines);
        Assert.DoesNotContain(cutLines, l => (l.A.Y + l.B.Y) / 2 < 1.5 && Math.Abs(l.A.X - l.B.X) > 0.1);
        Assert.Contains(cutLines, l => Math.Abs(l.A.X - l.B.X) < 1e-6 && Math.Min(l.A.Y, l.B.Y) < 1.01);
    }

    [Fact]
    public void A_terrain_set_to_draw_all_its_earth_is_cut_down_to_its_base_as_before()
    {
        var f = F();
        var t = Slope(f);
        var e = f.Model.Get(t)!;
        f.Run("element.update", new JsonObject { ["id"] = t, ["attrs"] = new JsonObject { ["sectionBand"] = 0 } });
        Assert.Equal(0, f.Model.Get(t)!.NumOrNull("sectionBand"));
        var d = Drawn(f);
        var pts = d.Cuts.Where(c => c.Element == t).SelectMany(c => c.Loops).SelectMany(l => l).ToList();
        Assert.Equal(-2, pts.Min(p => p.Y), 2);
        _ = e;
    }

    [Fact]
    public void The_band_of_a_ground_that_steps_follows_its_line_down_the_step()
    {
        // Two bands from one area: a step 3 m down at x = 5 (an upright face, as a platform's cut leaves).
        var loop = new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 5), new Vec2(5, 5), new Vec2(5, 8), new Vec2(0, 8) };
        var band = Generator.Band([loop], 1)!.Value;
        // In-app reports #394–#395: the earth beside the upright face is drawn too, a band as wide as it is deep (x 4 to 5, from
        // the lower ground's band at 4 up to the top), so the band runs on unbroken down the step as the body does in 3D.
        Assert.Equal(5 * 1 + 5 * 1 + 1 * 3, Area(band.Loops), 6);
        Assert.Single(band.Loops);
        var ys = band.Loops.SelectMany(l => l).Select(p => p.Y).ToList();
        Assert.Equal(4, ys.Min(), 6);
        // The step's upright face is the ground's line all the way down to the lower ground: 8 to 5, though the band stops at 7.
        var face = band.Lines.Where(l => Math.Abs(l.A.X - 5) < 1e-9 && Math.Abs(l.B.X - 5) < 1e-9).ToList();
        Assert.Equal(3, face.Sum(l => Math.Abs(l.A.Y - l.B.Y)), 6);
        Assert.Equal(5, face.Min(l => Math.Min(l.A.Y, l.B.Y)), 6);
        // The ends stop at the band's bottom (0 → 8 at x = 0 drawn 7 to 8; x = 10 drawn 4 to 5).
        Assert.Equal(1, band.Lines.Where(l => Math.Abs(l.A.X) < 1e-9 && Math.Abs(l.B.X) < 1e-9).Sum(l => Math.Abs(l.A.Y - l.B.Y)), 6);
        // No line along the band's bottom (y 4 and 7), nor down the earth's inner side beside the step (x = 4).
        Assert.DoesNotContain(band.Lines, l => Math.Abs(l.A.Y - l.B.Y) < 1e-9 && (Math.Abs(l.A.Y - 4) < 1e-9 || Math.Abs(l.A.Y - 7) < 1e-9));
        Assert.DoesNotContain(band.Lines, l => Math.Abs(l.A.X - 4) < 1e-9 && Math.Abs(l.B.X - 4) < 1e-9);
    }

    /// <summary>
    /// In-app reports #394–#395: a platform that digs a pit 1.5 m deep with upright sides into flat ground. The 3D shows one body
    /// of earth round the pit; the section's band now does too: one area, the earth beside each side of the pit drawn down to the
    /// band under its floor, not two strips under the ground hanging apart from the band under the pit.
    /// </summary>
    [Fact]
    public void A_pit_dug_by_a_platform_is_cut_as_one_band_round_it()
    {
        var f = F();
        var pts = new JsonArray();
        for (var i = 0; i <= 20; i++) for (var j = 0; j <= 20; j++) pts.Add(P(i * 2.0 - 20, j * 2.0 - 20, 0));
        var t = (string)f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["depth"] = 4 })!["id"]!;
        f.Run("civil.addPlatform", new JsonObject { ["terrainId"] = t, ["x1"] = -5, ["y1"] = -4, ["x2"] = 5, ["y2"] = 4, ["elevation"] = -1.5 });
        var d = Drawn(f);
        var cut = d.Cuts.Where(c => c.Element == t).SelectMany(c => c.Loops).ToList();
        Assert.NotEmpty(cut);
        // The section runs along y through the pit (y −4 to 4, drawn at x 6 to 14: x is y + 10): ground at 0, the floor at −1.5.
        var pts2 = cut.SelectMany(l => l).ToList();
        Assert.Equal(0, pts2.Max(p => p.Y), 4);
        Assert.Equal(-2.5, pts2.Min(p => p.Y), 4);
        // Beside each side of the pit, between the ground's band (to −1) and the floor's (to −2.5): earth, as in 3D.
        bool Earth(double y, double z) => Polygon2.Inside([.. cut], new Vec2(y + 10, z));
        Assert.True(Earth(-4.5, -1.25));
        Assert.True(Earth(4.5, -1.25));
        Assert.True(Earth(-4.5, -2.2));
        // Farther from the pit, the band is still 1 m deep; the pit itself is empty.
        Assert.False(Earth(-8, -1.25));
        Assert.False(Earth(0, -1));
        Assert.True(Earth(0, -2));
        // The section sees between its ends (y −10 to 10): 1 m under the 12 m of ground outside the pit, 1 m under its 8 m floor,
        // and 1 m beside each 1.5 m side, down to the floor's band.
        Assert.Equal(12 * 1 + 8 * 1 + 2 * 1 * 1.5, Area(cut), 2);
        // The pit's sides are the ground's line, drawn from the ground to the floor.
        var sides = d.Lines.Where(l => l.Element == t && l.Role == LineRole.Cut && Math.Abs(l.A.X - l.B.X) < 1e-6 && Math.Abs(Math.Abs(l.A.X - 10) - 4) < 1e-4).ToList();
        Assert.Equal(2 * 1.5, sides.Sum(l => Math.Abs(l.A.Y - l.B.Y)), 3);
    }
}
