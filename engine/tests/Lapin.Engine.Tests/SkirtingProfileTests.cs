using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>Skirtings of a custom profile (docs/plan-profile-manager.md, P4): a project profile swept and mitred round a room, the six coded shapes unchanged.</summary>
public class SkirtingProfileTests
{
    static (Fixture F, string Room) Box()
    {
        var f = new Fixture();
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        string[] walls = [f.Wall(0, 0, 4, 0, type), f.Wall(4, 0, 4, 5, type), f.Wall(4, 5, 0, 5, type), f.Wall(0, 5, 0, 0, type)];
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[0], ["along"] = 2 });
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 2.5 })!["id"]!;
        return (f, room);
    }

    /// <summary>A 100 mm board, 15 mm thick, with a 25 mm foot 20 mm high: an L, u out of the wall's face, v up from the floor.</summary>
    static JsonObject Board(double h = 0.1) => new()
    {
        ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(0.025, 0), new JsonArray(0.025, 0.02), new JsonArray(0.015, 0.02), new JsonArray(0.015, h), new JsonArray(0, h)),
        ["insertion"] = new JsonArray(0, 0),
    };

    static double LArea(double h) => 0.025 * 0.02 + 0.015 * (h - 0.02);

    static Dictionary<string, double> Qs(Fixture f, string id) =>
        f.Session.Quantities(id).Single(s => s.Name == "Lapin_SkirtingQuantities").Quantities.ToDictionary(x => x.Name, x => x.Value);

    static JsonObject Custom(string name) => new SkirtingSpec(name, "custom", 0.08, 0.012, "Oak", "#b98a55").ToJson();

    [Fact]
    public void A_custom_profile_is_swept_round_the_room_mitred_at_its_corners()
    {
        var (f, room) = Box();
        var pid = (string)f.Run("profile.create", new JsonObject { ["name"] = "Oak L skirting", ["use"] = "skirting", ["profile"] = Board() })!["id"]!;
        Assert.Equal("skirting", f.Model.Get(pid)!.Str("use"));
        var tid = (string)f.Run("architecture.createSkirtingType", new JsonObject { ["spec"] = Custom("Oak L 100"), ["profileId"] = pid })!["id"]!;
        var id = (string)f.Run("architecture.addSkirting", new JsonObject { ["storeyId"] = f.Storey, ["roomId"] = room, ["typeId"] = tid })!["id"]!;

        var spec = Skirtings.SpecOf(f.Model, f.Model.Get(id)!);
        Assert.Equal("custom", spec.Profile);
        Assert.Equal(0.1, spec.Height, 9);
        Assert.Equal(0.025, spec.Thickness, 9);
        Assert.Equal(LArea(0.1), Skirtings.AreaOf(f.Model, f.Model.Get(id)!), 9);

        var q = Qs(f, id);
        Assert.Equal(17.2 - 0.9, q["Length"], 6);
        Assert.Equal(0.1, q["Height"], 9);
        var solid = Assert.Single(f.Session.Geometry(id)!.Parts).Solid;
        var box = Measure.Bounds(solid)!.Value;
        Assert.Equal(0, box.Min.Z, 6);
        Assert.Equal(0.1, box.Max.Z, 6);
        Assert.Equal(0.1, box.Min.X, 6);
        Assert.Equal(3.9, box.Max.X, 6);
        // The profile swept along the length, the mitres inside the corners taking a little off.
        Assert.InRange(Measure.Volume(solid) / (q["Length"] * LArea(0.1)), 0.99, 1.0);
        // Its foot stands 25 mm off the wall's face: the south wall's face is at y = 0.1.
        Assert.Contains(solid.Vertices, v => Math.Abs(v.Y - 0.125) < 1e-6 && v.Z < 1e-6);
        Assert.DoesNotContain(solid.Vertices, v => v.Y > 0.1 + 1e-6 && v.Y < 0.125 - 1e-6 && v.X > 0.2 && v.X < 1.5);
    }

    [Fact]
    public void The_profile_changed_its_skirtings_follow_in_one_undo_step_keeping_their_ids()
    {
        var (f, room) = Box();
        var pid = (string)f.Run("profile.create", new JsonObject { ["name"] = "Oak L skirting", ["use"] = "skirting", ["profile"] = Board() })!["id"]!;
        var tid = (string)f.Run("architecture.createSkirtingType", new JsonObject { ["spec"] = Custom("Oak L"), ["profileId"] = pid })!["id"]!;
        var id = (string)f.Run("architecture.addSkirting", new JsonObject { ["storeyId"] = f.Storey, ["roomId"] = room, ["typeId"] = tid })!["id"]!;

        f.Run("profile.update", new JsonObject { ["id"] = pid, ["profile"] = Board(0.15) });
        Assert.Equal(0.15, Measure.Bounds(f.Session.Geometry(id)!.Parts[0].Solid)!.Value.Max.Z, 6);
        Assert.Equal(0.15, Qs(f, id)["Height"], 9);
        // The same skirting (its id is its GlobalId), rebuilt.
        Assert.NotNull(f.Model.Get(id));

        f.Session.Undo();
        Assert.Equal(0.1, Measure.Bounds(f.Session.Geometry(id)!.Parts[0].Solid)!.Value.Max.Z, 6);
    }

    [Fact]
    public void A_custom_type_needs_its_profile_and_a_coded_one_lets_it_go()
    {
        var (f, _) = Box();
        Assert.Throws<CommandException>(() => f.Run("architecture.createSkirtingType", new JsonObject { ["spec"] = Custom("No profile") }));
        // A catalogue profile is made a project profile the first time.
        var tid = (string)f.Run("architecture.createSkirtingType", new JsonObject { ["spec"] = Custom("Half-round"), ["catalog"] = "halfRound" })!["id"]!;
        Assert.NotNull(f.Model.Get(tid)!.Str(Profiles.IdKey));
        f.Run("architecture.updateSkirtingType", new JsonObject { ["id"] = tid, ["spec"] = new SkirtingSpec("MDF 80 bevelled").ToJson() });
        Assert.Null(f.Model.Get(tid)!.Attrs[Profiles.Key]);
        Assert.Null(f.Model.Get(tid)!.Str(Profiles.IdKey));
    }

    [Fact]
    public void The_six_coded_shapes_give_the_same_section_as_before()
    {
        var (f, room) = Box();
        foreach (var shape in new[] { "flush", "bevelled", "moulded", "cove", "pencil", "bullnose" })
        {
            var spec = new SkirtingSpec($"Coded {shape}", shape, 0.08, 0.012);
            var tid = (string)f.Run("architecture.createSkirtingType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
            var id = (string)f.Run("architecture.addSkirting", new JsonObject { ["storeyId"] = f.Storey, ["roomId"] = room, ["typeId"] = tid })!["id"]!;
            Assert.Equal(Skirtings.Profile(spec), Skirtings.ProfileOf(f.Model, f.Model.Get(id)!));
            Assert.Equal(Skirtings.Area(spec), Skirtings.AreaOf(f.Model, f.Model.Get(id)!), 12);
            Assert.Null(f.Model.Get(tid)!.Attrs[Profiles.Key]);
        }
    }
}
