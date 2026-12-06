using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Opening closures per edge (forum topic 393, decision 1282, docs/plan-opening-wraps.md stage 2): a door's or window's left jamb,
/// right jamb, head and sill each with a closure of its own (left and right in its own frame), the corners shared without gaps or
/// overlaps, the sill's bottom lined only when the sill edge has a closure, and a layer laid under the exterior sill or the window
/// board (<c>under</c>).
/// </summary>
public sealed class OpeningClosureEdgeTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-closure-edges").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const double Render = 0.01, Eps = 0.15, Brick = 0.3, Plaster = 0.015;

    /// <summary>ETICS on brick with no lintels, so the wall's body and the reveal's pieces are all that share the opening's edges.</summary>
    static string Etics(Fixture f)
    {
        var type = f.Type("ETICS", ("Render", Render, false), ("EPS", Eps, false), ("Brick", Brick, true), ("Plaster", Plaster, false));
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = new JsonObject { ["mode"] = "none", ["bearing"] = 0, ["height"] = 0.25 } });
        return type;
    }

    static string WindowType(Fixture f, string name, JoineryDetails? details) =>
        (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = (JoinerySpec.DefaultWindow(name) with { Details = details }).ToJson() })!["id"]!;

    static string Window(Fixture f, string wall, string type, double along = 3) =>
        (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = along, ["typeId"] = type })!["id"]!;

    static void Edge(Fixture f, string id, string edge, string? closure) =>
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(id), ["edge"] = edge, ["closureId"] = closure });

    static List<GeometryPart> Reveals(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Where(p => p.Key?.StartsWith("reveal", StringComparison.Ordinal) == true).ToList();
    static double Volume(IEnumerable<GeometryPart> parts) => parts.Sum(p => Measure.Volume(p.Solid));
    static double Material(Fixture f, string wall, string window) => Volume(f.Session.Geometry(wall)!.Parts) + Volume(Reveals(f, window));

    /// <summary>
    /// The same wall and window twice, one with no reveal at all: every closure of returns only puts the wall's own material back in
    /// another place, so the wall and the reveal's pieces hold as much as the wall alone. A gap or an overlap at a corner breaks it.
    /// </summary>
    static (double Bare, double Closed, Fixture F, string Window, string Wall) Pair(Action<Fixture, string> close, JoineryDetails? details = null, string from = "centre")
    {
        var f = new Fixture();
        var type = Etics(f);
        var bareWall = f.Wall(0, 0, 6, 0, type);
        var wall = f.Wall(0, 5, 6, 5, type);
        var bare = Window(f, bareWall, WindowType(f, "Bare", (details ?? new JoineryDetails()) with { Reveal = new JoineryReveal("none") }));
        var window = Window(f, wall, WindowType(f, "Lined", details ?? new JoineryDetails()));
        foreach (var w in new[] { bare, window }) f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(w), ["from"] = from, ["distance"] = 0 });
        close(f, window);
        return (Material(f, bareWall, bare), Material(f, wall, window), f, window, wall);
    }

    [Fact]
    public void Each_edge_takes_its_own_closure_and_the_corners_close_with_no_gap_or_overlap()
    {
        var (bare, closed, f, window, _) = Pair((f, w) =>
        {
            Edge(f, w, "left", "lapin:etics-return");
            Edge(f, w, "right", "lapin:wall-finish");
            Edge(f, w, "head", "lapin:etics-return");
        });
        Assert.Empty(f.Session.Geometry(window)!.Diagnostics ?? []);
        Assert.Equal(bare, closed, 6);
        // The EPS returns at the left jamb and the head only: its piece stays left of the window's middle (x = 3) and over its head.
        var eps = Reveals(f, window).Single(p => p.Key == "reveal:outside:2");
        var spec = Openings.SpecOf(f.Model, window)!;
        // Left: 30 mm of EPS behind the render's 10 mm; over the head it runs on to the right jamb's cut line (the render's 10 mm).
        Assert.Equal(3 - spec.Width / 2 - 0.04, Measure.Bounds(eps.Solid)!.Value.Min.X, 6);
        Assert.Equal(3 + spec.Width / 2 + Render, Measure.Bounds(eps.Solid)!.Value.Max.X, 6);
        // No EPS lines the right jamb below the head: none of its vertices there.
        Assert.DoesNotContain(eps.Solid.Vertices, v => v.X > 3 + spec.Width / 2 - 0.05 && v.Z < spec.SillHeight + spec.Height - 0.1);
        // The right jamb keeps the wall finish: the render alone lines it.
        Assert.Contains(Reveals(f, window).Single(p => p.Key == "reveal:outside").Solid.Vertices, v => v.X > 3 + spec.Width / 2);
    }

    [Fact]
    public void The_sill_is_open_until_it_has_a_closure_then_its_bottom_is_lined_and_the_corners_still_close()
    {
        var (bare, closed, f, window, _) = Pair((f, w) => Edge(f, w, "sill", "lapin:wall-finish"));
        Assert.Equal(bare, closed, 6);
        var spec = Openings.SpecOf(f.Model, window)!;
        // The render and the plaster now line the parapet's top: below the window's bottom by their returns.
        Assert.Equal(spec.SillHeight - Render, Reveals(f, window).Single(p => p.Key == "reveal:outside").Solid.Vertices.Min(v => v.Z), 6);
        Assert.Equal(spec.SillHeight - Plaster, Reveals(f, window).Single(p => p.Key == "reveal:inside").Solid.Vertices.Min(v => v.Z), 6);
        // Without it, open at the bottom as before.
        Edge(f, window, "sill", null);
        Assert.Equal(spec.SillHeight, Reveals(f, window).Single(p => p.Key == "reveal:outside").Solid.Vertices.Min(v => v.Z), 6);
        // A door's sill edge is its threshold's: no closure there.
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = f.Model.OfClass(IfcClass.Wall).First().Id, ["along"] = 5 })!["id"]!;
        Edge(f, door, "sill", "lapin:wall-finish");
        Assert.True(Reveals(f, door).All(p => p.Solid.Vertices.Min(v => v.Z) >= -1e-9));
    }

    [Fact]
    public void A_layer_is_laid_under_the_exterior_sill_and_the_wall_gives_way_for_it()
    {
        var details = new JoineryDetails(SillOutside: new JoinerySill(true, 0.04, 0.02, 0.02, 0));
        var f = new Fixture();
        var type = Etics(f);
        var wall = f.Wall(0, 0, 6, 0, type);
        var window = Window(f, wall, WindowType(f, "With a sill", details));
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = "core", ["distance"] = 0 });
        var before = Volume(f.Session.Geometry(wall)!.Parts);
        var id = (string)f.Run("architecture.saveClosure", new JsonObject
        {
            ["name"] = "XPS under the sill",
            ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 2, ["rule"] = "under", ["thickness"] = 0.03 }),
        })!["id"]!;
        Edge(f, window, "sill", id);
        Assert.Empty(f.Session.Geometry(window)!.Diagnostics ?? []);
        var spec = Openings.SpecOf(f.Model, window)!;
        var under = f.Session.Geometry(window)!.Parts.Single(p => p.Key == "reveal:under:outside");
        Assert.Equal("EPS", f.Model.Get(under.Material!)!.Name);
        // Under the flat sill, from the frame's face (the core's) to the wall's face, 30 mm deep, the window's width.
        Assert.Equal(spec.Width * (Render + Eps) * 0.03, Measure.Volume(under.Solid), 6);
        Assert.Equal(spec.SillHeight - 0.02, under.Solid.Vertices.Max(v => v.Z), 6);
        // The wall gives up at least that much (out past its face).
        Assert.True(before - Volume(f.Session.Geometry(wall)!.Parts) >= spec.Width * (Render + Eps) * 0.03 - 1e-6);
        // With no sill on that side, it says so.
        var plain = Window(f, wall, WindowType(f, "No sill", null), 1);
        Edge(f, plain, "sill", id);
        Assert.Contains(f.Session.Geometry(plain)!.Diagnostics ?? [], p => p.Contains("there is none", StringComparison.Ordinal));
    }

    [Fact]
    public void Edges_are_set_and_cleared_one_step_each_follow_the_closure_and_go_to_IFC()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var type = WindowType(f, "W", null);
        var a = Window(f, wall, type, 1.5);
        var b = Window(f, wall, type, 4.5);
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(a, b), ["edge"] = "left", ["closureId"] = "lapin:etics-return" });
        Assert.NotNull(f.Model.Get(b)!.Attrs[OpeningClosures.EdgesKey]);
        f.Session.Undo();
        Assert.Null(f.Model.Get(a)!.Attrs[OpeningClosures.EdgesKey]);
        Assert.Null(f.Model.Get(b)!.Attrs[OpeningClosures.EdgesKey]);
        f.Session.Redo();
        Assert.Throws<CommandException>(() => f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(a), ["edge"] = "middle", ["closureId"] = "lapin:wall-finish" }));
        // A wall type has no edges of its own.
        Assert.Throws<CommandException>(() => f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(f.Model.OfClass(IfcClass.WallType).Single().Id), ["edge"] = "left", ["closureId"] = "lapin:wall-finish" }));
        Edge(f, a, "left", null);
        Assert.Null(f.Model.Get(a)!.Attrs[OpeningClosures.EdgesKey]);
        var ifc = Path.Combine(_dir, "edges.ifc");
        IfcExport.Write(f.Session, ifc, null);
        Assert.Contains("'closureEdges'", File.ReadAllText(ifc));
        var back = new Fixture();
        IfcImport.Run(back.Session, ifc, null, out _);
        Assert.Contains(back.Model.OfClass(IfcClass.Window), w => w.Attrs[OpeningClosures.EdgesKey] is JsonObject e && e["left"] != null);
    }

    /// <summary>
    /// The dialog's preview (decision 1283): the draft built on a window in a piece of the chosen wall type, by the element's own
    /// code, answered as a plan and a vertical section; a draft that cannot be read says why.
    /// </summary>
    [Fact]
    public void The_dialogs_preview_is_the_engines_plan_and_section_of_a_window_built_with_the_draft()
    {
        var f = new Fixture();
        var type = Etics(f);
        var draft = OpeningClosures.BuiltIn.Single(b => b.Id == "lapin:etics-overlap").Closure.ToJson();
        var p = (JsonObject)f.Session.Query("architecture.closurePreview", new JsonObject { ["closure"] = draft, ["wallTypeId"] = type, ["from"] = "core" })!;
        Assert.Null(p["problem"]);
        var w = Json.Number(p["width"])!.Value;
        // In plan, the EPS lining reaches 20 mm past the left jamb (x = −W/2), over the frame, as a placed window's does.
        var eps = ((JsonArray)p["plan"]!).OfType<JsonObject>().Single(x => (string?)x["key"] == "reveal:outside:2");
        var xs = ((JsonArray)eps["loops"]!).OfType<JsonArray>().SelectMany(l => l.OfType<JsonArray>()).Select(q => Json.Number(q[0])!.Value).ToList();
        Assert.Contains(xs, x => Math.Abs(x - (-w / 2 + 0.02)) < 1e-6);
        // The wall's layers are cut too, each with its material, in the plan and in the section.
        Assert.Contains(((JsonArray)p["plan"]!).OfType<JsonObject>(), x => (string?)x["element"] == "wall");
        Assert.Contains(((JsonArray)p["section"]!).OfType<JsonObject>(), x => (string?)x["key"] == "reveal:outside");
        // The interior board and the exterior sill are in the section; the draft's sill rules line nothing under them here.
        Assert.Contains(((JsonArray)p["section"]!).OfType<JsonObject>(), x => (string?)x["key"] == "sill:outside");
        var bad = (JsonObject)f.Session.Query("architecture.closurePreview", new JsonObject { ["closure"] = new JsonObject { ["exterior"] = new JsonArray(new JsonObject { ["layer"] = 1, ["rule"] = "return", ["thickness"] = "= min(" }) } })!;
        Assert.NotNull(bad["problem"]);
    }

    static string Saved(Fixture f, JsonObject closure) => (string)f.Run("architecture.saveClosure", closure)!["id"]!;

    /// <summary>
    /// Stage 3 of the plan (decision 1284): what lies under a sill in plan. The wall's layers are not drawn inside the opening, under
    /// an exterior sill or not, with a closure that takes the insulation over the frame or not: nothing of the wall to mask there.
    /// </summary>
    [Fact]
    public void No_wall_line_is_drawn_inside_the_opening_under_a_sill()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall, WindowType(f, "With sills", new JoineryDetails(SillInside: new JoinerySill(), SillOutside: new JoinerySill(true, 0.04, 0.02, 0.02, 5))));
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = "core", ["distance"] = 0 });
        var w = Openings.SpecOf(f.Model, window)!.Width;
        foreach (var closure in new string?[] { null, "lapin:etics-overlap" })
        {
            f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(window), ["closureId"] = closure });
            var inside = f.Session.Geometry(wall)!.Plan!.Where(p => p.Kind == "cut").SelectMany(p => p.Points).Where(q => q.X > 3 - w / 2 + 1e-6 && q.X < 3 + w / 2 - 1e-6);
            Assert.Empty(inside);
        }
    }

    [Fact]
    public void An_installation_joint_grows_the_hole_round_the_frame_and_is_measured_along_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall, WindowType(f, "W", null));
        const double g = 0.015;
        var id = Saved(f, new JsonObject { ["name"] = "Foam joint", ["gap"] = new JsonObject { ["width"] = g } });
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(window), ["closureId"] = id });
        var spec = Openings.SpecOf(f.Model, window)!;
        var (w, h) = (spec.Width, spec.Height);
        var joint = f.Session.Geometry(window)!.Parts.Single(p => p.Key == "reveal:joint");
        Assert.Equal("Installation joint", joint.Name);
        // A ring g wide round the frame (a window's sill too), as deep as the frame.
        Assert.Equal(spec.Frame.Depth * ((w + 2 * g) * (h + 2 * g) - w * h), Measure.Volume(joint.Solid), 6);
        var q = f.Session.Quantities(window).Single(s => s.Name == "Lapin_Details").Quantities.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(2 * h + 2 * w, q["InstallationJointLength"], 9);
        // The brick, where the frame sits, gives way by the joint; the frame keeps its size.
        var xs = f.Session.Geometry(wall)!.Parts.Where(p => p.Name == "Brick").SelectMany(p => p.Solid.Vertices).Where(v => Math.Abs(v.Z - (spec.SillHeight + h + g)) < 1e-6 && Math.Abs(v.X - 3) < 1).Select(v => v.X).ToList();
        Assert.Equal(w + 2 * g, xs.Where(x => x > 3).Max() - xs.Where(x => x < 3).Min(), 6);
        Assert.Throws<CommandException>(() => Saved(f, new JsonObject { ["name"] = "x", ["gap"] = new JsonObject { ["width"] = 0.5 } }));
    }

    [Fact]
    public void A_masonry_rebate_stands_in_front_of_the_frame_and_asks_for_the_frame_behind_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var window = Window(f, wall, WindowType(f, "W", null));
        var id = Saved(f, new JsonObject { ["name"] = "Rebated", ["rebate"] = new JsonObject { ["depth"] = 0.06, ["width"] = 0.03 } });
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(window), ["closureId"] = id });
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = "core", ["distance"] = 0.06 });
        var spec = Openings.SpecOf(f.Model, window)!;
        Assert.Empty(f.Session.Geometry(window)!.Diagnostics ?? []);
        var rebate = f.Session.Geometry(window)!.Parts.Single(p => p.Key == "reveal:rebate");
        Assert.Equal("Brick", f.Model.Get(rebate.Material!)!.Name);
        Assert.Equal(0.06 * (2 * 0.03 * spec.Height + (spec.Width - 0.06) * 0.03), Measure.Volume(rebate.Solid), 6);
        // The frame on the core's face: no room for the rebate, and it says so.
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = "core", ["distance"] = 0 });
        Assert.DoesNotContain(f.Session.Geometry(window)!.Parts, p => p.Key == "reveal:rebate");
        Assert.Contains(f.Session.Geometry(window)!.Diagnostics ?? [], p => p.Contains("rebate", StringComparison.Ordinal));
    }

    /// <summary>Decision 1285: a closure's pieces measured by material in the window's details, and their sum; a window without one measures as before.</summary>
    [Fact]
    public void A_closures_pieces_are_measured_by_material()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, Etics(f));
        var type = WindowType(f, "W", null);
        var plain = Window(f, wall, type, 1.5);
        var window = Window(f, wall, type, 4.5);
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(window), ["from"] = "core", ["distance"] = 0 });
        f.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(window), ["closureId"] = "lapin:etics-overlap" });
        Dictionary<string, double> Q(string id) => f.Session.Quantities(id).Single(s => s.Name == "Lapin_Details").Quantities.ToDictionary(x => x.Name, x => x.Value);
        var q = Q(window);
        var parts = Reveals(f, window);
        double Of(string material) => parts.Where(p => p.Material != null && f.Model.Get(p.Material)!.Name == material).Sum(p => Measure.Volume(p.Solid));
        Assert.Equal(Of("EPS"), q["RevealVolume EPS"], 9);
        Assert.Equal(Of("Render"), q["RevealVolume Render"], 9);
        Assert.Equal(Of("Plaster"), q["RevealVolume Plaster"], 9);
        Assert.Equal(Volume(parts), q["RevealVolume"], 9);
        Assert.DoesNotContain(Q(plain).Keys, k => k.StartsWith("RevealVolume", StringComparison.Ordinal));
    }
}
