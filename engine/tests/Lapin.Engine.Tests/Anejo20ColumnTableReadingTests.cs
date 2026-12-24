using Lapin.Analysis.Design;

namespace Lapin.Engine.Tests;

/// <summary>
/// How <see cref="FireResistance.MethodA"/> and <see cref="FireResistance.MethodB"/> read the Código Estructural's Anejo 20
/// Tables A20.5.2a and A20.5.2b (BOE-A-2021-13681) at a printed grid point, and the sign of the eccentricity in their validity
/// limits (EN 1992-1-2 5.3.2(2) and 5.3.3(2)). Intent: the review of the pull request that adds the tables found that a width
/// or a load level exactly on the printed grid read its neighbour too. Each expected value is a printed pair, typed from the table.
/// </summary>
public sealed class Anejo20ColumnTableReadingTests
{
    [Fact]
    public void A_width_printed_in_Table_A20_5_2a_is_read_with_that_pairs_own_bar_count()
    {
        // R 90, μfi 0.7 prints "350/53 450/40**": only the 450 mm pair asks at least 8 bars.
        Assert.Equal((53.0, false), FireResistance.MethodA(90, 350, 0.7)!.Value);
        Assert.Equal((40.0, true), FireResistance.MethodA(90, 450, 0.7)!.Value);
        // Between the two the asked 8 bars carry over, and the axis distance is the mean of 53 and 40.
        Assert.Equal((46.5, true), FireResistance.MethodA(90, 400, 0.7)!.Value);
    }

    [Fact]
    public void A_load_level_on_a_grid_point_of_Table_A20_5_2a_needs_no_neighbouring_column()
    {
        // R 90, μfi 0.2 prints "200/31 300/25"; the μfi 0.5 column starts at 300 mm, which does not bear on a 200 mm column at 0.2.
        Assert.Equal((31.0, false), FireResistance.MethodA(90, 200, 0.2)!.Value);
        // Under the printed 200 mm there is still no entry.
        Assert.Null(FireResistance.MethodA(90, 199, 0.2));
    }

    [Fact]
    public void A_load_level_and_ratio_on_grid_points_of_Table_A20_5_2b_need_no_neighbouring_entry()
    {
        // R 60, ω 0.1, n 0.15 prints "150/30 200/25*"; the n 0.3 entry at ω 0.1 starts at 200 mm.
        Assert.Equal(30, FireResistance.MethodB(60, 150, 0.15, 0.1)!.Value, 6);
        // Narrower than the printed 150 mm, that entry has none.
        Assert.Null(FireResistance.MethodB(60, 149, 0.15, 0.1));
        // A ratio worked out as 0.3 - 0.2 is 0.09999999999999998 in floating point and still is the printed 0.1; one a hundredth under is not in the table.
        Assert.Equal(30, FireResistance.MethodB(60, 150, 0.15, 0.3 - 0.2)!.Value, 6);
        Assert.Null(FireResistance.MethodB(60, 150, 0.15, 0.09));
    }

    [Fact]
    public void The_eccentricity_limits_of_Methods_A_and_B_apply_to_its_magnitude()
    {
        // A 300 mm column: Method A allows 0.15 h = 45 mm and Method B 0.25 b = 75 mm (under its 100 mm).
        Assert.False(FireResistance.MethodAValid(2327, -79.3, 300, 1964, 300 * 300));
        Assert.True(FireResistance.MethodAValid(2327, -40, 300, 1964, 300 * 300));
        Assert.False(FireResistance.MethodBValid(-79.3, 300, 26.9));
        Assert.True(FireResistance.MethodBValid(-70, 300, 26.9));
    }
}
