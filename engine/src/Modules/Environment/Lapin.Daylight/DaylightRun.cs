using System.Diagnostics;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Daylight;

/// <summary>
/// One daylight run (docs/plan-visualisation.md §5, GitHub issues 11 and 12): the grid laid over the study's rooms and picked
/// faces, then per cell, in parallel and stoppable (<see cref="IQueryContext.Cancellation"/>):
/// <list type="bullet">
/// <item><b>sun hours</b>: one ray towards the sun per time sample (up to 1500 m), when the sun is up and not grazing the cell's
/// face (cos &gt; 0.02); glass lets it through unless the study says glass blocks it;</item>
/// <item><b>daylight factor</b>: the cell's cosine-weighted rays binned into the CIE overcast sky's patches (sky), the ground
/// (reflectance 0.2) or an outer face (one bounce, 0.2), through glass at its transmittance; rays that end in the cell's own room
/// are left to the room's internally reflected component, BRE's split-flux formula, added to every cell of the room;</item>
/// <item><b>illuminance</b>: the same rays under the CIE clear sky of each time sample, scaled to the IES diffuse horizontal
/// illuminance, plus direct sun through glass and, on a room's floor cells, the sun reflected off its floor by the split-flux
/// rule; a cell's value is its mean over the day, and it reaches the target when it does for the study's share of the times.</item>
/// </list>
/// </summary>
public static class DaylightRun
{
    public const double Far = 1500;
    /// <summary>A face's cells sit this far off it, so their rays do not start inside it.</summary>
    public const double FaceLift = 0.02;
    /// <summary>A picked element's face whose cell's ray meets the element again this close is between two of its parts, not on its outside.</summary>
    public const double BuriedWithin = 0.6;

    /// <summary>What a cell belongs to: a room (by its working plane) or a picked element's faces.</summary>
    public sealed record Owner(string Kind, string Id, string Name, string? StoreyId)
    {
        public Rooms.Outline? Outline { get; init; }
        public double Bottom { get; init; }
        public double Top { get; init; }
        public RoomLight? Light { get; init; }
    }

    /// <summary>A room's daylight figures (split flux): floor area, the surfaces' total, the glazing and its transmittance, the reflectances, the IRC (%).</summary>
    public sealed record RoomLight(double FloorArea, double TotalArea, double WindowArea, double Vlt, double Average, double Lower, double Upper, double IrcPercent);

    public struct Cell
    {
        public Vec3 P, N;
        public int Owner;
        public double Value, Share;
    }

    public sealed record Result(List<Cell> Cells, List<Owner> Owners, List<string> Notes, int Samples, double Seconds);

    public static Result Run(IQueryContext q, DaylightSettings s)
    {
        var clock = Stopwatch.StartNew();
        var stop = q.Cancellation;
        var progress = q.Progress;
        var m = q.Model;
        var notes = new List<string>();
        progress?.Invoke("Reading the model", 0, 1);
        var scene = RayScene.Build(q, s.Elements, stop);
        var owners = new List<Owner>();
        var cells = new List<Cell>();
        LayRooms(q, s, scene, owners, cells, notes);
        LayFaces(q, s, scene, owners, cells, notes);
        if (cells.Count == 0) throw new CommandException("Nothing to study: pick rooms (or a storey with rooms) or elements whose faces to grid.");
        if (cells.Count > DaylightSettings.MaxCells)
            throw new CommandException($"{cells.Count:N0} cells is more than one study takes ({DaylightSettings.MaxCells:N0}): pick a larger grid or fewer rooms.");

        var (lon, lat, known) = Sun.Place(m);
        if (!known && s.Mode != DaylightSettings.Factor) notes.Add("The project has no place (Manage → Location): Bucharest is assumed.");
        var samples = 0;
        var arr = cells.ToArray();
        switch (s.Mode)
        {
            case DaylightSettings.SunHours: samples = SunHours(q, s, scene, arr, lon, lat, stop, progress); break;
            case DaylightSettings.Factor: Factor(s, scene, owners, arr, stop, progress); break;
            default: samples = Illuminance(q, s, scene, owners, arr, lon, lat, stop, progress, notes); break;
        }
        return new Result([.. arr], owners, notes, samples, clock.Elapsed.TotalSeconds);
    }

    // ─── The grid ────────────────────────────────────────────────────────

    /// <summary>The rooms studied: those named, else every room of the storey named, else every room.</summary>
    public static List<Entity> RoomsOf(IModelView m, DaylightSettings s)
    {
        var all = m.OfClass(Rooms.Class);
        if (s.Rooms.Count > 0) return s.Rooms.Select(m.Get).OfType<Entity>().Where(e => e.Class == Rooms.Class).ToList();
        if (s.Elements.Count > 0 && s.StoreyId == null) return [];
        return all.Where(r => s.StoreyId == null || Spatial.StoreyOf(m, r.Id)?.Id == s.StoreyId).ToList();
    }

    /// <summary>Each room's working plane in cells of the grid, laid from the plan's origin so neighbouring grids line up: a cell is in when its centre is in the room.</summary>
    static void LayRooms(IQueryContext q, DaylightSettings s, RayScene scene, List<Owner> owners, List<Cell> cells, List<string> notes)
    {
        var m = q.Model;
        var g = s.Grid;
        foreach (var room in RoomsOf(m, s))
        {
            if (Rooms.Of(room, m, q.Geometry) is not { } o) { notes.Add($"{room.Name} has no outline: left out."); continue; }
            var bottom = Spatial.Base(m, room);
            var height = Rooms.HeightOf(room, m);
            var owner = new Owner("room", room.Id, room.Name ?? "Room", Spatial.StoreyOf(m, room.Id)?.Id) { Outline = o, Bottom = bottom, Top = bottom + height };
            if (s.Mode != DaylightSettings.SunHours) owner = owner with { Light = LightOf(owner, s, scene) };
            var index = owners.Count;
            owners.Add(owner);
            var z = bottom + s.WorkPlane;
            double x0 = o.Outer.Min(p => p.X), x1 = o.Outer.Max(p => p.X), y0 = o.Outer.Min(p => p.Y), y1 = o.Outer.Max(p => p.Y);
            var before = cells.Count;
            for (var i = (long)Math.Floor(x0 / g); (i + 0.5) * g < x1; i++)
                for (var j = (long)Math.Floor(y0 / g); (j + 0.5) * g < y1; j++)
                {
                    var c = new Vec2((i + 0.5) * g, (j + 0.5) * g);
                    if (!o.Holds(c)) continue;
                    cells.Add(new Cell { P = c.At(z), N = Vec3.UnitZ, Owner = index });
                    if (cells.Count > DaylightSettings.MaxCells) return;
                }
            if (cells.Count == before) notes.Add($"{owner.Name} is smaller than one cell of the grid: no cell in it.");
            if (owner.Light is { WindowArea: <= 0 }) notes.Add($"No glazing found round {owner.Name}: no internally reflected light is added there.");
        }
    }

    /// <summary>
    /// The picked elements' faces in cells (no face turned down): a face turned up on a plan grid (a terrain's cells follow its
    /// surface), any other on a grid along its plane's level line and up, each laid from the origin so neighbouring faces' cells
    /// line up; a cell is in when its centre falls on a triangle.
    /// </summary>
    static void LayFaces(IQueryContext q, DaylightSettings s, RayScene scene, List<Owner> owners, List<Cell> cells, List<string> notes)
    {
        var m = q.Model;
        var g = s.Grid;
        foreach (var id in s.Elements)
        {
            if (m.Get(id) is not { } e) continue;
            if (!scene.Picked.TryGetValue(id, out var tris) || tris.Count == 0) { notes.Add($"{e.Name ?? id} has no body: left out."); continue; }
            var index = owners.Count;
            owners.Add(new Owner("element", id, e.Name ?? e.Class, Spatial.StoreyOf(m, id)?.Id));
            var seen = new HashSet<(long, long, long, long, long)>();
            // A face between two of its parts (a wall's layers) is inside it: a ray off it meets the element again within its thickness.
            var self = new TriangleTree(tris);
            bool Buried(Vec3 p, Vec3 n) => self.Blocked(p, n, BuriedWithin);
            foreach (var t in tris)
            {
                var n = t.Normal;
                if (n.Z < -0.5) continue;
                if (n.Z >= 0.5)
                {
                    // Up: a plan grid, the cell's height from the triangle's plane.
                    for (var i = (long)Math.Floor(t.Min.X / g); (i + 0.5) * g <= t.Max.X; i++)
                        for (var j = (long)Math.Floor(t.Min.Y / g); (j + 0.5) * g <= t.Max.Y; j++)
                        {
                            var c = new Vec2((i + 0.5) * g, (j + 0.5) * g);
                            if (!InTriangle(c, t.A.Xy, t.B.Xy, t.C.Xy)) continue;
                            var z = t.A.Z - (n.X * (c.X - t.A.X) + n.Y * (c.Y - t.A.Y)) / n.Z;
                            if (!seen.Add((0, i, j, (long)Math.Round(z / g), 0)) || Buried(c.At(z) + n * FaceLift, n)) continue;
                            cells.Add(new Cell { P = c.At(z) + n * FaceLift, N = n, Owner = index });
                        }
                }
                else
                {
                    // Standing: along the plane's level line (s) and up (z); the cell's depth from the triangle's plane.
                    var h = new Vec3(n.X, n.Y, 0).Normalized();
                    var u = new Vec3(-h.Y, h.X, 0);
                    var d = Vec3.Dot(n, t.A);
                    Vec2 S(Vec3 p) => new(Vec3.Dot(u, p), p.Z);
                    var (a, b, c3) = (S(t.A), S(t.B), S(t.C));
                    double s0 = Math.Min(a.X, Math.Min(b.X, c3.X)), s1 = Math.Max(a.X, Math.Max(b.X, c3.X));
                    var key = ((long)Math.Round(Math.Atan2(h.Y, h.X) * 180 / Math.PI), (long)Math.Round(d / 0.01));
                    for (var i = (long)Math.Floor(s0 / g); (i + 0.5) * g <= s1; i++)
                        for (var k = (long)Math.Floor(t.Min.Z / g); (k + 0.5) * g <= t.Max.Z; k++)
                        {
                            var c = new Vec2((i + 0.5) * g, (k + 0.5) * g);
                            if (!InTriangle(c, a, b, c3)) continue;
                            if (!seen.Add((1, key.Item1, key.Item2, i, k))) continue;
                            // The point at (s, z) on the plane n·p = d: its depth along h.
                            var w = (d - n.Z * c.Y - Vec3.Dot(n, u) * c.X) / Vec3.Dot(n, h);
                            var p = h * w + u * c.X + new Vec3(0, 0, c.Y);
                            if (Buried(p + n * FaceLift, n)) continue;
                            cells.Add(new Cell { P = p + n * FaceLift, N = n, Owner = index });
                        }
                }
                if (cells.Count > DaylightSettings.MaxCells) return;
            }
        }
    }

    static bool InTriangle(Vec2 p, Vec2 a, Vec2 b, Vec2 c)
    {
        double d1 = Vec2.Cross(b - a, p - a), d2 = Vec2.Cross(c - b, p - b), d3 = Vec2.Cross(a - c, p - c);
        var neg = d1 < -1e-12 || d2 < -1e-12 || d3 < -1e-12;
        var pos = d1 > 1e-12 || d2 > 1e-12 || d3 > 1e-12;
        return !(neg && pos);
    }

    // ─── Rooms ───────────────────────────────────────────────────────────

    /// <summary>
    /// A room's split-flux figures (after BimGo's <c>ComputeRoomLight</c>): the floor's area and the walls' (perimeter × height),
    /// the glazing round it (glass in its walls, or over it from 1.5 m up; half the glass triangles' area, a pane having two faces),
    /// the reflectances (the study's: standard 0.7 / 0.5 / 0.2 unless changed; glazing 0.1), and the IRC with the glazing's own
    /// mean visible transmittance as the formula's τ.
    /// </summary>
    public static RoomLight LightOf(Owner room, DaylightSettings s, RayScene scene)
    {
        var o = room.Outline!;
        var floor = o.NetArea;
        var height = room.Top - room.Bottom;
        var wall = o.NetPerimeter * height;
        double glass = 0, weighted = 0;
        foreach (var f in scene.GlassFaces)
        {
            if (f.Centre.Z < room.Bottom - 0.1 || f.Centre.Z > room.Top + 1.5) continue;
            var xy = f.Centre.Xy;
            var vertical = Math.Abs(f.Normal.Z) < 0.5;
            if ((vertical && Polygon2.Contains(o.Outer, xy, 0.5)) || (!vertical && o.Holds(xy) && f.Centre.Z > room.Bottom + 1.5))
            {
                glass += f.Area;
                weighted += f.Area * f.Vlt;
            }
        }
        var vlt = glass > 0 ? weighted / glass : DaylightMath.GlassVlt;
        var windows = Math.Min(glass / 2, wall * 0.9);
        var total = 2 * floor + wall;
        var average = total > 0 ? (s.Floor * floor + s.Ceiling * floor + s.Walls * (wall - windows) + DaylightMath.GlazingReflectance * windows) / total : 0;
        var half = wall / 2;
        var lower = floor + half > 0 ? (s.Floor * floor + s.Walls * half) / (floor + half) : 0;
        var upper = floor + half > 0 ? (s.Ceiling * floor + s.Walls * half) / (floor + half) : 0;
        var irc = DaylightMath.InternalReflectedPercent(windows, total, average, lower, upper, vlt);
        return new RoomLight(floor, total, windows, vlt, average, lower, upper, irc);
    }

    /// <summary>
    /// Whether the first face a ray from a room's cell met belongs to the room: over its plan (or within 0.45 m of its outline, its
    /// walls' faces) and not under its floor. No height limit: a pitched roof over an attic room is its ceiling, and a ray that left
    /// the room through a window cannot come back over its plan without meeting its ceiling first.
    /// </summary>
    static bool InRoom(Owner room, Vec3 p) =>
        room.Outline is { } o && p.Z >= room.Bottom - 0.3 && Polygon2.Contains(o.Outer, p.Xy, 0.45);

    // ─── Sun hours ───────────────────────────────────────────────────────

    /// <summary>The suns of a study (directions towards them in the plan) and how many days they span; every sample counted, up or not.</summary>
    public static (List<(int Day, Vec3 Dir)> Suns, int Days, int Samples) Suns(IModelView m, DaylightSettings s, double lon, double lat)
    {
        var offset = s.UtcOffset ?? Sun.ZoneOf(lon);
        var summer = s.SummerTime ?? Sun.InEurope(lon, lat);
        var suns = new List<(int, Vec3)>();
        var days = 0;
        var samples = 0;
        var last = s.Mode == DaylightSettings.SunHours ? s.DateTo ?? s.Date : s.Date;
        for (var day = s.Date; day <= last; day = day.AddDays(s.EveryDays))
        {
            for (var minutes = s.From * 60 + s.Step / 2.0; minutes < s.To * 60; minutes += s.Step)
            {
                samples++;
                var pos = Sun.At(Sun.Utc(day, minutes / 60, offset, summer), lat, lon);
                if (pos.Up) suns.Add((days, Sun.Direction(m, pos)));
            }
            days++;
        }
        return (suns, days, samples);
    }

    static int SunHours(IQueryContext q, DaylightSettings s, RayScene scene, Cell[] cells, double lon, double lat, CancellationToken stop, Action<string, int, int>? progress)
    {
        var (suns, days, samples) = Suns(q.Model, s, lon, lat);
        var hours = s.Step / 60.0;
        var done = 0;
        Parallel.For(0, cells.Length, new ParallelOptions { CancellationToken = stop }, i =>
        {
            ref var c = ref cells[i];
            var lit = 0;
            foreach (var (_, dir) in suns)
            {
                if (Vec3.Dot(dir, c.N) <= DaylightMath.Grazing) continue;
                if (scene.Opaque.Blocked(c.P, dir, Far)) continue;
                if (s.GlassBlocks && scene.GlassBetween(c.P, dir, Far)) continue;
                lit++;
            }
            c.Value = lit * hours / Math.Max(1, days);
            Tick(ref done, cells.Length, "Sun hours", progress);
        });
        return samples;
    }

    static void Tick(ref int done, int total, string stage, Action<string, int, int>? progress)
    {
        var n = Interlocked.Increment(ref done);
        if (progress != null && (n & 255) == 0) progress(stage, n, total);
    }

    // ─── Daylight factor and illuminance ─────────────────────────────────

    /// <summary>Where one cell's rays end: weights per sky patch, the ground's and outer faces' (each π/N a ray, times the glass crossed).</summary>
    sealed class Hemisphere
    {
        public readonly double[] Patch = new double[DaylightMath.Patches];
        public double Ground, Outside;

        public void Cast(RayScene scene, Vec3[] rays, in Cell c, Owner? room)
        {
            Array.Clear(Patch);
            Ground = Outside = 0;
            var w = Math.PI / rays.Length;
            var (u, v) = VecMath.PlaneBasis(c.N);
            foreach (var r in rays)
            {
                var d = (u * r.X + v * r.Y + c.N * r.Z).Normalized();
                var hit = scene.Opaque.Nearest(c.P, d, Far);
                var t = scene.Transmittance(c.P, d, hit ?? Far);
                if (hit is { } at)
                {
                    if (room != null && InRoom(room, c.P + d * at)) continue;
                    Outside += w * t;
                }
                else if (DaylightMath.PatchOf(d) is >= 0 and var p) Patch[p] += w * t;
                else Ground += w * t;
            }
        }
    }

    static Owner? RoomOf(List<Owner> owners, in Cell c) => owners[c.Owner] is { Kind: "room" } r ? r : null;

    static void Factor(DaylightSettings s, RayScene scene, List<Owner> owners, Cell[] cells, CancellationToken stop, Action<string, int, int>? progress)
    {
        var sky = DaylightMath.OvercastPatches();
        var rays = DaylightMath.CosineDirections(s.Rays);
        var done = 0;
        Parallel.For(0, cells.Length, new ParallelOptions { CancellationToken = stop }, () => new Hemisphere(), (i, _, h) =>
        {
            ref var c = ref cells[i];
            var room = RoomOf(owners, c);
            h.Cast(scene, rays, c, room);
            var e = 0.0;
            for (var k = 0; k < DaylightMath.Patches; k++) e += h.Patch[k] * sky[k];
            e += h.Ground * DaylightMath.GroundReflectance / Math.PI + h.Outside * DaylightMath.ObstructionReflectance / (2 * Math.PI);
            c.Value = e * 100 + (room?.Light?.IrcPercent ?? 0);
            Tick(ref done, cells.Length, "Daylight factor", progress);
            return h;
        }, _ => { });
    }

    static int Illuminance(IQueryContext q, DaylightSettings s, RayScene scene, List<Owner> owners, Cell[] cells, double lon, double lat, CancellationToken stop, Action<string, int, int>? progress, List<string> notes)
    {
        var (suns, _, samples) = Suns(q.Model, s, lon, lat);
        var n = suns.Count;
        if (n == 0)
        {
            notes.Add("The sun is below the horizon for the whole range: every cell gets 0 lx.");
            foreach (ref var c in cells.AsSpan()) { c.Value = 0; c.Share = 0; }
            return samples;
        }
        if ((long)n * cells.Length > DaylightSettings.MaxLuxValues)
            throw new CommandException($"Too many cells × times for one illuminance run (at most {DaylightSettings.MaxLuxValues / 1_000_000} million): pick a larger grid or a longer step.");
        var clear = new double[n][];
        var diffuse = new double[n];
        var direct = new double[n];
        for (var k = 0; k < n; k++)
        {
            clear[k] = new double[DaylightMath.Patches];
            diffuse[k] = DaylightMath.ClearPatches(suns[k].Dir, clear[k]);
            direct[k] = s.DirectSun ? DaylightMath.DirectNormalClear(suns[k].Dir.Z) : 0;
        }
        var rays = DaylightMath.CosineDirections(s.Rays);
        var lux = new float[(long)n * cells.Length];
        // Direct sun on each room's floor cells, per time, for the sun's bounce off the floor.
        var flux = new double[owners.Count, n];
        var cellArea = s.Grid * s.Grid;
        var gate = new object();
        var done = 0;
        Parallel.For(0, cells.Length, new ParallelOptions { CancellationToken = stop }, () => new Hemisphere(), (i, _, h) =>
        {
            ref var c = ref cells[i];
            var room = RoomOf(owners, c);
            h.Cast(scene, rays, c, room);
            var floorCell = room != null && c.N.Z > 0.7;
            double[]? mine = floorCell ? new double[n] : null;
            for (var k = 0; k < n; k++)
            {
                var sky = clear[k];
                var e = 0.0;
                for (var p = 0; p < DaylightMath.Patches; p++) e += h.Patch[p] * sky[p];
                var sun = suns[k].Dir;
                var global = diffuse[k] + direct[k] * Math.Max(0, sun.Z);
                e += h.Ground * DaylightMath.GroundReflectance * global / Math.PI;
                e += h.Outside * DaylightMath.ObstructionReflectance * global / (2 * Math.PI);
                if (room?.Light is { } light) e += light.IrcPercent * 0.01 * diffuse[k];
                var cos = Vec3.Dot(sun, c.N);
                if (direct[k] > 0 && cos > DaylightMath.Grazing && !scene.Opaque.Blocked(c.P, sun, Far))
                {
                    var sunLux = direct[k] * cos * scene.Transmittance(c.P, sun, Far);
                    e += sunLux;
                    if (mine != null) mine[k] = sunLux * cellArea;
                }
                lux[(long)i * n + k] = (float)e;
            }
            if (mine != null) lock (gate) for (var k = 0; k < n; k++) flux[c.Owner, k] += mine[k];
            Tick(ref done, cells.Length, "Illuminance", progress);
            return h;
        }, _ => { });
        // The sun's bounce off each room's floor, spread over the room by the split-flux rule; then each cell's mean and share.
        for (var i = 0; i < cells.Length; i++)
        {
            ref var c = ref cells[i];
            var light = RoomOf(owners, c)?.Light;
            double sum = 0;
            var reached = 0;
            for (var k = 0; k < n; k++)
            {
                var e = (double)lux[(long)i * n + k];
                if (light != null) e += DaylightMath.FloorBounceLux(flux[c.Owner, k], light.TotalArea, light.Average, light.Lower);
                sum += e;
                if (s.Target is { } t && e >= t) reached++;
            }
            // The mean and the share over the samples with the sun up (the daylight hours).
            c.Value = sum / n;
            c.Share = (double)reached / n;
        }
        return samples;
    }
}
