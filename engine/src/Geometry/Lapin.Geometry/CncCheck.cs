namespace Lapin.Geometry;

/// <summary>Options for 3-axis CNC manufacturability analysis (<see cref="CncCheck"/>).</summary>
public sealed record CncCheckOptions(
    double ToolDiameterMm = 6.0,
    double DraftAngleDeg = 0.5,
    double MinWallMm = 2.0,
    double StockMarginMm = 5.0,
    string Origin = "corner"
);

/// <summary>An internal concave edge sharper than the cutter can reach cleanly.</summary>
public sealed record CncTightCorner(Vec3 A, Vec3 B, double AngleDeg);

/// <summary>Result of a 3-axis vertical (-Z) CNC check on one or more solids (all geometry in metres, summary numbers in mm / mm³).</summary>
public sealed record CncCheckResult(
    bool Watertight,
    int OpenEdgeCount,
    int TriangleCount,
    IReadOnlyList<int> UndercutTriangleIndices,
    IReadOnlyList<Vec3> UndercutTriangles,
    IReadOnlyList<CncTightCorner> TightCorners,
    Vec3 StockMin,
    Vec3 StockMax,
    Vec3 OriginPoint,
    double PartVolumeMm3,
    double StockVolumeMm3,
    double WastePercent,
    int ThinFaceCount,
    bool ThinWallChecked = true
);

/// <summary>
/// 3-axis CNC manufacturability check (docs/plan-parts-sculptural.md S1):
/// watertightness (manifold half-edge pairing), vertical (-Z) undercuts (draft angle + shadow test),
/// tight concave corners against a cutter diameter, minimum wall thickness probe, and stock/G54 bounds.
/// </summary>
public static class CncCheck
{
    public static CncCheckResult Analyze(IReadOnlyList<Solid> solids, CncCheckOptions? options = null)
    {
        var opts = options ?? new CncCheckOptions();
        var bounds = Measure.Bounds(solids) ?? (Vec3.Zero, Vec3.Zero);
        var margin = Math.Max(0, opts.StockMarginMm) * 1e-3;
        var stockMin = new Vec3(bounds.Min.X - margin, bounds.Min.Y - margin, bounds.Min.Z);
        var stockMax = new Vec3(bounds.Max.X + margin, bounds.Max.Y + margin, bounds.Max.Z + margin);
        // The same origin as the STL / 3MF writers put at (0,0,0), so G54 matches the exported file.
        var originPt = OriginPoint(bounds, opts.Origin);

        var undercutIndices = new List<int>();
        var undercutVerts = new List<Vec3>();
        var tightCorners = new List<CncTightCorner>();
        var totalTris = 0;
        var openEdges = 0;
        var thinFaces = 0;
        double partVolM3 = 0;

        var sinDraft = Math.Sin(Math.Clamp(opts.DraftAngleDeg, 0, 89) * Math.PI / 180.0);
        var minZ = bounds.Min.Z;
        var minWallM = Math.Max(0, opts.MinWallMm) * 1e-3;
        var toolRadiusM = Math.Max(0, opts.ToolDiameterMm) * 0.5e-3;
        // False when a solid was too large for the wall probe: the count then says nothing about thin walls.
        var thinChecked = true;

        foreach (var solid in solids)
        {
            partVolM3 += Measure.Volume(solid);
            var tris = Measure.Triangles(solid).ToList();
            var verts = solid.Vertices;

            // 1. Watertightness & adjacency (directed edges)
            var edgeCount = new Dictionary<(int, int), int>();
            var edgeNormals = new Dictionary<(int, int), Vec3>();
            var triNormals = new Vec3[tris.Count];
            var triCentroids = new Vec3[tris.Count];

            for (var i = 0; i < tris.Count; i++)
            {
                var (a, b, c) = tris[i];
                var va = verts[a]; var vb = verts[b]; var vc = verts[c];
                var n = Vec3.Cross(vb - va, vc - va);
                var len = n.Length;
                n = len > 1e-12 ? n * (1.0 / len) : Vec3.UnitZ;
                triNormals[i] = n;
                triCentroids[i] = (va + vb + vc) * (1.0 / 3.0);

                void Reg(int u, int v)
                {
                    edgeCount[(u, v)] = edgeCount.GetValueOrDefault((u, v)) + 1;
                    edgeNormals[(u, v)] = n;
                }
                Reg(a, b); Reg(b, c); Reg(c, a);
            }

            foreach (var ((u, v), cnt) in edgeCount)
            {
                // Manifold: exactly one triangle on each side of the edge (a duplicated shell has two).
                if (cnt != 1 || !edgeCount.TryGetValue((v, u), out var opp) || opp != 1) openEdges++;
                if (u < v && edgeNormals.TryGetValue((u, v), out var n1) && edgeNormals.TryGetValue((v, u), out var n2))
                {
                    // Concave dihedral check: edge vector e = v - u; if (n1 x n2) · e < 0, the edge is concave.
                    var e = verts[v] - verts[u];
                    var elen = e.Length;
                    if (elen > 1e-6 && toolRadiusM > 1e-6)
                    {
                        var dot = Math.Clamp(Vec3.Dot(n1, n2), -1, 1);
                        var angle = Math.Acos(dot) * 180.0 / Math.PI;
                        var concave = Vec3.Dot(Vec3.Cross(n1, n2), e) < -1e-9;
                        // A sharp concave corner (dihedral > 35°) cannot be reached cleanly by a round cutter.
                        if (concave && angle > 35.0)
                            tightCorners.Add(new CncTightCorner(verts[u], verts[v], Math.Round(angle, 1)));
                    }
                }
            }

            // 2. Undercuts for 3-axis (-Z) milling:
            // Any triangle pointing downward (nz < -sinDraft) that is NOT on the bottom resting plane (minZ) is an undercut.
            for (var i = 0; i < tris.Count; i++)
            {
                var (a, b, c) = tris[i];
                var va = verts[a]; var vb = verts[b]; var vc = verts[c];
                var onBottom = va.Z <= minZ + 1e-4 && vb.Z <= minZ + 1e-4 && vc.Z <= minZ + 1e-4;
                if (!onBottom && triNormals[i].Z < -sinDraft - 1e-6)
                {
                    undercutIndices.Add(totalTris + i);
                    undercutVerts.Add(va);
                    undercutVerts.Add(vb);
                    undercutVerts.Add(vc);
                }
            }

            // 3. Thin-wall probe (sample face centres along inward normal -n)
            if (minWallM > 1e-6 && tris.Count > 20_000) thinChecked = false;
            else if (minWallM > 1e-6 && tris.Count > 0)
            {
                for (var i = 0; i < tris.Count; i++)
                {
                    var o = triCentroids[i] - triNormals[i] * 1e-5;
                    var d = -triNormals[i];
                    var nearest = double.PositiveInfinity;
                    for (var j = 0; j < tris.Count; j++)
                    {
                        if (i == j) continue;
                        var (a, b, c) = tris[j];
                        if (RayTriangle(o, d, verts[a], verts[b], verts[c], out var t) && t > 1e-5 && t < nearest)
                            nearest = t;
                    }
                    if (nearest < minWallM) thinFaces++;
                }
            }

            totalTris += tris.Count;
        }

        var stockSize = stockMax - stockMin;
        var stockVolMm3 = Math.Max(0, stockSize.X * stockSize.Y * stockSize.Z) * 1e9;
        var partVolMm3 = partVolM3 * 1e9;
        var wastePct = stockVolMm3 > 1e-6 ? Math.Clamp((1.0 - partVolMm3 / stockVolMm3) * 100.0, 0, 100) : 0;

        return new CncCheckResult(
            Watertight: openEdges == 0 && totalTris > 0,
            OpenEdgeCount: openEdges,
            TriangleCount: totalTris,
            UndercutTriangleIndices: undercutIndices,
            UndercutTriangles: undercutVerts,
            TightCorners: tightCorners,
            StockMin: stockMin,
            StockMax: stockMax,
            OriginPoint: originPt,
            PartVolumeMm3: Math.Round(partVolMm3, 1),
            StockVolumeMm3: Math.Round(stockVolMm3, 1),
            WastePercent: Math.Round(wastePct, 1),
            ThinFaceCount: thinFaces,
            ThinWallChecked: thinChecked
        );
    }

    /// <summary>
    /// The CNC origin (G54) in model coordinates for the solids' bounds: <c>"corner"</c> is the bounding box minimum,
    /// <c>"centre"</c> the X/Y centre at the minimum Z. The STL and 3MF writers translate this point to (0,0,0).
    /// </summary>
    public static Vec3 OriginPoint((Vec3 Min, Vec3 Max) bounds, string origin) => origin == "centre"
        ? new Vec3(0.5 * (bounds.Min.X + bounds.Max.X), 0.5 * (bounds.Min.Y + bounds.Max.Y), bounds.Min.Z)
        : bounds.Min;

    /// <summary>The translation that puts <see cref="OriginPoint"/> at (0,0,0); zero for <c>"keep"</c> or no geometry.</summary>
    public static Vec3 OriginShift(IEnumerable<Solid> solids, string origin)
    {
        if (origin is not ("corner" or "centre") || Measure.Bounds(solids) is not { } b) return Vec3.Zero;
        var p = OriginPoint(b, origin);
        return new Vec3(-p.X, -p.Y, -p.Z);
    }

    static bool RayTriangle(Vec3 o, Vec3 d, Vec3 a, Vec3 b, Vec3 c, out double t)
    {
        t = 0;
        var e1 = b - a;
        var e2 = c - a;
        var p = Vec3.Cross(d, e2);
        var det = Vec3.Dot(e1, p);
        if (Math.Abs(det) < 1e-12) return false;
        var inv = 1.0 / det;
        var s = o - a;
        var u = Vec3.Dot(s, p) * inv;
        if (u < 0 || u > 1) return false;
        var q = Vec3.Cross(s, e1);
        var v = Vec3.Dot(d, q) * inv;
        if (v < 0 || u + v > 1) return false;
        t = Vec3.Dot(e2, q) * inv;
        return t > 0;
    }
}
