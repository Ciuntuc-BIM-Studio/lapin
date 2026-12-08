namespace Lapin.Drawing.Fonts;

/// <summary>
/// The fonts installed on this computer, by family (decision 1601: GitHub issue #195, in-app report #247). A text style may name
/// any installed font besides Lapin's own three (sans, serif, mono, which print in Lapin Sans); the engine measures a text in
/// the face it resolves to and the PDF embeds the letters it uses. A family that is not installed here, or whose licence does
/// not allow embedding (fsType), prints in Lapin Sans with Helvetica's widths, as before: <see cref="Status"/> says which.
/// The folders are the system's and the user's for each platform (and LAPIN_FONT_DIRS, separated as PATH is); read once, on
/// the first text that names a font of its own, never for Lapin's three. The browser's engine has none: everything is Lapin Sans.
/// Fonts the user loads from any file (decision 1860, GitHub #195) come before them: the fonts a project keeps (its
/// <c>LapinFont</c> resources, <see cref="UseProject"/>), then the user's own fonts folder (<see cref="LibraryDirectory"/>),
/// then the installed ones. A family the project keeps prints in the project's faces on every computer and in the browser.
/// </summary>
public static class InstalledFonts
{
    static readonly object Gate = new();
    static IReadOnlyList<string>? _dirs;
    static List<FontFace>? _faces;
    static string? _library;
    static readonly Dictionary<(string, bool, bool), OpenTypeFont?> Resolved = [];
    /// <summary>Counts what changed the fonts a family resolves to: a face resolved before a change is not kept after it.</summary>
    static long _generation;

    /// <summary>The faces resolved so far forgotten (under <see cref="Gate"/>).</summary>
    static void Forget()
    {
        Resolved.Clear();
        _generation++;
    }

    /// <summary>A project's fonts as last given (<see cref="UseProject"/>): the key of their files' hashes, and their faces.</summary>
    sealed class ProjectSet
    {
        public string Key = "";
        public List<FontFace> Faces = [];
    }

    /// <summary>Each model's fonts, held as long as the model is: a text prints in a font any open project keeps.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, ProjectSet> Projects = [];
    /// <summary>The faces of each font file read, by its SHA-256: read once however often the project is given again.</summary>
    static readonly Dictionary<string, List<FontFace>> BySha = [];
    static List<FontFace>? _projectFaces;

    /// <summary>
    /// The user's own fonts folder (desktop: <c>&lt;user data&gt;/fonts</c>), read with the installed fonts and before them; null:
    /// none (the browser, a test). Fonts the user keeps for every project on this computer (decision 1860).
    /// </summary>
    public static string? LibraryDirectory
    {
        get { lock (Gate) return _library; }
        set
        {
            lock (Gate)
            {
                _library = value;
                _faces = null;
                Forget();
            }
        }
    }

    /// <summary>The fonts folders read again on next use (a font added to the library or removed from it).</summary>
    public static void Refresh()
    {
        lock (Gate)
        {
            _faces = null;
            Forget();
        }
    }

    /// <summary>
    /// The fonts a model keeps (decision 1860): each file's SHA-256, its name and its bytes (asked only for a file not read
    /// before). The same list again does nothing; another replaces the model's, so a font removed prints in Lapin Sans again.
    /// </summary>
    public static void UseProject(object model, IReadOnlyList<(string Sha, string FileName, Func<byte[]?> Bytes)> fonts)
    {
        var key = string.Join(",", fonts.Select(f => f.Sha).Order(StringComparer.Ordinal));
        lock (Gate)
        {
            if (Projects.TryGetValue(model, out var had) && had.Key == key) return;
            if (had == null && key.Length == 0) return;
            var faces = new List<FontFace>();
            foreach (var (sha, name, bytes) in fonts)
            {
                if (!BySha.TryGetValue(sha, out var read))
                {
                    var b = bytes();
                    if (b == null) continue;
                    read = Read(b, name, "project");
                    BySha[sha] = read;
                }
                faces.AddRange(read);
            }
            Projects.AddOrUpdate(model, new ProjectSet { Key = key, Faces = faces });
            _projectFaces = null;
            Forget();
        }
    }

    /// <summary>The faces of a font file's bytes, read in memory (a font loaded from a file, kept in the project).</summary>
    public static List<FontFace> Read(byte[] bytes, string fileName, string source)
    {
        try { return [.. OpenTypeFont.ReadFaces(bytes, fileName).Select(f => f with { Bytes = bytes, Source = source })]; }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or KeyNotFoundException or InvalidDataException) { return []; }
    }

    /// <summary>The faces every open project keeps (decision 1860), each file's once.</summary>
    public static IReadOnlyList<FontFace> ProjectFaces
    {
        get
        {
            lock (Gate)
            {
                if (_projectFaces != null) return _projectFaces;
                var seen = new HashSet<(byte[], int)>();
                var o = new List<FontFace>();
                foreach (var (_, set) in Projects)
                    foreach (var f in set.Faces)
                        if (seen.Add((f.Bytes!, f.Index))) o.Add(f);
                return _projectFaces = o;
            }
        }
    }

    /// <summary>The fonts Lapin ships and draws itself: a style naming one never looks for an installed font.</summary>
    public static bool IsBuiltin(string? font) => font is null or "" or "sans" or "serif" or "mono" or "times";

    /// <summary>The folders searched for fonts on this platform, the user's last.</summary>
    public static IReadOnlyList<string> SystemDirectories()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var o = new List<string>();
        if (OperatingSystem.IsMacOS()) o.AddRange(["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library/Fonts")]);
        else if (OperatingSystem.IsWindows())
        {
            o.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts));
            o.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"));
        }
        else if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
            o.AddRange(["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local/share/fonts"), Path.Combine(home, ".fonts")]);
        if (Environment.GetEnvironmentVariable("LAPIN_FONT_DIRS") is { Length: > 0 } extra) o.AddRange(extra.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        return o.Where(d => d.Length > 0).ToList();
    }

    /// <summary>Searches these folders instead of the system's (null: the system's again); the list is read again on next use. For tests.</summary>
    public static void UseDirectories(IEnumerable<string>? dirs)
    {
        lock (Gate)
        {
            _dirs = dirs?.ToList();
            _faces = null;
            Forget();
        }
    }

    /// <summary>Every face found, read once.</summary>
    public static IReadOnlyList<FontFace> Faces
    {
        get
        {
            lock (Gate)
            {
                if (_faces != null) return _faces;
                var faces = new List<FontFace>();
                if (!OperatingSystem.IsBrowser())
                {
                    // The user's own fonts first: a family there and installed too prints in the library's faces.
                    if (_library != null)
                        foreach (var file in Files(_library)) faces.AddRange(OpenTypeFont.ReadFile(file).Select(f => f with { Source = "library" }));
                    foreach (var dir in _dirs ?? SystemDirectories())
                        foreach (var file in Files(dir)) faces.AddRange(OpenTypeFont.ReadFile(file));
                }
                return _faces = faces;
            }
        }
    }

    /// <summary>Whether a file's name is a font's: .ttf, .otf, or a collection, .ttc or .otc.</summary>
    public static bool IsFontFile(string name) => Path.GetExtension(name).ToLowerInvariant() is ".ttf" or ".otf" or ".ttc" or ".otc";

    static IEnumerable<string> Files(string dir)
    {
        IEnumerable<string> all;
        try
        {
            if (!Directory.Exists(dir)) return [];
            all = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6 }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return []; }
        return all.Where(IsFontFile);
    }

    /// <summary>The families installed (and in the user's library), each once, sorted; with whether a document may embed it (its regular face's licence).</summary>
    public static IReadOnlyList<(string Family, bool Embeddable, IReadOnlyList<string> Styles)> Families() => Families(Faces);

    /// <summary>The families of these faces, each once, sorted, with whether a document may embed one and their styles.</summary>
    public static IReadOnlyList<(string Family, bool Embeddable, IReadOnlyList<string> Styles)> Families(IEnumerable<FontFace> faces) =>
        [.. faces.GroupBy(f => f.Family, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.First().Family, g.Any(f => f.Embeddable), (IReadOnlyList<string>)[.. g.Select(f => f.Style).Distinct()]))
            .OrderBy(g => g.Item1, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// What becomes of a font a style names here: Lapin's own, kept in the project, in the user's library, installed (all
    /// embeddable), restricted by its licence, or missing.
    /// </summary>
    public static string Status(string? family)
    {
        if (IsBuiltin(family)) return "builtin";
        if (ProjectFaces.Any(f => f.Embeddable && Same(f, family!))) return "project";
        var faces = Faces.Where(f => Same(f, family!)).ToList();
        return faces.Count == 0 ? "missing" : faces.FirstOrDefault(f => f.Embeddable) is { } e ? (e.Source == "library" ? "library" : "installed") : "restricted";
    }

    static bool Same(FontFace f, string family) => string.Equals(f.Family, family.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The face a text in this family prints in: the one nearest its weight (bold 700, else 400) and slant; null for Lapin's own
    /// fonts, a family not installed, or one whose licence forbids embedding (the text prints in Lapin Sans then).
    /// </summary>
    public static OpenTypeFont? Resolve(string? family, bool bold, bool italic)
    {
        if (IsBuiltin(family)) return null;
        var key = (family!.Trim().ToLowerInvariant(), bold, italic);
        long generation;
        lock (Gate)
        {
            if (Resolved.TryGetValue(key, out var had)) return had;
            generation = _generation;
        }
        var target = bold ? 700 : 400;
        // The project's faces of the family when it keeps any (decision 1860), else the library's and the installed ones.
        var own = ProjectFaces.Where(f => f.Embeddable && Same(f, family)).ToList();
        var pool = own.Count > 0 ? own : Faces.Where(f => f.Embeddable && Same(f, family)).ToList();
        var face = pool.OrderBy(f => (f.Italic == italic ? 0 : 1000) + Math.Abs(f.Weight - target) + (f.Cff ? 1 : 0) + (f.Source == "installed" ? 2 : 0)).FirstOrDefault();
        var font = face == null ? null : OpenTypeFont.Load(face);
        lock (Gate)
            if (generation == _generation) Resolved[key] = font;
        return font;
    }

    /// <summary>The font a text is drawn in on screen and in an SVG: its own when it prints in it, else "sans" (Lapin Sans).</summary>
    public static string Printed(string font, bool bold, bool italic) => IsBuiltin(font) || Resolve(font, bold, italic) != null ? font : "sans";
}
