using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A class a module says plans draw by its symbols (<see cref="ClassDescriptor.PlanBySymbol"/>, contract 1.3): site and
/// landscape content an extension adds (a garden's raised bed on a slope) draws its plan symbols whatever its height, never cut
/// away or left out because it stands over the plan's cut, and a site plan draws it by them as the site; a class that does not
/// say so keeps being drawn by its body.
/// </summary>
public sealed class PlanBySymbolTests
{
    const string BySymbol = "LapinTestRaisedBed", ByBody = "LapinTestRaisedBox";

    /// <summary>Two classes with the same body, a 2 m square 1.5–1.8 m over its storey (over a plan's 1.2 m cut), and the same plan symbol, its outline.</summary>
    sealed class Raised : ILapinModule
    {
        public string Id => "raised";
        public string Name => "Raised";
        public void Register(IModuleRegistry r)
        {
            r.Class(new(BySymbol, "Raised bed", []) { PlanBySymbol = true });
            r.Class(new(ByBody, "Raised box", []));
            foreach (var cls in new[] { BySymbol, ByBody })
                r.Geometry(cls, (e, _, _) =>
                {
                    var x = e.Num("x");
                    Vec2[] square = [new(x, 0), new(x + 2, 0), new(x + 2, 2), new(x, 2)];
                    return new ElementGeometry([new GeometryPart("Body", "#6a9a4a", Prism.ExtrudeFootprint(square, 1.5, 0.3)!)], [new PlanItem("symbol", true, square)]);
                });
            r.Command("add", "Add", (ctx, a) =>
            {
                var e = new Entity(ctx.NewId(), (string)a["class"]!, "Raised", new JsonObject { ["x"] = Json.Number(a["x"]) ?? 0 });
                ctx.Add(e);
                Spatial.Contain(ctx, (string)a["storeyId"]!, e.Id);
                return new JsonObject { ["id"] = e.Id };
            });
        }
    }

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    /// <summary>The drawing's segments lying on the square's outline at <paramref name="x"/>.</summary>
    static List<(Vec2 A, Vec2 B)> OnSquare(Views.Rendered r, double x)
    {
        static bool On(Vec2 p, double x) => p.X > x - 1e-6 && p.X < x + 2 + 1e-6 && p.Y > -1e-6 && p.Y < 2 + 1e-6
            && (Math.Abs(p.X - x) < 1e-6 || Math.Abs(p.X - x - 2) < 1e-6 || Math.Abs(p.Y) < 1e-6 || Math.Abs(p.Y - 2) < 1e-6);
        return r.Pens.Where(p => p.Dash == null).SelectMany(p => p.Segments).Where(s => On(s.A, x) && On(s.B, x)).ToList();
    }

    [Fact]
    public void A_class_drawn_by_its_symbol_shows_in_plan_over_the_cut_and_on_a_site_plan()
    {
        var f = new Fixture(new Raised());
        f.Run("raised.add", new JsonObject { ["class"] = BySymbol, ["x"] = 0, ["storeyId"] = f.Storey });
        f.Run("raised.add", new JsonObject { ["class"] = ByBody, ["x"] = 10, ["storeyId"] = f.Storey });
        Assert.True(Generator.SymbolicInPlan.Contains(BySymbol));
        Assert.True(SitePlans.SiteClasses.Contains(BySymbol));
        Assert.False(Generator.SymbolicInPlan.Contains(ByBody));

        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var r = Views.Render(new Q(f), Views.Find(f.Model, plan)!, print: true);
        // Its outline, seen (solid lines), though its body stands 0.3–0.6 m over the cut.
        Assert.True(OnSquare(r, 0).Count >= 4, $"{OnSquare(r, 0).Count} segments of the bed's outline");
        // The other, by its body over the cut: not drawn as seen.
        Assert.Empty(OnSquare(r, 10));
    }
}
