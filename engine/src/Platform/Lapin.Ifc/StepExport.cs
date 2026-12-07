using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Ifc;

/// <summary>
/// What a STEP export takes: the elements asked for (null: every element with a body), less those left out. By property (decision 1573,
/// docs/plan-woodworking.md §3.4): <see cref="Where"/> keeps only the boards whose fields hold the conditions, <see cref="GroupBy"/>
/// writes one file per combination of those fields' values, <see cref="Boards"/> makes each board a product of its own, and
/// <see cref="Flat"/> lays each board flat (its grain along X, its thickness up) in a row. None given: the export as it always was.
/// </summary>
public sealed record StepExportOptions(IReadOnlyCollection<string>? Ids = null, IReadOnlySet<string>? Exclude = null)
{
    public IReadOnlyList<FieldCondition>? Where { get; init; }
    public bool AnyCondition { get; init; }
    public IReadOnlyList<string>? GroupBy { get; init; }
    public bool Boards { get; init; }
    public bool Flat { get; init; }
    /// <summary>Whether the export goes board by board (a condition, a grouping, boards, flat).</summary>
    public bool ByBoard => Boards || Flat || Where is { Count: > 0 } || GroupBy is { Count: > 0 };
}

/// <summary>What a STEP export wrote: its solids, how many of them exactly (on their surfaces) and how many as their facets.</summary>
public sealed record StepExportResult(string Path, int Solids, int Exact, int Faceted, IReadOnlyList<string> Notes)
{
    public JsonObject ToJson() => new()
    {
        ["path"] = Path, ["solids"] = Solids, ["exact"] = Exact, ["faceted"] = Faceted,
        ["notes"] = new JsonArray(Notes.Select(n => (JsonNode)n).ToArray()),
    };
}

/// <summary>One file of a STEP export by property: its name, bytes, what it holds, and the values of the grouping that made it.</summary>
public sealed record StepPiece(string Name, byte[] Bytes, StepExportResult Result, IReadOnlyList<string> Values);

/// <summary>
/// The model's bodies as a STEP file (ISO 10303-21, AP214 AUTOMOTIVE_DESIGN; docs/plan-studio-parametric.md X1, docs/plan-studio-freeform.md
/// §9): each element a product of its own with an ADVANCED_BREP_SHAPE_REPRESENTATION of its bodies, each body a MANIFOLD_SOLID_BREP of
/// advanced faces — on its exact surfaces where a module knows them (<see cref="IIfcExactBodies"/>: Studio's cylinders, revolutions, smooth
/// lofts, SubD patches), else on the planes of its facets — in its colour (STYLED_ITEM), in millimetres. Written after ISO 10303-42 and -214
/// as published, with no dependency. CAD programs (FreeCAD, Inventor, SolidWorks, Fusion) read it as solids.
/// <para>By property (decision 1573): the boards (<see cref="BoardList"/>) filtered and grouped into files (<see cref="Files"/>), each
/// board a product of its own or each element one with its boards that hold, as in the model or laid flat.</para>
/// </summary>
public static class StepExport
{
    public const string Schema = "AUTOMOTIVE_DESIGN { 1 0 10303 214 1 1 1 1 }";
    /// <summary>The gap between boards laid flat (m).</summary>
    public const double FlatGap = 0.05;

    /// <summary>A product to write: its id, name and class, its element, and its bodies (a part, how many parts its element has, a body laid flat in its place).</summary>
    sealed record Product(string Id, string Name, string Class, Entity Element, List<(GeometryPart Part, int Count, Solid? Flat)> Items);

    public static (byte[] Bytes, StepExportResult Result) Bytes(Session session, string name, StepExportOptions? options = null)
    {
        var o = options ?? new StepExportOptions();
        if (o.ByBoard)
        {
            var files = Files(session, Path.GetFileNameWithoutExtension(name), o);
            if (files.Count == 1) return (files[0].Bytes, files[0].Result with { Path = name });
            if (files.Count == 0) return Write(session, name, []);
            throw new CommandException("A STEP export grouped into several files is delivered as a zip or into a folder.");
        }
        var notes = new List<string>();
        var products = new List<Product>();
        foreach (var e in Elements(session, o))
        {
            ElementGeometry? geo;
            try { geo = session.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { notes.Add($"„{e.Name}” was left out: {ex.Message}"); continue; }
            var parts = geo?.Parts.Where(p => p.Solid.Faces.Length > 0).ToList() ?? [];
            if (parts.Count == 0) continue;
            products.Add(new Product(e.Id, e.Name, e.Class, e, [.. parts.Select(p => (p, parts.Count, (Solid?)null))]));
        }
        return Write(session, name, products, notes);
    }

    static IEnumerable<Entity> Elements(Session session, StepExportOptions o)
    {
        var m = session.Model;
        IEnumerable<Entity> elements = o.Ids != null ? o.Ids.Select(m.Get).OfType<Entity>() : m.Entities;
        return elements.ToList().Where(e => o.Exclude?.Contains(e.Id) != true && IsElement(session, e));
    }

    /// <summary>
    /// The export by property (decision 1573): the boards of the elements chosen whose fields hold <see cref="StepExportOptions.Where"/>
    /// (the board's own first: material, thickness, length and width in millimetres, part type, grain, part, board, assembly; then any
    /// field of its element), grouped by <see cref="StepExportOptions.GroupBy"/> into one file each, named <c>stem_value_value.step</c>
    /// with names safe on every system. Each board a product of its own (boards, or laid flat), else each element one with its boards
    /// that hold. A file per group, in the order of the values; one file when nothing groups.
    /// </summary>
    public static List<StepPiece> Files(Session session, string stem, StepExportOptions o)
    {
        var q = session.Reader;
        var units = DraftingResources.Book(q.Model).Units;
        var boards = BoardList.Of(q, Elements(session, o), any: true);
        var ctx = new ElementFilter.Context(q, null, units);
        var block = new ConditionGroup(o.AnyCondition, o.Where ?? [], []);
        var kept = new List<(BoardRow Board, string[] Values)>();
        foreach (var b in boards)
        {
            var fields = new ElementFields(q, b.Element, units) { Own = b.Fields() };
            if (!block.IsEmpty && !block.Holds(c => ctx.Holds(c, b.Element, fields.Value))) continue;
            kept.Add((b, [.. (o.GroupBy ?? []).Select(g => fields.Value(g) is { Exists: true } v ? v.Shown : "")]));
        }
        var groups = kept.GroupBy(k => string.Join("\u001f", k.Values)).OrderBy(g => g.Key, NaturalOrder.IgnoreCase).ToList();
        if (groups.Count == 0) return [Single(session, stem, [], [], ["No board holds the conditions: the file holds no solid."])];
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<StepPiece>();
        foreach (var g in groups)
        {
            var values = g.First().Values;
            var name = o.GroupBy is { Count: > 0 } ? SafeName(stem, values, taken) : SafeName(stem, [], taken);
            files.Add(Single(session, name, [.. g.Select(x => x.Board)], values, [], o));
        }
        return files;
    }

    static StepPiece Single(Session session, string name, List<BoardRow> boards, IReadOnlyList<string> values, List<string> notes, StepExportOptions? o = null)
    {
        var products = new List<Product>();
        var x = 0.0;
        if (o != null && (o.Boards || o.Flat))
            foreach (var b in boards)
            {
                Solid? flat = null;
                if (o.Flat) { flat = Lapin.Platform.Boards.Flat(b.Part.Solid, b.Size, new Vec3(x, 0, 0)); x += b.Size.Length + FlatGap; }
                var count = session.Geometry(b.Element.Id)?.Parts.Count(p => p.Solid.Faces.Length > 0) ?? 1;
                products.Add(new Product($"{b.Element.Id}:{b.Index}", b.Board == b.Element.Name ? b.Element.Name : $"{b.Element.Name} {b.Board}", b.Element.Class, b.Element, [(b.Part, count, flat)]));
            }
        else
            foreach (var e in boards.GroupBy(b => b.Element.Id))
            {
                var first = e.First().Element;
                var count = session.Geometry(first.Id)?.Parts.Count(p => p.Solid.Faces.Length > 0) ?? 1;
                products.Add(new Product(first.Id, first.Name, first.Class, first, [.. e.Select(b => (b.Part, count, (Solid?)null))]));
            }
        if (o?.Flat == true && boards.Count > 0) notes.Add("Laid flat, the boards are written as their facets.");
        var (bytes, result) = Write(session, name, products, notes);
        return new StepPiece(name, bytes, result, values);
    }

    /// <summary>
    /// A file name from the export's stem and the group's values, safe on every system: no reserved or control characters, no trailing
    /// dots or spaces, no Windows device names, at most 100 characters before <c>.step</c>, a missing value <c>none</c>, two names equal
    /// but for case numbered.
    /// </summary>
    public static string SafeName(string stem, IReadOnlyList<string> values, HashSet<string> taken)
    {
        static string Clean(string s) => PublishSets.FileStem(s.Replace('.', ',').Trim());
        var parts = new List<string> { Clean(stem) };
        parts.AddRange(values.Select(v => v.Trim().Length == 0 ? "none" : Clean(v)));
        var name = string.Join("_", parts);
        if (name.Length > 100) name = name[..100].TrimEnd('.', ' ');
        var head = name.Split('.')[0].ToUpperInvariant();
        if (head is "CON" or "PRN" or "AUX" or "NUL" || head.Length == 4 && (head.StartsWith("COM", StringComparison.Ordinal) || head.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(head[3])) name = "_" + name;
        var file = name + ".step";
        for (var i = 2; !taken.Add(file); i++) file = $"{name} ({i}).step";
        return file;
    }

    static (byte[] Bytes, StepExportResult Result) Write(Session session, string name, List<Product> products, List<string>? notesIn = null)
    {
        var m = session.Model;
        var f = new Step { Application = session.Product.Name };
        var w = new ExactWriter(f, ifc: false, scale: 1000);
        var notes = notesIn ?? [];
        // The contexts: millimetres, radians, the uncertainty of a hundredth of a millimetre.
        var appContext = f.Add("APPLICATION_CONTEXT", S("core data for automotive mechanical design processes"));
        f.Add("APPLICATION_PROTOCOL_DEFINITION", S("international standard"), S("automotive_design"), I(2000), appContext);
        var productContext = f.Add("PRODUCT_CONTEXT", S(""), appContext, S("mechanical"));
        var definitionContext = f.Add("PRODUCT_DEFINITION_CONTEXT", S("part definition"), appContext, S("design"));
        var mm = f.AddComplex(("LENGTH_UNIT", []), ("NAMED_UNIT", [Derived]), ("SI_UNIT", [E("MILLI"), E("METRE")]));
        var rad = f.AddComplex(("NAMED_UNIT", [Derived]), ("PLANE_ANGLE_UNIT", []), ("SI_UNIT", [Null, E("RADIAN")]));
        var sr = f.AddComplex(("NAMED_UNIT", [Derived]), ("SI_UNIT", [Null, E("STERADIAN")]), ("SOLID_ANGLE_UNIT", []));
        var uncertainty = f.Add("UNCERTAINTY_MEASURE_WITH_UNIT", Typed("LENGTH_MEASURE", R(0.01)), mm, S("distance_accuracy_value"), S("confusion accuracy"));
        var context = f.AddComplex(("GEOMETRIC_REPRESENTATION_CONTEXT", [I(3)]), ("GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT", [L(new[] { uncertainty })]),
            ("GLOBAL_UNIT_ASSIGNED_CONTEXT", [L(new[] { mm, rad, sr })]), ("REPRESENTATION_CONTEXT", [S("3D"), S("3D")]));
        var origin = w.Placement(new Frame3(Vec3.Zero, Vec3.UnitZ, new Vec3(1, 0, 0)));
        var written = new List<string>();
        var styled = new List<string>();
        var colours = new Dictionary<string, string>();
        string Style(string hex)
        {
            if (colours.TryGetValue(hex, out var known)) return known;
            var (r, g, b) = HexColor.Unit(hex, (0.75, 0.75, 0.75));
            var rgb = f.Add("COLOUR_RGB", S(""), R(r), R(g), R(b));
            var fill = f.Add("FILL_AREA_STYLE", S(""), L(new[] { f.Add("FILL_AREA_STYLE_COLOUR", S(""), rgb) }));
            var side = f.Add("SURFACE_SIDE_STYLE", S(""), L(new[] { f.Add("SURFACE_STYLE_FILL_AREA", fill) }));
            return colours[hex] = f.Add("PRESENTATION_STYLE_ASSIGNMENT", L(new[] { f.Add("SURFACE_STYLE_USAGE", E("BOTH"), side) }));
        }
        int solids = 0, exact = 0, faceted = 0;
        var exactSources = session.Catalog.All<IIfcExactBodies>();
        foreach (var pr in products)
        {
            var e = pr.Element;
            var items = new List<string>();
            foreach (var (p, count, flat) in pr.Items)
            {
                ExactBody? body = null;
                // One part: the element's exact body; several: each part's, where its module knows them (an abutment's wings). Laid flat: its facets.
                if (flat == null)
                    foreach (var src in exactSources)
                    {
                        try { body = count == 1 ? src.ExactOf(m, session.Catalog, e, p.Solid) : p.Key is { } key ? src.ExactOfPart(m, session.Catalog, e, key, p.Solid) : null; }
                        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { notes.Add($"„{e.Name}” was written as its facets: {ex.Message}"); }
                        if (body != null) break;
                    }
                if (body != null) exact++;
                else { body = ExactBuild.Planar(flat ?? p.Solid); faceted++; }
                var brep = w.Brep(body, count == 1 && pr.Items.Count == 1 ? pr.Name : $"{e.Name} {p.Name}");
                items.Add(brep);
                solids++;
                if (p.Color is { } hex) styled.Add(f.Add("STYLED_ITEM", S("color"), L(new[] { Style(hex) }), brep));
            }
            var product = f.Add("PRODUCT", S(pr.Id), S(pr.Name), S(pr.Class), L(new[] { productContext }));
            written.Add(product);
            var formation = f.Add("PRODUCT_DEFINITION_FORMATION", S(""), S(""), product);
            var definition = f.Add("PRODUCT_DEFINITION", S("design"), S(""), formation, definitionContext);
            var shape = f.Add("PRODUCT_DEFINITION_SHAPE", S(""), S(""), definition);
            var rep = f.Add("ADVANCED_BREP_SHAPE_REPRESENTATION", S(pr.Name), L(items.Prepend(origin)), context);
            f.Add("SHAPE_DEFINITION_REPRESENTATION", shape, rep);
        }
        if (written.Count > 0) f.Add("PRODUCT_RELATED_PRODUCT_CATEGORY", S("part"), Null, L(written));
        if (styled.Count > 0) f.Add("MECHANICAL_DESIGN_GEOMETRIC_PRESENTATION_REPRESENTATION", S(""), L(styled), context);
        if (solids == 0 && !notes.Any(n => n.StartsWith("No board holds", StringComparison.Ordinal))) notes.Add("Nothing with a body was chosen: the file holds no solid.");
        if (exact > 0) notes.Add($"{exact} solid(s) on their exact surfaces, {faceted} as their facets.");
        var bytes = f.ToArray(name, "Lapin STEP export", Schema);
        return (bytes, new StepExportResult(name, solids, exact, faceted, notes));
    }

/// <summary>What the IFC export takes as an element: a body of its own, an element's class (no opening, grid or annotation).</summary>
    static bool IsElement(Session s, Entity e) =>
        (s.Catalog.Geometry(e.Class) != null || StoredBodies.Has(e))
        && e.Class is not (IfcClass.OpeningElement or IfcClass.Grid or IfcClass.Annotation or IfcClass.Space)
        && (s.Catalog.Class(e.Class)?.Kind ?? "element") == "element";
}
