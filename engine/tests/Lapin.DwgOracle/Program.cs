// Dev-only oracle for the DWG spike: ACadSharp (MIT) vs Lapin's DwgReader. Never shipped.
using System.Diagnostics;
using System.Text;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using LDwg = Lapin.Drawing.Import.Dwg.DwgReader;
using Lapin.Drawing.Import.Dwg;

var supported = LDwg.Supported;

if (args.Length > 0 && args[0] == "gen")
{
    Gen(args[1], args[2]);
    return;
}
if (args.Length > 0 && args[0] == "big")
{
    var dir = args[1];
    var big = new CadDocument();
    big.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
    var layers = Enumerable.Range(0, 50).Select(i => new ACadSharp.Tables.Layer("L" + i) { Color = new ACadSharp.Color((short)(1 + i % 200)) }).ToList();
    foreach (var l in layers) big.Layers.Add(l);
    var rnd = new Random(5);
    double R() => rnd.NextDouble() * 100000;
    var blk = new ACadSharp.Tables.BlockRecord("SYM");
    blk.Entities.Add(new Line(new CSMath.XYZ(0, 0, 0), new CSMath.XYZ(100, 0, 0)));
    blk.Entities.Add(new Circle { Center = new CSMath.XYZ(50, 0, 0), Radius = 20 });
    big.BlockRecords.Add(blk);
    for (var i = 0; i < 200_000; i++) big.Entities.Add(new Line(new CSMath.XYZ(R(), R(), 0), new CSMath.XYZ(R(), R(), 0)) { Layer = layers[i % 50] });
    for (var i = 0; i < 40_000; i++) big.Entities.Add(new Circle { Center = new CSMath.XYZ(R(), R(), 0), Radius = 10 + i % 100, Layer = layers[i % 50] });
    for (var i = 0; i < 20_000; i++) big.Entities.Add(new Arc { Center = new CSMath.XYZ(R(), R(), 0), Radius = 50, StartAngle = 0.1, EndAngle = 2, Layer = layers[i % 50] });
    for (var i = 0; i < 30_000; i++)
    {
        var p = new LwPolyline { IsClosed = i % 2 == 0, Layer = layers[i % 50] };
        var x = R(); var y = R();
        for (var k = 0; k < 8; k++) p.Vertices.Add(new LwPolyline.Vertex(new CSMath.XY(x + k * 100, y + (k % 2) * 50)));
        big.Entities.Add(p);
    }
    for (var i = 0; i < 20_000; i++) big.Entities.Add(new TextEntity { Value = "Room " + i, Height = 250, InsertPoint = new CSMath.XYZ(R(), R(), 0), Layer = layers[i % 50] });
    for (var i = 0; i < 5_000; i++) big.Entities.Add(new MText { Value = "Note " + i + "\\PSecond line", Height = 200, InsertPoint = new CSMath.XYZ(R(), R(), 0), Layer = layers[i % 50] });
    for (var i = 0; i < 20_000; i++) big.Entities.Add(new Insert(blk) { InsertPoint = new CSMath.XYZ(R(), R(), 0), Rotation = i * 0.01, Layer = layers[i % 50] });
    big.Header.Version = ACadVersion.AC1032;
    DwgWriter.Write(Path.Combine(dir, "big_AC1032.dwg"), big);
    big.Header.Version = ACadVersion.AC1018;
    DwgWriter.Write(Path.Combine(dir, "big_AC1018.dwg"), big);
    big.Header.Version = ACadVersion.AC1032;
    using (var w = new ACadSharp.IO.DxfWriter(Path.Combine(dir, "big_AC1032.dxf"), big, false)) w.Write();
    return;
}
if (args.Length > 0 && args[0] == "time")
{
    foreach (var f in args.Skip(1))
    {
        var b = File.ReadAllBytes(f);
        for (var i = 0; i < 2; i++)
        {
            var sw = Stopwatch.StartNew();
            if (f.EndsWith(".dxf")) { var d = Lapin.Drawing.Import.DxfReader.Read(b); Console.WriteLine($"{Path.GetFileName(f)} {b.Length / 1024} KB DxfReader {sw.ElapsedMilliseconds} ms, {d.Entities.Count} records"); }
            else { var r = LDwg.Load(b); Console.WriteLine($"{Path.GetFileName(f)} {b.Length / 1024} KB DwgReader {sw.ElapsedMilliseconds} ms, {r.Document.Entities.Count} records, failed {r.Failed}"); }
        }
        if (!f.EndsWith(".dxf")) { var sw = Stopwatch.StartNew(); using var s = File.OpenRead(f); var d = ACadSharp.IO.DwgReader.Read(s); Console.WriteLine($"  ACadSharp {sw.ElapsedMilliseconds} ms, {d.Entities.Count()} entities"); }
    }
    return;
}
if (args.Length > 0 && args[0] == "fuzz")
{
    var rnd = new Random(int.Parse(args[2]));
    var files2 = Directory.EnumerateFiles(args[1], "*.dwg", SearchOption.AllDirectories).Where(f => new[] { "AC1018", "AC1024", "AC1027", "AC1032" }.Contains(Encoding.ASCII.GetString(File.ReadAllBytes(f), 0, 6))).ToList();
    int ok = 0, refused = 0, other = 0; double worst = 0; string worstF = "";
    var reasons = new Dictionary<string, int>();
    for (var k = 0; k < int.Parse(args[3]); k++)
    {
        var f = files2[rnd.Next(files2.Count)];
        var b = File.ReadAllBytes(f);
        if (rnd.Next(4) == 0) b = b[..rnd.Next(b.Length)];
        else { var hits = 1 + rnd.Next(16); for (var j = 0; j < hits; j++) b[0x100 + rnd.Next(b.Length - 0x100)] = (byte)rnd.Next(256); }
        var sw = Stopwatch.StartNew();
        try { LDwg.Load(b); ok++; }
        catch (InvalidDataException e) { refused++; reasons[e.Message] = reasons.GetValueOrDefault(e.Message) + 1; }
        catch (Exception e) { other++; Console.WriteLine($"{Path.GetFileName(f)}: {e}"); }
        if (sw.Elapsed.TotalMilliseconds > worst) { worst = sw.Elapsed.TotalMilliseconds; worstF = Path.GetFileName(f); }
    }
    Console.WriteLine($"read {ok}, refused {refused}, other exceptions {other}, slowest {worst:0} ms ({worstF})");
    foreach (var (m, c) in reasons.OrderByDescending(x => x.Value).Take(8)) Console.WriteLine($"  {c} {m}");
    return;
}
if (args.Length > 0 && args[0] == "mtext")
{
    foreach (var a in args.Skip(1))
    {
        var d = ACadSharp.IO.DwgReader.Read(a);
        foreach (var m in d.Entities.OfType<MText>()) Console.WriteLine($"{Path.GetFileName(a)} {m.Handle:X} at {m.InsertPoint} dir {m.AlignmentPoint} rot {m.Rotation} h {m.Height}");
    }
    return;
}
if (args.Length > 0 && args[0] == "one")
{
    var r = LDwg.Load(File.ReadAllBytes(args[1]));
    Console.WriteLine($"version {r.Version} units {r.Document.Units} failed {r.Failed} crc {r.ObjectCrcMismatches} pages {r.PageChecksumMismatches}");
    Console.WriteLine("layers: " + string.Join(", ", r.Document.Layers.Values.Take(20).Select(l => $"{l.Name}:{l.Color}:{l.Weight}:{l.LineType}:{(l.On ? "on" : "off")}{(l.Frozen ? ":frozen" : "")}")));
    Console.WriteLine("blocks: " + string.Join(", ", r.Document.Blocks.Values.Take(20).Select(b => $"{b.Name}({b.Entities.Count})")));
    Console.WriteLine("types: " + string.Join(", ", r.ModelTypes.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}")));
    Console.WriteLine("layers(model): " + string.Join(", ", r.ModelLayers.OrderBy(k => k.Key).Take(30).Select(k => $"{k.Key}={k.Value}")));
    Console.WriteLine("skipped: " + string.Join(", ", r.Skipped.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}")));
    foreach (var e in r.Document.Entities.Take(int.Parse(args.Length > 2 ? args[2] : "10"))) Console.WriteLine("  " + e);
    return;
}

var files = new List<string>();
foreach (var a in args)
{
    if (Directory.Exists(a)) files.AddRange(Directory.EnumerateFiles(a, "*.dwg", SearchOption.AllDirectories));
    else files.Add(a);
}
var wanted = new HashSet<string> { "AC1018", "AC1024", "AC1027", "AC1032" };
var sb = new StringBuilder();
sb.AppendLine("| file | version | KB | ours ms | ACadSharp ms | units = | types = | layers = | differences |");
sb.AppendLine("|---|---|---:|---:|---:|---|---|---|---|");
int n = 0, eqT = 0, eqL = 0, eqU = 0, oursFail = 0, acadFail = 0;
foreach (var f in files.OrderBy(x => x))
{
    var bytes = File.ReadAllBytes(f);
    var ver = Encoding.ASCII.GetString(bytes, 0, 6);
    if (!wanted.Contains(ver)) continue;
    var name = Path.GetRelativePath(Path.GetDirectoryName(Path.GetDirectoryName(f)!)!, f);
    // Ours, timed (best of 3 after a warm run).
    DwgResult? ours = null; string? oursErr = null; double oursMs = 0;
    try
    {
        ours = LDwg.Load(bytes);
        oursMs = double.MaxValue;
        for (var i = 0; i < 3; i++) { var sw = Stopwatch.StartNew(); ours = LDwg.Load(bytes); oursMs = Math.Min(oursMs, sw.Elapsed.TotalMilliseconds); }
    }
    catch (Exception e) { oursErr = e.GetType().Name + ": " + e.Message; oursFail++; }
    CadDocument? doc = null; string? acadErr = null; double acadMs = 0;
    try
    {
        var sw = Stopwatch.StartNew();
        using (var s = new MemoryStream(bytes)) doc = ACadSharp.IO.DwgReader.Read(s);
        acadMs = sw.Elapsed.TotalMilliseconds;
    }
    catch (Exception e) { acadErr = e.GetType().Name + ": " + e.Message; acadFail++; }
    n++;
    if (ours == null || doc == null)
    {
        sb.AppendLine($"| {name} | {ver} | {bytes.Length / 1024} | {oursMs:0} | {acadMs:0} | | | | ours: {oursErr ?? "ok"}; ACadSharp: {acadErr ?? "ok"} |");
        continue;
    }
    var at = new Dictionary<string, int>(); var al = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    foreach (var e in doc.Entities)
    {
        var t = e.ObjectName;
        if (e.GetType() == typeof(Insert)) t = "INSERT";
        if (!supported.Contains(t)) continue;
        at[t] = at.GetValueOrDefault(t) + 1;
        al[e.Layer?.Name ?? "0"] = al.GetValueOrDefault(e.Layer?.Name ?? "0") + 1;
    }
    var ot = ours.ModelTypes.Where(k => supported.Contains(k.Key)).ToDictionary(k => k.Key, k => k.Value);
    var diffs = new List<string>();
    foreach (var k in at.Keys.Union(ot.Keys).OrderBy(x => x))
        if (at.GetValueOrDefault(k) != ot.GetValueOrDefault(k)) diffs.Add($"{k} {ot.GetValueOrDefault(k)} vs {at.GetValueOrDefault(k)}");
    var tEq = diffs.Count == 0;
    var ldiff = new List<string>();
    foreach (var k in al.Keys.Union(ours.ModelLayers.Keys, StringComparer.OrdinalIgnoreCase).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        if (al.GetValueOrDefault(k) != ours.ModelLayers.GetValueOrDefault(k)) ldiff.Add($"layer {k} {ours.ModelLayers.GetValueOrDefault(k)} vs {al.GetValueOrDefault(k)}");
    var lEq = ldiff.Count == 0;
    var uEq = (int)doc.Header.InsUnits == ours.Document.Units;
    if (!uEq) diffs.Add($"INSUNITS {ours.Document.Units} vs {(int)doc.Header.InsUnits}");
    diffs.AddRange(ldiff.Take(4));
    if (ours.Failed > 0) diffs.Add($"{ours.Failed} objects unread");
    if (ours.ObjectCrcMismatches > 0) diffs.Add($"{ours.ObjectCrcMismatches} object CRCs");
    if (ours.PageChecksumMismatches > 0) diffs.Add($"{ours.PageChecksumMismatches} page checksums");
    var total = at.Values.Sum();
    if (tEq) eqT++; if (lEq) eqL++; if (uEq) eqU++;
    sb.AppendLine($"| {name} | {ver} | {bytes.Length / 1024} | {oursMs:0.0} | {acadMs:0} | {(uEq ? "yes" : "no")} | {(tEq ? "yes" : "no")} ({total}) | {(lEq ? "yes" : "no")} | {string.Join("; ", diffs)} |");
}
sb.AppendLine();
sb.AppendLine($"files {n}; types equal {eqT}; layers equal {eqL}; units equal {eqU}; ours refused {oursFail}; ACadSharp failed {acadFail}");
Console.WriteLine(sb.ToString());

static void Gen(string from, string to)
{
    Directory.CreateDirectory(to);
    var versions = new[] { ACadVersion.AC1018, ACadVersion.AC1024, ACadVersion.AC1027, ACadVersion.AC1032 };
    // A synthetic drawing with known entities.
    var syn = new CadDocument();
    syn.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
    var walls = new ACadSharp.Tables.Layer("WALLS") { Color = new ACadSharp.Color(1) };
    syn.Layers.Add(walls);
    for (var i = 0; i < 100; i++) syn.Entities.Add(new Line(new CSMath.XYZ(i, 0, 0), new CSMath.XYZ(i, 10, 0)) { Layer = walls });
    for (var i = 0; i < 20; i++) syn.Entities.Add(new Circle { Center = new CSMath.XYZ(i * 5, 20, 0), Radius = 1 + i });
    for (var i = 0; i < 10; i++) syn.Entities.Add(new Arc { Center = new CSMath.XYZ(i, 30, 0), Radius = 2, StartAngle = 0, EndAngle = Math.PI / 2 });
    var pl = new LwPolyline { IsClosed = true, Layer = walls };
    pl.Vertices.Add(new LwPolyline.Vertex(new CSMath.XY(0, 0)));
    pl.Vertices.Add(new LwPolyline.Vertex(new CSMath.XY(10, 0)) { Bulge = 0.5 });
    pl.Vertices.Add(new LwPolyline.Vertex(new CSMath.XY(10, 10)));
    syn.Entities.Add(pl);
    syn.Entities.Add(new TextEntity { Value = "Hello DWG", Height = 2.5, InsertPoint = new CSMath.XYZ(1, 2, 0) });
    syn.Entities.Add(new MText { Value = "First\\PSecond", Height = 3, InsertPoint = new CSMath.XYZ(5, 6, 0) });
    syn.Entities.Add(new ACadSharp.Entities.Point(new CSMath.XYZ(7, 8, 9)));
    var blk = new ACadSharp.Tables.BlockRecord("DOOR");
    blk.Entities.Add(new Line(new CSMath.XYZ(0, 0, 0), new CSMath.XYZ(1, 0, 0)));
    blk.Entities.Add(new Arc { Center = new CSMath.XYZ(0, 0, 0), Radius = 1, StartAngle = 0, EndAngle = Math.PI / 2 });
    syn.BlockRecords.Add(blk);
    for (var i = 0; i < 5; i++) syn.Entities.Add(new Insert(blk) { InsertPoint = new CSMath.XYZ(i * 3, 40, 0), Rotation = i * 0.3, XScale = 2, YScale = 2 });
    foreach (var v in versions)
    {
        syn.Header.Version = v;
        try { DwgWriter.Write(Path.Combine(to, $"synthetic_{v}.dwg"), syn); } catch (Exception e) { Console.WriteLine($"synthetic {v}: {e.Message}"); }
    }
    foreach (var dxf in Directory.EnumerateFiles(from, "*_ascii.dxf"))
    {
        foreach (var v in versions)
        {
            try
            {
                var d = ACadSharp.IO.DxfReader.Read(dxf);
                d.Header.Version = v;
                DwgWriter.Write(Path.Combine(to, Path.GetFileNameWithoutExtension(dxf).Replace("_ascii", "") + $"_as_{v}.dwg"), d);
            }
            catch (Exception e) { Console.WriteLine($"{Path.GetFileName(dxf)} {v}: {e.Message}"); }
        }
    }
}
