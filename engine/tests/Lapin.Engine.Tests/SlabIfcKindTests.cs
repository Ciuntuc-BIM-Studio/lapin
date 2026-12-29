using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// What a floor is in IFC (issue #187, decision 1126: a ground slab BASESLAB on IfcSlab and IfcSlabType, read back) and the
/// IFC export's plain floor body over its edge beams (issue #188, decision 1127).
/// </summary>
public class SlabIfcKindTests
{
    static JsonArray Pts(IEnumerable<Vec2> ps) => new([.. ps.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]);
    static readonly Vec2[] Rect = [new(0, 0), new(5, 0), new(5, 4), new(0, 4)];

    static StepFile Export(Fixture f, IfcExportOptions o, out IfcExportResult result)
    {
        var path = Path.Combine(Path.GetTempPath(), $"kind-{Guid.NewGuid():N}.ifc");
        try { result = IfcExport.Write(f.Session, path, o); return StepFile.Read(path); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_floor_type_says_what_its_floors_are_and_a_floor_may_say_its_own()
    {
        var f = new Fixture(new ArchitectureModule());
        var ground = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Ground slab 15",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.15, ["core"] = true }),
            ["predefinedType"] = "baseslab",
        })!["id"]!;
        Assert.Equal("BASESLAB", f.Model.Get(ground)!.PredefinedType);
        var a = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts(Rect), ["typeId"] = ground })!["id"]!;
        var b = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts(Rect.Select(p => p + new Vec2(6, 0))), ["typeId"] = ground })!["id"]!;
        Assert.Equal("BASESLAB", f.Model.Get(a)!.PredefinedType);
        // A floor's own kind; the type's kind changed reaches only the floors that follow it.
        f.Run("architecture.setSlabKind", new JsonObject { ["ids"] = new JsonArray(b), ["kind"] = "LANDING" });
        Assert.Equal("LANDING", f.Model.Get(b)!.PredefinedType);
        f.Run("architecture.updateSlabType", new JsonObject { ["id"] = ground, ["predefinedType"] = "ROOF" });
        Assert.Equal(("ROOF", "ROOF", "LANDING"), (f.Model.Get(ground)!.PredefinedType, f.Model.Get(a)!.PredefinedType, f.Model.Get(b)!.PredefinedType));
        // Its type's again; a kind IFC's floors lack is refused.
        f.Run("architecture.setSlabKind", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Equal("ROOF", f.Model.Get(b)!.PredefinedType);
        Assert.False(f.Model.Get(b)!.Bool(Slabs.OwnKindKey));
        Assert.Throws<CommandException>(() => f.Run("architecture.setSlabKind", new JsonObject { ["ids"] = new JsonArray(a), ["kind"] = "WALL" }));
        f.Run("architecture.setSlabKind", new JsonObject { ["ids"] = new JsonArray(ground), ["kind"] = "BASESLAB" });
        // A floor given another type follows it; one that says its own keeps it.
        var plain = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 20",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        Assert.Equal("FLOOR", f.Model.Get(plain)!.PredefinedType);
        f.Run("architecture.setSlabKind", new JsonObject { ["ids"] = new JsonArray(b), ["kind"] = "LANDING" });
        f.Run("architecture.setSlabType", new JsonObject { ["ids"] = new JsonArray(a, b), ["typeId"] = plain });
        Assert.Equal(("FLOOR", "LANDING"), (f.Model.Get(a)!.PredefinedType, f.Model.Get(b)!.PredefinedType));
        f.Run("architecture.setSlabType", new JsonObject { ["ids"] = new JsonArray(a), ["typeId"] = ground });
        Assert.Equal("BASESLAB", f.Model.Get(a)!.PredefinedType);
    }

    [Fact]
    public void A_ground_slab_type_is_written_baseslab_on_ifcslab_and_ifcslabtype_and_read_back()
    {
        var f = new Fixture(new ArchitectureModule());
        var ground = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Ground slab 15",
            ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.15, ["core"] = true }),
            ["predefinedType"] = "BASESLAB",
        })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts(Rect), ["typeId"] = ground })!["id"]!;
        var step = Export(f, new IfcExportOptions(), out _);
        // IfcSlab: PredefinedType the 9th attribute; IfcSlabType: the 10th.
        var written = Assert.Single(step.OfType("IFCSLAB"), x => (string?)x[0] == slab);
        Assert.Equal("BASESLAB", (written[8] as StepEnum)?.Value);
        var type = Assert.Single(step.OfType("IFCSLABTYPE"));
        Assert.Equal("BASESLAB", (type[9] as StepEnum)?.Value);

        var path = Path.Combine(Path.GetTempPath(), $"kind-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path, new IfcExportOptions());
            var back = new Fixture(new ArchitectureModule());
            IfcImport.Run(back.Session, path, null, out _);
            var floor = Assert.Single(back.Model.OfClass(IfcClass.Slab));
            Assert.Equal("BASESLAB", floor.PredefinedType);
            Assert.Equal("BASESLAB", back.Model.RelatingOf(floor.Id, IfcClass.RelDefinesByType)?.PredefinedType);
        }
        finally { File.Delete(path); }
    }

    /// <summary>A beam-and-block floor 5 × 4 m and the default beams (250 × 400) along its south and north edges, outside it, their tops at its top; a third along its east edge a storey higher.</summary>
    static (Fixture F, string Slab) EdgeBeamFloor()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts(Rect) })!["id"]!;
        var type = f.Model.RelatingOf(slab, IfcClass.RelDefinesByType)!.Id;
        f.Run("architecture.updateSlabType", new JsonObject { ["id"] = type, ["beamBlock"] = BeamBlockSpec.Default.ToJson() });
        var height = Spatial.StoreyOf(f.Model, slab)!.Num("height", 3);
        void Beam(double x1, double y1, double x2, double y2, double top) =>
            f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["topOffset"] = top });
        Beam(0, -0.125, 5, -0.125, -height);
        Beam(0, 4.125, 5, 4.125, -height);
        Beam(5.125, 0, 5.125, 4, 0);
        return (f, slab);
    }

    /// <summary>The area of the floor's plain body: its extrusion's profile.</summary>
    static double PlainArea(StepFile step)
    {
        var solid = Assert.Single(step.OfType("IFCEXTRUDEDAREASOLID"));
        var profile = step.Get(solid[0])!;
        var curve = step.Get(profile[2])!;
        Assert.Equal("IFCPOLYLINE", curve.Type);
        var pts = ((List<object?>)curve[0]!).Select(r => step.Get(r)!).Select(p => (List<object?>)p[0]!).Select(c => new Vec2(Convert.ToDouble(c[0]), Convert.ToDouble(c[1]))).ToList();
        if ((pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
        return Math.Abs(Polygon2.SignedArea(pts));
    }

    [Fact]
    public void The_plain_floor_body_covers_its_edge_beams_only_when_asked_and_nothing_else_changes()
    {
        var (f, slab) = EdgeBeamFloor();
        var before = f.Model.Get(slab)!.Attrs.ToJsonString();
        var plain = Export(f, new IfcExportOptions(FloorBody: true), out _);
        Assert.Equal(20, PlainArea(plain), 6);
        var covered = Export(f, new IfcExportOptions(FloorBody: true, FloorBodyEdgeBeams: true), out var result);
        // Out to the outer faces of the two beams on its level (each 250 mm wide, as long as its body), the beam a storey up left out.
        var onLevel = f.Model.OfClass(IfcClass.Beam).Where(b => b.Num("topOffset") != 0).ToList();
        Assert.Equal(2, onLevel.Count);
        var beams = onLevel.Sum(b => Math.Abs(Polygon2.SignedArea(Polygon2.ConvexHull(f.Session.Geometry(b.Id)!.Parts.SelectMany(p => p.Solid.Vertices).Select(v => v.Xy)))));
        Assert.True(beams >= 2 * 5 * 0.25 - 1e-9);
        Assert.Equal(20 + beams, PlainArea(covered), 6);
        Assert.Contains(result.Notes, n => n.Contains("edge beams"));
        // The depth, the beams, the parts and every quantity as they were; the model untouched.
        var depth = Slabs.Section(f.Model, f.Model.Get(slab)!).Sum(b => b.To - b.From);
        Assert.Equal(depth, Convert.ToDouble(Assert.Single(covered.OfType("IFCEXTRUDEDAREASOLID"))[3]), 6);
        Assert.Equal(plain.OfType("IFCBEAM").Count(), covered.OfType("IFCBEAM").Count());
        Assert.Equal(plain.OfType("IFCBUILDINGELEMENTPART").Count(), covered.OfType("IFCBUILDINGELEMENTPART").Count());
        foreach (var q in new[] { "IFCQUANTITYAREA", "IFCQUANTITYVOLUME", "IFCQUANTITYLENGTH" })
            Assert.Equal(plain.OfType(q).Select(x => $"{x[0]}={x[3]}").OrderBy(x => x), covered.OfType(q).Select(x => $"{x[0]}={x[3]}").OrderBy(x => x));
        Assert.Equal(before, f.Model.Get(slab)!.Attrs.ToJsonString());
        // Without the plain body, the option has nothing to grow.
        Assert.Empty(Export(f, new IfcExportOptions(FloorBodyEdgeBeams: true), out _).OfType("IFCEXTRUDEDAREASOLID"));
    }
}
