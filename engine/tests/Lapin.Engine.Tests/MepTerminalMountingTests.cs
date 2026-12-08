using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Air terminals on a wall or a floor (GitHub issue #194, decisions 1650–1653): a diffuser's or grille's <c>mounting</c> turns its
/// body, its port, its plan symbol and its IFC predefined type; on a wall it is hosted on the face like an outlet.
/// </summary>
public sealed class MepTerminalMountingTests
{
    static Fixture F() => new(new ArchitectureModule(), new MepModule());
    static Entity E(Fixture f, string id) => f.Model.Get(id)!;

    static string Device(Fixture f, string role, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["role"] = role, ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("mep.placeDevice", a)!["id"]!;
    }

    [Fact]
    public void A_sidewall_register_sits_on_the_wall_face_upright_with_its_port_at_its_back()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        // A 24 x 6 in register: 0.61 wide, 0.15 high.
        var r = Device(f, "diffuser", 2, 0.4, new JsonObject { ["mounting"] = "wall", ["width"] = 0.61, ["height"] = 0.15, ["mount"] = 2.2 });
        var e = E(f, r);
        Assert.Equal(wall, e.Str("host"));
        Assert.Equal("wall", e.Str("mounting"));
        Assert.Equal("REGISTER", e.PredefinedType);
        var size = Nodes.Size(f.Model, e, Roles.Require("diffuser"));
        // Its depth the role's collar (0.05), turned the wall's way.
        Assert.Equal(new Vec3(0.61, 0.05, 0.15), size);
        var frame = Openings.FrameOf(f.Model, E(f, wall), 2);
        Assert.Equal(frame.YMax + 0.025, e.Num("y"), 6);
        Assert.Equal(2.2 - 0.075, e.Num("elevation"), 6);
        // The port at the middle of its back, on the face, facing into the wall.
        var port = Assert.Single(Nodes.Ports(f.Model, e));
        Assert.Equal(frame.YMax, port.At.Y, 6);
        Assert.Equal(2.2, port.At.Z, 6);
        Assert.Equal(-1, port.Dir.Y, 6);
        // Its body stands on the face: as tall as its face, no deeper than the wall's side of it.
        var g = ((IQueryContext)f.Session.Reader).Geometry(r)!;
        var b = Measure.Bounds(g.Parts.First(p => p.Key == "body").Solid)!.Value;
        Assert.Equal(0.15, b.Max.Z - b.Min.Z, 6);
        Assert.Equal(0.61, b.Max.X - b.Min.X, 6);
        Assert.True(b.Max.Y - b.Min.Y < 0.03);
        // It follows the wall.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Equal(frame.YMax + 1.025, E(f, r).Num("y"), 6);
    }

    [Fact]
    public void A_wall_terminal_draws_by_its_own_key_which_a_set_can_give_a_symbol_of_its_own()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var r = Device(f, "diffuser", 2, 0.4, new JsonObject { ["mounting"] = "wall" });
        var g = Device(f, "grille", 4, 0.4, new JsonObject { ["mounting"] = "wall" });
        Assert.Equal(TerminalMounting.DiffuserWall, MepSymbols.KeyOf(E(f, r), Roles.Require("diffuser")));
        Assert.Equal(TerminalMounting.GrilleWall, MepSymbols.KeyOf(E(f, g), Roles.Require("grille")));
        Assert.Contains(TerminalMounting.DiffuserWall, MepSymbols.Keys);
        Assert.Equal("diffuserWall", MepSymbols.For(f.Model, TerminalMounting.DiffuserWall).Coded);
        Assert.NotEmpty(MepGlyphs.Of(f.Model, TerminalMounting.GrilleWall, null, 100));
        // On the plan: the box against the face and the arrow into the room (towards +y here, the room's side).
        var plan = ((IQueryContext)f.Session.Reader).Geometry(r)!.Plan!;
        var face = Openings.FrameOf(f.Model, f.Model.OfClass(IfcClass.Wall).First(), 2).YMax;
        Assert.Contains(plan, i => i.Kind == "symbol" && i.Points.Any(q => q.Y > face + 0.2));
        // A set of the project's gives the wall key a symbol of the user's own (an ANSI sidewall symbol, say).
        var def = new JsonObject
        {
            ["scale"] = "annotation", ["category"] = "other",
            ["items"] = new JsonArray(new JsonObject { ["type"] = "line", ["a"] = new JsonArray(-5, 0), ["b"] = new JsonArray(5, 0), ["w"] = 0.5 }),
        };
        var sym = (string)f.Run("symbols.create", new JsonObject { ["name"] = "ANSI sidewall supply", ["def"] = def })!["id"]!;
        f.Run("mep.setRoleSymbol", new JsonObject { ["role"] = TerminalMounting.DiffuserWall, ["symbolId"] = sym });
        Assert.Equal(sym, MepSymbols.For(f.Model, TerminalMounting.DiffuserWall).Entry.SymbolId);
        // The ceiling diffuser keeps ISO's.
        Assert.Equal("diffuser", MepSymbols.For(f.Model, "diffuser").Coded);
    }

    [Fact]
    public void Turning_a_ceiling_diffuser_to_the_wall_hosts_it_on_the_face_and_back_under_the_ceiling()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var c = (string)f.Run("architecture.addCeiling", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)), ["height"] = 2.6,
        })!["id"]!;
        // A 0.6 x 0.15 ceiling diffuser by the wall.
        var d = Device(f, "diffuser", 2, 0.3, new JsonObject { ["width"] = 0.6, ["depth"] = 0.15 });
        Assert.Equal(c, E(f, d).Str("host"));
        Assert.Equal("DIFFUSER", E(f, d).PredefinedType);
        f.Run("element.update", new JsonObject { ["id"] = d, ["attrs"] = new JsonObject { ["mounting"] = "wall" } });
        var e = E(f, d);
        Assert.Equal(wall, e.Str("host"));
        Assert.Equal("REGISTER", e.PredefinedType);
        // The face keeps its size, turned up: 0.15 high now.
        Assert.Equal(0.15, e.Num("height"), 6);
        Assert.Null(e.NumOrNull("depth"));
        // Its top 0.15 under the ceiling (2.6): its centre at 2.375.
        Assert.Equal(2.375, e.Num("mount"), 6);
        Assert.Equal(2.375 - 0.075, e.Num("elevation"), 6);
        // Back on the ceiling: under it again, a diffuser.
        f.Run("element.update", new JsonObject { ["id"] = d, ["attrs"] = new JsonObject { ["mounting"] = "ceiling" } });
        e = E(f, d);
        Assert.Equal(c, e.Str("host"));
        Assert.Equal("DIFFUSER", e.PredefinedType);
        Assert.Equal(0.15, e.Num("depth"), 6);
        Assert.Null(e.Str("mounting"));
        // Undo takes it back to the wall in one step.
        f.Session.Undo();
        Assert.Equal(wall, E(f, d).Str("host"));
    }

    [Fact]
    public void A_floor_register_lies_flush_with_its_port_under_it_and_a_ceiling_plan_leaves_it_out()
    {
        var f = F();
        var sys = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = Services.SupplyAir })!["id"]!;
        var n = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = sys, ["role"] = "diffuser", ["x"] = 1, ["y"] = 1, ["mounting"] = "floor" })!["id"]!;
        var e = E(f, n);
        Assert.Equal("floor", e.Str("mounting"));
        Assert.Equal(-0.05, e.Num("elevation"), 6);
        var port = Assert.Single(Nodes.Ports(f.Model, e));
        Assert.Equal(-0.05, port.At.Z, 6);
        Assert.Equal(-1, port.Dir.Z, 6);
        var rcp = new Entity("v", "LapinView", "RCP", new JsonObject { ["look"] = "up" });
        var items = ((IQueryContext)f.Session.Reader).Geometry(n)!.Plan!;
        Assert.DoesNotContain(new MepPlanInView().PlanIn(f.Model, rcp, e, items), i => i.Kind != "hit");
        // A role that takes no mounting ignores it.
        var heat = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = Services.Heating })!["id"]!;
        var rad = (string)f.Run("mep.placeNode", new JsonObject { ["systemId"] = heat, ["role"] = "radiator", ["x"] = 3, ["y"] = 1, ["mounting"] = "wall" })!["id"]!;
        Assert.Null(E(f, rad).Str("mounting"));
        Assert.Null(TerminalMounting.Of(E(f, rad)));
    }

    [Fact]
    public void The_ifc_writes_a_sidewall_register_as_an_air_terminal_register_and_reads_it_back_on_its_wall()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var r = Device(f, "diffuser", 2, 0.4, new JsonObject { ["mounting"] = "wall" });
        var g = Device(f, "grille", 4, 0.4, new JsonObject { ["mounting"] = "wall" });
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "terminals.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var terminals = ifc.OfType("IFCAIRTERMINAL").Select(t => ((StepEnum)t[8]!).Value).Order().ToList();
        Assert.Equal(["GRILLE", "REGISTER"], terminals);
        var path = Path.Combine(Path.GetTempPath(), $"terminals-{Guid.NewGuid():N}.ifc");
        File.WriteAllBytes(path, ms.ToArray());
        try
        {
            var h = F();
            IfcImport.Run(h.Session, path, null, out _);
            var back = h.Model.Get(r)!;
            Assert.Equal(wall, back.Str("host"));
            Assert.Equal("wall", back.Str("mounting"));
            Assert.Equal("REGISTER", back.PredefinedType);
            Assert.Equal("wall", h.Model.Get(g)!.Str("mounting"));
        }
        finally { File.Delete(path); }
    }
}
