using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Structure;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Tests for Clusters C3, C4, C6, and C8 (3D align/fills/helix, unitary hosting/EQ/curtain patterns, shell cells/auto-join, Glaser monthly, ACI/AISC Stage 2, national limits).</summary>
public sealed class ClusterC3468Tests
{
    [Fact]
    public void C3_AlignFace3d_Fill3d_AndHelixPreview()
    {
        var f = new Fixture();
        // Two parallel walls: w1 at y=0, w2 at y=5. Align w2's Face.Right flush to w1's Face.Left.
        var w1 = f.Wall(0, 0, 4, 0, height: 3.0);
        var w2 = f.Wall(0, 5, 4, 5, height: 3.0);

        var alignRes = (JsonObject)f.Run("element.alignFace3d", new JsonObject
        {
            ["targetId"] = w1,
            ["targetFace"] = "Face.Left",
            ["sourceId"] = w2,
            ["sourceFace"] = "Face.Right",
            ["offset"] = 0.0,
            ["lock"] = true,
        })!;
        Assert.True(alignRes["locked"]!.GetValue<bool>());
        Assert.NotNull(f.Model.Get(w2)!.Attrs["faceLock"]);

        // 3D Fill annotation
        var fillRes = (JsonObject)f.Run("fill3d.add", new JsonObject
        {
            ["origin"] = new JsonArray(0.0, 0.0, 1.5),
            ["normal"] = new JsonArray(0.0, 1.0, 0.0),
            ["outline"] = new JsonArray(new JsonArray(0.0, 0.0), new JsonArray(2.0, 0.0), new JsonArray(2.0, 1.0)),
            ["pattern"] = "hatch",
        })!;
        Assert.NotNull(f.Model.Get((string)fillRes["id"]!));

        // 3D Helix array preview
        var helixRes = (JsonObject)f.Session.Query("array.helixPreview", new JsonObject
        {
            ["center"] = new JsonArray(0.0, 0.0, 0.0),
            ["radius"] = 2.0,
            ["pitch"] = 3.0,
            ["turns"] = 1.0,
            ["count"] = 13,
        })!;
        var poses = helixRes["poses"]!.AsArray();
        Assert.Equal(13, poses.Count);
        Assert.Equal(3.0, poses[12]!["point"]![2]!.GetValue<double>(), 3);
    }

    [Fact]
    public void C4_UnitaryHosting_DistributeEQ_AndCurtainPatterns()
    {
        var f = new Fixture();
        var w1 = f.Wall(0, 0, 0, 2, height: 3.0);
        var w2 = f.Wall(1, 0, 1, 2, height: 3.0);
        var w3 = f.Wall(6, 0, 6, 2, height: 3.0);

        // Unitary hosting attach/query/detach
        f.Run("host.attach", new JsonObject { ["id"] = w2, ["hostId"] = w1, ["face"] = "Face.Left" });
        var children = (JsonObject)f.Session.Query("host.children", new JsonObject { ["hostId"] = w1 })!;
        Assert.Single(children["children"]!.AsArray());
        // Cyclic hosting refused
        Assert.Throws<CommandException>(() => f.Run("host.attach", new JsonObject { ["id"] = w1, ["hostId"] = w2 }));
        f.Run("host.detach", new JsonObject { ["id"] = w2 });
        Assert.Empty(((JsonObject)f.Session.Query("host.children", new JsonObject { ["hostId"] = w1 })!)["children"]!.AsArray());

        // Distribute EQ along X: w1 at x=0, w2 at x=1 -> moves to x=3, w3 at x=6
        var eqRes = (JsonObject)f.Run("element.distributeEqual", new JsonObject
        {
            ["ids"] = new JsonArray((JsonNode)w1, (JsonNode)w2, (JsonNode)w3),
            ["axis"] = "x",
        })!;
        Assert.Equal(3.0, eqRes["spacing"]!.GetValue<double>(), 3);

        // Curtain wall Diagrid & Hex patterns
        var diag = (JsonObject)f.Session.Query("architecture.curtainPattern", new JsonObject { ["kind"] = "diagrid", ["width"] = 8.0, ["height"] = 4.0, ["cols"] = 4, ["rows"] = 2 })!;
        Assert.Equal(8, diag["panels"]!.AsArray().Count);

        var hex = (JsonObject)f.Session.Query("architecture.curtainPattern", new JsonObject { ["kind"] = "hex", ["width"] = 6.0, ["height"] = 3.0, ["radius"] = 0.75 })!;
        Assert.True(hex["panels"]!.AsArray().Count >= 6);
    }

    [Fact]
    public void C6_ShellCellsPlanarArrangement_AndAutoJoinDistance()
    {
        var f = new Fixture();
        // A 4x4 outer square split vertically at x=2 -> must yield 2 minimal cells of 8 m² each!
        var res = (JsonObject)f.Session.Query("architecture.shellCells", new JsonObject
        {
            ["segments"] = new JsonArray(
                new JsonArray(new JsonArray(0.0, 0.0), new JsonArray(4.0, 0.0)),
                new JsonArray(new JsonArray(4.0, 0.0), new JsonArray(4.0, 4.0)),
                new JsonArray(new JsonArray(4.0, 4.0), new JsonArray(0.0, 4.0)),
                new JsonArray(new JsonArray(0.0, 4.0), new JsonArray(0.0, 0.0)),
                new JsonArray(new JsonArray(2.0, 0.0), new JsonArray(2.0, 4.0))),
        })!;
        var cells = res["cells"]!.AsArray();
        Assert.Equal(2, cells.Count);
        Assert.All(cells, c => Assert.Equal(8.0, c!["area"]!.GetValue<double>(), 2));

        // Configurable wall auto-join distance
        f.Run("architecture.setAutoJoinDistance", new JsonObject { ["distance"] = 0.35 });
        var proj = Spatial.Project(f.Model)!;
        Assert.Equal(0.35, proj.Attrs["wallDefaults"]!["autoJoinDistance"]!.GetValue<double>(), 4);
    }

    [Fact]
    public void C8_GlaserMonthly_AciAiscStage2_AndNationalLimits()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var wt = f.Type("Insulated", ("Concrete", 0.20, true), ("EPS insulation", 0.10, false));
        var wId = f.Wall(0, 0, 4, 0, typeId: wt, height: 3.0);

        // Glaser monthly balance (winter + summer months)
        var glaser = (JsonObject)f.Session.Query("thermal.condensationMonthly", new JsonObject
        {
            ["id"] = wId,
            ["months"] = new JsonArray(
                new JsonObject { ["thetaI"] = 20.0, ["rhI"] = 60.0, ["thetaE"] = -10.0, ["rhE"] = 85.0, ["days"] = 31 },
                new JsonObject { ["thetaI"] = 22.0, ["rhI"] = 50.0, ["thetaE"] = 24.0, ["rhE"] = 55.0, ["days"] = 31 }),
        })!;
        Assert.Equal(2, glaser["months"]!.AsArray().Count);

        // ACI 318-25 column check
        var aci = (JsonObject)f.Session.Query("structure.checkColumnAci", new JsonObject
        {
            ["b"] = 400, ["h"] = 400, ["fc"] = 30, ["fy"] = 420, ["as"] = 2400, ["pu"] = 800, ["mu"] = 40,
        })!;
        Assert.Equal("ACI 318-25", (string?)aci["standard"]);
        Assert.True(aci["pass"]!.GetValue<bool>());

        // AISC 360-22 Chapter H1 combined axial + bending (slanted member at 25 deg)
        var aisc = (JsonObject)f.Session.Query("structure.checkMemberAisc", new JsonObject
        {
            ["pr"] = 300, ["pc"] = 1000, ["mrx"] = 60, ["mcx"] = 200, ["mry"] = 10, ["mcy"] = 100, ["tiltDeg"] = 25,
        })!;
        Assert.Equal("H1-1a", (string?)aisc["equation"]);
        Assert.True(aisc["pass"]!.GetValue<bool>());

        // National rule pack limits (RO, SE, PL, IN, TH)
        var ro = (JsonObject)f.Session.Query("standards.nationalLimits", new JsonObject { ["country"] = "RO" })!;
        Assert.Equal("MC 001-2022", (string?)ro["thermalStandard"]);
        var all = (JsonObject)f.Session.Query("standards.nationalLimits", new JsonObject())!;
        Assert.Equal(5, all["presets"]!.AsArray().Count);
    }
}
