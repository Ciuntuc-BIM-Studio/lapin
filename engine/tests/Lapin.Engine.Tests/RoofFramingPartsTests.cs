using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 627 (Sahrul, decisions 4655–4656): a hip roof's framing whose wall plates and hip rafters were not wanted, only the
/// rafters and purlins, and whose ends stood out at the corners. The plates and the hip and valley rafters may be left out (a
/// rafter then has no seat cut for a plate); every member of the framing stays inside the roof's outline in plan: a hip rafter
/// stops short of the eaves' corner by what its width and depth need, and the lowest purlin over the rafters sits over their tails.
/// </summary>
public sealed class RoofFramingPartsTests
{
    static string Hip(Fixture f, JsonObject more)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 8), new JsonArray(0, 8)), ["style"] = "ro_saxon" })!["id"]!;
        var attrs = new JsonObject { ["shape"] = "hip", ["structure"] = "rafters", ["pitch"] = 30, ["overhang"] = 0.5 };
        foreach (var (k, v) in more) attrs[k] = v?.DeepClone();
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });
        return id;
    }

    static List<RoofParts.Member> Members(Fixture f, string id)
    {
        var r = Roof.Resolve(f.Model.Get(id)!, f.Model)!;
        return RoofParts.Framing(r, Roof.Solve(r).Shape!);
    }

    [Theory]
    [InlineData("under")]
    [InlineData("over")]
    public void Every_member_of_a_hip_roofs_framing_stays_inside_its_outline(string purlins)
    {
        var f = new Fixture();
        var id = Hip(f, new JsonObject { ["purlinPosition"] = purlins });
        // The eaves 0.5 m out: −0.5 … 10.5 by −0.5 … 8.5.
        foreach (var p in f.Session.Geometry(id)!.Parts.Where(p => p.Key!.StartsWith("timber:", StringComparison.Ordinal)))
        {
            var b = Measure.Bounds(p.Solid)!.Value;
            Assert.True(b.Min.X >= -0.5 - 1e-6 && b.Max.X <= 10.5 + 1e-6 && b.Min.Y >= -0.5 - 1e-6 && b.Max.Y <= 8.5 + 1e-6, $"{p.Key} {p.Name}: {b.Min} … {b.Max}");
        }
        var members = Members(f, id);
        Assert.Equal(4, members.Count(m => m.Role == "hip"));
        if (purlins == "over") Assert.True(members.Count(m => m.Role == "purlin") >= 16);
    }

    [Fact]
    public void The_wall_plates_and_the_hip_rafters_may_be_left_out()
    {
        var f = new Fixture();
        var id = Hip(f, new JsonObject { ["purlinPosition"] = "over" });
        var all = Members(f, id);
        Assert.Equal(4, all.Count(m => m.Role == "plate"));
        Assert.Equal(4, all.Count(m => m.Role == "hip"));
        var rafterVolume = f.Session.Geometry(id)!.Parts.Where(p => p.Key!.StartsWith("timber:rafter:", StringComparison.Ordinal)).Sum(p => Measure.Volume(p.Solid));

        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { [RoofParts.OmitPlatesKey] = true, [RoofParts.OmitHipsKey] = true } });
        var some = Members(f, id);
        Assert.DoesNotContain(some, m => m.Role is "plate" or "hip" or "valley");
        // The rafters and purlins as before; without a plate the rafters have no seat cut into them, so a little more timber.
        Assert.Equal(all.Count(m => m.Role == "rafter"), some.Count(m => m.Role == "rafter"));
        Assert.Equal(all.Count(m => m.Role == "purlin"), some.Count(m => m.Role == "purlin"));
        var parts = f.Session.Geometry(id)!.Parts;
        Assert.DoesNotContain(parts, p => p.Key!.StartsWith("timber:plate:", StringComparison.Ordinal) || p.Key!.StartsWith("timber:hip:", StringComparison.Ordinal));
        Assert.True(parts.Where(p => p.Key!.StartsWith("timber:rafter:", StringComparison.Ordinal)).Sum(p => Measure.Volume(p.Solid)) > rafterVolume);
        // Undone in one step.
        f.Session.Undo();
        Assert.Equal(4, Members(f, id).Count(m => m.Role == "plate"));
    }
}
