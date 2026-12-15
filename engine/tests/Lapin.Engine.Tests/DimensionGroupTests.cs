using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 415 (Rychlas, points D, E, F; stage D3): dimension chains and groups: the strings exterior and room dimensions make
/// are a group, stacked at their offset from the reference and their gaps; a chain or a group moved off what it measures (only its
/// lines); strings grouped and taken out. Forum topic 413 (Leo9idas; stage D4): generated groups that follow the model, made again in
/// the command's undo step, what the user did to them surviving; only the touched groups made again.
/// </summary>
public class DimensionGroupTests
{
    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    /// <summary>A 10 × 8 box of 30 cm walls on their axes, a window in the south wall at 3 m; the walls south, east, north, west.</summary>
    static (Fixture F, string[] Walls) Box()
    {
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        string[] walls = [f.Wall(0, 0, 10, 0, type), f.Wall(10, 0, 10, 8, type), f.Wall(10, 8, 0, 8, type), f.Wall(0, 8, 0, 0, type)];
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 3 });
        Strings(f);
        return (f, walls);
    }

    /// <summary>The project's exterior strings: the details, the openings and the overall.</summary>
    static void Strings(Fixture f) => f.Run("drafting.setDimensionRules", new JsonObject { ["exterior"] = new JsonObject { ["strings"] = new JsonArray("details", "openings", "overall") } });

    static JsonObject Exterior(Fixture f) => f.Run("drafting.exteriorDimensions", new JsonObject { ["viewId"] = Plan(f) })!.AsObject();

    static List<Entity> Generated(Fixture f) => f.Model.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str(DimensionGroups.GeneratorKey) != null).ToList();

    /// <summary>The south facade's strings (below the building), nearest first.</summary>
    static List<Entity> South(Fixture f) => f.Model.OfClass(IfcClass.Annotation)
        .Where(a => a.PredefinedType == "DIMENSION" && Args.PointOf(a.Attrs["at"]).Y < -0.15).OrderBy(a => -Args.PointOf(a.Attrs["at"]).Y).ToList();

    static double Y(Entity d) => Args.PointOf(d.Attrs["at"]).Y;
    static JsonNode Info(Fixture f, string id) => f.Session.Query("drafting.dimension", new JsonObject { ["id"] = id })!;
    static List<double> Values(Fixture f, Entity d)
    {
        var drawing = Views.Generate(f.Session.Reader, Views.Find(f.Model, Plan(f))!).Drawing!;
        return Dimensions.Values(d, Dimensions.Points(f.Model, "plan", d, drawing).Pts).Select(v => Math.Round(v, 4)).ToList();
    }
    static List<Vec2> Kept(Entity d) => Dimensions.Stations(d).Select(s => s.P).ToList();

    // ---------------------------------------------------------------- D3: chains and groups

    [Fact]
    public void Exterior_dimensions_make_each_facade_a_group_stacked_at_its_offset_and_gaps()
    {
        var (f, _) = Box();
        Exterior(f);
        var south = South(f);
        // Details, openings and overall on the south facade: one group, from the wall outward.
        Assert.Equal(["details", "openings", "overall"], south.Select(d => d.Str(ExteriorDimensions.Key)));
        Assert.Single(south.Select(DimensionGroups.GroupOf).Distinct());
        Assert.NotNull(DimensionGroups.GroupOf(south[0]));
        Assert.All(south, d => Assert.Equal("exterior", d.Str(DimensionGroups.GeneratorKey)));
        // Every facade's group its own.
        Assert.Equal(4, Generated(f).Select(DimensionGroups.GroupOf).Distinct().Count());
        // 10 mm on paper at 1:100 from the wall face, then 7 mm.
        var first = Info(f, south[0].Id)["group"]!;
        Assert.Equal(0, (int)first["index"]!);
        Assert.Equal(3, (int)first["count"]!);
        Assert.Equal(1.0, (double)first["offset"]!, 6);
        Assert.Equal(0.7, (double)Info(f, south[1].Id)["group"]!["gap"]!, 6);
        Assert.Equal(0.7, (double)Info(f, south[2].Id)["group"]!["gap"]!, 6);
        // The query of the temporary dimensions: the chains from the reference outward.
        var g = f.Session.Query("drafting.dimensionGroup", new JsonObject { ["id"] = south[1].Id })!;
        Assert.Equal(south.Select(d => d.Id), g["chains"]!.AsArray().Select(c => (string)c!["id"]!));
        Assert.Equal(-0.15, -(double)g["chains"]![0]!["ref"]!, 6);
    }

    [Fact]
    public void A_group_moves_off_its_wall_its_points_staying_in_one_undo_step()
    {
        var (f, _) = Box();
        Exterior(f);
        var south = South(f);
        var (ys, pts) = (south.Select(Y).ToList(), south.Select(Kept).ToList());
        // The first chain named: the whole group moves 0.5 m further out.
        var r = f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(south[0].Id), ["distance"] = 0.5 })!;
        Assert.Equal(3, r["ids"]!.AsArray().Count);
        var now = South(f);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(ys[i] - 0.5, Y(now[i]), 9);
            Assert.Equal(pts[i], Kept(now[i]));
        }
        Assert.Equal(1.5, (double)Info(f, now[0].Id)["group"]!["offset"]!, 6);
        f.Session.Undo();
        Assert.Equal(ys, South(f).Select(Y));
    }

    [Fact]
    public void A_chain_moves_with_the_chains_beyond_it_never_onto_the_one_before()
    {
        var (f, _) = Box();
        Exterior(f);
        var south = South(f);
        var ys = south.Select(Y).ToList();
        f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(south[1].Id), ["distance"] = 0.3 });
        var now = South(f);
        Assert.Equal(ys[0], Y(now[0]), 9);
        Assert.Equal(ys[1] - 0.3, Y(now[1]), 9);
        Assert.Equal(ys[2] - 0.3, Y(now[2]), 9);
        Assert.Equal(1.0, (double)Info(f, now[1].Id)["group"]!["gap"]!, 6);
        Assert.Equal(0.7, (double)Info(f, now[2].Id)["group"]!["gap"]!, 6);
        // Back past the chain before, or the first onto the wall: refused.
        Assert.Throws<CommandException>(() => f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(now[1].Id), ["distance"] = -1.0 }));
        Assert.Throws<CommandException>(() => f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(now[0].Id), ["distance"] = -1.0 }));
        // Towards the wall within reach.
        f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(now[0].Id), ["distance"] = -0.4 });
        Assert.Equal(0.6, (double)Info(f, now[0].Id)["group"]!["offset"]!, 6);
    }

    [Fact]
    public void A_string_outside_any_group_moves_alone_square_to_its_line()
    {
        var f = New();
        var id = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(4, 0), ["at"] = new JsonArray(2, 1) })!["id"]!;
        f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(id), ["distance"] = 0.25 });
        var d = f.Model.Get(id)!;
        Assert.Equal(new Vec2(2, 1.25), Args.PointOf(d.Attrs["at"]));
        Assert.Equal([new Vec2(0, 0), new Vec2(4, 0)], Kept(d));
    }

    [Fact]
    public void Hand_placed_strings_are_grouped_and_taken_out()
    {
        var f = New();
        string Dim(double y, double x2) => (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(x2, 0), ["at"] = new JsonArray(1, y) })!["id"]!;
        var (a, b, c) = (Dim(1, 4), Dim(1.6, 6), Dim(2.4, 6));
        var g = (string)f.Run("drafting.groupDimensions", new JsonObject { ["ids"] = new JsonArray(a, b) })!["group"]!;
        Assert.Equal(g, f.Model.Get(a)!.Str(DimensionGroups.GroupKey));
        Assert.Equal(g, f.Model.Get(b)!.Str(DimensionGroups.GroupKey));
        // A third joins the group of the first that has one.
        Assert.Equal(g, (string)f.Run("drafting.groupDimensions", new JsonObject { ["ids"] = new JsonArray(c, a) })!["group"]!);
        Assert.Equal(1.0, (double)Info(f, a)["group"]!["offset"]!, 6);
        Assert.Equal(0.6, (double)Info(f, b)["group"]!["gap"]!, 6);
        Assert.Equal(0.8, (double)Info(f, c)["group"]!["gap"]!, 6);
        // The whole group moves from its first; one taken out moves alone.
        f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(a, b, c), ["distance"] = 0.1 });
        Assert.Equal(2.5, Args.PointOf(f.Model.Get(c)!.Attrs["at"]).Y, 9);
        f.Run("drafting.ungroupDimensions", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Null(f.Model.Get(b)!.Str(DimensionGroups.GroupKey));
        Assert.Equal(1.4, (double)Info(f, c)["group"]!["gap"]!, 6);
        // A group of the user's left with one string is none.
        f.Run("drafting.ungroupDimensions", new JsonObject { ["ids"] = new JsonArray(c) });
        Assert.Null(f.Model.Get(a)!.Str(DimensionGroups.GroupKey));
        // Not parallel, or on the other side of what they measure: refused.
        var up = (string)f.Run("drafting.addDimension", new JsonObject { ["viewId"] = Plan(f), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(0, 4), ["at"] = new JsonArray(-1, 2) })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("drafting.groupDimensions", new JsonObject { ["ids"] = new JsonArray(a, up) }));
        var below = Dim(-1, 4);
        Assert.Throws<CommandException>(() => f.Run("drafting.groupDimensions", new JsonObject { ["ids"] = new JsonArray(a, below) }));
    }

    [Fact]
    public void A_string_taken_out_of_a_generated_group_is_the_users_and_not_made_again()
    {
        var (f, _) = Box();
        Exterior(f);
        var overall = South(f)[2];
        f.Run("drafting.ungroupDimensions", new JsonObject { ["ids"] = new JsonArray(overall.Id) });
        var mine = f.Model.Get(overall.Id)!;
        Assert.Null(mine.Str(ExteriorDimensions.Key));
        Assert.Null(mine.Str(DimensionGroups.GroupKey));
        Assert.Null(mine.Str(DimensionGroups.GeneratorKey));
        // Run again: the string stays as it is, and the group makes no other overall string.
        Exterior(f);
        Assert.NotNull(f.Model.Get(overall.Id));
        var south = South(f);
        Assert.Equal(3, south.Count);
        Assert.Equal(["details", "openings"], south.Where(d => d.Id != overall.Id).Select(d => d.Str(ExteriorDimensions.Key)));
    }

    [Fact]
    public void Room_dimensions_make_each_sides_strings_a_group()
    {
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        f.Wall(0, 0, 6, 0, type); f.Wall(6, 0, 6, 4, type); f.Wall(6, 4, 0, 4, type); f.Wall(0, 4, 0, 0, type);
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2 });
        f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = Plan(f), ["settings"] = new JsonObject { ["strings"] = new JsonArray("details", "overall"), ["roomDedupe"] = false } });
        var dims = Generated(f);
        // Four sides, each a side string and an overall further in (the overall of a side with no point between left out).
        Assert.All(dims, d => Assert.Equal("room", d.Str(DimensionGroups.GeneratorKey)));
        Assert.Equal(4, dims.Select(DimensionGroups.GroupOf).Distinct().Count());
        Assert.All(dims.GroupBy(DimensionGroups.GroupOf), g => Assert.Single(g.Select(d => DimensionGroups.LieOf(d.Attrs)!.N).Select(n => (Math.Round(n.X, 6), Math.Round(n.Y, 6))).Distinct()));
        // 5 mm in from the side at 1:100.
        var south = dims.Where(d => Args.PointOf(d.Attrs["at"]).Y < 1).ToList();
        Assert.Equal(0.5, (double)Info(f, south[0].Id)["group"]!["offset"]!, 6);
    }

    // ---------------------------------------------------------------- D4: generated strings that follow the model

    static void Live(Fixture f, bool on) => f.Run("drafting.setDimensionRules", new JsonObject { [DimensionRules.LiveKey] = on });

    [Fact]
    public void Off_by_default_a_new_opening_leaves_the_strings_as_they_were()
    {
        var (f, walls) = Box();
        Assert.False((bool)f.Session.Query("drafting.dimensionRules", new JsonObject())![DimensionRules.LiveKey]!);
        Exterior(f);
        var before = Generated(f).Select(d => d.Id).Order().ToList();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 7 });
        Assert.Equal(before, Generated(f).Select(d => d.Id).Order());
        Assert.Equal(4, Kept(South(f)[0]).Count);
    }

    [Fact]
    public void A_new_opening_is_dimensioned_by_its_group_in_the_same_undo_step()
    {
        var (f, walls) = Box();
        Exterior(f);
        Live(f, true);
        var southGroup = DimensionGroups.GroupOf(South(f)[0]);
        var others = Generated(f).Where(d => DimensionGroups.GroupOf(d) != southGroup).Select(d => d.Id).Order().ToList();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 7 });
        var south = South(f);
        // The details string gains the new window's jambs, the openings string its centre; the group keeps its id.
        Assert.Equal(["details", "openings", "overall"], south.Select(d => d.Str(ExteriorDimensions.Key)));
        Assert.Equal(6, Kept(south[0]).Count);
        Assert.Equal(4, Kept(south[1]).Count);
        Assert.All(south, d => Assert.Equal(southGroup, DimensionGroups.GroupOf(d)));
        // The other facades were not made again.
        Assert.Equal(others, Generated(f).Where(d => DimensionGroups.GroupOf(d) != southGroup).Select(d => d.Id).Order());
        // One undo step: the window and the strings it brought.
        f.Session.Undo();
        Assert.Equal(4, Kept(South(f)[0]).Count);
        Assert.Equal(3, South(f).Count);
    }

    [Fact]
    public void A_window_deleted_leaves_its_groups_strings()
    {
        var (f, _) = Box();
        Exterior(f);
        Live(f, true);
        var window = f.Model.OfClass(IfcClass.Window).Single().Id;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(window) });
        // Details and openings say no more than the overall without it: the facade keeps its overall only.
        Assert.Equal(["overall"], South(f).Select(d => d.Str(ExteriorDimensions.Key)));
    }

    [Fact]
    public void What_the_user_did_to_a_generated_group_survives_it_made_again()
    {
        var (f, walls) = Box();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 6 });
        Exterior(f);
        Live(f, true);
        var south = South(f);
        // A value moved by hand on the overall string; the first window's right jamb taken out of the details string; the
        // openings string taken out of the group; the group moved 0.4 m further out.
        f.Run("drafting.moveDimensionText", new JsonObject { ["id"] = south[2].Id, ["segment"] = 0, ["by"] = new JsonArray(0.5, -0.2) });
        Assert.Equal(6, Kept(south[0]).Count);
        f.Run("drafting.removeDimensionPoint", new JsonObject { ["id"] = south[0].Id, ["index"] = 2 });
        var taken = Kept(f.Model.Get(south[0].Id)!);
        Assert.Equal(5, taken.Count);
        f.Run("drafting.ungroupDimensions", new JsonObject { ["ids"] = new JsonArray(south[1].Id) });
        f.Run("drafting.offsetDimensions", new JsonObject { ["ids"] = new JsonArray(south[0].Id), ["distance"] = 0.4 });
        var details0 = Y(f.Model.Get(south[0].Id)!);
        var overall0 = Y(f.Model.Get(south[2].Id)!);

        // A third window: the group is made again.
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = 8.5 });
        var gen = Generated(f).Where(d => Args.PointOf(d.Attrs["at"]).Y < -0.15).OrderBy(d => -Y(d)).ToList();
        Assert.Equal(["details", "overall"], gen.Select(d => d.Str(ExteriorDimensions.Key)));
        Assert.DoesNotContain(gen, d => d.Id == south[0].Id);
        // The point taken out stays out; the new window's jambs are in.
        var pts = Kept(gen[0]);
        Assert.Equal(7, pts.Count);
        var removedX = Kept(south[0])[2].X;
        Assert.DoesNotContain(pts, p => Math.Abs(p.X - removedX) < 1e-6);
        // The moved value on the overall's segment, the group where the user put it.
        Assert.NotNull(gen[1].Attrs["textAt"]);
        Assert.Equal(details0, Y(gen[0]), 6);
        Assert.Equal(overall0, Y(gen[1]), 6);
        // The string taken out of the group is the user's: still there, never replaced.
        Assert.NotNull(f.Model.Get(south[1].Id));
        Assert.Equal(4, Kept(f.Model.Get(south[1].Id)!).Count);
    }

    [Fact]
    public void A_room_string_follows_a_door_put_into_its_wall()
    {
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        string[] walls = [f.Wall(0, 0, 6, 0, type), f.Wall(6, 0, 6, 4, type), f.Wall(6, 4, 0, 4, type), f.Wall(0, 4, 0, 0, type)];
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 3, ["y"] = 2 });
        f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = Plan(f), ["settings"] = new JsonObject { ["roomDedupe"] = false } });
        Live(f, true);
        Entity SouthString() => Generated(f).Single(d => Args.PointOf(d.Attrs["at"]).Y < 1);
        Assert.Equal(2, Kept(SouthString()).Count);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[0], ["along"] = 2 });
        Assert.Equal(4, Kept(SouthString()).Count);
        Assert.Equal(4, Generated(f).Count);
    }

    [Fact]
    public void Live_regeneration_makes_again_only_the_touched_groups_of_a_large_plan()
    {
        // 25 detached 6 × 5 houses: their facades (those the rays find outside), each its own group.
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        var south = new List<string>();
        for (var i = 0; i < 5; i++)
            for (var j = 0; j < 5; j++)
            {
                var (x, y) = (i * 12.0, j * 12.0);
                south.Add(f.Wall(x, y, x + 6, y, type)); f.Wall(x + 6, y, x + 6, y + 5, type); f.Wall(x + 6, y + 5, x, y + 5, type); f.Wall(x, y + 5, x, y, type);
            }
        Strings(f);
        var watch = Stopwatch.StartNew();
        Exterior(f);
        var all = watch.Elapsed;
        var before = Generated(f).Select(d => d.Id).ToHashSet();
        Assert.True(before.Count >= 60, $"{before.Count} facades");

        watch.Restart();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south[0], ["along"] = 2 });
        var plain = watch.Elapsed;
        Live(f, true);
        watch.Restart();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south[20], ["along"] = 2 });
        var live = watch.Elapsed;

        // Only the touched facade's group was made again (its overall replaced, its details and openings new).
        var after = Generated(f).Select(d => d.Id).ToHashSet();
        Assert.Equal(before.Count - 1, after.Count(before.Contains));
        Assert.Equal(3, after.Count(id => !before.Contains(id)));
        // Keeping them up to date costs less than dimensioning the whole plan again.
        var extra = live - plain;
        Assert.True(extra < all, $"live follow-up {extra.TotalMilliseconds:0} ms, the whole plan {all.TotalMilliseconds:0} ms (window alone {plain.TotalMilliseconds:0} ms)");
    }
}
