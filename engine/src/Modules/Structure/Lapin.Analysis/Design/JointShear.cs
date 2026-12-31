namespace Lapin.Analysis.Design;

/// <summary>
/// The shear at the joint between concretes cast at different times (EN 1992-1-1 6.2.5; the Código Estructural's Anejo 19
/// 6.2.5): vEdi = β VEd/(z bi) (eq. 6.24) against vRdi = c fctd + μ σn + ρ fyd (μ sin α + cos α) ≤ 0.5 ν fcd (eq. 6.25), with
/// 6.2.5(2)'s c and μ for the four surfaces. Stresses in kN/m², ρ = As/Ai, σn positive in compression. c comes whole from
/// <see cref="Coefficients"/>: halving it under fatigue or dynamic loads (6.2.5(5)) is the caller's.
/// </summary>
public static class JointShear
{
    /// <summary>6.2.5(2)'s surfaces, from the smoothest.</summary>
    public static readonly string[] Surfaces = ["verySmooth", "smooth", "rough", "indented"];

    /// <summary>A surface's c and μ. A very smooth one's c is a range, 0.025 to 0.10, whose lower bound is taken.</summary>
    public static (double C, double Mu) Coefficients(string surface) => surface switch
    {
        "verySmooth" => (0.025, 0.5),
        "smooth" => (0.2, 0.6),
        "rough" => (0.4, 0.7),
        "indented" => (0.5, 0.9),
        _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Not a surface of 6.2.5(2)."),
    };

    /// <summary>vEdi (eq. 6.24): β of the shear VEd (kN) over the lever arm z and the joint's width bi (m).</summary>
    public static double Stress(double vEd, double beta, double z, double bi) => beta * Math.Abs(vEd) / (z * bi);

    /// <summary>
    /// β of a joint in the compressed zone that holds only e of a block x deep: e/x, the Spanish guide's eq. 6.21; 1 when it holds
    /// the whole block, as where the block vanishes at a simple support.
    /// </summary>
    public static double CompressedShare(double e, double x) => x <= e ? 1 : e / x;

    /// <summary>vRdi's upper limit, 0.5 ν fcd (eq. 6.25), ν of 6.2.2(6).</summary>
    public static double Cap(ConcreteValues c) => 0.5 * ConcreteDesign.Nu1(c) * c.Fcd;

    /// <summary>c fctd, which a tension across the joint takes away (6.2.5(1)).</summary>
    public static double Cohesion((double C, double Mu) surface, ConcreteValues c, double sigmaN = 0) => sigmaN < 0 ? 0 : surface.C * c.Fctd * 1000;

    /// <summary>vRdi (eq. 6.25); α is the angle of the bars to the joint, in degrees.</summary>
    public static double Resistance((double C, double Mu) surface, double rho, ConcreteValues c, double sigmaN = 0, double alpha = 90)
    {
        var (sin, cos) = Math.SinCos(alpha * Math.PI / 180);
        var v = Cohesion(surface, c, sigmaN) + surface.Mu * Math.Min(sigmaN, 0.6 * c.Fcd) + rho * c.Fyd * (surface.Mu * sin + cos);
        return Math.Clamp(v, 0, Cap(c));
    }

    /// <summary>The ρ of bars at 90° that brings vRdi up to a stress, with no σn; whether the stress is over the cap is not looked at.</summary>
    public static double RequiredRatio(double stress, (double C, double Mu) surface, ConcreteValues c) =>
        Math.Max(0, (stress - Cohesion(surface, c)) / (surface.Mu * c.Fyd));
}
