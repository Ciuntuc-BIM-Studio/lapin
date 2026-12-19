using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>The export options a 3D format honours (docs/plan-render-bridge.md R4): those it does not are greyed in the dialog and left out of its scene.</summary>
[Flags]
public enum MeshOptions
{
    None = 0,
    /// <summary>The lights of the elements carried (<see cref="MeshScene.Lights"/>).</summary>
    Lights = 1,
    /// <summary>The saved 3D views' cameras (<see cref="MeshScene.Cameras"/>).</summary>
    Cameras = 2,
    /// <summary>The project's sun as a directional light, when asked.</summary>
    Sun = 4,
    /// <summary>The elements' edges as lines, when asked.</summary>
    Edges = 8,
    /// <summary>The materials' own images.</summary>
    Textures = 16,
    /// <summary>A sample of the point clouds shown, when asked.</summary>
    PointClouds = 32,
}

/// <summary>One file of a writer that gives several (<see cref="MeshWriteOutput.Files"/>): its path in the zip and its bytes.</summary>
public sealed record MeshFile(string Name, byte[] Bytes);

/// <summary>
/// What a registered format's writer gives back: the file's bytes, or several files the export packs in a zip (then the format's
/// first extension is "zip", as OBJ's), and what it wants the user told (added to the export's notes).
/// </summary>
public sealed record MeshWriteOutput(byte[]? Bytes, IReadOnlyList<MeshFile>? Files = null, IReadOnlyList<string>? Notes = null)
{
    public static MeshWriteOutput Of(byte[] bytes, params string[] notes) => new(bytes, null, notes);
    public static MeshWriteOutput Zip(IReadOnlyList<MeshFile> files, params string[] notes) => new(null, files, notes);
}

/// <summary>
/// A 3D format a module adds (docs/plan-render-bridge.md R4, contract 1.2): its id (<c>project.exportMesh</c>'s <c>format</c>),
/// the name the dialog shows, its file extensions (the first names the file), whether it is binary, the options it honours, and
/// its writer, which gets the scene built for it (lights, cameras, sun, edges and clouds only when it honours them) and the
/// options asked. Registered with <see cref="MeshExportHooks.Register"/>; one per id in a product, never one of Lapin's own.
/// </summary>
public sealed partial class MeshFormat : IKeyedService
{
    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<string> Extensions { get; }
    public bool Binary { get; }
    public MeshOptions Honours { get; }
    public Func<MeshScene, MeshExportOptions, MeshWriteOutput> Write { get; }

    string IKeyedService.Key => Id;
    string IKeyedService.What => "3D format";

    public MeshFormat(string id, string name, IReadOnlyList<string> extensions, Func<MeshScene, MeshExportOptions, MeshWriteOutput> write,
        bool binary = true, MeshOptions honours = MeshOptions.None)
    {
        id = (id ?? "").Trim().ToLowerInvariant();
        if (!IdPattern().IsMatch(id)) throw new ArgumentException($"„{id}” is not a 3D format's id: lowercase letters, digits, - or _, at most 16, starting with a letter.");
        if (MeshFormats.Reserved.Contains(id)) throw new ArgumentException($"„{id}” is one of Lapin's own formats: an extension adds a format of its own.");
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException($"The 3D format „{id}” has no name.");
        var ext = (extensions ?? []).Select(e => (e ?? "").Trim().TrimStart('.').ToLowerInvariant()).ToList();
        if (ext.Count == 0 || ext.Any(e => !ExtPattern().IsMatch(e))) throw new ArgumentException($"The 3D format „{id}” names no file extension, or one that is not letters and digits („fbx”).");
        Id = id;
        Name = name.Trim();
        Extensions = ext;
        Write = write ?? throw new ArgumentNullException(nameof(write));
        Binary = binary;
        Honours = honours;
    }

    [GeneratedRegex("^[a-z][a-z0-9_-]{0,15}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9]{1,10}$")]
    private static partial Regex ExtPattern();
}

/// <summary>A 3D format as <c>mesh.formats</c> lists it: Lapin's own, then those modules registered, in load order.</summary>
public sealed record MeshFormatInfo(string Id, string Name, IReadOnlyList<string> Extensions, bool Binary, MeshOptions Honours, bool BuiltIn, string? From = null)
{
    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["id"] = Id, ["name"] = Name,
            ["extensions"] = new JsonArray(Extensions.Select(e => (JsonNode)e).ToArray()),
            ["binary"] = Binary,
            ["options"] = new JsonArray(MeshFormats.OptionNames(Honours).Select(n => (JsonNode)n).ToArray()),
            ["builtIn"] = BuiltIn,
        };
        if (From != null) o["from"] = From;
        return o;
    }
}

/// <summary>Lapin's own 3D formats and those modules registered (<see cref="MeshExportHooks"/>).</summary>
public static class MeshFormats
{
    const MeshOptions Gltf = MeshOptions.Lights | MeshOptions.Cameras | MeshOptions.Sun | MeshOptions.Edges | MeshOptions.Textures | MeshOptions.PointClouds;

    /// <summary>Lapin's own, in the order of <see cref="MeshExportOptions.Formats"/> (the Export 3D dialog's, then the exchange formats).</summary>
    public static readonly IReadOnlyList<MeshFormatInfo> BuiltIn =
    [
        new("glb", "GLB", ["glb"], true, Gltf, true),
        new("gltf", "glTF", ["gltf"], false, Gltf, true),
        new("usdz", "USDZ", ["usdz"], true, MeshOptions.Edges | MeshOptions.Textures, true),
        new("usda", "USDA", ["usda"], false, MeshOptions.Edges, true),
        new("dae", "COLLADA", ["dae"], false, MeshOptions.Edges, true),
        new("obj", "OBJ + MTL", ["zip"], true, MeshOptions.Textures, true),
        new("stl", "STL (CNC / 3D print)", ["stl"], true, MeshOptions.None, true),
        new("3mf", "3MF (CNC / 3D print)", ["3mf"], true, MeshOptions.None, true),
        new("frag", "Fragments", ["frag"], true, MeshOptions.None, true),
        new("bos", "BIM Open Schema", ["bos"], true, MeshOptions.None, true),
    ];

    /// <summary>The ids no module may register: Lapin's own 3D formats, and the exchange formats' (IFC, STEP) and the zip.</summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string>(MeshExportOptions.Formats.Concat(["ifc", "ifczip", "ifcxml", "step", "stp", "zip"]));

    public static bool IsBuiltIn(string format) => MeshExportOptions.Formats.Contains(format);

    /// <summary>What an unknown format is told: neither Lapin's own nor one an installed extension added.</summary>
    public static string NotHere(string format) => $"„{format}” is not a 3D format here: install the extension that adds it.";

    /// <summary>The format modules registered under <paramref name="id"/>, or null.</summary>
    public static MeshFormat? Registered(IServices services, string id) => services.All<MeshFormat>().FirstOrDefault(f => f.Id == id);

    /// <summary>Every format: Lapin's own in their order, then the registered ones in load order, each with the module that added it.</summary>
    public static IReadOnlyList<MeshFormatInfo> All(ModuleCatalog catalog) =>
        [.. BuiltIn, .. catalog.All<MeshFormat>().Select(f => new MeshFormatInfo(f.Id, f.Name, f.Extensions, f.Binary, f.Honours, false, catalog.ModuleOf(f)))];

    /// <summary><c>mesh.formats</c>' answer.</summary>
    public static JsonArray ToJson(ModuleCatalog catalog) => new(All(catalog).Select(f => (JsonNode)f.ToJson()).ToArray());

    static readonly (MeshOptions Flag, string Name)[] Names =
        [(MeshOptions.Lights, "lights"), (MeshOptions.Cameras, "cameras"), (MeshOptions.Sun, "sun"), (MeshOptions.Edges, "edges"), (MeshOptions.Textures, "textures"), (MeshOptions.PointClouds, "pointClouds")];

    /// <summary>The options' names as the protocol has them (lights, cameras, sun, edges, textures, pointClouds).</summary>
    public static IEnumerable<string> OptionNames(MeshOptions o) => Names.Where(n => o.HasFlag(n.Flag)).Select(n => n.Name);

    /// <summary>The options a registered format is given: those it does not honour turned off, each one asked for told in <paramref name="notes"/>.</summary>
    internal static MeshExportOptions For(MeshFormat f, MeshExportOptions o, List<string> notes)
    {
        bool Keep(MeshOptions flag, bool asked, string what, bool tell = true)
        {
            if (!asked || f.Honours.HasFlag(flag)) return asked;
            if (tell) notes.Add($"{f.Name} does not carry {what}: left out.");
            return false;
        }
        return o with
        {
            // The lights and cameras go by default: a format without them is not worth a note.
            Lights = Keep(MeshOptions.Lights, o.Lights, "lights", tell: false),
            Cameras = Keep(MeshOptions.Cameras, o.Cameras, "cameras", tell: false),
            Sun = Keep(MeshOptions.Sun, o.Sun, "the sun"),
            Edges = Keep(MeshOptions.Edges, o.Edges, "edges"),
            PointClouds = Keep(MeshOptions.PointClouds, o.PointClouds, "point clouds"),
            Registered = true,
        };
    }

    /// <summary>A registered format's writer run: its bytes (its files zipped), its notes added; what it throws said as the format's.</summary>
    internal static byte[] Run(MeshFormat f, MeshScene scene, MeshExportOptions o)
    {
        MeshWriteOutput output;
        try { output = f.Write(scene, o) ?? throw new CommandException($"The {f.Name} writer gave nothing."); }
        catch (CommandException) { throw; }
        catch (Exception e) { throw new CommandException($"The {f.Name} writer failed: {e.Message}"); }
        if (output.Notes != null) scene.Notes.AddRange(output.Notes.Where(n => !string.IsNullOrWhiteSpace(n)));
        if (output.Files is { Count: > 0 } files)
        {
            if (f.Extensions[0] != "zip") throw new CommandException($"The {f.Name} writer gave several files, but its format's file is .{f.Extensions[0]}, not .zip.");
            return Zip(files);
        }
        return output.Bytes ?? throw new CommandException($"The {f.Name} writer gave no bytes.");
    }

    static byte[] Zip(IReadOnlyList<MeshFile> files)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            foreach (var file in files)
            {
                var entry = zip.CreateEntry(file.Name, CompressionLevel.Optimal);
                using var s = entry.Open();
                s.Write(file.Bytes);
            }
        }
        return ms.ToArray();
    }
}

/// <summary>
/// The hook by which a module adds a 3D export format (docs/plan-render-bridge.md R4, decision 1009; contract 1.2): from its
/// <c>Register</c>, <c>MeshExportHooks.Register(registry, new MeshFormat("fbx", "FBX (D5 Render)", ["fbx"], Write, honours: …))</c>.
/// The format is a service of the module's catalog, so it lives as long as the product loaded (one per host; a test's
/// catalog its own) and an extension whose registration fails leaves nothing. An id of Lapin's own, or one another module
/// registered, is refused, which fails that module's registration with the reason.
/// </summary>
public static class MeshExportHooks
{
    public static void Register(IModuleRegistry registry, MeshFormat format)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(format);
        registry.Service(format);
    }
}
