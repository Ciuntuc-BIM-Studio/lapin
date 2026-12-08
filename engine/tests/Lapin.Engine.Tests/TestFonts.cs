using System.Buffers.Binary;
using System.Text;

namespace Lapin.Engine.Tests;

/// <summary>
/// Minimal font files made by the tests (decision 1860): a family's face with the printable ASCII letters mapped (format 12
/// cmap) to glyphs of known advances, its licence's fsType, TrueType outlines (glyf: a square for .notdef, the others empty) or
/// PostScript ones (a stand-in CFF table: Lapin embeds such a face whole and never reads it), and a collection of faces.
/// Made from the OpenType specification's table layouts; no font is copied.
/// </summary>
public static class TestFonts
{
    /// <summary>A glyph's advance in 1/1000 em: each letter its own, so a text's width says which font measured it.</summary>
    public static int Advance(char c) => c == ' ' ? 250 : 400 + (c * 37 % 400);

    const int First = 0x20, Last = 0x7E;
    const int Glyphs = Last - First + 2;

    /// <summary>A face as a font file of its own (.ttf, or .otf when <paramref name="cff"/>).</summary>
    public static byte[] Face(string family, string style = "Regular", int weight = 400, bool italic = false, int fsType = 0, bool cff = false) =>
        Sfnt(Tables(family, style, weight, italic, fsType, cff), cff ? 0x4F54544Fu : 0x00010000u);

    /// <summary>Faces as one collection (.ttc): each its own tables, the header listing where each face's directory starts.</summary>
    public static byte[] Collection(params byte[][] faces)
    {
        var header = 12 + 4 * faces.Length;
        var o = new List<byte>();
        var head = new byte[header];
        Encoding.ASCII.GetBytes("ttcf", head.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(4), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(8), (uint)faces.Length);
        var at = header;
        var shifted = new List<byte[]>();
        for (var i = 0; i < faces.Length; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12 + 4 * i), (uint)at);
            var f = (byte[])faces[i].Clone();
            // Its tables' offsets from the collection's start.
            for (int k = 0, n = BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(4)); k < n; k++)
            {
                var rec = 12 + 16 * k + 8;
                BinaryPrimitives.WriteUInt32BigEndian(f.AsSpan(rec), BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(rec)) + (uint)at);
            }
            shifted.Add(f);
            at += f.Length;
        }
        o.AddRange(head);
        foreach (var f in shifted) o.AddRange(f);
        return [.. o];
    }

    static List<(string Tag, byte[] Data)> Tables(string family, string style, int weight, bool italic, int fsType, bool cff)
    {
        var t = new List<(string, byte[])>();
        var head = new byte[54];
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(0), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(4), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12), 0x5F0F3CF5);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(18), 1000);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(36), 0);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(38), -200);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(40), 800);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(42), 800);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(44), (ushort)((weight >= 700 ? 1 : 0) | (italic ? 2 : 0)));
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), 1);   // long loca
        t.Add(("head", head));

        var hhea = new byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(hhea.AsSpan(0), 0x00010000);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(4), 800);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(6), -200);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(10), 800);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), Glyphs);
        t.Add(("hhea", hhea));

        var maxp = new byte[cff ? 6 : 32];
        BinaryPrimitives.WriteUInt32BigEndian(maxp.AsSpan(0), cff ? 0x00005000u : 0x00010000u);
        BinaryPrimitives.WriteUInt16BigEndian(maxp.AsSpan(4), Glyphs);
        t.Add(("maxp", maxp));

        var hmtx = new byte[4 * Glyphs];
        BinaryPrimitives.WriteUInt16BigEndian(hmtx.AsSpan(0), 500);
        for (var c = First; c <= Last; c++) BinaryPrimitives.WriteUInt16BigEndian(hmtx.AsSpan(4 * (c - First + 1)), (ushort)Advance((char)c));
        t.Add(("hmtx", hmtx));

        // cmap: one format 12 subtable (Windows, full Unicode), one group: space to tilde on glyphs 1 on.
        var cmap = new byte[4 + 8 + 16 + 12];
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(4), 3);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(6), 10);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(8), 12);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(12), 12);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(16), 16 + 12);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(24), 1);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(28), First);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(32), Last);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(36), 1);
        t.Add(("cmap", cmap));

        t.Add(("name", Names((1, family), (2, style), (4, $"{family} {style}"), (6, (family + "-" + style).Replace(" ", "")))));

        var os2 = new byte[96];
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(0), 4);
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(4), (ushort)weight);
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(6), 5);
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(8), (ushort)fsType);
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(62), (ushort)((italic ? 0x0001 : 0) | (weight >= 700 ? 0x0020 : 0) | (!italic && weight < 700 ? 0x0040 : 0)));
        BinaryPrimitives.WriteInt16BigEndian(os2.AsSpan(68), 800);
        BinaryPrimitives.WriteInt16BigEndian(os2.AsSpan(70), -200);
        BinaryPrimitives.WriteInt16BigEndian(os2.AsSpan(86), 500);
        BinaryPrimitives.WriteInt16BigEndian(os2.AsSpan(88), 700);
        t.Add(("OS/2", os2));

        var post = new byte[32];
        BinaryPrimitives.WriteUInt32BigEndian(post.AsSpan(0), 0x00030000);
        BinaryPrimitives.WriteInt32BigEndian(post.AsSpan(4), italic ? -12 << 16 : 0);
        t.Add(("post", post));

        if (cff)
        {
            // A stand-in for the PostScript outlines: the header of a CFF table and its family's name, never parsed by Lapin.
            t.Add(("CFF ", [1, 0, 4, 1, .. Encoding.ASCII.GetBytes(family)]));
        }
        else
        {
            // .notdef a square (one contour, four on-curve points), every letter an empty glyph.
            var g = new List<byte>();
            void S(int v) { g.Add((byte)(v >> 8)); g.Add((byte)v); }
            S(1); S(0); S(0); S(500); S(700);
            S(3); S(0);
            g.AddRange(new byte[] { 1, 1, 1, 1 });
            S(0); S(500); S(0); S(-500);
            S(0); S(0); S(700); S(0);
            while (g.Count % 4 != 0) g.Add(0);
            t.Add(("glyf", [.. g]));
            var loca = new byte[4 * (Glyphs + 1)];
            for (var i = 1; i <= Glyphs; i++) BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(4 * i), (uint)g.Count);
            t.Add(("loca", loca));
        }
        return t;
    }

    static byte[] Names(params (int Id, string Value)[] names)
    {
        var strings = names.Select(n => Encoding.BigEndianUnicode.GetBytes(n.Value)).ToList();
        var o = new byte[6 + 12 * names.Length + strings.Sum(s => s.Length)];
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(2), (ushort)names.Length);
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(4), (ushort)(6 + 12 * names.Length));
        var off = 0;
        for (var i = 0; i < names.Length; i++)
        {
            var rec = 6 + 12 * i;
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec), 3);
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec + 2), 1);
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec + 4), 0x409);
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec + 6), (ushort)names[i].Id);
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec + 8), (ushort)strings[i].Length);
            BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(rec + 10), (ushort)off);
            strings[i].CopyTo(o, 6 + 12 * names.Length + off);
            off += strings[i].Length;
        }
        return o;
    }

    static byte[] Sfnt(List<(string Tag, byte[] Data)> tables, uint version)
    {
        tables = [.. tables.OrderBy(t => t.Tag, StringComparer.Ordinal)];
        var n = tables.Count;
        var header = 12 + 16 * n;
        var o = new byte[header + tables.Sum(t => (t.Data.Length + 3) & ~3)];
        BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(0), version);
        BinaryPrimitives.WriteUInt16BigEndian(o.AsSpan(4), (ushort)n);
        var at = header;
        for (var i = 0; i < n; i++)
        {
            var rec = 12 + 16 * i;
            Encoding.ASCII.GetBytes(tables[i].Tag, o.AsSpan(rec, 4));
            tables[i].Data.CopyTo(o, at);
            BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(rec + 8), (uint)at);
            BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(rec + 12), (uint)tables[i].Data.Length);
            at += (tables[i].Data.Length + 3) & ~3;
        }
        return o;
    }
}
