using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Opening closures (forum topic 393, decisions 1220 and 1281, docs/plan-opening-wraps.md stage 1): each wall layer's own rule
/// at a door's or window's jambs and head, by its place from the face: a return of its own thickness that lines what is inside
/// it, an overlap over the frame, returns nesting from the face inwards. Without a closure nothing changes (decision 127's finish);
/// Lapin's "Wall finish" closure builds the same; a wall type gives its windows' default, a window its own.
/// </summary>
public sealed class OpeningClosureTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-closures").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Render = 0.01, Eps = 0.15, Brick = 0.3, Plaster = 0.015;

    /// <summary>ETICS on brick, exterior (render) on the wall's right face.</summary>
    static string Etics(Fixture f) => f.Type("ETICS", ("Render", Render, false), ("EPS", Eps, false), ("Brick", Brick, true), ("Plaster", Plaster, false));

    static string Window(Fixture f, string wall, double along = 3)
    {
        var id = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = along })!["id"]!;
        return id;
    }

    static void FrameAt(Fixture f, string window, string from) =>
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = from, ["distance"] = 0 });

    static void Assign(Fixture f, string id, string? closure) =>
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(id), ["closureId"] = closure });

    static List<GeometryPart> Reveals(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Where(p => p.Key?.StartsWith("reveal", StringComparison.Ordinal) == true).ToList();
    static GeometryPart? Part(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.FirstOrDefault(p => p.Key == key);
    static double Volume(GeometryPart p) => Measure.Volume(p.Solid);
    static double Layer(Fixture f, string wall, string name) => f.Session.Geometry(wall)!.Parts.Where(p => p.Name == name).Sum(Volume);
    static string Name(Fixture f, GeometryPart p) => f.Model.Get(p.Material!)!.Name;

    /// <summary>The widest gap a wall part leaves at the window's middle height (x = 3 its middle).</summary>
    static double Hole(Fixture f, string wall, string name, double z)
    {
        var xs = f.Session.Geometry(wall)!.Parts.Where(p => p.Name == name).SelectMany(p => p.Solid.Vertices).Where(v => Math.Abs(v.Z - z) < 1e-6 && Math.Abs(v.X - 3) < 1).Select(v => v.X).ToList();
        return xs.Where(x => x > 3).Max() - xs.Where(x => x < 3).Min();
    }

    /// <summary>A piece's volume round an opening W × H: two jambs and the head, u0…u1 into it, depth deep.</summary>
    static double Around(double w, double h, double u0, double u1, double depth) => depth * (2 * (u1 - u0) * (h - u0) + (w - 2 * u1) * (u1 - u0));

    [Fact]
    public void Lapins_wall_finish_closure_builds_what_a_window_without_one_builds()
    {
        var f = new Fixture();
        var a = f.Wall(0, 0, 6, 0, Etics(f));
        var b = f.Wall(0, 5, 6, 5, f.Model.OfClass(IfcClass.WallType).Single().Id);
        var plain = Window(f, a);
        var closed = Window(f, b);
        Assign(f, closed, "lapin:wall-finish");
        Assert.Empty(f.Session.Geometry(closed)!.Diagnostics ?? []);
        foreach (var key in new[] { "reveal:outside", "reveal:inside" })
        {
            var (p, q) = (Part(f, plain, key)!, Part(f, closed, key)!);
            Assert.Equal(p.Material, q.Material);
            Assert.Equal(Volume(p), Volume(q), 9);
            var (pb, qb) = (Measure.Bounds(p.Solid)!.Value, Measure.Bounds(q.Solid)!.Value);
            Assert.Equal(pb.Max.X - pb.Min.X, qb.Max.X - qb.Min.X, 9);
            Assert.Equal(pb.Max.Y - pb.Min.Y, qb.Max.Y - qb.Min.Y, 9);
            Assert.Equal(pb.Max.Z - pb.Min.Z, qb.Max.Z - qb.Min.Z, 9);
        }
        Assert.Equal(Reveals(f, plain).Count, Reveals(f, closed).Count);
        foreach (var layer in new[] { "Render", "EPS", "Brick", "Plaster" }) Assert.Equal(Layer(f, a, layer), Layer(f, b, layer), 9);
    }

    [Fact]
    public void ETICS_insulation_over_the_frame_with_the_render_wrapping_its_end()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall);
        FrameAt(f, window, "core");
        Assign(f, window, "lapin:etics-overlap");
        Assert.Empty(f.Session.Geometry(window)!.Diagnostics ?? []);
        var spec = Openings.SpecOf(f.Model, window)!;
        var (w, h) = (spec.Width, spec.Height);
        // The render first (layer 1), the EPS second; each in its layer's material.
        var render = Part(f, window, "reveal:outside")!;
        var eps = Part(f, window, "reveal:outside:2")!;
        Assert.Equal("Render", Name(f, render));
        Assert.Equal("EPS", Name(f, eps));
        // The EPS goes 30 mm over the frame, less the render's 10 mm that wraps its end: from 10 mm back to 20 mm in.
        Assert.Equal(Around(w, h, -Render, 0.03 - Render, Eps), Volume(eps), 9);
        // The render over the EPS's end (to 30 mm in), and its own band on to the same line.
        Assert.Equal(Around(w, h, 0.02, 0.03, Eps) + Around(w, h, 0, 0.03, Render), Volume(render), 9);
        // The wall's EPS gives way by the render's 10 mm; the render itself stays at the opening's edge.
        var z = spec.SillHeight;
        Assert.Equal(w + 2 * Render, Hole(f, wall, "EPS", z), 6);
        // (at the head: the exterior sill under the window cuts the wall a little wider at the bottom)
        Assert.Equal(w, Hole(f, wall, "Render", z + h), 6);
        // The interior: today's plaster return.
        Assert.Equal("Plaster", Name(f, Part(f, window, "reveal:inside")!));
    }

    [Fact]
    public void A_thin_insulation_return_lines_the_masonry_reveal_and_the_render_lines_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall);
        FrameAt(f, window, "centre");
        Assign(f, window, "lapin:etics-return");
        var spec = Openings.SpecOf(f.Model, window)!;
        var (w, h) = (spec.Width, spec.Height);
        // The wall's faces at ±0.2375; the frame's exterior face at its half depth from the middle.
        var total = Render + Eps + Brick + Plaster;
        var frameFace = spec.Frame.Depth / 2;
        var brickInFront = total / 2 - Render - Eps - frameFace;
        Assert.True(brickInFront > 0);
        var eps = Part(f, window, "reveal:outside:2")!;
        // The EPS return, 30 mm, behind the render's 10 mm: over its own band and the brick in front of the frame.
        Assert.Equal(Around(w, h, -0.04, -Render, Eps + brickInFront), Volume(eps), 9);
        Assert.Equal(Around(w, h, -Render, 0, Render + Eps + brickInFront), Volume(Part(f, window, "reveal:outside")!), 9);
        var z = spec.SillHeight;
        Assert.Equal(w + 2 * 0.04, Hole(f, wall, "EPS", z), 6);
        Assert.Equal(w + 2 * Render, Hole(f, wall, "Render", z), 6);
        Assert.Equal(w + 2 * 0.04, Hole(f, wall, "Brick", z), 6);
    }

    [Fact]
    public void An_overlap_behind_the_frames_face_stays_flush_and_says_why()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall);
        FrameAt(f, window, "exterior");
        var id = (string)f.Run("architecture.saveClosure", new JsonObject
        {
            ["name"] = "EPS over the frame",
            ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 2, ["rule"] = "overlap", ["distance"] = 0.03 }, new JsonObject { ["layer"] = 9, ["rule"] = "return", ["thickness"] = 0.01 }),
        })!["id"]!;
        Assign(f, window, id);
        var problems = f.Session.Geometry(window)!.Diagnostics ?? [];
        Assert.Contains(problems, p => p.Contains("behind the frame", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("layer 9", StringComparison.Ordinal));
        Assert.Null(Part(f, window, "reveal:outside"));
    }

    [Fact]
    public void A_wall_types_closure_is_its_windows_default_a_windows_own_wins_and_a_type_without_reveal_keeps_its_say()
    {
        var f = new Fixture();
        var type = Etics(f);
        var wall = f.Wall(0, 0, 6, 0, type);
        var a = Window(f, wall, 1.5);
        var b = Window(f, wall, 4.5);
        FrameAt(f, a, "core");
        FrameAt(f, b, "core");
        Assign(f, type, "lapin:etics-overlap");
        Assert.Equal("EPS", Name(f, Part(f, a, "reveal:outside:2")!));
        Assert.Equal("EPS", Name(f, Part(f, b, "reveal:outside:2")!));
        // The window's own: plaster inside only, the outside fair-faced.
        Assign(f, b, "lapin:fair-faced");
        Assert.Null(Part(f, b, "reveal:outside"));
        Assert.NotNull(Part(f, b, "reveal:inside"));
        Assert.NotNull(Part(f, a, "reveal:outside:2"));
        // A joinery type with no reveal (an import's) keeps it: the wall type's closure does not reach it, its own would.
        var none = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = (JoinerySpec.DefaultWindow("No reveal") with { Details = new JoineryDetails(new JoineryReveal("none")) }).ToJson() })!["id"]!;
        var c = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3, ["typeId"] = none })!["id"]!;
        Assert.Empty(Reveals(f, c));
        Assign(f, c, "lapin:wall-finish");
        Assert.NotEmpty(Reveals(f, c));
        // Null gives the window back to its wall type's.
        Assign(f, b, null);
        Assert.NotNull(Part(f, b, "reveal:outside:2"));
    }

    [Fact]
    public void A_closure_is_saved_changed_and_deleted_in_one_step_each_and_what_uses_it_follows()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var a = Window(f, wall, 1.5);
        var b = Window(f, wall, 4.5);
        var id = (string)f.Run("architecture.saveClosure", new JsonObject
        {
            ["name"] = "Mine",
            ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = "= layer.thickness" }),
            ["interior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = 0.01 }),
        })!["id"]!;
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(a, b), ["closureId"] = id });
        Assert.Equal(id, f.Model.Get(a)!.Str(OpeningClosures.IdKey));
        f.Session.Undo();
        Assert.Null(f.Model.Get(a)!.Str(OpeningClosures.IdKey));
        Assert.Null(f.Model.Get(b)!.Str(OpeningClosures.IdKey));
        f.Session.Redo();
        var before = Volume(Part(f, a, "reveal:inside")!);
        f.Run("architecture.saveClosure", new JsonObject
        {
            ["id"] = id, ["name"] = "Mine",
            ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = "= layer.thickness" }),
            ["interior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = 0.015 }),
        });
        Assert.True(Volume(Part(f, a, "reveal:inside")!) > before * 1.4);
        Assert.Equal(0.015, Json.Number(((JsonArray)f.Model.Get(b)!.Attrs[OpeningClosures.Key]!["interior"]!)[0]!["thickness"])!.Value, 9);
        // Deleted: the windows keep their copy.
        f.Run("architecture.deleteClosure", new JsonObject { ["id"] = id });
        Assert.Null(f.Model.Get(a)!.Str(OpeningClosures.IdKey));
        Assert.NotNull(Part(f, a, "reveal:inside"));
        // Refused: a built-in one changed, a bad rule, a bad value, a broken formula.
        Assert.Throws<CommandException>(() => f.Run("architecture.saveClosure", new JsonObject { ["id"] = "lapin:wall-finish", ["name"] = "x" }));
        Assert.Throws<CommandException>(() => f.Run("architecture.saveClosure", new JsonObject { ["name"] = "x", ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "wrap" }) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.saveClosure", new JsonObject { ["name"] = "x", ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = -1 }) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.saveClosure", new JsonObject { ["name"] = "x", ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = "= min(" }) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(a), ["closureId"] = "nothing" }));
    }

    [Fact]
    public void IFC_carries_the_closure_in_the_intent_and_the_pieces_as_parts()
    {
        var g = new Fixture();
        var wall = g.Wall(0, 0, 6, 0, Etics(g));
        var window = Window(g, wall);
        FrameAt(g, window, "core");
        Assign(g, window, "lapin:etics-overlap");
        var ifc = Path.Combine(_dir, "closure.ifc");
        IfcExport.Write(g.Session, ifc, null);
        var text = File.ReadAllText(ifc);
        Assert.Contains("'closure'", text);
        Assert.Contains("'closureId'", text);
        var b = new Fixture();
        IfcImport.Run(b.Session, ifc, null, out _);
        var back = b.Model.OfClass(IfcClass.Window).Single();
        Assert.Equal("lapin:etics-overlap", back.Str(OpeningClosures.IdKey));
        Assert.Equal(Volume(Part(g, window, "reveal:outside:2")!), Volume(Part(b, back.Id, "reveal:outside:2")!), 6);
    }
}
