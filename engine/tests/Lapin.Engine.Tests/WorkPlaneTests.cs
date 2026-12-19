using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The work plane (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801): a plane made by picking a face, by three
/// points, from a view or the world's is found again rather than made twice (<c>view.create {reuse}</c>, the one rule
/// <c>studio.onFace</c> keeps); <c>view.planeAt</c> says which plane a first point would take; an elevation's plane is read
/// where it is drawn, fixed or not; Purge unused planes removes only the planes nothing is drawn on, locked to or shown by.
/// </summary>
public class WorkPlaneTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static JsonArray Ids(params string[] ids) => [.. ids.Select(x => (JsonNode)x)];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static List<Entity> Planes(Fixture f) => f.Model.OfClass(Views.Class).Where(v => v.Str("kind") == RefPlanes.Kind).ToList();

    /// <summary>A 2 × 2 × 2 cube at the origin, extruded from a square drawn on the storey's plan.</summary>
    static string Cube(Fixture f)
    {
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var sq = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 2), J(0, 2)), ["closed"] = true },
        })!["ids"]![0]!;
        return Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 2 }));
    }

    static JsonObject Pick(string element, JsonArray point, JsonArray normal) =>
        new() { ["kind"] = "plane", ["reuse"] = true, ["elementId"] = element, ["point"] = point, ["normal"] = normal };

    [Fact]
    public void Picking_the_same_face_twice_gives_one_plane()
    {
        var f = F();
        var cube = Cube(f);
        var first = f.Run("view.create", Pick(cube, J3(2, 0.5, 0.5), J3(1, 0, 0)))!;
        Assert.Null(first["reused"]);
        Assert.Equal("east face", ((string)first["name"]!).Split(", ")[^1]);
        Assert.Equal(cube, f.Model.Get(Id(first))!.Str(RefPlanes.OnFaceKey));
        // Elsewhere on the same face, and a hair off it (a mesh's rounding): the same plane, nothing made.
        var second = f.Run("view.create", Pick(cube, J3(2.00003, 1.5, 1.2), J3(1, 0, 0)))!;
        Assert.Equal(Id(first), Id(second));
        Assert.True((bool)second["reused"]!);
        // Studio's draw on face keeps the same plane for that face.
        var onFace = f.Run("studio.onFace", new JsonObject { ["id"] = cube, ["point"] = J3(2, 1, 1), ["normal"] = J3(1, 0, 0) })!;
        Assert.Equal(Id(first), (string)onFace["planeId"]!);
        Assert.Single(Planes(f));
        // The other face of the cube: a plane of its own.
        var north = f.Run("view.create", Pick(cube, J3(1, 2, 1), J3(0, 1, 0)))!;
        Assert.NotEqual(Id(first), Id(north));
        Assert.Equal(2, Planes(f).Count);
        // The reuse made no undo step: one undo takes the north plane away, the next the east one.
        f.Session.Undo();
        Assert.Single(Planes(f));
        f.Session.Undo();
        Assert.Empty(Planes(f));
    }

    [Fact]
    public void Picking_a_walls_named_face_twice_gives_one_plane_on_the_face_exactly()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var faces = f.Session.Query("core.faces", new JsonObject { ["id"] = wall })!.AsArray().Select(x => x!.AsObject()).ToList();
        var south = faces.First(x => !(bool)x["edge"]! && Json.Number(x["normal"]![1]) is < -0.99);
        var y = (double)south["outline"]![0]![1]!;
        // Picked with a triangle's slightly tilted normal and a point a little off: the face's own plane.
        var a = Id(f.Run("view.create", Pick(wall, J3(1, y + 0.00002, 1), J3(0.001, -1, 0))));
        var b = Id(f.Run("view.create", Pick(wall, J3(4, y - 0.00004, 2.5), J3(0, -1, 0.002))));
        Assert.Equal(a, b);
        var p = RefPlanes.Of(f.Model.Get(a)!);
        Assert.Equal(y, p.Origin.Y, 9);
        Assert.Equal(-1, p.Normal.Y, 9);
    }

    [Fact]
    public void CPlane_by_three_points_reuses_a_plane_lying_there()
    {
        var f = F();
        var a = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["points"] = new JsonArray(J3(0, 0, 1), J3(1, 0, 1), J3(0, 1, 1)) }));
        var p = RefPlanes.Of(f.Model.Get(a)!);
        Assert.Equal(1, p.Origin.Z, 9);
        Assert.Equal(1, p.Normal.Z, 9);
        // Three other points of the same level plane, turning the same way: the same plane.
        var b = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["points"] = new JsonArray(J3(5, 5, 1), J3(6, 5, 1), J3(5, 7, 1)) }));
        Assert.Equal(a, b);
        // Turning the other way: it faces down, another plane.
        var c = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["points"] = new JsonArray(J3(0, 0, 1), J3(0, 1, 1), J3(1, 0, 1)) }));
        Assert.NotEqual(a, c);
        // Without reuse, view.create makes a plane each time, as before (scripts keep their meaning).
        var d = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(J3(0, 0, 1), J3(1, 0, 1), J3(0, 1, 1)) }));
        Assert.NotEqual(a, d);
    }

    [Fact]
    public void CPlane_by_view_reads_an_elevation_where_it_is_drawn_without_fixing_it()
    {
        var f = F();
        f.Wall(0, 0, 6, 0, height: 3);
        var south = Id(f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" }));
        Assert.Null(Views.ElevationPlane(f.Model.Get(south)!));
        var r = f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["fromView"] = south })!;
        var p = RefPlanes.Of(f.Model.Get(Id(r))!);
        // Standing, facing the viewer (south: −y), at the front of the model.
        Assert.Equal(-1, p.Normal.Y, 9);
        Assert.Equal(0, p.Normal.Z, 9);
        // Asking does not fix the elevation's own plane: Studio fixes it at the first solid, as before.
        Assert.Null(Views.ElevationPlane(f.Model.Get(south)!));
        // The same view's plane again: the same reference plane.
        Assert.Equal(Id(r), Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["fromView"] = south })));
        // A plan's: its level; with an offset, parallel to it.
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var up = RefPlanes.Of(f.Model.Get(Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["fromView"] = plan, ["offset"] = 1.2 })))!);
        Assert.Equal(1.2, up.Origin.Z, 9);
        Assert.Equal(1, up.Normal.Z, 9);
    }

    [Fact]
    public void CPlane_world_front_and_right_are_planes_through_the_origin()
    {
        var f = F();
        var front = f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["name"] = "Front", ["point"] = J3(0, 0, 0), ["normal"] = J3(0, -1, 0) })!;
        Assert.Equal("Front", f.Model.Get(Id(front))!.Name);
        var p = RefPlanes.Of(f.Model.Get(Id(front))!);
        Assert.Equal(-1, p.Normal.Y, 9);
        Assert.Equal(0, p.Origin.Y, 9);
        var right = RefPlanes.Of(f.Model.Get(Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["name"] = "Right", ["point"] = J3(0, 0, 0), ["normal"] = J3(1, 0, 0) })))!);
        Assert.Equal(1, right.Normal.X, 9);
        // Front again: the same plane, its name kept.
        var again = f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["name"] = "Front", ["point"] = J3(3, 0, 2), ["normal"] = J3(0, -1, 0) })!;
        Assert.Equal(Id(front), Id(again));
        Assert.Equal(2, Planes(f).Count);
    }

    [Fact]
    public void PlaneAt_says_the_plane_a_first_point_takes()
    {
        var f = F();
        var cube = Cube(f);
        var before = f.Session.Query("view.planeAt", new JsonObject { ["point"] = J3(2, 1, 1), ["normal"] = J3(1, 0, 0), ["elementId"] = cube })!;
        Assert.Null((string?)before["id"]);
        Assert.Equal("face", (string)before["kind"]!);
        Assert.EndsWith("east face", (string)before["name"]!);
        Assert.Equal(2, (double)before["plane"]!["x"]!, 9);
        var made = Id(f.Run("view.create", Pick(cube, J3(2, 1, 1), J3(1, 0, 0))));
        var after = f.Session.Query("view.planeAt", new JsonObject { ["point"] = J3(2, 0.2, 1.8), ["normal"] = J3(1, 0, 0), ["elementId"] = cube })!;
        Assert.Equal(made, (string)after["id"]!);
        // In empty space (no face): the storey's level.
        var level = f.Session.Query("view.planeAt", new JsonObject { ["point"] = J3(10, 10, 0) })!;
        Assert.Equal("level", (string)level["kind"]!);
        Assert.Equal(f.Storey, (string)level["storeyId"]!);
    }

    [Fact]
    public void Purge_keeps_the_planes_something_is_drawn_on_or_locked_to()
    {
        var f = F();
        JsonObject Plane(string name, double y) => new() { ["kind"] = "plane", ["name"] = name, ["point"] = J3(0, y, 0), ["normal"] = J3(0, 1, 0) };
        var drawnOn = Id(f.Run("view.create", Plane("Drawn on", 1)));
        f.Run("drafting.draw", new JsonObject { ["viewId"] = drawnOn, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = J(0, 0), ["b"] = J(1, 1) } });
        var lockedTo = Id(f.Run("view.create", Plane("Locked to", 3)));
        var wall = f.Wall(1, 3, 5, 3);
        f.Run("element.lockTo", new JsonObject { ["ids"] = Ids(wall), ["target"] = new JsonObject { ["kind"] = "plane", ["id"] = lockedTo } });
        var empty = Id(f.Run("view.create", Plane("Empty", 5)));
        var alsoEmpty = Id(f.Run("view.create", Plane("Also empty", 7)));

        var unused = f.Session.Query("view.unusedPlanes", [])!.AsArray().Select(x => (string)x!["id"]!).ToList();
        Assert.Equal([empty, alsoEmpty], unused);

        // Asked to remove one in use with one unused: the unused one goes, the other stays and is said.
        var r = f.Run("view.purgePlanes", new JsonObject { ["ids"] = Ids(drawnOn, empty) })!;
        Assert.Equal([empty], r["removed"]!.AsArray().Select(x => (string)x!).ToList());
        Assert.Equal([drawnOn], r["kept"]!.AsArray().Select(x => (string)x!).ToList());
        Assert.Null(f.Model.Get(empty));
        Assert.NotNull(f.Model.Get(drawnOn));
        Assert.NotNull(f.Model.Get(alsoEmpty));
        // Only planes in use: refused, nothing removed.
        Assert.Throws<CommandException>(() => f.Run("view.purgePlanes", new JsonObject { ["ids"] = Ids(drawnOn, lockedTo) }));
        Assert.NotNull(f.Model.Get(lockedTo));
        // One undo step brings the purged plane back, with its id.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(empty));
    }
}
