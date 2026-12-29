using System.Reflection;
using System.Text;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// Lapin's viewer for Godot (docs/plan-render-bridge.md, the Godot target): a small Godot 4 project written beside the GLB of a
/// render link that sends to Godot, in <see cref="RenderLinks.GodotFolder"/>. Opened once in Godot (its project.godot) and run,
/// it shows the GLB and reloads it after each save in Lapin, with a panel for the views, the sun, the light, the storeys and the
/// picked element. The project is Lapin's own MIT code (GodotViewer/*.gd), embedded in this assembly; Godot itself is not
/// shipped or needed by Lapin.
/// <list type="bullet">
/// <item><c>lapin.cfg</c> names the GLB, relative to the folder and absolute, and is written at every call;</item>
/// <item>the scripts (<c>main.gd</c>, <c>panel.gd</c>) start with <c>lapin-viewer N</c>: one of an older N is replaced by this
/// build's, one without that line (rewritten by the user) is left alone;</item>
/// <item><c>project.godot</c> and <c>main.tscn</c> are written only when missing, since the Godot editor rewrites them; a
/// <c>project.godot</c> without a physics engine gets Jolt's section added (a viewer written before Jolt: Godot Physics caught
/// the walker on a floor mesh's inner edges), the rest of it left as it is.</item>
/// </list>
/// </summary>
public static class GodotViewer
{
    static readonly string[] Scripts = ["main.gd", "panel.gd", "live.gd"];
    static readonly string[] Once = ["project.godot", "main.tscn"];

    /// <summary>The viewer's version, as its scripts' first line says it.</summary>
    public static int Version => VersionOf(Resource("main.gd")) ?? 0;

    /// <summary>
    /// The viewer project beside <paramref name="glbPath"/>, made or brought up to date. Answers whether the folder was made now
    /// (the link's first write), so the caller says once where it is and how to open it.
    /// </summary>
    public static bool Ensure(string glbPath)
    {
        var folder = RenderLinks.GodotFolder(glbPath);
        var made = !Directory.Exists(folder);
        Directory.CreateDirectory(folder);
        foreach (var name in Once)
        {
            var path = Path.Combine(folder, name);
            if (!File.Exists(path)) AtomicFile.Write(path, Encoding.UTF8.GetBytes(Resource(name)));
        }
        var project = Path.Combine(folder, "project.godot");
        var text = File.ReadAllText(project);
        if (!text.Contains("3d/physics_engine", StringComparison.Ordinal))
            AtomicFile.Write(project, Encoding.UTF8.GetBytes(text.TrimEnd('\n') + "\n\n[physics]\n\n3d/physics_engine=\"Jolt Physics\"\n"));
        foreach (var name in Scripts)
        {
            var path = Path.Combine(folder, name);
            var ours = Resource(name);
            if (File.Exists(path))
            {
                var theirs = VersionOf(File.ReadLines(path).FirstOrDefault() ?? "");
                if (theirs == null || theirs >= VersionOf(ours)) continue;
            }
            AtomicFile.Write(path, Encoding.UTF8.GetBytes(ours));
        }
        var cfg = $"; Written by Lapin at each write of its render link: the GLB this viewer shows.\n[lapin]\n\nglb=\"{Escape(Path.GetRelativePath(folder, glbPath).Replace('\\', '/'))}\"\nglb_absolute=\"{Escape(Path.GetFullPath(glbPath).Replace('\\', '/'))}\"\n";
        var cfgPath = Path.Combine(folder, "lapin.cfg");
        if (!File.Exists(cfgPath) || File.ReadAllText(cfgPath) != cfg) AtomicFile.Write(cfgPath, Encoding.UTF8.GetBytes(cfg));
        return made;
    }

    /// <summary>The note a link's first write to Godot gives: where the viewer is and how to open it.</summary>
    public static string Note(string glbPath) =>
        $"Godot: open {Path.Combine(Path.GetFileName(RenderLinks.GodotFolder(glbPath)), "project.godot")} beside the file in Godot 4.4 or newer and press Run; the model reloads after each save.";

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    /// <summary>N in a first line "# lapin-viewer N" (or "; lapin-viewer N"); null when the line is not Lapin's.</summary>
    static int? VersionOf(string text)
    {
        var first = text.Split('\n', 2)[0].Trim().TrimStart('#', ';').Trim();
        const string mark = "lapin-viewer ";
        return first.StartsWith(mark, StringComparison.Ordinal) && int.TryParse(first[mark.Length..], out var n) ? n : null;
    }

    static string Resource(string name)
    {
        using var s = typeof(GodotViewer).Assembly.GetManifestResourceStream("GodotViewer/" + name)
            ?? throw new InvalidOperationException($"The Godot viewer's {name} is missing from Lapin.Mesh.");
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    }
}
