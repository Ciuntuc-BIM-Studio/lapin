using System.Text;
using Lapin.Geometry;

namespace Lapin.Drawing.Import.Dwg;

/// <summary>
/// The DWG bit codes (Open Design Specification for .dwg files, chapter 2), read from a byte array between two
/// bit positions. Every read is bounds-checked against the end: a short or damaged file throws a
/// <see cref="InvalidDataException"/>, never reads past its data. Plain managed code (no unsafe, no spans kept),
/// so it runs in the browser build's interpreter.
/// </summary>
sealed class DwgBitReader
{
    readonly byte[] _b;
    long _pos;
    readonly long _end;

    /// <summary>R2007 and later keep their text as UTF-16 (TU); earlier versions as 8-bit text in the drawing's code page.</summary>
    public bool Unicode { get; init; }
    public Encoding Encoding { get; init; } = Encoding.Latin1;

    public DwgBitReader(byte[] bytes, long startBit, long endBit)
    {
        _b = bytes;
        if (startBit < 0 || endBit < startBit || endBit > (long)bytes.Length * 8) throw new InvalidDataException("The DWG file is damaged (a stream lies outside its section).");
        _pos = startBit;
        _end = endBit;
    }

    public long Position
    {
        get => _pos;
        set
        {
            if (value < 0 || value > _end) throw new InvalidDataException("The DWG file is damaged (a position lies outside its stream).");
            _pos = value;
        }
    }

    public long End => _end;
    public long Remaining => _end - _pos;

    void Need(long bits)
    {
        if (bits < 0 || _pos + bits > _end) throw new InvalidDataException("The DWG file is damaged or truncated (an object reads past its end).");
    }

    // ------------------------------------------------------------ raw

    public int Bit()
    {
        Need(1);
        var v = (_b[_pos >> 3] >> (7 - (int)(_pos & 7))) & 1;
        _pos++;
        return v;
    }

    public bool B() => Bit() == 1;

    /// <summary>Two bits, the first the high one (BB).</summary>
    public int BB()
    {
        Need(2);
        var v = (Bit() << 1) | Bit();
        return v;
    }

    /// <summary>1–3 bits read until a zero bit (3B, §2.1).</summary>
    public int B3()
    {
        var v = 0;
        for (var i = 0; i < 3; i++)
        {
            var bit = Bit();
            v = (v << 1) | bit;
            if (bit == 0) break;
        }
        return v;
    }

    /// <summary>A raw byte (RC), on or off a byte boundary.</summary>
    public byte RC()
    {
        Need(8);
        var i = (int)(_pos >> 3);
        var s = (int)(_pos & 7);
        _pos += 8;
        return s == 0 ? _b[i] : (byte)((_b[i] << s) | (_b[i + 1] >> (8 - s)));
    }

    public void Bytes(byte[] into, int count)
    {
        Need((long)count * 8);
        for (var i = 0; i < count; i++) into[i] = RC();
    }

    public void SkipBytes(long count)
    {
        Need(count * 8);
        _pos += count * 8;
    }

    public short RS() => (short)(RC() | (RC() << 8));
    public int RL() => RC() | (RC() << 8) | (RC() << 16) | (RC() << 24);
    public long RLL() => (uint)RL() | ((long)RL() << 32);
    public double RD() => BitConverter.Int64BitsToDouble(RLL());

    // ------------------------------------------------------------ bit-coded numbers (§2.2–2.10)

    public short BS() => BB() switch
    {
        0 => RS(),
        1 => RC(),
        2 => 0,
        _ => 256,
    };

    public int BL() => BB() switch
    {
        0 => RL(),
        1 => RC(),
        2 => 0,
        _ => throw new InvalidDataException("The DWG file is damaged (an invalid bit-coded long)."),
    };

    /// <summary>
    /// A bit long long: its byte count in three bits, then the bytes. §2.4 points to the 1–3-bit form of §2.1,
    /// but the files always carry all three bits (checked on AutoCAD's R2013 and R2018 files).
    /// </summary>
    public long BLL()
    {
        var n = (Bit() << 2) | (Bit() << 1) | Bit();
        long v = 0;
        for (var i = 0; i < n; i++) v |= (long)RC() << (8 * i);
        return v;
    }

    public double BD() => BB() switch
    {
        0 => RD(),
        1 => 1.0,
        2 => 0.0,
        _ => throw new InvalidDataException("The DWG file is damaged (an invalid bit-coded double)."),
    };

    /// <summary>A bit double with a default (DD, §2.9): the default with some of its bytes replaced.</summary>
    public double DD(double def)
    {
        switch (BB())
        {
            case 0: return def;
            case 3: return RD();
            case 1:
            {
                var bits = BitConverter.DoubleToInt64Bits(def);
                long low = (uint)RL();
                return BitConverter.Int64BitsToDouble((bits & unchecked((long)0xFFFFFFFF00000000)) | low);
            }
            default:
            {
                var bits = BitConverter.DoubleToInt64Bits(def);
                long b4 = RC(), b5 = RC();
                long low = (uint)RL();
                bits = (bits & unchecked((long)0xFFFF0000_00000000)) | (b5 << 40) | (b4 << 32) | low;
                return BitConverter.Int64BitsToDouble(bits);
            }
        }
    }

    /// <summary>Thickness (BT, R2000+): a set bit is 0.</summary>
    public double BT() => B() ? 0 : BD();

    /// <summary>Extrusion (BE, R2000+): a set bit is (0, 0, 1).</summary>
    public Vec3 BE() => B() ? new Vec3(0, 0, 1) : Point3();

    public Vec2 Raw2() => new(RD(), RD());
    public Vec3 Raw3() => new(RD(), RD(), RD());
    public Vec2 Point2() => new(BD(), BD());
    public Vec3 Point3() => new(BD(), BD(), BD());

    /// <summary>The object type (OT): a bit short until R2007, a bit pair and one or two bytes from R2010 (§2.12).</summary>
    public int ObjectType(bool r2010) => !r2010 ? (ushort)BS() : BB() switch
    {
        0 => RC(),
        1 => RC() + 0x1F0,
        _ => (ushort)RS(),
    };

    // ------------------------------------------------------------ modular numbers (§2.6–2.7), byte aligned

    /// <summary>A modular char; when <paramref name="signed"/>, the last byte's 0x40 bit makes it negative.</summary>
    public long MC(bool signed)
    {
        long v = 0;
        for (var shift = 0; shift < 63; shift += 7)
        {
            var b = RC();
            if ((b & 0x80) != 0) { v |= (long)(b & 0x7F) << shift; continue; }
            if (signed && (b & 0x40) != 0) return -(v | ((long)(b & 0x3F) << shift));
            return v | ((long)b << shift);
        }
        throw new InvalidDataException("The DWG file is damaged (an endless modular number).");
    }

    public long MS()
    {
        long v = 0;
        for (var shift = 0; shift < 60; shift += 15)
        {
            var s = (ushort)RS();
            v |= (long)(s & 0x7FFF) << shift;
            if ((s & 0x8000) == 0) return v;
        }
        throw new InvalidDataException("The DWG file is damaged (an endless modular short).");
    }

    // ------------------------------------------------------------ handles (§2.13)

    /// <summary>A handle reference: its code and its value (absolute, or an offset the code says how to apply).</summary>
    public (int Code, ulong Value) HandleRaw()
    {
        var head = RC();
        var code = head >> 4;
        var count = head & 0xF;
        if (count > 8) throw new InvalidDataException("The DWG file is damaged (a handle longer than 8 bytes).");
        ulong v = 0;
        for (var i = 0; i < count; i++) v = (v << 8) | RC();
        return (code, v);
    }

    /// <summary>A handle reference resolved against the handle of the object that holds it.</summary>
    public ulong Handle(ulong reference)
    {
        var (code, v) = HandleRaw();
        return code switch
        {
            0x6 => reference + 1,
            0x8 => reference - 1,
            0xA => reference + v,
            0xC => reference - v,
            _ => v,
        };
    }

    // ------------------------------------------------------------ text

    /// <summary>A text field (TV): 8-bit text in the code page before R2007, UTF-16 after.</summary>
    public string TV()
    {
        var n = (ushort)BS();
        if (n == 0) return "";
        if (Unicode)
        {
            Need((long)n * 16);
            var chars = new char[n];
            for (var i = 0; i < n; i++) chars[i] = (char)(ushort)RS();
            return new string(chars).TrimEnd('\0');
        }
        Need((long)n * 8);
        var bytes = new byte[n];
        Bytes(bytes, n);
        return Encoding.GetString(bytes).TrimEnd('\0');
    }
}
