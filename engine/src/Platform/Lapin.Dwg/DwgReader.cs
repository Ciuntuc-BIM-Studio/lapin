using System.Text;
using Lapin.Geometry;

namespace Lapin.Drawing.Import.Dwg;

/// <summary>What a DWG held, as read: the drawing as the DXF importer's <see cref="DxfDocument"/>, and the counts of what was read and left out.</summary>
public sealed class DwgResult
{
    public required DxfDocument Document { get; init; }
    public required string Version { get; init; }
    /// <summary>Model space's entities by DXF type name, every type (read or not).</summary>
    public Dictionary<string, int> ModelTypes { get; } = new(StringComparer.Ordinal);
    /// <summary>Model space's entities of the types this reader brings in, by layer.</summary>
    public Dictionary<string, int> ModelLayers { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Entities left out (types not read yet, proxies, custom objects), by type name, in all blocks.</summary>
    public Dictionary<string, int> Skipped { get; } = new(StringComparer.Ordinal);
    /// <summary>Objects that could not be read (damaged, or a layout this reader gets wrong): counted, never fatal.</summary>
    public int Failed { get; set; }
    public int ObjectCrcMismatches { get; set; }
    public int PageChecksumMismatches { get; set; }
}

/// <summary>
/// A read-only DWG reader for the R2004 container family (AC1018 R2004, AC1024 R2010, AC1027 R2013, AC1032 R2018),
/// written after the Open Design Alliance's public Open Design Specification for .dwg files (5.4.1). It returns the
/// same <see cref="DxfDocument"/> as <see cref="DxfReader"/>, so everything above it imports a DWG unchanged.
/// Reads: the header's $INSUNITS, the classes, the object map, LAYER, LTYPE, BLOCK_HEADER and blocks, and LINE,
/// CIRCLE, ARC, LWPOLYLINE, TEXT, MTEXT (its text), INSERT/MINSERT, POINT and 3DFACE. Every other entity is
/// counted by type and left out. A damaged or truncated file is refused with a <see cref="InvalidDataException"/>.
/// </summary>
public static class DwgReader
{
    public static bool IsDwg(ReadOnlySpan<byte> bytes) => DxfReader.IsDwg(bytes);

    public static DxfDocument Read(byte[] bytes) => Load(bytes).Document;

    public static DwgResult Load(byte[] bytes)
    {
        if (!IsDwg(bytes)) throw new InvalidDataException("This is not a DWG file.");
        var version = Encoding.ASCII.GetString(bytes, 0, 6);
        switch (version)
        {
            case "AC1018" or "AC1024" or "AC1027" or "AC1032": break;
            case "AC1021": throw new InvalidDataException("This DWG is in the AutoCAD 2007 format (AC1021), which Lapin cannot read yet. Save it as DWG 2010 or later, or as DXF, then import it.");
            case "AC1012" or "AC1014" or "AC1015": throw new InvalidDataException($"This DWG is in an AutoCAD R13–2000 format ({version}), which Lapin cannot read yet. Save it as DWG 2004 or later, or as DXF, then import it.");
            default: throw new InvalidDataException($"This DWG's version ({version}) is one Lapin cannot read. Save it as DXF, then import it.");
        }
        try
        {
            return new Parser(bytes, version).Run();
        }
        catch (InvalidDataException) { throw; }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or OverflowException or InvalidOperationException or OutOfMemoryException)
        {
            throw new InvalidDataException("The DWG file is damaged; Lapin could not read it (" + e.GetType().Name + ").");
        }
    }

    /// <summary>The DXF name of the fixed object types (§20.3).</summary>
    static readonly Dictionary<int, string> FixedNames = new()
    {
        [1] = "TEXT", [2] = "ATTRIB", [3] = "ATTDEF", [4] = "BLOCK", [5] = "ENDBLK", [6] = "SEQEND", [7] = "INSERT", [8] = "INSERT",
        [0x0A] = "VERTEX", [0x0B] = "VERTEX", [0x0C] = "VERTEX", [0x0D] = "VERTEX", [0x0E] = "VERTEX", [0x0F] = "POLYLINE", [0x10] = "POLYLINE",
        [0x11] = "ARC", [0x12] = "CIRCLE", [0x13] = "LINE", [0x14] = "DIMENSION", [0x15] = "DIMENSION", [0x16] = "DIMENSION", [0x17] = "DIMENSION",
        [0x18] = "DIMENSION", [0x19] = "DIMENSION", [0x1A] = "DIMENSION", [0x1B] = "POINT", [0x1C] = "3DFACE", [0x1D] = "POLYLINE", [0x1E] = "POLYLINE",
        [0x1F] = "SOLID", [0x20] = "TRACE", [0x21] = "SHAPE", [0x22] = "VIEWPORT", [0x23] = "ELLIPSE", [0x24] = "SPLINE", [0x25] = "REGION",
        [0x26] = "3DSOLID", [0x27] = "BODY", [0x28] = "RAY", [0x29] = "XLINE", [0x2A] = "DICTIONARY", [0x2B] = "OLEFRAME", [0x2C] = "MTEXT",
        [0x2D] = "LEADER", [0x2E] = "TOLERANCE", [0x2F] = "MLINE", [0x30] = "BLOCK_CONTROL", [0x31] = "BLOCK_RECORD", [0x32] = "LAYER_CONTROL",
        [0x33] = "LAYER", [0x34] = "STYLE_CONTROL", [0x35] = "STYLE", [0x38] = "LTYPE_CONTROL", [0x39] = "LTYPE", [0x4A] = "OLE2FRAME",
        [0x4D] = "LWPOLYLINE", [0x4E] = "HATCH", [0x4F] = "XRECORD", [0x50] = "ACDBPLACEHOLDER", [0x52] = "LAYOUT",
        [0x1F2] = "ACAD_PROXY_ENTITY", [0x1F3] = "ACAD_PROXY_OBJECT",
    };

    /// <summary>The types this reader turns into DXF records.</summary>
    public static readonly IReadOnlySet<string> Supported = new HashSet<string>(StringComparer.Ordinal)
    {
        "LINE", "CIRCLE", "ARC", "LWPOLYLINE", "TEXT", "MTEXT", "INSERT", "POINT", "3DFACE",
    };

    /// <summary>Lineweights by their index in a layer's flags (hundredths of a mm).</summary>
    static readonly int[] LineWeights = [0, 5, 9, 13, 15, 18, 20, 25, 30, 35, 40, 50, 53, 60, 70, 80, 90, 100, 106, 120, 140, 158, 200, 211];

    /// <summary>The DWG code page numbers (file header 0x13) as Windows code pages.</summary>
    static int WindowsCodePage(int dwg) => dwg switch
    {
        28 => 1250, 29 => 1251, 30 => 1252, 31 => 936, 32 => 1253, 33 => 1254, 34 => 1255, 35 => 1256, 36 => 1257, 37 => 874,
        38 => 932, 39 => 936, 40 => 949, 41 => 950, 42 => 1361, 44 => 1258, 22 => 932, 24 => 950, 25 => 949, 26 => 1361,
        11 => 437, 12 => 850, 13 => 852, 14 => 855, 15 => 857, 16 => 860, 17 => 861, 18 => 863, 19 => 864, 20 => 865, 21 => 869, 27 => 866,
        2 => 28591, 3 => 28592, 4 => 28593, 5 => 28594, 6 => 28595, 7 => 28596, 8 => 28597, 9 => 28598, 10 => 28599,
        _ => 1252,
    };

    sealed class Obj
    {
        public int Type;
        public ulong Handle;
        public required DwgBitReader D;
        public required DwgBitReader S;
        public required DwgBitReader H;
        // Entities
        public int EntMode;
        public int NumReactors;
        public bool XDicMissing;
        public int ColorFlags;
        public int Aci = 256;
        public int? TrueColor;
        public int LtFlags, PlotFlags, MaterialFlags;
        public int VisualStyles;
        public ulong Layer, LineType;
    }

    sealed record LayerRec(string Name, int Flags, int Aci, int? TrueColor, bool Off, int LineWeight, ulong LineType);
    sealed record BlockRec(ulong Handle, string Name, Vec2 Base, List<ulong> Owned);

    sealed class Parser
    {
        readonly byte[] _file;
        readonly string _version;
        readonly bool _r2007, _r2010, _r2013, _r2018;
        readonly DwgContainer _c;
        readonly Encoding _enc;
        byte[] _objects = [];
        readonly Dictionary<ulong, int> _map = [];
        readonly Dictionary<int, (string Name, bool Entity)> _classes = [];
        readonly Dictionary<ulong, LayerRec> _layers = [];
        readonly Dictionary<ulong, string> _ltypeNames = [];
        readonly Dictionary<string, double[]> _ltypes = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<ulong, BlockRec> _blocks = [];
        DwgResult? _result;
        int _units;

        public Parser(byte[] file, string version)
        {
            _file = file;
            _version = version;
            _r2007 = string.CompareOrdinal(version, "AC1021") >= 0;
            _r2010 = string.CompareOrdinal(version, "AC1024") >= 0;
            _r2013 = string.CompareOrdinal(version, "AC1027") >= 0;
            _r2018 = string.CompareOrdinal(version, "AC1032") >= 0;
            _c = new DwgContainer(file);
            _enc = Encoding.Latin1;
            if (!_r2007)
            {
                try
                {
                    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                    _enc = Encoding.GetEncoding(WindowsCodePage(_c.CodePage));
                }
                catch (Exception) { _enc = Encoding.Latin1; }
            }
        }

        DwgBitReader Reader(byte[] b, long start, long end) => new(b, start, end) { Unicode = _r2007, Encoding = _enc };

        public DwgResult Run()
        {
            _units = HeaderUnits(_c.Section("AcDb:Header"));
            if (_c.Has("AcDb:Classes")) Classes(_c.Section("AcDb:Classes"));
            ObjectMap(_c.Section("AcDb:Handles"));
            _objects = _c.Section("AcDb:AcDbObjects");

            var doc = new DxfDocument { Version = _version, Format = "DWG", Units = _units, Sections = 1, Ended = true };
            _result = new DwgResult { Document = doc, Version = _version, PageChecksumMismatches = _c.ChecksumMismatches };

            // Tables: every LAYER, LTYPE and BLOCK_HEADER object in the map.
            foreach (var h in _map.Keys)
            {
                var t = PeekType(h);
                try
                {
                    if (t == 0x33) Layer(h);
                    else if (t == 0x39) LineType(h);
                    else if (t == 0x31) Block(h);
                }
                catch (InvalidDataException) { _result.Failed++; }
            }
            foreach (var l in _layers.Values)
            {
                var color = l.TrueColor is { } tc ? DxfColors.Css(tc) : DxfColors.Aci(Math.Abs(l.Aci));
                var weight = l.LineWeight >= 0 ? Math.Clamp(l.LineWeight / 100.0, 0.05, 2) : 0.25;
                var lt = l.LineType != 0 && _ltypeNames.TryGetValue(l.LineType, out var ln) ? ln : "Continuous";
                doc.Layers.TryAdd(l.Name, new DxfLayer(l.Name, color, weight, lt, !l.Off, (l.Flags & 1) != 0, (l.Flags & 4) != 0));
            }
            foreach (var (k, v) in _ltypes) doc.LineTypes.TryAdd(k, v);

            // Anonymous blocks are stored as "*U", "*D", "*T"…; a DXF numbers them (*U18) by a counter the DWG does not keep.
            // Each gets a number of its own, in handle order, so its inserts find it.
            var anonymous = 0;
            foreach (var h in _blocks.Keys.Order().ToList())
                if (_blocks[h].Name is { Length: 2 } n && n[0] == '*') _blocks[h] = _blocks[h] with { Name = n + (++anonymous).ToString(System.Globalization.CultureInfo.InvariantCulture) };

            foreach (var b in _blocks.Values)
            {
                var model = b.Name.Equals("*Model_Space", StringComparison.OrdinalIgnoreCase);
                var paper = b.Name.Equals("*Paper_Space", StringComparison.OrdinalIgnoreCase);
                var list = new List<DxfEntity>();
                foreach (var eh in b.Owned)
                {
                    var name = TypeName(eh);
                    if (model)
                    {
                        _result.ModelTypes[name] = _result.ModelTypes.GetValueOrDefault(name) + 1;
                    }
                    DxfEntity? e = null;
                    string? layer = null;
                    if (Supported.Contains(name))
                    {
                        try { (e, layer) = Entity(eh); }
                        catch (InvalidDataException) { _result.Failed++; }
                    }
                    else _result.Skipped[name] = _result.Skipped.GetValueOrDefault(name) + 1;
                    if (model && layer != null) _result.ModelLayers[layer] = _result.ModelLayers.GetValueOrDefault(layer) + 1;
                    if (e == null) continue;
                    if (paper) { doc.Entities.Add(new DxfOther("paper space") { Layer = e.Layer }); continue; }
                    var into = model ? doc.Entities : list;
                    if (e is DwgMText m)
                    {
                        foreach (var t in DxfReader.MTextRecords(m.At, m.Height, m.RotationDeg, m.Body, m.Attach, m.Spacing, m.Mirrored))
                            into.Add(t with { Layer = m.Layer, Aci = m.Aci, TrueColor = m.TrueColor, LineType = m.LineType });
                    }
                    else into.Add(e);
                }
                if (!model) doc.Blocks.TryAdd(b.Name, new DxfBlock(b.Name, b.Base, paper ? [] : list));
            }
            // What was counted and not brought in, for the import to say (the DXF reader keeps such records as DxfOther).
            // A layout's VIEWPORT is paper space's machinery, not drawing: never said.
            foreach (var (k, v) in _result.Skipped) if (k != "VIEWPORT") doc.LeftOut[k] = v;
            return _result;
        }

        // ------------------------------------------------------------ header (§9)

        static readonly byte[] HeaderSentinel = [0xCF, 0x7B, 0x1F, 0x23, 0xFD, 0xDE, 0x38, 0xA9, 0x5F, 0x7C, 0x68, 0xB8, 0x4E, 0x6D, 0x33, 0x5F];

        /// <summary>The header variables read in order as far as $INSUNITS.</summary>
        int HeaderUnits(byte[] s)
        {
            if (s.Length < 24 || !s.AsSpan(0, 16).SequenceEqual(HeaderSentinel)) throw new InvalidDataException("The DWG file is damaged (its header section does not start as it should).");
            var r = Reader(s, 16 * 8, (long)s.Length * 8);
            var size = (uint)r.RL();
            if ((_r2010 && _c.Maintenance > 3) || _r2018) r.RL();
            var d = r;
            // R2007+: the data stream's size in bits (counted from before this field); its strings and handles lie past
            // the data and are not needed for $INSUNITS, so TV and H fields are skipped there.
            if (_r2007)
            {
                var at = r.Position;
                var bits = (uint)r.RL();
                var end = at + bits;
                if (end > (long)s.Length * 8 || end < r.Position) throw new InvalidDataException("The DWG file is damaged (its header's size is impossible).");
                d = Reader(s, r.Position, end);
            }
            else if (16 * 8 + 32 + (long)size * 8 > (long)s.Length * 8) throw new InvalidDataException("The DWG file is damaged (its header's size is impossible).");
            void TV() { if (!_r2007) d.TV(); }
            void H() { if (!_r2007) d.HandleRaw(); }
            void Bs(int n) { for (var i = 0; i < n; i++) d.B(); }
            void BS(int n) { for (var i = 0; i < n; i++) d.BS(); }
            void BL(int n) { for (var i = 0; i < n; i++) d.BL(); }
            void BD(int n) { for (var i = 0; i < n; i++) d.BD(); }
            void P3(int n) { for (var i = 0; i < n; i++) d.Point3(); }
            void CMC() { d.BS(); d.BL(); var f = d.RC(); if ((f & 1) != 0) TV(); if ((f & 2) != 0) TV(); }

            if (_r2013) d.BLL();
            BD(4); TV(); TV(); TV(); TV(); BL(2);
            Bs(2 + 7); // DIMASO, DIMSHO; PLINEGEN … LIMCHECK
            Bs(1); // R2004+: undocumented
            Bs(11); // USRTIMER … PELLIPSE
            BS(8); // PROXYGRAPHICS, TREEDEPTH, LUNITS, LUPREC, AUNITS, AUPREC, ATTMODE, PDMODE
            BL(3);
            BS(19); // USERI1–5 … TEXTQLTY
            BD(21); // LTSCALE … CELTSCALE
            if (!_r2007) TV(); // MENUNAME
            BL(4); BL(3); BL(4);
            CMC();
            d.HandleRaw(); // HANDSEED, always in the data stream
            H(); H(); H(); // CLAYER, TEXTSTYLE, CELTYPE
            if (_r2007) H(); // CMATERIAL
            H(); H(); // DIMSTYLE, CMLSTYLE
            BD(1); // PSVPSCALE
            P3(3); d.Raw2(); d.Raw2(); BD(1); P3(3); H(); // paper space: INSBASE … UCSNAME
            H(); BS(1); H(); P3(6); // PUCSORTHOREF … PUCSORGBACK
            P3(3); d.Raw2(); d.Raw2(); BD(1); P3(3); H(); // model space
            H(); BS(1); H(); P3(6);
            TV(); TV(); // DIMPOST, DIMAPOST
            BD(9); // DIMSCALE … DIMTM
            if (_r2007) { BD(2); BS(1); CMC(); }
            Bs(6); BS(3); // DIMTOL … DIMSE2, DIMTAD, DIMZIN, DIMAZIN
            if (_r2007) BS(1); // DIMARCSYM
            BD(8); // DIMTXT … DIMGAP
            BD(1); d.B(); BS(1); Bs(4); // DIMALTRND, DIMALT, DIMALTD, DIMTOFL, DIMSAH, DIMTIX, DIMSOXD
            CMC(); CMC(); CMC();
            BS(11); Bs(2); BS(4); d.B(); BS(1); // DIMADEC … DIMJUST, DIMSD1/2, DIMTOLJ … DIMALTTZ, DIMUPT, DIMATFIT
            if (_r2007) d.B(); // DIMFXLON
            if (_r2010) { d.B(); BD(1); TV(); BD(1); TV(); }
            for (var i = 0; i < 5; i++) H(); // DIMTXSTY … DIMBLK2
            if (_r2007) { H(); H(); H(); }
            BS(2); // DIMLWD, DIMLWE
            for (var i = 0; i < 9 + 3; i++) H(); // control objects, dictionaries
            BS(2); TV(); TV(); // TSTACKALIGN, TSTACKSIZE, HYPERLINKBASE, STYLESHEET
            H(); H(); H(); H(); H(); // LAYOUTS, PLOTSETTINGS, PLOTSTYLES; MATERIALS, COLORS
            if (_r2007) H();
            if (_r2013) H();
            d.BL(); // flags
            var units = d.BS();
            return units is >= 0 and <= 24 ? units : 0;
        }

        /// <summary>
        /// The string stream of an R2007+ object or section (§20.1): a flag bit just before <paramref name="end"/>,
        /// then the stream's size in one or two shorts below it, then the strings below those.
        /// </summary>
        DwgBitReader? StringStream(byte[] b, long start, long end)
        {
            var r = Reader(b, start, end);
            if (end - 1 < start) return null;
            r.Position = end - 1;
            if (!r.B()) return null;
            var p = end - 1 - 16;
            if (p < start) throw new InvalidDataException("The DWG file is damaged (a string stream lies outside its object).");
            r.Position = p;
            long size = (ushort)r.RS();
            if ((size & 0x8000) != 0)
            {
                p -= 16;
                if (p < start) throw new InvalidDataException("The DWG file is damaged (a string stream lies outside its object).");
                r.Position = p;
                var hi = (ushort)r.RS();
                size = (size & 0x7FFF) | ((long)hi << 15);
            }
            var s0 = p - size;
            if (s0 < start) throw new InvalidDataException("The DWG file is damaged (a string stream lies outside its object).");
            return Reader(b, s0, p);
        }

        // ------------------------------------------------------------ classes (§10.2, §5.8)

        void Classes(byte[] s)
        {
            if (s.Length < 20) return;
            var r = Reader(s, 16 * 8, (long)s.Length * 8);
            var size = (uint)r.RL();
            var endData = Math.Min((long)s.Length * 8, 20 * 8 + (long)size * 8);
            if ((_r2010 && _c.Maintenance > 3) || _r2018) r.RL();
            var d = r;
            var str = r;
            if (_r2007)
            {
                var at = r.Position;
                var bits = (uint)r.RL();
                var end = at + bits;
                if (end > (long)s.Length * 8 || end < r.Position) throw new InvalidDataException("The DWG file is damaged (its classes' size is impossible).");
                str = StringStream(s, r.Position, end) ?? r;
                endData = str == r ? end : str.Position;
                d = Reader(s, r.Position, endData);
            }
            // §10.2 gives BS, RC, RC, B before the classes; R2007+ files carry BL, B (§5.8 differs again).
            if (_r2007) { d.BL(); d.B(); }
            else { d.BS(); d.RC(); d.RC(); d.B(); }
            while (d.Position < endData - 8)
            {
                try
                {
                    var number = (ushort)d.BS();
                    d.BS();
                    var app = str.TV(); var cpp = str.TV(); var dxf = str.TV();
                    d.B();
                    var item = (ushort)d.BS();
                    // Instance count, DWG version, maintenance version, two unknowns: all bit longs (§10.2 says BS for the versions).
                    d.BL(); d.BL(); d.BL(); d.BL(); d.BL();
                    _ = app; _ = cpp;
                    if (number >= 500) _classes[number] = (dxf, item == 0x1F2);
                }
                catch (InvalidDataException) { break; }
            }
        }

        // ------------------------------------------------------------ object map (§23)

        void ObjectMap(byte[] s)
        {
            var p = 0;
            while (p + 2 <= s.Length)
            {
                var size = (s[p] << 8) | s[p + 1]; // big-endian
                if (size <= 2) break;
                if (p + size > s.Length) throw new InvalidDataException("The DWG file is damaged (its object map is cut short).");
                var r = Reader(s, (p + 2) * 8L, (p + size) * 8L);
                ulong handle = 0;
                long loc = 0;
                while (r.Remaining >= 16)
                {
                    handle += (ulong)r.MC(false);
                    loc += r.MC(true);
                    if (loc >= 0 && loc <= int.MaxValue) _map[handle] = (int)loc;
                }
                p += size + 2; // the section, then its CRC
                if (_map.Count > 50_000_000) break;
            }
            if (_map.Count == 0) throw new InvalidDataException("The DWG file is damaged (its object map is empty).");
        }

        // ------------------------------------------------------------ objects (§20)

        int PeekType(ulong h)
        {
            try
            {
                if (!_map.TryGetValue(h, out var off) || off >= _objects.Length) return -1;
                var r = Reader(_objects, off * 8L, (long)_objects.Length * 8);
                r.MS();
                if (_r2010) r.MC(false);
                return r.ObjectType(_r2010);
            }
            catch (InvalidDataException) { return -1; }
        }

        string TypeName(ulong h)
        {
            var t = PeekType(h);
            if (t < 0) return "(unreadable)";
            if (t >= 500) return _classes.TryGetValue(t, out var c) ? c.Name : "(class " + t + ")";
            return FixedNames.TryGetValue(t, out var n) ? n : "(type " + t + ")";
        }

        /// <summary>An object's streams: data, strings (R2007+) and handles, past its type, handle and extended data.</summary>
        Obj Open(ulong h)
        {
            if (!_map.TryGetValue(h, out var off) || off >= _objects.Length) throw new InvalidDataException("The DWG file is damaged (an object is missing).");
            var r = Reader(_objects, off * 8L, (long)_objects.Length * 8);
            var size = r.MS();
            // R2010+: the handle stream's size in bits; the object's size counts from after it (§20.1 does not say which).
            long handleBits = 0;
            if (_r2010) handleBits = r.MC(false);
            var start = r.Position;
            var end = start + size * 8;
            if (size <= 0 || end + 16 > (long)_objects.Length * 8) throw new InvalidDataException("The DWG file is damaged (an object lies past its section).");
            var d = Reader(_objects, r.Position, end);
            var type = d.ObjectType(_r2010);
            long handlesAt;
            if (_r2010) handlesAt = end - handleBits;
            else handlesAt = start + (uint)d.RL();
            if (handlesAt < d.Position || handlesAt > end) throw new InvalidDataException("The DWG file is damaged (an object's handles lie outside it).");
            d = Reader(_objects, d.Position, handlesAt);
            // The object's CRC (§2.14.1): from its size to the byte before the CRC.
            var crcAt = (int)(end / 8);
            var crc = (ushort)(_objects[crcAt] | (_objects[crcAt + 1] << 8));
            if (DwgContainer.Crc16(_objects, off, crcAt - off, 0xC0C1) != crc) _result!.ObjectCrcMismatches++;
            var str = _r2007 ? StringStream(_objects, d.Position, handlesAt) ?? d : d;
            var o = new Obj { Type = type, D = d, S = str, H = Reader(_objects, handlesAt, end) };
            o.Handle = d.HandleRaw().Value;
            // Extended data: application handle, then its bytes, until a size of 0 (§28).
            for (var n = (ushort)d.BS(); n != 0; n = (ushort)d.BS())
            {
                d.HandleRaw();
                d.SkipBytes(n);
            }
            return o;
        }

        /// <summary>The common data of a non-entity object; its owner, reactors and dictionary in the handle stream.</summary>
        void ObjectCommon(Obj o)
        {
            var reactors = o.D.BL();
            var noXDic = o.D.B();
            if (_r2013) o.D.B();
            if (reactors < 0 || reactors > 100_000) throw new InvalidDataException("The DWG file is damaged (an impossible reactor count).");
            o.H.Handle(o.Handle); // owner
            for (var i = 0; i < reactors; i++) o.H.Handle(o.Handle);
            if (!noXDic) o.H.Handle(o.Handle);
        }

        /// <summary>A table entry's name and flags; its handle stream past the external reference block.</summary>
        (string Name, int Flags) TableEntry(Obj o)
        {
            ObjectCommon(o);
            var name = o.S.TV();
            // R2007+ keeps only the xref index, its 0x100 bit the "dependent" flag; §20.4.54 lists the R2004 bits for all versions.
            if (_r2007)
            {
                var x = o.D.BS();
                o.H.Handle(o.Handle); // external reference block
                return (name, (x & 0x100) != 0 ? 16 : 0);
            }
            var flag64 = o.D.B();
            o.D.BS(); // xrefindex + 1
            var xdep = o.D.B();
            o.H.Handle(o.Handle); // external reference block
            return (name, (flag64 ? 64 : 0) | (xdep ? 16 : 0));
        }

        void Layer(ulong h)
        {
            var o = Open(h);
            var (name, _) = TableEntry(o);
            var values = (ushort)o.D.BS();
            var (aci, rgb, _) = CMC(o);
            o.H.Handle(o.Handle); // plot style
            if (_r2007) o.H.Handle(o.Handle); // material
            var lt = o.H.Handle(o.Handle);
            var wi = (values & 0x3E0) >> 5;
            var weight = wi < LineWeights.Length ? LineWeights[wi] : -1;
            // values: 1 frozen, 2 off, 4 frozen in new viewports, 8 locked.
            var flags = ((values & 1) != 0 ? 1 : 0) | ((values & 8) != 0 ? 4 : 0);
            _layers[h] = new LayerRec(name.Length == 0 ? "0" : name, flags, aci, rgb, (values & 2) != 0 || aci < 0, weight, lt);
        }

        /// <summary>A CMC colour (R2004+): index, RGB with its kind in the top byte (0xC2 true colour), and optional names.</summary>
        (int Aci, int? Rgb, int Raw) CMC(Obj o)
        {
            var index = o.D.BS();
            var rgb = o.D.BL();
            var f = o.D.RC();
            if ((f & 1) != 0) o.S.TV();
            if ((f & 2) != 0) o.S.TV();
            var kind = (rgb >> 24) & 0xFF;
            if (kind == 0xC2) return (index, rgb & 0xFFFFFF, rgb);
            if (kind == 0xC3) return ((sbyte)(rgb & 0xFF) == 0 ? index : rgb & 0xFF, null, rgb);
            return (index, null, rgb);
        }

        void LineType(ulong h)
        {
            var o = Open(h);
            var (name, _) = TableEntry(o);
            o.S.TV(); // description
            o.D.BD(); // pattern length
            o.D.RC(); // alignment
            var n = o.D.RC();
            var dashes = new double[n];
            for (var i = 0; i < n; i++)
            {
                dashes[i] = o.D.BD();
                o.D.BS(); o.D.RD(); o.D.RD(); o.D.BD(); o.D.BD(); o.D.BS();
            }
            _ltypeNames[h] = name;
            if (name.Length > 0) _ltypes[name] = dashes;
        }

        void Block(ulong h)
        {
            var o = Open(h);
            var (name, _) = TableEntry(o);
            o.D.B(); o.D.B(); // anonymous, has attributes
            var xref = o.D.B();
            var overlaid = o.D.B();
            o.D.B(); // loaded
            // An external reference owns nothing here: its count is not stored (§20.4.52 does not say so).
            var owned = xref || overlaid ? 0 : o.D.BL();
            // Each owned entity is a handle of at least one byte in the handle stream.
            if (owned < 0 || owned * 8L > o.H.Remaining) throw new InvalidDataException("The DWG file is damaged (an impossible block size).");
            var basePt = o.D.Point3();
            // The handle stream: the BLOCK entity, then the entities owned, then ENDBLK (R2004+).
            o.H.Handle(o.Handle); // BLOCK entity
            var list = new List<ulong>(owned);
            for (var i = 0; i < owned; i++) list.Add(o.H.Handle(o.Handle));
            _blocks[h] = new BlockRec(h, name, new Vec2(basePt.X, basePt.Y), list);
        }

        /// <summary>An entity's common data (§20.4.1) and its common handles (§20.4.2): colour, line type, layer.</summary>
        void EntityCommon(Obj o)
        {
            var d = o.D;
            if (d.B())
            {
                var n = _r2010 ? d.BLL() : (uint)d.RL();
                d.SkipBytes(n);
            }
            o.EntMode = d.BB();
            o.NumReactors = d.BL();
            if (o.NumReactors < 0 || o.NumReactors > 100_000) throw new InvalidDataException("The DWG file is damaged (an impossible reactor count).");
            o.XDicMissing = d.B();
            if (_r2013) d.B();
            // ENC colour (§2.11): flags in the top byte, the index below.
            var cn = (ushort)d.BS();
            o.ColorFlags = cn >> 8;
            o.Aci = cn & 0x1FF;
            // A colour-book colour (0x40, with 0x80) stores no RGB here, only a DBCOLOR handle; its index is kept as the nearest colour.
            if ((o.ColorFlags & 0xC0) == 0x80)
            {
                var rgb = d.BL();
                if (((rgb >> 24) & 0xFF) == 0xC2) o.TrueColor = rgb & 0xFFFFFF;
                else if (((rgb >> 24) & 0xFF) == 0xC3) o.Aci = rgb & 0xFF;
                else if (((rgb >> 24) & 0xFF) == 0xC1) o.Aci = 0;
                else if (((rgb >> 24) & 0xFF) == 0xC0) o.Aci = 256;
            }
            if ((o.ColorFlags & 0x20) != 0) d.BL(); // transparency
            d.BD(); // line type scale
            o.LtFlags = d.BB();
            o.PlotFlags = d.BB();
            if (_r2007) { o.MaterialFlags = d.BB(); d.RC(); }
            if (_r2010) o.VisualStyles = (d.Bit() << 2) | (d.Bit() << 1) | d.Bit();
            d.BS(); // invisibility
            d.RC(); // lineweight

            var hs = o.H;
            if (o.EntMode == 0) hs.Handle(o.Handle); // owner
            for (var i = 0; i < o.NumReactors; i++) hs.Handle(o.Handle);
            if (!o.XDicMissing) hs.Handle(o.Handle);
            if ((o.ColorFlags & 0x40) != 0) hs.Handle(o.Handle); // colour book
            o.Layer = hs.Handle(o.Handle);
            if (o.LtFlags == 3) o.LineType = hs.Handle(o.Handle);
            if (_r2007 && o.MaterialFlags == 3) hs.Handle(o.Handle);
            if (o.PlotFlags == 3) hs.Handle(o.Handle);
            for (var i = 0; i < 3; i++) if ((o.VisualStyles & (1 << i)) != 0) hs.Handle(o.Handle);
        }

        T With<T>(Obj o, T e, string layer) where T : DxfEntity => e with
        {
            Layer = layer,
            Aci = o.TrueColor != null ? 256 : o.Aci,
            TrueColor = o.TrueColor,
            LineType = o.LtFlags switch
            {
                1 => "BYBLOCK",
                2 => "Continuous",
                3 => _ltypeNames.TryGetValue(o.LineType, out var n) ? n : null,
                _ => null,
            },
        };

        const double Deg = 180 / Math.PI;

        (DxfEntity? Entity, string Layer) Entity(ulong h)
        {
            var o = Open(h);
            EntityCommon(o);
            var layer = _layers.TryGetValue(o.Layer, out var l) ? l.Name : "0";
            var d = o.D;
            DxfEntity? e = null;
            switch (o.Type)
            {
                case 0x13: // LINE
                {
                    var zZero = d.B();
                    var x1 = d.RD(); var x2 = d.DD(x1);
                    var y1 = d.RD(); var y2 = d.DD(y1);
                    double? z1 = null, z2 = null;
                    if (!zZero) { z1 = d.RD(); z2 = d.DD(z1.Value); }
                    d.BT();
                    var ex = d.BE();
                    Vec2 a = new(x1, y1), b = new(x2, y2);
                    if (ex.Z < -0.5) (a, b) = (a with { X = -a.X }, b with { X = -b.X });
                    e = With(o, new DxfLine(a, b) { ZA = z1, ZB = z2 }, layer);
                    break;
                }
                case 0x12: // CIRCLE
                case 0x11: // ARC
                {
                    var c3 = d.Point3();
                    var rad = d.BD();
                    d.BT();
                    var ex = d.BE();
                    var c = new Vec2(c3.X, c3.Y);
                    if (o.Type == 0x12)
                    {
                        if (ex.Z < -0.5) c = c with { X = -c.X };
                        e = rad > 0 ? With(o, new DxfCircle(c, rad), layer) : null;
                    }
                    else
                    {
                        var (s, en) = (d.BD() * Deg, d.BD() * Deg);
                        if (ex.Z < -0.5) { c = c with { X = -c.X }; (s, en) = (180 - en, 180 - s); }
                        e = rad > 0 ? With(o, new DxfArc(c, rad, s, en), layer) : null;
                    }
                    break;
                }
                case 0x4D: // LWPOLYLINE
                    e = LwPolyline(o, layer);
                    break;
                case 0x1B: // POINT
                {
                    var p = d.Point3();
                    e = With(o, new DxfPoint(p), layer);
                    break;
                }
                case 0x1C: // 3DFACE: counted as DXF does (a 3D face is not drawn)
                    e = With(o, new DxfOther("3DFACE"), layer);
                    break;
                case 0x01: // TEXT
                    e = Text(o, layer);
                    break;
                case 0x2C: // MTEXT
                    e = MText(o, layer);
                    break;
                case 0x07: // INSERT
                case 0x08: // MINSERT
                    e = Insert(o, layer);
                    break;
                default:
                    if (o.Type >= 500 && _classes.TryGetValue(o.Type, out var cls) && cls.Name == "LWPOLYLINE") e = LwPolyline(o, layer);
                    break;
            }
            return (e, layer);
        }

        DxfEntity? LwPolyline(Obj o, string layer)
        {
            var d = o.D;
            var flag = (ushort)d.BS();
            if ((flag & 4) != 0) d.BD();
            double? elevation = (flag & 8) != 0 ? d.BD() : null;
            if ((flag & 2) != 0) d.BD();
            var normal = (flag & 1) != 0 ? d.Point3() : new Vec3(0, 0, 1);
            var n = d.BL();
            var nb = (flag & 16) != 0 ? d.BL() : 0;
            var nid = _r2010 && (flag & 1024) != 0 ? d.BL() : 0;
            var nw = (flag & 32) != 0 ? d.BL() : 0;
            // Each vertex takes at least two bits: a count the stream cannot hold is damage.
            if (n < 0 || nb < 0 || nid < 0 || nw < 0 || (long)n * 2 + (long)nb * 2 > d.Remaining) throw new InvalidDataException("The DWG file is damaged (an impossible vertex count).");
            var pts = new List<Vec2>(n);
            if (n > 0)
            {
                var p = d.Raw2();
                pts.Add(p);
                for (var i = 1; i < n; i++)
                {
                    var x = d.DD(p.X);
                    var y = d.DD(p.Y);
                    p = new Vec2(x, y);
                    pts.Add(p);
                }
            }
            var bulges = new double[nb];
            for (var i = 0; i < nb; i++) bulges[i] = d.BD();
            var verts = new List<(Vec2, double)>(n);
            for (var i = 0; i < n; i++) verts.Add((pts[i], i < nb ? bulges[i] : 0));
            if (normal.Z < -0.5) verts = verts.Select(v => (v.Item1 with { X = -v.Item1.X }, -v.Item2)).ToList();
            var closed = (flag & 512) != 0;
            return verts.Count >= 2 ? With(o, new DxfPolyline(verts, closed) { Elevation = elevation }, layer) : null;
        }

        DxfEntity? Text(Obj o, string layer)
        {
            var d = o.D;
            var f = d.RC();
            double? z = (f & 1) == 0 ? d.RD() : null;
            var at = d.Raw2();
            Vec2? align = (f & 2) == 0 ? new Vec2(d.DD(at.X), d.DD(at.Y)) : null;
            var ex = d.BE();
            d.BT();
            if ((f & 4) == 0) d.RD(); // oblique
            var rot = (f & 8) == 0 ? d.RD() * Deg : 0;
            var height = d.RD();
            if ((f & 0x10) == 0) d.RD(); // width factor
            var value = o.S.TV();
            if ((f & 0x20) == 0) d.BS(); // generation
            var ha = (f & 0x40) == 0 ? d.BS() : 0;
            var va = (f & 0x80) == 0 ? d.BS() : 0;
            value = DxfReader.Plain(value);
            if (value.Length == 0 || height <= 0) return null;
            if ((ha is 1 or 2 or 4 || va != 0) && align is { } al) at = al;
            if (ha == 4) (ha, va) = (1, 2);
            if (ha is 3 or 5) ha = 0;
            if (ex.Z < -0.5) { at = at with { X = -at.X }; rot = 180 - rot; }
            return With(o, new DxfText(at, height, rot, value, Math.Clamp((int)ha, 0, 2), Math.Clamp((int)va, 0, 3)) { Z = z }, layer);
        }

        /// <summary>An MTEXT's first line as a <see cref="DxfText"/> record carrying the whole text; <see cref="Expand"/> splits it.</summary>
        DxfEntity? MText(Obj o, string layer)
        {
            var d = o.D;
            var at3 = d.Point3();
            var ex = d.Point3();
            var xdir = d.Point3();
            d.BD(); // rectangle width
            if (_r2007) d.BD(); // rectangle height
            var h = d.BD();
            var attach = d.BS();
            d.BS(); // drawing direction
            d.BD(); d.BD(); // extents
            var body = o.S.TV();
            var spacing = 1.0;
            try
            {
                d.BS();
                spacing = d.BD();
            }
            catch (InvalidDataException) { }
            if (h <= 0) return null;
            var rot = Math.Atan2(xdir.Y, xdir.X) * Deg;
            return With(o, new DwgMText(new Vec2(at3.X, at3.Y), h, rot, body, attach, spacing, ex.Z < -0.5), layer);
        }

        DxfEntity Insert(Obj o, string layer)
        {
            var d = o.D;
            var at = d.Point3();
            double sx, sy;
            switch (d.BB())
            {
                case 3: sx = sy = 1; break;
                case 1: sx = 1; sy = d.DD(1); d.DD(1); break;
                case 2: sx = sy = d.RD(); break;
                default: sx = d.RD(); sy = d.DD(sx); d.DD(sx); break;
            }
            var rot = d.BD() * Deg;
            var ex = d.Point3();
            var hasAttribs = d.B();
            var owned = hasAttribs ? d.BL() : 0;
            int cols = 1, rows = 1; double cs = 0, rs = 0;
            if (o.Type == 0x08)
            {
                cols = d.BS(); rows = d.BS(); cs = d.BD(); rs = d.BD();
            }
            var block = o.H.Handle(o.Handle);
            _ = owned;
            var name = _blocks.TryGetValue(block, out var b) ? b.Name : "";
            var p = new Vec2(at.X, at.Y);
            if (ex.Z < -0.5) { p = p with { X = -p.X }; rot = -rot; sx = -sx; }
            return With(o, new DxfInsert(name, p, sx == 0 ? 1 : sx, sy == 0 ? 1 : sy, rot, Math.Max(1, cols), Math.Max(1, rows), cs, rs, []) { Z = at.Z }, layer);
        }
    }

    /// <summary>An MTEXT as read, before it is split into lines like the DXF reader's.</summary>
    sealed record DwgMText(Vec2 At, double Height, double RotationDeg, string Body, int Attach, double Spacing, bool Mirrored) : DxfEntity;
}
