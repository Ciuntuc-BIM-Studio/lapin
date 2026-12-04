using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>Elements built on every core (Session.BuildMany) give what one core gives: the same items, in the same order, with the same triangles and edges.</summary>
public class ParallelBuildTests
{
    static Fixture Walls()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Plaster", 0.02, false));
        // A grid of rooms: walls joined at every crossing, so their seams and joins depend on their neighbours.
        for (var i = 0; i <= 12; i++)
        {
            f.Wall(i * 4, 0, i * 4, 48, type);
            f.Wall(0, i * 4, 48, i * 4, type);
        }
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(24, 0), new JsonArray(24, 24), new JsonArray(0, 24)) });
        return f;
    }

    static string Fingerprint(Diff d) => string.Join("\n", d.Render.Select(r =>
        $"{r.NodeId}|{string.Join(";", (r.Parts ?? []).Select(p => $"{p.Name}:{p.Positions.Length}:{p.Positions.Sum(v => (double)v):0.###}:{p.Edges.Length}:{p.Edges.Sum(v => (double)v):0.###}"))}"));

    [Fact]
    public void A_snapshot_on_every_core_is_the_snapshot_on_one()
    {
        var f = Walls();
        f.Session.OneCore = true;
        var one = Fingerprint(f.Session.Snapshot());
        f.Session.OneCore = false;
        var all = Fingerprint(f.Session.Snapshot());
        Assert.True(f.Session.Snapshot().Render.Count > 20);
        Assert.Equal(one, all);
    }

    [Fact]
    public void An_edit_rebuilding_many_elements_on_every_core_gives_what_one_core_gives()
    {
        var f = Walls();
        // A storey's height changed: every wall on it built again; on one core, then undone and made again on every core.
        Diff Raise() => f.RunDiff("element.update", new JsonObject { ["id"] = f.Storey, ["attrs"] = new JsonObject { ["height"] = 3.4 } });
        f.Session.OneCore = true;
        var one = Raise();
        f.Session.Undo();
        f.Session.OneCore = false;
        var all = Raise();
        Assert.True(one.Render.Count > 20);
        Assert.Equal(Fingerprint(one), Fingerprint(all));
    }

    /// <summary>
    /// Shared bodies tessellated on every core at once (docs/plan-performance.md, S1.3: a lock per body, not one for all): each body's
    /// mesh made once, the same as on one core, every instance pointing at it, every mesh sent once.
    /// </summary>
    [Fact]
    public void Shared_bodies_meshed_on_every_core_are_the_meshes_one_core_makes()
    {
        // 48 bodies (a sphere-ish fan of a few hundred triangles each, all different) and 6 instances of each, mixed in order.
        var es = new List<Entity>();
        for (var b = 0; b < 48; b++)
        {
            var (v, t) = Dome(8 + b % 9, 6 + b % 5, 0.5 + b * 0.01);
            es.Add(new Entity($"body{b}", StoredBodies.SharedClass, $"Body {b}", new JsonObject { [StoredBodies.Key] = StoredBodies.Write([("Body", "#c9ced6", v, t)]) }));
        }
        for (var k = 0; k < 6; k++)
            for (var b = 0; b < 48; b++)
                es.Add(new Entity($"i{b}-{k}", "IfcBuildingElementProxy", $"I {b} {k}", new JsonObject
                {
                    [StoredBodies.BodyOf] = $"body{b}",
                    [StoredBodies.XfKey] = StoredBodies.WriteXf([1, 0, 0, 0, 1, 0, 0, 0, 1, b * 2.0, k * 2.0, 0]),
                }));
        string Print(Diff d) =>
            string.Join("\n", d.Render.Select(r => $"{r.NodeId}>{r.Instance?.Mesh}")) + "\n#\n" +
            string.Join("\n", (d.Meshes ?? []).OrderBy(m => m.Id, StringComparer.Ordinal).Select(m =>
                $"{m.Id}|{string.Join(";", m.Parts.Select(p => $"{p.Positions.Length}:{p.Positions.Sum(x => (double)x):0.######}:{p.Indices.Length}:{p.Edges.Length}:{p.Lods?.Count ?? 0}"))}"));
        string Snap(bool oneCore)
        {
            var f = new Fixture();
            f.Session.OneCore = oneCore;
            f.Session.Load(es, [], null);
            var d = f.Session.Snapshot();
            Assert.Equal(48, d.Meshes!.Count);
            Assert.Equal(48 * 6, d.Render.Count(r => r.Instance != null));
            return Print(d);
        }
        var one = Snap(true);
        for (var round = 0; round < 3; round++) Assert.Equal(one, Snap(false));
    }

    /// <summary>A closed dome-and-floor body: <paramref name="seg"/> around, <paramref name="rings"/> up, radius <paramref name="r"/>.</summary>
    static (List<Vec3> V, List<(int, int, int)> T) Dome(int seg, int rings, double r)
    {
        var v = new List<Vec3> { new(0, 0, 0) };
        for (var j = 0; j < rings; j++)
        {
            var a = Math.PI / 2 * j / rings;
            for (var i = 0; i < seg; i++)
            {
                var b = 2 * Math.PI * i / seg;
                v.Add(new Vec3(r * Math.Cos(a) * Math.Cos(b), r * Math.Cos(a) * Math.Sin(b), r * Math.Sin(a)));
            }
        }
        v.Add(new Vec3(0, 0, r));
        var t = new List<(int, int, int)>();
        int At(int j, int i) => 1 + j * seg + (i % seg);
        for (var i = 0; i < seg; i++) t.Add((0, At(0, i + 1), At(0, i)));
        for (var j = 0; j + 1 < rings; j++)
            for (var i = 0; i < seg; i++) { t.Add((At(j, i), At(j, i + 1), At(j + 1, i + 1))); t.Add((At(j, i), At(j + 1, i + 1), At(j + 1, i))); }
        var top = v.Count - 1;
        for (var i = 0; i < seg; i++) t.Add((At(rings - 1, i), At(rings - 1, i + 1), top));
        return (v, t);
    }
}
