using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Walls and floors of no type (forum chat, Akani 18.12.2026, reminded 26.12): drawn so or made so, an element has no type and a
/// layer set of its own, whose thickness and material are edited on it alone, in one undo step; it joins, saves, opens and goes
/// to IFC as a typed one does (its own IfcMaterialLayerSetUsage, no IfcRelDefinesByType); a type given to it, or made from it,
/// makes it a typed one again.
/// </summary>
public class NoTypeTests
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static JsonArray J(double x, double y) => new(x, y);

    static string UntypedWall(Fixture f, double x1, double y1, double x2, double y2, double? thickness = null, string? material = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["noType"] = true };
        if (thickness != null) a["thickness"] = thickness;
        if (material != null) a["material"] = material;
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static string UntypedFloor(Fixture f, double? thickness = null, string? material = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(0, 0), J(4, 0), J(4, 3), J(0, 3)), ["noType"] = true };
        if (thickness != null) a["thickness"] = thickness;
        if (material != null) a["material"] = material;
        return (string)f.Run("architecture.addSlab", a)!["id"]!;
    }

    static IReadOnlyList<MaterialLayer> Own(Fixture f, string id) => LayerSets.UsedLayersOf(f.Model, id);
    static string MaterialName(Fixture f, string id) => f.Model.Get(Own(f, id).Single(l => l.Core).Material)!.Name;

    [Fact]
    public void A_wall_drawn_of_no_type_has_one_layer_of_its_own_and_its_thickness_and_material_change_on_it_alone()
    {
        var f = new Fixture(new ArchitectureModule());
        var types = f.Model.OfClass(IfcClass.WallType).Count();
        var a = UntypedWall(f, 0, 0, 5, 0, 0.3, "Concrete");
        var b = UntypedWall(f, 0, 4, 5, 4, 0.3, "Concrete");
        Assert.Null(Walls.TypeOf(f.Model, a));
        Assert.Equal(NoType.WallName, f.Model.Get(a)!.Name);
        // No type is made for it.
        Assert.Equal(types, f.Model.OfClass(IfcClass.WallType).Count());
        Assert.Equal(0.3, Own(f, a).Single().Thickness, 9);
        Assert.Equal("Concrete", MaterialName(f, a));
        var box = f.Bounds(a);
        Assert.Equal(0.3, box.Max.Y - box.Min.Y, 6);

        // Its thickness typed in Properties (setWallThickness, as for any wall) and its material: on it alone, one step each.
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = Ids(a), ["thickness"] = 0.18 });
        Assert.Equal(0.18, f.Bounds(a).Max.Y - f.Bounds(a).Min.Y, 6);
        Assert.Equal(0.3, Own(f, b).Single().Thickness, 9);
        Assert.Null(Walls.TypeOf(f.Model, a));
        Assert.Equal(types, f.Model.OfClass(IfcClass.WallType).Count());
        f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(a), ["material"] = "Timber" });
        Assert.Equal("Timber", MaterialName(f, a));
        Assert.Equal("Concrete", MaterialName(f, b));
        f.Session.Undo();
        Assert.Equal("Concrete", MaterialName(f, a));
        Assert.Equal(0.18, Own(f, a).Single().Thickness, 9);
        f.Session.Undo();
        Assert.Equal(0.3, Own(f, a).Single().Thickness, 9);
        Assert.Equal(0.3, f.Bounds(a).Max.Y - f.Bounds(a).Min.Y, 6);
    }

    [Fact]
    public void A_copy_shares_nothing_its_original_changes()
    {
        var f = new Fixture(new ArchitectureModule());
        var a = UntypedWall(f, 0, 0, 5, 0, 0.3);
        var before = f.Model.OfClass(IfcClass.Wall).Select(w => w.Id).ToHashSet();
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(a), ["op"] = "copy", ["by"] = new JsonArray(0.0, 3.0) });
        var copy = f.Model.OfClass(IfcClass.Wall).Single(w => !before.Contains(w.Id)).Id;
        Assert.Equal(0.3, Own(f, copy).Single().Thickness, 9);
        // Whichever is changed first, the other keeps its thickness.
        f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(a), ["thickness"] = 0.2 });
        Assert.Equal(0.3, Own(f, copy).Single().Thickness, 9);
        f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(copy), ["thickness"] = 0.4 });
        Assert.Equal(0.2, Own(f, a).Single().Thickness, 9);
        Assert.Equal(0.4, Own(f, copy).Single().Thickness, 9);
    }

    [Fact]
    public void A_typed_wall_made_of_no_type_keeps_its_build_up_and_a_type_given_back_makes_it_typed_again()
    {
        var f = new Fixture(new ArchitectureModule());
        var partition = f.Type("Partition wall 130mm", ("Plaster", 0.015, false), ("Brick", 0.1, true), ("Plaster", 0.015, false));
        var w = f.Wall(0, 0, 4, 0, partition);
        var other = f.Wall(0, 3, 4, 3, partition);
        var gid = f.Model.Get(w)!.Id;
        f.Run("architecture.setNoType", new JsonObject { ["ids"] = Ids(w) });
        Assert.Null(Walls.TypeOf(f.Model, w));
        Assert.Equal(NoType.WallName, f.Model.Get(w)!.Name);
        Assert.Equal([0.015, 0.1, 0.015], Own(f, w).Select(l => Math.Round(l.Thickness, 6)));
        Assert.Equal(0.13, f.Bounds(w).Max.Y - f.Bounds(w).Min.Y, 6);
        // Its own core resized: the type and its other wall untouched.
        f.Run("architecture.setWallThickness", new JsonObject { ["ids"] = Ids(w), ["thickness"] = 0.2 });
        Assert.Equal([0.015, 0.17, 0.015], Own(f, w).Select(l => Math.Round(l.Thickness, 6)));
        Assert.Equal(0.13, LayerSets.LayersOf(f.Model, partition).Sum(l => l.Thickness), 9);
        Assert.Equal(partition, Walls.TypeOf(f.Model, other)!.Id);
        // A type's walls cannot be given layers of their own while typed.
        Assert.Throws<CommandException>(() => f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(other), ["thickness"] = 0.2 }));

        // A type picked again: typed, its name back, its own set gone, the same id.
        var own = LayerSets.UsedSetOf(f.Model, w)!.Id;
        f.Run("architecture.setWallType", new JsonObject { ["ids"] = Ids(w), ["typeId"] = partition });
        Assert.Equal(partition, Walls.TypeOf(f.Model, w)!.Id);
        Assert.Equal("Partition wall 130mm", f.Model.Get(w)!.Name);
        Assert.Null(f.Model.Get(own));
        Assert.Equal(0.13, f.Bounds(w).Max.Y - f.Bounds(w).Min.Y, 6);
        Assert.Equal(gid, f.Model.Get(w)!.Id);
        f.Session.Undo();
        Assert.Null(Walls.TypeOf(f.Model, w));
        Assert.NotNull(f.Model.Get(own));
    }

    [Fact]
    public void A_type_is_made_from_an_untyped_wall_and_floor()
    {
        var f = new Fixture(new ArchitectureModule());
        var w = UntypedWall(f, 0, 0, 4, 0, 0.3, "Concrete");
        var made = (string)f.Run("architecture.makeTypeFrom", new JsonObject { ["id"] = w })!["id"]!;
        Assert.Equal(made, Walls.TypeOf(f.Model, w)!.Id);
        Assert.Equal(0.3, LayerSets.LayersOf(f.Model, made).Single().Thickness, 9);
        Assert.Equal(f.Model.Get(made)!.Name, f.Model.Get(w)!.Name);
        Assert.Throws<CommandException>(() => f.Run("architecture.makeTypeFrom", new JsonObject { ["id"] = w }));

        var s = UntypedFloor(f, 0.25);
        var floorType = (string)f.Run("architecture.makeTypeFrom", new JsonObject { ["id"] = s, ["name"] = "My slab" })!["id"]!;
        Assert.Equal(floorType, f.Model.RelatingOf(s, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal("My slab", f.Model.Get(floorType)!.Name);
        Assert.Equal(0.25, LayerSets.LayersOf(f.Model, floorType).Single().Thickness, 9);
    }

    [Fact]
    public void An_untyped_wall_joins_a_typed_one_by_its_own_thickness()
    {
        var f = new Fixture(new ArchitectureModule());
        var t = f.Type("Brick 200", ("Brick", 0.2, true));
        var a = f.Wall(0, 0, 4, 0, t);
        var b = UntypedWall(f, 4, 0, 4, 4, 0.3);
        // The corner: the typed wall carried on to the untyped one's outer face, the untyped one to the typed one's.
        Assert.Equal(4.15, f.Bounds(a).Max.X, 3);
        Assert.Equal(-0.1, f.Bounds(b).Min.Y, 3);
        f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(b), ["thickness"] = 0.4 });
        Assert.Equal(4.2, f.Bounds(a).Max.X, 3);
    }

    [Fact]
    public void A_floor_of_no_type_is_drawn_made_and_edited_on_its_own()
    {
        var f = new Fixture(new ArchitectureModule());
        var s = UntypedFloor(f, 0.25, "Timber");
        Assert.Null(f.Model.RelatingOf(s, IfcClass.RelDefinesByType));
        Assert.Empty(f.Model.OfClass(IfcClass.SlabType));
        Assert.Equal(NoType.FloorName, f.Model.Get(s)!.Name);
        var box = f.Bounds(s);
        Assert.Equal(0.25, box.Max.Z - box.Min.Z, 6);
        Assert.Equal(0, box.Max.Z, 6);
        f.Run("architecture.setOwnLayers", new JsonObject { ["ids"] = Ids(s), ["thickness"] = 0.3 });
        Assert.Equal(0.3, f.Bounds(s).Max.Z - f.Bounds(s).Min.Z, 6);
        Assert.Equal(0, f.Bounds(s).Max.Z, 6);

        // A typed floor made of no type keeps its three layers; the default type back gives it its name.
        var typed = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(5, 0), J(9, 0), J(9, 3), J(5, 3)) })!["id"]!;
        var type = f.Model.RelatingOf(typed, IfcClass.RelDefinesByType)!;
        f.Run("architecture.setNoType", new JsonObject { ["ids"] = Ids(typed), ["thickness"] = 0.3 });
        Assert.Null(f.Model.RelatingOf(typed, IfcClass.RelDefinesByType));
        Assert.Equal(3, Own(f, typed).Count);
        Assert.Equal(0.3, Own(f, typed).Sum(l => l.Thickness), 9);
        Assert.Equal(0.22, LayerSets.LayersOf(f.Model, type.Id).Sum(l => l.Thickness), 9);
        f.Run("architecture.setSlabType", new JsonObject { ["ids"] = Ids(s), ["typeId"] = type.Id });
        Assert.Equal(type.Name, f.Model.Get(s)!.Name);
        Assert.Equal(0.22, f.Bounds(s).Max.Z - f.Bounds(s).Min.Z, 6);
    }

    [Fact]
    public void Untyped_walls_and_floors_save_open_and_go_to_IFC_with_their_own_layers_and_no_type()
    {
        var f = new Fixture(new ArchitectureModule());
        var w = UntypedWall(f, 0, 0, 5, 0, 0.3, "Concrete");
        var s = UntypedFloor(f, 0.25, "Timber");

        using (var ms = new MemoryStream())
        {
            ProjectPackage.Write(f.Session, ms);
            var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
            var back = new Fixture(new ArchitectureModule());
            back.Session.Load(content.Entities, content.Relations, null, content.Classes);
            Assert.Null(Walls.TypeOf(back.Model, w));
            Assert.Equal(0.3, LayerSets.UsedLayersOf(back.Model, w).Single().Thickness, 9);
            Assert.Equal(0.3, back.Bounds(w).Max.Y - back.Bounds(w).Min.Y, 6);
            Assert.Equal(0.25, LayerSets.UsedLayersOf(back.Model, s).Single().Thickness, 9);
            // And edited after opening, on its own.
            back.Run("architecture.setWallThickness", new JsonObject { ["ids"] = Ids(w), ["thickness"] = 0.2 });
            Assert.Equal(0.2, back.Bounds(w).Max.Y - back.Bounds(w).Min.Y, 6);
        }

        using var ifc = new MemoryStream();
        IfcExport.Write(f.Session, ifc, "notype.ifc", new IfcExportOptions());
        var text = Encoding.UTF8.GetString(ifc.ToArray());
        var lines = text.Split('\n');
        Assert.DoesNotContain(lines, l => l.Contains("=IFCWALLTYPE(") || l.Contains("=IFCSLABTYPE("));
        Assert.DoesNotContain(lines, l => l.Contains("=IFCRELDEFINESBYTYPE("));
        Assert.Equal(2, lines.Count(l => l.Contains("=IFCMATERIALLAYERSETUSAGE(")));
        Assert.Contains(lines, l => l.Contains("=IFCMATERIALLAYER(") && l.Contains("0.3"));
        Assert.Contains(lines, l => l.Contains("=IFCMATERIALLAYER(") && l.Contains("0.25"));
    }
}
