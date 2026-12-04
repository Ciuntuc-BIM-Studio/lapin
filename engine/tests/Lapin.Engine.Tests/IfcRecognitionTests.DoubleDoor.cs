using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// A pair of doors from an IFC 2x3 file as Vectorworks (Architecture CV2.0) writes one (in-app report #214, decision 1089): an
/// IfcDoor typed by an IfcDoorStyle DOUBLE_DOOR_SINGLE_SWING with its IfcDoorLiningProperties and two IfcDoorPanelProperties
/// (LEFT, RIGHT, half the clear width each), its body several solids (jambs, head, two leaves; no mullion). IFC's door has no
/// mullion, so the two leaves meet: the native door has none between them, as the file has none.
/// </summary>
public partial class IfcRecognitionTests
{
    string VectorworksDoubleDoors()
    {
        var x = new Foreign();
        var f = x.F;
        // A wall 6 m long, 300 thick (IFC2X3's IfcWall: no PredefinedType).
        var wallPl = x.Place(0, 0, 0);
        var wall = x.Element("IFCWALL", "vw-wall", "W1", wallPl, x.Shape(x.Box(3000, 0, 0, 6000, 300, 2800)));
        x.Material(wall, x.Brick);
        // The style: double door, single swing; its lining and its two panels (IFC2X3's attribute order).
        var lining = f.Add("IFCDOORLININGPROPERTIES", x.G("vw-lining"), Null, S("Lining"), Null, "100.", "50.", Null, Null, Null, Null, Null, Null, Null, Null, Null);
        var left = f.Add("IFCDOORPANELPROPERTIES", x.G("vw-p1"), Null, S("Left leaf"), Null, "40.", E("SWINGING"), "0.5", E("LEFT"), Null);
        var right = f.Add("IFCDOORPANELPROPERTIES", x.G("vw-p2"), Null, S("Right leaf"), Null, "40.", E("SWINGING"), "0.5", E("RIGHT"), Null);
        var style = f.Add("IFCDOORSTYLE", x.G("vw-style"), Null, S("Double door 1500"), Null, Null, L([lining, left, right]), Null, Null,
            E("DOUBLE_DOOR_SINGLE_SWING"), E("NOTDEFINED"), False, False);
        string Door(string key, double along, Func<string> body)
        {
            var op = x.Element("IFCOPENINGELEMENT", key + "-op", "Opening", x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(along, 0, 0, 1500, 500, 2100)));
            var door = x.Element("IFCDOOR", key, key.ToUpperInvariant(), x.Place(along, 0, 0, 0, wallPl), body(), "2100.", "1500.");
            f.Add("IFCRELVOIDSELEMENT", x.G(key + "-v"), Null, Null, Null, wall, op);
            f.Add("IFCRELFILLSELEMENT", x.G(key + "-f"), Null, Null, Null, op, door);
            return door;
        }
        // The body as its parts, one solid each in one Body representation: the jambs, the head, the two leaves meeting in the middle.
        string Parts() => f.Add("IFCPRODUCTDEFINITIONSHAPE", Null, Null, L([f.Add("IFCSHAPEREPRESENTATION", x.Ctx, S("Body"), S("SweptSolid"), L([
            x.Box(-725, 0, 0, 50, 100, 2100), x.Box(725, 0, 0, 50, 100, 2100), x.Box(0, 0, 2050, 1400, 100, 50),
            x.Box(-350, 0, 0, 699, 40, 2050), x.Box(350, 0, 0, 699, 40, 2050)]))]));
        // The body as one solid (a writer that merges the door's parts).
        string Whole() => x.Shape(x.Box(0, 0, 0, 1500, 100, 2100));
        var a = Door("vw-a", 1500, Parts);
        var b = Door("vw-b", 4200, Whole);
        f.Add("IFCRELDEFINESBYTYPE", x.G("vw-type"), Null, Null, Null, L([a, b]), style);
        return x.Write(Path.Combine(_dir, "vectorworks-2x3.ifc"), "IFC2X3");
    }

    [Fact]
    public void A_pair_of_doors_from_an_IFC2X3_door_style_comes_in_without_a_mullion_between_its_leaves()
    {
        var f = Full();
        // The gate enforced (the default): the wall measured with its openings, nothing brought back as a reference.
        var r = IfcImport.Run(f.Session, VectorworksDoubleDoors(), null, out _);
        var m = f.Session.Model;
        Assert.Equal(IfcClass.Wall, m.Get(Guid("foreign-test", "vw-wall"))!.Class);
        Assert.Equal(0, r.Fidelity!.Reverted);
        foreach (var key in new[] { "vw-a", "vw-b" })
        {
            var door = m.Get(Guid("foreign-test", key))!;
            Assert.Equal(IfcClass.Door, door.Class);
            var spec = Openings.SpecOf(m, door.Id)!;
            Assert.Equal(["swing-left", "swing-right"], spec.Panels.OrderBy(p => p.Col).Select(p => p.Operation));
            // No mullion: the two leaves' columns touch, and the leaves meet (butt: the file says nothing of how).
            Assert.Equal([0.0], Joinery.MullionWidths(spec));
            var (cols, _) = Joinery.Grid(spec);
            Assert.Equal(cols[0].B, cols[1].A, 9);
            var pair = Assert.Single(Joinery.Meetings(spec));
            Assert.Equal("butt", pair.Kind);
            // Written back, still the file's operation.
            var type = m.RelatingOf(door.Id, IfcClass.RelDefinesByType)!;
            Assert.Equal("DOUBLE_DOOR_SINGLE_SWING", JoineryIfc.Of(JoinerySpec.From(type.Attrs["spec"])!).Operation);
        }
    }

    /// <summary>What IFC's door operations name: two leaves meet with no mullion; a leaf beside a fixed pane keeps the frame's.</summary>
    [Fact]
    public void IFC_door_leaves_that_meet_have_no_mullion_and_a_fixed_pane_keeps_its_own()
    {
        var basis = JoinerySpec.DefaultDoor() with { Width = 1.6 };
        foreach (var op in new[] { "DOUBLE_DOOR_SINGLE_SWING", "DOUBLE_DOOR_DOUBLE_SWING", "DOUBLE_DOOR_SLIDING", "DOUBLE_DOOR_FOLDING" })
        {
            var s = JoineryIfc.FromIfc(basis, op, null, null)!;
            Assert.Equal([0.0], Joinery.MullionWidths(s));
            Assert.Null(Joinery.Problem(s));
        }
        // Opposite swings (both hinged on one side, one hung on the middle): the frame's mullion stays to hang it on.
        Assert.Null(JoineryIfc.FromIfc(basis, "DOUBLE_DOOR_SINGLE_SWING_OPPOSITE_LEFT", null, null)!.Mullions);
        // A leaf and a fixed pane (SWING_FIXED_LEFT): the frame's mullion between them, as before.
        var fixedPane = JoineryIfc.FromIfc(basis, "SWING_FIXED_LEFT", null, null)!;
        Assert.Equal([basis.Frame.Mullion], Joinery.MullionWidths(fixedPane));
        // One leaf: nothing to part.
        Assert.Null(JoineryIfc.FromIfc(basis, "SINGLE_SWING_LEFT", null, null)!.Mullions);
    }
}
