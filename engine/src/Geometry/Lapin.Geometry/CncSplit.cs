using System.Globalization;
using System.Text;

namespace Lapin.Geometry;

/// <summary>Options for splitting an oversized sculptural part into CNC bed tiles with alignment pins (<see cref="CncSplit"/>).</summary>
public sealed record CncTileOptions(
    double BedX = 0.6,             // metres
    double BedY = 0.6,             // metres
    double BedZ = 0.15,            // metres
    double PinDiameter = 0.008,    // metres (e.g. 8 mm dowel)
    double PinDepth = 0.015,       // metres into each side of a cut plane
    int PinsPerSeam = 2            // number of alignment pins per seam
);

/// <summary>One CNC bed tile produced by <see cref="CncSplit.Tile"/>.</summary>
public sealed record CncTile(string Name, int Ix, int Iy, int Iz, Solid Solid, IReadOnlyList<Vec3> PinCentres);

/// <summary>One horizontal 2.5D CNC sheet layer produced by <see cref="CncSplit.SliceLayers"/>.</summary>
public sealed record CncLayer(int Index, double Z, double Thickness, IReadOnlyList<Vec2[]> Loops, IReadOnlyList<Vec2> PinPoints);

/// <summary>
/// CNC bed tiling with automatic alignment pin holes and 2.5D horizontal layer slicing + DXF writer
/// (docs/plan-parts-sculptural.md S7).
/// </summary>
public static class CncSplit
{
    static Solid Box(Vec3 min, Vec3 max, string tag = "tileBox")
    {
        var ring = new[]
        {
            new Vec3(min.X, min.Y, min.Z),
            new Vec3(max.X, min.Y, min.Z),
            new Vec3(max.X, max.Y, min.Z),
            new Vec3(min.X, max.Y, min.Z),
        };
        return Prism.Extrude(ring, [], new Vec3(0, 0, max.Z - min.Z), tag)!;
    }

    static Solid CylinderAlong(Vec3 centre, Vec3 axisDir, double radius, double halfLength, int sides = 16)
    {
        var w = axisDir.Normalized();
        var u = Vec3.Cross(Math.Abs(w.Z) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0), w).Normalized();
        var v = Vec3.Cross(w, u).Normalized();
        var p0 = centre - w * halfLength;
        var ring = new Vec3[sides];
        for (var i = 0; i < sides; i++)
        {
            var a = 2 * Math.PI * i / sides;
            ring[i] = p0 + u * (radius * Math.Cos(a)) + v * (radius * Math.Sin(a));
        }
        return Prism.Extrude(ring, [], w * (2 * halfLength), "pin")!;
    }

    /// <summary>
    /// Split <paramref name="solid"/> into bed-sized tiles and drill matching alignment pin holes on every cut plane.
    /// Uses caller-supplied Manifold boolean callbacks (<paramref name="intersect"/>, <paramref name="difference"/>).
    /// </summary>
    public static List<CncTile> Tile(
        Solid solid,
        CncTileOptions opts,
        Func<Solid, Solid, Solid?> intersect,
        Func<Solid, IReadOnlyList<Solid>, Solid?> difference)
    {
        var bounds = Measure.Bounds(solid);
        if (bounds == null) return [];
        var (min, max) = bounds.Value;
        var size = max - min;

        var nx = Math.Max(1, (int)Math.Ceiling(size.X / Math.Max(0.01, opts.BedX) - 1e-6));
        var ny = Math.Max(1, (int)Math.Ceiling(size.Y / Math.Max(0.01, opts.BedY) - 1e-6));
        var nz = Math.Max(1, (int)Math.Ceiling(size.Z / Math.Max(0.01, opts.BedZ) - 1e-6));

        var dx = size.X / nx;
        var dy = size.Y / ny;
        var dz = size.Z / nz;
        const double pad = 0.005;

        // Precompute alignment pin cylinders on every internal cut plane so adjacent tiles get exact matching holes.
        // Each candidate pin: its centre on a seam plane, the axis square to the plane, and its hole (both sides of the seam).
        var pins = new List<(Vec3 Centre, int Axis, Solid Hole)>();
        var pinR = Math.Max(0, opts.PinDiameter * 0.5);
        var pinD = Math.Max(0, opts.PinDepth);
        var pinN = Math.Clamp(opts.PinsPerSeam, 0, 8);

        if (pinR > 1e-4 && pinD > 1e-4 && pinN > 0)
        {
            // X seam planes
            for (var ix = 1; ix < nx; ix++)
            {
                var x = min.X + ix * dx;
                for (var iy = 0; iy < ny; iy++)
                for (var iz = 0; iz < nz; iz++)
                {
                    var y0 = min.Y + iy * dy; var zMid = min.Z + (iz + 0.5) * dz;
                    for (var k = 0; k < pinN; k++)
                    {
                        var y = y0 + dy * (k + 1) / (pinN + 1);
                        var c = new Vec3(x, y, zMid);
                        pins.Add((c, 0, CylinderAlong(c, new Vec3(1, 0, 0), pinR, pinD)));
                    }
                }
            }
            // Y seam planes
            for (var iy = 1; iy < ny; iy++)
            {
                var y = min.Y + iy * dy;
                for (var ix = 0; ix < nx; ix++)
                for (var iz = 0; iz < nz; iz++)
                {
                    var x0 = min.X + ix * dx; var zMid = min.Z + (iz + 0.5) * dz;
                    for (var k = 0; k < pinN; k++)
                    {
                        var x = x0 + dx * (k + 1) / (pinN + 1);
                        var c = new Vec3(x, y, zMid);
                        pins.Add((c, 1, CylinderAlong(c, new Vec3(0, 1, 0), pinR, pinD)));
                    }
                }
            }
            // Z seam planes
            for (var iz = 1; iz < nz; iz++)
            {
                var z = min.Z + iz * dz;
                for (var ix = 0; ix < nx; ix++)
                for (var iy = 0; iy < ny; iy++)
                {
                    var x0 = min.X + ix * dx; var yMid = min.Y + (iy + 0.5) * dy;
                    for (var k = 0; k < pinN; k++)
                    {
                        var x = x0 + dx * (k + 1) / (pinN + 1);
                        var c = new Vec3(x, yMid, z);
                        pins.Add((c, 2, CylinderAlong(c, Vec3.UnitZ, pinR, pinD)));
                    }
                }
            }
        }

        // A pin is kept only where its whole hole lies in the part's material on both sides of the seam (not in an opening,
        // not past the outline): the hole cylinder meets the solid in all of its volume.
        pins = [.. pins.Where(p =>
        {
            var full = Measure.Volume(p.Hole);
            return full > 1e-15 && intersect(solid, p.Hole) is { } inMaterial && Measure.Volume(inMaterial) >= full * 0.995;
        })];

        static double Along(Vec3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
        var tiles = new List<CncTile>();
        for (var iz = 0; iz < nz; iz++)
        for (var iy = 0; iy < ny; iy++)
        for (var ix = 0; ix < nx; ix++)
        {
            var bMin = new Vec3(
                ix == 0 ? min.X - pad : min.X + ix * dx,
                iy == 0 ? min.Y - pad : min.Y + iy * dy,
                iz == 0 ? min.Z - pad : min.Z + iz * dz);
            var bMax = new Vec3(
                ix == nx - 1 ? max.X + pad : min.X + (ix + 1) * dx,
                iy == ny - 1 ? max.Y + pad : min.Y + (iy + 1) * dy,
                iz == nz - 1 ? max.Z + pad : min.Z + (iz + 1) * dz);

            var cell = Box(bMin, bMax);
            var piece = intersect(solid, cell);
            if (piece == null || Measure.Volume(piece) < 1e-9) continue;

            // The pins on this tile's own faces: the seam plane is one of its faces and the centre lies within that face.
            var localPins = new List<Vec3>();
            var pinSolids = new List<Solid>();
            double expected = 0;
            foreach (var (c, axis, h) in pins)
            {
                var onFace = Math.Abs(Along(c, axis) - Along(bMin, axis)) < 1e-9 || Math.Abs(Along(c, axis) - Along(bMax, axis)) < 1e-9;
                var within = true;
                for (var ax = 0; ax < 3 && within; ax++)
                    if (ax != axis) within = Along(c, ax) >= Along(bMin, ax) - 1e-9 && Along(c, ax) <= Along(bMax, ax) + 1e-9;
                if (!onFace || !within) continue;
                // What of the hole falls in this tile's piece (half of it, or all when the tile is thinner than the pin is deep).
                var share = intersect(piece, h) is { } mine ? Measure.Volume(mine) : 0;
                if (share < 1e-15) continue;
                localPins.Add(c);
                pinSolids.Add(h);
                expected += share;
            }
            if (pinSolids.Count > 0)
            {
                // Nothing left means the pins took the whole tile: say so rather than send the undrilled piece.
                var drilled = difference(piece, pinSolids)
                    ?? throw new InvalidOperationException($"The alignment pins remove all of tile {ix + 1}, {iy + 1}, {iz + 1}: make them smaller or shallower.");
                var removed = Measure.Volume(piece) - Measure.Volume(drilled);
                if (removed < expected * 0.95)
                    throw new InvalidOperationException($"The alignment holes of tile {ix + 1}, {iy + 1}, {iz + 1} could not all be drilled: try other pin settings.");
                piece = drilled;
            }

            tiles.Add(new CncTile($"Tile_{ix + 1}_{iy + 1}_{iz + 1}", ix, iy, iz, piece, localPins));
        }
        return tiles;
    }

    /// <summary>The most sheets one slicing makes; a part needing more is refused (never cut short).</summary>
    public const int MaxLayers = 2000;

    /// <summary>
    /// Slice <paramref name="solid"/> horizontally into 2.5D CNC sheet layers of <paramref name="sheetThickness"/> (metres).
    /// Extracts closed 2D polylines at each layer's mid-plane by intersecting triangles with z = const and chaining segments.
    /// Throws <see cref="InvalidOperationException"/> when the part needs more than <see cref="MaxLayers"/> sheets.
    /// </summary>
    public static List<CncLayer> SliceLayers(Solid solid, double sheetThickness, double pinDiameter = 0.006)
    {
        var bounds = Measure.Bounds(solid);
        if (bounds == null || sheetThickness <= 1e-4) return [];
        var (min, max) = bounds.Value;
        var needed = Math.Max(1, (long)Math.Ceiling((max.Z - min.Z) / sheetThickness - 1e-9));
        if (needed > MaxLayers)
            throw new InvalidOperationException($"Slicing at {sheetThickness * 1000:0.###} mm needs {needed} sheets; at most {MaxLayers} are made: use thicker sheets.");
        var count = (int)needed;

        var tris = Measure.Triangles(solid).ToList();
        var verts = solid.Vertices;
        var layers = new List<CncLayer>(count);

        for (var idx = 0; idx < count; idx++)
        {
            var z = min.Z + (idx + 0.5) * sheetThickness;
            if (z >= max.Z) z = max.Z - 1e-4;
            var segs = new List<(Vec2 A, Vec2 B)>();

            foreach (var (ia, ib, ic) in tris)
            {
                var p = new[] { verts[ia], verts[ib], verts[ic] };
                var hits = new List<Vec2>(2);
                for (var e = 0; e < 3; e++)
                {
                    var a = p[e]; var b = p[(e + 1) % 3];
                    var da = a.Z - z; var db = b.Z - z;
                    if ((da <= 0 && db > 0) || (db <= 0 && da > 0))
                    {
                        var t = da / (da - db);
                        hits.Add(new Vec2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                    }
                }
                if (hits.Count == 2 && (hits[0] - hits[1]).Length > 1e-7)
                    segs.Add((hits[0], hits[1]));
            }

            var loops = ChainSegments(segs, 1e-4);
            if (loops.Count == 0) continue;

            // Two alignment pins, each circle wholly in the sheet's material: inside the outline, outside every hole, clear of
            // every contour by its radius. Candidates run across the largest loop's box; one is taken from each half.
            var pins = new List<Vec2>();
            if (pinDiameter > 1e-4)
            {
                var pr = pinDiameter * 0.5;
                var main = loops.OrderByDescending(l => Math.Abs(Polygon2.SignedArea(l))).First();
                var minX = main.Min(q => q.X); var maxX = main.Max(q => q.X);
                var minY = main.Min(q => q.Y); var maxY = main.Max(q => q.Y);
                if (maxX - minX > pinDiameter * 4)
                {
                    double[] ys = [0.5, 0.35, 0.65, 0.2, 0.8, 0.1, 0.9];
                    double[] left = [0.3, 0.2, 0.4, 0.1, 0.45];
                    Vec2? Find(Func<double, double> xAt)
                    {
                        foreach (var fy in ys)
                            foreach (var fx in left)
                            {
                                var c = new Vec2(xAt(fx), minY + fy * (maxY - minY));
                                if (InMaterial(loops, c, pr)) return c;
                            }
                        return null;
                    }
                    if (Find(fx => minX + fx * (maxX - minX)) is { } a && Find(fx => maxX - fx * (maxX - minX)) is { } b && (a - b).Length > pinDiameter * 2)
                    {
                        pins.Add(a);
                        pins.Add(b);
                    }
                }
            }
            layers.Add(new CncLayer(idx + 1, z, sheetThickness, loops, pins));
        }
        return layers;
    }

    /// <summary>Export sliced 2.5D CNC layers laid out side by side as a clean R12 DXF (POLYLINE / VERTEX / SEQEND and CIRCLE entities, millimetres).</summary>
    public static string WriteLayersDxf(IReadOnlyList<CncLayer> layers, double gapMm = 20.0, double pinDiameterMm = 6.0)
    {
        var sb = new StringBuilder();
        void Pair(int code, string val) => sb.Append(code).Append('\n').Append(val).Append('\n');
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        Pair(0, "SECTION"); Pair(2, "ENTITIES");
        double cursorX = 0;
        var pinR = pinDiameterMm * 0.5;

        foreach (var layer in layers)
        {
            if (layer.Loops.Count == 0) continue;
            var minX = layer.Loops.SelectMany(l => l).Min(p => p.X) * 1000.0;
            var maxX = layer.Loops.SelectMany(l => l).Max(p => p.X) * 1000.0;
            var minY = layer.Loops.SelectMany(l => l).Min(p => p.Y) * 1000.0;
            var shiftX = cursorX - minX;
            var shiftY = -minY;

            foreach (var loop in layer.Loops)
            {
                // R12: POLYLINE, its VERTEXes, SEQEND (LWPOLYLINE is R14 and later).
                var lay = $"LAYER_{layer.Index:D2}_CUT";
                Pair(0, "POLYLINE"); Pair(8, lay); Pair(66, "1"); Pair(10, "0"); Pair(20, "0"); Pair(30, "0");
                Pair(70, "1"); // closed
                foreach (var p in loop)
                {
                    Pair(0, "VERTEX"); Pair(8, lay);
                    Pair(10, F(p.X * 1000.0 + shiftX));
                    Pair(20, F(p.Y * 1000.0 + shiftY));
                    Pair(30, "0");
                }
                Pair(0, "SEQEND"); Pair(8, lay);
            }
            foreach (var pin in layer.PinPoints)
            {
                Pair(0, "CIRCLE");
                Pair(8, $"LAYER_{layer.Index:D2}_PINS");
                Pair(10, F(pin.X * 1000.0 + shiftX));
                Pair(20, F(pin.Y * 1000.0 + shiftY));
                Pair(30, "0");
                Pair(40, F(pinR));
            }
            cursorX += (maxX - minX) + gapMm;
        }
        Pair(0, "ENDSEC"); Pair(0, "EOF");
        return sb.ToString();
    }

    /// <summary>Whether a circle of radius <paramref name="r"/> about <paramref name="c"/> lies wholly in a sheet's material:
    /// its centre inside an odd number of the loops (the outline, not a hole) and every loop's edges at least r away.</summary>
    internal static bool InMaterial(IReadOnlyList<Vec2[]> loops, Vec2 c, double r)
    {
        var inside = false;
        foreach (var loop in loops)
        {
            var n = loop.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = loop[j]; var b = loop[i];
                if ((b.Y > c.Y) != (a.Y > c.Y) && c.X < (a.X - b.X) * (c.Y - b.Y) / (a.Y - b.Y) + b.X) inside = !inside;
                var ab = b - a;
                var len2 = Vec2.Dot(ab, ab);
                var t = len2 > 1e-24 ? Math.Clamp(Vec2.Dot(c - a, ab) / len2, 0, 1) : 0;
                var d = c - (a + ab * t);
                if (Vec2.Dot(d, d) < r * r) return false;
            }
        }
        return inside;
    }

    /// <summary>
    /// Segments joined end to end into closed loops (ends within <paramref name="tol"/> meet). Every end is indexed in a grid of
    /// cells <paramref name="tol"/> wide, so each step looks only at the ends in the 3 × 3 cells about the tail: a traced image of
    /// thousands of islands chains in time proportional to its segments. Among the ends that meet, the earliest segment is taken.
    /// </summary>
    internal static List<Vec2[]> ChainSegments(List<(Vec2 A, Vec2 B)> segs, double tol)
    {
        var used = new bool[segs.Count];
        var loops = new List<Vec2[]>();
        var tol2 = tol * tol;
        var cell = Math.Max(tol, 1e-12);
        (long, long) Key(Vec2 p) => ((long)Math.Floor(p.X / cell), (long)Math.Floor(p.Y / cell));
        var index = new Dictionary<(long, long), List<int>>();
        void Put(Vec2 p, int code)
        {
            var k = Key(p);
            if (!index.TryGetValue(k, out var l)) index[k] = l = [];
            l.Add(code);
        }
        // code = 2·segment + (0 for its A end, 1 for its B end)
        for (var i = 0; i < segs.Count; i++) { Put(segs[i].A, 2 * i); Put(segs[i].B, 2 * i + 1); }

        int Next(Vec2 tail)
        {
            var (kx, ky) = Key(tail);
            var best = -1;
            for (var ox = -1; ox <= 1; ox++)
                for (var oy = -1; oy <= 1; oy++)
                {
                    if (!index.TryGetValue((kx + ox, ky + oy), out var l)) continue;
                    foreach (var code in l)
                    {
                        var j = code >> 1;
                        if (used[j]) continue;
                        var end = (code & 1) == 0 ? segs[j].A : segs[j].B;
                        if (Vec2.Dot(end - tail, end - tail) > tol2) continue;
                        // The earliest segment, and its A end before its B end, as a scan in order would take.
                        if (best < 0 || code < best) best = code;
                    }
                }
            return best;
        }

        for (var i = 0; i < segs.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var chain = new List<Vec2> { segs[i].A, segs[i].B };
            while (Next(chain[^1]) is var code and >= 0)
            {
                var j = code >> 1;
                used[j] = true;
                chain.Add((code & 1) == 0 ? segs[j].B : segs[j].A);
            }
            if (chain.Count >= 4 && Vec2.Dot(chain[0] - chain[^1], chain[0] - chain[^1]) <= tol2 * 4)
            {
                chain.RemoveAt(chain.Count - 1);
                loops.Add([.. chain]);
            }
        }
        return loops;
    }
}
