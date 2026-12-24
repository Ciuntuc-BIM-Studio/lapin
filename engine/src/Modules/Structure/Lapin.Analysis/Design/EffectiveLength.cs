namespace Lapin.Analysis.Design;

/// <summary>
/// A compression member's effective length from the restraint its ends get (EN 1992-1-1 5.8.3.2(3)): k1 and k2 are the relative
/// flexibilities (θ/M)(EI/l) of the two ends' rotational restraints, 0 rigid and ∞ free to rotate.
/// </summary>
public static class EffectiveLength
{
    /// <summary>The least k 5.8.3.2(3) recommends: a fully fixed end is rarely found in practice.</summary>
    public const double MinK = 0.1;

    /// <summary>A braced member, eq. 5.15.</summary>
    public static double Braced(double l, double k1, double k2) => 0.5 * l * Math.Sqrt((1 + Term(k1)) * (1 + Term(k2)));

    static double Term(double k) => double.IsPositiveInfinity(k) ? 1 : k / (0.45 + k);

    /// <summary>An unbraced member, eq. 5.16; ∞ when both ends are free to rotate (a mechanism).</summary>
    public static double Unbraced(double l, double k1, double k2)
    {
        if (double.IsPositiveInfinity(k1) && double.IsPositiveInfinity(k2)) return double.PositiveInfinity;
        // k1 k2/(k1 + k2), by its limit where one end is free to rotate.
        var series = double.IsPositiveInfinity(k1) ? k2 : double.IsPositiveInfinity(k2) ? k1 : k1 + k2 > 0 ? k1 * k2 / (k1 + k2) : 0;
        static double Of(double k) => double.IsPositiveInfinity(k) ? 1 : k / (1 + k);
        return l * Math.Max(Math.Sqrt(1 + 10 * series), (1 + Of(k1)) * (1 + Of(k2)));
    }
}
