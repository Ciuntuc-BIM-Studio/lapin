using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A DXF export profile in a publish set and a CDE issue (forum topic 361, decision 1520): the set keeps the profile with its
/// formats and writes its sheets' and views' DXFs with it; an issue takes one for its sheets' DXFs; an unknown profile is refused
/// before anything is written; without one, the classic DXF as before.
/// </summary>
public sealed class DxfPublishProfileTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StructureModule());

    static (string Sheet, string Plan) SheetWithPlan(Fixture f)
    {
        f.Wall(0, 0, 6, 0, height: 3);
        var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plan", ["number"] = "A-101", ["paper"] = "A3" })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Plan", ["scale"] = 100 })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = plan, ["x"] = 150, ["y"] = 120 });
        return (s, plan);
    }

    static string Text(byte[] b) => Encoding.Latin1.GetString(b);

    [Fact]
    public void A_publish_set_keeps_its_profile_and_writes_its_DXFs_with_it()
    {
        var f = F();
        var (sheet, plan) = SheetWithPlan(f);
        var id = (string)f.Run("publish.setSet", new JsonObject
        {
            ["name"] = "Coordination", ["sheets"] = new JsonArray(sheet), ["views"] = new JsonArray(plan),
            ["formats"] = new JsonObject { ["pdf"] = false, ["dxf"] = true, ["dxfProfile"] = "coordination" },
        })!["id"]!;
        var set = ((JsonArray)f.Session.Query("publish.sets", [])!).OfType<JsonObject>().Single(s => (string?)s["id"] == id);
        Assert.Equal("coordination", (string?)set["formats"]!["dxfProfile"]);
        var (sheets, views, formats, name, _) = PublishSets.Request(f.Model, new JsonObject { ["set"] = id });
        var outs = PublishSets.Files(f.Session.Reader, sheets, views, formats, name);
        Assert.Equal(2, outs.Count);
        Assert.All(outs, o => Assert.Contains("profile Consultant coordination", Text(o.Bytes)));
        Assert.All(outs, o => Assert.Contains("\n  8\nWalls\n", Text(o.Bytes)));
        // Back to classic: "" (or "classic") clears it.
        f.Run("publish.setSet", new JsonObject { ["id"] = id, ["formats"] = new JsonObject { ["dxfProfile"] = "" } });
        var (s2, v2, f2, n2, _) = PublishSets.Request(f.Model, new JsonObject { ["set"] = id });
        Assert.Null(f2.DxfProfile);
        Assert.All(PublishSets.Files(f.Session.Reader, s2, v2, f2, n2), o => Assert.DoesNotContain("profile ", Text(o.Bytes)));
        // An unknown profile is refused when the set is saved.
        Assert.Throws<CommandException>(() => f.Run("publish.setSet", new JsonObject { ["id"] = id, ["formats"] = new JsonObject { ["dxfProfile"] = "nope" } }));
    }

    [Fact]
    public void A_CDE_issue_writes_its_sheets_DXFs_with_the_profile_asked()
    {
        var f = F();
        var (sheet, _) = SheetWithPlan(f);
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["drawnBy"] = "IC", ["checkedBy"] = "AB", ["date"] = "30.10.2026", ["phase"] = "DTAC" } });
        var store = Lapin.Package.PackageIssues.Empty();
        Assert.Throws<CommandException>(() => CdeIssue.Run(f.Session, store, new JsonObject
            { ["sheets"] = new JsonArray(sheet), ["revision"] = "P01", ["status"] = "S3", ["toFolder"] = false, ["dxf"] = true, ["dxfProfile"] = "nope" }));
        Assert.Empty(Lapin.Platform.Cde.CdeIssues.All(f.Model));
        var (r, _) = CdeIssue.Run(f.Session, store, new JsonObject
            { ["sheets"] = new JsonArray(sheet), ["revision"] = "P01", ["status"] = "S3", ["toFolder"] = false, ["dxf"] = true, ["dxfProfile"] = "clean-plot" });
        var dxf = ((JsonArray)r["files"]!).OfType<JsonObject>().Single(x => (string?)x["kind"] == "dxf");
        Assert.Contains("profile Clean plot", Text(store.Get((string)dxf["sha256"]!)));
    }
}
