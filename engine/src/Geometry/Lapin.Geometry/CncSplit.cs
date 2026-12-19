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
        var pins = new List<(Vec3 Centre, Solid Hole)>();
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
                        pins.Add((c, CylinderAlong(c, new Vec3(1, 0, 0), pinR, pinD)));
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
                        pins.Add((c, CylinderAlong(c, new Vec3(0, 1, 0), pinR, pinD)));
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
                        pins.Add((c, CylinderAlong(c, Vec3.UnitZ, pinR, pinD)));
                    }
                }
            }
        }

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

            // Subtract nearby alignment pin cylinders
            var localPins = new List<Vec3>();
            var pinSolids = new List<Solid>();
            foreach (var (c, h) in pins)
            {
                if (c.X >= bMin.X - pinD && c.X <= bMax.X + pinD &&
                    c.Y >= bMin.Y - pinD && c.Y <= bMax.Y + pinD &&
                    c.Z >= bMin.Z - pinD && c.Z <= bMax.Z + pinD)
                {
                    localPins.Add(c);
                    pinSolids.Add(h);
                }
            }
            if (pinSolids.Count > 0 && difference(piece, pinSolids) is { } drilled)
                piece = drilled;

            tiles.Add(new CncTile($"Tile_{ix + 1}_{iy + 1}_{iz + 1}", ix, iy, iz, piece, localPins));
        }
        return tiles;
    }

    /// <summary>
    /// Slice <paramref name="solid"/> horizontally into 2.5D CNC sheet layers of <paramref name="sheetThickness"/> (metres).
    /// Extracts closed 2D polylines at each layer's mid-plane by intersecting triangles with z = const and chaining segments.
    /// </summary>
    public static List<CncLayer> SliceLayers(Solid solid, double sheetThickness, double pinDiameter = 0.006)
    {
        var bounds = Measure.Bounds(solid);
        if (bounds == null || sheetThickness <= 1e-4) return [];
        var (min, max) = bounds.Value;
        var count = Math.Clamp((int)Math.Ceiling((max.Z - min.Z) / sheetThickness), 1, 200);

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

            // Place 2 alignment pin points inside the largest loop's bounding box centre band
            var pins = new List<Vec2>();
            if (pinDiameter > 1e-4)
            {
                var main = loops.OrderByDescending(l => Math.Abs(Polygon2.SignedArea(l))).First();
                var minX = main.Min(q => q.X); var maxX = main.Max(q => q.X);
                var minY = main.Min(q => q.Y); var maxY = main.Max(q => q.Y);
                var cy = 0.5 * (minY + maxY);
                if (maxX - minX > pinDiameter * 4)
                {
                    pins.Add(new Vec2(minX + 0.3 * (maxX - minX), cy));
                    pins.Add(new Vec2(minX + 0.7 * (maxX - minX), cy));
                }
            }
            layers.Add(new CncLayer(idx + 1, z, sheetThickness, loops, pins));
        }
        return layers;
    }

    /// <summary>Export sliced 2.5D CNC layers laid out side by side as a clean R12-compatible DXF (millimetres).</summary>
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
                Pair(0, "LWPOLYLINE");
                Pair(8, $"LAYER_{layer.Index:D2}_CUT");
                Pair(90, loop.Length.ToString(CultureInfo.InvariantCulture));
                Pair(70, "1"); // closed
                foreach (var p in loop)
                {
                    Pair(10, F(p.X * 1000.0 + shiftX));
                    Pair(20, F(p.Y * 1000.0 + shiftY));
                }
            }
            foreach (var pin in layer.PinPoints)
            {
                Pair(0, "CIRCLE");
                Pair(8, $"LAYER_{layer.Index:D2}_PINS");
                Pair(10, F(pin.X * 1000.0 + shiftX));
                Pair(20, F(pin.Y * 1000.0 + shiftY));
                Pair(40, F(pinR));
            }
            cursorX += (maxX - minX) + gapMm;
        }
        Pair(0, "ENDSEC"); Pair(0, "EOF");
        return sb.ToString();
    }

    internal static List<Vec2[]> ChainSegments(List<(Vec2 A, Vec2 B)> segs, double tol)
    {
        var used = new bool[segs.Count];
        var loops = new List<Vec2[]>();
        var tol2 = tol * tol;

        for (var i = 0; i < segs.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var chain = new List<Vec2> { segs[i].A, segs[i].B };

            var grew = true;
            while (grew)
            {
                grew = false;
                var tail = chain[^1];
                for (var j = 0; j < segs.Count; j++)
                {
                    if (used[j]) continue;
                    var (a, b) = segs[j];
                    if (Vec2.Dot(a - tail, a - tail) <= tol2) { used[j] = true; chain.Add(b); grew = true; break; }
                    if (Vec2.Dot(b - tail, b - tail) <= tol2) { used[j] = true; chain.Add(a); grew = true; break; }
                }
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
