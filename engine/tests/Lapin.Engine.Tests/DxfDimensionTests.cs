using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Import;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Linear dimensions as DXF DIMENSION entities (forum topic 361, decision 1522): a chain of three segments becomes three rotated
/// DIMENSIONs, each with its measured points, its line, its value as the text and an anonymous block holding exactly what the
/// view draws for it (its piece of the line, its extension lines and ticks, its value); nothing of it left loose. A sheet does the
/// same in paper millimetres. The classic DXF keeps the lines and texts.
/// </summary>
public sealed class DxfDimensionTests
{
    static (Fixture F, string Plan) Chain()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = "plan:" + f.Storey;
        f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = plan, ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(2, 0), new JsonArray(5, 0), new JsonArray(6, 0)),
            ["at"] = new JsonArray(0, 1), ["dir"] = new JsonArray(1, 0),
        });
        return (f, plan);
    }

    static DxfDocument Read(Fixture f, string plan, string? profile) => DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", profile));

    [Fact]
    public void A_chain_becomes_one_DIMENSION_per_segment_with_its_block()
    {
        var (f, plan) = Chain();
        var doc = Read(f, plan, "coordination");
        var dims = doc.Entities.OfType<DxfDimension>().OrderBy(d => d.P13.X).ToList();
        Assert.Equal(3, dims.Count);
        Assert.All(dims, d => Assert.Equal("Dimensions", d.Layer));
        double[] xs = [0, 2000, 5000, 6000];
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(xs[i], dims[i].P13.X, 3);
            Assert.Equal(xs[i + 1], dims[i].P14.X, 3);
            Assert.Equal(1000, dims[i].DefPoint.Y, 3);
            Assert.Equal(0, dims[i].RotationDeg, 6);
            var block = doc.Blocks[dims[i].Block!];
            Assert.Contains(block.Entities, e => e is DxfLine);
            Assert.Contains(block.Entities.OfType<DxfText>(), t => t.Value == dims[i].Text);
        }
        Assert.Equal(["2000", "3000", "1000"], dims.Select(d => d.Text!));
        // Nothing of the dimension drawn loose in model space.
        Assert.DoesNotContain(doc.Entities, e => e is DxfLine or DxfText && e.Layer is "Dimensions");
        // The blocks together draw the whole dimension line, 0 to 6 m along y = 1 m.
        var along = dims.SelectMany(d => doc.Blocks[d.Block!].Entities.OfType<DxfLine>()).Where(l => Math.Abs(l.A.Y - 1000) < 1e-6 && Math.Abs(l.B.Y - 1000) < 1e-6).ToList();
        Assert.Equal(0, along.Min(l => Math.Min(l.A.X, l.B.X)), 3);
        Assert.Equal(6000, along.Max(l => Math.Max(l.A.X, l.B.X)), 3);
    }

    [Fact]
    public void Classic_and_a_profile_without_native_dimensions_keep_lines_and_texts()
    {
        var (f, plan) = Chain();
        foreach (var doc in new[] { Read(f, plan, null), Read(f, plan, "fabrication") })
            Assert.DoesNotContain(doc.Entities, e => e is DxfDimension);
        Assert.Contains(Read(f, plan, null).Entities, e => e is DxfLine && e.Layer == "DIMENSION");
    }

    [Fact]
    public void A_sheet_writes_them_in_paper_millimetres()
    {
        var (f, plan) = Chain();
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plan", ["paper"] = "A3" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan, ["x"] = 150, ["y"] = 120 });
        var doc = DxfReader.Read(Sheets.Dxf(f.Session.Reader, f.Model.Get(sheet)!, profile: "clean-plot"));
        var dims = doc.Entities.OfType<DxfDimension>().OrderBy(d => d.P13.X).ToList();
        Assert.Equal(3, dims.Count);
        // At 1:100, 2 m is 20 paper mm.
        Assert.Equal(20, dims[0].P14.X - dims[0].P13.X, 3);
    }
}
