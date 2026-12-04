using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// How near an end must come to be joined (forum topic 366, point 2; decision 1076). A project made before keeps today's rule (an
/// end within twice the thicker wall's thickness of where the axes cross is taken into a corner); a project with a capture
/// distance joins an end only where it touches the other wall's body, or comes within that distance of it. Here B is a 300 mm
/// wall on x = 0, its faces at x = ±0.15; A runs along y = 5 from x = 5 to 10 cm past B's outer face (x = −0.25).
/// </summary>
public class JoinCaptureTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static (Fixture F, string Type) Make(double? capture)
    {
        var f = new Fixture();
        var t = f.Type("Brick 300", ("Brick", 0.3, true));
        if (capture != null) f.Run("element.setJoinCapture", new JsonObject { ["project"] = capture });
        return (f, t);
    }

    static string Kind(Fixture f, string a, string b) => (string)Joins.Between(f.Model, a, b)!.Attrs!["kind"]!;

    [Fact]
    public void A_project_made_before_pulls_an_end_drawn_past_a_face_into_a_corner()
    {
        var (f, t) = Make(null);
        Assert.Null(Joins.ProjectCapture(f.Model));
        var b = f.Wall(0, 0, 0, 5, t);
        var a = f.Wall(5, 5, -0.25, 5, t);
        Assert.Equal("L", Kind(f, a, b));
        Assert.Equal(0, P(f.Model.Get(a)!.Attrs["end"]).X, 9);
    }

    [Fact]
    public void With_a_capture_distance_an_end_drawn_past_a_face_stays_there_and_the_other_wall_stops_on_it()
    {
        var (f, t) = Make(0.02);
        var b = f.Wall(0, 0, 0, 5, t);
        var a = f.Wall(5, 5, -0.25, 5, t);
        Assert.Equal("T", Kind(f, a, b));
        Assert.Equal(-0.25, P(f.Model.Get(a)!.Attrs["end"]).X, 9);
        // B ends on A's run, cut at its face.
        var bb = f.Bounds(b);
        Assert.Equal(4.85, bb.Max.Y, 6);
    }

    [Fact]
    public void An_end_drawn_to_a_face_or_a_click_short_of_it_still_joins_one_further_off_does_not()
    {
        var (f, t) = Make(0.02);
        var b = f.Wall(0, 0, 0, 5, t);
        var touching = f.Wall(5, 1, 0.15, 1, t);
        var short1 = f.Wall(5, 2, 0.165, 2, t);
        var away = f.Wall(5, 3, 0.25, 3, t);
        Assert.Equal("T", Kind(f, touching, b));
        Assert.Equal("T", Kind(f, short1, b));
        Assert.Null(Joins.Between(f.Model, away, b));
        Assert.Equal(0.25, P(f.Model.Get(away)!.Attrs["end"]).X, 9);
    }

    [Fact]
    public void An_ends_own_distance_overrides_the_projects()
    {
        var (f, t) = Make(0.02);
        var b = f.Wall(0, 0, 0, 5, t);
        var a = f.Wall(5, 3, 0.25, 3, t);
        Assert.Null(Joins.Between(f.Model, a, b));
        f.Run("element.setJoinCapture", new JsonObject { ["ids"] = new JsonArray(a), ["end"] = 0.2 });
        Assert.Equal(0.2, Joins.OwnCapture(f.Model.Get(a)!, 1));
        Assert.Null(Joins.OwnCapture(f.Model.Get(a)!, 0));
        // Its end nudged: now within its own 200 mm of B's face, it joins.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = a, ["x2"] = 0.26 });
        Assert.Equal("T", Kind(f, a, b));
        f.Run("element.setJoinCapture", new JsonObject { ["ids"] = new JsonArray(a), ["end"] = null });
        Assert.Null(f.Model.Get(a)!.Attrs[Joins.CaptureKey]);
        Assert.Throws<CommandException>(() => f.Run("element.setJoinCapture", new JsonObject { ["project"] = -1 }));
    }

    [Fact]
    public void Dragged_with_auto_join_off_an_end_goes_where_it_is_dropped()
    {
        var (f, t) = Make(null);
        var b = f.Wall(0, 0, 0, 5, t);
        var a = f.Wall(5, 3, 2, 3, t);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = a, ["x2"] = 0.3, ["detachJoinedEnds"] = true, ["autoJoin"] = false });
        Assert.Null(Joins.Between(f.Model, a, b));
        Assert.Equal(0.3, P(f.Model.Get(a)!.Attrs["end"]).X, 9);
        // Without Alt, the same drop joins (today's rule: within 0.6 m of the axis).
        f.Run("architecture.updateWall", new JsonObject { ["id"] = a, ["x2"] = 0.31, ["detachJoinedEnds"] = true });
        Assert.Equal("T", Kind(f, a, b));
    }

    [Fact]
    public void The_join_target_is_told_for_a_point_without_changing_the_model()
    {
        var (f, t) = Make(0.02);
        var b = f.Wall(0, 0, 0, 5, t);
        var a = f.Wall(5, 3, 2, 3, t);
        var hit = (JsonObject?)f.Session.Query("architecture.joinTarget", new JsonObject { ["id"] = a, ["end"] = "end", ["x"] = 0.1, ["y"] = 3 });
        Assert.NotNull(hit);
        Assert.Equal(b, (string?)hit!["wallId"]);
        Assert.Equal("T", (string?)hit["kind"]);
        Assert.Equal(0, (double)hit["x"]!, 9);
        Assert.Null(f.Session.Query("architecture.joinTarget", new JsonObject { ["id"] = a, ["end"] = "end", ["x"] = 0.4, ["y"] = 3 }));
        Assert.Equal(2, P(f.Model.Get(a)!.Attrs["end"]).X, 9);
    }

    [Fact]
    public void A_new_project_starts_with_the_capture_distance_one_opened_plain_has_none()
    {
        var f = new Fixture();
        f.Session.New();
        Assert.Equal(Joins.NewProjectCapture, Joins.ProjectCapture(f.Model));
        f.Session.New(plain: true);
        Assert.Null(Joins.ProjectCapture(f.Model));
    }
}
