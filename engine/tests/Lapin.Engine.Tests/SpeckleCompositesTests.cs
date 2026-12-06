using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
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
/// Receiving from Speckle with recognition (docs/plan-speckle.md S4.1), no network: a Revit curtain wall (no body of its own, its
/// mullions and panels its parts) made Lapin's curtain wall from them, measured by its parts; a railing with its top rail sent as a
/// part of its own; a monolithic stair; a gable roof. Each one element under a GlobalId kept from one receive to the next, its parts
/// listed on it; a curtain wall whose cells hold a door stays its references, with why; a newer version updates it in place; one
/// undo step takes it all away.
/// </summary>
[Collection("Speckle SDK")]
public sealed class SpeckleCompositesTests
{
    const string Server = "https://speckle.test";

    static (Fixture F, SpeckleModule Module) Project()
    {
        var module = new SpeckleModule();
        return (new Fixture(new ArchitectureModule(), new StructureModule(), module), module);
    }

    /// <summary>A mesh (metres) as a Speckle mesh in millimetres.</summary>
    static SMesh Mesh(string appId, MeshBuilder m) => new()
    {
        applicationId = appId + "/mesh", units = "mm",
        vertices = [.. m.V.SelectMany(v => new[] { v.X * 1000, v.Y * 1000, v.Z * 1000 })],
        faces = [.. m.T.SelectMany(t => new[] { 3, t.A, t.B, t.C })],
    };

    static RevitObject Obj(string appId, string category, string family, string type, List<Base> display, List<RevitObject>? parts = null) => new()
    {
        applicationId = appId, name = $"{category} - {type}", type = type, family = family, category = category, level = "Level 1",
        location = null, elements = parts ?? [], units = "mm", displayValue = display,
        properties = new Dictionary<string, object?> { ["category"] = category },
    };

    /// <summary>
    /// A storefront of two bays as Revit's connector sends it (as <c>A_curtain_wall_of_mullions_and_panels_comes_in_as_lapins_from_the_intent_the_file_carries</c>
    /// has it): the wall with no body, its mullions up the ends and the middle, its bottom and top members, a glazed panel in each bay.
    /// <paramref name="door"/>: the second bay a door instead of a panel.
    /// </summary>
    static RevitObject Curtain(string appId = "cw1", double shift = 0, bool door = false)
    {
        var parts = new List<RevitObject>();
        var n = 0;
        RevitObject Part(string cat, string fam, string type, double x0, double x1, double y0, double y1, double z0, double z1) =>
            Obj($"{appId}-{++n}", cat, fam, type, [Mesh($"{appId}-{n}", BodyIntentsTests.Box((x0 + shift) / 1000, y0 / 1000, z0 / 1000, (x1 + shift) / 1000, y1 / 1000, z1 / 1000))]);
        foreach (var u in new[] { 0.0, 1480, 2960 }) parts.Add(Part("Curtain Wall Mullions", "Rectangular Mullion", "40 x 100", u, u + 40, -50, 50, 0, 2700));
        foreach (var (i, (a, b)) in new[] { (40.0, 1480.0), (1520.0, 2960.0) }.Select((s, i) => (i, s)))
        {
            parts.Add(Part("Curtain Wall Mullions", "Rectangular Mullion", "40 x 100", a, b, -50, 50, 0, 40));
            parts.Add(Part("Curtain Wall Mullions", "Rectangular Mullion", "40 x 100", a, b, -50, 50, 2660, 2700));
            parts.Add(door && i == 1 ? Part("Doors", "Curtain Wall Dbl Glass", "Curtain Wall Dbl Glass", a, b, -50, 50, 40, 2660)
                : Part("Curtain Panels", "System Panel", "Glazed", a, b, -12.7, 12.7, 40, 2660));
        }
        return Obj(appId, "Walls", "Curtain Wall", "Storefront", [], parts);
    }

    static RootCollection Version(params Base[] objects)
    {
        SpeckleSdk.Ensure();
        var root = new RootCollection { name = "Revit model", applicationId = "revit-root", elements = [new Collection { name = "Level 1", elements = [.. objects] }] };
        root["levelProxies"] = new List<LevelProxy>
        {
            new() { value = new DataObject { name = "Level 1", displayValue = [], properties = new() { ["elevation"] = 0.0, ["units"] = "mm" } }, objects = [.. objects.Select(o => o.applicationId!)] },
        };
        return root;
    }

#pragma warning disable CS0618
    static async Task<Base> RoundTrip(Base root)
    {
        var services = new ServiceCollection();
        services.AddSpeckleSdk(new Application("Lapin", SpeckleConvert.SourceApplication), "test", typeof(SMesh).Assembly);
        var ops = services.BuildServiceProvider().GetRequiredService<IOperations>();
        return await ops.DeserializeAsync(ops.Serialize(root));
    }
#pragma warning restore CS0618

    static JsonObject Receive(Fixture f, SpeckleModule module, Base root, string version, bool recognize = true)
    {
        module.Prime(new SpeckleFetched(new SpeckleSource(Server, "p1", "m1", "Revit model", version, "revit"), root));
        return f.Run("speckle.receive", new JsonObject { ["projectId"] = "p1", ["modelId"] = "m1", ["versionId"] = version, ["recognize"] = recognize })!.AsObject();
    }

    static List<Entity> Received(Fixture f) => f.Model.Entities.Where(e => e.Attrs[SpeckleReceive.Key] is JsonObject && e.Class != StoredBodies.SharedClass).ToList();
    static Entity ByApp(Fixture f, string app) => Received(f).Single(e => (string?)e.Attrs[SpeckleReceive.Key]!["applicationId"] == app);

    [Fact]
    public async Task A_revit_curtain_wall_comes_in_as_lapins_made_of_its_mullions_and_panels()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(Curtain())), "v1");
        var cw = ByApp(f, "cw1");
        Assert.Equal(CurtainWalls.Class, cw.Class);
        Assert.False(StoredBodies.Has(cw));
        Assert.Equal("native", (string?)cw.Attrs[SpeckleReceive.Key]!["recognition"]);
        // Its nine mullions and panels are its own: listed on it, not brought as references.
        Assert.Equal(9, cw.Attrs[SpeckleReceive.Key]![SpeckleReceive.MembersKey]!.AsArray().Count);
        Assert.Single(Received(f));
        Assert.Equal(1, (int)r["recognition"]!["byClass"]![CurtainWalls.Class]!);
        Assert.Equal(1, (int)r["native"]!);
        Assert.Equal(0, (int)r["references"]!);
        // Its GlobalId derived from its host, on its storey, in the model's group.
        Assert.Equal(SpeckleReceive.DerivedId($"{Server}|p1|m1", "object\ncw1"), cw.Id);
        Assert.NotNull(Spatial.StoreyOf(f.Model, cw.Id));
        Assert.NotNull(Groups.Of(f.Model, cw.Id));
        var (lo, hi) = f.Bounds(cw.Id);
        Assert.Equal(3.0, hi.X - lo.X, 3);
        Assert.Equal(2.7, hi.Z - lo.Z, 3);

        // The same version again: left as it is.
        var again = Receive(f, module, await RoundTrip(Version(Curtain())), "v2");
        Assert.Equal(0, (int)again["added"]!);
        Assert.Equal(0, (int)again["removed"]!);
        Assert.Same(cw, f.Model.Get(cw.Id));

        // Moved 1 m along: made again, the same GlobalId.
        Receive(f, module, await RoundTrip(Version(Curtain(shift: 1000))), "v3");
        var moved = ByApp(f, "cw1");
        Assert.Equal(cw.Id, moved.Id);
        Assert.False(StoredBodies.Has(moved));
        Assert.Equal(1.0, f.Bounds(moved.Id).Item1.X, 3);
        Assert.Single(Received(f));

        // One undo step takes that receive back.
        f.Session.Undo();
        Assert.Equal(0.0, f.Bounds(ByApp(f, "cw1").Id).Item1.X, 3);
    }

    /// <summary>One panel behind members set off its plane, running into them to the grid lines: Lapin's, within the gate.</summary>
    [Fact]
    public async Task A_panel_behind_its_members_comes_in_as_lapins_curtain_wall()
    {
        var (f, module) = Project();
        var n = 0;
        var parts = BodyIntentsTests.OnePanelBehind().Select(p =>
        {
            var m = new MeshBuilder();
            var box = BodyIntentsTests.Box(p.Vertices.Min(v => v.X), p.Vertices.Min(v => v.Y), p.Vertices.Min(v => v.Z), p.Vertices.Max(v => v.X), p.Vertices.Max(v => v.Y), p.Vertices.Max(v => v.Z));
            return p.Kind == "panel" ? Obj($"e{++n}", "Curtain Panels", "System Panel", "Glazed", [Mesh($"e{n}", box)]) : Obj($"e{++n}", "Curtain Wall Mullions", "Rectangular Mullion", "40 x 30", [Mesh($"e{n}", box)]);
        }).ToList();
        var r = Receive(f, module, await RoundTrip(Version(Obj("empty", "Walls", "Curtain Wall", "Empty", [], parts))), "v1");
        var cw = ByApp(f, "empty");
        Assert.True(!StoredBodies.Has(cw), r["recognition"]!.ToJsonString());
        Assert.Equal(CurtainWalls.Class, cw.Class);
    }

    /// <summary>A Revit storefront whose sill and head stand out past its end mullions (decision 1094): Lapin's, within the gate.</summary>
    [Fact]
    public async Task A_storefront_with_its_sill_and_head_past_its_end_mullions_comes_in_as_lapins()
    {
        var (f, module) = Project();
        var n = 0;
        var parts = BodyIntentsTests.Storefront().Select(p =>
        {
            var box = BodyIntentsTests.Box(p.Vertices.Min(v => v.X), p.Vertices.Min(v => v.Y), p.Vertices.Min(v => v.Z), p.Vertices.Max(v => v.X), p.Vertices.Max(v => v.Y), p.Vertices.Max(v => v.Z));
            return p.Kind == "panel" ? Obj($"s{++n}", "Curtain Panels", "System Panel", "Glazed", [Mesh($"s{n}", box)]) : Obj($"s{++n}", "Curtain Wall Mullions", "Rectangular Mullion", p.TypeName!, [Mesh($"s{n}", box)]);
        }).ToList();
        var r = Receive(f, module, await RoundTrip(Version(Obj("sf", "Walls", "Curtain Wall", "Storefront", [], parts))), "v1");
        var cw = ByApp(f, "sf");
        Assert.True(!StoredBodies.Has(cw), r["recognition"]!.ToJsonString());
        var (lo, hi) = f.Bounds(cw.Id);
        Assert.Equal(-0.088, lo.Z, 3);
        Assert.Equal(4.088, hi.Z, 3);
    }

    [Fact]
    public async Task A_curtain_wall_with_a_door_in_a_cell_stays_its_references_saying_why()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(Curtain(door: true))), "v1");
        Assert.Equal(9, Received(f).Count);
        Assert.All(Received(f), e => Assert.True(StoredBodies.Has(e)));
        // A door 100 mm thick in one piece: no frameless glass (decision 1184), so the wall stays its references.
        Assert.Equal(1, (int)r["recognition"]!["kept"]!["a curtain wall a door of which is not one frameless glass leaf (framed leaves, a frame or two leaves: a later stage)"]!);
        // Received again with the panel back: Lapin's, the references gone.
        Receive(f, module, await RoundTrip(Version(Curtain())), "v2");
        Assert.Equal(CurtainWalls.Class, ByApp(f, "cw1").Class);
        Assert.Single(Received(f));
    }

    /// <summary>
    /// Decision 1184: <see cref="BodyIntentsTests.GlassDoorWall"/> as Revit's connector sends it (the door a part of the wall, its glass and
    /// its handle one object of two meshes).
    /// </summary>
    static RevitObject GlassDoorCurtain(double dx = 0, IReadOnlyList<MeshBuilder>? door = null)
    {
        var n = 0;
        var parts = BodyIntentsTests.GlassDoorWall(dx, door).Select(p =>
        {
            n++;
            if (p.Kind == "door")
                return Obj("gd-door", "Doors", "Doors_Sgl_Glass_No_Frame_1", "Glass_Panel", [.. p.Pieces!.Select((v, k) => (Base)Mesh($"gd-door-{k}", BoxOf(v)))]);
            return p.Kind == "panel" ? Obj($"gd{n}", "Curtain Panels", "System Panel", "Glazed", [Mesh($"gd{n}", BoxOf(p.Vertices))])
                : Obj($"gd{n}", "Curtain Wall Mullions", "Rectangular Mullion", "40 x 100", [Mesh($"gd{n}", BoxOf(p.Vertices))]);
        }).ToList();
        return Obj("gdw", "Walls", "Curtain Wall", "Empty", [], parts);
    }

    static MeshBuilder BoxOf(IReadOnlyList<Vec3> v) =>
        BodyIntentsTests.Box(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z), v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z));

    [Fact]
    public async Task A_frameless_glass_door_in_a_curtain_wall_cell_comes_in_as_lapins_door_in_that_cell()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(GlassDoorCurtain())), "v1");
        var cw = ByApp(f, "gdw");
        Assert.True(!StoredBodies.Has(cw), r["recognition"]!.ToJsonString());
        Assert.Equal(CurtainWalls.Class, cw.Class);
        // The door: its own element under its reference's id, a part of the wall, in its cell, on the sill, filling it.
        var refId = SpeckleReceive.DerivedId($"{Server}|p1|m1", "object\ngd-door");
        var door = f.Model.Get(refId)!;
        Assert.Equal(IfcClass.Door, door.Class);
        Assert.False(StoredBodies.Has(door));
        Assert.Equal(cw.Id, f.Model.RelatingOf(door.Id, IfcClass.RelAggregates)!.Id);
        Assert.Equal("panel:1:0", door.Str(CurtainCells.CellKey));
        Assert.True(door.Bool("onSill"));
        Assert.True(door.Bool("fit"));
        Assert.Equal("Doors - Glass_Panel", door.Name);
        var meta = (JsonObject)door.Attrs[SpeckleReceive.Key]!;
        Assert.Equal("native", (string?)meta["recognition"]);
        Assert.Equal(cw.Id, (string?)meta[SpeckleReceive.PartOfKey]);
        Assert.Equal("gd-door", (string?)meta["applicationId"]);
        // Its type: frameless glass as the file's, 12 mm, no gaps, its fittings not modelled, no handle; named as the source's.
        var type = f.Model.RelatingOf(door.Id, IfcClass.RelDefinesByType)!;
        Assert.Equal("Glass_Panel", type.Name);
        var spec = JoinerySpec.From(type.Attrs["spec"])!;
        Assert.Equal(new JoineryFrameless("none", 0.012, 0, 0), spec.Frameless);
        Assert.Equal("none", spec.Hardware!.Handle);
        // Its glass where the file's is, the sill member under it kept; the wall's members do not list it.
        var glass = f.Session.Geometry(door.Id)!.Parts.Where(p => p.Key == "glass").Select(p => Measure.Bounds(p.Solid)!.Value).Single();
        Assert.Equal(1.02, glass.Item1.X, 6);
        Assert.Equal(1.98, glass.Item2.X, 6);
        Assert.Equal(-0.001, glass.Item1.Y, 6);
        Assert.Equal(0.011, glass.Item2.Y, 6);
        Assert.Equal(0.04, glass.Item1.Z, 6);
        Assert.Equal(2.28, glass.Item2.Z, 6);
        Assert.Contains(f.Session.Geometry(cw.Id)!.Parts, p => p.Key == "transom:1:0");
        Assert.DoesNotContain(f.Session.Geometry(cw.Id)!.Parts, p => p.Key == "panel:1:0" || (p.Key ?? "").EndsWith(":head"));
        Assert.Equal(18, cw.Attrs[SpeckleReceive.Key]![SpeckleReceive.MembersKey]!.AsArray().Count);
        // Measured as the receive measures it: by its glass and its shape (the handle is hardware: left out). A glass of the same box
        // but another shape (two sheets with 10 mm between them) fails.
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var native = RecognitionFidelity.NativeGeometry(door, f.Model, f.Session.Catalog);
        var file = new List<(string, MeshBuilder)> { ("glass", BodyIntentsTests.Box(1.02, -0.001, 0.04, 1.98, 0.011, 2.28)), ("hardware", BodyIntentsTests.Box(1.85, -0.02, 0.9, 1.9, 0.03, 1.6)) };
        var dc = RecognitionFidelity.CheckParts(door.Id, IfcClass.Door, door.Class, door.Name, file, native, FidelityOptions.Default, "triangles", booleans);
        Assert.True(dc.Measured && dc.Pass, dc.Reason);
        Assert.True(dc.ShapeMm < 0.01);
        var split = new List<(string, MeshBuilder)> { ("glass", BodyIntentsTests.Box(1.02, -0.001, 0.04, 1.495, 0.011, 2.28)), ("glass", BodyIntentsTests.Box(1.505, -0.001, 0.04, 1.98, 0.011, 2.28)) };
        var bad = RecognitionFidelity.CheckParts(door.Id, IfcClass.Door, door.Class, door.Name, split, native, FidelityOptions.Default, "triangles", booleans);
        Assert.False(bad.Pass);
        Assert.Contains("shape", bad.Reason);
        Assert.Equal(2, (int)r["native"]!);
        Assert.Equal(0, (int)r["references"]!);
        Assert.Equal(1, (int)r["recognition"]!["byClass"]![IfcClass.Door]!);
        Assert.Equal(2, Received(f).Count);

        // The same version again: both left as they are.
        var again = Receive(f, module, await RoundTrip(Version(GlassDoorCurtain())), "v2");
        Assert.Equal(0, (int)again["added"]!);
        Assert.Equal(0, (int)again["removed"]!);
        Assert.Same(door, f.Model.Get(door.Id));
        Assert.Same(cw, f.Model.Get(cw.Id));

        // Moved 1 m along: made again, the wall and the door under the same ids, one door.
        Receive(f, module, await RoundTrip(Version(GlassDoorCurtain(dx: 1))), "v3");
        Assert.Equal(cw.Id, ByApp(f, "gdw").Id);
        var moved = f.Model.Get(refId)!;
        Assert.False(StoredBodies.Has(moved));
        Assert.Equal(cw.Id, f.Model.RelatingOf(moved.Id, IfcClass.RelAggregates)!.Id);
        Assert.Equal(2.02, f.Bounds(moved.Id).Item1.X, 3);
        Assert.Equal(2, Received(f).Count);
        Assert.Single(f.Model.OfClass(IfcClass.Door));

        // One undo step takes that receive back.
        f.Session.Undo();
        Assert.Equal(1.02, f.Bounds(refId).Item1.X, 3);

        // A version whose door has framed leaves: the wall and the door references again, saying why.
        Receive(f, module, await RoundTrip(Version(GlassDoorCurtain(door: [BodyIntentsTests.Box(1.02, -0.022, 0.04, 1.499, 0.022, 2.28), BodyIntentsTests.Box(1.501, -0.022, 0.04, 1.98, 0.022, 2.28)]))), "v4");
        Assert.All(Received(f), e => Assert.True(StoredBodies.Has(e)));
        Assert.Empty(f.Model.OfClass(CurtainWalls.Class));
        Assert.Contains("frameless glass", (string?)f.Model.Get(refId)!.Attrs[SpeckleReceive.Key]!["why"]);
    }

    /// <summary>Decision 1227: <see cref="BodyIntentsTests.StorefrontMeshes"/> as Revit's connector sends it, the door a part of the wall.</summary>
    static RevitObject StorefrontCurtain(double dx = 0)
    {
        var n = 0;
        var parts = BodyIntentsTests.StorefrontMeshes(dx).Select(p =>
        {
            n++;
            if (p.Kind == "door") return Obj("sf-door", "Doors", "Doors_Dbl_Glass", "Glass_Dbl_Door", [.. p.Meshes.Select((m, k) => (Base)Mesh($"sf-door-{k}", m))]);
            return p.Kind == "panel" ? Obj($"sf{n}", "Curtain Panels", "System Panel", "Glazed", [Mesh($"sf{n}", p.Meshes[0])])
                : Obj($"sf{n}", "Curtain Wall Mullions", "Rectangular Mullion", "40 x 100", [Mesh($"sf{n}", p.Meshes[0])]);
        }).ToList();
        return Obj("sfw", "Walls", "Curtain Wall", "Storefront", [], parts);
    }

    [Fact]
    public async Task A_storefront_with_segments_left_out_a_joined_corner_and_a_framed_double_door_comes_in_native()
    {
        var (f, module) = Project();
        var r = Receive(f, module, await RoundTrip(Version(StorefrontCurtain())), "v1");
        var cw = ByApp(f, "sfw");
        Assert.True(!StoredBodies.Has(cw), r["recognition"]!.ToJsonString());
        Assert.Equal(CurtainWalls.Class, cw.Class);
        // Its own grid: the outer bays' transoms left out, the end's top corner joined over its mullion.
        var grid = CurtainGridEdits.Of(cw);
        Assert.Equal(["transom:0:1", "transom:2:1"], grid.Open);
        Assert.Equal(["endTop"], grid.Corners);
        var parts = f.Session.Geometry(cw.Id)!.Parts.ToDictionary(p => p.Key!, p => Measure.Bounds(p.Solid)!.Value);
        Assert.DoesNotContain("transom:0:1", parts.Keys);
        Assert.DoesNotContain("transom:2:1", parts.Keys);
        Assert.Contains("transom:1:1", parts.Keys);
        // The end mullion stops under the top member at 2.66 m; the top member runs over it to 2.98 m.
        Assert.Equal(2.66, parts["mullion:3"].Item2.Z, 6);
        Assert.Equal(2.98, parts["transom:2:2"].Item2.X, 6);
        // The outer bays' panels meet at 2.3 m.
        Assert.Equal(2.3, parts["panel:0:0"].Item2.Z, 6);
        Assert.Equal(2.3, parts["panel:0:1"].Item1.Z, 6);
        // The door: Lapin's curtain wall door in the middle bay's bottom cell, of a type with no frame and two framed leaves.
        var door = f.Model.Get(SpeckleReceive.DerivedId($"{Server}|p1|m1", "object\nsf-door"))!;
        Assert.Equal(IfcClass.Door, door.Class);
        Assert.False(StoredBodies.Has(door));
        Assert.Equal("panel:1:0", door.Str(CurtainCells.CellKey));
        var spec = JoinerySpec.From(f.Model.RelatingOf(door.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!;
        Assert.True(spec.NoFrame);
        Assert.Equal([0.48, 0.48], spec.Columns);
        Assert.Equal(0.002, spec.Meeting!.Gap);
        Assert.Equal((0.06, 0.044, 0.02), (spec.Sash.Width, spec.Sash.LeafThickness, spec.Sash.GlassThickness));
        // No frame in its body; its leaves and glass where the file's are.
        var dg = f.Session.Geometry(door.Id)!.Parts;
        Assert.DoesNotContain(dg, p => p.Key == "frame");
        var leaves = dg.Where(p => p.Key == "leaf").Select(p => Measure.Bounds(p.Solid)!.Value).ToList();
        Assert.Equal(1.02, leaves.Min(b => b.Item1.X), 6);
        Assert.Equal(1.98, leaves.Max(b => b.Item2.X), 6);
        Assert.Equal(0.04, leaves.Min(b => b.Item1.Z), 6);
        Assert.Equal(2.28, leaves.Max(b => b.Item2.Z), 6);
        Assert.Equal(-0.022, leaves.Min(b => b.Item1.Y), 6);
        // Its two panes (one glass part): from 1.08 to 1.92 m along, 0.1 to 2.22 m up, 20 mm thick; the gate compares their shape too.
        var glass = dg.Where(p => p.Key == "glass").Select(p => Measure.Bounds(p.Solid)!.Value).ToList();
        Assert.Equal((1.08, 1.92, 0.1, 2.22, -0.01, 0.01), (Math.Round(glass.Min(b => b.Item1.X), 6), Math.Round(glass.Max(b => b.Item2.X), 6),
            Math.Round(glass.Min(b => b.Item1.Z), 6), Math.Round(glass.Max(b => b.Item2.Z), 6), Math.Round(glass.Min(b => b.Item1.Y), 6), Math.Round(glass.Max(b => b.Item2.Y), 6)));
        // Measured and passed: the wall by its parts, the door by its leaves, its glass and their shape (the handles are hardware; each leaf's
        // frame one closed body, so the shape is measured). Leaves of
        // the same boxes but stiles and rails 40 mm wide, not 60, fail by their shape.
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        var native = RecognitionFidelity.NativeGeometry(door, f.Model, f.Session.Catalog);
        List<(string, MeshBuilder)> Of(MeshBuilder l0, MeshBuilder l1) => [("leaf", l0), ("leaf", l1), ("glass", BodyIntentsTests.Box(1.08, -0.01, 0.1, 1.439, 0.01, 2.22)), ("glass", BodyIntentsTests.Box(1.561, -0.01, 0.1, 1.92, 0.01, 2.22))];
        var good = RecognitionFidelity.CheckParts(door.Id, IfcClass.Door, door.Class, door.Name,
            Of(BodyIntentsTests.Ring(1.02, 0.04, 1.499, 2.28, 0.06, -0.022, 0.022), BodyIntentsTests.Ring(1.501, 0.04, 1.98, 2.28, 0.06, -0.022, 0.022)), native, FidelityOptions.Default, "triangles", booleans);
        Assert.True(good.Measured && good.Pass, good.Reason);
        Assert.True(good.ShapeMm < 0.01, $"shape {good.ShapeMm}");
        var solid = RecognitionFidelity.CheckParts(door.Id, IfcClass.Door, door.Class, door.Name,
            Of(BodyIntentsTests.Ring(1.02, 0.04, 1.499, 2.28, 0.04, -0.022, 0.022), BodyIntentsTests.Ring(1.501, 0.04, 1.98, 2.28, 0.04, -0.022, 0.022)), native, FidelityOptions.Default, "triangles", booleans);
        Assert.False(solid.Pass);
        Assert.Contains("shape", solid.Reason);
        Assert.Equal(2, (int)r["native"]!);
        Assert.Equal(0, (int)r["references"]!);
        Assert.Equal(0, (int)r["recognition"]!["reverted"]!);

        // The same version again: both left as they are, under the same ids.
        var again = Receive(f, module, await RoundTrip(Version(StorefrontCurtain())), "v2");
        Assert.Equal(0, (int)again["added"]!);
        Assert.Same(door, f.Model.Get(door.Id));
        // Moved 1 m along: made again under the same ids; one undo step takes it back.
        Receive(f, module, await RoundTrip(Version(StorefrontCurtain(dx: 1))), "v3");
        Assert.Equal(cw.Id, ByApp(f, "sfw").Id);
        Assert.Equal(2.02, f.Bounds(door.Id).Item1.X, 3);
        f.Session.Undo();
        Assert.Equal(1.02, f.Bounds(door.Id).Item1.X, 3);
    }

    [Fact]
    public async Task A_monolithic_stair_comes_in_as_lapins_keeping_its_id()
    {
        var (f, module) = Project();
        // As the IFC test's run: three risers of 0.18 × 0.3, waist 0.19, 1.2 wide, rising along +y from (2, 1).
        var run = BodyIntentsTests.Run(risers: 3, rise: 0.18, going: 0.3, width: 1.2, waist: 0.19, x0: 2, y0: 1);
        var stair = Obj("st1", "Stairs", "Monolithic Stair", "Stair", [Mesh("st1", run)]);
        var r = Receive(f, module, await RoundTrip(Version(stair)), "v1");
        var e = ByApp(f, "st1");
        Assert.True(!StoredBodies.Has(e), r["recognition"]!.ToJsonString());
        Assert.Equal(IfcClass.Stair, e.Class);
        Assert.Equal(3, e.Num("risers"));
        Assert.Equal(SpeckleReceive.DerivedId($"{Server}|p1|m1", "object\nst1"), e.Id);
        Assert.Equal(1, (int)r["recognition"]!["byClass"]![IfcClass.Stair]!);
    }

    [Fact]
    public async Task A_railing_and_its_top_rail_sent_apart_come_in_as_one_lapin_railing()
    {
        var (f, module) = Project();
        // The posts, balusters and thin rails as the railing's body; its top rail an object of its own, as Revit's connector sends it.
        var body = BodyIntentsTests.Railing(0, dx: 1, dy: 2);
        var pieces = BodyIntents.Pieces(body).ToList();
        var top = pieces.Single(p => p.V.Max(v => v.Z) > 1.04 && p.V.Min(v => v.Z) > 0.99);
        var rest = BodyIntents.Merged(pieces.Where(p => !ReferenceEquals(p, top)));
        var rail = Obj("tr1", "Top Rails", "Top Rail Type", "50 x 50", [Mesh("tr1", top)]);
        var railing = Obj("ra1", "Railings", "Railing", "1100mm", [Mesh("ra1", rest)], [rail]);
        var r = Receive(f, module, await RoundTrip(Version(railing)), "v1");
        var e = ByApp(f, "ra1");
        Assert.True(!StoredBodies.Has(e), r["recognition"]!.ToJsonString());
        Assert.Single(e.Attrs[SpeckleReceive.Key]![SpeckleReceive.MembersKey]!.AsArray());
        Assert.Single(Received(f));
        // Again unchanged: left as it is, the top rail not brought in.
        Receive(f, module, await RoundTrip(Version(railing)), "v2");
        Assert.Single(Received(f));
        Assert.Same(e, f.Model.Get(e.Id));
    }

    [Fact]
    public async Task A_gable_roof_comes_in_as_lapins_roof()
    {
        var (f, module) = Project();
        double k = Math.Tan(40 * Math.PI / 180), t = 0.2 / Math.Cos(40 * Math.PI / 180);
        var ring = new (double, double, double)[] { (0, 3, 3 + 3 * k), (0, 6, 3), (0, 6, 3 + t), (0, 3, 3 + t + 3 * k), (0, 0, 3 + t), (0, 0, 3) };
        var roof = Obj("rf1", "Roofs", "Basic Roof", "Metal", [Mesh("rf1", BodyIntentsTests.Prism(ring, (10, 0, 0)))]);
        var r = Receive(f, module, await RoundTrip(Version(roof)), "v1");
        var e = ByApp(f, "rf1");
        Assert.True(!StoredBodies.Has(e), r["recognition"]!.ToJsonString());
        Assert.Equal(IfcClass.Roof, e.Class);
    }
}
