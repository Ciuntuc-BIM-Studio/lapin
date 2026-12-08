using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing;
using Lapin.Drawing.Export;
using Lapin.Drawing.Fonts;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Fonts loaded from any file (decision 1860, GitHub #195): kept in the project as resources whose files the .lapin holds
/// as parts of their own (<c>fonts/&lt;sha256&gt;.ext</c>), or in the user's own fonts folder; measured, embedded in the PDF
/// and named in DXF as installed fonts are; their licence (fsType) respected. The fonts are made by <see cref="TestFonts"/>,
/// each family named for its test, so nothing installed on the computer answers in their place.
/// </summary>
[Collection(InstalledFontTests.Fonts)]
public sealed class ProjectFontTests : IDisposable
{
    readonly string _library = Directory.CreateTempSubdirectory("lapin-font-library-").FullName;

    public ProjectFontTests()
    {
        // No installed font read: only what each test loads.
        InstalledFonts.UseDirectories([]);
        InstalledFonts.LibraryDirectory = null;
    }

    public void Dispose()
    {
        InstalledFonts.LibraryDirectory = null;
        InstalledFonts.UseDirectories(null);
        try { Directory.Delete(_library, true); } catch (IOException) { }
    }

    static JsonObject File(string name, byte[] bytes) => new() { ["name"] = name, ["data"] = Convert.ToBase64String(bytes) };

    static JsonNode? Load(Fixture f, params JsonObject[] files) => f.Run("fonts.load", new JsonObject { ["files"] = new JsonArray([.. files]) });

    /// <summary>The project's Standard text style in this font: what a drawing's texts ask for.</summary>
    static void Style(Fixture f, string font) =>
        f.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["id"] = "standard", ["font"] = font } });

    static string Status(Fixture f, string family) =>
        (string)((JsonArray)f.Session.Query("standards.fonts", [])!["used"]!).Single(u => (string?)u!["family"] == family)!["status"]!;

    static byte[] Sheet(string font, string text, bool bold = false)
    {
        var pen = new Pen("TEXT", "#000000", 0.18, null, null);
        pen.Texts.Add(new PenText(new Vec2(20, 20), text, 5, Anchor: "start", Bold: bold, Font: font));
        return PdfWriter.Write([new PaperPage(210, 297, [pen])]);
    }

    static double Expected(string text, double h) => text.Sum(TestFonts.Advance) / 1000.0 * h / TextMeasure.CapHeight;

    [Fact]
    public void A_font_file_loaded_is_kept_in_the_project_measured_and_printed_in_one_undo_step()
    {
        const string family = "Lapin Test Kept";
        var f = new Fixture();
        Style(f, family);
        Assert.Equal("missing", Status(f, family));
        var r = Load(f, File("LapinTestKept-Regular.ttf", TestFonts.Face(family)))!;
        Assert.Equal(family, (string?)r["added"]![0]!["family"]);
        var font = Assert.Single(f.Model.OfClass(ProjectFonts.Class));
        Assert.Equal("LapinTestKept-Regular.ttf", font.Str("fileName"));
        Assert.Equal("project", Status(f, family));

        // Measured by its own advances, embedded in the PDF as a subset, named in DXF after its file.
        const string text = "Plan parter";
        Assert.Equal(Expected(text, 2.5), TextMeasure.Width(text, 2.5, family), 9);
        var raw = Encoding.Latin1.GetString(Sheet(family, text));
        Assert.Matches(@"/Subtype /Type0 /BaseFont /[A-Z]{6}\+LapinTestKept-Regular", raw);
        Assert.Single(Regex.Matches(raw, "/FontFile2"));
        Assert.Equal(family, (string?)new PenText(new Vec2(0, 0), "x", 2.5, Font: family).ToJson()["font"]);
        var pen = new Pen("TEXT", "#000000", 0.18, null, null);
        pen.Texts.Add(new PenText(new Vec2(20, 20), "Plan", 5, Anchor: "start", Font: family));
        var dxf = Encoding.Latin1.GetString(DxfWriter.Page(new PaperPage(210, 297, [pen]), "test"));
        Assert.Contains($"AcDbTextStyleTableRecord\n  2\n{family}\n", dxf);
        Assert.Contains("  3\nLapinTestKept-Regular.ttf\n", dxf);

        // The interface's node goes without the file; it asks for it when it draws texts in the font.
        Assert.Null(f.Session.Snapshot().Nodes.Single(n => n.Id == font.Id).Props["data"]);
        Assert.Equal(font.Str("data"), (string?)f.Session.Query("fonts.data", new JsonObject { ["id"] = font.Id })!["data"]);

        // One undo step: undone, the font is gone and the texts print in Lapin Sans, as a font missing here.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(ProjectFonts.Class));
        Assert.Equal("missing", Status(f, family));
        Assert.Equal(TextMeasure.Width(text, 2.5, "sans"), TextMeasure.Width(text, 2.5, family));
    }

    [Fact]
    public void Saved_the_font_is_a_part_of_the_package_and_comes_back_on_opening()
    {
        const string family = "Lapin Test Saved";
        var bytes = TestFonts.Face(family);
        var f = new Fixture();
        Load(f, File("Saved.ttf", bytes));
        Style(f, family);
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var package = ms.ToArray();

        // The file as it came, under fonts/<sha256>.ttf, listed in the manifest; the model's row without it.
        var sha = Hashes.Sha256Hex(bytes);
        using (var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        {
            var entry = zip.GetEntry($"fonts/{sha}.ttf")!;
            using var s = entry.Open();
            using var copy = new MemoryStream();
            s.CopyTo(copy);
            Assert.Equal(bytes, copy.ToArray());
            using var manifest = new StreamReader(zip.GetEntry("manifest.json")!.Open());
            Assert.Contains($"\"fonts/{sha}.ttf\"", manifest.ReadToEnd());
            var b64 = Convert.ToBase64String(bytes)[..40];
            foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith("model/", StringComparison.Ordinal)))
            {
                using var r = new StreamReader(e.Open(), Encoding.Latin1);
                Assert.DoesNotContain(b64, r.ReadToEnd());
            }
        }
        // Not another tool's entry: nothing is kept twice.
        Assert.Empty(PackageForeign.Of(package).Parts);

        // Opened on another computer (a new session; nothing installed): the font prints from the project.
        var content = LapinPackage.Read(new MemoryStream(package));
        var back = new Fixture();
        back.Session.Load(content.Entities, content.Relations, null, content.Classes);
        var font = Assert.Single(back.Model.OfClass(ProjectFonts.Class));
        Assert.Equal(bytes, ProjectFonts.Bytes(font));
        Assert.Equal("project", Status(back, family));
        Assert.Contains("/FontFile2", Encoding.Latin1.GetString(Sheet(family, "Secțiunea")));

        // Saved again unchanged: the same part, the same bytes.
        using var again = new MemoryStream();
        ProjectPackage.Write(back.Session, again);
        Assert.Contains(ProjectPackage.Build(back.Session).Manifest.Parts, p => p.Path == $"fonts/{sha}.ttf" && p.Sha256 == sha);
    }

    [Fact]
    public void An_otf_with_PostScript_outlines_is_embedded_whole()
    {
        const string family = "Lapin Test Logo";
        var bytes = TestFonts.Face(family, cff: true);
        var f = new Fixture();
        Load(f, File("Logo.otf", bytes));
        var face = Assert.Single(InstalledFonts.ProjectFaces, x => x.Family == family);
        Assert.True(face.Cff);
        var pdf = Sheet(family, "LOGO");
        var raw = Encoding.Latin1.GetString(pdf);
        Assert.Contains("/FontFile3", raw);
        Assert.Contains("/Subtype /OpenType", raw);
        Assert.Contains("/CIDFontType0", raw);
        // The whole face, every table: an OpenType file with its CFF outlines.
        var embedded = Assert.Single(Streams(pdf), s => s.StartsWith("OTTO", StringComparison.Ordinal));
        Assert.Contains("CFF ", embedded);
        Assert.Contains(family, embedded);
        // The part keeps its extension.
        Assert.Contains(ProjectPackage.Build(f.Session).Manifest.Parts, p => p.Path == $"fonts/{Hashes.Sha256Hex(bytes)}.otf");
    }

    [Fact]
    public void A_collection_brings_every_face_and_bold_prints_in_the_bold_one()
    {
        const string family = "Lapin Test Family";
        var f = new Fixture();
        var r = Load(f, File("Family.ttc", TestFonts.Collection(TestFonts.Face(family), TestFonts.Face(family, "Bold", 700))))!;
        Assert.Equal(["Regular", "Bold"], ((JsonArray)r["added"]![0]!["styles"]!).Select(s => (string)s!));
        Assert.Equal(700, InstalledFonts.Resolve(family, bold: true, italic: false)!.Face.Weight);
        Assert.Equal(400, InstalledFonts.Resolve(family, bold: false, italic: false)!.Face.Weight);
        Assert.Matches(@"\+LapinTestFamily-Bold", Encoding.Latin1.GetString(Sheet(family, "Plan", bold: true)));
    }

    [Fact]
    public void A_family_of_several_files_loads_at_once_and_a_file_kept_already_is_skipped()
    {
        const string family = "Lapin Test Eight";
        var regular = TestFonts.Face(family);
        var f = new Fixture();
        var r = Load(f, File("Eight-Regular.ttf", regular), File("Eight-Bold.ttf", TestFonts.Face(family, "Bold", 700)),
            File("Eight-Italic.ttf", TestFonts.Face(family, "Italic", italic: true)))!;
        Assert.Equal(3, ((JsonArray)r["added"]!).Count);
        Assert.Equal(3, f.Model.OfClass(ProjectFonts.Class).Count());
        // One undo step for the three.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(ProjectFonts.Class));
        f.Session.Redo();
        r = Load(f, File("Copy of regular.ttf", regular))!;
        Assert.Equal("Copy of regular.ttf", (string?)r["already"]![0]);
        Assert.Equal(3, f.Model.OfClass(ProjectFonts.Class).Count());
    }

    [Fact]
    public void A_font_whose_licence_forbids_embedding_is_refused_and_a_print_only_one_goes_to_the_library()
    {
        var f = new Fixture();
        // fsType 2, restricted licence embedding: never taken, the reason said.
        var e = Assert.Throws<CommandException>(() => Load(f, File("Restricted.ttf", TestFonts.Face("Lapin Test Restricted", fsType: 2))));
        Assert.Contains("does not allow embedding", e.Message);
        // fsType 4, preview and print: not inside a project others edit...
        e = Assert.Throws<CommandException>(() => Load(f, File("Print.ttf", TestFonts.Face("Lapin Test Print", fsType: 4))));
        Assert.Contains("preview and print only", e.Message);
        Assert.Empty(f.Model.OfClass(ProjectFonts.Class));
        // ...but in the user's own fonts on this computer, embedded in PDFs from there.
        InstalledFonts.LibraryDirectory = _library;
        var r = f.Session.Query("fonts.libraryAdd", new JsonObject { ["files"] = new JsonArray(File("Print.ttf", TestFonts.Face("Lapin Test Print", fsType: 4))) })!;
        Assert.Equal("Print.ttf", (string?)r["added"]![0]!["fileName"]);
        Assert.True(System.IO.File.Exists(Path.Combine(_library, "Print.ttf")));
        Style(f, "Lapin Test Print");
        Assert.Equal("library", Status(f, "Lapin Test Print"));
        Assert.Contains("/FontFile2", Encoding.Latin1.GetString(Sheet("Lapin Test Print", "Plan")));
        // The restricted one goes nowhere.
        Assert.Throws<CommandException>(() => f.Session.Query("fonts.libraryAdd", new JsonObject { ["files"] = new JsonArray(File("Restricted.ttf", TestFonts.Face("Lapin Test Restricted", fsType: 2))) }));
        // Editable (8) travels in the project.
        Load(f, File("Editable.ttf", TestFonts.Face("Lapin Test Editable", fsType: 8)));
        // Out of the library again: the texts print in Lapin Sans.
        f.Session.Query("fonts.libraryRemove", new JsonObject { ["fileName"] = "Print.ttf" });
        Assert.Equal("missing", Status(f, "Lapin Test Print"));
        // No guest of a shared session writes the host's fonts folder.
        Assert.True(f.Session.Catalog.IsHostOnly("fonts.libraryAdd"));
        Assert.True(f.Session.Catalog.IsHostOnly("fonts.keep"));
    }

    [Fact]
    public void What_is_not_a_font_is_refused_with_why()
    {
        var f = new Fixture();
        Assert.Contains("not a font file", Assert.Throws<CommandException>(() => Load(f, File("notes.txt", "hello"u8.ToArray()))).Message);
        Assert.Contains("could not be read as a font", Assert.Throws<CommandException>(() => Load(f, File("broken.ttf", new byte[64]))).Message);
        Assert.Contains("not base64", Assert.Throws<CommandException>(() => Load(f, new JsonObject { ["name"] = "x.ttf", ["data"] = "%%%" })).Message);
        // Some taken, some not: the ones taken stay, the others are said.
        var r = Load(f, File("Good.ttf", TestFonts.Face("Lapin Test Good")), File("bad.otf", new byte[10]))!;
        Assert.Single((JsonArray)r["added"]!);
        Assert.Equal("bad.otf", (string?)r["refused"]![0]!["name"]);
    }

    [Fact]
    public void Removing_a_font_falls_back_to_Lapin_Sans_and_the_style_keeps_its_name()
    {
        const string family = "Lapin Test Removed";
        var f = new Fixture();
        Load(f, File("Removed.ttf", TestFonts.Face(family)));
        Style(f, family);
        Assert.Equal("project", Status(f, family));
        f.Run("fonts.remove", new JsonObject { ["family"] = family });
        Assert.Equal("missing", Status(f, family));
        Assert.Equal("sans", (string?)new PenText(new Vec2(0, 0), "x", 2.5, Font: family).ToJson()["font"]);
        Assert.Equal(Encoding.Latin1.GetString(Sheet("sans", "Plan parter")), Encoding.Latin1.GetString(Sheet(family, "Plan parter")));
        Assert.Equal(family, Standards.TextOf(DraftingResources.Book(f.Model), "standard").Font);
        // Undone, it prints in it again.
        f.Session.Undo();
        Assert.Equal("project", Status(f, family));
        Assert.Throws<CommandException>(() => f.Run("fonts.remove", new JsonObject { ["family"] = "No Such Font" }));
    }

    [Fact]
    public void A_version_keeps_the_font_and_restoring_it_brings_the_font_back()
    {
        const string family = "Lapin Test Version";
        var bytes = TestFonts.Face(family);
        var f = new Fixture();
        Load(f, File("Version.ttf", bytes));
        Style(f, family);
        var path = Path.Combine(_library, "versioned.lapin");
        var files = Lapin.Host.PackageFiles.Create();
        files.Save(f.Session, path);
        files.SaveVersion(f.Session, "with the font", null, asBytes: false);
        f.Run("fonts.remove", new JsonObject { ["family"] = family });
        files.Save(f.Session, path);
        // The live project no longer holds the file: the version's blob does.
        using (var zip = ZipFile.OpenRead(path))
        {
            Assert.Null(zip.GetEntry($"fonts/{Hashes.Sha256Hex(bytes)}.ttf"));
            Assert.NotNull(zip.GetEntry($"versions/blobs/{Hashes.Sha256Hex(bytes)}"));
        }
        Assert.Equal("missing", Status(f, family));
        files.RestoreVersion(f.Session, 1, null);
        Assert.Equal(bytes, ProjectFonts.Bytes(Assert.Single(f.Model.OfClass(ProjectFonts.Class))));
        Assert.Equal("project", Status(f, family));
    }

    static List<string> Streams(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var list = new List<string>();
        foreach (Match m in Regex.Matches(raw, @"/Length (\d+) /Filter /FlateDecode >>\nstream\n"))
        {
            using var z = new ZLibStream(new MemoryStream(pdf, m.Index + m.Length, int.Parse(m.Groups[1].Value)), CompressionMode.Decompress);
            list.Add(new StreamReader(z, Encoding.Latin1).ReadToEnd());
        }
        return list;
    }
}
