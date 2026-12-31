using System.Numerics;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A layered element's behaviour under a daily temperature swing (EN ISO 13786, period 24 h; issue #290): the periodic thermal transmittance
/// |Yie| (W/m²K), the decrement factor f = |Yie| / U, the time shift Δt (h, from 0 to 24: how much later the wave comes through), the areal
/// heat capacities κ1 (the room's side) and κ2 (the outer one) (kJ/m²K), and the surface mass Σ ρ·d (kg/m², every layer, the plasters
/// too). <see cref="Missing"/> names what a layer lacks for them, <see cref="MassMissing"/> the layers without ρ (a layer bridged by studs, in <see cref="Missing"/>, leaves the mass out too); <see cref="AsResistance"/>
/// the layers taken as a resistance with no heat capacity (air, a declared R).
/// </summary>
public sealed record ThermalDynamicsResult(double? Yie, double? Decrement, double? TimeShift, double? Kappa1, double? Kappa2, double? SurfaceMass,
    IReadOnlyList<string> Missing, IReadOnlyList<string> MassMissing, IReadOnlyList<string> AsResistance)
{
    public bool Complete => Yie != null;

    public JsonObject ToJson()
    {
        static JsonNode? R(double? v, int d) => v is { } x ? Math.Round(x, d) : null;
        static JsonArray A(IReadOnlyList<string> l) => new([.. l.Select(x => (JsonNode)x)]);
        return new()
        {
            ["yie"] = Yie is { } y ? ThermalDynamics.Rounded(y, 5) : null, ["decrement"] = Decrement is { } f ? ThermalDynamics.Rounded(f, 4) : null, ["timeShift"] = R(TimeShift, 3), ["kappa1"] = R(Kappa1, 3), ["kappa2"] = R(Kappa2, 3),
            ["surfaceMass"] = R(SurfaceMass, 2), ["complete"] = Complete, ["missing"] = A(Missing), ["massMissing"] = A(MassMissing), ["asResistance"] = A(AsResistance),
        };
    }
}

/// <summary>
/// The dynamic thermal characteristics of a layered wall, floor or roof (EN ISO 13786, issue #290), from <see cref="Thermal.Of"/>'s layers
/// and surface resistances: each layer's heat transfer matrix from its d, λ, ρ and c over a 24 h period, multiplied from the inside out
/// with the surface resistances at both ends. Worked out on every ask, never stored. ρ and c are the material's own: a layer without one
/// is named and nothing is given (there is no indicative value for them); a λ may be Lapin's indicative one, as in U. An air layer, or
/// one with a declared R, is a resistance alone. A layer bridged by studs is not one homogeneous layer: named, not computed.
/// </summary>
public static class ThermalDynamics
{
    /// <summary>The period of the temperature swing (s): a day.</summary>
    public const double Period = 86400;

    /// <summary>Lapin's own IFC set for them: IFC has no standard property for any.</summary>
    public const string SetName = "Lapin_ThermalDynamics";

    /// <summary>A value to <paramref name="decimals"/> decimals, or to four figures when it is under 0.001: a thick element's small one is never written as 0.</summary>
    internal static double Rounded(double v, int decimals) =>
        v is >= 0.001 or <= 0 ? Math.Round(v, decimals) : Math.Round(v, Math.Min(15, 3 - (int)Math.Floor(Math.Log10(v))));

    /// <summary>A 2 × 2 heat transfer matrix: the temperature and the heat flow at a layer's inner face to those at its outer one.</summary>
    readonly record struct Matrix(Complex A, Complex B, Complex C, Complex D)
    {
        /// <summary>This layer after <paramref name="inner"/> (nearer the room).</summary>
        public Matrix After(Matrix inner) => new(A * inner.A + B * inner.C, A * inner.B + B * inner.D, C * inner.A + D * inner.C, C * inner.B + D * inner.D);
    }

    static Matrix Resistance(double r) => new(1, -r, 0, 1);

    /// <summary>A homogeneous layer's matrix (EN ISO 13786, the layer's matrix): δ = √(λT / πρc) its periodic penetration depth, ξ = d/δ.</summary>
    static Matrix Layer(double d, double lambda, double rho, double c)
    {
        var delta = Math.Sqrt(lambda * Period / (Math.PI * rho * c));
        var x = d / delta;
        var (sh, ch, s, k) = (Math.Sinh(x), Math.Cosh(x), Math.Sin(x), Math.Cos(x));
        var z = new Complex(ch * k, sh * s);
        return new(z, -delta / (2 * lambda) * new Complex(sh * k + ch * s, ch * s - sh * k), -lambda / delta * new Complex(sh * k - ch * s, sh * k + ch * s), z);
    }

    public static ThermalDynamicsResult? Of(IModelView m, Entity e) => Thermal.Of(m, e) is { } t ? Of(t) : null;

    /// <summary>The dynamic characteristics of an element whose R and U are worked out.</summary>
    public static ThermalDynamicsResult Of(ThermalResult t)
    {
        var missing = new List<string>();
        var massMissing = new List<string>();
        var asResistance = new List<string>();
        var mass = 0.0;
        var bridged = t.Layers.Any(l => l.Bridge != null);
        // From the room outwards: the layers are listed from outside, but a floor's from its top, the room's side (as the Glaser check takes them).
        var downward = Thermal.Cases.First(x => x.Id == t.Case).Flow == "downward";
        var z = Resistance(t.Rsi);
        foreach (var l in downward ? t.Layers : t.Layers.Reverse())
        {
            var thick = l.Thickness > 1e-9;
            // The mass on the area, whatever the layer does to the heat (a declared R's block weighs too); an air layer has none.
            // With studs through a layer it is not given: ρ here is the layer's between them, not theirs.
            if (thick && l.Source != "air")
            {
                if (l.Density is { } own) mass += own * l.Thickness; else massMissing.Add(l.Name);
            }
            if (l.Bridge != null) { missing.Add($"{l.Name} (studs)"); continue; }
            if (l.Source is "air" or "declared")
            {
                asResistance.Add(l.Name);
                z = Resistance(l.R ?? 0).After(z);
                continue;
            }
            if (!thick) continue;
            if (l.Lambda == null) missing.Add($"{l.Name} (λ)");
            if (l.Density == null) missing.Add($"{l.Name} (ρ)");
            if (l.SpecificHeat == null) missing.Add($"{l.Name} (c)");
            if (l is { Lambda: { } lambda, Density: { } rho, SpecificHeat: { } c }) z = Layer(l.Thickness, lambda, rho, c).After(z);
        }
        z = Resistance(t.Rse).After(z);
        double? surfaceMass = massMissing.Count == 0 && !bridged ? mass : null;
        ThermalDynamicsResult None() => new(null, null, null, null, null, surfaceMass, missing, massMissing, asResistance);
        if (missing.Count > 0 || t.U is not { } u || z.B.Magnitude is not (> 0 and < double.PositiveInfinity)) return None();
        // Yie = −1/Z12: its size, and its delay against the wave outside; κ = T/2π · |(Z11 − 1)/Z12|, |(Z22 − 1)/Z12|, surface resistances in.
        var y = -1 / z.B;
        var shift = -y.Phase * Period / (2 * Math.PI) / 3600;
        if (shift < -1e-9) shift += 24;
        var k = Period / (2 * Math.PI) / 1000;
        return new(y.Magnitude, y.Magnitude / u, Math.Max(0, shift), k * ((z.A - 1) / z.B).Magnitude, k * ((z.D - 1) / z.B).Magnitude, surfaceMass, missing, massMissing, asResistance);
    }

    /// <summary>The fields tags, schedules and formulas read; empty while a layer's data is missing (<c>DynamicMissing</c> names it).</summary>
    public static void AddFields(string cls)
    {
        void F(string key, string label, Func<ThermalDynamicsResult, double?> v) =>
            DerivedFields.Add(cls, new(key, label, (m, e) => Of(m, e) is { } r && v(r) is { } x ? DerivedFields.Number(x) : null));
        F("PeriodicTransmittance", "Periodic thermal transmittance |Yie| (W/m²K)", r => r.Yie);
        F("DecrementFactor", "Decrement factor f", r => r.Decrement);
        F("TimeShift", "Time shift (h)", r => r.TimeShift);
        F("ArealHeatCapacityInside", "Areal heat capacity κ1, inside (kJ/m²K)", r => r.Kappa1);
        F("ArealHeatCapacityOutside", "Areal heat capacity κ2, outside (kJ/m²K)", r => r.Kappa2);
        F("SurfaceMass", "Surface mass (kg/m²)", r => r.SurfaceMass);
        DerivedFields.Add(cls, new("DynamicMissing", "Periodic transmittance: what is missing", (m, e) => Of(m, e) is { Missing.Count: > 0 } r ? string.Join(", ", r.Missing) : null));
    }

    /// <summary>Its IFC set, in SI units (the time shift in seconds, κ in J/(m²·K)), what is worked out alone; null when nothing is.</summary>
    public static IfcStandardSet? IfcSet(ThermalResult t)
    {
        var r = Of(t);
        var p = new List<IfcStandardProperty>();
        if (r is { Yie: { } y, Decrement: { } f, TimeShift: { } h, Kappa1: { } k1, Kappa2: { } k2 })
            p.AddRange([
                new("PeriodicThermalTransmittance", "IFCTHERMALTRANSMITTANCEMEASURE", Rounded(y, 5), "|Yie|, EN ISO 13786, 24 h"),
                new("DecrementFactor", "IFCRATIOMEASURE", Rounded(f, 4)),
                new("TimeShift", "IFCTIMEMEASURE", Math.Round(h * 3600), "s"),
                new("InternalArealHeatCapacity", "IFCREAL", Math.Round(k1 * 1000), "J/(m²·K)"),
                new("ExternalArealHeatCapacity", "IFCREAL", Math.Round(k2 * 1000), "J/(m²·K)"),
            ]);
        if (r.SurfaceMass is { } ms && ms > 0) p.Add(new("SurfaceMass", "IFCAREADENSITYMEASURE", Math.Round(ms, 2)));
        return p.Count > 0 ? new IfcStandardSet(SetName, p) : null;
    }
}
