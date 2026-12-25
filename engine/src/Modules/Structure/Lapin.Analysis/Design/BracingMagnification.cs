namespace Lapin.Analysis.Design;

/// <summary>
/// EN 1992-1-1 5.8.7.3, the moment magnification of a member in a bracing system: the first-order moment M0Ed is magnified by
/// f = 1 / (1 − NEd/NB), with the Euler load NB = π²·EI/(1.12·l)², where EI = Kc·Ecd·Ic. The 1.12 is the effective length
/// factor the JRC worked example uses on pages 85-86 (eqs. 3.43-3.45); the clause's own EI is taken as the example takes it.
/// </summary>
public static class BracingMagnification
{
    /// <summary>The effective length factor of the worked example: l0 = 1.12·l in NB = π²EI/l0².</summary>
    public const double EffectiveLengthFactor = 1.12;

    /// <summary>The factor above which the magnification is not allowed: f ≤ 1.1 is the worked example's test (eq. 3.44, NEd/NB ≤ 0.091).</summary>
    public const double FactorLimit = 1.1;

    /// <summary>NEd/NB and the magnification factor f.</summary>
    public readonly record struct Result(double Ratio, double F);

    /// <summary>
    /// The ratio NEd/NB and f = 1/(1 − NEd/NB). A ratio of 1 or more means the member buckles under NEd; f is then infinite.
    /// </summary>
    /// <param name="ned">The axial force NEd (kN).</param>
    /// <param name="ecm">The concrete's secant modulus Ecm (kN/m²).</param>
    /// <param name="lambdaCE">The modulus factor λcE, which turns Ecm into Ecd = Ecm/λcE.</param>
    /// <param name="kc">Kc, the stiffness factor of EI (use 1 where the example does; the example's EI takes none).</param>
    /// <param name="inertia">The section's second moment Ic (m⁴).</param>
    /// <param name="height">The member's length l (m).</param>
    public static Result Factor(double ned, double ecm, double lambdaCE, double kc, double inertia, double height)
    {
        var ei = kc * ecm / lambdaCE * inertia;
        var effectiveLength = EffectiveLengthFactor * height;
        var nb = Math.PI * Math.PI * ei / (effectiveLength * effectiveLength);
        var ratio = ned / nb;
        return new Result(ratio, ratio < 1 ? 1 / (1 - ratio) : double.PositiveInfinity);
    }
}
