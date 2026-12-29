using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A door or a window filling a wall opening that keeps its own hole (decision 4460, the Trei Ierarhi finding 10's door in a
/// portal): <c>architecture.openingToFill {keepHole: true}</c> leaves the hole's size, head and finish as they are, stands the
/// door or window at its type's size centred on it at its sill, relates it as the opening's filling (IfcRelFillsElement), and
/// refuses one that does not lie inside the hole. Without <c>keepHole</c> nothing changes.
/// </summary>
public sealed class OpeningFillKeepHoleTests
{
    static Fixture F() => new(new ArchitectureModule());

    static string Opening(Fixture f, string wall, double along, double width, double height, double sill = 0, string? shape = null) =>
        (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = along, ["width"] = width, ["height"] = height, ["sill"] = sill, ["shape"] = shape })!["id"]!;

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>The body the opening takes out of its wall (the one IFC writes as the IfcOpeningElement's).</summary>
    static double Hole(Fixture f, string opening)
    {
        var wall = Openings.WallOf(f.Model, opening)!;
        return Measure.Volume(Openings.CutterIn(f.Model, wall, Openings.Place(f.Model, f.Model.Get(opening)!))!);
    }

    static string Fill(Fixture f, string opening, string kind = "door", bool keepHole = true) =>
        (string)f.Run("architecture.openingToFill", new JsonObject { ["id"] = opening, ["kind"] = kind, ["keepHole"] = keepHole })!["id"]!;

    [Fact]
    public void A_door_fills_a_rectangular_hole_larger_than_itself_and_the_hole_stays_as_it_is()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.6, 2.8);
        f.Run("architecture.updateWallOpening", new JsonObject { ["id"] = id, ["reveal"] = "plaster" });
        var (wallBefore, holeBefore) = (Volume(f, wall), Hole(f, id));

        var door = Fill(f, id);
        var p = Openings.Place(f.Model, f.Model.Get(id)!);
        var spec = Openings.SpecOf(f.Model, door)!;
        // The hole: its own size, at its place; the door: its type's, centred on it at its sill.
        Assert.Equal((1.6, 2.8, 3.0, 0.0), (p.Width, p.Height, p.Along, p.Sill));
        Assert.True(spec.Width < 1.6 && spec.Height < 2.8);
        Assert.Equal(0, p.FillSill, 9);
        Assert.Equal(id, Openings.OpeningOf(f.Model, door)!.Id);
        Assert.Equal(IfcClass.Door, f.Model.Get(door)!.Class);
        // The wall is cut as it was, its hole's finish kept (the hole is the portal's, not the door's).
        Assert.Equal(holeBefore, Hole(f, id), 6);
        Assert.Equal(wallBefore, Volume(f, wall), 4);
        Assert.Equal("plaster", f.Model.Get(id)!.Str("reveal"));
        Assert.Contains(f.Session.Geometry(wall)!.Parts, x => x.Key == "lining:" + id);

        // The kept hole is resized and reshaped itself, the door unchanged; never smaller than the door in it.
        f.Run("architecture.updateWallOpening", new JsonObject { ["id"] = id, ["width"] = 1.8, ["shape"] = "segmental" });
        p = Openings.Place(f.Model, f.Model.Get(id)!);
        Assert.Equal((1.8, "segmental"), (p.Width, p.Shape?.Kind));
        Assert.Equal((spec.Width, spec.Height), (Openings.SpecOf(f.Model, door)!.Width, Openings.SpecOf(f.Model, door)!.Height));
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWallOpening", new JsonObject { ["id"] = id, ["width"] = 0.6 }));
        Assert.Equal(1.8, Openings.Place(f.Model, f.Model.Get(id)!).Width, 9);
    }

    [Fact]
    public void A_rectangular_door_fills_a_pointed_portal_whose_head_stays_pointed()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.4, 3.0, shape: "pointed");
        var (wallBefore, holeBefore) = (Volume(f, wall), Hole(f, id));

        var door = Fill(f, id);
        var p = Openings.Place(f.Model, f.Model.Get(id)!);
        Assert.Equal("pointed", p.Shape?.Kind);
        Assert.Equal("pointed", f.Model.Get(id)!.Str("shape"));
        Assert.Null(Openings.SpecOf(f.Model, door)!.Shape);
        Assert.Equal(holeBefore, Hole(f, id), 6);
        Assert.Equal(wallBefore, Volume(f, wall), 4);

        // Taken out again: the portal as it was, pointed, its size its own.
        var back = (string)f.Run("architecture.fillToOpening", new JsonObject { ["id"] = door })!["ids"]![0]!;
        Assert.Equal(id, back);
        var o = f.Model.Get(id)!;
        Assert.Equal(("pointed", 1.4, 3.0), (o.Str("shape"), o.Num("width"), o.Num("height")));
        Assert.Null(o.Attrs[Openings.HoleKeptKey]);
        Assert.Equal(wallBefore, Volume(f, wall), 4);
    }

    [Fact]
    public void A_door_that_does_not_lie_inside_the_hole_is_refused_and_nothing_changes()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        // A lancet 1.0 wide, 2.2 high: its arcs spring at 1.33 m, so a 2.1 m door's head corners stand in the wall.
        var low = Opening(f, wall, 2, 1.0, 2.2, shape: "pointed");
        var ex = Assert.Throws<CommandException>(() => Fill(f, low));
        Assert.Contains("inside", ex.Message);
        Assert.Null(Openings.FillOf(f.Model, low));
        Assert.Equal("pointed", f.Model.Get(low)!.Str("shape"));
        // Narrower than the door: refused too.
        var narrow = Opening(f, wall, 6, 0.6, 2.6);
        Assert.Throws<CommandException>(() => Fill(f, narrow));
        Assert.Empty(f.Model.OfClass(IfcClass.Door));
    }

    [Fact]
    public void Filling_is_one_undo_step()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.4, 3.0, shape: "pointed");
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        var door = Fill(f, id);
        f.Session.Undo(f.Session.Author);
        Assert.Null(f.Model.Get(door));
        Assert.Empty(f.Model.OfClass(IfcClass.Door));
        Assert.Null(Openings.FillOf(f.Model, id));
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
        f.Session.Redo(f.Session.Author);
        Assert.Equal(door, Openings.FillOf(f.Model, id)!.Id);
        Assert.True(f.Model.Get(id)!.Bool(Openings.HoleKeptKey));
    }

    [Fact]
    public void GlobalIds_and_the_kept_hole_stay_through_rebuilds_and_another_type()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.4, 3.0, shape: "pointed");
        var door = Fill(f, id);
        var hole = Hole(f, id);

        // The wall rebuilt (taller): the opening and the door the same entities, the hole the same.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 4.0 });
        Assert.Equal(door, Openings.FillOf(f.Model, id)!.Id);
        Assert.Equal(hole, Hole(f, id), 6);

        // Another door type: the door keeps its id, the hole its size and head.
        string? other = null;
        f.Session.Edit("Type", e => other = Openings.CreateType(e, JoinerySpecs.Door with { Name = "Narrow", Width = 0.8, Height = 2.0 }).Id);
        f.Run("architecture.setJoineryType", new JsonObject { ["id"] = door, ["typeId"] = other });
        Assert.Equal(other, f.Model.RelatingOf(door, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal(id, Openings.OpeningOf(f.Model, door)!.Id);
        Assert.Equal("pointed", Openings.Place(f.Model, f.Model.Get(id)!).Shape?.Kind);
        Assert.Equal(hole, Hole(f, id), 6);

        // Written twice, the same GlobalIds.
        string Ifc() { using var ms = new MemoryStream(); IfcExport.Write(f.Session, ms, "p.ifc", new IfcExportOptions("IFC4", "group", null)); return Encoding.UTF8.GetString(ms.ToArray()); }
        Assert.Equal(Ids(Ifc()), Ids(Ifc()));
        static string Ids(string ifc) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(ifc, @"IFC(OPENINGELEMENT|DOOR|RELFILLSELEMENT)\('([^']+)'").Select(m => m.Groups[2].Value));
    }

    [Fact]
    public void The_ifc_export_writes_the_kept_hole_filled_by_the_door()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.4, 3.0, shape: "pointed");
        var door = Fill(f, id);
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "portal.ifc", new IfcExportOptions("IFC4", "group", null));
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        var lines = ifc.Split('\n');
        var openingLine = Assert.Single(lines, l => l.Contains("IFCOPENINGELEMENT("));
        var doorLine = Assert.Single(lines, l => l.Contains("=IFCDOOR("));
        Assert.Contains($"'{id}'", openingLine);
        Assert.Contains($"'{door}'", doorLine);
        var fills = Assert.Single(lines, l => l.Contains("IFCRELFILLSELEMENT("));
        var (openingRef, doorRef) = (openingLine.Split('=')[0].Trim(), doorLine.Split('=')[0].Trim());
        Assert.Contains($"{openingRef},{doorRef})", fills.Replace(" ", ""));
        Assert.Single(lines, l => l.Contains("IFCRELVOIDSELEMENT("));
    }

    [Fact]
    public void Without_keepHole_the_opening_takes_the_doors_size_and_shape_as_before()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3.5);
        var id = Opening(f, wall, 3, 1.4, 3.0, shape: "pointed");
        var holeBefore = Hole(f, id);
        var door = Fill(f, id, keepHole: false);
        var spec = Openings.SpecOf(f.Model, door)!;
        var p = Openings.Place(f.Model, f.Model.Get(id)!);
        Assert.Equal((spec.Width, spec.Height), (p.Width, p.Height));
        Assert.Null(p.Shape);
        var o = f.Model.Get(id)!;
        Assert.Null(o.Str("shape"));
        Assert.Null(o.Attrs[Openings.HoleKeptKey]);
        Assert.Null(o.Attrs[Openings.HoleWidthKey]);
        Assert.True(Hole(f, id) < holeBefore - 1e-3);
        // keepHole: false is the same as left out; the overlap refusal is unchanged.
        Assert.Throws<CommandException>(() => f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 3.2 }));
    }
}
