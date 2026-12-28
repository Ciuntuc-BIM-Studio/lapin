using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The invariant sweep (audit 28.12.2026): each element kind made and edited through its commands with every step checked by
/// <see cref="InvariantSweep"/> (undo and redo exact, the diff naming what changed, the build step by step the same as afresh),
/// then saved and opened, exported to IFC and imported, and deleted.
/// </summary>
public class InvariantSweepTests
{
    static ILapinModule[] Building() => [new ArchitectureModule(), new StructureModule(), new DraftingModule()];

    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static JsonObject O(params (string Key, JsonNode? Value)[] p) => new(p.Select(x => new KeyValuePair<string, JsonNode?>(x.Key, x.Value)));

    [Fact]
    public void Walls_doors_and_windows()
    {
        var s = new InvariantSweep(Building);
        var south = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 6), ("y2", 0)));
        var east = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 0), ("x2", 6), ("y2", 4)));
        var north = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 4), ("x2", 0), ("y2", 4)));
        var west = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 4), ("x2", 0), ("y2", 0)));
        var door = s.Id("architecture.addDoor", O(("wallId", south), ("along", 1.5)));
        var window = s.Id("architecture.addWindow", O(("wallId", south), ("along", 4)));
        var opening = s.Id("architecture.addWallOpening", O(("wallId", east), ("along", 2), ("width", 1.2), ("height", 2.1)));
        s.Run("architecture.updateWall", O(("id", south), ("x1", 0), ("y1", -0.5), ("x2", 6), ("y2", -0.5)));
        s.Run("architecture.moveOpening", O(("id", door), ("along", 2.0)));
        s.ThereAndBack("a wall moved",
            () => s.Run("element.transform", O(("ids", Ids(south)), ("op", "move"), ("by", new JsonArray(0, 1)))),
            () => s.Run("element.transform", O(("ids", Ids(south)), ("op", "move"), ("by", new JsonArray(0, -1)))));
        s.SaveOpen();
        s.IfcRoundTrip(south, east, north, west, door, window);
        s.DeleteEach(door, window, opening, south, east);
        s.UndoEverything();
        s.Done();
    }

    /// <summary>A room of four walls on the lowest storey, 6 × 4 m.</summary>
    static string[] Room(InvariantSweep s) =>
    [
        s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 6), ("y2", 0))),
        s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 0), ("x2", 6), ("y2", 4))),
        s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 4), ("x2", 0), ("y2", 4))),
        s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 4), ("x2", 0), ("y2", 0))),
    ];

    static JsonObject Move(string id, double dx, double dy) => O(("ids", Ids(id)), ("op", "move"), ("by", new JsonArray(dx, dy)));

    static void MovedAndBack(InvariantSweep s, string what, string id) =>
        s.ThereAndBack(what + " moved", () => s.Run("element.transform", Move(id, 1.25, 0.5)), () => s.Run("element.transform", Move(id, -1.25, -0.5)));

    [Fact]
    public void Curved_walls_and_what_they_host()
    {
        var s = new InvariantSweep(Building);
        var arc = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 8), ("y2", 0), ("arc", 2)));
        // Along the chord: the arc leaves it at an angle whichever way it bows.
        var straight = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 8), ("y1", 0), ("x2", 13), ("y2", 0)));
        var door = s.Id("architecture.addDoor", O(("wallId", arc), ("along", 2)));
        var window = s.Id("architecture.addWindow", O(("wallId", arc), ("along", 5.5)));
        s.Run("architecture.updateWall", O(("id", arc), ("x1", 0), ("y1", 0), ("x2", 8), ("y2", 0), ("arc", 3)));
        MovedAndBack(s, "a curved wall", arc);
        s.SaveOpen();
        s.IfcRoundTrip(arc, straight, door, window);
        s.DeleteEach(window, arc);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Slabs_ceilings_rooms_and_roofs()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var slab = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        var hole = s.Run("architecture.addSlabOpening", O(("slabId", slab), ("points", Pts((2.5, 2), (3.5, 2), (3.5, 3), (2.5, 3)))));
        var ceiling = s.Id("architecture.addCeiling", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        var room = s.Id("architecture.addRoom", O(("storeyId", s.Storey), ("x", 3), ("y", 2), ("name", "Living")));
        var roof = s.Id("architecture.addRoof", O(("storeyId", s.Storey), ("points", Pts((-0.5, -0.5), (6.5, -0.5), (6.5, 4.5), (-0.5, 4.5)))));
        s.Run("architecture.updateRoof", O(("id", roof), ("attrs", O(("shape", "gable"), ("ridgeDirection", "x")))));
        s.Run("architecture.addRoofOpening", O(("roofId", roof), ("kind", "window"), ("x", 3), ("y", 0.6), ("width", 0.8)));
        var skirting = s.Id("architecture.addSkirting", O(("storeyId", s.Storey), ("points", Pts((0.2, 0.15), (5.8, 0.15)))));
        s.Run("architecture.updateWall", O(("id", walls[1]), ("x1", 7), ("y1", 0), ("x2", 7), ("y2", 4)));
        MovedAndBack(s, "a slab", slab);
        MovedAndBack(s, "a roof", roof);
        s.SaveOpen();
        s.IfcRoundTrip(slab, ceiling, roof, room);
        s.DeleteEach(room, ceiling, slab, roof, skirting, walls[0]);
        s.UndoEverything();
        s.Done();
    }

    [Theory]
    [InlineData("straight", "landing")]
    [InlineData("straight-landing", "landing")]
    [InlineData("l", "landing")]
    [InlineData("l", "winders")]
    [InlineData("u", "landing")]
    [InlineData("u", "winders")]
    [InlineData("spiral", "landing")]
    [InlineData("curved", "landing")]
    [InlineData("split", "landing")]
    [InlineData("square", "landing")]
    [InlineData("square", "winders")]
    public void Stairs_of_every_shape(string shape, string turn)
    {
        var s = new InvariantSweep(Building);
        var spec = StairSpec.Default() with { Shape = shape, Turn = turn, Name = $"{shape} {turn}", Railing = new StairRailing("both", 0.9, 0.04, 0.03, 1.2) };
        var type = s.Id("architecture.createStairType", O(("spec", spec.ToJson())));
        var stair = s.Id("architecture.addStair", O(("storeyId", s.Storey), ("typeId", type), ("x", 2), ("y", 2), ("x2", 3), ("y2", 2), ("turn", "left")));
        s.Run("element.update", O(("id", stair), ("attrs", O(("rotation", 30.0)))));
        MovedAndBack(s, "a stair", stair);
        s.SaveOpen();
        s.IfcRoundTrip(stair);
        s.DeleteEach(stair);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Railings_curtain_walls_and_balconies()
    {
        var s = new InvariantSweep(Building);
        var rail = s.Id("architecture.addRailing", O(("storeyId", s.Storey), ("points", Pts((0, 8), (4, 8), (4, 9.5)))));
        var type = s.Id("architecture.createCurtainWallType", O(("name", "CW"), ("spec", CurtainSpec.Default.ToJson())));
        var curtain = s.Id("architecture.addCurtainWall", O(("storeyId", s.Storey), ("typeId", type), ("x1", 0), ("y1", 0), ("x2", 6), ("y2", 0), ("height", 3)));
        var balcony = s.Id("architecture.addBalcony", O(("storeyId", s.Storey), ("style", "cantilever"), ("contour", Pts((10, 0), (13, 0), (13, 1.5), (10, 1.5)))));
        s.Run("architecture.updateCurtainWall", O(("id", curtain), ("x1", 0), ("y1", 0), ("x2", 7), ("y2", 0)));
        MovedAndBack(s, "a railing", rail);
        MovedAndBack(s, "a curtain wall", curtain);
        MovedAndBack(s, "a balcony", balcony);
        s.SaveOpen();
        s.IfcRoundTrip(rail, curtain, balcony);
        s.DeleteEach(rail, curtain, balcony);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Columns_beams_and_footings()
    {
        var s = new InvariantSweep(Building);
        var c1 = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 0), ("y", 0)));
        var c2 = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 5), ("y", 0)));
        var beam = s.Id("structure.addBeam", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 5), ("y2", 0)));
        var pad = s.Id("structure.addPadFooting", O(("storeyId", s.Storey), ("x", 0), ("y", 0)));
        var strip = s.Id("structure.addStripFooting", O(("storeyId", s.Storey), ("x1", 0), ("y1", 5), ("x2", 6), ("y2", 5)));
        var pile = s.Id("structure.addPile", O(("storeyId", s.Storey), ("x", 8), ("y", 2)));
        s.Run("element.update", O(("id", pad), ("attrs", O(("offset", 0.5)))));
        MovedAndBack(s, "a column", c2);
        MovedAndBack(s, "a beam", beam);
        s.SaveOpen();
        s.IfcRoundTrip(c1, c2, beam, pad, strip, pile);
        s.DeleteEach(c1, beam, pad, strip, pile);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Storeys_views_sheets_and_annotations()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var door = s.Id("architecture.addDoor", O(("wallId", walls[0]), ("along", 1.5)));
        var storey = s.Id("storey.create", []);
        var plan = s.Id("view.create", O(("kind", "plan"), ("storeyId", s.Storey), ("name", "Plan"), ("scale", 100)));
        var section = s.Id("view.create", O(("kind", "section"), ("start", new JsonArray(-1, 2)), ("end", new JsonArray(7, 2)), ("scale", 50)));
        var line = (string)s.Run("drafting.draw", O(("viewId", plan), ("shape", O(("type", "line"), ("a", new JsonArray(-1, 0.1)), ("b", new JsonArray(4, 0.1))))))!["ids"]![0]!;
        var poly = (string)s.Run("drafting.draw", O(("viewId", plan), ("shapes", new JsonArray(O(("type", "polyline"), ("pts", Pts((2, 1), (2.8, 1), (2.8, 1.4), (2, 1.4))), ("closed", true))))))!["ids"]![0]!;
        var arc = (string)s.Run("drafting.draw", O(("viewId", plan), ("shapes", new JsonArray(O(("type", "arc"), ("c", new JsonArray(0, 0)), ("r", 3), ("start", 0), ("end", Math.PI))))))!["ids"]![0]!;
        var dim = s.Id("drafting.addDimension", O(("viewId", plan), ("a", new JsonArray(0, 0)), ("b", new JsonArray(6, 0)), ("at", new JsonArray(3, -1))));
        var text = s.Id("drafting.addText", O(("viewId", plan), ("at", new JsonArray(1, 1)), ("text", "Note")));
        var tag = s.Id("drafting.addTag", O(("viewId", plan), ("element", door), ("field", "name"), ("at", new JsonArray(1, 3))));
        s.Run("drafting.addAxis", O(("tag", "Z"), ("x1", 2), ("y1", -1), ("x2", 2), ("y2", 10)));
        s.Run("drafting.makeGrid", O(("x", new JsonArray(6, 6)), ("y", new JsonArray(9))));
        var sheet = s.Id("sheet.create", O(("name", "Plan"), ("number", "A-101"), ("paper", "A3")));
        s.Run("sheet.addViewport", O(("id", sheet), ("viewId", plan), ("x", 150), ("y", 120)));
        s.Run("architecture.updateWall", O(("id", walls[0]), ("x1", 0), ("y1", 0), ("x2", 7), ("y2", 0)));
        s.SaveOpen();
        // A tag or a dimension whose element is deleted stays, an orphan the view lists (drafting.orphans): by design.
        s.Kept.UnionWith([".element", ".refs[0].element", ".refs[1].element"]);
        s.DeleteEach(tag, dim, text, line, poly, arc, door, walls[0], sheet, section, storey);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Groups_arrays_components_and_copies()
    {
        var s = new InvariantSweep(Building);
        var a = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 4), ("y2", 0)));
        var b = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 4), ("y1", 0), ("x2", 4), ("y2", 3)));
        var door = s.Id("architecture.addDoor", O(("wallId", a), ("along", 1.5)));
        var col = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 10), ("y", 0)));
        var group = s.Id("group.create", O(("ids", Ids(a, b))));
        var copy = s.Run("element.transform", O(("ids", Ids(group)), ("op", "copy"), ("by", new JsonArray(0, 8))));
        var row = s.Run("element.array", O(("ids", Ids(col)), ("count", 4), ("step", new JsonArray(1.5, 0, 0))))!;
        var array = (string?)row["array"];
        if (array != null) s.Run("array.update", O(("id", array), ("count", 6)));
        var upper = s.Id("storey.create", []);
        s.Run("element.copyToStoreys", O(("ids", Ids(col)), ("storeyIds", Ids(upper))));
        var c = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 20), ("y1", 0), ("x2", 24), ("y2", 0)));
        var made = s.Run("component.make", O(("ids", Ids(c)), ("kind", "unit"), ("name", "Flat A")))!;
        s.Run("element.transform", O(("ids", Ids((string)made["id"]!)), ("op", "copy"), ("by", new JsonArray(0, 6))));
        s.Run("architecture.updateWall", O(("id", c), ("x1", 20), ("y1", 0), ("x2", 25), ("y2", 0)));
        s.Run("group.ungroup", O(("ids", Ids(group))));
        s.SaveOpen();
        s.DeleteEach(col, a, c);
        if (array != null) s.DeleteEach(array);
        s.UndoEverything();
        s.Done();
    }

    static ILapinModule[] Solids() => [new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.Studio.StudioModule()];
    static ILapinModule[] Interior() => [new ArchitectureModule(), new DraftingModule(), new Lapin.Furniture.FurnitureModule(), new Lapin.Transport.TransportModule()];
    static ILapinModule[] Services() => [new ArchitectureModule(), new Lapin.Mep.MepModule()];
    static ILapinModule[] Frames() => [new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.Steel.SteelModule(), new Lapin.Wood.WoodModule(), new Lapin.Rebar.RebarModule()];
    static ILapinModule[] Site() => [new ArchitectureModule(), new DraftingModule(), new Lapin.Civil.CivilModule()];

    static JsonObject Rect(double x0, double y0, double x1, double y1) => O(("type", "polyline"), ("pts", Pts((x0, y0), (x1, y0), (x1, y1), (x0, y1))), ("closed", true));

    [Fact]
    public void Studio_solids()
    {
        var s = new InvariantSweep(Solids);
        var plan = s.Id("view.create", O(("kind", "plan"), ("storeyId", s.Storey)));
        var profile = (string)s.Run("drafting.draw", O(("viewId", plan), ("shape", Rect(0, 0, 2, 1))))!["ids"]![0]!;
        var solid = s.Id("studio.extrude", O(("profileId", profile), ("depth", 1.5)));
        var box = s.Id("studio.primitive", O(("shape", "box"), ("at", new JsonArray(1, 0.2, 0.5)), ("width", 2), ("length", 0.4), ("height", 0.5)));
        var round = s.Id("studio.primitive", O(("shape", "cylinder"), ("at", new JsonArray(10, 0)), ("radius", 0.2), ("height", 3)));
        s.Run("studio.boolean", O(("target", solid), ("tools", Ids(box)), ("op", "subtract")));
        s.Run("element.update", O(("id", solid), ("attrs", O(("depth", 2.0)))));
        MovedAndBack(s, "a cylinder", round);
        MovedAndBack(s, "an extrusion with a cut", solid);
        s.SaveOpen();
        s.IfcRoundTrip(solid, round);
        // A solid whose sketch is deleted keeps its id and says „its sketch is gone” (StudioModule.Exact): by design.
        s.Kept.Add(".profile");
        s.DeleteEach(round, box, solid, profile);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Furniture_and_lifts()
    {
        var s = new InvariantSweep(Interior);
        var walls = Room(s);
        var type = s.Id("furniture.createType", O(("kind", "table"), ("name", "Round"), ("spec", O(("shape", "round"), ("base", "pedestal"), ("width", 1.1)))));
        var table = s.Id("furniture.place", O(("storeyId", s.Storey), ("typeId", type), ("x", 3), ("y", 2), ("against", false)));
        var lift = s.Id("transport.place", O(("storeyId", s.Storey), ("x", -5), ("y", 0), ("style", "passenger-medium")));
        s.Run("element.update", O(("id", table), ("attrs", O(("rotation", 45.0)))));
        MovedAndBack(s, "a table", table);
        MovedAndBack(s, "a lift", lift);
        s.SaveOpen();
        s.IfcRoundTrip(table, lift);
        s.DeleteEach(table, lift);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Mep_systems_runs_and_devices()
    {
        var s = new InvariantSweep(Services);
        var walls = Room(s);
        var heating = s.Id("mep.createSystem", O(("service", Lapin.Mep.Services.Heating)));
        // Straight runs: an insulated bend's coarser copies for the 3D view are most of a second each time it is built.
        var run = s.Id("mep.drawRun", O(("systemId", heating), ("points", Pts((1, 1), (5, 1)))));
        var branch = s.Id("mep.drawRun", O(("systemId", heating), ("points", Pts((2, 3), (2, 1))), ("end", O(("runId", run), ("station", 1)))));
        var socket = s.Id("mep.placeDevice", O(("kind", "socket"), ("host", walls[0]), ("x", 2), ("y", 0.1), ("z", 1.2)));
        s.Run("architecture.updateWall", O(("id", walls[0]), ("x1", 0), ("y1", -1), ("x2", 6), ("y2", -1)));
        MovedAndBack(s, "a run", run);
        s.SaveOpen();
        // The runs are left out: a file read back has no connections between runs, so the tee is not built (reported;
        // AuditInvariants20261228Tests.A_branch_comes_back_from_ifc_joined_to_its_main).
        s.IfcRoundTrip(socket);
        // The system is not deleted here: its runs and nodes would go on naming it (reported, a product decision: refuse, or let go of it).
        s.DeleteEach(branch, run, socket, walls[0]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Steel_wood_and_rebar()
    {
        var s = new InvariantSweep(Frames) { FreshEvery = 8 };
        var member = s.Id("steel.addMember", O(("storeyId", s.Storey), ("x1", 0), ("y1", 10), ("z1", 1), ("x2", 4), ("y2", 13), ("z2", 1)));
        var joist = s.Id("steel.addJoist", O(("storeyId", s.Storey), ("x1", 0), ("y1", 20), ("x2", 6), ("y2", 20)));
        var hall = s.Id("steel.addHall", O(("storeyId", s.Storey), ("attrs", O(("secondary", false)))));
        var walls = Room(s);
        var type = Walls.TypeOf(s.Model, walls[0])!.Id;
        s.Run("wood.setWallFrame", O(("id", type), ("spec", Lapin.Wood.FrameSpec.Nordic.ToJson())));
        var door = s.Id("architecture.addDoor", O(("wallId", walls[0]), ("along", 1.5)));
        var set = s.Id("rebar.addSet", O(("host", walls[2]), ("layer", "E1"), ("direction", "horizontal"), ("step", 0.2), ("diameter", 0.01), ("splice", false)));
        MovedAndBack(s, "a steel member", member);
        MovedAndBack(s, "a framed wall", walls[0]);
        s.SaveOpen();
        s.IfcRoundTrip(member, joist, walls[0]);
        s.DeleteEach(member, joist, hall, set, door, walls[2], walls[0]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Terrain_and_site()
    {
        var s = new InvariantSweep(Site);
        var terrain = s.Id("civil.addFlatTerrain", O(("x1", -20), ("y1", -20), ("x2", 40), ("y2", 40), ("elevation", -0.2)));
        var paving = s.Id("civil.addHardscape", O(("points", Pts((5, 0), (8, 0), (8, 3), (5, 3)))));
        var path = s.Id("civil.addPath", O(("points", Pts((2, 30), (38, 30))), ("width", 3)));
        var wall = s.Id("civil.addRetainingWall", O(("points", Pts((5, 10), (35, 10))), ("height", 1.0)));
        MovedAndBack(s, "a paving", paving);
        MovedAndBack(s, "a path", path);
        s.SaveOpen();
        s.IfcRoundTrip(paving, wall);
        s.DeleteEach(paving, path, wall, terrain);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Types_storeys_and_what_follows_them()
    {
        var s = new InvariantSweep(Building);
        var type = s.Id("architecture.createWallType", O(("name", "Cavity"), ("layers", new JsonArray(
            O(("material", "Insulation board"), ("thickness", 0.10), ("core", false)), O(("material", "Brick"), ("thickness", 0.25), ("core", true))))));
        var a = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 6), ("y2", 0), ("typeId", type)));
        var b = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 0), ("x2", 6), ("y2", 4), ("typeId", type)));
        var t = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 3), ("y1", 0), ("x2", 3), ("y2", 3)));
        var door = s.Id("architecture.addDoor", O(("wallId", a), ("along", 1.5)));
        var slab = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        var col = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 9), ("y", 0)));
        // A type edited: every wall of it, its joins and what its walls host.
        s.Run("architecture.updateWallType", O(("id", type), ("layers", new JsonArray(
            O(("material", "Insulation board"), ("thickness", 0.15), ("core", false)), O(("material", "Brick"), ("thickness", 0.30), ("core", true))))));
        s.Run("element.setParam", O(("id", door), ("pset", "Pset_DoorCommon"), ("name", "FireRating"), ("value", "EI30")));
        // A storey's height: what stands to the storey above follows.
        s.Run("storey.update", O(("id", s.Storey), ("height", 3.4)));
        var material = s.Model.OfClass(IfcClass.Material).First(m => m.Name == "Brick").Id;
        s.Run("material.update", O(("id", material), ("color", "#123456")));
        var parts = (JsonArray)s.Run("element.split", O(("id", b), ("at", new JsonArray(6, 2))))!["ids"]!;
        var copy = s.Id("element.offset", O(("id", t), ("side", new JsonArray(4, 1)), ("distance", 1.0)));
        var dup = s.Run("storey.duplicate", O(("id", s.Storey)));
        s.SaveOpen();
        s.DeleteEach(copy, t, a, slab, col);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Hosted_things_follow_and_go_with_their_hosts()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var window = s.Id("architecture.addWindow", O(("wallId", walls[0]), ("along", 3)));
        var shade = s.Id("architecture.addSunshade", O(("hostId", window), ("kind", "shutter")));
        var type = s.Id("architecture.createCurtainWallType", O(("name", "CW"), ("spec", CurtainSpec.Default.ToJson())));
        var curtain = s.Id("architecture.addCurtainWall", O(("storeyId", s.Storey), ("typeId", type), ("x1", 0), ("y1", 10), ("x2", 6), ("y2", 10), ("height", 3)));
        s.Run("architecture.addCurtainDoor", O(("id", curtain), ("keys", new JsonArray("panel:1:0"))));
        var stair = s.Id("architecture.addStair", O(("storeyId", s.Storey), ("x", 12), ("y", 2), ("x2", 13), ("y2", 2)));
        var nook = s.Id("architecture.addUnderStair", O(("stairId", stair), ("style", "storage")));
        var gate = s.Id("architecture.placeGate", O(("storeyId", s.Storey), ("kind", "doubleSwing"), ("x", 6), ("y", 20)));
        var roof = s.Id("architecture.addRoof", O(("storeyId", s.Storey), ("points", Pts((-0.5, -0.5), (6.5, -0.5), (6.5, 4.5), (-0.5, 4.5)))));
        s.Run("element.attachTo", O(("ids", Ids(walls)), ("end", "top"), ("targets", Ids(roof))));
        s.Run("architecture.updateRoof", O(("id", roof), ("attrs", O(("shape", "gable"), ("ridgeDirection", "x")))));
        MovedAndBack(s, "a wall with a shaded window", walls[0]);
        MovedAndBack(s, "a stair with a nook", stair);
        s.SaveOpen();
        s.IfcRoundTrip(window, curtain, stair, gate);
        s.DeleteEach(shade, window, nook, stair, curtain, roof, walls[0], gate);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Types_edited_under_their_elements()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var window = s.Id("architecture.addWindow", O(("wallId", walls[0]), ("along", 3)));
        var slabType = s.Id("architecture.createSlabType", O(("name", "Floor 20"), ("layers", new JsonArray(O(("material", "Concrete"), ("thickness", 0.2), ("core", true))))));
        var slab = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("typeId", slabType), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        s.Run("architecture.updateSlabType", O(("id", slabType), ("layers", new JsonArray(O(("material", "Concrete"), ("thickness", 0.25), ("core", true))))));
        s.Run("architecture.updateSlab", O(("id", slab), ("offset", 0.2)));
        var stairType = s.Id("architecture.createStairType", O(("spec", StairSpec.Default().ToJson())));
        var stair = s.Id("architecture.addStair", O(("storeyId", s.Storey), ("typeId", stairType), ("x", 12), ("y", 2), ("x2", 13), ("y2", 2)));
        s.Run("architecture.updateStairType", O(("id", stairType), ("spec", (StairSpec.Default() with { Shape = "l" }).ToJson())));
        s.Run("architecture.updateStair", O(("id", stair), ("railingSides", "both")));
        var cwType = s.Id("architecture.createCurtainWallType", O(("name", "CW"), ("spec", CurtainSpec.Default.ToJson())));
        var curtain = s.Id("architecture.addCurtainWall", O(("storeyId", s.Storey), ("typeId", cwType), ("x1", 0), ("y1", 10), ("x2", 6), ("y2", 10), ("height", 3)));
        s.Run("architecture.updateCurtainWallType", O(("id", cwType), ("spec", O(("u", O(("mode", "count"), ("count", 5))), ("v", O(("mode", "offsets"), ("offsets", new JsonArray(2.6))))))));
        var colType = s.Id("structure.createColumnType", O(("section", O(("kind", "rectangle"), ("width", 0.3), ("depth", 0.3)))));
        var col = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 9), ("y", 0), ("typeId", colType)));
        s.Run("structure.updateColumn", O(("id", col), ("x", 9.5), ("y", 0.5)));
        var windowType = s.Model.RelatingOf(window, IfcClass.RelDefinesByType)!.Id;
        s.Run("element.setParam", O(("ids", Ids(windowType)), ("pset", "Pset_WindowCommon"), ("name", "FireRating"), ("value", "EI30")));
        var oak = s.Id("material.create", O(("name", "Oak"), ("color", "#a0522d")));
        s.Run("material.delete", O(("id", oak)));
        s.SaveOpen();
        s.IfcRoundTrip(slab, stair, curtain, col, window);
        s.DeleteEach(slab, stair, curtain, col);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Roof_drainage_floor_slopes_and_room_dividers()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var roof = s.Id("architecture.addRoof", O(("storeyId", s.Storey), ("points", Pts((-0.5, -0.5), (6.5, -0.5), (6.5, 4.5), (-0.5, 4.5)))));
        var pipes = (JsonArray)s.Run("architecture.makeDownpipes", O(("id", roof)))!["ids"]!;
        var floor = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        s.Run("architecture.addFloorSlope", O(("id", floor), ("kind", "edge"), ("edge", 0), ("grade", "5%"), ("fall", "in")));
        var divider = s.Run("architecture.addRoomDivider", O(("storeyId", s.Storey), ("kind", "line"), ("points", Pts((3, 0.1), (3, 3.9)))));
        var a = s.Id("architecture.addRoom", O(("storeyId", s.Storey), ("x", 1.5), ("y", 2), ("name", "A")));
        var b = s.Id("architecture.addRoom", O(("storeyId", s.Storey), ("x", 4.5), ("y", 2), ("name", "B")));
        s.Run("architecture.updateRoom", O(("id", a), ("stampX", 1), ("stampY", 3)));
        var schedule = s.Id("architecture.createSchedule", O(("kind", "quantities")));
        s.Run("architecture.updateRoof", O(("id", roof), ("attrs", O(("shape", "hip")))));
        s.Run("architecture.updateWall", O(("id", walls[1]), ("x1", 7), ("y1", 0), ("x2", 7), ("y2", 4)));
        s.SaveOpen();
        s.IfcRoundTrip(roof, floor, a, b);
        s.DeleteEach(a, floor, roof, schedule);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Drawings_edited_copied_and_placed()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var plan = s.Id("view.create", O(("kind", "plan"), ("storeyId", s.Storey), ("name", "Plan"), ("scale", 100)));
        var line = (string)s.Run("drafting.draw", O(("viewId", plan), ("shape", O(("type", "line"), ("a", new JsonArray(-1, 0.1)), ("b", new JsonArray(4, 0.1))))))!["ids"]![0]!;
        s.Run("drafting.updateDraft", O(("id", line), ("shape", O(("type", "line"), ("a", new JsonArray(-1, 0.3)), ("b", new JsonArray(5, 0.3))))));
        s.Run("drafting.addDimension", O(("viewId", plan), ("a", new JsonArray(0, 0)), ("b", new JsonArray(6, 0)), ("at", new JsonArray(3, -1))));
        s.Run("view.setCrop", O(("id", plan), ("on", true), ("min", new JsonArray(-1, -1)), ("max", new JsonArray(11, 5))));
        var callout = s.Run("view.callout", O(("viewId", plan), ("min", new JsonArray(-0.5, -0.5)), ("max", new JsonArray(1.5, 1))))!;
        var copy = s.Run("view.duplicate", O(("id", plan), ("withDetailing", true)))!;
        var sheet = s.Id("sheet.create", O(("name", "Plan"), ("number", "A-101"), ("paper", "A3")));
        var vp = s.Run("sheet.addViewport", O(("id", sheet), ("viewId", plan), ("x", 150), ("y", 120)))!;
        var sheet2 = s.Id("sheet.duplicate", O(("id", sheet)));
        s.Run("sheet.titleBlock", O(("id", sheet), ("fields", O(("drawnBy", "IC"), ("date", "28.12.2026")))));
        // What the plan shows changes under the sheet.
        s.Run("architecture.updateWall", O(("id", walls[0]), ("x1", 0), ("y1", 0), ("x2", 7), ("y2", 0)));
        if ((string?)vp["id"] is { } viewport) s.Run("sheet.removeViewport", O(("id", sheet), ("viewportId", viewport)));
        s.SaveOpen();
        s.DeleteEach(line, sheet2, sheet);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Site_works_piles_and_loads()
    {
        var s = new InvariantSweep(() => [new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.SiteWorks.SiteWorksModule(), new Lapin.Analysis.AnalysisModule(), new Lapin.Phases.PhasesModule()]);
        var slab = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        var scaffold = s.Run("sitework.addScaffold", O(("points", Pts((0, -2), (10, -2))), ("height", 6)));
        var formwork = s.Run("sitework.addFormwork", O(("hostIds", Ids(slab))));
        var cap = s.Run("structure.addPileCap", O(("storeyId", s.Storey), ("x", 20), ("y", 0), ("columns", 2), ("rows", 1)));
        var beam = s.Id("structure.addBeam", O(("storeyId", s.Storey), ("x1", 0), ("y1", 8), ("x2", 5), ("y2", 8)));
        s.Run("analysis.addPointLoad", O(("storeyId", s.Storey), ("at", new JsonArray(2.5, 8)), ("z", 2.85), ("value", 15), ("direction", "down")));
        s.Run("phases.addPhase", O(("name", "Later")));
        s.Run("phases.assign", O(("ids", Ids(beam)), ("created", "existing")));
        s.Run("architecture.updateSlab", O(("id", slab), ("offset", 0.2)));
        s.SaveOpen();
        // A formwork whose element is deleted stays and says „The element this formwork was on is gone.” (Formwork.Geometry): by design.
        s.Kept.Add(".host");
        s.DeleteEach(beam, slab);
        s.UndoEverything();
        s.Done();
    }

    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string? IdOf(JsonNode? r, string key = "id") => (string?)r?[key];

    [Fact]
    public void Studio_shapes_from_sketches_and_cages()
    {
        var s = new InvariantSweep(Solids) { FreshEvery = 8 };
        var plan = s.Id("view.create", O(("kind", "plan"), ("storeyId", s.Storey)));
        string Draw(JsonObject shape) => (string)s.Run("drafting.draw", O(("viewId", plan), ("shape", shape)))!["ids"]![0]!;
        var outline = Draw(Rect(0, 0, 4, 3));
        var thick = IdOf(s.Try("studio.box", O(("profileId", outline), ("thickness", 0.2), ("height", 2))));
        var low = Draw(Rect(10, 0, 12, 2));
        var cube = s.Id("studio.extrude", O(("profileId", low), ("depth", 1)));
        s.Try("studio.pushPull", O(("id", cube), ("point", J3(12, 1, 0.2)), ("normal", J3(1, 0, 0)), ("distance", 0.3)));
        var halves = s.Try("studio.split", O(("id", cube), ("point", J3(11, 0, 0)), ("normal", J3(1, 0, 0))));
        var sheet = IdOf(s.Try("studio.subdCreate", O(("shape", "box"), ("at", J3(20, 3, 0)))));
        if (sheet != null) s.Try("studio.subdEdit", O(("id", sheet), ("vertices", new JsonArray(0)), ("translate", J3(0, 0, -0.2))));
        var wedge = s.Id("studio.primitive", O(("shape", "wedge"), ("at", new JsonArray(40, 0)), ("width", 4), ("length", 0.3), ("height", 2)));
        s.Try("studio.place", O(("id", wedge), ("at", J3(42, 0, 2))));
        s.Try("element.update", O(("id", wedge), ("attrs", O(("height", 2.5)))));
        MovedAndBack(s, "a wedge", wedge);
        // Last among them: every step after it builds it afresh.
        var dome = IdOf(s.Try("studio.addDome", O(("at", new JsonArray(30.0, 0.0)), ("storeyId", s.Storey), ("spec", O(("frequency", 1))))));
        if (dome != null) MovedAndBack(s, "a dome", dome);
        s.SaveOpen();
        s.IfcRoundTrip([.. new[] { thick, sheet, dome, wedge }.OfType<string>()]);
        s.Kept.Add(".profile");
        s.DeleteEach([.. new[] { thick, sheet, dome, wedge }.OfType<string>()]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Terrain_shaped_and_what_lies_on_it()
    {
        var s = new InvariantSweep(Site);
        var t = s.Id("civil.addFlatTerrain", O(("x1", -20), ("y1", -20), ("x2", 40), ("y2", 40), ("elevation", 0)));
        s.Try("civil.addTerrainPoint", O(("id", t), ("x", 15), ("y", 15), ("z", 2.0)));
        var pad = IdOf(s.Try("civil.addPlatform", O(("terrainId", t), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4))), ("elevation", -1))));
        s.Try("civil.addSpot", O(("x", 10.5), ("y", 10.5), ("terrainId", t)));
        s.Try("civil.addSlope", O(("id", t), ("x1", 5), ("y1", 5), ("x2", 25), ("y2", 5)));
        var ditch = IdOf(s.Try("civil.addDitch", O(("points", Pts((0, 20), (20, 20), (20, 30))), ("depth", 0.5), ("bottomWidth", 0.4), ("slope", 1))));
        var kerb = IdOf(s.Try("civil.addKerb", O(("points", Pts((0, -10), (20, -10))))));
        var man = IdOf(s.Try("civil.addEntourage", O(("storeyId", s.Storey), ("kind", "man"), ("x", 0), ("y", 10))));
        var zone = IdOf(s.Try("civil.addPlanting", O(("points", Pts((25, 25), (35, 25), (35, 35), (25, 35))), ("seed", 7))));
        var paving = s.Id("civil.addHardscape", O(("points", Pts((5, -5), (8, -5), (8, -2), (5, -2)))));
        // The ground under them changes.
        s.Try("civil.addTerrainPoint", O(("id", t), ("x", 6), ("y", -3), ("z", 1.0)));
        if (pad != null) MovedAndBack(s, "a platform", pad);
        s.SaveOpen();
        s.IfcRoundTrip([.. new[] { pad, ditch, kerb, paving }.OfType<string>()]);
        // A kerb drawn on a terrain that is deleted follows the terrain under it (LineProfiles): by design.
        s.Kept.Add(".terrain");
        s.DeleteEach([.. new[] { pad, ditch, kerb, man, zone, paving, t }.OfType<string>()]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Electrical_circuits_fans_and_carriers()
    {
        var s = new InvariantSweep(Services) { FreshEvery = 8 };
        var walls = Room(s);
        var power = s.Id("mep.createSystem", O(("service", Lapin.Mep.Services.Electrical)));
        var board = IdOf(s.Try("mep.placeNode", O(("systemId", power), ("role", "panel"), ("x", 5), ("y", 0.3))));
        var light = IdOf(s.Try("mep.placeNode", O(("systemId", power), ("role", "light"), ("x", 3), ("y", 2))));
        var outlet = IdOf(s.Try("mep.placeNode", O(("systemId", power), ("role", "outlet"), ("x", 1), ("y", 0.3))));
        var trunk = IdOf(s.Try("mep.drawRun", O(("systemId", power), ("points", Pts((5, 0.3), (3, 0.3), (3, 2))))));
        if (trunk != null && light != null) s.Try("mep.createCircuit", O(("systemId", power), ("name", "Lights"), ("ids", Ids(trunk, light))));
        var fan = IdOf(s.Try("mep.placeFan", O(("storeyId", s.Storey), ("x", 2), ("y", 0.12))));
        var tray = IdOf(s.Try("mep.drawCarrier", O(("storeyId", s.Storey), ("points", Pts((0.5, 3.5), (5.5, 3.5))))));
        var set = s.Try("mep.placeSystem", O(("service", Lapin.Mep.Services.ColdWater), ("storeyId", s.Storey), ("x", 1), ("y", 1)));
        s.Run("architecture.updateWall", O(("id", walls[0]), ("x1", 0), ("y1", -1), ("x2", 6), ("y2", -1)));
        if (trunk != null) MovedAndBack(s, "a cable", trunk);
        s.SaveOpen();
        s.IfcRoundTrip([.. new[] { board, light, outlet, fan, tray }.OfType<string>()]);
        s.DeleteEach([.. new[] { light, trunk, board, outlet, fan, tray }.OfType<string>()]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Steel_holes_timber_floors_and_kitchens()
    {
        var s = new InvariantSweep(() => [new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.Steel.SteelModule(), new Lapin.Wood.WoodModule(), new Lapin.Furniture.FurnitureModule(), new Lapin.Transport.TransportModule()]);
        var member = s.Id("steel.addMember", O(("storeyId", s.Storey), ("x1", 0), ("y1", 10), ("z1", 1), ("x2", 5), ("y2", 10), ("z2", 1)));
        s.Try("steel.addHoles", O(("id", member), ("station", 1.0), ("count", 2), ("pitch", 0.07), ("diameter", 0.022)));
        var column = s.Id("steel.addMember", O(("storeyId", s.Storey), ("x1", 0), ("y1", 10), ("z1", 0), ("x2", 0), ("y2", 10), ("z2", 3)));
        var walls = Room(s);
        var slab = s.Id("architecture.addSlab", O(("storeyId", s.Storey), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4)))));
        s.Try("wood.setFloorJoists", O(("id", s.Model.RelatingOf(slab, IfcClass.RelDefinesByType)!.Id), ("spec", Lapin.Wood.JoistSpec.Default.ToJson())));
        s.Try("wood.setClt", O(("id", Walls.TypeOf(s.Model, walls[0])!.Id), ("spec", Lapin.Wood.CltSpec.Wall.ToJson())));
        var kitchenType = IdOf(s.Try("furniture.createType", O(("kind", "kitchen"), ("layout", "one-wall"), ("spec", new JsonObject()))));
        var kitchen = kitchenType == null ? null : IdOf(s.Try("furniture.kitchen", O(("storeyId", s.Storey), ("typeId", kitchenType), ("x1", 0.4), ("y1", 3.6), ("x2", 3.4), ("y2", 3.6))));
        var tableType = s.Id("furniture.createType", O(("kind", "table"), ("name", "Round"), ("spec", O(("shape", "round"), ("base", "pedestal"), ("width", 1.1)))));
        var table = s.Id("furniture.place", O(("storeyId", s.Storey), ("typeId", tableType), ("x", 4), ("y", 1.5), ("against", false)));
        s.Try("furniture.chairsAround", O(("tableId", table)));
        var upper = s.Id("storey.create", []);
        var escalator = IdOf(s.Try("transport.placeEscalator", O(("storeyId", s.Storey), ("x", 20), ("y", 0), ("x2", 25), ("y2", 0), ("style", "escalator-800"))));
        s.Run("architecture.updateWall", O(("id", walls[1]), ("x1", 6.5), ("y1", 0), ("x2", 6.5), ("y2", 4)));
        MovedAndBack(s, "a table with its chairs", table);
        s.SaveOpen();
        s.IfcRoundTrip([.. new[] { member, column, slab, kitchen, table, escalator }.OfType<string>()]);
        s.DeleteEach([.. new[] { member, slab, kitchen, table, escalator, walls[0] }.OfType<string>()]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Project_data_without_bodies()
    {
        var s = new InvariantSweep(() => [new ArchitectureModule(), new DraftingModule(), new Lapin.Phases.PhasesModule(), new Lapin.Options.OptionsModule(), new Lapin.Planning.PlanningModule(), new Lapin.Cost.CostModule()]);
        var walls = Room(s);
        s.Try("hatch.create", O(("name", "UFH"), ("units", "model"), ("tile", O(("width", 100), ("height", 100), ("lines", new JsonArray(new JsonArray(0, 0, 100, 0)))))));
        var symbol = IdOf(s.Try("symbols.create", O(("name", "Mark"), ("def", O(("scale", "model"), ("items", new JsonArray(O(("type", "rect"), ("x", -0.1), ("y", 0), ("w", 0.2), ("h", 0.2)))))))));
        s.Try("classification.create", O(("name", "Keynotes")));
        s.Try("cost.createEstimate", []);
        var task = IdOf(s.Try("planning.addTask", O(("name", "Walls"), ("duration", 5))));
        var scheme = IdOf(s.Try("architecture.createAreaScheme", O(("name", "Rentable"))));
        s.Try("architecture.createColorScheme", O(("name", "Departments"), ("by", "department")));
        var set = s.Try("options.createSet", O(("name", "Entrance"), ("options", new JsonArray("A", "B"))));
        if (IdOf(set) is { } setId) s.Try("options.add", O(("ids", Ids(walls[3])), ("setId", setId), ("copies", true)));
        s.Try("phases.addPhase", O(("name", "Later")));
        s.Try("phases.assign", O(("ids", Ids(walls[0])), ("created", "existing")));
        s.Try("project.setInfo", O(("name", "Sweep")));
        s.Try("project.setParameter", O(("key", "clear"), ("type", "number"), ("value", 2.4)));
        s.Try("element.rename", O(("id", walls[1]), ("name", "Party wall")));
        s.Try("element.pin", O(("ids", Ids(walls[1])), ("pinned", true)));
        s.Try("element.setMark", O(("ids", Ids(walls[2])), ("mark", "W-7")));
        s.SaveOpen();
        s.DeleteEach(walls[0], walls[2]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Walls_split_copied_mirrored_and_turned_with_what_they_host()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var door = s.Id("architecture.addDoor", O(("wallId", walls[0]), ("along", 1.5)));
        var window = s.Id("architecture.addWindow", O(("wallId", walls[0]), ("along", 4.5)));
        var shade = s.Id("architecture.addSunshade", O(("hostId", window), ("kind", "shutter")));
        var plan = s.Id("view.create", O(("kind", "plan"), ("storeyId", s.Storey)));
        s.Run("drafting.addTag", O(("viewId", plan), ("element", door), ("field", "name"), ("at", new JsonArray(1.5, -1))));
        // Split between the door and the window: each part keeps its own.
        s.Try("element.split", O(("id", walls[0]), ("at", new JsonArray(3, 0))));
        s.Try("element.transform", O(("ids", Ids(walls[2])), ("op", "copy"), ("by", new JsonArray(0, 6))));
        s.Try("element.transform", O(("ids", Ids(walls)), ("op", "mirror"), ("a", new JsonArray(10, 0)), ("b", new JsonArray(10, 1)), ("copy", true)));
        s.Try("element.transform", O(("ids", Ids(walls[1])), ("op", "rotate"), ("center", new JsonArray(6, 0)), ("angle", 30)));
        s.Try("element.transform", O(("ids", Ids(walls[1])), ("op", "rotate"), ("center", new JsonArray(6, 0)), ("angle", -30)));
        s.Try("element.setAutoJoin", O(("ids", Ids(walls[3])), ("start", false)));
        var upper = s.Id("storey.create", []);
        s.Try("element.copyToStoreys", O(("ids", Ids(walls)), ("storeyIds", Ids(upper))));
        s.Try("element.moveToStorey", O(("ids", Ids(walls[2])), ("storeyId", upper)));
        s.Try("storey.createMany", O(("heights", new JsonArray(3, 3))));
        s.Try("storey.update", O(("id", upper), ("height", 3.3)));
        s.SaveOpen();
        s.IfcRoundTrip(walls[0], door, window);
        s.Kept.UnionWith([".element"]);
        s.DeleteEach(walls[0], walls[1]);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Arrays_of_every_kind_and_unique_components()
    {
        var s = new InvariantSweep(Building);
        var col = s.Id("structure.addColumn", O(("storeyId", s.Storey), ("x", 0), ("y", 0)));
        var polar = s.Try("element.array", O(("ids", Ids(col)), ("kind", "polar"), ("count", 6), ("angle", 360), ("center", new JsonArray(3, 0))));
        if (IdOf(polar, "array") is { } ring)
        {
            s.Try("array.update", O(("id", ring), ("count", 4)));
            s.Try("array.explode", O(("id", ring)));
        }
        var a = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 20), ("y1", 0), ("x2", 24), ("y2", 0)));
        var b = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 24), ("y1", 0), ("x2", 24), ("y2", 3)));
        s.Run("architecture.addWindow", O(("wallId", a), ("along", 2)));
        var group = s.Id("group.create", O(("ids", Ids(a, b))));
        var row = s.Try("element.array", O(("ids", Ids(group)), ("count", 3), ("step", new JsonArray(0, 8, 0))));
        if (IdOf(row, "array") is { } rows) s.Try("array.update", O(("id", rows), ("step", new JsonArray(0, 9, 0))));
        // The source edited: every copy follows.
        s.Run("architecture.updateWall", O(("id", a), ("x1", 20), ("y1", 0), ("x2", 25), ("y2", 0)));
        var c = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 40), ("y1", 0), ("x2", 44), ("y2", 0)));
        var made = s.Run("component.make", O(("ids", Ids(c)), ("kind", "unit"), ("name", "Flat A")))!;
        var twin = s.Try("element.transform", O(("ids", Ids((string)made["id"]!)), ("op", "copy"), ("by", new JsonArray(0, 6))));
        s.Run("architecture.updateWall", O(("id", c), ("x1", 40), ("y1", 0), ("x2", 45), ("y2", 0)));
        s.Try("component.makeUnique", O(("id", (string)made["id"]!)));
        s.SaveOpen();
        s.DeleteEach(a, c);
        s.UndoEverything();
        s.Done();
    }

    [Fact]
    public void Rooms_areas_and_finishes()
    {
        var s = new InvariantSweep(Building);
        var walls = Room(s);
        var mid = s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 3), ("y1", 0), ("x2", 3), ("y2", 4)));
        var door = s.Id("architecture.addDoor", O(("wallId", mid), ("along", 2)));
        var a = s.Id("architecture.addRoom", O(("storeyId", s.Storey), ("x", 1.5), ("y", 2), ("name", "Kitchen")));
        var b = s.Id("architecture.addRoom", O(("storeyId", s.Storey), ("x", 4.5), ("y", 2), ("name", "Living")));
        var area = IdOf(s.Try("architecture.addArea", O(("storeyId", s.Storey), ("scheme", "gross"), ("points", Pts((0, 0), (6, 0), (6, 4), (0, 4))))));
        var ceiling = s.Id("architecture.addCeiling", O(("storeyId", s.Storey), ("points", Pts((0, 0), (3, 0), (3, 4), (0, 4)))));
        // The wall between them moves: both rooms follow.
        s.Run("architecture.updateWall", O(("id", mid), ("x1", 2.5), ("y1", 0), ("x2", 2.5), ("y2", 4)));
        // And goes: one room where there were two.
        s.DeleteEach(mid);
        s.Run("element.update", O(("id", a), ("attrs", O(("function", "Kitchen")))));
        s.SaveOpen();
        s.IfcRoundTrip(a, b, ceiling);
        s.DeleteEach([.. new[] { a, area, ceiling }.OfType<string>()]);
        s.UndoEverything();
        s.Done();
    }
}
