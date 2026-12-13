using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A joinery or lintel schedule's own words in the project's drawing language, and its rows renamed by the user (forum topic
/// 369, decision 1093): English by default, so a project that never chose a language prints exactly as before.
/// </summary>
public class ScheduleLanguageTests
{
    static string Type(Fixture f, JoinerySpec spec) => (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
    static void Place(Fixture f, string wall, string type, double along, bool door = false) =>
        f.Run(door ? "architecture.addDoor" : "architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = along, ["typeId"] = type });

    /// <summary>A window W1 (tilt and turn) three times and a door D1 once on the ground floor, and a joinery schedule.</summary>
    static (Fixture F, string Schedule) House()
    {
        var f = new Fixture();
        var wall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 12, ["y2"] = 0 })!["id"]!;
        var w1 = Type(f, JoinerySpec.DefaultWindow("W") with { Mark = "W1" });
        var d1 = Type(f, JoinerySpec.DefaultDoor("D") with { Mark = "D1" });
        Place(f, wall, w1, 2); Place(f, wall, w1, 5); Place(f, wall, w1, 8); Place(f, wall, d1, 10.5, door: true);
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "all" })!["id"]!;
        // These tests read what the schedule says, each text whole; how a long one wraps is ScheduleWrapTests'.
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["wrap"] = false });
        return (f, id);
    }

    static List<string> Drawn(Fixture f, string id) =>
        new ScheduleEntity().Pages(f.Session.Reader, f.Model.Get(id)!, 380, null).SelectMany(p => p.Pens).SelectMany(p => p.Texts).Select(t => t.Text).ToList();

    static string Csv(Fixture f, string id) => (string)f.Session.Query("schedule.csv", new JsonObject { ["id"] = id })!;

    [Fact]
    public void Without_a_drawing_language_the_schedule_prints_as_before()
    {
        var (f, id) = House();
        Assert.Null(ScheduleEntity.Lang(f.Model));
        var texts = Drawn(f, id);
        foreach (var t in new[] { "Joinery schedule", "Mark", "Name", "Size W × H (mm)", "Opening", "Sill height (mm)", "Total", "U (W/m²K)", "Fire rating",
            "tilt & turn right + side hung left", "swing right", "Swing left or right: the leaf opens to the left or right of the line from its handle to its hinges." })
            Assert.Contains(t, texts);
        var csv = Csv(f, id).Split('\n');
        Assert.Equal("Mark,Name,Width (mm),Height (mm),Opening,Sill,Ground floor,Total,U,Fire", csv[0]);
        Assert.Equal("W1,W,1200,1500,tilt & turn right + side hung left,900,3,3,1.1,", csv[1]);
    }

    [Fact]
    public void Its_rows_values_and_notes_follow_the_drawing_language()
    {
        var (f, id) = House();
        f.Run("standards.options", new JsonObject { ["drawingLang"] = "ro" });
        var texts = Drawn(f, id);
        foreach (var t in new[] { "Marcaj", "Denumire", "Dimensiuni L × H (mm)", "Deschidere", "Înălțime parapet (mm)", "Rezistență la foc",
            "oscilobatantă dreapta + batantă stânga", "batantă dreapta", "Vederi din interior, partea spre care se deschide." })
            Assert.Contains(t, texts);
        Assert.DoesNotContain("Opening", texts);
        // The schedule's name was given when it was made, in English: it is the user's and stays.
        Assert.Contains("Joinery schedule", texts);
        var csv = Csv(f, id).Split('\n');
        Assert.Equal("Marcaj,Denumire,Lățime (mm),Înălțime (mm),Deschidere,Parapet,Ground floor,Total,U,Rez. foc", csv[0]);
        Assert.StartsWith("W1,W,1200,1500,oscilobatantă dreapta + batantă stânga,900,", csv[1]);
        // A new schedule's default name follows the language.
        var door = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "door" })!["id"]!;
        Assert.Equal("Tabel uși", f.Model.Get(door)!.Name);
        // Charts read the English columns whatever the language.
        Assert.Contains("Opening", ScheduleEntity.ChartGrid(f.Session.Reader, f.Model.Get(id)!).Columns);
        f.Run("standards.options", new JsonObject { ["drawingLang"] = "de" });
        Assert.Contains("Dreh-Kipp rechts + Dreh links", Drawn(f, id));
    }

    [Fact]
    public void A_renamed_row_wins_over_the_language_and_an_empty_label_brings_the_default_back()
    {
        var (f, id) = House();
        f.Run("standards.options", new JsonObject { ["drawingLang"] = "ro" });
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "sill", ["label"] = "Parapet (mm)" });
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "level:Ground floor", ["label"] = "Parter" });
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "mark", ["label"] = "Poz." });
        var texts = Drawn(f, id);
        Assert.Contains("Parapet (mm)", texts);
        Assert.Contains("Parter", texts);
        Assert.Contains("Poz.", texts);
        Assert.DoesNotContain("Înălțime parapet (mm)", texts);
        Assert.StartsWith("Poz.,Denumire,Lățime (mm),Înălțime (mm),Deschidere,Parapet (mm),Parter,", Csv(f, id));
        var layout = (JsonObject)f.Session.Query("schedule.layout", new JsonObject { ["id"] = id })!;
        var sill = layout["rows"]!.AsArray().OfType<JsonObject>().Single(r => (string?)r["id"] == "sill");
        Assert.Equal(("Parapet (mm)", true), ((string?)sill["label"], (bool)sill["renamed"]!));
        Assert.Equal("Parter", (string?)layout["rowLabels"]!["level:Ground floor"]);
        // One undo step each; an empty label is the default again.
        f.Session.Undo();
        Assert.Contains("Marcaj", Drawn(f, id));
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "sill", ["label"] = "" });
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "level:Ground floor", ["label"] = null });
        Assert.Null(f.Model.Get(id)!.Attrs["rowLabels"]);
        Assert.Contains("Înălțime parapet (mm)", Drawn(f, id));
        // A row of one's own is renamed in place; a row that is not one is refused.
        var own = (string)f.Run("architecture.addScheduleRow", new JsonObject { ["id"] = id, ["label"] = "Notes" })!["rowId"]!;
        f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = own, ["label"] = "Observații" });
        Assert.Contains("Observații", Drawn(f, id));
        Assert.Throws<CommandException>(() => f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = own, ["label"] = "" }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setScheduleRowLabel", new JsonObject { ["id"] = id, ["row"] = "nothing", ["label"] = "x" }));
    }

    [Fact]
    public void A_parameter_s_row_is_renamed_too()
    {
        var (f, id) = House();
        var s = f.Model.Get(id)!;
        var data = ScheduleEntity.Data(f.Session.Reader, s);
        var table = new ScheduleTable(["param:Manufacturer", "name"], [], new Dictionary<string, Dictionary<string, string>>(), null, RowLabels: new Dictionary<string, string> { ["param:Manufacturer"] = "Producător" });
        Assert.Equal(["Producător", "Name"], ScheduleLayout.Rows(data, table).Select(r => r.Label));
    }

    [Fact]
    public void Generated_values_are_translated_numbers_and_units_kept()
    {
        Assert.Equal("4 panouri, nervurat, șină standard, spațiu deasupra 300 mm, adâncime necesară 2600 mm, spațiu lateral 100 mm",
            ScheduleLayout.HangingText(GarageDoorSpec(), "ro"));
        Assert.Equal("4 panels, ribbed, standard track, headroom 300 mm, backroom 2600 mm, sideroom 100 mm", ScheduleLayout.HangingText(GarageDoorSpec()));
        Assert.Equal("Prefabricat", ScheduleWords.Of("Precast", "ro"));
        Assert.Equal("Tableau des portes (suite)", ScheduleWords.Format("{0} (continued)", "fr", "Tableau des portes"));
        Assert.Equal("Precast", ScheduleWords.Of("Precast", "xx"));
    }

    static JoinerySpec GarageDoorSpec() => JoinerySpecs.SectionalGarageDoor;

    [Fact]
    public void Every_word_is_in_every_drawing_language()
    {
        Assert.Equal(Lapin.Drawing.DrawingLanguage.Languages.Where(l => l != "en"), ScheduleWords.Languages);
        foreach (var key in ScheduleWords.Keys)
            foreach (var lang in ScheduleWords.Languages)
            {
                var w = ScheduleWords.Of(key, lang);
                Assert.False(string.IsNullOrWhiteSpace(w), $"{key} in {lang}");
                // A pattern keeps its placeholders.
                for (var i = 0; i < 3; i++)
                    Assert.Equal(key.Contains("{" + i + "}"), w.Contains("{" + i + "}"));
            }
    }
}
