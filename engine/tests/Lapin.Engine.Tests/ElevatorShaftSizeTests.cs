using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Transport;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shaft a car takes with no size of its own, after makers' published shafts (in-app report #389 follow-up, decisions
/// 4900–4902; indicative): KONE MonoSpace 500's planning guide (UK) and TK Elevator's evolution 300 and EOX tables give a
/// 630 kg car of 1100 × 1400 with a two-panel side door a shaft of 1600 × 1800, a centre door 1740 × 1700, a through car
/// 2010 deep; Lapin derived 1600 × 2100. A typed shaft keeps its size; older projects' floor openings follow as they open.
/// </summary>
public sealed class ElevatorShaftSizeTests
{
    /// <summary>The catalogue's cars and the clear shaft (mm) each takes, with what a maker's table gives beside it in the comment.</summary>
    public static TheoryData<string, int, int> Catalogue => new()
    {
        { "residential-small", 1400, 1400 },   // 900 × 1000, side 700
        { "passenger-standard", 1500, 1650 },  // 1000 × 1250, side 800 — TK EOX 450 kg: 1485 × 1530–1655
        { "passenger-medium", 1600, 1800 },    // 1100 × 1400, side 800 — KONE MS500 1570 × 1800, TK evolution 300 1600 × 1800
        { "passenger-large", 1950, 1700 },     // 1350 × 1400, centre 900 — KONE 1940 × 1700, TK evolution 300 2015 × 1740
        { "heavy-duty", 2350, 1700 },          // 1600 × 1400, centre 1100 — KONE 2340 × 1700
        { "accessible", 1600, 1800 },          // 1100 × 1400, side 900 — KONE 1600 × 1800, TK evolution 300 1600 × 1800
        { "hospital", 1720, 3080 },            // 1200 × 2300 through, side 3 panels 1100 — TK evolution 300 single 1745 × 2700
        { "goods", 2500, 3100 },               // 1500 × 2700, side 1500 — TK evolution 300 (door 1300) 2225 × 3100
        { "hydraulic", 1600, 1800 },           // 1100 × 1400, side 800: as a traction car (indicative; no hydraulic maker's shaft table could be read in full, 28.12.2026)
        { "mrl", 1600, 2500 },                 // 1100 × 2100, side 900 — KONE 1600 × 2500, TK evolution 300 1600 × 2500
        { "panoramic", 1750, 1700 },           // 1100 × 1400, centre 800 — KONE 1740 × 1700
        { "home", 1200, 1320 },                // 800 × 950, side 700 — across as makers: Aritco HomeLift Access car + 400, Cibes A4000/A5000 opening + 400 (decision 4914); deeper than their swing-door + 120–163, as Lapin draws a sliding door and a car door
    };

    [Theory]
    [MemberData(nameof(Catalogue))]
    public void A_catalogue_car_takes_the_shaft_makers_give_it(string style, int width, int depth)
    {
        var s = new ElevatorSpec((JsonObject)ElevatorStyles.Find(style)!.Values.DeepClone());
        Assert.Equal(width, (int)Math.Round(s.DerivedShaftWidth * 1000));
        Assert.Equal(depth, (int)Math.Round(s.DerivedShaftDepth * 1000));
    }

    [Fact]
    public void A_through_car_takes_its_door_zone_at_both_ends_as_makers_do()
    {
        // KONE MonoSpace 500: a through car of 1100 × 1400 with side doors 2010 deep; TK EOX about 1990.
        var s = new ElevatorSpec(new JsonObject { ["drive"] = "mrl", ["cabinWidth"] = 1.1, ["cabinDepth"] = 1.4, ["entrances"] = "through", ["doorOpening"] = "side", ["doorPanels"] = 2 });
        Assert.Equal(1980, (int)Math.Round(s.DerivedShaftDepth * 1000));
        // With centre doors: KONE 1810.
        var c = new ElevatorSpec(new JsonObject { ["drive"] = "mrl", ["cabinWidth"] = 1.1, ["cabinDepth"] = 1.4, ["entrances"] = "through", ["doorOpening"] = "centre", ["doorPanels"] = 2 });
        Assert.Equal(1780, (int)Math.Round(c.DerivedShaftDepth * 1000));
    }

    static Fixture F() => new(new ArchitectureModule(), new TransportModule());

    static void Building(Fixture f)
    {
        for (var i = Spatial.Storeys(f.Model).Count(); i < 3; i++) f.Run("storey.create", new JsonObject { ["height"] = 3.0 });
        foreach (var id in Spatial.Storeys(f.Model).Select(s => s.Id).ToList())
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = id, ["points"] = new JsonArray(new JsonArray(-5, -4), new JsonArray(5, -4), new JsonArray(5, 4), new JsonArray(-5, 4)) });
    }

    static string Place(Fixture f, string style, JsonObject? attrs = null)
    {
        var a = new JsonObject { ["storeyId"] = Spatial.Storeys(f.Model).First().Id, ["x"] = 0, ["y"] = 0, ["style"] = style };
        if (attrs != null) a["attrs"] = attrs;
        return (string)f.Run("transport.place", a)!["id"]!;
    }

    [Fact]
    public void An_older_project_takes_the_new_shaft_in_its_floors_and_a_typed_shaft_keeps_its_own()
    {
        var f = F();
        Building(f);
        var derived = Place(f, "passenger-medium");
        var typed = Place(f, "passenger-medium", new JsonObject { ["shaftWidth"] = 1.6, ["shaftDepth"] = 2.1 });
        var l = ElevatorLayout.Resolve(f.Model, f.Model.Get(derived)!, out _)!;
        Assert.Equal(1.6, l.Wi, 6);
        Assert.Equal(1.8, l.Di, 6);
        // What an older build wrote for both: the openings of a 1600 × 2100 shaft (its walls 200 thick).
        var old = Slabs.ContourJson(l.Rect(-1.0, -1.25, 1.0, 1.25));
        var entities = f.Model.Entities.Select(e =>
        {
            if (e.Str(TransportModule.OpeningKey) is null) return e;
            var attrs = e.CloneAttrs();
            attrs["contour"] = old.DeepClone();
            return e.With(attrs: attrs);
        }).ToList();
        var (up, _) = new ElevatorOpeningsUpgrade().Upgrade(entities, [.. f.Model.Relations]);
        double Area(string lift) => up.Where(e => e.Str(TransportModule.OpeningKey) == lift)
            .Select(o => Math.Abs(Polygon2.SignedArea([.. o.Attrs["contour"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!))])))
            .Distinct().Single();
        // The derived shaft's openings shrink to 2000 × 2200; the typed one keeps 2000 × 2500.
        Assert.Equal(2.0 * 2.2, Area(derived), 6);
        Assert.Equal(2.0 * 2.5, Area(typed), 6);
        Assert.Equal(2.1, ElevatorLayout.Resolve(f.Model, f.Model.Get(typed)!, out _)!.Di, 6);
    }
}
