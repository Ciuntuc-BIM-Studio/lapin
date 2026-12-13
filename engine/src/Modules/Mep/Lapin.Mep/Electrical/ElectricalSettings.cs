using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// The values the electrical calculation reads (docs/plan-mep.md E2, decision 3259), per electrical system: every one the user's
/// own, kept on the system as <c>electrical</c>; what Lapin ships is indicative. U₀ and U (V), cos φ, the conductors' resistivity
/// ρ₁ at service temperature (Ω mm²/m) and the reactance λ (Ω/m) of IEC 60364-5-52 Annex G, the voltage drop limits by use (%),
/// the demand factors by use, the cross-sections by use (mm²), the boards' diversity by their number of circuits, and the current
/// a cable of each cross-section carries (A), copper and aluminium, which the cable check and the suggested section read (decision 3270).
/// </summary>
public sealed record ElectricalSettings(double U0, double U, double CosPhi, double RhoCopper, double RhoAluminium, double Reactance,
    double LimitLighting, double LimitOther, double FactorLighting, double FactorPower, double FactorOther,
    double SectionLighting, double SectionPower, IReadOnlyList<(int Circuits, double Factor)> Diversity,
    IReadOnlyList<(double Section, double Amps)> CapacityCopper, IReadOnlyList<(double Section, double Amps)> CapacityAluminium)
{
    public const string Key = "electrical";

    /// <summary>
    /// Lapin's shipped values, indicative: 230/400 V, cos φ 0.9, Annex G's ρ₁ and λ, 3 % lighting and 5 % other uses, IEC 61439's rated
    /// diversity (kept by the user, 13.12.2026, decision 3267); the cables' currents a conservative ladder of Lapin's own, each section
    /// at a standard device rating under what a PVC cable clipped direct carries — no table of the standard is shipped (decision 3253, E3):
    /// the user enters the installation's own from the norm, its method and grouping.
    /// </summary>
    public static readonly ElectricalSettings Default = new(230, 400, 0.9, 0.0225, 0.036, 0.00008, 3, 5, 1, 0.5, 1, 1.5, 2.5,
        [(1, 1), (2, 0.9), (4, 0.8), (6, 0.7), (10, 0.6)],
        [(1.5, 16), (2.5, 20), (4, 25), (6, 32), (10, 50), (16, 63), (25, 80), (35, 100)],
        [(2.5, 16), (4, 20), (6, 25), (10, 40), (16, 50), (25, 63), (35, 80)]);

    /// <summary>The keys of the tables of rows (each row two numbers).</summary>
    public static readonly string[] Tables = ["diversity", "capacityCopper", "capacityAluminium"];

    static readonly (string Key, double Min, double Max)[] Numbers =
    [
        ("u0", 50, 1000), ("u", 50, 1000), ("cosPhi", 0.1, 1), ("rhoCopper", 0.001, 1), ("rhoAluminium", 0.001, 1), ("reactance", 0, 0.01),
        ("limitLighting", 0.1, 20), ("limitOther", 0.1, 20), ("factorLighting", 0.01, 1), ("factorPower", 0.01, 1), ("factorOther", 0.01, 1),
        ("sectionLighting", 0.5, 400), ("sectionPower", 0.5, 400),
    ];

    double Get(string key) => key switch
    {
        "u0" => U0, "u" => U, "cosPhi" => CosPhi, "rhoCopper" => RhoCopper, "rhoAluminium" => RhoAluminium, "reactance" => Reactance,
        "limitLighting" => LimitLighting, "limitOther" => LimitOther, "factorLighting" => FactorLighting, "factorPower" => FactorPower, "factorOther" => FactorOther,
        "sectionLighting" => SectionLighting, "sectionPower" => SectionPower, _ => throw new ArgumentException(key),
    };

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var (k, _, _) in Numbers) o[k] = Get(k);
        o["diversity"] = new JsonArray([.. Diversity.Select(d => (JsonNode)new JsonArray(d.Circuits, d.Factor))]);
        o["capacityCopper"] = new JsonArray([.. CapacityCopper.Select(d => (JsonNode)new JsonArray(d.Section, d.Amps))]);
        o["capacityAluminium"] = new JsonArray([.. CapacityAluminium.Select(d => (JsonNode)new JsonArray(d.Section, d.Amps))]);
        return o;
    }

    /// <summary>The settings with what a JSON object gives over them; a value out of its range is refused.</summary>
    public ElectricalSettings With(JsonNode? n, bool strict = false)
    {
        if (n is not JsonObject o) return this;
        double V(string k)
        {
            if (Json.Number(o[k]) is not { } v) return Get(k);
            var (_, min, max) = Numbers.First(x => x.Key == k);
            if (v >= min && v <= max) return v;
            if (strict) throw new CommandException($"{k} is between {min} and {max}.");
            return Get(k);
        }
        var diversity = Diversity;
        if (o["diversity"] is JsonArray rows)
        {
            var list = new List<(int, double)>();
            foreach (var row in rows)
                if (row is JsonArray r && r.Count == 2 && Json.Number(r[0]) is { } c && Json.Number(r[1]) is { } f && c >= 1 && f > 0 && f <= 1) list.Add(((int)c, f));
                else if (strict) throw new CommandException("Each diversity row is [circuits, factor], the factor over 0 and at most 1.");
            if (list.Count > 0) diversity = [.. list.OrderBy(x => x.Item1)];
        }
        IReadOnlyList<(double, double)> Capacity(string key, IReadOnlyList<(double, double)> was)
        {
            if (o[key] is not JsonArray rows) return was;
            var list = new List<(double, double)>();
            foreach (var row in rows)
                if (row is JsonArray r && r.Count == 2 && Json.Number(r[0]) is { } sec && Json.Number(r[1]) is { } amps && sec >= 0.5 && sec <= 1000 && amps > 0 && amps <= 5000) list.Add((sec, amps));
                else if (strict) throw new CommandException("Each cable row is [cross-section mm², current A], the section 0.5 to 1000 and the current over 0.");
            return list.Count > 0 ? [.. list.OrderBy(x => x.Item1)] : was;
        }
        return new(V("u0"), V("u"), V("cosPhi"), V("rhoCopper"), V("rhoAluminium"), V("reactance"), V("limitLighting"), V("limitOther"),
            V("factorLighting"), V("factorPower"), V("factorOther"), V("sectionLighting"), V("sectionPower"), diversity,
            Capacity("capacityCopper", CapacityCopper), Capacity("capacityAluminium", CapacityAluminium));
    }

    /// <summary>A system's settings: Lapin's with the system's own over them.</summary>
    public static ElectricalSettings Of(Entity system) => Default.With(system.Attrs[Key]);

    /// <summary>The keys a system has left at Lapin's values (shown as indicative).</summary>
    public static List<string> Indicative(Entity system)
    {
        var own = system.Attrs[Key] as JsonObject;
        return [.. Numbers.Select(x => x.Key).Concat(Tables).Where(k => own?[k] == null)];
    }

    /// <summary>A board's diversity factor for its number of circuits: the factor of the largest row at or under it.</summary>
    public double DiversityFor(int circuits)
    {
        var f = 1.0;
        foreach (var (c, x) in Diversity) if (circuits >= c) f = x;
        return f;
    }

    public double Limit(string use) => use == ElectricalCalc.Lighting ? LimitLighting : LimitOther;
    public double Factor(string use) => use switch { ElectricalCalc.Lighting => FactorLighting, ElectricalCalc.Power => FactorPower, _ => FactorOther };
    public double Section(string use) => use == ElectricalCalc.Lighting ? SectionLighting : SectionPower;
    public double Rho(string conductor) => conductor == "aluminium" ? RhoAluminium : RhoCopper;

    IReadOnlyList<(double Section, double Amps)> CapacityOf(string conductor) => conductor == "aluminium" ? CapacityAluminium : CapacityCopper;

    /// <summary>The current a cable of a section carries (A): its row's, else the largest row under it; null under the first row.</summary>
    public double? Capacity(string conductor, double section)
    {
        double? amps = null;
        foreach (var (sec, a) in CapacityOf(conductor)) if (sec <= section + 1e-9) amps = a;
        return amps;
    }

    /// <summary>The smallest section of the table that carries a current; null for no current, or one over the table's largest.</summary>
    public double? Suggested(string conductor, double amps) =>
        amps <= 0 ? null : CapacityOf(conductor).Where(x => x.Amps >= amps - 1e-9).Select(x => (double?)x.Section).FirstOrDefault();
}
