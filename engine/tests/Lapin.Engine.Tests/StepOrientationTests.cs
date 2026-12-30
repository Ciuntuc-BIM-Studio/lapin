using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Platform;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A STEP face faces the way ISO 10303-42 says: its surface's normal, the other way when its same_sense is false, whichever way its
/// loops are drawn. A plane's face written with its plane turned away and its sense false (as CAD exporters write a pocket's floor
/// and walls) was turned twice, so a pocket added its volume instead of taking it: SolidCraft's sensor enclosure came in at +258 %.
/// </summary>
public class StepOrientationTests(ITestOutputHelper output)
{
    static readonly Vec3[] Corners =
    [
        new(0, 0, 0), new(10, 0, 0), new(10, 10, 0), new(0, 10, 0),
        new(0, 0, 10), new(10, 0, 10), new(10, 10, 10), new(0, 10, 10),
    ];

    /// <summary>A 10 mm cube's faces, each loop counter-clockwise about its outward normal, with that normal.</summary>
    static readonly (int[] Loop, Vec3 Out)[] Sides =
    [
        ([0, 3, 2, 1], new(0, 0, -1)), ([4, 5, 6, 7], new(0, 0, 1)), ([0, 1, 5, 4], new(0, -1, 0)),
        ([1, 2, 6, 5], new(1, 0, 0)), ([2, 3, 7, 6], new(0, 1, 0)), ([3, 0, 4, 7], new(-1, 0, 0)),
    ];

    /// <summary>
    /// A STEP file of the cube's faces <paramref name="faces"/> (all six: a closed solid): each face's loop goes round its outward
    /// normal; a face in <paramref name="turned"/> is written on its plane turned inward with same_sense false, as the spec allows.
    /// </summary>
    static string Cube(IEnumerable<int> faces, ISet<int> turned)
    {
        var sb = new StringBuilder("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION((''),'2;1');\nFILE_NAME('cube','',(''),(''),'','','');\nFILE_SCHEMA(('AUTOMOTIVE_DESIGN'));\nENDSEC;\nDATA;\n");
        var n = 0;
        int Add(string s) { sb.Append('#').Append(++n).Append('=').Append(s).Append(";\n"); return n; }
        static string R(double d) => d.ToString("0.0###", CultureInfo.InvariantCulture);
        string P(Vec3 p) => $"CARTESIAN_POINT('',({R(p.X)},{R(p.Y)},{R(p.Z)}))";
        string D(Vec3 d) => $"DIRECTION('',({R(d.X)},{R(d.Y)},{R(d.Z)}))";
        var vertex = Corners.Select(c => Add($"VERTEX_POINT('',#{Add(P(c))})")).ToArray();
        var edges = new Dictionary<(int, int), int>();
        int Edge(int a, int b)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            if (!edges.TryGetValue(key, out var e))
            {
                var (p, q) = (Corners[key.Item1], Corners[key.Item2]);
                var line = Add($"LINE('',#{Add(P(p))},#{Add($"VECTOR('',#{Add(D((q - p).Normalized()))},1.)")})");
                edges[key] = e = Add($"EDGE_CURVE('',#{vertex[key.Item1]},#{vertex[key.Item2]},#{line},.T.)");
            }
            return Add($"ORIENTED_EDGE('',*,*,#{e},{(a < b ? ".T." : ".F.")})");
        }
        var made = new List<int>();
        foreach (var i in faces)
        {
            var (loop, outward) = Sides[i];
            var oes = loop.Select((v, k) => Edge(v, loop[(k + 1) % loop.Length])).ToList();
            var bound = Add($"FACE_OUTER_BOUND('',#{Add($"EDGE_LOOP('',({string.Join(',', oes.Select(x => "#" + x))}))")},.T.)");
            var axis = turned.Contains(i) ? outward * -1 : outward;
            var rx = Math.Abs(axis.X) > 0.5 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
            var plane = Add($"PLANE('',#{Add($"AXIS2_PLACEMENT_3D('',#{Add(P(Corners[loop[0]]))},#{Add(D(axis))},#{Add(D(rx))})")})");
            made.Add(Add($"ADVANCED_FACE('',(#{bound}),#{plane},{(turned.Contains(i) ? ".F." : ".T.")})"));
        }
        Add($"MANIFOLD_SOLID_BREP('Cube',#{Add($"CLOSED_SHELL('',({string.Join(',', made.Select(x => "#" + x))}))")})");
        return sb.Append("ENDSEC;\nEND-ISO-10303-21;\n").ToString();
    }

    static double SignedVolume(MeshBuilder m) => m.T.Sum(t => Vec3.Dot(m.V[t.A], Vec3.Cross(m.V[t.B], m.V[t.C]))) / 6;

    /// <summary>
    /// One face alone (no closed shell, so no repair turns it): on a plane whose axis points up, its sense false and its loop going
    /// round downwards, it faces down, as the spec says, and not up (its loop's way turned again by its sense).
    /// </summary>
    [Fact]
    public void A_plane_face_with_its_sense_false_faces_against_its_plane()
    {
        var bottom = Encoding.UTF8.GetBytes(Cube([0], new HashSet<int>()));      // plane axis down, sense true
        var turned = Encoding.UTF8.GetBytes(Cube([0], new HashSet<int> { 0 }));  // plane axis up, sense false
        foreach (var bytes in new[] { bottom, turned })
        {
            var m = Assert.Single(StepBreps.ReadSolids(bytes).Solids).Mesh;
            Assert.NotEmpty(m.T);
            foreach (var (a, b, c) in m.T)
                Assert.True(Vec3.Cross(m.V[b] - m.V[a], m.V[c] - m.V[a]).Z < 0, "the bottom face faces down");
        }
    }

    /// <summary>A cube with half its faces written on planes turned inward (sense false) still closes outward: its 1000 mm³.</summary>
    [Fact]
    public void A_cube_with_faces_on_turned_planes_has_its_volume()
    {
        foreach (var turned in new[] { new HashSet<int>(), new HashSet<int> { 1 }, new HashSet<int> { 0, 2, 4 }, new HashSet<int> { 0, 1, 2, 3, 4, 5 } })
        {
            var m = Assert.Single(StepBreps.ReadSolids(Encoding.UTF8.GetBytes(Cube(Enumerable.Range(0, 6), turned))).Solids).Mesh;
            Assert.Equal(1000e-9, SignedVolume(m), 1e-12);
        }
    }

    static Fixture Studio() => new(new DraftingModule(), new StudioModule());
    static string Data(string file) => Convert.ToBase64String(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "step", file)));

    /// <summary>
    /// SolidCraft's designs with pockets and hollows (Fixtures/step/README.md), through File → Import STEP: each body's volume
    /// within 0.5 % of SolidCraft's own evaluation (its .eval.json, mm³). Before, the enclosure's case came in at several times its
    /// volume and the rolled-back cuts 15 % short.
    /// </summary>
    [Theory]
    [InlineData("sensor_enclosure.step", 0, 25402.093421169302)]  // the case (a hollow box with bosses and a port)
    [InlineData("sensor_enclosure.step", 1, 19629.677868423387)]  // its lid
    [InlineData("shallow_cuts_rollback.step", 0, 11563.949119379165)]
    public void Pockets_and_hollows_take_volume_away(string file, int body, double mm3)
    {
        var f = Studio();
        var r = f.Run("studio.importStep", new JsonObject { ["name"] = file, ["data"] = Data(file) })!;
        output.WriteLine(r.ToJsonString());
        // The file's solids in its order (both of the enclosure's named after its one product).
        var id = (string)r["ids"]!.AsArray()[body]!;
        var volume = f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid)) * 1e9;
        output.WriteLine($"{file} {body}: {volume:0.###} mm³ / {mm3:0.###}");
        Assert.InRange(volume / mm3, 0.995, 1.005);
    }
}
