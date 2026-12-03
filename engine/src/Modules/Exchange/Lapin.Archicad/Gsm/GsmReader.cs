using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Archicad.Gsm;

/// <summary>A library part file Lapin cannot read: not a library part, damaged, protected, or of a layout not yet seen.</summary>
public sealed class GsmException(string message) : Exception(message);

/// <summary>A GDL parameter's flags as Archicad's parameter list shows them (LP_XMLConverter's ParFlg_… and Fix).</summary>
[Flags]
public enum GdlFlags
{
    None = 0,
    /// <summary>Fixed: Archicad's own (A, B, ZZYZX and the AC_ ones), neither renamed nor deleted.</summary>
    Fix = 1,
    Child = 2,
    BoldName = 4,
    Unique = 8,
    Hidden = 16,
}

/// <summary>
/// A GDL parameter of a library part: its name, its type as GDL names it (Length, Angle, RealNum, Integer, Boolean, String, Material,
/// LineType, FillPattern, PenColor, BuildingMaterial, Profile, ColorRGB, Intensity, LightSwitch, Title, Separator, Dictionary), its
/// description, its flags and its default: a number (lengths in metres, angles in degrees), a yes or no, a text, or for an array its
/// values row by row (<see cref="Rows"/> × <see cref="Columns"/>, Columns 0 for a one-dimensional array). Titles, separators and
/// dictionaries have none.
/// </summary>
public sealed record GdlParameter(string Name, string Type, string Description, GdlFlags Flags, JsonNode? Value, int Rows = 0, int Columns = 0)
{
    public bool IsArray => Rows > 0;
    public bool Hidden => Flags.HasFlag(GdlFlags.Hidden);
}

/// <summary>A macro a library part calls, by name and main GUID.</summary>
public sealed record GdlMacro(string Name, Guid Guid);

/// <summary>
/// A library part (<c>.gsm</c>) as Lapin reads it (docs/gsm-format.md, stage AC4 of docs/plan-bim-bridge.md, decision 1061): its name (the
/// file's), main and revision GUIDs, the library part format's version, whether it is placeable, its ancestry (the subtype GUIDs, the most
/// general first), the macros it calls, its parameters, its scripts as text by kind (<c>master</c>, <c>parameter</c>, <c>2d</c>, <c>3d</c>,
/// <c>ui</c>, <c>properties</c>, <c>forwardMigration</c>, <c>backwardMigration</c>), its comment, keywords, copyright, and the preview
/// picture. The tags of every section in it (<see cref="Sections"/>) say what else it holds (binary 2D and 3D, dark-mode pictures).
/// </summary>
public sealed record GdlPart(
    string Name, Guid MainGuid, Guid RevisionGuid, int Version, string Signature, bool Placeable, bool Archivable,
    IReadOnlyList<Guid> Ancestry, IReadOnlyList<GdlMacro> Macros, IReadOnlyList<GdlParameter> Parameters,
    IReadOnlyDictionary<string, string> Scripts, string? Comment, string? Keywords, string? Author, string? License, string? LicenseVersion,
    string? PreviewMime, byte[]? Preview, IReadOnlyList<string> Sections)
{
    public GdlParameter? Parameter(string name) => Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public string? Script(string kind) => Scripts.TryGetValue(kind, out var s) ? s : null;
}

/// <summary>
/// The reader of Archicad's library part files, written from observation of files only (docs/gsm-format.md: Archicad 29's own library and
/// parts carved from saved archives, checked against Graphisoft's LP_XMLConverter as a development oracle; no SDK, no other reader's
/// code). Little-endian throughout ("WW"); a part saved for Macintosh PowerPC ("MM", big-endian) is refused with that said.
/// </summary>
public static class GsmReader
{
    /// <summary>The scripts by their section tag (tags read as their four letters reversed, as Archicad writes them little-endian).</summary>
    static readonly Dictionary<string, string> ScriptTags = new(StringComparer.Ordinal)
    {
        ["1DSC"] = "master", ["2DSC"] = "2d", ["3DSC"] = "3d", ["VLSC"] = "parameter", ["UISC"] = "ui", ["PRSC"] = "properties",
        ["FMSC"] = "forwardMigration", ["BMSC"] = "backwardMigration",
    };

    /// <summary>A parameter's type by its code (the low byte of its record's first word).</summary>
    static readonly Dictionary<int, string> Types = new()
    {
        [0] = "Integer", [2] = "Length", [3] = "Angle", [4] = "RealNum", [5] = "LightSwitch", [6] = "ColorRGB", [7] = "Intensity",
        [8] = "LineType", [9] = "Material", [10] = "FillPattern", [11] = "PenColor", [12] = "String", [13] = "Boolean",
        [14] = "Separator", [15] = "Title", [16] = "BuildingMaterial", [17] = "Profile", [18] = "Dictionary",
    };

    /// <summary>The types whose values are real numbers (8 bytes); the others' are whole numbers (4).</summary>
    static readonly HashSet<string> Reals = ["Length", "Angle", "RealNum", "ColorRGB"];

    public static GdlPart Read(string path) => Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));

    /// <summary>A library part from its bytes; <paramref name="name"/> its name (a library part is named by its file).</summary>
    public static GdlPart Read(byte[] b, string name)
    {
        if (b.Length < 0x40) throw new GsmException("This is not an Archicad library part (too short).");
        if (b[0] == 'M' && b[1] == 'M') throw new GsmException("This library part was saved for Macintosh PowerPC (big-endian), which Lapin does not read: open and save it in a recent Archicad.");
        if (b[0] != 'W' || b[1] != 'W' || Tag(b, 0x30) != "HEAD") throw new GsmException("This is not an Archicad library part (.gsm).");
        var version = U16(b, 2);
        var signature = Tag(b, 0x28);
        var dirOffset = (int)U32(b, 0x34);
        var dirLength = (int)U32(b, 0x38);
        if (dirOffset < 0x40 || dirLength % 16 != 0 || dirOffset + dirLength > b.Length) throw new GsmException("The library part's list of sections is damaged.");
        var mainGuid = Guid(b, 0x48);
        var revGuid = Guid(b, 0x58);
        var flags = U32(b, 0x68);

        var sections = new List<(string Tag, int Offset, int Length, int Sub)>();
        for (var i = 0; i < dirLength / 16; i++)
        {
            var at = dirOffset + i * 16;
            var tag = Tag(b, at);
            var off = (int)U32(b, at + 4);
            var len = (int)U32(b, at + 8);
            var sub = (int)U32(b, at + 12);
            if (off < 0 || len < 16 || off + len > b.Length || Tag(b, off) != tag) throw new GsmException($"The library part's section {tag} is damaged.");
            sections.Add((tag, off, len, sub));
        }
        ReadOnlySpan<byte> Data(string tag, int sub = -1)
        {
            foreach (var s in sections)
                if (s.Tag == tag && (sub < 0 || s.Sub == sub)) return b.AsSpan(s.Offset + 16, s.Length - 16);
            return default;
        }
        bool Has(string tag) => sections.Any(s => s.Tag == tag);

        var scripts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (tag, kind) in ScriptTags)
            if (Has(tag)) scripts[kind] = Utf8(Data(tag));

        var parameters = Has("PARD") ? Parameters(Data("PARD")) : [];
        var ancestry = Has("ANCS") ? Ancestry(Data("ANCS")) : [];
        var macros = Has("MCRS") ? Macros(Data("MCRS")) : [];
        string? author = null, license = null, licenseVersion = null;
        if (Has("CPYR"))
        {
            var d = Data("CPYR");
            var at = 2;
            author = Str16(d, ref at);
            license = Str16(d, ref at);
            licenseVersion = Str16(d, ref at);
        }
        string? keywords = null;
        if (Has("KWRD")) { var d = Data("KWRD"); var at = 2; keywords = Len16(d, ref at); }
        string? comment = Has("CTXT") ? Utf8(Data("CTXT")) : null;
        string? mime = null;
        byte[]? preview = null;
        if (Has("GIFF"))
        {
            // The preview: its media type, a zero, then the picture's bytes.
            var d = Data("GIFF", 0).Length > 0 ? Data("GIFF", 0) : Data("GIFF");
            var zero = d.IndexOf((byte)0);
            if (zero > 0 && zero < 64)
            {
                mime = Encoding.ASCII.GetString(d[..zero]);
                preview = d[(zero + 1)..].ToArray();
            }
        }
        return new GdlPart(name, mainGuid, revGuid, version, signature, (flags & 1) != 0, (flags & 2) != 0, ancestry, macros, parameters,
            scripts, Blank(comment), Blank(keywords), Blank(author), Blank(license), Blank(licenseVersion), mime, preview, [.. sections.Select(s => s.Tag).Distinct()]);
    }

    static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    /// <summary>
    /// The parameter section (PARD; docs/gsm-format.md): a header Archicad keeps its hole and status bits in, then at 0x31 the block of
    /// parameters, its first word their count, each a record of 72 bytes from 16 bytes in (its type and flags, its fixed flag, an 8-byte
    /// value, its name in 32 bytes, where its own data lies and how long it is); after the block, the dictionaries' defaults and the
    /// descriptions, one UTF-16 text each, in order.
    /// </summary>
    static List<GdlParameter> Parameters(ReadOnlySpan<byte> d)
    {
        const int Block = 0x31;
        if (d.Length < Block + 16) throw new GsmException("The library part's parameters are damaged.");
        var count = (int)U32(d, Block);
        var blockLength = (int)U32(d, 0x2d);
        if (count < 0 || count > 100_000 || Block + 16 + count * 72L > d.Length || blockLength < 16 + count * 72 || Block + blockLength + 12 > d.Length)
            throw new GsmException("The library part's parameters are of a layout Lapin does not read (an older Archicad's, or protected).");
        var pool = Block + blockLength;
        var descriptions = Descriptions(d, pool, count) ?? throw new GsmException("The library part's parameter descriptions are damaged.");
        var list = new List<GdlParameter>(count);
        for (var i = 0; i < count; i++)
        {
            var r = Block + 16 + i * 72;
            var word = U32(d, r);
            var rows = (int)U32(d, r + 4);
            var columns = (int)U32(d, r + 8);
            var fix = U32(d, r + 12) & 1;
            var name = Latin(d.Slice(r + 24, 32));
            var dataOffset = (int)U32(d, r + 56);
            var dataLength = (int)U32(d, r + 60);
            var code = (int)(word & 0xff);
            var type = Types.TryGetValue(code, out var t) ? t : $"Type{code}";
            var flags = (fix != 0 ? GdlFlags.Fix : 0) | ((word & 0x1000000) != 0 ? GdlFlags.Child : 0) | ((word & 0x2000000) != 0 ? GdlFlags.BoldName : 0)
                | ((word & 0x8000000) != 0 ? GdlFlags.Unique : 0) | ((word & 0x80000000) != 0 ? GdlFlags.Hidden : 0);
            JsonNode? value = null;
            if (type is not ("Title" or "Separator" or "Dictionary") && !type.StartsWith("Type", StringComparison.Ordinal))
            {
                var at = Block + dataOffset;
                if (dataOffset < 0 || at + Math.Max(dataLength, 0) > d.Length) throw new GsmException($"The value of {name} is damaged.");
                var n = rows > 0 ? rows * Math.Max(columns, 1) : 0;
                if (type == "String")
                {
                    if (n == 0) value = Z16(d, ref at);
                    else
                    {
                        var arr = new JsonArray();
                        for (var k = 0; k < n; k++) arr.Add((JsonNode?)Z16(d, ref at));
                        value = arr;
                    }
                }
                else if (n == 0) value = Scalar(type, d.Slice(r + 16, 8));
                else
                {
                    var size = Reals.Contains(type) ? 8 : 4;
                    if (at + n * size > d.Length) throw new GsmException($"The values of {name} are damaged.");
                    var arr = new JsonArray();
                    for (var k = 0; k < n; k++) arr.Add(Scalar(type, d.Slice(at + k * size, size)));
                    value = arr;
                }
            }
            list.Add(new GdlParameter(name, type, descriptions[i], flags, value, rows, rows > 0 ? columns : 0));
        }
        return list;
    }

    static JsonNode Scalar(string type, ReadOnlySpan<byte> v)
    {
        if (Reals.Contains(type)) return JsonValue.Create(BinaryPrimitives.ReadDoubleLittleEndian(v));
        var i = BinaryPrimitives.ReadInt32LittleEndian(v);
        return type == "Boolean" ? JsonValue.Create(i != 0) : JsonValue.Create(i);
    }

    /// <summary>
    /// The descriptions: after two words (1, 1) the number of dictionary parameters, then (when any) their defaults serialised, then the
    /// descriptions' length in bytes (padded to 8) and the texts. A part without dictionaries has its descriptions right there; with them,
    /// the first place where <paramref name="count"/> plain texts fill exactly the length said before them is taken (checked on Archicad
    /// 29's library: every part's descriptions as LP_XMLConverter gives them).
    /// </summary>
    static string[]? Descriptions(ReadOnlySpan<byte> d, int pool, int count)
    {
        var dictionaries = U32(d, pool + 4);
        if (dictionaries == 0) return TryDescriptions(d, pool + 8, count);
        for (var at = pool + 8; at + 4 <= d.Length; at++)
            if (TryDescriptions(d, at, count) is { } found) return found;
        return null;
    }

    static string[]? TryDescriptions(ReadOnlySpan<byte> d, int at, int count)
    {
        if (at + 4 > d.Length) return null;
        var length = (long)U32(d, at);
        var start = at + 4;
        if (length > d.Length - start) return null;
        var o = start;
        var texts = new string[count];
        for (var i = 0; i < count; i++)
        {
            var e = o;
            while (e + 1 < d.Length && (d[e] != 0 || d[e + 1] != 0)) e += 2;
            if (e + 1 >= d.Length || e - start > length) return null;
            string s;
            try { s = new System.Text.UnicodeEncoding(false, false, true).GetString(d[o..e]); }
            catch (ArgumentException) { return null; }
            foreach (var c in s) if (c < 32 && c is not ('\t' or '\n' or '\r')) return null;
            texts[i] = s;
            o = e + 2;
        }
        var used = o - start;
        return used <= length && length < used + 8 ? texts : null;
    }

    /// <summary>The ancestry (ANCS): a word, the count, 24 bytes, then per ancestor its main GUID and a revision GUID.</summary>
    static List<Guid> Ancestry(ReadOnlySpan<byte> d)
    {
        if (d.Length < 32) return [];
        var n = (int)U32(d, 4);
        var list = new List<Guid>();
        for (var i = 0; i < n && 32 + i * 32 + 16 <= d.Length; i++) list.Add(Guid(d, 32 + i * 32));
        return list;
    }

    /// <summary>The macros called (MCRS): a version, the count, then per macro its name (a counted UTF-16 text), main and revision GUIDs.</summary>
    static List<GdlMacro> Macros(ReadOnlySpan<byte> d)
    {
        var list = new List<GdlMacro>();
        if (d.Length < 6) return list;
        var n = (int)U32(d, 2);
        var at = 6;
        for (var i = 0; i < n && at < d.Length; i++)
        {
            var name = Str16(d, ref at) ?? "";
            if (at + 32 > d.Length) break;
            list.Add(new GdlMacro(name, Guid(d, at)));
            at += 32;
        }
        return list;
    }

    // ---- primitives ----

    static ushort U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);
    static uint U32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b[at..]);
    static Guid Guid(ReadOnlySpan<byte> b, int at) => new(b.Slice(at, 16));

    /// <summary>A four-letter tag as Archicad means it: written little-endian, so its letters stand reversed in the file.</summary>
    static string Tag(ReadOnlySpan<byte> b, int at) => new([(char)b[at + 3], (char)b[at + 2], (char)b[at + 1], (char)b[at]]);

    static string Utf8(ReadOnlySpan<byte> d) => Encoding.UTF8.GetString(d.Length >= 3 && d[0] == 0xef && d[1] == 0xbb && d[2] == 0xbf ? d[3..] : d).TrimEnd('\0');

    static string Latin(ReadOnlySpan<byte> d)
    {
        var z = d.IndexOf((byte)0);
        return Encoding.Latin1.GetString(z >= 0 ? d[..z] : d);
    }

    /// <summary>A UTF-16 text ended by a zero.</summary>
    static string Z16(ReadOnlySpan<byte> d, ref int at)
    {
        var e = at;
        while (e + 1 < d.Length && (d[e] != 0 || d[e + 1] != 0)) e += 2;
        var s = Encoding.Unicode.GetString(d[at..Math.Min(e, d.Length)]);
        at = e + 2;
        return s;
    }

    /// <summary>A counted UTF-16 text as the copyright and the macros keep it: a word 1, the count of characters, the characters; null when absent.</summary>
    static string? Str16(ReadOnlySpan<byte> d, ref int at)
    {
        if (at + 6 > d.Length) return null;
        var present = U16(d, at);
        var n = (int)U32(d, at + 2);
        at += 6;
        if (present == 0 || n <= 0) return n <= 0 ? "" : null;
        if (at + n * 2 > d.Length) { at = d.Length; return null; }
        var s = Encoding.Unicode.GetString(d.Slice(at, n * 2));
        at += n * 2;
        return s;
    }

    /// <summary>A UTF-16 text preceded by its count of characters (the keywords).</summary>
    static string? Len16(ReadOnlySpan<byte> d, ref int at)
    {
        if (at + 4 > d.Length) return null;
        var n = (int)U32(d, at);
        at += 4;
        if (n <= 0 || at + n * 2 > d.Length) return null;
        var s = Encoding.Unicode.GetString(d.Slice(at, n * 2)).TrimEnd('\0');
        at += n * 2;
        return s;
    }
}
