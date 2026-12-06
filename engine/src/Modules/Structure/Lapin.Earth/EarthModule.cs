using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Earth;

/// <summary>
/// Earth buildings, experimental (docs/plan-earth-buildings.md, stage S1; decision 1211 and the user's position of 06.12.2026):
/// the earth material kind (<see cref="EarthMaterial"/>), its walls' checks over the analysis' forces (<see cref="EarthDesign"/>,
/// registered as the design run's checker of the „earth” kind), the prescriptive rules (<see cref="EarthRules"/>), the queries
/// <c>earth.checks</c>, <c>earth.check</c>, <c>earth.settings</c>, <c>earth.materials</c>, the commands <c>earth.setProject</c> and
/// <c>earth.setMaterial</c> (one undo step each), and the „Earth walls” schedule. Everything is derived on every ask, indicative,
/// and carries <see cref="EarthMaterial.Notice"/>.
/// </summary>
public sealed class EarthModule : ILapinModule, IWallChecker
{
    public string Id => "earth";
    public string Name => "Earth buildings (experimental)";
    public string Kind => EarthMaterial.Kind;
    public string? Notice => EarthMaterial.Notice;

    public void Register(IModuleRegistry r)
    {
        StructuralMaterials.RegisterKind(new EarthMaterial.MaterialKind());
        r.Service<IWallChecker>(this);
        r.Service<IScheduleSource>(new EarthSchedule());

        // The project's earth checks: the safety format and its factors, the Φ method, K_E, α, the shear cap, a damp-proof course
        // at the walls' foot, a tension let count, the rules' limits (null back to the default). One undo step.
        r.Command("setProject", "Earth checks", (ctx, a) => { EarthSettings.Write(ctx, a); return null; });
        // A material's Lapin_Earth values. One undo step.
        r.Command("setMaterial", "Earth material", (ctx, a) => { EarthMaterial.Write(ctx, a); return null; });

        r.Query("settings", (q, _) => EarthSettings.ToJson(q.Model));
        r.Query("materials", (q, _) => new JsonObject { ["materials"] = EarthMaterial.MaterialsJson(q.Model), ["notice"] = EarthMaterial.Notice, ["techniques"] = EarthMaterial.TechniquesJson() });
        r.Query("checks", (q, a) => ChecksJson(q, (string?)a["storeyId"], null, RulesOnly(a)));
        r.Query("check", (q, a) => ChecksJson(q, null, (string?)a["id"] ?? throw new CommandException("Say the wall (id)."), RulesOnly(a)));
    }

    /// <summary>The design run's checker of earth walls: the material's values, the project's format and factors, the forces.</summary>
    public WallCheckResult Check(WallCheckInput input)
    {
        var s = EarthSettings.Of(input.Model);
        var notes = new List<string> { EarthMaterial.Notice };
        var fields = MaterialFields.Of(input.Material);
        var v = EarthMaterial.Of(input.Material, fields, $"{input.Material.Name} {fields.Category} {input.Material.Str("ifcCategory")}".ToLowerInvariant(), s.KE);
        if (v is not { Structural: true, Fc: { } fc, E: { } e })
        {
            notes.Add(v == null ? "Not an earth material." : $"{v.Technique.Label} is not load-bearing here (no fc): not checked.");
            return new([], notes);
        }
        var rho = s.Rho ?? 1.0;
        var w = new EarthWall(input.Length, input.Thickness, input.Height, rho, fc, v.Ft, v.C, v.Mu, e, s.DpcAtFoot);
        var sets = s.Format == "allowable" ? input.Service() : input.Ultimate;
        if (s.Format == "allowable") notes.Add("Allowable stresses: the characteristic (service) combinations are checked, not the ultimate ones nor the seismic bounds.");
        if (sets.Count == 0) { notes.Add("No combination to check."); return new([], notes); }
        var bearings = input.Bearings.Select(b => new EarthDesign.Bearing(b.Name, b.Width, b.Forces.ToDictionary(f => f.Key, f => f.Force))).ToList();
        var checks = EarthDesign.Check(w, s, sets, bearings, notes);
        string F(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);
        notes.Add($"fc = {F(fc)} MPa ({v.FcSource}); E = {F(e)} MPa ({v.ESource}); c = {F(v.C)} MPa, μ = {F(v.Mu)}{(v.C <= 0 && v.Mu <= 0 ? " (none given: earth.setMaterial c, mu)" : "")}; " +
            $"format {s.Format}; Φ method {s.PhiMethod}; hef = {F(rho)} h{(s.Rho == null ? " (ρ = 1: the clear height; earth.setProject rho)" : "")}.");
        return new(checks, notes);
    }

    /// <summary>{rulesOnly: true}: the rules alone, the analysis not run (a wall's properties before a run).</summary>
    static bool RulesOnly(JsonObject a) => a["rulesOnly"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    static JsonObject ChecksJson(IQueryContext q, string? storeyId, string? id, bool rulesOnly = false)
    {
        var m = q.Model;
        var (walls, density, notes) = EarthRules.Of(m, q.Services);
        if (id != null)
        {
            walls = walls.Where(w => w.Id == id).ToList();
            if (walls.Count == 0) throw new CommandException("That wall is not of an earth material.");
        }
        if (storeyId != null) walls = walls.Where(w => w.StoreyId == storeyId).ToList();
        var o = new JsonObject { ["experimental"] = true, ["indicative"] = true, ["notice"] = EarthMaterial.Notice, ["settings"] = EarthSettings.ToJson(m)["project"]?.DeepClone() };
        DesignRun? run = null;
        if (walls.Count > 0 && !rulesOnly)
        {
            run = DesignRun.Of(q);
            o["analysis"] = run.Ok;
            if (!run.Ok) notes.AddRange(run.Notes);
        }
        var designs = run?.Walls.Where(x => x.Material == EarthMaterial.Kind).GroupBy(x => x.SourceId).ToDictionary(g => g.Key, g => g.ToList()) ?? [];
        var arr = new JsonArray();
        foreach (var w in walls)
        {
            var mine = designs.GetValueOrDefault(w.Id) ?? [];
            var checks = mine.SelectMany(x => x.Checks).ToList();
            var gov = checks.Where(c => c.Done).MaxBy(c => c.Utilisation);
            var rulesOk = w.Rules.All(r => r.Ok != false);
            var row = new JsonObject
            {
                ["id"] = w.Id, ["name"] = w.Name, ["storeyId"] = w.StoreyId, ["storey"] = w.StoreyId != null ? m.Get(w.StoreyId)?.Name : null,
                ["materialId"] = w.MaterialId, ["material"] = w.Material, ["technique"] = w.Technique, ["direction"] = w.Direction,
                ["thickness"] = Math.Round(w.Thickness, 4), ["length"] = Math.Round(w.Length, 3), ["height"] = Math.Round(w.Height, 3),
                ["rules"] = new JsonArray(w.Rules.Select(r => (JsonNode)r.ToJson()).ToArray()), ["rulesOk"] = rulesOk,
                ["checks"] = new JsonArray(checks.Select(c => (JsonNode)c.ToJson()).ToArray()),
                ["utilisation"] = gov != null ? Math.Round(gov.Utilisation, 4) : null,
                ["governing"] = gov == null ? null : new JsonObject { ["key"] = gov.Key, ["name"] = gov.Name, ["clause"] = gov.Clause, ["combination"] = gov.Combination, ["combinationName"] = gov.CombinationName, ["utilisation"] = Math.Round(gov.Utilisation, 4) },
                ["ok"] = rulesOk && (gov == null || gov.Utilisation <= 1 + 1e-9),
                ["notes"] = new JsonArray(mine.SelectMany(x => x.Notes).Distinct().Select(n => (JsonNode)n).ToArray()),
            };
            arr.Add((JsonNode)row);
        }
        o["walls"] = arr;
        o["storeys"] = new JsonArray(density.Where(d => storeyId == null || d.StoreyId == storeyId).Select(d => (JsonNode)new JsonObject
        {
            ["id"] = d.StoreyId, ["name"] = d.StoreyId != null ? m.Get(d.StoreyId)?.Name : null, ["areaX"] = Math.Round(d.AreaX, 4), ["areaY"] = Math.Round(d.AreaY, 4),
            ["floor"] = Math.Round(d.Floor, 3), ["floorSource"] = d.FloorSource,
            ["densityX"] = d.Floor > 1e-9 ? Math.Round(100 * d.AreaX / d.Floor, 3) : null, ["densityY"] = d.Floor > 1e-9 ? Math.Round(100 * d.AreaY / d.Floor, 3) : null,
        }).ToArray());
        o["notes"] = new JsonArray(notes.Distinct().Select(n => (JsonNode)n).ToArray());
        return o;
    }

    /// <summary>The earth walls as a schedule (on sheets and in the PDF, as other schedules): rules and checks, each row's verdict, under the notice.</summary>
    sealed class EarthSchedule : IScheduleSource
    {
        public string Kind => "earthWalls";
        public string Label => "Earth walls (experimental)";

        public ScheduleGrid Grid(IQueryContext q)
        {
            var j = ChecksJson(q, null, null);
            string N(JsonNode? n, string f = "0.##") => n is JsonValue v && Json.Number(v) is { } d ? d.ToString(f, CultureInfo.InvariantCulture) : "–";
            string Rule(JsonObject w, string key) => w["rules"]!.AsArray().OfType<JsonObject>().FirstOrDefault(r => (string?)r["key"] == key) is { } r ? N(r["value"]) : "–";
            var rows = new List<IReadOnlyList<string>>();
            foreach (var w in j["walls"]!.AsArray().OfType<JsonObject>())
            {
                var bond = w["rules"]!.AsArray().OfType<JsonObject>().FirstOrDefault(r => (string?)r["key"] == "bondBeam") is { } b && Json.Number(b["value"]) is 1 ? "yes" : "no";
                rows.Add([(string?)w["name"] ?? "", (string?)w["storey"] ?? "", (string?)w["technique"] ?? "", N(w["thickness"], "0.000"), Rule(w, "ht"), Rule(w, "lt"),
                    Rule(w, "openingRatio"), bond, Rule(w, "plinth"), N(w["utilisation"]), (string?)w["governing"]?["name"] ?? "–",
                    (bool?)w["ok"] == true ? "Pass" : "Fail"]);
            }
            rows.Add([EarthMaterial.Notice, "", "", "", "", "", "", "", "", "", "", ""]);
            return new ScheduleGrid(Label, ["Wall", "Storey", "Technique", "t (m)", "h/t", "L/t", "Openings / L", "Bond beam", "Plinth (m)", "Utilisation", "Governing", "Verdict"], rows);
        }
    }
}
