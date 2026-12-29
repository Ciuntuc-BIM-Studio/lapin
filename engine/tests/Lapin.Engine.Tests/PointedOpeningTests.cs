using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A bare wall opening with a pointed head (the Sagrada Família stress test's finding 14, decision 4369): two arcs meeting at the
/// apex, as a pointed window's head already is (<see cref="JoineryShapes"/>), cut by the one rule for curves, drawn in elevations,
/// kept when a window of that head is taken out of its opening, and written to IFC as the opening's body.
/// </summary>
public sealed class PointedOpeningTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    [Fact]
    public void A_pointed_head_meets_at_its_apex_and_is_drawn_so_in_an_elevation()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 6, 0);
        // A lancet 1.0 wide, 2.4 high, rising 1.5 m, 0.3 up (the wall is 3 m high).
        var id = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 3, ["sill"] = 0.3, ["width"] = 1.0, ["height"] = 2.4, ["shape"] = "pointed", ["rise"] = 1.5 })!["id"]!;
        Assert.Equal("pointed", f.Model.Get(id)!.Str("shape"));
        Assert.Equal(1.5, f.Model.Get(id)!.Num("rise"), 9);

        // The outline: its apex at the middle, the top; each half an arc of the chord rule's pieces, the two meeting at an angle.
        var spec = JoinerySpec.DefaultWindow("Opening") with { Width = 1.0, Height = 2.4, Shape = new JoineryShape("pointed", 1.5) };
        var head = JoineryShapes.Head(spec, 0);
        var apex = head.Single(p => Math.Abs(p.X) < 1e-12);
        Assert.Equal(2.4, apex.Y, 9);
        var i = head.IndexOf(apex);
        var (right, left) = (head[i - 1] - apex, head[i + 1] - apex);
        Assert.True(right.Y < -1e-4 && left.Y < -1e-4, "the two arcs fall away from the apex: a point, not a crown");
        Assert.True(i >= JoineryShapes.MinPieces / 2, $"{i} pieces a side");

        // An elevation looking at the wall: the wall's lines reach the apex, 2.7 m up, and none crosses the hole's middle below it.
        var e = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        var drawn = Views.Render(new Q(f), Views.Find(f.Model, e)!, print: true);
        var lines = drawn.Pens.SelectMany(p => p.Segments).ToList();
        // The wall's top line, 3 m up, spans the wall: its middle is the opening's (3 m along).
        var xs = lines.Where(l => Math.Abs(l.A.Y - 3) < 1e-6 && Math.Abs(l.B.Y - 3) < 1e-6).SelectMany(l => new[] { l.A.X, l.B.X }).ToList();
        var mid = (xs.Min() + xs.Max()) / 2;
        Assert.Contains(lines, l => new[] { l.A, l.B }.Any(p => Math.Abs(p.X - mid) < 1e-3 && Math.Abs(p.Y - 2.7) < 1e-3));
        Assert.DoesNotContain(lines, l => Math.Abs(l.A.Y - l.B.Y) < 1e-6 && l.A.Y is > 0.4 and < 2.6 && Math.Min(l.A.X, l.B.X) < mid - 0.01 && Math.Max(l.A.X, l.B.X) > mid + 0.01);

        // In IFC: the opening with its body (no door, no window); the wall's volume less the pointed outline's.
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "pointed.ifc", new IfcExportOptions("IFC4", "group", null));
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Equal(1, ifc.Split("IFCOPENINGELEMENT(").Length - 1);
        Assert.Equal(1, ifc.Split("IFCRELVOIDSELEMENT(").Length - 1);
    }

    [Fact]
    public void A_pointed_window_taken_out_of_its_opening_leaves_a_pointed_opening()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 6, 0);
        var id = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 3, ["sill"] = 0.8, ["width"] = 1.0, ["height"] = 2.0, ["shape"] = "pointed" })!["id"]!;
        var before = Volume(f, wall);
        var window = (string)f.Run("architecture.openingToFill", new JsonObject { ["id"] = id, ["kind"] = "window", ["fit"] = true })!["id"]!;
        var back = (string)f.Run("architecture.fillToOpening", new JsonObject { ["id"] = window })!["ids"]![0]!;
        Assert.Equal("pointed", f.Model.Get(back)!.Str("shape"));
        Assert.Equal(before, Volume(f, wall), 4);
    }
}
