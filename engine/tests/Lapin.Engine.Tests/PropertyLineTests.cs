using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The property line and its setback lines (forum topic 384, decision 1168): a distance for each edge of the parcel by its
/// role or its own, the lines worked out from the parcel each time (never stored), drawn in every plan of every storey and in
/// the site plans, each shown or hidden and styled by its own category of Visibility / Graphics.
/// </summary>
public sealed class PropertyLineTests
{
    static Fixture Project()
    {
        var f = new Fixture(new ArchitectureModule(), new CivilModule(), new Lapin.Drafting.DraftingModule());
        f.Session.New();
        return f;
    }

    static string Storey(Fixture f, string name) => Spatial.Storeys(f.Model).Single(s => s.Name == name).Id;

    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);

    /// <summary>A terrain on the ground floor with a 30 × 20 parcel, its edges front (y = 0), side, rear (y = 20), side.</summary>
    static string Parcel(Fixture f, bool clockwise = false)
    {
        var t = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = Storey(f, "Ground floor"), ["x1"] = -10, ["y1"] = -10, ["x2"] = 50, ["y2"] = 40, ["elevation"] = 0 })!["id"]!;
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = t, ["points"] = clockwise ? Pts((0, 0), (0, 20), (30, 20), (30, 0)) : Pts((0, 0), (30, 0), (30, 20), (0, 20)) });
        return t;
    }

    static JsonObject Roles(double front, double side, double rear) => new() { ["front"] = front, ["side"] = side, ["rear"] = rear };

    static JsonArray Edges(params string?[] roles) => new([.. roles.Select(r => (JsonNode?)(r == null ? null : new JsonObject { ["role"] = r }))]);

    static List<PropertyLines.Line> Lines(Fixture f, string t) => PropertyLines.Lines(f.Model.Get(t)!);

    static void Near(Vec2 want, Vec2 got) => Assert.True((want - got).Length < 1e-6, $"{want} ≠ {got}");

    [Fact]
    public void Each_edge_is_set_back_by_its_roles_distance_or_its_own_and_the_lines_meet_at_mitres()
    {
        var f = Project();
        var t = Parcel(f);
        var r = (JsonObject)f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(5, 3, 6), ["edges"] = Edges("front", "side", "rear", "side") })!;
        var lines = Lines(f, t);
        Assert.Equal([0, 1, 2, 3], lines.Select(l => l.Edge));
        Near(new(3, 5), lines[0].Points[0]); Near(new(27, 5), lines[0].Points[^1]);
        Near(new(27, 5), lines[1].Points[0]); Near(new(27, 14), lines[1].Points[^1]);
        Near(new(27, 14), lines[2].Points[0]); Near(new(3, 14), lines[2].Points[^1]);
        Near(new(3, 14), lines[3].Points[0]); Near(new(3, 5), lines[3].Points[^1]);
        Assert.Equal("Front setback 5.00 m", lines[0].Text);
        Assert.Equal(216, (double)r["area"]!, 6);
        // One undo step.
        f.Session.Undo();
        Assert.Empty(Lines(f, t));
        f.Session.Redo();
        // An edge's own distance over its role's: none on the left, so the front and the rear run on to the parcel's edge.
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 3, ["distance"] = 0 });
        lines = Lines(f, t);
        Assert.Equal([0, 1, 2], lines.Select(l => l.Edge));
        Near(new(0, 5), lines[0].Points[0]);
        Near(new(0, 14), lines[2].Points[^1]);
        // A label of its own.
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 0, ["label"] = "Ön bahçe mesafesi" });
        Assert.Equal("Ön bahçe mesafesi 5.00 m", Lines(f, t)[0].Text);
        // Its own distance cleared: its role's again.
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 3, ["distance"] = null });
        Assert.Equal(4, Lines(f, t).Count);
    }

    [Fact]
    public void A_clockwise_parcel_gives_the_same_lines_in_its_own_order()
    {
        // Drawn clockwise, the parcel is kept counter-clockwise: its edges then run right, top, left, bottom.
        var f = Project();
        var t = Parcel(f, clockwise: true);
        Near(new(30, 0), ArcOutline.CornersOf(f.Model.Get(t)!, "parcel")[0]);
        // A parcel kept clockwise (one a GIS file brought as it was): its edges left (side), rear, right (side), front.
        var attrs = new JsonObject
        {
            ["parcel"] = Pts((0, 0), (0, 20), (30, 20), (30, 0)),
            [PropertyLines.Key] = new JsonObject { ["roles"] = Roles(5, 3, 6), ["edges"] = Edges("side", "rear", "side", "front") },
        };
        var lines = PropertyLines.Lines(new Entity("t", IfcClass.GeographicElement, "T", attrs, Terrains.Predefined));
        Assert.Equal(4, lines.Count);
        Near(new(3, 5), lines[0].Points[0]); Near(new(3, 14), lines[0].Points[^1]);
        Near(new(3, 14), lines[1].Points[0]); Near(new(27, 14), lines[1].Points[^1]);
        Near(new(27, 5), lines[3].Points[0]); Near(new(3, 5), lines[3].Points[^1]);
    }

    [Fact]
    public void The_lines_follow_the_parcel_and_keep_their_ids()
    {
        var f = Project();
        var t = Parcel(f);
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(5, 3, 6), ["edges"] = Edges("front", "side", "rear", "side") });
        var before = (JsonObject)f.Session.Query("civil.setbacks", new JsonObject { ["id"] = t })!;
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = t, ["points"] = Pts((0, 0), (40, 0), (40, 20), (0, 20)) });
        var after = (JsonObject)f.Session.Query("civil.setbacks", new JsonObject { ["id"] = t })!;
        Assert.Equal(before["lines"]!.AsArray().Select(l => (string?)l!["id"]), after["lines"]!.AsArray().Select(l => (string?)l!["id"]));
        Assert.Equal($"{t}:setback:0", (string?)after["lines"]![0]!["id"]);
        Near(new(37, 5), Lines(f, t)[0].Points[^1]);
        // Nothing of the lines is stored: only the roles and the edges.
        Assert.Null(f.Model.Get(t)!.Attrs[PropertyLines.Key]!["lines"]);
    }

    [Fact]
    public void An_arc_edge_is_set_back_along_a_concentric_arc()
    {
        var f = Project();
        var t = Parcel(f);
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = t, ["points"] = Pts((0, 0), (30, 0), (30, 20), (0, 20)), ["arcs"] = new JsonArray(0, 0, -3, 0) });
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 2, ["distance"] = 4 });
        var line = Assert.Single(Lines(f, t));
        var e = f.Model.Get(t)!;
        var arc = ArcOutline.Edge(ArcOutline.CornersOf(e, "parcel"), ArcOutline.RisesOf(e, "parcel", Terrains.ParcelArcs), 2);
        Assert.True(arc.IsArc);
        Assert.True(line.Points.Count > 3);
        // Its points along the arc (its ends meet the sides where they cross them).
        foreach (var p in line.Points.Skip(1).SkipLast(1)) Assert.Equal(4, arc.Distance(p), 1);
        // Inside the parcel (its ends on the sides' lines).
        Assert.All(line.Points.Skip(1).SkipLast(1), p => Assert.True(Polygon2.Contains(ArcOutline.BuiltOf(e, "parcel", Terrains.ParcelArcs), p)));
    }

    static List<ViewMark> Marks(Fixture f, Entity view) => Views.Render(f.Session.Reader, view).Marks;
    static Entity FloorPlan(Fixture f, string storey) => Views.Find(f.Model, "plan:" + Storey(f, storey))!;
    static bool Shows(Fixture f, Entity view, string owner) => Marks(f, view).Any(m => m.Owner == owner && m.Lines.Count > 0);

    [Fact]
    public void They_draw_in_every_plan_of_every_storey_and_the_site_plan_each_by_its_own_category()
    {
        var f = Project();
        var t = Parcel(f);
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(5, 3, 6), ["edges"] = Edges("front", "side", "rear", "side") });
        var site = f.Model.OfClass(Views.Class).Single(v => SitePlans.Of(v) == SitePlans.Situation);
        foreach (var view in new[] { FloorPlan(f, "Ground floor"), FloorPlan(f, "First floor"), FloorPlan(f, "Foundations"), site })
        {
            Assert.True(Shows(f, view, $"{t}:parcel"), view.Name);
            Assert.True(Shows(f, view, $"{t}:setback:0"), view.Name);
        }
        // The distance along the line.
        var ground = FloorPlan(f, "Ground floor");
        var front = Marks(f, ground).Single(m => m.Owner == $"{t}:setback:0");
        Assert.Contains(front.Texts, x => x.Text.Text == "Front setback 5.00 m" && Math.Abs(x.Text.Angle) < 1e-9);
        Assert.Contains(front.Snaps, p => (p - new Vec2(3, 5)).Length < 1e-6);
        // Labels off.
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["labels"] = false });
        Assert.Empty(Marks(f, ground).Single(m => m.Owner == $"{t}:setback:0").Texts);

        // A view hides its setback lines alone; the other views keep them, and the property line stays.
        var first = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = Storey(f, "First floor") })!["id"]!;
        f.Run("view.graphics", new JsonObject { ["id"] = first, ["category"] = PropertyLines.SetbackCategory, ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.False(Shows(f, f.Model.Get(first)!, $"{t}:setback:0"));
        Assert.True(Shows(f, f.Model.Get(first)!, $"{t}:parcel"));
        Assert.True(Shows(f, FloorPlan(f, "First floor"), $"{t}:setback:0"));
        // The property lines hidden apart.
        f.Run("view.graphics", new JsonObject { ["id"] = first, ["category"] = PropertyLines.PropertyCategory, ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.False(Shows(f, f.Model.Get(first)!, $"{t}:parcel"));
        // Topography hidden leaves them: they are categories of their own.
        var other = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = Storey(f, "Ground floor") })!["id"]!;
        f.Run("view.graphics", new JsonObject { ["id"] = other, ["category"] = "topography", ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.True(Shows(f, f.Model.Get(other)!, $"{t}:parcel"));
        Assert.True(Shows(f, f.Model.Get(other)!, $"{t}:setback:1"));

        // By the view style: its graphics set hides them in every view that takes it.
        var set = (string)f.Run("view.saveGraphicsSet", new JsonObject { ["id"] = first, ["name"] = "No site lines" })!["id"]!;
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["graphicsSet"] = set });
        var fresh = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = Storey(f, "Ground floor") })!["id"]!;
        Assert.False(Shows(f, f.Model.Get(fresh)!, $"{t}:setback:0"));
        Assert.False(Shows(f, f.Model.Get(fresh)!, $"{t}:parcel"));
    }

    [Fact]
    public void Their_lines_take_the_object_styles_and_the_views_colour()
    {
        var f = Project();
        var t = Parcel(f);
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(5, 3, 6), ["edges"] = Edges("front", null, null, null) });
        var ground = FloorPlan(f, "Ground floor");
        var line = Marks(f, ground).Single(m => m.Owner == $"{t}:setback:0").Lines[0];
        Assert.Equal(PropertyLines.SetbackColor, line.Color);
        Assert.NotNull(line.Dash);
        f.Run("view.objectStyle", new JsonObject { ["category"] = PropertyLines.SetbackCategory, ["role"] = "projection", ["spec"] = new JsonObject { ["pen"] = 7, ["color"] = "#0000ff", ["pattern"] = "center" } });
        line = Marks(f, ground).Single(m => m.Owner == $"{t}:setback:0").Lines[0];
        Assert.Equal("#0000ff", line.Color);
        Assert.Equal(Lapin.Drawing.Dashes.Of("center"), line.Dash);
        Assert.Equal(0.7, line.Width, 6);
        // A view's halftone over it.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = Storey(f, "Ground floor") })!["id"]!;
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = PropertyLines.PropertyCategory, ["value"] = new JsonObject { ["halftone"] = true } });
        Assert.All(Marks(f, f.Model.Get(plan)!).Single(m => m.Owner == $"{t}:parcel").Lines, l => Assert.Equal(Links.Halftone, l.Color));
    }

    [Fact]
    public void Setbacks_are_checked()
    {
        var f = Project();
        var t = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = Storey(f, "Ground floor"), ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 10, ["elevation"] = 0 })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(5, 3, 6) }));
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = t, ["points"] = Pts((0, 0), (10, 0), (10, 10), (0, 10)) });
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = new JsonObject { ["street"] = 5 } }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 0, ["distance"] = -1 }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 4, ["distance"] = 1 }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edges"] = Edges("front", "side", "rear", "side", "side") }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["edge"] = 0, ["role"] = "street" }));
        // Setbacks that pass each other leave no line where an edge turns back, and no area.
        var r = (JsonObject)f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["roles"] = Roles(6, 1, 6), ["edges"] = Edges("front", "side", "rear", "side") })!;
        Assert.Null(r["area"]);
        // Cleared.
        f.Run("civil.setSetbacks", new JsonObject { ["terrainId"] = t, ["clear"] = true });
        Assert.Null(f.Model.Get(t)!.Attrs[PropertyLines.Key]);
    }
}
