using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// An intent a file carries for the recognisers (<see cref="ForeignIntents"/>, decision 1028: the Revit import's translator writes it
/// in the shapes Archicad's are read in): the IFC import hands it to them as Archicad's is handed, the gate measures what they make
/// (a curtain wall, a stair, a railing by their parts), and the set itself is no property of the element.
/// </summary>
public partial class IfcRecognitionTests
{
    static void Intent(Foreign x, string element, string key, JsonObject intent)
    {
        var p = x.F.Add("IFCPROPERTYSINGLEVALUE", S(ForeignIntents.Property), Null, Step.Typed("IFCTEXT", S(intent.ToJsonString())), Null);
        x.F.Add("IFCRELDEFINESBYPROPERTIES", x.G("intent-rel-" + key), Null, Null, Null, L([element]), x.F.Add("IFCPROPERTYSET", x.G("intent-" + key), Null, S(ForeignIntents.SetName), Null, L([p])));
    }

    /// <summary>
    /// A curtain wall of two bays given no body, its mullions and panels boxes of their own aggregated under it (as Revit's comes from
    /// rvt-ifc), and its grid as intent: Lapin's curtain wall, measured by its parts against those boxes; its parts not brought apart.
    /// </summary>
    [Fact]
    public void A_curtain_wall_of_mullions_and_panels_comes_in_as_lapins_from_the_intent_the_file_carries()
    {
        var x = new Foreign();
        var cw = x.Element("IFCCURTAINWALL", "cw", "Curtain Wall:Storefront", x.Place(0, 0, 0), Null, E("NOTDEFINED"));
        var parts = new List<string>();
        string Part(string type, string key, double x0, double x1, double y0, double y1, double z0, double z1, string predefined) =>
            x.F.Add(type, x.G(key), Null, S(key), Null, S(type == "IFCPLATE" ? "System Panel:Glazed" : "Rectangular Mullion:40 x 100"), x.Place(0, 0, 0),
                x.Shape(x.Box((x0 + x1) / 2, (y0 + y1) / 2, z0, x1 - x0, y1 - y0, z1 - z0)), Null, E(predefined));
        // Mullions up the ends and the middle (the full height), the bottom and top members between them; a glazed panel in each bay.
        foreach (var (i, u) in new[] { 0.0, 1480, 2960 }.Select((u, i) => (i, u))) parts.Add(Part("IFCMEMBER", $"m{i}", u, u + 40, -50, 50, 0, 2700, "MULLION"));
        foreach (var (i, (a, b)) in new[] { (40.0, 1480.0), (1520.0, 2960.0) }.Select((s, i) => (i, s)))
        {
            parts.Add(Part("IFCMEMBER", $"b{i}", a, b, -50, 50, 0, 40, "MULLION"));
            parts.Add(Part("IFCMEMBER", $"t{i}", a, b, -50, 50, 2660, 2700, "MULLION"));
            parts.Add(Part("IFCPLATE", $"p{i}", a, b, -12.7, 12.7, 40, 2660, "CURTAIN_PANEL"));
        }
        x.F.Add("IFCRELAGGREGATES", x.G("cw-agg"), Null, Null, Null, cw, L(parts));
        var section = new JsonObject { ["width"] = 0.04, ["depth"] = 0.1, ["offset"] = 0, ["engage"] = 0 };
        Intent(x, cw, "cw", new JsonObject
        {
            ["kind"] = "curtainWall", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(3, 0), ["base"] = 0, ["height"] = 2.7,
            ["spec"] = new JsonObject
            {
                ["u"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray(1.5) }, ["v"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray() },
                ["mullion"] = section.DeepClone(), ["transom"] = section.DeepClone(), ["boundary"] = section.DeepClone(), ["edge"] = true,
                ["panel"] = new JsonObject { ["thickness"] = 0.0254, ["kind"] = "glass" },
            },
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "curtain-intent.ifc")), null, out _);
        output.WriteLine(r.ToJson().ToJsonString());
        var w = f.Session.Model.Get(x.Gid("cw"))!;
        Assert.Equal(CurtainWalls.Class, w.Class);
        Assert.False(StoredBodies.Has(w));
        // Measured by its parts (its box, its panels, its frames' sections), and passing.
        var check = r.Fidelity!.Checks.Single(c => c.Id == w.Id);
        Assert.True(check.Pass, check.Reason);
        Assert.Contains("measured by its parts", check.Reason);
        // Its mullions and panels are Lapin's curtain wall's own: not brought apart.
        Assert.All(new[] { "m0", "m1", "b0", "t1", "p0", "p1" }, k => Assert.Null(f.Session.Model.Get(x.Gid(k))));
        // The translator's set is no property of the element.
        Assert.Null(w.Attrs["imported"]?["properties"]?[ForeignIntents.SetName]);
    }

    /// <summary>
    /// Forum topic 380: the same curtain wall with a window in its second bay (an IfcWindow aggregated under it, no panel there) and the
    /// window in its intent, as its doors are (decision 1184): Lapin's curtain wall window filling the cell, its GlobalId kept.
    /// </summary>
    [Fact]
    public void A_window_aggregated_in_a_curtain_wall_comes_back_as_its_curtain_wall_window()
    {
        var x = new Foreign();
        var cw = x.Element("IFCCURTAINWALL", "cw", "Curtain Wall:Storefront", x.Place(0, 0, 0), Null, E("NOTDEFINED"));
        var parts = new List<string>();
        string Part(string type, string key, double x0, double x1, double y0, double y1, double z0, double z1, string predefined) =>
            x.F.Add(type, x.G(key), Null, S(key), Null, S(type == "IFCPLATE" ? "System Panel:Glazed" : "Rectangular Mullion:40 x 100"), x.Place(0, 0, 0),
                x.Shape(x.Box((x0 + x1) / 2, (y0 + y1) / 2, z0, x1 - x0, y1 - y0, z1 - z0)), Null, E(predefined));
        foreach (var (i, u) in new[] { 0.0, 1480, 2960 }.Select((u, i) => (i, u))) parts.Add(Part("IFCMEMBER", $"m{i}", u, u + 40, -50, 50, 0, 2700, "MULLION"));
        foreach (var (i, (a, b)) in new[] { (40.0, 1480.0), (1520.0, 2960.0) }.Select((s, i) => (i, s)))
        {
            parts.Add(Part("IFCMEMBER", $"b{i}", a, b, -50, 50, 0, 40, "MULLION"));
            parts.Add(Part("IFCMEMBER", $"t{i}", a, b, -50, 50, 2660, 2700, "MULLION"));
            if (i == 0) parts.Add(Part("IFCPLATE", $"p{i}", a, b, -12.7, 12.7, 40, 2660, "CURTAIN_PANEL"));
        }
        // The window: OverallHeight and OverallWidth the cell's.
        parts.Add(x.Element("IFCWINDOW", "win", "W1", x.Place(0, 0, 0), x.Shape(x.Box(2240, 0, 40, 1440, 60, 2620)), "2620.", "1440.", E("WINDOW"), E("SINGLE_PANEL"), Null));
        x.F.Add("IFCRELAGGREGATES", x.G("cw-agg"), Null, Null, Null, cw, L(parts));
        var section = new JsonObject { ["width"] = 0.04, ["depth"] = 0.1, ["offset"] = 0, ["engage"] = 0 };
        Intent(x, cw, "cw", new JsonObject
        {
            ["kind"] = "curtainWall", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(3, 0), ["base"] = 0, ["height"] = 2.7,
            ["spec"] = new JsonObject
            {
                ["u"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray(1.5) }, ["v"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray() },
                ["mullion"] = section.DeepClone(), ["transom"] = section.DeepClone(), ["boundary"] = section.DeepClone(), ["edge"] = true,
                ["panel"] = new JsonObject { ["thickness"] = 0.0254, ["kind"] = "glass" },
            },
            ["windows"] = new JsonArray(new JsonObject { ["cell"] = "panel:1:0", ["id"] = x.Gid("win"), ["name"] = "W1", ["width"] = 1.44, ["height"] = 2.62, ["typeName"] = "Storefront window" }),
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "curtain-window-intent.ifc")), null, out _);
        output.WriteLine(r.ToJson().ToJsonString());
        var w = f.Session.Model.Get(x.Gid("cw"))!;
        Assert.Equal(CurtainWalls.Class, w.Class);
        var window = f.Session.Model.Get(x.Gid("win"))!;
        Assert.Equal(IfcClass.Window, window.Class);
        Assert.Single(f.Session.Model.OfClass(IfcClass.Window));
        Assert.Equal(w.Id, CurtainCells.WallOf(f.Session.Model, window)!.Id);
        Assert.Equal("panel:1:0", window.Str(CurtainCells.CellKey));
        var seat = CurtainCells.SeatOf(f.Session.Model, window)!;
        Assert.Null(seat.Problem);
        Assert.Equal(1.44, seat.Placed.Width, 6);
        Assert.Equal(2.62, seat.Placed.Height, 6);
        Assert.Equal("Storefront window", f.Session.Model.RelatingOf(window.Id, IfcClass.RelDefinesByType)!.Name);
    }

    /// <summary>The same curtain wall's intent with its middle line where the file has none: the gate brings it as the file has it.</summary>
    [Fact]
    public void A_curtain_wall_whose_intent_differs_from_its_parts_stays_as_the_file_has_it()
    {
        var x = new Foreign();
        var cw = x.Element("IFCCURTAINWALL", "cw", "Curtain Wall", x.Place(0, 0, 0), Null, E("NOTDEFINED"));
        var parts = new List<string>();
        foreach (var (i, u) in new[] { 0.0, 2960 }.Select((u, i) => (i, u)))
            parts.Add(x.F.Add("IFCMEMBER", x.G($"m{i}"), Null, S($"m{i}"), Null, Null, x.Place(0, 0, 0), x.Shape(x.Box(u + 20, 0, 0, 40, 100, 2700)), Null, E("MULLION")));
        parts.Add(x.F.Add("IFCPLATE", x.G("p"), Null, S("p"), Null, S("System Panel:Glazed"), x.Place(0, 0, 0), x.Shape(x.Box(1500, 0, 0, 2920, 25.4, 2700)), Null, E("CURTAIN_PANEL")));
        x.F.Add("IFCRELAGGREGATES", x.G("cw-agg"), Null, Null, Null, cw, L(parts));
        var section = new JsonObject { ["width"] = 0.04, ["depth"] = 0.1, ["offset"] = 0, ["engage"] = 0 };
        Intent(x, cw, "cw", new JsonObject
        {
            ["kind"] = "curtainWall", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(3, 0), ["base"] = 0, ["height"] = 2.7,
            ["spec"] = new JsonObject
            {
                ["u"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray(1.5) }, ["v"] = new JsonObject { ["mode"] = "offsets", ["offsets"] = new JsonArray() },
                ["mullion"] = section.DeepClone(), ["transom"] = section.DeepClone(), ["boundary"] = section.DeepClone(), ["edge"] = true,
                ["panel"] = new JsonObject { ["thickness"] = 0.0254, ["kind"] = "glass" },
            },
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "curtain-intent-off.ifc")), null, out _);
        var check = r.Fidelity!.Checks.Single(c => c.Id == x.Gid("cw"));
        Assert.False(check.Pass);
        // Its parts come in as the references they are.
        Assert.True(StoredBodies.Has(f.Session.Model.Get(x.Gid("p"))!));
        Assert.NotEqual(CurtainWalls.Class, f.Session.Model.Get(x.Gid("cw"))?.Class);
    }

    /// <summary>A flat roof of one body said as a flat roof of layers (Revit's footprint roof): Lapin's deck under its covering.</summary>
    [Fact]
    public void A_flat_roof_said_by_its_intent_comes_in_as_a_deck_under_its_covering()
    {
        var x = new Foreign();
        // A triangulated body (rvt-ifc's), which gives no prism to read its layers from.
        var body = TriangulatedPrism(x, Plan([(0, 0), (6000, 0), (6000, 4000), (0, 4000)], 2200), (0, 0, 338));
        var roof = x.Element("IFCROOF", "roof", "Basic Roof:Warm Roof", x.Place(0, 0, 0), x.Shape(body, "Tessellation"), E("NOTDEFINED"));
        Intent(x, roof, "roof", new JsonObject
        {
            ["kind"] = "roof", ["shape"] = "flat", ["contour"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)), ["z"] = 2.2,
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Timber joists", ["thickness"] = 0.2 }, new JsonObject { ["material"] = "Rigid insulation", ["thickness"] = 0.118 },
                new JsonObject { ["material"] = "Asphalt", ["thickness"] = 0.02 }),
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "roof-intent.ifc")), null, out _);
        var e = f.Session.Model.Get(x.Gid("roof"))!;
        Assert.Equal(IfcClass.Roof, e.Class);
        Assert.False(StoredBodies.Has(e));
        Assert.Equal("flat", e.Str("shape"));
        Assert.Equal("Timber joists", e.Str(RoofCoverings.DeckKey));
        Assert.Equal(0.318, e.Num("deckThickness"), 6);
        Assert.Equal(0.02, e.Num("coveringThickness"), 6);
        var check = r.Fidelity!.Checks.Single(c => c.Id == e.Id);
        Assert.True(check.Pass, check.Reason);
    }

    /// <summary>
    /// A gable roof, one body (Revit's extrusion roof), said by its contour and planes: Lapin's roof of the roof configurator, its ridge
    /// where the file's is, of one pitch or of two (decision 1031: planes of other pitches meet on their true joint, where before the
    /// steeper one's top stood 12 mm above the file's ridge and the gate kept it as the file has it).
    /// </summary>
    [Theory]
    [InlineData(40, true)]
    [InlineData(45, true)]
    [InlineData(60, true)]
    public void A_sloped_roof_said_by_its_planes_comes_in_as_lapins_roof(double north, bool native)
    {
        var x = new Foreign();
        double ts = 0.2 / Math.Cos(40 * Math.PI / 180), tn = 0.2 / Math.Cos(north * Math.PI / 180), ks = Math.Tan(40 * Math.PI / 180), kn = Math.Tan(north * Math.PI / 180);
        // The undersides meet where 3 + y ks = 3 + (6 − y) kn, the tops where ts + y ks = tn + (6 − y) kn.
        var (yu, yt) = (6 * kn / (ks + kn), (6 * kn + tn - ts) / (ks + kn));
        (double, double, double) P(double y, double z) => (0, y * 1000, z * 1000);
        // The profile across (y, z), from the undersides' ridge (every corner seen from it), swept 10 m along x.
        var ring = new[] { P(yu, 3 + yu * ks), P(6, 3), P(6, 3 + tn), P(yt, 3 + ts + yt * ks), P(0, 3 + ts), P(0, 3) };
        var roof = x.Element("IFCROOF", "roof", "Basic Roof:Metal", x.Place(0, 0, 0), x.Shape(TriangulatedPrism(x, ring, (10000, 0, 0)), "Tessellation"), E("NOTDEFINED"));
        Intent(x, roof, "roof", new JsonObject
        {
            ["kind"] = "roof", ["contour"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6)), ["z"] = 3,
            ["edges"] = new JsonArray(
                new JsonObject { ["kind"] = "eave", ["pitch"] = 40, ["overhang"] = 0, ["cut"] = "plumb" }, new JsonObject { ["kind"] = "gable", ["pitch"] = 0, ["overhang"] = 0 },
                new JsonObject { ["kind"] = "eave", ["pitch"] = north, ["overhang"] = 0, ["cut"] = "plumb" }, new JsonObject { ["kind"] = "gable", ["pitch"] = 0, ["overhang"] = 0 }),
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Metal panels", ["thickness"] = 0.2 }),
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "roof-planes.ifc")), null, out _);
        var check = r.Fidelity!.Checks.Single(c => c.Id == x.Gid("roof"));
        output.WriteLine(check.Reason ?? "");
        Assert.Equal(native, check.Pass);
        var e = f.Session.Model.Get(x.Gid("roof"))!;
        Assert.Equal(native, e.Class == IfcClass.Roof && !StoredBodies.Has(e));
        if (!native) Assert.Contains("at the top", check.Reason);
    }

    /// <summary>A prism of any simple ring as an IfcTriangulatedFaceSet: its caps by ear clipping (a stair's stepped profile is not convex).</summary>
    static string TriangulatedAnyPrism(Foreign x, IReadOnlyList<(double X, double Y, double Z)> ring, (double X, double Y, double Z) sweep, Func<(double X, double Y, double Z), Vec2> flat)
    {
        var n = ring.Count;
        var p2 = ring.Select(flat).ToList();
        var ccw = Polygon2.SignedArea(p2) > 0;
        var left = Enumerable.Range(0, n).ToList();
        var caps = new List<(int, int, int)>();
        while (left.Count > 3)
        {
            for (var i = 0; i < left.Count; i++)
            {
                var (a, b, c) = (left[(i - 1 + left.Count) % left.Count], left[i], left[(i + 1) % left.Count]);
                var turn = Vec2.Cross(p2[b] - p2[a], p2[c] - p2[b]);
                if (ccw ? turn <= 1e-12 : turn >= -1e-12) continue;
                var tri = new[] { p2[a], p2[b], p2[c] };
                if (left.Any(k => k != a && k != b && k != c && Polygon2.Contains(tri, p2[k]))) continue;
                caps.Add((a, b, c));
                left.RemoveAt(i);
                break;
            }
        }
        caps.Add((left[0], left[1], left[2]));
        var pts = ring.Concat(ring.Select(p => (X: p.X + sweep.X, Y: p.Y + sweep.Y, Z: p.Z + sweep.Z))).ToList();
        var tris = new List<(int, int, int)>();
        foreach (var (a, b, c) in caps) { tris.Add((a, c, b)); tris.Add((n + a, n + b, n + c)); }
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            tris.Add((i, j, n + j));
            tris.Add((i, n + j, n + i));
        }
        var list = x.F.Add("IFCCARTESIANPOINTLIST3D", "(" + string.Join(",", pts.Select(p => $"({R(p.X)},{R(p.Y)},{R(p.Z)})")) + ")");
        return x.F.Add("IFCTRIANGULATEDFACESET", list, Null, ".T.", "(" + string.Join(",", tris.Select(t => $"({t.Item1 + 1},{t.Item2 + 1},{t.Item3 + 1})")) + ")", Null);
    }

    /// <summary>
    /// A straight monolithic run of three risers (Revit's, one solid of steps on a waist, its last tread at the top floor) under an
    /// IfcStair of no body, said as Lapin's concrete stair: made so, measured by its parts against the run, and passing.
    /// </summary>
    [Fact]
    public void A_monolithic_run_said_by_its_intent_comes_in_as_lapins_stair()
    {
        var x = new Foreign();
        var (k, h, b, waist, width) = (3, 0.18, 0.3, 0.19, 1.2);
        var wv = waist * Math.Sqrt(h * h + b * b) / b;
        // Its profile along y (up the run), z up: steps from the floor, the last tread at the top, the soffit under the inner corners.
        var prof = new List<(double U, double Z)> { (0, 0), (0, h) };
        for (var i = 1; i < k; i++) { prof.Add((i * b, i * h)); prof.Add((i * b, (i + 1) * h)); }
        prof.Add((k * b, k * h));
        prof.Add((k * b, k * h - wv));
        prof.Add((wv * b / h, 0));
        var ring = prof.Select(p => (X: 2000.0, Y: 1000 + p.U * 1000, Z: p.Z * 1000)).ToList();
        var run = TriangulatedAnyPrism(x, ring, (width * 1000, 0, 0), p => new Vec2(p.Y, p.Z));
        var stair = x.Element("IFCSTAIR", "stair", "Stair", x.Place(0, 0, 0), Null, E("STRAIGHT_RUN_STAIR"));
        var flight = x.F.Add("IFCSTAIRFLIGHT", x.G("run"), Null, S("Monolithic Run"), Null, Null, x.Place(0, 0, 0), x.Shape(run, "Tessellation"), Null, Null, Null, Null, Null, E("STRAIGHT"));
        x.F.Add("IFCRELAGGREGATES", x.G("stair-agg"), Null, Null, Null, stair, L([flight]));
        Intent(x, stair, "stair", new JsonObject
        {
            ["kind"] = "stair", ["at"] = new JsonArray(2 + width / 2, 1), ["rotation"] = 90, ["risers"] = k, ["tread"] = b, ["width"] = width, ["base"] = 0, ["height"] = k * h,
            ["waist"] = waist, ["treadThickness"] = 0,
            ["clad"] = new JsonObject { ["bed"] = 0, ["riserThickness"] = 0, ["riserBed"] = 0, ["nosing"] = 0, ["topTread"] = true, ["foot"] = 0, ["firstRiserSetBack"] = 0 },
        });
        var f = Full();
        var r = IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "stair-intent.ifc")), null, out _);
        var check = r.Fidelity!.Checks.Single(c => c.Id == x.Gid("stair"));
        output.WriteLine(check.Reason ?? "");
        Assert.True(check.Pass, check.Reason);
        var e = f.Session.Model.Get(x.Gid("stair"))!;
        Assert.False(StoredBodies.Has(e));
        Assert.Equal(k, e.Num("risers"));
        // Its run is the stair's own: not brought apart.
        Assert.Null(f.Session.Model.Get(x.Gid("run")));
    }

    /// <summary>Rails between a railing's top and bottom rail (Revit's horizontal rails): its middle rails, read and built as the body has them.</summary>
    [Fact]
    public void A_railing_of_several_rails_reads_its_middle_rails()
    {
        static IReadOnlyList<Vec3> Bar(double x0, double x1, double z0, double z1, double s = 0.02) =>
            [new(x0, -s / 2, z0), new(x1, -s / 2, z0), new(x1, s / 2, z0), new(x0, s / 2, z0), new(x0, -s / 2, z1), new(x1, -s / 2, z1), new(x1, s / 2, z1), new(x0, s / 2, z1)];
        var bodies = new List<IReadOnlyList<Vec3>>
        {
            Bar(-0.0125, 0.0125, 0, 1.0, 0.025), Bar(2.9875, 3.0125, 0, 1.0, 0.025),
            Bar(0, 3, 1.0, 1.05, 0.05),
            Bar(0, 3, 0.248, 0.252, 0.004), Bar(0, 3, 0.498, 0.502, 0.004), Bar(0, 3, 0.748, 0.752, 0.004),
        };
        var (fit, why) = RailingFits.Read(bodies, new Vec2(1, 0), 0);
        Assert.True(fit != null, why);
        Assert.Equal(["posts", "posts", "rail:top", "rail:bottom", "rail:middle", "rail:middle"], fit!.Roles);
        Assert.Equal(2, (fit.Parts["middle"] as JsonArray)!.Count);
        var built = Lapin.Architecture.Stairs.Railings.Built([new Vec3(0, 0, 0), new Vec3(3, 0, 0)], fit.Parts);
        Assert.Equal(2, built.Single(b => b.Key == "rail:middle").Solids.Count);
    }
}
