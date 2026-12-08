using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Package;

/// <summary>
/// The fonts a project keeps (decision 1860, GitHub #195), as parts of their own: a <c>LapinFont</c> resource holds its font
/// file (base64 in <c>data</c>) in the model, so it undoes, versions and travels with it; the package writes the file as it
/// came under <c>fonts/&lt;sha256&gt;.&lt;ext&gt;</c> (.ttf, .otf, .ttc or .otc), listed in the manifest with its hash like
/// every part, and the entity's row without the bytes (its <c>sha256</c> names the part). Reading puts the bytes back. Two
/// resources holding the same file share one part, and a version shares it with the live project as any unchanged part.
/// </summary>
public static class PackageFonts
{
    /// <summary>The model class of a font kept in the project (Lapin.Platform's ProjectFonts).</summary>
    public const string Class = "LapinFont";

    /// <summary>The folder of the package that holds the fonts' files.</summary>
    public const string Prefix = "fonts/";

    /// <summary>A font file's extension as its part keeps it: the file name's, when it is a font's; else .ttf.</summary>
    public static string Extension(string? fileName) =>
        Path.GetExtension(fileName ?? "").ToLowerInvariant() is var e && e is ".otf" or ".ttc" or ".otc" ? e : ".ttf";

    /// <summary>
    /// An entity as its row is written: a font without its bytes, which come out as a part (path, bytes) added to
    /// <paramref name="files"/> once per file. Any other entity, and a font holding no readable bytes, as it is.
    /// </summary>
    public static Entity Strip(Entity e, Dictionary<string, byte[]> files)
    {
        if (e.Class != Class || e.Str("data") is not { Length: > 0 } data) return e;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(data); }
        catch (FormatException) { return e; }
        var sha = LapinPackage.Hash(bytes);
        files.TryAdd(Prefix + sha + Extension(e.Str("fileName")), bytes);
        var attrs = e.CloneAttrs();
        attrs.Remove("data");
        attrs["sha256"] = sha;
        return e.With(attrs: attrs);
    }

    /// <summary>Whether a part is a font's file: <c>fonts/&lt;sha256&gt;.&lt;ext&gt;</c>.</summary>
    public static bool IsFontPart(string path) =>
        path.StartsWith(Prefix, StringComparison.Ordinal) && path.IndexOf('/', Prefix.Length) < 0 && path.Length > Prefix.Length + 64;

    /// <summary>
    /// The fonts read back: each font resource whose row names a part by its hash gets the part's bytes again. A font whose
    /// file the package does not hold stays without bytes (its texts print in Lapin Sans, as a font missing here).
    /// </summary>
    public static IReadOnlyList<Entity> Restore(IReadOnlyList<Entity> entities, IReadOnlyDictionary<string, byte[]> bySha)
    {
        if (bySha.Count == 0) return entities;
        return [.. entities.Select(e =>
        {
            if (e.Class != Class || e.Str("data") is { Length: > 0 } || e.Str("sha256") is not { } sha || !bySha.TryGetValue(sha, out var bytes)) return e;
            var attrs = e.CloneAttrs();
            attrs["data"] = Convert.ToBase64String(bytes);
            return e.With(attrs: attrs);
        })];
    }
}
