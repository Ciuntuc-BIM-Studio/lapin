using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A column's top level (in-app report #391, decision 4980), as a wall's: the storey above (the default), a storey of the project,
/// or unconnected (its own height); its top offset from that level. One undo step; a top at or under its base refused, naming it;
/// older columns kept where they stood.
/// </summary>
public class ColumnTopLevelTests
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

    /// <summary>The ground storey 3 m high, and storeys at 3 and 6 m.</summary>
    static (string L1, string L2) Storeys(Fixture f)
    {
        f.Run("storey.update", new JsonObject { ["id"] = f.Storey, ["elevation"] = 0, ["height"] = 3 });
        var ids = f.Run("storey.createMany", new JsonObject { ["elevation"] = 3, ["heights"] = new JsonArray(3, 3) })!["ids"]!.AsArray();
        return ((string)ids[0]!, (string)ids[1]!);
    }

    static void Update(Fixture f, string id, JsonObject attrs) => f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = attrs });

    [Fact]
    public void A_new_column_goes_to_the_storey_above_as_before_and_says_so()
    {
        var f = F();
        Storeys(f);
        var c = Column(f);
        Assert.Equal(ColumnTop.Above, f.Model.Get(c)!.Str(ColumnTop.Key));
        Assert.Equal((0, 3), Z(f, c));
    }

    [Fact]
    public void A_column_given_a_height_or_of_a_type_with_one_stands_unconnected()
    {
        var f = F();
        Storeys(f);
        var c = Column(f, new JsonObject { ["height"] = 2.5 });
        Assert.Null(ColumnTop.Of(f.Model.Get(c)!));
        Assert.Equal((0, 2.5), Z(f, c));
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 }, ["height"] = 2 })!["id"]!;
        var d = Column(f, new JsonObject { ["typeId"] = type });
        Assert.Null(ColumnTop.Of(f.Model.Get(d)!));
        Assert.Equal((0, 2), Z(f, d));
    }

    [Fact]
    public void A_top_on_a_storey_named_stands_at_its_level_plus_the_offset_whatever_the_base()
    {
        var f = F();
        var (_, l2) = Storeys(f);
        var c = Column(f, new JsonObject { ["top"] = l2, ["topOffset"] = -0.25, ["baseOffset"] = -0.5 });
        Assert.Equal((-0.5, 5.75), Z(f, c));
    }

    [Fact]
    public void Set_in_Properties_it_is_one_undo_step_and_unconnected_keeps_the_height_it_had()
    {
        var f = F();
        var (_, l2) = Storeys(f);
        var c = Column(f);
        Update(f, c, new JsonObject { ["top"] = l2 });
        Assert.Equal((0, 6), Z(f, c));
        f.Session.Undo();
        Assert.Equal((0, 3), Z(f, c));
        f.Session.Redo();
        Update(f, c, new JsonObject { ["topOffset"] = -0.3 });
        Assert.Equal((0, 5.7), Z(f, c));
        // Unconnected: its top and offset go, and it keeps the height it had, as its own.
        Update(f, c, new JsonObject { ["top"] = null });
        var col = f.Model.Get(c)!;
        Assert.Null(ColumnTop.Of(col));
        Assert.Null(col.Attrs[ColumnTop.OffsetKey]);
        Assert.Equal(5.7, col.Num("height"), 9);
        Assert.Equal((0, 5.7), Z(f, c));
    }

    [Fact]
    public void A_height_typed_on_a_connected_column_lets_its_top_go_at_that_height()
    {
        var f = F();
        Storeys(f);
        var c = Column(f);
        Update(f, c, new JsonObject { ["height"] = 2.2 });
        Assert.Null(ColumnTop.Of(f.Model.Get(c)!));
        Assert.Equal((0, 2.2), Z(f, c));
    }

    [Fact]
    public void A_top_at_or_under_the_base_is_refused_naming_the_column()
    {
        var f = F();
        var (l1, _) = Storeys(f);
        var e = Assert.Throws<CommandException>(() => Column(f, new JsonObject { ["top"] = f.Storey }));
        Assert.Contains("under its base", e.Message);
        var c = Column(f);
        var name = f.Model.Get(c)!.Name;
        var x = Assert.Throws<CommandException>(() => Update(f, c, new JsonObject { ["top"] = l1, ["topOffset"] = -3 }));
        Assert.Contains(name, x.Message);
        Assert.Equal((0, 3), Z(f, c));
        Assert.Throws<CommandException>(() => Update(f, c, new JsonObject { ["top"] = "nowhere" }));
    }

    [Fact]
    public void Its_top_storey_deleted_the_column_keeps_its_height()
    {
        var f = F();
        var (_, l2) = Storeys(f);
        var c = Column(f, new JsonObject { ["top"] = l2 });
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(l2) });
        var col = f.Model.Get(c)!;
        Assert.Null(ColumnTop.Of(col));
        Assert.Equal(6, col.Num("height"), 9);
        Assert.Equal((0, 6), Z(f, c));
    }

    [Fact]
    public void Properties_show_the_top_level_before_the_top_offset_and_the_own_height_only_unconnected()
    {
        var f = F();
        var fields = f.Session.Catalog.Class(IfcClass.Column)!.Fields;
        var keys = fields.Select(x => x.Key).ToList();
        Assert.Equal(keys.IndexOf(ColumnTop.Key) + 1, keys.IndexOf(ColumnTop.OffsetKey));
        Assert.Equal("storeyTop", fields.Single(x => x.Key == ColumnTop.Key).Kind);
        var own = fields.Single(x => x.Key == "height");
        Assert.True(own.Shown(k => null));
        Assert.False(own.Shown(k => k == ColumnTop.Key ? "above" : null));
    }

    [Fact]
    public void An_older_column_on_its_storey_s_height_reads_as_on_the_storey_above_and_stands_where_it_stood()
    {
        var up = new ColumnTopUpgrade();
        var plain = new Entity("c1", IfcClass.Column, "C", new JsonObject { ["at"] = new JsonArray(0, 0) });
        var lowered = new Entity("c2", IfcClass.Column, "C", new JsonObject { ["at"] = new JsonArray(0, 0), ["baseOffset"] = -0.5 });
        var own = new Entity("c3", IfcClass.Column, "C", new JsonObject { ["at"] = new JsonArray(0, 0), ["height"] = 2 });
        var typed = new Entity("c4", IfcClass.Column, "C", new JsonObject { ["at"] = new JsonArray(0, 0) });
        var tall = new Entity("t", IfcClass.ColumnType, "T", new JsonObject { ["height"] = 2.4 });
        var rel = new Relation("r", IfcClass.RelDefinesByType, "t", ["c4"]);
        var (after, _) = up.Upgrade([plain, lowered, own, typed, tall], [rel]);
        Assert.Equal(ColumnTop.Above, after[0].Str(ColumnTop.Key));
        Assert.Null(after[1].Attrs[ColumnTop.Key]);
        Assert.Null(after[2].Attrs[ColumnTop.Key]);
        Assert.Null(after[3].Attrs[ColumnTop.Key]);
        // Its height is the same either way: its storey's.
        var f = F();
        Storeys(f);
        var c = Column(f, new JsonObject { ["top"] = null });
        Assert.Equal((0, 3), Z(f, c));
        Assert.Null(ColumnTop.Of(f.Model.Get(c)!));
    }

    [Fact]
    public void Copied_to_storeys_a_top_named_goes_as_many_storeys_up()
    {
        var f = F();
        var (l1, l2) = Storeys(f);
        var c = Column(f, new JsonObject { ["top"] = l1 });
        f.Run("element.copyToStoreys", new JsonObject { ["ids"] = new JsonArray(c), ["storeyIds"] = new JsonArray(l1) });
        var copy = f.Model.OfClass(IfcClass.Column).Single(x => x.Id != c);
        Assert.Equal(l2, copy.Str(ColumnTop.Key));
        Assert.Equal((3, 6), Z(f, copy.Id));
    }
}
