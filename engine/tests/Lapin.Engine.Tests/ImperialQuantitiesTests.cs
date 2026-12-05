using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #229 (decision 1131): with feet and inches as the project's units, scales are written as architectural
/// (1/4" = 1'-0", which is 1:48) or engineering (1" = 20'-0", 1:240) scales and typed in either notation, views offer those
/// scales, and areas and volumes are shown in ft² and ft³ (yd³ when chosen), while the model, quantities and IFC keep SI. A
/// metric project shows exactly what it showed before.
/// </summary>
public sealed class ImperialQuantitiesTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    [Theory]
    [InlineData(48, "1/4\" = 1'-0\"")]
    [InlineData(96, "1/8\" = 1'-0\"")]
    [InlineData(192, "1/16\" = 1'-0\"")]
    [InlineData(128, "3/32\" = 1'-0\"")]
    [InlineData(64, "3/16\" = 1'-0\"")]
    [InlineData(32, "3/8\" = 1'-0\"")]
    [InlineData(24, "1/2\" = 1'-0\"")]
    [InlineData(16, "3/4\" = 1'-0\"")]
    [InlineData(12, "1\" = 1'-0\"")]
    [InlineData(8, "1 1/2\" = 1'-0\"")]
    [InlineData(4, "3\" = 1'-0\"")]
    [InlineData(120, "1\" = 10'-0\"")]
    [InlineData(240, "1\" = 20'-0\"")]
    [InlineData(1200, "1\" = 100'-0\"")]
    [InlineData(50, "1:50")]
    public void An_imperial_project_writes_its_scales_as_architects_and_engineers_do(double scale, string text)
    {
        Assert.Equal(text, ScaleNotation.Text(scale, "ft-in"));
        Assert.Equal(scale, ScaleNotation.Parse(text));
        // A metric project writes every scale 1:n, as before.
        Assert.Equal($"1:{scale:0}", ScaleNotation.Text(scale, "mm"));
    }

    [Fact]
    public void A_scale_is_typed_in_either_notation()
    {
        Assert.Equal(48, ScaleNotation.Parse("1/4\"=1'-0\""));
        Assert.Equal(48, ScaleNotation.Parse("1/4\" = 1'"));
        Assert.Equal(48, ScaleNotation.Parse("1/4\""));
        Assert.Equal(48, ScaleNotation.Parse("1:48"));
        Assert.Equal(48, ScaleNotation.Parse("48"));
        Assert.Equal(48, ScaleNotation.Parse("1/48"));
        Assert.Equal(240, ScaleNotation.Parse("1\" = 20'"));
        Assert.Equal(240, ScaleNotation.Parse("1\"=20'-0\""));
        Assert.Equal(8, ScaleNotation.Parse("1 1/2\" = 1'-0\""));
        Assert.Equal(50, ScaleNotation.Parse("1:50"));
        Assert.Null(ScaleNotation.Parse("1:0.5"));
        Assert.Null(ScaleNotation.Parse("quarter"));
    }

    [Fact]
    public void Areas_and_volumes_follow_the_length_unit_unless_the_project_sets_its_own()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        Assert.Equal(("m2", "m3"), (ProjectQuantities.AreaUnit(DraftingResources.Book(f.Model)), ProjectQuantities.VolumeUnit(DraftingResources.Book(f.Model))));
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        var book = DraftingResources.Book(f.Model);
        Assert.Equal(("ft2", "ft3"), (ProjectQuantities.AreaUnit(book), ProjectQuantities.VolumeUnit(book)));
        // 10 m² is 107.64 ft²; 1 m³ is 35.3 ft³ and 1.31 yd³.
        Assert.Equal("107.6 ft²", AreaRounding.Text(10, null, ProjectQuantities.AreaUnit(book)));
        Assert.Equal("107.64", (10 * ProjectQuantities.SquareFeet).ToString("0.00", CultureInfo.InvariantCulture));
        Assert.Equal("35.3 ft³", ProjectQuantities.VolumeText(1, "ft3"));
        Assert.Equal("1.31 yd³", ProjectQuantities.VolumeText(1, "yd3"));
        // Concrete in cubic yards, areas kept in square metres: each its own, one undo step each.
        f.Run("standards.options", new JsonObject { ["volumeUnit"] = "yd3", ["areaUnit"] = "m2" });
        book = DraftingResources.Book(f.Model);
        Assert.Equal(("m2", "yd3"), (ProjectQuantities.AreaUnit(book), ProjectQuantities.VolumeUnit(book)));
        var got = (JsonObject)f.Session.Query("standards.get", [])!;
        Assert.Equal("m2", (string)got["areaUnitShown"]!);
        Assert.Equal("yd3", (string)got["volumeUnitShown"]!);
        Assert.ThrowsAny<Exception>(() => f.Run("standards.options", new JsonObject { ["volumeUnit"] = "gallons" }));
        f.Session.Undo();
        Assert.Equal(("ft2", "ft3"), (ProjectQuantities.AreaUnit(DraftingResources.Book(f.Model)), ProjectQuantities.VolumeUnit(DraftingResources.Book(f.Model))));
    }

    [Fact]
    public void An_imperial_project_offers_the_architectural_and_engineering_scales()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        double[] Choices() => [.. ((JsonArray)((JsonObject)f.Session.Query("standards.get", [])!)["scaleChoices"]!).Select(x => (double)x!)];
        Assert.Equal(Standards.DefaultViewScales, Choices());
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        var imperial = Choices();
        Assert.Contains(48, imperial);
        Assert.Contains(96, imperial);
        Assert.Contains(240, imperial);
        Assert.DoesNotContain(50, imperial);
        // The project's own scales still win, metric ones too.
        f.Run("standards.options", new JsonObject { ["scales"] = new JsonArray(50, 48) });
        Assert.Equal([48, 50], Choices());
    }

    [Fact]
    public void The_room_schedule_and_stamps_show_square_and_cubic_feet()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 2.5, ["y2"] = 4, ["name"] = "Office", ["function"] = "Office" });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var metric = new RoomSchedule().Grid(new Q(f));
        Assert.Contains("Area (m²)", metric.Columns);
        Assert.Equal("10.00", metric.Rows[0][5]);
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        var grid = new RoomSchedule().Grid(new Q(f));
        Assert.Equal("Area (ft²)", grid.Columns[5]);
        Assert.Equal("Volume (ft³)", grid.Columns[8]);
        // 10 m² is 107.64 ft², written to the tenth.
        Assert.Equal("107.6", grid.Rows[0][5]);
        var h = Rooms.HeightOf(f.Model.OfClass(Rooms.Class).First(), f.Model);
        Assert.Equal((10 * h * ProjectQuantities.CubicFeet).ToString("0.0", CultureInfo.InvariantCulture), grid.Rows[0][8]);
        Assert.Contains("107.6 ft²", Views.Render(new Q(f), Views.Find(f.Model, plan)!).Pens.SelectMany(p => p.Texts).Select(t => t.Text));
        f.Run("standards.options", new JsonObject { ["volumeUnit"] = "yd3" });
        Assert.Equal("Volume (yd³)", new RoomSchedule().Grid(new Q(f)).Columns[8]);
    }

    [Fact]
    public void The_quantity_takeoff_writes_feet_square_feet_and_cubic_feet()
    {
        var f = new Fixture();
        f.Wall(0, 0, 5, 0, f.Type("Brick 25", ("Brick", 0.25, true)));
        var metric = QuantityTakeoffGrid(f);
        var netVolume = double.Parse(Cell(metric, "Net volume (m³)"), CultureInfo.InvariantCulture);
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        var grid = QuantityTakeoffGrid(f);
        Assert.Contains("Length (ft)", grid.Columns);
        Assert.Contains("Net volume (ft³)", grid.Columns);
        Assert.Equal(netVolume * ProjectQuantities.CubicFeet, double.Parse(Cell(grid, "Net volume (ft³)"), CultureInfo.InvariantCulture), 0.05);
    }

    static ScheduleGrid QuantityTakeoffGrid(Fixture f) => new QuantityTakeoff().Grid(f.Session.Reader);
    static string Cell(ScheduleGrid g, string column) => g.Rows[0][g.Columns.ToList().IndexOf(column)];

    [Fact]
    public void A_sheets_title_and_scale_bar_write_the_imperial_scale()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new DraftingModule());
        f.Run("standards.options", new JsonObject { ["units"] = "ft-in" });
        Assert.Equal("1/4\" = 1'-0\"", Standards.ScaleText(DraftingResources.Book(f.Model), 48));
        // A scale bar at 1/4" = 1'-0": a round number of feet, labelled in feet.
        Assert.Equal(10, DrawingKeys.NiceLength(48 / 0.3048));
    }
}
