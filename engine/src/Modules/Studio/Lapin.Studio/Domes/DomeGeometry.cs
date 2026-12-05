using Lapin.Geometry;

namespace Lapin.Studio;

/// <summary>
/// A dome's shell (docs/plan-studio-domes.md §2): an ellipsoid (a sphere scaled along x, y and z) cut by its base plane z = 0,
/// in the dome's own frame (the base's middle at the origin). A spherical cap, a hemisphere and a half-ellipsoid on a circular
/// or elliptic plan are all this one surface, so every tessellation and both planarizers work on any of them. Convex: a cell
/// made of tangent planes is exact on it.
/// </summary>
public sealed record DomeShell(double A, double B, double C, double Z0)
{
    public static readonly string[] Kinds = ["cap", "hemisphere", "ellipsoid"];

    /// <summary>
    /// The shell of <paramref name="kind"/> over a base <paramref name="span"/> across x and <paramref name="spanY"/> across y
    /// (an elliptic plan when they differ), <paramref name="rise"/> high (a hemisphere's is half its span).
    /// </summary>
    public static (DomeShell? Shell, string? Problem) Of(string kind, double span, double spanY, double rise)
    {
        if (!(span >= 0.5)) return (null, "The dome needs a span of 0.5 m at least.");
        if (!(spanY >= 0.5)) spanY = span;
        switch (kind)
        {
            case "hemisphere":
                return (new DomeShell(span / 2, spanY / 2, span / 2, 0), null);
            case "ellipsoid":
                if (!(rise >= 0.1)) return (null, "The dome needs a rise of 0.1 m at least.");
                return (new DomeShell(span / 2, spanY / 2, rise, 0), null);
            case "cap":
            {
                if (!(rise >= 0.1)) return (null, "The dome needs a rise of 0.1 m at least.");
                if (rise > span * 0.9) return (null, "A spherical cap rises at most 0.9 of its span (a hemisphere rises half of it).");
                // The sphere through the base circle and the apex: R = (s²/4 + h²) / 2h, its centre h − R above the base.
                var r = (span * span / 4 + rise * rise) / (2 * rise);
                return (new DomeShell(r, r * spanY / span, r, rise - r), null);
            }
        }
        return (null, $"„{kind}” is not a shell ({string.Join(", ", Kinds)}).");
    }

    /// <summary>The base plane in the unit sphere's terms: the shell keeps the unit points with z at least this.</summary>
    public double Cut => Math.Clamp(-Z0 / C, -0.999, 0.999);
    public Vec3 World(Vec3 u) => new(A * u.X, B * u.Y, Z0 + C * u.Z);
    public Vec3 Unit(Vec3 p) => new(p.X / A, p.Y / B, (p.Z - Z0) / C);
    public double Rise => Z0 + C;
    /// <summary>The base ellipse's half-axes.</summary>
    public (double X, double Y) BaseRadii => (A * Math.Sqrt(1 - Cut * Cut), B * Math.Sqrt(1 - Cut * Cut));
    public double Size => Math.Max(A, Math.Max(B, C));

    /// <summary>The outward normal at a point of the shell (the gradient of the ellipsoid's equation).</summary>
    public Vec3 Normal(Vec3 p) => new Vec3(p.X / (A * A), p.Y / (B * B), (p.Z - Z0) / (C * C)).Normalized();

    /// <summary>The shell's point a point is taken to (along the ray from the centre in the unit sphere's terms; on a sphere, the nearest).</summary>
    public Vec3 Project(Vec3 p)
    {
        var u = Unit(p);
        return u.Length < 1e-12 ? World(Vec3.UnitZ) : World(u.Normalized());
    }

    /// <summary>How far a point is off the shell (m): positive outside, negative inside.</summary>
    public double Distance(Vec3 p)
    {
        var d = (p - Project(p)).Length;
        return Unit(p).Length >= 1 ? d : -d;
    }

    /// <summary>The unit point at polar angle <paramref name="theta"/> from the apex and azimuth <paramref name="phi"/>.</summary>
    public static Vec3 Polar(double theta, double phi) => new(Math.Sin(theta) * Math.Cos(phi), Math.Sin(theta) * Math.Sin(phi), Math.Cos(theta));
}

/// <summary>A cell of a dome: its stable id (what GlobalIds, picked fills and overrides are kept by) and its corners, outward anticlockwise.</summary>
public sealed record DomeCell(string Id, int[] Loop);

/// <summary>
/// A dome's net: its nodes (in the dome's frame), each with a stable id, and its cells. The members are its edges; a node on the
/// base plane is a support (fixed by the iterative planarizer).
/// </summary>
public sealed class DomeMesh
{
    public List<Vec3> Nodes { get; } = [];
    public List<string> NodeIds { get; } = [];
    public List<DomeCell> Cells { get; } = [];

    public bool OnBase(int node) => Math.Abs(Nodes[node].Z) < 1e-6;

    /// <summary>Every edge once (a &lt; b), with the cells on either side (one: on the base or an open border).</summary>
    public List<(int A, int B, List<int> Cells)> Edges()
    {
        var map = new Dictionary<(int, int), List<int>>();
        var order = new List<(int, int)>();
        for (var c = 0; c < Cells.Count; c++)
        {
            var loop = Cells[c].Loop;
            for (var i = 0; i < loop.Length; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Length]);
                if (a == b) continue;
                var key = a < b ? (a, b) : (b, a);
                if (!map.TryGetValue(key, out var list)) { map[key] = list = []; order.Add(key); }
                if (!list.Contains(c)) list.Add(c);
            }
        }
        return order.Select(k => (k.Item1, k.Item2, map[k])).ToList();
    }

    public IReadOnlyList<Vec3> Corners(DomeCell c) => c.Loop.Select(i => Nodes[i]).ToList();

    /// <summary>
    /// A node, merged with one already within <paramref name="tol"/> (the same corner of two cells worked out twice): its index.
    /// </summary>
    public int Node(Vec3 p, string id, Dictionary<(long, long, long), List<int>> grid, double tol)
    {
        var cell = 10 * tol;
        (long, long, long) K(Vec3 q) => ((long)Math.Floor(q.X / cell), (long)Math.Floor(q.Y / cell), (long)Math.Floor(q.Z / cell));
        var k = K(p);
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                for (var dz = -1; dz <= 1; dz++)
                    if (grid.TryGetValue((k.Item1 + dx, k.Item2 + dy, k.Item3 + dz), out var near))
                        foreach (var i in near)
                            if ((Nodes[i] - p).Length <= tol) return i;
        Nodes.Add(p);
        NodeIds.Add(id);
        if (!grid.TryGetValue(k, out var list)) grid[k] = list = [];
        list.Add(Nodes.Count - 1);
        return Nodes.Count - 1;
    }
}

/// <summary>
/// The planarity of a dome's cells (docs/plan-studio-domes.md §4): how far each cell's corners lie off its own plane (the plane
/// through their centroid across Newell's normal; for a quad, the one halfway between its diagonals), and how far the nodes
/// lie off the shell.
/// </summary>
public static class DomePlanarity
{
    public static (Vec3 Centre, Vec3 Normal) Plane(IReadOnlyList<Vec3> pts)
    {
        var c = pts.Aggregate(Vec3.Zero, (a, p) => a + p) * (1.0 / pts.Count);
        var n = VecMath.NewellNormal(pts);
        return (c, n.Length > 1e-15 ? n.Normalized() : Vec3.UnitZ);
    }

    /// <summary>The farthest a corner lies off the cell's plane (m).</summary>
    public static double Deviation(IReadOnlyList<Vec3> pts)
    {
        if (pts.Count <= 3) return 0;
        var (c, n) = Plane(pts);
        return pts.Max(p => Math.Abs(Vec3.Dot(p - c, n)));
    }

    public static double[] PerCell(DomeMesh mesh) => mesh.Cells.Select(c => Deviation(mesh.Corners(c))).ToArray();

    /// <summary>The farthest any node lies off the shell (m), either side.</summary>
    public static double ShellGap(DomeMesh mesh, DomeShell shell) => mesh.Nodes.Count == 0 ? 0 : mesh.Nodes.Max(p => Math.Abs(shell.Distance(p)));
}

/// <summary>A small deterministic generator (mulberry32), so a seed gives the same tessellation on every machine.</summary>
public sealed class DomeRandom(uint seed)
{
    uint _a = seed == 0 ? 1u : seed;

    public double Next()
    {
        unchecked
        {
            _a += 0x6d2b79f5;
            var t = _a;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + (t ^ (t >> 7)) * (t | 61);
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }

    /// <summary>A number in [0, 1) from a cell's id and a seed alone, so a cell keeps its draw when others come or go.</summary>
    public static double Hash(string id, int seed)
    {
        unchecked
        {
            var h = 2166136261u ^ (uint)seed * 16777619u;
            foreach (var ch in id) h = (h ^ ch) * 16777619u;
            return new DomeRandom(h).Next();
        }
    }
}

/// <summary>
/// The tessellations (docs/plan-studio-domes.md §3): a geodesic net of triangles, ribbed, Schwedler and lamella nets of rings and
/// meridians, and cells grown from seeds (Goldberg, Voronoi, honeycomb) as the faces of the polyhedron the seeds' tangent planes
/// make, which are planar by construction.
/// </summary>
public static class DomeTessellation
{
    public static readonly string[] Kinds = ["geodesic", "goldberg", "ribbed", "schwedler", "lamella", "voronoi", "honeycomb"];

    /// <summary>Whether a tessellation's cells come from seeds (and planarize by tangent planes).</summary>
    public static bool FromSeeds(string kind) => kind is "goldberg" or "voronoi" or "honeycomb";

    /// <summary>Whether its cells are all triangles (planar whatever is done).</summary>
    public static bool Triangles(string kind) => kind is "geodesic" or "schwedler";

    // ------------------------------------------------------------ geodesic

    /// <summary>
    /// The icosahedron with a vertex on top (the dome's axis through a five-fold node), each face cut into
    /// <paramref name="frequency"/>² triangles (class I) and pushed out onto the unit sphere: 10f² + 2 vertices, 30f² edges, 20f² faces.
    /// </summary>
    public static (List<Vec3> Vertices, List<(int A, int B, int C, string Id)> Faces) Icosphere(int frequency)
    {
        var f = Math.Clamp(frequency, 1, 16);
        var h = 1 / Math.Sqrt(5);
        var r = 2 / Math.Sqrt(5);
        var ico = new List<Vec3> { Vec3.UnitZ };
        for (var k = 0; k < 5; k++) ico.Add(new Vec3(r * Math.Cos(2 * Math.PI * k / 5), r * Math.Sin(2 * Math.PI * k / 5), h));
        for (var k = 0; k < 5; k++) ico.Add(new Vec3(r * Math.Cos(2 * Math.PI * (k + 0.5) / 5), r * Math.Sin(2 * Math.PI * (k + 0.5) / 5), -h));
        ico.Add(new Vec3(0, 0, -1));
        int U(int k) => 1 + (k % 5);
        int L(int k) => 6 + (k % 5);
        var faces = new List<(int, int, int)>();
        for (var k = 0; k < 5; k++) faces.Add((0, U(k), U(k + 1)));
        for (var k = 0; k < 5; k++) { faces.Add((U(k), L(k), U(k + 1))); faces.Add((U(k + 1), L(k), L(k + 1))); }
        for (var k = 0; k < 5; k++) faces.Add((11, L(k + 1), L(k)));

        var verts = new List<Vec3>();
        var index = new Dictionary<(long, long, long), int>();
        int V(Vec3 p)
        {
            var n = p.Normalized();
            var key = ((long)Math.Round(n.X * 1e9), (long)Math.Round(n.Y * 1e9), (long)Math.Round(n.Z * 1e9));
            if (index.TryGetValue(key, out var i)) return i;
            verts.Add(n);
            return index[key] = verts.Count - 1;
        }
        var tris = new List<(int, int, int, string)>();
        for (var fi = 0; fi < faces.Count; fi++)
        {
            var (a, b, c) = (ico[faces[fi].Item1], ico[faces[fi].Item2], ico[faces[fi].Item3]);
            int P(int i, int j) => V(a + (b - a) * ((double)i / f) + (c - a) * ((double)j / f));
            var n = 0;
            for (var i = 0; i < f; i++)
                for (var j = 0; i + j < f; j++)
                {
                    tris.Add((P(i, j), P(i + 1, j), P(i, j + 1), $"g{fi}.{n++}"));
                    if (i + j < f - 1) tris.Add((P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), $"g{fi}.{n++}"));
                }
        }
        return (verts, tris);
    }

    /// <summary>
    /// A geodesic dome: the icosphere's triangles reaching above the base, the nodes below it slid up their meridian onto the base
    /// ring (the base is level, every node stays on the shell). 2V and 4V hemispheres are cut at their equator as they are; an odd
    /// frequency's lowest row is stretched down to the base.
    /// </summary>
    public static DomeMesh Geodesic(DomeShell shell, int frequency)
    {
        var (verts, faces) = Icosphere(frequency);
        var cut = shell.Cut;
        // Every triangle reaching above the base: the row the base passes through is kept whole (its lowest nodes then slid up).
        var kept = faces.Where(t => Math.Max(verts[t.A].Z, Math.Max(verts[t.B].Z, verts[t.C].Z)) > cut + 1e-9).ToList();
        var count = new Dictionary<(int, int), int>();
        foreach (var t in kept)
            foreach (var (a, b) in new[] { (t.A, t.B), (t.B, t.C), (t.C, t.A) })
            {
                var k = a < b ? (a, b) : (b, a);
                count[k] = count.GetValueOrDefault(k) + 1;
            }
        var border = count.Where(kv => kv.Value == 1).SelectMany(kv => new[] { kv.Key.Item1, kv.Key.Item2 }).ToHashSet();
        var ring = Math.Sqrt(1 - cut * cut);
        Vec3 Placed(int i)
        {
            var u = verts[i];
            if (u.Z >= cut && !(border.Contains(i) && u.Z < cut + 1e-9)) return u;
            var phi = Math.Atan2(u.Y, u.X);
            return new Vec3(ring * Math.Cos(phi), ring * Math.Sin(phi), cut);
        }
        var mesh = new DomeMesh();
        var map = new Dictionary<int, int>();
        int N(int i)
        {
            if (map.TryGetValue(i, out var n)) return n;
            var w = shell.World(Placed(i));
            mesh.Nodes.Add(new Vec3(w.X, w.Y, Math.Abs(w.Z) < 1e-9 ? 0 : w.Z));
            mesh.NodeIds.Add($"n{i}");
            return map[i] = mesh.Nodes.Count - 1;
        }
        foreach (var t in kept)
        {
            var loop = new[] { N(t.A), N(t.B), N(t.C) };
            // A triangle lying flat on the base (three nodes slid onto the ring) is no part of the shell.
            if (loop.All(mesh.OnBase)) continue;
            mesh.Cells.Add(new DomeCell(t.Id, loop));
        }
        return Oriented(mesh, shell);
    }

    // ------------------------------------------------------------ rings and meridians

    /// <summary>
    /// Ribbed (quads between meridians and rings, triangles round the apex), Schwedler (each quad halved by a diagonal) and lamella
    /// (diamonds: each ring turned half a bay from the one below, triangles at the base and round the apex).
    /// </summary>
    public static DomeMesh Rings(DomeShell shell, string kind, int meridians, int rings)
    {
        var m = Math.Clamp(meridians, 3, 96);
        var lamella = kind == "lamella";
        var r = Math.Clamp(rings, lamella ? 2 : 1, 48);
        var thetaMax = Math.Acos(shell.Cut);
        var mesh = new DomeMesh();
        // Ring k (0 the base) of m nodes; the apex above the last.
        var nodes = new int[r, m];
        for (var k = 0; k < r; k++)
        {
            var theta = thetaMax * (1 - (double)k / r);
            for (var i = 0; i < m; i++)
            {
                var phi = 2 * Math.PI * (i + (lamella && k % 2 == 1 ? 0.5 : 0)) / m;
                var w = shell.World(DomeShell.Polar(theta, phi));
                mesh.Nodes.Add(k == 0 ? new Vec3(w.X, w.Y, 0) : w);
                mesh.NodeIds.Add($"r{k}.{i}");
                nodes[k, i] = mesh.Nodes.Count - 1;
            }
        }
        mesh.Nodes.Add(shell.World(Vec3.UnitZ));
        mesh.NodeIds.Add("apex");
        var apex = mesh.Nodes.Count - 1;
        int Nd(int k, int i) => nodes[k, ((i % m) + m) % m];
        if (!lamella)
        {
            for (var k = 0; k + 1 < r; k++)
                for (var i = 0; i < m; i++)
                {
                    var (a, b, c, d) = (Nd(k, i), Nd(k, i + 1), Nd(k + 1, i + 1), Nd(k + 1, i));
                    if (kind == "schwedler")
                    {
                        mesh.Cells.Add(new DomeCell($"q{k}.{i}a", [a, b, c]));
                        mesh.Cells.Add(new DomeCell($"q{k}.{i}b", [a, c, d]));
                    }
                    else mesh.Cells.Add(new DomeCell($"q{k}.{i}", [a, b, c, d]));
                }
        }
        else
        {
            // Ring k+1's node j stands between ring k's nodes j − (k odd ? 0 : 1)… so a diamond from (k, i) is (k, i), (k+1, i+s), (k+2, i), (k+1, i+s−1).
            int S(int k) => k % 2 == 1 ? 1 : 0;
            for (var i = 0; i < m; i++) mesh.Cells.Add(new DomeCell($"b{i}", [Nd(0, i), Nd(0, i + 1), Nd(1, i + S(0))]));
            for (var k = 0; k + 2 < r; k++)
                for (var i = 0; i < m; i++)
                    mesh.Cells.Add(new DomeCell($"d{k}.{i}", [Nd(k, i), Nd(k + 1, i + S(k)), Nd(k + 2, i), Nd(k + 1, i + S(k) - 1)]));
            if (r >= 2)
                for (var i = 0; i < m; i++)
                    mesh.Cells.Add(new DomeCell($"t{i}", [Nd(r - 2, i + 1 - S(r - 2)), Nd(r - 1, i + 1), Nd(r - 1, i)]));
        }
        for (var i = 0; i < m; i++) mesh.Cells.Add(new DomeCell($"a{i}", [Nd(r - 1, i), Nd(r - 1, i + 1), apex]));
        return Oriented(mesh, shell);
    }

    // ------------------------------------------------------------ seeds

    /// <summary>Goldberg (the geodesic net's dual): a seed at each node of the geodesic dome, a hexagon (a pentagon at the twelve) round each.</summary>
    public static (List<Vec3> Seeds, List<string> Ids) GoldbergSeeds(DomeShell shell, int frequency)
    {
        var (verts, _) = Icosphere(frequency);
        var cut = shell.Cut;
        var seeds = new List<Vec3>();
        var ids = new List<string>();
        for (var i = 0; i < verts.Count; i++)
        {
            if (verts[i].Z < cut + 1e-6) continue;
            seeds.Add(shell.World(verts[i]));
            ids.Add($"h{i}");
        }
        return (seeds, ids);
    }

    /// <summary>
    /// <paramref name="count"/> seeds spread over the shell by dart throwing (seeded, so the same every time), denser at the base
    /// (<paramref name="gradient"/> &gt; 0) or the top (&lt; 0), then <paramref name="relax"/> passes of Lloyd's step (each seed to its
    /// cell's centroid on the shell) for even cells.
    /// </summary>
    public static (List<Vec3> Seeds, List<string> Ids) VoronoiSeeds(DomeShell shell, int count, int seed, int relax, double gradient)
    {
        var n = Math.Clamp(count, 4, 1500);
        var g = Math.Clamp(gradient, -0.9, 0.9);
        var cut = shell.Cut;
        var rnd = new DomeRandom((uint)seed);
        var area = 2 * Math.PI * (1 - cut) * (shell.A * shell.B + shell.B * shell.C + shell.C * shell.A) / 3;
        var minDist = 0.6 * Math.Sqrt(area / n);
        var seeds = new List<Vec3>();
        var failures = 0;
        for (var guard = 0; seeds.Count < n && guard < n * 400; guard++)
        {
            var t = rnd.Next();
            if (rnd.Next() * (1 + Math.Abs(g)) > 1 + g * (1 - 2 * t)) continue;
            var z = cut + (1 - cut) * t;
            var phi = 2 * Math.PI * rnd.Next();
            var s = Math.Sqrt(Math.Max(0, 1 - z * z));
            var p = shell.World(new Vec3(s * Math.Cos(phi), s * Math.Sin(phi), z));
            if (seeds.Any(q => (p - q).Length < minDist))
            {
                if (++failures > 60) { minDist *= 0.8; failures = 0; }
                continue;
            }
            seeds.Add(p);
            failures = 0;
        }
        for (var pass = 0; pass < Math.Clamp(relax, 0, 50); pass++)
        {
            var cells = TangentPolygons(shell, seeds, null);
            for (var i = 0; i < seeds.Count; i++)
            {
                if (cells[i] is not { Count: >= 3 } poly) continue;
                var c = Centroid(poly);
                var u = shell.Unit(shell.Project(c));
                // Kept off the base so its cell stays a cell of the shell, not a sliver under the ring.
                var floor = cut + 0.02 * (1 - cut);
                if (u.Z < floor)
                {
                    var phi = Math.Atan2(u.Y, u.X);
                    var s = Math.Sqrt(1 - floor * floor);
                    u = new Vec3(s * Math.Cos(phi), s * Math.Sin(phi), floor);
                }
                seeds[i] = shell.World(u);
            }
        }
        return (seeds, Enumerable.Range(0, seeds.Count).Select(i => $"v{i}").ToList());
    }

    /// <summary>
    /// A honeycomb: seeds on a triangular lattice <paramref name="size"/> apart, laid over the shell as its arcs run (the lattice's
    /// distance from the middle is the arc from the apex, so the flanks are seeded as densely as the top); ids by lattice place.
    /// </summary>
    public static (List<Vec3> Seeds, List<string> Ids) HoneycombSeeds(DomeShell shell, double size)
    {
        var mean = (shell.A + shell.B + shell.C) / 3;
        var s = Math.Max(0.1, size) / mean;
        var thetaMax = Math.Acos(shell.Cut);
        var reach = thetaMax - s / 3;
        var seeds = new List<Vec3>();
        var ids = new List<string>();
        if (reach <= 0) return (seeds, ids);
        var jn = (int)Math.Ceiling(reach / (s * Math.Sqrt(3) / 2)) + 1;
        var inn = (int)Math.Ceiling(reach / s) + jn;
        for (var j = -jn; j <= jn; j++)
            for (var i = -inn; i <= inn; i++)
            {
                var x = s * (i + j / 2.0);
                var y = s * j * Math.Sqrt(3) / 2;
                var theta = Math.Sqrt(x * x + y * y);
                if (theta > reach) continue;
                seeds.Add(shell.World(DomeShell.Polar(theta, Math.Atan2(y, x))));
                ids.Add($"c{i}.{j}");
            }
        return (seeds, ids);
    }

    // ------------------------------------------------------------ tangent planes

    /// <summary>
    /// Each seed's cell: the polygon on its tangent plane (moved in by its <paramref name="offsets"/>) that the other seeds'
    /// tangent planes and the base plane leave, the faces of the convex polyhedron those planes bound. Planar by construction.
    /// </summary>
    public static List<List<Vec3>?> TangentPolygons(DomeShell shell, IReadOnlyList<Vec3> seeds, IReadOnlyList<double>? offsets)
    {
        var n = seeds.Count;
        var normals = seeds.Select(shell.Normal).ToArray();
        var points = seeds.Select((p, i) => p - normals[i] * (offsets?[i] ?? 0)).ToArray();
        var d = points.Select((q, i) => Vec3.Dot(normals[i], q)).ToArray();
        var big = shell.Size * 4;
        var result = new List<List<Vec3>?>(n);
        for (var i = 0; i < n; i++)
        {
            var (u, v) = VecMath.PlaneBasis(normals[i]);
            var q = points[i];
            var poly = new List<Vec3> { q - u * big - v * big, q + u * big - v * big, q + u * big + v * big, q - u * big + v * big };
            if (Vec3.Dot(VecMath.NewellNormal(poly), normals[i]) < 0) poly.Reverse();
            // Nearest first: the polygon shrinks fast, and later planes rarely cut it.
            foreach (var j in Enumerable.Range(0, n).Where(j => j != i).OrderBy(j => (seeds[j] - seeds[i]).Length))
            {
                poly = Clip(poly, normals[j], d[j]);
                if (poly.Count < 3) break;
            }
            if (poly.Count >= 3) poly = Clip(poly, -Vec3.UnitZ, 0);
            result.Add(poly.Count >= 3 ? poly : null);
        }
        return result;
    }

    /// <summary>
    /// The seeds' cells as a dome: their corners merged into shared nodes (within a micrometre), each node named by the cells that
    /// meet at it. <paramref name="balanced"/>: each plane moved in by half its cell's gap off the shell, so the polyhedron
    /// straddles the shell instead of lying wholly outside it.
    /// </summary>
    public static DomeMesh Tangent(DomeShell shell, IReadOnlyList<Vec3> seeds, IReadOnlyList<string> ids, bool balanced)
    {
        var polys = TangentPolygons(shell, seeds, null);
        if (balanced)
        {
            var offsets = polys.Select(p => p == null ? 0 : Math.Max(0, p.Max(shell.Distance)) / 2).ToArray();
            polys = TangentPolygons(shell, seeds, offsets);
        }
        var mesh = new DomeMesh();
        var grid = new Dictionary<(long, long, long), List<int>>();
        // The corners first, named after the cells sharing them.
        var corners = new List<int[]?>();
        for (var i = 0; i < polys.Count; i++)
        {
            if (polys[i] is not { } poly) { corners.Add(null); continue; }
            corners.Add(poly.Select(p => mesh.Node(new Vec3(p.X, p.Y, Math.Abs(p.Z) < 1e-9 ? 0 : p.Z), "", grid, 1e-6)).ToArray());
        }
        var meeting = new Dictionary<int, SortedSet<string>>();
        for (var i = 0; i < polys.Count; i++)
        {
            if (corners[i] is not { } loop) continue;
            var clean = new List<int>();
            foreach (var k in loop) if (clean.Count == 0 || clean[^1] != k) clean.Add(k);
            while (clean.Count > 1 && clean[0] == clean[^1]) clean.RemoveAt(clean.Count - 1);
            if (clean.Distinct().Count() < 3) continue;
            mesh.Cells.Add(new DomeCell(ids[i], [.. clean]));
            foreach (var k in clean)
            {
                if (!meeting.TryGetValue(k, out var set)) meeting[k] = set = new SortedSet<string>(StringComparer.Ordinal);
                set.Add(ids[i]);
            }
        }
        for (var k = 0; k < mesh.Nodes.Count; k++)
            mesh.NodeIds[k] = meeting.TryGetValue(k, out var set) ? string.Join("+", set) + (mesh.OnBase(k) ? "+base" : "") : $"x{k}";
        return Oriented(mesh, shell);
    }

    /// <summary>The part of <paramref name="poly"/> where n·x ≤ d.</summary>
    static List<Vec3> Clip(List<Vec3> poly, Vec3 n, double d)
    {
        var o = new List<Vec3>(poly.Count + 2);
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            var (sa, sb) = (d - Vec3.Dot(n, a), d - Vec3.Dot(n, b));
            if (sa >= 0) o.Add(a);
            if ((sa >= 0) != (sb >= 0)) o.Add(a + (b - a) * (sa / (sa - sb)));
        }
        return o;
    }

    /// <summary>A planar polygon's area centroid.</summary>
    public static Vec3 Centroid(IReadOnlyList<Vec3> poly)
    {
        var o = poly[0];
        var (sum, w) = (Vec3.Zero, 0.0);
        for (var i = 1; i + 1 < poly.Count; i++)
        {
            var a = Vec3.Cross(poly[i] - o, poly[i + 1] - o).Length / 2;
            sum += (o + poly[i] + poly[i + 1]) * (a / 3);
            w += a;
        }
        return w > 1e-15 ? sum * (1 / w) : poly.Aggregate(Vec3.Zero, (s, p) => s + p) * (1.0 / poly.Count);
    }

    /// <summary>Every cell turned to run anticlockwise seen from outside.</summary>
    static DomeMesh Oriented(DomeMesh mesh, DomeShell shell)
    {
        for (var c = 0; c < mesh.Cells.Count; c++)
        {
            var pts = mesh.Corners(mesh.Cells[c]);
            var centre = pts.Aggregate(Vec3.Zero, (a, p) => a + p) * (1.0 / pts.Count);
            if (Vec3.Dot(VecMath.NewellNormal(pts), shell.Normal(shell.Project(centre))) < 0)
                mesh.Cells[c] = mesh.Cells[c] with { Loop = [.. mesh.Cells[c].Loop.Reverse()] };
        }
        return mesh;
    }

    /// <summary>The cells' corners taken onto the shell (each node along its ray): the net as it lies on the curved shell, its cells no longer planar.</summary>
    public static DomeMesh OnShell(DomeMesh mesh, DomeShell shell)
    {
        var o = new DomeMesh();
        foreach (var (p, i) in mesh.Nodes.Select((p, i) => (p, i)))
        {
            var q = mesh.OnBase(i) ? BaseRing(shell, p) : shell.Project(p);
            o.Nodes.Add(q);
            o.NodeIds.Add(mesh.NodeIds[i]);
        }
        o.Cells.AddRange(mesh.Cells);
        return o;
    }

    /// <summary>A point of the base plane taken to the base ellipse along its ray from the middle.</summary>
    public static Vec3 BaseRing(DomeShell shell, Vec3 p)
    {
        var (rx, ry) = shell.BaseRadii;
        var phi = Math.Atan2(p.Y / ry, p.X / rx);
        return new Vec3(rx * Math.Cos(phi), ry * Math.Sin(phi), 0);
    }
}

/// <summary>
/// The general planarizer (docs/plan-studio-domes.md §4.2), after the projection solvers (ShapeOp, Kangaroo): each cell's corners
/// projected onto its plane, each node moved to the weighted mean of its projections and of its nearest point on the shell
/// (<c>closeness</c>), the base nodes held; repeated until every cell is within the tolerance. When the shell and planarity pull
/// against each other past a while, closeness is halved, so the result is planar first and as close to the shell as that allows.
/// </summary>
public static class DomePlanarizer
{
    public sealed record Result(double Before, double After, double ShellGap, int Iterations, bool Converged);

    public static Result Run(DomeMesh mesh, DomeShell shell, double tolerance, double closeness, int maxIterations = 6000)
    {
        var before = DomePlanarity.PerCell(mesh).DefaultIfEmpty(0).Max();
        var tol = Math.Max(1e-6, tolerance);
        var lambda = Math.Clamp(closeness, 0, 1);
        var n = mesh.Nodes.Count;
        var fixedNode = Enumerable.Range(0, n).Select(mesh.OnBase).ToArray();
        var polys = mesh.Cells.Where(c => c.Loop.Length >= 4).ToList();
        var sum = new Vec3[n];
        var weight = new double[n];
        var iteration = 0;
        var worst = before;
        for (; iteration < maxIterations && worst > tol * 0.9; iteration++)
        {
            Array.Clear(sum);
            Array.Clear(weight);
            foreach (var c in polys)
            {
                var pts = mesh.Corners(c);
                var (centre, normal) = DomePlanarity.Plane(pts);
                for (var k = 0; k < c.Loop.Length; k++)
                {
                    var p = pts[k];
                    sum[c.Loop[k]] += p - normal * Vec3.Dot(p - centre, normal);
                    weight[c.Loop[k]] += 1;
                }
            }
            for (var i = 0; i < n; i++)
            {
                if (fixedNode[i] || weight[i] == 0) continue;
                var p = mesh.Nodes[i];
                var target = (sum[i] + shell.Project(p) * (lambda * weight[i])) * (1 / (weight[i] * (1 + lambda)));
                mesh.Nodes[i] = target;
            }
            if (iteration % 10 == 9) worst = polys.Count == 0 ? 0 : polys.Max(c => DomePlanarity.Deviation(mesh.Corners(c)));
            if (iteration > 0 && iteration % 400 == 0) lambda /= 2;
        }
        var after = DomePlanarity.PerCell(mesh).DefaultIfEmpty(0).Max();
        return new Result(before, after, DomePlanarity.ShellGap(mesh, shell), iteration, after <= tol);
    }
}
