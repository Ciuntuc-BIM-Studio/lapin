using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's own end cut (<see cref="Joins.OwnEnd"/>, the attributes startAngle and endAngle): a free end turned from square,
/// the cut through the end's point on the axis, each layer taking its share; a join at that end takes it over. Recognition
/// sets it where the file cuts an end so and no join of Lapin's does (docs/spec-ifc.md, Îmbinările).
/// </summary>
public class WallEndCutTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-wall-end-cut").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static (Fixture F, string Wall) Alone(double startAngle)
    {
        var f = new Fixture();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        var wall = f.Wall(0, 0, 5, 0, type);
        if (startAngle != 0) f.Run("element.update", new JsonObject { ["id"] = wall, ["attrs"] = new JsonObject { [Joins.StartAngle] = startAngle } });
        return (f, wall);
    }

    [Fact]
    public void A_free_end_cut_at_45_turns_its_faces_and_keeps_the_volume()
    {
        var (f, wall) = Alone(45);
        var (square, sq) = Alone(0);
        // Through the axis: the left face (+Y) 150 mm on past the start, the right face 150 mm short of it; the same volume.
        var box = f.Bounds(wall);
        Assert.Equal(-0.15, box.Min.X, 6);
        Assert.Equal(Volume(square, sq), Volume(f, wall), 6);
        var cut = f.Session.Geometry(wall)!.Plan!.Where(p => p.Kind == "cut").SelectMany(p => p.Points).ToList();
        Assert.Contains(cut, p => (p - new Vec2(-0.15, 0.15)).Length < 1e-6);
        Assert.Contains(cut, p => (p - new Vec2(0.15, -0.15)).Length < 1e-6);
        // The rooms' outline follows it.
        var fp = RoomBounds.JoinedFootprint(f.Model.Get(wall)!, f.Model, f.Session.Catalog.Get<IPathElements>()!)!;
        Assert.Contains(fp, p => (p - new Vec2(-0.15, 0.15)).Length < 1e-6);
        // Too steep is held at the most an end may turn.
        Assert.ThrowsAny<Exception>(() => f.Run("element.update", new JsonObject { ["id"] = wall, ["attrs"] = new JsonObject { [Joins.EndAngle] = 89 } }));
    }

    [Fact]
    public void A_join_at_that_end_takes_it_over()
    {
        // The same T at the start, with and without the angle: the join decides, the angle waits for the end to be free.
        Fixture Tee(double angle)
        {
            var (f, wall) = Alone(angle);
            f.Wall(0, -2, 0, 2, f.Model.OfClass(IfcClass.WallType).First().Id);
            Assert.NotEmpty(Joins.Of(f.Model, wall));
            return f;
        }
        var (a, b) = (Tee(30), Tee(0));
        var wa = a.Model.OfClass(IfcClass.Wall).First(w => Walls.Start(w).Y == 0 && Walls.End(w).Y == 0);
        var wb = b.Model.OfClass(IfcClass.Wall).First(w => Walls.Start(w).Y == 0 && Walls.End(w).Y == 0);
        Assert.Equal(30, wa.Num(Joins.StartAngle), 6);
        Assert.Equal(Volume(b, wb.Id), Volume(a, wa.Id), 6);
        Assert.Equal(b.Bounds(wb.Id).Min.X, a.Bounds(wa.Id).Min.X, 6);
    }

    [Fact]
    public void A_lintel_by_an_angled_end_stays_inside_the_wall()
    {
        // A door 0.15 m from the start's nearer face: its lintel bears on the masonry up to that face, never past the cut.
        var (f, wall) = Alone(45);
        var (square, sq) = Alone(0);
        foreach (var (g, w) in new[] { (f, wall), (square, sq) })
            g.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["along"] = 0.65 });
        var lintel = f.Session.Geometry(wall)!.Parts.Single(p => p.Key?.StartsWith("lintel:", StringComparison.Ordinal) == true);
        Assert.InRange(Measure.Bounds(lintel.Solid)!.Value.Min.X, 0.15 - 1e-6, 1);
        Assert.Equal(Volume(square, sq), Volume(f, wall), 6);
    }

    [Fact]
    public void The_cut_goes_to_IFC_and_comes_back()
    {
        var (a, wall) = Alone(-30);
        var path = Path.Combine(_dir, "angled.ifc");
        IfcExport.Write(a.Session, path);
        var b = new Fixture(new ArchitectureModule());
        IfcImport.Run(b.Session, path, null, out _);
        var twin = b.Model.Get(wall)!;
        Assert.Equal(-30, twin.Num(Joins.StartAngle), 6);
        Assert.Equal(Volume(a, wall), Volume(b, wall), 6);
        Assert.Equal(a.Bounds(wall).Min.X, b.Bounds(wall).Min.X, 6);
    }

    // In-app report #307 (decision 3340): a bevelled end set by the user, architecture.setWallEndAngle.

    static void Angle(Fixture f, string wall, string end, double? angle) =>
        f.Run("architecture.setWallEndAngle", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = end, ["angle"] = angle });

    static List<Vec2> Cut(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").SelectMany(p => p.Points).ToList();
    static double PlanArea(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").Sum(p => Math.Abs(Polygon2.SignedArea(p.Points)));

    [Fact]
    public void A_200_mm_wall_bevelled_at_45_at_its_end_has_faces_of_4100_and_3900_mm()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 4, 0, f.Type("Block 20", ("Block", 0.2, true)), height: 3);
        Angle(f, wall, "end", 45);
        Assert.Equal(45, f.Model.Get(wall)!.Num(Joins.EndAngle), 9);
        Assert.Null(f.Model.Get(wall)!.Attrs[Joins.StartAngle]);
        // Through the axis's end: the left face (+Y) 100 mm on past it, the right face 100 mm short; the start square.
        var cut = Cut(f, wall);
        foreach (var q in new Vec2[] { new(0, 0.1), new(0, -0.1), new(4.1, 0.1), new(3.9, -0.1) })
            Assert.Contains(cut, p => (p - q).Length < 1e-6);
        var (left, right) = (cut.Where(p => Math.Abs(p.Y - 0.1) < 1e-6).ToList(), cut.Where(p => Math.Abs(p.Y + 0.1) < 1e-6).ToList());
        Assert.Equal(4.1, left.Max(p => p.X) - left.Min(p => p.X), 6);
        Assert.Equal(3.9, right.Max(p => p.X) - right.Min(p => p.X), 6);
        // The end face: 0.2 / cos 45° = 282.8 mm; the volume and the quantities as the square wall's (4 × 0.2 × 3).
        Assert.Equal(0.2 / Math.Cos(Math.PI / 4), (new Vec2(4.1, 0.1) - new Vec2(3.9, -0.1)).Length, 9);
        Assert.Equal(2.4, Volume(f, wall), 6);
        Assert.Equal(2.4, f.Session.Quantities(wall).First(q => q.Name == "Qto_WallBaseQuantities").Quantities.Single(x => x.Name == "NetVolume").Value, 6);
        var box = f.Bounds(wall);
        Assert.Equal(4.1, box.Max.X, 6);
        // Negative turns it the other way; 0 is square again, the attribute gone; one undo step each.
        Angle(f, wall, "end", -45);
        Assert.Contains(Cut(f, wall), p => (p - new Vec2(4.1, -0.1)).Length < 1e-6);
        Angle(f, wall, "end", 0);
        Assert.Null(f.Model.Get(wall)!.Attrs[Joins.EndAngle]);
        Assert.Equal(4, f.Bounds(wall).Max.X, 6);
        f.Session.Undo();
        Assert.Equal(-45, f.Model.Get(wall)!.Num(Joins.EndAngle), 9);
        // Past 80° from square, or on a curved wall, refused.
        Assert.ThrowsAny<Exception>(() => Angle(f, wall, "end", 81));
        var arc = f.Wall(0, 5, 4, 5, f.Model.OfClass(IfcClass.WallType).First().Id, height: 3);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = arc, ["arc"] = 0.5 });
        Assert.ThrowsAny<Exception>(() => Angle(f, arc, "both", 30));
    }

    [Fact]
    public void Every_layer_of_a_bevelled_end_ends_on_the_one_cut_line()
    {
        // Render 10, EPS 100, brick 250 (core), plaster 15: 375 mm; the end at 30°, every layer's corners on x − 6 = y·tan 30°.
        var f = new Fixture();
        f.EveryLayerInPlans();
        var type = f.Type("ETICS", ("Render", 0.01, false), ("EPS", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var wall = f.Wall(0, 0, 6, 0, type, height: 3);
        var square = Volume(f, wall);
        Angle(f, wall, "end", 30);
        var t = Math.Tan(Math.PI / 6);
        var pieces = f.Session.Geometry(wall)!.Plan!.Where(p => p.Kind == "cut").ToList();
        Assert.Equal(4, pieces.Count);
        foreach (var piece in pieces)
        {
            var far = piece.Points.Where(p => p.X > 3).ToList();
            Assert.NotEmpty(far);
            Assert.All(far, p => Assert.Equal(6 + p.Y * t, p.X, 6));
        }
        // The layers lie from 235 mm right of the axis to 140 mm left (the type's usage): the face 140 mm left is 6080.8 mm long,
        // the one 235 mm right 5864.3 mm; the cut through the axis takes (0.235² − 0.14²) / 2 · tan 30° · 3 m = 30.85 dm³ off.
        var (yMin, yMax) = (pieces.Min(p => p.Points.Min(q => q.Y)), pieces.Max(p => p.Points.Max(q => q.Y)));
        Assert.Equal(-0.235, yMin, 6);
        Assert.Equal(0.14, yMax, 6);
        Assert.Equal(6.080829, pieces.SelectMany(p => p.Points).Max(q => q.X), 6);
        Assert.Equal(5.864323, pieces.SelectMany(p => p.Points).Where(q => Math.Abs(q.Y - yMin) < 1e-9).Max(q => q.X), 6);
        Assert.Equal(square + (yMax * yMax - yMin * yMin) / 2 * t * 3, Volume(f, wall), 6);
        // Each layer measured as built: its length along its own middle, 6 + y·tan 30°.
        foreach (var piece in pieces)
        {
            var (y0, y1) = (piece.Points.Min(p => p.Y), piece.Points.Max(p => p.Y));
            Assert.Equal((y1 - y0) * (6 + (y0 + y1) / 2 * t), Math.Abs(Polygon2.SignedArea(piece.Points)), 6);
        }
    }

    [Fact]
    public void A_bevelled_end_takes_a_chamfer_a_join_and_a_mirror()
    {
        var f = new Fixture();
        var type = f.Type("Block 20", ("Block", 0.2, true));
        var wall = f.Wall(0, 0, 4, 0, type, height: 3);
        Angle(f, wall, "end", 45);
        // A chamfer of 50 mm at both corners of the bevelled end: two triangles of 50 × 50 / 2 = 1250 mm² off the plan.
        f.Run("architecture.setWallEndShape", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = "end", ["shape"] = new JsonObject { ["shape"] = "chamfer", ["size"] = 0.05 } });
        Assert.Empty(f.Session.Geometry(wall)!.Diagnostics ?? []);
        Assert.Equal(0.8 - 2 * 0.00125, PlanArea(f, wall), 6);
        f.Run("architecture.setWallEndShape", new JsonObject { ["ids"] = new JsonArray(wall), ["end"] = "end", ["shape"] = null });
        // Mirrored about x = 10: the end still bevelled, the other way, its left face now short of the end.
        var copy = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "mirror", ["a"] = new JsonArray(10, 0), ["b"] = new JsonArray(10, 1), ["copy"] = true })!["ids"]!.AsArray()[0]!.GetValue<string>();
        Assert.Equal(-45, f.Model.Get(copy)!.Num(Joins.EndAngle), 9);
        foreach (var q in new Vec2[] { new(15.9, 0.1), new(16.1, -0.1) })
            Assert.Contains(Cut(f, copy), p => (p - q).Length < 1e-6);
        // A wall joined at that end: the join's, the angle kept for when it is free again.
        f.Wall(4, -2, 4, 2, type, height: 3);
        Assert.Equal(45, f.Model.Get(wall)!.Num(Joins.EndAngle), 9);
        Assert.DoesNotContain(Cut(f, wall), p => (p - new Vec2(4.1, 0.1)).Length < 1e-6);
    }
}
