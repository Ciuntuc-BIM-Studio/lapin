using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A floor's curved edge finished (forum topic 370, ingciccio, decisions 1223–1224): the tester's floor has a corner rounded
/// with an arc (R 2 m), laid in chords by the one rule for curves, each chord a face of its own. The painter and Finish edges
/// take the curve as one edge (all its chords at once, one step), the floor lists it as one row, and the finish runs round the
/// curve and on into the straight edges with no gap and nothing twice: every join mitred on its bisector, at the arc's chords
/// (tangent, nearly straight on), where the arc meets a straight edge, and at the plain corners, outer or inner; a finished
/// edge that meets an unfinished one ends square.
/// </summary>
public class SlabCurvedEdgeFinishTests
{
    static JsonArray Ring(params (double X, double Y)[] pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]);

    /// <summary>The quarter circle's rise, R 2 m: 2 − √2; negative bulges out of a counter-clockwise outline (a rounded corner).</summary>
    static readonly double Rise = 2 - Math.Sqrt(2);

    /// <summary>8 × 4 with its south-east corner rounded (R 2 m, the edge Edge 2 of the outline as stored).</summary>
    static string Rounded(Fixture f, double rise = -1) => (string)f.Run("architecture.addSlab", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = Ring((0, 0), (6, 0), (8, 2), (8, 4), (0, 4)),
        ["arcs"] = new JsonArray(0, rise * Rise, 0, 0, 0),
    })!["id"]!;

    static List<Entity> Zones(Fixture f, string host) => f.Model.OfClass(FinishZones.Class).Where(e => e.Str("hostId") == host).ToList();

    static double Volume(Fixture f, IEnumerable<Entity> zones) => zones.Sum(z => f.Session.Geometry(z.Id)!.Parts.Sum(p => Measure.Volume(p.Solid)));

    /// <summary>The roles of the chords of the curved edge (the stored edge 1).</summary>
    static List<string> Chords(Fixture f, string slab)
    {
        var e = Slabs.BuiltEdges(f.Model.Get(slab)!);
        return [.. Enumerable.Range(0, e.Length).Where(i => e[i].Corner == 1).Select(i => $"Edge[{i}]")];
    }

    /// <summary>
    /// The area a ring of finish t thick, out of the face by d, adds to the outline as built when every edge is finished and every
    /// corner mitred: A(d) − A, A(d) = A + P·d + d²·Σ tan(turn/2), the turn signed (out at an outer corner, in at an inner one).
    /// With <paramref name="only"/>, just those edges, square where they meet one left bare.
    /// </summary>
    static double RingArea(IReadOnlyList<Vec2> ring, double d0, double t, ISet<int>? only = null)
    {
        double Grown(double d)
        {
            var n = ring.Count;
            var a = 0.0;
            for (var i = 0; i < n; i++)
            {
                if (only != null && !only.Contains(i)) continue;
                var (p, q) = (ring[i], ring[(i + 1) % n]);
                a += (q - p).Length * d;
                // The corner at q, with the next edge: mitred only when both are finished.
                if (only != null && !only.Contains((i + 1) % n)) continue;
                var (u, v) = ((q - p).Normalized(), (ring[(i + 2) % n] - q).Normalized());
                var turn = Math.Atan2(Vec2.Cross(u, v), Vec2.Dot(u, v));
                a += d * d * Math.Tan(turn / 2);
            }
            return a;
        }
        return Grown(d0 + t) - Grown(d0);
    }

    [Fact]
    public void Painting_one_chord_of_a_rounded_corner_paints_the_whole_curve_in_one_step_and_it_is_listed_as_one_edge()
    {
        var f = new Fixture();
        var slab = Rounded(f);
        var chords = Chords(f, slab);
        Assert.True(chords.Count > 5, $"the arc is laid in chords ({chords.Count})");
        var paint = (string)f.Run("architecture.surfaceFinishTypeFromLibrary", new JsonObject { ["name"] = "Paint" })!["id"]!;
        f.Run("architecture.paintFinish", new JsonObject { ["hostId"] = slab, ["face"] = chords[chords.Count / 2], ["whole"] = true, ["finishType"] = paint });
        Assert.Equal(chords.Order(), Zones(f, slab).Select(z => z.Str("face")!).Order());

        // One row for the curve, labelled after the outline's edge, as long as the curve (its chords).
        var list = (JsonObject)f.Session.Query("architecture.slabEdgeFinishes", new JsonObject { ["id"] = slab })!;
        var rows = ((JsonArray)list["edges"]!).OfType<JsonObject>().ToList();
        Assert.Equal(["Edge 1", "Edge 2", "Edge 3", "Edge 4", "Edge 5"], rows.Select(r => (string)r["label"]!));
        var curve = rows[1];
        Assert.True((bool)curve["curved"]!);
        Assert.Equal(chords, ((JsonArray)curve["roles"]!).Select(x => (string)x!));
        Assert.Equal(Math.PI, (double)curve["length"]!, 2);
        Assert.Equal("Paint", (string?)curve["finish"]);
        Assert.Null(rows[0]["finish"]);
        // It faces south-east, as the curve's middle does.
        Assert.Equal(Math.Sqrt(0.5), (double)((JsonArray)curve["facing"]!)[0]!, 2);

        // Cleared from any chord: the whole curve; then one undo brings it back.
        f.Run("architecture.clearFinish", new JsonObject { ["hostId"] = slab, ["face"] = chords[0], ["all"] = true });
        Assert.Empty(Zones(f, slab));
        f.Session.Undo();
        Assert.Equal(chords.Count, Zones(f, slab).Count);
        f.Session.Undo();
        Assert.Empty(Zones(f, slab));
    }

    [Fact]
    public void Finish_edges_given_the_curves_row_finishes_every_chord()
    {
        var f = new Fixture();
        var slab = Rounded(f);
        var chords = Chords(f, slab);
        f.Run("architecture.finishSlabEdges", new JsonObject { ["id"] = slab, ["edges"] = new JsonArray(chords[0]), ["library"] = "Paint" });
        Assert.Equal(chords.Count, Zones(f, slab).Count);
    }

    /// <summary>
    /// The tester's case: every edge finished with an ETICS-like build-up of three layers. Each layer, summed over all the edges,
    /// is exactly the ring the outline grown by its depths leaves (mitred at every chord of the curve, where the curve meets the
    /// straight edges and at the square corners): nothing missing at a joint, nothing built twice. The same with the corner
    /// rounded inwards (inner joins along the curve, outer where it meets the straight edges).
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Every_edge_finished_closes_round_the_curve_and_its_corners_layer_by_layer(double bulge)
    {
        var f = new Fixture();
        var slab = Rounded(f, bulge);
        var sb = f.Bounds(slab);
        var h = sb.Max.Z - sb.Min.Z;
        double[] t = [0.005, 0.1, 0.01];
        f.Run("architecture.finishSlabEdges", new JsonObject
        {
            ["id"] = slab, ["name"] = "ETICS",
            ["layers"] = new JsonArray([.. t.Select((x, i) => (JsonNode)new JsonObject { ["material"] = $"Layer {i}", ["thickness"] = x })]),
        });
        var ring = Polygon2.EnsureCcw(Slabs.Contour(f.Model.Get(slab)!));
        var zones = Zones(f, slab);
        Assert.Equal(ring.Count, zones.Count);
        // One body per layer and chord: no piece left over, none missing.
        Assert.All(zones, z => Assert.Equal(3, f.Session.Geometry(z.Id)!.Parts.Count));
        var d = 0.0;
        for (var i = 0; i < t.Length; i++)
        {
            var layer = zones.Sum(z => f.Session.Geometry(z.Id)!.Parts.Where(p => p.Name == $"Layer {i}").Sum(p => Measure.Volume(p.Solid)));
            Assert.Equal(RingArea(ring, d, t[i]) * h, layer, 7);
            d += t[i];
        }
    }

    /// <summary>Only the curve finished: mitred along it, square at its two ends where the straight edges are left bare.</summary>
    [Fact]
    public void A_finished_curve_meeting_bare_straight_edges_ends_square()
    {
        var f = new Fixture();
        var slab = Rounded(f);
        var sb = f.Bounds(slab);
        var h = sb.Max.Z - sb.Min.Z;
        var chords = Chords(f, slab);
        f.Run("architecture.finishSlabEdges", new JsonObject
        {
            ["id"] = slab, ["edges"] = new JsonArray(chords[0]),
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Render", ["thickness"] = 0.02 }),
        });
        var ring = Polygon2.EnsureCcw(Slabs.Contour(f.Model.Get(slab)!));
        var on = chords.Select(r => int.Parse(r[5..^1])).ToHashSet();
        Assert.Equal(RingArea(ring, 0, 0.02, on) * h, Volume(f, Zones(f, slab)), 7);
        // Square at the south end: the first chord's finish starts at x = 6, on the straight edge's line.
        Assert.Equal(6, f.Bounds(Zones(f, slab).Single(z => z.Str("face") == chords[0]).Id).Min.X, 6);
    }

    /// <summary>
    /// The tester's own file, when it is given (LAPIN_T370: its path; the file is theirs and not committed): every edge of its
    /// floor finished with ETICS (adhesive, EPS, render), its rounded corner in chords; each layer closes round the floor.
    /// </summary>
    [Fact]
    public void The_testers_floor_when_given_closes_round_every_corner()
    {
        var path = Environment.GetEnvironmentVariable("LAPIN_T370");
        if (string.IsNullOrEmpty(path)) return;
        var f = new Fixture();
        PackageFiles.Open(f.Session, path);
        var slab = f.Model.OfClass(IfcClass.Slab).Single();
        var sb = f.Bounds(slab.Id);
        var h = sb.Max.Z - sb.Min.Z;
        var ring = Polygon2.EnsureCcw(Slabs.Contour(slab));
        var zones = Zones(f, slab.Id);
        Assert.Equal(ring.Count, zones.Count);
        var layers = FinishZones.FinishOf(f.Model, zones[0]).Layers;
        var d = 0.0;
        foreach (var l in layers)
        {
            var v = zones.Sum(z => f.Session.Geometry(z.Id)!.Parts.Where(p => p.Name == l.Material).Sum(p => Measure.Volume(p.Solid)));
            Assert.Equal(RingArea(ring, d, l.Thickness) * h, v, 7);
            d += l.Thickness;
        }
        // Listed as one curve and five straight edges.
        var rows = ((JsonArray)((JsonObject)f.Session.Query("architecture.slabEdgeFinishes", new JsonObject { ["id"] = slab.Id })!)["edges"]!).OfType<JsonObject>().ToList();
        Assert.Equal(6, rows.Count);
        Assert.Single(rows, r => r["curved"] != null);
    }
}
