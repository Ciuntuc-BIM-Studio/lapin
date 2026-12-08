using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Studio;
using Lapin.Wood;

namespace Lapin.Engine.Tests;

/// <summary>
/// Headers of any section (in-app report #150, decisions 2120–2124): a 38 × 89 wall with its own header sections, a header
/// wider than the core fitted with a plain warning, and the project's own sections offered in every list.
/// </summary>
public class WoodHeaderSectionTests
{
    static readonly FrameSpec Stud38 = FrameSpec.Nordic with
    {
        StudSection = "38x89 mm",
        Openings =
        [
            new(0.9, 1, 1, new("solid", "38x184 mm", 2), 1),
            new(99, 2, 2, new("solid", "38x235 mm", 2), 2),
        ],
    };

    static Framing.Result Sample(FrameSpec spec, params Framing.Hole[] holes)
    {
        var d = spec.Stud.D;
        return Framing.Layout(spec, 0, 6, _ => 2.7, [], -d / 2, d / 2, holes, 0);
    }

    [Fact]
    public void A_38x89_wall_takes_its_own_header_sections_whole_with_no_warning()
    {
        var r = Sample(Stud38, new Framing.Hole("W", 1.7, 0.9, 1.2, 1.3, false));
        Assert.Null(Stud38.Problem());
        var headers = r.Members.Where(m => m.Role == "header").ToList();
        Assert.Equal(2, headers.Count);
        Assert.All(headers, m => Assert.Equal("38x235 mm", m.Section));
        // Two 38 mm plies side by side, centred in the 89 mm core.
        Assert.Equal(-0.038, headers.Min(m => m.Y0), 6);
        Assert.Equal(0.038, headers.Max(m => m.Y1), 6);
        Assert.Equal(0.235, headers[0].Z1 - headers[0].Z0, 6);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void A_header_wider_than_the_core_is_fitted_to_the_plies_the_core_holds_and_said_plainly()
    {
        // The built-in bands (2 × 45 mm plies) in a 38 × 89 wall: 90 mm in 89 mm.
        var spec = FrameSpec.Nordic with { StudSection = "38x89 mm" };
        var r = Sample(spec, new Framing.Hole("W", 1.7, 0.9, 1.2, 1.3, false));
        var headers = r.Members.Where(m => m.Role == "header").ToList();
        var one = Assert.Single(headers);
        Assert.True(one.Y0 >= -0.0445 - 1e-9 && one.Y1 <= 0.0445 + 1e-9);
        var w = Assert.Single(r.Warnings);
        Assert.Equal("W: 2 plies of 45 mm (90 mm) do not fit in the 89 mm core; laid as 1. Pick a narrower header section or fewer plies.", w);
        // A single ply wider than the core stays one ply, centred, and is said too.
        var wide = spec with { Openings = [new(99, 1, 1, new("glulam", "115x360 mm", 1), 1)] };
        var g = Sample(wide, new Framing.Hole("W", 1.7, 0.9, 1.2, 1.3, false));
        var glulam = Assert.Single(g.Members, m => m.Role == "header");
        Assert.Equal(0, (glulam.Y0 + glulam.Y1) / 2, 9);
        Assert.Contains(g.Warnings, x => x == "W: the 115 mm header is wider than the 89 mm core. Pick a narrower header section.");
    }

    [Fact]
    public void The_Nordic_default_in_its_own_core_is_unchanged()
    {
        var r = Sample(FrameSpec.Nordic, new Framing.Hole("W", 1.7, 0.9, 1.2, 1.3, false));
        Assert.Equal(2, r.Members.Count(m => m.Role == "header"));
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void The_project_s_own_sections_are_offered_after_the_presets_each_once()
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var type = Walls.TypeOf(f.Model, wall)!.Id;
        JsonArray Sections() => (JsonArray)f.Session.Query("wood.sections", new JsonObject())!;
        Assert.Equal(FrameSpec.Sections, Sections().Select(x => (string)x!));

        // A user's sections, saved on the type: studs and headers.
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = Stud38.ToJson() });
        f.Run("wood.setOpeningFrame", new JsonObject { ["id"] = window, ["rule"] = new JsonObject { ["header"] = new JsonObject { ["kind"] = "lvl", ["section"] = "38x286 mm", ["plies"] = 2 } } });
        var s = Sections().Select(x => (string)x!).ToList();
        Assert.Equal(FrameSpec.Sections, s.Take(FrameSpec.Sections.Length));
        Assert.Equal(["38x89 mm", "38x184 mm", "38x235 mm", "38x286 mm"], s.Skip(FrameSpec.Sections.Length));
        Assert.Equal("38x286 mm", (string)((JsonObject)f.Session.Query("wood.opening", new JsonObject { ["id"] = window })!)["rule"]!["header"]!["section"]!);

        // A preset written another way is not offered twice; a section that is not one is refused.
        var e = Assert.ThrowsAny<Exception>(() => f.Run("wood.setOpeningFrame", new JsonObject { ["id"] = window, ["rule"] = new JsonObject { ["header"] = new JsonObject { ["kind"] = "solid", ["section"] = "38 by 89", ["plies"] = 2 } } }));
        Assert.Contains("is not a header", e.Message);
        f.Run("wood.setOpeningFrame", new JsonObject { ["id"] = window, ["rule"] = new JsonObject { ["header"] = new JsonObject { ["kind"] = "solid", ["section"] = "4.5x19.5 cm", ["plies"] = 2 } } });
        Assert.DoesNotContain("4.5x19.5 cm", Sections().Select(x => (string)x!));
    }
}
