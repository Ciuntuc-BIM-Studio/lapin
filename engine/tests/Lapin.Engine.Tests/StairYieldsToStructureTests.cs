using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #227 (decision 1125): a concrete stair whose waist slab runs up into the beam that carries it was drawn through the
/// beam's cut, its sloped soffit and its outline crossing the beam, with a line between the two concretes. A stair (and a ramp) now
/// takes part in the cut order under walls (50): the beam, a floor, a wall, a column cut it back, so its body stops at their faces,
/// a section draws the meeting as one material when it is theirs (the line kept when it is not), and the concrete is measured once.
/// </summary>
public sealed class StairYieldsToStructureTests
{
    const double BeamW = 0.25, BeamD = 0.4, BeamLength = 6;

    static Fixture TwoStoreys()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 });
        return f;
    }

    /// <summary>The default concrete stair (reinforced concrete), climbing along +x from the origin to the floor at 3 m.</summary>
    static string Stair(Fixture f)
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = StairSpec.Default().ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
    }

    /// <summary>A 25 × 40 beam across the stair (along y) at <paramref name="x"/>, its top at the floor above (3 m).</summary>
    static string Beam(Fixture f, double x, string material)
    {
        var bt = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = BeamW, ["depth"] = BeamD }, ["material"] = material })!["id"]!;
        return (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x, ["y1"] = -BeamLength / 2, ["x2"] = x, ["y2"] = BeamLength / 2, ["typeId"] = bt })!["id"]!;
    }

    static ElementGeometry G(Fixture f, string id) => f.Session.Geometry(id)!;
    static double Vol(Fixture f, string id, string? key = null) => G(f, id).Parts.Where(p => key == null || p.Key == key).Sum(p => Measure.Volume(p.Solid));
    static (Vec3 Min, Vec3 Max) Box(Fixture f, string id, string key) => Measure.Bounds(G(f, id).Parts.Single(p => p.Key == key).Solid)!.Value;
    static double Q(Fixture f, string id, string name) =>
        StairBuilder.Quantities(f.Model.Get(id)!, G(f, id), f.Model).First(x => x.Name == "Lapin_StairQuantities").Quantities.Single(x => x.Name == name).Value;

    /// <summary>A stair with a beam across the top of its flight, 5 cm back from the flight's end (so the waist runs into it).</summary>
    static (Fixture F, string Stair, string Beam, double Before) StairIntoBeam(string beamMaterial)
    {
        var f = TwoStoreys();
        var stair = Stair(f);
        var end = Box(f, stair, "flight:0").Max.X;
        var before = Vol(f, stair, "flight:0");
        return (f, stair, Beam(f, end - 0.05, beamMaterial), before);
    }

    [Fact]
    public void The_stair_stops_at_the_beams_face_and_its_concrete_is_counted_once()
    {
        var (f, stair, beam, before) = StairIntoBeam("Reinforced concrete");
        var booleans = f.Session.Reader.Services.Get<ISolidBooleans>()!;
        Assert.Null(G(f, stair).Diagnostics?.FirstOrDefault(d => d.Contains("could not be cut", StringComparison.Ordinal)));
        // The beam stays whole: its full section along its whole length.
        Assert.Equal(BeamW * BeamD * BeamLength, Vol(f, beam), 6);
        // The flight lost what lay inside the beam, and nothing of it is left there.
        var flight = G(f, stair).Parts.Single(p => p.Key == "flight:0").Solid;
        var after = Measure.Volume(flight);
        Assert.True(after < before - 1e-3, $"{after} vs {before}");
        var beamSolid = G(f, beam).Parts.Single().Solid;
        var outside = booleans.Difference(flight, [beamSolid], "t")!;
        Assert.Equal(after, Measure.Volume(outside), 6);
        // What it lost is what the two shared: the beam and the stair together are their union, counted once.
        Assert.True(before - after < BeamW * 1.0 * BeamD + 1e-9);
        // The stair's own quantities read the cut concrete.
        var concrete = G(f, stair).Parts.Where(p => p.Key is "flight:0" or "footing" || p.Key?.StartsWith("landing:", StringComparison.Ordinal) == true).Sum(p => Measure.Volume(p.Solid));
        Assert.Equal(concrete, Q(f, stair, "ConcreteVolume"), 9);
        // The railings keep their own shape.
        Assert.Contains(G(f, stair).Parts, p => p.Key == "railing:left");
    }

    [Fact]
    public void A_stair_nothing_reaches_is_built_as_before()
    {
        var f = TwoStoreys();
        var stair = Stair(f);
        var whole = Box(f, stair, "flight:0");
        // A beam far from it cuts nothing: the flight keeps its last riser up to the finished floor (less the finish).
        Beam(f, 20, "Reinforced concrete");
        var still = Box(f, stair, "flight:0");
        Assert.Equal(whole.Max.Z, still.Max.Z, 9);
        Assert.Equal(whole.Max.X, still.Max.X, 9);
        Assert.Equal(3 - StairSpec.Default().Finish.TreadThickness, still.Max.Z, 6);
        // A stair is ranked under walls and cuts nothing.
        var cutters = f.Session.Reader.Services.Get<ICutters>()!;
        Assert.Equal(StairBuilder.CutPriority, cutters.ClassPriority(IfcClass.Stair, f.Model));
        Assert.Equal(StairBuilder.CutPriority, cutters.ClassPriority(IfcClass.Ramp, f.Model));
        Assert.True(cutters.ClassPriority(IfcClass.Wall, f.Model) > StairBuilder.CutPriority);
        Assert.Null(cutters.EnvelopeOf(f.Model.Get(stair)!, f.Model));
    }

    // ------------------------------------------------------------ the section

    static ViewDrawing Section(Fixture f)
    {
        var id = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, 0), ["end"] = new JsonArray(8, 0) })!["id"]!;
        var (d, _, problem) = Views.Generate(f.Session.Reader, f.Model.Get(id)!);
        Assert.True(d != null, problem);
        return d!;
    }

    static (double X0, double X1, double Y0, double Y1) Rect(IEnumerable<DPolygon> ps)
    {
        var pts = ps.SelectMany(p => p.Loops.SelectMany(l => l)).ToList();
        return (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
    }

    static bool Inside((double X0, double X1, double Y0, double Y1) r, Vec2 p, double tol = 1e-4) =>
        p.X > r.X0 + tol && p.X < r.X1 - tol && p.Y > r.Y0 + tol && p.Y < r.Y1 - tol;

    static ResolvedMaterial Look(Fixture f, string? id) =>
        MaterialGraphics.Resolve(id != null && f.Model.Get(id) is { } m ? m : new Entity("none", IfcClass.Material, "None", []), "section");

    [Theory]
    [InlineData("Reinforced concrete", true)]
    [InlineData("Concrete C30/37", false)]
    public void A_section_draws_the_stair_and_the_beam_as_one_concrete_only_when_they_are_of_one_material(string beamMaterial, bool merged)
    {
        var (f, stair, beam, _) = StairIntoBeam(beamMaterial);
        var d = Section(f);
        var beamCut = d.Cuts.Where(p => p.Element == beam).ToList();
        Assert.NotEmpty(beamCut);
        var r = Rect(beamCut);
        Assert.Equal(BeamW, r.X1 - r.X0, 4);
        Assert.Equal(BeamD, r.Y1 - r.Y0, 4);
        // Nothing of the stair inside the beam's cut: neither its cut area nor any of its lines (its sloped soffit stops at the beam).
        var stairCut = d.Cuts.Select((p, i) => (P: p, I: i)).Where(x => x.P.Element == stair).ToList();
        Assert.NotEmpty(stairCut);
        Assert.All(stairCut.SelectMany(x => x.P.Loops.SelectMany(l => l)), p => Assert.False(Inside(r, p), $"stair corner {p} inside the beam"));
        Assert.All(d.Lines.Where(l => l.Element == stair), l => Assert.False(Inside(r, (l.A + l.B) * 0.5), $"stair line {l.A}–{l.B} through the beam"));
        // The stair's concrete meets the beam's on a side they share: one area when the material is one, the line kept when not.
        var materials = MaterialDrawing.Apply(d, p => Look(f, p.Material));
        var stairSeams = stairCut.Where(x => materials.Seams.ContainsKey(x.I)).ToList();
        Assert.Equal(merged, stairSeams.Count > 0);
        // The beam's side along the stair's concrete (from the beam's soffit up to the concrete's top under the tread finish): left out
        // when the two are one material, drawn when not; above it, beside the finish and the free side, the beam keeps its line.
        var concrete = stairCut.Where(x => x.P.Key == "flight:0").SelectMany(x => x.P.Loops.SelectMany(l => l)).Where(p => Math.Abs(p.X - r.X0) < 1e-4).Select(p => p.Y).ToList();
        Assert.NotEmpty(concrete);
        var (lo, hi) = (concrete.Min(), concrete.Max());
        Assert.Equal(r.Y0, lo, 4);
        var side = d.Lines.Select((l, i) => (L: l, I: i)).Where(x => x.L.Element == beam && x.L.Role == LineRole.Cut && Math.Abs(x.L.A.X - r.X0) < 1e-4 && Math.Abs(x.L.B.X - r.X0) < 1e-4).ToList();
        var along = side.Where(x => Math.Min(x.L.A.Y, x.L.B.Y) > lo - 1e-4 && Math.Max(x.L.A.Y, x.L.B.Y) < hi + 1e-4).ToList();
        Assert.NotEmpty(along);
        Assert.All(along, x => Assert.Equal(merged, materials.DropLines.Contains(x.I)));
        Assert.All(side.Except(along), x => Assert.DoesNotContain(x.I, materials.DropLines));
        // The stair's own end on that side goes with it.
        var own = d.Lines.Select((l, i) => (L: l, I: i)).Where(x => x.L.Element == stair && x.L.Role == LineRole.Cut && Math.Abs(x.L.A.X - r.X0) < 1e-4 && Math.Abs(x.L.B.X - r.X0) < 1e-4
            && Math.Min(x.L.A.Y, x.L.B.Y) > lo - 1e-4 && Math.Max(x.L.A.Y, x.L.B.Y) < hi + 1e-4).ToList();
        Assert.NotEmpty(own);
        Assert.All(own, x => Assert.Equal(merged, materials.DropLines.Contains(x.I)));
    }

    // ------------------------------------------------------------ ramps and floors

    [Fact]
    public void A_ramp_running_into_a_wall_gives_way_to_it_too()
    {
        var f = TwoStoreys();
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = (StairSpec.Ramp() with { Shape = "straight", Name = "Ramp", MaxRun = 60 }).ToJson() })!["id"]!;
        var ramp = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
        var before = Vol(f, ramp, "flight:0");
        var box = Box(f, ramp, "flight:0");
        // A wall across the ramp's run, square to it: the ramp's concrete goes on either side of the wall, not through it.
        var x = (box.Min.X + box.Max.X) / 2;
        var wall = f.Wall(x, -3, x, 3);
        var after = Vol(f, ramp, "flight:0");
        Assert.True(after < before - 1e-4, $"{after} vs {before}");
        var booleans = f.Session.Reader.Services.Get<ISolidBooleans>()!;
        var flight = G(f, ramp).Parts.Single(p => p.Key == "flight:0").Solid;
        var wallBody = G(f, wall).Parts.Select(p => p.Solid).ToList();
        Assert.Equal(after, Measure.Volume(booleans.Difference(flight, wallBody, "t")!), 6);
    }

    [Fact]
    public void The_floor_above_cuts_the_stair_at_its_edge_not_through_the_opening_it_has_for_it()
    {
        var f = TwoStoreys();
        var upper = Spatial.Storeys(f.Model).Last().Id;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-2, -2), new JsonArray(10, -2), new JsonArray(10, 4), new JsonArray(-2, 4)),
        })!["id"]!;
        var stair = Stair(f);
        Assert.NotNull(StairBuilder.OpeningOf(f.Model, stair));
        var g = G(f, stair);
        Assert.Null(g.Diagnostics?.FirstOrDefault(d => d.Contains("could not be cut", StringComparison.Ordinal)));
        // Through its opening the stair is built as it is without the floor: the same concrete and finish.
        var alone = TwoStoreys();
        var free = G(alone, Stair(alone));
        foreach (var key in new[] { "flight:0", "finish" })
            Assert.Equal(free.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid)), g.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid)), 6);
        // And nothing of it lies inside the floor as built (its opening cut): where they meet, they meet on a face.
        var booleans = f.Session.Reader.Services.Get<ISolidBooleans>()!;
        var floor = G(f, slab).Parts.Select(p => p.Solid).ToList();
        foreach (var part in g.Parts.Where(p => p.Key is "flight:0" or "finish"))
            Assert.Equal(Measure.Volume(part.Solid), Measure.Volume(booleans.Difference(part.Solid, floor, "t")!), 6);
    }
}
