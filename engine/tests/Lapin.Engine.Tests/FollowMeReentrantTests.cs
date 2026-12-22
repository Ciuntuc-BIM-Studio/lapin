using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Follow Me round closed paths with re-entrant corners, a section straddling the path line (the Trei Ierarhi example's finding 5,
/// decisions 4215–4219): one closed ring of the section's area times the length its centroid runs (Pappus, mitred corners), for a
/// section on either side of the line or across it, also where the part behind the line goes into walls that touch each other
/// (what folded the church's registers); a corner the section cannot turn refused, saying where.
/// </summary>
public class FollowMeReentrantTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray Pts(IEnumerable<Vec3> pts) => [.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))];

    /// <summary>The church's perimeter (FINDINGS.md: the notebook's PERIMETER, 21 corners, counter-clockwise), back to its start.</summary>
    static readonly List<Vec3> Church =
    [
        new(-12.5, -5, 0), new(-2.449044, -5, 0), new(-2.296757, -5.468692, 0), new(-0.877283, -6.5, 0), new(0.877283, -6.5, 0),
        new(2.296757, -5.468692, 0), new(2.449044, -5, 0), new(7.244717, -5, 0), new(10.183644, -4.045085, 0), new(12, -1.545085, 0),
        new(12, 1.545085, 0), new(10.183644, 4.045085, 0), new(7.244717, 5, 0), new(2.449044, 5, 0), new(2.296757, 5.468692, 0),
        new(0.877283, 6.5, 0), new(-0.877283, 6.5, 0), new(-2.296757, 5.468692, 0), new(-2.449044, 5, 0), new(-18.5, 5, 0),
        new(-18.5, -5, 0), new(-12.5, -5, 0),
    ];

    /// <summary>The notebook's first version of it: 25 corners, points left in the middle of straight faces.</summary>
    static readonly List<Vec3> Church25 =
    [
        new(-12.5, -5, 0), new(-2.838948, -5, 0), new(-2.449044, -5, 0), new(-2.296757, -5.468692, 0), new(-0.877283, -6.5, 0),
        new(0.877283, -6.5, 0), new(2.296757, -5.468692, 0), new(2.449044, -5, 0), new(2.838948, -5, 0), new(7.244717, -5, 0),
        new(10.183644, -4.045085, 0), new(12, -1.545085, 0), new(12, 1.545085, 0), new(10.183644, 4.045085, 0), new(7.244717, 5, 0),
        new(2.838948, 5, 0), new(2.449044, 5, 0), new(2.296757, 5.468692, 0), new(0.877283, 6.5, 0), new(-0.877283, 6.5, 0),
        new(-2.296757, 5.468692, 0), new(-2.449044, 5, 0), new(-2.838948, 5, 0), new(-18.5, 5, 0), new(-18.5, -5, 0), new(-12.5, -5, 0),
    ];

    /// <summary>An L-shaped outline (one re-entrant corner at (2, 2)), counter-clockwise from the middle of its south side.</summary>
    static readonly List<Vec3> L = [new(1, 0, 0), new(4, 0, 0), new(4, 2, 0), new(2, 2, 0), new(2, 4, 0), new(0, 4, 0), new(0, 0, 0), new(1, 0, 0)];

    /// <summary>
    /// The length a line <paramref name="outward"/> to the right of a closed counter-clockwise level path runs, its corners mitred:
    /// the path's length plus the offset times 2 tan(half the turn) at each corner (left turns positive).
    /// </summary>
    static double OffsetLength(IReadOnlyList<Vec3> closedPath, double outward)
    {
        var p = closedPath.Take(closedPath.Count - 1).ToList();
        var (length, turns) = (0.0, 0.0);
        for (var i = 0; i < p.Count; i++)
        {
            var (a, b, c) = (p[(i - 1 + p.Count) % p.Count], p[i], p[(i + 1) % p.Count]);
            length += (c - b).Length;
            var (d1, d2) = (b - a, c - b);
            turns += 2 * Math.Tan(Math.Atan2(d1.X * d2.Y - d1.Y * d2.X, d1.X * d2.X + d1.Y * d2.Y) / 2);
        }
        return length + outward * turns;
    }

    /// <summary>
    /// A section square to the path's first side at its start, <paramref name="outside"/> m to its right (out of a counter-clockwise
    /// outline) and <paramref name="inside"/> m to its left (behind the face), from z0 to z1; its area and its centroid's offset out.
    /// </summary>
    static (List<Vec3> Ring, double Area, double Out) Band(IReadOnlyList<Vec3> path, double outside, double inside, double z0 = 5.8, double z1 = 6.1)
    {
        var d = (path[1] - path[0]).Normalized();
        var right = new Vec3(d.Y, -d.X, 0);
        var o = path[0];
        List<Vec3> ring = [o + right * outside + new Vec3(0, 0, z0), o - right * inside + new Vec3(0, 0, z0), o - right * inside + new Vec3(0, 0, z1), o + right * outside + new Vec3(0, 0, z1)];
        return (ring, (outside + inside) * (z1 - z0), (outside - inside) / 2);
    }

    static void ClosedOfPappus(IReadOnlyList<Vec3> path, double outside, double inside)
    {
        var (ring, area, outward) = Band(path, outside, inside);
        var r = Solids.FollowMe(ring, [], path, new Solids.SweepShape { Upright = true }, Vec3.UnitZ);
        Assert.Null(r.Problem);
        Assert.Equal(0, Measure.OpenEdges(r.Solid!));
        var want = area * OffsetLength(path, outward);
        Assert.InRange(Measure.SignedVolume(r.Solid!), want * 0.995, want * 1.005);
    }

    [Theory]
    // FINDINGS.md's band: 6 cm in front of the face, 1 cm behind it; on the line; 2 mm off it; mostly behind; a deep cornice across it.
    [InlineData(0.06, 0.01)]
    [InlineData(0.06, 0.0)]
    [InlineData(0.06, -0.002)]
    [InlineData(0.01, 0.06)]
    [InlineData(0.30, 0.10)]
    public void A_section_across_the_path_line_round_the_churchs_perimeter_is_one_closed_ring_of_its_pappus_volume(double outside, double inside)
    {
        ClosedOfPappus(Church, outside, inside);
        ClosedOfPappus(Church25, outside, inside);
    }

    [Theory]
    [InlineData(0.06, 0.01)]
    [InlineData(0.01, 0.06)]
    [InlineData(0.2, 0.2)]
    [InlineData(0.0, 0.3)]
    [InlineData(0.3, 0.0)]
    public void An_L_and_a_U_closed_path_take_a_section_on_either_side_of_the_line_or_across_it(double outside, double inside)
    {
        // The U: two re-entrant corners round a 2 m wide notch.
        List<Vec3> u = [new(1, 0, 0), new(6, 0, 0), new(6, 4, 0), new(4, 4, 0), new(4, 2, 0), new(2, 2, 0), new(2, 4, 0), new(0, 4, 0), new(0, 0, 0), new(1, 0, 0)];
        ClosedOfPappus(L, outside, inside);
        ClosedOfPappus(u, outside, inside);
        // Walked the other way (clockwise): the section's outside is then the path's inside.
        List<Vec3> back = [.. Enumerable.Reverse(L)];
        var (ring, area, _) = Band(back, outside, inside);
        var r = Solids.FollowMe(ring, [], back, new Solids.SweepShape { Upright = true }, Vec3.UnitZ);
        Assert.Equal(0, Measure.OpenEdges(r.Solid!));
        Assert.Equal(area * OffsetLength(L, (inside - outside) / 2), Measure.Volume(r.Solid!), 6);
    }

    [Fact]
    public void An_open_path_is_swept_as_before()
    {
        // The base commit's numbers (8c70222c4): the section across the line of a straight path, an L and a zigzag.
        var sq = new List<Vec3> { new(0, -0.05, 0), new(0, 0.15, 0), new(0, 0.15, 0.2), new(0, -0.05, 0.2) };
        Assert.Equal(0.04 * 3, Measure.Volume(Solids.FollowMe(sq, [], [new(0, 0, 0), new(3, 0, 0)]).Solid!), 9);
        // Turning left: the centroid 0.05 m left of the path runs 3 + 3 less 2 · 0.05 · tan 45°.
        var l = Solids.FollowMe(sq, [], [new(0, 0, 0), new(3, 0, 0), new(3, 3, 0)]);
        Assert.Equal(0, Measure.OpenEdges(l.Solid!));
        Assert.Equal(0.04 * 5.9, Measure.Volume(l.Solid!), 9);
        // A left then a right turn: as much in and out of the bends.
        Assert.Equal(0.04 * 9, Measure.Volume(Solids.FollowMe(sq, [], [new(0, 0, 0), new(3, 0, 0), new(3, 3, 0), new(6, 3, 0)]).Solid!), 9);
    }

    [Fact]
    public void A_corner_too_tight_for_the_section_is_refused_saying_where()
    {
        // A notch 0.1 m wide in a 4 × 4 outline: its bottom side has two re-entrant corners, and the section reaches 0.08 m out
        // into each (0.16 m of the side's 0.1 m).
        List<Vec3> notch = [new(1, 0, 0), new(1.95, 0, 0), new(1.95, 1, 0), new(2.05, 1, 0), new(2.05, 0, 0), new(4, 0, 0), new(4, 4, 0), new(0, 4, 0), new(0, 0, 0), new(1, 0, 0)];
        var (ring, _, _) = Band(notch, 0.08, 0.02);
        var r = Solids.FollowMe(ring, [], notch, new Solids.SweepShape { Upright = true }, Vec3.UnitZ);
        Assert.Null(r.Solid);
        Assert.StartsWith(Solids.FoldPrefix, r.Problem);
        Assert.Contains("(1.95, 1, 0) to (2.05, 1, 0)", r.Problem);
        Assert.Contains("by 0.06 m", r.Problem);
        // 0.04 m out fits (0.08 of the 0.1 m): one closed ring.
        ClosedOfPappus(notch, 0.04, 0.02);

        // The command refuses it, and nothing is left of it.
        var f = F();
        var before = f.Model.Entities.Count();
        var e = Assert.Throws<CommandException>(() => f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["rings"] = new JsonArray(new JsonArray(new JsonArray(-0.08, 0), new JsonArray(0.02, 0), new JsonArray(0.02, 0.3), new JsonArray(-0.08, 0.3))) },
            ["path"] = new JsonObject { ["points"] = Pts(notch.Take(notch.Count - 1)), ["closed"] = true },
            ["upright"] = true,
        }));
        Assert.StartsWith(Solids.FoldPrefix, e.Message);
        Assert.Equal(before, f.Model.Entities.Count());
    }

    /// <summary>A Studio box classed a wall: x from x0 to x1, y from y0 to y1, 3 m high.</summary>
    static string Wall(Fixture f, double x0, double x1, double y0, double y1)
    {
        var id = (string)f.Run("studio.primitive", new JsonObject
        {
            ["shape"] = "box", ["at"] = new JsonArray((x0 + x1) / 2, (y0 + y1) / 2, 0), ["width"] = x1 - x0, ["length"] = y1 - y0, ["height"] = 3, ["storeyId"] = f.Storey,
        })!["id"]!;
        f.Run("studio.setClass", new JsonObject { ["ids"] = new JsonArray(id), ["class"] = "IfcWall" });
        return id;
    }

    /// <summary>A band round <see cref="L"/> by the command, its section from <paramref name="inside"/> behind the face to 6 cm in front, 1–1.3 m up.</summary>
    static string BandRoundL(Fixture f, double inside)
    {
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "Band", ["points"] = new JsonArray(new JsonArray(1, 0, 0), new JsonArray(1, 1, 0), new JsonArray(1, 0, 1)) })!["id"]!;
        // As the notebook draws it: u into the wall.
        var sketch = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = new JsonObject { ["type"] = "polyline", ["closed"] = true,
            ["pts"] = new JsonArray(new JsonArray(inside, 1), new JsonArray(-0.06, 1), new JsonArray(-0.06, 1.3), new JsonArray(inside, 1.3)) } })!["ids"]![0]!;
        var id = (string)f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["sketchId"] = sketch },
            ["path"] = new JsonObject { ["points"] = Pts(L.Take(L.Count - 1)), ["closed"] = true },
            ["upright"] = true, ["class"] = "IfcCovering",
        })!["id"]!;
        return id;
    }

    [Theory]
    [InlineData(0.01, false)]
    [InlineData(0.0, false)]
    [InlineData(0.01, true)]
    [InlineData(0.0, true)]
    public void A_band_whose_back_goes_into_walls_that_touch_is_cut_by_them_into_one_closed_body(double inside, bool native)
    {
        // The finding as the church had it: the L's wings are walls touching each other (an apse's Studio wall against the body's
        // native one), and the band's back, behind their faces, is cut away by them (walls rank over coverings). The part of the
        // band left between two walls' faces where they touch was a fin of no thickness: edges shared by four faces at each place.
        var f = F();
        if (native)
        {
            // The south face's west half a native wall 0.3 m thick, its outer face on y = 0, its end against the Studio wall's, a Studio
            // wall behind it.
            var type = (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Masonry 0.30", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Masonry", ["thickness"] = 0.3, ["core"] = true }) })!["id"]!;
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 0, ["y1"] = 0.15, ["x2"] = 2, ["y2"] = 0.15, ["height"] = 3 });
            Wall(f, 0, 2, 0.3, 2);
            Wall(f, 2, 4, 0, 2);
        }
        else Wall(f, 0, 4, 0, 2);
        Wall(f, 0, 2, 2, 4);
        var band = BandRoundL(f, inside);
        var parts = f.Session.Geometry(band)!.Parts;
        Assert.Single(parts);
        Assert.Equal(0, Measure.OpenEdges(parts[0].Solid));
        // What is left is the band in front of the faces: 0.06 × 0.3 with its centroid 0.03 m out.
        var want = 0.06 * 0.3 * OffsetLength(L, 0.03);
        Assert.InRange(Measure.Volume(parts[0].Solid), want * 0.995, want * 1.005);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_register_round_the_church_whose_back_goes_into_an_apse_wall_and_the_wall_it_meets_is_one_closed_body(bool native)
    {
        // FINDINGS.md's finding 5 as the model had it: the south apse a Studio wall (its outline polygonal outside, a semicircle
        // inside), the altar wall a native wall (or a Studio one) end to end with it at x = R, both at the notebook's full precision;
        // the register's section 1 cm into them and 3 cm out (Register 1's), swept round the perimeter rounded to the micrometre.
        // The walls (ranked over coverings) cut its back; between their touching ends the cut left a fin of no thickness, six
        // edges shared by four faces at each such place (36 round the church).
        const double r = 2.8389480054433216, cx = 7.244717418524233;
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "Plan", ["points"] = Pts([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)]) })!["id"]!;
        var outline = new JsonObject
        {
            ["type"] = "polyline", ["closed"] = true,
            ["pts"] = new JsonArray([.. new[] { (1.65, -3.8), (-1.65, -3.8), (-r, -3.8), (-r, -5.0), (-2.449044369963834, -5.0), (-2.2967571825505075, -5.468691769624717),
                (-0.8772831798288468, -6.5), (0.8772831798288472, -6.5), (2.296757182550508, -5.468691769624716), (2.449044369963834, -5.0), (r, -5.0), (r, -3.8) }
                .Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2))]),
            ["bulges"] = new JsonArray([.. Enumerable.Range(0, 12).Select(i => (JsonNode)(i == 0 ? -1.0 : 0.0))]),
        };
        var sketch = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = outline })!["ids"]![0]!;
        var apse = (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = sketch, ["depth"] = 11.2, ["storeyId"] = f.Storey })!["id"]!;
        f.Run("studio.setClass", new JsonObject { ["ids"] = new JsonArray(apse), ["class"] = "IfcWall" });
        if (native)
        {
            var type = (string)f.Run("architecture.createWallType", new JsonObject { ["name"] = "Masonry 1.20", ["layers"] = new JsonArray(new JsonObject { ["material"] = "Masonry", ["thickness"] = 1.2, ["core"] = true }) })!["id"]!;
            f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = cx, ["y1"] = -4.4, ["x2"] = r, ["y2"] = -4.4, ["height"] = 11.2 });
        }
        else Wall(f, r, cx, -5, -3.8);
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "Register", ["points"] = Pts([new(-12.5, -5, 0), new(-12.5, -4, 0), new(-12.5, -5, 1)]) })!["id"]!;
        (double U, double V)[] section = [(0.01, 0.8), (-0.012, 0.8), (-0.012, 0.83), (-0.03, 0.86), (-0.03, 1.106666667), (-0.012, 1.136666667), (-0.012, 1.166666667), (0.01, 1.166666667)];
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = new JsonObject { ["type"] = "polyline", ["closed"] = true,
            ["pts"] = new JsonArray([.. section.Select(p => (JsonNode)new JsonArray(p.U, p.V))]) } })!["ids"]![0]!;
        var band = (string)f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["sketchId"] = profile },
            ["path"] = new JsonObject { ["points"] = Pts(Church.Take(Church.Count - 1)), ["closed"] = true },
            ["upright"] = true, ["class"] = "IfcCovering",
        })!["id"]!;
        var parts = f.Session.Geometry(band)!.Parts;
        Assert.Single(parts);
        Assert.Equal(0, Measure.OpenEdges(parts[0].Solid));
        // Its volume: the whole section along its centroid (Pappus), less the 1 cm behind the face where the walls take it, from
        // the apse wall's west end round its facets to the altar wall's east end.
        var (area, moment) = (0.0, 0.0);
        for (var i = 0; i < section.Length; i++)
        {
            var (a, b) = (section[i], section[(i + 1) % section.Length]);
            var cross = a.U * b.V - b.U * a.V;
            area += cross / 2;
            moment += (a.U + b.U) * cross / 6;
        }
        // The centroid's u (into the wall), so its offset out of the outline is the opposite.
        var whole = Math.Abs(area) * OffsetLength(Church, -moment / area);
        var inWalls = (Church[1] - new Vec3(-r, -5, 0)).Length + Enumerable.Range(1, 5).Sum(i => (Church[i + 1] - Church[i]).Length) + (cx - Church[6].X);
        var want = whole - 0.01 * (1.166666667 - 0.8) * inWalls;
        Assert.InRange(Measure.Volume(parts[0].Solid), want * 0.995, want * 1.005);
    }

    [Fact]
    public void A_band_by_the_command_is_one_undo_step_keeps_its_ids_and_a_path_made_too_tight_says_so()
    {
        var f = F();
        var count = f.Model.Entities.Count();
        var band = BandRoundL(f, 0.01);
        var path = (string)f.Model.Get(band)!.Attrs["guide"]!;
        Assert.Equal(0, f.Session.Geometry(band)!.Parts.Sum(p => Measure.OpenEdges(p.Solid)));
        Assert.Equal(0.07 * 0.3 * OffsetLength(L, 0.025), f.Session.Geometry(band)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        var ids = f.Model.Entities.Select(e => e.Id).Order().ToList();

        // One undo step takes the solid and its path away; a redo gives them back with the same GlobalIds.
        f.Session.Undo();
        Assert.Null(f.Model.Get(band));
        Assert.Null(f.Model.Get(path));
        f.Session.Redo();
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).Order().ToList());

        // The path changed under it so its section cannot turn a corner: the solid keeps its id and says why it has no body.
        List<Vec3> tight = [.. L.Take(L.Count - 1)];
        tight.InsertRange(1, [new(2, 0, 0), new(2, 0.5, 0), new(2.05, 0.5, 0), new(2.05, 0, 0)]);
        f.Run("studio.updatePath3d", new JsonObject { ["id"] = path, ["points"] = Pts(tight) });
        var g = f.Session.Geometry(band)!;
        Assert.Empty(g.Parts);
        Assert.Contains(g.Diagnostics!, d => d.StartsWith(Solids.FoldPrefix, StringComparison.Ordinal));
        Assert.Equal(ids, f.Model.Entities.Select(e => e.Id).Order().ToList());
        // Undone in one step, the ring is whole again.
        f.Session.Undo();
        Assert.Equal(0, f.Session.Geometry(band)!.Parts.Sum(p => Measure.OpenEdges(p.Solid)));
        Assert.True(f.Model.Entities.Count() > count);
    }
}
