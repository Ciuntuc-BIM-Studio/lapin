namespace Lapin.Drawing.Fonts;

/// <summary>
/// The fonts installed on this computer, by family (decision 1601: GitHub issue #195, in-app report #247). A text style may name
/// any installed font besides Lapin's own three (sans, serif, mono, which print in Lapin Sans); the engine measures a text in
/// the face it resolves to and the PDF embeds the letters it uses. A family that is not installed here, or whose licence does
/// not allow embedding (fsType), prints in Lapin Sans with Helvetica's widths, as before: <see cref="Status"/> says which.
/// The folders are the system's and the user's for each platform (and LAPIN_FONT_DIRS, separated as PATH is); read once, on
/// the first text that names a font of its own, never for Lapin's three. The browser's engine has none: everything is Lapin Sans.
/// </summary>
public static class InstalledFonts
{
    static readonly object Gate = new();
    static IReadOnlyList<string>? _dirs;
    static List<FontFace>? _faces;
    static readonly Dictionary<(string, bool, bool), OpenTypeFont?> Resolved = [];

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
            Resolved.Clear();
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
                    foreach (var dir in _dirs ?? SystemDirectories())
                        foreach (var file in Files(dir)) faces.AddRange(OpenTypeFont.ReadFile(file));
                return _faces = faces;
            }
        }
    }

    static IEnumerable<string> Files(string dir)
    {
        IEnumerable<string> all;
        try
        {
            if (!Directory.Exists(dir)) return [];
            all = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6 }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return []; }
        return all.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ttf" or ".otf" or ".ttc" or ".otc");
    }

    /// <summary>The families installed, each once, sorted; with whether a document may embed it (its regular face's licence).</summary>
    public static IReadOnlyList<(string Family, bool Embeddable, IReadOnlyList<string> Styles)> Families() =>
        [.. Faces.GroupBy(f => f.Family, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.First().Family, g.Any(f => f.Embeddable), (IReadOnlyList<string>)[.. g.Select(f => f.Style).Distinct()]))
            .OrderBy(g => g.Item1, StringComparer.OrdinalIgnoreCase)];

    /// <summary>What becomes of a font a style names here: Lapin's own, installed (and embeddable), restricted by its licence, or missing.</summary>
    public static string Status(string? family)
    {
        if (IsBuiltin(family)) return "builtin";
        var faces = Faces.Where(f => string.Equals(f.Family, family!.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        return faces.Count == 0 ? "missing" : faces.Any(f => f.Embeddable) ? "installed" : "restricted";
    }

    /// <summary>
    /// The face a text in this family prints in: the one nearest its weight (bold 700, else 400) and slant; null for Lapin's own
    /// fonts, a family not installed, or one whose licence forbids embedding (the text prints in Lapin Sans then).
    /// </summary>
    public static OpenTypeFont? Resolve(string? family, bool bold, bool italic)
    {
        if (IsBuiltin(family)) return null;
        var key = (family!.Trim().ToLowerInvariant(), bold, italic);
        lock (Gate)
            if (Resolved.TryGetValue(key, out var had)) return had;
        var target = bold ? 700 : 400;
        var face = Faces.Where(f => f.Embeddable && string.Equals(f.Family, family.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => (f.Italic == italic ? 0 : 1000) + Math.Abs(f.Weight - target) + (f.Cff ? 1 : 0)).FirstOrDefault();
        var font = face == null ? null : OpenTypeFont.Load(face);
        lock (Gate) Resolved[key] = font;
        return font;
    }

    /// <summary>The font a text is drawn in on screen and in an SVG: its own when it prints in it, else "sans" (Lapin Sans).</summary>
    public static string Printed(string font, bool bold, bool italic) => IsBuiltin(font) || Resolve(font, bold, italic) != null ? font : "sans";
}
