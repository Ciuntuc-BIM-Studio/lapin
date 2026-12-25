using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #314: a second rectangle of walls drawn over a house, two of its sides on the house's walls, gave a mitred corner with
/// a third wall running through it and no warning. Walls lying on top of each other are now named in each one's Problems and listed
/// once per pair (<see cref="WallOverlaps"/>, <c>architecture.wallOverlaps</c>).
/// </summary>
public sealed class WallOverlapTests
{
    static Fixture F() => new(new ArchitectureModule());

    static string Wall(Fixture f, double x1, double y1, double x2, double y2, string? storey = null, double? height = null, double baseOffset = 0, string? type = null, bool join = true)
    {
        var a = new JsonObject { ["storeyId"] = storey ?? f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["baseOffset"] = baseOffset, ["join"] = join };
        if (height != null) a["height"] = height;
        if (type != null) a["typeId"] = type;
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static List<(string A, string B, double Length)> Pairs(Fixture f) =>
        [.. ((JsonArray)f.Session.Query("architecture.wallOverlaps", [])!["pairs"]!).Select(p => ((string)p!["a"]!, (string)p["b"]!, (double)p["length"]!))];

    static bool Flagged(Fixture f, string wall) => f.Session.Geometry(wall)!.Diagnostics?.Any(d => d.StartsWith("It lies on top of wall", StringComparison.Ordinal)) ?? false;

    static bool Same((string A, string B, double) p, string x, string y) => (p.A == x && p.B == y) || (p.A == y && p.B == x);

    [Fact]
    public void Two_identical_walls_are_one_pair_and_each_says_so()
    {
        var f = F();
        var a = Wall(f, 0, 0, 6, 0, join: false);
        var b = Wall(f, 0, 0, 6, 0, join: false);
        var p = Assert.Single(Pairs(f));
        Assert.True(Same(p, a, b));
        Assert.Equal(6, p.Length, 6);
        Assert.True(Flagged(f, a));
        Assert.True(Flagged(f, b));
        Assert.Contains("over 6.00 m", f.Session.Geometry(a)!.Diagnostics!.First(d => d.StartsWith("It lies", StringComparison.Ordinal)));

        // One deleted: the other no longer says so.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Empty(Pairs(f));
        Assert.False(Flagged(f, a));
    }

    [Fact]
    public void A_rectangle_drawn_over_a_house_sharing_two_sides_is_two_pairs()
    {
        var f = F();
        // The house, 10 × 8, joined at its corners.
        var south = Wall(f, 0, 0, 10, 0);
        var east = Wall(f, 10, 0, 10, 8);
        var north = Wall(f, 10, 8, 0, 8);
        var west = Wall(f, 0, 8, 0, 0);
        Assert.Empty(Pairs(f));
        // The second rectangle in its south-east corner: its south side on the house's south wall, its east side on part of the east wall.
        var s2 = Wall(f, 4, 0, 10, 0);
        var e2 = Wall(f, 10, 0, 10, 5);
        var n2 = Wall(f, 10, 5, 4, 5);
        var w2 = Wall(f, 4, 5, 4, 0);
        var pairs = Pairs(f);
        Assert.Equal(2, pairs.Count);
        Assert.Contains(pairs, p => Same(p, south, s2) && Math.Abs(p.Length - 6) < 1e-6);
        Assert.Contains(pairs, p => Same(p, east, e2) && Math.Abs(p.Length - 5) < 1e-6);
        foreach (var w in new[] { south, east, s2, e2 }) Assert.True(Flagged(f, w), w);
        // Walls meeting at a joint (a corner, a T) are not on top of each other.
        foreach (var w in new[] { north, west, n2, w2 }) Assert.False(Flagged(f, w), w);
    }

    [Fact]
    public void Walls_that_only_touch_are_not_flagged()
    {
        var f = F();
        var t = (Walls.Section(f.Model, f.Model.Get(Wall(f, 0, 0, 1, 0, join: false))!) is var bands ? bands.Max(b => b.To) - bands.Min(b => b.From) : 0);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(f.Model.OfClass(IfcClass.Wall).Select(w => (JsonNode)w.Id).ToArray()) });
        // Face to face (a lining against a wall), in line end to end, and in line overlapping by less than 50 mm.
        Wall(f, 0, 0, 6, 0, join: false);
        Wall(f, 0, t, 6, t, join: false);
        Wall(f, 6, 0, 9, 0, join: false);
        Wall(f, 0, 3 * t + 1, 6, 3 * t + 1, join: false);
        Wall(f, 5.97, 3 * t + 1, 9, 3 * t + 1, join: false);
        Assert.Empty(Pairs(f));
        // Offset by half a thickness: their bodies share a real width, so they are flagged.
        Wall(f, 0, -t / 2, 6, -t / 2, join: false);
        Assert.Single(Pairs(f));
    }

    [Fact]
    public void Walls_on_other_storeys_are_not_flagged()
    {
        var f = F();
        var storeys = Spatial.Storeys(f.Model).ToList();
        var upper = storeys.Count > 1 ? storeys[1].Id
            : (string)f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = 3 })!["id"]!;
        Wall(f, 0, 0, 6, 0, height: 3, join: false);
        // On the storey above, reaching down over the lower wall's height: another storey's wall all the same.
        Wall(f, 0, 0, 6, 0, storey: upper, height: 3, join: false);
        Assert.Empty(Pairs(f));
    }

    [Fact]
    public void A_wall_over_another_s_top_is_flagged_only_where_their_heights_overlap()
    {
        var f = F();
        // A 1 m wall, one standing on it from 1 m to 3 m: they only touch.
        var low = Wall(f, 0, 0, 6, 0, height: 1, join: false);
        var high = Wall(f, 0, 0, 6, 0, height: 2, baseOffset: 1, join: false);
        Assert.Empty(Pairs(f));
        Assert.False(Flagged(f, low));
        // Brought down to 0.8 m: it goes 0.2 m into the lower one.
        f.Run("element.update", new JsonObject { ["id"] = high, ["attrs"] = new JsonObject { ["baseOffset"] = 0.8 } });
        var p = Assert.Single(Pairs(f));
        Assert.True(Same(p, low, high));
    }

    [Fact]
    public void A_partial_overlap_gives_its_length_and_a_nearly_parallel_wall_counts()
    {
        var f = F();
        var a = Wall(f, 0, 0, 10, 0, join: false);
        var b = Wall(f, 7.5, 0, 14, 0, join: false);
        var p = Assert.Single(Pairs(f));
        Assert.True(Same(p, a, b));
        Assert.Equal(2.5, p.Length, 6);
        Assert.Contains("over 2.50 m", f.Session.Geometry(b)!.Diagnostics!.First(d => d.StartsWith("It lies", StringComparison.Ordinal)));
        // Drawn back to front and 0.05° off: still on it.
        var c = Wall(f, 20, 10 + 20 * Math.Tan(0.05 * Math.PI / 180), 0, 10, join: false);
        var d = Wall(f, 2, 10, 5, 10, join: false);
        Assert.Contains(Pairs(f), q => Same(q, c, d) && Math.Abs(q.Length - 3) < 1e-3);
        // 1° off it crosses the other at an angle: not lying on it.
        Wall(f, 0, 20, 10, 20 + 10 * Math.Tan(Math.PI / 180), join: false);
        Wall(f, 0, 20, 10, 20, join: false);
        Assert.Equal(2, Pairs(f).Count);
    }

    [Fact]
    public void Curved_walls_are_not_looked_at()
    {
        var f = F();
        var a = Wall(f, 0, 0, 6, 0, join: false);
        Wall(f, 0, 0, 6, 0, join: false);
        f.Run("element.update", new JsonObject { ["id"] = a, ["attrs"] = new JsonObject { ["arc"] = 1.0 } });
        Assert.Empty(Pairs(f));
    }

    /// <summary>
    /// The check's growth, timed apart from the parallel tests (<see cref="Scaling.Serial"/>), as the other timing tests are (#81):
    /// among them, on CI's runners, it failed on main and on a pull request.
    /// </summary>
    [Collection(Scaling.Serial)]
    public sealed class Timing(ITestOutputHelper output)
    {
        [Fact]
        public void Thousands_of_walls_are_checked_in_linear_time()
        {
            const int tries = 5;
            Check(Rooms(6));
            var (small, large) = (Rooms(20), Rooms(40));
            // Each Touch is an action of its own, so it runs before its check without being timed with it.
            var best = Scaling.Best(tries, () => Touch(small.F), () => Check(small), () => Touch(large.F), () => Check(large));
            var (few, many) = (best[1], best[3]);
            output.WriteLine($"{small.Walls} walls: {few:0} ms; {large.Walls} walls: {many:0} ms");
            // Four times the walls: about four times the time, far from sixteen (a quadratic search).
            Assert.True(many < 10 * few + 200, $"{few:0} ms then {many:0} ms");
            Assert.True(many < 15000, $"{many:0} ms");
        }

        /// <summary>A grid of n × n rooms on one storey, every wall of it, then a duplicate of every tenth, each making one pair.</summary>
        static (Fixture F, int Walls, int Pairs) Rooms(int n)
        {
            var f = F();
            var steps = new JsonArray();
            void Add(double x1, double y1, double x2, double y2) => steps.Add((JsonNode)new JsonObject
            {
                ["command"] = "architecture.addWall",
                ["args"] = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["height"] = 3, ["join"] = false },
            });
            var axes = new List<(double, double, double, double)>();
            for (var i = 0; i < n; i++)
                for (var j = 0; j < n; j++)
                {
                    axes.Add((i * 4, j * 4, i * 4 + 4, j * 4));
                    axes.Add((i * 4, j * 4, i * 4, j * 4 + 4));
                }
            foreach (var (x1, y1, x2, y2) in axes) Add(x1, y1, x2, y2);
            for (var k = 0; k < axes.Count; k += 10) Add(axes[k].Item1, axes[k].Item2, axes[k].Item3, axes[k].Item4);
            var walls = steps.Count;
            f.Run("edit.batch", new JsonObject { ["steps"] = steps });
            return (f, walls, walls - axes.Count);
        }

        /// <summary>A new revision of the same walls: <see cref="WallOverlaps.Pairs"/> keeps its list until there is one.</summary>
        static void Touch(Fixture f) => f.Session.Edit("again", e => e.Replace(e.Model.OfClass(IfcClass.Wall).First()));

        /// <summary>What is timed: the list, and every wall's Problems.</summary>
        static void Check((Fixture F, int Walls, int Pairs) rooms)
        {
            var found = WallOverlaps.Pairs(rooms.F.Model);
            foreach (var w in rooms.F.Model.OfClass(IfcClass.Wall)) WallOverlaps.Problem(rooms.F.Model, w);
            Assert.Equal(rooms.Pairs, found.Count);
        }
    }
}
