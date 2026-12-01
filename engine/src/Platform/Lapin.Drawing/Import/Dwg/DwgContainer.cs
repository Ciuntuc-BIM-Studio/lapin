using System.Text;

namespace Lapin.Drawing.Import.Dwg;

/// <summary>
/// The paged container of the R2004 family (AC1018, AC1024, AC1027, AC1032), written after chapter 4 of the
/// Open Design Specification for .dwg files: the XOR-masked file header, the system pages (page map and section
/// map), the masked data page headers, the LZ77 variant and the checksums. It hands out a named section's
/// bytes, decompressed and joined. Every offset and length read from the file is checked before it is used.
/// </summary>
sealed class DwgContainer
{
    /// <summary>The largest section Lapin will build in memory (a drawing's objects run to tens of MB).</summary>
    const long MaxSection = 1L << 30;

    readonly byte[] _file;
    readonly Dictionary<int, long> _pageAddress = [];
    readonly Dictionary<string, SectionInfo> _sections = new(StringComparer.Ordinal);

    public string Version { get; }
    public int Maintenance { get; }
    public int CodePage { get; }
    /// <summary>Pages whose stored checksum did not match their data (read all the same: the CRCs inside the objects still apply).</summary>
    public int ChecksumMismatches { get; private set; }

    sealed record SectionInfo(string Name, long Size, int PageSize, bool Compressed, int Encrypted, List<(int Page, int DataSize, long Start)> Pages);

    public DwgContainer(byte[] file)
    {
        _file = file;
        if (file.Length < 0x100) throw new InvalidDataException("The DWG file is truncated (shorter than its header).");
        Version = Encoding.ASCII.GetString(file, 0, 6);
        Maintenance = file[0x0B];
        CodePage = file[0x13] | (file[0x14] << 8);
        var security = U32(file, 0x18);
        if ((security & 1) != 0) throw new InvalidDataException("This DWG is protected by a password; Lapin cannot read encrypted drawings. Save it again without a password.");

        // The file header data, masked with the generator's sequence (§4.1).
        var head = new byte[0x6C];
        var magic = Magic(0x6C);
        for (var i = 0; i < 0x6C; i++) head[i] = (byte)(file[0x80 + i] ^ magic[i]);
        if (Encoding.ASCII.GetString(head, 0, 11) != "AcFssFcAJMB") throw new InvalidDataException("The DWG file is damaged (its file header does not decode).");
        var crc = U32(head, 0x68);
        head[0x68] = head[0x69] = head[0x6A] = head[0x6B] = 0;
        if (Crc32(head, 0, 0x6C, 0) != crc) throw new InvalidDataException("The DWG file is damaged (its file header's CRC does not match).");

        var pageMapAddress = (long)U64(head, 0x54) + 0x100;
        var sectionMapId = (int)U32(head, 0x5C);

        // The page map: page numbers and sizes, addresses by running sum from 0x100 (§4.4).
        var pageMap = SystemPage(pageMapAddress, 0x41630E3B);
        long address = 0x100;
        for (var p = 0; p + 8 <= pageMap.Length;)
        {
            var number = (int)U32(pageMap, p);
            var size = (int)U32(pageMap, p + 4);
            p += 8;
            if (size < 0) throw new InvalidDataException("The DWG file is damaged (a page of negative size).");
            if (number >= 0) _pageAddress[number] = address;
            else p += 16; // a gap: parent, left, right, 0
            address += size;
        }

        // The section map: each data section's pages (§4.5).
        if (!_pageAddress.TryGetValue(sectionMapId, out var sectionMapAddress)) throw new InvalidDataException("The DWG file is damaged (its section map is missing).");
        var map = SystemPage(sectionMapAddress, 0x4163003B);
        if (map.Length < 20) throw new InvalidDataException("The DWG file is damaged (its section map is empty).");
        var count = (int)U32(map, 0);
        var q = 20;
        for (var s = 0; s < count; s++)
        {
            if (q + 0x60 > map.Length) throw new InvalidDataException("The DWG file is damaged (its section map is cut short).");
            var size = (long)U64(map, q);
            var pageCount = (int)U32(map, q + 8);
            var pageSize = (int)U32(map, q + 12);
            var compressed = U32(map, q + 20) == 2;
            var encrypted = (int)U32(map, q + 28);
            var nameEnd = Array.IndexOf(map, (byte)0, q + 32, 64);
            var name = Encoding.ASCII.GetString(map, q + 32, (nameEnd < 0 ? q + 96 : nameEnd) - q - 32);
            q += 0x60;
            if (pageCount < 0 || (long)q + pageCount * 16L > map.Length) throw new InvalidDataException("The DWG file is damaged (its section map is cut short).");
            var pages = new List<(int, int, long)>(pageCount);
            for (var i = 0; i < pageCount; i++, q += 16) pages.Add(((int)U32(map, q), (int)U32(map, q + 4), (long)U64(map, q + 8)));
            if (name.Length > 0) _sections[name] = new SectionInfo(name, size, pageSize, compressed, encrypted, pages);
        }
    }

    public bool Has(string name) => _sections.ContainsKey(name);

    /// <summary>A data section's bytes, its pages decompressed and laid at their start offsets (pages not stored are zeros).</summary>
    public byte[] Section(string name)
    {
        if (!_sections.TryGetValue(name, out var s)) throw new InvalidDataException($"The DWG file has no {name} section.");
        if (s.Encrypted == 1) throw new InvalidDataException("This DWG's data is encrypted; Lapin cannot read password-protected drawings.");
        // A section is never more than a few dozen times its file (the LZ77 variant packs at most ~255:1, and drawings far less).
        if (s.Size < 0 || s.Size > Math.Min(MaxSection, 64L * _file.Length + (1 << 20)) || s.PageSize <= 0 || s.PageSize > (1 << 24)) throw new InvalidDataException($"The DWG file is damaged (its {name} section has an impossible size).");
        var o = new byte[s.Size];
        var page = new byte[s.PageSize];
        foreach (var (number, dataSize, start) in s.Pages)
        {
            if (!_pageAddress.TryGetValue(number, out var at)) throw new InvalidDataException($"The DWG file is damaged (a page of {name} is missing).");
            if (at < 0 || at + 32 > _file.Length) throw new InvalidDataException("The DWG file is truncated (a page lies past its end).");
            // The page header, masked with its own address (§4.6).
            var mask = 0x4164536Bu ^ (uint)at;
            var h = new byte[32];
            for (var i = 0; i < 32; i += 4)
            {
                var v = U32(_file, (int)at + i) ^ mask;
                h[i] = (byte)v; h[i + 1] = (byte)(v >> 8); h[i + 2] = (byte)(v >> 16); h[i + 3] = (byte)(v >> 24);
            }
            if (U32(h, 0) != 0x4163043B) throw new InvalidDataException("The DWG file is damaged (a data page's header does not decode).");
            var size = (int)U32(h, 8);
            if (size < 0 || at + 32 + size > _file.Length) throw new InvalidDataException("The DWG file is truncated (a page's data lies past its end).");
            var dataChecksum = U32(h, 0x1C);
            if (Checksum(0, _file, (int)at + 32, size) != dataChecksum) ChecksumMismatches++;
            if (start < 0 || start >= s.Size) continue; // a page beyond the section's size holds nothing of it
            int n;
            if (s.Compressed) n = Decompress(_file, (int)at + 32, size, page);
            else { n = Math.Min(size, page.Length); Array.Copy(_file, (int)at + 32, page, 0, n); }
            var take = (int)Math.Min(n, s.Size - start);
            Array.Copy(page, 0, o, start, take);
            Array.Clear(page);
        }
        return o;
    }

    /// <summary>A system page (§4.3): its 20-byte header, then its compressed data.</summary>
    byte[] SystemPage(long at, uint type)
    {
        if (at < 0 || at + 20 > _file.Length) throw new InvalidDataException("The DWG file is truncated (a system page lies past its end).");
        var a = (int)at;
        if (U32(_file, a) != type) throw new InvalidDataException("The DWG file is damaged (a system page has the wrong type).");
        var full = (int)U32(_file, a + 4);
        var comp = (int)U32(_file, a + 8);
        var ctype = U32(_file, a + 12);
        if (full < 0 || full > Math.Min(1 << 26, 300L * comp + 0x10000) || comp < 0 || a + 20L + comp > _file.Length) throw new InvalidDataException("The DWG file is damaged (a system page has an impossible size).");
        var o = new byte[full];
        if (ctype == 2) Decompress(_file, a + 20, comp, o);
        else Array.Copy(_file, a + 20, o, 0, Math.Min(comp, full));
        return o;
    }

    // ------------------------------------------------------------ decompression (§4.7)

    /// <summary>The R2004 LZ77 variant; returns the bytes written. Back references and runs never leave their buffers.</summary>
    internal static int Decompress(byte[] src, int start, int length, byte[] dst)
    {
        var i = start;
        var end = start + length;
        var o = 0;
        int Next()
        {
            if (i >= end) throw new InvalidDataException("The DWG file is damaged (compressed data ends early).");
            return src[i++];
        }
        int LiteralLength()
        {
            if (i >= end) return 0;
            var b = src[i];
            if (b >= 0x10) return 0; // no literal run: this byte is the next opcode
            i++;
            if (b != 0) return b + 3;
            var total = 0x0F;
            while (true)
            {
                var c = Next();
                if (c != 0) return total + c + 3;
                total += 0xFF;
                if (total > dst.Length) throw new InvalidDataException("The DWG file is damaged (an impossible literal run).");
            }
        }
        int LongLength()
        {
            var b = Next();
            if (b != 0) return b;
            var total = 0xFF;
            while (true)
            {
                var c = Next();
                if (c != 0) return total + c;
                total += 0xFF;
                if (total > dst.Length) throw new InvalidDataException("The DWG file is damaged (an impossible match length).");
            }
        }
        void Literal(int n)
        {
            if (n > end - i || n > dst.Length - o) throw new InvalidDataException("The DWG file is damaged (compressed data overruns its page).");
            Array.Copy(src, i, dst, o, n);
            i += n; o += n;
        }

        Literal(LiteralLength());
        while (i < end)
        {
            var op = Next();
            if (op == 0x11) break;
            int count, offset, lit;
            if (op >= 0x40)
            {
                count = (op >> 4) - 1;
                offset = (Next() << 2) | ((op & 0x0C) >> 2);
                lit = op & 3;
            }
            else if (op >= 0x10)
            {
                if (op == 0x10) count = LongLength() + 9;
                else if (op < 0x20) count = (op & 0x0F) + 2;
                else if (op == 0x20) count = LongLength() + 0x21;
                else count = op - 0x1E;
                var first = Next();
                offset = (first >> 2) | (Next() << 6);
                if (op < 0x20) offset += 0x3FFF;
                lit = first & 3;
            }
            else throw new InvalidDataException("The DWG file is damaged (an invalid compression opcode).");
            if (lit == 0) lit = LiteralLength();
            // The offset counts back from the byte before the current one.
            var from = o - offset - 1;
            if (from < 0 || count > dst.Length - o) throw new InvalidDataException("The DWG file is damaged (a compressed back reference leaves its page).");
            for (var k = 0; k < count; k++) dst[o++] = dst[from + k];
            Literal(lit);
        }
        return o;
    }

    // ------------------------------------------------------------ checks

    /// <summary>The mask sequence of the file header and of the padding between pages (§4.1), from its generator.</summary>
    internal static byte[] Magic(int n)
    {
        var o = new byte[n];
        var seed = 1;
        for (var i = 0; i < n; i++)
        {
            seed = unchecked(seed * 0x343FD + 0x269EC3);
            o[i] = (byte)(seed >> 16);
        }
        return o;
    }

    static readonly uint[] Crc32Table = Table32();
    static uint[] Table32()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    /// <summary>The 32-bit CRC of §2.14.2 (the common reflected CRC-32).</summary>
    internal static uint Crc32(byte[] p, int start, int n, uint seed)
    {
        var c = ~seed;
        for (var i = start; i < start + n; i++) c = (c >> 8) ^ Crc32Table[(c ^ p[i]) & 0xFF];
        return ~c;
    }

    static readonly ushort[] Crc16Table = Table16();
    static ushort[] Table16()
    {
        var t = new ushort[256];
        for (var n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xA001 ^ (c >> 1) : c >> 1;
            t[n] = (ushort)c;
        }
        return t;
    }

    /// <summary>The 16-bit CRC of §2.14.1 (the objects' CRC), from a starting value.</summary>
    internal static ushort Crc16(byte[] p, int start, int n, ushort seed)
    {
        int dx = seed;
        for (var i = start; i < start + n; i++) dx = ((dx >> 8) & 0xFF) ^ Crc16Table[(p[i] ^ dx) & 0xFF];
        return (ushort)dx;
    }

    /// <summary>The page checksum of §4.2.</summary>
    internal static uint Checksum(uint seed, byte[] p, int start, int n)
    {
        uint s1 = seed & 0xFFFF, s2 = seed >> 16;
        var i = start;
        while (n > 0)
        {
            var chunk = Math.Min(0x15B0, n);
            n -= chunk;
            for (var k = 0; k < chunk; k++) { s1 += p[i++]; s2 += s1; }
            s1 %= 0xFFF1;
            s2 %= 0xFFF1;
        }
        return (s2 << 16) | (s1 & 0xFFFF);
    }

    internal static uint U32(byte[] b, int i)
    {
        if (i < 0 || i + 4 > b.Length) throw new InvalidDataException("The DWG file is truncated.");
        return (uint)(b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24));
    }

    static ulong U64(byte[] b, int i) => U32(b, i) | ((ulong)U32(b, i + 4) << 32);
}
