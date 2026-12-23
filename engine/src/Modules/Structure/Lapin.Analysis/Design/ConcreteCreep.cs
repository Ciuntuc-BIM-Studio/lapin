namespace Lapin.Analysis.Design;

/// <summary>The cement's strength development class of EN 1992-1-1 Annex B (B.9): slow (S), normal (N) or rapid (R) hardening.</summary>
public enum CementClass { S, N, R }

/// <summary>
/// Where a column's creep factor came from: the quasi-permanent moment over the design one (5.8.4(2)), the exemption of
/// 5.8.4(4) (φef = 0), or nothing to read it from, when Kφ stays 1.
/// </summary>
public enum CreepBasis { Ratio, Exempt, Unknown }

/// <summary>A column's creep correction about one axis (5.8.8.3): the factor Kφ and the numbers it comes from.</summary>
/// <param name="PhiInf">φ(∞,t0), the final creep coefficient (3.1.4).</param>
/// <param name="Ratio">M0Eqp/M0Ed, the quasi-permanent over the design first-order moment, 0 when exempt or unknown.</param>
/// <param name="PhiEf">φef (5.8.4(2)): φ(∞,t0) × <paramref name="Ratio"/>, 0 when exempt.</param>
/// <param name="Beta">β of 5.8.8.3, shown also where φef = 0.</param>
/// <param name="Kphi">Kφ = 1 + β φef, not below 1 (5.37).</param>
public readonly record struct CreepReading(double PhiInf, double Ratio, double PhiEf, double Beta, double Kphi, CreepBasis Basis);

/// <summary>
/// The creep of concrete as a column's nominal curvature reads it (EN 1992-1-1 3.1.4 with Annex B, 5.8.4 and 5.8.8.3): the final
/// creep coefficient φ(∞,t0) from the humidity, the notional size and the age at loading; the effective ratio φef that the
/// quasi-permanent share of the first-order moment gives, or nought where 5.8.4(4) allows it; and the correction
/// Kφ = 1 + β φef that multiplies the curvature.
/// </summary>
public static class ConcreteCreep
{
    /// <summary>
    /// The creep coefficient φ(t,t0) of Annex B (B.1 to B.9): φ0 βc(t,t0), with φ0 = φRH β(fcm) β(t0). Humidity is a percentage,
    /// the notional size h0 = 2 Ac/u in mm and the ages are in days at 20 °C (B.10's temperature adjustment is not taken); the
    /// cement class moves the age at loading in β(t0) by B.9. An infinite <paramref name="tDays"/> gives φ(∞,t0) = φ0, the
    /// value 5.8.4 and 7.4.3 read; a time not after the loading gives 0. fcm is fck + 8 MPa (Table 3.1).
    /// </summary>
    public static double Coefficient(double fckMpa, double humidityPercent, double h0Mm, double t0Days, double tDays = double.PositiveInfinity, CementClass cement = CementClass.N)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fckMpa);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(h0Mm);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(t0Days);
        ArgumentOutOfRangeException.ThrowIfLessThan(humidityPercent, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(humidityPercent, 100);
        if (!(tDays > t0Days)) return 0;
        var fcm = fckMpa + 8;
        var over35 = fcm > 35;
        var (a1, a2, a3) = (Math.Pow(35 / fcm, 0.7), Math.Pow(35 / fcm, 0.2), Math.Pow(35 / fcm, 0.5));
        var drying = (1 - humidityPercent / 100) / (0.1 * Math.Cbrt(h0Mm));
        var phiRh = over35 ? (1 + drying * a1) * a2 : 1 + drying; // B.3b, B.3a
        var alpha = cement switch { CementClass.S => -1, CementClass.R => 1, _ => 0 };
        var t0 = Math.Max(0.5, t0Days * Math.Pow(9 / (2 + Math.Pow(t0Days, 1.2)) + 1, alpha)); // B.9
        var phi0 = phiRh * (16.8 / Math.Sqrt(fcm)) / (0.1 + Math.Pow(t0, 0.2)); // B.2, B.4, B.5
        if (double.IsPositiveInfinity(tDays)) return phi0;
        var k3 = over35 ? a3 : 1;
        var betaH = Math.Min(1.5 * (1 + Math.Pow(0.012 * humidityPercent, 18)) * h0Mm + 250 * k3, 1500 * k3); // B.8a, B.8b
        var dt = tDays - t0Days;
        return phi0 * Math.Pow(dt / (betaH + dt), 0.3); // B.7
    }

    /// <summary>β of 5.8.8.3: 0.35 + fck/200 − λ/150, with fck in MPa and λ the slenderness about the axis.</summary>
    public static double Beta(double fckMpa, double lambda) => 0.35 + fckMpa / 200 - lambda / 150;

    /// <summary>φef of 5.8.4(2): φ(∞,t0) M0Eqp/M0Ed, the creep the quasi-permanent share of the design moment gives; 0 where there is no design moment.</summary>
    public static double EffectiveCreep(double phiInf, double m0Eqp, double m0Ed) => m0Ed > 0 ? phiInf * m0Eqp / m0Ed : 0;

    /// <summary>Kφ of 5.8.8.3 (5.37): 1 + β φef, never below 1 (a high λ makes β negative).</summary>
    public static double Kphi(double fckMpa, double lambda, double phiEf) => Math.Max(1, 1 + Beta(fckMpa, lambda) * phiEf);

    /// <summary>
    /// 5.8.4(4): creep may be ignored (φef = 0) when φ(∞,t0) ≤ 2, λ ≤ 75 and M0Ed/NEd ≥ h, the first-order eccentricity at least
    /// the section's depth in the direction of bending (m0Ed in kN·m, nEd in kN, h in m).
    /// </summary>
    public static bool MayIgnore(double phiInf, double lambda, double m0Ed, double nEd, double h) =>
        phiInf <= 2 && lambda <= 75 && m0Ed >= nEd * h;

    /// <summary>
    /// A column's Kφ about one axis. With 5.8.4(4) met, φef = 0. Otherwise φef = φ(∞,t0) M0Eqp/M0Ed with the quasi-permanent
    /// moment capped at the design one: the quasi-permanent load is part of the design load, so a ratio over 1 can only come
    /// from a design combination that leaves some of it off, and creep cannot exceed what the whole load gives. Without a
    /// quasi-permanent moment (<paramref name="m0Eqp"/> null) the ratio is not known and Kφ is 1, which the reading says.
    /// </summary>
    public static CreepReading ForColumn(double fckMpa, double phiInf, double lambda, double nEd, double h, double m0Ed, double? m0Eqp)
    {
        var beta = Beta(fckMpa, lambda);
        if (MayIgnore(phiInf, lambda, m0Ed, nEd, h)) return new CreepReading(phiInf, 0, 0, beta, 1, CreepBasis.Exempt);
        if (m0Eqp is not { } qp || !(m0Ed > 0)) return new CreepReading(phiInf, 0, 0, beta, 1, CreepBasis.Unknown);
        var used = Math.Clamp(qp, 0, m0Ed);
        var phiEf = EffectiveCreep(phiInf, used, m0Ed);
        return new CreepReading(phiInf, used / m0Ed, phiEf, beta, Kphi(fckMpa, lambda, phiEf), CreepBasis.Ratio);
    }
}
