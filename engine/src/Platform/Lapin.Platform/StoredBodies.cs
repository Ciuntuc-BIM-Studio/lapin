using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// An element whose body came with it (a reference from an IFC file): the
/// triangles are kept in its <c>body</c> attribute, in metres, world
/// coordinates, and drawn as they are. Such an element is shown, measured and
/// snapped to, never edited; its class stays what the file said. An element
/// the file gave only a 2D representation has no parts (<see cref="Plan2d"/>).
/// <para>
/// Or its body is shared (docs/plan-instancing.md): a <see cref="SharedClass"/>
/// holds it once, in its own coordinates, and the element names it
/// (<see cref="BodyOf"/>) with where it stands (<see cref="XfKey"/>: 12
/// numbers, the images of the X, Y and Z axes and of the origin).
/// </para>
/// </summary>
public static class StoredBodies
{
    public const string Key = "body";
    public const string SharedClass = "LapinSharedBody";
    public const string BodyOf = "bodyOf";
    public const string XfKey = "xf";
    /// <summary>Where a Studio solid made from a body keeps its triangles (its own geometry, not a stored body's): like a stored body, never sent as props.</summary>
    public const string SolidBodyKey = "solidBody";

    /// <summary>
    /// A reference's body before its openings cut it (docs/spec-ifc.md, Golurile referințelor), as <see cref="Key"/> holds
    /// it: kept only where the import cut <see cref="Key"/>, read only by a geometry asked for uncut (an IFC export,
    /// <see cref="GeometryOptions"/>), so the views, the drawings and the quantities stay on the cut body.
    /// </summary>
    public const string UncutKey = "bodyUncut";

    /// <summary>
    /// The openings a reference's file voided it with, kept with the reference rather than as entities of their own (nothing
    /// that lists, selects, schedules or plans elements ever meets them): each an object with the opening's GlobalId
    /// (<c>id</c>), <c>name</c>, IFC <c>class</c>, <c>predefined</c> type, the IfcRelVoidsElement's GlobalId (<c>rel</c>), its
    /// <c>body</c> (a stored body, world coordinates) and the elements filling it (<c>fills</c>: each <c>id</c>, the filler's
    /// GlobalId, and <c>rel</c>, the IfcRelFillsElement's). Written back by the IFC export.
    /// </summary>
    public const string OpeningsKey = "ifcOpenings";

    /// <summary>The attributes a stored body's element keeps for the export alone: never sent as props, never carried into a solid made of it.</summary>
    public static readonly string[] ExportOnly = [UncutKey, OpeningsKey];

    /// <summary>
    /// A reference whose body cuts the native elements it overlaps, as it stands (decision 1008): a source that settles every
    /// intersection itself gives bodies that never overlap (Archicad's walls, slabs, columns, beams and roofs, each skin by its
    /// building material's priority), so what a native element shares with one is what the source took off it. Set by the source's
    /// translator, which marks the cut order too (<see cref="CutOrder.MarkBodiesCut"/>), so a project without any never looks for them;
    /// a reference without it cuts nothing, as before.
    /// </summary>
    public const string CutsKey = "cutsByBody";

    /// <summary>
    /// The tag of a reference's body cutting as it stands: its faces within <see cref="CutterFlush"/> of a part's are that face (a
    /// source giving one element's corners to 0.1 mm and another's to the micrometre, Archicad's footing under a wall's insulation:
    /// a 37 µm sliver of the skin was left along it).
    /// </summary>
    public const string CutterTag = "reference-body";
    public const double CutterFlush = 1e-4;

    /// <summary>
    /// Whether loops of corners (a body's faces, outer and holes) close it watertight: each edge met once the other way, corners
    /// matched where they stand to a micrometre. A body cuts only so (decision 1008): one open edge, or a corner of one face on
    /// another's edge, and the boolean refuses the cut.
    /// </summary>
    public static bool Watertight(IEnumerable<Vec3[]> loops)
    {
        var key = new Dictionary<(long, long, long), int>();
        int K(Vec3 v) { var k = ((long)Math.Round(v.X * 1e6), (long)Math.Round(v.Y * 1e6), (long)Math.Round(v.Z * 1e6)); if (!key.TryGetValue(k, out var i)) key[k] = i = key.Count; return i; }
        var edges = new Dictionary<(int, int), int>();
        foreach (var loop in loops)
            for (var i = 0; i < loop.Length; i++)
            {
                var (a, b) = (K(loop[i]), K(loop[(i + 1) % loop.Length]));
                if (a != b) edges[(a, b)] = edges.GetValueOrDefault((a, b)) + 1;
            }
        foreach (var ((a, b), n) in edges)
            if (n != 1 || edges.GetValueOrDefault((b, a)) != 1) return false;
        return edges.Count > 0;
    }

    /// <summary>Whether an element cuts as its stored body stands (<see cref="CutsKey"/>).</summary>
    public static bool Cuts(Entity e) => e.Attrs[CutsKey] is JsonValue v && v.TryGetValue(out bool b) && b && Has(e);

    /// <summary>
    /// Whether a stored body came from a BIM file (an IFC reference, a Fragments or BOS item), which stays where the file put it
    /// (Copy to storeys refuses it); a mesh's (OBJ, STL, glTF, GLB, PLY, COLLADA) or a script's is the project's own to copy.
    /// </summary>
    public static bool FromBimFile(Entity e) =>
        Has(e) && (ReferenceLayers.IsReference(e) || e.Attrs["fragment"] is JsonObject || e.Attrs["bos"] is JsonObject);

    /// <summary>An element drawn from a stored body: its own, or a shared one.</summary>
    public static bool Has(Entity e) => e.Class != SharedClass && (e.Attrs[Key] is JsonObject || e.Attrs[BodyOf] is JsonValue);

    /// <summary>The shared body an element is an instance of, and where it stands.</summary>
    public static (string Body, double[] Xf)? InstanceOf(Entity e)
    {
        if ((string?)e.Attrs[BodyOf] is not { } body || e.Attrs[XfKey] is not JsonArray a || a.Count != 12) return null;
        var xf = new double[12];
        for (var i = 0; i < 12; i++) xf[i] = Json.Number(a[i]) ?? 0;
        return (body, xf);
    }

    /// <summary>
    /// An instance's 12 numbers as the attribute holds them: to 12 significant digits and never fewer than 9 decimals,
    /// since a body in millimetres has axes some 0.001 long, which 9 decimals alone would leave a millionth out of square.
    /// </summary>
    public static JsonArray WriteXf(IReadOnlyList<double> xf) => new([.. xf.Select(v => (JsonNode)Precise(v))]);

    static double Precise(double v) =>
        v == 0 || !double.IsFinite(v) ? 0 : Math.Round(v, Math.Clamp(Math.Max(9, 11 - (int)Math.Floor(Math.Log10(Math.Abs(v)))), 0, 15));

    /// <summary>A point placed by an instance's 12 numbers.</summary>
    public static Vec3 Apply(double[] m, Vec3 p) =>
        new(m[9] + m[0] * p.X + m[3] * p.Y + m[6] * p.Z, m[10] + m[1] * p.X + m[4] * p.Y + m[7] * p.Z, m[11] + m[2] * p.X + m[5] * p.Y + m[8] * p.Z);

    /// <summary>
    /// The parts as the attribute holds them: coordinates to 0,1 mm, triangles by vertex index, each list
    /// one base64 string (<c>v64</c>: doubles, <c>t64</c>: ints, little-endian). A number per JSON node
    /// was some fifty bytes: a 6.8 million triangle body was 31 million nodes. Bodies written before
    /// (<c>v</c>, <c>t</c> as arrays) are read as they are (<see cref="ReadPart"/>).
    /// </summary>
    /// <param name="materials">Each part's material (a material's id, or a name), by the parts' order; null, or a null in it: none (it draws by its element's).</param>
    public static JsonObject Write(IEnumerable<(string Name, string Color, IReadOnlyList<Vec3> Vertices, IReadOnlyList<(int A, int B, int C)> Triangles)> parts, IReadOnlyList<string?>? materials = null)
    {
        var list = new JsonArray();
        var index = 0;
        foreach (var p in parts)
        {
            var material = materials != null && index < materials.Count ? materials[index] : null;
            index++;
            var v = new double[p.Vertices.Count * 3];
            for (var i = 0; i < p.Vertices.Count; i++) { var q = p.Vertices[i]; v[3 * i] = Math.Round(q.X, 4); v[3 * i + 1] = Math.Round(q.Y, 4); v[3 * i + 2] = Math.Round(q.Z, 4); }
            var t = new int[p.Triangles.Count * 3];
            for (var i = 0; i < p.Triangles.Count; i++) { var (a, b, c) = p.Triangles[i]; t[3 * i] = a; t[3 * i + 1] = b; t[3 * i + 2] = c; }
            list.Add((JsonNode)WritePart(p.Name, p.Color, v, t, material));
        }
        return new JsonObject { ["parts"] = list };
    }

    /// <summary>One part: its name, colour, coordinates (x y z …) and triangles (a b c …); its material when it has one.</summary>
    public static JsonObject WritePart(string name, string color, double[] v, int[] t, string? material = null)
    {
        var o = new JsonObject
        {
            ["name"] = name, ["color"] = color,
            ["v64"] = Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(v.AsSpan())),
            ["t64"] = Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(t.AsSpan())),
        };
        if (material != null) o["material"] = material;
        return o;
    }

    /// <summary>A part's coordinates and triangles, as written now (base64) or before (arrays).</summary>
    public static (double[] V, int[] T) ReadPart(JsonObject p)
    {
        double[] v;
        if ((string?)p["v64"] is { } v64) v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, double>(Convert.FromBase64String(v64)).ToArray();
        else v = (p["v"] as JsonArray)?.Select(x => Json.Number(x) ?? 0).ToArray() ?? [];
        int[] t;
        if ((string?)p["t64"] is { } t64) t = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(Convert.FromBase64String(t64)).ToArray();
        else t = (p["t"] as JsonArray)?.Select(x => (int)(Json.Number(x) ?? -1)).ToArray() ?? [];
        return (v, t);
    }

    /// <summary>The stored body as geometry: a solid of triangles per part; an instance's, the shared parts placed.</summary>
    public static ElementGeometry? Geometry(Entity e, IModelView model, IServices services) => Geometry(e, model, services, split: false);

    /// <summary>
    /// The stored body as the session builds it for the views (decision 400): split by the layers its file gave it
    /// (<see cref="ReferenceLayers"/>), never for an export (the file's body goes back as it came); what reads the file's
    /// triangles themselves (recognition, a Studio solid made of it) asks <see cref="Geometry(Entity, IModelView, IServices)"/>.
    /// </summary>
    public static ElementGeometry? ViewGeometry(Entity e, IModelView model, IServices services) => Geometry(e, model, services, split: true);

    static ElementGeometry? Geometry(Entity e, IModelView model, IServices services, bool split)
    {
        // Uncut when asked (an export writing the openings itself) and the import kept the body before the cut: its own, in
        // world coordinates, even where the cut body is an instance of one shared by its content.
        if (e.Attrs[UncutKey] is JsonObject uncut && services?.Get<GeometryOptions>()?.CutOpenings == false)
            return new ElementGeometry(_shared.GetValue(uncut, b => Parts(b)), Plan2d.Has(e) ? Plan2d.PlanItems(e) : null);
        var layered = split && services?.Get<GeometryOptions>()?.CutOpenings != false && ReferenceLayers.Of(model, e) is { Layers.Count: > 1 };
        if (InstanceOf(e) is var (bodyId, xf))
        {
            if (model.Get(bodyId) is not { Class: SharedClass } shared) return new ElementGeometry([], null, null, [$"The shared body {bodyId} is missing."]);
            var placed = SharedParts(shared).Select(p => p with { Solid = Place(p.Solid, xf) }).ToList();
            if (layered && ReferenceLayers.Split(model, e, placed, services) is var layers && !ReferenceEquals(layers, placed))
                return new ElementGeometry(layers, Plan2d.Has(e) ? Plan2d.PlanItems(e) : null);
            return new ElementGeometry(placed, Plan2d.Has(e) ? Plan2d.PlanItems(e) : null, Instance: new SharedInstance(bodyId, xf));
        }
        if (e.Attrs[Key] is not JsonObject body) return null;
        IReadOnlyList<GeometryPart> parts = _shared.GetValue(body, b => Parts(b));
        if (layered) parts = _layered.GetValue(body, _ => new LayeredParts(ReferenceLayers.Split(model, e, parts, services))).Parts;
        return new ElementGeometry(parts, Plan2d.Has(e) ? Plan2d.PlanItems(e) : null);
    }

    sealed record LayeredParts(IReadOnlyList<GeometryPart> Parts);

    /// <summary>A reference's body split by its layers, once for as long as it is the same body (on opening a project, every snapshot).</summary>
    static readonly ConditionalWeakTable<JsonObject, LayeredParts> _layered = [];

    /// <summary>
    /// The parts of every stored body, built once for as long as it is the same body: a snapshot, an opened
    /// project and every rebuild took them again from the triangles (a 6.8 million triangle Revit body, 40 s each time).
    /// </summary>
    static readonly ConditionalWeakTable<JsonObject, List<GeometryPart>> _shared = [];

    /// <summary>
    /// Above this many triangles a part is a mesh part (<see cref="GeometryPart.Mesh"/>): drawn as a mesh, its solid (a face
    /// per triangle, no coplanar ones merged, which costs more than it gives on a curved mesh that big) made when asked for.
    /// </summary>
    const int MeshFrom = 100_000;

    /// <summary>A stored body's parts (one an attribute holds: a reference's kept opening's, <see cref="OpeningsKey"/>), built once for as long as it is the same body.</summary>
    public static IReadOnlyList<GeometryPart> PartsOf(JsonObject body) => _shared.GetValue(body, b => Parts(b));

    /// <summary>A shared body's parts in its own coordinates, built once for as long as the body is the same.</summary>
    public static IReadOnlyList<GeometryPart> SharedParts(Entity shared) =>
        shared.Attrs[Key] is JsonObject body ? _shared.GetValue(body, b => Parts(b)) : [];

    /// <summary>
    /// A solid placed by an instance's numbers. A move alone keeps its faces; a turn
    /// turns their normals; any other map (a scale) derives them again.
    /// </summary>
    public static Solid Place(Solid s, double[] m)
    {
        var verts = new Vec3[s.Vertices.Length];
        for (var i = 0; i < verts.Length; i++) verts[i] = Apply(m, s.Vertices[i]);
        Vec3 x = new(m[0], m[1], m[2]), y = new(m[3], m[4], m[5]), z = new(m[6], m[7], m[8]);
        const double eps = 1e-9;
        if ((x - new Vec3(1, 0, 0)).Length < eps && (y - new Vec3(0, 1, 0)).Length < eps && (z - new Vec3(0, 0, 1)).Length < eps)
            return SmoothBodies.Carry(s with { Vertices = verts }, s);
        var rigid = Math.Abs(x.Length - 1) < 1e-6 && Math.Abs(y.Length - 1) < 1e-6 && Math.Abs(z.Length - 1) < 1e-6
            && Math.Abs(Vec3.Dot(x, y)) < 1e-6 && Math.Abs(Vec3.Dot(y, z)) < 1e-6 && Math.Abs(Vec3.Dot(x, z)) < 1e-6
            && Vec3.Dot(Vec3.Cross(x, y), z) > 0;
        if (rigid)
            return SmoothBodies.Carry(s with { Vertices = verts, Faces = [.. s.Faces.Select(f => f with { Normal = x * f.Normal.X + y * f.Normal.Y + z * f.Normal.Z })] }, s);
        return SolidBuilder.Transform(s, p => Apply(m, p));
    }

    /// <summary>A mesh as a solid with a face per triangle (those with no area left out).</summary>
    static Solid FaceSolid(double[] v, int[] t)
    {
        var vertices = new Vec3[v.Length / 3];
        for (var k = 0; k < vertices.Length; k++) vertices[k] = new Vec3(v[3 * k], v[3 * k + 1], v[3 * k + 2]);
        var faces = new List<Face>(t.Length / 3);
        for (var k = 0; k + 2 < t.Length; k += 3)
        {
            int a = t[k], b = t[k + 1], c = t[k + 2];
            if (a < 0 || b < 0 || c < 0 || a >= vertices.Length || b >= vertices.Length || c >= vertices.Length) continue;
            var n = Vec3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (n.Length < 1e-14) continue;
            faces.Add(new Face([a, b, c], [], n.Normalized()));
        }
        return new Solid(vertices, [.. faces]);
    }

    /// <summary>A stored part's flag: its flats stand for a smooth surface (decision 3406), drawn without the folds between them.</summary>
    public const string SmoothKey = "smooth";

    static bool SmoothOf(JsonObject p) => p[SmoothKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>A part's material, when it names one (a Fragments part that lets light through: decision 323); else its colour alone.</summary>
    static string? MaterialOf(JsonObject p) => (string?)p["material"] is { Length: > 0 } m ? m : null;

    static List<GeometryPart> Parts(JsonObject body)
    {
        var list = new List<GeometryPart>();
        if (body["parts"] is not JsonArray parts) return list;
        foreach (var p in parts.OfType<JsonObject>())
        {
            var (v, t) = ReadPart(p);
            if (t.Length / 3 > MeshFrom)
            {
                var (name, color) = ((string?)p["name"] ?? "Body", (string?)p["color"] ?? "#c9ced6");
                list.Add(new GeometryPart(name, color, (v, t), () => FaceSolid(v, t), MaterialOf(p), $"part:{list.Count}") { Smooth = SmoothOf(p) });
                continue;
            }
            var vertices = new Vec3[v.Length / 3];
            for (var k = 0; k < vertices.Length; k++) vertices[k] = new Vec3(v[3 * k], v[3 * k + 1], v[3 * k + 2]);
            // Coplanar triangles merged into faces where the mesh is a closed solid, so the drawings show the body's
            // edges, not the triangulation's; the triangles as they are where it is not.
            var tris = new List<(int A, int B, int C)>(t.Length / 3);
            for (var k = 0; k + 2 < t.Length; k += 3)
                if (t[k] >= 0 && t[k + 1] >= 0 && t[k + 2] >= 0 && t[k] < vertices.Length && t[k + 1] < vertices.Length && t[k + 2] < vertices.Length) tris.Add((t[k], t[k + 1], t[k + 2]));
            Solid? merged = null;
            try { merged = SolidFromMesh.Build(vertices, tris); } catch (InvalidOperationException) { merged = null; }
            if (merged != null && merged.Faces.Length > 0)
            {
                list.Add(new GeometryPart((string?)p["name"] ?? "Body", (string?)p["color"] ?? "#c9ced6", merged, MaterialOf(p), $"part:{list.Count}") { Smooth = SmoothOf(p) });
                continue;
            }
            var faces = new List<Face>();
            for (var k = 0; k + 2 < t.Length; k += 3)
            {
                int a = t[k], b = t[k + 1], c = t[k + 2];
                if (a < 0 || b < 0 || c < 0 || a >= vertices.Length || b >= vertices.Length || c >= vertices.Length) continue;
                var n = Vec3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (n.Length < 1e-14) continue;
                faces.Add(new Face([a, b, c], [], n.Normalized()));
            }
            if (faces.Count == 0) continue;
            list.Add(new GeometryPart((string?)p["name"] ?? "Body", (string?)p["color"] ?? "#c9ced6", new Solid(vertices, [.. faces]), MaterialOf(p), $"part:{list.Count}") { Smooth = SmoothOf(p) });
        }
        return list;
    }
}
