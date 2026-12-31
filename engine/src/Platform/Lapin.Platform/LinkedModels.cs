using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The linked model host (docs/plan-federation-chunks.md, S2; decisions 4376, 4379, 4380): a linked Lapin project held beside the
/// project as a read-only model of its own, never in the project's entities, relations, builds or undo. The project keeps only its
/// <c>LapinLink</c> (<c>options.separate</c>, <c>options.hash</c>, its placement and seed); the source is held once per content
/// (the SHA-256 of its bytes), however many links place it, in a <see cref="Session"/> of its own built once. Its 3D is merged by
/// colour into a few batches every link of it draws under its own matrix (<see cref="Batches"/>); a project's plan of a storey shows
/// the source's plan of the storey at the same height, placed (<see cref="PlanMarks"/>). An element of a link is named by (linkId,
/// GlobalId), its GlobalId the one an import gives it (<see cref="IdOf"/>), so references survive.
/// </summary>
public static class LinkedModels
{
    public const string SeparateKey = "separate", HashKey = "hash";

    /// <summary>What reads a source's bytes into a session (Lapin.Protocol's, which reads packages): set by the protocol at start.</summary>
    public static Func<byte[], Session>? Loader { get; set; }

    /// <summary>One source held: its read-only session, built once, and what is derived from it.</summary>
    public sealed class Source
    {
        public required string Hash { get; init; }
        public required string File { get; init; }
        public required Session Session { get; init; }
        public required long Length { get; init; }
        /// <summary>Its base point's elevation (m): what a link keeping its altitude is raised by, less the project's.</summary>
        public double Altitude { get; init; }
        /// <summary>Its storeys with their elevations, lowest first.</summary>
        public required IReadOnlyList<(string Id, string Name, double Elevation)> Storeys { get; init; }
        /// <summary>The elements it shows (those on a storey).</summary>
        public int Elements { get; init; }
        /// <summary>About how many bytes it holds: its builds and its entities (an estimate, as <see cref="Session.Memory"/> counts).</summary>
        public long Bytes { get; init; }
        internal Diff? Render { get; set; }
        internal IReadOnlyList<Packed>? Merged { get; set; }
        /// <summary>The bytes its merged 3D holds (0 until first asked for).</summary>
        public long MergedBytes => Merged?.Sum(b => b.Bytes) ?? 0;
        /// <summary>Its drawings by view key: the last <see cref="DrawingsKept"/> asked for (a dragged section line makes a new key at each step).</summary>
        internal readonly RecentDrawings Drawings = new(DrawingsKept);
        /// <summary>How many drawings it keeps now (at most <see cref="DrawingsKept"/>).</summary>
        public int DrawingsHeld => Drawings.Count;
        internal readonly ConcurrentDictionary<string, SeedIds> Seeds = new();
        internal (Vec3 Min, Vec3 Max)? Extent { get; set; }
        public DateTime UsedAt { get; internal set; } = DateTime.UtcNow;
    }

    static readonly ConcurrentDictionary<string, Source> held = new();
    static readonly ConcurrentDictionary<string, byte[]> kept = new();
    static readonly object loading = new();

    /// <summary>How many drawings each source keeps (the last asked for).</summary>
    public const int DrawingsKept = 16;

    /// <summary>
    /// What a file on disk gave when last read: its length and time written, and the hash of its bytes (audit E3). A source saved
    /// again under a link not reloaded is read once, not at every redraw; the version read before it, named by no link, is let go.
    /// </summary>
    sealed record Stamp(long Length, DateTime Written, string Hash);
    static readonly ConcurrentDictionary<string, Stamp> stamps = new(StringComparer.Ordinal);
    static readonly ConcurrentDictionary<string, int> reads = new(StringComparer.Ordinal);

    /// <summary>How many times the file at <paramref name="path"/> was read to find a link's source (tests, diagnostics).</summary>
    public static int ReadsOf(string path) => reads.TryGetValue(System.IO.Path.GetFullPath(path), out var n) ? n : 0;

    /// <summary>A small cache of the last <c>capacity</c> drawings asked for, each made once (two asking at once wait for one making).</summary>
    internal sealed class RecentDrawings(int capacity)
    {
        readonly Dictionary<string, Lazy<Drawn>> values = new(StringComparer.Ordinal);
        readonly LinkedList<string> order = new();
        readonly Lock gate = new();

        public int Count { get { lock (gate) return values.Count; } }

        public Drawn GetOrAdd(string key, Func<string, Drawn> make)
        {
            Lazy<Drawn> v;
            lock (gate)
            {
                if (values.TryGetValue(key, out v!)) { order.Remove(key); order.AddFirst(key); }
                else
                {
                    v = new Lazy<Drawn>(() => make(key), LazyThreadSafetyMode.ExecutionAndPublication);
                    values[key] = v;
                    order.AddFirst(key);
                    while (order.Count > capacity) { values.Remove(order.Last!.Value); order.RemoveLast(); }
                }
            }
            return v.Value;
        }
    }

    public static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Whether a link is held here (a separate hotlink) rather than imported.</summary>
    public static bool IsSeparate(Entity link) =>
        link.Class == Links.Class && (link.Attrs["options"] as JsonObject)?[SeparateKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static string? HashOfLink(Entity link) => (string?)(link.Attrs["options"] as JsonObject)?[HashKey];
    public static string? SeedOf(Entity link) => (string?)(link.Attrs["options"] as JsonObject)?["seed"];

    /// <summary>The sources held now.</summary>
    public static IReadOnlyCollection<Source> Held => [.. held.Values];

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Session, Diff> loadedRender = new();

    /// <summary>The render a source's load made (its <see cref="Session.Load"/> builds and renders everything): its 3D merged from it, not built again.</summary>
    public static void Loaded(Session source, Diff render) => loadedRender.AddOrUpdate(source, render);

    /// <summary>The source of these bytes, read once (<paramref name="load"/>, else <see cref="Loader"/>) and held by their hash.</summary>
    public static Source Hold(byte[] bytes, string file, Func<byte[], Session>? load = null, bool keep = false)
    {
        var hash = HashOf(bytes);
        if (keep) kept[hash] = bytes;
        if (held.TryGetValue(hash, out var s)) { s.UsedAt = DateTime.UtcNow; return s; }
        lock (loading)
        {
            if (held.TryGetValue(hash, out s)) return s;
            var session = (load ?? Loader ?? throw new CommandException("Linked projects cannot be read here."))(bytes);
            var m = session.Model;
            var storeys = Spatial.Storeys(m).Select(st => (st.Id, st.Name, st.Num("elevation"))).ToList();
            var elements = storeys.Sum(st => m.RelatedOf(st.Id, IfcClass.RelContainedInSpatialStructure).Count());
            var mem = session.Memory();
            s = new Source
            {
                Hash = hash, File = file, Session = session, Length = bytes.Length, Altitude = Location.Base(m).Elevation,
                Storeys = storeys, Elements = elements,
                Bytes = mem.BuildBytes + mem.EarlierBytes + m.Entities.Count() * 1024L + m.Relations.Count() * 256L,
            };
            if (loadedRender.TryGetValue(session, out var render)) { s.Render = render; loadedRender.Remove(session); }
            held[hash] = s;
            return s;
        }
    }

    /// <summary>
    /// A link's source: held, else read from the bytes kept for it (a browser's), its path, its path relative to the project, or a
    /// file of its name beside the project; null when none can be found (the link shows nothing, Manage → Links says why).
    /// </summary>
    public static Source? Of(Entity link, string? projectPath = null)
    {
        if (!IsSeparate(link)) return null;
        var hash = HashOfLink(link);
        if (hash != null && held.TryGetValue(hash, out var s)) { s.UsedAt = DateTime.UtcNow; return s; }
        if (hash != null && kept.TryGetValue(hash, out var bytes)) return Hold(bytes, link.Str("file") ?? link.Name);
        if (Loader == null) return null;
        foreach (var path in Candidates(link, projectPath))
        {
            try { if (FromFile(path, link.Str("file") ?? System.IO.Path.GetFileName(path), hash) is { } found) return found; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or CommandException) { }
        }
        return null;
    }

    /// <summary>
    /// The source a file holds now: held under the hash it gave when last read, if it was not written since (same length and time);
    /// else read, hashed and held, and the version it gave before let go when no link names it (<paramref name="named"/>, the link's
    /// own hash, is kept). Null when there is no file there.
    /// </summary>
    static Source? FromFile(string path, string file, string? named)
    {
        var info = new FileInfo(path);
        if (!info.Exists) return null;
        var full = info.FullName;
        if (stamps.TryGetValue(full, out var was) && was.Length == info.Length && was.Written == info.LastWriteTimeUtc
            && held.TryGetValue(was.Hash, out var s))
        {
            s.UsedAt = DateTime.UtcNow;
            return s;
        }
        var bytes = System.IO.File.ReadAllBytes(full);
        reads.AddOrUpdate(full, 1, (_, n) => n + 1);
        var now = Hold(bytes, file);
        stamps[full] = new Stamp(bytes.LongLength, info.LastWriteTimeUtc, now.Hash);
        // The version this path gave before, held for no link (the file saved again, its link not reloaded): let go.
        if (was != null && was.Hash != now.Hash && was.Hash != named && !kept.ContainsKey(was.Hash)
            && !stamps.Values.Any(st => st.Hash == was.Hash)) held.TryRemove(was.Hash, out _);
        return now;
    }

    /// <summary>The bytes of a link's source as found now (kept, or its file): what Convert to native imports; null when none is found.</summary>
    public static byte[]? BytesOf(Entity link, string? projectPath = null)
    {
        var hash = HashOfLink(link);
        if (hash != null && kept.TryGetValue(hash, out var bytes)) return bytes;
        foreach (var path in Candidates(link, projectPath))
        {
            try { if (System.IO.File.Exists(path)) return System.IO.File.ReadAllBytes(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return null;
    }

    static IEnumerable<string> Candidates(Entity link, string? projectPath)
    {
        if (link.Str("path") is { Length: > 0 } p) yield return p;
        var dir = projectPath is { Length: > 0 } pp ? System.IO.Path.GetDirectoryName(pp) : null;
        if (dir == null) yield break;
        if (link.Str("relPath") is { Length: > 0 } rel) yield return System.IO.Path.GetFullPath(System.IO.Path.Combine(dir, rel));
        if (link.Str("file") is { Length: > 0 } f) yield return System.IO.Path.Combine(dir, System.IO.Path.GetFileName(f));
    }

    /// <summary>
    /// The source <paramref name="hash"/> let go when no separate link of <paramref name="model"/> names it any more (after a reload
    /// took another, an unlink: decision 4375). Another window's link of it reads it again when next asked.
    /// </summary>
    public static bool Release(IModelView model, string? hash)
    {
        if (hash == null || Links.All(model).Any(l => IsSeparate(l) && HashOfLink(l) == hash)) return false;
        return held.TryRemove(hash, out _);
    }

    /// <summary>Every source let go (tests; a new project in a process of its own).</summary>
    public static void Clear() { held.Clear(); kept.Clear(); stamps.Clear(); }

    /// <summary>The GlobalId a link with this seed gives the source's element <paramref name="sourceId"/>: the import's own (<c>HotLinks.Seeded</c>).</summary>
    public static string IdOf(string seed, string sourceId) =>
        GlobalId.FromGuid(new Guid(MD5.HashData(Encoding.UTF8.GetBytes(seed + "/" + sourceId))));

    // ------------------------------------------------------------ elements by (linkId, GlobalId)

    /// <summary>A link's element as the project names it: <c>linkId#GlobalId</c> (a part of an owner, as <c>grid#A</c> is).</summary>
    public static string KeyOf(string linkId, string globalId) => linkId + "#" + globalId;

    /// <summary>The link and the GlobalId a key names; null when it is not one.</summary>
    public static (string LinkId, string GlobalId)? Split(string? key) =>
        key is { Length: > 2 } && key.IndexOf('#') is var at and > 0 && at < key.Length - 1 ? (key[..at], key[(at + 1)..]) : null;

    /// <summary>A seed's GlobalIds of a source's entities, both ways (worked out once per seed, the import's <see cref="IdOf"/>).</summary>
    public sealed record SeedIds(IReadOnlyDictionary<string, string> Gids, IReadOnlyDictionary<string, string> Sources);

    public static SeedIds IdsOf(Source s, string seed) => s.Seeds.GetOrAdd(seed, sd =>
    {
        var gids = new Dictionary<string, string>(StringComparer.Ordinal);
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in s.Session.Model.Entities)
        {
            var g = IdOf(sd, e.Id);
            gids[e.Id] = g;
            sources[g] = e.Id;
        }
        return new SeedIds(gids, sources);
    });

    /// <summary>An element of a link held apart: its link, the source holding it, the source's entity, its GlobalId in the project.</summary>
    public sealed record Linked(Entity Link, Source Source, Entity Element, string GlobalId)
    {
        public string Key => KeyOf(Link.Id, GlobalId);
    }

    /// <summary>The element a key names (linkId#GlobalId), read from its link's source; null when the key, the link or the element is none.</summary>
    public static Linked? ElementOf(IModelView model, string? key, string? projectPath = null)
    {
        if (Split(key) is not var (linkId, gid) || model.Get(linkId) is not { Class: Links.Class } link || !IsSeparate(link) || SeedOf(link) is not { } seed) return null;
        if (Of(link, projectPath) is not { } s || !IdsOf(s, seed).Sources.TryGetValue(gid, out var sourceId) || s.Session.Model.Get(sourceId) is not { } e) return null;
        return new Linked(link, s, e, gid);
    }

    /// <summary>
    /// A linked element's properties for the Properties panel, read-only: what it is (class, name, its type's name), where (the
    /// source's storey), its attributes as the source holds them, its link (id, name, file) and both of its ids.
    /// </summary>
    public static JsonObject ElementJson(Linked x)
    {
        var m = x.Source.Session.Model;
        var e = x.Element;
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        return new JsonObject
        {
            ["id"] = x.Key, ["globalId"] = x.GlobalId, ["sourceId"] = e.Id, ["type"] = e.Class, ["predefinedType"] = e.PredefinedType, ["name"] = e.Name,
            ["typeName"] = type?.Name, ["storey"] = Spatial.StoreyOf(m, e.Id)?.Name,
            ["linkId"] = x.Link.Id, ["linkName"] = x.Link.Name, ["file"] = x.Source.File, ["readOnly"] = true,
            ["props"] = e.CloneAttrs(),
        };
    }

    /// <summary>The IFC classes a separate link's source shows (Visibility / Graphics' tab of the link's own classes).</summary>
    public static IReadOnlyList<string> ClassesOf(Entity link, string? projectPath = null)
    {
        if (Of(link, projectPath) is not { } s) return [];
        var m = s.Session.Model;
        return [.. s.Storeys.SelectMany(st => m.RelatedOf(st.Id, IfcClass.RelContainedInSpatialStructure)).Select(e => e.Class).Distinct().Order(StringComparer.Ordinal)];
    }

    // ------------------------------------------------------------ placement

    /// <summary>
    /// Where a link stands (as <c>HotLinks.Placing</c>): mirrored about its origin (x to −x), turned, moved, raised by its z. The
    /// 3D matrix as twelve numbers (the images of X, Y, Z and the origin, as <see cref="RenderInstance.Matrix"/>).
    /// </summary>
    public sealed record Placement(double X, double Y, double Degrees, bool Mirrored, double Z)
    {
        public static Placement Of(Entity link)
        {
            var o = link.Attrs["options"] as JsonObject;
            return new(Json.Number(o?["x"]) ?? 0, Json.Number(o?["y"]) ?? 0, Json.Number(o?["rotation"]) ?? 0,
                o?["mirror"] is JsonValue m && m.TryGetValue<bool>(out var b) && b, Json.Number(o?["z"]) ?? 0);
        }

        (double C, double S) Turn => (Math.Cos(Degrees * Math.PI / 180), Math.Sin(Degrees * Math.PI / 180));

        public Vec2 Map(Vec2 p)
        {
            var (c, s) = Turn;
            var x = Mirrored ? -p.X : p.X;
            return new Vec2(x * c - p.Y * s + X, x * s + p.Y * c + Y);
        }

        public Vec3 Map(Vec3 p) { var q = Map(new Vec2(p.X, p.Y)); return new Vec3(q.X, q.Y, p.Z + Z); }

        /// <summary>A project's direction in the source's coordinates: the turn undone, then the mirror.</summary>
        public Vec2 UnmapDir(Vec2 d)
        {
            var (c, s) = Turn;
            var x = d.X * c + d.Y * s;
            return new Vec2(Mirrored ? -x : x, -d.X * s + d.Y * c);
        }

        /// <summary>A project's point in the source's coordinates (<see cref="Map(Vec2)"/> undone).</summary>
        public Vec2 Unmap(Vec2 p) => UnmapDir(new Vec2(p.X - X, p.Y - Y));

        /// <summary>A direction's angle (degrees) as placed: a text's.</summary>
        public double Angle(double degrees) => (Mirrored ? -degrees : degrees) + Degrees;

        public double[] Matrix()
        {
            var (c, s) = Turn;
            var mx = Mirrored ? -1 : 1;
            return [mx * c, mx * s, 0, -s, c, 0, 0, 0, 1, X, Y, Z];
        }
    }

    // ------------------------------------------------------------ 3D

    /// <summary>
    /// The source's 3D merged by colour (once per source): each batch its triangles (positions, normals, indices as base64 of
    /// little-endian float32 and uint32), its edges (segments, float32), and the elements it holds as ranges of its indices
    /// ([sourceId, first, count]), for picking by (linkId, GlobalId). Coarse copies are not made here: the screen's own.
    /// </summary>
    public static JsonArray Batches(Source s) => new([.. Merge(s).Select(b => (JsonNode)b.ToJson())]);

    /// <summary>The batches as they are kept: packed arrays (the JSON is made when asked, so its base64 is never held).</summary>
    static IReadOnlyList<Packed> Merge(Source s)
    {
        if (s.Merged is { } done) return done;
        lock (s)
        {
            if (s.Merged is { } again) return again;
            var diff = s.Render ??= s.Session.Snapshot();
            var meshes = new Dictionary<string, SharedMesh>();
            foreach (var m in diff.Meshes ?? []) meshes[m.Id] = m;
            SharedMesh? MeshOf(string id) => meshes.GetValueOrDefault(id);
            var byColor = new Dictionary<string, Batch>(StringComparer.Ordinal);
            Batch BatchOf(string color) => byColor.TryGetValue(color, out var b) ? b : byColor[color] = new Batch(color);
            foreach (var item in diff.Render)
            {
                if (item.Positions.Length > 0 && item.Indices.Length > 0) BatchOf(item.Color).Add(item.NodeId, item.Positions, item.Normals, item.Indices, item.Edges, null);
                foreach (var p0 in item.Parts ?? [])
                {
                    if (p0.Of is { Source: { } src } && !meshes.ContainsKey(src.Id)) meshes[src.Id] = src;
                    if (p0.Placed(MeshOf) is not { } p || p.Indices.Length == 0) continue;
                    BatchOf(p.Color).Add(item.NodeId, p.Positions, p.Normals, p.Indices, p.Edges, null);
                }
                if (item.Instance is { } inst && MeshOf(inst.Mesh) is { } mesh)
                    foreach (var p in mesh.Parts)
                        if (p.Indices.Length > 0) BatchOf(p.Color).Add(item.NodeId, p.Positions, p.Normals, p.Indices, p.Edges, inst.Matrix);
            }
            s.Merged = [.. byColor.Values.Select(b => b.Pack())];
            // What drew it is not kept: the batches are.
            s.Render = null;
            return s.Merged;
        }
    }

    sealed class Batch(string color)
    {
        readonly List<float> pos = [], nrm = [], edges = [];
        readonly List<uint> idx = [];
        readonly List<(string Id, int First, int Count)> ranges = [];

        public void Add(string id, float[] p, float[] n, int[] t, float[] e, float[]? m)
        {
            var b = (uint)(pos.Count / 3);
            var first = idx.Count;
            for (var i = 0; i + 2 < p.Length; i += 3)
            {
                var (x, y, z) = (p[i], p[i + 1], p[i + 2]);
                if (m != null) (x, y, z) = (m[0] * x + m[3] * y + m[6] * z + m[9], m[1] * x + m[4] * y + m[7] * z + m[10], m[2] * x + m[5] * y + m[8] * z + m[11]);
                pos.Add(x); pos.Add(y); pos.Add(z);
                if (i + 2 < n.Length)
                {
                    var (a, c, d) = (n[i], n[i + 1], n[i + 2]);
                    if (m != null) (a, c, d) = (m[0] * a + m[3] * c + m[6] * d, m[1] * a + m[4] * c + m[7] * d, m[2] * a + m[5] * c + m[8] * d);
                    nrm.Add(a); nrm.Add(c); nrm.Add(d);
                }
                else { nrm.Add(0); nrm.Add(0); nrm.Add(1); }
            }
            foreach (var k in t) idx.Add(b + (uint)k);
            for (var i = 0; i + 2 < e.Length; i += 3)
            {
                var (x, y, z) = (e[i], e[i + 1], e[i + 2]);
                if (m != null) (x, y, z) = (m[0] * x + m[3] * y + m[6] * z + m[9], m[1] * x + m[4] * y + m[7] * z + m[10], m[2] * x + m[5] * y + m[8] * z + m[11]);
                edges.Add(x); edges.Add(y); edges.Add(z);
            }
            if (ranges.Count > 0 && ranges[^1].Id == id && ranges[^1].First + ranges[^1].Count == first) ranges[^1] = (id, ranges[^1].First, ranges[^1].Count + t.Length);
            else ranges.Add((id, first, t.Length));
        }

        public Packed Pack() => new(color, [.. pos], [.. nrm], [.. idx], [.. edges], [.. ranges]);
    }

    /// <summary>A colour's batch kept: its arrays as they are, its elements' ranges of indices.</summary>
    internal sealed record Packed(string Color, float[] Positions, float[] Normals, uint[] Indices, float[] Edges, (string Id, int First, int Count)[] Ranges)
    {
        static string B64<T>(T[] v) where T : unmanaged => Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(v.AsSpan()));

        public JsonObject ToJson() => new()
        {
            ["color"] = Color, ["vertices"] = Positions.Length / 3, ["triangles"] = Indices.Length / 3,
            ["positions"] = B64(Positions), ["normals"] = B64(Normals), ["indices"] = B64(Indices), ["edges"] = B64(Edges),
            ["elements"] = new JsonArray([.. Ranges.Select(r => (JsonNode)new JsonArray(r.Id, r.First, r.Count))]),
        };

        public long Bytes => (Positions.Length + Normals.Length + Indices.Length + Edges.Length) * 4L + Ranges.Length * 64L;
    }

    // ------------------------------------------------------------ drawings

    /// <summary>The source's storey at the elevation of the project's storey (±1 mm, as the import matches storeys), the link's raise counted.</summary>
    public static string? StoreyAt(Source s, double elevation, double z) =>
        s.Storeys.Where(st => Math.Abs(st.Elevation + z - elevation) <= 1e-3).Select(st => st.Id).FirstOrDefault();

    /// <summary>
    /// A source's view drawn by the source (cached: a source never changes while held): its lines, fills and texts as one mark in
    /// the source's drawing coordinates, and each element's pick mark (owner: the source's id; its lines on the PICK layer, its
    /// cut and filled loops in its data), what the project's views place under each link's key.
    /// </summary>
    public sealed record Drawn(IReadOnlyList<ViewMark> Drawing, IReadOnlyList<ViewMark> Picks)
    {
        PickIndex? index;

        /// <summary>Its pick marks indexed by where they lie (built once, when first asked: decision 4490).</summary>
        public PickIndex Index => LazyInitializer.EnsureInitialized(ref index, () => new PickIndex(Picks));
    }

    /// <summary>
    /// A source drawing's pick marks on a grid of cells (its own coordinates), so a pick near the cursor or in a box looks at the
    /// cells round it rather than at every element (decision 4490: linked elements are picked only near the cursor); and by the
    /// source's element, for the marks of the elements selected or tagged.
    /// </summary>
    public sealed class PickIndex
    {
        readonly IReadOnlyList<ViewMark> picks;
        readonly (Vec2 Min, Vec2 Max)[] boxes;
        readonly Dictionary<(int X, int Y), List<int>> cells = [];
        /// <summary>The marks too large for the cells (a slab over the whole storey): looked at by every ask.</summary>
        readonly List<int> large = [];
        readonly Dictionary<string, List<int>> byOwner = new(StringComparer.Ordinal);
        readonly double size;
        const int MaxCells = 1024;

        public PickIndex(IReadOnlyList<ViewMark> picks)
        {
            this.picks = picks;
            boxes = new (Vec2, Vec2)[picks.Count];
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (var i = 0; i < picks.Count; i++)
            {
                var b = BoxOf(picks[i]);
                boxes[i] = b;
                if (b.Min.X > b.Max.X) continue;
                x0 = Math.Min(x0, b.Min.X); y0 = Math.Min(y0, b.Min.Y); x1 = Math.Max(x1, b.Max.X); y1 = Math.Max(y1, b.Max.Y);
                if (picks[i].Owner is { } o) { if (!byOwner.TryGetValue(o, out var l)) byOwner[o] = l = []; l.Add(i); }
            }
            if (x0 <= x1) Extent = (new Vec2(x0, y0), new Vec2(x1, y1));
            // About a few marks a cell: the drawing's area shared among its marks.
            var area = x0 > x1 ? 1 : Math.Max(1e-6, (x1 - x0) * (y1 - y0));
            size = Math.Max(0.5, Math.Sqrt(area / Math.Max(1, picks.Count)) * 2);
            for (var i = 0; i < boxes.Length; i++)
            {
                var (lo, hi) = boxes[i];
                if (lo.X > hi.X) continue;
                var (a, b) = (Cell(lo), Cell(hi));
                if ((long)(b.X - a.X + 1) * (b.Y - a.Y + 1) > MaxCells) { large.Add(i); continue; }
                for (var x = a.X; x <= b.X; x++)
                    for (var y = a.Y; y <= b.Y; y++)
                    {
                        if (!cells.TryGetValue((x, y), out var l)) cells[(x, y)] = l = [];
                        l.Add(i);
                    }
            }
        }

        (int X, int Y) Cell(Vec2 p) => ((int)Math.Floor(Math.Clamp(p.X / size, -1e9, 1e9)), (int)Math.Floor(Math.Clamp(p.Y / size, -1e9, 1e9)));

        static (Vec2 Min, Vec2 Max) BoxOf(ViewMark m)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            void Add(double x, double y) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
            foreach (var (a, b, _, _, _, _) in m.Lines) { Add(a.X, a.Y); Add(b.X, b.Y); }
            if (m.Data?["loops"] is JsonArray loops)
                foreach (var l in loops.OfType<JsonArray>())
                    for (var i = 0; i + 1 < l.Count; i += 2) Add(Json.Number(l[i]) ?? 0, Json.Number(l[i + 1]) ?? 0);
            return (new Vec2(x0, y0), new Vec2(x1, y1));
        }

        public int Count => picks.Count;
        public ViewMark this[int i] => picks[i];
        /// <summary>Where its marks lie, in the source's drawing coordinates; null when it has none.</summary>
        public (Vec2 Min, Vec2 Max)? Extent { get; }

        /// <summary>The marks whose box meets the box from <paramref name="lo"/> to <paramref name="hi"/>, in the drawing's order.</summary>
        public List<int> Near(Vec2 lo, Vec2 hi)
        {
            var found = new HashSet<int>(large);
            var (a, b) = (Cell(lo), Cell(hi));
            if ((long)(b.X - a.X + 1) * (b.Y - a.Y + 1) > cells.Count)
                // A box over more cells than the drawing fills (a selection box over everything): the filled cells themselves.
                foreach (var ((x, y), l) in cells) { if (x >= a.X && x <= b.X && y >= a.Y && y <= b.Y) found.UnionWith(l); }
            else
                for (var x = a.X; x <= b.X; x++)
                    for (var y = a.Y; y <= b.Y; y++)
                        if (cells.TryGetValue((x, y), out var l)) found.UnionWith(l);
            var o = found.Where(i => boxes[i].Min.X <= hi.X && boxes[i].Max.X >= lo.X && boxes[i].Min.Y <= hi.Y && boxes[i].Max.Y >= lo.Y).ToList();
            o.Sort();
            return o;
        }

        /// <summary>The marks of the source's element <paramref name="sourceId"/>.</summary>
        public IReadOnlyList<int> Of(string sourceId) => byOwner.TryGetValue(sourceId, out var l) ? l : [];
    }

    static Drawn DrawnOf(Source s, string key, Func<Entity> view) => s.Drawings.GetOrAdd(key, _ =>
    {
        Views.Rendered r;
        var m = s.Session.Model;
        lock (s) r = Views.Render(s.Session.Reader, view(), print: true, insets: false, withMarks: false);
        var mk = new ViewMark(null);
        foreach (var pen in r.Pens)
        {
            var color = pen.Stroke ?? "#000000";
            foreach (var (a, b) in pen.Segments) mk.Lines.Add((a, b, pen.Layer, pen.Width, color, pen.Dash));
            if (pen.Fill is { } fill && pen.Loops.Count > 0) mk.Fills.Add((pen.Loops, fill));
            foreach (var t in pen.Texts) mk.Texts.Add((t, color));
        }
        // What picks each element: the drawing's own pick marks of the source's elements (never its annotations').
        var picks = r.Marks.Where(p => p.Pick && p.Owner is { } o && m.Get(o) is { } e && e.Class != IfcClass.Annotation).ToList();
        return new Drawn(mk.Lines.Count + mk.Fills.Count + mk.Texts.Count > 0 ? [mk] : [], picks);
    });

    /// <summary>
    /// The graphics a view's own row for a link gives its source's drawing (decision 391): displayed <c>custom</c>, the row's
    /// categories and classes over the source view's own (a structural link's rebar hidden in an architect's plan); else none
    /// (by linked view, decision 4377: the source's own graphics).
    /// </summary>
    static JsonObject? Overlay(JsonObject? row) =>
        row is null || (string?)row["display"] != "custom" ? null
        : new JsonObject { ["categories"] = row["categories"]?.DeepClone(), ["classes"] = row["classes"]?.DeepClone() };

    /// <summary>A source's view with the overlay's categories and classes over its graphics (its set's or its own); the view itself without one.</summary>
    static Entity WithOverlay(IModelView m, Entity view, JsonObject? overlay)
    {
        if (overlay == null) return view;
        var g = GraphicsSets.Of(m, view)?.DeepClone() as JsonObject ?? new JsonObject();
        foreach (var key in new[] { "categories", "classes" })
        {
            if (overlay[key] is not JsonObject rows) continue;
            var into = g[key] as JsonObject ?? new JsonObject();
            foreach (var (k, v) in rows) into[k] = v?.DeepClone();
            g[key] = into;
        }
        var attrs = view.CloneAttrs();
        attrs["graphics"] = g;
        attrs.Remove("graphicsSet");
        return view.With(attrs: attrs);
    }

    static string KeyOfOverlay(JsonObject? overlay) => overlay == null ? "" : "/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(overlay.ToJsonString())))[..16];

    /// <summary>
    /// The source's plan of a storey in its own coordinates: its own saved plan of that storey when it has one (by linked view,
    /// decision 4377), else its level's plan cut at <paramref name="cut"/>, drawn by its own resolver (<see cref="Views.Render"/>:
    /// its styles, pens and graphics), without its own marks (grids, levels, tags); a view's custom row for the link over its graphics.
    /// </summary>
    public static Drawn PlanOf(Source s, string storeyId, double cut, double scale, JsonObject? overlay = null)
    {
        var m = s.Session.Model;
        var own = m.OfClass(Views.Class).FirstOrDefault(v => v.Str("kind") == "plan" && v.Str("storeyId") == storeyId);
        var key = (own != null ? own.Id : $"{storeyId}@{cut:0.###}/{scale:0.#}") + KeyOfOverlay(overlay);
        return DrawnOf(s, key, () => WithOverlay(m, own ?? new Entity("plan:" + storeyId, Views.Class, "", new JsonObject { ["kind"] = "plan", ["storeyId"] = storeyId, ["cutHeight"] = cut, ["scale"] = scale }), overlay));
    }

    /// <summary>Where the source's merged 3D lies (its own coordinates); null when it shows nothing.</summary>
    public static (Vec3 Min, Vec3 Max)? ExtentOf(Source s)
    {
        if (s.Extent is { } done) return done;
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
        foreach (var b in Merge(s))
            for (var i = 0; i + 2 < b.Positions.Length; i += 3)
            {
                var (x, y, z) = (b.Positions[i], b.Positions[i + 1], b.Positions[i + 2]);
                if (x < x0) x0 = x; if (y < y0) y0 = y; if (z < z0) z0 = z;
                if (x > x1) x1 = x; if (y > y1) y1 = y; if (z > z1) z1 = z;
            }
        return s.Extent = x0 > x1 ? null : (new Vec3(x0, y0, z0), new Vec3(x1, y1, z1));
    }

    /// <summary>
    /// The source's section along the project's view frame <paramref name="f"/> (a plain section's or an elevation's: horizontal,
    /// up being up), the link's placement undone: the source draws its own section with the project's cut (an elevation's line
    /// moved back past the source, so it cuts nothing), in its drawing coordinates; <c>Flip</c> when the link is mirrored (the
    /// source then looks along its line the other way, its x read backwards). Null when the frame is not horizontal.
    /// </summary>
    public static (Drawn Drawn, bool Flip)? SectionOf(Source s, Placement at, ViewFrame f, string kind, double? depth, double scale, JsonObject? overlay = null)
    {
        if (Math.Abs(f.Up.Z - 1) > 1e-9 || Math.Abs(f.Dir.Z) > 1e-9) return null;
        var o = at.Unmap(new Vec2(f.Origin.X, f.Origin.Y));
        var r = at.UnmapDir(new Vec2(f.Right.X, f.Right.Y)).Normalized();
        var d = at.UnmapDir(new Vec2(f.Dir.X, f.Dir.Y)).Normalized();
        // A section looks to the left of its line: a mirrored link's frame looks to the right, so the line is drawn the other way.
        var flip = Vec2.Dot(r.Perp, d) < 0;
        var along = flip ? -r : r;
        if (kind == "elevation")
        {
            if (ExtentOf(s) is not var (lo, hi)) return null;
            var back = 0.0;
            foreach (var cx in new[] { lo.X, hi.X })
                foreach (var cy in new[] { lo.Y, hi.Y })
                    back = Math.Max(back, Vec2.Dot(o - new Vec2(cx, cy), d));
            o -= d * (back + 1);
            depth = null;
        }
        var b = o + along;
        static double R(double v) => Math.Round(v, 4);
        var key = $"{kind}:{R(o.X)},{R(o.Y)}>{R(b.X)},{R(b.Y)}/{depth?.ToString("0.###") ?? "-"}/{scale:0.#}" + KeyOfOverlay(overlay);
        var drawn = DrawnOf(s, key, () =>
        {
            var attrs = new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(o.X, o.Y), ["end"] = new JsonArray(b.X, b.Y), ["scale"] = scale };
            if (depth is { } dd) attrs["depth"] = dd;
            return WithOverlay(s.Session.Model, new Entity("section:link", Views.Class, "", attrs), overlay);
        });
        return (drawn, flip);
    }

    /// <summary>A source's drawing placed by a link, grey when halftone: a mark owned by no one (a link's lines are not the project's to pick).</summary>
    public static ViewMark Placed(IReadOnlyList<ViewMark> drawing, Func<Vec2, Vec2> map, Func<double, double> angle, string? grey)
    {
        var o = new ViewMark(null);
        foreach (var mk in drawing)
        {
            foreach (var (a, b, layer, width, color, dash) in mk.Lines) o.Lines.Add((map(a), map(b), layer, width, grey ?? color, dash));
            foreach (var (loops, color) in mk.Fills) o.Fills.Add(([.. loops.Select(l => (IReadOnlyList<Vec2>)[.. l.Select(map)])], grey ?? color));
            foreach (var (t, color) in mk.Texts) o.Texts.Add((t with { At = map(t.At), Angle = angle(t.Angle) }, grey ?? color));
        }
        return o;
    }

    /// <summary>
    /// Each element's pick mark placed by a link, owned by the element's key (linkId#GlobalId): a click, a selection box and the
    /// object snaps take it by its lines; its data says what it is (<c>linked</c>: its class and name) and its cut loops placed.
    /// </summary>
    public static IEnumerable<ViewMark> PlacedPicks(Source s, Entity link, IReadOnlyList<ViewMark> picks, Func<Vec2, Vec2> map)
    {
        if (SeedOf(link) is not { } seed) yield break;
        var ids = IdsOf(s, seed);
        var m = s.Session.Model;
        foreach (var p in picks)
        {
            if (p.Owner is not { } sourceId || !ids.Gids.TryGetValue(sourceId, out var gid) || m.Get(sourceId) is not { } e) continue;
            var mk = new ViewMark(KeyOf(link.Id, gid)) { Pick = true };
            foreach (var (a, b, layer, width, color, dash) in p.Lines) mk.Lines.Add((map(a), map(b), layer, width, color, dash));
            var data = new JsonObject { ["linked"] = new JsonObject { ["type"] = e.Class, ["name"] = e.Name, ["link"] = link.Id } };
            if (p.Data?["loops"] is JsonArray loops)
                data["loops"] = new JsonArray([.. loops.OfType<JsonArray>().Select(l =>
                {
                    var pts = l.Select(v => Json.Number(v) ?? 0).ToArray();
                    var q = new JsonArray();
                    for (var i = 0; i + 1 < pts.Length; i += 2) { var at = map(new Vec2(pts[i], pts[i + 1])); q.Add((JsonNode)Math.Round(at.X, 4)); q.Add((JsonNode)Math.Round(at.Y, 4)); }
                    return (JsonNode)q;
                })]);
            mk.Data = data;
            yield return mk;
        }
    }

    /// <summary>
    /// A separate link as a view shows it: its source's drawing of the view, the link's map from the source's drawing into the
    /// view's and back (a plan's placement, a section's flip and height), a text's angle, and its grey when halftone.
    /// </summary>
    public sealed record Shown(Entity Link, Source Source, Drawn Drawn, Func<Vec2, Vec2> Map, Func<Vec2, Vec2> Unmap, Func<double, double> Angle, string? Grey);

    /// <summary>
    /// The separate links a plan, a plain section or an elevation shows (docs/plan-federation-chunks.md, S2a–S2b): a plan of a
    /// storey the source's plan of the storey at the same height, a section or an elevation the source's section along the view's
    /// frame (with the project's cut). A link hidden (Manage → Links, the plan's own row, the view's Visibility / Graphics row) is
    /// not; a view's custom row lays its categories and classes over the source's graphics.
    /// </summary>
    public static IEnumerable<Shown> ShownIn(IModelView model, Entity view, string kind, ViewFrame frame, double scale, string? projectPath)
    {
        if (kind is not ("plan" or "section" or "elevation")) yield break;
        var links = Links.All(model).Where(IsSeparate).ToList();
        if (links.Count == 0) yield break;
        // A section across an element, or developed along a path, is not drawn through links (yet): its frame is not one plane's.
        if (kind == "section" && (SectionPaths.Developed(view) || SectionPaths.Points(view).Count < 2)) yield break;
        Entity? storey = null;
        if (kind == "plan" && (view.Str("storeyId") is not { } storeyId || (storey = model.Get(storeyId)) == null)) yield break;
        var vg = VisibilityGraphics.Of(model, view);
        var cut = view.NumOrNull("cutHeight") ?? Views.DefaultCut;
        foreach (var link in links)
        {
            var row = vg.LinkRow(link.Id);
            if (!Links.Visible(link) || ViewReferences.UseOf(view, link.Id) is { Visible: false } || row?["hidden"] is JsonValue h && h.TryGetValue<bool>(out var hid) && hid) continue;
            if (Of(link, projectPath) is not { } s) continue;
            var at = Placement.Of(link);
            var grey = Links.IsHalftone(link) || row?["halftone"] is JsonValue ht && ht.TryGetValue<bool>(out var half) && half ? vg.HalftoneColor : null;
            var overlay = Overlay(row);
            if (kind == "plan")
            {
                if (StoreyAt(s, storey!.Num("elevation"), at.Z) is not { } own) continue;
                yield return new Shown(link, s, PlanOf(s, own, cut, scale, overlay), at.Map, at.Unmap, at.Angle, grey);
            }
            else
            {
                if (SectionOf(s, at, frame, kind, view.NumOrNull("depth"), scale, overlay) is not var (d, flip)) continue;
                var dy = at.Z - frame.Origin.Z;
                Func<Vec2, Vec2> map = flip ? p => new Vec2(-p.X, p.Y + dy) : p => new Vec2(p.X, p.Y + dy);
                Func<Vec2, Vec2> unmap = flip ? p => new Vec2(-p.X, p.Y - dy) : p => new Vec2(p.X, p.Y - dy);
                yield return new Shown(link, s, d, map, unmap, a => a, grey);
            }
        }
    }

    /// <summary>
    /// A project's plans, sections and elevations show its separate links (<see cref="ShownIn"/>), placed, on screen and on sheets
    /// alike; halftone ones in the halftone grey. Their elements' pick marks are not sent with the drawing (decision 4490: one a
    /// linked element made the drawing grow with every link): the interface asks for those near the cursor (<see cref="PicksIn"/>).
    /// </summary>
    public sealed class PlanMarks : IViewAnnotations
    {
        public IEnumerable<ViewMark> Marks(ViewContext c)
        {
            foreach (var x in ShownIn(c.Model, c.View, c.Kind, c.Frame, c.Scale, c.Query?.ProjectPath))
                if (x.Drawn.Drawing.Count > 0) yield return Placed(x.Drawn.Drawing, x.Map, x.Angle, x.Grey);
        }
    }

    /// <summary>
    /// What the interface asks a view for of its linked elements (decision 4490): those near a point (within a radius, in the view's
    /// drawing coordinates), those whose box meets a box (a selection box's), or those named by their keys (the selection's, the
    /// tags' targets); one of the three.
    /// </summary>
    public sealed record PickAsk(Vec2? At = null, double Radius = 0.5, (Vec2 Min, Vec2 Max)? Box = null, IReadOnlyCollection<string>? Ids = null);

    /// <summary>
    /// The pick marks of a view's linked elements an ask names (<see cref="PickAsk"/>), placed as the drawing places the links:
    /// each under its key (linkId#GlobalId), its lines and cut loops, its class and name. Found through each source drawing's
    /// <see cref="PickIndex"/>, built once: an ask looks at the cells round it, never at every element.
    /// </summary>
    public static List<ViewMark> PicksIn(IQueryContext q, Entity view, PickAsk ask)
    {
        var kind = view.Str("kind") ?? "plan";
        var o = new List<ViewMark>();
        if (kind is not ("plan" or "section" or "elevation") || !Links.All(q.Model).Any(IsSeparate)) return o;
        ViewFrame frame = default!;
        if (kind != "plan") { if (FrameOf(q, view) is not { } f) return o; frame = f; }
        var scale = view.NumOrNull("scale") ?? 100;
        // Keys by link: the GlobalIds asked of each.
        var wanted = ask.Ids?.Select(Split).OfType<(string LinkId, string GlobalId)>().GroupBy(k => k.LinkId).ToDictionary(g => g.Key, g => g.Select(k => k.GlobalId).ToList());
        foreach (var x in ShownIn(q.Model, view, kind, frame, scale, q.ProjectPath))
        {
            var index = x.Drawn.Index;
            IEnumerable<int> found;
            if (wanted != null)
            {
                if (!wanted.TryGetValue(x.Link.Id, out var gids) || SeedOf(x.Link) is not { } seed) continue;
                var ids = IdsOf(x.Source, seed);
                found = gids.SelectMany(g => ids.Sources.TryGetValue(g, out var sid) ? index.Of(sid) : []).Distinct().Order();
            }
            else if (ask.At is { } at)
            {
                var c = x.Unmap(at);
                var r = Math.Max(0, ask.Radius);
                found = index.Near(new Vec2(c.X - r, c.Y - r), new Vec2(c.X + r, c.Y + r));
            }
            else if (ask.Box is var (lo, hi))
            {
                // The box's corners in the source's coordinates (turned, it may be mirrored): the box round them.
                var pts = new[] { lo, new Vec2(hi.X, lo.Y), hi, new Vec2(lo.X, hi.Y) }.Select(x.Unmap).ToList();
                found = index.Near(new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
            }
            else continue;
            o.AddRange(PlacedPicks(x.Source, x.Link, [.. found.Select(i => index[i])], x.Map));
        }
        return o;
    }

    /// <summary>
    /// Where each link a view shows lies in it (its elements' box, placed): what the interface frames with the rest (fit, the
    /// model's frame), now that no pick mark of a linked element comes with the drawing.
    /// </summary>
    public static JsonArray? BoxesIn(IQueryContext q, Entity view, ViewFrame? frame)
    {
        var kind = view.Str("kind") ?? "plan";
        if (kind is not ("plan" or "section" or "elevation") || (kind != "plan" && frame == null) || !Links.All(q.Model).Any(IsSeparate)) return null;
        var o = new JsonArray();
        foreach (var x in ShownIn(q.Model, view, kind, frame!, view.NumOrNull("scale") ?? 100, q.ProjectPath))
        {
            if (x.Drawn.Index.Extent is not var (lo, hi)) continue;
            var pts = new[] { lo, new Vec2(hi.X, lo.Y), hi, new Vec2(lo.X, hi.Y) }.Select(x.Map).ToList();
            o.Add((JsonNode)new JsonObject
            {
                ["id"] = x.Link.Id,
                ["box"] = new JsonArray([.. new[] { pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y) }.Select(v => (JsonNode)Math.Round(v, 4))]),
            });
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>The pick marks for the interface, as the drawing's marks are written (id, segments, data, pick).</summary>
    public static JsonObject PicksJson(IEnumerable<ViewMark> marks) => new()
    {
        ["marks"] = new JsonArray([.. marks.Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Owner,
            ["segments"] = new JsonArray([.. x.Lines.SelectMany(l => new[] { l.A.X, l.A.Y, l.B.X, l.B.Y }).Select(v => (JsonNode)Math.Round(v, 5))]),
            ["data"] = x.Data?.DeepClone(),
            ["pick"] = true,
        })]),
    };

    /// <summary>A section's or an elevation's frame, worked out once a model revision (an elevation's reads the model's extent).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, Tuple<long, ViewFrame?>> frames = new();

    static ViewFrame? FrameOf(IQueryContext q, Entity view)
    {
        var rev = q.Model.Revision;
        if (frames.TryGetValue(view, out var hit) && hit.Item1 == rev) return hit.Item2;
        var spec = view.Str("kind") == "elevation" ? Views.SpecOf(q, view) : Views.Spec(q.Model, view, [], q.Services).Spec;
        frames.AddOrUpdate(view, Tuple.Create(rev, spec?.Frame));
        return spec?.Frame;
    }

    static JsonArray? Arr(JsonNode? n) => n as JsonArray;

    static Vec2? Pt(JsonNode? n) => n is JsonArray a && a.Count >= 2 && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y ? new Vec2(x, y) : null;

    /// <summary>The ask of <c>link.pickNear</c>: <c>at</c> with <c>radius</c>, a <c>box</c> [x0, y0, x1, y1], or <c>ids</c>.</summary>
    static PickAsk AskOf(JsonObject a)
    {
        if (Arr(a["ids"]) is { } ids) return new PickAsk(Ids: [.. ids.Select(v => (string?)v).OfType<string>()]);
        if (Arr(a["box"]) is { Count: >= 4 } b && b.Select(v => Json.Number(v)).ToArray() is [double x0, double y0, double x1, double y1, ..])
            return new PickAsk(Box: (new Vec2(Math.Min(x0, x1), Math.Min(y0, y1)), new Vec2(Math.Max(x0, x1), Math.Max(y0, y1))));
        if (Pt(a["at"]) is { } at) return new PickAsk(At: at, Radius: Math.Clamp(Json.Number(a["radius"]) ?? 0.5, 0, 1000));
        throw new CommandException("Ask for the linked elements near a point (at, radius), in a box or by their keys (ids).");
    }

    // ------------------------------------------------------------ reports

    /// <summary>The held sources as Manage → Links and the memory report name them: their hash, file, the links of this project placing them, elements and bytes.</summary>
    public static JsonArray Report(IModelView model)
    {
        var o = new JsonArray();
        foreach (var s in held.Values.OrderBy(s => s.File, StringComparer.OrdinalIgnoreCase))
        {
            var links = Links.All(model).Where(l => IsSeparate(l) && HashOfLink(l) == s.Hash).Select(l => (JsonNode)l.Id).ToArray();
            o.Add((JsonNode)new JsonObject { ["hash"] = s.Hash, ["file"] = s.File, ["links"] = new JsonArray(links), ["elements"] = s.Elements, ["storeys"] = s.Storeys.Count, ["bytes"] = s.Bytes, ["length"] = s.Length });
        }
        return o;
    }

    /// <summary>A separate link's 3D for the view: the batches of its source and the link's matrix, halftone and shown.</summary>
    public static JsonObject MeshesOf(IModelView model, Entity link, string? projectPath)
    {
        if (!IsSeparate(link)) throw new CommandException("This link is not held apart: its elements are in the model.");
        var s = Of(link, projectPath);
        // The 3D view's own row for the link (its Visibility / Graphics): hidden or halftone there.
        var row = GraphicsSets.Of(model, GraphicsSets.As3dView(model))?["links"]?[link.Id] as JsonObject;
        static bool True(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        var o = new JsonObject
        {
            ["id"] = link.Id, ["hash"] = HashOfLink(link), ["visible"] = Links.Visible(link) && !True(row?["hidden"]), ["halftone"] = Links.IsHalftone(link) || True(row?["halftone"]),
            ["matrix"] = new JsonArray([.. Placement.Of(link).Matrix().Select(v => (JsonNode)Math.Round(v, 9))]), ["seed"] = SeedOf(link),
        };
        if (s == null) { o["missing"] = true; o["batches"] = new JsonArray(); return o; }
        o["batches"] = Batches(s);
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Service<IViewAnnotations>(new PlanMarks());
        r.Query("link.models", (q, _) => Report(q.Model));
        r.Query("link.meshes", (q, a) => MeshesOf(q.Model, Links.Require(q.Model, (string?)a["id"]), q.ProjectPath));
        // A view's linked elements near the cursor, in a box or by their keys (decision 4490): the drawing sends none of their pick marks.
        r.Query("link.pickNear", (q, a) => PicksJson(PicksIn(q, Views.Find(q.Model, (string?)a["view"] ?? (string?)a["id"] ?? "") ?? throw new CommandException("There is no such view."), AskOf(a))));
        // A linked element's properties, read-only, by its key (linkId#GlobalId): the Properties panel's, a script's.
        r.Query("link.element", (q, a) => ElementJson(ElementOf(q.Model, (string?)a["id"], q.ProjectPath)
            ?? throw new CommandException("There is no such linked element: its link is gone, held elsewhere, or its project no longer has it.")));
    }
}
