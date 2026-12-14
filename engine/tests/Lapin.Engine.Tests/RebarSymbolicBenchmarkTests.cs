using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The symbolic display timed on a project of many free bar sets (docs/plan-rebar-symbolic.md S6), when one is given
/// (LAPIN_REBAR_BENCH=/path/bridge-full.lapin, the bridge python/examples/bridge_rebar.py builds; run in Release): a structural plan
/// of the storey with the most bars, a section along x and one across it, each drawn with every bar (free sets shown whole, as
/// before) and with the project's free sets showing one bar; the time of each (warm) and the lines drawn.
/// </summary>
public class RebarSymbolicBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void Benchmark_when_given()
    {
        var path = Environment.GetEnvironmentVariable("LAPIN_REBAR_BENCH");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        void Say(string line) { output.WriteLine(line); Console.WriteLine(line); }
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());
        var content = Lapin.Package.LapinPackage.Read(path);
        f.Session.Load(content.Entities, content.Relations, null, content.Classes);
        var m = f.Model;
        var bars = FreeBars.Of(m).ToList();
        Say($"{bars.Count:N0} free bar entities, {bars.Sum(FreeBars.Count):N0} bars");
        var storey = bars.GroupBy(b => Spatial.StoreyOf(m, b.Id)?.Id ?? "").OrderByDescending(g => g.Count()).First().Key;
        // The bars' extent, for the sections.
        var pts = bars.SelectMany(b => FreeBars.SpecOf(b).Points).ToList();
        var (x0, x1, y0, y1) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        string View(JsonObject a) { var id = (string)f.Run("view.create", a)!["id"]!; f.Run("view.setStyle", new JsonObject { ["id"] = id, ["detail"] = 300 }); return id; }
        var views = new (string Name, string Id)[]
        {
            ("plan", View(new JsonObject { ["kind"] = "plan", ["storeyId"] = storey, ["discipline"] = "Structure", ["scale"] = 100 })),
            ("section along", View(new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(x0 - 1, (y0 + y1) / 2 - 1.3), ["end"] = new JsonArray(x1 + 1, (y0 + y1) / 2 - 1.3), ["scale"] = 100 })),
            ("section across", View(new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(x0 + (x1 - x0) * 0.27, y1 + 1), ["end"] = new JsonArray(x0 + (x1 - x0) * 0.27, y0 - 1), ["depth"] = 1.0, ["scale"] = 50 })),
        };
        (double Seconds, int Lines) Draw(string id)
        {
            var view = Views.Find(m, id)!;
            Views.Render(f.Session.Reader, view);
            var sw = Stopwatch.StartNew();
            var r = Views.Render(f.Session.Reader, view);
            return (sw.Elapsed.TotalSeconds, r.Pens.Sum(p => p.Segments.Count));
        }
        foreach (var (mode, display) in new (string, JsonNode?)[] { ("all (as before)", null), ("one", new JsonObject { ["mode"] = "one" }), ("middle 3", new JsonObject { ["mode"] = "middle", ["count"] = 3 }) })
        {
            f.Run("rebar.setSettings", new JsonObject { ["display"] = new JsonObject { ["freeSets"] = display?.DeepClone() } });
            foreach (var (name, id) in views)
            {
                var (s, lines) = Draw(id);
                Say($"{name,-16} free sets {mode,-16} {s,7:0.00} s  {lines,9:N0} segments");
            }
        }
    }
}
