using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// One mesh of a plant prototype (its bark or its foliage): Z up, metres, its foot at the origin; colours rgb 0–1 (linear, as the view
/// takes them); a plant provider's its tangents too (xyz and the handedness w, four a vertex) for its normal map.
/// </summary>
public sealed record MeshPlantMesh(float[] Positions, float[] Normals, float[] Uvs, float[] Colors, int[] Indices)
{
    public float[]? Tangents { get; init; }
}

/// <summary>
/// A plant provider's pictures for one part of its prototype (docs/plan-plant-providers.md S6): its albedo (the colour, and the
/// leaves' alpha), its normal map and its ORM picture (glTF's packing: occlusion red, roughness green, metalness blue), as PNG; the
/// alpha its leaves are cut at.
/// </summary>
public sealed record MeshPlantSkin(MeshTexture? Albedo, MeshTexture? Normal, MeshTexture? Orm, float? Cutoff);

/// <summary>
/// A plant prototype as the realistic view grows it (ui/src/viewport/vegetation.ts, its level 0): its key (<c>prototypeKey</c>),
/// its bark (none for grass) and its foliage, drawn with the foliage atlas (<c>foliage</c>) or in its colours alone (<c>plain</c>);
/// or a plant provider's (<c>own</c>, SDK 1.5, docs/plan-plant-providers.md S6): its geometry in the plant's frame as the view
/// draws it, its own pictures (<see cref="LeafSkin"/>, <see cref="WoodSkin"/>) and, with <see cref="OwnColour"/>, no tint.
/// </summary>
public sealed record MeshPlantPrototype(string Key, MeshPlantMesh? Wood, MeshPlantMesh Leaves, string Look)
{
    public MeshPlantSkin? LeafSkin { get; init; }
    public MeshPlantSkin? WoodSkin { get; init; }
    public bool OwnColour { get; init; }
}

/// <summary>
/// One plant of a planting in a scene: its node's name, its prototype (an index in <see cref="MeshScene.Prototypes"/>), where its foot
/// stands (the export's coordinates), its turn about the vertical (radians), its scale over the prototype, its tint (rgb, which
/// multiplies its leaves' colours; its bark takes the green), its leaves' and bark's materials, its species and its seed.
/// </summary>
public sealed record MeshPlant(string Name, int Prototype, double X, double Y, double Z, double Turn, double Scale, float[] Tint, int Leaves, int Bark, string Species, int Seed);

/// <summary>
/// The realistic look the interface gives a render link (docs/plan-render-bridge.md R5, decision 1090): what the 3D view in its
/// Realistic quality draws that only the interface makes, so the file a renderer reloads shows the same.
/// <list type="bullet">
/// <item>The plant prototypes (by <c>prototypeKey</c>, their level 0), the foliage atlas and the bark (their pixels, made PNG here so
/// the same pixels give the same bytes), and each planting's plants (prototype, place, turn, scale, tint), with the query and the reply
/// the interface grew them from and the parts of its body kept seen (a raised bed's soil).</item>
/// <item>The materials' drawn textures (brick, concrete, wood…) in their colour, at their size in metres.</item>
/// </list>
/// Held by this copy of the engine only (never in the model, undo or the project's file), given again whole when another project
/// opens (<see cref="Epoch"/>). A planting is used only while the model still answers its query as the interface was told
/// (<see cref="Frame"/>): one changed since goes out as its body, never with plants in another place than the model's.
/// </summary>
public sealed class RealisticLook
{
    /// <summary>A planting as the interface grew it: its source query and the reply's fingerprint, the parts kept, its species, its plants.</summary>
    public sealed record Planting(string Id, string Source, string Fingerprint, IReadOnlySet<string> Keep, IReadOnlyList<Species> Species, IReadOnlyList<string> Prototypes, double[] Plants);

    /// <summary>A species as the view draws it: its name, kind, leaves' and bark's colours (#rrggbb) and how its leaves are drawn (foliage, plain).</summary>
    public sealed record Species(string Name, string Kind, string Leaf, string Bark, string Look);

    /// <summary>A material's drawn texture: its kind, the colour it was drawn in, and its image.</summary>
    public sealed record Drawn(string Kind, string Color, MeshTexture Image);

    /// <summary>The numbers each plant takes in <see cref="Planting.Plants"/>: prototype, species, x, y, z, turn, scale, tint r g b, seed.</summary>
    public const int Stride = 11;

    readonly object _lock = new();
    readonly Dictionary<string, MeshPlantPrototype> _prototypes = new(StringComparer.Ordinal);
    readonly Dictionary<string, Planting> _plantings = new(StringComparer.Ordinal);
    readonly Dictionary<string, Drawn> _materials = new(StringComparer.Ordinal);
    MeshTexture? _foliage, _bark;

    /// <summary>Moves on when another project opens: the interface then gives everything again.</summary>
    public int Epoch { get; private set; } = 1;

    /// <summary>Moves on with every change, so a render link's quick check sees one.</summary>
    public int Version { get; private set; }

    public MeshTexture? Foliage { get { lock (_lock) return _foliage; } }
    public MeshTexture? Bark { get { lock (_lock) return _bark; } }

    /// <summary>Whether anything is held for this element (a planting, so a stale one is told).</summary>
    public bool Holds(string id) { lock (_lock) return _plantings.ContainsKey(id); }

    /// <summary>Everything let go (another project opened); the epoch moves on.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _prototypes.Clear(); _plantings.Clear(); _materials.Clear();
            _foliage = _bark = null;
            Epoch++; Version++;
        }
    }

    /// <summary>
    /// What the interface gives (the protocol's <c>mesh.realistic</c>): <c>{reset?, images?: {foliage?, bark?}, prototypes?, plantings?,
    /// removed?, materials?, materialsRemoved?}</c>, each image <c>{width, height, rgba}</c> (base64), each prototype <c>{key, look,
    /// wood?, leaves}</c> with <c>{positions, normals, uvs, colors, indices}</c> (base64 of little-endian float32, uint32), each planting
    /// <c>{id, source, reply: {species, plants}, keep, species: [{name, kind, leaf, bark, look}], prototypes: [key], plants: [11 numbers each]}</c>,
    /// each material <c>{id, kind, color, size: [w, h], image}</c>. Answers what is held and the epoch.
    /// </summary>
    public JsonObject Apply(JsonObject p)
    {
        lock (_lock)
        {
            if (p["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset)
            {
                _prototypes.Clear(); _plantings.Clear(); _materials.Clear();
                _foliage = _bark = null;
            }
            if (p["images"] is JsonObject images)
            {
                if (images["foliage"] is JsonObject f) _foliage = new MeshTexture("Lapin foliage", "image/png", Png(f), 1, 1);
                if (images["bark"] is JsonObject b) _bark = new MeshTexture("Lapin bark", "image/png", Png(b), 1, 1);
            }
            foreach (var x in (p["prototypes"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var key = (string?)x["key"] ?? throw new CommandException("A plant prototype needs its key.");
                var leaves = MeshOf(x["leaves"] as JsonObject) ?? throw new CommandException($"The plant prototype {key} has no foliage.");
                var look = (string?)x["look"] switch { "plain" => "plain", "own" => "own", _ => "foliage" };
                var skins = x["skins"] as JsonObject;
                _prototypes[key] = new MeshPlantPrototype(key, MeshOf(x["wood"] as JsonObject), leaves, look)
                {
                    LeafSkin = look == "own" ? SkinOf(skins?["leaves"] as JsonObject, key, "leaves") : null,
                    WoodSkin = look == "own" ? SkinOf(skins?["wood"] as JsonObject, key, "bark") : null,
                    OwnColour = look == "own" && x["ownColour"] is JsonValue oc && oc.TryGetValue<bool>(out var own) && own,
                };
            }
            foreach (var x in (p["plantings"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var id = (string?)x["id"] ?? throw new CommandException("A planting needs its id.");
                var source = (string?)x["source"] ?? throw new CommandException("A planting needs the query its plants came from.");
                var plants = (x["plants"] as JsonArray ?? []).Select(n => Json.Number(n) ?? double.NaN).ToArray();
                if (plants.Length % Stride != 0 || plants.Any(v => !double.IsFinite(v))) throw new CommandException($"The plants of {id} are not {Stride} numbers each.");
                var species = (x["species"] as JsonArray ?? []).OfType<JsonObject>().Select(s => new Species(
                    (string?)s["name"] ?? "Plant", (string?)s["kind"] ?? "broadleaf", Hex((string?)s["leaf"]), Hex((string?)s["bark"]), (string?)s["look"] == "plain" ? "plain" : "foliage")).ToList();
                var protos = (x["prototypes"] as JsonArray ?? []).Select(n => (string?)n ?? "").ToList();
                var keep = (x["keep"] as JsonArray ?? []).Select(n => (string?)n).OfType<string>().ToHashSet(StringComparer.Ordinal);
                _plantings[id] = new Planting(id, source, Fingerprint(x["reply"] as JsonObject), keep, species, protos, plants);
            }
            foreach (var id in (p["removed"] as JsonArray ?? []).Select(n => (string?)n).OfType<string>()) _plantings.Remove(id);
            foreach (var x in (p["materials"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var id = (string?)x["id"] ?? throw new CommandException("A material's texture needs the material's id.");
                var size = x["size"] as JsonArray;
                var (w, h) = (Json.Number(size?[0]) ?? 1, Json.Number(size?[1]) ?? 1);
                if (!(w > 0) || !(h > 0)) (w, h) = (1, 1);
                var kind = (string?)x["kind"] ?? "texture";
                var image = x["image"] as JsonObject ?? throw new CommandException($"The texture of {id} has no image.");
                _materials[id] = new Drawn(kind, Hex((string?)x["color"]), new MeshTexture($"Lapin {kind}", "image/png", Png(image), w, h));
            }
            foreach (var id in (p["materialsRemoved"] as JsonArray ?? []).Select(n => (string?)n).OfType<string>()) _materials.Remove(id);
            Version++;
            return new JsonObject
            {
                ["epoch"] = Epoch, ["prototypes"] = _prototypes.Count, ["plantings"] = _plantings.Count, ["materials"] = _materials.Count,
                ["images"] = new JsonArray([.. new[] { _foliage != null ? "foliage" : null, _bark != null ? "bark" : null }.OfType<string>().Select(s => (JsonNode)s)]),
            };
        }
    }

    /// <summary>
    /// A material's drawn texture, when it has one and is still in the colour it was drawn in; null otherwise (and for a material
    /// with its own image, which the export takes first).
    /// </summary>
    public MeshTexture? TextureOf(Entity material)
    {
        lock (_lock)
            return _materials.TryGetValue(material.Id, out var d) && string.Equals(d.Color, Hex(material.Str("color")), StringComparison.Ordinal) ? d.Image : null;
    }

    /// <summary>What one write reads: the plantings checked against the model through <paramref name="query"/>, each source asked once.</summary>
    public Frame For(Func<string, JsonObject, JsonNode?> query, bool plants) => new(this, query, plants);

    /// <summary>One write's view of the look (<see cref="For"/>): the plantings whose plants are still the model's, the prototypes they use.</summary>
    public sealed class Frame(RealisticLook look, Func<string, JsonObject, JsonNode?> query, bool plants)
    {
        readonly Dictionary<string, Dictionary<string, string>> _answers = new(StringComparer.Ordinal);

        /// <summary>Whether the plants go (the link's choice): otherwise the plantings keep their bodies and only the textures go.</summary>
        public bool Plants => plants;

        public RealisticLook Look => look;

        /// <summary>The planting's plants when the model still answers its query as the interface was told, and every prototype it names is held; null otherwise.</summary>
        public Planting? PlantsOf(string id)
        {
            Planting? p;
            lock (look._lock) if (!look._plantings.TryGetValue(id, out p)) return null;
            if (!Answers(p.Source).TryGetValue(id, out var now) || now != p.Fingerprint) return null;
            lock (look._lock) return p.Prototypes.All(look._prototypes.ContainsKey) ? p : null;
        }

        public MeshPlantPrototype Prototype(string key) { lock (look._lock) return look._prototypes[key]; }

        /// <summary>The source's reply for every planting held of it, fingerprinted by id (asked once per write).</summary>
        Dictionary<string, string> Answers(string source)
        {
            if (_answers.TryGetValue(source, out var known)) return known;
            List<string> ids;
            lock (look._lock) ids = [.. look._plantings.Values.Where(x => x.Source == source).Select(x => x.Id)];
            var o = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                var reply = query(source, new JsonObject { ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) });
                foreach (var item in (reply?["items"] as JsonArray ?? []).OfType<JsonObject>())
                    if ((string?)item["id"] is { } id) o[id] = Fingerprint(item);
            }
            catch (Exception ex) when (ex is CommandException or ModelException or InvalidOperationException or ArgumentException) { }
            return _answers[source] = o;
        }
    }

    /// <summary>
    /// A plant source's reply for one planting as numbers and words (its species, then its plants), the same whether it came from the
    /// engine now or back from the interface: numbers compared as numbers (−0 as 0), so JSON's spelling of them does not count.
    /// </summary>
    public static string Fingerprint(JsonObject? reply)
    {
        if (reply == null) return "";
        var sb = new StringBuilder();
        static string N(JsonNode? n) => Json.Number(n) is { } v ? (v == 0 ? 0 : v).ToString("R", CultureInfo.InvariantCulture) : "?";
        foreach (var s in (reply["species"] as JsonArray ?? []).OfType<JsonObject>())
            sb.Append((string?)s["name"]).Append('|').Append((string?)s["kind"]).Append('|').Append((string?)s["color"]).Append('|').Append(N(s["height"])).Append('|').Append(N(s["crown"])).Append(';');
        sb.Append('#');
        foreach (var v in reply["plants"] as JsonArray ?? []) sb.Append(N(v)).Append(',');
        return sb.ToString();
    }

    static string Hex(string? c) => c is { Length: 7 } && c[0] == '#' ? c.ToLowerInvariant() : "#" + (c ?? "").TrimStart('#').ToLowerInvariant();

    static byte[] Bytes(JsonNode? n, string what)
    {
        try { return Convert.FromBase64String((string?)n ?? ""); }
        catch (FormatException) { throw new CommandException($"The {what} of a plant are not base64."); }
    }

    static float[] Floats(JsonNode? n, string what)
    {
        var b = Bytes(n, what);
        var o = new float[b.Length / 4];
        for (var i = 0; i < o.Length; i++) o[i] = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(i * 4));
        return o;
    }

    static MeshPlantMesh? MeshOf(JsonObject? m)
    {
        if (m == null) return null;
        var b = Bytes(m["indices"], "indices");
        var indices = new int[b.Length / 4];
        for (var i = 0; i < indices.Length; i++) indices[i] = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i * 4));
        var mesh = new MeshPlantMesh(Floats(m["positions"], "positions"), Floats(m["normals"], "normals"), Floats(m["uvs"], "uvs"), Floats(m["colors"], "colours"), indices)
        {
            Tangents = m["tangents"] != null ? Floats(m["tangents"], "tangents") : null,
        };
        var n = mesh.Positions.Length / 3;
        if (indices.Length == 0) return null;
        if (mesh.Normals.Length != n * 3 || mesh.Uvs.Length != n * 2 || mesh.Colors.Length != n * 3 || indices.Any(i => i < 0 || i >= n) || indices.Length % 3 != 0
            || mesh.Tangents is { } tg && tg.Length != n * 4)
            throw new CommandException("A plant's mesh is not whole (its positions, normals, uvs, colours, tangents and triangles disagree).");
        return mesh;
    }

    /// <summary>A provider's pictures for a part (<c>{albedo?, normal?, orm?, cutoff?}</c>, each image as <see cref="Png"/> reads it); null for none.</summary>
    static MeshPlantSkin? SkinOf(JsonObject? o, string key, string part)
    {
        if (o == null) return null;
        MeshTexture? Tex(string name) => o[name] is JsonObject img ? new MeshTexture($"{key} {part} {name}", "image/png", Png(img), 1, 1) : null;
        var cut = Json.Number(o["cutoff"]);
        return new MeshPlantSkin(Tex("albedo"), Tex("normal"), Tex("orm"), cut is > 0 and < 1 ? (float)cut : null);
    }

    /// <summary>An image given as its pixels (<c>{width, height, rgba}</c>, rows top first) made PNG.</summary>
    static byte[] Png(JsonObject image)
    {
        var w = (int)(Json.Number(image["width"]) ?? 0);
        var h = (int)(Json.Number(image["height"]) ?? 0);
        var rgba = Bytes(image["rgba"], "pixels");
        if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || rgba.Length != w * h * 4) throw new CommandException("An image's pixels do not match its size.");
        return MeshPng.Rgba(w, h, rgba);
    }
}

/// <summary>PNG after its specification (W3C, PNG second edition): 8-bit RGBA, no filter, zlib through .NET's own ZLibStream.</summary>
public static class MeshPng
{
    static readonly uint[] Crc = MakeCrc();

    static uint[] MakeCrc()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    /// <summary>
    /// An 8-bit RGBA PNG's pixels (rows top first): the images this class writes, and any RGBA PNG of filters 0–4, not interlaced;
    /// null for another kind (the caller keeps the image as it is).
    /// </summary>
    public static (int Width, int Height, byte[] Rgba)? Decode(byte[] png)
    {
        if (png.Length < 33 || png[0] != 0x89 || png[1] != 0x50) return null;
        int width = 0, height = 0;
        using var idat = new MemoryStream();
        for (var at = 8; at + 8 <= png.Length;)
        {
            var len = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            var type = System.Text.Encoding.ASCII.GetString(png, at + 4, 4);
            if (at + 12 + len > png.Length) return null;
            var data = png.AsSpan(at + 8, len);
            if (type == "IHDR")
            {
                width = (int)BinaryPrimitives.ReadUInt32BigEndian(data); height = (int)BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
                if (data[8] != 8 || data[9] != 6 || data[12] != 0) return null;
            }
            else if (type == "IDAT") idat.Write(data);
            else if (type == "IEND") break;
            at += 12 + len;
        }
        if (width <= 0 || height <= 0 || width > 8192 || height > 8192) return null;
        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        var stride = width * 4;
        var raw = new byte[(stride + 1) * height];
        var read = 0;
        for (int n; read < raw.Length && (n = z.Read(raw, read, raw.Length - read)) > 0;) read += n;
        if (read < raw.Length) return null;
        var rgba = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var f = raw[y * (stride + 1)];
            var src = y * (stride + 1) + 1;
            var dst = y * stride;
            for (var x = 0; x < stride; x++)
            {
                int a = x >= 4 ? rgba[dst + x - 4] : 0, b = y > 0 ? rgba[dst - stride + x] : 0, c = x >= 4 && y > 0 ? rgba[dst - stride + x - 4] : 0;
                int v = raw[src + x];
                v += f switch
                {
                    0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => 0,
                };
                rgba[dst + x] = (byte)v;
            }
        }
        return (width, height, rgba);
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    /// <summary>
    /// A PNG's colours multiplied by linear factors <paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/> (as a renderer
    /// multiplies a picture by its material's colour: in linear light, the picture's sRGB decoded and encoded again), its alpha
    /// kept; null when it cannot be read.
    /// </summary>
    public static byte[]? Tinted(byte[] png, float r, float g, float b)
    {
        if (Decode(png) is not { } img) return null;
        static float Lin(int v) { var c = v / 255f; return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f); }
        static byte Srgb(float l) { l = Math.Clamp(l, 0, 1); var c = l <= 0.0031308f ? l * 12.92f : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f; return (byte)Math.Clamp(c * 255 + 0.5f, 0, 255); }
        var lut = new byte[3][];
        float[] k = [r, g, b];
        for (var ch = 0; ch < 3; ch++) { lut[ch] = new byte[256]; for (var v = 0; v < 256; v++) lut[ch][v] = Srgb(Lin(v) * k[ch]); }
        var o = img.Rgba;
        for (var i = 0; i + 3 < o.Length; i += 4) { o[i] = lut[0][o[i]]; o[i + 1] = lut[1][o[i + 1]]; o[i + 2] = lut[2][o[i + 2]]; }
        return Rgba(img.Width, img.Height, o);
    }

    public static byte[] Rgba(int width, int height, byte[] rgba)
    {
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            for (var y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(rgba, y * width * 4, width * 4);
            }
        using var o = new MemoryStream();
        o.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4), (uint)height);
        ihdr[8] = 8; ihdr[9] = 6;
        Chunk(o, "IHDR", ihdr);
        Chunk(o, "IDAT", raw.ToArray());
        Chunk(o, "IEND", []);
        return o.ToArray();
    }

    static void Chunk(Stream o, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(len, (uint)data.Length);
        o.Write(len);
        var t = Encoding.ASCII.GetBytes(type);
        o.Write(t);
        o.Write(data);
        var c = 0xFFFFFFFFu;
        foreach (var b in t) c = Crc[(c ^ b) & 0xFF] ^ (c >> 8);
        foreach (var b in data) c = Crc[(c ^ b) & 0xFF] ^ (c >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(len, c ^ 0xFFFFFFFFu);
        o.Write(len);
    }
}
