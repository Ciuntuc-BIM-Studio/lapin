using Lapin.Geometry;

namespace Lapin.Ifc;

/// <summary>
/// IFC4's advanced B-rep: faces on surfaces (planes, cylinders, cones,
/// spheres, NURBS) bounded by loops of edges on curves (lines, circles,
/// NURBS). An edge is sampled the same way from both faces it bounds, so the
/// faces meet and the body closes into a solid. A plane is its polygon; a
/// surface of revolution is triangulated unrolled (angle, height), so a
/// cylinder's seam is just an edge; a NURBS face on its natural boundary is a
/// grid over its domain, else its boundary triangulated.
/// </summary>
public sealed partial class IfcModel
{
    /// <summary>A representation item of the file (a B-rep, an extrusion…) as triangles in its own coordinates (no placement), or null when it is not one Lapin reads.</summary>
    public MeshBuilder? ItemMesh(int id) => File.Get(new StepRef(id)) is { } s ? Solid(s) : null;

    /// <summary>An IfcAxis2Placement of the file as a transform (its origin in metres), the identity when there is none.</summary>
    public Xf Axis2Placement(int id) => Axis2(new StepRef(id));

    /// <summary>
    /// An advanced B-rep's faces, its curves laid by the chord rule for its size (<see cref="Chords.ForBody"/>): a body under
    /// 100 mm across its smallest side strays at most 1/100 of it, so a leaf or a pin keeps its volume; a larger one is as before.
    /// </summary>
    MeshBuilder AdvancedBody(IEnumerable<StepEntity> faces)
    {
        var all = faces as IReadOnlyList<StepEntity> ?? [.. faces];
        using (Chords.ForBody(SmallestExtent(all))) return AdvancedFaces(all);
    }

    /// <summary>
    /// The smallest side of the box holding a body's faces (m), read without laying a curve: its vertices, its curves' control points
    /// (a circle's or an ellipse's whole box), its NURBS surfaces' control points (their hull holds the surface) and a sphere's or a
    /// torus' box. Each overreaches its face if anything, so a body is never taken for smaller than it is; infinity when nothing is read.
    /// </summary>
    double SmallestExtent(IReadOnlyList<StepEntity> faces)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
        void Add(Vec3 p)
        {
            x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); z0 = Math.Min(z0, p.Z);
            x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); z1 = Math.Max(z1, p.Z);
        }
        void Box(Xf xf, double rx, double ry, double rz)
        {
            for (var i = -1; i <= 1; i += 2)
                for (var j = -1; j <= 1; j += 2)
                    for (var k = -1; k <= 1; k += 2)
                        Add(xf.O + xf.X * (rx * i) + xf.Y * (ry * j) + xf.Z * (rz * k));
        }
        var seen = new HashSet<int>();
        foreach (var f in faces)
        {
            if (f.Type != "IFCADVANCEDFACE" && f.Type != "IFCFACE" && f.Type != "IFCFACESURFACE") continue;
            foreach (var b in Items(f[0]))
            {
                if (File.Get(b[0]) is not { } loop) continue;
                if (loop.Type == "IFCPOLYLOOP") { foreach (var r in Refs(loop[0])) Add(Point(new StepRef(r))); continue; }
                if (loop.Type != "IFCEDGELOOP") continue;
                foreach (var oe in Items(loop[0]))
                {
                    var edge = oe.Type == "IFCORIENTEDEDGE" ? File.Get(oe[2]) : oe;
                    if (edge == null || !seen.Add(edge.Id)) continue;
                    Add(Point(File.Get(edge[0])?[0]));
                    Add(Point(File.Get(edge[1])?[0]));
                    var curve = File.Get(edge[2]);
                    switch (curve?.Type)
                    {
                        case "IFCCIRCLE" or "IFCELLIPSE":
                        {
                            double rx = Num(curve[1]) * _len, ry = curve.Type == "IFCELLIPSE" ? Num(curve[2]) * _len : rx;
                            Box(Axis2(curve[0]), rx, ry, 0);
                            break;
                        }
                        case "IFCBSPLINECURVEWITHKNOTS" or "IFCRATIONALBSPLINECURVEWITHKNOTS":
                            foreach (var r in Refs(curve[1])) Add(Point(new StepRef(r)));
                            break;
                        case "IFCPOLYLINE":
                            foreach (var r in Refs(curve[0])) Add(Point(new StepRef(r)));
                            break;
                    }
                }
            }
            if (f.Type == "IFCFACE" || File.Get(f[1]) is not { } surface) continue;
            switch (surface.Type)
            {
                case "IFCBSPLINESURFACEWITHKNOTS" or "IFCRATIONALBSPLINESURFACEWITHKNOTS":
                    if (surface[2] is List<object?> rows)
                        foreach (var row in rows.OfType<List<object?>>())
                            foreach (var r in row.OfType<StepRef>()) Add(Point(r));
                    break;
                case "IFCSPHERICALSURFACE":
                {
                    var r = Num(surface[1]) * _len;
                    Box(Axis2(surface[0]), r, r, r);
                    break;
                }
                case "IFCTOROIDALSURFACE":
                {
                    double major = Num(surface[1]) * _len, minor = Num(surface[2]) * _len;
                    Box(Axis2(surface[0]), major + minor, major + minor, minor);
                    break;
                }
            }
        }
        if (x0 > x1) return double.PositiveInfinity;
        return Math.Min(x1 - x0, Math.Min(y1 - y0, z1 - z0));
    }

    MeshBuilder AdvancedFaces(IEnumerable<StepEntity> faces)
    {
        var m = new MeshBuilder();
        foreach (var f in faces)
        {
            var bounds = Items(f[0]);
            var surface = File.Get(f[1]);
            var sameSense = (f[2] as StepEnum)?.Value != "F";
            if (surface == null) { m.Append(Faces([f])); continue; }
            var loops = bounds.Select(b =>
            {
                var pts = Loop(File.Get(b[0]));
                if ((b[1] as StepEnum)?.Value == "F") pts.Reverse();
                return pts;
            }).Where(l => l.Count >= 2).ToList();
            var outer = bounds.FindIndex(b => b.Type == "IFCFACEOUTERBOUND");
            if (outer > 0) (loops[0], loops[outer]) = (loops[outer], loops[0]);
            // ISO 10303-42 (IFC4 alike): a face faces the way its surface's normal does, the other way when its same_sense is false.
            // A surface's own triangles face its normal (a plane's axis, a cylinder's or sphere's outside, a NURBS grid's u × v), so
            // they are turned when the face's sense is false. A face drawn flat by its loops (one on a surface not read as itself)
            // faces as its outer loop goes, already the face's own way: its sense is not applied again.
            MeshBuilder? face = null;
            var bySurface = true;
            switch (surface.Type)
            {
                case "IFCBSPLINESURFACEWITHKNOTS" or "IFCRATIONALBSPLINESURFACEWITHKNOTS":
                    if (loops.Count > 0 && Spline.Of(this, surface) is { } sp)
                    {
                        // Meshed from its loops on the patch; a patch bounded by its own sides that will not map so (closing to a
                        // point both ways) is a grid with its sides' points.
                        face = Mapped(loops, sp.PolesInU ? new Swapped(sp) : sp, sameSense) ?? NaturalGrid(loops, sp);
                    }
                    if (face == null && loops.Count <= 1) face = SplineGrid(surface);
                    break;
                case "IFCSPHERICALSURFACE" or "IFCTOROIDALSURFACE":
                    face = RoundOf(surface) is { } round ? Mapped(loops, round, sameSense) : null;
                    face ??= Doubly(loops, surface);
                    break;
                case "IFCCYLINDRICALSURFACE" or "IFCCONICALSURFACE":
                    face = Mapped(loops, TurnedOf(surface, loops), sameSense) ?? Unrolled(loops, Axis2(surface[0]));
                    break;
                case "IFCSURFACEOFREVOLUTION": face = Unrolled(loops, Axis2(surface[0])); break;
                case "IFCPLANE": face = Planar(loops, Axis2(surface[0]).Z); break;
            }
            if (face == null) { face = Planar(loops); bySurface = false; }
            if (bySurface && !sameSense) face.T.ReverseInPlace();
            m.Append(face);
        }
        return m;
    }

    Round? RoundOf(StepEntity surface)
    {
        var sphere = surface.Type == "IFCSPHERICALSURFACE";
        double major = Num(surface[1]) * _len, minor = sphere ? major : Num(surface[2]) * _len;
        return major > 1e-9 && minor > 1e-9 ? new Round(Axis2(surface[0]), major, minor, sphere) : null;
    }

    /// <summary>A cylinder or a cone (ISO 10303-42: its radius at its placement, a cone's semi-angle), its angle scaled by the loops' reach from its axis.</summary>
    Turned TurnedOf(StepEntity surface, List<List<Vec3>> loops)
    {
        var frame = Axis2(surface[0]);
        var r0 = Num(surface[1]) * _len;
        var slope = surface.Type == "IFCCONICALSURFACE" ? Math.Tan(Num(surface[2]) * _angle) : 0;
        var reach = loops.SelectMany(l => l).Select(p => Radial(p, frame).Length).DefaultIfEmpty(r0).Max();
        return new Turned(frame, r0, slope, Math.Max(reach, r0));
    }

    /// <summary>
    /// A flat face from its loops: wound about <paramref name="normal"/> (a plane's own, so the face faces its surface whichever way
    /// its loops go), else about its outer loop's.
    /// </summary>
    static MeshBuilder Planar(List<List<Vec3>> loops, Vec3? normal = null)
    {
        var m = new MeshBuilder();
        if (loops.Count == 0 || loops[0].Count < 3) return m;
        var idx = loops.Select(l => l.Select(m.Add).ToArray()).ToList();
        if (normal is { } n && n.Length > 1e-12)
            m.T.AddRange(Triangulator.Face(m.V, idx[0], [.. idx.Skip(1).Where(h => h.Length >= 3)], n.Normalized()));
        else m.Polygon(idx[0], [.. idx.Skip(1)]);
        return m;
    }

    /// <summary>A point of a face unrolled: (angle × radius, height), its distance from the axis, and where it is when it is one of the face's own.</summary>
    readonly record struct Flat(double U, double V, double R, Vec3? At);

    /// <summary>
    /// A face on a surface turning about an axis: its loops unrolled to
    /// (angle × radius, height) — the angle carried on along each loop, so a
    /// seam is just an edge — then cut into strips 15° wide and each strip
    /// triangulated there: no triangle spans more of the turn than a strip, so
    /// none cuts through the body. A point a strip adds is put back on the
    /// surface at its angle, its distance from the axis taken along its edge.
    /// </summary>
    static MeshBuilder Unrolled(List<List<Vec3>> loops, Xf frame)
    {
        var m = new MeshBuilder();
        if (loops.Count == 0) return m;
        var radius = loops.SelectMany(l => l).Select(p => Radial(p, frame).Length).DefaultIfEmpty(1).Max();
        if (radius < 1e-9) return Planar(loops);
        var flat = loops.Select(l =>
        {
            double? last = null;
            return l.Select(p =>
            {
                var r = Radial(p, frame);
                var a = Math.Atan2(Vec3.Dot(r, frame.Y), Vec3.Dot(r, frame.X));
                if (r.Length < 1e-9 && last is { } keep) a = keep; // on the axis: no angle of its own
                if (last is { } prev) { while (a - prev > Math.PI) a -= 2 * Math.PI; while (a - prev < -Math.PI) a += 2 * Math.PI; }
                last = a;
                return new Flat(a * radius, Vec3.Dot(p - frame.O, frame.Z), r.Length, p);
            }).ToList();
        }).ToList();
        Vec3 Back(Flat f)
        {
            if (f.At is { } at) return at;
            var a = f.U / radius;
            return frame.O + frame.Z * f.V + (frame.X * Math.Cos(a) + frame.Y * Math.Sin(a)) * f.R;
        }
        double umin = flat.SelectMany(l => l).Min(f => f.U), umax = flat.SelectMany(l => l).Max(f => f.U);
        var step = radius * Chords.Step(radius);
        for (var u0 = umin; u0 < umax - 1e-9; u0 += step)
        {
            var pieces = flat.Select(l => Clip(Clip(l, u0, true), Math.Min(u0 + step, umax), false)).ToList();
            if (pieces[0].Count < 3) continue;
            var plane = new List<Vec3>();
            var idx = pieces.Where(l => l.Count >= 3).Select(l => l.Select(f => { plane.Add(new Vec3(f.U, f.V, 0)); return m.Add(Back(f)); }).ToArray()).ToList();
            var at = m.V.Count - plane.Count; // this strip's points in the mesh
            foreach (var (a, b, c) in Triangulator.Face(plane, [.. idx[0].Select(i => i - at)], [.. idx.Skip(1).Select(h => h.Select(i => i - at).ToArray())], new Vec3(0, 0, 1)))
                m.T.Add((a + at, b + at, c + at));
        }
        return m;
    }

    /// <summary>
    /// A face on a sphere or a torus (curved both ways, so a strip of it is not flat as a cylinder's is): its loops mapped to their two angles
    /// (round the axis, and up the sphere or round the tube; each carried on along the loop, a point on the axis taking the angles of the
    /// points beside it), scaled to lengths, cut into cells by the chord rule both ways, each cell's piece triangulated there and its new
    /// points put back on the surface itself. The loop's own points stay where its edges put them, so the faces beside meet it.
    /// </summary>
    MeshBuilder Doubly(List<List<Vec3>> loops, StepEntity surface)
    {
        var m = new MeshBuilder();
        if (loops.Count == 0) return m;
        var frame = Axis2(surface[0]);
        var sphere = surface.Type == "IFCSPHERICALSURFACE";
        double major = Num(surface[1]) * _len, minor = sphere ? major : Num(surface[2]) * _len;
        if (!(major > 1e-9) || !(minor > 1e-9)) return Planar(loops);
        double reach = sphere ? major : major + minor;
        double Around(Vec3 p) { var d = p - frame.O; return Math.Atan2(Vec3.Dot(d, frame.Y), Vec3.Dot(d, frame.X)); }
        double Across(Vec3 p)
        {
            var d = p - frame.O;
            var z = Vec3.Dot(d, frame.Z);
            var rho = Radial(p, frame).Length;
            return sphere ? Math.Atan2(z, rho) : Math.Atan2(z, rho - major);
        }
        static double Near(double a, double prev) { while (a - prev > Math.PI) a -= 2 * Math.PI; while (a - prev < -Math.PI) a += 2 * Math.PI; return a; }
        Vec3 Back(double u, double v)
        {
            var (t, f) = (u / reach, v / minor);
            var r = sphere ? major * Math.Cos(f) : major + minor * Math.Cos(f);
            return frame.O + (frame.X * Math.Cos(t) + frame.Y * Math.Sin(t)) * r + frame.Z * (minor * Math.Sin(f));
        }
        var flat = loops.Select(l =>
        {
            var o = new List<Flat>();
            double? lastU = null, lastV = null;
            for (var i = 0; i < l.Count; i++)
            {
                var p = l[i];
                var onAxis = Radial(p, frame).Length < 1e-9 * Math.Max(1, reach);
                var v = Across(p);
                if (lastV is { } pv) v = Near(v, pv);
                lastV = v;
                if (onAxis)
                {
                    // A pole: the angle round it of the point before, then of the point after.
                    var before = lastU ?? Around(l[(i + 1) % l.Count]);
                    var after = Near(Around(l[(i + 1) % l.Count]), before);
                    o.Add(new Flat(before * reach, v * minor, 0, p));
                    if (Math.Abs(after - before) > 1e-9) o.Add(new Flat(after * reach, v * minor, 0, p));
                    lastU = after;
                    continue;
                }
                var u = Around(p);
                if (lastU is { } pu) u = Near(u, pu);
                lastU = u;
                o.Add(new Flat(u * reach, v * minor, 0, p));
            }
            return o;
        }).ToList();
        double umin = flat.SelectMany(l => l).Min(f => f.U), umax = flat.SelectMany(l => l).Max(f => f.U);
        double vmin = flat.SelectMany(l => l).Min(f => f.V), vmax = flat.SelectMany(l => l).Max(f => f.V);
        var (su, sv) = (reach * Chords.Step(reach), minor * Chords.Step(minor));
        Flat Lerp(Flat a, Flat b, double t) => new(a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t, 0, null);
        for (var u0 = umin; u0 < umax - 1e-9; u0 += su)
        {
            var u1 = Math.Min(u0 + su, umax);
            for (var v0 = vmin; v0 < vmax - 1e-9; v0 += sv)
            {
                var v1 = Math.Min(v0 + sv, vmax);
                var (a, b, c, d) = (u0, u1, v0, v1);
                var pieces = flat.Select(l => Polygon2.ClipHalf(Polygon2.ClipHalf(Polygon2.ClipHalf(Polygon2.ClipHalf(l, f => f.U - a, Lerp), f => b - f.U, Lerp), f => f.V - c, Lerp), f => d - f.V, Lerp)).ToList();
                if (pieces[0].Count < 3) continue;
                var plane = new List<Vec3>();
                var idx = pieces.Where(l => l.Count >= 3).Select(l => l.Select(f => { plane.Add(new Vec3(f.U, f.V, 0)); return m.Add(f.At ?? Back(f.U, f.V)); }).ToArray()).ToList();
                var at = m.V.Count - plane.Count;
                foreach (var (x, y, z) in Triangulator.Face(plane, [.. idx[0].Select(i => i - at)], [.. idx.Skip(1).Select(h => h.Select(i => i - at).ToArray())], new Vec3(0, 0, 1)))
                    m.T.Add((x + at, y + at, z + at));
            }
        }
        return m;
    }

    /// <summary>A loop clipped to one side of the line U = <paramref name="u"/> (Sutherland–Hodgman): the side above it, or below.</summary>
    static List<Flat> Clip(List<Flat> loop, double u, bool above)
    {
        var o = Polygon2.ClipHalf(loop, f => above ? f.U - u : u - f.U, (a, b, t) => new Flat(u, a.V + (b.V - a.V) * t, a.R + (b.R - a.R) * t, null));
        // A vertex a hair off the line may still come twice (kept, and met by its edge): once is enough.
        static bool Same(Flat x, Flat y) => Math.Abs(x.U - y.U) < 1e-9 && Math.Abs(x.V - y.V) < 1e-9;
        var clean = new List<Flat>();
        foreach (var f in o) if (clean.Count == 0 || !Same(clean[^1], f)) clean.Add(f);
        while (clean.Count > 1 && Same(clean[0], clean[^1])) clean.RemoveAt(clean.Count - 1);
        return clean;
    }

    static Vec3 Radial(Vec3 p, Xf frame) { var d = p - frame.O; return d - frame.Z * Vec3.Dot(d, frame.Z); }

    /// <summary>A loop as points: a polygon, or edges on curves joined end to start.</summary>
    List<Vec3> Loop(StepEntity? loop)
    {
        var o = new List<Vec3>();
        if (loop == null) return o;
        if (loop.Type == "IFCPOLYLOOP") { o.AddRange(Refs(loop[0]).Select(r => Point(new StepRef(r)))); return o; }
        if (loop.Type != "IFCEDGELOOP") return o;
        foreach (var oe in Items(loop[0]))
        {
            var edge = oe.Type == "IFCORIENTEDEDGE" ? File.Get(oe[2]) : oe;
            if (edge == null) continue;
            var pts = EdgePoints(edge);
            if (oe.Type == "IFCORIENTEDEDGE" && (oe[3] as StepEnum)?.Value == "F") pts.Reverse();
            o.AddRange(pts.Take(pts.Count - 1));
        }
        return o;
    }

    /// <summary>Each edge's points, by its id and the chord tolerance they were laid by (a body's own, <see cref="Chords.ForBody"/>).</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<(int, double), List<Vec3>> _edges = [];

    /// <summary>An edge from its start vertex to its end, along its curve: the same points whichever face asks.</summary>
    List<Vec3> EdgePoints(StepEntity edge)
    {
        var key = (edge.Id, Chords.Current);
        if (_edges.TryGetValue(key, out var known)) return [.. known];
        var a = Point(File.Get(edge[0])?[0]);
        var b = Point(File.Get(edge[1])?[0]);
        var sense = (edge[3] as StepEnum)?.Value != "F";
        var curve = File.Get(edge[2]);
        List<Vec3> pts;
        switch (curve?.Type)
        {
            case "IFCCIRCLE" or "IFCELLIPSE":
            {
                var xf = Axis2(curve[0]);
                double rx = Num(curve[1]) * _len, ry = curve.Type == "IFCELLIPSE" ? Num(curve[2]) * _len : rx;
                double At(Vec3 p) => Math.Atan2(Vec3.Dot(p - xf.O, xf.Y) / ry, Vec3.Dot(p - xf.O, xf.X) / rx);
                double t0 = At(a), t1 = At(b);
                // Along the curve (counter-clockwise about its axis) when the edge agrees with it, else against; a closed edge goes all round.
                var sweep = sense ? t1 - t0 : t0 - t1;
                while (sweep <= 1e-9) sweep += 2 * Math.PI;
                if (!sense) sweep = -sweep;
                var n = Chords.Count(Math.Max(rx, ry), sweep, 2);
                pts = [.. Enumerable.Range(0, n + 1).Select(k => { var t = t0 + sweep * k / n; return xf.Apply(new Vec3(rx * Math.Cos(t), ry * Math.Sin(t), 0)); })];
                pts[0] = a; pts[^1] = b;
                break;
            }
            case "IFCBSPLINECURVEWITHKNOTS" or "IFCRATIONALBSPLINECURVEWITHKNOTS" or "IFCPOLYLINE" or "IFCINDEXEDPOLYCURVE" or "IFCCOMPOSITECURVE" or "IFCTRIMMEDCURVE":
            {
                pts = curve.Type.Contains("BSPLINE") ? SplineCurve(curve) : Curve(curve);
                if (pts.Count < 2) { pts = [a, b]; break; }
                if ((pts[0] - a).Length > (pts[^1] - a).Length) pts.Reverse();
                pts[0] = a; pts[^1] = b;
                break;
            }
            default: pts = [a, b]; break;
        }
        _edges[key] = pts;
        return [.. pts];
    }

    // ─── NURBS ───────────────────────────────────────────────────────────────

    static double[] KnotVector(object? knots, object? mults)
    {
        var k = knots is List<object?> kl ? kl.Select(Num).ToList() : [];
        var m = mults is List<object?> ml ? ml.Select(x => (int)Num(x)).ToList() : [];
        return [.. k.SelectMany((v, i) => Enumerable.Repeat(v, i < m.Count ? m[i] : 1))];
    }

    /// <summary>The non-zero basis functions at <paramref name="u"/> (de Boor), and the first index they belong to.</summary>
    static (int First, double[] N) Basis(double[] U, int p, int count, double u)
    {
        var span = Math.Clamp(Array.FindLastIndex(U, k => k <= u), p, count - 1);
        if (u >= U[count]) span = count - 1;
        var N = new double[p + 1];
        var left = new double[p + 1];
        var right = new double[p + 1];
        N[0] = 1;
        for (var j = 1; j <= p; j++)
        {
            left[j] = u - U[span + 1 - j];
            right[j] = U[span + j] - u;
            double saved = 0;
            for (var r = 0; r < j; r++)
            {
                var den = right[r + 1] + left[j - r];
                var t = den == 0 ? 0 : N[r] / den;
                N[r] = saved + right[r + 1] * t;
                saved = left[j - r] * t;
            }
            N[j] = saved;
        }
        return (span - p, N);
    }

    /// <summary>
    /// A NURBS curve as points by the chord rule (<see cref="Chords.Along"/>), cut first at its corners (knots as many times over as
    /// its degree), so a corner stays a point of it and a circle written as quarter arcs comes out as <see cref="Chords.Circle"/>
    /// sides. A curve of degree 1 is its control polygon.
    /// </summary>
    List<Vec3> SplineCurve(StepEntity c)
    {
        var p = (int)Num(c[0]);
        var ctrl = Refs(c[1]).Select(r => Point(new StepRef(r))).ToList();
        var U = KnotVector(c[6], c[5]);
        var w = c.Type.StartsWith("IFCRATIONAL", StringComparison.Ordinal) && c[8] is List<object?> wl ? wl.Select(Num).ToList() : null;
        if (ctrl.Count <= p || U.Length != ctrl.Count + p + 1 || p < 1) return ctrl;
        if (p == 1) return ctrl;
        Vec3 At(double u)
        {
            var (first, N) = Basis(U, p, ctrl.Count, u);
            Vec3 s = Vec3.Zero; double sw = 0;
            for (var i = 0; i <= p; i++) { var wi = w?[first + i] ?? 1; s += ctrl[first + i] * (N[i] * wi); sw += N[i] * wi; }
            return sw > 0 ? s * (1 / sw) : s;
        }
        double u0 = U[p], u1 = U[ctrl.Count];
        // The distinct knots inside the domain, and those where the curve may turn a corner.
        var cuts = new List<double> { u0 };
        var spans = new List<int> { 0 };
        var last = u0;
        for (var i = p + 1; i < ctrl.Count; i++)
        {
            if (U[i] <= last + 1e-12 || U[i] >= u1 - 1e-12) continue;
            last = U[i];
            var mult = U.Count(k => Math.Abs(k - U[i]) <= 1e-12);
            spans[^1]++;
            if (mult >= p) { cuts.Add(U[i]); spans.Add(0); }
        }
        cuts.Add(u1); spans[^1]++;
        var o = new List<Vec3> { At(u0) };
        for (var k = 0; k + 1 < cuts.Count; k++)
            foreach (var t in Chords.Along(At, cuts[k], cuts[k + 1], Math.Clamp(spans[k] * 4 * (p + 1), 32, 2048)).Skip(1)) o.Add(At(t));
        return o;
    }

    /// <summary>A NURBS surface over its whole domain, as a grid of quads (finer with more control points).</summary>
    MeshBuilder SplineGrid(StepEntity s)
    {
        int pu = (int)Num(s[0]), pv = (int)Num(s[1]);
        var rows = s[2] is List<object?> l ? l.OfType<List<object?>>().Select(r => r.OfType<StepRef>().Select(x => Point(x)).ToList()).ToList() : [];
        var m = new MeshBuilder();
        if (rows.Count <= pu || rows[0].Count <= pv) return m;
        int nu = rows.Count, nv = rows[0].Count;
        double[] U = KnotVector(s[9], s[7]), V = KnotVector(s[10], s[8]);
        var w = s.Type.StartsWith("IFCRATIONAL", StringComparison.Ordinal) && s[12] is List<object?> wl
            ? wl.OfType<List<object?>>().Select(r => r.Select(Num).ToList()).ToList() : null;
        if (U.Length != nu + pu + 1 || V.Length != nv + pv + 1) return m;
        int su = Math.Clamp(nu * 4, 8, 48), sv = Math.Clamp(nv * 4, 8, 48);
        var grid = new int[su + 1, sv + 1];
        for (var i = 0; i <= su; i++)
        {
            var (fu, Nu) = Basis(U, pu, nu, U[pu] + (U[nu] - U[pu]) * i / su);
            for (var j = 0; j <= sv; j++)
            {
                var (fv, Nv) = Basis(V, pv, nv, V[pv] + (V[nv] - V[pv]) * j / sv);
                Vec3 p = Vec3.Zero; double sw = 0;
                for (var a = 0; a <= pu; a++)
                    for (var b = 0; b <= pv; b++)
                    {
                        var wt = Nu[a] * Nv[b] * (w?[fu + a][fv + b] ?? 1);
                        p += rows[fu + a][fv + b] * wt; sw += wt;
                    }
                grid[i, j] = m.Add(sw > 0 ? p * (1 / sw) : p);
            }
        }
        for (var i = 0; i < su; i++)
            for (var j = 0; j < sv; j++)
            {
                m.T.Add((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1]));
                m.T.Add((grid[i, j], grid[i + 1, j + 1], grid[i, j + 1]));
            }
        return m;
    }
}

static class TriangleListExtensions
{
    /// <summary>Every triangle turned the other way.</summary>
    public static void ReverseInPlace(this List<(int A, int B, int C)> t) { for (var i = 0; i < t.Count; i++) t[i] = (t[i].A, t[i].C, t[i].B); }
}
