using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app idea #306: a platform picked on its own over its terrain (its outline in 3D, an area of kind "over" in plan, on its
/// terrain's storey), and its own cut and fill against the ground, the terrain's numbers for it, worked out by hand here.
/// </summary>
public class PlatformEarthworkTests
{
    static Fixture F() => new(new Lapin.Architecture.ArchitectureModule(), new CivilModule());

    /// <summary>A plane rising 0.2 m per metre in x (z = 0.2 x, so 0 → 2 m under a platform from x = 0 to 10), surveyed every 5 m from −20 to 30.</summary>
    static string Ramp(Fixture f)
    {
        var lines = new List<string>();
        for (var x = -20; x <= 30; x += 5) for (var y = -20; y <= 30; y += 5) lines.Add($"{x} {y} {0.2 * x}");
        return (string)f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["text"] = string.Join("\n", lines), ["datum"] = 0, ["depth"] = 1 })!["id"]!;
    }

    static (double Cut, double Fill, double Net) Works(Fixture f, string pad)
    {
        var set = f.Session.Quantities(pad).Single(q => q.Name == "Lapin_EarthworkQuantities");
        double Q(string n) => set.Quantities.Single(x => x.Name == n).Value;
        return (Q("CutVolume"), Q("FillVolume"), Q("NetVolume"));
    }

    [Fact]
    public void A_flat_10_by_10_platform_at_1_m_over_ground_rising_0_to_2_m_cuts_25_and_fills_25_cubic_metres()
    {
        var f = F();
        var t = Ramp(f);
        var pad = (string)f.Run("civil.addPlatform", new JsonObject { ["terrainId"] = t, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 10, ["elevation"] = 1.0 })!["id"]!;
        // Plumb sides: over x 5–10 the ground stands 0.2 x − 1 above it, ∫ (0.2 x − 1) dx · 10 = 2.5 · 10 = 25 m³ cut;
        // over x 0–5 it lies as far below, 25 m³ filled; net 0.
        var (cut, fill, net) = Works(f, pad);
        Assert.Equal(25, cut, 4);
        Assert.Equal(25, fill, 4);
        Assert.Equal(0, net, 4);
        // The same numbers as the terrain's set for it.
        var onTerrain = f.Session.Quantities(t).Single(q => q.Name == "Lapin_EarthworkQuantities" && q.Part == "pad:" + pad);
        Assert.Equal(cut, onTerrain.Quantities.Single(x => x.Name == "CutVolume").Value, 9);
        Assert.Equal(fill, onTerrain.Quantities.Single(x => x.Name == "FillVolume").Value, 9);
        // Raised to 1.5: cut over x 7.5–10, ½ · 2.5 · 0.5 · 10 = 6.25 m³; fill ∫0..7.5 (1.5 − 0.2 x) dx · 10 = 5.625 · 10 = 56.25 m³.
        f.Run("civil.updatePlatform", new JsonObject { ["id"] = pad, ["elevation"] = 1.5 });
        (cut, fill, net) = Works(f, pad);
        Assert.Equal(6.25, cut, 4);
        Assert.Equal(56.25, fill, 4);
        Assert.Equal(-50, net, 4);
    }

    [Fact]
    public void With_1_in_2_batters_the_cut_and_the_fill_take_in_the_slopes_to_the_ground_and_the_mitred_corners()
    {
        var f = F();
        var t = Ramp(f);
        var pad = (string)f.Run("civil.addPlatform", new JsonObject { ["terrainId"] = t, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 10, ["elevation"] = 1.0 })!["id"]!;
        f.Run("civil.updatePlatform", new JsonObject { ["id"] = pad, ["cutSlope"] = 2, ["fillSlope"] = 2 });
        // The cut, by hand (h: the ground over the platform's level, the batter rising 1 m in 2):
        //   inside, plumb as before:                                   25
        //   past x = 10, the ground 1 + 0.2 d over it, the batter d / 2:
        //     it meets the ground at d = 10/3, ∫ (1 − 0.3 d) dd · 10 = 5/3 · 10   = 50/3
        //   past y = 0 and y = 10 for x 5–10, the ground level along y: a triangle h · 2h / 2 = h², h = 0.2 x − 1,
        //     ∫5..10 h² dx = 5/3, twice                                    = 10/3
        //   the two mitred corners past x = 10: ∫∫ (1 + 0.2 dx − max(dx, dy) / 2)⁺ = 50/27 + 10/9 = 80/27, twice = 160/27
        //   25 + 50/3 + 10/3 + 160/27 = 1375/27 ≈ 50.926 m³. The fill mirrors it (the ground falling as it rises): the same.
        var (cut, fill, net) = Works(f, pad);
        Assert.Equal(1375.0 / 27, cut, 3);
        Assert.Equal(1375.0 / 27, fill, 3);
        Assert.Equal(0, net, 3);
    }

    [Fact]
    public void A_platform_is_on_its_terrain_s_storey_with_an_area_a_click_takes_over_the_terrain_and_its_outline_in_space()
    {
        var f = F();
        var t = Ramp(f);
        var diff = f.RunDiff("civil.addPlatform", new JsonObject { ["terrainId"] = t, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 10, ["elevation"] = 1.0 });
        var pad = diff.Render.Single(r => r.Type == IfcClass.EarthworksCut);
        // Never contained itself, it is drawn and picked on its terrain's storey.
        Assert.Null(Spatial.StoreyOf(f.Model, pad.NodeId));
        Assert.Equal(f.Storey, pad.StoreyId);
        // In plan: one closed area of kind "over" (never drawn, taken before the terrain's lines), its outline.
        var over = Assert.Single(pad.Plan);
        Assert.Equal(Terrains.OverKind, over.Kind);
        Assert.True(over.Closed);
        Assert.Equal(8, over.Points.Length);
        // No body: the terrain is levelled by it, drawn once. Its outline in space, closed, at its elevation.
        Assert.Empty(pad.Parts ?? []);
        Assert.NotNull(pad.Lines);
        Assert.Equal(4 * 6, pad.Lines!.Length);
        for (var k = 2; k < pad.Lines.Length; k += 3) Assert.Equal(1.0, pad.Lines[k], 6);
        // The terrain still draws the platform's outline in its own plan (what plans and sheets print is unchanged).
        Assert.Contains(f.Session.Geometry(t)!.Plan!, p => p.Kind == "heavy" && p.Closed);
        // The area is the platform's, not the terrain's.
        Assert.Null(f.Session.Geometry(t)!.Plan!.FirstOrDefault(p => p.Kind == Terrains.OverKind));
    }
}
