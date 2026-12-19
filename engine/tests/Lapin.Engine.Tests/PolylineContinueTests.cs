using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Continue a path from its end (forum topic 421, item 7, docs/plan-modelling-workflow-421.md C1): <c>element.continue</c> adds
/// points beyond an end of an element along a polyline (a railing, an MEP run, a path or a road), straight or as arcs, as its
/// own drawing does; what hangs on it stays where it was along it; one undo step.
/// </summary>
public sealed class PolylineContinueTests
{
    static JsonArray P(double x, double y) => new(x, y);
    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);
    static void Near(double x, double y, Vec2 got) { Assert.Equal(x, got.X, 6); Assert.Equal(y, got.Y, 6); }
    static double Q(Fixture f, string id, string set, string name) =>
        f.Session.Quantities(id).Single(q => q.Name == set).Quantities.Single(q => q.Name == name).Value;

    static string Railing(Fixture f, JsonArray points) =>
        (string)f.Run("architecture.addRailing", new JsonObject { ["storeyId"] = f.Storey, ["points"] = points })!["id"]!;

    [Fact]
    public void A_railing_continued_by_two_points_keeps_its_line_and_its_design_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Railing(f, Pts((0, 0), (4, 0)));
        var style = f.Model.Get(r)!.Str("style");
        f.Run("element.continue", new JsonObject { ["id"] = r, ["end"] = "end", ["points"] = Pts((4, 3), (8, 3)) });
        var pts = Railings.Points(f.Model.Get(r)!);
        Assert.Equal(4, pts.Count);
        Near(0, 0, pts[0]); Near(4, 0, pts[1]); Near(4, 3, pts[2]); Near(8, 3, pts[3]);
        Assert.Equal(11, Q(f, r, "Qto_RailingBaseQuantities", "Length"), 6);
        // Its design kept, its posts laid along the whole line as along any railing of it (derived from its spacing).
        Assert.Equal(style, f.Model.Get(r)!.Str("style"));
        Assert.NotEmpty(f.Session.Geometry(r)!.Parts);
        f.Session.Undo();
        Assert.Equal(2, Railings.Points(f.Model.Get(r)!).Count);
    }

    [Fact]
    public void A_railing_continued_from_its_start_with_an_arc_runs_back_and_keeps_its_end()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Railing(f, Pts((0, 0), (4, 0)));
        // From its start (0, 0), a half circle of radius 1 to (-2, 0)... the arc drawn from the end outwards, bulging to its left.
        f.Run("element.continue", new JsonObject { ["id"] = r, ["end"] = "start", ["points"] = Pts((-2, 0)), ["rises"] = new JsonArray(1) });
        var e = f.Model.Get(r)!;
        var pts = Railings.Points(e);
        Near(-2, 0, pts[0]); Near(0, 0, pts[1]); Near(4, 0, pts[2]);
        // Run the other way, its rise turns sign: the same arc.
        Assert.Equal(-1, Railings.Rises(e, 3)[0], 9);
        Assert.Equal(4 + Math.PI, Q(f, r, "Qto_RailingBaseQuantities", "Length"), 6);
    }

    [Fact]
    public void Nothing_to_continue_to_or_a_point_on_the_end_is_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Railing(f, Pts((0, 0), (4, 0)));
        Assert.Throws<CommandException>(() => f.Run("element.continue", new JsonObject { ["id"] = r, ["end"] = "end", ["points"] = new JsonArray() }));
        Assert.Throws<CommandException>(() => f.Run("element.continue", new JsonObject { ["id"] = r, ["end"] = "end", ["points"] = Pts((4, 0)) }));
        Assert.Throws<CommandException>(() => f.Run("element.continue", new JsonObject { ["id"] = r, ["end"] = "middle", ["points"] = Pts((5, 0)) }));
        Assert.Equal(2, Railings.Points(f.Model.Get(r)!).Count);
    }

    static double RunLength(MepFixture f, string id) => f.Session.Quantities(id).Single(q => q.Name == "Lapin_Mep").Quantities.Single(q => q.Name == "Length").Value;

    [Fact]
    public void An_mep_run_continued_keeps_its_branches_where_they_were_along_it_and_from_its_start_counts_them_on()
    {
        var f = new MepFixture();
        var sys = f.System(Lapin.Mep.Services.ColdWater, new JsonObject { ["pair"] = false });
        var run = f.Id("mep.drawRun", new JsonObject { ["systemId"] = sys, ["points"] = Pts((0, 0), (6, 0)) });
        var branch = f.Id("mep.drawRun", new JsonObject { ["systemId"] = sys, ["points"] = Pts((2, 3), (2, 0)), ["end"] = new JsonObject { ["runId"] = run, ["station"] = 2 } });
        f.Run("element.continue", new JsonObject { ["id"] = run, ["end"] = "end", ["points"] = Pts((6, 4)) });
        Assert.Equal(10, RunLength(f, run), 6);
        var at = Lapin.Mep.Runs.EndOf(f.Model, f.Model.Get(branch)!, "end")!;
        Assert.Equal(run, at.RunId);
        Assert.Equal(2, at.Station, 6);
        // From its start: the branch stays where it is, 3 m further along the run.
        f.Run("element.continue", new JsonObject { ["id"] = run, ["end"] = "start", ["points"] = Pts((-3, 0)) });
        Near(-3, 0, Lapin.Mep.Runs.Points(f.Model.Get(run)!)[0]);
        Assert.Equal(5, Lapin.Mep.Runs.EndOf(f.Model, f.Model.Get(branch)!, "end")!.Station, 6);
    }

    [Fact]
    public void A_path_continued_keeps_its_start_station_and_from_its_start_starts_earlier()
    {
        var f = new Fixture(new Lapin.Civil.CivilModule());
        var p = (string)f.Run("civil.addPath", new JsonObject { ["points"] = Pts((0, 0), (20, 0)), ["width"] = 2 })!["id"]!;
        f.Run("civil.setCorridor", new JsonObject { ["id"] = p, ["stationStart"] = 100 });
        f.Run("element.continue", new JsonObject { ["id"] = p, ["end"] = "end", ["points"] = Pts((20, 10)) });
        Assert.Equal(30, Q(f, p, "Lapin_PavementQuantities", "Length"), 6);
        Assert.Equal(100, Lapin.Civil.CorridorSpec.Of(f.Model.Get(p)!).StationStart, 9);
        f.Run("element.continue", new JsonObject { ["id"] = p, ["end"] = "start", ["points"] = Pts((-5, 0)) });
        Assert.Equal(95, Lapin.Civil.CorridorSpec.Of(f.Model.Get(p)!).StationStart, 9);
    }
}
