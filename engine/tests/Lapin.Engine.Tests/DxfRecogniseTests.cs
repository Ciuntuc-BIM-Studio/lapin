using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Import;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A DXF Lapin wrote, recognised on import (forum topic 361, D8, decision 1523): the profile and layer map its comment names, the
/// map read backwards into conversions for its layers (proposed, not applied), its elements found by GlobalId (reported, not
/// changed), its blocks matched to the project's types, and the GlobalIds kept on the drafting the import makes (<c>dxfGuid</c>).
/// </summary>
public sealed class DxfRecogniseTests
{
    static (Fixture F, string Plan, string Wall, string Door) House()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        f.Wall(6, 0, 6, 4, height: 3);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["x"] = 3, ["y"] = 0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan, wall, door);
    }

    static byte[] Export(Fixture f, string plan, string profile) => Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", profile);

    static JsonObject Info(Fixture f, string plan, byte[] dxf) =>
        (JsonObject)((JsonObject)f.Session.Query("drafting.dxfInfo", new JsonObject { ["viewId"] = plan, ["name"] = "x.dxf", ["data"] = Convert.ToBase64String(dxf) })!)["lapin"]!;

    [Fact]
    public void A_round_trip_file_names_its_profile_proposes_conversions_and_finds_its_elements()
    {
        var (f, plan, wall, door) = House();
        var lapin = Info(f, plan, Export(f, plan, "round-trip"));
        Assert.True((bool)lapin["byLapin"]!);
        Assert.Equal("round-trip", (string?)lapin["profileId"]);
        Assert.Equal("ifc", (string?)lapin["mapId"]);
        Assert.Contains(((JsonArray)lapin["proposals"]!).OfType<JsonObject>(), p => (string?)p["layer"] == "IfcWall" && (string?)p["converter"] == "walls");
        var elements = ((JsonArray)lapin["elements"]!).OfType<JsonObject>().Select(e => (string?)e["id"]).ToList();
        Assert.Contains(wall, elements);
        Assert.Contains(door, elements);
        Assert.Equal(0, (int)lapin["otherElements"]!);
        var doorType = Types.Of(f.Model, f.Model.Get(door)!)!;
        Assert.Contains(((JsonArray)lapin["types"]!).OfType<JsonObject>(), t => (string?)t["typeId"] == doorType.Id && (int)t["inserts"]! == 1);
    }

    [Fact]
    public void A_coordination_file_proposes_its_element_layers_and_a_file_without_a_comment_is_known_by_its_layers()
    {
        var (f, plan, _, _) = House();
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)) });
        var bytes = Export(f, plan, "coordination");
        var lapin = Info(f, plan, bytes);
        Assert.Contains(((JsonArray)lapin["proposals"]!).OfType<JsonObject>(), p => (string?)p["layer"] == "Walls" && (string?)p["converter"] == "walls");
        // The comment taken away: the Element map is still found by its layers (Walls, Slabs).
        var text = Encoding.Latin1.GetString(bytes);
        text = "999\nsome other program" + text[text.IndexOf('\n', 4)..];
        var bare = Info(f, plan, Encoding.Latin1.GetBytes(text));
        Assert.False((bool)bare["byLapin"]!);
        Assert.Equal("element", (string?)bare["mapId"]);
    }

    [Fact]
    public void A_plain_DXF_is_not_taken_for_Lapins()
    {
        var (f, plan, _, _) = House();
        const string dxf = "0\nSECTION\n2\nENTITIES\n0\nLINE\n8\n0\n10\n0\n20\n0\n11\n1\n21\n1\n0\nENDSEC\n0\nEOF\n";
        var info = (JsonObject)f.Session.Query("drafting.dxfInfo", new JsonObject { ["viewId"] = plan, ["name"] = "x.dxf", ["data"] = Convert.ToBase64String(Encoding.ASCII.GetBytes(dxf)) })!;
        Assert.Null(info["lapin"]);
    }

    [Fact]
    public void The_import_keeps_each_entitys_GlobalId_on_its_drafting()
    {
        var (f, plan, wall, _) = House();
        var bytes = Export(f, plan, "round-trip");
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["name"] = "Underlay" })!["id"]!;
        f.Run("drafting.importDxf", new JsonObject { ["viewId"] = other, ["name"] = "house.dxf", ["data"] = Convert.ToBase64String(bytes) });
        var drafted = f.Model.OfClass(IfcClass.Annotation).Where(e => e.Str("viewId") == other).ToList();
        Assert.Contains(drafted, e => e.Str(LapinDxf.GuidKey) == wall);
        // Nothing of the model changed: the wall is as it was.
        Assert.NotNull(f.Model.Get(wall));
    }
}
