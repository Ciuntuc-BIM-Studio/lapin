using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Column tool's Base offset (a tester's report #185): structure.addColumn takes the `baseOffset` the Properties panel
/// keeps, in the same step; 0 or nothing places the column as before, with no `baseOffset` stored.
/// </summary>
public sealed class ColumnBaseOffsetTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule());
    static string Id(JsonNode? n) => (string)n!["id"]!;
    static (double Min, double Max) Z(Fixture f, string id)
    {
        var zs = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).Select(v => v.Z).ToList();
        return (zs.Min(), zs.Max());
    }

    static string Column(Fixture f, double x, JsonNode? baseOffset = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 };
        if (baseOffset != null) a["baseOffset"] = baseOffset;
        return Id(f.Run("structure.addColumn", a));
    }

    [Fact]
    public void A_column_placed_with_a_base_offset_keeps_it_as_Properties_sets_it_in_one_step()
    {
        var f = F();
        var placed = Column(f, 0, -0.15);
        Assert.Equal(-0.15, f.Model.Get(placed)!.Num("baseOffset"), 9);
        // One undo step takes the column away; redo brings it back with its offset.
        f.Session.Undo();
        Assert.Null(f.Model.Get(placed));
        f.Session.Redo();
        Assert.Equal(-0.15, f.Model.Get(placed)!.Num("baseOffset"), 9);
        // Base 0.15 under the level (±0.00 here), top the level's height above that, as drawn.
        var (min, max) = Z(f, placed);
        Assert.Equal(0, f.Model.Get(f.Storey)!.Num("elevation"), 9);
        Assert.Equal(-0.15, min, 6);
        Assert.Equal(-0.15 + Columns.Spec(f.Model, f.Model.Get(placed)!).Height, max, 6);
        // The same column as one placed at 0 and given the offset in Properties.
        var edited = Column(f, 2);
        f.Run("element.update", new JsonObject { ["id"] = edited, ["attrs"] = new JsonObject { ["baseOffset"] = -0.15 } });
        Assert.Equal(Z(f, edited).Min, min, 9);
        Assert.Equal(Z(f, edited).Max, max, 9);
        var (b1, b2) = (Columns.Built(f.Model, f.Model.Get(edited)!, null), Columns.Built(f.Model, f.Model.Get(placed)!, null));
        Assert.Equal(b1.Base, b2.Base, 9);
        Assert.Equal(b1.Height, b2.Height, 9);
    }

    [Fact]
    public void Nothing_or_0_places_the_column_as_before()
    {
        var f = F();
        var plain = Column(f, 0);
        var zero = Column(f, 2, 0);
        foreach (var id in new[] { plain, zero })
        {
            var c = f.Model.Get(id)!;
            Assert.False(c.Attrs.ContainsKey("baseOffset"));
            Assert.Equal(0, Z(f, id).Min, 6);
        }
        Assert.Equal(Z(f, plain), Z(f, zero));
        Assert.Equal(f.Model.Get(plain)!.Attrs.Select(kv => kv.Key).Where(k => k != "at").Order(), f.Model.Get(zero)!.Attrs.Select(kv => kv.Key).Where(k => k != "at").Order());
    }
}
