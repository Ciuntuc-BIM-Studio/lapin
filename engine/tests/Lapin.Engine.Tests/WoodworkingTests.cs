using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Woodworking, stage S1 (decision 1573, docs/plan-woodworking.md): a board's grain (longest side by default, vertical, horizontal or
/// drawn) stored on a part's body or on a placed part, measured on the body as built; the part list grouped as the casework cut list
/// with its thickness from the real body and its length along the grain; the grain laid on the bodies for the 3D view; STEP filtered by
/// the boards' properties into one file per group with valid ISO 10303-21 files; each command one undo step.
/// </summary>
public sealed class WoodworkingTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static string Carcass(Fixture f) => (string)f.Run("studio.addBuiltinPart", O(("key", "cabinet-carcass")))!["ids"]!.AsArray().Single()!;

    static string Place(Fixture f, string type, double x = 0, double rotation = 0) =>
        (string)f.Run("studio.placePart", O(("typeId", type), ("storeyId", f.Storey), ("at", J(x, 0)), ("rotation", rotation)))!["id"]!;

    /// <summary>The boards of an element as the part list measures them, by name: length, width, thickness in millimetres.</summary>
    static Dictionary<string, (string L, string W, string T, BoardRow Row)> Sizes(Fixture f, string id) =>
        BoardList.Of(f.Session.Reader, [f.Model.Get(id)!]).ToDictionary(b => b.Board, b => (Boards.Mm(b.Size.Length), Boards.Mm(b.Size.Width), Boards.Mm(b.Size.Thickness), b));

    static ScheduleGrid PartList(Fixture f) => new PartListSchedule().Grid(f.Session.Reader);

    [Fact]
    public void A_board_is_measured_along_its_longest_side_unless_its_grain_says_otherwise()
    {
        var f = F();
        var part = Carcass(f);
        var c = Place(f, part);
        // Nothing set: along the longest side. The sides stand 560 deep and 720 high, the bottom lies 564 across and 552 deep.
        var s = Sizes(f, c);
        Assert.Equal(("720", "560", "18"), (s["Left side"].L, s["Left side"].W, s["Left side"].T));
        Assert.Equal(("564", "552", "18"), (s["Bottom"].L, s["Bottom"].W, s["Bottom"].T));
        Assert.Equal(("684", "564", "8"), (s["Back"].L, s["Back"].W, s["Back"].T));
        Assert.False(s["Left side"].Row.GrainSet);
        // Nothing set draws as it always did: no grain travels to the 3D view.
        Assert.All(f.Session.Geometry(c)!.Parts, p => Assert.Null(p.Grain));

        // The part's sides horizontal (the Parts editor), one undo step: across a standing board is front to back.
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Left side"), ("grain", "horizontal"), ("partType", "Carcass side")));
        s = Sizes(f, c);
        Assert.Equal(("560", "720"), (s["Left side"].L, s["Left side"].W));
        Assert.Equal("Carcass side", s["Left side"].Row.PartType);
        Assert.Equal("720", s["Right side"].L);
        // The grain goes with the body to the 3D view, along y in the world; the bodies with none keep none.
        var g = f.Session.Geometry(c)!;
        var side = g.Parts.Single(p => p.Name == "Left side").Grain!.Value;
        Assert.Equal(1, Math.Abs(side.Y), 6);
        Assert.Null(g.Parts.Single(p => p.Name == "Bottom").Grain);
        // Drawn as an instance of the part's shared body, the grain travels with the shared mesh (in the part's own axes).
        var snap = f.Session.Snapshot();
        var item = snap.Render.Single(r => r.NodeId == c);
        var rendered = item.Instance is { } inst ? snap.Meshes!.Single(x => x.Id == inst.Mesh).Parts : item.Parts!;
        Assert.Contains(rendered, p => p.Name == "Left side" && p.Grain is [_, var gy, _] && Math.Abs(Math.Abs(gy) - 1) < 1e-6);
        Assert.Contains(rendered, p => p.Name == "Bottom" && p.Grain == null);
        // One undo step takes it back.
        f.Session.Undo();
        Assert.Equal("720", Sizes(f, c)["Left side"].L);
        Assert.Null(Sizes(f, c)["Left side"].Row.PartType);

        // The placed part's own grain wins over its part's: vertical, on a lying board, is front to back.
        f.Run("studio.setBoard", O(("ids", J(c)), ("grain", "vertical")));
        s = Sizes(f, c);
        Assert.Equal(("552", "564"), (s["Bottom"].L, s["Bottom"].W));
        Assert.Equal(("720", "560"), (s["Left side"].L, s["Left side"].W));
        Assert.True(s["Bottom"].Row.GrainSet);
        f.Session.Undo();
        Assert.Null(f.Model.Get(c)!.Attrs["grain"]);
        f.Session.Redo();
        // A drawn direction in the part's axes (its Y): laid on a side's face, it runs front to back. Turned with the part, the same.
        f.Run("studio.setBoard", O(("ids", J(c)), ("grain", J(0, 1, 0))));
        Assert.Equal("560", Sizes(f, c)["Left side"].L);
        Assert.Equal(J(0, 1, 0).ToJsonString(), f.Model.Get(c)!.Attrs["grain"]!.ToJsonString());
        var turned = Place(f, part, 3, 37);
        f.Run("studio.setBoard", O(("ids", J(turned)), ("grain", J(0, 1, 0))));
        Assert.Equal(("560", "720", "18"), (Sizes(f, turned)["Left side"].L, Sizes(f, turned)["Left side"].W, Sizes(f, turned)["Left side"].T));
        // Cleared: its part's again; a grain that does not read is refused.
        f.Run("studio.setBoard", O(("ids", J(c)), ("grain", null)));
        Assert.Null(f.Model.Get(c)!.Attrs["grain"]);
        Assert.Throws<CommandException>(() => f.Run("studio.setBoard", O(("ids", J(c)), ("grain", "diagonal"))));
    }

    [Fact]
    public void The_part_list_groups_equal_boards_and_reads_the_thickness_from_the_body()
    {
        var f = F();
        var part = Carcass(f);
        var a = Place(f, part, 0);
        var b = Place(f, part, 2);
        var grid = PartList(f);
        Assert.Equal(PartListSchedule.Columns, grid.Columns);
        string[] Row(string board) => [.. grid.Rows.Single(r => r[2] == board)];
        // Two carcasses: each board ×2, the sides apart by name, the length along the grain.
        Assert.Equal(["", "Cabinet carcass", "Left side", "", "", "720", "560", "18", "Longest side", "2"], Row("Left side"));
        Assert.Equal("2", Row("Back")[9]);
        Assert.Equal(5, grid.Rows.Count);
        // One carcass with thicker panels: its boards are rows of their own, 25 thick, read from the body, not from a parameter's name.
        f.Run("studio.setPartValues", O(("ids", J(b)), ("values", O(("T", 0.025)))));
        grid = PartList(f);
        Assert.Contains(grid.Rows, r => r[2] == "Left side" && r[7] == "25" && r[9] == "1");
        Assert.Contains(grid.Rows, r => r[2] == "Left side" && r[7] == "18" && r[9] == "1");
        Assert.Contains(grid.Rows, r => r[2] == "Bottom" && r[5] == "552" && r[6] == "550" && r[7] == "25");
        // A part type and a grain of its own split a row; the assembly is its group's name.
        f.Run("studio.setBoard", O(("ids", J(a)), ("grain", "vertical"), ("partType", "Carcass")));
        f.Run("group.create", O(("ids", J(a)), ("name", "Kitchen base")));
        grid = PartList(f);
        Assert.Contains(grid.Rows, r => r[0] == "Kitchen base" && r[2] == "Bottom" && r[3] == "Carcass" && r[5] == "552" && r[6] == "564" && r[8] == "Vertical");
        // A plain Studio box is no board until it says it is one.
        f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(6, 0)), ("width", 0.4), ("length", 0.3), ("height", 0.02)));
        var count = PartList(f).Rows.Count;
        var box = f.Model.Entities.Single(e => e.Str("shape") == "box").Id;
        f.Run("studio.setBoard", O(("ids", J(box)), ("partType", "Shelf")));
        grid = PartList(f);
        Assert.Equal(count + 1, grid.Rows.Count);
        Assert.Contains(grid.Rows, r => r[3] == "Shelf" && r[5] == "400" && r[6] == "300" && r[7] == "20");
    }

    static int Products(string step) => Regex.Matches(step, @"=PRODUCT\(").Count;

    static void ValidStep(string text)
    {
        Assert.StartsWith("ISO-10303-21;", text);
        Assert.Contains("HEADER;", text);
        Assert.Contains("FILE_SCHEMA(('AUTOMOTIVE_DESIGN", text);
        Assert.Contains("DATA;", text);
        Assert.EndsWith("END-ISO-10303-21;", text.TrimEnd());
    }

    [Fact]
    public void Step_by_property_keeps_only_the_boards_that_hold_and_writes_a_file_per_group()
    {
        var f = F();
        var part = Carcass(f);
        Place(f, part, 0);
        var b = Place(f, part, 2);
        f.Run("studio.setPartValues", O(("ids", J(b)), ("values", O(("T", 0.025)))));
        // Nothing new asked: one file, each carcass one product, as before.
        var (whole, _) = StepExport.Bytes(f.Session, "p.step");
        Assert.Equal(2, Products(Encoding.UTF8.GetString(whole)));
        // Thickness 18: the first carcass's four 18 mm boards, each a product of its own; its back (8) and the other's boards stay out.
        var only = StepExport.Files(f.Session, "p", new StepExportOptions { Where = [new FieldCondition("Thickness", "=", "18")], Boards = true });
        var one = Assert.Single(only);
        Assert.Equal("p.step", one.Name);
        Assert.Equal(4, one.Result.Solids);
        Assert.Equal(4, Products(Encoding.UTF8.GetString(one.Bytes)));
        ValidStep(Encoding.UTF8.GetString(one.Bytes));
        // A file per thickness, named by it, the boards of each and nothing else.
        var files = StepExport.Files(f.Session, "p", new StepExportOptions { GroupBy = ["Thickness"], Boards = true });
        Assert.Equal(["p_18.step", "p_25.step", "p_8.step"], files.Select(x => x.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal([4, 4, 2], files.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Result.Solids).ToArray());
        foreach (var x in files) ValidStep(Encoding.UTF8.GetString(x.Bytes));
        // Elements as products, each with only its boards that hold; laid flat: thickness up, the grain along X, in a row.
        var elements = Assert.Single(StepExport.Files(f.Session, "p", new StepExportOptions { Where = [new FieldCondition("Thickness", "≥", "18")] }));
        Assert.Equal(2, Products(Encoding.UTF8.GetString(elements.Bytes)));
        Assert.Equal(8, elements.Result.Solids);
        var flat = Assert.Single(StepExport.Files(f.Session, "p", new StepExportOptions { Where = [new FieldCondition("Board", "=", "Left side")], Flat = true }));
        Assert.Equal(2, flat.Result.Solids);
        Assert.Contains("Laid flat", string.Join(" ", flat.Result.Notes));
        // Any field of the element: its class, the one it is written as (a carcass is furniture, in-app report #355).
        Assert.Equal(10, Assert.Single(StepExport.Files(f.Session, "p", new StepExportOptions { Where = [new FieldCondition("@class", "contains", "Furnishing")], Boards = true })).Result.Solids);
    }

    [Fact]
    public void A_board_laid_flat_has_its_grain_along_x_and_its_thickness_up()
    {
        var f = F();
        var c = Place(f, Carcass(f), 1, 30);
        var side = BoardList.Of(f.Session.Reader, [f.Model.Get(c)!]).Single(b => b.Board == "Left side");
        var flat = Boards.Flat(side.Part.Solid, side.Size, new Vec3(0, 0, 0));
        var (lo, hi) = Measure.Bounds(flat)!.Value;
        Assert.Equal(0.72, hi.X - lo.X, 6);
        Assert.Equal(0.56, hi.Y - lo.Y, 6);
        Assert.Equal(0.018, hi.Z - lo.Z, 6);
        Assert.Equal(0, lo.X, 6);
        Assert.Equal(Measure.Volume(side.Part.Solid), Measure.Volume(flat), 9);
    }

    [Fact]
    public void File_names_are_safe_on_every_system()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Assert.Equal("p_Oak_none.step", StepExport.SafeName("p", ["Oak", ""], taken));
        Assert.Equal("p_a_b_c_.step", StepExport.SafeName("p", ["a/b:c?"], taken));
        Assert.Equal("_CON.step", StepExport.SafeName("CON", [], taken));
        Assert.Equal("p_oak_none (2).step", StepExport.SafeName("p", ["oak", " "], taken));
        Assert.Equal("p_18,5.step", StepExport.SafeName("p", ["18.5"], taken));
        Assert.True(StepExport.SafeName("p", [new string('x', 300)], taken).Length <= 105);
    }

    static JsonObject Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, frame) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        var o = (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
        if (o["error"] is { } err) throw new InvalidOperationException((string)err!);
        return o["result"] as JsonObject ?? [];
    }

    [Fact]
    public void Several_files_go_into_a_folder_on_the_desktop_or_one_zip()
    {
        var f = F();
        var part = Carcass(f);
        Place(f, part, 0);
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var folder = Path.Combine(Path.GetTempPath(), "lapin-wood-" + Guid.NewGuid().ToString("N"));
        try
        {
            var r = Call(d, "project.exportStep", O(("groupBy", J("Thickness")), ("boards", true), ("folder", folder)));
            Assert.Equal(2, r["written"]!.AsArray().Count);
            var names = Directory.GetFiles(folder).Select(x => Path.GetFileName(x)!).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(["project_18.step", "project_8.step"], names);
            foreach (var file in Directory.GetFiles(folder)) ValidStep(File.ReadAllText(file));
            // A zip at a path: the same files inside.
            var zipPath = Path.Combine(folder, "boards.zip");
            Call(d, "project.exportStep", O(("groupBy", J("Thickness")), ("boards", true), ("path", zipPath), ("where", J(O(("field", "Thickness"), ("op", "≥"), ("value", "8"))))));
            using var zip = ZipFile.OpenRead(zipPath);
            Assert.Equal(["project_18.step", "project_8.step"], zip.Entries.Select(e => e.Name).Order(StringComparer.Ordinal).ToArray());
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void Its_grain_and_part_type_go_to_ifc_and_the_part_tree()
    {
        var f = F();
        var part = Carcass(f);
        var c = Place(f, part);
        f.Run("studio.updatePartBody", O(("partId", part), ("name", "Back"), ("partType", "Back")));
        f.Run("studio.setBoard", O(("ids", J(c)), ("grain", "vertical")));
        var set = new StudioBoards().Sets(f.Model, f.Model.Get(c)!).Single();
        Assert.Equal(StudioBoards.SetName, set.Name);
        Assert.Contains(set.Properties, p => p.Name == "Grain" && (string)p.Value! == "Vertical");
        Assert.Contains(set.Properties, p => p.Name == "Back part type");
        var tree = f.Session.Query("studio.partTree", O(("id", c)))!.ToJsonString();
        Assert.Contains("\"partType\":\"Back\"", tree);
        var boards = f.Session.Query("studio.boards", O(("id", c)))!.AsArray();
        Assert.Equal(5, boards.Count);
        Assert.Contains(boards, x => (string?)x!["board"] == "Back" && (string?)x["partType"] == "Back");
    }
}
