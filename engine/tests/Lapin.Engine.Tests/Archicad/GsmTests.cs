using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Archicad.Gsm;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Stage AC4 (docs/plan-bim-bridge.md §8, docs/gsm-format.md, decision 1061): Archicad library parts read without Archicad and made Lapin
/// types. The parts are Lapin's own (fixtures/gsm/make.py writes their XML; Archicad 29's LP_XMLConverter compiled them), so the tests need
/// neither Archicad nor Graphisoft's library: a window whose frame is worked out by formulas, a door, a column, a steel beam, a chair and
/// a macro with a dictionary.
/// </summary>
public sealed class GsmTests(ITestOutputHelper output)
{
    static string Folder([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "fixtures", "gsm");

    static string File(string name) => Path.Combine(Folder(), "gsm", name + ".gsm");

    static GdlPart Read(string name) => GsmReader.Read(File(name));

    static JsonObject Source(string name) => new() { ["name"] = name + ".gsm", ["path"] = File(name) };

    static JsonArray Sources(params string[] names) => [.. names.Select(n => (JsonNode)Source(n))];

    [Fact]
    public void A_library_part_is_read_with_its_parameters_scripts_and_subtype()
    {
        var w = Read("Lapin Test Window");
        Assert.Equal("Lapin Test Window", w.Name);
        Assert.Equal(Guid.Parse("B230016F-55C7-4438-9AFF-9178C3333714"), w.MainGuid);
        Assert.Equal(46, w.Version);
        Assert.True(w.Placeable);
        Assert.Equal("Window (Wall)", GdlSubtypes.Name(w));
        Assert.Equal("window", GdlSubtypes.Kind(w));
        Assert.Equal(GdlSubtypes.GeneralObject, w.Ancestry[0]);

        // Sizes, types, flags and descriptions as written.
        var a = w.Parameter("A")!;
        Assert.Equal(("Length", "Width", 1.2), (a.Type, a.Description, (double)a.Value!));
        Assert.True(a.Flags.HasFlag(GdlFlags.Fix));
        var z = w.Parameter("ZZYZX")!;
        Assert.True(z.Hidden && z.Flags.HasFlag(GdlFlags.Fix));
        Assert.True(w.Parameter("gs_frame_width")!.Flags.HasFlag(GdlFlags.Child));
        Assert.True(w.Parameter("openAngle")!.Flags.HasFlag(GdlFlags.BoldName));
        Assert.Equal(("Angle", 30.0), (w.Parameter("openAngle")!.Type, (double)w.Parameter("openAngle")!.Value!));
        Assert.Equal(("String", "Top Hung"), (w.Parameter("gs_optype_01")!.Type, (string)w.Parameter("gs_optype_01")!.Value!));
        Assert.Equal(("Boolean", true), (w.Parameter("gs_window_handle")!.Type, (bool)w.Parameter("gs_window_handle")!.Value!));
        Assert.Equal(("Integer", 1), (w.Parameter("nPanes")!.Type, (int)w.Parameter("nPanes")!.Value!));
        Assert.Equal(("Material", 17), (w.Parameter("gs_frame_mat")!.Type, (int)w.Parameter("gs_frame_mat")!.Value!));
        Assert.Equal(("PenColor", 4), (w.Parameter("gs_cont_pen")!.Type, (int)w.Parameter("gs_cont_pen")!.Value!));
        Assert.Equal("Title", w.Parameter("t_frame")!.Type);
        Assert.Equal("Separator", w.Parameter("sep1")!.Type);
        Assert.Equal(-0.05, (double)w.Parameter("negOffset")!.Value!);

        // Arrays row by row: a list of lengths, a 2 × 2 grid of integers, a list of texts.
        var offsets = w.Parameter("offsets")!;
        Assert.Equal((3, 0), (offsets.Rows, offsets.Columns));
        Assert.Equal([0.1, 0.2, 0.3], ((JsonArray)offsets.Value!).Select(x => (double)x!));
        var grid = w.Parameter("grid")!;
        Assert.Equal((2, 2), (grid.Rows, grid.Columns));
        Assert.Equal([1, 2, 3, 4], ((JsonArray)grid.Value!).Select(x => (int)x!));
        Assert.Equal(["left", "right"], ((JsonArray)w.Parameter("labels")!.Value!).Select(x => (string)x!));

        // Every script kind, the comment, keywords and copyright.
        Assert.Equal(["2d", "3d", "master", "parameter", "properties", "ui"], w.Scripts.Keys.Order());
        Assert.StartsWith("! master", w.Script("master")!.Trim());
        Assert.Contains("PARAMETERS clearWidth", w.Script("parameter"));
        Assert.Equal("BLOCK A, gs_frame_thk, B", w.Script("3d")!.Trim());
        Assert.Equal("A window made for Lapin's tests: its frame worked out by formulas.", w.Comment);
        Assert.Equal("window, test, Lapin", w.Keywords);
        Assert.Equal(("Lapin tests", "MIT", "1.0"), (w.Author, w.License, w.LicenseVersion));
    }

    [Fact]
    public void Descriptions_after_a_dictionary_and_a_macro_are_read()
    {
        var m = Read("Lapin Test Macro");
        Assert.False(m.Placeable);
        Assert.Equal("macro", GdlSubtypes.Kind(m));
        Assert.Equal("Dictionary", m.Parameter("settings")!.Type);
        Assert.Equal("Settings", m.Parameter("settings")!.Description);
        Assert.Equal(("After The Dictionary", 0.5), (m.Parameter("after")!.Description, (double)m.Parameter("after")!.Value!));
    }

    [Fact]
    public void Files_that_are_not_library_parts_say_so()
    {
        Assert.Contains("not an Archicad library part", Assert.Throws<GsmException>(() => GsmReader.Read(new byte[100], "x")).Message);
        var b = System.IO.File.ReadAllBytes(File("Lapin Test Door"));
        b[0] = (byte)'M'; b[1] = (byte)'M';
        Assert.Contains("PowerPC", Assert.Throws<GsmException>(() => GsmReader.Read(b, "x")).Message);
        var cut = System.IO.File.ReadAllBytes(File("Lapin Test Door"))[..600];
        Assert.Throws<GsmException>(() => GsmReader.Read(cut, "x"));
    }

    static Dictionary<string, GdlFormula> Formulas(string part) => GdlFormulas.Read(Read(part)).Formulas.ToDictionary(f => f.Parameter);

    [Fact]
    public void Parameter_and_master_script_relations_become_Lapin_formulas_where_safe()
    {
        var f = Formulas("Lapin Test Window");
        foreach (var x in f.Values) output.WriteLine($"{x.Parameter}: {x.Lapin ?? "—"}  {x.Why}");
        // Locals of the master script put in; an IF … ELSE … ENDIF on both sides.
        Assert.Equal("A - 2 * gs_frame_width - if(nPanes > 1; 0.02; 0)", f["clearWidth"].Lapin);
        Assert.Equal("B - 2 * gs_frame_width", f["clearHeight"].Lapin);
        // A parameter set once reads by its name.
        Assert.Equal("(clearWidth - 2 * gs_sash_width) * (clearHeight - 2 * gs_sash_width)", f["glassArea"].Lapin);
        Assert.Equal("if(gs_optype_01 == \"Top Hung\"; 15; max(30; atan2(1; 1) * 2))", f["openAngle"].Lapin);
        // A one-line IF over a value set before; SQR is the square, ROUND_INT round.
        Assert.Equal("if(gs_frame_thk > 0.1; gs_frame_thk ^ 2 + round(A) / 10; 0.15)", f["sillBoard"].Lapin);
        // Not translated, with why: a GDL global, itself, a loop.
        Assert.Null(f["headroom"].Lapin);
        Assert.Contains("WALL_THICKNESS", f["headroom"].Why);
        Assert.Contains("reads itself", f["reveal"].Why);
        Assert.Contains("loop", f["negOffset"].Why);
        Assert.Equal("PARAMETERS headroom = WALL_THICKNESS - gs_frame_thk", f["headroom"].Gdl);
        Assert.Equal("parameter", f["headroom"].Script);
        // Every translated formula reads in Lapin's language.
        foreach (var x in f.Values.Where(x => x.Lapin != null)) ParamFormulas.Check(x.Lapin!);
        // Value lists of texts.
        var values = GdlFormulas.Read(Read("Lapin Test Window")).Values;
        Assert.Equal(["Fixed Glass", "Side Hung", "Top Hung", "Bottom Hung"], values["gs_optype_01"]);
    }

    [Theory]
    [InlineData("PARAMETERS x = SQRT(ABS(A - B)) + MIN(A, B, 1)", "x", "sqrt(abs(A - B)) + min(A; B; 1)")]
    [InlineData("x = INT(A / 0.3) * 0.3 + FRA(B)", "x", "floor(A / 0.3) * 0.3 + (B - floor(B))")]
    [InlineData("x = A MOD 0.5 + B DIV 2", "x", "A % 0.5 + floor(B / 2)")]
    [InlineData("x = (A > 1 AND B <= 2) OR NOT(A = B) OR A <> 1 OR A # 2", "x", "(A > 1 and B <= 2) or (not (A == B)) or A != 1 or A != 2")]
    [InlineData("x = -A ^ 2 + 2 ** 3", "x", "(-A) ^ 2 + 2 ^ 3")]
    [InlineData("x = SIN(30) * COS(A) / TAN(45) + PI", "x", "sin(30) * cos(A) / tan(45) + pi")]
    [InlineData("x = A - (B - 1)", "x", "A - (B - 1)")]
    [InlineData("x = A / (B * 2)", "x", "A / (B * 2)")]
    [InlineData("IF A > 1 THEN\n  x = 1\nELSE\n  IF B > 1 THEN\n    x = 2\n  ELSE\n    x = 3\n  ENDIF\nENDIF", "x", "if(A > 1; 1; if(B > 1; 2; 3))")]
    [InlineData("_t = A * 2 ! a local\nPARAMETERS x = _t + _t", "x", "A * 2 + A * 2")]
    public void GDL_expressions_translate(string script, string name, string lapin)
    {
        var f = GdlFormulas.Read(Part(script, name)).Formulas.Single(x => x.Parameter == name);
        Assert.Equal(lapin, f.Lapin);
        ParamFormulas.Check(f.Lapin!);
    }

    [Theory]
    [InlineData("IF A > 1 THEN x = 1", "x", "the user's value")]
    [InlineData("x = A[1]", "x", "array")]
    [InlineData("x = REQUEST(\"Name_of_program\", \"\", y)", "x", "asks Archicad")]
    [InlineData("x = EXP(A)", "x", "EXP")]
    [InlineData("GOSUB 100\nx = 1\nEND\n100:\nx = 2\nRETURN", "x", "subroutine")]
    [InlineData("IF A > 1 THEN GOTO 10\nx = 1\n10:", "x", "GOTO")]
    [InlineData("CALL \"m\" PARAMETERS ALL RETURNED_PARAMETERS r\n_v = r\nx = _v", "x", "r")]
    public void GDL_that_cannot_be_said_safely_keeps_its_value_and_says_why(string script, string name, string why)
    {
        var f = GdlFormulas.Read(Part(script, name)).Formulas.Single(x => x.Parameter == name);
        Assert.Null(f.Lapin);
        Assert.Contains(why, f.Why, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A part read from the window's bytes, its master script the one given (its parameters: A, B, x).</summary>
    static GdlPart Part(string master, string name)
    {
        var w = Read("Lapin Test Window");
        return w with
        {
            Parameters = [w.Parameter("A")!, w.Parameter("B")!, new GdlParameter(name, "RealNum", "", GdlFlags.None, JsonValue.Create(0.0))],
            Scripts = new Dictionary<string, string> { ["master"] = master },
        };
    }

    [Fact]
    public void The_report_says_what_each_part_becomes()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule());
        var r = (JsonObject)f.Session.Query("archicad.libraryParts", new JsonObject { ["sources"] = Sources("Lapin Test Window", "Lapin Test Door", "Lapin Test Column", "Lapin Test Beam IPE", "Lapin Test Chair", "Lapin Test Macro") })!;
        var parts = ((JsonArray)r["parts"]!).OfType<JsonObject>().ToDictionary(p => (string)p["name"]!);
        foreach (var p in parts.Values) output.WriteLine($"{p["name"]}: {p["kind"]} {p["makes"]} {p["size"]} {p["why"]}");
        Assert.Equal((6, 4), ((int)r["files"]!, (int)r["makes"]!));
        Assert.Equal(("window", true, "1200 × 1400"), ((string)parts["Lapin Test Window"]["kind"]!, (bool)parts["Lapin Test Window"]["makes"]!, (string?)parts["Lapin Test Window"]["size"]));
        Assert.Equal(("door", true), ((string)parts["Lapin Test Door"]["kind"]!, (bool)parts["Lapin Test Door"]["makes"]!));
        Assert.Equal(("column", "300 × 400"), ((string)parts["Lapin Test Column"]["kind"]!, (string?)parts["Lapin Test Column"]["size"]));
        Assert.Equal(("beam", "IPE 300"), ((string)parts["Lapin Test Beam IPE"]["kind"]!, (string?)parts["Lapin Test Beam IPE"]["size"]));
        var chair = parts["Lapin Test Chair"];
        Assert.Equal(("object", false, "500 × 550 × 850", "Furnishing"), ((string)chair["kind"]!, (bool)chair["makes"]!, (string?)chair["size"], (string?)chair["subtype"]));
        Assert.Contains("3D script", (string)chair["why"]!);
        Assert.Equal(("macro", false), ((string)parts["Lapin Test Macro"]["kind"]!, (bool)parts["Lapin Test Macro"]["makes"]!));
        // The window's parameters: visible ones of kinds Lapin holds; hidden, attributes and arrays counted out.
        var win = parts["Lapin Test Window"];
        Assert.Equal(18, (int)win["carried"]!);
        Assert.Equal((2, 2, 3), ((int)win["leftOut"]!["hidden"]!, (int)win["leftOut"]!["attributes"]!, (int)win["leftOut"]!["arrays"]!));
        Assert.Equal(5, (int)win["translated"]!);
        Assert.Equal(8, ((JsonArray)win["formulas"]!).Count);
        Assert.Equal(("Lapin tests", "MIT 1.0"), ((string?)win["author"], (string?)win["license"]));
    }

    [Fact]
    public void Loading_makes_the_types_in_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule());
        var before = f.Model.Entities.Count();
        var r = (JsonObject)f.Run("archicad.loadLibraryParts", new JsonObject { ["sources"] = Sources("Lapin Test Window", "Lapin Test Door", "Lapin Test Column", "Lapin Test Beam IPE", "Lapin Test Chair") })!;
        var made = ((JsonArray)r["made"]!).OfType<JsonObject>().ToDictionary(x => (string)x["name"]!, x => f.Model.Get((string)x["id"]!)!);
        Assert.Equal(4, made.Count);

        // The window: its sizes, frame, sash and glass from Graphisoft's names, top-hung as its opening type says, with a handle.
        var window = made["Lapin Test Window"];
        Assert.Equal(IfcClass.WindowType, window.Class);
        var ws = JoinerySpec.From(window.Attrs["spec"])!;
        Assert.Equal((1.2, 1.4), (ws.Width, ws.Height));
        Assert.Equal((0.068, 0.082), (ws.Frame.Width, ws.Frame.Depth));
        Assert.Equal((0.077, 0.076, 0.024), (ws.Sash.Width, ws.Sash.Depth, ws.Sash.GlassThickness));
        Assert.Equal("top-hung", Assert.Single(ws.Panels).Operation);
        Assert.NotEqual("none", ws.Hardware?.Handle);
        // Its parameters, the translated formulas worked out by Lapin as GDL would: clear width 1.2 − 2 × 0.068 = 1.064.
        var ps = ((JsonArray)window.Attrs["params"]!).OfType<JsonObject>().ToDictionary(p => (string)p["name"]!);
        Assert.Equal("A - 2 * gs_frame_width - if(nPanes > 1; 0.02; 0)", (string?)ps["clearWidth"]["formula"]);
        var eval = Expr.EvalValue((string)ps["glassArea"]["formula"]!, n => n switch
        {
            "clearWidth" => XValue.Of(1.064), "clearHeight" => XValue.Of(1.264), "gs_sash_width" => XValue.Of(0.077), _ => null,
        });
        Assert.Equal((1.064 - 0.154) * (1.264 - 0.154), eval.Number!.Value, 9);
        Assert.Equal("choice", (string?)ps["gs_optype_01"]["kind"]);
        Assert.Equal(0.1, (double)ps["headroom"]["value"]!);
        Assert.Equal("number", (string?)ps["negOffset"]["kind"]);
        // The part it came from, and the GDL left untranslated.
        var origin = (JsonObject)window.Attrs["archicadPart"]!;
        Assert.Equal(("Lapin Test Window", "B230016F-55C7-4438-9AFF-9178C3333714", "Window (Wall)"), ((string?)origin["name"], (string?)origin["guid"], (string?)origin["subtype"]));
        Assert.Contains(((JsonArray)origin["gdl"]!).OfType<JsonObject>(), g => (string?)g["parameter"] == "headroom");

        // The door: side-hung, hinged as Archicad's opening side R says (Lapin's left), no handle, its leaf 45 mm.
        var ds = JoinerySpec.From(made["Lapin Test Door"].Attrs["spec"])!;
        Assert.Equal(IfcClass.DoorType, made["Lapin Test Door"].Class);
        Assert.Equal((0.9, 2.1, 0.045), (ds.Width, ds.Height, ds.Sash.LeafThickness));
        Assert.Equal((0.05, 0.12), (ds.Frame.Width, ds.Frame.Depth));
        Assert.Equal("swing-left", Assert.Single(ds.Panels).Operation);
        Assert.Equal("none", ds.Hardware?.Handle);

        // The column 300 × 400, 2.8 m; the beam of the catalogue's IPE 300.
        Assert.Equal(IfcClass.ColumnType, made["Lapin Test Column"].Class);
        var cs = (JsonObject)made["Lapin Test Column"].Attrs["section"]!;
        Assert.Equal(("rectangle", 0.3, 0.4, 2.8), ((string?)cs["kind"], (double)cs["width"]!, (double)cs["depth"]!, (double)made["Lapin Test Column"].Attrs["height"]!));
        Assert.Equal(IfcClass.BeamType, made["Lapin Test Beam IPE"].Class);
        var bs = (JsonObject)made["Lapin Test Beam IPE"].Attrs["section"]!;
        Assert.Equal(("I", "IPE 300", 0.3), ((string?)bs["kind"], (string?)bs["name"], (double)bs["depth"]!));

        // One step: undone, nothing stays.
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void The_users_name_map_is_read_first()
    {
        // A maker's part naming its frame "FrameDepth" and its opening "OpenType": one more name and one rule in the user's pack.
        var w = Read("Lapin Test Window");
        var maker = w with
        {
            Parameters = [.. w.Parameters.Select(p => p.Name switch
            {
                "gs_frame_thk" => p with { Name = "FrameDepth" },
                "gs_optype_01" => p with { Name = "OpenType", Value = JsonValue.Create("Kipp") },
                _ => p,
            })],
        };
        var pack = """{ "format": "lapin-archicad-name-map", "version": 1, "joinery": { "frameDepth": ["FrameDepth"] }, "windowOperations": [{ "parameter": "OpenType", "equals": "Kipp", "operation": "bottom-hung" }] }""";
        var map = GdlNameMap.Load([pack]);
        Assert.Equal(0.082, map.Number(maker, "joinery", "frameDepth"));
        Assert.Equal(("bottom-hung", "OpenType"), map.Operation(maker, door: false));
        Assert.Null(GdlNameMap.Load().Number(maker, "joinery", "frameDepth"));
        Assert.Contains("not a lapin-archicad-name-map", Assert.Throws<CommandException>(() => GdlNameMap.Load(["{}"])).Message);
        // The live receive asks Tapir for the map's names too.
        Assert.Contains("gs_frame_thk", ArchicadGdl.Names);
        Assert.DoesNotContain("A", ArchicadGdl.Names);
    }

    [Fact]
    public void Parts_given_as_data_are_read_and_bad_ones_listed()
    {
        var f = new Fixture(new ArchitectureModule(), new ArchicadModule());
        var r = (JsonObject)f.Session.Query("archicad.libraryParts", new JsonObject
        {
            ["sources"] = new JsonArray(
                new JsonObject { ["name"] = "Lapin Test Door.gsm", ["data"] = Convert.ToBase64String(System.IO.File.ReadAllBytes(File("Lapin Test Door"))) },
                new JsonObject { ["name"] = "notes.gsm", ["data"] = Convert.ToBase64String("not a part, only some text written here"u8.ToArray()) }),
        })!;
        var parts = ((JsonArray)r["parts"]!).OfType<JsonObject>().ToList();
        Assert.Equal(("door", true), ((string)parts[0]["kind"]!, (bool)parts[0]["makes"]!));
        Assert.Equal(("unread", false), ((string)parts[1]["kind"]!, (bool)parts[1]["makes"]!));
        Assert.Contains("not an Archicad library part", (string)parts[1]["why"]!);
        // Without the structure module, columns are not made, and it says why.
        var c = (JsonObject)((JsonArray)((JsonObject)f.Session.Query("archicad.libraryParts", new JsonObject { ["sources"] = Sources("Lapin Test Column") })!)["parts"]!)[0]!;
        Assert.Equal((false, "this edition has no columns and beams"), ((bool)c["makes"]!, (string?)c["why"]));
    }
}
