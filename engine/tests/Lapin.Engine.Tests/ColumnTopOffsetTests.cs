using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A column's top offset (in-app report #391): where its top stands from the top of its level (where the level above starts),
/// as a beam's top offset is measured; its base where its base offset puts it, so the column is as tall as the two leave it.
/// Left blank, the column keeps its height, as before.
/// </summary>
public class ColumnTopOffsetTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule());

    static (double Min, double Max) Z(Fixture f, string id)
    {
        var b = Measure.Bounds(f.Session.Geometry(id)!.Parts.Single().Solid)!.Value;
        return (Math.Round(b.Min.Z, 9), Math.Round(b.Max.Z, 9));
    }

    static string Column(Fixture f, JsonObject? more = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("structure.addColumn", a)!["id"]!;
    }

    double StoreyTop(Fixture f) { var s = f.Model.Get(f.Storey)!; return s.Num("elevation") + s.Num("height", 3); }

    [Fact]
    public void Unconnected_a_column_keeps_its_height_and_its_top_moves_with_its_base_on_the_storey_above_its_top_stays()
    {
        var f = F();
        var c = Column(f, new JsonObject { ["baseOffset"] = -0.5, ["top"] = null });
        Assert.Equal((-0.5, StoreyTop(f) - 0.5), Z(f, c));
        // A new column goes to the storey above (decision 4980): its top stays on the level whatever its base offset, as a wall's.
        var d = Column(f, new JsonObject { ["baseOffset"] = -0.5 });
        Assert.Equal((-0.5, StoreyTop(f)), Z(f, d));
    }

    [Fact]
    public void A_top_offset_puts_the_top_from_the_level_above_whatever_the_base_offset()
    {
        var f = F();
        var c = Column(f, new JsonObject { ["baseOffset"] = -0.5, ["topOffset"] = 0 });
        Assert.Equal((-0.5, StoreyTop(f)), Z(f, c));
        var d = Column(f, new JsonObject { ["topOffset"] = 0.4 });
        Assert.Equal((0, StoreyTop(f) + 0.4), Z(f, d));
        Assert.Equal(StoreyTop(f) + 0.4, Columns.Spec(f.Model, f.Model.Get(d)!).Height, 9);
    }

    [Fact]
    public void A_top_offset_wins_over_the_column_s_own_height_and_its_type_s()
    {
        var f = F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["height"] = 2 })!["id"]!;
        var c = Column(f, new JsonObject { ["typeId"] = type, ["height"] = 1.5, ["topOffset"] = -0.3 });
        Assert.Equal((0, StoreyTop(f) - 0.3), Z(f, c));
    }

    [Fact]
    public void Set_in_Properties_it_is_one_undo_step_and_blank_gives_the_height_back()
    {
        var f = F();
        var c = Column(f, new JsonObject { ["baseOffset"] = -0.5, ["top"] = null });
        f.Run("element.update", new JsonObject { ["id"] = c, ["attrs"] = new JsonObject { ["topOffset"] = -0.25 } });
        Assert.Equal((-0.5, StoreyTop(f) - 0.25), Z(f, c));
        f.Session.Undo();
        Assert.Equal((-0.5, StoreyTop(f) - 0.5), Z(f, c));
        f.Session.Redo();
        f.Run("element.update", new JsonObject { ["id"] = c, ["attrs"] = new JsonObject { ["topOffset"] = null } });
        Assert.Equal((-0.5, StoreyTop(f) - 0.5), Z(f, c));
    }

    [Fact]
    public void A_top_at_or_under_the_base_is_refused_when_placed_and_said_when_it_comes_to_that()
    {
        var f = F();
        Assert.Throws<CommandException>(() => Column(f, new JsonObject { ["topOffset"] = -StoreyTop(f) }));
        var c = Column(f, new JsonObject { ["topOffset"] = 0 });
        f.Run("element.update", new JsonObject { ["id"] = c, ["attrs"] = new JsonObject { ["baseOffset"] = StoreyTop(f) + 1 } });
        var g = f.Session.Geometry(c)!;
        Assert.Contains(g.Diagnostics ?? [], d => d.Contains("top offset", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Properties_list_the_column_s_top_offset_beside_its_base_offset()
    {
        var f = F();
        var fields = f.Session.Catalog.Class(IfcClass.Column)!.Fields.Select(x => x.Key).ToList();
        Assert.Contains("topOffset", fields);
        // Its Top (decision 4980) between them.
        Assert.Equal(fields.IndexOf("baseOffset") + 2, fields.IndexOf("topOffset"));
    }
}
