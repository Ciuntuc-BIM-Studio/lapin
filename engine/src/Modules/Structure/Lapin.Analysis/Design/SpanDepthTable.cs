namespace Lapin.Analysis.Design;

/// <summary>
/// A table of L/d values under which a member needs no deflection calculation, as the guide of Spain prints it (Table 7.2.2.a, page 114,
/// §7.2.2 "Casos en los que se pueden omitir los cálculos"): a beam column at ρ = 1.5 % and a slab column at ρ = 0.5 % over the four
/// one-way systems, and the rows of a two-way slab by what it rests on. The values are printed whole numbers, not eq. 7.16's: the beam
/// column is not K × 14 (14, 18, 20 and 6 where K × 14 is 14, 18.2, 21 and 5.6). The guide uses it to pre-size a depth.
/// </summary>
/// <param name="BeamRho">The steel ratio the beam column is drawn at (0.015).</param>
/// <param name="SlabRho">The steel ratio the slab column is drawn at (0.005).</param>
/// <param name="Beam">The beam column by system: simple, end, interior, cantilever.</param>
/// <param name="Slab">The slab column by system: simple, end, interior, cantilever.</param>
/// <param name="TwoWayRows">The two-way slab's values: on columns (exterior, interior panel), on beams (exterior, interior panel).</param>
/// <param name="BeamsMinRatio">A slab on beams reads its own rows only where Lmin/Lmax is over this (0.7).</param>
public sealed record SpanDepthTable(double BeamRho, double SlabRho, IReadOnlyList<int> Beam, IReadOnlyList<int> Slab,
    IReadOnlyList<int> TwoWayRows, double BeamsMinRatio)
{
    /// <summary>Spain's Table 7.2.2.a, the beam and slab columns and the two-way rows (the guide's (**) values).</summary>
    public static readonly SpanDepthTable Spain = new(0.015, 0.005, [14, 18, 20, 6], [20, 26, 30, 8], [21, 24, 30, 34], 0.7);

    static int Index(string system) => system switch { "end" => 1, "interior" => 2, "cantilever" => 3, _ => 0 };

    /// <summary>The printed L/d of a one-way system (its key, as <see cref="ConcreteNdp.KOf"/> reads it; an unknown one is a simple span) in the "slab" or the "beam" column.</summary>
    public int OneWay(string system, string kind) => (kind == "slab" ? Slab : Beam)[Index(system)];

    /// <summary>
    /// The printed L/d of a two-way slab on "columns" or on "beams" at an "exterior" or an "interior" panel; null where the table prints none,
    /// a slab on beams whose Lmin/Lmax is not over <see cref="BeamsMinRatio"/>.
    /// </summary>
    public int? TwoWay(string supports, string panel, double lmin, double lmax)
    {
        var onBeams = supports == "beams";
        if (onBeams && lmin / lmax <= BeamsMinRatio) return null;
        return TwoWayRows[(onBeams ? 2 : 0) + (panel == "interior" ? 1 : 0)];
    }

    /// <summary>
    /// The table's L/d for a one-way member whose steel is at ratio ρ: the slab column up to <see cref="SlabRho"/>, the beam column up
    /// to <see cref="BeamRho"/>, none above, since a column's value holds for no more steel than it was drawn at. Null too for a system
    /// that is not one of the four one-way ones.
    /// </summary>
    public int? Reading(string? system, double rho)
    {
        if (system is not ("simple" or "end" or "interior" or "cantilever")) return null;
        const double tolerance = 1e-9;
        return rho <= SlabRho + tolerance ? OneWay(system, "slab") : rho <= BeamRho + tolerance ? OneWay(system, "beam") : null;
    }
}
