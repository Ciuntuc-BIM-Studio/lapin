using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Import;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A linked DXF (File → Link DXF…, forum topic 434, decisions 2400–2405), as Archicad's and AutoCAD's XREF: the file stays
/// where it is and is never written to; the project keeps one link (<see cref="Links.Class"/>, kind <c>xref</c>) with its
/// path, the level it lies on, where it lands (units, origin, turn, factor, or the map) and its layers turned off. None of its
/// entities enter the model, so an edit never draws, sends or saves them again (an import of 230,000 objects made every edit
/// redraw them all). The engine reads the file once into a <see cref="Store"/>: its lines (curves in chords by
/// <see cref="Chords"/>, through <see cref="Drafts.Flatten"/>), solid fills and texts in the plan's coordinates, cut into
/// square tiles, each tile's segments longest first so a coarser copy for the screen is a prefix of them (<see cref="Lod"/>).
/// The plan view asks only for the tiles it shows, at the detail its zoom needs, and snaps to what it was sent. Sheets and their
/// PDF print it from the store at full detail when the link is set to print (<see cref="PrintMarks"/>). Import it now
/// (<c>drafting.importXref</c>) brings the file in as the project's drafting by the existing import, with the link's
/// placement and layers, and lets the link go: one undo step.
/// </summary>
public static class DxfXrefs
{
    public const string Kind = "xref";

    public static bool Is(Entity e) => e.Class == Links.Class && e.Str("kind") == Kind;
    public static IEnumerable<Entity> All(IModelView m) => Links.All(m).Where(Is);

    /// <summary>The finest detail level: every segment, however short.</summary>
    public const int MaxLod = 16;

    /// <summary>
    /// The shortest segment a tile sends at detail <paramref name="lod"/> (m): its tile's side over 2^(lod + 4), none at
    /// <see cref="MaxLod"/>. The plan asks for the level whose threshold is under a pixel at its zoom.
    /// </summary>
    public static double Threshold(double cell, int lod) => lod >= MaxLod ? 0 : cell * Math.Pow(2, -(lod + 4));

    /// <summary>The level a zoom needs (<paramref name="pxPerMetre"/>): its threshold under a pixel.</summary>
    public static int Lod(double cell, double pxPerMetre)
    {
        if (!(pxPerMetre > 0) || !(cell > 0)) return MaxLod;
        var k = (int)Math.Ceiling(Math.Log2(cell * pxPerMetre)) - 4;
        return Math.Clamp(k, 0, MaxLod);
    }

    // ------------------------------------------------------------ where it lands

    /// <summary>
    /// Where the file lands: its unit (<c>auto</c>: the file's, else a guess, as the import reads it), where its origin goes (m),
    /// its turn (°) and an extra factor; or <see cref="Map"/>: by its map coordinates through the project's survey point, read
    /// in <see cref="Crs"/> (the system the user confirmed or named, converted into the project's; none: the project's own).
    /// </summary>
    public sealed record Placing(string Units, Vec2 At, double Rotation, double Scale, bool Map, string? Crs = null)
    {
        public static readonly Placing Default = new("auto", default, 0, 1, false);

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["units"] = Units, ["at"] = new JsonArray(Math.Round(At.X, 9), Math.Round(At.Y, 9)), ["rotation"] = Math.Round(Rotation, 9), ["scale"] = Scale, ["map"] = Map };
            if (Crs != null) o["crs"] = Crs;
            return o;
        }

        public static Placing Of(JsonObject? o, Placing? was = null)
        {
            var w = was ?? Default;
            if (o == null) return w;
            var units = o["units"] switch
            {
                JsonValue v when v.TryGetValue<double>(out var n) && n > 0 => n.ToString(CultureInfo.InvariantCulture),
                JsonValue v when v.TryGetValue<string>(out var s) => s == "auto" || DxfUnits.Factor(s) != null ? s : throw new CommandException($"„{s}” is not a unit (mm, cm, m, in, ft)."),
                _ => w.Units,
            };
            var scale = Json.Number(o["scale"]) ?? w.Scale;
            if (!(scale > 0) || !double.IsFinite(scale)) throw new CommandException("The scale factor must be positive.");
            var map = o["map"] is JsonValue mv && mv.TryGetValue<bool>(out var mb) ? mb : w.Map;
            // The drawing's coordinate system (forum topic 645): one Lapin knows, null or "" none (the project's).
            var crs = !o.ContainsKey("crs") ? w.Crs
                : (string?)o["crs"] is { Length: > 0 } c ? GeoRef.Get(c)?.Id ?? throw new CommandException($"„{c}” is not a coordinate system Lapin knows (Manage → Location lists them).") : null;
            return new Placing(units, o["at"] != null ? Args.PointOf(o["at"]) : w.At, Json.Number(o["rotation"]) ?? w.Rotation, scale, map, crs);
        }

        /// <summary>Metres per drawing unit: the one chosen, else the file's (or a guess), and whether it was guessed.</summary>
        public (double Factor, bool Guessed) FactorOf(DxfDocument doc) =>
            double.TryParse(Units, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n > 0 ? (n, false)
            : DxfUnits.Factor(Units) is { } f ? (f, false)
            : Map ? (DxfImport.MapUnits(doc) ?? 1, false)
            : DxfImport.Units(doc);
    }

    /// <summary>The drawing's frame in the plan: its unit and factor, turned, moved; or by the map (the project tied to it first).</summary>
    public static Affine Frame(IModelView m, DxfDocument doc, Placing p, out double factor, out bool guessed)
    {
        (factor, guessed) = p.FactorOf(doc);
        if (!p.Map) return Affine.Scale(factor * p.Scale, factor * p.Scale).Then(Affine.Rotate(p.Rotation)).Then(Affine.Translate(p.At));
        if (!GeoRef.Georeferenced(m)) throw new CommandException(NotTied);
        var frame = Affine.Scale(factor, factor);
        // In another system than the project's: carried by the similarity nearest the conversion over its extents, as the import carries it.
        var project = Location.Crs(m);
        if (p.Crs is { } from && project != null && from != project && GeoRef.Get(from) != null && GeoRef.Get(project) != null && DxfImport.Extents(doc) is { } x)
        {
            var (sim, _) = GeoChecks.LocalSimilarity(from, project, (x.Min.X * factor, x.Min.Y * factor), (x.Max.X * factor, x.Max.Y * factor));
            frame = frame.Then(new Affine(sim.A, sim.B, sim.C, sim.D, sim.Tx, sim.Ty));
        }
        return frame.Then(DxfImport.MapToPlan(m));
    }

    const string NotTied = "The project is not tied to the map: tie it first (Manage → Location), or place the drawing by its origin.";

    /// <summary>
    /// A link by the map's coordinates checked as the DXF import checks its drawing (forum topic 645, decision 4912,
    /// <see cref="GeoChecks.Assess"/>): a drawing in no system the caller names, or one that would land more than 50 km from
    /// the survey point, is refused unless the user confirmed it (<c>confirm</c>); the system it is read in is kept on the link
    /// (the one named, else the one the check settled on). A link placed by its origin is asked nothing.
    /// </summary>
    static Placing Checked(IModelView m, DxfDocument doc, Placing p, JsonObject a)
    {
        if (!p.Map) return p;
        if (!GeoRef.Georeferenced(m)) throw new CommandException(NotTied);
        var (factor, _) = p.FactorOf(doc);
        var check = GeoChecks.Assess(m, p.Crs, DxfImport.MapSample(DxfImport.Extents(doc), factor));
        if (check.NeedsConfirm && !GeoChecks.Confirmed(a)) throw GeoChecks.Refusal(check);
        return p with { Crs = p.Crs ?? (check.Status == "local" ? null : check.From) };
    }

    // ------------------------------------------------------------ the file

    /// <summary>The bytes of files linked in a browser (no path to read again), by their key, for this session.</summary>
    static readonly ConcurrentDictionary<string, byte[]> _bytes = new();

    /// <summary>The documents read, by their file's key: the last few only (a big drawing's is tens of megabytes).</summary>
    static readonly ConcurrentDictionary<string, DxfDocument> _docs = new();
    static readonly ConcurrentQueue<string> _docOrder = new();
    const int KeptDocs = 2;

    /// <summary>The stores made, by their version: the last few.</summary>
    static readonly ConcurrentDictionary<string, Store> _stores = new();
    static readonly ConcurrentQueue<string> _storeOrder = new();
    const int KeptStores = 6;

    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..24].ToLowerInvariant();

    /// <summary>A file's key by its path, length and time: a change to the file makes a new one.</summary>
    public static string KeyOfPath(string path)
    {
        var info = new FileInfo(path);
        return Hash($"{Path.GetFullPath(path)}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
    }

    /// <summary>A file's key by its content (a browser's bytes).</summary>
    public static string KeyOfBytes(byte[] bytes) => "b" + Convert.ToHexString(SHA256.HashData(bytes))[..23].ToLowerInvariant();

    /// <summary>
    /// The file a link reads: its path when the file is there; else its path relative to the project's folder (the project and
    /// its drawings moved together, or opened on another computer); else a file of its name beside the project. Null when none is.
    /// </summary>
    public static string? Resolve(Entity link, string? projectPath)
    {
        if (link.Str("path") is { Length: > 0 } path && File.Exists(path)) return path;
        var dir = projectPath is { Length: > 0 } pp ? Path.GetDirectoryName(Path.GetFullPath(pp)) : null;
        if (dir == null) return null;
        if (link.Str("relPath") is { Length: > 0 } rel && Path.GetFullPath(Path.Combine(dir, rel)) is var near && File.Exists(near)) return near;
        if (link.Str("file") is { Length: > 0 } name && Path.Combine(dir, name) is var beside && File.Exists(beside)) return beside;
        return null;
    }

    /// <summary>The key of the file the link reads now; null when it cannot be read here.</summary>
    static string? KeyOf(Entity link, string? projectPath)
    {
        if (Resolve(link, projectPath) is { } path) return KeyOfPath(path);
        if (link.Str("key") is { } key && _bytes.ContainsKey(key)) return key;
        return null;
    }

    static DxfDocument Read(byte[] bytes)
    {
        DxfDocument doc;
        try { doc = DrawingFiles.Read(bytes); }
        catch (InvalidDataException e) { throw new CommandException(e.Message); }
        if (doc.Sections == 0 && !doc.Ended) throw new CommandException("This file is not a DXF Lapin can read: it has no DXF sections (HEADER, ENTITIES…).");
        return doc;
    }

    static DxfDocument DocOf(string key, Func<byte[]> bytes)
    {
        if (_docs.TryGetValue(key, out var d)) return d;
        var doc = Read(bytes());
        if (_docs.TryAdd(key, doc)) _docOrder.Enqueue(key);
        while (_docOrder.Count > KeptDocs && _docOrder.TryDequeue(out var old)) _docs.TryRemove(old, out _);
        return doc;
    }

    /// <summary>The link's document now, or why it cannot be read.</summary>
    static DxfDocument DocumentOf(Entity link, string? projectPath, out string key)
    {
        if (Resolve(link, projectPath) is { } path)
        {
            var file = HostFiles.Check(path);
            key = KeyOfPath(file);
            return DocOf(key, () => File.ReadAllBytes(file));
        }
        if (link.Str("key") is { } k && _bytes.TryGetValue(k, out var b)) { key = k; return DocOf(k, () => b); }
        key = "";
        throw new CommandException(link.Str("path") is { } gone
            ? $"The linked file is not there: {gone}. Choose it again (Manage → Links), or put it back."
            : "This DXF was linked in a browser, which keeps no path: choose the file again (Manage → Links).");
    }

    /// <summary>The placing, the layers off, and the level a link keeps.</summary>
    public static Placing PlacingOf(Entity link) => Placing.Of(link.Attrs["options"] as JsonObject);
    public static HashSet<string> LayersOff(Entity link) =>
        link.Attrs["layersOff"] is JsonArray a ? a.Select(x => (string?)x).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase) : new(StringComparer.OrdinalIgnoreCase);
    public static bool Prints(Entity link) => link.Attrs["print"] is not JsonValue v || !v.TryGetValue<bool>(out var b) || b;

    /// <summary>The link's store (read, placed and tiled once a version); throws why it cannot be read.</summary>
    public static Store StoreOf(IModelView m, Entity link, string? projectPath)
    {
        var doc = DocumentOf(link, projectPath, out var key);
        var placing = PlacingOf(link);
        var version = Hash($"{key}|{placing.ToJson().ToJsonString()}|{(placing.Map ? GeoKey(m) : "")}");
        if (_stores.TryGetValue(version, out var s)) return s;
        var made = Store.Build(m, doc, placing, version);
        if (_stores.TryAdd(version, made)) _storeOrder.Enqueue(version);
        while (_storeOrder.Count > KeptStores && _storeOrder.TryDequeue(out var old)) _stores.TryRemove(old, out _);
        return made;
    }

    /// <summary>The store when it can be made, else null (a file gone: nothing is drawn, the link says why).</summary>
    public static Store? TryStoreOf(IModelView m, Entity link, string? projectPath)
    {
        try { return StoreOf(m, link, projectPath); }
        catch (CommandException) { return null; }
    }

    static string GeoKey(IModelView m)
    {
        var a = GeoRef.ToPlan(m, 0, 0);
        var b = GeoRef.ToPlan(m, 1, 1);
        return $"{a.X:R},{a.Y:R},{b.X:R},{b.Y:R}";
    }

    /// <summary>Everything read again from the files (Reload): what was kept of them goes.</summary>
    public static void Forget()
    {
        _docs.Clear();
        while (_docOrder.TryDequeue(out _)) { }
        _stores.Clear();
        while (_storeOrder.TryDequeue(out _)) { }
    }

    // ------------------------------------------------------------ the store

    /// <summary>A text as it lies in the plan: its start on its baseline, height (m), turn (°).</summary>
    public readonly record struct TextItem(int Layer, int Color, Vec2 At, double Height, double Angle, string Value);

    /// <summary>A filled area (a SOLID, a solid hatch): its loops, even-odd.</summary>
    public sealed record FillItem(int Layer, int Color, List<Vec2[]> Loops, double Size);

    /// <summary>One layer's lines of one colour in a tile, longest first: x0, y0, x1, y1 each; their lengths beside.</summary>
    public sealed class Run(int layer, int color)
    {
        public readonly int Layer = layer, Color = color;
        public double[] Segments = [];
        public double[] Lengths = [];
        internal List<double> Building = [];

        /// <summary>How many of its segments are at least <paramref name="min"/> long.</summary>
        public int Count(double min)
        {
            if (min <= 0) return Lengths.Length;
            int lo = 0, hi = Lengths.Length;
            while (lo < hi) { var mid = (lo + hi) / 2; if (Lengths[mid] >= min) lo = mid + 1; else hi = mid; }
            return lo;
        }
    }

    public sealed class Tile(int i, int j)
    {
        public readonly int I = i, J = j;
        public string Name => $"{I},{J}";
        public double X0 = double.PositiveInfinity, Y0 = double.PositiveInfinity, X1 = double.NegativeInfinity, Y1 = double.NegativeInfinity;
        public readonly Dictionary<(int, int), Run> Runs = [];
        public readonly List<TextItem> Texts = [];
        public readonly List<FillItem> Fills = [];
        public int Segments;

        public void Grow(Vec2 p)
        {
            if (p.X < X0) X0 = p.X;
            if (p.Y < Y0) Y0 = p.Y;
            if (p.X > X1) X1 = p.X;
            if (p.Y > Y1) Y1 = p.Y;
        }
    }

    /// <summary>
    /// A linked file read and placed: its layers (name, colour, how many it draws), its colours, its extent and its tiles
    /// (squares of <see cref="Cell"/> from <see cref="Origin"/>; a segment in the tile its middle is in, the tile's box
    /// grown round it).
    /// </summary>
    public sealed class Store
    {
        public string Version { get; private init; } = "";
        public List<(string Name, string Color, int Count)> Layers { get; } = [];
        public List<string> Colors { get; } = [];
        public Dictionary<string, Tile> Tiles { get; } = [];
        public double Cell { get; private set; } = 1;
        public Vec2 Origin { get; private set; }
        public (Vec2 Min, Vec2 Max)? Bounds { get; private set; }
        public int Segments { get; private set; }
        public int TextCount { get; private set; }
        public int FillCount { get; private set; }
        public int Entities { get; private set; }
        public Dictionary<string, int> Skipped { get; } = [];
        public string UnitsName { get; private set; } = "m";
        public bool UnitsGuessed { get; private set; }
        public double BuildMs { get; private set; }

        readonly Dictionary<string, int> _layerIndex = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> _colorIndex = new(StringComparer.OrdinalIgnoreCase);
        readonly List<int> _layerCounts = [];

        int LayerOf(DxfDocument doc, string name)
        {
            if (_layerIndex.TryGetValue(name, out var i)) return i;
            var color = doc.Layers.GetValueOrDefault(name)?.Color ?? "#18181b";
            Layers.Add((name, color, 0));
            _layerCounts.Add(0);
            return _layerIndex[name] = Layers.Count - 1;
        }

        int ColorOf(string css)
        {
            if (_colorIndex.TryGetValue(css, out var i)) return i;
            Colors.Add(css);
            return _colorIndex[css] = Colors.Count - 1;
        }

        void Skip(string what) => Skipped[what] = Skipped.GetValueOrDefault(what) + 1;

        public static Store Build(IModelView m, DxfDocument doc, Placing placing, string version)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var root = Frame(m, doc, placing, out var factor, out var guessed);
            var s = new Store { Version = version, UnitsName = DxfUnits.Name(factor), UnitsGuessed = guessed };
            // The layers in the file's table order, those its entities name after them.
            foreach (var l in doc.Layers.Keys) s.LayerOf(doc, l);
            var segs = new List<(int L, int C, Vec2 A, Vec2 B)>();
            var texts = new List<TextItem>();
            var fills = new List<FillItem>();
            void Lines(Shape shape, int l, int c)
            {
                foreach (var run in Drafts.Flatten(shape))
                    for (var i = 0; i + 1 < run.Count; i++)
                        if ((run[i + 1] - run[i]).Length > 1e-12 && double.IsFinite(run[i].X + run[i].Y + run[i + 1].X + run[i + 1].Y)) segs.Add((l, c, run[i], run[i + 1]));
            }
            void Fill(IEnumerable<Vec2> pts0, int l, int c) => FillLoops([pts0.ToArray()], l, c);
            void FillLoops(List<Vec2[]> loops, int l, int c)
            {
                loops = loops.Where(x => x.Length >= 3 && x.All(p => double.IsFinite(p.X + p.Y))).ToList();
                if (loops.Count == 0) return;
                var all = loops.SelectMany(x => x).ToList();
                var size = Math.Max(all.Max(p => p.X) - all.Min(p => p.X), all.Max(p => p.Y) - all.Min(p => p.Y));
                fills.Add(new FillItem(l, c, loops, size));
            }
            void Text(DxfText t, Affine f, int l, int c)
            {
                if (t.Value.Trim().Length == 0) return;
                // As the import lays a text (DxfImport.Text): its box's centre through the frame, its height scaled, never upside down.
                var u = new Vec2(Math.Cos(t.RotationDeg * Math.PI / 180), Math.Sin(t.RotationDeg * Math.PI / 180));
                var n = u.Perp;
                var w = TextMeasure.Width(t.Value, t.Height);
                var start = t.At - u * (t.HAlign == 1 ? w / 2 : t.HAlign == 2 ? w : 0) - n * (t.VAlign == 2 ? t.Height / 2 : t.VAlign == 3 ? t.Height : 0);
                var centre = f.Apply(start + u * (w / 2) + n * (t.Height / 2));
                var u2 = f.Linear(u);
                var angle = Math.Atan2(u2.Y, u2.X) * 180 / Math.PI;
                if (angle > 90 + 1e-9 || angle <= -90 + 1e-9) angle += angle > 0 ? -180 : 180;
                var h = t.Height * f.Factor;
                if (!(h > 0) || !double.IsFinite(centre.X + centre.Y)) return;
                var dir = new Vec2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));
                var at = centre - dir * (TextMeasure.Width(t.Value, h) / 2) - dir.Perp * (h / 2);
                texts.Add(new TextItem(l, c, at, h, angle, t.Value));
            }
            void Basic(DxfEntity e, Affine f, int l, int c)
            {
                switch (e)
                {
                    case DxfLine ln: if ((ln.B - ln.A).Length > 1e-12) Lines(DxfImport.Map(f, new Line(ln.A, ln.B)), l, c); break;
                    case DxfPolyline pl: foreach (var sh in DxfImport.PolylineShapes(pl)) Lines(DxfImport.Map(f, sh), l, c); break;
                    case DxfCircle ci: if (ci.R > 0) Lines(DxfImport.Map(f, new Circle(ci.C, ci.R)), l, c); break;
                    case DxfArc a: if (a.R > 0) Lines(DxfImport.Map(f, new Arc(a.C, a.R, a.StartDeg * Math.PI / 180, a.EndDeg * Math.PI / 180)), l, c); break;
                    case DxfEllipse el: Lines(DxfImport.Map(f, DxfImport.EllipseOf(el)), l, c); break;
                    case DxfSpline sp:
                    {
                        var pts = DxfCurves.Spline(sp.Degree, sp.Knots, sp.Controls, sp.Weights, sp.Fits);
                        if (pts.Count >= 2) Lines(DxfImport.Map(f, new Polyline(pts, sp.Closed && pts.Count >= 3)), l, c);
                        break;
                    }
                    case DxfLeader ld: if (ld.Pts.Count >= 2) Lines(DxfImport.Map(f, new Polyline(ld.Pts, false)), l, c); break;
                    case DxfText t: Text(t, f, l, c); break;
                    case DxfSolid so: Fill(so.Pts.Select(f.Apply), l, c); break;
                    case DxfHatch h when h.Solid || h.Pattern.Equals("SOLID", StringComparison.OrdinalIgnoreCase): FillLoops(h.Loops.Select(x => x.Select(f.Apply).ToArray()).ToList(), l, c); break;
                    // A pattern's lines are left to the file: its outline is usually drawn by lines of its own.
                    case DxfHatch: s.Skip("hatch pattern"); break;
                    default: s.Skip(e is DxfOther o ? o.Type : e is DxfSurface sf ? sf.Kind : e.GetType().Name.Replace("Dxf", "").ToUpperInvariant()); break;
                }
            }
            foreach (var p in DxfImport.Walk(doc, root))
            {
                s.Entities++;
                var l = s.LayerOf(doc, p.Layer);
                var c = s.ColorOf(p.Color ?? s.Layers[l].Color);
                if (p.Entity is DxfDimension d)
                {
                    // A dimension as the file drew it: the lines, arrows and texts of its block.
                    if (d.Block != null && doc.Blocks.TryGetValue(d.Block, out var block))
                        foreach (var q in DxfImport.Walk(doc, block.Entities, p.Frame, p.Layer, p.Color))
                        {
                            var ql = s.LayerOf(doc, q.Layer);
                            Basic(q.Entity, q.Frame, ql, s.ColorOf(q.Color ?? s.Layers[ql].Color));
                        }
                    else s.Skip("dimension without its block");
                    continue;
                }
                Basic(p.Entity, p.Frame, l, c);
            }
            s.Lay(segs, texts, fills);
            s.BuildMs = watch.Elapsed.TotalMilliseconds;
            return s;
        }

        /// <summary>The tiles: a square grid over the extent, about 3,000 segments a tile, at most 128 a side.</summary>
        void Lay(List<(int L, int C, Vec2 A, Vec2 B)> segs, List<TextItem> texts, List<FillItem> fills)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            void Box(Vec2 p) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            foreach (var g in segs) { Box(g.A); Box(g.B); }
            foreach (var t in texts) Box(t.At);
            foreach (var f in fills) foreach (var loop in f.Loops) foreach (var p in loop) Box(p);
            if (!(x0 <= x1)) { Bounds = null; return; }
            Bounds = (new Vec2(x0, y0), new Vec2(x1, y1));
            var (w, h) = (Math.Max(x1 - x0, 1e-6), Math.Max(y1 - y0, 1e-6));
            var wanted = Math.Max(1.0, segs.Count / 3000.0);
            Cell = Math.Max(Math.Max(Math.Max(w, h) / 128, Math.Sqrt(w * h / wanted)), 1e-3);
            Origin = new Vec2(x0, y0);
            Tile At(Vec2 p)
            {
                var (i, j) = ((int)Math.Floor((p.X - x0) / Cell), (int)Math.Floor((p.Y - y0) / Cell));
                var k = $"{i},{j}";
                if (!Tiles.TryGetValue(k, out var t)) Tiles[k] = t = new Tile(i, j);
                return t;
            }
            foreach (var (l, c, a, b) in segs)
            {
                var t = At((a + b) * 0.5);
                if (!t.Runs.TryGetValue((l, c), out var run)) t.Runs[(l, c)] = run = new Run(l, c);
                run.Building.Add(a.X); run.Building.Add(a.Y); run.Building.Add(b.X); run.Building.Add(b.Y);
                t.Grow(a); t.Grow(b);
                t.Segments++;
                _layerCounts[l]++;
            }
            foreach (var x in texts) { var t = At(x.At); t.Texts.Add(x); t.Grow(x.At); t.Grow(x.At + new Vec2(Math.Cos(x.Angle * Math.PI / 180), Math.Sin(x.Angle * Math.PI / 180)) * TextMeasure.Width(x.Value, x.Height)); _layerCounts[x.Layer]++; }
            foreach (var f in fills)
            {
                var all = f.Loops.SelectMany(q => q).ToList();
                var t = At(new Vec2((all.Min(p => p.X) + all.Max(p => p.X)) / 2, (all.Min(p => p.Y) + all.Max(p => p.Y)) / 2));
                t.Fills.Add(f);
                foreach (var p in all) t.Grow(p);
                _layerCounts[f.Layer]++;
            }
            // Each run longest first: a coarser copy is the first of them.
            foreach (var t in Tiles.Values)
                foreach (var run in t.Runs.Values)
                {
                    var n = run.Building.Count / 4;
                    var b = run.Building;
                    // Sorted by their lengths negated: longest first.
                    var keys = new double[n];
                    var order = new int[n];
                    for (var i = 0; i < n; i++) { keys[i] = -Math.Sqrt(Sq(b[4 * i + 2] - b[4 * i]) + Sq(b[4 * i + 3] - b[4 * i + 1])); order[i] = i; }
                    Array.Sort(keys, order);
                    run.Segments = new double[n * 4];
                    run.Lengths = new double[n];
                    for (var k = 0; k < n; k++)
                    {
                        var i = order[k];
                        run.Segments[4 * k] = b[4 * i]; run.Segments[4 * k + 1] = b[4 * i + 1]; run.Segments[4 * k + 2] = b[4 * i + 2]; run.Segments[4 * k + 3] = b[4 * i + 3];
                        run.Lengths[k] = -keys[k];
                    }
                    run.Building = [];
                }
            Segments = segs.Count;
            TextCount = texts.Count;
            FillCount = fills.Count;
            for (var i = 0; i < Layers.Count; i++) Layers[i] = (Layers[i].Name, Layers[i].Color, _layerCounts[i]);
        }

        static double Sq(double v) => v * v;

        /// <summary>What the plan needs to ask for its tiles: the layers, colours, grid and each tile's box and size.</summary>
        public JsonObject Index() => new()
        {
            ["version"] = Version,
            ["cell"] = Cell, ["origin"] = new JsonArray(Origin.X, Origin.Y),
            ["bounds"] = Bounds is { } b ? new JsonArray(b.Min.X, b.Min.Y, b.Max.X, b.Max.Y) : null,
            ["layers"] = new JsonArray(Layers.Select(l => (JsonNode)new JsonObject { ["name"] = l.Name, ["color"] = l.Color, ["count"] = l.Count }).ToArray()),
            ["colors"] = new JsonArray(Colors.Select(c => (JsonNode)c).ToArray()),
            ["tiles"] = new JsonArray(Tiles.Values.Select(t => (JsonNode)new JsonObject
            {
                ["k"] = t.Name, ["b"] = new JsonArray(t.X0, t.Y0, t.X1, t.Y1), ["n"] = t.Segments + t.Texts.Count + t.Fills.Count,
            }).ToArray()),
            ["segments"] = Segments, ["texts"] = TextCount, ["fills"] = FillCount, ["entities"] = Entities,
            ["skipped"] = new JsonObject(Skipped.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
            ["units"] = UnitsName, ["unitsGuessed"] = UnitsGuessed,
        };

        /// <summary>A tile at a level of detail: its runs as float32 offsets from its corner (base64), its texts and fills.</summary>
        public JsonObject TileJson(Tile t, int lod)
        {
            var min = Threshold(Cell, lod);
            var o = new Vec2(t.X0, t.Y0);
            var runs = new JsonArray();
            foreach (var run in t.Runs.Values)
            {
                var n = run.Count(min);
                if (n == 0) continue;
                var f = new float[n * 4];
                for (var i = 0; i < n * 4; i += 2) { f[i] = (float)(run.Segments[i] - o.X); f[i + 1] = (float)(run.Segments[i + 1] - o.Y); }
                runs.Add((JsonNode)new JsonObject { ["l"] = run.Layer, ["c"] = run.Color, ["s"] = Floats(f) });
            }
            var texts = new JsonArray();
            foreach (var x in t.Texts)
                if (x.Height >= min * 3)
                    texts.Add((JsonNode)new JsonArray(x.Layer, x.Color, Math.Round(x.At.X - o.X, 6), Math.Round(x.At.Y - o.Y, 6), Math.Round(x.Height, 6), Math.Round(x.Angle, 4), x.Value));
            var fills = new JsonArray();
            foreach (var x in t.Fills)
            {
                if (x.Size < min) continue;
                var f = x.Loops.SelectMany(l => l).SelectMany(p => new[] { (float)(p.X - o.X), (float)(p.Y - o.Y) }).ToArray();
                fills.Add((JsonNode)new JsonObject { ["l"] = x.Layer, ["c"] = x.Color, ["n"] = new JsonArray(x.Loops.Select(l => (JsonNode)l.Length).ToArray()), ["s"] = Floats(f) });
            }
            return new JsonObject { ["k"] = t.Name, ["lod"] = lod, ["o"] = new JsonArray(o.X, o.Y), ["runs"] = runs, ["texts"] = texts, ["fills"] = fills };
        }

        static string Floats(float[] v)
        {
            var bytes = new byte[v.Length * 4];
            Buffer.BlockCopy(v, 0, bytes, 0, bytes.Length);
            if (!BitConverter.IsLittleEndian)
                for (var i = 0; i < bytes.Length; i += 4) Array.Reverse(bytes, i, 4);
            return Convert.ToBase64String(bytes);
        }
    }

    // ------------------------------------------------------------ the links on a level

    /// <summary>Whether a plan view shows the links of <paramref name="storeyId"/>: its default plan or one of its floor plans.</summary>
    public static bool Shows(Entity view, string storeyId) =>
        view.Id == StoreyPlans.Prefix + storeyId || StoreyPlans.IsFloorPlan(view, storeyId);

    /// <summary>A link's row for the plan: its settings, its state, and its store's index when it can be read.</summary>
    public static JsonObject Status(IModelView m, Entity link, string? projectPath, bool index)
    {
        var o = new JsonObject
        {
            ["id"] = link.Id, ["name"] = link.Name, ["storeyId"] = link.Str("storeyId"), ["visible"] = Links.Visible(link), ["halftone"] = Links.IsHalftone(link),
            ["print"] = Prints(link), ["layersOff"] = new JsonArray(LayersOff(link).Select(x => (JsonNode)x).ToArray()),
            ["path"] = link.Str("path"), ["resolved"] = Resolve(link, projectPath),
        };
        try
        {
            var s = StoreOf(m, link, projectPath);
            o["state"] = "ready";
            if (index) foreach (var (k, v) in s.Index()) o[k] = v?.DeepClone();
            else o["version"] = s.Version;
        }
        catch (CommandException e) { o["state"] = "missing"; o["error"] = e.Message; }
        return o;
    }

    // ------------------------------------------------------------ printed

    /// <summary>
    /// On sheets and their PDF (drawings made to print), a link set to print is drawn at full detail under the model, on its
    /// level's floor plans: its lines thin, in their colours (grey when halftone), its fills and texts; its layers off left out.
    /// The plan view on screen draws it itself from the tiles (never in the view's drawing: an edit sends that again).
    /// </summary>
    public sealed class PrintMarks : IViewAnnotations
    {
        public IEnumerable<ViewMark> Marks(ViewContext c)
        {
            if (!c.Print || c.Kind != "plan" || c.View.Str("storeyId") is not { } storeyId) yield break;
            foreach (var link in All(c.Model))
            {
                if (link.Str("storeyId") != storeyId || !Links.Visible(link) || !Prints(link) || !Shows(c.View, storeyId)) continue;
                // The plan's own row (forum topic 270): hidden in this plan, not printed with it.
                if (ViewReferences.UseOf(c.View, link.Id) is { Visible: false }) continue;
                if (TryStoreOf(c.Model, link, c.Query?.ProjectPath) is not { } s) continue;
                var off = LayersOff(link);
                var grey = Links.IsHalftone(link) ? Halftones.ColorOf(c.Model) : null;
                var mk = new ViewMark(null) { Under = true };
                foreach (var t in s.Tiles.Values)
                {
                    foreach (var run in t.Runs.Values)
                    {
                        if (off.Contains(s.Layers[run.Layer].Name)) continue;
                        var color = grey ?? s.Colors[run.Color];
                        var layer = "XREF-" + s.Layers[run.Layer].Name;
                        for (var i = 0; i + 3 < run.Segments.Length; i += 4)
                            mk.Line(new Vec2(run.Segments[i], run.Segments[i + 1]), new Vec2(run.Segments[i + 2], run.Segments[i + 3]), layer, Pens.Default.Hatch, color);
                    }
                    foreach (var f in t.Fills)
                        if (!off.Contains(s.Layers[f.Layer].Name)) mk.Fills.Add((f.Loops.Select(l => (IReadOnlyList<Vec2>)l).ToList(), grey ?? s.Colors[f.Color]));
                    foreach (var x in t.Texts)
                        if (!off.Contains(s.Layers[x.Layer].Name))
                            mk.Text(new PenText(x.At, x.Value, x.Height / c.Mm, x.Angle, "start", "bottom") { Layer = "XREF-" + s.Layers[x.Layer].Name }, grey ?? s.Colors[x.Color]);
                }
                if (mk.Lines.Count + mk.Fills.Count + mk.Texts.Count > 0) yield return mk;
            }
        }
    }

    /// <summary>
    /// The references a plan shows and prints (forum topic 270: printing is the user's choice, off until a plan's row says
    /// <c>print</c>): a reference view's drafting, pictures and texts drawn under the model (over it when the row says so), on
    /// sheets and their PDF only; on screen the plan draws them itself from the reference's own drawing.
    /// </summary>
    public sealed class ReferencePrints : IViewAnnotations
    {
        public IEnumerable<ViewMark> Marks(ViewContext c)
        {
            if (!c.Print || c.Kind != "plan") yield break;
            foreach (var (id, use) in ViewReferences.Uses(c.View))
            {
                if (!use.Visible || !use.Print || c.Model.Get(id) is not { } rv || !ViewReferences.Is(rv)) continue;
                var at = c with { View = rv, Kind = "drafting" };
                foreach (var mk in ViewImages.Marks(at).Concat(Drafts.Marks(at)).Concat(Texts.Marks(at)))
                {
                    // A copy owned by no one (a reference's shapes are never picked in the plan), under the model or over it.
                    var o = new ViewMark(null) { Under = !use.Over };
                    o.Lines.AddRange(mk.Lines);
                    o.Texts.AddRange(mk.Texts);
                    o.Fills.AddRange(mk.Fills);
                    o.Images.AddRange(mk.Images);
                    yield return o;
                }
            }
        }
    }

    // ------------------------------------------------------------ in 3D

    /// <summary>The segments a link shows in 3D on its level's plan (its layers off left out), each with its colour; none when hidden or unread.</summary>
    public static IEnumerable<(Vec2 A, Vec2 B, string Color, string Layer)> Segments3d(IModelView m, Entity link, string? projectPath)
    {
        if (!Links.Visible(link) || !Links.In3d(link) || TryStoreOf(m, link, projectPath) is not { } s) yield break;
        var off = LayersOff(link);
        var grey = Links.IsHalftone(link) ? Halftones.ColorOf(m) : null;
        foreach (var t in s.Tiles.Values)
            foreach (var run in t.Runs.Values)
            {
                var name = s.Layers[run.Layer].Name;
                if (off.Contains(name)) continue;
                var color = grey ?? s.Colors[run.Color];
                for (var i = 0; i + 3 < run.Segments.Length; i += 4)
                    yield return (new Vec2(run.Segments[i], run.Segments[i + 1]), new Vec2(run.Segments[i + 2], run.Segments[i + 3]), color, name);
            }
    }

    // ------------------------------------------------------------ an object of the plan (in-app report #274)

    /// <summary>
    /// A linked DXF selected in a plan is an object (in-app report #274): Move and Rotate place it again (its origin and turn,
    /// <see cref="Placing"/>), Copy makes another link of the same file with its own placement, Delete unlinks it; the file is
    /// never written. A link placed by the map is not moved (its place is the map's); none is mirrored. Each is the command's
    /// one undo step, as for any element.
    /// </summary>
    public sealed class Driver : IDrivenElements
    {
        public bool Drives(IModelView m, Entity e) => Is(e);

        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome)
        {
            switch (edit.Command)
            {
                case "element.transform" when edit.Transform is { } t:
                    foreach (var id in edit.Ids)
                    {
                        var link = ctx.Model.Get(id)!;
                        if (t.Mirrored) throw new CommandException($"„{link.Name}” is a linked DXF: it is moved, turned or copied, never mirrored.");
                        var p = PlacingOf(link);
                        if (p.Map) throw new CommandException($"„{link.Name}” is placed by the map's coordinates: place it by its origin (Properties) to move it.");
                        var placed = p with { At = t.Point(p.At), Rotation = Normal(p.Rotation + t.Turn * 180 / Math.PI) };
                        var attrs = link.CloneAttrs();
                        attrs["options"] = placed.ToJson();
                        if (edit.Copy)
                        {
                            // Another link of the same file: its own placement, the same layers, print and display.
                            var copy = new Entity(ctx.NewId(), Links.Class, link.Name, attrs);
                            ctx.Add(copy);
                            outcome.Made.Add(copy.Id);
                        }
                        else ctx.Replace(link.With(attrs: attrs));
                        outcome.Handled.Add(id);
                    }
                    break;
                case "element.delete":
                    foreach (var id in edit.Ids) { ctx.Remove(id); outcome.Handled.Add(id); }
                    break;
                case "element.copyToStoreys" or "element.moveToStorey" or "element.align" or "element.array" or "group.create" or "group.add":
                    throw new CommandException("A linked DXF is moved, turned, copied or deleted; its level is set in its properties.");
            }
        }

        static double Normal(double deg) { var d = deg % 360; if (d > 180) d -= 360; if (d <= -180) d += 360; return Math.Round(d, 9); }
    }

    // ------------------------------------------------------------ commands

    /// <summary>The level a link is placed on: the one given, the plan view's, else the first.</summary>
    static string StoreyFor(IModelView m, JsonObject a)
    {
        if ((string?)a["storeyId"] is { } sid) return m.Get(sid) is { Class: IfcClass.BuildingStorey } ? sid : throw new CommandException("There is no such level.");
        if ((string?)a["viewId"] is { } vid && Views.Find(m, vid) is { } view)
        {
            if (view.Str("kind") is not (null or "plan") || view.Str("storeyId") is not { } vs) throw new CommandException("A DXF is linked onto a level's plan: open a floor plan.");
            return vs;
        }
        return Spatial.Storeys(m).FirstOrDefault()?.Id ?? throw new CommandException("The project has no level to link the drawing onto.");
    }

    public static JsonObject Link(ICommandContext ctx, JsonObject a)
    {
        var storeyId = StoreyFor(ctx.Model, a);
        var projectPath = ctx.Query.ProjectPath;
        string name;
        string? path = null, key = null;
        byte[]? data = null;
        if ((string?)a["data"] is { Length: > 0 } b64)
        {
            data = Convert.FromBase64String(b64);
            name = (string?)a["name"] ?? "drawing.dxf";
            key = KeyOfBytes(data);
        }
        else
        {
            path = Path.GetFullPath(HostFiles.Check((string?)a["path"] ?? throw new CommandException("Which DXF or DWG file?")));
            if (!File.Exists(path)) throw new CommandException($"There is no file at {path}.");
            name = Path.GetFileName(path);
        }
        var placing = Placing.Of(a);
        // Read now: a file that is no DXF is refused before anything is made.
        var bytes = data ?? File.ReadAllBytes(path!);
        var doc = DocOf(key ?? KeyOfPath(path!), () => bytes);
        placing = Checked(ctx.Model, doc, placing, a);
        if (data != null) _bytes[key!] = data;
        var link = Links.Create(ctx, Kind, name, path, placing.ToJson());
        var attrs = link.CloneAttrs();
        attrs["storeyId"] = storeyId;
        // What the file was when linked: its content's fingerprint (a reload says whether it changed), never the file itself.
        attrs["hash"] = Convert.ToHexString(SHA256.HashData(bytes))[..16].ToLowerInvariant();
        if (key != null) attrs["key"] = key;
        if (path != null && projectPath is { Length: > 0 } pp && Path.GetDirectoryName(Path.GetFullPath(pp)) is { } dir)
            attrs["relPath"] = Path.GetRelativePath(dir, path).Replace('\\', '/');
        attrs["layersOff"] = a["layersOff"] is JsonArray offs ? offs.DeepClone() : new JsonArray();
        attrs["print"] = !(a["print"] is JsonValue pv && pv.TryGetValue<bool>(out var pb) && !pb);
        // Off in 3D unless asked: a big drawing's lines are many for the 3D view.
        attrs["in3d"] = a["in3d"] is JsonValue iv && iv.TryGetValue<bool>(out var ib) && ib;
        link = link.With(attrs: attrs);
        ctx.Replace(link);
        // Made now (the plan asks for its tiles next), kept by its version.
        var store = StoreOf(ctx.Model, link, projectPath);
        var r = store.Index();
        r.Remove("tiles");
        r["id"] = link.Id;
        r["file"] = name;
        r["buildMs"] = Math.Round(store.BuildMs);
        return r;
    }

    public static void Register(IModuleRegistry r)
    {
        // A DXF linked onto a level, read-only, its entities never in the model (File → Link DXF…): one undo step, one link.
        r.Command("linkDxf", "Link DXF", (ctx, a) => Link(ctx, a));

        // Where it lands, its layers off, whether it prints: kept on the link, one undo step.
        r.Command("updateXref", "Change linked DXF", (ctx, a) =>
        {
            var link = Links.Require(ctx.Model, (string?)a["id"]);
            if (!Is(link)) throw new CommandException("That link is not a linked DXF.");
            var attrs = link.CloneAttrs();
            var was = PlacingOf(link);
            var placing = a["units"] != null || a["at"] != null || a["rotation"] != null || a["scale"] != null || a["map"] != null || a.ContainsKey("crs") ? Placing.Of(a, was) : was;
            if (a["layersOff"] is JsonArray off) attrs["layersOff"] = off.DeepClone();
            if (a["print"] is JsonValue pv && pv.TryGetValue<bool>(out var print)) attrs["print"] = print;
            if ((string?)a["storeyId"] is { } sid)
            {
                if (ctx.Model.Get(sid) is not { Class: IfcClass.BuildingStorey }) throw new CommandException("There is no such level.");
                attrs["storeyId"] = sid;
            }
            // Its file chosen again (moved, or a browser's that kept no path).
            if ((string?)a["path"] is { Length: > 0 } np)
            {
                var full = Path.GetFullPath(HostFiles.Check(np));
                if (!File.Exists(full)) throw new CommandException($"There is no file at {full}.");
                Read(File.ReadAllBytes(full));
                attrs["path"] = full; attrs["file"] = Path.GetFileName(full); attrs.Remove("key");
                if (ctx.Query.ProjectPath is { Length: > 0 } pp && Path.GetDirectoryName(Path.GetFullPath(pp)) is { } dir) attrs["relPath"] = Path.GetRelativePath(dir, full).Replace('\\', '/');
            }
            else if ((string?)a["data"] is { Length: > 0 } b64)
            {
                var bytes = Convert.FromBase64String(b64);
                Read(bytes);
                var key = KeyOfBytes(bytes);
                _bytes[key] = bytes;
                attrs["key"] = key;
            }
            // Turned to the map, or its system changed: asked as a new link is (decision 4912).
            if (placing.Map && (!was.Map || placing.Crs != was.Crs)) placing = Checked(ctx.Model, DocumentOf(link.With(attrs: attrs), ctx.Query.ProjectPath, out _), placing, a);
            if (placing != was) attrs["options"] = placing.ToJson();
            ctx.Replace(link.With(attrs: attrs));
            return null;
        });

        // Import it now: the file as the project's drafting by the import (its placement, its layers on), on the level's plan; the link goes. One undo step.
        r.Command("importXref", "Import linked DXF", (ctx, a) =>
        {
            var link = Links.Require(ctx.Model, (string?)a["id"]);
            if (!Is(link)) throw new CommandException("That link is not a linked DXF.");
            var storeyId = link.Str("storeyId") ?? throw new CommandException("The link has no level.");
            var doc = DocumentOf(link, ctx.Query.ProjectPath, out _);
            var p = PlacingOf(link);
            var off = LayersOff(link);
            var view = StoreyPlans.Of(ctx.Model, storeyId)?.Id ?? StoreyPlans.Prefix + storeyId;
            double? units = double.TryParse(p.Units, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : DxfUnits.Factor(p.Units);
            var layers = off.Count == 0 ? null : doc.Layers.Keys.Concat(DxfImport.Walk(doc, Affine.Identity).Select(x => x.Layer)).Where(l => !off.Contains(l)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Its system as the link was confirmed in (decision 4912): not asked again.
            var o = new DxfImportOptions(view, units, p.At, p.Rotation, false, p.Scale, layers, Map: p.Map, Crs: p.Crs, Confirm: true);
            var result = DxfImport.Import(ctx, doc, o, link.Str("file") ?? link.Name + ".dxf");
            ctx.Remove(link.Id);
            return result;
        });

        // What placing a linked DXF by the map would read its coordinates in, and whether the user must confirm it (decision 4912):
        // {id, crs?, units?} → the check (GeoChecks.Assess), as dxfInfo's map.geo for a file not yet linked.
        r.Query("xrefGeo", (q, a) =>
        {
            var link = Links.Require(q.Model, (string?)a["id"]);
            if (!Is(link)) throw new CommandException("That link is not a linked DXF.");
            var doc = DocumentOf(link, q.ProjectPath, out _);
            var asked = new JsonObject { ["map"] = true };
            foreach (var k in new[] { "units", "crs" }) if (a[k] != null) asked[k] = a[k]!.DeepClone();
            var p = Placing.Of(asked, PlacingOf(link));
            var (factor, _) = p.FactorOf(doc);
            return GeoChecks.Assess(q.Model, p.Crs, DxfImport.MapSample(DxfImport.Extents(doc), factor)).ToJson();
        });

        // The linked DXFs on a level (or all of them), with their stores' indexes: what the plan asks its tiles by.
        r.Query("xrefs", (q, a) =>
        {
            var storeyId = (string?)a["storeyId"];
            var index = a["index"] is not JsonValue iv || !iv.TryGetValue<bool>(out var ib) || ib;
            return new JsonArray(All(q.Model).Where(l => storeyId == null || l.Str("storeyId") == storeyId).Select(l => (JsonNode)Status(q.Model, l, q.ProjectPath, index)).ToArray());
        });

        // A link's tiles at a level of detail: those named, of the version asked (an old version's tiles are refused: ask its index again).
        r.Query("xrefTiles", (q, a) =>
        {
            var link = Links.Require(q.Model, (string?)a["id"]);
            var s = StoreOf(q.Model, link, q.ProjectPath);
            if ((string?)a["version"] is { } v && v != s.Version) return new JsonObject { ["version"] = s.Version, ["stale"] = true, ["tiles"] = new JsonArray() };
            var lod = Math.Clamp((int)(Json.Number(a["lod"]) ?? MaxLod), 0, MaxLod);
            var names = a["tiles"] is JsonArray ta ? ta.Select(x => (string?)x).OfType<string>() : s.Tiles.Keys;
            var tiles = new JsonArray();
            foreach (var k in names.Take(256))
                if (s.Tiles.TryGetValue(k, out var t)) tiles.Add((JsonNode)s.TileJson(t, lod));
            return new JsonObject { ["version"] = s.Version, ["tiles"] = tiles };
        });

        // Read again from the files (Reload): the stores and documents kept go, and the link's state comes back.
        r.Query("xrefReload", (q, a) =>
        {
            var link = Links.Require(q.Model, (string?)a["id"]);
            Forget();
            return Status(q.Model, link, q.ProjectPath, false);
        });
    }
}
