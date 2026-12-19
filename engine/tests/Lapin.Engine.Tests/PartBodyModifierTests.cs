using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A part body's own 3D transform (rotate, scale, origin), its revolve axis given as a point and a direction, its own steps,
/// a loft through outlines written in the definition, and smooth marking (PR 279).
/// </summary>
public sealed class PartBodyModifierTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.SignedVolume(p.Solid));
    static (Vec3 Min, Vec3 Max) Box(Fixture f, string id)
    {
        var v = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        return (new(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z)), new(v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z)));
    }
    static void AssertBox(Fixture f, string id, Vec3 lo, Vec3 hi)
    {
        var (a, b) = Box(f, id);
        Assert.Equal(lo.X, a.X, 6); Assert.Equal(lo.Y, a.Y, 6); Assert.Equal(lo.Z, a.Z, 6);
        Assert.Equal(hi.X, b.X, 6); Assert.Equal(hi.Y, b.Y, 6); Assert.Equal(hi.Z, b.Z, 6);
    }
    /// <summary>Every edge of every part met once each way.</summary>
    static bool Watertight(Fixture f, string id)
    {
        foreach (var p in f.Session.Geometry(id)!.Parts)
        {
            var edges = new Dictionary<(int, int), int>();
            foreach (var face in p.Solid.Faces)
                foreach (var ring in face.Holes.Prepend(face.Outer))
                    for (var i = 0; i < ring.Length; i++) { var e = (ring[i], ring[(i + 1) % ring.Length]); edges[e] = edges.GetValueOrDefault(e) + 1; }
            if (!edges.All(e => e.Value == edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)))) return false;
        }
        return true;
    }
    static JsonObject Def(Fixture f, string part) => f.Model.Get(part)!.Attrs["def"]!.AsObject();
    static JsonObject Rect(string id, double x0, double y0, double x1, double y1) => O(("id", id), ("type", "polyline"), ("closed", true), ("pts", J(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1))));

    /// <summary>A part of one parameter H (1) and a sketch s1 (a 1 × 0.5 rectangle unless given), placed at the origin.</summary>
    static (string Part, string Id) New(Fixture f, JsonArray bodies, JsonArray? shapes = null)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Part"), ("def", O(
            ("params", J(O(("key", "H"), ("default", 1)))),
            ("sketches", J(O(("id", "s1"), ("plane", "xy"), ("shapes", shapes?.DeepClone() ?? J(Rect("r", 0, 0, 1, 0.5))), ("constraints", J())))),
            ("bodies", bodies)))))!["id"]!;
        return (part, (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!);
    }
    static JsonObject Body(params (string K, JsonNode? V)[] kv) { var b = O(("name", "B"), ("sketch", "s1"), ("depth", 1)); foreach (var (k, v) in kv) b[k] = v; return b; }

    [Fact]
    public void A_body_turns_and_scales_about_its_origin()
    {
        var f = F();
        var (_, a) = New(f, J(Body(("rotate", J(0, 0, 90)))));
        Assert.Equal(0.5, Volume(f, a), 6);
        AssertBox(f, a, new(-0.5, 0, 0), new(0, 1, 1));
        Assert.True(Watertight(f, a));
        var (_, b) = New(f, J(Body(("rotate", J(90, 0, 0)))));
        AssertBox(f, b, new(0, -1, 0), new(1, 0, 0.5));
        var (_, c) = New(f, J(Body(("scale", J(2, 1, 3)))));
        Assert.Equal(3, Volume(f, c), 6);
        AssertBox(f, c, new(0, 0, 0), new(2, 0.5, 3));
        Assert.True(Watertight(f, c));
        // Turned inside out by a negative scale, made right again.
        var (_, d) = New(f, J(Body(("scale", -1))));
        Assert.Equal(0.5, Volume(f, d), 6);
        AssertBox(f, d, new(-1, -0.5, -1), new(0, 0, 0));
        Assert.True(Watertight(f, d));
        var (_, e) = New(f, J(Body(("rotate", J(0, 0, 90)), ("origin", J(1, 0, 0)))));
        AssertBox(f, e, new(0.5, -1, 0), new(1, 0, 1));
        // Scaled, then turned.
        var (_, g) = New(f, J(Body(("scale", 2), ("rotate", J(0, 0, 90)))));
        Assert.Equal(4, Volume(f, g), 6);
        AssertBox(f, g, new(-1, 0, 0), new(0, 2, 2));
        // A formula of the parameters.
        var (_, h) = New(f, J(Body(("rotate", J("H * 90", 0, 0)))));
        AssertBox(f, h, new(0, -1, 0), new(1, 0, 0.5));
    }

    [Fact]
    public void A_revolve_turns_about_an_axis_given_as_a_point_and_a_direction()
    {
        var f = F();
        var shapes = J(Rect("r", 1, 0, 2, 1));
        var (_, a) = New(f, J(Body(("op", "revolve"), ("axis", O(("at", J(0, 0)), ("dir", J(0, 1)))))), shapes);
        Assert.Equal(3 * Math.PI, Volume(f, a), 1);
        Assert.True(Watertight(f, a));
        var (_, b) = New(f, J(Body(("op", "revolve"), ("axisAt", J(0.5, 0)), ("axisDir", J(0, 1)))), shapes);
        Assert.Equal(2 * Math.PI, Volume(f, b), 1);
        Assert.True(Watertight(f, b));
        var (_, c) = New(f, J(Body(("op", "revolve"), ("axis", "v"))), shapes);
        Assert.Equal(Volume(f, a), Volume(f, c), 6);
        // What is missing is said.
        var ex = Assert.Throws<CommandException>(() => New(f, J(Body(("op", "revolve"), ("axis", O(("at", J(0, 0)))))), shapes));
        Assert.Contains("direction", ex.Message);
        ex = Assert.Throws<CommandException>(() => New(f, J(Body(("op", "revolve"), ("axis", O(("dir", J(0, 1)))))), shapes));
        Assert.Contains("point", ex.Message);
        Assert.Throws<CommandException>(() => New(f, J(Body(("op", "revolve"), ("axisAt", J(0, 0)))), shapes));
        Assert.Throws<CommandException>(() => New(f, J(Body(("op", "revolve"), ("axis", O(("at", J(0, 0)), ("dir", J(0, 0)))))), shapes));
    }

    [Fact]
    public void A_body_has_steps_of_its_own_checked_as_the_parts_are()
    {
        var f = F();
        var (_, a) = New(f, J(Body(("steps", J(O(("op", "array"), ("count", 3), ("step", J(2, 0, 0))))))));
        Assert.Equal(1.5, Volume(f, a), 6);
        Assert.True(Watertight(f, a));
        // A cutter arrayed by its own step takes five holes out of the slab.
        var part = (string)f.Run("studio.createPart", O(("name", "P"), ("def", O(
            ("sketches", J(O(("id", "s1"), ("plane", "xy"), ("shapes", J(Rect("r", 0, 0, 10, 1))), ("constraints", J())),
                O(("id", "s2"), ("plane", "xy"), ("shapes", J(Rect("h", 0.5, 0.25, 1, 0.75))), ("constraints", J())))),
            ("bodies", J(O(("name", "Slab"), ("sketch", "s1"), ("depth", 1)),
                O(("name", "Holes"), ("sketch", "s2"), ("depth", 3), ("offset", J(0, 0, -1)), ("mode", "cut"), ("of", "Slab"), ("steps", J(O(("op", "array"), ("count", 5), ("step", J(2, 0, 0))))))))))))!["id"]!;
        var id = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
        Assert.Equal(10 - 5 * 0.25, Volume(f, id), 6);
        Assert.True(Watertight(f, id));
        // An unknown step, or a number that does not read, is refused when the part is defined.
        Assert.Throws<CommandException>(() => New(f, J(Body(("steps", J(O(("op", "bogus"))))))));
        Assert.Throws<CommandException>(() => New(f, J(Body(("steps", J(O(("op", "array"), ("count", "Nope * 2"), ("step", J(2, 0, 0)))))))));
    }

    [Fact]
    public void A_renamed_body_takes_its_steps_anchors_with_it()
    {
        var f = F();
        var anchor = J(O(("body", "B"), ("piece", 0), ("loop", 0), ("i", 0), ("n", 4), ("end", 0), ("w", 1)));
        var (part, _) = New(f, J(Body(("steps", J(O(("op", "move"), ("by", J(0, 0, 0)), ("on", "B"), ("anchors", O(("point", anchor)))))))));
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "B"), ("newName", "Block")));
        var step = Def(f, part)["bodies"]![0]!["steps"]![0]!;
        Assert.Equal("Block", (string)step["on"]!);
        Assert.Equal("Block", (string)step["anchors"]!["point"]![0]!["body"]!);
    }

    [Fact]
    public void A_turned_bodys_corners_are_where_it_is_turned()
    {
        var f = F();
        // Turned by 90° about z: the corner (1, 0) of the outline is at (0, 1).
        var (part, a) = New(f, J(Body(("rotate", J(0, 0, 90)))));
        f.Run("studio.addPartStep", O(("partId", a), ("feature", O(("op", "chamfer"), ("distance", 0.1), ("a", J(0, 1, 0)), ("b", J(0, 1, 1))))));
        Assert.Equal(0.5 - 0.1 * 0.1 / 2, Volume(f, a), 6);
        // Picked on the turned body's corners, not on its box.
        var anchors = Def(f, part)["features"]![0]!["anchors"]!;
        Assert.IsType<JsonArray>(anchors["a"]);
        Assert.IsType<JsonArray>(anchors["b"]);
    }

    [Fact]
    public void A_loft_goes_through_outlines_written_in_the_definition()
    {
        var f = F();
        var inner = J(J(0.25, 0.1), J(0.75, 0.1), J(0.75, 0.4), J(0.25, 0.4));
        var (part, a) = New(f, J(Body(("op", "loft"), ("profiles", J(O(("points", inner), ("offset", J(0, 0, 1))))))));
        // A prismatoid: h / 6 · (A0 + 4 Am + A1), the middle 0.75 × 0.4.
        Assert.Equal((0.5 + 4 * 0.3 + 0.15) / 6, Volume(f, a), 3);
        Assert.True(Watertight(f, a));
        // Removing another sketch reads the inline profile as no sketch of it.
        var extra = (string)f.Run("studio.addPartSketch", O(("partId", part), ("plane", "xy")))!["id"]!;
        f.Run("studio.removePartSketch", O(("partId", part), ("sketchId", extra)));
        Assert.Single(Def(f, part)["sketches"]!.AsArray());
        // Too few corners is said.
        Assert.Throws<CommandException>(() => New(f, J(Body(("op", "loft"), ("profiles", J(O(("points", J(J(0, 0), J(1, 0))), ("offset", J(0, 0, 1)))))))));
    }

    [Fact]
    public void Smooth_marks_a_body_that_asks_and_leaves_a_loft_as_it_drew()
    {
        var f = F();
        var (_, a) = New(f, J(Body(("smooth", true))));
        Assert.All(f.Session.Geometry(a)!.Parts, p => Assert.True(SmoothBodies.Is(p.Solid)));
        var (_, b) = New(f, J(Body()));
        Assert.DoesNotContain(f.Session.Geometry(b)!.Parts, p => SmoothBodies.Is(p.Solid));
        // A loft's smooth shapes its surface; it is not marked for the views by this.
        var (_, c) = New(f, J(Body(("op", "loft"), ("smooth", true), ("profiles", J(
            O(("points", J(J(0, 0), J(1, 0), J(1, 0.5), J(0, 0.5))), ("offset", J(0, 0, 1))),
            O(("points", J(J(0.25, 0.1), J(0.75, 0.1), J(0.75, 0.4), J(0.25, 0.4))), ("offset", J(0, 0, 2))))))));
        Assert.DoesNotContain(f.Session.Geometry(c)!.Parts, p => SmoothBodies.Is(p.Solid));
        Assert.True(Watertight(f, c));
    }

    [Fact]
    public void A_bodys_material_is_an_id_or_a_name_of_the_projects()
    {
        var f = F();
        var oak = (string)f.Run("material.create", O(("name", "Oak"), ("color", "#aa7744")))!["id"]!;
        var pine = (string)f.Run("material.create", O(("name", "Pine"), ("color", "#ddbb88")))!["id"]!;
        var (_, a) = New(f, J(Body(("material", oak))));
        Assert.Equal(oak, f.Session.Geometry(a)!.Parts.Single().Material);
        var (_, b) = New(f, J(Body(("material", "pine"))));
        Assert.Equal(pine, f.Session.Geometry(b)!.Parts.Single().Material);
        // The platform's lookup stays by name.
        Assert.Null(Materials.Find(f.Model, oak));
    }

    [Theory]
    [InlineData("rotate")]
    [InlineData("scale")]
    [InlineData("origin")]
    [InlineData("axis")]
    [InlineData("profile")]
    [InlineData("step")]
    public void A_parameter_used_by_the_new_fields_is_renamed_with_them_and_kept_while_used(string where)
    {
        var f = F();
        var body = where switch
        {
            "rotate" => Body(("rotate", J("H * 90", 0, 0))),
            "scale" => Body(("scale", "H * 2")),
            "origin" => Body(("rotate", J(0, 0, 90)), ("origin", J("H", 0, 0))),
            "axis" => Body(("op", "revolve"), ("axis", O(("at", J("H - 1", 0)), ("dir", J(0, "H"))))),
            "profile" => Body(("op", "loft"), ("profiles", J(O(("points", J(J(0.25, 0.1), J("H * 0.75", 0.1), J(0.75, 0.4), J(0.25, 0.4))), ("offset", J(0, 0, "H")))))),
            _ => Body(("steps", J(O(("op", "array"), ("count", "H * 3"), ("step", J("H * 2", 0, 0)))))),
        };
        var (part, id) = New(f, J(body), where == "axis" ? J(Rect("r", 1, 0, 2, 1)) : null);
        var before = Volume(f, id);
        Assert.Throws<CommandException>(() => f.Run("studio.removePartParam", O(("partId", part), ("key", "H"))));
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "H"), ("changes", O(("newKey", "Height")))));
        var text = Def(f, part)["bodies"]![0]!.ToJsonString();
        Assert.DoesNotMatch(@"\bH\b", text);
        Assert.Contains("Height", text);
        Assert.Equal(before, Volume(f, id), 6);
    }
}
