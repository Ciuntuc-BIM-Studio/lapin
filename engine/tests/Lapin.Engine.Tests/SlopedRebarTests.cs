using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Reinforcement on inclined hosts (docs/plan-slanted-members.md S4, decisions 3781, 4160–4162): a sloped beam's type stirrups
/// square to its axis at stations along its true length, a leaning column's stirrups square to its tilted axis and its bars along
/// it with their laps, and a free bar's host box tilted with its host, so the bar keeps its cover when the slope changes. A level
/// beam and a plumb column are laid as before (their own tests, unchanged).
/// </summary>
public class SlopedRebarTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());
    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static int StirrupSegments(JsonObject d) => ((JsonArray)d["pens"]!).Where(p => (string?)p!["layer"] == RebarShapes.StirrupLayer).Sum(p => ((p!["segments"] as JsonArray)?.Count ?? 0) / 4);

    /// <summary>The plan's beam: 6 m in plan rising 1.5 m, the default 250 × 400 type, its stirrups Ø8 at 150 with 25 mm cover.</summary>
    static (Fixture F, string Beam) Sloped()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, [Beams.TopEndKey] = 1.5 })!["id"]!;
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = f.Model.RelatingOf(beam, IfcClass.RelDefinesByType)!.Id, ["enabled"] = true, ["step"] = 0.15 });
        return (f, beam);
    }

    [Fact]
    public void A_sloped_beams_stirrups_stand_square_to_its_axis_along_its_true_length_inside_its_plumb_ends()
    {
        var (f, beam) = Sloped();
        var laid = TypeStirrups.Of(f.Model, f.Model.Get(beam)!)!;
        var slope = Beams.SlopeOf(f.Model, f.Model.Get(beam)!)!;
        var axis = new Vec3(6, 0, 1.5).Normalized();
        var trueLength = Math.Sqrt(6 * 6 + 1.5 * 1.5);
        Assert.Equal(trueLength, laid.Length, 9);
        Assert.Equal(axis.X, laid.Dir.X, 12);
        Assert.Equal(axis.Z, laid.Dir.Z, 12);
        // The loop as on a level beam (0.192 × 0.342 on the bar's axis); the first and last stand in (0.342 / 2)·tan α = 0.04275 m
        // along the axis, so the run is 6.18466 − 0.0855 = 6.09916 m at 150 at most: ⌈6.09916 / 0.15 + 1⌉ = 42 stirrups.
        Assert.Equal(0.192, laid.A, 9);
        Assert.Equal(0.342, laid.B, 9);
        Assert.Equal(42, laid.Stations.Count);
        var centres = laid.Stations.Select(s => { var c = laid.LoopsAt(s)[0].Corners; return (c[0] + c[1] + c[2] + c[3]) * 0.25; }).ToList();
        Assert.Equal(0.171 * 0.25, Vec3.Dot(centres[0] - laid.Start, axis), 9);
        Assert.Equal(trueLength - 0.171 * 0.25, Vec3.Dot(centres[^1] - laid.Start, axis), 9);
        var gaps = centres.Zip(centres.Skip(1), (a, b) => (b - a).Length).ToList();
        Assert.All(gaps, g => Assert.Equal(gaps[0], g, 9));
        Assert.True(gaps[0] <= 0.15 + 1e-9);
        foreach (var s in laid.Stations)
        {
            var c = laid.LoopsAt(s)[0].Corners;
            // Square to the axis, its width level, its sizes the loop's.
            Assert.Equal(0, Vec3.Dot(c[1] - c[0], axis), 9);
            Assert.Equal(0, Vec3.Dot(c[3] - c[0], axis), 9);
            Assert.Equal(0, (c[1] - c[0]).Z, 9);
            Assert.Equal(0.192, (c[1] - c[0]).Length, 9);
            Assert.Equal(0.342, (c[3] - c[0]).Length, 9);
            // On the centre line, and every corner inside the body: within its plumb ends, under its top, over its bottom.
            var o = (c[0] + c[1] + c[2] + c[3]) * 0.25;
            Assert.Equal(slope.TopAt(o.Xy) - slope.VerticalDepth / 2, o.Z, 9);
            Assert.All(c, p =>
            {
                Assert.InRange(p.X, -1e-9, 6 + 1e-9);
                Assert.InRange(p.Z, slope.TopAt(p.Xy) - slope.VerticalDepth + 0.025, slope.TopAt(p.Xy) - 0.025);
            });
        }
        // In the schedule by its count; a section along it draws each one edge on, and the label.
        Assert.Contains(RebarSchedule.Entries(f.Model), e => e.Mark == laid.Spec.Mark && e.Count == 42 && e.Shape == "Stirrup");
        var along = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(-1, -2), ["end"] = new JsonArray(7, -2) })!["id"]!;
        var d = Drawing(f, along);
        Assert.Equal(42, StirrupSegments(d));
        var texts = ((JsonArray)d["pens"]!).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? []).ToList();
        Assert.Contains("42Ø8/150", texts);
    }

    [Fact]
    public void A_level_beam_made_sloped_and_level_again_lays_its_stirrups_as_before()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = f.Model.RelatingOf(beam, IfcClass.RelDefinesByType)!.Id, ["enabled"] = true, ["step"] = 0.15 });
        var before = TypeStirrups.Of(f.Model, f.Model.Get(beam)!)!;
        var corners = before.Stations.SelectMany(s => before.LoopsAt(s)[0].Corners).ToList();
        f.Run("structure.setBeamSlope", new JsonObject { ["ids"] = new JsonArray(beam), ["slope"] = 0.25 });
        Assert.Equal(42, TypeStirrups.Of(f.Model, f.Model.Get(beam)!)!.Stations.Count);
        f.Run("structure.setBeamSlope", new JsonObject { ["ids"] = new JsonArray(beam), ["slope"] = 0 });
        var after = TypeStirrups.Of(f.Model, f.Model.Get(beam)!)!;
        Assert.Equal(1, after.Along);
        Assert.Equal(before.Length, after.Length);
        Assert.Equal(corners, after.Stations.SelectMany(s => after.LoopsAt(s)[0].Corners).ToList());
    }

    static readonly double Cos10 = Math.Cos(10 * Math.PI / 180), Sin10 = Math.Sin(10 * Math.PI / 180), Tan10 = Math.Tan(10 * Math.PI / 180);

    /// <summary>The plan's leaning column: 0.40 × 0.40, 3 m high, leaning 10° towards 90°; stirrups Ø8 at 150, 4 bars Ø16 as starter bars with a 1 m lap.</summary>
    static (Fixture F, string Column) Leaning(string top = "starter")
    {
        var f = F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 } })!["id"]!;
        var column = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type, ["lean"] = 10, ["leanToward"] = 90 })!["id"]!;
        f.Run("rebar.setTypeStirrups", new JsonObject { ["id"] = type, ["enabled"] = true, ["step"] = 0.15 });
        f.Run("rebar.setColumnBars", new JsonObject { ["id"] = type, ["enabled"] = true, ["perFace"] = 2, ["diameter"] = 0.016, ["lap"] = 1.0, ["top"] = top });
        return (f, column);
    }

    [Fact]
    public void A_leaning_columns_stirrups_stand_square_to_its_tilted_axis_between_its_level_ends()
    {
        var (f, column) = Leaning();
        var laid = TypeStirrups.Of(f.Model, f.Model.Get(column)!)!;
        var axis = new Vec3(0, Sin10, Cos10);
        Assert.Equal(3 / Cos10, laid.Length, 9);
        Assert.Equal(axis.Y, laid.Dir.Y, 12);
        // The loop's lowest corner dips (0.342 / 2)·sin 10° under its centre: the first centre that over cos 10° up the axis.
        var inset = 0.342 / 2 * Tan10;
        Assert.Equal(inset, laid.Stations[0], 9);
        Assert.Equal(3 / Cos10 - inset, laid.Stations[^1], 9);
        Assert.Equal((int)Math.Ceiling((3 / Cos10 - 2 * inset) / 0.15 + 1 - 1e-9), laid.Stations.Count);
        foreach (var s in laid.Stations)
        {
            var c = laid.LoopsAt(s)[0].Corners;
            Assert.Equal(0, Vec3.Dot(c[1] - c[0], axis), 9);
            Assert.Equal(0, Vec3.Dot(c[3] - c[0], axis), 9);
            Assert.Equal(0.342, (c[1] - c[0]).Length, 9);
            Assert.Equal(0.342, (c[3] - c[0]).Length, 9);
            // On the tilted axis, between the level base (0) and top (3).
            var o = (c[0] + c[1] + c[2] + c[3]) * 0.25;
            Assert.Equal(o.Z * Tan10, o.Y, 9);
            Assert.All(c, p => Assert.InRange(p.Z, -1e-9, 3 + 1e-9));
        }
        Assert.Equal(0, laid.LoopsAt(laid.Stations[0])[0].Corners.Min(p => p.Z), 9);
    }

    [Fact]
    public void A_leaning_columns_bars_run_along_its_axis_from_its_base_on_past_its_top_by_the_lap()
    {
        var (f, column) = Leaning();
        var bars = ColumnBars.Of(f.Model, f.Model.Get(column)!)!;
        var axis = new Vec3(0, Sin10, Cos10);
        Assert.Equal(4, bars.Bars.Count);
        Assert.False(bars.Hooked);
        foreach (var b in bars.Bars)
        {
            var d = b[1] - b[0];
            Assert.Equal(1, Vec3.Dot(d.Normalized(), axis), 9);
            Assert.Equal(0, b[0].Z, 9);
            // 3 m up to the top's level is 3 / cos 10° along the axis, and the lap on along it.
            Assert.Equal(3 / Cos10 + 1, d.Length, 9);
            Assert.Equal(3 + Cos10, b[1].Z, 9);
        }
        Assert.All(bars.Lengths, l => Assert.Equal(3 / Cos10 + 1, l, 9));
        // As far off the axis as in a plumb column (the cover, the stirrup and half the bar: 0.4 / 2 − 0.025 − 0.008 − 0.008 = 0.159 each way).
        foreach (var b in bars.Bars)
        {
            var off = b[0] - new Vec3(0, 0, 0);
            var square = off - axis * Vec3.Dot(off, axis);
            Assert.Equal(0.159 * Math.Sqrt(2), square.Length, 9);
        }
        Assert.Contains(RebarSchedule.Entries(f.Model), e => e.Mark == bars.Spec.Mark && e.Count == 4 && Math.Abs(e.Length - (3 / Cos10 + 1)) < 1e-4);
    }

    [Fact]
    public void A_leaning_top_storey_columns_bars_hook_inside_under_its_top()
    {
        var (f, column) = Leaning("hooks");
        var bars = ColumnBars.Of(f.Model, f.Model.Get(column)!)!;
        Assert.True(bars.Hooked);
        var axis = new Vec3(0, Sin10, Cos10);
        foreach (var b in bars.Bars)
        {
            Assert.Equal(3, b.Length);
            Assert.Equal(1, Vec3.Dot((b[1] - b[0]).Normalized(), axis), 9);
            // The hook square to the bar, and the whole bar under the top's cover.
            Assert.Equal(0, Vec3.Dot(b[2] - b[1], axis), 9);
            Assert.True(b.Max(p => p.Z) <= 3 - 0.025 - 0.008 - 0.008 + 1e-9);
        }
    }

    [Fact]
    public void A_free_bar_in_a_sloped_beam_keeps_its_cover_square_to_the_bottom_when_the_slope_changes()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, [Beams.TopEndKey] = 1.5 })!["id"]!;
        var box = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(beam)!)!;
        // The box runs up the axis: tilted by the slope, its length the body's along it, its depth the section's.
        Assert.Equal(Math.Atan(0.25), box.Tilt, 9);
        Assert.Equal(0.4, box.Max.Z - box.Min.Z, 9);
        Assert.Equal(0.25, box.Max.Y - box.Min.Y, 9);
        var y = (box.Min.Y + box.Max.Y) / 2;
        var (a, b) = (box.World(new Vec3(box.Min.X + 0.15, y, box.Min.Z + 0.04)), box.World(new Vec3(box.Max.X - 0.15, y, box.Min.Z + 0.04)));
        var bar = (string)f.Run("rebar.addBar", new JsonObject { ["points"] = new JsonArray(FreeBars.J(a), FreeBars.J(b)), ["diameter"] = 0.016, ["host"] = beam })!["id"]!;
        Assert.Equal(Math.Atan(0.25), HostBox.From(f.Model.Get(bar)!.Attrs[FreeBarHosts.FrameKey])!.Tilt, 9);
        // Steeper (the end 3 m up): the bar turns with the bottom, still 40 mm off it square to it.
        f.Run("structure.setBeamEnds", new JsonObject { ["ids"] = new JsonArray(beam), ["topOffsetEnd"] = 3.0 });
        var now = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(beam)!)!;
        Assert.Equal(Math.Atan(0.5), now.Tilt, 9);
        var pts = FreeBars.SpecOf(f.Model.Get(bar)!).Points;
        var slope = Beams.SlopeOf(f.Model, f.Model.Get(beam)!)!;
        var dir = (pts[1] - pts[0]).Normalized();
        Assert.Equal(new Vec3(2, 0, 1).Normalized().Z, dir.Z, 6);
        foreach (var p in pts)
            Assert.Equal(0.04, (p.Z - (slope.TopAt(p.Xy) - slope.VerticalDepth)) * slope.Cos, 5);
        Assert.Empty(((JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = bar })!)["issues"]!.AsArray());
        // Level again: an untilted box, stored without a tilt.
        f.Run("structure.setBeamSlope", new JsonObject { ["ids"] = new JsonArray(beam), ["slope"] = 0 });
        Assert.Null(((JsonObject)f.Model.Get(bar)!.Attrs[FreeBarHosts.FrameKey]!)["tilt"]);
    }

    [Fact]
    public void A_leaning_columns_box_runs_up_its_tilted_axis()
    {
        var (f, column) = Leaning();
        var box = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(column)!)!;
        Assert.Equal(Math.PI / 2, box.Angle, 9);
        Assert.Equal(-10 * Math.PI / 180, box.Tilt, 9);
        // The axis's direction is local z; across it the section's 0.40 each way.
        var up = box.Local(new Vec3(0, Sin10, Cos10));
        Assert.Equal(0, up.X, 9);
        Assert.Equal(0, up.Y, 9);
        Assert.Equal(1, up.Z, 9);
        Assert.Equal(0.4, box.Max.Y - box.Min.Y, 9);
        Assert.InRange(box.Max.X - box.Min.X, 0.4 - 1e-9, 0.4 + 2 * 0.2 * Sin10 + 1e-9);
    }
}
