using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A4, more native types (docs/plan-archicad.md): Archicad's roofs from their planes, curved and slanted walls, the 2D drawing;
/// the demo fixtures (a multi-plane roof measured live on 26.11.2026) and synthetic elements where the live model has none.
/// </summary>
public sealed class ArchicadNativeTypesTests(ITestOutputHelper output)
{
    const string Roof = "0lrUJ38HFGJhSzwlw9HemN", Stair = "32RrCq83n3JBdmpyOnubaZ";

    static Fixture Project(ArchicadAnswers? answers = null) =>
        new(new ArchitectureModule(), new StructureModule(), new ArchicadModule((answers ?? ArchicadAnswers.Demo()).Transport()));

    static JsonObject Receive(Fixture f, JsonObject? args = null)
    {
        var a = args ?? new JsonObject();
        a["port"] = ArchicadClient.FirstPort;
        return (JsonObject)f.Run("archicad.receive", a)!;
    }

    static JsonObject? CheckOf(JsonObject r, string id) =>
        ((JsonArray?)r["recognition"]?["fidelity"]?["elements"])?.OfType<JsonObject>().FirstOrDefault(c => (string?)c["id"] == id);

    const string Wall3Guid = "67995116-EE8C-204F-BFFD-39A9DDF49177";

    /// <summary>A body as Archicad's 3D gives one: a bottom loop (anticlockwise from above) and a top loop over it, point for point.</summary>
    internal static JsonObject Loft(IReadOnlyList<Vec3> bottom, IReadOnlyList<Vec3> top)
    {
        JsonObject V(Vec3 p) => new() { ["x"] = p.X, ["y"] = p.Y, ["z"] = p.Z };
        JsonObject F(IEnumerable<int> ids) => new() { ["vertexIds"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) };
        var n = bottom.Count;
        var polys = new JsonArray(F(Enumerable.Range(0, n).Reverse()), F(Enumerable.Range(n, n)));
        for (var i = 0; i < n; i++) { var j = (i + 1) % n; polys.Add((JsonNode)F([i, j, n + j, n + i])); }
        return new JsonObject { ["bodies"] = new JsonArray(new JsonObject { ["vertices"] = new JsonArray([.. bottom.Concat(top).Select(p => (JsonNode)V(p))]), ["polygons"] = polys }) };
    }

    /// <summary>A demo wall's details at another place, of the composite (0.05 + 0.25), its reference line in the middle.</summary>
    static JsonObject WallDetails(ArchicadAnswers answers, Vec2 beg, Vec2 end)
    {
        var d = answers.DetailsOf(Wall3Guid).DeepClone().AsObject();
        d["begCoordinate"] = new JsonObject { ["x"] = beg.X, ["y"] = beg.Y };
        d["endCoordinate"] = new JsonObject { ["x"] = end.X, ["y"] = end.Y };
        d["referenceLineLocation"] = "Center";
        d["flipped"] = false;
        d["offset"] = 0.0;
        d["offsetFromOutside"] = 0.15;
        d.Remove("floorPlanPolygons");
        return d;
    }

    [Fact]
    public void A_curved_wall_comes_native_on_its_arc()
    {
        var answers = ArchicadAnswers.Demo();
        // A quarter circle from (0, 40) to (6, 40) bulging north: centre (3, 37), radius √18, 0.3 thick about its reference line.
        var d = WallDetails(answers, new Vec2(0, 40), new Vec2(6, 40));
        d["arcAngle"] = -Math.PI / 2;
        var (c, r) = (new Vec2(3, 37), Math.Sqrt(18));
        const int N = 180;
        var outer = Enumerable.Range(0, N + 1).Select(k => 3 * Math.PI / 4 - Math.PI / 2 * k / N).Select(t => c + new Vec2(Math.Cos(t), Math.Sin(t)) * (r + 0.15)).ToList();
        var inner = Enumerable.Range(0, N + 1).Select(k => Math.PI / 4 + Math.PI / 2 * k / N).Select(t => c + new Vec2(Math.Cos(t), Math.Sin(t)) * (r - 0.15)).ToList();
        // Anticlockwise from above: the inner arc west to east, then the outer back.
        var ring = inner.Concat(outer).ToList();
        ring.Reverse();
        answers.Add("33333333-2222-3333-4444-555555555555", "Wall", 0, d, Loft([.. ring.Select(p => p.At(0))], [.. ring.Select(p => p.At(3))]), "3333333333333333333333", "IfcWall");
        var f = Project(answers);
        var res = Receive(f);
        var wall = f.Model.Get("3333333333333333333333")!;
        output.WriteLine(CheckOf(res, wall.Id)?.ToJsonString() ?? (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.False(StoredBodies.Has(wall), (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        var curve = PathCurve.Of(wall);
        Assert.True(curve.IsArc);
        Assert.Equal(0.025, Math.Abs(curve.Radius - r), 4); // Lapin's axis: the core's middle, 25 mm off the reference line
        Assert.Equal(c.X, curve.Centre.X, 4);
        Assert.Equal(c.Y, curve.Centre.Y, 4);
        Assert.True((bool)CheckOf(res, wall.Id)!["pass"]!);
    }

    /// <summary>A body of the given points and faces (each anticlockwise seen from outside), as Archicad's 3D gives one.</summary>
    static JsonObject Body(IReadOnlyList<Vec3> v, params int[][] faces)
    {
        JsonObject V(Vec3 p) => new() { ["x"] = p.X, ["y"] = p.Y, ["z"] = p.Z };
        return new JsonObject
        {
            ["bodies"] = new JsonArray(new JsonObject
            {
                ["vertices"] = new JsonArray([.. v.Select(p => (JsonNode)V(p))]),
                ["polygons"] = new JsonArray([.. faces.Select(f => (JsonNode)new JsonObject { ["vertexIds"] = new JsonArray([.. f.Select(i => (JsonNode)i)]) })]),
            }),
        };
    }

    /// <summary>
    /// A wall Archicad trims under a roof (AC6): its top sloping across it, lower than its height says. It comes native with its own
    /// top plane, cut across its thickness as the body is.
    /// </summary>
    [Fact]
    public void A_wall_trimmed_across_its_thickness_comes_native_with_its_top_plane()
    {
        var answers = ArchicadAnswers.Demo();
        var d = WallDetails(answers, new Vec2(0, 70), new Vec2(5, 70));
        d["height"] = 3.5;
        // 0.3 thick about its reference line; its top 3.2 m on the south face, 3.0 m on the north.
        List<Vec2> plan = [new(0, 69.85), new(5, 69.85), new(5, 70.15), new(0, 70.15)];
        answers.Add("66666666-2222-3333-4444-555555555555", "Wall", 0, d, Loft([.. plan.Select(p => p.At(0))], [.. plan.Select(p => p.At(p.Y < 70 ? 3.2 : 3.0))]), "1666666666666666666666", "IfcWall");
        var f = Project(answers);
        var res = Receive(f);
        var wall = f.Model.Get("1666666666666666666666")!;
        output.WriteLine(CheckOf(res, wall.Id)?.ToJsonString() ?? (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.False(StoredBodies.Has(wall), (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.Single(WallTopPlanes.Of(wall)!);
        Assert.Equal(3.5, wall.Num("height"), 9);
        var check = CheckOf(res, wall.Id)!;
        Assert.True((bool)check["pass"]!);
        Assert.Equal(0, (double)check["boxMm"]!, 1);
    }

    /// <summary>A gable wall (AC6): two planes rising from its ends to the ridge over its middle, each over its own half.</summary>
    [Fact]
    public void A_gable_wall_comes_native_with_its_two_top_planes()
    {
        var answers = ArchicadAnswers.Demo();
        var d = WallDetails(answers, new Vec2(0, 80), new Vec2(6, 80));
        d["height"] = 5.0;
        // 3 m at its ends, 4.5 m at the ridge over x = 3; south face y = 79.85, north 80.15.
        List<Vec3> v =
        [
            new(0, 79.85, 0), new(6, 79.85, 0), new(6, 80.15, 0), new(0, 80.15, 0),
            new(0, 79.85, 3), new(3, 79.85, 4.5), new(6, 79.85, 3), new(6, 80.15, 3), new(3, 80.15, 4.5), new(0, 80.15, 3),
        ];
        var body = Body(v, [0, 3, 2, 1], [0, 1, 6, 5, 4], [1, 2, 7, 6], [2, 3, 9, 8, 7], [3, 0, 4, 9], [4, 5, 8, 9], [5, 6, 7, 8]);
        answers.Add("77777777-2222-3333-4444-555555555555", "Wall", 0, d, body, "1777777777777777777777", "IfcWall");
        var f = Project(answers);
        var res = Receive(f);
        var wall = f.Model.Get("1777777777777777777777")!;
        output.WriteLine(CheckOf(res, wall.Id)?.ToJsonString() ?? (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.False(StoredBodies.Has(wall), (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.Equal(2, WallTopPlanes.Of(wall)!.Count);
        Assert.True((bool)CheckOf(res, wall.Id)!["pass"]!);
        // Its body's top: the ridge over the middle, 3 m at the ends.
        var top = Lapin.Ifc.RecognitionFidelity.Meshes(Lapin.Ifc.RecognitionFidelity.NativeGeometry(wall, f.Model, f.Session.Catalog)).SelectMany(m => m.V).ToList();
        Assert.Equal(4.5, top.Max(p => p.Z), 6);
        Assert.Equal(3.0, top.Where(p => p.X < 1e-6).Max(p => p.Z), 6);
    }

    [Fact]
    public void A_slanted_wall_comes_native_leaning_as_its_body_does()
    {
        var answers = ArchicadAnswers.Demo();
        var d = WallDetails(answers, new Vec2(0, 50), new Vec2(5, 50));
        const double Lean = 10;
        d["profileType"] = "Slanted";
        d["slantAlpha"] = (90 - Lean) * Math.PI / 180;
        d["slantBeta"] = (90 + Lean) * Math.PI / 180;
        var cos = Math.Cos(Lean * Math.PI / 180);
        var half = 0.15 / cos;
        var shift = 3 * Math.Tan(Lean * Math.PI / 180);
        List<Vec2> plan = [new(0, 50 - half), new(5, 50 - half), new(5, 50 + half), new(0, 50 + half)];
        answers.Add("44444444-2222-3333-4444-555555555555", "Wall", 0, d, Loft([.. plan.Select(p => p.At(0))], [.. plan.Select(p => new Vec3(p.X, p.Y + shift, 3))]), "1444444444444444444444", "IfcWall");
        var f = Project(answers);
        var res = Receive(f);
        var wall = f.Model.Get("1444444444444444444444")!;
        output.WriteLine(CheckOf(res, wall.Id)?.ToJsonString() ?? (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.False(StoredBodies.Has(wall), (string?)((JsonObject)wall.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.Equal(Lean, wall.Num(WallLean.Key), 4);
        Assert.True((bool)CheckOf(res, wall.Id)!["pass"]!);
    }

    [Fact]
    public void The_multi_plane_roof_comes_native_as_a_hip_roof_with_square_eaves_within_the_gate()
    {
        var f = Project();
        var r = Receive(f);
        var check = CheckOf(r, Roof);
        output.WriteLine(check?.ToJsonString() ?? "no check");
        output.WriteLine(r["recognition"]!["kept"]!.ToJsonString());
        var roof = f.Model.Get(Roof)!;
        Assert.Equal(IfcClass.Roof, roof.Class);
        Assert.False(StoredBodies.Has(roof));
        Assert.NotNull(check);
        Assert.True((bool)check!["pass"]!);
    }

    const string RoofGuid = "2FD5E4C3-2113-D04E-B73D-EAFE89468C17";

    [Fact]
    public void The_roof_is_a_Lapin_roof_of_Archicads_planes_layers_and_cuts()
    {
        var f = Project();
        Receive(f);
        var roof = f.Model.Get(Roof)!;
        // Its pivot polygon the contour, 45° all round, 0.8 m overhangs cut square to the slope, no framing, gutters or snow guards.
        Assert.Equal(4, Lapin.Architecture.Roofs.Roof.Contour(roof).Count);
        var edges = ((JsonArray)roof.Attrs["edges"]!).OfType<JsonObject>().ToList();
        Assert.All(edges, e => { Assert.Equal("eave", (string?)e["kind"]); Assert.Equal(45, (double)e["pitch"]!, 6); Assert.Equal(0.8, (double)e["overhang"]!, 6); Assert.Equal("square", (string?)e["eaveCut"]); });
        Assert.Equal("none", roof.Str("structure"));
        Assert.Equal("none", roof.Str("gutterProfile"));
        // Its layers bottom up: Archicad lists the composite from its top (0.1 finish over a 0.2 core).
        var layers = Lapin.Architecture.Roofs.Roof.LayersOf(roof);
        Assert.Equal([0.2, 0.1], layers.Select(l => l.Thickness));
        // The planes rest on the pivot polygon at its level (3 m: the ground floor's top), so no eave offset.
        Assert.Equal(0, roof.Num("eaveOffset"), 6);
    }

    [Fact]
    public void Cut_plumb_Lapins_roof_is_not_Archicads_and_the_gate_keeps_the_reference()
    {
        var answers = ArchicadAnswers.Demo();
        foreach (var t in (JsonArray)answers.DetailsOf(RoofGuid)["edgeTrims"]!) t!["trimType"] = "Vertical";
        var f = Project(answers);
        var r = Receive(f);
        var check = CheckOf(r, Roof)!;
        output.WriteLine(check.ToJsonString());
        Assert.False((bool)check["pass"]!);
        Assert.True(StoredBodies.Has(f.Model.Get(Roof)!));
    }

    [Fact]
    public void A_single_plane_roof_comes_native_as_a_shed()
    {
        var answers = ArchicadAnswers.Demo();
        var d = answers.DetailsOf(RoofGuid).DeepClone().AsObject();
        // 4 × 3 m, rising 20° north from its pivot line along y = 60 at 3 m, of the demo's 0.3 m composite, every edge vertical.
        const double Pitch = 20, T = 0.3;
        var tan = Math.Tan(Pitch * Math.PI / 180); var cos = Math.Cos(Pitch * Math.PI / 180);
        d["roofClass"] = "SinglePlane";
        d["angle"] = Pitch * Math.PI / 180;
        d["pivotLine"] = new JsonObject { ["begin"] = C(0, 60), ["end"] = C(4, 60) };
        d["polygonOutline"] = new JsonArray(C(0, 60), C(4, 60), C(4, 63), C(0, 63), C(0, 60));
        d["edgeTrims"] = new JsonArray([.. Enumerable.Range(0, 4).Select(_ => (JsonNode)new JsonObject { ["trimType"] = "Vertical" })]);
        foreach (var k in new[] { "pivotPolygonOutline", "pivotEdges", "levels", "eavesOverhang" }) d.Remove(k);
        List<Vec2> plan = [new(0, 60), new(4, 60), new(4, 63), new(0, 63)];
        var bottom = plan.Select(p => new Vec3(p.X, p.Y, 3 + (p.Y - 60) * tan)).ToList();
        var top = bottom.Select(p => p with { Z = p.Z + T / cos }).ToList();
        answers.Add("55555555-2222-3333-4444-555555555555", "Roof", 0, d, Loft(bottom, top), "2555555555555555555555", "IfcRoof");
        var f = Project(answers);
        var r = Receive(f);
        var check = CheckOf(r, "2555555555555555555555");
        var roof = f.Model.Get("2555555555555555555555")!;
        output.WriteLine(check?.ToJsonString() ?? (string?)((JsonObject)roof.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.False(StoredBodies.Has(roof), (string?)((JsonObject)roof.Attrs[ArchicadReceive.Key]!)["why"]);
        Assert.True((bool)check!["pass"]!);
    }

    [Fact]
    public void Get_latest_moves_the_native_roof_in_place_with_its_GlobalId()
    {
        var fake = new FakeArchicad(ArchicadAnswers.Demo());
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule(fake));
        Run(f, "archicad.receive");
        var before = Lapin.Architecture.Roofs.Roof.Contour(f.Model.Get(Roof)!);
        fake.Answers.Move(RoofGuid, 1.5, 0);
        var u = Run(f, "archicad.update");
        Assert.Equal("incremental", (string?)u["mode"]);
        var roof = f.Model.Get(Roof)!;
        Assert.False(StoredBodies.Has(roof));
        var after = Lapin.Architecture.Roofs.Roof.Contour(roof);
        Assert.Equal(before[0].X + 1.5, after[0].X, 6);
        Assert.True((bool)CheckOf(u, Roof)!["pass"]!);
    }

    // ─── The 2D drawing (Q3 answered yes, 26.11.2026) ───────────────────────────

    const string DashedGuid = "85258474-EA60-4ECF-9140-C383A4592877", SolidFillGuid = "0E3A3F30-3A23-424F-9426-AF09BCAA2900";
    const string LineGuid = "D0000000-0000-0000-0000-000000000001", PolyGuid = "D0000000-0000-0000-0000-000000000002", CircleGuid = "D0000000-0000-0000-0000-000000000003";
    const string HatchGuid = "D0000000-0000-0000-0000-000000000004", TextGuid = "D0000000-0000-0000-0000-000000000005", LabelGuid = "D0000000-0000-0000-0000-000000000006";
    const string DimGuid = "D0000000-0000-0000-0000-000000000007", SplineGuid = "D0000000-0000-0000-0000-000000000008";

    static JsonObject C(double x, double y) => new() { ["x"] = x, ["y"] = y };

    /// <summary>
    /// The demo model with 2D on its ground floor: a dashed line, a polyline with an arc, a circle, a solid hatch, a text, a text label
    /// with its leader, a linear dimension and a spline (left out). The pens, the line types, the fills and the dimension's witness
    /// points answered as Tapir 2.0.1's schemas give them (the live model had no 2D to record).
    /// </summary>
    static ArchicadAnswers WithDrawing()
    {
        var a = ArchicadAnswers.Demo();
        JsonObject None() => new() { ["error"] = new JsonObject { ["code"] = 1, ["message"] = "The element has no 3D model." } };
        void Add(string guid, string type, JsonObject details) => a.Add(guid, type, 0, details, None(), "", "");
        Add(LineGuid, "Line", new JsonObject { ["begCoordinate"] = C(0, -5), ["endCoordinate"] = C(5, -5), ["linePenIndex"] = 2, ["lineTypeId"] = new JsonObject { ["guid"] = DashedGuid }, ["zCoordinate"] = 0 });
        Add(PolyGuid, "PolyLine", new JsonObject
        {
            ["coordinates"] = new JsonArray(C(0, -6), C(2, -6), C(4, -8)), ["arcs"] = new JsonArray(new JsonObject { ["begIndex"] = 1, ["endIndex"] = 2, ["arcAngle"] = Math.PI / 2 }),
            ["linePenIndex"] = 1, ["zCoordinate"] = 0,
        });
        Add(CircleGuid, "Circle", new JsonObject { ["origin"] = C(10, -5), ["radius"] = 1.0, ["angle"] = 0, ["ratio"] = 1.0, ["reflected"] = false, ["linePenIndex"] = 1, ["zCoordinate"] = 0 });
        Add(HatchGuid, "Hatch", new JsonObject
        {
            ["coordinates"] = new JsonArray(C(0, -10), C(3, -10), C(3, -12), C(0, -12), C(0, -10)), ["holes"] = new JsonArray(), ["contourPenIndex"] = 0,
            ["fillPenIndex"] = 2, ["fillBackgroundPenIndex"] = 0, ["fillId"] = new JsonObject { ["guid"] = SolidFillGuid }, ["zCoordinate"] = 0,
        });
        Add(TextGuid, "Text", new JsonObject { ["text"] = "Living", ["position"] = C(1, -14), ["angle"] = 0, ["height"] = 2.5, ["pen"] = 1, ["justification"] = "Center", ["zCoordinate"] = 0 });
        Add(LabelGuid, "Label", new JsonObject
        {
            ["labelClass"] = "Text", ["text"] = "C20/25", ["begCoordinate"] = C(2, -11), ["midCoordinate"] = C(4, -9), ["endCoordinate"] = C(6, -9), ["hasLeaderLine"] = true,
            ["leaderLine"] = new JsonObject { ["pen"] = 1 }, ["style"] = new JsonObject { ["height"] = 2.0, ["penIndex"] = 1, ["justification"] = "Left", ["angle"] = 0 },
        });
        Add(DimGuid, "Dimension", new JsonObject { ["appearance"] = "Linear", ["linePen"] = 1, ["witnessPointCount"] = 2 });
        Add(SplineGuid, "Spline", new JsonObject { ["coordinates"] = new JsonArray(C(0, -20), C(1, -21), C(2, -20)), ["closed"] = false, ["zCoordinate"] = 0 });
        a.Answers["GetPens"] = [Ok(new JsonObject { ["pens"] = new JsonArray(
            new JsonObject { ["index"] = 1, ["color"] = new JsonObject { ["red"] = 0, ["green"] = 0, ["blue"] = 0 }, ["width"] = 0.13, ["description"] = "General - Drafting" },
            new JsonObject { ["index"] = 2, ["color"] = new JsonObject { ["red"] = 0.498039216, ["green"] = 0.498039216, ["blue"] = 0.498039216 }, ["width"] = 0.15, ["description"] = "2D Elements - General" }) })];
        a.Answers["GetFills"] = [Ok(new JsonObject { ["fills"] = new JsonArray(new JsonObject { ["attributeId"] = new JsonObject { ["guid"] = SolidFillGuid }, ["name"] = "Solid Fill", ["subType"] = "Solid" }) })];
        a.Answers["GetDimensionData"] = [Ok(new JsonObject { ["dimensionsData"] = new JsonArray(new JsonObject
        {
            ["elementId"] = new JsonObject { ["guid"] = DimGuid }, ["direction"] = C(1, 0), ["dimensionLinePosition"] = C(0, -17), ["appearance"] = "Linear", ["linePen"] = 1,
            ["witnessPoints"] = new JsonArray(new JsonObject { ["coordinate"] = C(0, -16) }, new JsonObject { ["coordinate"] = C(5, -16) }),
        }) })];
        return a;
    }

    static JsonObject Ok(JsonObject r) => new() { ["succeeded"] = true, ["result"] = new JsonObject { ["addOnCommandResponse"] = r } };

    /// <summary>The fake Archicad, its line types answered by the attribute type asked (the demo's recording answers the layers).</summary>
    sealed class WithLineTypes(FakeArchicad inner) : IArchicadTransport
    {
        public JsonObject? Post(int port, JsonObject body, TimeSpan timeout, CancellationToken ct)
        {
            if (ArchicadClient.NameOf(body) == "GetAttributesByType" && (string?)body["parameters"]?["addOnCommandParameters"]?["attributeType"] == "Line")
                return Ok(new JsonObject { ["attributes"] = new JsonArray(
                    new JsonObject { ["attributeId"] = new JsonObject { ["guid"] = "28A7C677-9234-418F-9E4D-D10C22581DF6" }, ["index"] = 1, ["name"] = "Solid" },
                    new JsonObject { ["attributeId"] = new JsonObject { ["guid"] = DashedGuid }, ["index"] = 4, ["name"] = "Dashed" }) });
            if (ArchicadClient.NameOf(body) == "GetDimensionData")
            {
                // Answered for the dimensions asked, as a running Archicad does (an update asks the changed ones only).
                var asked = (body["parameters"]?["addOnCommandParameters"]?["elements"] as JsonArray ?? []).Select(e => (string?)e?["elementId"]?["guid"]).ToList();
                var all = (JsonArray)inner.Answers.Answers["GetDimensionData"][0]["result"]!["addOnCommandResponse"]!["dimensionsData"]!;
                return Ok(new JsonObject { ["dimensionsData"] = new JsonArray([.. asked.Select(g => all.OfType<JsonObject>().FirstOrDefault(x => (string?)x["elementId"]?["guid"] == g)?.DeepClone() ?? new JsonObject { ["error"] = new JsonObject { ["code"] = 2 } })]) });
            }
            return inner.Post(port, body, timeout, ct);
        }
    }

    static (Fixture F, FakeArchicad A) DrawingProject(ArchicadAnswers answers)
    {
        var fake = new FakeArchicad(answers);
        return (new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new ArchicadModule(new WithLineTypes(fake))), fake);
    }

    static List<Entity> Drawn(Fixture f, string guid) =>
        [.. f.Model.Entities.Where(e => e.Attrs[ArchicadReceive.Key] is JsonObject m && (string?)m["guid"] == guid && (string?)m["role"] == "drawing")];

    [Fact]
    public void Archicads_2D_comes_as_drafting_on_its_storeys_plan_with_its_pens_and_line_types()
    {
        var (f, _) = DrawingProject(WithDrawing());
        var r = Run(f, "archicad.receive");
        output.WriteLine(r["skipped"]!.ToJsonString());
        Assert.Equal(7, (int)r["drawing"]!);
        Assert.Equal(1, (int)r["skipped"]![ArchicadDrawing.LeftOut("Spline")!]!);
        var plan = "plan:" + f.Storey;
        // The dashed line: on the ground floor's plan, its pen's grey and width, dashed, on a drafting layer named as Archicad's layer.
        var line = Assert.Single(Drawn(f, LineGuid));
        Assert.Equal(IfcClass.Annotation, line.Class);
        Assert.Equal(Lapin.Drafting.Cad.Drafts.Predefined, line.PredefinedType);
        Assert.Equal(plan, line.Str("viewId"));
        Assert.Equal("#7f7f7f", line.Str("color"));
        Assert.Equal(0.15, line.Num("weight"), 6);
        Assert.Equal("dashed", line.Str("lineType"));
        Assert.Equal("line", (string?)line.Attrs["shape"]!["type"]);
        Assert.Contains(Lapin.Drafting.Cad.Drafts.Layers(f.Model), l => l.Name == line.Str("layer"));
        // The polyline: its straight run a polyline, its arc an arc through its ends (radius √8 / √2 = 2).
        var poly = Drawn(f, PolyGuid);
        Assert.Equal(2, poly.Count);
        var arc = poly.Single(e => (string?)e.Attrs["shape"]!["type"] == "arc");
        Assert.Equal(2, (double)arc.Attrs["shape"]!["r"]!, 6);
        Assert.Equal("circle", (string?)Assert.Single(Drawn(f, CircleGuid)).Attrs["shape"]!["type"]);
        Assert.Equal("SOLID", (string?)Assert.Single(Drawn(f, HatchGuid)).Attrs["hatch"]!["pattern"]);
        var text = Assert.Single(Drawn(f, TextGuid));
        Assert.Equal("TEXT", text.PredefinedType);
        Assert.Equal("Living", text.Str("text"));
        Assert.Equal("center", text.Str("align"));
        Assert.Equal(2.5, (double)text.Attrs["overrides"]!["height"]!, 6);
        var label = Drawn(f, LabelGuid);
        Assert.Equal(2, label.Count);   // its text and its leader
        var dim = Assert.Single(Drawn(f, DimGuid));
        Assert.Equal("DIMENSION", dim.PredefinedType);
        Assert.Equal(2, ((JsonArray)dim.Attrs["pts"]!).Count);
        // Drawn, not received as elements: neither native nor references.
        Assert.Equal(10, (int)r["native"]!);
        Assert.Equal(1, (int)r["references"]!);
    }

    [Fact]
    public void The_2D_is_left_out_when_not_asked_for()
    {
        var (f, _) = DrawingProject(WithDrawing());
        var r = Run(f, "archicad.receive", new JsonObject { ["drawing"] = false });
        Assert.Equal(0, (int)r["drawing"]!);
        Assert.Empty(Drawn(f, LineGuid));
    }

    [Fact]
    public void Get_latest_updates_the_2D_in_place_by_its_guid_and_removes_what_was_deleted()
    {
        var (f, fake) = DrawingProject(WithDrawing());
        Run(f, "archicad.receive");
        var lineId = Assert.Single(Drawn(f, LineGuid)).Id;
        var textId = Assert.Single(Drawn(f, TextGuid)).Id;
        // In Archicad: the line's end moved, the circle deleted.
        fake.Answers.DetailsOf(LineGuid)["endCoordinate"] = C(6, -5);
        fake.Answers.Remove(CircleGuid);
        var status = (JsonObject)f.Session.Query("archicad.status", new JsonObject())!;
        Assert.Equal(1, (int)status["updated"]!);
        Assert.Equal(1, (int)status["removed"]!);
        var u = Run(f, "archicad.update");
        Assert.Equal("incremental", (string?)u["mode"]);
        var line = Assert.Single(Drawn(f, LineGuid));
        Assert.Equal(lineId, line.Id);
        Assert.Equal(6, (double)line.Attrs["shape"]!["b"]![0]!, 6);
        Assert.Empty(Drawn(f, CircleGuid));
        Assert.Equal(textId, Assert.Single(Drawn(f, TextGuid)).Id);
    }

    static JsonObject Run(Fixture f, string command, JsonObject? args = null)
    {
        var a = args ?? new JsonObject();
        a["port"] ??= ArchicadClient.FirstPort;
        return (JsonObject)f.Run(command, a)!;
    }

    /// <summary>
    /// Archicad's origin of a column is its centre whatever its anchor (AC6, measured on Hillside House: a footing anchored at its
    /// corner, its body centred on the origin): the demo's columns anchored otherwise come in native where they stood.
    /// </summary>
    [Fact]
    public void A_columns_anchor_does_not_move_it()
    {
        static Dictionary<string, (string? Recognition, double[] Box)> Columns(ArchicadAnswers answers)
        {
            var f = Project(answers);
            Receive(f);
            return f.Model.OfClass(IfcClass.Column).ToDictionary(c => c.Id, c =>
            {
                var meta = (JsonObject)c.Attrs[ArchicadReceive.Key]!;
                var b = Lapin.Ifc.RecognitionFidelity.Meshes(Lapin.Ifc.RecognitionFidelity.NativeGeometry(c, f.Model, f.Session.Catalog)).SelectMany(m => m.V).ToList();
                return ((string?)meta["recognition"], new[] { b.Min(v => v.X), b.Min(v => v.Y), b.Max(v => v.X), b.Max(v => v.Y) });
            });
        }
        var centred = Columns(ArchicadAnswers.Demo());
        var answers = ArchicadAnswers.Demo();
        var anchored = 0;
        foreach (var d in answers.Details.OfType<JsonObject>().Where(d => (string?)d["type"] == "Column"))
        {
            d["details"]!["coreAnchor"] = anchored++ % 2 == 0 ? "BottomLeft" : "TopRight";
        }
        Assert.True(anchored > 0);
        var moved = Columns(answers);
        Assert.Equal(centred.Keys.Order(), moved.Keys.Order());
        foreach (var (id, c) in moved)
        {
            output.WriteLine($"{id}: {c.Recognition} {string.Join(", ", c.Box.Select(x => x.ToString("0.###")))}");
            Assert.Equal("native", c.Recognition);
            for (var k = 0; k < 4; k++) Assert.Equal(centred[id].Box[k], c.Box[k], 6);
        }
    }
}
