using System.Buffers.Binary;
using System.Text;

namespace Lapin.Drawing.Fonts;

/// <summary>
/// A face of an installed font file as the font list names it (decision 1601): its file and its place in a collection (.ttc),
/// its family and style, its weight, whether it is italic, its licence's embedding flags (OS/2 fsType) and whether its outlines
/// are TrueType's (glyf) or PostScript's (CFF). Read from the file's name, OS/2 and head tables only.
/// </summary>
public sealed record FontFace(string Path, int Index, string Family, string Style, string FullName, int Weight, bool Italic, int FsType, bool Cff)
{
    /// <summary>
    /// Whether the font's licence lets a document carry it (OpenType's fsType): not when it is "restricted license embedding"
    /// (bits 0–3 are 2) or "bitmap embedding only" (0x0200). Installable, preview and print, and editable all may.
    /// </summary>
    public bool Embeddable => (FsType & 0x000F) != 0x0002 && (FsType & 0x0200) == 0;

    /// <summary>Whether the licence lets a document carry only the letters it uses (else the whole font: fsType 0x0100).</summary>
    public bool Subsettable => (FsType & 0x0100) == 0;

    /// <summary>
    /// Whether the licence lets an editable document carry the font (decision 1860): installable (fsType 0) or editable (bit 8),
    /// and not bitmap only. A project is such a document: a font only for preview and print (4) stays on this computer.
    /// </summary>
    public bool Keepable => (FsType & 0x0200) == 0 && ((FsType & 0x000F) == 0 || (FsType & 0x0008) != 0);

    /// <summary>The file's bytes when the face is not read from a file on disk (a font kept in the project, decision 1860).</summary>
    public byte[]? Bytes { get; init; }

    /// <summary>Where the face comes from: "installed" (the computer's folders), "library" (the user's own fonts folder) or "project".</summary>
    public string Source { get; init; } = "installed";
}

/// <summary>
/// An OpenType or TrueType font face read for drawings (decision 1601): its letters' glyphs (the Unicode cmap, formats 4 and
/// 12) and advances (hmtx), its metrics, and the face as a standalone font a PDF embeds: its TrueType outlines cut down to the
/// glyphs a document uses (glyph ids kept, the others emptied, composite glyphs' parts kept; its cmap and names kept, so it is still a font any program reads), or a PostScript-outline (CFF)
/// face whole. One face of a collection (.ttc) comes out as a font of its own. Public formats, no library.
/// </summary>
public sealed class OpenTypeFont
{
    readonly byte[] _f;
    readonly Dictionary<string, (int Off, int Len)> _tables;
    readonly Dictionary<int, int> _cmap;
    readonly ushort[] _advance;

    public FontFace Face { get; }
    public int UnitsPerEm { get; }
    public int GlyphCount { get; }
    public bool Cff => _tables.ContainsKey("CFF ") || _tables.ContainsKey("CFF2");
    /// <summary>Its metrics in 1/1000 em, as a PDF's font descriptor gives them.</summary>
    public int Ascent { get; }
    public int Descent { get; }
    public int CapHeight { get; }
    public int[] BBox { get; } = new int[4];
    public double ItalicAngle { get; }

    OpenTypeFont(byte[] file, FontFace face)
    {
        _f = file;
        Face = face;
        _tables = Tables(file, face.Index);
        var head = Table("head");
        UnitsPerEm = U16(head + 18) is var upm && upm > 0 ? upm : 1000;
        for (var i = 0; i < 4; i++) BBox[i] = Em(I16(head + 36 + 2 * i));
        GlyphCount = U16(Table("maxp") + 4);
        var hhea = Table("hhea");
        Ascent = Em(I16(hhea + 4));
        Descent = Em(I16(hhea + 6));
        var metrics = Math.Max(1, U16(hhea + 34));
        _advance = new ushort[GlyphCount];
        var hmtx = Table("hmtx");
        for (var g = 0; g < GlyphCount; g++) _advance[g] = (ushort)U16(hmtx + 4 * Math.Min(g, metrics - 1));
        CapHeight = _tables.TryGetValue("OS/2", out var os2) && os2.Len >= 90 && U16(os2.Off) >= 2 && I16(os2.Off + 88) > 0 ? Em(I16(os2.Off + 88)) : (int)Math.Round(Ascent * 0.72);
        ItalicAngle = _tables.TryGetValue("post", out var post) && post.Len >= 8 ? I32(post.Off + 4) / 65536.0 : 0;
        _cmap = Cmap();
    }

    /// <summary>The face read from its file; null when the file cannot be read as a font.</summary>
    public static OpenTypeFont? Load(FontFace face)
    {
        try { return new OpenTypeFont(face.Bytes ?? File.ReadAllBytes(face.Path), face); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException or KeyNotFoundException or InvalidDataException) { return null; }
    }

    /// <summary>A font read from its bytes (a face of a collection by its index), its names from its name table.</summary>
    public static OpenTypeFont? Read(byte[] file, string path = "", int index = 0)
    {
        try
        {
            var face = ReadFaces(file, path).ElementAtOrDefault(index);
            return face == null ? null : new OpenTypeFont(file, face);
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or KeyNotFoundException or InvalidDataException) { return null; }
    }

    int Em(int v) => (int)Math.Round(v * 1000.0 / UnitsPerEm);

    int Table(string tag) => _tables.TryGetValue(tag, out var t) ? t.Off : throw new KeyNotFoundException($"The font has no {tag} table.");

    /// <summary>A letter's glyph id; 0 (.notdef) when the font has none.</summary>
    public int Glyph(int codepoint) => _cmap.TryGetValue(codepoint, out var g) && g < GlyphCount ? g : 0;

    /// <summary>Whether the font draws a letter.</summary>
    public bool Has(char ch) => Glyph(ch) > 0;

    /// <summary>A glyph's advance in 1/1000 em, rounded as a PDF's widths are.</summary>
    public int Advance(int glyph) => glyph >= 0 && glyph < _advance.Length ? (int)Math.Round(_advance[glyph] * 1000.0 / UnitsPerEm) : 0;

    // ------------------------------------------------------------ the face embedded

    /// <summary>
    /// The face as a standalone font for a PDF to embed. A TrueType face whose licence allows a subset keeps only the glyphs
    /// given (and the parts of the composite ones among them, and .notdef) with every glyph id as it was, so a PDF names the
    /// glyphs by their ids; its tables are the ones a PDF's TrueType font needs. Otherwise (a CFF face, a licence that says
    /// whole) every table of the face, as one font even when it came out of a collection.
    /// </summary>
    public byte[] Embedded(IEnumerable<int> glyphs)
    {
        if (Cff || !Face.Subsettable || !_tables.ContainsKey("glyf") || !_tables.ContainsKey("loca"))
            return Sfnt(_tables.Keys.Order(StringComparer.Ordinal).Select(t => (t, Slice(t))).ToList(), Cff ? 0x4F54544Fu : 0x00010000u);
        var keep = new HashSet<int> { 0 };
        var todo = new Stack<int>(glyphs.Where(g => g > 0 && g < GlyphCount));
        var longLoca = I16(Table("head") + 50) == 1;
        var loca = Table("loca");
        var glyf = Table("glyf");
        int Start(int g) => longLoca ? (int)U32(loca + 4 * g) : U16(loca + 2 * g) * 2;
        while (todo.Count > 0)
        {
            var g = todo.Pop();
            if (!keep.Add(g)) continue;
            int at = glyf + Start(g), end = glyf + Start(g + 1);
            if (end - at < 10 || I16(at) >= 0) continue;
            // A composite glyph: its parts are glyphs too.
            var p = at + 10;
            while (true)
            {
                int flags = U16(p), part = U16(p + 2);
                if (part < GlyphCount && !keep.Contains(part)) todo.Push(part);
                p += 4 + ((flags & 0x0001) != 0 ? 4 : 2);
                p += (flags & 0x0008) != 0 ? 2 : (flags & 0x0040) != 0 ? 4 : (flags & 0x0080) != 0 ? 8 : 0;
                if ((flags & 0x0020) == 0) break;
            }
        }
        var newGlyf = new MemoryStream();
        var newLoca = new byte[4 * (GlyphCount + 1)];
        for (var g = 0; g < GlyphCount; g++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(newLoca.AsSpan(4 * g), (uint)newGlyf.Length);
            if (!keep.Contains(g)) continue;
            int at = glyf + Start(g), len = Start(g + 1) - Start(g);
            if (len <= 0) continue;
            newGlyf.Write(_f, at, len);
            while (newGlyf.Length % 4 != 0) newGlyf.WriteByte(0);
        }
        BinaryPrimitives.WriteUInt32BigEndian(newLoca.AsSpan(4 * GlyphCount), (uint)newGlyf.Length);
        var headCopy = Slice("head");
        BinaryPrimitives.WriteUInt32BigEndian(headCopy.AsSpan(8), 0);   // checkSumAdjustment: left 0, readers do not check it
        BinaryPrimitives.WriteInt16BigEndian(headCopy.AsSpan(50), 1);   // long loca
        var list = new List<(string, byte[])>();
        foreach (var tag in new[] { "OS/2", "cmap", "cvt ", "fpgm", "glyf", "head", "hhea", "hmtx", "loca", "maxp", "name", "prep" })
        {
            if (!_tables.ContainsKey(tag)) continue;
            list.Add((tag, tag switch { "glyf" => newGlyf.ToArray(), "loca" => newLoca, "head" => headCopy, _ => Slice(tag) }));
        }
        return Sfnt(list, 0x00010000);
    }

    byte[] Slice(string tag) => _f.AsSpan(_tables[tag].Off, _tables[tag].Len).ToArray();

    /// <summary>A font file of these tables (sorted by tag), each padded to four bytes, with its table directory and checksums.</summary>
    static byte[] Sfnt(List<(string Tag, byte[] Data)> tables, uint version)
    {
        tables = [.. tables.OrderBy(t => t.Tag, StringComparer.Ordinal)];
        var n = tables.Count;
        var pow = 1;
        var log = 0;
        while (pow * 2 <= n) { pow *= 2; log++; }
        var header = 12 + 16 * n;
        var size = header + tables.Sum(t => (t.Data.Length + 3) & ~3);
        var o = new byte[size];
        BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(0), version);
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(4), (ushort)n);
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(6), (ushort)(pow * 16));
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(8), (ushort)log);
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(10), (ushort)(n * 16 - pow * 16));
        var at = header;
        for (var i = 0; i < n; i++)
        {
            var (tag, data) = tables[i];
            var rec = 12 + 16 * i;
            Encoding.ASCII.GetBytes(tag, o.AsSpan(rec, 4));
            data.CopyTo(o, at);
            uint sum = 0;
            for (var k = 0; k < (data.Length + 3) / 4; k++) sum += BinaryPrimitives.ReadUInt32BigEndian(o.AsSpan(at + 4 * k));
            BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(rec + 4), sum);
            BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(rec + 8), (uint)at);
            BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(rec + 12), (uint)data.Length);
            at += (data.Length + 3) & ~3;
        }
        return o;
    }

    // ------------------------------------------------------------ reading

    int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(_f.AsSpan(at));
    int I16(int at) => BinaryPrimitives.ReadInt16BigEndian(_f.AsSpan(at));
    uint U32(int at) => BinaryPrimitives.ReadUInt32BigEndian(_f.AsSpan(at));
    int I32(int at) => BinaryPrimitives.ReadInt32BigEndian(_f.AsSpan(at));

    /// <summary>Where a face's table directory starts: a collection lists its faces' offsets.</summary>
    static int FaceOffset(ReadOnlySpan<byte> f, int index) =>
        f.Length >= 12 && f[..4].SequenceEqual("ttcf"u8)
            ? (int)BinaryPrimitives.ReadUInt32BigEndian(f[(12 + 4 * index)..])
            : index == 0 ? 0 : throw new ArgumentException("A single font has one face.");

    /// <summary>How many faces a file holds (a collection lists them).</summary>
    static int FaceCount(ReadOnlySpan<byte> f) => f.Length >= 12 && f[..4].SequenceEqual("ttcf"u8) ? (int)BinaryPrimitives.ReadUInt32BigEndian(f[8..]) : 1;

    /// <summary>A face's tables by tag (offset, length); <paramref name="strict"/>: each must lie inside the bytes given.</summary>
    static Dictionary<string, (int Off, int Len)> Tables(byte[] f, int index, bool strict = true)
    {
        var at = FaceOffset(f, index);
        var o = new Dictionary<string, (int Off, int Len)>();
        for (int i = 0, n = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(at + 4)); i < n; i++)
        {
            var rec = at + 12 + 16 * i;
            int off = (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(rec + 8)), len = (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(rec + 12));
            if (strict && (off < 0 || len < 0 || (long)off + len > f.Length)) throw new InvalidDataException("A table lies outside the font file.");
            o[Encoding.ASCII.GetString(f, rec, 4)] = (off, len);
        }
        return o;
    }

    /// <summary>The Unicode cmap: format 12 (full repertoire) when there is one, else format 4 (the basic plane).</summary>
    Dictionary<int, int> Cmap()
    {
        var o = new Dictionary<int, int>();
        var cmap = Table("cmap");
        int best = -1, bestRank = -1;
        for (int i = 0, n = U16(cmap + 2); i < n; i++)
        {
            var rec = cmap + 4 + 8 * i;
            int platform = U16(rec), encoding = U16(rec + 2), sub = cmap + (int)U32(rec + 4), format = U16(sub);
            var rank = (platform, encoding, format) switch
            {
                (3, 10, 12) or (0, 4, 12) or (0, 6, 12) => 3,
                (3, 1, 4) or (0, 3, 4) => 2,
                (0, _, 4) => 1,
                _ => -1,
            };
            if (rank > bestRank) { best = sub; bestRank = rank; }
        }
        if (best < 0) return o;
        if (U16(best) == 12)
        {
            for (long g = 0, n = U32(best + 12); g < n; g++)
            {
                var grp = best + 16 + 12 * (int)g;
                uint start = U32(grp), end = U32(grp + 4), gid = U32(grp + 8);
                for (var c = start; c <= end && c <= 0x10FFFF; c++) o.TryAdd((int)c, (int)(gid + (c - start)));
            }
            return o;
        }
        var segs = U16(best + 6) / 2;
        int ends = best + 14, starts = ends + 2 * segs + 2, deltas = starts + 2 * segs, ranges = deltas + 2 * segs;
        for (var s = 0; s < segs; s++)
        {
            int end = U16(ends + 2 * s), start = U16(starts + 2 * s), delta = I16(deltas + 2 * s), range = U16(ranges + 2 * s);
            if (start == 0xFFFF) continue;
            for (var c = start; c <= end; c++)
            {
                int gid;
                if (range == 0) gid = (c + delta) & 0xFFFF;
                else
                {
                    gid = U16(ranges + 2 * s + range + 2 * (c - start));
                    if (gid != 0) gid = (gid + delta) & 0xFFFF;
                }
                o.TryAdd(c, gid);
            }
        }
        return o;
    }

    // ------------------------------------------------------------ the font list

    /// <summary>
    /// The faces a font file holds, by their names (the typographic family and style where the font gives them, else the
    /// legacy ones; Windows' English names first), weight, italic, fsType and outlines. Read from the bytes given, which may
    /// be the whole file or only its first part as long as it holds the tables named (<see cref="ReadFile"/> reads them so).
    /// </summary>
    public static List<FontFace> ReadFaces(byte[] f, string path)
    {
        var o = new List<FontFace>();
        for (var i = 0; i < FaceCount(f); i++)
        {
            var t = Tables(f, i, strict: false);
            if (!t.TryGetValue("name", out var name) || !t.ContainsKey("cmap") || !t.ContainsKey("hmtx")) continue;
            var names = Names(f, name.Off);
            var family = names.GetValueOrDefault(16) ?? names.GetValueOrDefault(1);
            if (string.IsNullOrWhiteSpace(family)) continue;
            var style = names.GetValueOrDefault(17) ?? names.GetValueOrDefault(2) ?? "Regular";
            int weight = 400, fsType = 0;
            var italic = false;
            if (t.TryGetValue("OS/2", out var os2) && os2.Len >= 64)
            {
                weight = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(os2.Off + 4));
                fsType = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(os2.Off + 8));
                var sel = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(os2.Off + 62));
                italic = (sel & 0x0201) != 0;   // italic or oblique
                if ((sel & 0x0020) != 0 && weight < 600) weight = 700;
            }
            else if (t.TryGetValue("head", out var head))
            {
                var mac = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(head.Off + 44));
                if ((mac & 1) != 0) weight = 700;
                italic = (mac & 2) != 0;
            }
            o.Add(new FontFace(path, i, family.Trim(), style.Trim(), (names.GetValueOrDefault(4) ?? $"{family} {style}").Trim(), weight, italic, fsType,
                t.ContainsKey("CFF ") || t.ContainsKey("CFF2")));
        }
        return o;
    }

    /// <summary>A name table's names by id: Windows' Unicode English ones first, then any Windows Unicode one, then Mac Roman.</summary>
    static Dictionary<int, string> Names(byte[] f, int at)
    {
        var o = new Dictionary<int, (int Rank, string Value)>();
        int n = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(at + 2)), strings = at + BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(at + 4));
        for (var i = 0; i < n; i++)
        {
            var rec = at + 6 + 12 * i;
            int platform = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec)), encoding = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec + 2)),
                language = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec + 4)), id = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec + 6)),
                len = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec + 8)), off = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(rec + 10));
            if (id is not (1 or 2 or 4 or 16 or 17) || strings + off + len > f.Length) continue;
            var (rank, value) = (platform, encoding) switch
            {
                (3, 1) or (3, 10) or (0, _) => (language == 0x409 || platform == 0 ? 3 : 2, Encoding.BigEndianUnicode.GetString(f, strings + off, len)),
                (1, 0) => (1, Encoding.Latin1.GetString(f, strings + off, len)),
                _ => (0, ""),
            };
            if (rank > 0 && value.Length > 0 && (!o.TryGetValue(id, out var had) || had.Rank < rank)) o[id] = (rank, value);
        }
        return o.ToDictionary(kv => kv.Key, kv => kv.Value.Value);
    }

    /// <summary>
    /// The faces of a font file on disk, reading only its table directories and the name, OS/2 and head tables (a collection
    /// of large faces is not read whole); none when the file is not a font.
    /// </summary>
    public static List<FontFace> ReadFile(string path)
    {
        try
        {
            using var s = File.OpenRead(path);
            var len = s.Length;
            if (len < 12) return [];
            var head = Bytes(s, 0, 12);
            var faces = head.AsSpan(0, 4).SequenceEqual("ttcf"u8) ? (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(8)), 64) : 1;
            // A sparse copy of the file: what the faces' names need, at its place, the rest zeros.
            var dirs = new List<(int Off, int Len)>();
            if (faces > 1 || head.AsSpan(0, 4).SequenceEqual("ttcf"u8))
            {
                var list = Bytes(s, 12, 4 * faces);
                for (var i = 0; i < faces; i++) dirs.Add(((int)BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(4 * i)), 0));
            }
            else dirs.Add((0, 0));
            var want = new List<(long Off, int Len)> { (0, 12 + 4 * faces) };
            foreach (var (off, _) in dirs)
            {
                var top = Bytes(s, off, 12);
                var n = BinaryPrimitives.ReadUInt16BigEndian(top.AsSpan(4));
                if (n > 200) return [];
                var dir = Bytes(s, off, 12 + 16 * n);
                want.Add((off, dir.Length));
                for (var i = 0; i < n; i++)
                {
                    var rec = 12 + 16 * i;
                    var tag = Encoding.ASCII.GetString(dir, rec, 4);
                    long toff = BinaryPrimitives.ReadUInt32BigEndian(dir.AsSpan(rec + 8)), tlen = BinaryPrimitives.ReadUInt32BigEndian(dir.AsSpan(rec + 12));
                    if (tag is "name" or "OS/2" or "head" && toff + tlen <= len && tlen < 1 << 20) want.Add((toff, (int)tlen));
                }
            }
            var top2 = want.Max(w => w.Off + w.Len);
            if (top2 > 64L << 20) return [];
            var sparse = new byte[top2];
            foreach (var (off, n) in want) { s.Position = off; s.ReadExactly(sparse, (int)off, n); }
            // The tables named but not read (cmap, hmtx) only need to be listed: ReadFaces does not read them.
            return ReadFaces(sparse, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or IndexOutOfRangeException or EndOfStreamException) { return []; }
    }

    static byte[] Bytes(Stream s, long at, int n)
    {
        var b = new byte[n];
        s.Position = at;
        s.ReadExactly(b);
        return b;
    }
}
