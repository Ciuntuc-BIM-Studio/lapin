using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Speckle;
using Lapin.Structure;
using Microsoft.Extensions.DependencyInjection;
using Speckle.Objects.Data;
using Speckle.Objects.Other;
using Speckle.Sdk;
using Speckle.Sdk.Api;
using Speckle.Sdk.Models;
using Speckle.Sdk.Models.Collections;
using SMesh = Speckle.Objects.Geometry.Mesh;

namespace Lapin.Engine.Tests;

/// <summary>
/// Recognising a Speckle version's columns, beams, doors and windows (docs/plan-speckle.md), under the same fidelity gate as
/// its walls and slabs, no network: a rectangular concrete column and beam made native with their sections; a steel column
/// and beam of no parametric section made with their bodies' own outlines; a door in a recognised wall that no configurator
/// makes as its body is staying a reference in the wall's native opening; and a column moved, then removed, by later versions.
/// </summary>
// One at a time: Speckle's SDK keeps one type loader, which setting it up again resets.
[Collection("Speckle SDK")]
public sealed class SpeckleMembersTests
{
    const string Server = "https://speckle.test";

    static (Fixture F, SpeckleModule Module) Project()
    {
        var module = new SpeckleModule();
        return (new Fixture(new ArchitectureModule(), new StructureModule(), module), module);
    }

    /// <summary>
    /// A prism in millimetres: <paramref name="outline"/> (in its own u, v) swept from <paramref name="from"/> to <paramref name="to"/>,
    /// <paramref name="place"/> taking (u, v, w) to x, y, z; its caps triangulated (the outline may be concave).
    /// </summary>
    static SMesh Sweep(string appId, (double U, double V)[] outline, double from, double to, Func<double, double, double, Vec3> place)
    {
        var n = outline.Length;
        double area = 0;
        for (var i = 0; i < n; i++) { var j = (i + 1) % n; area += outline[i].U * outline[j].V - outline[j].U * outline[i].V; }
        var o = area < 0 ? [.. outline.Reverse()] : outline;
        var v = new List<double>();
        foreach (var w in new[] { from, to })
            foreach (var (u, vv) in o) { var p = place(u, vv, w); v.AddRange([p.X, p.Y, p.Z]); }
        var tris = Triangulator.Face([.. o.Select(p => new Vec3(p.U, p.V, 0))], [.. Enumerable.Range(0, n)], null, Vec3.UnitZ);
        var f = new List<int>();
        foreach (var (a, b, c) in tris) f.AddRange([3, a, c, b, 3, n + a, n + b, n + c]);
        for (var i = 0; i < n; i++) f.AddRange([4, i, (i + 1) % n, n + (i + 1) % n, n + i]);
        // The place may mirror (u, v, w) → (x, y, z): the faces then turned the other way, so the solid's outside stays outside.
        var p0 = place(0, 0, 0);
        var mirrored = Vec3.Dot(Vec3.Cross(place(1, 0, 0) - p0, place(0, 1, 0) - p0), place(0, 0, 1) - p0) < 0;
        if (mirrored)
            for (var i = 0; i < f.Count;)
            {
                var k = f[i];
                f.Reverse(i + 1, k);
                i += k + 1;
            }
        return new SMesh { applicationId = appId + "/mesh", units = "mm", vertices = v, faces = f };
    }

    static (double, double)[] Rect(double w, double d) => [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)];

    /// <summary>A wide-flange I, h deep, b wide, web tw, flanges tf, about its centre (no root radii: an outline, not a catalogue profile).</summary>
    static (double, double)[] I(double h, double b, double tw, double tf) =>
        [(-b / 2, -h / 2), (b / 2, -h / 2), (b / 2, -h / 2 + tf), (tw / 2, -h / 2 + tf), (tw / 2, h / 2 - tf), (b / 2, h / 2 - tf), (b / 2, h / 2),
         (-b / 2, h / 2), (-b / 2, h / 2 - tf), (-tw / 2, h / 2 - tf), (-tw / 2, -h / 2 + tf), (-b / 2, -h / 2 + tf)];

    static DataObject Obj(string appId, string category, string type, SMesh body) => new()
    {
        applicationId = appId, name = $"{category} - {type}", displayValue = [body],
        properties = new() { ["category"] = category, ["type"] = type },
    };

    /// <summary>A column standing at (x, y) from z0 to z1 (mm), its section given about its centre.</summary>
    static DataObject Column(string appId, (double, double)[] section, double x, double y, double z0 = 0, double z1 = 3000, string type = "Concrete-Rectangular-Column: 400 x 400mm") =>
        Obj(appId, "Structural Columns", type, Sweep(appId, section, z0, z1, (u, v, w) => new Vec3(x + u, y + v, w)));

    /// <summary>A beam along x from x0 to x1 at y, its top at <paramref name="top"/> (mm), its section given (width across, depth up) about its centre.</summary>
    static DataObject Beam(string appId, (double, double)[] section, double depth, double x0, double x1, double y, double top, string type) =>
        Obj(appId, "Structural Framing", type, Sweep(appId, section, x0, x1, (u, v, w) => new Vec3(w, y + u, top - depth / 2 + v)));

    static RootCollection Version(params Base[] objects)
    {
        SpeckleSdk.Ensure();
        var root = new RootCollection { name = "Structure", applicationId = "structure-root", elements = [new Collection { name = "Level 1", elements = [.. objects] }] };
        var level = new DataObject { name = "Level 1", displayValue = [], properties = [] };
        level["elevation"] = 0.0;
        level["units"] = "mm";
        root["levelProxies"] = new List<LevelProxy> { new() { applicationId = "level-1", value = level, objects = [.. objects.Select(o => o.applicationId!)] } };
        return root;
    }

#pragma warning disable CS0618
    static async Task<Base> RoundTrip(Base root)
    {
        var ops = SpeckleSdk.Services.GetRequiredService<IOperations>();
        return await ops.DeserializeAsync(ops.Serialize(root));
    }
#pragma warning restore CS0618

    static JsonObject Receive(Fixture f, SpeckleModule module, Base root, string version)
    {
        module.Prime(new SpeckleFetched(new SpeckleSource(Server, "p1", "m1", "Structure", version, "revit"), root));
        return f.Run("speckle.receive", new JsonObject { ["projectId"] = "p1", ["modelId"] = "m1", ["versionId"] = version, ["recognize"] = true })!.AsObject();
    }

    static Entity? ByApp(Fixture f, string app) => f.Model.Entities.SingleOrDefault(e => (string?)(e.Attrs[SpeckleReceive.Key] as JsonObject)?["applicationId"] == app && e.Class != IfcClass.BuildingStorey);
    static bool Native(Entity e) => !StoredBodies.Has(e);
    static double Volume(Fixture f, string id) => f.Session.Reader.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    [Fact]
    public async Task A_rectangular_column_and_beam_come_in_native_with_their_sections()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(
            Column("c1", Rect(400, 400), 5000, 5000),
            Beam("b1", Rect(300, 600), 600, 0, 6000, 2000, 3000, "Concrete-Rectangular Beam: 300 x 600mm"))), "v1");
        Assert.Equal(2, (int)r["recognized"]!);
        var c = ByApp(f, "c1")!;
        Assert.Equal(IfcClass.Column, c.Class);
        Assert.True(Native(c));
        var (lo, hi) = f.Bounds(c.Id);
        Assert.Equal(4.8, lo.X, 3); Assert.Equal(5.2, hi.X, 3); Assert.Equal(0, lo.Z, 3); Assert.Equal(3.0, hi.Z, 3);
        var b = ByApp(f, "b1")!;
        Assert.Equal(IfcClass.Beam, b.Class);
        Assert.True(Native(b));
        (lo, hi) = f.Bounds(b.Id);
        Assert.Equal(6.0, hi.X - lo.X, 3); Assert.Equal(0.3, hi.Y - lo.Y, 3); Assert.Equal(2.4, lo.Z, 3); Assert.Equal(3.0, hi.Z, 3);
        // Provenance kept, and they cut nothing they meet (a column's priority the wall's).
        Assert.Equal("native", (string?)c.Attrs[SpeckleReceive.Key]!["recognition"]);
        Assert.Equal(50, c.Num("cutPriority"));
    }

    [Fact]
    public async Task A_steel_column_and_beam_of_no_parametric_section_come_in_with_their_bodies_own_outlines()
    {
        var (f, module) = Project();
        var shape = I(260, 260, 8, 12);
        var r = Receive(f, module, await RoundTrip(Version(
            Column("c1", shape, 3000, 1000, type: "W-Wide Flange-Column: W10X49"),
            Beam("b1", I(400, 180, 8, 13), 400, 0, 5000, 4000, 3000, "W-Wide Flange: W16X36"))), "v1");
        Assert.Equal(2, (int)r["recognized"]!);
        var c = ByApp(f, "c1")!;
        Assert.Equal(IfcClass.Column, c.Class);
        var area = (260 * 12 * 2 + (260 - 24) * 8) / 1e6;
        Assert.Equal(area * 3, Volume(f, c.Id), 6);
        Assert.Equal("outline", (string?)f.Model.RelatingOf(c.Id, IfcClass.RelDefinesByType)!.Attrs["section"]!["kind"]);
        var b = ByApp(f, "b1")!;
        Assert.Equal(IfcClass.Beam, b.Class);
        Assert.Equal((180 * 13 * 2 + (400 - 26) * 8) / 1e6 * 5, Volume(f, b.Id), 6);
        // A column turned 30° comes in turned.
        var (g, module2) = Project();
        var turned = Column("c2", shape, 0, 0);
        var a = Math.PI / 6;
        turned.displayValue = [Sweep("c2", shape, 0, 3000, (u, v, w) => new Vec3(u * Math.Cos(a) - v * Math.Sin(a), u * Math.Sin(a) + v * Math.Cos(a), w))];
        Receive(g, module2, await RoundTrip(Version(turned)), "v1");
        var c2 = ByApp(g, "c2")!;
        Assert.True(Native(c2));
        // Its plan read to 0.1 mm across the turn: within the gate, not to the cubic millimetre.
        Assert.True(Math.Abs(Volume(g, c2.Id) / (area * 3) - 1) < 0.005);
    }

    /// <summary>
    /// A round column as Revit facets it (24 sides, no corner on the axes: 397 mm across one way for a 400 mm column): Lapin's
    /// circle, chorded by its own rule, is over 1 mm off those facets, so it comes in as the 24-sided polygon it is, exactly.
    /// </summary>
    [Fact]
    public async Task A_faceted_round_column_comes_in_as_the_polygon_its_facets_are()
    {
        var (f, module) = Project();
        var ring = Enumerable.Range(0, 24).Select(i => (200 * Math.Cos((i + 0.5) * Math.PI / 12), 200 * Math.Sin((i + 0.5) * Math.PI / 12))).ToArray();
        Receive(f, module, await RoundTrip(Version(Column("c1", ring, 500, 500, type: "Circular-Column"))), "v1");
        var c = ByApp(f, "c1")!;
        Assert.True(Native(c));
        var area = 0.5 * 24 * 0.2 * 0.2 * Math.Sin(Math.PI / 12);
        Assert.Equal(area * 3, Volume(f, c.Id), 6);
    }

    /// <summary>A beam running 40 mm into the columns at its ends, as Revit's meshes show it: native, its whole length, the columns too.</summary>
    [Fact]
    public async Task A_beam_running_into_its_columns_keeps_its_length()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(
            Column("c1", Rect(400, 400), 0, 0, 0, 3600), Column("c2", Rect(400, 400), 6000, 0, 0, 3600),
            Beam("b1", Rect(300, 600), 600, 160, 5840, 0, 3000, "Concrete-Rectangular Beam: 300 x 600mm"))), "v1");
        Assert.Equal(3, (int)r["recognized"]!);
        var b = ByApp(f, "b1")!;
        var (lo, hi) = f.Bounds(b.Id);
        Assert.Equal(0.16, lo.X, 4); Assert.Equal(5.84, hi.X, 4);
        Assert.True(b.Bool(Beams.ThroughColumnsKey));
    }

    /// <summary>
    /// Beams as Revit sends a family's instances (snowdon structural's framing): one definition's mesh, each beam an instance of it
    /// placed by its transform. Recognised together, each is measured where it stands.
    /// </summary>
    [Fact]
    public async Task Beams_that_are_instances_of_one_definition_come_in_native_each_where_it_stands()
    {
        var (f, module) = Project();
        var def = Sweep("beam-def", Rect(300, 600), 0, 5000, (u, v, w) => new Vec3(w, u, -300 + v));
        global::Speckle.DoubleNumerics.Matrix4x4 At(double x, double y, double z) => new(1, 0, 0, x, 0, 1, 0, y, 0, 0, 1, z, 0, 0, 0, 1);
        var beams = new[] { (1000.0, 0.0, 3000.0), (1000.0, 4000.0, 3000.0), (2000.0, 8000.0, 2500.0) }.Select((p, i) => (Base)new DataObject
        {
            applicationId = $"b{i}", name = "Structural Framing - Concrete-Rectangular Beam: 300 x 600mm",
            properties = new() { ["category"] = "Structural Framing", ["type"] = "300 x 600mm" },
            displayValue = [new global::Speckle.Sdk.Models.Instances.InstanceProxy { applicationId = $"b{i}/i", definitionId = "beam-type", transform = At(p.Item1, p.Item2, p.Item3), units = "mm", maxDepth = 0 }],
        }).ToArray();
        var root = Version(beams);
        root.elements.Add(new Collection { name = "definitionGeometry", elements = [def] });
        root["instanceDefinitionProxies"] = new List<global::Speckle.Sdk.Models.Instances.InstanceDefinitionProxy> { new() { applicationId = "beam-type", name = "Beam", objects = ["beam-def/mesh"], maxDepth = 0 } };
        var r = Receive(f, module, await RoundTrip(root), "v1");
        Assert.True(3 == (int)r["recognized"]!, r["recognition"]!.ToJsonString());
        var (lo, hi) = f.Bounds(ByApp(f, "b2")!.Id);
        Assert.Equal(2.0, lo.X, 4); Assert.Equal(7.0, hi.X, 4); Assert.Equal(1.9, lo.Z, 4); Assert.Equal(2.5, hi.Z, 4);
    }

    /// <summary>
    /// Two steel beams of one box, one type name, and different sections (a web 8 mm and one 14 mm): each its own native type,
    /// each its own body. A type made for one outline is never another's, though their labels are the same.
    /// </summary>
    [Fact]
    public async Task Beams_of_one_box_and_type_name_but_other_sections_take_types_of_their_own()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(
            Beam("b1", I(400, 180, 8, 13), 400, 0, 5000, 0, 3000, "W16X36"),
            Beam("b2", I(400, 180, 14, 13), 400, 0, 5000, 3000, 3000, "W16X36"))), "v1");
        Assert.Equal(2, (int)r["recognized"]!);
        Assert.Equal((180 * 13 * 2 + 374 * 8) / 1e6 * 5, Volume(f, ByApp(f, "b1")!.Id), 6);
        Assert.Equal((180 * 13 * 2 + 374 * 14) / 1e6 * 5, Volume(f, ByApp(f, "b2")!.Id), 6);
        var types = new[] { "b1", "b2" }.Select(a => f.Model.RelatingOf(ByApp(f, a)!.Id, IfcClass.RelDefinesByType)!).ToList();
        Assert.NotEqual(types[0].Id, types[1].Id);
        Assert.StartsWith("W16X36", types[0].Name);
    }

    [Fact]
    public async Task A_door_no_configurator_makes_stays_a_reference_in_its_recognised_walls_native_opening()
    {
        var (f, module) = Project();
        // The wall's body with the door's hole through it (900 × 2100 from the floor), a prism across its thickness.
        var hole = new (double, double)[] { (0, 0), (1000, 0), (1000, 2100), (1900, 2100), (1900, 0), (4000, 0), (4000, 2800), (0, 2800) };
        var wall = Obj("w1", "Walls", "Generic - 200mm", Sweep("w1", hole, 0, 200, (u, v, w) => new Vec3(u, w, v)));
        // The door: a slab of a leaf in the hole, nothing a configurator makes (no frame, no lining).
        var door = Obj("d1", "Doors", "Single-Flush: 900 x 2100mm", Sweep("d1", Rect(900, 2100), -30, 30, (u, v, w) => new Vec3(1450 + u, 100 + w, 1050 + v)));
        var r = Receive(f, module, await RoundTrip(Version(wall, door)), "v1");
        var w1 = ByApp(f, "w1")!;
        Assert.True(Native(w1));
        Assert.Equal(IfcClass.Wall, w1.Class);
        var opening = Assert.Single(f.Model.RelatedOf(w1.Id, IfcClass.RelVoidsElement));
        Assert.Empty(f.Model.RelatedOf(opening.Id, IfcClass.RelFillsElement));
        var d1 = ByApp(f, "d1")!;
        Assert.True(StoredBodies.Has(d1));
        Assert.Equal(IfcClass.Door, d1.Class);
        Assert.Equal(1, (int)r["recognition"]!["kept"]![SpeckleRecognition.FillDiffers]!);
        // The wall's body is the received one, hole and all.
        Assert.Equal((4 * 2.8 - 0.9 * 2.1) * 0.2, Volume(f, w1.Id), 6);
        Assert.NotNull(Groups.Of(f.Model, d1.Id));
        Assert.Equal(Spatial.StoreyOf(f.Model, w1.Id)!.Id, Spatial.StoreyOf(f.Model, d1.Id)!.Id);
    }

    /// <summary>Boxes (each eight corners in <see cref="JoineryFitTests"/>' order, metres) as one Speckle mesh in mm, joined by the triangles given (box, corner).</summary>
    static SMesh Boxes(string appId, IReadOnlyList<IReadOnlyList<Vec3>> boxes, params ((int B, int C) A, (int B, int C) B, (int B, int C) C)[] bridges)
    {
        var v = boxes.SelectMany(b => b).SelectMany(p => new[] { p.X * 1000, p.Y * 1000, p.Z * 1000 }).ToList();
        int[][] quads = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]];
        var f = new List<int>();
        for (var i = 0; i < boxes.Count; i++) foreach (var q in quads) f.AddRange([4, .. q.Select(k => 8 * i + k)]);
        foreach (var (x, y, z) in bridges) f.AddRange([3, 8 * x.B + x.C, 8 * y.B + y.C, 8 * z.B + z.C]);
        return new SMesh { applicationId = appId, units = "mm", vertices = v, faces = f };
    }

    /// <summary>
    /// Revit's fire-exit door (decision 1098) in a 125 mm wall: its one-piece frame with wings over the wall's face, its leaf 58 mm off the
    /// floor, its handles; read by its parts and made Lapin's door with wings and a raised leaf, each part where the body's stands.
    /// </summary>
    [Fact]
    public async Task A_revit_door_with_a_winged_one_piece_frame_comes_in_native_measured_by_its_parts()
    {
        var (f, module) = Project();
        var hole = new (double, double)[] { (0, 0), (1000, 0), (1000, 2110), (1910, 2110), (1910, 0), (4000, 0), (4000, 2800), (0, 2800) };
        var wall = Obj("w1", "Walls", "Wall-Int_12P-100Blk-12P", Sweep("w1", hole, 0, 125, (u, v, w) => new Vec3(u, w, v)));
        var parts = JoineryFitTests.FireExitDoor(1.0);
        // The frame's five boxes one piece, as Revit's is: each wing joined to its jamb.
        static IReadOnlyList<Vec3> Box(double x0, double x1, double y0, double y1, double z0, double z1) =>
            [new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1)];
        var frame = Boxes("d1/frame", [Box(0.975, 1.048, -0.03, 0, 0, 2.11), Box(1, 1.07, 0, 0.114, 0, 2.11), Box(1.07, 1.84, 0, 0.114, 2.04, 2.11), Box(1.84, 1.91, 0, 0.114, 0, 2.11), Box(1.862, 1.935, -0.03, 0, 0, 2.11)],
            ((0, 2), (1, 0), (1, 4)), ((4, 3), (3, 1), (3, 5)));
        var door = new DataObject
        {
            applicationId = "d1", name = "Doors - 910x2110mm",
            displayValue = [frame, Boxes("d1/leaf", [Box(1.051, 1.859, 0.025, 0.069, 0.058, 2.059)]), Boxes("d1/h1", [Box(1.78, 1.83, -0.03, -0.025, 1.0, 1.05)]), Boxes("d1/h2", [Box(1.78, 1.83, 0.075, 0.08, 1.0, 1.05)])],
            properties = new() { ["category"] = "Doors", ["type"] = "910x2110mm" },
        };
        Assert.NotNull(parts);
        var r = Receive(f, module, await RoundTrip(Version(wall, door)), "v1");
        var d1 = ByApp(f, "d1")!;
        Assert.True(!StoredBodies.Has(d1), r["recognition"]!.ToJsonString());
        Assert.Equal(IfcClass.Door, d1.Class);
        var spec = JoinerySpec.From(f.Model.RelatingOf(d1.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!;
        Assert.NotNull(spec.Details?.Wings);
        Assert.Equal(0.058, spec.Sash.Rise!.Value, 6);
    }

    /// <summary>A solid as a Speckle mesh in mm, each face a polygon; triangles when a face has holes (a window through a wall's face).</summary>
    static SMesh MeshOf(string appId, Solid s)
    {
        var f = new List<int>();
        if (s.Faces.Any(x => x.Holes.Length > 0)) foreach (var (a, b, c) in Measure.Triangles(s)) f.AddRange([3, a, b, c]);
        else foreach (var face in s.Faces) f.AddRange([face.Outer.Length, .. face.Outer]);
        return new SMesh { applicationId = appId, units = "mm", vertices = [.. s.Vertices.SelectMany(v => new[] { v.X * 1000, v.Y * 1000, v.Z * 1000 })], faces = f };
    }

    /// <summary>
    /// snowdon's "Concrete 10"" (decision 1103): a wall with beam pockets at its end, each a recess 101 mm into one face, chamfered in plan
    /// (279 mm wide on the face, 178 mm at its back), 483 mm high: the wall comes in native with its pockets, its body the received one.
    /// Its faces are sent as polygons, the one the pockets cut concave (decision 1181: triangulated in its plane, not fanned over the
    /// pockets, which the gate's shape check would see).
    /// </summary>
    [Fact]
    public async Task A_wall_with_beam_pockets_at_its_end_comes_in_native_with_them()
    {
        var (f, module) = Project();
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var wallBox = Prism.ExtrudeFootprint([new(0, 0), new(3.0988, 0), new(3.0988, 0.254), new(0, 0.254)], 0, 3, "w");
        var pockets = new[] { 1.0, 2.0 }.Select(z => Prism.ExtrudeFootprint([new(3.0988 - 0.279, -0.05), new(3.2, -0.05), new(3.2, 0.101), new(3.0988 - 0.178, 0.101), new(3.0988 - 0.279, 0)], z, 0.483, "p")).ToList();
        var body = booleans.Difference(wallBox!, [.. pockets.OfType<Solid>()], "w")!;
        var wall = new DataObject { applicationId = "w1", name = "Walls - Concrete 10\"", displayValue = [MeshOf("w1/mesh", body)], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 10\"" } };
        var r = Receive(f, module, await RoundTrip(Version(wall)), "v1");
        var w1 = ByApp(f, "w1")!;
        Assert.True(Native(w1), r["recognition"]!.ToJsonString());
        var openings = f.Model.RelatedOf(w1.Id, IfcClass.RelVoidsElement).ToList();
        Assert.Equal(2, openings.Count);
        Assert.All(openings, o => Assert.NotNull(o.Attrs[Openings.OutlineKey]));
        Assert.Equal(Measure.Volume(body), Volume(f, w1.Id), 5);
    }

    /// <summary>
    /// Decision 1181 (snowdon's "Concrete 18"" walls 1HbL and 1h9L): a wall whose top steps down at one end, the riser between the two
    /// tops running askew across the wall (14 mm over its 300), comes in native with that riser where the file has it: the stretch it
    /// crosses a recess of its own outline right through the wall, not squared (which the gate's shape check sees, 14 mm). Its body the
    /// received one.
    /// </summary>
    [Fact]
    public async Task A_wall_whose_top_steps_at_an_askew_riser_comes_in_native_with_the_riser_where_the_file_has_it()
    {
        var (f, module) = Project();
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var box = Prism.ExtrudeFootprint([new(0, 0), new(4, 0), new(4, 0.3), new(0, 0.3)], 0, 3, "w")!;
        // The riser from (1.0, 0) to (1.014, 0.3), run on past both faces.
        var step = Prism.ExtrudeFootprint([new(-0.1, -0.1), new(1.0 - 0.014 / 3, -0.1), new(1.014 + 0.014 / 3, 0.4), new(-0.1, 0.4)], 2.7, 0.5, "c")!;
        var body = booleans.Difference(box, [step], "w")!;
        var wall = new DataObject { applicationId = "w1", name = "Walls - Concrete 12\"", displayValue = [MeshOf("w1/mesh", body)], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 12\"" } };
        var r = Receive(f, module, await RoundTrip(Version(wall)), "v1");
        var w1 = ByApp(f, "w1")!;
        Assert.True(Native(w1), r["recognition"]!.ToJsonString());
        var native = booleans.Union([.. f.Session.Reader.Geometry(w1.Id)!.Parts.Select(p => p.Solid)])!;
        static double Vol(Solid? s) => s == null ? 0 : Measure.Volume(s);
        Assert.True(Vol(booleans.Difference(native, [body])) < 1e-6 && Vol(booleans.Difference(body, [native])) < 1e-6);
    }

    /// <summary>
    /// A pocket the plan cut crosses (decision 1103) is taken out of the wall's plan as its outline, not as a gap through the wall; one
    /// below the cut leaves the plan whole, as any opening there.
    /// </summary>
    [Fact]
    public async Task A_pocket_at_the_plan_cut_is_drawn_as_its_outline_and_one_below_it_not_at_all()
    {
        var (f, module) = Project();
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var cut = Views.DefaultCut;
        double PlanArea(double pocketZ)
        {
            var wallBox = Prism.ExtrudeFootprint([new(0, 0), new(3, 0), new(3, 0.25), new(0, 0.25)], 0, 3, "w");
            var pocket = Prism.ExtrudeFootprint([new(1, -0.05), new(1.3, -0.05), new(1.3, 0.1), new(1, 0.1)], pocketZ, 0.4, "p");
            var body = booleans.Difference(wallBox!, [pocket!], "w")!;
            var (g, mod) = Project();
            var wall = new DataObject { applicationId = "w1", name = "Walls - Concrete", displayValue = [MeshOf("w1/mesh", body)], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 250" } };
            Receive(g, mod, RoundTrip(Version(wall)).GetAwaiter().GetResult(), "v1");
            var w1 = ByApp(g, "w1")!;
            Assert.True(Native(w1));
            var items = g.Session.Geometry(w1.Id)!.Plan!.Where(p => p.Kind == "cut").ToList();
            return items.Sum(p => Math.Abs(Polygon2.SignedArea(p.Points)));
        }
        // Crossing the cut: the wall's plan less the pocket's 0.3 × 0.1 (no gap through its 0.25).
        Assert.Equal(3 * 0.25 - 0.3 * 0.1, PlanArea(cut - 0.2), 6);
        // Under the cut: whole.
        Assert.Equal(3 * 0.25, PlanArea(0.2), 6);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_column_moved_comes_in_again_native_with_its_id_and_one_removed_goes()
    {
        var (f, module) = Project();
        Receive(f, module, await RoundTrip(Version(Column("c1", Rect(400, 400), 0, 0), Column("c2", Rect(400, 400), 6000, 0))), "v1");
        var c1 = ByApp(f, "c1")!.Id;
        var c2 = ByApp(f, "c2")!.Id;
        var r = Receive(f, module, await RoundTrip(Version(Column("c1", Rect(400, 400), 1000, 500), Column("c2", Rect(400, 400), 6000, 0))), "v2");
        Assert.Equal(1, (int)r["updated"]!);
        Assert.Equal(1, (int)r["unchanged"]!);
        var moved = f.Model.Get(c1)!;
        Assert.True(Native(moved));
        Assert.Equal(1.0, (f.Bounds(c1).Item1.X + f.Bounds(c1).Item2.X) / 2, 3);
        Assert.Equal(0.5, (f.Bounds(c1).Item1.Y + f.Bounds(c1).Item2.Y) / 2, 3);
        Receive(f, module, await RoundTrip(Version(Column("c1", Rect(400, 400), 1000, 500))), "v3");
        Assert.Null(f.Model.Get(c2));
        Assert.True(Native(f.Model.Get(c1)!));
    }

    /// <summary>
    /// A drilled pier as Revit's connector sends it (decision 1145): a 32-gon about (x, y) of diameter d (mm), from its foot z0 up to z1, its
    /// sides split at a vertex near the foot of each edge, half a millimetre off it in plan, so the slivers by it lean and no
    /// side reads as a vertical face.
    /// </summary>
    static DataObject Pier(string appId, double x, double y, double d, double z0, double z1, int n = 32)
    {
        var v = new List<double>();
        void Add(double px, double py, double pz) => v.AddRange([px, py, pz]);
        for (var i = 0; i < n; i++) Add(x + d / 2 * Math.Cos(2 * Math.PI * i / n), y + d / 2 * Math.Sin(2 * Math.PI * i / n), z0);
        for (var i = 0; i < n; i++) Add(x + d / 2 * Math.Cos(2 * Math.PI * i / n), y + d / 2 * Math.Sin(2 * Math.PI * i / n), z1);
        // A vertex on each vertical edge near its foot, half a millimetre off it in plan (rounding), so the slivers by it lean.
        for (var i = 0; i < n; i++) Add(x + (d / 2 + 0.5 * (i % 2 == 0 ? 1 : -1)) * Math.Cos(2 * Math.PI * i / n), y + (d / 2 + 0.5 * (i % 2 == 0 ? 1 : -1)) * Math.Sin(2 * Math.PI * i / n), z0 + (z1 - z0) * (0.01 + 0.01 * i / n));
        var f = new List<int>();
        for (var i = 1; i < n - 1; i++) f.AddRange([3, 0, i + 1, i, 3, n, n + i, n + i + 1]);
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            int b0 = i, b1 = j, t0 = n + i, t1 = n + j, m0 = 2 * n + i, m1 = 2 * n + j;
            f.AddRange([3, b0, b1, m1, 3, b0, m1, t1, 3, b0, t1, t0, 3, b0, t0, m0]);
        }
        var mesh = new SMesh { applicationId = appId + "/mesh", units = "mm", vertices = v, faces = f };
        return Obj(appId, "Structural Foundations", $"SFD_Round: {d:0}mm", mesh);
    }

    /// <summary>
    /// Decision 1145: Revit's round drilled piers, sent as "Structural Foundations" with sliver side triangles, come in as Lapin's
    /// native piles (their prism read by its vertices), measured with the two facetings' allowance of their 32-gon and Lapin's circle
    /// (decision 955); received again unchanged, they stay; a round footing wider than deep stays a reference, saying why.
    /// </summary>
    [Fact]
    public async Task Round_drilled_piers_sent_as_foundations_come_in_as_native_piles()
    {
        var (f, module) = Project();
        var version = Version(Pier("p1", 2000, 3000, 610, -6000, 0), Pier("p2", 6000, 3000, 762, -8100, -500), Pier("pad", 9000, 3000, 1500, -600, 0));
        var r = Receive(f, module, await RoundTrip(version), "v1");
        var p1 = ByApp(f, "p1")!;
        Assert.True(p1.Class == IfcClass.Pile, (string?)p1.Attrs[SpeckleReceive.Key]!["why"]);
        Assert.True(Native(p1));
        Assert.Equal("BORED", p1.PredefinedType);
        var (section, _, length, _) = Piles.Spec(f.Model, p1);
        Assert.Equal(("circle", 0.61, 6.0), (section.Kind, section.Width, length));
        var (lo, hi) = f.Bounds(p1.Id);
        Assert.Equal((-6.0, 0.0), (Math.Round(lo.Z, 6), Math.Round(hi.Z, 6)));
        Assert.Equal(2.0, (lo.X + hi.X) / 2, 3);
        var p2 = ByApp(f, "p2")!;
        Assert.True(Native(p2));
        var level = Piles.Level(p2, f.Model);
        Assert.Equal(("circle", 0.762, -0.5, -8.1), (Piles.Spec(f.Model, p2).Section.Kind, Piles.Spec(f.Model, p2).Section.Width, Math.Round(level.Top, 6), Math.Round(level.Bottom, 6)));
        var pad = ByApp(f, "pad")!;
        Assert.False(Native(pad));
        Assert.Contains("round footing", (string?)pad.Attrs[SpeckleReceive.Key]!["why"] ?? "");
        // Received again as it was: the piles stay, with their ids.
        Receive(f, module, await RoundTrip(version), "v2");
        Assert.Equal(p1.Id, ByApp(f, "p1")!.Id);
        Assert.True(Native(ByApp(f, "p1")!));
    }

    /// <summary>A wall 0.457 thick along x from 0 to <paramref name="length"/>, <paramref name="height"/> high, less the boxes given (m), as Revit's connector sends it.</summary>
    static (DataObject Wall, Solid Body) NotchedWall(Fixture f, string appId, double length, double height, params (double X0, double Y0, double Z0, double X1, double Y1, double Z1)[] cuts)
    {
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var box = Prism.ExtrudeFootprint([new(0, 0), new(length, 0), new(length, 0.457), new(0, 0.457)], 0, height, "w")!;
        var body = cuts.Length == 0 ? box : booleans.Difference(box, [.. cuts.Select(c => Prism.ExtrudeFootprint([new(c.X0, c.Y0), new(c.X1, c.Y0), new(c.X1, c.Y1), new(c.X0, c.Y1)], c.Z0, c.Z1 - c.Z0, "c")!)], "w")!;
        return (new DataObject { applicationId = appId, name = "Walls - Concrete 18\"", displayValue = [MeshOf(appId + "/mesh", body)], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 18\"" } }, body);
    }

    /// <summary>
    /// Decision 1146 (snowdon's walls): a wall whose top steps down through its whole thickness comes in native with its own top
    /// (<c>topProfile</c>); one with a ledge along one face at its top (open at the top and at its start) and a seat at its end on
    /// the other face (open at the top and at the end) comes in native with them as recesses; a window under the ledge stays an
    /// opening. Each body the received one; received again, unchanged.
    /// </summary>
    [Fact]
    public async Task Walls_with_stepped_tops_and_notches_open_at_the_top_or_end_come_in_native()
    {
        var (f, module) = Project();
        // Stepped: 5.93 m high, its last 0.254 m 5.677 m; and its first 0.5 m 4.0 m.
        var (stepped, steppedBody) = NotchedWall(f, "w1", 3.0, 5.931, (2.746, -0.1, 5.677, 3.1, 0.6, 6.0), (-0.1, -0.1, 4.0, 0.5, 0.6, 6.0));
        // A ledge 0.203 deep and 0.254 high along the front face from its start; a seat 0.4 long, 0.2 deep, 0.3 high at the end of the back face; a window.
        var (ledged, ledgedBody) = NotchedWall(f, "w2", 4.0, 5.931,
            (-0.1, -0.1, 5.677, 2.5, 0.203, 6.0), (3.6, 0.257, 5.631, 4.1, 0.6, 6.0), (1.0, -0.1, 1.5, 2.2, 0.6, 3.5));
        var version = Version(stepped, ledged);
        var r = Receive(f, module, await RoundTrip(version), "v1");
        var w1 = ByApp(f, "w1")!;
        Assert.True(Native(w1), r["recognition"]!.ToJsonString());
        Assert.NotNull(w1.Attrs[WallTops.TopProfileKey]);
        Assert.Equal(Measure.Volume(steppedBody), Volume(f, w1.Id), 5);
        var w2 = ByApp(f, "w2")!;
        Assert.True(Native(w2), r["recognition"]!.ToJsonString());
        Assert.Null(w2.Attrs[WallTops.TopProfileKey]);
        var openings = f.Model.RelatedOf(w2.Id, IfcClass.RelVoidsElement).ToList();
        Assert.Equal(3, openings.Count);
        Assert.Equal(2, openings.Count(o => o.Attrs[Openings.OutlineKey] != null));
        Assert.Equal(Measure.Volume(ledgedBody), Volume(f, w2.Id), 5);
        var again = Receive(f, module, await RoundTrip(version), "v2");
        Assert.Equal(2, (int)again["unchanged"]!);
    }

    /// <summary>
    /// A wall along x from 0 to <paramref name="length"/>, 4.597 high, 0.698 thick at its base and 0.457 at its top (Revit's tapered
    /// "Concrete 18"", snowdon's), its face at y = 0 upright and the other leaning (<paramref name="leanAtZero"/>: the face at y = 0
    /// leans, the other upright), less the boxes given (m); moved <paramref name="y0"/> across.
    /// </summary>
    static (DataObject Wall, Solid Body) TaperedWall(Fixture f, string appId, double y0, double length, bool leanAtZero, params (double X0, double Y0, double Z0, double X1, double Y1, double Z1)[] cuts)
    {
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        // The section across the wall (y, z), extruded along x: (x, y, z) of the extrusion taken to (z, x, y).
        Vec2[] section = leanAtZero ? [new(0, 0), new(0.698, 0), new(0.698, 4.597), new(0.241, 4.597)] : [new(0, 0), new(0.698, 0), new(0.457, 4.597), new(0, 4.597)];
        var body = SolidBuilder.Transform(Prism.ExtrudeFootprint(section, 0, length, "w")!, q => new Vec3(q.Z, q.X, q.Y));
        if (cuts.Length > 0) body = booleans.Difference(body, [.. cuts.Select(c => Prism.ExtrudeFootprint([new(c.X0, c.Y0), new(c.X1, c.Y0), new(c.X1, c.Y1), new(c.X0, c.Y1)], c.Z0, c.Z1 - c.Z0, "c")!)], "w")!;
        body = SolidBuilder.Transform(body, q => new Vec3(q.X, q.Y + y0, q.Z));
        // In triangles, as Revit's connector sends it (a face's outline may be concave).
        var tris = new List<int>();
        foreach (var (a, b, c) in Measure.Triangles(body)) tris.AddRange([3, a, b, c]);
        var mesh = new SMesh { applicationId = appId + "/mesh", units = "mm", vertices = [.. body.Vertices.SelectMany(v => new[] { v.X * 1000, v.Y * 1000, v.Z * 1000 })], faces = tris };
        return (new DataObject { applicationId = appId, name = "Walls - Concrete 18\"", displayValue = [mesh], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 18\"" } }, body);
    }

    /// <summary>
    /// Decision 1151 (snowdon's tapered walls): a wall thinner at its top than at its base, one face upright and the other leaning,
    /// comes in native as Lapin's tapered wall (<c>thicknessTop</c>, the upright face its plumb one, either side); one with a window,
    /// and one whose top steps down at its end through its whole thickness (a recess open at the top and at the end: a tapered wall
    /// has one top), likewise, each body the received one. One whose upper part runs on past its foot at its end too (decision 1182:
    /// its whole upper outline and an opening from the floor where the foot is missing). Received again, unchanged.
    /// </summary>
    [Fact]
    public async Task Tapered_walls_come_in_native_as_tapered_walls()
    {
        var (f, module) = Project();
        // Apart, so that no two join.
        var (plain, plainBody) = TaperedWall(f, "t1", 0, 4.0, false);
        var (mirrored, mirroredBody) = TaperedWall(f, "t2", 3, 4.0, true);
        var (window, windowBody) = TaperedWall(f, "t3", 6, 4.0, false, (1.0, -0.1, 1.5, 2.2, 0.8, 3.5));
        var (stepped, steppedBody) = TaperedWall(f, "t4", 9, 4.0, false, (3.7, -0.1, 4.292, 4.1, 0.8, 5.0));
        var (corbel, corbelBody) = TaperedWall(f, "t5", 12, 4.0, false, (3.686, -0.1, -0.1, 4.1, 0.8, 2.743));
        var version = Version(plain, mirrored, window, stepped, corbel);
        var r = Receive(f, module, await RoundTrip(version), "v1");
        // The body the received one, not only its volume (the gate's volume, box and base outline are a mirrored taper's too): what
        // each has that the other has not, nothing.
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        static double Vol(Solid? s) => s == null ? 0 : Measure.Volume(s);
        foreach (var (app, body) in new[] { ("t1", plainBody), ("t2", mirroredBody), ("t3", windowBody), ("t4", steppedBody), ("t5", corbelBody) })
        {
            var w = ByApp(f, app)!;
            Assert.True(Native(w), app + ": " + r["recognition"]!.ToJsonString());
            Assert.Equal(0.457, w.Num(WallTaper.Key), 3);
            Assert.Null(w.Attrs[WallTops.TopProfileKey]);
            var native = booleans.Union([.. f.Session.Reader.Geometry(w.Id)!.Parts.Select(p => p.Solid)])!;
            // Within a litre either way (a mirrored taper is two cubic metres off).
            Assert.True(Vol(booleans.Difference(native, [body])) < 1e-3 && Vol(booleans.Difference(body, [native])) < 1e-3, app);
            Assert.Equal(Measure.Volume(body), Measure.Volume(native), 3);
        }
        Assert.Single(f.Model.RelatedOf(ByApp(f, "t3")!.Id, IfcClass.RelVoidsElement));
        // Its upper part running on past its foot at its end: the opening from the floor under it.
        Assert.Single(f.Model.RelatedOf(ByApp(f, "t5")!.Id, IfcClass.RelVoidsElement));
        Assert.Single(f.Model.RelatedOf(ByApp(f, "t4")!.Id, IfcClass.RelVoidsElement));
        var again = Receive(f, module, await RoundTrip(version), "v2");
        Assert.Equal(5, (int)again["unchanged"]!);
    }

    /// <summary>
    /// Decision 1182: a plumb wall standing halfway up a tapered wall and running into it, its end on the tapered wall's leaning face
    /// (so leaning too, longer at its top): both come in native, joined in a T, the plumb wall ending on the leaning face as Lapin
    /// builds it, each body the received one.
    /// </summary>
    [Fact]
    public async Task A_plumb_wall_ending_on_a_tapered_walls_leaning_face_comes_in_native_joined_to_it()
    {
        var (f, module) = Project();
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var (taper, taperBody) = TaperedWall(f, "t1", 0, 4.0, false);
        // Across it, from its leaning face (y = 0.698 at its base, 0.457 at its top) out to y = 3, from z = 2 to its top; 300 thick.
        static double Face(double z) => 0.698 - 0.241 * z / 4.597;
        Vec2[] section = [new(Face(2), 2), new(3, 2), new(3, 4.597), new(Face(4.597), 4.597)];
        var body = SolidBuilder.Transform(Prism.ExtrudeFootprint(section, 1.5, 0.3, "w")!, q => new Vec3(q.Z, q.X, q.Y));
        var tris = new List<int>();
        foreach (var (a, b, c) in Measure.Triangles(body)) tris.AddRange([3, a, b, c]);
        var mesh = new SMesh { applicationId = "p1/mesh", units = "mm", vertices = [.. body.Vertices.SelectMany(v => new[] { v.X * 1000, v.Y * 1000, v.Z * 1000 })], faces = tris };
        var plumb = new DataObject { applicationId = "p1", name = "Walls - Concrete 12\"", displayValue = [mesh], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 12\"" } };
        var r = Receive(f, module, await RoundTrip(Version(taper, plumb)), "v1");
        var (t, p) = (ByApp(f, "t1")!, ByApp(f, "p1")!);
        Assert.True(Native(t) && Native(p), r["recognition"]!.ToJsonString());
        Assert.NotNull(Joins.Between(f.Model, t.Id, p.Id));
        static double Vol(Solid? s) => s == null ? 0 : Measure.Volume(s);
        foreach (var (w, b) in new[] { (t, taperBody), (p, body) })
        {
            var native = booleans.Union([.. f.Session.Reader.Geometry(w.Id)!.Parts.Select(x => x.Solid)])!;
            Assert.True(Vol(booleans.Difference(native, [b])) < 1e-4 && Vol(booleans.Difference(b, [native])) < 1e-4, w.Name);
        }
    }

    /// <summary>
    /// Decision 1182 (snowdon's 3i4x and 23pC): a plumb wall whose top steps and whose upper part runs on 200 mm past its foot at its
    /// end comes in native as a plumb wall in steps already does, with its whole upper outline, its own top, and an opening from the
    /// floor where the foot is missing; its body the received one.
    /// </summary>
    [Fact]
    public async Task A_plumb_wall_in_steps_whose_end_runs_on_past_its_foot_comes_in_native()
    {
        var (f, module) = Project();
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        Solid Box(double x0, double x1, double z0, double z1) => Prism.ExtrudeFootprint([new(x0, -0.1), new(x1, -0.1), new(x1, 0.4), new(x0, 0.4)], z0, z1 - z0, "c")!;
        var body = booleans.Difference(Prism.ExtrudeFootprint([new(0, 0), new(4, 0), new(4, 0.3), new(0, 0.3)], 0, 3, "w")!, [Box(2, 4.1, 2.8, 3.1), Box(3.8, 4.1, -0.1, 1.5)], "w")!;
        var wall = new DataObject { applicationId = "w1", name = "Walls - Concrete 12\"", displayValue = [MeshOf("w1/mesh", body)], properties = new() { ["category"] = "Walls", ["type"] = "Concrete 12\"" } };
        var r = Receive(f, module, await RoundTrip(Version(wall)), "v1");
        var w1 = ByApp(f, "w1")!;
        Assert.True(Native(w1), r["recognition"]!.ToJsonString());
        Assert.NotNull(w1.Attrs[WallTops.TopProfileKey]);
        Assert.Single(f.Model.RelatedOf(w1.Id, IfcClass.RelVoidsElement));
        var native = booleans.Union([.. f.Session.Reader.Geometry(w1.Id)!.Parts.Select(p => p.Solid)])!;
        static double Vol(Solid? s) => s == null ? 0 : Measure.Volume(s);
        Assert.True(Vol(booleans.Difference(native, [body])) < 1e-6 && Vol(booleans.Difference(body, [native])) < 1e-6);
    }
}
