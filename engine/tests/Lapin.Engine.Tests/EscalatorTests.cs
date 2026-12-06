using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Transport;

namespace Lapin.Engine.Tests;

/// <summary>
/// Escalators and moving walkways (GitHub issue #4, docs/plan-escalators.md): every catalogue style builds closed bodies
/// between two storeys (or along its length); the floors open for its pit and over its steps and follow it; plans of both
/// storeys draw it with its arrow; EN 115-1's checks and capacity; the Escalator schedule apart from the elevators'; IFC as
/// IfcTransportElement ESCALATOR / MOVINGWALKWAY of its type, read back native.
/// </summary>
public sealed class EscalatorTests
{
    static Fixture F() => new(new ArchitectureModule(), new TransportModule());

    /// <summary>Storeys <paramref name="height"/> apart, each with a floor of 45 × 10 m (220 mm); their ids, lowest first.</summary>
    static List<string> Building(Fixture f, int storeys = 2, double height = 4.5)
    {
        for (var i = Spatial.Storeys(f.Model).Count(); i < storeys; i++) f.Run("storey.create", new JsonObject { ["elevation"] = i * height, ["height"] = height });
        var ids = Spatial.Storeys(f.Model).Select(s => s.Id).ToList();
        foreach (var id in ids)
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = id, ["points"] = new JsonArray(new JsonArray(-5, -5), new JsonArray(40, -5), new JsonArray(40, 5), new JsonArray(-5, 5)) });
        return ids;
    }

    static string Place(Fixture f, string style, JsonObject? extra = null)
    {
        var a = new JsonObject { ["storeyId"] = Spatial.Storeys(f.Model).First().Id, ["x"] = 0, ["y"] = 0, ["x2"] = 5, ["y2"] = 0, ["style"] = style };
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("transport.placeEscalator", a)!["id"]!;
    }

    static EscalatorLayout Layout(Fixture f, string id) => EscalatorLayout.Resolve(f.Model, f.Model.Get(id)!, out _)!;

    [Fact]
    public void Every_style_builds_closed_bodies_of_its_kind_and_type()
    {
        foreach (var style in EscalatorStyles.All)
        {
            var f = F();
            var storeys = Building(f);
            var id = Place(f, style.Id);
            var e = f.Model.Get(id)!;
            var walkway = (string?)style.Values["conveyor"] == "walkway";
            Assert.Equal(walkway ? "MOVINGWALKWAY" : "ESCALATOR", e.PredefinedType);
            var g = f.Session.Geometry(id)!;
            foreach (var key in new[] { "truss", "decks", "steps", "landingPlates", "balustrades", "handrails" }) Assert.Contains(g.Parts, p => p.Key == key);
            Assert.All(g.Parts, p => Assert.True(Measure.Volume(p.Solid) > 0, $"{style.Id}: {p.Name} is closed"));
            Assert.All(g.Parts, p => Assert.NotNull(p.Material));
            var l = Layout(f, id);
            var horizontal = (double)style.Values["inclination"]! == 0;
            if (horizontal)
            {
                // Its length drawn (5 m) and no rise: on its storey only.
                Assert.Equal(0, l.H);
                Assert.Equal(5, l.L, 3);
                Assert.Null(e.Str("topStoreyId"));
            }
            else
            {
                Assert.Equal(storeys[1], e.Str("topStoreyId"));
                Assert.Equal(4.5, l.H, 6);
                Assert.Equal(4.5 / Math.Tan(l.Spec.Inclination * Math.PI / 180), l.Span, 6);
                // Its ends: the landing plate, two flat steps, the curve into the incline.
                Assert.Equal(1.0 + 2 * 0.4 + 0.6, l.A, 6);
                Assert.Equal(2 * l.A + l.Span, l.L, 6);
                var (min, max) = f.Bounds(id);
                Assert.InRange(min.Z, -l.Spec.PitDepth - 0.01, -l.Spec.PitDepth + 0.01);
                Assert.True(max.Z >= 4.5 + l.Spec.HandrailHeight, $"{style.Id}: the handrails over the upper landing");
            }
            if (!walkway) Assert.True(l.Steps > 0);
            // Its type names its kind, width and inclination.
            var type = TransportModule.TypeOf(f.Model, e)!;
            Assert.Equal(e.PredefinedType, type.PredefinedType);
            Assert.StartsWith(walkway ? "Moving walkway 1000" : "Escalator", type.Name);
            Assert.Equal(type.Name, e.Name);
        }
    }

    [Fact]
    public void The_floors_open_for_its_pit_and_over_its_steps_and_follow_it()
    {
        var f = F();
        var storeys = Building(f);
        var id = Place(f, "escalator-1000");
        var l = Layout(f, id);
        var openings = TransportModule.OpeningsOf(f.Model, id).ToList();
        Assert.Equal(2, openings.Count);
        var byStorey = openings.ToDictionary(o => Spatial.StoreyOf(f.Model, f.Model.RelatingOf(o.Id, IfcClass.RelVoidsElement)!.Id)!.Id);
        // The lower floor: from its lower end to where the truss leaves the floor; the upper: from where the steps keep 2.30 m under it to the upper end.
        var lower = Slabs.Contour(byStorey[storeys[0]]);
        Assert.Equal(0, lower.Min(p => p.X), 2);
        // The truss leaves the floor's top where its underside, 1.10 m under the noses, rises to it.
        Assert.InRange(lower.Max(p => p.X), l.A + 1.1 / Math.Tan(Math.PI / 6) - 0.1, l.A + 1.1 / Math.Tan(Math.PI / 6) + 0.1);
        var upper = Slabs.Contour(byStorey[storeys[1]]);
        Assert.Equal(l.L, upper.Max(p => p.X), 2);
        var headroomAt = l.A + (4.5 - 0.22 - 2.3) / Math.Tan(Math.PI / 6);
        Assert.InRange(upper.Min(p => p.X), headroomAt - 0.1, headroomAt + 0.1);
        Assert.Equal(l.W, upper.Max(p => p.Y) - upper.Min(p => p.Y), 3);
        // Moved, they follow; a change of width widens them; deleted, they go with it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(2, 0) });
        Assert.Equal(2, Slabs.Contour(TransportModule.OpeningsOf(f.Model, id).First()).Min(p => p.X), 2);
        f.Run("transport.updateEscalator", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["stepWidth"] = 0.6 } });
        Assert.All(TransportModule.OpeningsOf(f.Model, id), o => Assert.Equal(1.2, Slabs.Contour(o).Max(p => p.Y) - Slabs.Contour(o).Min(p => p.Y), 3));
        Assert.StartsWith("Escalator 600", f.Model.Get(id)!.Name);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.Empty(f.Model.OfClass(IfcClass.OpeningElement));
        Assert.Empty(f.Model.OfClass(TransportModule.TypeClass));
    }

    [Fact]
    public void Plans_of_both_storeys_draw_it_with_its_arrow_and_sections_its_body()
    {
        var f = F();
        var storeys = Building(f);
        var id = Place(f, "escalator-800");
        var l = Layout(f, id);
        var low = l.PlanOn(storeys[0]);
        Assert.Contains(low, x => x.Kind == "overhead");
        Assert.Contains(low, x => x.Kind == "symbol");
        var high = l.PlanOn(storeys[1]);
        Assert.DoesNotContain(high, x => x.Kind == "overhead");
        // The arrow's head at the upper end climbing, at the lower end going down.
        var head = HeadX(low, l);
        f.Run("transport.updateEscalator", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["direction"] = "down" } });
        var down = Layout(f, id).PlanOn(storeys[0]);
        Assert.True(HeadX(down, l) < head);
        foreach (var s in storeys)
        {
            var plan = Views.Find(f.Model, "plan:" + s)!;
            var (d, _, problem) = Views.Generate(f.Session.Reader, plan);
            Assert.True(d != null, problem);
            Assert.Contains(d!.Lines, x => x.Element == id && x.Role == Lapin.Drawing.LineRole.Projection);
        }
        var section = f.Model.Get((string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!)!;
        var (ed, _, eproblem) = Views.Generate(f.Session.Reader, section);
        Assert.True(ed != null, eproblem);
        Assert.Contains(ed!.Lines, x => x.Element == id);
    }

    /// <summary>The x along it of the arrow's head (the polyline of three points through it).</summary>
    static double HeadX(IReadOnlyList<PlanItem> items, EscalatorLayout l)
    {
        var head = items.First(x => !x.Closed && x.Points.Count == 3 && Math.Abs(x.Points[0].Y - x.Points[2].Y) > 0.2).Points[1];
        return head.X - l.At.X;
    }

    [Fact]
    public void EN_115_checks_and_capacity()
    {
        var steep = new EscalatorSpec(new JsonObject { ["conveyor"] = "escalator", ["inclination"] = 35, ["stepWidth"] = 1.0, ["speed"] = 0.5, ["flatSteps"] = 2 });
        Assert.Empty(steep.Checks(5));
        Assert.Contains(steep.Checks(7), c => c.Contains("6 m"));
        var fast = new EscalatorSpec(new JsonObject { ["conveyor"] = "escalator", ["inclination"] = 30, ["speed"] = 0.65, ["flatSteps"] = 2 });
        Assert.Contains(fast.Checks(4), c => c.Contains("3 flat steps"));
        // EN 115-1 Table H.1: 0.60 / 0.80 / 1.00 m at 0.5 m/s: 3600, 4800, 6000 persons an hour; at 0.65 m/s 1.00 m: 7300.
        Assert.Equal(3600, new EscalatorSpec(new JsonObject { ["stepWidth"] = 0.6 }).Capacity);
        Assert.Equal(4800, new EscalatorSpec(new JsonObject { ["stepWidth"] = 0.8 }).Capacity);
        Assert.Equal(6000, new EscalatorSpec(new JsonObject { ["stepWidth"] = 1.0 }).Capacity);
        Assert.Equal(7300, new EscalatorSpec(new JsonObject { ["stepWidth"] = 1.0, ["speed"] = 0.65 }).Capacity);
        var walk = new EscalatorSpec(new JsonObject { ["conveyor"] = "walkway", ["inclination"] = 12, ["speed"] = 0.65 });
        Assert.Contains(walk.Checks(4), c => c.Contains("0.5 m/s"));
        Assert.Equal(12, new EscalatorSpec(new JsonObject { ["conveyor"] = "walkway", ["inclination"] = 20 }).Inclination);
    }

    [Fact]
    public void Properties_show_an_escalators_fields_on_escalators_and_an_elevators_on_elevators()
    {
        var f = F();
        Building(f);
        var esc = f.Model.Get(Place(f, "escalator-1000"))!;
        var lift = f.Model.Get((string)f.Run("transport.place", new JsonObject { ["storeyId"] = Spatial.Storeys(f.Model).First().Id, ["x"] = 30, ["y"] = 0 })!["id"]!)!;
        bool Shown(Entity e, string key) => TransportModule.Fields.First(x => x.Key == key).Shown(e);
        Assert.True(Shown(esc, "stepWidth"));
        Assert.False(Shown(esc, "palletWidth"));
        Assert.False(Shown(esc, "cabinWidth"));
        Assert.False(Shown(esc, "drive"));
        Assert.True(Shown(esc, "speed"));
        Assert.True(Shown(lift, "cabinWidth"));
        Assert.False(Shown(lift, "stepWidth"));
        // The elevators' commands leave escalators alone, and the elevators' schedule lists only elevators.
        Assert.Throws<CommandException>(() => f.Run("transport.update", new JsonObject { ["id"] = esc.Id, ["attrs"] = new JsonObject { ["load"] = 800 } }));
        Assert.Single(new ElevatorSchedule().Grid(f.Session.Reader).Rows.SkipLast(1));
    }

    [Fact]
    public void The_schedule_lists_each_escalator_and_walkway()
    {
        var f = F();
        Building(f);
        Place(f, "escalator-1000");
        Place(f, "walkway-1000", new JsonObject { ["y"] = 4, ["y2"] = 4, ["x2"] = 20 });
        var grid = new EscalatorSchedule().Grid(f.Session.Reader);
        Assert.Equal(3, grid.Rows.Count);
        var esc = grid.Rows.First(r => r[1] == "Escalator 1000, 30°");
        Assert.Equal("1000", esc[2]);
        Assert.Equal("30", esc[3]);
        Assert.Equal("4.50", esc[4]);
        Assert.Equal("6000", esc[7]);
        var walk = grid.Rows.First(r => r[1] == "Moving walkway 1000, horizontal");
        Assert.Equal("20.00", walk[5]);
        Assert.Equal("2", grid.Rows[^1][1]);
        var q = f.Session.Quantities(f.Model.OfClass(TransportModule.Class).First(e => e.PredefinedType == "ESCALATOR").Id);
        Assert.Contains(q, s => s.Name == "Lapin_EscalatorQuantities" && s.Quantities.Any(x => x.Name == "Rise" && Math.Abs(x.Value - 4.5) < 1e-6));
    }

    [Fact]
    public void IFC_writes_a_transport_element_escalator_of_its_type_and_reads_it_back_native()
    {
        var f = F();
        Building(f);
        var id = Place(f, "escalator-1000");
        Place(f, "walkway-1000", new JsonObject { ["y"] = 4, ["y2"] = 4, ["x2"] = 20 });
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Equal(2, ifc.Split("IFCTRANSPORTELEMENT(").Length - 1);
        Assert.Contains(".ESCALATOR.)", ifc);
        Assert.Contains(".MOVINGWALKWAY.)", ifc);
        Assert.Equal(2, ifc.Split("IFCTRANSPORTELEMENTTYPE(").Length - 1);
        Assert.Contains("'Pset_TransportElementCommon'", ifc);
        Assert.Contains("'Escalator opening'", ifc);
        var path = Path.Combine(Path.GetTempPath(), $"escalator-{Guid.NewGuid():N}.ifc");
        File.WriteAllText(path, ifc);
        try
        {
            var g = F();
            IfcImport.Run(g.Session, path, null, out _);
            var esc = g.Model.OfClass(TransportModule.Class).Single(e => e.PredefinedType == "ESCALATOR");
            Assert.NotNull(TransportModule.TypeOf(g.Model, esc));
            Assert.Equal(1.0, esc.Num("stepWidth"));
            var l = EscalatorLayout.Resolve(g.Model, esc, out var problem);
            Assert.True(l != null, problem);
            Assert.Equal(4.5, l!.H, 3);
            Assert.NotEmpty(g.Session.Geometry(esc.Id)!.Parts);
            Assert.Single(g.Model.OfClass(TransportModule.Class), e => e.PredefinedType == "MOVINGWALKWAY");
        }
        finally { File.Delete(path); }
    }
}
