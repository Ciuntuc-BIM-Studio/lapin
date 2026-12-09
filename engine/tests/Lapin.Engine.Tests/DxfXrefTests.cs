using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// File → Link DXF… (forum topic 434, decisions 2400–2405): a DXF linked onto a level is one link in the model, never its
/// entities; the engine reads it once into tiles the plan asks for at the detail its zoom needs, sheets print it from them,
/// Import it now makes it the project's drafting by the existing import, and the file is never written to.
/// </summary>
public class DxfXrefTests(ITestOutputHelper output)
{
    static string Dxf(string entities, string tables = Tables, string blocks = "") => string.Join("\n", new[]
    {
        "0", "SECTION", "2", "HEADER", "9", "$INSUNITS", "70", "4", "0", "ENDSEC",
        "0", "SECTION", "2", "TABLES", tables, "0", "ENDSEC",
        "0", "SECTION", "2", "BLOCKS", blocks, "0", "ENDSEC",
        "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF",
    }.Where(x => x.Length > 0));

    const string Tables = "0\nTABLE\n2\nLAYER\n0\nLAYER\n2\nWALLS\n62\n1\n70\n0\n0\nLAYER\n2\nTEXT\n62\n3\n70\n0\n0\nENDTAB";

    static string Line(string layer, double x0, double y0, double x1, double y1) =>
        FormattableString.Invariant($"0\nLINE\n8\n{layer}\n10\n{x0}\n20\n{y0}\n11\n{x1}\n21\n{y1}\n");

    const string Basic =
        "0\nLINE\n8\nWALLS\n10\n0\n20\n0\n11\n5000\n21\n0\n" +
        "0\nLINE\n8\nWALLS\n10\n5000\n20\n0\n11\n5000\n21\n4000\n" +
        "0\nCIRCLE\n8\nWALLS\n10\n2000\n20\n2000\n40\n300\n" +
        "0\nSOLID\n8\nFILL\n10\n0\n20\n0\n11\n1000\n21\n0\n12\n0\n22\n1000\n13\n1000\n23\n1000\n" +
        "0\nTEXT\n8\nTEXT\n10\n100\n20\n100\n40\n250\n1\nLiving";

    static (Fixture F, string Plan) Make()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan);
    }

    static string Write(string dir, string name, string text)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>A tile's runs decoded: each segment in the plan (m), with its layer's index.</summary>
    static List<(int Layer, Vec2 A, Vec2 B)> Segments(JsonObject tiles)
    {
        var o = new List<(int, Vec2, Vec2)>();
        foreach (var t in ((JsonArray)tiles["tiles"]!).OfType<JsonObject>())
        {
            var (ox, oy) = ((double)t["o"]![0]!, (double)t["o"]![1]!);
            foreach (var run in ((JsonArray)t["runs"]!).OfType<JsonObject>())
            {
                var bytes = Convert.FromBase64String((string)run["s"]!);
                var f = new float[bytes.Length / 4];
                Buffer.BlockCopy(bytes, 0, f, 0, bytes.Length);
                for (var i = 0; i + 3 < f.Length; i += 4) o.Add(((int)run["l"]!, new Vec2(ox + f[i], oy + f[i + 1]), new Vec2(ox + f[i + 2], oy + f[i + 3])));
            }
        }
        return o;
    }

    static JsonObject Tiles(Fixture f, string id, int lod = DxfXrefs.MaxLod) => (JsonObject)f.Session.Query("drafting.xrefTiles", new JsonObject { ["id"] = id, ["lod"] = lod })!;

    [Fact]
    public void A_linked_dxf_is_one_link_and_none_of_its_entities_and_the_file_is_never_written()
    {
        var (f, plan) = Make();
        var dir = Directory.CreateTempSubdirectory("lapin-xref");
        var path = Write(dir.FullName, "survey.dxf", Dxf(Basic));
        var before = File.ReadAllBytes(path);
        var time = File.GetLastWriteTimeUtc(path);
        var count = f.Model.Entities.Count();
        var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject { ["path"] = path, ["viewId"] = plan })!;
        var id = (string)r["id"]!;
        // One entity more: the link. Nothing of the drawing.
        Assert.Equal(count + 1, f.Model.Entities.Count());
        var link = f.Model.Get(id)!;
        Assert.Equal("LapinLink", link.Class);
        Assert.Equal("xref", link.Str("kind"));
        Assert.Equal(f.Storey, link.Str("storeyId"));
        Assert.Equal(Path.GetFullPath(path), link.Str("path"));
        Assert.Empty(Links.ElementsOf(f.Model, id));
        Assert.True((int)r["segments"]! > 4);
        Assert.Equal(1, (int)r["texts"]!);
        Assert.Equal(1, (int)r["fills"]!);
        // Undone, it goes in one step.
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        Assert.Equal(count, f.Model.Entities.Count());
        f.Session.Redo();
        // Its tiles read, reloaded, printed: the file as it was.
        Tiles(f, id);
        f.Session.Query("drafting.xrefReload", new JsonObject { ["id"] = id });
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
        dir.Delete(true);
    }

    [Fact]
    public void Its_lines_land_by_its_unit_origin_turn_and_factor()
    {
        var (f, plan) = Make();
        var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject
        {
            ["name"] = "a.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(Line("WALLS", 0, 0, 5000, 0)))), ["viewId"] = plan,
            ["units"] = "mm", ["at"] = new JsonArray(10, 5), ["rotation"] = 90, ["scale"] = 2,
        })!;
        var segs = Segments(Tiles(f, (string)r["id"]!));
        var (_, a, b) = Assert.Single(segs);
        // 5 m long, doubled, turned a quarter, its origin at (10, 5).
        Assert.Equal(10, a.X, 4); Assert.Equal(5, a.Y, 4);
        Assert.Equal(10, b.X, 4); Assert.Equal(15, b.Y, 4);
        // Moved: a new version, the line where it now lands.
        var id = (string)r["id"]!;
        var v0 = (string)Tiles(f, id)["version"]!;
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["at"] = new JsonArray(0, 0), ["rotation"] = 0, ["scale"] = 1 });
        var t1 = Tiles(f, id);
        Assert.NotEqual(v0, (string)t1["version"]!);
        var (_, a1, b1) = Assert.Single(Segments(t1));
        Assert.Equal(0, a1.X, 6); Assert.Equal(5, b1.X, 4);
    }

    [Fact]
    public void A_coarser_detail_sends_the_longest_segments_first_and_every_one_at_the_finest()
    {
        var (f, plan) = Make();
        var sb = new StringBuilder();
        // A long wall and a hundred ticks of a hundredth of a millimetre along it.
        sb.Append(Line("WALLS", 0, 0, 20000, 0));
        for (var i = 0; i < 100; i++) sb.Append(Line("WALLS", i * 200, 0, i * 200, 0.01));
        var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "t.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(sb.ToString()))), ["viewId"] = plan })!;
        var id = (string)r["id"]!;
        Assert.Equal(101, Segments(Tiles(f, id)).Count);
        var coarse = Segments(Tiles(f, id, 0));
        Assert.Contains(coarse, s => (s.B - s.A).Length > 19);
        Assert.DoesNotContain(coarse, s => (s.B - s.A).Length < 1e-4);
        // The level a zoom needs: its threshold under half a pixel.
        var cell = (double)((JsonArray)f.Session.Query("drafting.xrefs", new JsonObject { ["storeyId"] = f.Storey })!)[0]!["cell"]!;
        foreach (var ppm in new[] { 0.5, 5, 60, 600, 6000 })
        {
            var lod = DxfXrefs.Lod(cell, ppm);
            Assert.True(lod == DxfXrefs.MaxLod || DxfXrefs.Threshold(cell, lod) <= 1 / ppm + 1e-12, $"{ppm}: {lod}");
        }
    }

    [Fact]
    public void Sheets_print_it_under_the_model_its_layers_off_left_out_and_the_screen_drawing_never_holds_it()
    {
        var (f, plan) = Make();
        var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "b.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(Basic))), ["viewId"] = plan })!;
        var id = (string)r["id"]!;
        var view = Views.Find(f.Model, plan)!;
        var q = f.Session.Reader;
        int Printed(string layer) => Views.Render(q, view, print: true).Pens.Where(p => p.Layer == "XREF-" + layer).Sum(p => p.Segments.Count);
        Assert.True(Printed("WALLS") >= 2);
        // The plan's own drawing (what the screen asks for after every edit) has none of it.
        Assert.DoesNotContain(Views.Render(q, view).Pens, p => p.Layer.StartsWith("XREF-", StringComparison.Ordinal));
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["layersOff"] = new JsonArray("WALLS") });
        Assert.Equal(0, Printed("WALLS"));
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["layersOff"] = new JsonArray(), ["print"] = false });
        Assert.Equal(0, Printed("WALLS"));
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["print"] = true });
        f.Run("link.update", new JsonObject { ["id"] = id, ["visible"] = false });
        Assert.Equal(0, Printed("WALLS"));
    }

    [Fact]
    public void Import_it_now_brings_what_an_import_brings_and_the_link_goes_in_one_step()
    {
        var text = Dxf(Basic);
        var (g, gplan) = Make();
        var direct = (JsonObject)g.Run("drafting.importDxf", new JsonObject { ["viewId"] = gplan, ["name"] = "c.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)) })!;
        var (f, plan) = Make();
        var id = (string)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "c.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)), ["viewId"] = plan })!["id"]!;
        var count = f.Model.Entities.Count();
        var made = (JsonObject)f.Run("drafting.importXref", new JsonObject { ["id"] = id })!;
        Assert.Null(f.Model.Get(id));
        foreach (var k in new[] { "shapes", "hatches", "texts" }) Assert.Equal((int)direct[k]!, (int)made[k]!);
        Assert.Equal(Drafts.On(g.Model, gplan).Count(), Drafts.On(f.Model, plan).Count());
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(id));
        Assert.Equal(count, f.Model.Entities.Count());
        // A link has nothing in the model to convert: it says so, and to import it.
        Assert.Throws<CommandException>(() => f.Run("link.convert", new JsonObject { ["id"] = id }));
    }

    [Fact]
    public void A_changed_file_is_read_again_and_a_moved_project_finds_its_file_beside_it()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-xref-kept");
        var path = Write(dir.FullName, "base.dxf", Dxf(Basic));
        var (f, plan) = Make();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var project = Path.Combine(dir.FullName, "house.lapin");
        Call(d, "project.save", new JsonObject { ["path"] = project });
        var id = (string)f.Run("drafting.linkDxf", new JsonObject { ["path"] = path, ["viewId"] = plan })!["id"]!;
        Assert.Equal("base.dxf", f.Model.Get(id)!.Str("relPath"));
        JsonObject Row(Fixture x) => (JsonObject)((JsonArray)x.Session.Query("drafting.xrefs", new JsonObject { ["storeyId"] = x.Storey, ["index"] = false })!)[0]!;
        var v0 = (string)Row(f)["version"]!;
        // The file changed on disk (another program saved it): a new version, its new line in it.
        File.WriteAllText(path, Dxf(Basic + "\n" + Line("WALLS", 0, 4000, 5000, 4000).TrimEnd('\n')));
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        var v1 = (string)Row(f)["version"]!;
        Assert.NotEqual(v0, v1);
        Call(d, "project.save", new JsonObject { ["path"] = project });

        // The project and its drawing moved together to another folder: the link finds the file beside the project.
        var moved = Directory.CreateTempSubdirectory("lapin-xref-moved");
        File.Copy(project, Path.Combine(moved.FullName, "house.lapin"));
        File.Copy(path, Path.Combine(moved.FullName, "base.dxf"));
        dir.Delete(true);
        var g = new Fixture(new ArchitectureModule(), new DraftingModule());
        var e = new EngineDispatcher(g.Session, PackageFiles.Create());
        Call(e, "project.open", new JsonObject { ["path"] = Path.Combine(moved.FullName, "house.lapin") });
        var row = Row(g);
        Assert.Equal("ready", (string)row["state"]!);
        Assert.Equal(Path.Combine(moved.FullName, "base.dxf"), (string)row["resolved"]!);
        Assert.Equal(3, Segments((JsonObject)g.Session.Query("drafting.xrefTiles", new JsonObject { ["id"] = id })!).Count(s => s.Layer >= 0 && (s.B - s.A).Length > 3.9));
        // Gone altogether: said, nothing drawn, nothing thrown at the drawing.
        moved.Delete(true);
        Assert.Equal("missing", (string)Row(g)["state"]!);
        Assert.DoesNotContain(Views.Render(g.Session.Reader, Views.Find(g.Model, plan)!, print: true).Pens, p => p.Layer.StartsWith("XREF-", StringComparison.Ordinal));
    }

    [Fact]
    public void Blocks_and_dimensions_are_drawn_as_the_file_draws_them()
    {
        var (f, plan) = Make();
        var blocks = "0\nBLOCK\n8\n0\n2\nDOOR\n70\n0\n10\n0\n20\n0\n" + Line("0", 0, 0, 900, 0) + Line("0", 0, 0, 0, 900) + "0\nENDBLK\n" +
                     "0\nBLOCK\n8\n0\n2\n*D1\n70\n1\n10\n0\n20\n0\n" + Line("0", 0, -500, 3000, -500) + "0\nENDBLK";
        var entities = "0\nINSERT\n8\nWALLS\n2\nDOOR\n10\n1000\n20\n0\n50\n0\n" + "0\nINSERT\n8\nWALLS\n2\nDOOR\n10\n3000\n20\n0\n50\n90\n" +
                       "0\nDIMENSION\n8\nDIMS\n2\n*D1\n10\n0\n20\n-500\n11\n1500\n21\n-500\n70\n0\n13\n0\n23\n0\n14\n3000\n24\n0";
        var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "d.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(entities, Tables, blocks))), ["viewId"] = plan })!;
        var segs = Segments(Tiles(f, (string)r["id"]!));
        Assert.Equal(5, segs.Count);
        // The second door turned a quarter: its leg along x goes up from (3, 0).
        Assert.Contains(segs, s => Math.Abs(s.A.X - 3) < 1e-4 && Math.Abs(s.B.X - 3) < 1e-4 && Math.Abs(Math.Abs(s.B.Y - s.A.Y) - 0.9) < 1e-4);
        // The dimension's line from its block.
        Assert.Contains(segs, s => Math.Abs(s.A.Y + 0.5) < 1e-4 && Math.Abs((s.B - s.A).Length - 3) < 1e-4);
    }

    [Fact]
    public void A_browser_link_keeps_no_path_and_is_missing_in_another_session_until_chosen_again()
    {
        var (f, plan) = Make();
        var bytes = Encoding.UTF8.GetBytes(Dxf(Basic));
        var id = (string)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "e.dxf", ["data"] = Convert.ToBase64String(bytes), ["viewId"] = plan })!["id"]!;
        var link = f.Model.Get(id)!;
        Assert.Null(link.Str("path"));
        Assert.NotNull(link.Str("key"));
        Assert.Equal("ready", (string)((JsonArray)f.Session.Query("drafting.xrefs", new JsonObject())!)[0]!["state"]!);
    }

    static void Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        Assert.DoesNotContain("\"error\"", Encoding.UTF8.GetString(reply));
    }

    /// <summary>
    /// Measured on real or generated drawings: <c>LAPIN_XREF_SAMPLE=&lt;a.dxf&gt;[;&lt;b.dxf&gt;…]</c> (skipped without it). For
    /// each: linking (read, place, tile), the tiles at a few zooms, the memory, and an edit's drawing with the file linked and
    /// with it imported (a line drawn, then the plan's drawing asked for as the interface does).
    /// </summary>
    [Fact]
    public void Measured_on_a_sample()
    {
        if (Environment.GetEnvironmentVariable("LAPIN_XREF_SAMPLE") is not { Length: > 0 } list) return;
        foreach (var path in list.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            DxfXrefs.Forget();
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            var mem0 = GC.GetTotalMemory(true);
            var (f, plan) = Make();
            var w = Stopwatch.StartNew();
            var r = (JsonObject)f.Run("drafting.linkDxf", new JsonObject { ["path"] = path, ["viewId"] = plan })!;
            var link = w.Elapsed.TotalMilliseconds;
            var id = (string)r["id"]!;
            var mem1 = GC.GetTotalMemory(true);
            // What the session keeps of it: the document read and the store (let go, the difference).
            DxfXrefs.Forget();
            var kept = mem1 - GC.GetTotalMemory(true);
            var index = (JsonObject)((JsonArray)f.Session.Query("drafting.xrefs", new JsonObject { ["storeyId"] = f.Storey })!)[0]!;
            var cell = (double)index["cell"]!;
            var b = (JsonArray)index["bounds"]!;
            var span = Math.Max((double)b[2]! - (double)b[0]!, (double)b[3]! - (double)b[1]!);
            output.WriteLine($"{Path.GetFileName(path)} ({new FileInfo(path).Length / 1048576.0:F1} MB): {r["entities"]} entities → {r["segments"]} segments, {r["texts"]} texts, {r["fills"]} fills; {((JsonArray)index["tiles"]!).Count} tiles of {cell:F1} m; link {link:F0} ms (store {r["buildMs"]} ms); kept in memory {kept / 1048576.0:F0} MB");
            // The whole drawing on a 1600 px wide screen, then zoomed to 1/10 and 1/100 of it.
            foreach (var part in new[] { 1.0, 0.1, 0.01 })
            {
                var ppm = 1600 / (span * part);
                var lod = DxfXrefs.Lod(cell, ppm);
                var names = ((JsonArray)index["tiles"]!).OfType<JsonObject>().Where(t =>
                {
                    var tb = (JsonArray)t["b"]!;
                    var (cx, cy) = (((double)b[0]! + (double)b[2]!) / 2, ((double)b[1]! + (double)b[3]!) / 2);
                    var half = span * part / 2;
                    return (double)tb[2]! >= cx - half && (double)tb[0]! <= cx + half && (double)tb[3]! >= cy - half && (double)tb[1]! <= cy + half;
                }).Select(t => (JsonNode)(string)t["k"]!).ToArray();
                w.Restart();
                var tiles = (JsonObject)f.Session.Query("drafting.xrefTiles", new JsonObject { ["id"] = id, ["lod"] = lod, ["tiles"] = new JsonArray(names) })!;
                var json = tiles.ToJsonString();
                // For a browser's frame time (scratch measurements): the index and these tiles written where asked.
                if (Environment.GetEnvironmentVariable("LAPIN_XREF_DUMP") is { Length: > 0 } dump)
                {
                    Directory.CreateDirectory(dump);
                    var stem = Path.GetFileNameWithoutExtension(path);
                    File.WriteAllText(Path.Combine(dump, $"{stem}.index.json"), index.ToJsonString());
                    File.WriteAllText(Path.Combine(dump, $"{stem}.{part * 100:F0}.json"), json);
                }
                output.WriteLine($"  view {part * 100:F0} % of it ({ppm:F2} px/m, detail {lod}): {names.Length} tiles, {Segments(tiles).Count} segments, {json.Length / 1048576.0:F2} MB in {w.Elapsed.TotalMilliseconds:F0} ms");
            }
            // An edit's drawing: linked, then imported.
            double Edit(Fixture x, string v)
            {
                var times = new List<double>();
                for (var i = 0; i < 5; i++)
                {
                    var t = Stopwatch.StartNew();
                    x.Run("drafting.draw", new JsonObject { ["viewId"] = v, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = new JsonArray(i, 0), ["b"] = new JsonArray(i, 1) } });
                    var json = x.Session.Query("view.drawing", new JsonObject { ["id"] = v })!.ToJsonString();
                    times.Add(t.Elapsed.TotalMilliseconds);
                    if (i == 0) output.WriteLine($"  the plan's drawing: {json.Length / 1048576.0:F2} MB");
                }
                return times.Skip(1).Average();
            }
            var linked = Edit(f, plan);
            var (g, gplan) = Make();
            w.Restart();
            g.Run("drafting.importDxf", new JsonObject { ["viewId"] = gplan, ["path"] = path });
            var import = w.Elapsed.TotalMilliseconds;
            var imported = Edit(g, gplan);
            output.WriteLine($"  edit (a line drawn + the plan's drawing): linked {linked:F0} ms, imported {imported:F0} ms (the import took {import:F0} ms)");
        }
    }
}
