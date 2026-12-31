using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Transport;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #389 (decisions 4843–4846): the car stands at the landing doors for every drive (its door's panels one sill gap
/// from the landing door's, neither in a wall), and the shaft's clear width and depth may be set apart from the car (a brand's
/// own sizes); none set, the shaft is the car's with its drive's clearances as before; a shaft the car does not fit refuses, one
/// under the drive's clearances warns; an older project's floor openings follow its shafts as it opens.
/// </summary>
public sealed class ElevatorShaftTests
{
    static Fixture F() => new(new ArchitectureModule(), new TransportModule());

    static List<string> Building(Fixture f, int storeys = 3)
    {
        for (var i = Spatial.Storeys(f.Model).Count(); i < storeys; i++) f.Run("storey.create", new JsonObject { ["height"] = 3.0 });
        var ids = Spatial.Storeys(f.Model).Select(s => s.Id).ToList();
        foreach (var id in ids)
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = id, ["points"] = new JsonArray(new JsonArray(-5, -4), new JsonArray(5, -4), new JsonArray(5, 4), new JsonArray(-5, 4)) });
        return ids;
    }

    static string Place(Fixture f, string style, JsonObject? attrs = null)
    {
        var a = new JsonObject { ["storeyId"] = Spatial.Storeys(f.Model).First().Id, ["x"] = 0, ["y"] = 0, ["style"] = style };
        if (attrs != null) a["attrs"] = attrs.DeepClone();
        return (string)f.Run("transport.place", a)!["id"]!;
    }

    static ElevatorLayout Layout(Fixture f, string id) => ElevatorLayout.Resolve(f.Model, f.Model.Get(id)!, out _)!;

    static (double Y0, double Y1) Ys(ElementGeometry g, string key)
    {
        var v = g.Parts.First(p => p.Key == key).Solid.Vertices;
        return (v.Min(p => p.Y), v.Max(p => p.Y));
    }

    [Fact]
    public void The_car_doors_stand_at_the_landing_doors_for_every_drive()
    {
        foreach (var style in ElevatorStyles.All.Where(x => (string?)x.Values["drive"] != "vacuum"))
        {
            var f = F();
            Building(f, style.Id == "home" ? 2 : 3);
            var id = Place(f, style.Id);
            var l = Layout(f, id);
            var g = f.Session.Geometry(id)!;
            // Placed at the origin unturned: its front (the doors) at −y.
            var y0 = -l.Di / 2;
            var landing = Ys(g, "landingDoors");
            var car = Ys(g, "carDoors");
            // The landing door's panels in the shaft, the car door's in front of the car, one sill gap apart (EN 81-20: 35 mm at most).
            Assert.True(landing.Y0 >= y0 - 1e-9, $"{style.Id}: the landing door inside the shaft");
            if (!l.Spec.Through)
            {
                Assert.InRange(car.Y0 - (y0 + ElevatorLayout.LandingInset + l.PackDepth), ElevatorLayout.SillGap - 1e-6, 0.035 + 1e-6);
                Assert.True(car.Y1 <= l.Cy0 - ElevatorLayout.CarWall + 1e-9, $"{style.Id}: the car door clear of the car's wall ({car.Y1} > {l.Cy0 - ElevatorLayout.CarWall})");
            }
            else
            {
                // A through car's doors at either end: the front ones as above, the back ones as far from the back landing.
                var front = g.Parts.First(p => p.Key == "carDoors").Solid.Vertices.Where(p => p.Y < 0).Min(p => p.Y);
                Assert.InRange(front - (y0 + ElevatorLayout.LandingInset + l.PackDepth), ElevatorLayout.SillGap - 1e-6, 0.035 + 1e-6);
                Assert.InRange(l.Di / 2 - ElevatorLayout.LandingInset - l.PackDepth - car.Y1, ElevatorLayout.SillGap - 1e-6, 0.035 + 1e-6);
            }
            // The car's clear front stands the door zone from the shaft's front, every drive alike.
            Assert.Equal(y0 + l.Spec.DoorZone, l.Cy0, 6);
            Assert.Empty(l.ShaftChecks());
        }
    }

    [Fact]
    public void Without_sizes_of_its_own_the_shaft_is_the_car_with_its_drives_clearances()
    {
        // A 630 kg traction car of 1100 × 1400 in a shaft of 1600 × 1800, as makers give it (decisions 4900–4902; 1600 × 2100 before).
        var f = F();
        Building(f);
        var id = Place(f, "passenger-medium");
        var l = Layout(f, id);
        Assert.Equal(1.6, l.Wi, 6);
        Assert.Equal(1.8, l.Di, 6);
        Assert.Null(f.Model.Get(id)!.Attrs["shaftWidth"]);
        Assert.Null(f.Model.Get(id)!.Attrs["shaftDepth"]);
        // Every single-entrance style: the door zone, the car, the back's (or the counterweight's) clearance.
        foreach (var style in ElevatorStyles.All.Where(x => (string?)x.Values["drive"] != "vacuum" && (string?)x.Values["entrances"] != "through"))
        {
            var s = new ElevatorSpec((JsonObject)style.Values.DeepClone());
            var (side, zone, back, _) = s.Clearances;
            Assert.Equal(s.CabinDepth + s.DoorZone + (s.Counterweight == "back" ? zone : back), s.DerivedShaftDepth, 2);
            Assert.Equal(Math.Max(s.CabinWidth + (s.Counterweight == "back" ? 2 * side : side + zone), s.DoorWallNeed), s.DerivedShaftWidth, 2);
        }
        // A wider car widens the shaft that has no size of its own.
        f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["cabinWidth"] = 1.3 } });
        Assert.Equal(1.8, Layout(f, id).Wi, 6);
    }

    [Fact]
    public void The_shaft_takes_its_own_width_and_depth_and_the_car_stays_at_its_doors()
    {
        var f = F();
        Building(f);
        var id = Place(f, "passenger-medium");
        // A maker's shaft: 1650 × 1750 for the 1100 × 1400 car.
        f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftWidth"] = 1.65, ["shaftDepth"] = 1.75 } });
        var l = Layout(f, id);
        Assert.Equal(1.65, l.Wi, 6);
        Assert.Equal(1.75, l.Di, 6);
        Assert.Equal(1.1, l.Spec.CabinWidth, 6);
        Assert.Equal(1.4, l.Spec.CabinDepth, 6);
        Assert.Equal(-l.Di / 2 + l.Spec.DoorZone, l.Cy0, 6);
        Assert.True(l.Cy1 + ElevatorLayout.CarWall <= l.Di / 2 + 1e-9);
        // Its floors' openings follow the shaft.
        var opening = TransportModule.OpeningsOf(f.Model, id).First();
        Assert.Equal(l.OuterW * l.OuterD, Math.Abs(Polygon2.SignedArea(Slabs.HoleContour(f.Model, opening))), 4);
        Assert.Equal((1.65 + 0.4) * (1.75 + 0.4), l.OuterW * l.OuterD, 6);
        // The car changed, the shaft keeps its own size; the preview says what the car needs.
        f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["cabinWidth"] = 1.0 } });
        Assert.Equal(1.65, Layout(f, id).Wi, 6);
        var p = f.Session.Query("transport.preview", new JsonObject { ["id"] = id })!;
        Assert.Equal(1.5, (double)p["suggested"]!["shaftWidth"]!, 6);
        Assert.Equal(1.8, (double)p["suggested"]!["shaftDepth"]!, 6);
        // The depth under what the drive asks behind the car (1800): a warning, not a refusal.
        Assert.Contains(p["checks"]!.AsArray(), c => ((string?)c)!.Contains("deep"));
        // Cleared, it is the car's again.
        f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftWidth"] = null, ["shaftDepth"] = null } });
        Assert.Equal(1.5, Layout(f, id).Wi, 6);
        Assert.Equal(1.8, Layout(f, id).Di, 6);
        Assert.Null(f.Model.Get(id)!.Attrs["shaftWidth"]);
    }

    [Fact]
    public void A_shaft_the_car_does_not_fit_in_refuses_and_one_under_the_clearances_warns()
    {
        var f = F();
        Building(f);
        var id = Place(f, "passenger-medium");
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        // Narrower than the car with its walls: the preview says why, Apply refuses, nothing changes.
        var p = f.Session.Query("transport.preview", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftWidth"] = 1.0 } })!;
        Assert.Contains("does not fit", (string?)p["problem"]);
        Assert.Throws<CommandException>(() => f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftWidth"] = 1.0 } }));
        Assert.Throws<CommandException>(() => f.Run("transport.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftDepth"] = 1.5 } }));
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
        // Placed so, refused too.
        Assert.Throws<CommandException>(() => Place(f, "passenger-medium", new JsonObject { ["shaftDepth"] = 1.2 }));
        // The car fits, the counterweight's zone does not: a warning naming the width the drive needs.
        var q = f.Session.Query("transport.preview", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["shaftWidth"] = 1.3 } })!;
        Assert.Null((string?)q["problem"]);
        Assert.Contains(q["checks"]!.AsArray(), c => ((string?)c)!.Contains("1600 mm"));
    }

    [Fact]
    public void A_style_keeps_the_shaft_it_was_saved_with_and_a_catalogue_style_takes_the_cars()
    {
        var f = F();
        Building(f);
        var id = Place(f, "passenger-medium");
        var sid = (string)f.Run("transport.saveStyle", new JsonObject { ["id"] = id, ["name"] = "Brand X 630", ["attrs"] = new JsonObject { ["shaftWidth"] = 1.7, ["shaftDepth"] = 1.9 } })!["styleId"]!;
        var other = Place(f, sid);
        Assert.Equal(1.7, Layout(f, other).Wi, 6);
        Assert.Equal(1.9, Layout(f, other).Di, 6);
        f.Run("transport.update", new JsonObject { ["id"] = other, ["style"] = "passenger-medium" });
        Assert.Equal(1.6, Layout(f, other).Wi, 6);
        Assert.Equal(1.8, Layout(f, other).Di, 6);
    }

    [Fact]
    public void An_older_projects_floor_openings_follow_its_shafts_as_it_opens()
    {
        var f = F();
        Building(f);
        var id = Place(f, "home");
        var l = Layout(f, id);
        // What an older build wrote: the openings a size smaller than today's shaft.
        var entities = f.Model.Entities.Select(e =>
        {
            if (e.Str(TransportModule.OpeningKey) != id) return e;
            var attrs = e.CloneAttrs();
            attrs["contour"] = Slabs.ContourJson(l.Rect(-l.Wi / 2, -l.Di / 2, l.Wi / 2, l.Di / 2));
            return e.With(attrs: attrs);
        }).ToList();
        var (up, _) = new ElevatorOpeningsUpgrade().Upgrade(entities, [.. f.Model.Relations]);
        var outer = Slabs.ContourJson(l.Outer.Select(p => new Vec2(Math.Round(p.X, 5), Math.Round(p.Y, 5)))).ToJsonString();
        Assert.All(up.Where(e => e.Str(TransportModule.OpeningKey) == id), o => Assert.Equal(outer, o.Attrs["contour"]!.ToJsonString()));
        // Nothing to change: the lists as they came.
        var (same, _) = new ElevatorOpeningsUpgrade().Upgrade(up, [.. f.Model.Relations]);
        Assert.Same(up, same);
    }
}
