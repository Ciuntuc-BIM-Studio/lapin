using System.Text.Json.Nodes;
using Lapin.Drawing.Fonts;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Fonts the user loads from any file (decision 1860, GitHub #195): a studio's house font, a logo's. Kept in the project
/// (<see cref="Class"/>: a resource per font file, holding the file as it came, base64, its faces' names and licence), so it
/// undoes, versions, goes into templates and travels with the .lapin (its file a part of its own, <c>fonts/&lt;sha256&gt;.ext</c>,
/// Lapin.Package's PackageFonts) and opens with its fonts on any computer and in the browser. Or kept in the user's own
/// fonts folder on this computer (<see cref="InstalledFonts.LibraryDirectory"/>), for every project, as an installed font is.
/// A text style names the family as before: the engine measures, embeds in the PDF and names in DXF a font kept in the
/// project exactly as an installed one, before an installed font of the same family.
/// <para>
/// The licence (OpenType's fsType) decides: a font that may not be embedded at all (restricted, bitmap only) is refused; one
/// only for preview and print may not travel inside an editable project, so it is refused there and may go into the library
/// (its PDFs still embed it). Removing a font leaves the styles naming it: their texts print in Lapin Sans, with the Text tab's warning.
/// </para>
/// </summary>
public static class ProjectFonts
{
    /// <summary>The class of a font the project keeps; Lapin.Package's PackageFonts writes its file as a part of its own.</summary>
    public const string Class = "LapinFont";

    /// <summary>The largest font file taken (a CJK collection is some 20 MB).</summary>
    public const int MaxBytes = 32 * 1024 * 1024;

    /// <summary>The most files one load takes.</summary>
    public const int MaxFiles = 64;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Font", [new("family", "Family", "text", ReadOnly: true), new("fileName", "File", "text", ReadOnly: true)], "#888888", Kind: "resource"));

        // Font files loaded into the project ({files: [{name, data (base64)}]}), a whole family at once, one undo step. A file
        // already kept is skipped; one refused (not a font, too large, its licence) is said in `refused` with why; when none
        // could be kept the command is refused with the reasons.
        r.Command("fonts.load", "Load fonts", (ctx, a) =>
        {
            var files = Files(a);
            var added = new JsonArray();
            var already = new JsonArray();
            var refused = new JsonArray();
            var held = ctx.Model.OfClass(Class).Select(e => e.Str("sha256")).OfType<string>().ToHashSet(StringComparer.Ordinal);
            foreach (var (name, data) in files)
            {
                var (bytes, faces, why) = Inspect(name, data);
                if (why == null && faces.FirstOrDefault(f => !f.Keepable) is { } kept)
                    why = !kept.Embeddable ? Restricted(name) : PrintOnly(name);
                if (why != null) { refused.Add((JsonNode)new JsonObject { ["name"] = name, ["reason"] = why }); continue; }
                var sha = Hashes.Sha256Hex(bytes!);
                if (!held.Add(sha)) { already.Add((JsonNode)name); continue; }
                var e = Entity(ctx.NewId(), Path.GetFileName(name), bytes!, sha, faces);
                ctx.Add(e);
                added.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["family"] = faces[0].Family, ["styles"] = new JsonArray([.. faces.Select(f => (JsonNode)f.Style)]) });
            }
            if (added.Count == 0 && already.Count == 0)
                throw new CommandException(string.Join(" ", refused.Select(x => (string?)x?["reason"])));
            return new JsonObject { ["added"] = added, ["already"] = already, ["refused"] = refused };
        });

        // A font family installed on this computer (or in the library) kept in the project too ({family}): its files as they are,
        // when its licence lets a project carry it. The host's disk is read: no guest of a shared session runs it.
        r.Command("fonts.keep", "Keep font in project", (ctx, a) =>
        {
            var family = ((string?)a["family"])?.Trim() is { Length: > 0 } f ? f : throw new CommandException("Which font?");
            var faces = InstalledFonts.Faces.Where(x => string.Equals(x.Family, family, StringComparison.OrdinalIgnoreCase)).ToList();
            if (faces.Count == 0) throw new CommandException($"The font {family} is not installed on this computer.");
            if (faces.All(x => !x.Embeddable)) throw new CommandException(Restricted(family));
            if (faces.All(x => !x.Keepable)) throw new CommandException(PrintOnly(family));
            var held = ctx.Model.OfClass(Class).Select(e => e.Str("sha256")).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var added = 0;
            foreach (var path in faces.Where(x => x.Keepable).Select(x => x.Path).Distinct())
            {
                byte[] bytes;
                try { bytes = File.ReadAllBytes(path); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new CommandException($"{Path.GetFileName(path)} could not be read: {e.Message}"); }
                var (_, all, why) = Inspect(path, bytes);
                if (why != null || all.Any(x => !x.Keepable)) continue;
                var sha = Hashes.Sha256Hex(bytes);
                if (!held.Add(sha)) continue;
                ctx.Add(Entity(ctx.NewId(), Path.GetFileName(path), bytes, sha, all));
                added++;
            }
            if (added == 0) throw new CommandException($"The project already keeps {family}.");
            return new JsonObject { ["added"] = added };
        });
        r.HostOnly("fonts.keep");

        // A font the project keeps removed ({id}), or every file of a family ({family}), one undo step. The styles keep its name:
        // their texts print in an installed font of that family, else in Lapin Sans, and the Text tab says so.
        r.Command("fonts.remove", "Remove font", (ctx, a) =>
        {
            var id = (string?)a["id"];
            var family = ((string?)a["family"])?.Trim();
            var gone = ctx.Model.OfClass(Class).Where(e => id != null ? e.Id == id : family is { Length: > 0 } && Families(e).Contains(family, StringComparer.OrdinalIgnoreCase)).ToList();
            if (gone.Count == 0) throw new CommandException("The project keeps no such font.");
            foreach (var e in gone) ctx.Remove(e.Id);
            return new JsonObject { ["removed"] = gone.Count };
        });

        // A font file the project keeps ({id}): its bytes (base64) and faces, for the interface to draw texts in it (FontFace).
        r.Query("fonts.data", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") is { Class: Class } f ? f : throw new CommandException("There is no such font.");
            return new JsonObject { ["id"] = e.Id, ["fileName"] = e.Str("fileName"), ["data"] = e.Str("data"), ["faces"] = e.Attrs["faces"]?.DeepClone() };
        });

        // Font files kept in the user's own fonts folder ({files: [{name, data}]}), for every project on this computer: not a
        // change to the project. Fonts only for preview and print go here too (their PDFs embed them); restricted ones never.
        r.Query("fonts.libraryAdd", (q, a) =>
        {
            var dir = Library();
            var added = new JsonArray();
            var refused = new JsonArray();
            foreach (var (name, data) in Files(a))
            {
                var (bytes, faces, why) = Inspect(name, data);
                if (why == null && faces.All(f => !f.Embeddable)) why = Restricted(name);
                if (why != null) { refused.Add((JsonNode)new JsonObject { ["name"] = name, ["reason"] = why }); continue; }
                var file = Path.Combine(dir, SafeName(name));
                try
                {
                    Directory.CreateDirectory(dir);
                    AtomicFile.Write(file, bytes!);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { refused.Add((JsonNode)new JsonObject { ["name"] = name, ["reason"] = $"{name} could not be written: {e.Message}" }); continue; }
                added.Add((JsonNode)new JsonObject { ["fileName"] = Path.GetFileName(file), ["family"] = faces[0].Family });
            }
            InstalledFonts.Refresh();
            if (added.Count == 0) throw new CommandException(string.Join(" ", refused.Select(x => (string?)x?["reason"])));
            return new JsonObject { ["added"] = added, ["refused"] = refused };
        });
        r.HostOnly("fonts.libraryAdd");

        // A file taken out of the user's fonts folder ({fileName}).
        r.Query("fonts.libraryRemove", (q, a) =>
        {
            var dir = Library();
            var name = Path.GetFileName((string?)a["fileName"] ?? "");
            var file = Path.Combine(dir, name);
            if (name.Length == 0 || !InstalledFonts.IsFontFile(name) || !File.Exists(file)) throw new CommandException("Your fonts folder has no such file.");
            try { File.Delete(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new CommandException($"{name} could not be removed: {e.Message}"); }
            InstalledFonts.Refresh();
            return new JsonObject { ["removed"] = name };
        });
        r.HostOnly("fonts.libraryRemove");
    }

    static Entity Entity(string id, string fileName, byte[] bytes, string sha, IReadOnlyList<FontFace> faces) =>
        new(id, Class, Title(faces, fileName), new JsonObject
        {
            ["family"] = faces[0].Family,
            ["fileName"] = fileName,
            ["sha256"] = sha,
            ["size"] = bytes.Length,
            ["faces"] = new JsonArray([.. faces.Select(f => (JsonNode)new JsonObject
            {
                ["family"] = f.Family, ["style"] = f.Style, ["weight"] = f.Weight, ["italic"] = f.Italic, ["fsType"] = f.FsType, ["cff"] = f.Cff, ["index"] = f.Index,
            })]),
            ["data"] = Convert.ToBase64String(bytes),
        });

    /// <summary>A font's name in the project: its family and its faces' styles ("Nimbus Sans Bold Italic").</summary>
    static string Title(IReadOnlyList<FontFace> faces, string fileName) =>
        faces.Count == 1 ? $"{faces[0].Family} {faces[0].Style}" : faces.Select(f => f.Family).Distinct().Count() == 1 ? $"{faces[0].Family} ({faces.Count})" : Path.GetFileName(fileName);

    /// <summary>The families a font resource holds, from its faces as loaded.</summary>
    public static IEnumerable<string> Families(Entity e) =>
        e.Attrs["faces"] is JsonArray faces ? faces.Select(f => (string?)f?["family"]).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase) : e.Str("family") is { } f ? [f] : [];

    static string Restricted(string name) =>
        $"The licence of {Path.GetFileName(name)} does not allow embedding it in documents (its fsType says restricted): Lapin cannot use it in drawings or PDFs.";

    static string PrintOnly(string name) =>
        $"The licence of {Path.GetFileName(name)} allows embedding it for preview and print only, not inside a project others may edit: keep it in your fonts on this computer instead (its PDFs embed it).";

    static string Library() =>
        OperatingSystem.IsBrowser() || InstalledFonts.LibraryDirectory is not { Length: > 0 } dir
            ? throw new CommandException("Your own fonts folder is on the desktop app: in the browser, load fonts into the project.")
            : dir;

    /// <summary>A file name safe in the fonts folder: its name only, characters a file system refuses replaced.</summary>
    static string SafeName(string name)
    {
        var n = Path.GetFileName(name.Replace('\\', '/'));
        foreach (var c in Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|'])) n = n.Replace(c, '_');
        return n.Trim().TrimStart('.') is { Length: > 0 } s ? s : "font.ttf";
    }

    /// <summary>The files a load names: {files: [{name, data}]}, or one {name, data}.</summary>
    static List<(string Name, string Data)> Files(JsonObject a)
    {
        var list = a["files"] is JsonArray arr ? arr.OfType<JsonObject>().ToList() : a["data"] != null ? [a] : [];
        if (list.Count == 0) throw new CommandException("Which font files?");
        if (list.Count > MaxFiles) throw new CommandException($"At most {MaxFiles} font files at once.");
        return [.. list.Select(f => (((string?)f["name"])?.Trim() is { Length: > 0 } n ? n : "font.ttf", (string?)f["data"] ?? ""))];
    }

    /// <summary>A file read as a font: its bytes and faces, or why it is not one Lapin can use.</summary>
    public static (byte[]? Bytes, IReadOnlyList<FontFace> Faces, string? Why) Inspect(string name, string base64)
    {
        byte[] bytes;
        try { bytes = Convert.FromBase64String(base64); }
        catch (FormatException) { return (null, [], $"{Path.GetFileName(name)} did not arrive whole (its data is not base64)."); }
        return Inspect(name, bytes);
    }

    /// <summary>A file's bytes read as a font: its faces, each read whole, or why it is not one Lapin can use.</summary>
    public static (byte[]? Bytes, IReadOnlyList<FontFace> Faces, string? Why) Inspect(string name, byte[] bytes)
    {
        var file = Path.GetFileName(name);
        if (!InstalledFonts.IsFontFile(file)) return (null, [], $"{file} is not a font file (.ttf, .otf, .ttc or .otc).");
        if (bytes.Length > MaxBytes) return (null, [], $"{file} is larger than {MaxBytes / 1024 / 1024} MB.");
        var faces = InstalledFonts.Read(bytes, file, "project");
        // Every face read whole, as drawings will (its cmap, advances and metrics), not only named.
        if (faces.Count == 0 || faces.Any(f => OpenTypeFont.Load(f) == null)) return (null, [], $"{file} could not be read as a font.");
        return (bytes, faces, null);
    }

    /// <summary>
    /// The fonts this model keeps given to the drawings (<see cref="InstalledFonts.UseProject"/>): what every text measures and
    /// prints in. Cheap when nothing changed; called where the drafting standards are read.
    /// </summary>
    public static void Sync(IModelView m) =>
        InstalledFonts.UseProject(m, [.. m.OfClass(Class).Where(e => e.Str("sha256") is { Length: > 0 }).Select(e =>
            (e.Str("sha256")!, e.Str("fileName") ?? "font.ttf", (Func<byte[]?>)(() => Bytes(e))))]);

    /// <summary>A font resource's file, or null when it holds none.</summary>
    public static byte[]? Bytes(Entity e)
    {
        try { return e.Str("data") is { Length: > 0 } d ? Convert.FromBase64String(d) : null; }
        catch (FormatException) { return null; }
    }
}
