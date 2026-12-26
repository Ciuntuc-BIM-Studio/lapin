namespace Lapin.Analysis.Design;

/// <summary>
/// The largest bar and the largest spacing that keep a crack width without calculating it, as the guide of Spain prints them
/// (Tables 7.1.3.a and 7.1.3.b, page 108, §7.1.3; the Código Estructural's A19.7.2 and A19.7.3): by the steel's stress under the
/// quasi-permanent combination (N/mm²) and by wk (mm). A dash in the table is null. Neither text says how to read between two rows,
/// so no rule is taken: a stress or a width the table has no row or column for is refused.
/// </summary>
/// <param name="Widths">The columns of both tables, wk in mm.</param>
/// <param name="DiameterStresses">The rows of Table 7.1.3.a, σs.</param>
/// <param name="Diameters">Table 7.1.3.a's largest bar (mm): a row for each stress, a value for each width.</param>
/// <param name="SpacingStresses">The rows of Table 7.1.3.b, σs (they stop at a lower stress than the diameters').</param>
/// <param name="Spacings">Table 7.1.3.b's largest spacing (mm), laid out as the diameters.</param>
public sealed record CrackControlTables(IReadOnlyList<double> Widths,
    IReadOnlyList<double> DiameterStresses, IReadOnlyList<IReadOnlyList<int?>> Diameters,
    IReadOnlyList<double> SpacingStresses, IReadOnlyList<IReadOnlyList<int?>> Spacings)
{
    public static readonly CrackControlTables Spain = new(
        [0.4, 0.3, 0.2],
        [160, 200, 240, 280, 320, 360, 400, 450],
        [[40, 32, 25], [32, 25, 16], [20, 16, 12], [16, 12, 8], [12, 10, 6], [10, 8, 5], [8, 6, 4], [6, 5, null]],
        [160, 200, 240, 280, 320, 360],
        [[300, 300, 200], [300, 250, 150], [250, 200, 100], [200, 150, 50], [150, 100, null], [100, 50, null]]);

    /// <summary>The largest bar (mm) at σs (N/mm²) for wk (mm), Table 7.1.3.a.</summary>
    public int? MaxBarDiameter(double sigmaS, double wk) => Read("7.1.3.a", DiameterStresses, Diameters, sigmaS, wk);

    /// <summary>The largest spacing (mm) between bars at σs (N/mm²) for wk (mm), Table 7.1.3.b.</summary>
    public int? MaxSpacing(double sigmaS, double wk) => Read("7.1.3.b", SpacingStresses, Spacings, sigmaS, wk);

    int? Read(string table, IReadOnlyList<double> stresses, IReadOnlyList<IReadOnlyList<int?>> rows, double sigmaS, double wk)
    {
        static int At(IReadOnlyList<double> list, double v)
        {
            for (var i = 0; i < list.Count; i++)
                if (Math.Abs(list[i] - v) < 1e-9) return i;
            return -1;
        }
        var (row, column) = (At(stresses, sigmaS), At(Widths, wk));
        if (row < 0 || column < 0)
            throw new ArgumentOutOfRangeException(nameof(sigmaS), $"Table {table} prints no value for σs = {sigmaS} N/mm² and wk = {wk} mm.");
        return rows[row][column];
    }
}
