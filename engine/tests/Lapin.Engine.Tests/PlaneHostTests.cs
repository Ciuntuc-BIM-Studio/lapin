using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Hosted planes (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802): what is drawn on a reference plane moves with
/// it (as before); a plane made on an element's face is hosted by that face and follows the element when it moves, turns or
/// changes so the face moves (a wall's thickness), in the command's undo step; a face that can no longer be found leaves the
/// plane where it was, said; <c>view.hostPlane</c> lets a plane go and hosts it again. Projects saved before keep their planes free.
/// </summary>
public class PlaneHostTests
{
    internal static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    internal static JsonArray J(double x, double y) => [x, y];
    internal static JsonArray J3(double x, double y, double z) => [x, y, z];
    internal static JsonArray Ids(params string[] ids) => [.. ids.Select(x => (JsonNode)x)];
    internal static string Id(JsonNode? r) => (string)r!["id"]!;

    /// <summary>The wall's south face (its right side, along +x): its y and its outline.</summary>
    internal static double SouthY(Fixture f, string wall)
    {
        var faces = f.Session.Query("core.faces", new JsonObject { ["id"] = wall })!.AsArray().Select(x => x!.AsObject()).ToList();
        var south = faces.First(x => !(bool)x["edge"]! && Json.Number(x["normal"]![1]) is < -0.99);
        return (double)south["outline"]![0]![1]!;
    }

    /// <summary>A plane picked on the wall's south face, as the auto work plane and CPLANE Face make it.</summary>
    internal static string FacePlane(Fixture f, string wall, double x = 1, double z = 1) =>
        Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["elementId"] = wall, ["point"] = J3(x, SouthY(f, wall), z), ["normal"] = J3(0, -1, 0) }));

    /// <summary>A 1 × 0.5 rectangle drafted on a view at (0, 0) of its plane.</summary>
    internal static string Rect(Fixture f, string view, double x = 0, double y = 0) => (string)f.Run("drafting.draw", new JsonObject
    {
        ["viewId"] = view,
        ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(x, y), J(x + 1, y), J(x + 1, y + 0.5), J(x, y + 0.5)), ["closed"] = true },
    })!["ids"]![0]!;

    /// <summary>A drafted shape's first point in the world: its plane's (x, y) taken into the model.</summary>
    internal static Vec3 FirstWorld(Fixture f, string draft)
    {
        var d = f.Model.Get(draft)!;
        var plane = RefPlanes.Of(f.Model.Get(d.Str("viewId")!)!);
        var p = ((Lapin.Drafting.Cad.Polyline)Lapin.Drafting.Cad.Drafts.ShapeOf(d)!).Pts[0];
        return plane.World(p);
    }

    internal static void Near(Vec3 want, Vec3 got, double tol = 1e-6)
    {
        Assert.True((want - got).Length < tol, $"expected {want}, got {got}");
    }

    [Fact]
    public void A_sketch_on_a_reference_plane_moves_with_the_plane_as_before()
    {
        var f = F();
        var plane = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(J3(0, 0, 1), J3(1, 0, 1), J3(0, 1, 1)) }));
        var sq = Rect(f, plane);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.2 }));
        var before = FirstWorld(f, sq);
        var (lo0, _) = f.Bounds(solid);
        f.Run("view.movePlane", new JsonObject { ["id"] = plane, ["by"] = J3(2, 0, 1) });
        Near(before + new Vec3(2, 0, 1), FirstWorld(f, sq));
        var (lo1, _) = f.Bounds(solid);
        Near(lo0 + new Vec3(2, 0, 1), lo1, 1e-6);
        // A plane made through points has no host: nothing it would follow.
        Assert.Null(f.Model.Get(plane)!.Attrs[PlaneHosts.HostKey]);
    }

    [Fact]
    public void A_plane_picked_on_a_walls_face_is_hosted_by_it()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = f.Model.Get(FacePlane(f, wall))!;
        var host = plane.Attrs[PlaneHosts.HostKey]!.AsObject();
        Assert.Equal(wall, (string)host["id"]!);
        Assert.Equal("Face.Right", (string)host["face"]!);
        // Studio's draw on face takes the same plane, and a new face's plane by it is hosted too.
        var top = f.Run("studio.onFace", new JsonObject { ["id"] = wall, ["point"] = J3(3, 0, 3), ["normal"] = J3(0, 0, 1) })!;
        Assert.Equal("Top", (string)f.Model.Get((string)top["planeId"]!)!.Attrs[PlaneHosts.HostKey]!["face"]!);
        // host: false keeps a face's plane free (a script's choice).
        var free = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["reuse"] = true, ["host"] = false, ["elementId"] = wall, ["point"] = J3(0, 0, 1.5), ["normal"] = J3(-1, 0, 0) }));
        Assert.Null(f.Model.Get(free)!.Attrs[PlaneHosts.HostKey]);
    }

    [Fact]
    public void A_face_plane_follows_its_wall_moved_in_one_undo_step()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.1 }));
        var at = FirstWorld(f, sq);
        var (lo0, hi0) = f.Bounds(solid);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "move", ["by"] = J(2, -1) });
        Near(at + new Vec3(2, -1, 0), FirstWorld(f, sq));
        var (lo1, hi1) = f.Bounds(solid);
        Near(lo0 + new Vec3(2, -1, 0), lo1);
        Near(hi0 + new Vec3(2, -1, 0), hi1);
        // Its ids kept: the same plane, the same shape, the same solid.
        Assert.Equal(plane, f.Model.Get(sq)!.Str("viewId"));
        // One undo takes the wall and the plane back together.
        f.Session.Undo();
        Near(at, FirstWorld(f, sq));
        Near(lo0, f.Bounds(solid).Min);
    }

    [Fact]
    public void A_face_plane_follows_its_wall_turned()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var at = FirstWorld(f, sq);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        // A quarter turn about the origin: (x, y) → (−y, x); the plane faces +x now (the south face turned east).
        Near(new Vec3(-at.Y, at.X, at.Z), FirstWorld(f, sq), 1e-6);
        Near(new Vec3(1, 0, 0), RefPlanes.Of(f.Model.Get(plane)!).Normal, 1e-9);
    }

    [Fact]
    public void A_face_plane_follows_its_face_when_the_wall_gets_thicker()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var at = FirstWorld(f, sq);
        var y0 = SouthY(f, wall);
        // A thicker type: its faces move out, each by half the change (the wall's axis at its middle).
        var thick = f.Type("Thick", ("Concrete", 0.6, true));
        f.Run("architecture.setWallType", new JsonObject { ["id"] = wall, ["typeId"] = thick });
        var y1 = SouthY(f, wall);
        Assert.True(Math.Abs(y1 - y0) > 0.05, $"the face moved ({y0} → {y1})");
        Assert.Equal(y1, RefPlanes.Of(f.Model.Get(plane)!).Origin.Y, 9);
        Near(at + new Vec3(0, y1 - y0, 0), FirstWorld(f, sq));
    }

    [Fact]
    public void A_lost_face_leaves_the_plane_where_it_was_and_says_so()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.1 }));
        var at = FirstWorld(f, sq);
        var r = f.Run("element.delete", new JsonObject { ["ids"] = Ids(wall) });
        Assert.Contains(r!["planesLost"]!.AsArray(), x => (string)x!["id"]! == plane);
        var p = f.Model.Get(plane)!;
        Assert.True(p.Bool(PlaneHosts.LostKey));
        Near(at, FirstWorld(f, sq));
        // The solid on it is still built, with the problem said.
        Assert.Contains(f.Session.Geometry(solid)!.Diagnostics ?? [], d => d.Contains("face", StringComparison.OrdinalIgnoreCase));
        f.Session.Undo();
        Assert.False(f.Model.Get(plane)!.Bool(PlaneHosts.LostKey));
    }

    [Fact]
    public void A_plane_let_go_stays_and_hosted_again_follows()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var at = FirstWorld(f, sq);
        f.Run("view.hostPlane", new JsonObject { ["id"] = plane, ["host"] = null });
        Assert.Null(f.Model.Get(plane)!.Attrs[PlaneHosts.HostKey]);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "move", ["by"] = J(0, -2) });
        Near(at, FirstWorld(f, sq));
        // Hosted again on the face where it is now: the plane lies 2 m off it, refused; projected onto it with project.
        var face = new JsonObject { ["id"] = wall, ["point"] = J3(1, SouthY(f, wall), 1), ["normal"] = J3(0, -1, 0) };
        var ex = Assert.Throws<CommandException>(() => f.Run("view.hostPlane", new JsonObject { ["id"] = plane, ["host"] = face.DeepClone() }));
        Assert.Contains("2 m", ex.Message);
        f.Run("view.hostPlane", new JsonObject { ["id"] = plane, ["host"] = face.DeepClone(), ["project"] = true });
        Near(at + new Vec3(0, -2, 0), FirstWorld(f, sq));
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "move", ["by"] = J(1, 0) });
        Near(at + new Vec3(1, -2, 0), FirstWorld(f, sq));
    }

    [Fact]
    public void A_plane_on_a_studio_solids_face_follows_the_solid_moved_and_pulled()
    {
        var f = F();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var sq = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 2), J(0, 2)), ["closed"] = true },
        })!["ids"]![0]!;
        var cube = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 2 }));
        var top = (string)f.Run("studio.onFace", new JsonObject { ["id"] = cube, ["point"] = J3(1, 1, 2), ["normal"] = J3(0, 0, 1) })!["planeId"]!;
        Assert.Equal(cube, (string)f.Model.Get(top)!.Attrs[PlaneHosts.HostKey]!["id"]!);
        var mark = Rect(f, top, 0.5, 0.5);
        var at = FirstWorld(f, mark);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(cube), ["op"] = "move", ["by"] = J(3, 0) });
        Near(at + new Vec3(3, 0, 0), FirstWorld(f, mark));
        // Made 1 m taller: its top face rises, the plane with it.
        f.Run("element.update", new JsonObject { ["ids"] = Ids(cube), ["attrs"] = new JsonObject { ["depth"] = 3 } });
        Near(at + new Vec3(3, 0, 1), FirstWorld(f, mark));
    }

    [Fact]
    public void A_hosted_plane_is_never_purged()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        Assert.DoesNotContain(RefPlanes.Unused(f.Model), v => v.Id == plane);
        f.Run("view.hostPlane", new JsonObject { ["id"] = plane, ["host"] = null });
        Assert.Contains(RefPlanes.Unused(f.Model), v => v.Id == plane);
    }

    [Fact]
    public void A_project_saved_before_keeps_its_planes_and_their_sketches_follow_them()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var named = Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(J3(0, 5, 0), J3(1, 5, 0), J3(0, 5, 1)) }));
        var other = Rect(f, named);
        // As a project saved before U4 has them: a face's plane marked onFace, without a host.
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = LapinPackage.Read(ms);
        Entity Old(Entity e)
        {
            if (e.Id != plane) return e;
            var attrs = e.CloneAttrs();
            attrs.Remove(PlaneHosts.HostKey);
            return e.With(attrs: attrs);
        }
        var g = F();
        g.Session.Load(content.Entities.Select(Old).ToList(), content.Relations, null, content.Classes);
        Assert.Null(g.Model.Get(plane)!.Attrs[PlaneHosts.HostKey]);
        Assert.Equal(wall, g.Model.Get(plane)!.Str(RefPlanes.OnFaceKey));
        var at = FirstWorld(g, sq);
        var at2 = FirstWorld(g, other);
        // A reference plane moved carries its sketch, as it did.
        g.Run("view.movePlane", new JsonObject { ["id"] = named, ["by"] = J3(0, 1, 0) });
        Near(at2 + new Vec3(0, 1, 0), FirstWorld(g, other));
        // The face's plane stays free, as it was: moving the wall leaves it.
        g.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "move", ["by"] = J(1, 0) });
        Near(at, FirstWorld(g, sq));
        g.Run("view.movePlane", new JsonObject { ["id"] = plane, ["by"] = J3(0, 0, 1) });
        Near(at + new Vec3(0, 0, 1), FirstWorld(g, sq));
    }

    [Fact]
    public void A_wall_moved_with_a_solid_on_its_face_moves_the_solid_once()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plane = FacePlane(f, wall);
        var sq = Rect(f, plane);
        var solid = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = sq, ["depth"] = 0.1 }));
        var (lo0, _) = f.Bounds(solid);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall, solid), ["op"] = "move", ["by"] = J(1, 0) });
        Near(lo0 + new Vec3(1, 0, 0), f.Bounds(solid).Min);
    }

    [Fact]
    public void Many_face_planes_touch_only_what_moved_and_no_build_reads_them()
    {
        var f = F();
        var walls = Enumerable.Range(0, 60).Select(i => f.Wall(0, i * 2, 6, i * 2, height: 3)).ToList();
        for (var i = 0; i < walls.Count; i++)
        {
            FacePlane(f, walls[i]);
            f.Run("studio.onFace", new JsonObject { ["id"] = walls[i], ["point"] = J3(3, i * 2, 3), ["normal"] = J3(0, 0, 1) });
        }
        Assert.Equal(120, f.Model.OfClass(Views.Class).Count(v => v.Attrs[PlaneHosts.HostKey] != null));
        // A wall's build reads no plane: the planes follow after commands, never while elements are built.
        foreach (var w in walls.Take(5)) Assert.DoesNotContain(f.Session.DependenciesOf(w), id => PlaneHosts.IsPlane(f.Model.Get(id)));
        // One wall moved: its two planes change, no other plane does.
        var diff = f.RunDiff("element.transform", new JsonObject { ["ids"] = Ids(walls[30]), ["op"] = "move", ["by"] = J(0, 0.5) });
        var planes = diff.Nodes.Where(n => n.Type == Views.Class).Select(n => n.Id).ToList();
        Assert.Equal(2, planes.Count);
        Assert.All(planes, id => Assert.Equal(walls[30], PlaneHosts.HostOf(f.Model.Get(id)!)));
    }
}

