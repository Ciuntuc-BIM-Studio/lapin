using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Doors, windows and furniture as DXF BLOCKs and INSERTs (forum topic 361, decision 1515): one block per distinct drawing in the
/// element's own frame, an INSERT per element with its turn and hand (a door of the other hand is the same block mirrored), its
/// mark and type as invisible attributes, its XDATA on the INSERT; exploded, each INSERT draws what the loose export draws.
/// </summary>
public sealed class DxfBlocksTests
{
    /// <summary>
    /// A long wall along x with five 900 doors (two of the other hand) and a wide one, and a wall up y with two more 900 doors: eight
    /// doors, two drawings (900 and 1200), turned two ways.
    /// </summary>
    static (Fixture F, string Plan, List<string> Doors, string Wide) House()
    {
        var f = new Fixture();
        var a = f.Wall(0, 0, 22, 0, height: 3);
        var b = f.Wall(22, 0, 22, 12, height: 3);
        var doors = new List<string>();
        string Door(string wall, double x, double y, string? type = null)
        {
            var args = new JsonObject { ["wallId"] = wall, ["x"] = x, ["y"] = y };
            if (type != null) args["typeId"] = type;
            var id = (string)f.Run("architecture.addDoor", args)!["id"]!;
            doors.Add(id);
            return id;
        }
        foreach (var x in new[] { 2.0, 5, 8 }) Door(a, x, 0);
        foreach (var x in new[] { 11.0, 14 }) f.Run("architecture.flipJoinery", new JsonObject { ["id"] = Door(a, x, 0), ["axis"] = "x" });
        var wideType = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = (JoinerySpec.DefaultDoor("Wide door") with { Width = 1.2 }).ToJson() })!["id"]!;
        var wide = Door(a, 18, 0, wideType);
        Door(b, 22, 4);
        Door(b, 22, 8);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan, doors, wide);
    }

    static DxfDocument Read(Fixture f, string plan, string profile) => DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", profile));

    /// <summary>The same profile as coordination without blocks: the loose drawing to compare with.</summary>
    static void Loose(Fixture f) => f.Run("view.dxfStandards", new JsonObject
    {
        ["profile"] = JsonNode.Parse("""{"id":"loose","name":"Loose","layers":"element","colors":"bylayer","hatches":"native"}"""),
    });

    [Fact]
    public void Eight_doors_of_two_sizes_and_both_hands_make_two_blocks()
    {
        var (f, plan, doors, _) = House();
        var doc = Read(f, plan, "coordination");
        var inserts = doc.Entities.OfType<DxfInsert>().Where(i => i.Layer == "Doors").ToList();
        Assert.Equal(doors.Count, inserts.Count);
        var used = inserts.Select(i => i.Block).Distinct().ToList();
        Assert.Equal(2, used.Count);
        Assert.All(used, n => Assert.True(doc.Blocks[n].Entities.Count > 0));
        // The other hand: mirrored; the wall up y: turned a quarter.
        Assert.Equal(2, inserts.Count(i => i.Sx < 0));
        Assert.Equal(2, inserts.Count(i => Math.Abs(i.RotationDeg - 90) < 1e-6 || Math.Abs(i.RotationDeg - 270) < 1e-6));
        // Named after the type and size.
        Assert.Contains(used, n => n.Contains("900x") || n.Contains("_900"));
        Assert.Contains(used, n => n.StartsWith("Wide_door_1200x", StringComparison.Ordinal));
        // No door line is left loose.
        Assert.DoesNotContain(doc.Entities, e => e is DxfLine && e.Layer == "Doors");
    }

    [Fact]
    public void Each_insert_exploded_draws_what_the_loose_export_draws()
    {
        var (f, plan, _, _) = House();
        Loose(f);
        var blocked = Read(f, plan, "coordination");
        var loose = Read(f, plan, "loose");
        static string K(Vec2 a, Vec2 b)
        {
            static string P(Vec2 p) => $"{Math.Round(p.X, 1) + 0.0:0.0},{Math.Round(p.Y, 1) + 0.0:0.0}";
            var (x, y) = (P(a), P(b));
            return string.CompareOrdinal(x, y) <= 0 ? x + ";" + y : y + ";" + x;
        }
        var expected = loose.Entities.OfType<DxfLine>().Where(l => l.Layer == "Doors").Select(l => K(l.A, l.B)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var got = new List<string>();
        foreach (var i in blocked.Entities.OfType<DxfInsert>().Where(i => i.Layer == "Doors"))
        {
            var r = i.RotationDeg * Math.PI / 180;
            Vec2 W(Vec2 p) { var q = new Vec2(p.X * i.Sx, p.Y * i.Sy); return i.At + new Vec2(q.X * Math.Cos(r) - q.Y * Math.Sin(r), q.X * Math.Sin(r) + q.Y * Math.Cos(r)); }
            got.AddRange(blocked.Blocks[i.Block].Entities.OfType<DxfLine>().Where(l => l.Layer == "Doors").Select(l => K(W(l.A), W(l.B))));
        }
        got.Sort(StringComparer.Ordinal);
        Assert.NotEmpty(expected);
        Assert.Equal(expected, got);
        // Every kind of entity is there as often (arcs, polylines, hatches).
        int Count(DxfDocument d, Type t) => d.Entities.Count(e => e.GetType() == t && e.Layer == "Doors");
        int InBlocks(Type t) => blocked.Entities.OfType<DxfInsert>().Where(i => i.Layer == "Doors").Sum(i => blocked.Blocks[i.Block].Entities.Count(e => e.GetType() == t && e.Layer == "Doors"));
        foreach (var t in new[] { typeof(DxfArc), typeof(DxfPolyline), typeof(DxfCircle), typeof(DxfHatch) })
            Assert.Equal(Count(loose, t), InBlocks(t));
    }

    [Fact]
    public void An_insert_carries_its_mark_and_type_and_its_XDATA()
    {
        var (f, plan, doors, wide) = House();
        var doc = Read(f, plan, "round-trip");
        var inserts = doc.Entities.OfType<DxfInsert>().Where(i => i.Layer == "IfcDoor").ToList();
        Assert.Equal(doors.Count, inserts.Count);
        var w = inserts.Single(i => i.XData?["LAPIN"].Contains($"guid={wide}") == true);
        // Invisible: data, not drawing.
        Assert.Empty(w.Attribs);
        Assert.Equal("Wide door", w.Values["TYPE"]);
        Assert.Equal(TagText.Mark(f.Model, f.Model.Get(wide)!), w.Values["MARK"]);
        // The block's own entities carry no XDATA: they are shared.
        Assert.All(doc.Blocks[w.Block].Entities, e => Assert.Null(e.XData));
    }

    [Fact]
    public void Without_blocks_in_the_profile_and_in_classic_doors_stay_loose()
    {
        var (f, plan, _, _) = House();
        Assert.DoesNotContain(Read(f, plan, "clean-plot").Entities, e => e is DxfInsert);
        Assert.DoesNotContain(DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!)).Entities, e => e is DxfInsert);
    }

    [Fact]
    public void Furniture_turned_shares_its_block()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Furniture.FurnitureModule());
        var type = (string)f.Run("furniture.createType", new JsonObject { ["kind"] = "kitchen", ["layout"] = "one-wall", ["spec"] = new JsonObject() })!["id"]!;
        var a = (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["against"] = false })!["id"]!;
        var b = (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 10, ["y"] = 5, ["against"] = false, ["rotation"] = 90 })!["id"]!;
        Assert.Equal(90, f.Model.Get(b)!.Num("rotation"), 6);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var doc = Read(f, plan, "coordination");
        var inserts = doc.Entities.OfType<DxfInsert>().Where(i => i.Layer == "Furniture").ToList();
        Assert.Equal(2, inserts.Count);
        Assert.Single(inserts.Select(i => i.Block).Distinct());
        Assert.Contains(inserts, i => Math.Abs(i.At.X - 10000) < 1e-6 && Math.Abs(i.At.Y - 5000) < 1e-6 && Math.Abs(i.RotationDeg - 90) < 1e-6);
        _ = a;
    }
}
