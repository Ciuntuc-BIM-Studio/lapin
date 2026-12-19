using System.Buffers.Binary;
using System.IO.Compression;

namespace Lapin.Geometry;

/// <summary>Options for generating a watertight bas-relief solid from a heightmap (<see cref="Relief"/>).</summary>
public sealed record ReliefOptions(
    double Width = 0.3,              // metres
    double Height = 0.3,             // metres
    double BaseThickness = 0.015,    // metres (solid backing behind the relief)
    double MaxDepth = 0.012,         // metres (relief amplitude)
    bool Invert = false,             // true: swap high and low samples (dark becomes high); the relief still rises from its base
    int SmoothPasses = 0,            // Laplacian smoothing passes (0..10)
    double BorderFade = 0.0,         // metres of smooth cosine fade to 0 at edges
    string Mode = "planar",          // "planar" | "cylinder"
    double CylinderRadius = 0.15,    // metres (for mode = "cylinder")
    int MaxSamplesPerAxis = 160      // caps vertex density to keep viewport & booleans responsive
);

/// <summary>
/// Watertight bas-relief / heightmap solid builder (docs/plan-parts-sculptural.md S5),
/// plus dependency-free 8/16-bit PNG heightmap reader and 16-bit grayscale PNG writer.
/// </summary>
public static class Relief
{
    /// <summary>Build a closed, watertight <see cref="Solid"/> from normalized heights [0..1] indexed as <c>heights[y, x]</c>.</summary>
    public static Solid FromHeightGrid(double[,] rawHeights, ReliefOptions? options = null, string tag = "relief")
    {
        var opts = options ?? new ReliefOptions();
        var srcH = rawHeights.GetLength(0);
        var srcW = rawHeights.GetLength(1);
        if (srcW < 2 || srcH < 2)
            throw new InvalidOperationException("Relief heightmap needs at least a 2x2 grid.");

        // Downsample if larger than MaxSamplesPerAxis
        var cap = Math.Clamp(opts.MaxSamplesPerAxis, 8, 512);
        var nx = Math.Min(srcW, cap);
        var ny = Math.Min(srcH, cap);
        var grid = new double[ny, nx];
        for (var j = 0; j < ny; j++)
        {
            var sy = (double)j * (srcH - 1) / (ny - 1);
            var y0 = (int)Math.Floor(sy); var y1 = Math.Min(srcH - 1, y0 + 1); var fy = sy - y0;
            for (var i = 0; i < nx; i++)
            {
                var sx = (double)i * (srcW - 1) / (nx - 1);
                var x0 = (int)Math.Floor(sx); var x1 = Math.Min(srcW - 1, x0 + 1); var fx = sx - x0;
                var h00 = rawHeights[y0, x0]; var h10 = rawHeights[y0, x1];
                var h01 = rawHeights[y1, x0]; var h11 = rawHeights[y1, x1];
                var val = (h00 * (1 - fx) + h10 * fx) * (1 - fy) + (h01 * (1 - fx) + h11 * fx) * fy;
                val = Math.Clamp(val, 0, 1);
                grid[j, i] = opts.Invert ? 1.0 - val : val;
            }
        }

        // Optional Laplacian smoothing
        var passes = Math.Clamp(opts.SmoothPasses, 0, 10);
        for (var p = 0; p < passes; p++)
        {
            var next = (double[,])grid.Clone();
            for (var j = 1; j < ny - 1; j++)
                for (var i = 1; i < nx - 1; i++)
                    next[j, i] = 0.5 * grid[j, i] + 0.125 * (grid[j - 1, i] + grid[j + 1, i] + grid[j, i - 1] + grid[j, i + 1]);
            grid = next;
        }

        var w = Math.Max(0.005, opts.Width);
        var h = Math.Max(0.005, opts.Height);
        var baseT = Math.Max(0.001, opts.BaseThickness);
        var amp = Math.Max(0.0, opts.MaxDepth);

        // Optional border fade (cosine taper to 0 near borders)
        if (opts.BorderFade > 1e-6)
        {
            for (var j = 0; j < ny; j++)
            {
                var y = (double)j / (ny - 1) * h;
                var dy = Math.Min(y, h - y);
                var fy = dy >= opts.BorderFade ? 1.0 : 0.5 - 0.5 * Math.Cos(Math.PI * dy / opts.BorderFade);
                for (var i = 0; i < nx; i++)
                {
                    var x = (double)i / (nx - 1) * w;
                    var dx = Math.Min(x, w - x);
                    var fx = dx >= opts.BorderFade ? 1.0 : 0.5 - 0.5 * Math.Cos(Math.PI * dx / opts.BorderFade);
                    grid[j, i] *= fx * fy;
                }
            }
        }

        if (opts.Mode.Equals("cylinder", StringComparison.OrdinalIgnoreCase))
            return BuildCylinder(grid, nx, ny, h, baseT, amp, Math.Max(0.005, opts.CylinderRadius), tag);

        return BuildPlanar(grid, nx, ny, w, h, baseT, amp, tag);
    }

    static Solid BuildPlanar(double[,] grid, int nx, int ny, double w, double h, double baseT, double amp, string tag)
    {
        // Top surface grid: nx * ny vertices (0 .. nx*ny - 1)
        // Bottom surface grid: nx * ny vertices (nx*ny .. 2*nx*ny - 1) at z = 0
        // Using matching border vertices guarantees zero T-junctions and a 100% watertight solid!
        var topCount = nx * ny;
        var verts = new Vec3[topCount * 2];
        for (var j = 0; j < ny; j++)
        {
            var y = (double)j / (ny - 1) * h;
            for (var i = 0; i < nx; i++)
            {
                var x = (double)i / (nx - 1) * w;
                var idx = j * nx + i;
                verts[idx] = new Vec3(x, y, baseT + grid[j, i] * amp);
                verts[topCount + idx] = new Vec3(x, y, 0);
            }
        }

        var faces = new List<FaceInput>(topCount * 4 + (nx + ny) * 4);
        // Top (+Z) and Bottom (-Z) grids
        for (var j = 0; j < ny - 1; j++)
        {
            for (var i = 0; i < nx - 1; i++)
            {
                var a = j * nx + i;
                var b = a + 1;
                var c = a + nx + 1;
                var d = a + nx;
                // Top (CCW looking from +Z)
                faces.Add(new FaceInput([a, b, c]));
                faces.Add(new FaceInput([a, c, d]));
                // Bottom (CCW looking from -Z)
                int ba = topCount + a, bb = topCount + b, bc = topCount + c, bd = topCount + d;
                faces.Add(new FaceInput([ba, bc, bb]));
                faces.Add(new FaceInput([ba, bd, bc]));
            }
        }

        // Four side skirts (stitched edge-by-edge, watertight)
        // South (j = 0, normal -Y)
        for (var i = 0; i < nx - 1; i++)
        {
            int t0 = i, t1 = i + 1, b0 = topCount + t0, b1 = topCount + t1;
            faces.Add(new FaceInput([b0, b1, t1]));
            faces.Add(new FaceInput([b0, t1, t0]));
        }
        // North (j = ny - 1, normal +Y)
        for (var i = 0; i < nx - 1; i++)
        {
            int t0 = (ny - 1) * nx + i, t1 = t0 + 1, b0 = topCount + t0, b1 = topCount + t1;
            faces.Add(new FaceInput([b1, b0, t0]));
            faces.Add(new FaceInput([b1, t0, t1]));
        }
        // West (i = 0, normal -X)
        for (var j = 0; j < ny - 1; j++)
        {
            int t0 = j * nx, t1 = (j + 1) * nx, b0 = topCount + t0, b1 = topCount + t1;
            faces.Add(new FaceInput([b1, b0, t0]));
            faces.Add(new FaceInput([b1, t0, t1]));
        }
        // East (i = nx - 1, normal +X)
        for (var j = 0; j < ny - 1; j++)
        {
            int t0 = j * nx + (nx - 1), t1 = (j + 1) * nx + (nx - 1), b0 = topCount + t0, b1 = topCount + t1;
            faces.Add(new FaceInput([b0, b1, t1]));
            faces.Add(new FaceInput([b0, t1, t0]));
        }

        return SolidBuilder.Make(verts, faces, tag, tol: 1e-7);
    }

    static Solid BuildCylinder(double[,] grid, int nx, int ny, double h, double baseT, double amp, double radius, string tag)
    {
        // Closed cylindrical relief wrapped 360° around Z axis (outer displaced surface + top/bottom caps to centre)
        var ringN = nx;
        if (ringN < 3) throw new InvalidOperationException("A cylindrical relief needs a heightmap at least 3 pixels wide (it goes round).");
        var verts = new List<Vec3>(ringN * ny + 2);
        for (var j = 0; j < ny; j++)
        {
            var z = (double)j / (ny - 1) * h;
            for (var i = 0; i < ringN; i++)
            {
                var ang = 2 * Math.PI * i / ringN;
                var r = radius + baseT + grid[j, i] * amp;
                verts.Add(new Vec3(r * Math.Cos(ang), r * Math.Sin(ang), z));
            }
        }
        var botCentre = verts.Count;
        verts.Add(new Vec3(0, 0, 0));
        var topCentre = verts.Count;
        verts.Add(new Vec3(0, 0, h));

        var faces = new List<FaceInput>(ringN * ny * 2 + ringN * 2);
        for (var j = 0; j < ny - 1; j++)
        {
            for (var i = 0; i < ringN; i++)
            {
                var iNext = (i + 1) % ringN;
                var a = j * ringN + i;
                var b = j * ringN + iNext;
                var c = (j + 1) * ringN + iNext;
                var d = (j + 1) * ringN + i;
                faces.Add(new FaceInput([a, b, c]));
                faces.Add(new FaceInput([a, c, d]));
            }
        }
        // Bottom cap (-Z)
        for (var i = 0; i < ringN; i++)
        {
            var iNext = (i + 1) % ringN;
            faces.Add(new FaceInput([botCentre, iNext, i]));
        }
        // Top cap (+Z)
        var topOff = (ny - 1) * ringN;
        for (var i = 0; i < ringN; i++)
        {
            var iNext = (i + 1) % ringN;
            faces.Add(new FaceInput([topCentre, topOff + i, topOff + iNext]));
        }
        return SolidBuilder.Make(verts, faces, tag, tol: 1e-7);
    }

    // ------------------------------------------------------------ Dependency-free PNG 8/16-bit Heightmap I/O

    static readonly byte[] PngSig = [137, 80, 78, 71, 13, 10, 26, 10];

    /// <summary>Write normalized heights [0..1] as a 16-bit grayscale PNG (for CNC/CAM relief import).</summary>
    public static byte[] WritePng16(double[,] heights)
    {
        var h = heights.GetLength(0);
        var w = heights.GetLength(1);
        var raw = new byte[h * (1 + w * 2)];
        var pos = 0;
        for (var y = 0; y < h; y++)
        {
            raw[pos++] = 0; // filter: None
            for (var x = 0; x < w; x++)
            {
                var v = (ushort)Math.Clamp((int)Math.Round(heights[y, x] * 65535.0), 0, 65535);
                raw[pos++] = (byte)(v >> 8);
                raw[pos++] = (byte)(v & 0xFF);
            }
        }

        byte[] idat;
        using (var ms = new MemoryStream())
        {
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                z.Write(raw, 0, raw.Length);
            idat = ms.ToArray();
        }

        using var outMs = new MemoryStream();
        outMs.Write(PngSig);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), w);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), h);
        ihdr[8] = 16; // bit depth 16
        ihdr[9] = 0;  // color type 0 = grayscale
        WriteChunk(outMs, "IHDR"u8, ihdr);
        WriteChunk(outMs, "IDAT"u8, idat);
        WriteChunk(outMs, "IEND"u8, []);
        return outMs.ToArray();
    }

    /// <summary>The most pixels a heightmap or traced image may have (8 megapixels: a 64 MB height grid), checked before anything is allocated.</summary>
    public const long MaxPngPixels = 8L * 1024 * 1024;

    /// <summary>
    /// Decode an 8-bit or 16-bit non-interlaced PNG (Grayscale, Grayscale+Alpha, RGB, RGBA) into a normalized [0..1] height grid.
    /// Refuses (<see cref="InvalidOperationException"/>) an interlaced file, one larger than <paramref name="maxPixels"/>, and
    /// one whose image data ends before its last scanline.
    /// </summary>
    public static (double[,] Heights, int Width, int Height) ReadPngHeightmap(byte[] png, long maxPixels = MaxPngPixels)
    {
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(PngSig))
            throw new InvalidOperationException("Not a valid PNG file.");

        int w = 0, h = 0, bitDepth = 0, colorType = 0, interlace = 0;
        using var idatMs = new MemoryStream();
        var off = 8;
        while (off + 12 <= png.Length)
        {
            var len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(off, 4));
            var type = png.AsSpan(off + 4, 4);
            var dataOff = off + 8;
            if (len < 0 || dataOff + len + 4 > png.Length) break;

            if (type.SequenceEqual("IHDR"u8) && len >= 13)
            {
                w = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(dataOff, 4));
                h = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(dataOff + 4, 4));
                bitDepth = png[dataOff + 8];
                colorType = png[dataOff + 9];
                interlace = png[dataOff + 12];
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                idatMs.Write(png, dataOff, len);
            }
            else if (type.SequenceEqual("IEND"u8)) break;

            off = dataOff + len + 4;
        }

        if (w <= 0 || h <= 0 || (bitDepth != 8 && bitDepth != 16))
            throw new InvalidOperationException($"Unsupported PNG format (size {w}x{h}, depth {bitDepth}, colorType {colorType}).");

        if (interlace != 0)
            throw new InvalidOperationException("Interlaced (Adam7) PNG files are not supported: save the image without interlacing.");
        if ((long)w * h > maxPixels)
            throw new InvalidOperationException($"The image is {w} × {h} pixels; at most {maxPixels / (1024 * 1024)} megapixels are read: make it smaller.");

        var channels = colorType switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new InvalidOperationException($"Unsupported PNG color type {colorType} (use grayscale, RGB or RGBA).") };
        var bpp = channels * (bitDepth / 8);
        var stride = checked(w * bpp);
        var rawLength = checked((long)h * (1 + stride));
        if (rawLength > int.MaxValue) throw new InvalidOperationException("The image is too large to read.");

        idatMs.Position = 0;
        var raw = new byte[rawLength];
        using (var z = new ZLibStream(idatMs, CompressionMode.Decompress))
        {
            var readTotal = 0;
            while (readTotal < raw.Length)
            {
                var r = z.Read(raw, readTotal, raw.Length - readTotal);
                if (r == 0) break;
                readTotal += r;
            }
            if (readTotal < raw.Length)
                throw new InvalidOperationException($"The PNG's image data ends early ({readTotal} of {raw.Length} bytes): the file is incomplete.");
        }

        // Unfilter scanlines
        var prev = new byte[stride];
        var cur = new byte[stride];
        var heights = new double[h, w];
        var scale = bitDepth == 16 ? 1.0 / 65535.0 : 1.0 / 255.0;

        for (var y = 0; y < h; y++)
        {
            var rowStart = y * (1 + stride);
            var filter = raw[rowStart];
            for (var x = 0; x < stride; x++)
            {
                var b = raw[rowStart + 1 + x];
                var a = x >= bpp ? cur[x - bpp] : 0;
                var u = prev[x];
                var c = x >= bpp ? prev[x - bpp] : 0;
                cur[x] = filter switch
                {
                    0 => b,
                    1 => (byte)(b + a),
                    2 => (byte)(b + u),
                    3 => (byte)(b + ((a + u) >> 1)),
                    4 => (byte)(b + Paeth(a, u, c)),
                    _ => b,
                };
            }

            for (var x = 0; x < w; x++)
            {
                var px = x * bpp;
                double luma;
                if (channels <= 2)
                {
                    luma = (bitDepth == 16 ? (cur[px] << 8) | cur[px + 1] : cur[px]) * scale;
                }
                else
                {
                    var r = (bitDepth == 16 ? (cur[px] << 8) | cur[px + 1] : cur[px]) * scale;
                    var g = (bitDepth == 16 ? (cur[px + 2] << 8) | cur[px + 3] : cur[px + 1]) * scale;
                    var bl = (bitDepth == 16 ? (cur[px + 4] << 8) | cur[px + 5] : cur[px + 2]) * scale;
                    luma = 0.299 * r + 0.587 * g + 0.114 * bl;
                }
                heights[y, x] = Math.Clamp(luma, 0, 1);
            }
            Array.Copy(cur, prev, stride);
        }

        return (heights, w, h);
    }

    static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    static void WriteChunk(Stream s, ReadOnlySpan<byte> type, byte[] data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        s.Write(lenBuf);
        s.Write(type);
        if (data.Length > 0) s.Write(data);
        var crc = Crc32(type, data);
        BinaryPrimitives.WriteUInt32BigEndian(lenBuf, crc);
        s.Write(lenBuf);
    }

    static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in type) crc = CrcStep(crc, b);
        foreach (var b in data) crc = CrcStep(crc, b);
        return crc ^ 0xFFFFFFFF;
    }

    static uint CrcStep(uint crc, byte b)
    {
        crc ^= b;
        for (var k = 0; k < 8; k++)
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        return crc;
    }
}
