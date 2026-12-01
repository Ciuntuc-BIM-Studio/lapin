using System.Diagnostics;
using System.Text;
using Lapin.Drawing.Import;
using Lapin.Drawing.Import.Dwg;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The DWG reader (spike, docs/plan-dwg.md): the bit codes with the worked examples of the Open Design
/// Specification's chapter 2, the container's checks, the decompressor, small drawings with known contents
/// (Fixtures/dwg, written for these tests), refusals, and damaged files that must be refused, never crash or hang.
/// With LAPIN_DWG_SAMPLES pointing at a folder of sample_AC10nn.dwg files beside their sample_AC10nn_ascii.dxf
/// (ACadSharp's samples/, local only), each DWG must read as the same drawing as its DXF.
/// </summary>
public class DwgReaderTests
{
    static byte[] Bits(string bits)
    {
        var o = new byte[(bits.Length + 7) / 8];
        for (var i = 0; i < bits.Length; i++) if (bits[i] == '1') o[i / 8] |= (byte)(0x80 >> (i % 8));
        return o;
    }

    static DwgBitReader R(byte[] b) => new(b, 0, b.Length * 8L);

    [Fact]
    public void Bit_shorts_and_longs_read_as_the_specification_parses_them()
    {
        var s = R(Bits("0000000001000000011011010000111110"));
        Assert.Equal([257, 0, 256, 15, 0], new[] { s.BS(), s.BS(), s.BS(), s.BS(), s.BS() }.Select(v => (int)v));
        var l = R(Bits("000000000100000001000000000000000010010000111110"));
        Assert.Equal([257, 0, 15, 0], new[] { l.BL(), l.BL(), l.BL(), l.BL() });
    }

    [Fact]
    public void Modular_chars_and_shorts_read_as_the_specification_parses_them()
    {
        Assert.Equal(4610, R([0x82, 0x24]).MC(false));
        Assert.Equal(112823273, R([0xE9, 0x97, 0xE6, 0x35]).MC(false));
        Assert.Equal(-1413, R([0x85, 0x4B]).MC(true));
        Assert.Equal(4650033, R([0x31, 0xF4, 0x8D, 0x00]).MS());
    }

    [Fact]
    public void Handles_and_defaulted_doubles()
    {
        // 5.2.05.E7: a hard pointer to the layer of handle 5E7.
        Assert.Equal((5, 0x5E7UL), R([0x52, 0x05, 0xE7]).HandleRaw());
        // Offsets from the holder's handle: +1, -1, +n, -n.
        Assert.Equal(0x101UL, R([0x60]).Handle(0x100));
        Assert.Equal(0xFFUL, R([0x80]).Handle(0x100));
        Assert.Equal(0x105UL, R([0xA1, 0x05]).Handle(0x100));
        Assert.Equal(0xFBUL, R([0xC1, 0x05]).Handle(0x100));
        // DD: 00 keeps the default; 11 a full double follows.
        Assert.Equal(2.5, R(Bits("00")).DD(2.5));
        var full = new byte[9];
        BitConverter.GetBytes(7.25).CopyTo(full, 0);
        var bits = "11" + string.Concat(full.Take(8).Select(b => Convert.ToString(b, 2).PadLeft(8, '0')));
        Assert.Equal(7.25, R(Bits(bits)).DD(2.5));
        // BD: 01 is 1.0, 10 is 0.0.
        var d = R(Bits("0110"));
        Assert.Equal(1.0, d.BD());
        Assert.Equal(0.0, d.BD());
    }

    [Fact]
    public void A_read_past_the_end_is_refused_not_an_index_error()
    {
        var r = R([0x00]);
        Assert.Throws<InvalidDataException>(() => r.RL());
        Assert.Throws<InvalidDataException>(() => R([0xFF, 0xFF, 0xFF]).MC(false));
        Assert.Throws<InvalidDataException>(() => R([0x29]).HandleRaw()); // claims 9 bytes
    }

    [Fact]
    public void The_mask_sequence_and_the_crcs_are_the_specifications()
    {
        Assert.Equal(new byte[] { 0x29, 0x23, 0xBE, 0x84, 0xE1, 0x6C, 0xD6, 0xAE, 0x52, 0x90, 0x49, 0xF1, 0xF1, 0xBB, 0xE9, 0xEB }, DwgContainer.Magic(16));
        var check = "123456789"u8.ToArray();
        Assert.Equal(0xCBF43926u, DwgContainer.Crc32(check, 0, check.Length, 0));
        Assert.Equal((ushort)0xBB3D, DwgContainer.Crc16(check, 0, check.Length, 0));
    }

    [Fact]
    public void Decompression_copies_literals_and_back_references()
    {
        // A literal run of 4 ("abcd"), a 3-byte copy from 1 back (the byte before the current one), one literal, the end.
        byte[] a = [0x01, (byte)'a', (byte)'b', (byte)'c', (byte)'d', 0x41, 0x00, (byte)'x', 0x11];
        var o = new byte[16];
        var n = DwgContainer.Decompress(a, 0, a.Length, o);
        Assert.Equal("abcddddx", System.Text.Encoding.ASCII.GetString(o, 0, n));
        // The same copy from 4 back.
        byte[] b = [0x01, (byte)'a', (byte)'b', (byte)'c', (byte)'d', 0x4D, 0x00, (byte)'x', 0x11];
        n = DwgContainer.Decompress(b, 0, b.Length, o);
        Assert.Equal("abcdabcx", System.Text.Encoding.ASCII.GetString(o, 0, n));
        // A reference before the start, or a run past the page, is refused.
        byte[] c = [0x01, (byte)'a', (byte)'b', (byte)'c', (byte)'d', 0x4D, 0x05, (byte)'x', 0x11];
        Assert.Throws<InvalidDataException>(() => DwgContainer.Decompress(c, 0, c.Length, o));
        Assert.Throws<InvalidDataException>(() => DwgContainer.Decompress(a, 0, a.Length, new byte[5]));
    }

    static string Fixture(string version) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "dwg", $"synthetic_{version}.dwg");
    public static TheoryData<string> Versions => new() { "AC1018", "AC1024", "AC1027", "AC1032" };

    /// <summary>The fixtures hold, in every version, a drawing made for these tests: its contents are known exactly.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void A_drawing_of_known_contents_reads_exactly(string version)
    {
        var r = DwgReader.Load(File.ReadAllBytes(Fixture(version)));
        var d = r.Document;
        Assert.Equal(version, r.Version);
        Assert.Equal(4, d.Units); // millimetres
        Assert.Equal(0, r.Failed);
        Assert.Equal(0, r.ObjectCrcMismatches);
        Assert.Equal(0, r.PageChecksumMismatches);
        Assert.Equal("#ff0000", d.Layers["WALLS"].Color);
        Assert.True(d.Layers["0"].Visible);

        var lines = d.Entities.OfType<DxfLine>().ToList();
        Assert.Equal(100, lines.Count);
        Assert.All(lines, l => Assert.Equal("WALLS", l.Layer));
        Assert.Contains(lines, l => l.A == new Vec2(42, 0) && l.B == new Vec2(42, 10));
        var circles = d.Entities.OfType<DxfCircle>().OrderBy(c => c.R).ToList();
        Assert.Equal(20, circles.Count);
        Assert.Equal(new Vec2(95, 20), circles[^1].C);
        Assert.Equal(20, circles[^1].R);
        var arcs = d.Entities.OfType<DxfArc>().ToList();
        Assert.Equal(10, arcs.Count);
        Assert.All(arcs, a => { Assert.Equal(0, a.StartDeg, 9); Assert.Equal(90, a.EndDeg, 9); Assert.Equal(2, a.R); });
        var pl = Assert.Single(d.Entities.OfType<DxfPolyline>());
        Assert.True(pl.Closed);
        Assert.Equal("WALLS", pl.Layer);
        Assert.Equal([new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10)], pl.Vertices.Select(v => v.P));
        Assert.Equal(0.5, pl.Vertices[1].Bulge);
        var texts = d.Entities.OfType<DxfText>().Select(t => t.Value).ToList();
        Assert.Equal(["First", "Hello DWG", "Second"], texts.Order(StringComparer.Ordinal));
        Assert.Equal(2.5, d.Entities.OfType<DxfText>().Single(t => t.Value == "Hello DWG").Height);
        Assert.Equal(new Vec3(7, 8, 9), Assert.Single(d.Entities.OfType<DxfPoint>()).P);
        var inserts = d.Entities.OfType<DxfInsert>().OrderBy(i => i.At.X).ToList();
        Assert.Equal(5, inserts.Count);
        Assert.All(inserts, i => { Assert.Equal("DOOR", i.Block); Assert.Equal(2, i.Sx); Assert.Equal(2, i.Sy); });
        Assert.Equal(0.6 * 180 / Math.PI, inserts[2].RotationDeg, 9);
        var door = d.Blocks["DOOR"];
        Assert.Equal(2, door.Entities.Count);
        Assert.Single(door.Entities.OfType<DxfLine>());
        Assert.Single(door.Entities.OfType<DxfArc>());

        Assert.Equal(100, r.ModelTypes["LINE"]);
        Assert.Equal(101, r.ModelLayers["WALLS"]);
    }

    [Fact]
    public void Versions_and_files_it_cannot_read_are_refused_with_a_reason()
    {
        static string Why(byte[] b) => Assert.Throws<InvalidDataException>(() => DwgReader.Load(b)).Message;
        static byte[] Head(string v) { var b = new byte[0x200]; System.Text.Encoding.ASCII.GetBytes(v).CopyTo(b, 0); return b; }
        Assert.Contains("not a DWG", Why("0\nSECTION\n"u8.ToArray()));
        Assert.Contains("2007", Why(Head("AC1021")));
        Assert.Contains("R13–2000", Why(Head("AC1015")));
        Assert.Contains("damaged", Why(Head("AC1032")));
        Assert.Contains("truncated", Why(Head("AC1032")[..0x40]));
    }

    /// <summary>Truncated and mutated copies of a real file: each is read or refused with a sentence, never an exception of another kind, and quickly.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void Damaged_files_are_refused_never_crash_or_hang(string version)
    {
        var good = File.ReadAllBytes(Fixture(version));
        var sw = Stopwatch.StartNew();
        void Try(byte[] b)
        {
            try { DwgReader.Load(b); }
            catch (InvalidDataException) { }
        }
        for (var n = 0; n < good.Length; n += 61) Try(good[..n]);
        var rnd = new Random(1234);
        for (var k = 0; k < 400; k++)
        {
            var b = (byte[])good.Clone();
            var hits = 1 + rnd.Next(8);
            for (var j = 0; j < hits; j++)
            {
                // Mostly past the masked file header (whose CRC refuses any change), where the pages and objects are.
                var at = rnd.Next(10) == 0 ? rnd.Next(b.Length) : 0x100 + rnd.Next(b.Length - 0x100);
                b[at] = (byte)rnd.Next(256);
            }
            Try(b);
        }
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(60), $"took {sw.Elapsed}");
    }

    /// <summary>
    /// The DWG and the DXF that AutoCAD saved of the same drawing (LAPIN_DWG_SAMPLES: ACadSharp's samples folder, local
    /// only) read as the same drawing: units, layers, and the entities this reader brings in, one for one.
    /// </summary>
    [Fact]
    public void Each_sample_reads_as_its_dxf()
    {
        var dir = Environment.GetEnvironmentVariable("LAPIN_DWG_SAMPLES");
        if (dir == null || !Directory.Exists(dir)) return;
        var compared = 0;
        foreach (var v in new[] { "AC1018", "AC1024", "AC1027", "AC1032" })
        {
            var dwgPath = Path.Combine(dir, $"sample_{v}.dwg");
            var dxfPath = Path.Combine(dir, $"sample_{v}_ascii.dxf");
            if (!File.Exists(dwgPath) || !File.Exists(dxfPath)) continue;
            var dwg = DwgReader.Read(File.ReadAllBytes(dwgPath));
            // A DXF writes a line feed inside a text as "^J" (caret notation), which DxfReader keeps as is; the DWG holds
            // the line feed itself, which ends an MTEXT line. Read both as line breaks.
            // An AutoCAD 2018 DXF also repeats an MTEXT's fields in an embedded object (101 "Embedded Object"), whose 11/21 is
            // the insertion point; DxfReader takes it for the text's direction and turns the text by a degree or two. Left out here.
            var dxf = DxfReader.Read(WithoutEmbeddedObjects(DxfReader.Decode(File.ReadAllBytes(dxfPath)).Replace("^J", "\\P")));
            Assert.Equal(dxf.Units, dwg.Units);
            foreach (var (name, l) in dxf.Layers)
            {
                Assert.True(dwg.Layers.TryGetValue(name, out var m), $"{v}: layer {name}");
                Assert.Equal(l with { }, m with { });
            }
            Assert.Equal(dxf.Layers.Count, dwg.Layers.Count);
            Same($"{v} model space", Keys(dxf.Entities), Keys(dwg.Entities));
            // Named blocks by name; anonymous ones (*U, *D, *T, numbered by the DXF's own counter) by what they hold.
            List<string> Anonymous(DxfDocument d) => d.Blocks.Values.Where(b => Anon(b.Name)).Select(b => string.Join("|", Keys(b.Entities))).Order(StringComparer.Ordinal).ToList();
            foreach (var (name, b) in dxf.Blocks)
            {
                if (Anon(name) || name.StartsWith("*Paper_Space", StringComparison.OrdinalIgnoreCase) || name.Equals("*Model_Space", StringComparison.OrdinalIgnoreCase)) continue;
                Assert.True(dwg.Blocks.TryGetValue(name, out var m), $"{v}: block {name}");
                Same($"{v} block {name}", Keys(b.Entities), Keys(m.Entities));
            }
            Same($"{v} anonymous blocks", Anonymous(dxf), Anonymous(dwg));
            compared++;
        }
        Assert.True(compared > 0, "LAPIN_DWG_SAMPLES holds no sample_AC10nn.dwg with its _ascii.dxf");
    }

    static string WithoutEmbeddedObjects(string dxf)
    {
        var lines = dxf.Split('\n');
        var o = new StringBuilder();
        var skip = false;
        for (var i = 0; i + 1 < lines.Length; i += 2)
        {
            var code = lines[i].Trim();
            if (code == "101" && lines[i + 1].Trim() == "Embedded Object") skip = true;
            else if (code == "0") skip = false;
            if (!skip) o.Append(lines[i]).Append('\n').Append(lines[i + 1]).Append('\n');
        }
        return o.ToString();
    }

    /// <summary>Equal lists, or a failure naming what the DXF has that the DWG lacks and the reverse.</summary>
    static void Same(string what, List<string> dxf, List<string> dwg)
    {
        if (dxf.SequenceEqual(dwg)) return;
        var missing = dxf.Except(dwg).Take(6);
        var extra = dwg.Except(dxf).Take(6);
        Assert.Fail($"{what}: {dxf.Count} in the DXF, {dwg.Count} in the DWG\n only in the DXF:\n  {string.Join("\n  ", missing)}\n only in the DWG:\n  {string.Join("\n  ", extra)}");
    }

    static bool Anon(string name) => System.Text.RegularExpressions.Regex.IsMatch(name, @"^\*[A-Za-z]\d+$");
    static string Block(string name) => Anon(name) ? name[..2] : name;

    /// <summary>The records this reader brings in, each as a line of text rounded to a micrometre, sorted: equal lists are equal drawings.</summary>
    static List<string> Keys(IEnumerable<DxfEntity> es)
    {
        static string F(double v) => Math.Round(v, 6).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        static string P(Vec2 p) => $"{F(p.X)},{F(p.Y)}";
        string? Key(DxfEntity e) => e switch
        {
            DxfLine l => $"LINE {e.Layer} {P(l.A)} {P(l.B)}",
            DxfCircle c => $"CIRCLE {e.Layer} {P(c.C)} {F(c.R)}",
            DxfArc a => $"ARC {e.Layer} {P(a.C)} {F(a.R)} {F(a.StartDeg)} {F(a.EndDeg)}",
            DxfPolyline p when p.Zs == null => $"PLINE {e.Layer} {p.Closed} {string.Join(" ", p.Vertices.Select(x => P(x.P) + "/" + F(x.Bulge)))}",
            DxfText t => $"TEXT {e.Layer} {P(t.At)} {F(t.Height)} {F(t.RotationDeg)} {t.HAlign}{t.VAlign} {t.Value}",
            DxfInsert i => $"INSERT {e.Layer} {Block(i.Block)} {P(i.At)} {F(i.Sx)} {F(i.Sy)} {F(i.RotationDeg)} {i.Cols}x{i.Rows}",
            DxfPoint pt => $"POINT {e.Layer} {F(pt.P.X)},{F(pt.P.Y)},{F(pt.P.Z)}",
            _ => null,
        };
        return es.Select(Key).OfType<string>().Order(StringComparer.Ordinal).ToList();
    }
}
