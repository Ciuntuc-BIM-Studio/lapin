using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 613 (benlungu): a sweep along edges picked in 3D whose profile was drawn in a 2D view, away from the edges, was made
/// beside them, from the section on, or not at all (drawn in a plan). A profile that does not stand at an end of the path is now
/// slid along the path to its start when the path's line runs through it, else placed square to the path at its start by its lower
/// left corner, and both may be turned, mirrored and moved. A library profile sweeps along edges too, and follows them.
/// </summary>
public sealed class SweepProfileAtTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray P(double x, double y) => [x, y];
    static JsonArray P3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static string Slab(Fixture f) => Id(f.Run("architecture.addSlab", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(0, 0), P(6, 0), P(6, 4), P(0, 4)),
    }));

    /// <summary>A reference plane square to x through (x, 0, 0): its own x along the world's y, its y up (a section across the slab).</summary>
    static string Across(Fixture f, double x) =>
        Id(f.Run("view.create", new JsonObject { ["kind"] = "plane", ["points"] = new JsonArray(P3(x, 0, 0), P3(x, 1, 0), P3(x, 0, 1)) }));

    static string Rect(Fixture f, string view, double x, double y, double w = 0.2, double h = 0.1) => (string)f.Run("drafting.draw", new JsonObject
    {
        ["viewId"] = view,
        ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h)), ["closed"] = true },
    })!["ids"]![0]!;

    static (double Top, double South) TopSouth(Fixture f, string id) { var (lo, hi) = f.Bounds(id); return (hi.Z, lo.Y); }

    static JsonArray TopSouthEdge(Fixture f, string slab)
    {
        var (top, south) = TopSouth(f, slab);
        return [new JsonObject { ["id"] = slab, ["point"] = P3(3, south + 0.01, top), ["normal"] = P3(0, 0, 1) }];
    }

    static JsonObject Sweep(Fixture f, string slab, string profile, JsonObject? more = null)
    {
        var a = new JsonObject { ["profileId"] = profile, ["pathRef"] = TopSouthEdge(f, slab) };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return f.Run("studio.sweep", a)!.AsObject();
    }

    [Fact]
    public void A_profile_drawn_in_a_section_across_the_middle_of_the_edge_is_slid_to_its_start_and_runs_the_whole_edge()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        // The nosing drawn in a section at x = 3, standing on the edge as the section shows it.
        var profile = Rect(f, Across(f, 3), south, top);
        var sweep = Id(Sweep(f, slab, profile));
        Assert.Equal("slid", f.Model.Get(sweep)!.Str(StudioModule.ProfileAtKey));
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        var (lo, hi) = f.Bounds(sweep);
        Assert.Equal(0, lo.X, 6);
        Assert.Equal(6, hi.X, 6);
        // Across the edge where the section shows it.
        Assert.Equal(south, lo.Y, 6);
        Assert.Equal(south + 0.2, hi.Y, 6);
        Assert.Equal(top, lo.Z, 6);
        Assert.Equal(top + 0.1, hi.Z, 6);

        // The slab made 8 m long: it follows, the whole edge again.
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = slab, ["points"] = new JsonArray(P(0, 0), P(8, 0), P(8, 4), P(0, 4)) });
        Assert.Equal(0.2 * 0.1 * 8, Vol(f, sweep), 6);
        Assert.Equal(8, f.Bounds(sweep).Max.X, 6);
    }

    [Fact]
    public void A_profile_drawn_away_from_the_edges_is_placed_square_at_the_start_by_its_lower_left_corner_and_can_be_turned_mirrored_and_moved()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        // Drawn on a plane far off, 10 m aside and 5 m up.
        var profile = Rect(f, Across(f, -5), 10, 5);
        var sweep = Id(Sweep(f, slab, profile));
        Assert.Equal("square", f.Model.Get(sweep)!.Str(StudioModule.ProfileAtKey));
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        var (lo, hi) = f.Bounds(sweep);
        Assert.Equal(0, lo.X, 6);
        Assert.Equal(6, hi.X, 6);
        // Standing on the edge: up from it, across it to one side.
        Assert.Equal(top, lo.Z, 6);
        Assert.Equal(top + 0.1, hi.Z, 6);
        var side = Math.Abs(lo.Y - south) < 1e-6 ? 1 : -1;
        Assert.Equal(south, side > 0 ? lo.Y : hi.Y, 6);
        Assert.Equal(0.2, hi.Y - lo.Y, 6);

        // Mirrored: on the other side of the edge; moved up 5 cm; the volume the same.
        f.Run("element.update", new JsonObject { ["id"] = sweep, ["attrs"] = new JsonObject { [StudioModule.ProfileMirrorKey] = true, [StudioModule.ProfileShiftYKey] = 0.05 } });
        (lo, hi) = f.Bounds(sweep);
        Assert.Equal(south, side > 0 ? hi.Y : lo.Y, 6);
        Assert.Equal(top + 0.05, lo.Z, 6);
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        // Turned a quarter: 0.1 across, 0.2 up (about its corner on the edge, so it leans back over it).
        f.Run("element.update", new JsonObject { ["id"] = sweep, ["attrs"] = new JsonObject { [StudioModule.ProfileMirrorKey] = false, [StudioModule.ProfileShiftYKey] = 0, [StudioModule.ProfileTurnKey] = 90 } });
        (lo, hi) = f.Bounds(sweep);
        Assert.Equal(0.1, hi.Y - lo.Y, 6);
        Assert.Equal(0.2, hi.Z - lo.Z, 6);
    }

    [Fact]
    public void A_profile_drawn_in_a_plan_along_a_level_edge_is_made_square_at_its_start_instead_of_refused()
    {
        var f = F();
        var slab = Slab(f);
        var (top, _) = TopSouth(f, slab);
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var profile = Rect(f, plan, 10, 10, 0.3, 0.05);
        var sweep = Id(Sweep(f, slab, profile));
        Assert.Equal("square", f.Model.Get(sweep)!.Str(StudioModule.ProfileAtKey));
        Assert.Equal(0.3 * 0.05 * 6, Vol(f, sweep), 6);
        var (lo, hi) = f.Bounds(sweep);
        Assert.Equal(top, lo.Z, 6);
        Assert.Equal(top + 0.05, hi.Z, 6);
    }

    [Fact]
    public void A_profile_standing_at_the_start_is_swept_from_where_it_stands_as_before()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        var profile = Rect(f, Across(f, 0), south, top);
        var sweep = Id(Sweep(f, slab, profile));
        Assert.Null(f.Model.Get(sweep)!.Str(StudioModule.ProfileAtKey));
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        // "drawn" keeps a profile far off where it stands (as before).
        var far = Rect(f, Across(f, -5), 10, 5);
        var kept = Id(Sweep(f, slab, far, new JsonObject { [StudioModule.ProfileAtKey] = "drawn" }));
        Assert.Null(f.Model.Get(kept)!.Str(StudioModule.ProfileAtKey));
        Assert.Throws<CommandException>(() => Sweep(f, slab, far, new JsonObject { [StudioModule.ProfileAtKey] = "slid" }));
    }

    [Fact]
    public void A_library_profile_is_swept_along_edges_square_at_their_start_and_follows_them()
    {
        var f = F();
        var slab = Slab(f);
        var (top, _) = TopSouth(f, slab);
        var rings = new JsonArray(new JsonArray(P(0, 0), P(0.1, 0), P(0.1, 0.1), P(0, 0.1)));
        var r = f.Run("studio.sweep", new JsonObject { ["profile"] = new JsonObject { ["rings"] = rings, ["name"] = "Bead" }, ["pathRef"] = TopSouthEdge(f, slab) })!;
        var sweep = Id(r);
        var e = f.Model.Get(sweep)!;
        Assert.NotNull(e.Attrs[StudioModule.LibraryKey]);
        Assert.NotNull(e.Attrs[StudioModule.PathRefKey]);
        Assert.Equal(0.1 * 0.1 * 6, Vol(f, sweep), 6);
        Assert.Equal(top, f.Bounds(sweep).Min.Z, 6);
        f.Run("architecture.updateSlab", new JsonObject { ["id"] = slab, ["points"] = new JsonArray(P(0, 0), P(8, 0), P(8, 4), P(0, 4)) });
        Assert.Equal(0.1 * 0.1 * 8, Vol(f, sweep), 6);
        // Copy: along a 3D path of its own.
        var copy = f.Run("studio.sweep", new JsonObject { ["profile"] = new JsonObject { ["rings"] = rings.DeepClone() }, ["pathRef"] = TopSouthEdge(f, slab), ["copy"] = true })!;
        Assert.NotNull((string?)copy["pathId"]);
        Assert.Equal(0.1 * 0.1 * 8, Vol(f, Id(copy)), 6);
    }

    [Fact]
    public void Follow_Me_with_a_sketch_picked_away_from_its_edges_places_it_at_the_path_start()
    {
        var f = F();
        var slab = Slab(f);
        var (top, south) = TopSouth(f, slab);
        var profile = Rect(f, Across(f, -5), 10, 5);
        var r = f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["sketchId"] = profile },
            ["path"] = new JsonObject { ["edges"] = new JsonArray(new JsonArray(P3(0, south, top), P3(6, south, top))) },
        })!;
        var sweep = Id(r);
        Assert.Equal("square", f.Model.Get(sweep)!.Str(StudioModule.ProfileAtKey));
        Assert.Equal(0.2 * 0.1 * 6, Vol(f, sweep), 6);
        Assert.Equal(top, f.Bounds(sweep).Min.Z, 6);
    }
}
