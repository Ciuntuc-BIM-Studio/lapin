using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Drawing.Hatch;

namespace Lapin.Drawing.Import;

/// <summary>A DXF layer: its colour (CSS), pen width (paper mm), the line type's name, and its state.</summary>
public sealed record DxfLayer(string Name, string Color, double Weight, string LineType, bool On, bool Frozen, bool Locked)
{
    public bool Visible => On && !Frozen;
}

/// <summary>A block: its base point and what it holds.</summary>
public sealed record DxfBlock(string Name, Vec2 Base, List<DxfEntity> Entities)
{
    /// <summary>The base point's height (30): what a block's 3D surfaces are measured from.</summary>
    public double BaseZ { get; init; }
}

/// <summary>A hatch pattern line as a DXF carries it (already scaled and turned by the hatch): angle (°), base point, offset (absolute), dashes (drawing units).</summary>
public sealed record DxfPatternLine(double AngleDeg, Vec2 Base, Vec2 Offset, IReadOnlyList<double> Dashes);

/// <summary>
/// An entity of model space (or of a block), in drawing units. <see cref="Aci"/>
/// is its colour index (256 by layer, 0 by block), <see cref="TrueColor"/> its
/// 24-bit colour when it has one.
/// </summary>
public abstract record DxfEntity
{
    public string Layer { get; init; } = "0";
    public int Aci { get; init; } = 256;
    public int? TrueColor { get; init; }
    public string? LineType { get; init; }
    /// <summary>
    /// The entity's extended data (group 1001 and what follows it) by application name: its strings (1000) and other values as
    /// text, the control strings (1002 braces) left out; null when it has none. Lapin's own is under <c>LAPIN</c> (decision 1513).
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>>? XData { get; init; }

    public bool ByLayer => Aci == 256 && TrueColor == null;
    public bool ByBlock => Aci == 0 && TrueColor == null;
    /// <summary>The entity's own colour as CSS; null when it takes its layer's or its block's.</summary>
    public string? Color => TrueColor is { } t ? DxfColors.Css(t) : Aci is > 0 and < 256 ? DxfColors.Aci(Aci) : null;
}

public sealed record DxfLine(Vec2 A, Vec2 B) : DxfEntity
{
    /// <summary>The ends' heights (codes 30 and 31), when the file gives them: a surveyed line, a 3D contour.</summary>
    public double? ZA { get; init; }
    public double? ZB { get; init; }
}
/// <summary>A polyline: vertices with the bulge of the segment leaving each (0: straight).</summary>
public sealed record DxfPolyline(List<(Vec2 P, double Bulge)> Vertices, bool Closed) : DxfEntity
{
    /// <summary>A 2D polyline's elevation (LWPOLYLINE 38, POLYLINE 30): a contour line's height.</summary>
    public double? Elevation { get; init; }
    /// <summary>A 3D polyline's vertices' heights, one a vertex.</summary>
    public List<double>? Zs { get; init; }
}
public sealed record DxfCircle(Vec2 C, double R) : DxfEntity;
/// <summary>An arc counter-clockwise from <see cref="StartDeg"/> to <see cref="EndDeg"/>.</summary>
public sealed record DxfArc(Vec2 C, double R, double StartDeg, double EndDeg) : DxfEntity;
/// <summary>An ellipse: its centre, major half-axis vector, the minor/major ratio, and its parameter range (radians, counter-clockwise).</summary>
public sealed record DxfEllipse(Vec2 C, Vec2 Major, double Ratio, double Start, double End) : DxfEntity;
public sealed record DxfSpline(int Degree, List<double> Knots, List<Vec2> Controls, List<double> Weights, List<Vec2> Fits, bool Closed) : DxfEntity;
/// <summary>A text (TEXT, or MTEXT already stripped of its formatting): where it is anchored, its height and rotation, how it is aligned (0 left/1 centre/2 right; 0 baseline/1 bottom/2 middle/3 top).</summary>
public sealed record DxfText(Vec2 At, double Height, double RotationDeg, string Value, int HAlign, int VAlign) : DxfEntity
{
    /// <summary>The insertion point's height, when the file gives one.</summary>
    public double? Z { get; init; }
    /// <summary>
    /// An MTEXT with formatting (forum topic 409), on its first line: its paragraphs, its insertion point, attachment (1 top left …
    /// 9 bottom right) and width (0: none). Its other lines say <see cref="InRich"/>: a reader of formatting takes the MTEXT whole.
    /// </summary>
    public IReadOnlyList<Lapin.Drawing.Views.MTextPara>? Rich { get; init; }
    public Vec2 RichAt { get; init; }
    public int RichAttach { get; init; }
    public double RichWidth { get; init; }
    /// <summary>A further line of a formatted MTEXT whose first line carries <see cref="Rich"/>.</summary>
    public bool InRich { get; init; }
}
/// <summary>A hatch: its pattern's name, whether solid, its loops (tessellated, drawing units), and the pattern lines the file carries.</summary>
public sealed record DxfHatch(string Pattern, bool Solid, double Scale, double AngleDeg, List<Vec2[]> Loops, List<DxfPatternLine> Definition) : DxfEntity;
public sealed record DxfInsert(string Block, Vec2 At, double Sx, double Sy, double RotationDeg, int Cols, int Rows, double ColSpacing, double RowSpacing, List<DxfText> Attribs) : DxfEntity
{
    /// <summary>The insertion point's height (a survey point's block standing at it).</summary>
    public double? Z { get; init; }
    /// <summary>Every attribute's value by its tag, the invisible ones too (a Lapin block's MARK and TYPE, decision 1515): data, where <see cref="Attribs"/> are what is drawn.</summary>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>();
    /// <summary>
    /// The insertion point's height in world coordinates (the OCS's 30, negated when the insert's extrusion is −Z, as its x is),
    /// and the z scale (43) the same way: what a block's 3D surfaces stand at and are stretched by.
    /// </summary>
    public double WorldZ { get; init; }
    public double Sz { get; init; } = 1;
}
/// <summary>A WIPEOUT (in-app report #310): the polygon it masks, in drawing units (a rectangular one by its four corners).</summary>
public sealed record DxfWipeout(List<Vec2> Pts) : DxfEntity;
/// <summary>A filled quad (SOLID, TRACE), its corners in drawing order.</summary>
public sealed record DxfSolid(Vec2[] Pts) : DxfEntity;
/// <summary>A POINT: a surveyed point, with its height.</summary>
public sealed record DxfPoint(Vec3 P) : DxfEntity;
/// <summary>A dimension: its kind (0 rotated, 1 aligned, 2 angular, 3 diameter, 4 radius, 5 angular 3-point, 6 ordinate), its definition points, the rendered block's name.</summary>
public sealed record DxfDimension(int Kind, Vec2 DefPoint, Vec2 TextMid, Vec2 P13, Vec2 P14, Vec2 P15, Vec2 P16, double RotationDeg, string? Text, string? Block) : DxfEntity;
public sealed record DxfLeader(List<Vec2> Pts) : DxfEntity;
/// <summary>
/// A surface (docs/dxf-import.md, 3D surfaces): a 3DFACE, a POLYLINE that is a polyface mesh (flag 64) or a polygon mesh
/// (flag 16, M × N, closed either way), or a MESH (its level-0 cage: subdivision levels and edge creases are not read). Its
/// corners in world coordinates (drawing units: a 3DFACE's and a mesh's vertices are WCS, never on an OCS) and its faces as
/// indices of them, three or more each, in the file's order.
/// </summary>
public sealed record DxfSurface(string Kind, List<Vec3> Vertices, List<int[]> Faces) : DxfEntity
{
    public const string Face3d = "3DFACE", Polyface = "polyface mesh", PolygonMesh = "polygon mesh", Mesh = "MESH";
}
/// <summary>An entity Lapin does not bring in (counted, so the import can say so).</summary>
public sealed record DxfOther(string Type) : DxfEntity;

/// <summary>What a DXF file holds: its header's units and version, its layers, line types, blocks and model-space entities.</summary>
public sealed class DxfDocument
{
    public string Version { get; init; } = "";
    /// <summary>What the drawing was read from: "DXF", or "DWG" (the DWG reader, Lapin.Dwg, gives the same document).</summary>
    public string Format { get; init; } = "DXF";
    /// <summary>
    /// The entities a reader counted but did not bring in, by type name, when it keeps them out of <see cref="Entities"/> (the DWG
    /// reader's HATCH, DIMENSION, SPLINE…): what the import says it leaves out, beside the <see cref="DxfOther"/> records.
    /// </summary>
    public Dictionary<string, int> LeftOut { get; } = new(StringComparer.Ordinal);
    /// <summary>The file's first comment (group 999), where Lapin writes what wrote it (its view, profile and layer map, decision 1523); null: none.</summary>
    public string? Comment { get; init; }
    /// <summary>How many sections the file had (HEADER, TABLES, BLOCKS, ENTITIES…): none, and it was no DXF.</summary>
    public int Sections { get; init; }
    /// <summary>Whether it ends as a DXF does (0 / EOF): an empty drawing, still a DXF.</summary>
    public bool Ended { get; init; }
    /// <summary>$INSUNITS: 0 unitless, 1 in, 2 ft, 4 mm, 5 cm, 6 m…</summary>
    public int Units { get; init; }
    public Dictionary<string, DxfLayer> Layers { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Line types: name → dash elements (positive dashes, negative gaps, 0 dots), drawing units.</summary>
    public Dictionary<string, double[]> LineTypes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, DxfBlock> Blocks { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<DxfEntity> Entities { get; } = [];

    /// <summary>Metres per drawing unit from $INSUNITS; null when the file does not say.</summary>
    public double? UnitFactor => DxfUnits.Factor(Units);
}

/// <summary>Drawing units: $INSUNITS codes, names, and the guess when a file says nothing.</summary>
public static class DxfUnits
{
    public static double? Factor(int insunits) => insunits switch
    {
        1 => 0.0254, 2 => 0.3048, 3 => 1609.344, 4 => 0.001, 5 => 0.01, 6 => 1, 7 => 1000, 8 => 0.0000254, 9 => 0.0000000254,
        10 => 0.9144, 11 => 1e-10, 12 => 1e-9, 13 => 1e-6, 14 => 0.1, 15 => 10, 16 => 100, 17 => 1e9, _ => null,
    };

    public static double? Factor(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "mm" or "millimetre" or "millimeter" => 0.001, "cm" => 0.01, "dm" => 0.1, "m" or "metre" or "meter" => 1,
        "in" or "inch" or "inches" => 0.0254, "ft" or "foot" or "feet" => 0.3048, "yd" => 0.9144,
        _ => null,
    };

    public static string Name(double factor) => factor switch
    {
        0.001 => "mm", 0.01 => "cm", 0.1 => "dm", 1 => "m", 0.0254 => "in", 0.3048 => "ft", 0.9144 => "yd",
        _ => factor.ToString("0.######", CultureInfo.InvariantCulture) + " m/unit",
    };

    /// <summary>The unit a drawing of this extent (its larger side, drawing units) is most likely in: buildings are tens of metres.</summary>
    public static double Guess(double extent) => extent > 2000 ? 0.001 : extent > 300 ? 0.01 : 1;
}

/// <summary>AutoCAD colour indices as CSS colours (the standard 1–255 table), and the nearest index of a colour.</summary>
public static class DxfColors
{
    static readonly (int R, int G, int B)[] Standard = [(0, 0, 0), (255, 0, 0), (255, 255, 0), (0, 255, 0), (0, 255, 255), (0, 0, 255), (255, 0, 255), (24, 24, 27), (128, 128, 128), (192, 192, 192)];
    static readonly double[] Values = [255, 165, 127, 76, 38];
    static readonly int[] Greys = [51, 91, 132, 173, 214, 255];

    public static string Css(int rgb) => $"#{(rgb >> 16) & 255:x2}{(rgb >> 8) & 255:x2}{rgb & 255:x2}";
    public static string Css(int r, int g, int b) => $"#{r:x2}{g:x2}{b:x2}";

    /// <summary>Colour index 1–255 as CSS (7, "foreground", is Lapin's ink; 0 and 256 have no colour of their own: black).</summary>
    public static string Aci(int i)
    {
        if (i is >= 1 and <= 9) return Css(Standard[i].R, Standard[i].G, Standard[i].B);
        if (i is >= 250 and <= 255) { var grey = Greys[i - 250]; return Css(grey, grey, grey); }
        if (i is < 10 or > 249) return "#000000";
        // 10–249: 24 hues 15° apart, each in five values, full and half saturation.
        var hue = (i - 10) / 10 * 15.0;
        var j = (i - 10) % 10;
        var v = Values[j / 2];
        var (r, g, b) = HueRgb(hue);
        if (j % 2 == 1) { r = 0.5 + 0.5 * r; g = 0.5 + 0.5 * g; b = 0.5 + 0.5 * b; }
        return Css((int)Math.Round(v * r), (int)Math.Round(v * g), (int)Math.Round(v * b));
    }

    static (double R, double G, double B) HueRgb(double hue)
    {
        var h = hue / 60;
        var x = 1 - Math.Abs(h % 2 - 1);
        return (int)Math.Floor(h) switch { 0 => (1, x, 0), 1 => (x, 1, 0), 2 => (0, 1, x), 3 => (0, x, 1), 4 => (x, 0, 1), _ => (1, 0, x) };
    }
}

/// <summary>
/// A DXF reader (ASCII, R12 to R2018): the header's units, the layer and
/// line-type tables, the blocks and model space's entities, each in its own
/// record. Objects in paper space, and what Lapin does not draw (images,
/// regions, ACIS solids…), are counted as <see cref="DxfOther"/>; 3D faces and
/// meshes are <see cref="DxfSurface"/>.
/// Coordinates stay in drawing units and in the file's own frame; entities on
/// a mirrored OCS (extrusion 0,0,−1) are brought back to the world's X.
/// </summary>
public static class DxfReader
{
    sealed record Pair(int Code, string Value);
    sealed record Raw(string Type, List<Pair> Pairs);

    /// <summary>
    /// A file's bytes read as a DXF. A binary DXF, or a DWG named .dxf, is refused with a sentence that says
    /// so (an <see cref="InvalidDataException"/>, which the engine hands the user), not read as nothing.
    /// </summary>
    public static DxfDocument Read(byte[] bytes)
    {
        if (Kind(bytes) is { } refused) throw new InvalidDataException(refused);
        return Read(Decode(bytes));
    }

    static readonly byte[] BinarySentinel = "AutoCAD Binary DXF"u8.ToArray();

    /// <summary>Why these bytes are not a text DXF (a binary DXF, a DWG), or null when they may be one.</summary>
    public static string? Kind(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(BinarySentinel))
            return "This is a binary DXF; Lapin reads DXF files saved as text (ASCII). Save it again as DXF without the Binary option (in AutoCAD: Save As → Tools → Options → DXF Options), then import it.";
        if (IsDwg(bytes))
            return "This is a DWG file, not a DXF. Save it as DXF (in AutoCAD: Save As → AutoCAD DXF), then import it.";
        return null;
    }

    /// <summary>Whether the bytes are a DWG: it begins with its version, AC1015, AC1032…, then bytes no text DXF has.</summary>
    public static bool IsDwg(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 6 && bytes[..4].SequenceEqual("AC10"u8) && bytes[4] is >= (byte)'0' and <= (byte)'9' && bytes[5] is >= (byte)'0' and <= (byte)'9';

    public static DxfDocument Read(string text)
    {
        var pairs = Pairs(text);
        var version = ""; var units = 0;
        var doc = new DxfDocument();
        var layers = new List<DxfLayer>(); var ltypes = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        var blocks = new List<DxfBlock>(); var entities = new List<DxfEntity>();
        var sections = 0;
        // The blocks and entities read once the header has said the units (their hatches' arcs are made into chords by them).
        var deferred = new List<(string Name, List<Pair> Body)>();
        // Sections, each read by its own walker.
        for (var i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Code != 0 || pairs[i].Value != "SECTION" || i + 1 >= pairs.Count) continue;
            var name = pairs[i + 1].Value;
            var end = i + 2;
            while (end < pairs.Count && !(pairs[end].Code == 0 && pairs[end].Value == "ENDSEC")) end++;
            var body = pairs.GetRange(Math.Min(i + 2, pairs.Count), Math.Max(0, end - i - 2));
            sections++;
            switch (name)
            {
                case "HEADER": (version, units) = Header(body); break;
                case "TABLES": Tables(body, layers, ltypes); break;
                case "BLOCKS" or "ENTITIES": deferred.Add((name, body)); break;
            }
            i = end;
        }
        // Metres per unit for the chords of hatch boundaries' arcs (Lapin.Geometry/Chords); a file that does not say: metres, the finest.
        var f = DxfUnits.Factor(units) ?? 1;
        foreach (var (name, body) in deferred)
            if (name == "BLOCKS") blocks.AddRange(Blocks(body, f)); else entities.AddRange(Entities(Rawn(body), f));
        var d = new DxfDocument { Version = version, Units = units, Sections = sections, Comment = pairs.FirstOrDefault(p => p.Code == 999)?.Value.Trim(), Ended = pairs.Any(p => p.Code == 0 && p.Value == "EOF") };
        foreach (var l in layers) d.Layers.TryAdd(l.Name, l);
        foreach (var (k, v) in ltypes) d.LineTypes.TryAdd(k, v);
        foreach (var b in blocks) d.Blocks.TryAdd(b.Name, b);
        d.Entities.AddRange(entities);
        return d;
    }

    // ------------------------------------------------------------ text and pairs

    /// <summary>The bytes as text: UTF-8 when they are valid UTF-8 (R2007 and later), else the header's code page (windows-1252 by default).</summary>
    public static string Decode(byte[] bytes)
    {
        // A byte order mark (an editor saved the file again) is no part of the first group code: kept, it hid the header.
        if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) bytes = bytes[3..];
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var latin = Encoding.Latin1.GetString(bytes);
        var m = Regex.Match(latin, @"\$DWGCODEPAGE\s*\r?\n\s*3\s*\r?\n\s*([A-Za-z_0-9]+)");
        var page = 1252;
        if (m.Success && Regex.Match(m.Groups[1].Value, @"(\d{3,5})$") is { Success: true } n && int.TryParse(n.Groups[1].Value, out var p)) page = p;
        try { return Encoding.GetEncoding(page).GetString(bytes); }
        catch (Exception) { return Encoding.GetEncoding(1252).GetString(bytes); }
    }

    static List<Pair> Pairs(string text)
    {
        var lines = text.TrimStart('\uFEFF').Split('\n');
        var o = new List<Pair>(lines.Length / 2);
        for (var i = 0; i + 1 < lines.Length; i += 2)
        {
            if (!int.TryParse(lines[i].AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)) { i--; continue; }
            var v = lines[i + 1].TrimEnd('\r');
            o.Add(new Pair(code, code is 1 or 3 or 1000 ? v : v.Trim()));
        }
        return o;
    }

    static double D(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    static int I(string s) => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : (int)D(s);

    static (string Version, int Units) Header(List<Pair> body)
    {
        string version = ""; var units = 0;
        for (var i = 0; i < body.Count; i++)
        {
            if (body[i].Code != 9) continue;
            if (body[i].Value == "$ACADVER" && i + 1 < body.Count) version = body[i + 1].Value;
            if (body[i].Value == "$INSUNITS" && i + 1 < body.Count && body[i + 1].Code == 70) units = I(body[i + 1].Value);
        }
        return (version, units);
    }

    /// <summary>The entities of a stream: each from its 0 code to the next.</summary>
    static List<Raw> Rawn(List<Pair> body)
    {
        var o = new List<Raw>();
        Raw? cur = null;
        foreach (var p in body)
        {
            if (p.Code == 0) { cur = new Raw(p.Value, []); o.Add(cur); }
            else cur?.Pairs.Add(p);
        }
        return o;
    }

    // ------------------------------------------------------------ tables and blocks

    static void Tables(List<Pair> body, List<DxfLayer> layers, Dictionary<string, double[]> ltypes)
    {
        foreach (var r in Rawn(body))
        {
            switch (r.Type)
            {
                case "LAYER":
                {
                    var name = Str(r, 2) ?? "0";
                    var aci = Int(r, 62) ?? 7;
                    var flags = Int(r, 70) ?? 0;
                    var weight = Int(r, 370) is { } w and >= 0 ? Math.Clamp(w / 100.0, 0.05, 2) : 0.25;
                    var color = Int(r, 420) is { } tc ? DxfColors.Css(tc) : DxfColors.Aci(Math.Abs(aci));
                    layers.Add(new DxfLayer(name, color, weight, Str(r, 6) ?? "Continuous", aci >= 0, (flags & 1) != 0, (flags & 4) != 0));
                    break;
                }
                case "LTYPE":
                {
                    var name = Str(r, 2) ?? "";
                    ltypes[name] = r.Pairs.Where(p => p.Code == 49).Select(p => D(p.Value)).ToArray();
                    break;
                }
            }
        }
    }

    static List<DxfBlock> Blocks(List<Pair> body, double f)
    {
        var o = new List<DxfBlock>();
        var raws = Rawn(body);
        for (var i = 0; i < raws.Count; i++)
        {
            if (raws[i].Type != "BLOCK") continue;
            var head = raws[i];
            var j = i + 1;
            while (j < raws.Count && raws[j].Type != "ENDBLK") j++;
            var name = Str(head, 2) ?? "";
            o.Add(new DxfBlock(name, new Vec2(Num(head, 10) ?? 0, Num(head, 20) ?? 0), Entities(raws.GetRange(i + 1, j - i - 1), f)) { BaseZ = Num(head, 30) ?? 0 });
            i = j;
        }
        return o;
    }

    // ------------------------------------------------------------ entities

    static string? Str(Raw r, int code) => r.Pairs.FirstOrDefault(p => p.Code == code)?.Value;
    static double? Num(Raw r, int code) => r.Pairs.FirstOrDefault(p => p.Code == code) is { } p ? D(p.Value) : null;
    static int? Int(Raw r, int code) => r.Pairs.FirstOrDefault(p => p.Code == code) is { } p ? I(p.Value) : null;
    static Vec2 Pt(Raw r, int xCode) => new(Num(r, xCode) ?? 0, Num(r, xCode + 10) ?? 0);
    static bool Mirrored(Raw r) => Num(r, 230) is { } z && z < -0.5;

    static List<DxfEntity> Entities(List<Raw> raws, double f)
    {
        var o = new List<DxfEntity>();
        for (var i = 0; i < raws.Count; i++)
        {
            var r = raws[i];
            if (Int(r, 67) == 1) { o.Add(With(r, new DxfOther("paper space"))); continue; }
            switch (r.Type)
            {
                case "LINE":
                {
                    var (a, b) = (Pt(r, 10), Pt(r, 11));
                    if (Mirrored(r)) (a, b) = (a with { X = -a.X }, b with { X = -b.X });
                    o.Add(With(r, new DxfLine(a, b) { ZA = Num(r, 30), ZB = Num(r, 31) }));
                    break;
                }
                case "LWPOLYLINE":
                {
                    var verts = new List<(Vec2, double)>();
                    double? x = null, y = null, bulge = 0;
                    void Flush() { if (x is { } px && y is { } py) verts.Add((new Vec2(px, py), bulge ?? 0)); x = y = null; bulge = 0; }
                    foreach (var p in r.Pairs)
                    {
                        if (p.Code == 10) { Flush(); x = D(p.Value); }
                        else if (p.Code == 20) y = D(p.Value);
                        else if (p.Code == 42) bulge = D(p.Value);
                    }
                    Flush();
                    var closed = ((Int(r, 70) ?? 0) & 1) != 0;
                    if (Mirrored(r)) verts = verts.Select(v => (v.Item1 with { X = -v.Item1.X }, -v.Item2)).ToList();
                    if (verts.Count >= 2) o.Add(With(r, new DxfPolyline(verts, closed) { Elevation = Num(r, 38) }));
                    break;
                }
                case "POLYLINE":
                {
                    var flags = Int(r, 70) ?? 0;
                    if ((flags & (16 | 64)) != 0)
                    {
                        // A mesh: its vertex (and face) records up to SEQEND.
                        var end = i + 1;
                        while (end < raws.Count && raws[end].Type != "SEQEND") end++;
                        o.Add(With(r, (flags & 64) != 0 ? Polyface(raws, i + 1, end) : PolygonMesh(r, flags, raws, i + 1, end)));
                        i = end;
                        break;
                    }
                    var verts = new List<(Vec2, double)>();
                    var zs = new List<double>();
                    var j = i + 1;
                    for (; j < raws.Count && raws[j].Type != "SEQEND"; j++)
                        if (raws[j].Type == "VERTEX" && ((Int(raws[j], 70) ?? 0) & (16 | 64)) == 0) { verts.Add((Pt(raws[j], 10), Num(raws[j], 42) ?? 0)); zs.Add(Num(raws[j], 30) ?? 0); }
                    i = j;
                    if (Mirrored(r)) verts = verts.Select(v => (v.Item1 with { X = -v.Item1.X }, -v.Item2)).ToList();
                    if (verts.Count >= 2) o.Add(With(r, new DxfPolyline(verts, (flags & 1) != 0) { Elevation = (flags & 8) == 0 ? Num(r, 30) : null, Zs = (flags & 8) != 0 ? zs : null }));
                    break;
                }
                case "CIRCLE":
                {
                    var c = Pt(r, 10);
                    if (Mirrored(r)) c = c with { X = -c.X };
                    if (Num(r, 40) is { } rad && rad > 0) o.Add(With(r, new DxfCircle(c, rad)));
                    break;
                }
                case "ARC":
                {
                    var c = Pt(r, 10);
                    var (s, e) = (Num(r, 50) ?? 0, Num(r, 51) ?? 360);
                    if (Mirrored(r)) { c = c with { X = -c.X }; (s, e) = (180 - e, 180 - s); }
                    if (Num(r, 40) is { } rad && rad > 0) o.Add(With(r, new DxfArc(c, rad, s, e)));
                    break;
                }
                case "ELLIPSE":
                {
                    var c = Pt(r, 10); var major = Pt(r, 11);
                    var (s, e) = (Num(r, 41) ?? 0, Num(r, 42) ?? 2 * Math.PI);
                    if (Mirrored(r)) { c = c with { X = -c.X }; major = major with { X = -major.X }; (s, e) = (Math.PI - e, Math.PI - s); }
                    if (major.Length > 0) o.Add(With(r, new DxfEllipse(c, major, Math.Clamp(Num(r, 40) ?? 1, 1e-6, 1), s, e)));
                    break;
                }
                case "SPLINE":
                {
                    var flags = Int(r, 70) ?? 0;
                    var controls = Points(r, 10); var fits = Points(r, 11);
                    var knots = r.Pairs.Where(p => p.Code == 40).Select(p => D(p.Value)).ToList();
                    var weights = r.Pairs.Where(p => p.Code == 41).Select(p => D(p.Value)).ToList();
                    o.Add(With(r, new DxfSpline(Int(r, 71) ?? 3, knots, controls, weights, fits, (flags & 1) != 0)));
                    break;
                }
                case "TEXT":
                case "ATTRIB":
                case "ATTDEF":
                {
                    if (r.Type == "ATTDEF") { o.Add(With(r, new DxfOther("attribute definition"))); break; }
                    if (r.Type == "ATTRIB" && ((Int(r, 70) ?? 0) & 1) != 0) break; // invisible attribute
                    if (Text(r) is { } t) o.Add(t);
                    break;
                }
                case "MTEXT":
                    o.AddRange(MText(r));
                    break;
                case "HATCH":
                    if (Hatch(r, f) is { } h) o.Add(h);
                    break;
                case "INSERT":
                {
                    var attribs = new List<DxfText>();
                    var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (Int(r, 66) == 1)
                    {
                        var j = i + 1;
                        for (; j < raws.Count && raws[j].Type != "SEQEND"; j++)
                        {
                            if (raws[j].Type != "ATTRIB") continue;
                            if (Str(raws[j], 2) is { Length: > 0 } tag) values[tag] = Plain(Str(raws[j], 1) ?? "");
                            if (((Int(raws[j], 70) ?? 0) & 1) == 0 && Text(raws[j]) is { } t) attribs.Add(t);
                        }
                        i = j;
                    }
                    var at = Pt(r, 10);
                    var (sx, sy, rot) = (Num(r, 41) ?? 1, Num(r, 42) ?? 1, Num(r, 50) ?? 0);
                    var (z, sz) = (Num(r, 30) ?? 0, Num(r, 43) is { } s43 && s43 != 0 ? s43 : 1);
                    // A −Z extrusion: the OCS's x and z axes point the other way (its y does not), so x and z are negated.
                    if (Mirrored(r)) { at = at with { X = -at.X }; rot = -rot; sx = -sx; z = -z; sz = -sz; }
                    o.Add(With(r, new DxfInsert(Str(r, 2) ?? "", at, sx == 0 ? 1 : sx, sy == 0 ? 1 : sy, rot, Math.Max(1, Int(r, 70) ?? 1), Math.Max(1, Int(r, 71) ?? 1), Num(r, 44) ?? 0, Num(r, 45) ?? 0, attribs) { Z = Num(r, 30), WorldZ = z, Sz = sz, Values = values }));
                    break;
                }
                case "WIPEOUT":
                    if (Wipeout(r) is { } wo) o.Add(With(r, wo));
                    break;
                case "SOLID":
                case "TRACE":
                {
                    Vec2[] pts = [Pt(r, 10), Pt(r, 11), Pt(r, 13), Pt(r, 12)];
                    if (Num(r, 32) == null && Num(r, 13) == null) pts = pts[..3];
                    // A triangle repeats a corner.
                    var distinct = new List<Vec2>();
                    foreach (var p in pts) if (distinct.All(q => (q - p).Length > 1e-12)) distinct.Add(p);
                    if (Mirrored(r)) distinct = distinct.Select(p => p with { X = -p.X }).ToList();
                    if (distinct.Count >= 3) o.Add(With(r, new DxfSolid([.. distinct])));
                    break;
                }
                case "DIMENSION":
                {
                    var kind = (Int(r, 70) ?? 0) & 15;
                    o.Add(With(r, new DxfDimension(kind, Pt(r, 10), Pt(r, 11), Pt(r, 13), Pt(r, 14), Pt(r, 15), Pt(r, 16), Num(r, 50) ?? 0, Str(r, 1), Str(r, 2))));
                    break;
                }
                case "LEADER":
                {
                    var pts = Points(r, 10);
                    if (pts.Count >= 2) o.Add(With(r, new DxfLeader(pts)));
                    break;
                }
                case "POINT":
                    o.Add(With(r, new DxfPoint(new Vec3(Num(r, 10) ?? 0, Num(r, 20) ?? 0, Num(r, 30) ?? 0))));
                    break;
                case "3DFACE":
                    o.Add(With(r, Face3d(r)));
                    break;
                case "MESH":
                    o.Add(With(r, Mesh(r)));
                    break;
                case "VERTEX" or "SEQEND" or "ENDBLK": break;
                default:
                    o.Add(With(r, new DxfOther(r.Type)));
                    break;
            }
        }
        return o;
    }

    /// <summary>
    /// A WIPEOUT's polygon in the drawing (in-app report #310): its clip vertices (14/24) are in the image's pixels, (−0.5, −0.5) its
    /// top left corner, v down; a point is the insertion point (10) + u (11) · (x + 0.5) + v (12) · (height (23) − y − 0.5). A
    /// rectangular boundary (71 = 1) gives two opposite corners. Null when it has fewer than three points.
    /// </summary>
    static DxfWipeout? Wipeout(Raw r)
    {
        var (at, u, v) = (Pt(r, 10), Pt(r, 11), Pt(r, 12));
        var height = Num(r, 23) ?? 1;
        var px = Points(r, 14).Select(p => at + u * (p.X + 0.5) + v * (height - p.Y - 0.5)).ToList();
        if (Int(r, 71) == 1 && px.Count == 2)
        {
            var (a, b) = (px[0], px[1]);
            px = [a, new Vec2(b.X, a.Y), b, new Vec2(a.X, b.Y)];
        }
        if (px.Count > 1 && (px[0] - px[^1]).Length < 1e-12) px.RemoveAt(px.Count - 1);
        if (Mirrored(r)) px = [.. px.Select(p => p with { X = -p.X })];
        return px.Count >= 3 ? new DxfWipeout(px) : null;
    }

    static List<Vec2> Points(Raw r, int xCode)
    {
        var o = new List<Vec2>();
        double? x = null;
        foreach (var p in r.Pairs)
        {
            if (p.Code == xCode) x = D(p.Value);
            else if (p.Code == xCode + 10 && x is { } px) { o.Add(new Vec2(px, D(p.Value))); x = null; }
        }
        return o;
    }

    // ------------------------------------------------------------ surfaces

    static Vec3 P3(Raw r, int xCode) => new(Num(r, xCode) ?? 0, Num(r, xCode + 10) ?? 0, Num(r, xCode + 20) ?? 0);

    /// <summary>
    /// A 3DFACE: its four corners (10–13, world coordinates), the fourth the third again for a triangle. Its invisible-edge
    /// flags (70) are not kept: an edge between two faces in one plane, or folding only a little, is never drawn anyway
    /// (the tessellator's crease rule), which is what the flags mark on a face split into pieces. One with fewer than
    /// three distinct corners is no surface.
    /// </summary>
    static DxfEntity Face3d(Raw r)
    {
        var kept = new List<Vec3>(4);
        foreach (var p in (Vec3[])[P3(r, 10), P3(r, 11), P3(r, 12), P3(r, 13)])
            if (kept.Count == 0 || !Same(kept[^1], p)) kept.Add(p);
        if (kept.Count > 1 && Same(kept[0], kept[^1])) kept.RemoveAt(kept.Count - 1);
        return kept.Count >= 3 ? new DxfSurface(DxfSurface.Face3d, kept, [kept.Count == 3 ? [0, 1, 2] : [0, 1, 2, 3]]) : new DxfOther("3DFACE without area");
    }

    static bool Same(Vec3 a, Vec3 b) => Math.Abs(a.X - b.X) <= 1e-12 && Math.Abs(a.Y - b.Y) <= 1e-12 && Math.Abs(a.Z - b.Z) <= 1e-12;

    /// <summary>
    /// A polyface mesh (POLYLINE flag 64): its vertex records (VERTEX flags 64 + 128, world coordinates), then its face
    /// records (flag 128 alone, 71–74 the corners from 1; a negative one starts an invisible edge, its sign dropped; 0 unused).
    /// A face naming a vertex that is not there is left out.
    /// </summary>
    static DxfEntity Polyface(List<Raw> raws, int from, int end)
    {
        var verts = new List<Vec3>();
        var corners = new List<int[]>();
        for (var j = from; j < end; j++)
        {
            if (raws[j].Type != "VERTEX") continue;
            var vf = Int(raws[j], 70) ?? 0;
            if ((vf & 64) != 0) verts.Add(P3(raws[j], 10));
            else if ((vf & 128) != 0)
            {
                var f = new List<int>(4);
                foreach (var code in (int[])[71, 72, 73, 74])
                    if (Int(raws[j], code) is { } v && v != 0 && (f.Count == 0 || f[^1] != Math.Abs(v) - 1)) f.Add(Math.Abs(v) - 1);
                if (f.Count > 1 && f[0] == f[^1]) f.RemoveAt(f.Count - 1);
                if (f.Count >= 3) corners.Add([.. f]);
            }
        }
        var faces = corners.Where(f => f.All(v => v < verts.Count)).ToList();
        return faces.Count > 0 ? new DxfSurface(DxfSurface.Polyface, verts, faces) : new DxfOther("polyface mesh without faces");
    }

    /// <summary>
    /// A polygon mesh (POLYLINE flag 16): M × N vertices (71, 72) row by row, closed along M (flag 1) or N (flag 32), a quad
    /// between each four neighbours. A smoothed one (75) gives its fitted surface's vertices (73 × 74), its frame's control
    /// points (VERTEX flag 16) left out.
    /// </summary>
    static DxfEntity PolygonMesh(Raw r, int flags, List<Raw> raws, int from, int end)
    {
        var verts = new List<Vec3>();
        for (var j = from; j < end; j++)
            if (raws[j].Type == "VERTEX" && ((Int(raws[j], 70) ?? 0) & 16) == 0) verts.Add(P3(raws[j], 10));
        var (m, n) = (Int(r, 71) ?? 0, Int(r, 72) ?? 0);
        if (m * n != verts.Count && (Int(r, 73) ?? 0) * (Int(r, 74) ?? 0) == verts.Count) (m, n) = (Int(r, 73) ?? 0, Int(r, 74) ?? 0);
        if (m < 2 || n < 2 || m * n != verts.Count) return new DxfOther("polygon mesh with a wrong vertex count");
        var (closedM, closedN) = ((flags & 1) != 0, (flags & 32) != 0);
        var faces = new List<int[]>();
        for (var i = 0; i < (closedM ? m : m - 1); i++)
            for (var k = 0; k < (closedN ? n : n - 1); k++)
            {
                var (i1, k1) = ((i + 1) % m, (k + 1) % n);
                faces.Add([i * n + k, i * n + k1, i1 * n + k1, i1 * n + k]);
            }
        return new DxfSurface(DxfSurface.PolygonMesh, verts, faces);
    }

    /// <summary>
    /// A MESH (AC1027's subdivision mesh) by its level-0 cage: the vertex count (92) and the vertices (10/20/30), then the
    /// face list's size (93) and its items (90: each face its corner count, then its corners from 0). The subdivision level
    /// (91), the edges (94) and their creases (95, 140) are not read: Lapin takes the cage as the surface.
    /// </summary>
    static DxfEntity Mesh(Raw r)
    {
        var ps = r.Pairs;
        var k = ps.FindIndex(p => p.Code == 92);
        if (k < 0) return new DxfOther("MESH without vertices");
        var nv = I(ps[k].Value);
        k++;
        var verts = new List<Vec3>(Math.Clamp(nv, 0, 1 << 20));
        while (verts.Count < nv && k < ps.Count && ps[k].Code == 10)
        {
            var x = D(ps[k].Value); k++;
            var y = k < ps.Count && ps[k].Code == 20 ? D(ps[k++].Value) : 0;
            var z = k < ps.Count && ps[k].Code == 30 ? D(ps[k++].Value) : 0;
            verts.Add(new Vec3(x, y, z));
        }
        while (k < ps.Count && ps[k].Code != 93) k++;
        if (k >= ps.Count) return new DxfOther("MESH without faces");
        var size = I(ps[k].Value);
        k++;
        var items = new List<int>(Math.Clamp(size, 0, 1 << 22));
        while (items.Count < size && k < ps.Count && ps[k].Code == 90) items.Add(I(ps[k++].Value));
        var faces = new List<int[]>();
        for (var at = 0; at < items.Count;)
        {
            var count = items[at++];
            if (count <= 0 || at + count > items.Count) break;
            var f = items.GetRange(at, count);
            at += count;
            if (f.Count >= 3 && f.All(v => v >= 0 && v < verts.Count)) faces.Add([.. f]);
        }
        return faces.Count > 0 ? new DxfSurface(DxfSurface.Mesh, verts, faces) : new DxfOther("MESH without faces");
    }

    static T With<T>(Raw r, T e) where T : DxfEntity => e with
    {
        Layer = Str(r, 8) is { Length: > 0 } l ? l : "0",
        Aci = Int(r, 62) ?? 256,
        TrueColor = Int(r, 420),
        LineType = Str(r, 6),
        XData = XDataOf(r),
    };

    static Dictionary<string, IReadOnlyList<string>>? XDataOf(Raw r)
    {
        Dictionary<string, IReadOnlyList<string>>? o = null;
        List<string>? into = null;
        foreach (var p in r.Pairs)
        {
            if (p.Code == 1001) { o ??= new(StringComparer.OrdinalIgnoreCase); o[p.Value.Trim()] = into = []; continue; }
            if (into == null || p.Code < 1000 || p.Code == 1002) continue;
            into.Add(p.Value);
        }
        return o;
    }

    static DxfText? Text(Raw r)
    {
        var value = Plain(Str(r, 1) ?? "");
        var h = Num(r, 40) ?? 0;
        if (value.Length == 0 || h <= 0) return null;
        var (ha, va) = (Int(r, 72) ?? 0, Int(r, 73) ?? 0);
        var at = Pt(r, 10);
        // Aligned to a point other than the insertion: that point is the anchor (aligned and fit texts keep their first point).
        if ((ha is 1 or 2 or 4 || va != 0) && Num(r, 11) is not null) at = Pt(r, 11);
        if (ha == 4) (ha, va) = (1, 2);
        if (ha is 3 or 5) ha = 0;
        var rot = Num(r, 50) ?? 0;
        if (Mirrored(r)) { at = at with { X = -at.X }; rot = 180 - rot; }
        return With(r, new DxfText(at, h, rot, value, Math.Clamp(ha, 0, 2), Math.Clamp(va, 0, 3)) { Z = Num(r, 30) });
    }

    /// <summary>An MTEXT as one text per line, its paragraph anchored by its attachment point; each line below the last.</summary>
    static IEnumerable<DxfText> MText(Raw r)
    {
        var body = string.Concat(r.Pairs.Where(p => p.Code == 3).Select(p => p.Value)) + (Str(r, 1) ?? "");
        var rot = Num(r, 50) ?? (Num(r, 11) is { } dx ? Math.Atan2(Num(r, 21) ?? 0, dx) * 180 / Math.PI : 0);
        return MTextRecords(Pt(r, 10), Num(r, 40) ?? 0, rot, body, Int(r, 71) ?? 1, Num(r, 44) ?? 1, Mirrored(r), Num(r, 41) ?? 0).Select(t => With(r, t));
    }

    /// <summary>
    /// An MTEXT's lines as texts, laid out from its anchor, height, rotation (°), attachment (1–9) and line spacing
    /// factor; shared by the DXF and DWG readers so both give the same records.
    /// </summary>
    internal static IEnumerable<DxfText> MTextRecords(Vec2 at, double h, double rot, string body, int attach, double spacingFactor, bool mirrored, double width = 0)
    {
        if (h <= 0) yield break;
        var lines = MTextLines(body);
        if (lines.Count == 0) yield break;
        var spacing = h * 5.0 / 3 * spacingFactor;
        var (ha, va) = ((attach - 1) % 3, (attach - 1) / 3); // 0 left/1 centre/2 right; 0 top/1 middle/2 bottom
        if (mirrored) { at = at with { X = -at.X }; rot = 180 - rot; }
        var up = new Vec2(-Math.Sin(rot * Math.PI / 180), Math.Cos(rot * Math.PI / 180));
        // The first line's top sits at the anchor for a top attachment; the block hangs from it, is centred on it, or stands on it.
        var height = (lines.Count - 1) * spacing + h;
        var top = at + up * (va == 0 ? 0 : va == 1 ? height / 2 : height);
        // Its formatting read (forum topic 409): carried by its first line when there is any, for a reader that keeps it.
        var rich = MTextRich.Parse(body, h);
        var formatted = MTextRich.Formatted(rich);
        var first = true;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0) continue;
            var line = new DxfText(top - up * (i * spacing + h), h, rot, lines[i], ha, 1);
            if (formatted) line = first ? line with { Rich = rich, RichAt = at, RichAttach = Math.Clamp(attach, 1, 9), RichWidth = width } : line with { InRich = true };
            first = false;
            yield return line;
        }
    }

    static readonly Regex Controls = new(@"\\[ACcFfHhTtQqWwpOoLlKkX][^;\\{}]*;|\\[OoLlKkX]", RegexOptions.Compiled);
    static readonly Regex Stack = new(@"\\S([^;]*?)[\^/#]([^;]*?);", RegexOptions.Compiled);
    static readonly Regex Unicode = new(@"\\U\+([0-9A-Fa-f]{4})", RegexOptions.Compiled);
    static readonly Regex Mif = new(@"\\M\+[0-9A-Fa-f]{5}", RegexOptions.Compiled);

    /// <summary>MTEXT's formatting stripped: paragraphs as lines, fonts, heights, colours, stacking and braces gone, special codes as their characters.</summary>
    public static List<string> MTextLines(string body)
    {
        var s = body.Replace("\\\\", "\u0001").Replace("\\{", "\u0002").Replace("\\}", "\u0003");
        s = s.Replace("\\P", "\n").Replace("\\N", "\n").Replace("\\~", " ");
        s = Stack.Replace(s, m => $"{m.Groups[1].Value}/{m.Groups[2].Value}");
        s = Controls.Replace(s, "");
        s = Mif.Replace(s, "");
        s = s.Replace("{", "").Replace("}", "");
        s = s.Replace('\u0001', '\\').Replace('\u0002', '{').Replace('\u0003', '}');
        return s.Split('\n').Select(l => Plain(l).Trim()).ToList();
    }

    /// <summary>A text's special codes as characters: %%d °, %%p ±, %%c Ø, %%u and %%o dropped, \U+XXXX.</summary>
    public static string Plain(string s)
    {
        s = Unicode.Replace(s, m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        s = Regex.Replace(s, "%%[dD]", "°").Replace("%%p", "±").Replace("%%P", "±").Replace("%%c", "Ø").Replace("%%C", "Ø");
        s = Regex.Replace(s, "%%[uUoO]", "");
        s = Regex.Replace(s, "%%(\\d{3})", m => ((char)int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToString());
        return s.Replace("%%%", "%").Replace("\r", "").Replace("\n", " ");
    }

    // ------------------------------------------------------------ hatches

    /// <summary>A HATCH: its boundary loops as points (arcs by the chord rule at <paramref name="f"/> metres a unit), its pattern.</summary>
    static DxfHatch? Hatch(Raw r, double f)
    {
        var ps = r.Pairs;
        var name = Str(r, 2) ?? "SOLID";
        var solid = (Int(r, 70) ?? 0) == 1;
        var mirrored = Mirrored(r);
        var loops = new List<Vec2[]>();
        var def = new List<DxfPatternLine>();
        var k = ps.FindIndex(p => p.Code == 91);
        if (k < 0) return null;
        var nPaths = I(ps[k].Value);
        k++;
        Vec2 P(ref int i, int xCode)
        {
            double x = 0, y = 0;
            if (i < ps.Count && ps[i].Code == xCode) { x = D(ps[i].Value); i++; }
            if (i < ps.Count && ps[i].Code == xCode + 10) { y = D(ps[i].Value); i++; }
            return new Vec2(x, y);
        }
        double N(ref int i, int code, double dflt = 0) { if (i < ps.Count && ps[i].Code == code) { var v = D(ps[i].Value); i++; return v; } return dflt; }
        for (var path = 0; path < nPaths && k < ps.Count; path++)
        {
            if (ps[k].Code != 92) { k++; path--; continue; }
            var flags = I(ps[k].Value); k++;
            var pts = new List<Vec2>();
            if ((flags & 2) != 0)
            {
                var hasBulge = (int)N(ref k, 72) != 0;
                var closed = (int)N(ref k, 73) != 0;
                var n = (int)N(ref k, 93);
                var verts = new List<(Vec2, double)>();
                for (var v = 0; v < n && k < ps.Count && ps[k].Code == 10; v++)
                {
                    var p = P(ref k, 10);
                    var b = hasBulge ? N(ref k, 42) : 0;
                    verts.Add((p, b));
                }
                pts = DxfCurves.Polyline(verts, true, f);
                _ = closed;
            }
            else
            {
                var n = (int)N(ref k, 93);
                for (var e = 0; e < n && k < ps.Count; e++)
                {
                    if (ps[k].Code != 72) { k++; e--; continue; }
                    var type = I(ps[k].Value); k++;
                    switch (type)
                    {
                        case 1: { var a = P(ref k, 10); var b = P(ref k, 11); Append(pts, [a, b]); break; }
                        case 2:
                        {
                            var c = P(ref k, 10); var rad = N(ref k, 40); var s = N(ref k, 50); var en = N(ref k, 51, 360); var ccw = (int)N(ref k, 73, 1) != 0;
                            // A clockwise edge stores its angles as their complements (360 − angle; not in the DXF reference, as
                            // ezdxf reads it): it runs clockwise from 360 − start to 360 − end, the counter-clockwise arc from
                            // 360 − end to 360 − start reversed.
                            var arc = ccw ? DxfCurves.Arc(c, rad, s, en, f) : DxfCurves.Arc(c, rad, 360 - en, 360 - s, f);
                            if (!ccw) arc.Reverse();
                            Append(pts, arc);
                            break;
                        }
                        case 3:
                        {
                            var c = P(ref k, 10); var major = P(ref k, 11); var ratio = N(ref k, 40, 1); var s = N(ref k, 50); var en = N(ref k, 51, 360); var ccw = (int)N(ref k, 73, 1) != 0;
                            // A clockwise edge's parameters are complements too (as an arc's).
                            var arc = ccw ? DxfCurves.Ellipse(c, major, ratio, s * Math.PI / 180, en * Math.PI / 180, f)
                                : DxfCurves.Ellipse(c, major, ratio, (360 - en) * Math.PI / 180, (360 - s) * Math.PI / 180, f);
                            if (!ccw) arc.Reverse();
                            Append(pts, arc);
                            break;
                        }
                        case 4:
                        {
                            var degree = (int)N(ref k, 94, 3); _ = N(ref k, 73); _ = N(ref k, 74);
                            var nk = (int)N(ref k, 95); var nc = (int)N(ref k, 96);
                            var knots = new List<double>(); var ctrl = new List<Vec2>(); var weights = new List<double>();
                            for (var q = 0; q < nk && k < ps.Count && ps[k].Code == 40; q++) knots.Add(N(ref k, 40));
                            for (var q = 0; q < nc && k < ps.Count && ps[k].Code == 10; q++) { ctrl.Add(P(ref k, 10)); if (k < ps.Count && ps[k].Code == 42) weights.Add(N(ref k, 42)); }
                            var nf = (int)N(ref k, 97);
                            var fits = new List<Vec2>();
                            for (var q = 0; q < nf && k < ps.Count && ps[k].Code == 11; q++) fits.Add(P(ref k, 11));
                            // Start and end tangents may follow.
                            if (k < ps.Count && ps[k].Code == 12) P(ref k, 12);
                            if (k < ps.Count && ps[k].Code == 13) P(ref k, 13);
                            Append(pts, DxfCurves.Spline(degree, knots, ctrl, weights, fits));
                            break;
                        }
                    }
                }
            }
            // The source objects of the boundary.
            var ns = (int)N(ref k, 97);
            for (var q = 0; q < ns && k < ps.Count && ps[k].Code == 330; q++) k++;
            if ((flags & 8) != 0) continue; // a text box: no loop
            if (pts.Count >= 2 && (pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
            if (mirrored) pts = pts.Select(p => p with { X = -p.X }).ToList();
            if (pts.Count >= 3) loops.Add([.. pts]);
        }
        // The pattern: style, type, angle, scale, double, then its lines.
        var scale = 1.0; var angle = 0.0;
        for (; k < ps.Count; k++)
        {
            if (ps[k].Code == 52) angle = D(ps[k].Value);
            else if (ps[k].Code == 41) scale = D(ps[k].Value);
            else if (ps[k].Code == 78) { var n = I(ps[k].Value); k++; for (var q = 0; q < n && k < ps.Count; q++) { var a = N(ref k, 53); var bx = N(ref k, 43); var by = N(ref k, 44); var ox = N(ref k, 45); var oy = N(ref k, 46); var nd = (int)N(ref k, 79); var dashes = new List<double>(); for (var d = 0; d < nd; d++) dashes.Add(N(ref k, 49)); def.Add(new DxfPatternLine(a, new Vec2(bx, by), new Vec2(ox, oy), dashes)); } k--; }
            else if (ps[k].Code == 98) break;
        }
        if (mirrored) def = def.Select(l => new DxfPatternLine(180 - l.AngleDeg, l.Base with { X = -l.Base.X }, l.Offset with { X = -l.Offset.X }, l.Dashes)).ToList();
        if (loops.Count == 0) return null;
        return With(r, new DxfHatch(name, solid, scale == 0 ? 1 : scale, mirrored ? -angle : angle, loops, def));
    }

    static void Append(List<Vec2> loop, IReadOnlyList<Vec2> piece)
    {
        if (piece.Count == 0) return;
        var start = loop.Count > 0 && (loop[^1] - piece[0]).Length < 1e-9 ? 1 : 0;
        for (var i = start; i < piece.Count; i++) loop.Add(piece[i]);
    }
}

/// <summary>
/// Curves as points: bulged polylines, arcs, ellipses, splines (drawing units). Arcs and ellipses by the one chord rule
/// (Lapin.Geometry/Chords: 1 mm off the curve at most) at <c>f</c> metres a drawing unit (1 when unknown: the finest); they
/// were every 5°, 48 mm off a 50 m arc.
/// </summary>
public static class DxfCurves
{
    /// <summary>A polyline with bulges as points; a closed one ends where it starts (its last vertex's bulge spans back to the first).</summary>
    public static List<Vec2> Polyline(IReadOnlyList<(Vec2 P, double Bulge)> verts, bool closed, double f = 1)
    {
        var o = new List<Vec2>();
        var n = verts.Count;
        if (n == 0) return o;
        var segs = closed ? n : n - 1;
        o.Add(verts[0].P);
        for (var i = 0; i < segs; i++)
        {
            var (a, b) = (verts[i], verts[(i + 1) % n]);
            if (Math.Abs(a.Bulge) < 1e-12 || (b.P - a.P).Length < 1e-12) { o.Add(b.P); continue; }
            var arc = BulgeArc(a.P, b.P, a.Bulge);
            var pts = Arc(arc.C, arc.R, arc.StartDeg, arc.EndDeg, f);
            if (a.Bulge < 0) pts.Reverse();
            for (var j = 1; j < pts.Count; j++) o.Add(pts[j]);
        }
        return o;
    }

    /// <summary>The arc a bulge describes between two points: its centre, radius, and counter-clockwise angles (°) from the one the arc runs from.</summary>
    public static (Vec2 C, double R, double StartDeg, double EndDeg) BulgeArc(Vec2 a, Vec2 b, double bulge)
    {
        var theta = 4 * Math.Atan(Math.Abs(bulge));
        var chord = (b - a).Length;
        var r = chord / (2 * Math.Sin(theta / 2));
        var mid = (a + b) * 0.5;
        var h = Math.Sqrt(Math.Max(0, r * r - chord * chord / 4)) * (theta > Math.PI ? -1 : 1);
        var n = (b - a).Normalized().Perp;
        var c = mid + n * (bulge > 0 ? h : -h);
        var (sa, ea) = (Math.Atan2(a.Y - c.Y, a.X - c.X) * 180 / Math.PI, Math.Atan2(b.Y - c.Y, b.X - c.X) * 180 / Math.PI);
        return bulge > 0 ? (c, r, sa, ea) : (c, r, ea, sa);
    }

    /// <summary>An arc counter-clockwise from start to end (°) as points.</summary>
    public static List<Vec2> Arc(Vec2 c, double r, double startDeg, double endDeg, double f = 1)
    {
        var s = startDeg * Math.PI / 180; var e = endDeg * Math.PI / 180;
        var sweep = Sweep(e - s);
        var n = Chords.Count(Math.Abs(r) * f, sweep, 2);
        return Enumerable.Range(0, n + 1).Select(i => c + new Vec2(Math.Cos(s + sweep * i / n), Math.Sin(s + sweep * i / n)) * r).ToList();
    }

    /// <summary>
    /// A counter-clockwise sweep in (0, 2π] (radians). By remainder, not by adding turns one at a time: an angle of
    /// 1e17 from a broken file stays the same after adding 2π, and the loop never ended. Not finite: a whole turn.
    /// </summary>
    public static double Sweep(double sweep)
    {
        if (!double.IsFinite(sweep)) return 2 * Math.PI;
        if (sweep > 1e-12 && sweep <= 2 * Math.PI + 1e-9) return sweep;
        var r = sweep % (2 * Math.PI);
        if (r <= 1e-12) r += 2 * Math.PI;
        return r;
    }

    /// <summary>An ellipse arc (parameters in radians) as points.</summary>
    public static List<Vec2> Ellipse(Vec2 c, Vec2 major, double ratio, double start, double end, double f = 1)
    {
        var minor = major.Perp * ratio;
        var sweep = Sweep(end - start);
        var n = Chords.Ellipse(major.Length * f, minor.Length * f, sweep, 4);
        return Enumerable.Range(0, n + 1).Select(i => { var t = start + sweep * i / n; return c + major * Math.Cos(t) + minor * Math.Sin(t); }).ToList();
    }

    /// <summary>A B-spline (de Boor, rational when weighted) as points, eight per span; through its fit points when it has no control points.</summary>
    public static List<Vec2> Spline(int degree, IReadOnlyList<double> knots, IReadOnlyList<Vec2> controls, IReadOnlyList<double> weights, IReadOnlyList<Vec2> fits)
    {
        if (controls.Count < 2) return fits.ToList();
        var p = Math.Clamp(degree, 1, Math.Max(1, controls.Count - 1));
        var n = controls.Count;
        var k = knots.Count == n + p + 1 ? knots.ToArray() : Enumerable.Range(0, n + p + 1).Select(i => (double)Math.Clamp(i - p, 0, n - p)).ToArray();
        var w = weights.Count == n ? weights.ToArray() : Enumerable.Repeat(1.0, n).ToArray();
        var (t0, t1) = (k[p], k[n]);
        var spans = Math.Max(1, n - p);
        var samples = spans * 8;
        var o = new List<Vec2>(samples + 1);
        for (var i = 0; i <= samples; i++)
        {
            var t = t0 + (t1 - t0) * i / samples;
            o.Add(DeBoor(t, p, k, controls, w));
        }
        return o;
    }

    static Vec2 DeBoor(double t, int p, double[] k, IReadOnlyList<Vec2> c, double[] w)
    {
        var n = c.Count;
        var s = p;
        while (s < n - 1 && t >= k[s + 1]) s++;
        var x = new double[p + 1]; var y = new double[p + 1]; var ww = new double[p + 1];
        for (var j = 0; j <= p; j++) { var idx = s - p + j; x[j] = c[idx].X * w[idx]; y[j] = c[idx].Y * w[idx]; ww[j] = w[idx]; }
        for (var r = 1; r <= p; r++)
            for (var j = p; j >= r; j--)
            {
                var i = s - p + j;
                var den = k[i + p - r + 1] - k[i];
                var a = den <= 0 ? 0 : (t - k[i]) / den;
                x[j] = (1 - a) * x[j - 1] + a * x[j];
                y[j] = (1 - a) * y[j - 1] + a * y[j];
                ww[j] = (1 - a) * ww[j - 1] + a * ww[j];
            }
        return ww[p] == 0 ? new Vec2(x[p], y[p]) : new Vec2(x[p] / ww[p], y[p] / ww[p]);
    }

    /// <summary>A line type's dashes as one of Lapin's: continuous, dashed, dotted, dash-dot, dash-dot-dot.</summary>
    public static string LineType(string? name, double[]? elements)
    {
        var n = (name ?? "").ToUpperInvariant();
        if (n is "" or "CONTINUOUS" or "BYLAYER" or "BYBLOCK" || elements is not { Length: > 1 }) return "continuous";
        var dashes = elements.Where(e => e > 1e-12).Count();
        var dots = elements.Where(e => Math.Abs(e) <= 1e-12).Count();
        // Two dots to a dash (AutoCAD's DIVIDE, a section line): dash dot dot (decision 715).
        if (dashes > 0 && dots >= 2 * dashes) return "dashdotdot";
        if (dashes > 0 && dots > 0) return "dashdot";
        if (dashes == 0 && dots > 0) return "dotted";
        if (n.Contains("DIVIDE") || n.Contains("PHANTOM") || n.Contains("DOTDOT")) return "dashdotdot";
        if (n.Contains("DOT") && n.Contains("DASH")) return "dashdot";
        if (n.Contains("DOT")) return "dotted";
        return "dashed";
    }
}
