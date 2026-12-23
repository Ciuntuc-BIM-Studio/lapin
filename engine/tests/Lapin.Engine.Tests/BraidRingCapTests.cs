using System.Diagnostics;
using System.Text.Json;
using Lapin.Booleans;
using Lapin.Geometry;
using Xunit;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A braid's ring cap grows with its path (decision 4297, the user's answer of 22.12.2026). `Braids.Resample` aimed for 16 rings
/// a pitch but capped every path at 2,000, so the church's 79.6 m belt had 7.5 a pitch. The cap is now what keeps the braid's
/// corners (rings × sides × strands) under 600,000, never under the old 2,000 nor over 20,000 a strand; a braid that needed no
/// more than 2,000 builds the same body as before, vertex for vertex.
/// </summary>
public class BraidRingCapTests(ITestOutputHelper output)
{
    static List<Vec3> BeltPath() =>
        [.. JsonSerializer.Deserialize<double[][]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "braid-belt-path.json")))!
            .Select(p => new Vec3(p[0], p[1], p[2]))];

    static BraidOptions Belt(int sides = 0) => new(Pattern: "rope", Strands: 3, Pitch: 0.3, Amplitude: 0.033, Profile: "circle",
        ProfileWidth: 0.055, ProfileHeight: 0.055, ClosedPath: true, Sides: sides);

    static (int V, int F, double X, double Y, double Z, double Vol) Sig(Solid s) =>
        (s.Vertices.Length, s.Faces.Length, s.Vertices.Sum(v => v.X), s.Vertices.Sum(v => v.Y), s.Vertices.Sum(v => v.Z), Measure.Volume(s));

    static void Same((int V, int F, double X, double Y, double Z, double Vol) want, Solid s)
    {
        var got = Sig(s);
        Assert.Equal(want.V, got.V);
        Assert.Equal(want.F, got.F);
        Assert.Equal(want.X, got.X, 9);
        Assert.Equal(want.Y, got.Y, 9);
        Assert.Equal(want.Z, got.Z, 9);
        // A volume is a sum of signed terms far larger than itself, so it carries each platform's last digits: the golden numbers
        // are macOS's and Linux's first strand differs from them by 3e-16 of 4.6e-4, which pinned to 15 decimals failed the Linux build.
        Assert.Equal(want.Vol, got.Vol, 1e-12);
    }

    [Fact]
    public void A_braid_that_needed_no_more_than_2000_rings_builds_the_same_body_as_before()
    {
        // Golden numbers from the base commit 606e9fa05 (the first strand: vertices, faces, the sums of its corners, its volume).
        var shortPath = Enumerable.Range(0, 31).Select(i => new Vec3(i * 0.1, Math.Sin(i * 0.2) * 0.3, 0.01 * i)).ToList();
        Same((10464, 20882, 15640.633876785118, 22.06272746063764, 1564.550013726629, 0.0004587549142506106), Braids.Build(shortPath, new BraidOptions(Pattern: "rope"))[0]);
        Same((10464, 20882, 15640.669149209363, 21.603329718852056, 1564.388103216438, 0.00044322434367843796), Braids.Build(shortPath, new BraidOptions(Pattern: "flatBraid"))[0]);
        Same((10464, 20882, 15640.531106746243, 22.249146500571424, 1564.7243268163422, 0.0004847921847251098), Braids.Build(shortPath, new BraidOptions(Pattern: "weave"))[0]);
        // Just under the old cap: 14.9 m at 0.12 m needs 1,987 rings.
        var line = new List<Vec3> { new(0, 0, 0), new(14.9, 0, 0) };
        Assert.Equal((1987, 1987, false), (Braids.Rings(line).Needed, Braids.Rings(line).Used, Braids.Rings(line).Capped));
        Same((47712, 95378, 355454.4000000015, 1.0538196002732305, 0.6084230298949859, 0.00209813700447184), Braids.Build(line, new BraidOptions())[0]);
    }

    [Fact]
    public void The_cap_grows_with_the_braids_corners_budget_between_the_old_2000_and_20000()
    {
        Assert.Equal(600_000 / 72, Braids.RingCap(3, 24));      // the belt: 8,333 rings, 520 pitches
        Assert.Equal(Braids.MaxRings, Braids.RingCap(3, 8));     // eight sides: 25,000 by the budget, kept to 20,000
        Assert.Equal(Braids.BaseRings, Braids.RingCap(12, 96));  // the heaviest tube keeps the old cap, never fewer
        // Flows and carves keep theirs.
        var far = new List<Vec3> { new(0, 0, 0), new(1000, 0, 0) };
        Assert.Equal(2001, Braids.Resample(far, 0.01).Count);
    }

    [Fact]
    public void The_belt_gets_16_rings_a_pitch_and_is_one_closed_body_with_its_volume()
    {
        var path = BeltPath();
        var rings = Braids.Rings(path, Belt());
        Assert.False(rings.Capped);
        var sw = Stopwatch.StartNew();
        var strands = Braids.Build(path, Belt());
        var build = sw.ElapsedMilliseconds;
        Assert.Equal(3, strands.Count);
        var ringCount = strands[0].Vertices.Length / 24;
        Assert.Equal(24 * ringCount, strands[0].Vertices.Length);
        Assert.InRange(ringCount, rings.Needed, rings.Needed + 1);
        // 16 a pitch, on the path's own length.
        var length = path.Zip(path.Skip(1).Append(path[0]), (a, b) => (b - a).Length).Sum();
        Assert.InRange(ringCount / (length / 0.3), 15.9, 16.1);
        Assert.All(strands, s => Assert.Equal(0, Measure.OpenEdges(s)));
        sw.Restart();
        var booleans = new ManifoldBooleans();
        var rope = booleans.Union(strands)!;
        var union = sw.ElapsedMilliseconds;
        Assert.Equal(0, Measure.OpenEdges(rope));
        // Its volume, by inclusion and exclusion of the strands' own (none of it read from the union).
        double Common(params Solid[] s)
        {
            var acc = s[0];
            foreach (var o in s.Skip(1)) if (booleans.Intersection(acc, o) is { } c) acc = c; else return 0;
            return Measure.Volume(acc);
        }
        var (a, b, c) = (strands[0], strands[1], strands[2]);
        // Each pair's common part closed too: strands 1 and 2's had a speck 0.1 µm across, 11 m from the origin, whose loop's area
        // summed on the plan's own coordinates rounded to nothing, so it was read as a hole and dropped (3 open edges).
        Assert.All(new[] { (a, b), (b, c), (a, c) }, p => Assert.Equal(0, Measure.OpenEdges(booleans.Intersection(p.Item1, p.Item2)!)));
        var expected = strands.Sum(Measure.Volume) - Common(a, b) - Common(b, c) - Common(a, c) + Common(a, b, c);
        Assert.InRange(Measure.Volume(rope), expected * 0.995, expected * 1.005);
        // Each strand as a tube should be: its 24-gon's area along its helix (the path's length over the pitch, each pitch's turn
        // round the 33 mm amplitude). At 2,000 rings (7.6 a pitch) the strands' chords cut the helix short and the rope came to
        // 0.6413 m³, its strands some 4 % under; at 16 a pitch within 1.5 %.
        var helix = length / 0.3 * Math.Sqrt(0.3 * 0.3 + Math.Pow(2 * Math.PI * 0.033, 2));
        var tube = 0.5 * 24 * 0.0275 * 0.0275 * Math.Sin(2 * Math.PI / 24) * helix;
        Assert.All(strands, s => Assert.InRange(Measure.Volume(s), tube * 0.985, tube * 1.015));
        Assert.True(Measure.Volume(rope) > 0.6413 * 1.02);
        output.WriteLine($"belt {length:F2} m: {ringCount} rings ({ringCount / (length / 0.3):F2} a pitch), strand {strands[0].Faces.Length} faces, union {Measure.Triangles(rope).Count()} triangles, volume {Measure.Volume(rope):F4} m³, strand {Measure.Volume(strands[0]):F5} (tube {tube:F5}); build {build} ms, union {union} ms");
    }

    [Fact]
    public void A_very_long_rope_stops_at_its_cap_and_says_so()
    {
        // 2 km of straight rope at 0.12 m: 266,667 rings at 16 a pitch; the cap keeps it to 8,333 (3 strands of 24 sides).
        var path = new List<Vec3> { new(0, 0, 0), new(2000, 0, 0) };
        var rings = Braids.Rings(path);
        Assert.True(rings.Capped);
        Assert.Equal(Braids.RingCap(3, 24), rings.Used);
        Assert.Equal(266_667, rings.Needed);
        var strands = Braids.Build(path);
        Assert.Equal(3, strands.Count);
        Assert.All(strands, s => Assert.Equal(24 * (rings.Used + 1), s.Vertices.Length));
        Assert.True(strands.Sum(s => s.Vertices.Length) <= Braids.MaxCorners + 3 * 24);
        Assert.All(strands, s => Assert.Equal(0, Measure.OpenEdges(s)));
    }

    [Fact]
    public void Two_corners_at_one_place_joined_by_an_edge_of_no_length_read_back_closed()
    {
        // An octahedron whose top corner is two vertices, 5 and 6, at one place: two of its upper faces end on each, and two
        // triangles with no area (6, 0, 5) and (5, 1, 6) close the mesh by its indices, as manifold left them where the finer
        // belt's strands cross. Read back, they joined no face and the edges round them were open.
        var v = new List<Vec3> { new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, -1), new(0, 0, 1), new(0, 0, 1) };
        var t = new List<(int A, int B, int C)>
        {
            (0, 2, 5), (2, 1, 5), (1, 3, 6), (3, 0, 6),
            (5, 1, 6), (6, 0, 5),
            (0, 4, 2), (2, 4, 1), (1, 4, 3), (3, 4, 0),
        };
        foreach (var weld in new[] { true, false })
        {
            var s = SolidFromMesh.Build(v, t, weld: weld)!;
            Assert.Equal(0, Measure.OpenEdges(s));
            Assert.Equal(6, s.Vertices.Length);
            Assert.Equal(8, s.Faces.Length);
            Assert.Equal(4.0 / 3, Measure.Volume(s), 12);
        }
    }

    [Fact]
    public void Two_bodies_touching_over_an_edge_and_joined_by_an_edge_of_no_length_read_back_as_two_closed_bodies()
    {
        // Two tetrahedra on the edge 0–1 (the z axis from 0 to 1), the first in the wedge 0° to 60° round it, the second in the
        // wedge 60° to 120°, so a face of each lies on the half-plane at 60°. One surface joins them: corner 0 is two vertices, 0
        // and 6, at one place, with two triangles of no area (0, 6, 3) and (0, 5, 6) between. Collapsing that edge left the edge
        // 0–1 on four triangles, two of them on one half-plane, which the angle round the edge could not pair. This is the finer
        // belt's 8-sided union on Linux x64 (BraidClosedTests), small.
        var h = Math.Sqrt(3) / 2;
        var v = new List<Vec3>
        {
            new(0, 0, 0), new(0, 0, 1), new(1, 0, 0.5), new(0.5, h, 0.5), new(0.35, 0.7 * h, 0.5), new(-0.35, 0.7 * h, 0.5), new(0, 0, 0),
        };
        var t = new List<(int A, int B, int C)>
        {
            (0, 3, 2), (0, 2, 1), (0, 1, 5), (6, 5, 4), (6, 4, 1), (6, 1, 3), (1, 2, 3), (1, 4, 5), (0, 6, 3), (0, 5, 6),
        };
        // A tetrahedron on the z axis from 0 to 1 and two corners at height ½, radii a and b, an angle apart: a·b·sin(angle) / 6.
        var want = (1 * 1 + 0.7 * 0.7) * h / 6;
        foreach (var weld in new[] { true, false })
        {
            var s = SolidFromMesh.Build(v, t, weld: weld)!;
            Assert.Equal(0, Measure.OpenEdges(s));
            Assert.True(Topology.IsManifold(s), string.Join("; ", Topology.Validate(s).Select(d => d.Message)));
            Assert.Equal(8, s.Faces.Length);
            Assert.Equal(want, Measure.Volume(s), 12);
        }
    }

    [Fact]
    public void Faces_doubled_on_the_same_indices_are_read_the_same_whether_or_not_an_edge_of_no_length_is_collapsed()
    {
        // An octahedron whose eight triangles are given twice on the same indices, and a ninth (0, 6, 2) with corner 6 at corner
        // 0's place. Every edge then has four triangles that ran between the same two raw vertices, so no pairing of them is the
        // boolean's: splitting the vertices there would make a second shell of two layers lying on one another. Collapsing
        // the edge of no length must leave the reading as the mesh without the ninth triangle has it.
        var v = new List<Vec3> { new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1), new(1, 0, 0) };
        (int A, int B, int C)[] octahedron = [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)];
        var doubled = new List<(int A, int B, int C)>([.. octahedron, .. octahedron]);
        var alone = SolidFromMesh.Build(v, doubled)!;
        var joined = SolidFromMesh.Build(v, [.. doubled, (0, 6, 2)])!;
        Assert.Equal(Measure.OpenEdges(alone), Measure.OpenEdges(joined));
        Assert.Equal(alone.Faces.Length, joined.Faces.Length);
        Assert.Equal(Measure.Volume(alone), Measure.Volume(joined), 12);
    }

    [Fact]
    public void A_triangle_a_hundred_nanometres_across_metres_from_the_origin_is_triangulated_as_itself()
    {
        // The speck where the finer belt's strands 1 and 2 meet, kept as a face, went to manifold as no triangle at all (the ears'
        // test on the plan's own coordinates), and the closed body it belonged to was refused there.
        var at = new Vec3(-9.469034, 5.091324, 5.493987);
        var pts = new List<Vec3> { at, at + new Vec3(8e-8, 1e-8, -1e-8), at + new Vec3(2e-8, 5e-8, 1e-8) };
        var n = Vec3.Cross(pts[1] - pts[0], pts[2] - pts[0]).Normalized();
        Assert.Equal([(0, 1, 2)], Triangulator.Face(pts, [0, 1, 2], null, n));
        Assert.Equal([(0, 2, 1)], Triangulator.Face(pts, [0, 1, 2], null, -n));
    }
}
