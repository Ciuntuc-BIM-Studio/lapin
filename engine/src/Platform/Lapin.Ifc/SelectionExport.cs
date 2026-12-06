using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing.Export;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>What a selection's export wrote: its format, its file's name, the elements in it and what it says of them.</summary>
public sealed record SelectionExportResult(string Format, string Name, int Elements, int Selected, IReadOnlyList<string> Notes)
{
    public JsonObject ToJson() => new()
    {
        ["format"] = Format, ["name"] = Name, ["elements"] = Elements, ["selected"] = Selected,
        ["notes"] = new JsonArray(Notes.Select(n => (JsonNode)n).ToArray()),
    };
}

/// <summary>
/// WBLOCK (in-app report #238, decisions 1212–1213): the elements selected as a file of their own, IFC (the default) or DXF,
/// the project left as it is (no undo step: nothing in the model changes). One engine call for the command line's WBLOCK and
/// for File → Export → Export selected objects.
/// <para>
/// What goes with the selection (<see cref="Closure"/>): a group's members (an array's items), a wall's doors and windows
/// (its openings are its own and always cut it), an element's parts (a curtain wall's doors, a placed part's members). A door
/// or window selected without its wall goes alone: its opening is the wall's, so the file has no opening for it, and says so.
/// </para>
/// <para>
/// IFC: <see cref="IfcExport"/> itself with <see cref="IfcExportOptions.Selection"/>: the classes, GlobalIds, types, property
/// sets, materials and classifications the whole project's export writes, on the storeys the selection stands on, under the
/// project, site and building. DXF: the bodies as 3DFACEs in millimetres from the internal origin, z up, one layer per IFC
/// class, each face in its part's colour (a layered wall's layers keep their own).
/// </para>
/// </summary>
public static class SelectionExport
{
    public static readonly string[] Formats = ["ifc", "dxf"];

    /// <summary>
    /// The elements a selection exports: the ids given, a group's members and an array's items in its place, each element's
    /// openings and what fills them, its parts (IfcRelAggregates), and theirs again; the spatial structure, types and drafting
    /// left out (a type goes with its elements). <paramref name="notes"/> takes what the file will lack.
    /// </summary>
    public static HashSet<string> Closure(IModelView m, IEnumerable<string> ids, List<string>? notes = null)
    {
        var (elements, _) = Groups.Expand(m, ids);
        var o = new HashSet<string>();
        var queue = new Queue<string>();
        var unknown = 0;
        foreach (var id in elements)
        {
            if (m.Get(id) is not { } e) { unknown++; continue; }
            if (e.Class is IfcClass.Project or IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey) continue;
            if (o.Add(id)) queue.Enqueue(id);
        }
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var hosted in m.RelatedOf(id, IfcClass.RelVoidsElement).ToList())
            {
                if (o.Add(hosted.Id)) queue.Enqueue(hosted.Id);
                foreach (var fill in m.RelatedOf(hosted.Id, IfcClass.RelFillsElement).ToList()) if (o.Add(fill.Id)) queue.Enqueue(fill.Id);
            }
            foreach (var part in m.RelatedOf(id, IfcClass.RelAggregates).ToList()) if (o.Add(part.Id)) queue.Enqueue(part.Id);
        }
        // A door or window whose wall is not selected: alone, without the wall's opening.
        var alone = o.Count(id => m.RelatingOf(id, IfcClass.RelFillsElement) is { } opening && m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) is { } host && !o.Contains(host.Id));
        if (alone > 0) notes?.Add($"{alone} door{(alone == 1 ? " or window goes" : "s or windows go")} without {(alone == 1 ? "its" : "their")} wall: the opening is the wall's, so the file has none for {(alone == 1 ? "it" : "them")}. Select the wall too to take it.");
        if (unknown > 0) notes?.Add($"{unknown} of the objects selected {(unknown == 1 ? "is" : "are")} no longer in the project.");
        return o;
    }

    /// <summary>The elements of a closure an export writes: those with a body, not an opening, a grid or a drafted shape.</summary>
    static List<Entity> Elements(Session s, IReadOnlySet<string> ids) =>
        ids.Select(s.Model.Get).OfType<Entity>().Where(e => ModelSurvey.IsElement(s, e) && !Superseded.Hidden(s.Model, e)).ToList();

    /// <summary>
    /// The selection as a file: its bytes and what was written. <paramref name="name"/> is the file's name (the IFC header's);
    /// <paramref name="ifc"/> the IFC export's other options (the schema, the detail), the selection set over them.
    /// </summary>
    public static (byte[] Bytes, SelectionExportResult Result) Bytes(Session s, IEnumerable<string> ids, string format, string name, IfcExportOptions? ifc = null)
    {
        format = (format ?? "ifc").ToLowerInvariant();
        if (!Formats.Contains(format)) throw new CommandException($"A selection is exported as IFC or DXF, not {format}.");
        var given = ids.ToList();
        if (given.Count == 0) throw new CommandException("Nothing is selected: select the objects to export first.");
        var notes = new List<string>();
        var closure = Closure(s.Model, given, notes);
        var elements = Elements(s, closure);
        if (elements.Count == 0) throw new CommandException("Nothing selected can be exported: select walls, floors, doors or other elements of the model (drafted lines go out with the plan's DXF).");
        var drafted = given.Count(id => s.Model.Get(id) is { Class: IfcClass.Annotation });
        if (drafted > 0) notes.Add($"{drafted} drafted shape{(drafted == 1 ? " is" : "s are")} not in it: a plan's or sheet's DXF takes the drafting.");
        if (format == "ifc")
        {
            var options = (ifc ?? new IfcExportOptions()) with { Selection = closure };
            var (bytes, r) = IfcExport.Bytes(s, name, options);
            return (bytes, new SelectionExportResult("ifc", name, r.Elements, given.Count, [.. notes, .. r.Notes]));
        }
        var dxf = Dxf(s, elements, notes, out var written);
        return (dxf, new SelectionExportResult("dxf", name, written, given.Count, notes));
    }

    /// <summary>
    /// The elements' bodies as DXF (R2000, millimetres, the internal origin, z up): every face a 3DFACE (a triangle repeats its
    /// last corner) on the layer of its element's IFC class, the layer in the colour of the first part on it, a face whose part
    /// has another colour in its own (true colour). The bodies are cut by their openings, as the 3D view shows them.
    /// </summary>
    internal static byte[] Dxf(Session s, IReadOnlyList<Entity> elements, List<string> notes, out int written)
    {
        var w = new DxfWriter();
        written = 0;
        foreach (var e in elements.OrderBy(e => e.Class, StringComparer.Ordinal).ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            ElementGeometry? geo;
            try { geo = s.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { notes.Add($"„{e.Name}” was not exported: {ex.Message}"); continue; }
            var parts = geo?.Parts.Where(p => p.Solid.Faces.Length > 0).ToList() ?? [];
            if (parts.Count == 0) continue;
            var any = false;
            foreach (var part in parts)
            {
                var color = part.Color is { Length: > 0 } c ? c : "#808080";
                var layer = w.Layer(LayerOf(e), color, 0.25, null);
                var mesh = Tessellator.Tessellate(part.Solid);
                var pos = mesh.Positions;
                for (var i = 0; i + 2 < mesh.Indices.Length; i += 3)
                {
                    Vec3 P(int k) => new Vec3(pos[k * 3], pos[k * 3 + 1], pos[k * 3 + 2]) * 1000;
                    w.Face3d(P(mesh.Indices[i]), P(mesh.Indices[i + 1]), P(mesh.Indices[i + 2]), layer, color);
                    any = true;
                }
            }
            if (any) written++;
        }
        return w.Bytes($"Lapin · selected objects · {written} element{(written == 1 ? "" : "s")} · mm, internal origin");
    }

    /// <summary>The DXF layer of an element: its IFC class (IfcWall, IfcDoor; a class of Lapin's own as it is named).</summary>
    public static string LayerOf(Entity e) => e.Class;

    /// <summary>The project's name a file takes: its file's, else the project's own, else "Project".</summary>
    public static string ProjectStem(Session s) =>
        s.Path is { Length: > 0 } p ? Path.GetFileNameWithoutExtension(p)
        : Spatial.Project(s.Model)?.Name is { Length: > 0 } n ? Safe(n) : "Project";

    static string Safe(string name) => new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' or ':' ? '_' : c).ToArray()).Trim() is { Length: > 0 } t ? t : "Project";

    /// <summary>
    /// The name a selection's export suggests (decision 1213): <c>&lt;project&gt;_Export_001</c>, the number one past the highest
    /// of that project's exports already in the folder (IFC and DXF counted together); 001 without a folder.
    /// </summary>
    public static string SuggestName(string stem, string? folder, string format)
    {
        var highest = 0;
        if (folder is { Length: > 0 } && Directory.Exists(folder))
        {
            var pattern = new Regex("^" + Regex.Escape(stem) + @"_Export_(\d+)\.(ifc|dxf)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var f in Directory.EnumerateFiles(folder))
                if (pattern.Match(Path.GetFileName(f)) is { Success: true } mt && int.TryParse(mt.Groups[1].Value, out var n)) highest = Math.Max(highest, n);
        }
        return $"{stem}_Export_{highest + 1:000}.{format.ToLowerInvariant()}";
    }
}
