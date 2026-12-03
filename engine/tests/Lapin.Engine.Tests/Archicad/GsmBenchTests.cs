using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Lapin.Archicad;
using Lapin.Archicad.Gsm;
using Lapin.Architecture;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The library part reader against Graphisoft's own converter, on a corpus kept outside the repository (docs/gsm-format.md, "The bench"):
/// <c>LAPIN_GSM_CORPUS</c> names a folder in which every <c>…/gsm/x.gsm</c> has <c>…/xml/x.xml</c>, LP_XMLConverter's XML of it
/// (<c>LP_XMLConverter l2x -l UTF8 gsm xml</c>). The converter is a development oracle only: Lapin never runs or ships it. Without the
/// variable the test says so and passes. Compared: the main GUID, placeable, the ancestry, the macros called, every parameter (name, type,
/// description, fixed and flags, value or array), every script, the comment, keywords and copyright. It also counts what AC4 would make
/// of the placeable parts and how many of their scripts' formulas translate.
/// </summary>
public sealed class GsmBenchTests(ITestOutputHelper output)
{
    static readonly Dictionary<string, string> ScriptTags = new()
    {
        ["Script_1D"] = "master", ["Script_2D"] = "2d", ["Script_3D"] = "3d", ["Script_VL"] = "parameter", ["Script_UI"] = "ui", ["Script_PR"] = "properties",
        ["Script_FWM"] = "forwardMigration", ["Script_BWM"] = "backwardMigration",
    };

    static string Unquote(string s)
    {
        s = s.Trim();
        return s.Length >= 2 && s[0] is '"' or '\'' or '`' && s[^1] == s[0] ? s[1..^1] : s;
    }

    [Fact]
    public void The_reader_reads_what_LP_XMLConverter_reads()
    {
        var root = Environment.GetEnvironmentVariable("LAPIN_GSM_CORPUS");
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) { output.WriteLine("LAPIN_GSM_CORPUS is not set: the bench is skipped."); return; }
        var files = Directory.GetFiles(root, "*.gsm", SearchOption.AllDirectories);
        var counts = new Dictionary<string, int>();
        void Count(string k, int n = 1) => counts[k] = counts.GetValueOrDefault(k) + n;
        var problems = new List<string>();
        void Problem(string file, string what) { Count("problem"); if (problems.Count < 40) problems.Add($"{Path.GetFileName(file)}: {what}"); }
        var map = GdlNameMap.Load();
        var kinds = new Dictionary<string, int>();
        foreach (var gsm in files)
        {
            var parts = gsm.Split(Path.DirectorySeparatorChar);
            var at = Array.LastIndexOf(parts, "gsm");
            if (at < 0) continue;
            parts[at] = "xml";
            var xmlPath = Path.ChangeExtension(string.Join(Path.DirectorySeparatorChar, parts), ".xml");
            if (!File.Exists(xmlPath)) { Count("no xml"); continue; }
            GdlPart p;
            try { p = GsmReader.Read(gsm); }
            catch (GsmException e) { Problem(gsm, "not read: " + e.Message); continue; }
            Count("parts");
            var x = XDocument.Load(xmlPath).Root!;
            if (!string.Equals((string?)x.Attribute("MainGUID"), p.MainGuid.ToString(), StringComparison.OrdinalIgnoreCase)) Problem(gsm, "main GUID");
            if (((string?)x.Attribute("IsPlaceable") == "true") != p.Placeable) Problem(gsm, "placeable");
            var anc = x.Element("Ancestry")?.Elements("MainGUID").Select(e => Guid.Parse(e.Value)).ToList() ?? [];
            if (!anc.SequenceEqual(p.Ancestry)) Problem(gsm, "ancestry");
            var macros = x.Element("CalledMacros")?.Elements("Macro").Select(m => (Unquote(m.Element("MName")!.Value), Guid.Parse(m.Element("MainGUID")!.Value))).ToList() ?? [];
            if (!macros.SequenceEqual(p.Macros.Select(m => (m.Name, m.Guid)))) Problem(gsm, "macros");
            // Parameters.
            var xps = x.Element("ParamSection")?.Element("Parameters")?.Elements().ToList() ?? [];
            if (xps.Count != p.Parameters.Count) { Problem(gsm, $"{p.Parameters.Count} parameters, the XML {xps.Count}"); continue; }
            for (var i = 0; i < xps.Count; i++)
            {
                var xp = xps[i];
                var gp = p.Parameters[i];
                Count("parameters");
                if ((string?)xp.Attribute("Name") != gp.Name) { Problem(gsm, $"parameter {i} name"); continue; }
                if (xp.Name.LocalName != gp.Type) Problem(gsm, $"{gp.Name}: type {gp.Type}, the XML {xp.Name.LocalName}");
                if (Unquote(xp.Element("Description")?.Value ?? "") != gp.Description) Problem(gsm, $"{gp.Name}: description");
                var xflags = xp.Element("Flags")?.Elements().Select(e => e.Name.LocalName).ToHashSet() ?? [];
                var flags = (xp.Element("Fix") != null ? GdlFlags.Fix : 0) | (xflags.Contains("ParFlg_Child") ? GdlFlags.Child : 0) | (xflags.Contains("ParFlg_BoldName") ? GdlFlags.BoldName : 0)
                    | (xflags.Contains("ParFlg_Unique") ? GdlFlags.Unique : 0) | (xflags.Contains("ParFlg_Hidden") ? GdlFlags.Hidden : 0);
                if (flags != gp.Flags) Problem(gsm, $"{gp.Name}: flags {gp.Flags}, the XML {flags}");
                if (gp.Type is "Title" or "Separator" or "Dictionary") continue;
                if (xp.Element("ArrayValues") is { } av)
                {
                    var rows = int.Parse(av.Attribute("FirstDimension")!.Value, CultureInfo.InvariantCulture);
                    var cols = int.Parse(av.Attribute("SecondDimension")!.Value, CultureInfo.InvariantCulture);
                    var values = av.Elements("AVal").Select(e => e.Value).ToList();
                    if ((rows, cols) != (gp.Rows, gp.Columns) || gp.Value is not JsonArray arr || arr.Count != values.Count || !values.Zip(arr).All(v => Same(gp.Type, v.First, v.Second)))
                        Problem(gsm, $"{gp.Name}: array");
                    else Count("arrays");
                }
                else if (!Same(gp.Type, xp.Element("Value")?.Value ?? "", gp.Value)) Problem(gsm, $"{gp.Name}: value {gp.Value?.ToJsonString()}, the XML {xp.Element("Value")?.Value}");
            }
            // Scripts, comment, keywords, copyright.
            foreach (var (tag, kind) in ScriptTags)
            {
                var xs = x.Element(tag)?.Value;
                var gs = p.Script(kind);
                if (xs == null && gs == null) continue;
                Count("scripts");
                if ((xs ?? "").Trim() != (gs ?? "").Trim()) Problem(gsm, $"script {kind}");
            }
            if ((x.Element("Comment")?.Value.Trim() is { Length: > 0 } c ? c : null) != p.Comment?.Trim()) Problem(gsm, "comment");
            if ((x.Element("Keywords")?.Value.Trim() is { Length: > 0 } k ? k : null) != p.Keywords?.Trim()) Problem(gsm, "keywords");
            if (x.Element("Copyright") is { } cp && ((string?)cp.Element("Author") ?? "") != (p.Author ?? "")) Problem(gsm, "author");

            // What AC4 makes of it, and its formulas.
            var kind2 = GdlSubtypes.Kind(p);
            kinds[kind2] = kinds.GetValueOrDefault(kind2) + 1;
            if (!p.Placeable) continue;
            var (formulas, _) = GdlFormulas.Read(p);
            if (formulas.Count > 0) Count("placeable parts with formulas");
            Count("formulas", formulas.Count);
            Count("formulas translated", formulas.Count(f => f.Lapin != null));
            foreach (var f in formulas.Where(f => f.Lapin != null)) { try { Lapin.Platform.ParamFormulas.Check(f.Lapin!); } catch (Lapin.Platform.CommandException e) { Problem(gsm, $"formula of {f.Parameter} does not read: {f.Lapin} ({e.Message})"); } }
            foreach (var g in formulas.Where(f => f.Lapin == null).GroupBy(f => Reason(f.Why!))) Count("not translated: " + g.Key, g.Count());
            foreach (var f in formulas.Where(f => f.Lapin == null && Reason(f.Why!) == "other").Take(1)) if (counts.GetValueOrDefault("shown other") < 12) { Count("shown other"); output.WriteLine($"other: {f.Parameter}: {f.Why} | {f.Gdl}"); }
            foreach (var f in formulas.Where(f => f.Lapin != null).Take(1)) if (counts.GetValueOrDefault("shown ok") < 12) { Count("shown ok"); output.WriteLine($"ok: {Path.GetFileName(gsm)} {f.Parameter} = {f.Lapin}   ⟸ {f.Gdl}"); }
            if (kind2 is "door" or "window" && map.Number(p, "joinery", "width") is > 0 && map.Number(p, "joinery", "height") is > 0) Count($"{kind2} types");
            if (kind2 is "door" or "window" && (map.Text(p, "joinery", kind2 == "door" ? "doorOperation" : "windowOperation") is { } op)) Count($"{kind2} opening said ({op})");
            if (kind2 == "column" || kind2 == "beam") Count($"{kind2} {(map.Text(p, kind2, "profile") != null ? "by profile" : "by size")}");
        }
        foreach (var (k, v) in counts.OrderBy(kv => kv.Key)) output.WriteLine($"{k}: {v}");
        foreach (var (k, v) in kinds.OrderBy(kv => kv.Key)) output.WriteLine($"kind {k}: {v}");
        foreach (var pr in problems) output.WriteLine(pr);
        Assert.Equal(0, counts.GetValueOrDefault("problem"));
    }

    [Fact]
    public void The_corpus_parts_Lapin_can_make_are_made()
    {
        var root = Environment.GetEnvironmentVariable("LAPIN_GSM_CORPUS");
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) { output.WriteLine("LAPIN_GSM_CORPUS is not set: the bench is skipped."); return; }
        var files = Directory.GetFiles(root, "*.gsm", SearchOption.AllDirectories);
        var made = new Dictionary<string, int>();
        var skipped = new List<string>();
        var problems = new List<string>();
        foreach (var batch in files.Chunk(60))
        {
            var f = new Fixture(new ArchitectureModule(), new StructureModule(), new ArchicadModule());
            var sources = new JsonArray([.. batch.Select(x => (JsonNode)new JsonObject { ["name"] = Path.GetFileName(x), ["path"] = x })]);
            var report = (JsonObject)f.Session.Query("archicad.libraryParts", new JsonObject { ["sources"] = sources.DeepClone() })!;
            if ((int)report["makes"]! == 0) continue;
            try
            {
                var r = (JsonObject)f.Run("archicad.loadLibraryParts", new JsonObject { ["sources"] = sources.DeepClone() })!;
                foreach (var m in ((JsonArray)r["made"]!).OfType<JsonObject>()) made[(string)m["kind"]!] = made.GetValueOrDefault((string)m["kind"]!) + 1;
                skipped.AddRange(((JsonArray)r["skipped"]!).OfType<JsonObject>().Select(x => $"{x["name"]}: {x["why"]}"));
            }
            catch (Exception e) { problems.Add(problems.Count == 0 ? e.ToString() : e.Message); }
        }
        foreach (var (k, v) in made.OrderBy(kv => kv.Key)) output.WriteLine($"made {k}: {v}");
        output.WriteLine($"skipped: {skipped.Count}");
        foreach (var s in skipped.Take(30)) output.WriteLine("  " + s);
        foreach (var p in problems) output.WriteLine("problem: " + p);
        Assert.Empty(problems);
    }

    static string Reason(string why) =>
        why.Contains("loop") ? "in a loop" : why.Contains("subroutine") ? "in a subroutine" : why.Contains("GOTO") ? "after a GOTO"
        : why.Contains("asks Archicad") ? "asks Archicad" : why.Contains("calls") ? "a function Lapin has not" : why.Contains("array") ? "an array"
        : why.Contains("user's value") ? "only under a condition" : why.Contains("reads itself") ? "reads itself"
        : why.Contains("not one of the part's parameters") ? "a GDL global or variable" : why.Contains("cannot work out") ? "reads one not translated"
        : why.Contains("text") ? "a text operation" : "other";

    static bool Same(string type, string xml, JsonNode? value)
    {
        xml = xml.Trim();
        if (type == "String") return value is JsonValue s && s.TryGetValue<string>(out var t) && t == Unquote(xml);
        // A GDL yes is any number but 0 (Graphisoft's parts hold 100 in some).
        if (type == "Boolean") return value is JsonValue b && b.TryGetValue<bool>(out var bb) && bb == (double.Parse(xml, CultureInfo.InvariantCulture) != 0);
        if (!double.TryParse(xml, NumberStyles.Float, CultureInfo.InvariantCulture, out var want)) return false;
        var got = value is JsonValue v && v.TryGetValue<double>(out var d) ? d : value is JsonValue w && w.TryGetValue<int>(out var i) ? i : double.NaN;
        return Math.Abs(got - want) <= 1e-9 * Math.Max(1, Math.Abs(want));
    }
}
