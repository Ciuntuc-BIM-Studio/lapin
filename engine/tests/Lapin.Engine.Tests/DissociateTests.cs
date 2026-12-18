using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;
using static Lapin.Engine.Tests.PlaneHostTests;

namespace Lapin.Engine.Tests;

/// <summary>
/// Dissociate and Re-host (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802; benlungu's hybrid): drafts and solids
/// let go of their plane move onto a free plane of their own at the same place in the world (unlisted, one per plane let go
/// together), so moving the old plane, or its host, leaves them; re-hosted onto a plane they lie on (within 1 mm and 0.1°) they
/// follow it again; off it, refused with the distance, or projected onto it. Each one undo step; ids kept.
/// </summary>
public class DissociateTests
{
    static (Fixture F, string Wall, string Plane, string Sketch, string Solid) Hosted()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.1 }));
        return (f, wall, plane, sq, solid);
    }

    [Fact]
    public void Let_go_keeps_the_solid_where_it_is_and_it_stops_following()
    {
        var (f, wall, plane, sq, solid) = Hosted();
        var at = FirstWorld(f, sq);
        var (lo0, hi0) = f.Bounds(solid);
        var r = f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid) })!;
        var free = f.Model.Get(f.Model.Get(sq)!.Str("viewId")!)!;
        Assert.NotEqual(plane, free.Id);
        Assert.True(free.Bool(PlaneHosts.FreeKey));
        Assert.Null(free.Attrs[PlaneHosts.HostKey]);
        Assert.Equal(free.Id, (string)r["planes"]![0]!);
        // Nothing moved in the world; the ids are the same.
        Near(at, FirstWorld(f, sq));
        Near(lo0, f.Bounds(solid).Min);
        Near(hi0, f.Bounds(solid).Max);
        Assert.NotNull(f.Model.Get(solid));
        // The wall moved: its plane follows, the solid let go stays.
        f.Run("element.transform", new JsonObject { ["ids"] = PlaneHostTests.Ids(wall), ["op"] = "move", ["by"] = J(1, 0) });
        Near(lo0, f.Bounds(solid).Min);
        Assert.Empty(Lapin.Drafting.Cad.Drafts.On(f.Model, plane));
        // One undo each: the move, then the let go (the sketch back on the face's plane).
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(plane, f.Model.Get(sq)!.Str("viewId"));
        Assert.Null(f.Model.Get(free.Id));
    }

    [Fact]
    public void A_sketch_let_go_goes_with_its_holes_and_the_free_plane_is_unlisted()
    {
        var (f, _, plane, sq, solid) = Hosted();
        var hole = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plane, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(0.5, 0.25), ["r"] = 0.1 },
        })!["ids"]![0]!;
        var other = Rect(f, plane, 3, 0);
        // The profile picked alone takes its solid's whole sketch (the hole), not the other shape.
        f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(sq) });
        var free = f.Model.Get(sq)!.Str("viewId");
        Assert.Equal(free, f.Model.Get(hole)!.Str("viewId"));
        Assert.Equal(plane, f.Model.Get(other)!.Str("viewId"));
        Assert.NotNull(f.Session.Geometry(solid));
        // A plane let go is not one the user picks from: Purge leaves it while something lies on it.
        Assert.DoesNotContain(RefPlanes.Unused(f.Model), v => v.Id == free);
    }

    [Fact]
    public void Re_host_within_a_millimetre_and_it_follows_again()
    {
        var (f, wall, plane, sq, solid) = Hosted();
        f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid) });
        var (lo0, _) = f.Bounds(solid);
        f.Run("studio.rehost", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid), ["planeId"] = plane });
        Assert.Equal(plane, f.Model.Get(sq)!.Str("viewId"));
        Near(lo0, f.Bounds(solid).Min);
        f.Run("element.transform", new JsonObject { ["ids"] = PlaneHostTests.Ids(wall), ["op"] = "move", ["by"] = J(1, 0) });
        Near(lo0 + new Vec3(1, 0, 0), f.Bounds(solid).Min);
    }

    [Fact]
    public void Re_host_off_the_plane_is_refused_with_the_distance_or_projected()
    {
        var f = F();
        var low = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(J3(0, 0, 0.5), J3(1, 0, 0.5), J3(0, 1, 0.5)) }));
        var high = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(J3(0, 0, 3.7), J3(1, 0, 3.7), J3(0, 1, 3.7)) }));
        var sq = Rect(f, low, 2, 2);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.2 }));
        var (lo0, _) = f.Bounds(solid);
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.rehost", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid), ["planeId"] = high }));
        Assert.Contains("3.2 m", ex.Message);
        Assert.Equal(low, f.Model.Get(sq)!.Str("viewId"));
        f.Run("studio.rehost", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid), ["planeId"] = high, ["project"] = true });
        Assert.Equal(high, f.Model.Get(sq)!.Str("viewId"));
        // Projected along the plane's normal: the solid moved up 3.2 m, nothing else.
        Near(lo0 + new Vec3(0, 0, 3.2), f.Bounds(solid).Min, 1e-6);
        // A plane turned away from the sketch: refused, even with project.
        var upright = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["point"] = J3(0, 0, 0), ["normal"] = J3(0, -1, 0) }));
        Assert.Throws<CommandException>(() => f.Run("studio.rehost", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid), ["planeId"] = upright, ["project"] = true }));
    }

    [Fact]
    public void Re_host_onto_a_face_makes_its_hosted_plane()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var y = SouthY(f, wall);
        // Drawn on a plane lying on the wall's south face, not hosted.
        var loose = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["point"] = J3(0, y, 0), ["normal"] = J3(0, -1, 0) }));
        var sq = Rect(f, loose, 1, 1);
        var at = FirstWorld(f, sq);
        f.Run("studio.rehost", new JsonObject { ["ids"] = PlaneHostTests.Ids(sq), ["face"] = new JsonObject { ["id"] = wall, ["point"] = J3(2, y, 1), ["normal"] = J3(0, -1, 0) } });
        var now = f.Model.Get(f.Model.Get(sq)!.Str("viewId")!)!;
        Assert.Equal(wall, (string)now.Attrs[PlaneHosts.HostKey]!["id"]!);
        Near(at, FirstWorld(f, sq));
        f.Run("element.transform", new JsonObject { ["ids"] = PlaneHostTests.Ids(wall), ["op"] = "move", ["by"] = J(0, 1) });
        Near(at + new Vec3(0, 1, 0), FirstWorld(f, sq));
    }

    [Fact]
    public void Dissociate_on_a_plane_lets_the_plane_go_of_its_face()
    {
        var (f, wall, plane, sq, _) = Hosted();
        var at = FirstWorld(f, sq);
        f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(plane) });
        Assert.Null(f.Model.Get(plane)!.Attrs[PlaneHosts.HostKey]);
        f.Run("element.transform", new JsonObject { ["ids"] = PlaneHostTests.Ids(wall), ["op"] = "move", ["by"] = J(1, 0) });
        Near(at, FirstWorld(f, sq));
        // Nothing hosted selected: said.
        Assert.Throws<CommandException>(() => f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(wall) }));
    }

    [Fact]
    public void Constraints_among_the_shapes_let_go_go_with_them()
    {
        var (f, _, plane, sq, solid) = Hosted();
        var c = (string)f.Run("studio.addConstraint", new JsonObject
        {
            ["kind"] = "horizontal", ["refs"] = new JsonArray(new JsonObject { ["shape"] = sq, ["part"] = "edge:0" }),
        })!["id"]!;
        f.Run("studio.dissociate", new JsonObject { ["ids"] = PlaneHostTests.Ids(solid) });
        var free = f.Model.Get(sq)!.Str("viewId")!;
        Assert.Contains(SketchConstraints.ListOf(SketchConstraints.CarrierOf(f.Model, free)), x => (string)x["id"]! == c);
        Assert.DoesNotContain(SketchConstraints.ListOf(SketchConstraints.CarrierOf(f.Model, plane)), x => (string)x["id"]! == c);
    }

    [Fact]
    public void A_guest_who_edits_may_let_go_and_host()
    {
        foreach (var command in new[] { "studio.dissociate", "studio.rehost", "view.hostPlane" })
        {
            Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", new JsonObject { ["command"] = command, ["args"] = new JsonObject() }, "editor"));
            Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", new JsonObject { ["command"] = command, ["args"] = new JsonObject() }, "viewer"));
        }
    }
}
