using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decision 1019: a concrete column type's capital (flared or stepped) and drop panel. Parts of the column keyed capital and
/// dropPanel, the shaft stopping under them, the column's top where it was; measured (Lapin_ColumnHeadQuantities, the gross
/// volume worked out from the sizes); one IfcColumn in IFC, its body the three parts, the sizes coming back from its type's intent.
/// </summary>
public class ColumnHeadTests
{
    static Fixture Make() => new(new ArchitectureModule(), new StructureModule(), new Lapin.Drafting.DraftingModule());

    static (Fixture F, string Type, string Column) Column(JsonObject section, JsonObject? capital, JsonObject? drop, double height = 3)
    {
        var f = Make();
        var args = new JsonObject { ["name"] = "C head", ["section"] = section, ["height"] = height };
        if (capital != null) args[ColumnHeads.CapitalKey] = capital;
        if (drop != null) args[ColumnHeads.DropKey] = drop;
        var type = (string)f.Run("structure.createColumnType", args)!["id"]!;
        var column = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 2, ["y"] = 2 })!["id"]!;
        return (f, type, column);
    }

    static JsonObject Square(double s) => new() { ["kind"] = "rectangle", ["width"] = s, ["depth"] = s };
    static JsonObject Round(double d) => new() { ["kind"] = "circle", ["width"] = d, ["depth"] = d };

    static double Vol(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));
    static double Q(Fixture f, string id, string set, string name, string? part = null) =>
        f.Session.Quantities(id).Single(s => s.Name == set && s.Part == part).Quantities.Single(q => q.Name == name).Value;

    [Fact]
    public void A_square_column_with_a_flared_capital_and_a_drop_panel_keeps_its_top_and_is_measured_part_by_part()
    {
        var (f, _, column) = Column(Square(0.4), new JsonObject { ["shape"] = "flared", ["length"] = 1.2, ["width"] = 1.2, ["height"] = 0.5 }, new JsonObject { ["length"] = 2.4, ["width"] = 2.4, ["thickness"] = 0.2 });
        var z0 = f.Model.Get(f.Storey)!.Num("elevation");
        var g = f.Session.Geometry(column)!;
        Assert.Equal(["body", "capital", "dropPanel"], g.Parts.Select(p => p.Key ?? "").ToList());
        // The shaft stops 0.7 m under the top; the top stays 3 m up.
        Assert.Equal(z0 + 2.3, Measure.Bounds(g.Parts[0].Solid)!.Value.Max.Z, 6);
        Assert.Equal(z0 + 3, f.Bounds(column).Max.Z, 6);
        Assert.Equal(2.4, f.Bounds(column).Max.X - f.Bounds(column).Min.X, 6);
        // Volumes: the shaft, the capital's frustum h/3 (A1 + A2 + √(A1 A2)), the drop panel.
        Assert.Equal(0.16 * 2.3, Vol(f, column, "body"), 6);
        var frustum = 0.5 / 3 * (0.16 + 1.44 + 0.48);
        Assert.Equal(frustum, Vol(f, column, "capital"), 6);
        Assert.Equal(2.4 * 2.4 * 0.2, Vol(f, column, "dropPanel"), 6);
        var all = 0.16 * 2.3 + frustum + 1.152;
        Assert.Equal(all, Q(f, column, "Qto_ColumnBaseQuantities", "NetVolume"), 6);
        Assert.Equal(all, Q(f, column, "Qto_ColumnBaseQuantities", "GrossVolume"), 6);
        Assert.Equal(3, Q(f, column, "Qto_ColumnBaseQuantities", "Length"), 9);
        Assert.Equal(frustum, Q(f, column, "Lapin_ColumnHeadQuantities", "NetVolume", "capital"), 6);
        Assert.Equal(0.2, Q(f, column, "Lapin_ColumnHeadQuantities", "Height", "dropPanel"), 9);
        // In plan: the cut section, and the head's outlines overhead.
        Assert.Equal(2, g.Plan!.Count(p => p.Kind == "overhead"));
    }

    [Fact]
    public void A_round_column_flares_to_a_circle_its_shaft_meeting_the_capital_edge_to_edge()
    {
        var (f, _, column) = Column(Round(0.5), new JsonObject { ["length"] = 1.5, ["height"] = 0.6 }, null);
        var (R, r, h) = (0.75, 0.25, 0.6);
        var cone = Math.PI * h / 3 * (R * R + R * r + r * r);
        Assert.InRange(Vol(f, column, "capital") / cone, 0.995, 1.0);
        Assert.Equal(cone, ColumnHeads.Volume(Section.Circle(0.5), ColumnHeads.Of(f.Model, f.Model.Get(column)!)!), 9);
        // The shaft's ring has the capital's corners: both meet on one ring.
        var shaft = f.Session.Geometry(column)!.Parts.Single(p => p.Key == "body").Solid;
        var capital = f.Session.Geometry(column)!.Parts.Single(p => p.Key == "capital").Solid;
        var top = Measure.Bounds(shaft)!.Value.Max.Z;
        var shaftTop = shaft.Vertices.Where(v => Math.Abs(v.Z - top) < 1e-9).Select(v => (Math.Round(v.X, 6), Math.Round(v.Y, 6))).ToHashSet();
        var capBottom = capital.Vertices.Where(v => Math.Abs(v.Z - top) < 1e-9).Select(v => (Math.Round(v.X, 6), Math.Round(v.Y, 6))).ToHashSet();
        Assert.True(shaftTop.SetEquals(capBottom));
    }

    [Fact]
    public void A_stepped_capital_is_a_block_and_heads_are_checked()
    {
        var (f, type, column) = Column(Square(0.4), new JsonObject { ["shape"] = "stepped", ["length"] = 0.8, ["width"] = 0.8, ["height"] = 0.3 }, null);
        Assert.Equal(0.8 * 0.8 * 0.3, Vol(f, column, "capital"), 6);
        // Smaller than the shaft, or a drop panel smaller than the capital: refused.
        Assert.Throws<CommandException>(() => f.Run("structure.updateType", new JsonObject { ["id"] = type, [ColumnHeads.CapitalKey] = new JsonObject { ["length"] = 0.3, ["height"] = 0.3 } }));
        Assert.Throws<CommandException>(() => f.Run("structure.updateType", new JsonObject { ["id"] = type, [ColumnHeads.DropKey] = new JsonObject { ["length"] = 0.6, ["thickness"] = 0.2 } }));
        // A steel profile takes none.
        Assert.Throws<CommandException>(() => f.Run("structure.createColumnType", new JsonObject { ["section"] = "HEA 200", [ColumnHeads.DropKey] = new JsonObject { ["length"] = 1.0, ["thickness"] = 0.2 } }));
        // Taken away (null): the column is its shaft again, whole.
        f.Run("structure.updateType", new JsonObject { ["id"] = type, [ColumnHeads.CapitalKey] = null });
        Assert.Equal(["body"], f.Session.Geometry(column)!.Parts.Select(p => p.Key ?? "").ToList());
        Assert.Equal(0.16 * 3, Vol(f, column, "body"), 6);
    }

    [Fact]
    public void IFC_writes_one_IfcColumn_whose_body_is_its_parts_and_reads_its_head_back()
    {
        var (f, type, column) = Column(Square(0.45), new JsonObject { ["shape"] = "flared", ["length"] = 1.0, ["width"] = 1.2, ["height"] = 0.4 }, new JsonObject { ["length"] = 2.0, ["width"] = 2.2, ["thickness"] = 0.25 });
        var dir = Directory.CreateTempSubdirectory("lapin-column-heads").FullName;
        try
        {
            var path = Path.Combine(dir, "heads.ifc");
            IfcExport.Write(f.Session, path);
            var text = File.ReadAllText(path);
            Assert.Single(text.Split('\n'), l => l.Contains("=IFCCOLUMN('"));
            Assert.DoesNotContain("IFCBUILDINGELEMENTPART(", text);
            Assert.Contains("'Lapin_ColumnHeadQuantities'", text);

            var back = Make();
            IfcImport.Run(back.Session, path, null, out _);
            var c = back.Model.Get(column)!;
            Assert.False(StoredBodies.Has(c));
            var head = ColumnHeads.Of(back.Model, c)!;
            Assert.Equal(new ColumnCapital("flared", 1.0, 1.2, 0.4), head.Capital);
            Assert.Equal(new DropPanel(2.0, 2.2, 0.25), head.Drop);
            Assert.Equal(Vol(f, column, "capital"), Vol(back, column, "capital"), 6);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_column_types_preview_draws_the_head()
    {
        var f = Make();
        var o = (JsonObject)f.Session.Query("types.preview", new JsonObject
        {
            ["class"] = IfcClass.ColumnType,
            ["type"] = new JsonObject { ["section"] = Square(0.4), [ColumnHeads.CapitalKey] = new JsonObject { ["length"] = 1.0, ["height"] = 0.4 }, [ColumnHeads.DropKey] = new JsonObject { ["length"] = 2.0, ["thickness"] = 0.2 } },
            ["sample"] = new JsonObject(),
            ["views"] = new JsonArray("plan", "section", "3d"),
        })!;
        Assert.Null(o["problem"]);
        var keys = ((JsonArray)o["partKeys"]!).Select(k => (string)k!).ToList();
        Assert.Contains("capital", keys);
        Assert.Contains("dropPanel", keys);
    }
}
