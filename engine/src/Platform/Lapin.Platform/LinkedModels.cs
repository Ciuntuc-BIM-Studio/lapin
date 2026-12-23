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
        internal readonly ConcurrentDictionary<string, IReadOnlyList<ViewMark>> Plans = new();
        public DateTime UsedAt { get; internal set; } = DateTime.UtcNow;
    }

    static readonly ConcurrentDictionary<string, Source> held = new();
    static readonly ConcurrentDictionary<string, byte[]> kept = new();
    static readonly object loading = new();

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
            try { if (System.IO.File.Exists(path)) return Hold(System.IO.File.ReadAllBytes(path), link.Str("file") ?? System.IO.Path.GetFileName(path)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or CommandException) { }
        }
        return null;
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
    public static void Clear() { held.Clear(); kept.Clear(); }

    /// <summary>The GlobalId a link with this seed gives the source's element <paramref name="sourceId"/>: the import's own (<c>HotLinks.Seeded</c>).</summary>
    public static string IdOf(string seed, string sourceId) =>
        GlobalId.FromGuid(new Guid(MD5.HashData(Encoding.UTF8.GetBytes(seed + "/" + sourceId))));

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
    /// The source's plan of a storey in its own coordinates (cached: a source never changes while held): its own saved plan of
    /// that storey when it has one (by linked view, decision 4377), else its level's plan cut at <paramref name="cut"/>, drawn by
    /// its own resolver (<see cref="Views.Render"/>: its styles, pens and graphics), without its own marks (grids, levels, tags).
    /// </summary>
    public static IReadOnlyList<ViewMark> PlanOf(Source s, string storeyId, double cut, double scale)
    {
        var m = s.Session.Model;
        var own = m.OfClass(Views.Class).FirstOrDefault(v => v.Str("kind") == "plan" && v.Str("storeyId") == storeyId);
        var key = own != null ? own.Id : $"{storeyId}@{cut:0.###}/{scale:0.#}";
        return s.Plans.GetOrAdd(key, _ =>
        {
            var view = own ?? new Entity("plan:" + storeyId, Views.Class, "", new JsonObject { ["kind"] = "plan", ["storeyId"] = storeyId, ["cutHeight"] = cut, ["scale"] = scale });
            Views.Rendered r;
            lock (s) r = Views.Render(s.Session.Reader, view, print: true, insets: false, withMarks: false);
            var mk = new ViewMark(null);
            foreach (var pen in r.Pens)
            {
                var color = pen.Stroke ?? "#000000";
                foreach (var (a, b) in pen.Segments) mk.Lines.Add((a, b, pen.Layer, pen.Width, color, pen.Dash));
                if (pen.Fill is { } fill && pen.Loops.Count > 0) mk.Fills.Add((pen.Loops, fill));
                foreach (var t in pen.Texts) mk.Texts.Add((t, color));
            }
            return mk.Lines.Count + mk.Fills.Count + mk.Texts.Count > 0 ? [mk] : [];
        });
    }

    /// <summary>A source's plan placed by a link, grey when halftone: a mark owned by no one (a link's lines are not the project's to pick).</summary>
    public static ViewMark Placed(IReadOnlyList<ViewMark> plan, Placement at, string? grey)
    {
        var o = new ViewMark(null);
        foreach (var mk in plan)
        {
            foreach (var (a, b, layer, width, color, dash) in mk.Lines) o.Lines.Add((at.Map(a), at.Map(b), layer, width, grey ?? color, dash));
            foreach (var (loops, color) in mk.Fills) o.Fills.Add(([.. loops.Select(l => (IReadOnlyList<Vec2>)[.. l.Select(at.Map)])], grey ?? color));
            foreach (var (t, color) in mk.Texts) o.Texts.Add((t with { At = at.Map(t.At), Angle = at.Angle(t.Angle) }, grey ?? color));
        }
        return o;
    }

    /// <summary>
    /// A project's plan of a storey shows its separate links' plans of the storey at the same height, placed, on screen and on
    /// sheets alike; a hidden link (or one the plan's own row hides) none; a halftone link's in the halftone grey.
    /// </summary>
    public sealed class PlanMarks : IViewAnnotations
    {
        public IEnumerable<ViewMark> Marks(ViewContext c)
        {
            if (c.Kind != "plan" || c.View.Str("storeyId") is not { } storeyId || c.Model.Get(storeyId) is not { } storey) yield break;
            var links = Links.All(c.Model).Where(IsSeparate).ToList();
            if (links.Count == 0) yield break;
            var elevation = storey.Num("elevation");
            var cut = c.View.NumOrNull("cutHeight") ?? Views.DefaultCut;
            foreach (var link in links)
            {
                if (!Links.Visible(link) || ViewReferences.UseOf(c.View, link.Id) is { Visible: false }) continue;
                if (Of(link, c.Query?.ProjectPath) is not { } s) continue;
                var at = Placement.Of(link);
                if (StoreyAt(s, elevation, at.Z) is not { } own) continue;
                var plan = PlanOf(s, own, cut, c.Scale);
                if (plan.Count == 0) continue;
                yield return Placed(plan, at, Links.IsHalftone(link) ? Halftones.ColorOf(c.Model) : null);
            }
        }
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
        var o = new JsonObject
        {
            ["id"] = link.Id, ["hash"] = HashOfLink(link), ["visible"] = Links.Visible(link), ["halftone"] = Links.IsHalftone(link),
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
    }
}
