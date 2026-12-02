using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Lapin.Geometry;

namespace Lapin.Mesh;

/// <summary>
/// What a COLLADA file brought (<see cref="ColladaReader"/>): its pieces in the file's own coordinates and unit, the file's unit in
/// metres (<c>asset/unit@meter</c>), which of its axes is up (<c>x</c>, <c>y</c> or <c>z</c>, as <see cref="MeshImport"/> names
/// them) and the opacity of the pieces whose material is see-through (below 1; the others are opaque).
/// </summary>
public sealed record ColladaFile(List<MeshPiece> Pieces, double Meter, string Up, IReadOnlyDictionary<MeshPiece, double> Opacity);

/// <summary>
/// COLLADA 1.4.1 (Khronos), read after the public specification with nothing but the framework's XML and zip readers
/// (docs/plan-collada-import.md); 1.5 is read the same way, its geometry and scene elements being the same.
/// <para>
/// Geometry: a <c>mesh</c>'s <c>triangles</c>, <c>polylist</c>, <c>polygons</c> (with holes), <c>trifans</c> and <c>tristrips</c>,
/// their positions through <c>vertices</c> and the <c>VERTEX</c> input at its offset in the interleaved <c>p</c>; polygons are fanned
/// when convex, else triangulated by the kernel's <see cref="Triangulator"/>. Normals, texture coordinates and vertex colours are
/// not read (Lapin derives its normals). The scene: <c>scene/instance_visual_scene</c> (else the first visual scene), its nodes'
/// transforms (<c>matrix</c>, <c>translate</c>, <c>rotate</c>, <c>scale</c>, <c>lookat</c>, <c>skew</c>) multiplied in the file's
/// order, <c>instance_geometry</c> (a piece per material) and <c>instance_node</c> from <c>library_nodes</c>; a file without a visual
/// scene places its geometries as they are. Colours: the bound material's effect, <c>phong</c>, <c>blinn</c>, <c>lambert</c> (its
/// diffuse) or <c>constant</c> (its emission), its opacity from <c>transparent</c> and <c>transparency</c> by the opaque mode
/// (<c>A_ONE</c>, the default, <c>RGB_ZERO</c>, and 1.5's <c>A_ZERO</c>, <c>RGB_ONE</c>).
/// </para>
/// <para>
/// Left out and counted in the notes: lines, splines and convex meshes, textures (a textured material keeps a grey), animations,
/// controllers (skins, morphs), cameras, lights, physics and kinematics, references to other files.
/// </para>
/// <para>
/// The file comes from outside: no DTD and no resolver (no external entity, no expansion), the text bounded; a count, offset,
/// stride or index that does not fit its data is a <see cref="FormatException"/>; node nesting is bounded and an instance that leads
/// back to itself is left out; the instances and triangles a file can multiply into are bounded. A <c>.zae</c> is a zip: the
/// <c>.dae</c> its <c>manifest.xml</c> names (else the one at its root), never a path that leaves the archive, its size bounded.
/// </para>
/// </summary>
public static class ColladaReader
{
    /// <summary>The most characters a document may hold: far past any real file, short of what would exhaust the engine.</summary>
    const long MaxChars = 1L << 30;
    /// <summary>The most bytes a .zae's entry may unpack to.</summary>
    const long MaxEntry = 512L << 20;
    /// <summary>How deep nodes (and instanced nodes) may nest.</summary>
    const int MaxDepth = 256;
    /// <summary>The most geometry instances a file may place, and triangles it may make: instance_node chains multiply.</summary>
    const int MaxInstances = 1_000_000;
    const long MaxTriangles = 50_000_000;
    const string Grey = "#c9ced6";

    public static ColladaFile Read(byte[] bytes, string name, List<string> notes)
    {
        if (bytes.Length >= 4 && bytes[0] == 'P' && bytes[1] == 'K' && bytes[2] == 3 && bytes[3] == 4) bytes = FromZae(bytes);
        var doc = Load(bytes);
        var root = doc.Root;
        if (root == null || root.Name.LocalName != "COLLADA") throw new FormatException("it is not a COLLADA file (its root is not <COLLADA>).");
        return new Reader(root, name, notes).Run();
    }

    /// <summary>The XML with no DTD (a DOCTYPE is refused: no external entity, no entity expansion) and no resolver, its size bounded.</summary>
    static XDocument Load(byte[] bytes)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxChars,
            MaxCharactersFromEntities = 1024,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true,
        };
        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            using var xr = XmlReader.Create(ms, settings);
            return XDocument.Load(xr, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            throw new FormatException(ex.Message.Contains("DTD", StringComparison.OrdinalIgnoreCase)
                ? "it declares a DTD, which Lapin does not read (no external entities)."
                : $"its XML is not well formed ({ex.Message})");
        }
    }

    // ------------------------------------------------------------ .zae

    /// <summary>The .dae of a .zae: the one its manifest.xml names (dae_root), else the one at its root, else the first anywhere.</summary>
    static byte[] FromZae(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
        var entries = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).Select(e => (Entry: e, Path: Inside(e.FullName))).ToList();
        ZipArchiveEntry? chosen = null;
        if (entries.FirstOrDefault(e => string.Equals(e.Path, "manifest.xml", StringComparison.OrdinalIgnoreCase)).Entry is { } manifest)
        {
            var named = Load(Unpack(manifest)).Root?.DescendantsAndSelf().FirstOrDefault(e => e.Name.LocalName == "dae_root")?.Value.Trim();
            if (!string.IsNullOrEmpty(named))
            {
                var path = Inside(Uri.UnescapeDataString(named)) ?? throw new InvalidDataException($"its manifest names „{named}”, which lies outside the archive.");
                chosen = entries.FirstOrDefault(e => e.Path == path).Entry ?? throw new InvalidDataException($"its manifest names „{named}”, which the archive does not hold.");
            }
        }
        bool Dae((ZipArchiveEntry Entry, string? Path) e) => e.Path != null && e.Path.EndsWith(".dae", StringComparison.OrdinalIgnoreCase);
        chosen ??= entries.Where(Dae).OrderBy(e => e.Path!.Count(c => c == '/')).Select(e => e.Entry).FirstOrDefault()
            ?? throw new InvalidDataException("the .zae holds no .dae file.");
        return Unpack(chosen);
    }

    /// <summary>A path as the archive holds it, or null when it would leave it (rooted, a drive, a "..").</summary>
    static string? Inside(string path)
    {
        var p = path.Replace('\\', '/');
        if (p.Length == 0 || p[0] == '/' || p.Contains(':')) return null;
        var parts = p.Split('/').Where(s => s.Length > 0 && s != ".").ToList();
        if (parts.Count == 0 || parts.Contains("..")) return null;
        return string.Join('/', parts);
    }

    static byte[] Unpack(ZipArchiveEntry e)
    {
        if (e.Length > MaxEntry) throw new InvalidDataException($"„{e.FullName}” unpacks to more than {MaxEntry >> 20} MB.");
        using var s = e.Open();
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int n;
        // Counted as it unpacks, whatever the entry's header says.
        while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += n;
            if (total > MaxEntry) throw new InvalidDataException($"„{e.FullName}” unpacks to more than {MaxEntry >> 20} MB.");
            ms.Write(buffer, 0, n);
        }
        return ms.ToArray();
    }

    // ------------------------------------------------------------ the document

    /// <summary>A primitive of a geometry: its material symbol, the positions it indexes and its triangles (position indices).</summary>
    sealed record Prim(string? Symbol, Vec3[] Positions, List<(int A, int B, int C)> Triangles);

    sealed record Look(string Name, string Color, double Opacity);

    sealed class Reader(XElement root, string file, List<string> notes)
    {
        readonly Dictionary<string, XElement> _ids = [];
        readonly Dictionary<XElement, List<Prim>> _geometries = [];
        readonly Dictionary<XElement, Vec3[]> _sources = [];
        readonly Dictionary<XElement, Look> _looks = [];
        readonly List<MeshPiece> _pieces = [];
        readonly Dictionary<MeshPiece, double> _opacity = [];
        readonly HashSet<string> _elements = [];
        int _instances, _visits, _lines, _otherGeometry, _textured, _cycles, _missing, _external, _controllers, _polygonHoles;
        long _triangles;

        public ColladaFile Run()
        {
            foreach (var e in root.DescendantsAndSelf())
                if ((string?)e.Attribute("id") is { Length: > 0 } id) _ids.TryAdd(id, e);

            var asset = Child(root, "asset");
            var meter = 1.0;
            if (Child(asset, "unit") is { } unit && (string?)unit.Attribute("meter") is { } m)
            {
                meter = double.Parse(m, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (!double.IsFinite(meter) || meter <= 0) throw new FormatException($"its unit is {m} metres, which is not a length.");
            }
            var up = Child(asset, "up_axis")?.Value.Trim() switch { "X_UP" => "x", "Z_UP" => "z", _ => "y" };

            var identity = Identity();
            var scene = Child(Child(root, "scene"), "instance_visual_scene") is { } ivs ? Target(ivs, "visual_scene") : null;
            scene ??= Child(root, "library_visual_scenes")?.Elements().FirstOrDefault(e => e.Name.LocalName == "visual_scene");
            if (scene != null)
            {
                foreach (var node in Children(scene, "node")) Node(node, identity, 0, [], null);
            }
            else
            {
                // No visual scene: the geometries as they are, each its material symbol taken as the material's id.
                foreach (var g in Children(Child(root, "library_geometries"), "geometry")) Place(g, null, identity, null);
            }

            int Count(string library, string element) => Children(Child(root, library), element).Count();
            if (_lines > 0) notes.Add($"{_lines} line or point primitive(s) were left out: Lapin imports surfaces.");
            if (_otherGeometry > 0) notes.Add($"{_otherGeometry} geometr{(_otherGeometry == 1 ? "y" : "ies")} that are not meshes (splines, convex meshes, B-reps) were left out.");
            if (_polygonHoles > 0) notes.Add($"{_polygonHoles} polygon(s) with holes were triangulated with their holes.");
            if (_textured > 0) notes.Add($"{_textured} material(s) had a texture: Lapin keeps a colour only, textures are not imported.");
            var animations = Count("library_animations", "animation");
            var controllers = Math.Max(_controllers, Count("library_controllers", "controller"));
            var cameras = Count("library_cameras", "camera");
            var lights = Count("library_lights", "light");
            var left = new List<string>();
            if (animations > 0) left.Add($"{animations} animation(s)");
            if (controllers > 0) left.Add($"{controllers} skinned or morphed mesh(es)");
            if (cameras > 0) left.Add($"{cameras} camera(s)");
            if (lights > 0) left.Add($"{lights} light(s)");
            if (Child(root, "library_physics_scenes") != null || Child(root, "library_physics_models") != null) left.Add("its physics");
            if (Child(root, "library_kinematics_models") != null || Child(root, "library_kinematics_scenes") != null) left.Add("its kinematics");
            if (left.Count > 0) notes.Add($"Left out of {file}: {string.Join(", ", left)}.");
            if (_cycles > 0) notes.Add($"{_cycles} node instance(s) leading back to themselves were left out.");
            if (_missing > 0) notes.Add($"{_missing} instance(s) named a geometry or node the file does not have, and were left out.");
            if (_external > 0) notes.Add($"{_external} reference(s) to other files were not followed.");
            return new ColladaFile(_pieces, meter, up, _opacity);
        }

        // -------------------------------------------------------- the scene

        void Node(XElement node, double[] parent, int depth, List<XElement> path, string? fallbackName)
        {
            if (depth > MaxDepth) throw new FormatException($"its nodes nest deeper than {MaxDepth} levels.");
            // Nodes instancing nodes multiply even with no geometry under them: bounded too.
            if (++_visits > 4 * MaxInstances) throw new FormatException($"it places more than {4 * MaxInstances} nodes.");
            if (path.Contains(node)) { _cycles++; return; }
            path.Add(node);
            var world = Mul(parent, Local(node));
            var label = (string?)node.Attribute("name") is { Length: > 0 } n ? n : (string?)node.Attribute("id") is { Length: > 0 } id ? id : fallbackName;
            foreach (var c in node.Elements())
                switch (c.Name.LocalName)
                {
                    case "node": Node(c, world, depth + 1, path, null); break;
                    case "instance_node":
                        if (Target(c, "node") is { } target) Node(target, world, depth + 1, path, label);
                        break;
                    case "instance_geometry":
                        if (Target(c, "geometry") is { } g) Place(g, c, world, label);
                        break;
                    case "instance_controller": _controllers++; break;
                }
            path.Remove(node);
        }

        /// <summary>The element a url names (<c>#id</c>) when it is of the kind wanted; one in another file, or missing, counted.</summary>
        XElement? Target(XElement instance, string kind)
        {
            var url = ((string?)instance.Attribute("url"))?.Trim();
            if (string.IsNullOrEmpty(url)) { _missing++; return null; }
            if (url[0] != '#') { _external++; return null; }
            if (_ids.TryGetValue(url[1..], out var e) && e.Name.LocalName == kind) return e;
            _missing++;
            return null;
        }

        /// <summary>A geometry placed: a piece per material, its corners welded, wound back where the placement mirrors.</summary>
        void Place(XElement geometry, XElement? instance, double[] world, string? label)
        {
            if (++_instances > MaxInstances) throw new FormatException($"it places more than {MaxInstances} geometries.");
            var prims = Geometry(geometry);
            if (prims.Count == 0) return;
            label ??= (string?)geometry.Attribute("name") is { Length: > 0 } gn ? gn : (string?)geometry.Attribute("id") ?? "Mesh";
            // bind_material: a primitive's symbol → the material.
            var bound = new Dictionary<string, XElement?>();
            foreach (var im in Child(Child(instance, "bind_material"), "technique_common")?.Elements().Where(e => e.Name.LocalName == "instance_material") ?? [])
                if ((string?)im.Attribute("symbol") is { } symbol && (string?)im.Attribute("target") is { } t)
                    bound[symbol] = t.StartsWith('#') && _ids.TryGetValue(t[1..], out var me) && me.Name.LocalName == "material" ? me : null;
            XElement? MaterialOf(string? symbol)
            {
                if (symbol == null) return null;
                if (bound.TryGetValue(symbol, out var m)) return m;
                return _ids.TryGetValue(symbol, out var direct) && direct.Name.LocalName == "material" ? direct : null;
            }
            var mirrored = Det(world) < 0;
            var groups = prims.GroupBy(p => MaterialOf(p.Symbol)).ToList();
            var made = new List<(MeshPiece Piece, Look? Look)>();
            foreach (var group in groups)
            {
                var look = group.Key is { } mat ? LookOf(mat) : null;
                var verts = new List<Vec3>();
                var weld = new MeshMath.Welder(verts);
                var tris = new List<(int, int, int)>();
                foreach (var prim in group)
                {
                    var map = new Dictionary<int, int>();
                    int At(int i)
                    {
                        if (!map.TryGetValue(i, out var w)) map[i] = w = weld.Add(Apply(world, prim.Positions[i]));
                        return w;
                    }
                    foreach (var (a0, b0, c0) in prim.Triangles)
                    {
                        var (a, b, c) = (At(a0), At(b0), At(c0));
                        if (a == b || b == c || a == c) continue;
                        tris.Add(mirrored ? (a, c, b) : (a, b, c));
                    }
                }
                _triangles += tris.Count;
                if (_triangles > MaxTriangles) throw new FormatException($"it makes more than {MaxTriangles} triangles.");
                if (tris.Count == 0) continue;
                made.Add((new MeshPiece(label, look?.Color ?? Grey, verts, tris, look?.Name), look));
            }
            // One element of several parts when it has several materials; its name unique, so two nodes alike stay two elements.
            string? element = null;
            if (made.Count > 1)
            {
                element = label;
                for (var k = 2; !_elements.Add(element); k++) element = $"{label} {k}";
            }
            foreach (var (piece, look) in made)
            {
                var p = element == null ? piece : piece with { Name = piece.Material ?? piece.Name, Element = element };
                _pieces.Add(p);
                if (look is { Opacity: < 1 }) _opacity[p] = look.Opacity;
            }
        }

        // -------------------------------------------------------- geometry

        List<Prim> Geometry(XElement geometry)
        {
            if (_geometries.TryGetValue(geometry, out var cached)) return cached;
            var prims = new List<Prim>();
            _geometries[geometry] = prims;
            var mesh = Child(geometry, "mesh");
            if (mesh == null)
            {
                if (geometry.Elements().Any(e => e.Name.LocalName is "convex_mesh" or "spline" or "brep")) _otherGeometry++;
                return prims;
            }
            foreach (var e in mesh.Elements())
                switch (e.Name.LocalName)
                {
                    case "triangles": prims.Add(Triangles(e)); break;
                    case "polylist": prims.Add(Polylist(e)); break;
                    case "polygons": prims.Add(Polygons(e)); break;
                    case "trifans": prims.Add(Fans(e, strip: false)); break;
                    case "tristrips": prims.Add(Fans(e, strip: true)); break;
                    case "lines" or "linestrips": _lines++; break;
                }
            return prims;
        }

        /// <summary>A primitive's inputs: the positions its VERTEX input reaches, that input's offset, and how many indices a corner takes.</summary>
        (Vec3[] Positions, int Offset, int Stride) Inputs(XElement prim)
        {
            var inputs = prim.Elements().Where(e => e.Name.LocalName == "input").ToList();
            var stride = 1;
            foreach (var i in inputs)
            {
                var o = OptInt(i, "offset", 0);
                if (o < 0 || o > 1024) throw new FormatException($"a <{prim.Name.LocalName}> input has the offset {o}.");
                stride = Math.Max(stride, o + 1);
            }
            var vertex = inputs.FirstOrDefault(i => (string?)i.Attribute("semantic") == "VERTEX")
                ?? inputs.FirstOrDefault(i => (string?)i.Attribute("semantic") == "POSITION")
                ?? throw new FormatException($"a <{prim.Name.LocalName}> has no VERTEX input.");
            var target = Ref(vertex, "source");
            if (target.Name.LocalName == "vertices")
            {
                var pos = target.Elements().FirstOrDefault(e => e.Name.LocalName == "input" && (string?)e.Attribute("semantic") == "POSITION")
                    ?? throw new FormatException($"the vertices „{(string?)target.Attribute("id")}” have no POSITION input.");
                target = Ref(pos, "source");
            }
            if (target.Name.LocalName != "source") throw new FormatException($"a <{prim.Name.LocalName}>'s positions are not a <source>.");
            return (Positions(target), OptInt(vertex, "offset", 0), stride);
        }

        XElement Ref(XElement input, string attribute)
        {
            var url = ((string?)input.Attribute(attribute))?.Trim() ?? "";
            if (url.StartsWith('#') && _ids.TryGetValue(url[1..], out var e)) return e;
            throw new FormatException($"an input names „{url}”, which the file does not have.");
        }

        /// <summary>A source's points: its float_array read by its accessor (stride, offset, the named params), every one checked to lie inside it.</summary>
        Vec3[] Positions(XElement source)
        {
            if (_sources.TryGetValue(source, out var cached)) return cached;
            var id = (string?)source.Attribute("id") ?? "";
            var array = Child(source, "float_array") ?? throw new FormatException($"the source „{id}” has no float_array.");
            var values = Floats(array.Value);
            if ((string?)array.Attribute("count") is { } countText && ParseInt(countText) != values.Length)
                throw new FormatException($"the float_array of „{id}” says it holds {countText} numbers and holds {values.Length}.");
            var accessor = Child(Child(source, "technique_common"), "accessor") ?? throw new FormatException($"the source „{id}” has no accessor.");
            var stride = OptInt(accessor, "stride", 1);
            if (stride < 1) throw new FormatException($"the accessor of „{id}” has the stride {stride}.");
            var count = OptInt(accessor, "count", -1);
            if (count < 0) throw new FormatException($"the accessor of „{id}” has no count.");
            var offset = OptInt(accessor, "offset", 0);
            if (offset < 0) throw new FormatException($"the accessor of „{id}” has the offset {offset}.");
            // The params that have a name are read; one without is a value skipped.
            var ps = accessor.Elements().Where(e => e.Name.LocalName == "param").ToList();
            var slots = ps.Count == 0 ? [0, 1, 2] : ps.Select((p, i) => (p, i)).Where(x => !string.IsNullOrEmpty((string?)x.p.Attribute("name"))).Select(x => x.i).Take(3).ToList();
            if (slots.Count < 3 || slots[2] >= stride) throw new FormatException($"the positions of „{id}” are not in threes.");
            if (count > 0 && offset + (long)(count - 1) * stride + slots[2] >= values.Length)
                throw new FormatException($"the accessor of „{id}” reads {count} points past the end of its array.");
            var points = new Vec3[count];
            for (var i = 0; i < count; i++)
            {
                var at = offset + i * stride;
                points[i] = new Vec3(values[at + slots[0]], values[at + slots[1]], values[at + slots[2]]);
                if (!double.IsFinite(points[i].X) || !double.IsFinite(points[i].Y) || !double.IsFinite(points[i].Z)) throw new FormatException($"a point of „{id}” is not a number.");
            }
            _sources[source] = points;
            return points;
        }

        /// <summary>The position index of corner <paramref name="k"/> of an interleaved p, checked against the positions.</summary>
        static int Corner(string kind, int[] p, long k, (Vec3[] Positions, int Offset, int Stride) io)
        {
            var at = k * io.Stride + io.Offset;
            if (at >= p.Length) throw new FormatException($"a <{kind}> is shorter than its count says.");
            var i = p[at];
            if (i < 0 || i >= io.Positions.Length) throw new FormatException($"a <{kind}> names position {i}, and its source has {io.Positions.Length}.");
            return i;
        }

        Prim Triangles(XElement e)
        {
            var io = Inputs(e);
            var p = Ints(Child(e, "p")?.Value);
            var count = OptInt(e, "count", -1);
            if (count < 0) throw new FormatException("a <triangles> has no count.");
            if ((long)count * 3 * io.Stride > p.Length) throw new FormatException($"a <triangles> says it has {count} triangles and its p holds {p.Length / (3 * io.Stride)}.");
            var tris = new List<(int, int, int)>(count);
            for (long t = 0; t < count; t++) tris.Add((Corner("triangles", p, 3 * t, io), Corner("triangles", p, 3 * t + 1, io), Corner("triangles", p, 3 * t + 2, io)));
            return new Prim((string?)e.Attribute("material"), io.Positions, tris);
        }

        Prim Polylist(XElement e)
        {
            var io = Inputs(e);
            var p = Ints(Child(e, "p")?.Value);
            var vcount = Ints(Child(e, "vcount")?.Value);
            var count = OptInt(e, "count", -1);
            if (count < 0) throw new FormatException("a <polylist> has no count.");
            if (vcount.Length < count) throw new FormatException($"a <polylist> says it has {count} polygons and its vcount lists {vcount.Length}.");
            var tris = new List<(int, int, int)>();
            long k = 0;
            for (var f = 0; f < count; f++)
            {
                var n = vcount[f];
                if (n < 0) throw new FormatException($"a <polylist> polygon has {n} corners.");
                var corners = new int[n];
                for (var c = 0; c < n; c++) corners[c] = Corner("polylist", p, k++, io);
                Polygon(io.Positions, corners, null, tris);
            }
            return new Prim((string?)e.Attribute("material"), io.Positions, tris);
        }

        Prim Polygons(XElement e)
        {
            var io = Inputs(e);
            var tris = new List<(int, int, int)>();
            int[] Loop(XElement pe)
            {
                var p = Ints(pe.Value);
                if (p.Length % io.Stride != 0) throw new FormatException("a <polygons> polygon's p is not a whole number of corners.");
                var corners = new int[p.Length / io.Stride];
                for (var c = 0; c < corners.Length; c++) corners[c] = Corner("polygons", p, c, io);
                return corners;
            }
            var polygons = 0;
            foreach (var c in e.Elements())
            {
                if (c.Name.LocalName == "p") { Polygon(io.Positions, Loop(c), null, tris); polygons++; }
                else if (c.Name.LocalName == "ph" && Child(c, "p") is { } outer)
                {
                    var holes = c.Elements().Where(h => h.Name.LocalName == "h").Select(Loop).Where(h => h.Length >= 3).ToArray();
                    if (holes.Length > 0) _polygonHoles++;
                    Polygon(io.Positions, Loop(outer), holes, tris);
                    polygons++;
                }
            }
            var count = OptInt(e, "count", polygons);
            if (count > polygons) throw new FormatException($"a <polygons> says it has {count} polygons and holds {polygons}.");
            return new Prim((string?)e.Attribute("material"), io.Positions, tris);
        }

        /// <summary>trifans (each p a fan about its first corner) or tristrips (each p a strip, every other triangle turned so all wind alike).</summary>
        Prim Fans(XElement e, bool strip)
        {
            var io = Inputs(e);
            var kind = strip ? "tristrips" : "trifans";
            var tris = new List<(int, int, int)>();
            var lists = 0;
            foreach (var pe in e.Elements().Where(x => x.Name.LocalName == "p"))
            {
                lists++;
                var p = Ints(pe.Value);
                if (p.Length % io.Stride != 0) throw new FormatException($"a <{kind}> p is not a whole number of corners.");
                var c = new int[p.Length / io.Stride];
                for (var k = 0; k < c.Length; k++) c[k] = Corner(kind, p, k, io);
                for (var k = 0; k + 2 < c.Length; k++)
                    tris.Add(!strip ? (c[0], c[k + 1], c[k + 2]) : k % 2 == 0 ? (c[k], c[k + 1], c[k + 2]) : (c[k + 1], c[k], c[k + 2]));
            }
            var count = OptInt(e, "count", lists);
            if (count > lists) throw new FormatException($"a <{kind}> says it has {count} lists and holds {lists}.");
            return new Prim((string?)e.Attribute("material"), io.Positions, tris);
        }

        /// <summary>A polygon's triangles: a triangle as it is, a convex polygon fanned, any other (or one with holes) by the kernel's triangulator.</summary>
        static void Polygon(Vec3[] points, int[] corners, int[][]? holes, List<(int, int, int)> tris)
        {
            var ring = Distinct(corners);
            if (ring.Length < 3) return;
            if (ring.Length == 3 && holes == null) { tris.Add((ring[0], ring[1], ring[2])); return; }
            var normal = Newell(points, ring);
            if (normal.Length < 1e-15) return;
            normal = normal.Normalized();
            if (holes == null && Convex(points, ring, normal))
            {
                for (var k = 1; k + 1 < ring.Length; k++) tris.Add((ring[0], ring[k], ring[k + 1]));
                return;
            }
            tris.AddRange(Triangulator.Face(points, ring, holes?.Select(Distinct).Where(h => h.Length >= 3).ToArray(), normal));
        }

        /// <summary>A loop without a corner repeated next to itself (nor its last on its first).</summary>
        static int[] Distinct(int[] loop)
        {
            var o = new List<int>(loop.Length);
            foreach (var i in loop) if (o.Count == 0 || o[^1] != i) o.Add(i);
            while (o.Count > 1 && o[0] == o[^1]) o.RemoveAt(o.Count - 1);
            return [.. o];
        }

        static Vec3 Newell(Vec3[] p, int[] ring)
        {
            double x = 0, y = 0, z = 0;
            for (var i = 0; i < ring.Length; i++)
            {
                var (a, b) = (p[ring[i]], p[ring[(i + 1) % ring.Length]]);
                x += (a.Y - b.Y) * (a.Z + b.Z);
                y += (a.Z - b.Z) * (a.X + b.X);
                z += (a.X - b.X) * (a.Y + b.Y);
            }
            return new Vec3(x, y, z);
        }

        static bool Convex(Vec3[] p, int[] ring, Vec3 normal)
        {
            for (var i = 0; i < ring.Length; i++)
            {
                var (a, b, c) = (p[ring[i]], p[ring[(i + 1) % ring.Length]], p[ring[(i + 2) % ring.Length]]);
                if (Vec3.Dot(Vec3.Cross(b - a, c - b), normal) < -1e-12) return false;
            }
            return true;
        }

        // -------------------------------------------------------- materials

        /// <summary>A material's name, colour (its effect's diffuse, a constant's emission) and opacity.</summary>
        Look LookOf(XElement material)
        {
            if (_looks.TryGetValue(material, out var cached)) return cached;
            var name = (string?)material.Attribute("name") is { Length: > 0 } n ? n : (string?)material.Attribute("id") ?? "Material";
            var color = Grey;
            var opacity = 1.0;
            var effect = Child(material, "instance_effect") is { } ie && ((string?)ie.Attribute("url"))?.Trim() is ['#', .. var eid] && _ids.TryGetValue(eid, out var fx) && fx.Name.LocalName == "effect" ? fx : null;
            var shading = Child(Child(effect, "profile_COMMON"), "technique")?.Elements().FirstOrDefault(e => e.Name.LocalName is "phong" or "blinn" or "lambert" or "constant");
            if (shading != null)
            {
                var channel = Child(shading, shading.Name.LocalName == "constant" ? "emission" : "diffuse");
                if (Child(channel, "color") is { } c && Floats(c.Value) is { Length: >= 3 } rgb) color = HexColor.Of(rgb[0], rgb[1], rgb[2]);
                else if (Child(channel, "texture") != null) _textured++;
                opacity = Opacity(shading);
            }
            return _looks[material] = new Look(name, color, opacity);
        }

        /// <summary>
        /// The opacity COLLADA's rule gives (1.4.1, §7 "Determining Transparency"): with A_ONE (the default) the transparent colour's
        /// alpha times the transparency; RGB_ZERO one less the luminance of its colour times it; 1.5's A_ZERO and RGB_ONE the other
        /// way round. Without a <c>transparent</c> the material is opaque, whatever its <c>transparency</c> (writers disagree on it alone).
        /// </summary>
        static double Opacity(XElement shading)
        {
            if (Child(shading, "transparent") is not { } transparent || Child(transparent, "color") is not { } tc) return 1;
            var c = Floats(tc.Value);
            if (c.Length < 3) return 1;
            var a = c.Length >= 4 ? c[3] : 1;
            var t = Child(Child(shading, "transparency"), "float") is { } tf && Floats(tf.Value) is { Length: >= 1 } tv ? tv[0] : 1;
            var luminance = c[0] * 0.212671 + c[1] * 0.715160 + c[2] * 0.072169;
            var o = ((string?)transparent.Attribute("opaque"))?.Trim() switch
            {
                "RGB_ZERO" => 1 - luminance * t,
                "RGB_ONE" => luminance * t,
                "A_ZERO" => 1 - a * t,
                _ => a * t,
            };
            return double.IsFinite(o) ? Math.Clamp(o, 0, 1) : 1;
        }

        // -------------------------------------------------------- transforms (row-major 4×4, column vectors, as COLLADA writes them)

        /// <summary>A node's transform: its transform elements multiplied in the order the file gives them.</summary>
        static double[] Local(XElement node)
        {
            var m = Identity();
            foreach (var t in node.Elements())
            {
                var v = t.Name.LocalName is "matrix" or "translate" or "rotate" or "scale" or "lookat" or "skew" ? Floats(t.Value) : null;
                if (v == null) continue;
                int Need(int n) => v.Length >= n ? n : throw new FormatException($"a <{t.Name.LocalName}> has {v.Length} numbers, not {n}.");
                double[] step = t.Name.LocalName switch
                {
                    "matrix" => Need(16) == 16 ? v[..16] : [],
                    "translate" => Need(3) == 3 ? Translation(v[0], v[1], v[2]) : [],
                    "scale" => Need(3) == 3 ? [v[0], 0, 0, 0, 0, v[1], 0, 0, 0, 0, v[2], 0, 0, 0, 0, 1] : [],
                    "rotate" => Need(4) == 4 ? Rotation(v[0], v[1], v[2], v[3]) : [],
                    "lookat" => Need(9) == 9 ? LookAt(v) : [],
                    _ => Need(7) == 7 ? Skew(v) : [],
                };
                if (step.Any(x => !double.IsFinite(x))) throw new FormatException($"a <{t.Name.LocalName}> is not a number.");
                m = Mul(m, step);
            }
            return m;
        }

        static double[] Identity() => [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
        static double[] Translation(double x, double y, double z) => [1, 0, 0, x, 0, 1, 0, y, 0, 0, 1, z, 0, 0, 0, 1];

        /// <summary>A turn of <paramref name="degrees"/> about an axis, counter-clockwise looking down it (right-handed); no axis, no turn.</summary>
        static double[] Rotation(double ax, double ay, double az, double degrees)
        {
            var len = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (len < 1e-15) return Identity();
            var (x, y, z) = (ax / len, ay / len, az / len);
            var r = degrees * Math.PI / 180;
            var (c, s) = (Math.Cos(r), Math.Sin(r));
            var k = 1 - c;
            return [
                c + x * x * k, x * y * k - z * s, x * z * k + y * s, 0,
                y * x * k + z * s, c + y * y * k, y * z * k - x * s, 0,
                z * x * k - y * s, z * y * k + x * s, c + z * z * k, 0,
                0, 0, 0, 1];
        }

        /// <summary>lookat (eye, interest, up): the object at the eye, its −Z towards the point looked at, its +Y towards up.</summary>
        static double[] LookAt(double[] v)
        {
            var eye = new Vec3(v[0], v[1], v[2]);
            var f = new Vec3(v[3], v[4], v[5]) - eye;
            var up = new Vec3(v[6], v[7], v[8]);
            if (f.Length < 1e-15) return Translation(eye.X, eye.Y, eye.Z);
            f = f.Normalized();
            var s = Vec3.Cross(f, up);
            if (s.Length < 1e-15) return Translation(eye.X, eye.Y, eye.Z);
            s = s.Normalized();
            var u = Vec3.Cross(s, f);
            return [s.X, u.X, -f.X, eye.X, s.Y, u.Y, -f.Y, eye.Y, s.Z, u.Z, -f.Z, eye.Z, 0, 0, 0, 1];
        }

        /// <summary>
        /// skew (an angle, the rotation axis, the translation axis; RenderMan's Skew): points shift along the translation axis by the
        /// tangent of the angle times their distance along the rotation axis (its part square to the translation axis).
        /// </summary>
        static double[] Skew(double[] v)
        {
            var r = new Vec3(v[1], v[2], v[3]);
            var t = new Vec3(v[4], v[5], v[6]);
            if (t.Length < 1e-15) return Identity();
            t = t.Normalized();
            r -= t * Vec3.Dot(r, t);
            if (r.Length < 1e-15) return Identity();
            r = r.Normalized();
            var k = Math.Tan(v[0] * Math.PI / 180);
            return [
                1 + k * t.X * r.X, k * t.X * r.Y, k * t.X * r.Z, 0,
                k * t.Y * r.X, 1 + k * t.Y * r.Y, k * t.Y * r.Z, 0,
                k * t.Z * r.X, k * t.Z * r.Y, 1 + k * t.Z * r.Z, 0,
                0, 0, 0, 1];
        }

        static double[] Mul(double[] a, double[] b)
        {
            var o = new double[16];
            for (var r = 0; r < 4; r++)
                for (var c = 0; c < 4; c++)
                {
                    var s = 0.0;
                    for (var k = 0; k < 4; k++) s += a[r * 4 + k] * b[k * 4 + c];
                    o[r * 4 + c] = s;
                }
            return o;
        }

        static Vec3 Apply(double[] m, Vec3 p) => new(
            m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3],
            m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7],
            m[8] * p.X + m[9] * p.Y + m[10] * p.Z + m[11]);

        static double Det(double[] m) =>
            m[0] * (m[5] * m[10] - m[6] * m[9]) - m[1] * (m[4] * m[10] - m[6] * m[8]) + m[2] * (m[4] * m[9] - m[5] * m[8]);
    }

    // ------------------------------------------------------------ text

    static XElement? Child(XElement? e, string name)
    {
        if (e == null) return null;
        foreach (var c in e.Elements()) if (c.Name.LocalName == name) return c;
        return null;
    }

    static IEnumerable<XElement> Children(XElement? e, string name) => e?.Elements().Where(c => c.Name.LocalName == name) ?? [];

    static int OptInt(XElement e, string attribute, int fallback) => (string?)e.Attribute(attribute) is { } s ? ParseInt(s) : fallback;

    static int ParseInt(string s) => int.Parse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);

    /// <summary>Whitespace-separated numbers, read without splitting the text into strings (a mesh's arrays run to millions).</summary>
    static double[] Floats(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        var o = new List<double>(text.Length / 6);
        foreach (var range in Tokens(text)) o.Add(double.Parse(text.AsSpan(range.Start, range.Length), NumberStyles.Float, CultureInfo.InvariantCulture));
        return [.. o];
    }

    static int[] Ints(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        var o = new List<int>(text.Length / 3);
        foreach (var range in Tokens(text)) o.Add(int.Parse(text.AsSpan(range.Start, range.Length), NumberStyles.Integer, CultureInfo.InvariantCulture));
        return [.. o];
    }

    static IEnumerable<(int Start, int Length)> Tokens(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            var start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
            if (i > start) yield return (start, i - start);
        }
    }
}
