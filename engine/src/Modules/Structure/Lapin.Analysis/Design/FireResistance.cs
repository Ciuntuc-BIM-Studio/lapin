using System.Globalization;

namespace Lapin.Analysis.Design;

/// <summary>
/// A protective layer whose thickness counts as extra concrete in a fire (Spain's guide to the Código Estructural, §4.2.5-4.2.6).
/// </summary>
public enum FireLayer
{
    /// <summary>A gypsum plaster coat: 1.8 times its thickness of concrete.</summary>
    GypsumPlaster,
    /// <summary>A ceramic infill piece of a joist floor: twice its thickness of concrete.</summary>
    CeramicInfill,
}

/// <summary>
/// The tabulated method of fire resistance for reinforced concrete members (GitHub #120): a member's size and the distance from
/// its exposed faces to the axis of its bars, a, checked against a table by the resistance R in minutes (REI where the member
/// also separates). Two sources, both printed tables of numbers, which the code reads as printed.
/// <para>
/// The guide: <i>Guía de aplicación del Código Estructural a la edificación. Hormigón armado</i> (2025), §4.2, copies the Código
/// Técnico's DB SI, Anexo C: Table 4.2.1.a for columns and walls, 4.2.2.a for beams, 4.2.3.a for solid slabs and 4.2.4.a for
/// ribbed slabs, with the rules of 4.2.1-4.2.6 about steel at the supports and about the equivalent thickness of finishes. They
/// ask the least size and the least <i>equivalent</i> axis distance a_m, the mean of the bars' distances less 10 mm for a corner
/// bar and 5 mm for any other (page 46). The Código Estructural's Anejo 20 (EN 1992-1-2) has other, more detailed tables for beams
/// and slabs (A20.5.5 to A20.5.11, which depend on the load level); the guide says so (page 45) and the code follows the guide.
/// </para>
/// <para>
/// Anejo 20: Tables A20.5.2a and A20.5.2b (columns, Methods A and B) and A20.5.4 (load-bearing walls), the tables a column or a
/// wall that carries its load is read in when the guide's single-column table is not enough: they ask the load level μfi (Method
/// A) or n and the mechanical ratio ω (Method B). They are EN 1992-1-2 Tables 5.2a, 5.2b and 5.4 as the BOE prints them. EN
/// 1992-1-2's Annex C (columns by zones, for e/b above 0.25 or a slender column) is not in the Código Estructural, whose
/// Apéndice C says it sets no criteria for the buckling of columns in a fire, and is not here.
/// </para>
/// <para>
/// The design run reads a column in Table 4.2.1.a and in Methods A and B and keeps the one that asks least, never under the
/// 250 mm of a column cast in place (note 2 of the table); a wall in Table 4.2.1.a as exposed on both faces; a solid slab in
/// Table 4.2.3.a's one-way column; a one-way ribbed floor as a beam (4.2.5) and a waffle in Table 4.2.4.a; and lays out a
/// continuous beam's negative bars from R 90. Table A20.5.4 (a wall by its load level) is here and not read by the run, which
/// has no resistance of a slender wall to take μfi against.
/// </para>
/// <para>
/// Left out: the isotherm method (Anejo 20 Apéndice B), Table A20.5.2a's equation (5.7) for values the table does not print, the
/// reading of a wall exposed on one face, the width of a tapered beam read at the tension steel's height, the four supported edges
/// of a two-way slab (Anejo 20 asks it, the guide does not), finishes and ceramic infill as equivalent concrete (4.2.6), and the
/// protective layers by test (UNE ENV 13381-3).
/// </para>
/// </summary>
public static class FireResistance
{
    /// <summary>The resistances the tables print, in minutes; a requirement between two takes the next one up.</summary>
    public static readonly int[] Ratings = [30, 60, 90, 120, 180, 240];

    /// <summary>The key of the design check this method makes.</summary>
    public const string CheckKey = "concrete.fire";

    /// <summary>The key of the row that lays out a continuous beam's negative bars.</summary>
    public const string NegativeCheckKey = "concrete.fireNegatives";

    // The table's row for a resistance: the first that reaches it; none above R 240 or for a requirement of nothing.
    static int RowOf(int r) => r <= 0 || r > Ratings[^1] ? -1 : Array.FindIndex(Ratings, x => x >= r);

    // "150/30 200/25*" is the pairs (150, 30) and (200, 25); "-" and "(1)" are a cell the table leaves empty; a star after a pair
    // (the cover of Anejo 19 will normally govern) or two (at least 8 bars, Table A20.5.2a) is kept as a flag.
    static (double B, double A, bool Star, bool Bars)[] Pairs(string cell)
    {
        if (cell is "-" or "(1)") return [];
        return cell.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p =>
        {
            var plain = p.TrimEnd('*');
            var stars = p.Length - plain.Length;
            var ab = plain.Split('/');
            return (double.Parse(ab[0], CultureInfo.InvariantCulture), double.Parse(ab[1], CultureInfo.InvariantCulture), stars == 1, stars == 2);
        }).ToArray();
    }

    // A cell's axis distance for a width: none under the first pair, the last pair's above its width, linear between two; at a printed width, that pair alone (its bar-count flag, not the next pair's).
    static (double A, bool Bars)? AtWidth((double B, double A, bool Star, bool Bars)[] cell, double b)
    {
        if (cell.Length == 0 || b < cell[0].B - 1e-9) return null;
        for (var i = 1; i < cell.Length; i++)
            if (b < cell[i].B)
            {
                var t = (b - cell[i - 1].B) / (cell[i].B - cell[i - 1].B);
                if (t < 1e-9) return (cell[i - 1].A, cell[i - 1].Bars);
                return (cell[i - 1].A + t * (cell[i].A - cell[i - 1].A), cell[i - 1].Bars || cell[i].Bars);
            }
        return (cell[^1].A, cell[^1].Bars);
    }

    // The two grid points a value falls between (clamped to the grid at its low end, none above its high end) and the weight of the upper; a value on a grid point is that point alone, so a neighbouring cell it does not read never has to exist.
    static (int Low, int High, double T)? Between(double[] grid, double v, bool clampLow)
    {
        if (v > grid[^1] + 1e-9) return null;
        for (var i = 0; i < grid.Length; i++)
            if (Math.Abs(v - grid[i]) <= 1e-9) return (i, i, 0);
        if (v < grid[0]) return clampLow ? (0, 0, 0) : null;
        for (var i = 1; i < grid.Length; i++)
            if (v < grid[i]) return (i - 1, i, (v - grid[i - 1]) / (grid[i] - grid[i - 1]));
        return (grid.Length - 1, grid.Length - 1, 0);
    }

    // ── The mean axis distance a_m (guide page 46, CTE DB SI C.2.1) ──

    /// <summary>The reduction of a corner bar's axis distance in a_m (mm).</summary>
    public const double CornerReduction = 10;
    /// <summary>The reduction of any other bar's axis distance in a_m (mm).</summary>
    public const double OtherReduction = 5;

    /// <summary>a_m (mm): the mean of the bars' axis distances (mm) less 10 mm for a corner bar and 5 mm for any other.</summary>
    public static double MeanAxisDistance(IReadOnlyList<(double Axis, bool Corner)> bars) =>
        bars.Count == 0 ? 0 : bars.Average(b => b.Axis - (b.Corner ? CornerReduction : OtherReduction));

    /// <summary>The mean of the reductions (mm) for a layout of corner bars and other bars.</summary>
    public static double MeanCorrection(int corners, int others) => corners + others == 0 ? 0 : (CornerReduction * corners + OtherReduction * others) / (corners + others);

    /// <summary>
    /// The cover to the links (mm) that gives a bar layout the axis distance a table asks: the bars' axis lies a_m plus the mean
    /// reduction from the face, and the cover is that less the link and half the bar. The fire's term of §1.3.1's c_min.
    /// </summary>
    public static double CoverToLinks(double requiredAm, double meanCorrection, double bar, double link) => requiredAm + meanCorrection - link - bar / 2;

    // ── Columns and walls: guide Table 4.2.1.a (CTE DB SI C.2.2), b_min / a_m by R ──

    static readonly (double B, double A)[] Columns = [(150, 15), (200, 20), (250, 30), (250, 40), (350, 45), (400, 50)];
    static readonly (double B, double A)[] WallsOneFace = [(100, 15), (120, 15), (140, 20), (160, 25), (200, 40), (250, 50)];
    static readonly (double B, double A)[] WallsBothFaces = [(120, 15), (140, 15), (160, 25), (180, 35), (250, 45), (300, 50)];

    /// <summary>Table 4.2.1.a: whether a column exposed on three or four faces, of this lesser side (mm) and a_m (mm), holds the R.</summary>
    public static bool ColumnMeets(int r, double bMin, double am) => Meets(Columns, r, bMin, am);

    /// <summary>Table 4.2.1.a: whether a load-bearing wall of this thickness (mm) and a_m (mm) holds the R, exposed on both faces or on one.</summary>
    public static bool WallMeets(int r, double thickness, double am, bool bothFaces) => Meets(bothFaces ? WallsBothFaces : WallsOneFace, r, thickness, am);

    static bool Meets((double B, double A)[] rows, int r, double b, double am) =>
        RowOf(r) is var i && i >= 0 && b >= rows[i].B - 1e-9 && am >= rows[i].A - 1e-9;

    /// <summary>Clause 4.2.1: whether a column's steel is to be spread over all its faces, above R 90 and over 2 % of the concrete (areas in one unit).</summary>
    public static bool BarsOnAllFaces(int r, double steelArea, double concreteArea) => r > 90 && steelArea > 0.02 * concreteArea;

    // ── Beams on three faces: Table 4.2.2.a, four options of b_min / a_m and the least web b_0,min by R ──

    static readonly string[] BeamOptions = ["80/20 120/15 200/10 -", "100/30 150/25 200/20 -", "150/40 200/35 250/30 400/25", "200/50 250/45 300/40 500/35", "300/75 350/65 400/60 600/50", "400/75 500/70 700/60 -"];
    static readonly double[] BeamWeb = [80, 100, 100, 120, 140, 160];

    /// <summary>
    /// Table 4.2.2.a: the first of the R's four options (1 to 4) whose b_min and a_m the beam holds and whose web is at least b_0,min,
    /// 0 if none does. A beam exposed on every face (<paramref name="fourFacesArea"/>, mm²) must also have an area of 2 b_min² of
    /// the option, which a wider option can fail.
    /// </summary>
    public static int BeamOption(int r, double b, double am, double web, double? fourFacesArea = null)
    {
        var i = RowOf(r);
        if (i < 0) return 0;
        if (web < BeamWeb[i] - 1e-9) return 0;
        var options = BeamOptions[i].Split(' ');
        for (var k = 0; k < options.Length; k++)
        {
            var pairs = Pairs(options[k]);
            if (pairs.Length != 1) continue;
            var o = pairs[0];
            if (b >= o.B - 1e-9 && am >= o.A - 1e-9 && (fourFacesArea is not { } area || area >= 2 * o.B * o.B - 1e-6)) return k + 1;
        }
        return 0;
    }

    /// <summary>Table 4.2.1.a: the least side and the least a_m (mm) a column exposed on three or four faces asks of R, none above R 240.</summary>
    public static (double B, double A)? ColumnLeast(int r) => RowOf(r) is var i && i >= 0 ? Columns[i] : null;

    /// <summary>
    /// Table 4.2.2.a: how far a beam on three faces is from the table, its width and a_m (mm) against the R's option that asks the
    /// least of them, the web against b_0,min. Up to 1 the beam holds R; above, it does not. None above R 240.
    /// </summary>
    public static (int Option, double Utilisation, double B, double A)? BeamUse(int r, double b, double am, double web)
    {
        var i = RowOf(r);
        if (i < 0) return null;
        (int Option, double U, double B, double A)? best = null;
        var options = BeamOptions[i].Split(' ');
        for (var k = 0; k < options.Length; k++)
        {
            var pairs = Pairs(options[k]);
            if (pairs.Length != 1) continue;
            var u = Math.Max(pairs[0].B / b, pairs[0].A / am);
            if (best is not { } cur || u < cur.U) best = (k + 1, u, pairs[0].B, pairs[0].A);
        }
        if (best is not { } o) return null;
        return (o.Option, Math.Max(o.U, BeamWeb[i] / web), o.B, o.A);
    }

    /// <summary>The least side (mm) of a column cast in place, note 2 of Table 4.2.1.a (EHE). The model has no precast columns.</summary>
    public const double CastInPlaceColumnLeast = 250;

    /// <summary>ηfi, the load a fire's situation takes of the design's (EN 1992-1-2 2.4.2(3), the recommended simplification): the recommended profile's.</summary>
    public const double FireLoadFactor = 0.7;

    /// <summary>
    /// Whether the concrete profile reads the CTE DB SI tables Lapin holds (Spain's <c>es</c>). Other profiles read EN 1992-1-2's own
    /// tables where Lapin has them (Methods A and B for columns, Table 5.4 for walls) and leave the rest not verified.
    /// </summary>
    static bool Cte(ConcreteValues c) => c.Ndp.FireTablesCte;

    /// <summary>The row of a member whose EN 1992-1-2 tables are not in Lapin: not verified, saying which tables and why.</summary>
    static Check NotHeld(int r, string member, string tables) =>
        new(CheckKey, RowName(r), $"EN 1992-1-2 {tables}", 0, [new("R", r, "min")],
            $"{member}: EN 1992-1-2's {tables} are not in Lapin yet, and the tabulated data it holds for this member (CTE DB SI) are read under the es concrete profile only. Not verified.", false);

    static string Num(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    static string RowName(int r) => $"Fire resistance R {r}";

    const string DurabilityCover = "Durability may ask a larger cover.";

    /// <summary>
    /// The design row of a rectangular concrete beam or column for the resistance R (minutes): its least size and a_m against Table
    /// 4.2.1.a (a column, three or four faces exposed) or 4.2.2.a (a beam, three faces, the slab on the fourth). A column is also read
    /// by Anejo 20's Methods A and B when its <paramref name="sets"/> are given. The bars are not laid out in the model, so a_m is
    /// every bar's axis distance, cover plus link plus half a bar, less the corner and other reductions of a bar count taken from the
    /// steel (<paramref name="barsArea"/>, m²: provided, else required): four corner bars and the rest for a column, the two corner
    /// bars of the tension face and the rest for a beam.
    /// </summary>
    public static Check Member(ConcreteMember m, int r, double barsArea, IReadOnlyList<ForceSet>? sets = null)
    {
        var c = m.C;
        var corners = m.Column ? 4 : 2;
        var area = Math.PI * c.Bar * c.Bar / 4;
        var count = Math.Max(corners, double.IsFinite(barsArea) && area > 0 ? (int)Math.Ceiling(barsArea / area - 1e-9) : 0);
        var correction = MeanCorrection(corners, count - corners);
        var am = c.Edge * 1000 - correction;
        var bars = $"{count} bars, {corners} in the corners ({Num(correction)} mm off the axis distance of {Num(c.Edge * 1000)} mm)";
        if (m.Column) return Column(m, r, barsArea, count, am, bars, sets);
        if (!Cte(c)) return NotHeld(r, "A beam", "Tables 5.5 and 5.6");
        var b = m.B * 1000;
        const string clause = "CTE DB SI C.2.3, guide Table 4.2.2.a";
        if (BeamUse(r, b, am, b) is not { } beam)
            return new Check(CheckKey, RowName(r), clause, 0, [new("R", r, "min")], "Table 4.2.2.a stops at R 240: not verified.", false);
        return new Check(CheckKey, RowName(r), clause, beam.Utilisation,
            [new("R", r, "min"), new("b", b, "mm"), new("a_m", am, "mm"), new("b min", beam.B, "mm"), new("a_m min", beam.A, "mm"), new("option", beam.Option, "")],
            $"Exposed on three faces, option {beam.Option}; the tension bars, {bars}. {DurabilityCover}");
    }

    static Check Column(ConcreteMember m, int r, double barsArea, int count, double am, string bars, IReadOnlyList<ForceSet>? sets)
    {
        var cte = Cte(m.C);
        var table = cte ? "CTE DB SI C.2.2, guide Table 4.2.1.a" : "EN 1992-1-2 5.3";
        if (ColumnLeast(r) is not { } col)
            return new Check(CheckKey, RowName(r), table, 0, [new("R", r, "min")], cte ? "Table 4.2.1.a stops at R 240: not verified." : "The tables stop at R 240: not verified.", false);
        var b = Math.Min(m.B, m.H) * 1000;
        var a = m.C.Edge * 1000;
        // Under a profile other than es only Methods A and B (EN 1992-1-2 Tables 5.2a and 5.2b) are read: Table 4.2.1.a and the
        // 250 mm least side of a column cast in place are CTE DB SI's and EHE's.
        var best = cte ? (Utilisation: Math.Max(col.B / b, col.A / am), Clause: table, By: "Table 4.2.1.a") : (Utilisation: double.PositiveInfinity, Clause: table, By: "");
        var values = cte
            ? new List<Shown> { new("R", r, "min"), new("b", b, "mm"), new("a_m", am, "mm"), new("b min", col.B, "mm"), new("a_m min", col.A, "mm") }
            : new List<Shown> { new("R", r, "min"), new("b", b, "mm") };
        var methods = "";
        if (sets != null)
        {
            var read = ReadColumn(m, r, barsArea, count, sets);
            if (read.N > 0)
            {
                values.AddRange([new("a", a, "mm"), new("n", read.N, ""), new("ω", read.Omega, ""), new("e", read.E, "mm"), new("l0,fi", read.L0Fi / 1000, "m"), new("λfi", read.Lambda, "")]);
                if (read.MuFi is { } muFi) values.Add(new("μfi", muFi, ""));
            }
            string Say(string name, string sheet, double? axis, string? not)
            {
                if (axis is not { } need) return $" {name} not read: {not}.";
                values.Add(new($"a min ({name})", need, "mm"));
                var printed = cte ? sheet : sheet.Replace("A20.", "");
                if (need / a < best.Utilisation) best = (need / a, cte ? $"EN 1992-1-2 5.3, Anejo 20 Table {sheet}" : $"EN 1992-1-2 5.3, Table {printed}", $"{name} (Table {printed})");
                return $" {name} asks an axis distance of {Num(need)} mm.";
            }
            methods = Say("Method A", "A20.5.2a", read.AxisA, read.NotA) + Say("Method B", "A20.5.2b", read.AxisB, read.NotB)
                + $" In both, N0Ed,fi = {Num(m.C.Ndp.FireLoadFactor)} NEd of the non-seismic combinations (ηfi) and l0,fi is the buckling length at room temperature; μfi is against the axial resistance at the same eccentricity, second order in.";
        }
        if (!cte)
        {
            if (!double.IsFinite(best.Utilisation))
                return new Check(CheckKey, RowName(r), table, 0, values,
                    $"Neither Method A nor Method B of EN 1992-1-2 5.3 can be read for this column{(sets == null ? "" : ":")}{methods} Annex C and the column tables of CTE DB SI (read under the es profile) are not used here: not verified.", false);
            return new Check(CheckKey, RowName(r), best.Clause, best.Utilisation, values,
                $"Read by {best.By}, the reading that asks least; exposed on three or four faces; {bars}.{methods} {DurabilityCover}");
        }
        var side = CastInPlaceColumnLeast / b;
        var narrow = side > best.Utilisation;
        var every = BarsOnAllFaces(r, barsArea, m.Ac) ? " Over R 90 with more than 2 % of steel, the bars go on every face (4.2.1)." : "";
        return new Check(CheckKey, RowName(r), narrow ? table : best.Clause, Math.Max(side, best.Utilisation), values,
            (narrow ? $"The lesser side, {Num(b)} mm, against the 250 mm a column cast in place must have (Table 4.2.1.a, note 2). " : $"Read by {best.By}, the reading that asks least; cast in place, 250 mm is the least side (note 2). ")
            + $"Exposed on three or four faces; {bars}.{methods} {DurabilityCover}{every}");
    }

    /// <summary>What Methods A and B ask of a column (the axis distance in mm, or why not) and what they were read at; n is 0 when no combination compresses it, and μfi is null where Method A cannot be read at all.</summary>
    readonly record struct ColumnReading(double? MuFi, double N, double Omega, double E, double L0Fi, double Lambda, double? AxisA, string? NotA, double? AxisB, string? NotB);

    // The non-seismic ULS sets that compress the column; a method is read once, at the worst of them, and only within its limits for all.
    static ColumnReading ReadColumn(ConcreteMember m, int r, double barsArea, int count, IReadOnlyList<ForceSet> sets)
    {
        var c = m.C;
        var width = Math.Min(m.B, m.H) * 1000;
        var (acFcd, asFyd) = (m.Ac * c.Fcd, barsArea * c.Fyd);
        var omega = asFyd / acFcd;
        var l0 = Math.Max(m.L0Y, m.L0Z) * 1000;
        var lambda = Math.Max(Slenderness(m.L0Y, m.H), Slenderness(m.L0Z, m.B));
        var loads = sets.Where(f => !f.Seismic)
            .Select(f => (N: f.Sections.Max(s => -s.N), Strong: f.Sections.Max(s => Math.Abs(s.Mz)), Weak: f.Sections.Max(s => Math.Abs(s.My))))
            .Where(x => x.N > 0).Select(x => (x.N, Strong: x.Strong / x.N, Weak: x.Weak / x.N)).Distinct().ToList();
        if (loads.Count == 0)
            return new ColumnReading(null, 0, omega, 0, l0, lambda, null, "no combination compresses the column", null, "no combination compresses the column");
        // Only a load that no other matches in force and both eccentricities can govern: NRd falls as e grows, and the tables ask more of more load.
        var governing = loads.Where(x => !loads.Any(o => o != x && o.N >= x.N && o.Strong >= x.Strong && o.Weak >= x.Weak)).ToList();
        // The first-order eccentricity carries the imperfection l0/400, as the column's own check does (5.2(7)).
        var eStrong = (governing.Max(x => x.Strong) + m.L0Y / 400) * 1000;
        var eWeak = (governing.Max(x => x.Weak) + m.L0Z / 400) * 1000;
        var etaFi = c.Ndp.FireLoadFactor;
        var n = LoadLevel(etaFi * governing.Max(x => x.N), acFcd, asFyd);

        double? muFi = null, axisA = null, axisB = null;
        string? notA = null, notB = null;
        var eMax = c.Ndp.FireEccentricityMax;
        if (!MethodAValid(l0, eStrong, m.H * 1000, barsArea, m.Ac, eMax) || !MethodAValid(l0, eWeak, m.B * 1000, barsArea, m.Ac, eMax))
            notA = l0 > MethodAMaxEffectiveLength + 1e-9 ? "l0,fi is over 3 m" : barsArea >= 0.04 * m.Ac ? "the steel is 4 % of the concrete or more" : $"e is over {eMax.ToString("0.###", CultureInfo.InvariantCulture)} of the side";
        else
        {
            muFi = governing.Max(x => etaFi * x.N / ConcreteMembers.AxialResistance(m, barsArea, x.Strong, x.Weak));
            if (MethodA(r, width, muFi.Value) is not { } need)
                notA = muFi > 0.7 + 1e-9 ? "μfi is over 0.7" : "the table has no entry for this width and load level";
            else if (need.MinEightBars && count < 8)
                notA = $"its entry asks at least 8 bars and the steel makes {count}";
            else axisA = need.Axis;
        }

        if (!MethodBValid(eStrong, m.H * 1000, lambda) || !MethodBValid(eWeak, m.B * 1000, lambda))
            notB = lambda > 30 + 1e-9 ? "λfi is over 30" : "e is over 0.25 of the side or 100 mm";
        else if (MethodB(r, width, n, omega) is not { } axis)
            notB = "the table has no entry for this width, load level and ω";
        else axisB = axis;
        return new ColumnReading(muFi, n, omega, Math.Max(eStrong, eWeak), l0, lambda, axisA, notA, axisB, notB);
    }

    // A slab's and a wall's bars have no links outside them: their axis lies the cover and half a bar from the face.
    static double SurfaceAxis(ConcreteValues c, double reduction) => (c.Cover + c.Bar / 2) * 1000 - reduction;

    static string SurfaceBars(ConcreteValues c, double reduction) => $"a_m is the cover and half a bar, {Num((c.Cover + c.Bar / 2) * 1000)} mm, less {Num(reduction)} mm (guide page 46).";

    /// <summary>
    /// The row of a load-bearing concrete wall (thickness in m) for R: Table 4.2.1.a exposed on both faces, as the model does not say
    /// which faces the fire reaches.
    /// </summary>
    public static Check Wall(ConcreteValues c, int r, double thickness)
    {
        if (!Cte(c)) return EnWall(c, r, thickness);
        const string clause = "CTE DB SI C.2.2, guide Table 4.2.1.a";
        var i = RowOf(r);
        if (i < 0) return new Check(CheckKey, RowName(r), clause, 0, [new("R", r, "min")], "Table 4.2.1.a stops at R 240: not verified.", false);
        var (both, one) = (WallsBothFaces[i], WallsOneFace[i]);
        var (t, am) = (thickness * 1000, SurfaceAxis(c, OtherReduction));
        return new Check(CheckKey, RowName(r), clause, Math.Max(both.B / t, both.A / am),
            [new("R", r, "min"), new("t", t, "mm"), new("a_m", am, "mm"), new("t min", both.B, "mm"), new("a_m min", both.A, "mm")],
            $"Load bearing, taken exposed on both faces (on one face only the table asks {Num(one.B)} mm and a_m {Num(one.A)} mm, not read here). {SurfaceBars(c, OtherReduction)} {DurabilityCover}");
    }

    /// <summary>
    /// A load-bearing wall under a profile other than es: EN 1992-1-2 Table 5.4, exposed on both faces, at μfi = 0.7, the table's
    /// highest load level, since the run has no resistance of a slender wall to take μfi against; a the cover and half a bar.
    /// </summary>
    static Check EnWall(ConcreteValues c, int r, double thickness)
    {
        const string clause = "EN 1992-1-2 5.4.2, Table 5.4";
        if (WallAtLevel(r, 0.7, bothFaces: true) is not { } need)
            return new Check(CheckKey, RowName(r), clause, 0, [new("R", r, "min")], "The table stops at R 240: not verified.", false);
        var (t, a) = (thickness * 1000, SurfaceAxis(c, 0));
        return new Check(CheckKey, RowName(r), clause, Math.Max(need.Thickness / t, need.Axis / a),
            [new("R", r, "min"), new("t", t, "mm"), new("a", a, "mm"), new("t min", need.Thickness, "mm"), new("a min", need.Axis, "mm"), new("μfi", 0.7, "")],
            $"Load bearing, exposed on both faces, read at μfi = 0.7 (the table's highest; a lower load level asks less). a is the cover and half a bar, {Num(a)} mm. {DurabilityCover}");
    }

    /// <summary>
    /// The row of a solid concrete slab (thickness in m) for R: Table 4.2.3.a's one-way column, the strictest, as the model does not
    /// say which edges carry the panel; h_min as a floor that separates.
    /// </summary>
    public static Check SolidSlab(ConcreteValues c, int r, double thickness)
    {
        if (!Cte(c)) return NotHeld(r, "A solid slab", "Tables 5.8 and 5.9");
        const string clause = "CTE DB SI C.2.3.3, guide Table 4.2.3.a";
        var i = RowOf(r);
        if (i < 0) return new Check(CheckKey, RowName(r), clause, 0, [new("R", r, "min")], "Table 4.2.3.a stops at R 240: not verified.", false);
        var row = Slabs[i];
        var (h, am) = (thickness * 1000, SurfaceAxis(c, OtherReduction));
        return new Check(CheckKey, RowName(r), clause, Math.Max(row.H / h, row.One / am),
            [new("R", r, "min"), new("h", h, "mm"), new("a_m", am, "mm"), new("h min", row.H, "mm"), new("a_m min", row.One, "mm")],
            "The lower bars, read as bending one way, the table's strictest column (a panel carried on four sides may ask less). h_min is a floor's that separates (REI); finishes are not counted (4.2.6). "
            + $"{SurfaceBars(c, OtherReduction)} {DurabilityCover}{TopBars(r)}");
    }

    // What 4.2.3 and 4.2.4 ask of a slab's top bars from R 90; their lengths are not in the model.
    static string TopBars(int r) => r >= 90
        ? " From R 90 the top bars run 33 % of the span with 25 % of the support's (on point supports, 20 % of the support's over the whole span): not checked here."
        : "";

    /// <summary>
    /// The row of a ribbed floor (rib width and flange in m) for R: one way, the beam's table on three faces (4.2.5 sends a floor there
    /// unless its infill and lower finish are known, which they are not); both ways (waffle), Table 4.2.4.a. The flange is read as the
    /// floor that separates, h_min of the solid slabs'.
    /// </summary>
    public static Check RibbedFloor(ConcreteValues c, int r, double rib, double flange, bool twoWays)
    {
        if (!Cte(c)) return NotHeld(r, "A ribbed floor", twoWays ? "Tables 5.10 and 5.11" : "Tables 5.5 and 5.6, which a one-way rib is read in,");
        var clause = twoWays ? "CTE DB SI C.2.3.4, guide Table 4.2.4.a" : "CTE DB SI C.2.3.5, guide 4.2.5 and Table 4.2.2.a";
        var i = RowOf(r);
        if (i < 0) return new Check(CheckKey, RowName(r), clause, 0, [new("R", r, "min")], "The tables stop at R 240: not verified.", false);
        var (b, hf, am) = (rib * 1000, flange * 1000, SurfaceAxis(c, CornerReduction));
        var options = (twoWays ? RibOptions[i] : BeamOptions[i]).Split(' ');
        (int Option, double U, double B, double A)? best = null;
        for (var k = 0; k < options.Length; k++)
        {
            var pairs = Pairs(options[k]);
            if (pairs.Length != 1) continue;
            var u = Math.Max(pairs[0].B / b, pairs[0].A / am);
            if (best is not { } cur || u < cur.U) best = (k + 1, u, pairs[0].B, pairs[0].A);
        }
        var o = best!.Value;
        var hMin = Slabs[i].H;
        // A one-way rib is a beam, so its web is at least the beam table's b0,min.
        var web = twoWays ? 0 : BeamWeb[i] / b;
        return new Check(CheckKey, RowName(r), clause, Math.Max(Math.Max(o.U, web), hMin / hf),
            [new("R", r, "min"), new("rib", b, "mm"), new("flange", hf, "mm"), new("a_m", am, "mm"), new("b min", o.B, "mm"), new("a_m min", o.A, "mm"), new("h min", hMin, "mm"), new("option", o.Option, "")],
            (twoWays ? "The ribs both ways, " : "Read as a beam on three faces, as the floor's infill and lower finish are not known, ")
            + $"option {o.Option}; the flange against the h_min of a floor that separates (REI), finishes and infill not counted (4.2.6). {SurfaceBars(c, CornerReduction)} {DurabilityCover}{TopBars(r)}");
    }

    /// <summary>
    /// The row that lays out a continuous beam's negative bars from R 90 (4.2.2): how far they run and the least steel there, from
    /// the top steel the beam needs (<paramref name="supportSteel"/>, m²); null below R 90 or past the tables. The model holds no bar
    /// lengths, so it is not verified.
    /// </summary>
    public static Check? NegativeBars(int r, double span, double supportSteel, ConcreteValues? c = null)
    {
        if (c is { } values && !Cte(values)) return null;
        if (RowOf(r) < 0 || NegativeSteel(r, span, supportSteel) is not { } rule) return null;
        return new Check(NegativeCheckKey, $"Negative bars in a fire R {r}", "CTE DB SI C.2.3, guide 4.2.2", 0,
            [new("R", r, "min"), new("span", span, "m"), new("length", rule.Length, "m"), new("As support", supportSteel * 1e4, "cm²"), new("As min", rule.MinArea * 1e4, "cm²")],
            $"A continuous beam: the top bars run {Num(rule.Length * 1000)} mm (33 % of the span) from each support it continues over, at least {Num(rule.MinArea * 1e4)} cm² (25 % of the support's). "
            + "The model holds no bar lengths: lay them in the rebar module or on the drawings.", false);
    }

    /// <summary>Clauses 4.2.2 to 4.2.5: from R 90 a continuous member's negative steel runs to 33 % of the span with at least 25 % of the steel at the support.</summary>
    public static (double Length, double MinArea)? NegativeSteel(int r, double span, double supportSteel) => r >= 90 ? (0.33 * span, 0.25 * supportSteel) : null;

    /// <summary>Clauses 4.2.3 and 4.2.4: on point supports, from R 90, 20 % of the top steel over a support runs through the whole span.</summary>
    public static double TopSteelThroughSpan(int r, double topSteelOverSupport) => r >= 90 ? 0.2 * topSteelOverSupport : 0;

    // ── Solid slabs: Table 4.2.3.a, h_min and a_m for one-way bending, then for two ways with l_y/l_x up to 1.5 and from 1.5 to 2 ──

    static readonly (double H, double One, double Square, double Long)[] Slabs = [(60, 10, 10, 10), (80, 20, 10, 20), (100, 25, 15, 25), (120, 35, 20, 30), (150, 50, 30, 40), (175, 60, 50, 50)];

    /// <summary>
    /// Table 4.2.3.a: whether a solid slab of this thickness (mm) and a_m (mm) of its lower bars holds the REI. The thickness is asked
    /// only when the slab separates (<paramref name="separating"/>): for load bearing alone (R) the thickness of the design at room
    /// temperature is enough. <paramref name="lyOverLx"/> (l_y the longer span) is null for bending one way; a panel at or over 1.5
    /// reads the second two-way column (stricter, except at R 60) and one over 2 is a one-way slab.
    /// </summary>
    public static bool SlabMeets(int r, double h, double am, double? lyOverLx, bool separating)
    {
        var i = RowOf(r);
        if (i < 0) return false;
        var row = Slabs[i];
        var a = lyOverLx is not { } ratio || ratio > 2 ? row.One : ratio < 1.5 ? row.Square : row.Long;
        return am >= a - 1e-9 && (!separating || h >= row.H - 1e-9);
    }

    // ── Two-way ribbed slabs: Table 4.2.4.a, three options of b_min / a_m by R (h_min is the slab's, left out) ──

    static readonly string[] RibOptions = ["80/20 120/15 200/10", "100/30 150/25 200/20", "120/40 200/30 250/25", "160/50 250/40 300/35", "200/70 300/60 400/55", "250/90 350/75 500/70"];

    /// <summary>Table 4.2.4.a: the first of the R's three options (1 to 3) whose rib width (mm) and a_m (mm) the slab holds, 0 if none.</summary>
    public static int RibOption(int r, double rib, double am)
    {
        var i = RowOf(r);
        if (i < 0) return 0;
        var options = RibOptions[i].Split(' ');
        for (var k = 0; k < options.Length; k++)
        {
            var o = Pairs(options[k])[0];
            if (rib >= o.B - 1e-9 && am >= o.A - 1e-9) return k + 1;
        }
        return 0;
    }

    /// <summary>
    /// Clause 4.2.5: the table a one-way floor is read in: the solid slab's (4.2.3, "4.2.3.a") up to R 120 with ceramic or concrete
    /// infill and a lower finish, the beam's on three faces ("4.2.2.a") otherwise.
    /// </summary>
    public static string FloorTable(int r, bool ceramicOrConcreteInfill, bool lowerFinish) => r <= 120 && ceramicOrConcreteInfill && lowerFinish ? "4.2.3.a" : "4.2.2.a";

    /// <summary>
    /// Clause 4.2.6: the concrete (mm) a layer of this thickness counts as: gypsum plaster 1.8 times, a ceramic infill piece twice. A
    /// plaster on a ceiling counts only to R 120; above it, only a test can justify it (nothing here).
    /// </summary>
    public static double EquivalentConcrete(FireLayer layer, double thickness, int r, bool onCeiling) => layer switch
    {
        FireLayer.GypsumPlaster => onCeiling && r > 120 ? 0 : 1.8 * thickness,
        _ => 2 * thickness,
    };

    // ── Columns by Anejo 20 (EN 1992-1-2 5.3) ──

    /// <summary>EN 1992-1-2 5.3.2(2): the longest effective length in a fire for which Table A20.5.2a holds (mm).</summary>
    public const double MethodAMaxEffectiveLength = 3000;

    /// <summary>The first-order eccentricity in a fire, e = M0Ed,fi/N0Ed,fi (5.8b): mm for kN·m and kN.</summary>
    public static double Eccentricity(double m0EdFi, double n0EdFi) => m0EdFi / n0EdFi * 1000;

    /// <summary>The slenderness in a fire, λfi = l0,fi/i, with i = h/√12 for a rectangular section (5.8c; the same unit for both).</summary>
    public static double Slenderness(double l0Fi, double h) => l0Fi / (h / Math.Sqrt(12));

    // Table A20.5.2a, by R then μfi = 0.2, 0.5, 0.7 on more than one face and 0.7 on one face; "**" is at least 8 bars.
    static readonly string[][] MethodATable =
    [
        ["200/25", "200/25", "200/32 300/27", "155/25"],
        ["200/25", "200/36 300/31", "250/46 350/40", "155/25"],
        ["200/31 300/25", "300/45 400/38", "350/53 450/40**", "155/25"],
        ["250/40 350/35", "350/45** 450/40**", "350/57** 450/51**", "175/35"],
        ["350/45**", "350/63**", "450/70**", "230/55"],
        ["350/61**", "450/75**", "-", "295/70"],
    ];
    static readonly double[] MuGrid = [0.2, 0.5, 0.7];

    /// <summary>
    /// Table A20.5.2a (Method A): the axis distance (mm) a column of this width (mm) needs at this load level μfi = N0Ed,fi/NRd, and
    /// whether the table asks at least 8 bars for it; null when the table has no entry for the width or the level (over 0.7).
    /// Interpolated linearly between a table's pairs of width and axis distance and between its levels; μfi under 0.2 takes the
    /// 0.2 column. The column is exposed on more than one face unless <paramref name="oneFace"/>, which reads the table's last column
    /// (μfi 0.7). It is valid only within <see cref="MethodAValid"/>'s limits.
    /// </summary>
    public static (double Axis, bool MinEightBars)? MethodA(int r, double b, double muFi, bool oneFace = false)
    {
        var i = RowOf(r);
        if (i < 0) return null;
        var row = MethodATable[i];
        if (oneFace) return muFi > 0.7 + 1e-9 ? null : AtWidth(Pairs(row[3]), b);
        if (Between(MuGrid, muFi, true) is not { } at) return null;
        if (AtWidth(Pairs(row[at.Low]), b) is not { } lo || AtWidth(Pairs(row[at.High]), b) is not { } hi) return null;
        return (lo.A + at.T * (hi.A - lo.A), lo.Bars || hi.Bars);
    }

    /// <summary>
    /// 5.3.2(2): Method A holds only for an effective length in a fire up to 3 m, a first-order eccentricity up to e_max (the magnitude of e as
    /// <see cref="Eccentricity"/>; <paramref name="eMax"/> a fraction of h, 0.15 recommended, an NDP of the concrete profile) and steel
    /// under 4 % of the concrete. Lengths, eccentricity and h in mm, areas in one unit.
    /// </summary>
    public static bool MethodAValid(double l0Fi, double e, double h, double steelArea, double concreteArea, double eMax = 0.15) =>
        l0Fi <= MethodAMaxEffectiveLength + 1e-9 && Math.Abs(e) <= eMax * h + 1e-9 && steelArea < 0.04 * concreteArea;

    // Table A20.5.2b, by R then ω = 0.1, 0.5, 1.0, each with the cells for n = 0.15, 0.3, 0.5, 0.7; "(1)" needs a width over 600 mm.
    static readonly string[][][] MethodBTable =
    [
        [["150/25*", "150/25*", "200/30 250/25*", "300/30 350/25*"], ["150/25*", "150/25*", "150/25*", "200/30 250/25*"], ["150/25*", "150/25*", "150/25*", "200/30 300/25*"]],
        [["150/30 200/25*", "200/40 300/25*", "300/40 500/25*", "500/25*"], ["150/25*", "150/35 200/25*", "250/35 350/25*", "350/40 550/25*"], ["150/25*", "150/30 200/25*", "200/40 400/25*", "300/50 600/30"]],
        [["200/40 250/25*", "300/40 400/25*", "500/50 550/25*", "550/40 600/25*"], ["150/35 200/25*", "200/45 300/25*", "300/45 550/25*", "500/50 600/40"], ["200/25*", "200/40 300/25*", "250/40 550/25*", "500/50 600/45"]],
        [["250/50 350/25*", "400/50 550/25*", "550/25*", "550/60 600/45"], ["200/45 300/25*", "300/45 550/25*", "450/50 600/25*", "500/60 600/50"], ["200/40 250/25*", "250/50 400/25*", "450/45 600/30", "600/60"]],
        [["400/50 500/25*", "500/60 550/25*", "550/60 600/30", "(1)"], ["300/45 450/25*", "450/50 600/25*", "500/60 600/50", "600/75"], ["300/35 400/25*", "450/50 550/25*", "500/60 600/45", "(1)"]],
        [["500/60 550/25*", "550/40 600/25*", "600/75", "(1)"], ["450/45 500/25*", "550/55 600/25*", "600/70", "(1)"], ["400/45 500/25*", "500/40 600/30", "600/60", "(1)"]],
    ];
    static readonly double[] OmegaGrid = [0.1, 0.5, 1.0];
    static readonly double[] LoadGrid = [0.15, 0.3, 0.5, 0.7];

    /// <summary>
    /// Table A20.5.2b (Method B): the axis distance (mm) a column of this width (mm) needs at the load level n (5.8a) and mechanical
    /// ratio ω, read at that width in each of the four table entries it falls between and interpolated linearly across them; null
    /// where any of the four has none for the width (the column is narrower than the least width that entry takes, or the entry
    /// needs over 600 mm) or the level or ratio lies outside the table. Reading each entry at the column's own width keeps the
    /// answer on the safe side: a width the table's next level does not take is not interpolated towards. n under 0.15 takes the 0.15 column and ω over 1.0 takes 1.0, both on the safe side; ω under 0.1 has no entry.
    /// </summary>
    public static double? MethodB(int r, double b, double n, double omega)
    {
        var i = RowOf(r);
        if (i < 0) return null;
        if (Between(LoadGrid, n, true) is not { } nn || Between(OmegaGrid, Math.Min(omega, 1.0), false) is not { } ww) return null;
        double? Cell(int w, int k) => AtWidth(Pairs(MethodBTable[i][w][k]), b) is { } a ? a.A : null;
        double? Along(int w) => Cell(w, nn.Low) is { } lo && Cell(w, nn.High) is { } hi ? lo + nn.T * (hi - lo) : null;
        return Along(ww.Low) is { } x && Along(ww.High) is { } y ? x + ww.T * (y - x) : null;
    }

    /// <summary>5.3.3(2): Method B holds for |e|/b up to 0.25 with |e| at most 100 mm, and a slenderness in a fire up to 30 (e and b in mm).</summary>
    public static bool MethodBValid(double e, double b, double lambdaFi) => Math.Abs(e) <= 0.25 * b + 1e-9 && Math.Abs(e) <= 100 + 1e-9 && lambdaFi <= 30 + 1e-9;

    /// <summary>EN 1992-1-2 (5.8a): the load level n = N0Ed,fi/(0.7 (Ac fcd + As fyd)), the products Ac fcd and As fyd in the unit of the force.</summary>
    public static double LoadLevel(double n0EdFi, double acFcd, double asFyd) => n0EdFi / (0.7 * (acFcd + asFyd));

    // ── Load-bearing walls: Table A20.5.4 (EN 1992-1-2 Table 5.4), thickness / a by REI then μfi = 0.35 and 0.7, one face and both ──

    static readonly (double T, double A)[][] WallTable =
    [
        [(100, 10), (120, 10), (120, 10), (120, 10)],
        [(110, 10), (120, 10), (130, 10), (140, 10)],
        [(120, 20), (140, 10), (140, 25), (170, 25)],
        [(150, 25), (160, 25), (160, 35), (220, 35)],
        [(180, 40), (200, 45), (210, 50), (270, 55)],
        [(230, 55), (250, 55), (270, 60), (350, 60)],
    ];

    /// <summary>
    /// Table A20.5.4: the thickness and axis distance (mm) a load-bearing wall asks for the REI at the load level μfi = NEd,fi/NRd,
    /// exposed on both faces or one, interpolated linearly between 0.35 and 0.7 (under 0.35 takes 0.35); null over 0.7.
    /// </summary>
    public static (double Thickness, double Axis)? WallAtLevel(int r, double muFi, bool bothFaces)
    {
        var i = RowOf(r);
        if (i < 0 || muFi > 0.7 + 1e-9) return null;
        var t = Math.Clamp((muFi - 0.35) / 0.35, 0, 1);
        var col = bothFaces ? 1 : 0;
        var (t1, a1) = WallTable[i][col];
        var (t2, a2) = WallTable[i][col + 2];
        return (t1 + t * (t2 - t1), a1 + t * (a2 - a1));
    }

    /// <summary>Table A20.5.4: whether a wall of this thickness and axis distance (mm) holds the REI at the load level μfi.</summary>
    public static bool WallHoldsAtLevel(int r, double thickness, double am, double muFi, bool bothFaces) =>
        WallAtLevel(r, muFi, bothFaces) is { } need && thickness >= need.Thickness - 1e-9 && am >= need.Axis - 1e-9;
}
