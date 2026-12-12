using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>Text wrapping in schedules (in-app idea #298, decision 3210): a cell wraps at its column, its row grows, text stays top-aligned.</summary>
public class ScheduleWrapTests
{
    static IEnumerable<PenText> Texts(IEnumerable<Pen> pens) => pens.SelectMany(p => p.Texts);
    static ScheduleTable Plain(bool wrap) => new(null, [], new Dictionary<string, Dictionary<string, string>>(), null, Wrap: wrap);

    static (Fixture F, ScheduleData Data) Doors()
    {
        var f = new Fixture();
        f.Run("storey.create", []);
        var storey = Spatial.Storeys(f.Model).First().Id;
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 12, ["y2"] = 0 })!["id"]!;
        var spec = JoinerySpec.DefaultDoor("Door 900×2100 (mirrored)") with { Mark = "D-M" };
        var type = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2, ["typeId"] = type });
        return (f, Schedules.Of(f.Session.Reader, "all"));
    }

    [Fact]
    public void A_long_name_wraps_inside_its_card_and_the_row_grows()
    {
        var (_, data) = Doors();
        var wrapped = ScheduleLayout.Bands(data, Plain(true));
        var plain = ScheduleLayout.Bands(data, Plain(false));
        var lines = Texts(wrapped.SelectMany(b => b.Pens)).Where(t => t.Text.StartsWith("Door") || t.Text.Contains("mirrored")).ToList();
        Assert.True(lines.Count >= 2);
        // Every line fits its card at the size it is printed at.
        var cardW = wrapped[0].W - 34;
        foreach (var t in lines) Assert.True(TextMeasure.Width(t.Text, t.Height) <= cardW - 2 * ScheduleLayout.CellPad + 1e-6, t.Text);
        // Top-aligned: the lines go down from the row's first baseline, a line pitch apart.
        var ys = lines.Select(t => t.At.Y).Order().ToList();
        Assert.Equal(TextMeasure.LinePitch * lines[0].Height, ys[1] - ys[0], 6);
        Assert.True(wrapped[0].H > plain[0].H);
    }

    [Fact]
    public void Off_it_draws_as_before()
    {
        var (_, data) = Doors();
        var plain = ScheduleLayout.Bands(data, Plain(false));
        var texts = Texts(plain.SelectMany(b => b.Pens)).Select(t => t.Text).ToList();
        Assert.Contains("Door 900×2100 (mirrored)", texts);
    }

    [Fact]
    public void A_short_text_keeps_the_plain_row_height()
    {
        var (f, _) = Doors();
        var (lines, size, h) = ScheduleLayout.Wrapped("900 × 2100", 30, false);
        Assert.Single(lines);
        Assert.Equal(2.5, size);
        Assert.Equal(6, h);
    }

    [Fact]
    public void Rows_have_the_height_of_their_tallest_cell()
    {
        var (_, one, h1) = ScheduleLayout.Wrapped("a", 30, false);
        var (l3, _, h3) = ScheduleLayout.Wrapped("Door 900×2100 (mirrored) with a long note", 30, false);
        Assert.True(l3.Count >= 3);
        Assert.Equal(4.2 + (l3.Count - 1) * 2.5 * TextMeasure.LinePitch + 1.8, h3, 6);
        Assert.Equal(6, h1);
    }

    [Fact]
    public void A_word_wider_than_the_column_is_printed_smaller_as_it_always_was()
    {
        var (lines, size, _) = ScheduleLayout.Wrapped("Supercalifragilisticexpialidocious", 20, false);
        Assert.Single(lines);
        Assert.True(size < 2.5);
        Assert.True(TextMeasure.Width(lines[0], size) <= 20 - 2 * ScheduleLayout.CellPad + 1e-6 || size == 1.6);
    }

    [Fact]
    public void A_plain_table_wraps_a_cell_and_its_row_grows_with_every_cell_as_tall()
    {
        var grid = new ScheduleGrid("Planting", ["Name", "Note"], [["Oak", "a very long note that cannot fit the one column on one line at all, really, never"], ["Ash", "short"]]);
        var on = ScheduleLayout.Table(grid, 60)[0];
        var off = ScheduleLayout.Table(grid, 60, wrap: false)[0];
        Assert.True(on.H > off.H);
        var oak = Texts(on.Pens).Where(t => t.At.X < 30).ToList();
        // Row 1's name stays on its first baseline (top-aligned); the second row starts below the grown first one.
        var ash = oak.First(t => t.Text == "Ash"); var oakT = oak.First(t => t.Text == "Oak");
        Assert.True(ash.At.Y - oakT.At.Y > 6);
        // Wrapped text stays within the table.
        Assert.All(Texts(on.Pens), t => Assert.True(t.At.X < on.W));
        // Off: today's output, one line per cell.
        Assert.Equal(6, Texts(off.Pens).Count());
    }

    [Fact]
    public void The_schedule_s_wrap_option_is_stored_and_read_back()
    {
        var (f, _) = Doors();
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "all" })!["id"]!;
        Assert.True(ScheduleTable.Wraps(f.Model.Get(id)!));
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["wrap"] = false });
        Assert.False(ScheduleTable.Wraps(f.Model.Get(id)!));
        Assert.False(ScheduleTable.Of(f.Model.Get(id)!).Wrap);
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["wrap"] = null });
        Assert.True(ScheduleTable.Wraps(f.Model.Get(id)!));
    }
}
