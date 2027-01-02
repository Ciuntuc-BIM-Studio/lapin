using System.Globalization;
using System.Text;
using Lapin.Geometry;
using static Lapin.Ifc.Step;

namespace Lapin.Ifc;

/// <summary>
/// A solid of a STEP file as read: its own name, the product it is the shape of, its triangles (metres, placed), its colour, and
/// its faces: how many, how many drawn as the file has them, and those drawn approximately or left out, by why.
/// </summary>
public sealed record StepSolid(string Name, string? Product, MeshBuilder Mesh, string? Color, int Faces, int Read,
    IReadOnlyDictionary<string, int> Approximated, IReadOnlyDictionary<string, int> Skipped)
{
    /// <summary>The solid's entity number in the file: the same for every placement of one shape (contract 1.5, <see cref="StepProducts"/>).</summary>
    public int Shape { get; init; }
    /// <summary>Where this placement puts the shape: from its own representation's frame into the file's top one, the move in metres.</summary>
    public Xf At { get; init; } = Xf.Identity;
    /// <summary>The shape's triangles in its own representation's frame, metres (shared by its placements: not to be changed).</summary>
    public MeshBuilder? Local { get; init; }
    /// <summary>The assembly occurrences this placement goes through, top first (NEXT_ASSEMBLY_USAGE_OCCURRENCE names: „Side:2”); empty at the top.</summary>
    public IReadOnlyList<string> Occurrences { get; init; } = [];
}

/// <summary>A STEP file's solids, its length unit (metres per unit), its schema, and what was left out of it as a whole.</summary>
public sealed record StepRead(List<StepSolid> Solids, double Unit, string Schema, List<string> Notes);

/// <summary>
/// The solids of a STEP file (AP203, AP214, AP242: MANIFOLD_SOLID_BREP of advanced faces, or of planar faces on poly loops) read as
/// triangles, in metres (docs/plan-studio-parametric.md X2, its start). ISO 10303-42's entities are IFC4's geometry under other names, with
/// a name first: each is read as the IFC entity it is, a rational B-spline's complex instance as IFC's rational subtype, and tessellated by
/// the IFC reader's advanced B-rep (<see cref="IfcModel"/>), so both formats come in the one way.
/// </summary>
public static class StepBreps
{
    /// <summary>Each solid: its name and its triangles (metres), placed as the file's assembly places it.</summary>
    public static List<(string Name, MeshBuilder Mesh)> Read(byte[] bytes) => [.. ReadSolids(bytes).Solids.Select(x => (x.Name, x.Mesh))];

    /// <summary>
    /// The solids of a STEP file, each placed where the file's assemblies put it (a part used twice comes twice), in metres,
    /// with what of it was read: every face counted, those drawn as the file has them, those drawn approximately and those
    /// left out, each with why (<see cref="StepSolid"/>).
    /// </summary>
    public static StepRead ReadSolids(byte[] bytes)
    {
        var step = StepFile.Read(bytes);
        var unit = LengthUnit(step);
        var text = new StringBuilder("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION((''),'2;1');\nFILE_NAME('','',(''),(''),'','','');\nFILE_SCHEMA(('IFC4'));\nENDSEC;\nDATA;\n");
        // The file's unit as IFC's, so the reader lays its curves by the chord rule in metres, at the part's real size: an SI
        // unit by its prefix, any other (an inch, a foot) as a conversion-based unit of its size in metres.
        var prefix = unit switch { 0.001 => ".MILLI.", 0.01 => ".CENTI.", 0.1 => ".DECI.", 1 => "$", 1000 => ".KILO.", _ => null };
        var top = step.Entities.Keys.DefaultIfEmpty(0).Max() + 1;
        var metre = top;
        text.Append('#').Append(top++).Append("=IFCSIUNIT(*,.LENGTHUNIT.,").Append(prefix ?? "$").Append(",.METRE.);\n");
        if (prefix == null)
        {
            text.Append('#').Append(top).Append("=IFCMEASUREWITHUNIT(IFCLENGTHMEASURE(").Append(unit.ToString("R", CultureInfo.InvariantCulture))
                .Append("),#").Append(metre).Append(");\n");
            text.Append('#').Append(top + 1).Append("=IFCCONVERSIONBASEDUNIT(*,.LENGTHUNIT.,'UNIT',#").Append(top).Append(");\n");
            top += 2;
        }
        var solids = new List<(int Id, string Name)>();
        // A void of a solid (BREP_WITH_VOIDS): its closed shell as a solid of its own, turned inside out unless the file says it is already.
        var voids = new Dictionary<int, List<(int Shell, bool Reversed)>>();
        foreach (var id in step.Entities.Keys)
        {
            var e = step.Entities[id];
            if (e.Type == StepFile.Complex)
            {
                if (step.Partials(id) is { } parts && Spline(parts) is { } r) text.Append('#').Append(id).Append('=').Append(r).Append(";\n");
                continue;
            }
            if (e.Type is "MANIFOLD_SOLID_BREP" or "BREP_WITH_VOIDS" or "FACETED_BREP") solids.Add((id, e[0] as string ?? ""));
            if (e.Type == "BREP_WITH_VOIDS" && e[2] is List<object?> vs)
                foreach (var v in vs.OfType<StepRef>())
                    if (step.Get(v) is { Type: "ORIENTED_CLOSED_SHELL" } oc && oc[2] is StepRef shell)
                        (voids.TryGetValue(id, out var l) ? l : voids[id] = []).Add((shell.Id, (oc[3] as StepEnum)?.Value != "T"));
            // An edge's curve given with its curves on the faces (a SURFACE_CURVE, a SEAM_CURVE): the curve in space, under the edge's id.
            if (e.Type is "SURFACE_CURVE" or "SEAM_CURVE" or "INTERSECTION_CURVE" && Converted(step, e[1]) is { } inSpace)
            {
                text.Append('#').Append(id).Append('=').Append(inSpace).Append(";\n");
                continue;
            }
            if (Converted(step, id, e) is { } line) text.Append('#').Append(id).Append('=').Append(line).Append(";\n");
        }
        var voidIds = new Dictionary<int, int>();
        foreach (var shell in voids.Values.SelectMany(l => l).Select(v => v.Shell).Distinct())
        {
            voidIds[shell] = top;
            text.Append('#').Append(top++).Append("=IFCADVANCEDBREP(#").Append(shell.ToString(CultureInfo.InvariantCulture)).Append(");\n");
        }
        text.Append("ENDSEC;\nEND-ISO-10303-21;\n");
        var model = new IfcModel(StepFile.Parse(text.ToString()));
        var notes = new List<string>();
        var placed = Placements(step, model, solids.Select(x => x.Id).ToHashSet(), notes);
        var colours = Colours(step);
        var o = new List<StepSolid>();
        var meshes = new Dictionary<int, MeshBuilder?>();
        foreach (var (id, name) in solids)
        {
            if (!meshes.TryGetValue(id, out var mesh))
            {
                mesh = model.ItemMesh(id);
                if (mesh != null && voids.TryGetValue(id, out var vl))
                    foreach (var (shell, reversed) in vl)
                        if (model.ItemMesh(voidIds[shell]) is { } hole)
                        {
                            if (reversed) hole.T.ReverseInPlace();
                            mesh.Append(hole);
                        }
                // Faced as the file says (each face its surface's way, by its sense); a file that is itself inconsistent (a face wound
                // against its neighbours, a shell inside out) turned by the one repair extensions' parts get too, when it closes.
                if (mesh != null && MeshOrientation.Outward(mesh.V, mesh.T).Triangles is { } outward)
                {
                    mesh.T.Clear();
                    mesh.T.AddRange(outward);
                }
                meshes[id] = mesh;
            }
            var (faces, read, approx, skipped) = Fidelity(step, id);
            MeshBuilder? local = null;
            if (mesh != null)
            {
                local = new MeshBuilder();
                local.Append(mesh);
            }
            foreach (var (at, product, path) in placed.TryGetValue(id, out var pl) ? pl : [(Xf.Identity, (string?)null, (IReadOnlyList<string>)[])])
            {
                var m = new MeshBuilder();
                if (mesh != null) m.Append(mesh);
                if (at != Xf.Identity) m.Transform(at);
                o.Add(new StepSolid(name, product, m, colours.GetValueOrDefault(id), faces, read, approx, skipped)
                {
                    Shape = id, At = at, Local = local, Occurrences = path,
                });
            }
        }
        var surfaces = step.OfType("SHELL_BASED_SURFACE_MODEL").Count();
        if (surfaces > 0) notes.Add($"{surfaces} surface model{(surfaces == 1 ? " was" : "s were")} left out: only solids are read.");
        return new StepRead(o, unit, step.Schema, notes);
    }

    /// <summary>An entity as the IFC entity it is (its name dropped), or null for one that is no geometry Lapin reads.</summary>
    static string? Converted(StepFile step, object? r) => r is StepRef x && step.Entities.TryGetValue(x.Id, out var e)
        ? e.Type == StepFile.Complex ? step.Partials(x.Id) is { } parts ? Spline(parts) : null : Converted(step, x.Id, e)
        : null;

    static string? Converted(StepFile step, int id, StepEntity e)
    {
        var name = e.Type switch
        {
            "MANIFOLD_SOLID_BREP" or "FACETED_BREP" => "IFCADVANCEDBREP",
            "BREP_WITH_VOIDS" => "IFCADVANCEDBREPWITHVOIDS",
            "FACE_SURFACE" => "IFCFACESURFACE",
            _ when Known.Contains(e.Type) => "IFC" + e.Type.Replace("_", "", StringComparison.Ordinal),
            _ => null,
        };
        if (name == null) return null;
        // A void list's oriented shells are not read by the IFC side (the voids are read on their own): only the outer shell.
        var args = e.Type == "BREP_WITH_VOIDS" ? e.Args.Skip(1).Take(1).Append(new List<object?>()) : e.Args.Skip(1);
        return name + "(" + string.Join(',', args.Select(Value)) + ")";
    }

    // ------------------------------------------------------------ assemblies

    /// <summary>
    /// Where each solid stands: once per path from an assembly's top down to the representation holding it, through the file's
    /// representation relationships with a transformation (an ITEM_DEFINED_TRANSFORMATION from one placement to the other, the
    /// component's representation the first) and mapped items, each with the name of the product whose shape it is. Plain
    /// relationships (a part's shape and its B-rep's) join representations into one frame. A solid in no representation stands as it is.
    /// </summary>
    static Dictionary<int, List<(Xf At, string? Product, IReadOnlyList<string> Path)>> Placements(StepFile step, IfcModel model, HashSet<int> solids, List<string> notes)
    {
        // Representations: every entity named …REPRESENTATION with items (name, items, context).
        var items = new Dictionary<int, List<int>>();
        foreach (var id in step.Entities.Keys)
        {
            var e = step.Entities[id];
            if (e.Type != StepFile.Complex && e.Type.EndsWith("REPRESENTATION", StringComparison.Ordinal) && e[1] is List<object?> list && !e.Type.EndsWith("DEFINITION_REPRESENTATION", StringComparison.Ordinal))
                items[id] = [.. list.OfType<StepRef>().Select(r => r.Id)];
        }
        var parent = items.Keys.ToDictionary(k => k, k => k);
        int Find(int k) { while (parent[k] != k) k = parent[k] = parent[parent[k]]; return k; }
        var edges = new List<(int Child, int Parent, Xf T, string? Occurrence)>();
        // The occurrence a placement is of (AP214: a CONTEXT_DEPENDENT_SHAPE_REPRESENTATION joining the relationship to a
        // NEXT_ASSEMBLY_USAGE_OCCURRENCE's shape), by the relationship's number: its name, else its id.
        var occurrence = new Dictionary<int, string>();
        foreach (var cd in step.OfType("CONTEXT_DEPENDENT_SHAPE_REPRESENTATION"))
            if (cd[0] is StepRef rel && step.Get(step.Get(cd[1])?[2]) is { Type: "NEXT_ASSEMBLY_USAGE_OCCURRENCE" } nauo
                && (nauo[1] as string is { Length: > 0 } on ? on : nauo[0] as string) is { Length: > 0 } occ)
                occurrence.TryAdd(rel.Id, occ);
        Xf Axis(object? r) => r is StepRef a && step.Get(a) is { Type: "AXIS2_PLACEMENT_3D" } ? model.Axis2Placement(a.Id) : Xf.Identity;
        foreach (var id in step.Entities.Keys)
        {
            var e = step.Entities[id];
            List<object?>? rr = null;
            object? transform = null;
            if (e.Type == "SHAPE_REPRESENTATION_RELATIONSHIP" || e.Type == "REPRESENTATION_RELATIONSHIP") rr = e.Args;
            else if (e.Type == StepFile.Complex && step.Partials(id) is { } parts && parts.FirstOrDefault(p => p.Type == "REPRESENTATION_RELATIONSHIP").Args is { } a)
            {
                rr = a;
                transform = parts.FirstOrDefault(p => p.Type == "REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION").Args?.ElementAtOrDefault(0);
            }
            if (rr is null || rr.ElementAtOrDefault(2) is not StepRef r1 || rr.ElementAtOrDefault(3) is not StepRef r2 || !items.ContainsKey(r1.Id) || !items.ContainsKey(r2.Id)) continue;
            if (transform is StepRef t && step.Get(t) is { Type: "ITEM_DEFINED_TRANSFORMATION" } idt)
                edges.Add((r1.Id, r2.Id, Axis(idt[3]).Then(Inverse(Axis(idt[2]))), occurrence.GetValueOrDefault(id)));
            else if (transform != null)
            {
                notes.Add("A placement given by a transformation operator was read as none.");
                edges.Add((r1.Id, r2.Id, Xf.Identity, occurrence.GetValueOrDefault(id)));
            }
            else parent[Find(r1.Id)] = Find(r2.Id);
        }
        // Mapped items: a representation placed in another, from the map's origin to the item's target.
        foreach (var (rep, its) in items)
            foreach (var it in its)
                if (step.Entities.TryGetValue(it, out var mi) && mi.Type == "MAPPED_ITEM" && step.Get(mi[1]) is { Type: "REPRESENTATION_MAP" } map && map[1] is StepRef mapped && items.ContainsKey(mapped.Id))
                    edges.Add((mapped.Id, rep, Axis(mi[2]).Then(Inverse(Axis(map[0]))), mi[0] as string is { Length: > 0 } mn ? mn : null));
        var groups = items.Keys.GroupBy(Find).ToDictionary(g => g.Key, g => g.ToList());
        var children = edges.Select(x => (Child: Find(x.Child), Parent: Find(x.Parent), x.T, x.Occurrence)).Where(x => x.Child != x.Parent).ToList();
        var isChild = children.Select(x => x.Child).ToHashSet();
        var under = children.ToLookup(x => x.Parent);
        // The product each group is the shape of (SHAPE_DEFINITION_REPRESENTATION → PRODUCT_DEFINITION_SHAPE → … → PRODUCT's name).
        var products = new Dictionary<int, string>();
        foreach (var sdr in step.OfType("SHAPE_DEFINITION_REPRESENTATION"))
            if (sdr[1] is StepRef rep && items.ContainsKey(rep.Id) && ProductName(step, sdr[0]) is { Length: > 0 } pn) products.TryAdd(Find(rep.Id), pn);
        var placed = new Dictionary<int, List<(Xf, string?, IReadOnlyList<string>)>>();
        var count = 0;
        void Walk(int g, Xf at, int depth, HashSet<int> path, List<string> occurrences)
        {
            if (depth > StepFile.MaxDepth || count > MaxInstances || !path.Add(g)) return;
            foreach (var rep in groups[g])
                foreach (var it in items[rep])
                    if (solids.Contains(it))
                    {
                        var l = placed.TryGetValue(it, out var known) ? known : placed[it] = [];
                        // Listed again by a representation of its own (not joined to the first): the same solid in the same place once.
                        if (l.Any(x => Same(x.Item1, at))) continue;
                        l.Add((at, products.GetValueOrDefault(g), occurrences.ToArray()));
                        count++;
                    }
            foreach (var c in under[g])
            {
                if (c.Occurrence != null) occurrences.Add(c.Occurrence);
                Walk(c.Child, at.Then(c.T), depth + 1, path, occurrences);
                if (c.Occurrence != null) occurrences.RemoveAt(occurrences.Count - 1);
            }
            path.Remove(g);
        }
        foreach (var g in groups.Keys.Where(g => !isChild.Contains(g))) Walk(g, Xf.Identity, 0, [], []);
        if (count > MaxInstances) notes.Add($"Only the first {MaxInstances:N0} placed solids were read.");
        return placed;
    }

    static bool Same(Xf a, Xf b) => (a.O - b.O).Length < 1e-9 && (a.X - b.X).Length < 1e-9 && (a.Y - b.Y).Length < 1e-9 && (a.Z - b.Z).Length < 1e-9;

    /// <summary>How many placed solids a file may give: far past a real assembly, short of what would stall the engine.</summary>
    const int MaxInstances = 20_000;

    /// <summary>A rigid placement undone.</summary>
    static Xf Inverse(Xf a)
    {
        var (x, y, z) = (new Vec3(a.X.X, a.Y.X, a.Z.X), new Vec3(a.X.Y, a.Y.Y, a.Z.Y), new Vec3(a.X.Z, a.Y.Z, a.Z.Z));
        return new Xf(x, y, z, -(x * a.O.X + y * a.O.Y + z * a.O.Z));
    }

    /// <summary>The name of the product a shape definition is of (its PRODUCT's name, else its id), or null.</summary>
    static string? ProductName(StepFile step, object? definition)
    {
        var pds = step.Get(definition);
        var pd = step.Get(pds?[2]);
        if (pd?.Type is not ("PRODUCT_DEFINITION" or "PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS")) return null;
        var product = step.Get(step.Get(pd[2])?[2]);
        if (product?.Type != "PRODUCT") return null;
        return product[1] as string is { Length: > 0 } n ? n : product[0] as string;
    }

    /// <summary>Each styled solid's colour (the first COLOUR_RGB its style holds), as #rrggbb.</summary>
    static Dictionary<int, string> Colours(StepFile step)
    {
        var o = new Dictionary<int, string>();
        foreach (var s in step.OfType("STYLED_ITEM").Concat(step.OfType("OVER_RIDING_STYLED_ITEM")))
            if (s[2] is StepRef item && !o.ContainsKey(item.Id) && Rgb(step, s[1], 0) is { } c) o[item.Id] = c;
        return o;
    }

    static string? Rgb(StepFile step, object? v, int depth)
    {
        if (depth > 12) return null;
        switch (v)
        {
            case List<object?> l: foreach (var x in l) if (Rgb(step, x, depth + 1) is { } c) return c; return null;
            case StepRef r when step.Get(r) is { } e:
                if (e.Type == "COLOUR_RGB")
                {
                    static int B(object? x) => (int)Math.Round(Math.Clamp(IfcModel.Num(x), 0, 1) * 255);
                    return $"#{B(e[1]):x2}{B(e[2]):x2}{B(e[3]):x2}";
                }
                foreach (var a in e.Args) if (Rgb(step, a, depth + 1) is { } c) return c;
                return null;
            default: return null;
        }
    }

    // ------------------------------------------------------------ fidelity

    static readonly HashSet<string> Surfaces = ["PLANE", "CYLINDRICAL_SURFACE", "CONICAL_SURFACE", "SPHERICAL_SURFACE", "TOROIDAL_SURFACE", "B_SPLINE_SURFACE_WITH_KNOTS"];
    static readonly HashSet<string> Curves = ["LINE", "CIRCLE", "ELLIPSE", "B_SPLINE_CURVE_WITH_KNOTS", "POLYLINE"];

    /// <summary>
    /// A solid's faces (its outer shell's and its voids'), each read as the file has it, drawn approximately (an edge on a curve
    /// Lapin does not read drawn straight) or left out (a surface Lapin does not read), with why.
    /// </summary>
    static (int Faces, int Read, Dictionary<string, int> Approximated, Dictionary<string, int> Skipped) Fidelity(StepFile step, int solid)
    {
        var approx = new Dictionary<string, int>(StringComparer.Ordinal);
        var skipped = new Dictionary<string, int>(StringComparer.Ordinal);
        var e = step.Entities[solid];
        var shells = new List<object?> { e[1] };
        if (e.Type == "BREP_WITH_VOIDS" && e[2] is List<object?> vs) shells.AddRange(vs.Select(v => step.Get(v)?[2]));
        int faces = 0, read = 0;
        foreach (var f in shells.Select(step.Get).OfType<StepEntity>().SelectMany(sh => (sh[1] as List<object?> ?? []).Select(step.Get).OfType<StepEntity>()))
        {
            faces++;
            var why = Face(step, f, out var approximate);
            if (why != null) skipped[why] = skipped.GetValueOrDefault(why) + 1;
            else if (approximate != null) approx[approximate] = approx.GetValueOrDefault(approximate) + 1;
            else read++;
        }
        return (faces, read, approx, skipped);
    }

    /// <summary>Why a face is left out (null: it is drawn), and why it is drawn only approximately.</summary>
    static string? Face(StepFile step, StepEntity f, out string? approximate)
    {
        approximate = null;
        var bounds = (f[1] as List<object?> ?? []).Select(step.Get).OfType<StepEntity>().ToList();
        if (f.Type == "FACE")
            return bounds.All(b => step.Get(b[1])?.Type == "POLY_LOOP") ? null : "faces with no surface";
        if (f.Type is not ("ADVANCED_FACE" or "FACE_SURFACE")) return $"faces of the kind {f.Type}";
        var surface = step.Get(f[2]);
        var kind = surface == null ? "none" : surface.Type == StepFile.Complex ? ComplexKind(step, surface.Id) : surface.Type;
        if (!Surfaces.Contains(kind)) return $"faces on {kind}";
        foreach (var b in bounds)
        {
            var loop = step.Get(b[1]);
            if (loop?.Type is "VERTEX_LOOP" or "POLY_LOOP") continue;
            if (loop?.Type != "EDGE_LOOP") return $"faces bounded by {loop?.Type ?? "no loop"}";
            foreach (var oe in (loop[1] as List<object?> ?? []).Select(step.Get).OfType<StepEntity>())
            {
                var curve = step.Get(step.Get(oe[3])?[3]);
                if (curve?.Type is "SURFACE_CURVE" or "SEAM_CURVE" or "INTERSECTION_CURVE") curve = step.Get(curve[1]);
                var ck = curve == null ? "none" : curve.Type == StepFile.Complex ? ComplexKind(step, curve.Id) : curve.Type;
                if (!Curves.Contains(ck)) approximate ??= $"faces with an edge on {ck} drawn straight";
            }
        }
        return null;
    }

    /// <summary>A complex instance as the one kind Lapin reads it as (a B-spline with knots, rational or not), else its partials' names.</summary>
    static string ComplexKind(StepFile step, int id)
    {
        var parts = step.Partials(id);
        if (parts == null) return "complex entity";
        if (Spline(parts) is { } s) return s.StartsWith("IFCRATIONALBSPLINESURFACE", StringComparison.Ordinal) || s.StartsWith("IFCBSPLINESURFACE", StringComparison.Ordinal) ? "B_SPLINE_SURFACE_WITH_KNOTS" : "B_SPLINE_CURVE_WITH_KNOTS";
        return string.Join("+", parts.Select(p => p.Type).Where(t => t is not ("REPRESENTATION_ITEM" or "GEOMETRIC_REPRESENTATION_ITEM" or "BOUNDED_SURFACE" or "BOUNDED_CURVE" or "SURFACE" or "CURVE")));
    }

    /// <summary>The entities read as IFC's of the same name (each a representation item or topology with its name first).</summary>
    static readonly HashSet<string> Known =
    [
        "CARTESIAN_POINT", "DIRECTION", "VECTOR", "AXIS2_PLACEMENT_3D", "LINE", "CIRCLE", "ELLIPSE", "B_SPLINE_CURVE_WITH_KNOTS", "POLYLINE",
        "PLANE", "CYLINDRICAL_SURFACE", "CONICAL_SURFACE", "SPHERICAL_SURFACE", "TOROIDAL_SURFACE", "B_SPLINE_SURFACE_WITH_KNOTS",
        "VERTEX_POINT", "EDGE_CURVE", "ORIENTED_EDGE", "EDGE_LOOP", "POLY_LOOP", "FACE_OUTER_BOUND", "FACE_BOUND", "ADVANCED_FACE", "FACE", "CLOSED_SHELL",
    ];

    /// <summary>A B-spline curve or surface's partial records (rational or not) as IFC's entity, or null for another complex instance.</summary>
    static string? Spline(List<(string Type, List<object?> Args)> parts)
    {
        List<object?>? Of(string t) => parts.FirstOrDefault(p => p.Type == t).Args;
        if (Of("B_SPLINE_SURFACE") is { } s && Of("B_SPLINE_SURFACE_WITH_KNOTS") is { } sk)
            return Of("RATIONAL_B_SPLINE_SURFACE") is { } sw
                ? "IFCRATIONALBSPLINESURFACEWITHKNOTS(" + string.Join(',', s.Concat(sk).Concat(sw).Select(Value)) + ")"
                : "IFCBSPLINESURFACEWITHKNOTS(" + string.Join(',', s.Concat(sk).Select(Value)) + ")";
        if (Of("B_SPLINE_CURVE") is { } c && Of("B_SPLINE_CURVE_WITH_KNOTS") is { } ck)
            return Of("RATIONAL_B_SPLINE_CURVE") is { } cw
                ? "IFCRATIONALBSPLINECURVEWITHKNOTS(" + string.Join(',', c.Concat(ck).Concat(cw).Select(Value)) + ")"
                : "IFCBSPLINECURVEWITHKNOTS(" + string.Join(',', c.Concat(ck).Select(Value)) + ")";
        return null;
    }

    /// <summary>A value as STEP writes it again.</summary>
    static string Value(object? v) => v switch
    {
        null => Null,
        string s => S(s),
        double d => R(d),
        long l => l.ToString(CultureInfo.InvariantCulture),
        StepRef r => "#" + r.Id.ToString(CultureInfo.InvariantCulture),
        StepEnum en => E(en.Value),
        StepTyped t => $"{t.Type}({Value(t.Value)})",
        List<object?> l => L(l.Select(Value)),
        _ => Null,
    };

    /// <summary>
    /// Metres per length unit of the file: the LENGTH_UNIT its geometric context assigns (GLOBAL_UNIT_ASSIGNED_CONTEXT), else the file's
    /// conversion-based one (an inch or a foot, whose SI base the file holds too), else its SI one; an SI unit by its prefix, a
    /// conversion-based one by its measure (25.4 × its millimetre), else by its name; 1 mm when the file says none (as most CAD files are).
    /// </summary>
    public static double LengthUnit(StepFile f)
    {
        var units = new List<(int Id, bool Converted)>();
        foreach (var id in f.Entities.Keys)
        {
            if (f.Entities[id].Type != StepFile.Complex || f.Partials(id) is not { } parts) continue;
            if (parts.FirstOrDefault(p => p.Type == "GLOBAL_UNIT_ASSIGNED_CONTEXT").Args is { } ctx && ctx.ElementAtOrDefault(0) is List<object?> assigned)
                foreach (var r in assigned.OfType<StepRef>())
                    if (f.Partials(r.Id) is { } up && up.Any(p => p.Type == "LENGTH_UNIT") && UnitSize(f, r.Id, 0) is { } assignedSize) return assignedSize;
            if (parts.Any(p => p.Type == "LENGTH_UNIT")) units.Add((id, parts.Any(p => p.Type == "CONVERSION_BASED_UNIT")));
        }
        foreach (var (id, _) in units.OrderByDescending(u => u.Converted))
            if (UnitSize(f, id, 0) is { } size) return size;
        return 0.001;
    }

    /// <summary>A length unit's size in metres (a complex instance of SI_UNIT or CONVERSION_BASED_UNIT), or null when it is neither.</summary>
    static double? UnitSize(StepFile f, int id, int depth)
    {
        if (f.Partials(id) is not { } parts) return null;
        if (parts.FirstOrDefault(p => p.Type == "SI_UNIT").Args is { } si)
            return (si.ElementAtOrDefault(0) as StepEnum)?.Value switch
            {
                "KILO" => 1000, "HECTO" => 100, "DECA" => 10, "DECI" => 0.1, "CENTI" => 0.01, "MILLI" => 0.001, "MICRO" => 1e-6, "NANO" => 1e-9, _ => 1,
            };
        if (parts.FirstOrDefault(p => p.Type == "CONVERSION_BASED_UNIT").Args is not { } cb) return null;
        // Its measure: LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE(25.4), #mm), the value times the unit it is measured in.
        if (depth < 4 && f.Get(cb.ElementAtOrDefault(1)) is { } measure && IfcModel.Num(measure[0]) is var v && v > 0
            && measure[1] is StepRef of && UnitSize(f, of.Id, depth + 1) is { } ofSize)
            return Math.Round(v * ofSize, 12); // 25.4 × 0.001 is 0.0254, not a hair over it
        return (cb.ElementAtOrDefault(0) as string)?.Trim().ToUpperInvariant() switch
        {
            "INCH" or "IN" => 0.0254, "FOOT" or "FT" => 0.3048, "YARD" => 0.9144, "MIL" or "THOU" => 0.0000254, _ => 0.001,
        };
    }
}
