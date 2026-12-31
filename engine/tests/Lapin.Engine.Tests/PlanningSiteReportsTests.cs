using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Planning;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// What the site reports beside progress (<see cref="SiteReports"/>): a shortage, an issue and a delivery, each one undo step,
/// listed oldest first with what is still open; checked by kind; open to a guest who joined to look, as the marks are.
/// </summary>
public sealed class PlanningSiteReportsTests
{
    static Fixture F() => new(new ArchitectureModule(), new PlanningModule());

    static JsonObject List(Fixture f, JsonObject? a = null) => (JsonObject)f.Session.Query("planning.siteReports", a ?? new JsonObject())!;

    [Fact]
    public void A_shortage_an_issue_and_a_delivery_are_kept_listed_and_undone_one_step_each()
    {
        var f = F();
        f.Run("planning.createSchedule", new JsonObject { ["start"] = "2027-03-01", ["name"] = "Casa" });
        var task = (string)f.Run("planning.addTask", new JsonObject { ["name"] = "Walls", ["duration"] = 10 })!["id"]!;
        var shortage = (string)f.Run("planning.addSiteReport", new JsonObject
        {
            ["kind"] = "shortage", ["date"] = "2027-03-08", ["material"] = "Blocks 30x25", ["qty"] = 2, ["unit"] = "pallet", ["neededBy"] = "2027-03-11",
            ["expected"] = "2027-03-10", ["tasks"] = new JsonArray(task, "no-such-task"),
        })!["id"]!;
        var issue = (string)f.Run("planning.addSiteReport", new JsonObject
        {
            ["kind"] = "issue", ["date"] = "2027-03-04", ["title"] = "Lintel detail unclear", ["issueKind"] = "design", ["expected"] = "2027-03-09", ["tasks"] = new JsonArray(task),
        })!["id"]!;
        f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "delivery", ["date"] = "2027-03-05", ["material"] = "Blocks 30x25", ["qty"] = 6, ["unit"] = "pallet", ["supplier"] = "Vaslui bricks", ["note"] = "AV-1182" });
        var l = List(f);
        var reports = l["reports"]!.AsArray();
        Assert.Equal(["issue", "delivery", "shortage"], reports.Select(r => (string)r!["kind"]!).ToArray());
        Assert.Equal(2, (int)l["open"]!);
        var s = reports[2]!;
        Assert.Equal("Short of Blocks 30x25", (string)s["title"]!);
        Assert.Equal(2, (double)s["qty"]!);
        Assert.Equal("2027-03-11", (string)s["neededBy"]!);
        Assert.Equal([task], s["tasks"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.Equal("received", (string)reports[1]!["status"]!);
        // Resolved: no longer open; a resolution before the report is refused.
        f.Run("planning.updateSiteReport", new JsonObject { ["id"] = issue, ["resolved"] = "2027-03-10" });
        Assert.Equal(1, (int)List(f)["open"]!);
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.updateSiteReport", new JsonObject { ["id"] = shortage, ["resolved"] = "2027-03-01" }));
        Assert.Single(List(f, new JsonObject { ["kind"] = "shortage" })["reports"]!.AsArray());
        Assert.Equal(2, List(f, new JsonObject { ["from"] = "2027-03-05" })["reports"]!.AsArray().Count);
        // One undo step each: the resolution, then the delivery.
        f.Session.Undo();
        Assert.Equal(2, (int)List(f)["open"]!);
        f.Session.Undo();
        Assert.Equal(2, List(f)["reports"]!.AsArray().Count);
        f.Run("planning.removeSiteReport", new JsonObject { ["id"] = shortage });
        Assert.Single(List(f)["reports"]!.AsArray());
    }

    [Fact]
    public void Reports_are_checked_by_kind()
    {
        var f = F();
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "rumour" }));
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "shortage" }));
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "issue", ["issueKind"] = "gossip" }));
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "delivery", ["material"] = "Sand", ["status"] = "lost" }));
        Assert.Throws<Lapin.Platform.CommandException>(() => f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "delivery", ["material"] = "Sand", ["qty"] = -1 }));
        // An issue with no day is made today.
        f.Run("planning.addSiteReport", new JsonObject { ["kind"] = "issue", ["issueKind"] = "weather" });
        Assert.Equal(WorkCalendar.Date(Plan.Today()), (string)List(f)["reports"]![0]!["date"]!);
    }

    [Fact]
    public void A_guest_who_joined_to_look_may_report_from_site_but_not_remove_reports()
    {
        foreach (var c in new[] { "planning.addSiteReport", "planning.updateSiteReport" })
            Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", new JsonObject { ["command"] = c, ["args"] = new JsonObject { ["kind"] = "issue" } }, "viewer"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", new JsonObject { ["command"] = "planning.removeSiteReport" }, "viewer"));
    }
}
