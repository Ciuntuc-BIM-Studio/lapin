using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Booleans;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The caches of docs/plan-boolean-cache.md change no output: a curved massing (a revolved dome with its windows arrayed as its
/// cutter, a pendentive cut by two slices, piers and walls cutting into them, a floor) built with them and without them, then
/// edited, undone and done again, gives the same render, geometry and ids at every step; and the caches are used.
/// </summary>
[Collection("Boolean caches")]
public class BooleanCacheTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params double[] v) => [.. v.Select(x => (JsonNode)x)];
    static double Bulge(double deg, bool ccw = true) => (ccw ? 1 : -1) * Math.Tan(deg * Math.PI / 180 / 4);

    /// <summary>The render each element has as the interface holds it: every diff's items laid over the ones before.</summary>
    sealed class Held(Fixture f)
    {
        public readonly Dictionary<string, RenderItem> Render = [];
        public Fixture F { get; } = f;

        public void Take(Diff d)
        {
            if (d.Reset) Render.Clear();
            foreach (var id in d.RenderRemoved) Render.Remove(id);
            foreach (var r in d.Render) Render[r.NodeId] = r;
        }

        public JsonNode? Run(string command, JsonObject args)
        {
            Take(F.Session.Execute(command, args, out var r));
            return r;
        }

        public void Undo() => Take(F.Session.Undo());
        public void Redo() => Take(F.Session.Redo());
    }

    static string Profile(Held h, double ox, double oy, double xx, double xy, double[][] pts, double[] bulges)
    {
        var view = (string)h.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = $"sketch {ox} {oy} {xx} {xy}", ["points"] = new JsonArray(J(ox, oy, 0), J(ox + xx, oy + xy, 0), J(ox, oy, 1)) })!["id"]!;
        var shape = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p))]), ["closed"] = true, ["bulges"] = J(bulges) };
        return view + "|" + (string)h.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    }

    static string Revolve(Held h, string name, double ox, double oy, double xx, double xy, double[][] pts, double[] bulges, double angle)
    {
        var vp = Profile(h, ox, oy, xx, xy, pts, bulges).Split('|');
        var axis = (string)h.Run("drafting.draw", new JsonObject { ["viewId"] = vp[0], ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, -1), ["b"] = J(0, 40) } })!["ids"]![0]!;
        return (string)h.Run("studio.revolve", new JsonObject { ["profileId"] = vp[1], ["axisId"] = axis, ["angle"] = angle, ["name"] = name, ["storeyId"] = h.F.Storey })!["id"]!;
    }

    /// <summary>The massing, the Hagia Sophia notebook's in small: what each command made, by name.</summary>
    static Dictionary<string, string> Massing(Held h)
    {
        var o = new Dictionary<string, string>();
        double r = 4, t = 0.4, z0 = 6;
        o["dome"] = Revolve(h, "Dome", 0, 0, 1, 0, [[r + t, z0], [0, z0 + r + t], [0, z0 + r], [r, z0]], [Bulge(90), 0, Bulge(90, false), 0], 360);
        var win = (string)h.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = J(r + t / 2, 0, z0 + 0.3), ["width"] = t + 0.6, ["length"] = 0.5, ["height"] = 0.8, ["name"] = "Windows", ["storeyId"] = h.F.Storey })!["id"]!;
        h.Run("studio.addFeature", new JsonObject { ["id"] = win, ["feature"] = new JsonObject { ["op"] = "array", ["kind"] = "polar", ["count"] = 12, ["centre"] = J(0, 0, 0), ["axis"] = J(0, 0, 1), ["angle"] = 360 } });
        h.Run("studio.setCutter", new JsonObject { ["ids"] = new JsonArray(win), ["cutter"] = true, ["cutOnly"] = new JsonArray(o["dome"]) });
        o["windows"] = win;
        // A pendentive: a quarter of a sphere's zone, trimmed by two slices (Studio steps).
        double rp = r * Math.Sqrt(2), ro = rp + 0.5, top = z0 - 0.5, u2 = Math.Sqrt(ro * ro - r * r);
        o["pendentive"] = Revolve(h, "Pendentive", 0, 0, 1, 0, [[rp, z0 - 4], [r, top], [u2, top], [ro, z0 - 4]], [Bulge(45), 0, Bulge(Math.Asin(r / ro) * 180 / Math.PI, false), 0], 90);
        foreach (var n in new[] { new[] { 1.0, 0, 0 }, [0, 1.0, 0] })
            h.Run("studio.addFeature", new JsonObject { ["id"] = o["pendentive"], ["feature"] = new JsonObject { ["op"] = "slice", ["point"] = J(n[0] * r, n[1] * r, 0), ["normal"] = J(n), ["keep"] = "back" } });
        o["ring"] = Revolve(h, "Ring", 0, 0, 1, 0, [[r, top], [u2, top], [u2, z0], [r, z0]], [0, 0, 0, 0], 360);
        // Piers and walls that reach into the curved parts, so cut priorities cut them.
        var mat = (string)h.Run("material.create", new JsonObject { ["name"] = "Brick", ["color"] = "#cfae8b" })!["id"]!;
        var pier = (string)h.Run("structure.createColumnType", new JsonObject { ["name"] = "Pier", ["height"] = z0 + 0.5, ["material"] = mat, ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 1.2, ["depth"] = 1.2 } })!["id"]!;
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) })
            o[$"pier {sx} {sy}"] = (string)h.Run("structure.addColumn", new JsonObject { ["typeId"] = pier, ["x"] = sx * (r + 0.2), ["y"] = sy * (r + 0.2), ["storeyId"] = h.F.Storey })!["id"]!;
        var wt = (string)h.Run("architecture.createWallType", new JsonObject { ["name"] = "Outer", ["layers"] = new JsonArray(new JsonObject { ["material"] = mat, ["thickness"] = 0.6, ["core"] = true }) })!["id"]!;
        o["wall n"] = (string)h.Run("architecture.addWall", new JsonObject { ["typeId"] = wt, ["x1"] = -8, ["y1"] = 4.5, ["x2"] = 8, ["y2"] = 4.5, ["height"] = z0 + 1, ["storeyId"] = h.F.Storey })!["id"]!;
        o["wall s"] = (string)h.Run("architecture.addWall", new JsonObject { ["typeId"] = wt, ["x1"] = 8, ["y1"] = -4.5, ["x2"] = -8, ["y2"] = -4.5, ["height"] = z0 + 1, ["storeyId"] = h.F.Storey })!["id"]!;
        var st = (string)h.Run("architecture.createSlabType", new JsonObject { ["name"] = "Floor", ["layers"] = new JsonArray(new JsonObject { ["material"] = mat, ["thickness"] = 0.3, ["core"] = true }) })!["id"]!;
        o["floor"] = (string)h.Run("architecture.addSlab", new JsonObject { ["typeId"] = st, ["points"] = new JsonArray(J(-8, -5), J(8, -5), J(8, 5), J(-8, 5)), ["storeyId"] = h.F.Storey })!["id"]!;
        return o;
    }

    /// <summary>A hash of everything the interface and the exports get: each element's render as held, and its geometry's solids.</summary>
    static string Print(Held h)
    {
        var sb = new StringBuilder();
        foreach (var (id, item) in h.Render.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            sb.Append(id).Append(JsonSerializer.Serialize(item));
            foreach (var p in h.F.Session.Geometry(id)?.Parts ?? [])
                if (p.HasSolid) { var (a, b) = SolidHash.Of(p.Solid); sb.Append(a).Append(b); }
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    static void Caches(Fixture f, bool on)
    {
        Seams.Indexed = on;
        Session.SeamMemoOn = on;
        Flush.Indexed = on;
        StepMemo.On = on;
        MadeMemo.On = on;
        if (on == false) { StepMemo.Clear(); Solids.Made.Clear(); Flush.Moved.Clear(); }
        ((ManifoldBooleans)f.Session.Catalog.Get<ISolidBooleans>()!).Memo.On = on;
        f.Session.Tuning = on ? SessionTuning.Default : SessionTuning.Reference;
    }

    static List<string> Steps(bool cached, out long hits)
    {
        using var _ = Fixture.Seeded(4242);
        var h = new Held(F());
        Caches(h.F, cached);
        var prints = new List<string>();
        try
        {
            var ids = Massing(h);
            prints.Add(Print(h));
            // A pier moved: it cuts the dome's ring and the pendentive somewhere else.
            h.Run("structure.updateColumn", new JsonObject { ["id"] = ids["pier 1 1"], ["x"] = 4.6, ["y"] = 4.1 });
            prints.Add(Print(h));
            // A step of the pendentive changed (the last slice turned off): its steps before it come back from the memo.
            h.Run("studio.updateFeature", new JsonObject { ["id"] = ids["pendentive"], ["index"] = 1, ["set"] = new JsonObject { ["off"] = true } });
            prints.Add(Print(h));
            h.Undo();
            prints.Add(Print(h));
            h.Undo();
            prints.Add(Print(h));
            h.Redo();
            prints.Add(Print(h));
            // The whole model built anew (a snapshot, as an open does), held as the interface holds it.
            h.Take(h.F.Session.Snapshot());
            prints.Add(Print(h));
            hits = ((ManifoldBooleans)h.F.Session.Catalog.Get<ISolidBooleans>()!).Memo.Stats.Hits + h.F.Session.SeamHits + h.F.Session.Catalog.CandidatesKept;
        }
        finally { Caches(h.F, true); }
        return prints;
    }

    [Fact]
    public void The_caches_change_nothing_built_edited_undone_or_snapshot()
    {
        if (!ManifoldBooleans.Available) return;
        var without = Steps(cached: false, out var none);
        var with = Steps(cached: true, out var hits);
        Assert.Equal(0, none);
        Assert.True(hits > 0, "the caches were never used");
        Assert.Equal(without, with);
        // The edits did something.
        Assert.NotEqual(without[0], without[1]);
        Assert.NotEqual(without[1], without[2]);
    }

    [Fact]
    public void A_boolean_memo_gives_what_the_boolean_gives_and_fails_again_as_it_failed()
    {
        if (!ManifoldBooleans.Available) return;
        var b = new ManifoldBooleans();
        var box = Prism.Extrude([new(0, 0, 0), new(2, 0, 0), new(2, 2, 0), new(0, 2, 0)], [], new Vec3(0, 0, 2), "a")!;
        var tool = Prism.Extrude([new(1, 1, -1), new(3, 1, -1), new(3, 3, -1), new(1, 3, -1)], [], new Vec3(0, 0, 4), "b")!;
        var first = b.Difference(box, [tool])!;
        b.Memo.On = false;
        var plain = b.Difference(box, [tool])!;
        b.Memo.On = true;
        // A copy of the same content is the same key.
        var again = b.Difference(box with { }, [tool with { }])!;
        Assert.Equal(SolidHash.Of(plain), SolidHash.Of(first));
        Assert.Same(first, again);
        Assert.Equal(1, b.Memo.Stats.Hits);
        // Order is part of the key: a less b is not b less a.
        Assert.NotEqual(SolidHash.Of(first), SolidHash.Of(b.Difference(tool, [box])!));
        // A body that is not closed fails, and fails again from the memo the same way.
        var open = box with { Faces = box.Faces[1..] };
        var e1 = Assert.Throws<InvalidOperationException>(() => b.Difference(open, [tool]));
        var e2 = Assert.Throws<InvalidOperationException>(() => b.Difference(open, [tool]));
        Assert.Equal(e1.Message, e2.Message);
    }

    [Fact]
    public void Seams_found_by_the_grid_are_the_seams_of_the_plain_loop()
    {
        // A faceted dome beside a faceted ring of the same curve: thousands of faces each way.
        // A faceted drum and the same drum on it (their sides go on, face for face) and one a hair wider (tangent, not on it).
        var dome = Tessellated(0, 1);
        var ring = Tessellated(3, 1);
        var wider = Tessellated(0, 1.0001);
        var planes = Seams.Planes(ring).Concat(Seams.Planes(wider)).ToList();
        Assert.True(planes.Count > 64);
        Seams.Indexed = false;
        var plain = Seams.Edges(dome, planes);
        Seams.Indexed = true;
        var grid = Seams.Edges(dome, planes);
        Assert.Equal(plain, grid);
        Assert.NotEqual(Seams.Edges(dome, []).Count, grid.Count);
    }

    [Fact]
    public void A_tool_made_proud_by_normals_is_the_tool_of_the_plain_loop()
    {
        var host = Tessellated(0, 1);
        var tool = Tessellated(0, 1);
        Flush.Indexed = false;
        var plain = Flush.Proud(tool, host);
        Flush.Indexed = true;
        var fast = Flush.Proud(tool, host);
        Assert.Equal(plain.Vertices, fast.Vertices);
        Assert.NotSame(tool, fast);
    }

    /// <summary>A drum of many facets standing at <paramref name="z"/>, its radius scaled by <paramref name="k"/>.</summary>
    static Solid Tessellated(double z, double k)
    {
        var ring = Enumerable.Range(0, 400).Select(i => new Vec3(5 * k * Math.Cos(i * Math.PI / 200), 5 * k * Math.Sin(i * Math.PI / 200), z)).ToList();
        return Prism.Extrude(ring, [], new Vec3(0, 0, 3), "t")!;
    }

    [Fact]
    public void A_revolution_and_a_tool_made_proud_are_taken_back_as_they_were_made()
    {
        // A profile with an arc's chords turned half a turn: the same numbers, the same body (decision 3993).
        var profile = Enumerable.Range(0, 40).Select(i => new Vec3(3 + 0.5 * Math.Cos(i * Math.PI / 20), 0, 2 + 0.5 * Math.Sin(i * Math.PI / 20))).ToList();
        MadeMemo.On = false;
        var plain = Solids.Revolve(profile, [], Vec3.Zero, new Vec3(0, 0, 1), 180)!;
        MadeMemo.On = true;
        var first = Solids.Revolve([.. profile], [], Vec3.Zero, new Vec3(0, 0, 1), 180)!;
        var again = Solids.Revolve([.. profile], [], Vec3.Zero, new Vec3(0, 0, 1), 180)!;
        Assert.Equal(SolidHash.Of(plain), SolidHash.Of(first));
        Assert.Same(first, again);
        // Another angle is another body.
        Assert.NotEqual(SolidHash.Of(first), SolidHash.Of(Solids.Revolve(profile, [], Vec3.Zero, new Vec3(0, 0, 1), 179)!));
        // A tool made proud of a host, twice, and without the memo: the same vertices; a tool that does not move comes back itself.
        var host = Tessellated(0, 1);
        MadeMemo.On = false;
        var proudPlain = Flush.Proud(Tessellated(0, 1), host);
        MadeMemo.On = true;
        var proud1 = Flush.Proud(Tessellated(0, 1), host);
        var proud2 = Flush.Proud(Tessellated(0, 1), host);
        Assert.Equal(proudPlain.Vertices, proud1.Vertices);
        Assert.Equal(proud1.Vertices, proud2.Vertices);
        var apart = Tessellated(10, 1);
        Assert.Same(apart, Flush.Proud(apart, host));
    }
}
