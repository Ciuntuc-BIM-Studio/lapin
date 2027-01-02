using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Cde;
using Lapin.Platform.Documents;

namespace Lapin.Engine.Tests;

/// <summary>
/// Dates of the user's own (forum topic 662): a project pattern beside the four presets (dd-MMM-yyyy → 30-Dec-2026, in capitals
/// 30-DEC-2026, the month's name in the drawings' language), a field's own pattern ({sheet.date:yyMMdd} → 261230), a revision
/// written from its date ({revision.date:yyMMdd}); the presets and the default write as before.
/// </summary>
public class DateFormatTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static readonly DateOnly Day = new(2026, 12, 30);

    static string Sheet(Fixture f) => (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = "A3" })!["id"]!;

    static string Fill(Fixture f, string sheet, string text, List<string>? unknown = null) =>
        TitleBlocks.Fill(text, TitleBlocks.Resolver(f.Session.Reader, f.Model.Get(sheet)!), unknown);

    [Fact]
    public void The_presets_and_the_default_write_exactly_as_before()
    {
        foreach (var d in new[] { new DateTime(2026, 12, 30), new DateTime(2026, 1, 5), new DateTime(1999, 7, 4) })
        {
            Assert.Equal(d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), DrawingDates.Format(null, d));
            Assert.Equal(d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), DrawingDates.Format(StyleBook.Default, d));
            foreach (var p in DrawingDates.Formats)
                Assert.Equal(d.ToString(p, CultureInfo.InvariantCulture), DrawingDates.Format(StyleBook.Default with { DateFormat = p }, d));
            // A Romanian or an English document with no project format: as before.
            Assert.Equal(d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), DocNumbers.Date(d, DocFormat.Ro));
            Assert.Equal(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), DocNumbers.Date(d, new DocFormat("en", "mm")));
        }
        // A project that never chose one keeps none.
        var f = F();
        Assert.Null(DraftingResources.Book(f.Model).DateFormat);
        Assert.False(DraftingResources.Book(f.Model).DateUpper);
    }

    [Fact]
    public void A_pattern_of_the_user_s_writes_names_in_the_drawings_language_and_capitals_on_request()
    {
        Assert.Equal("30-Dec-2026", DrawingDates.Write(Day, "dd-MMM-yyyy"));
        Assert.Equal("30-DEC-2026", DrawingDates.Write(Day, "dd-MMM-yyyy", upper: true));
        Assert.Equal("30-dec-2026", DrawingDates.Write(Day, "dd-MMM-yyyy", lang: "ro"));
        Assert.Equal("30-DEC-2026", DrawingDates.Write(Day, "dd-MMM-yyyy", true, "ro"));
        Assert.Equal("30 decembrie 2026", DrawingDates.Write(Day, "d MMMM yyyy", lang: "ro"));
        Assert.Equal("miercuri, 30 decembrie 2026", DrawingDates.Write(Day, "dddd, d MMMM yyyy", lang: "ro"));
        Assert.Equal("Wed 30 December 2026", DrawingDates.Write(Day, "ddd d MMMM yyyy"));
        Assert.Equal("30 Dezember 2026", DrawingDates.Write(Day, "d MMMM yyyy", lang: "de"));
        // Polish declines the month after a day, and names it alone otherwise.
        Assert.Equal("30 grudnia 2026", DrawingDates.Write(Day, "d MMMM yyyy", lang: "pl"));
        Assert.Equal("grudzień 2026", DrawingDates.Write(Day, "MMMM yyyy", lang: "pl"));
        Assert.Equal("261230", DrawingDates.Write(Day, "yyMMdd"));
        Assert.Equal("5/1/26", DrawingDates.Write(new DateOnly(2026, 1, 5), "d/M/yy"));
        Assert.Equal("2026 W 30.12", DrawingDates.Write(Day, "yyyy 'W' dd.MM"));
        Assert.Equal("it's 30", DrawingDates.Write(Day, "'it''s' dd"));
        // A document's language: ro-RO reads as Romanian; an unknown one as English.
        Assert.Equal("30-dec-2026", DrawingDates.Write(Day, "dd-MMM-yyyy", lang: "ro-RO"));
        Assert.Equal("30-Dec-2026", DrawingDates.Write(Day, "dd-MMM-yyyy", lang: "xx"));
    }

    [Fact]
    public void A_pattern_is_read_token_by_token_and_anything_else_is_refused()
    {
        foreach (var good in new[] { "dd-MMM-yyyy", "yyMMdd", "d MMMM yyyy", "dddd", "yyyy 'T' MM", "dd/MM/yy" })
            Assert.Null(DrawingDates.Check(good));
        foreach (var bad in new[] { "", "HH:mm", "yyy", "ddddd", "MMMMM", "y", "dd.MM.yyyy zzz", "'open", "{0}", "--", "dd\\MM", new string('d', 2) + new string('-', 40) })
            Assert.NotNull(DrawingDates.Check(bad));
        // Stored: a preset or a pattern that reads; anything else read as none (dd.MM.yyyy).
        Assert.Equal("dd-MMM-yyyy", DrawingDates.Of(JsonValue.Create("dd-MMM-yyyy")));
        Assert.Null(DrawingDates.Of(JsonValue.Create("HH:mm")));
        // A pattern that does not read writes the default, never reaching .NET's formatting.
        Assert.Equal("30.12.2026", DrawingDates.Write(Day, "HH:mm"));
    }

    [Fact]
    public void A_date_typed_in_a_pattern_of_the_user_s_is_read_back_whatever_its_year()
    {
        // Audit P12: a custom pattern was read by writing every day from three years back to two ahead, so an older date stayed as
        // typed. Now read token by token: the names in the drawings' language and any case, one or two digits for d and M.
        var book = StyleBook.Default with { DateFormat = "dd-MMM-yyyy" };
        Assert.Equal(new DateOnly(2019, 3, 15), DrawingDates.Read(book, "15-Mar-2019"));
        Assert.Equal(new DateOnly(1998, 11, 2), DrawingDates.Read(book, "02-NOV-1998"));
        Assert.Equal(new DateOnly(2040, 1, 31), DrawingDates.Read(book, "31-jan-2040"));
        Assert.Null(DrawingDates.Read(book, "31-Feb-2027"));
        Assert.Null(DrawingDates.Read(book, "15-Mar-19"));
        var ro = book with { DateFormat = "d MMMM yyyy", DrawingLang = "ro" };
        Assert.Equal(new DateOnly(2015, 7, 4), DrawingDates.Read(ro, "4 iulie 2015"));
        var pl = book with { DateFormat = "d MMMM yyyy", DrawingLang = "pl" };
        Assert.Equal(new DateOnly(2027, 1, 2), DrawingDates.Read(pl, "2 stycznia 2027"));
        // Digits run together, a two-digit year in the century round today.
        Assert.Equal(new DateOnly(2019, 3, 15), DrawingDates.Read(book with { DateFormat = "yyMMdd" }, "190315"));
        Assert.Equal(new DateOnly(2026, 12, 30), DrawingDates.Read(book with { DateFormat = "d.M.yyyy" }, "30.12.2026"));
        // A day's name must fit the date (30.12.2026 is a Wednesday); a pattern without a day number is not read.
        Assert.Equal(new DateOnly(2026, 12, 30), DrawingDates.Read(book with { DateFormat = "ddd dd MMM yyyy" }, "Wed 30 Dec 2026"));
        Assert.Null(DrawingDates.Read(book with { DateFormat = "ddd dd MMM yyyy" }, "Thu 30 Dec 2026"));
        Assert.Null(DrawingDates.Read(book with { DateFormat = "MMM yyyy" }, "Dec 2026"));
        // Each date of a long run written and read back (the two-digit years all within 50 of today's).
        foreach (var pattern in new[] { "dd-MMM-yyyy", "d MMMM yyyy", "yyMMdd", "dddd, d MMMM yyyy", "M/d/yy" })
            for (var d = new DateOnly(1990, 1, 1); d.Year < 2060; d = d.AddDays(37))
                Assert.Equal(d, DrawingDates.Read(book with { DateFormat = pattern, DrawingLang = "ro" }, DrawingDates.Write(d, pattern, lang: "ro")));
    }

    [Fact]
    public void The_project_sets_a_pattern_and_capitals_and_its_sheets_follow()
    {
        var f = F();
        f.Run("standards.options", new JsonObject { ["dateFormat"] = "dd-MMM-yyyy", ["dateUpper"] = true });
        var book = DraftingResources.Book(f.Model);
        Assert.Equal("dd-MMM-yyyy", book.DateFormat);
        Assert.True(book.DateUpper);
        Assert.Equal("30-DEC-2026", DrawingDates.Format(book, Day));
        var sheet = Sheet(f);
        Assert.Equal(DrawingDates.Write(DateTime.Now, "dd-MMM-yyyy", true), Fill(f, sheet, "{sheet.date}"));
        Assert.Equal(DrawingDates.Write(DateTime.Now, "dd-MMM-yyyy", true), Fill(f, sheet, "{system.printDate}"));
        // Romanian drawings: the month's Romanian name.
        f.Run("standards.options", new JsonObject { ["drawingLang"] = "ro", ["dateUpper"] = false });
        Assert.Equal("30-dec-2026", DrawingDates.Format(DraftingResources.Book(f.Model), Day));
        // A document follows the project's pattern in its own language.
        Assert.Equal("30-dec-2026", DocNumbers.Date(new DateTime(2026, 12, 30), new DocFormat("ro", "mm") { DateFormat = book.DateFormat }));
        // The engine's preview of a pattern being typed, and of one that does not read.
        var preview = f.Session.Query("standards.datePreview", new JsonObject { ["pattern"] = "dd-MMM-yyyy", ["upper"] = true, ["date"] = "2026-12-30" }) as JsonObject;
        Assert.Equal("30-DEC-2026", (string?)preview!["text"]);
        var bad = f.Session.Query("standards.datePreview", new JsonObject { ["pattern"] = "HH:mm" }) as JsonObject;
        Assert.Null((string?)bad!["text"]);
        Assert.NotNull((string?)bad["error"]);
        // Refused with a reason; cleared back to none.
        var ex = Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["dateFormat"] = "HH:mm" }));
        Assert.Contains("„H”", ex.Message);
        f.Run("standards.options", new JsonObject { ["dateFormat"] = null, ["dateUpper"] = null });
        Assert.Null(DraftingResources.Book(f.Model).DateFormat);
        Assert.False(DraftingResources.Book(f.Model).DateUpper);
    }

    [Fact]
    public void A_field_s_own_pattern_overrides_the_project_s()
    {
        var f = F();
        f.Run("standards.options", new JsonObject { ["dateFormat"] = "yyyy-MM-dd" });
        var sheet = Sheet(f);
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["date"] = "2026-12-30" } });
        Assert.Equal("2026-12-30", Fill(f, sheet, "{sheet.date}"));
        Assert.Equal("261230", Fill(f, sheet, "{sheet.date:yyMMdd}"));
        Assert.Equal("30-DEC-2026", Fill(f, sheet, "{sheet.date:dd-MMM-yyyy:upper}"));
        Assert.Equal("Rev 30-Dec-2026 / 2026-12-30", Fill(f, sheet, "Rev {sheet.date: dd-MMM-yyyy } / {sheet.date}"));
        // A date typed in the project's earlier format still reads.
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["date"] = "30.12.2026" } });
        Assert.Equal("261230", Fill(f, sheet, "{sheet.date:yyMMdd}"));
        // Text that is no date prints as typed.
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["date"] = "December" } });
        Assert.Equal("December", Fill(f, sheet, "{sheet.date:yyMMdd}"));
        // The print date and a date parameter of the project's take one too.
        Assert.Equal(DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture), Fill(f, sheet, "{system.printDate:yyMMdd}"));
        f.Run("project.setParameter", new JsonObject { ["key"] = "handover", ["type"] = "date", ["value"] = "2027-03-01" });
        Assert.Equal("01-Mar-2027", Fill(f, sheet, "{project.handover:dd-MMM-yyyy}"));
        // Through live text with formulas too.
        Assert.Equal("261230 · x", LiveText.Fill("{sheet.date:yyMMdd} · {= lower(\"X\")}", key => key == "sheet.date" ? (true, DrawingDates.Format(null, Day)) : (false, null)));
    }

    [Fact]
    public void A_bad_pattern_or_a_pattern_on_a_field_that_is_no_date_prints_as_unknown_and_the_check_reports_it()
    {
        var f = F();
        var sheet = Sheet(f);
        var unknown = new List<string>();
        Assert.Equal("<sheet.date:HH:mm>", Fill(f, sheet, "{sheet.date:HH:mm}", unknown));
        Assert.Equal("<sheet.name:yyMMdd>", Fill(f, sheet, "{sheet.name:yyMMdd}", unknown));
        Assert.Equal(["sheet.date:HH:mm", "sheet.name:yyMMdd"], unknown);
        var tb = (string)f.Run("titleBlock.create", new JsonObject
        {
            ["name"] = "Dated",
            ["template"] = new JsonObject
            {
                ["w"] = 100, ["h"] = 30, ["anchor"] = "bottomRight",
                ["items"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["at"] = new JsonArray(2, 20), ["text"] = "{sheet.date:yyMMdd}", ["h"] = 2.5 },
                    new JsonObject { ["type"] = "text", ["at"] = new JsonArray(2, 10), ["text"] = "{sheet.date:qq}", ["h"] = 2.5 }),
            },
        })!["id"]!;
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = sheet, ["titleBlockId"] = tb });
        Assert.Equal(["sheet.date:qq"], TitleBlocks.Unknown(f.Session.Reader, f.Model.Get(sheet)!));
        Assert.Contains(CdeChecks.Run(f.Session.Reader), x => x.Message.Contains("sheet.date:qq"));
        var texts = Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.SelectMany(p => p.Texts).Select(t => t.Text).ToList();
        Assert.Contains(DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture), texts);
        Assert.Contains("<sheet.date:qq>", texts);
    }

    [Fact]
    public void A_sheet_s_revision_written_from_its_date_follows_it()
    {
        var f = F();
        var sheet = Sheet(f);
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["revision"] = "{revision.date:yyMMdd}", ["date"] = "30.12.2026" } });
        Assert.Equal("261230", Fill(f, sheet, "{sheet.revision}"));
        Assert.Equal("30.12.2026", Fill(f, sheet, "{revision.date}"));
        // The sheet's date changed: its revision with it.
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = sheet, ["fields"] = new JsonObject { ["date"] = "05.01.2027" } });
        Assert.Equal("270105", Fill(f, sheet, "{sheet.revision}"));
        // The Sheet index's revision column and the built-in title block print it too.
        Assert.Equal("270105", Lapin.Architecture.Schedules.SheetSchedule.Value(f.Model, f.Model.Get(sheet)!, "revision", SheetNumbering.Default));
        Assert.Contains("270105", Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.SelectMany(p => p.Texts).Select(t => t.Text));
        // Issued: each row of the revision table from its own issue's date, the sheet's revision from the last.
        var rows = Sheets.RevisionRows(f.Model, f.Model.Get(sheet)!, new Sheets.Issuing("{revision.date:yyMMdd}", "S2", "Stage 2", "2026-12-30T10:00:00Z"));
        Assert.Equal("261230", rows[^1].Revision);
        f.Run("cde.recordIssue", new JsonObject
        {
            ["name"] = "Stage 2", ["revision"] = "261230", ["revisionCode"] = "{revision.date:yyMMdd}", ["status"] = "S2", ["container"] = "Shared",
            ["files"] = new JsonArray(new JsonObject { ["name"] = "x.pdf", ["kind"] = "pdf", ["sheetId"] = sheet, ["sha256"] = "00", ["size"] = 1 }),
        });
        var issue = CdeIssues.All(f.Model).Single();
        Assert.Equal("261230", issue.Revision);
        Assert.Equal("{revision.date:yyMMdd}", issue.Code);
        // The sheet keeps the field, printed from its last issue's date; the next issue is offered the same field.
        Assert.Equal("{revision.date:yyMMdd}", CdeCheckContext.Field(f.Model.Get(sheet)!, "revision"));
        Assert.Equal(DrawingDates.Write(DateOnly.FromDateTime(DateTime.Parse(issue.At, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal)), "yyMMdd"), Fill(f, sheet, "{sheet.revision}"));
        Assert.Equal("{revision.date:yyMMdd}", CdeIssues.NextRevision(f.Model));
        Assert.Equal("261230", Sheets.RevisionRows(f.Model, f.Model.Get(sheet)!, null).Single().Revision);
        // The names an issue would write: the files named by what it writes today.
        var names = Cde.Names(f.Model, new JsonObject { ["revision"] = "{revision.date:yyMMdd}", ["sheets"] = new JsonArray(sheet) });
        var today = DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture);
        Assert.Equal(today, (string?)names["revision"]);
        Assert.Equal("{revision.date:yyMMdd}", (string?)names["revisionCode"]);
        Assert.Contains(today, (string?)names["sheets"]![0]!["file"]);
        // A code that is no revision is refused unless written from its date; ISO 19650 revisions as before.
        Assert.Throws<CommandException>(() => f.Run("cde.recordIssue", new JsonObject
        {
            ["name"] = "Bad", ["revision"] = "261231", ["status"] = "S2", ["container"] = "Shared",
            ["files"] = new JsonArray(new JsonObject { ["name"] = "y.pdf", ["kind"] = "pdf", ["sheetId"] = sheet, ["sha256"] = "01", ["size"] = 1 }),
        }));
        Assert.Equal("P01", CdeRevisions.Next(null));
    }
}
