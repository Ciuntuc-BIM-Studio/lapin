using System.Text.Json.Nodes;
using Lapin.Architecture;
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
        Assert.Equal(1, (int)r["recognition"]!["kept"]!["a curtain wall with a door in a cell (a later stage)"]!);
        // Received again with the panel back: Lapin's, the references gone.
        Receive(f, module, await RoundTrip(Version(Curtain())), "v2");
        Assert.Equal(CurtainWalls.Class, ByApp(f, "cw1").Class);
        Assert.Single(Received(f));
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
