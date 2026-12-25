namespace Lapin.Analysis.Design;

/// <summary>
/// The largest bar and the largest spacing that keep a crack width without calculating it, as the guide of Spain prints them
/// (Tables 7.1.3.a and 7.1.3.b, page 108, §7.1.3; the Código Estructural's A19.7.2 and A19.7.3): by the steel's stress under the
/// quasi-permanent combination (N/mm²) and by wk (mm). A dash in the table is null. The tables print no rule between two rows, so
/// the lookups by exact stress and width refuse any other, and the crack check reads the row at or above a stress
/// (<see cref="DiameterRow"/>, <see cref="SpacingRow"/>).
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

    /// <summary>Whether the tables print a column for wk (mm); a width they do not print has no reading.</summary>
    public bool HasWidth(double wk) => At(Widths, wk) >= 0;

    /// <summary>
    /// The row of Table 7.1.3.a that reads σs (N/mm²): the first row at or above it. Both limits fall as the stress rises, so the row
    /// above is the safe one; the guide prints no rule between two rows, so this reading is Lapin's. Null above the table's last row.
    /// </summary>
    public double? DiameterRow(double sigmaS) => RowAtOrAbove(DiameterStresses, sigmaS);

    /// <summary>The row of Table 7.1.3.b that reads σs (N/mm²): the first row at or above it, as <see cref="DiameterRow"/>. Null above 360.</summary>
    public double? SpacingRow(double sigmaS) => RowAtOrAbove(SpacingStresses, sigmaS);

    /// <summary>
    /// What the tables allow n bars of φ (mm) between the links at σs (N/mm²) for wk (mm), which the tables must print (<see cref="HasWidth"/>).
    /// The bars' centres run across width (mm) in n − 1 spaces. The utilisation is the lower of the two limits the tables give,
    /// since the guide lets either table be used; it is null where neither gives one: a dash, no row for σs, fewer than two bars for
    /// the spacing, or bars that do not fit one layer.
    /// </summary>
    public BarReading ReadBars(double sigmaS, double phi, int bars, double width, double wk)
    {
        var rowD = DiameterRow(sigmaS);
        var rowS = SpacingRow(sigmaS);
        double? phiMax = rowD is { } d ? MaxBarDiameter(d, wk) : null;
        double? sMax = rowS is { } s ? MaxSpacing(s, wk) : null;
        double? spacing = bars >= 2 ? (width - phi) / (bars - 1) : null;
        var options = new List<double>();
        if (phiMax is { } pm) options.Add(phi / pm);
        if (spacing is > 0 && sMax is { } sm) options.Add(spacing.Value / sm);
        return new BarReading(sigmaS, rowD, phiMax, rowS, sMax, spacing, options.Count == 0 ? null : options.Min());
    }

    /// <summary>The tables' reading of one face's bars: the rows that read σs, each table's limit, the spacing between centres and the utilisation.</summary>
    public sealed record BarReading(double Sigma, double? DiameterRow, double? PhiMax, double? SpacingRow, double? SpacingMax, double? Spacing, double? Utilisation);

    static double? RowAtOrAbove(IReadOnlyList<double> stresses, double sigmaS) =>
        stresses.Cast<double?>().FirstOrDefault(s => s >= sigmaS - 1e-9);

    static int At(IReadOnlyList<double> list, double v)
    {
        for (var i = 0; i < list.Count; i++)
            if (Math.Abs(list[i] - v) < 1e-9) return i;
        return -1;
    }

    int? Read(string table, IReadOnlyList<double> stresses, IReadOnlyList<IReadOnlyList<int?>> rows, double sigmaS, double wk)
    {
        var (row, column) = (At(stresses, sigmaS), At(Widths, wk));
        if (row < 0 || column < 0)
            throw new ArgumentOutOfRangeException(nameof(sigmaS), $"Table {table} prints no value for σs = {sigmaS} N/mm² and wk = {wk} mm.");
        return rows[row][column];
    }
}
