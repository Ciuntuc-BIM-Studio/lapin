using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Domes and panelled shells (docs/plan-studio-domes.md, decision 1138): a configurator's element in Studio. Its type holds the
/// system (tessellation, planarity correction, members, nodes, panels and the fill rule), the element its shell, size, place,
/// entrance and the cells picked. Its body is worked out on every ask from those (<see cref="DomeBuild"/>): members, nodes and
/// panels, each a part keyed by the cells it belongs to, so IFC's parts (an IfcElementAssembly of IfcMember, IfcPlate and
/// IfcDiscreteAccessory) keep their GlobalIds when a setting changes that keeps the cells.
/// </summary>
public static class Domes
{
    public const string Class = "LapinDome";
    public const string TypeClass = "LapinDomeType";
    public const string Color = "#9fb3c8";
    const string GlassColor = "#a9c8d8";
    const string OpaqueColor = "#c8c2b4";
    const string OffPlaneColor = "#e8743b";

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Dome",
        [
            new("rotation", "Rotation (°)", "number", Min: -360, Max: 360),
            new("baseOffset", "Base offset", "length"),
        ], Color));
        r.Class(new(TypeClass, "Dome type", [new("description", "Description", "text")], Color, Kind: "type"));
        r.Geometry(Class, Geometry);
        r.Quantities(Class, Quantities);
        r.Catalog("dome", DomeSpec.DefaultJson());
        r.Service<ITypePreview>(new DomePreview());
        r.Service<IElementPlacement>(new DomePlacement());

        // A dome placed with its base's middle at {at}: {spec (flat: the type's settings and the element's), typeId?, rotation?, baseOffset?, storeyId?, name?}.
        // Without a type, a new one is made of the spec's type settings.
        r.Command("addDome", "Dome", (ctx, a) =>
        {
            var spec = a["spec"] as JsonObject ?? [];
            var at = Args.TryPoint(a["at"]) ?? new Vec2(0, 0);
            var storey = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
            Entity type;
            if ((string?)a["typeId"] is { Length: > 0 } tid) type = Spatial.Require(ctx.Model, tid, TypeClass);
            else
            {
                var n = ctx.Model.OfClass(TypeClass).Count() + 1;
                var name = ((string?)a["typeName"])?.Trim() is { Length: > 0 } tn ? tn : $"Dome type {n}";
                type = new Entity(ctx.NewId(), TypeClass, name, new JsonObject { ["spec"] = Part(spec, true) });
                ctx.Add(type);
            }
            var own = Part(spec, false);
            Check(DomeSpec.Read(type.Attrs["spec"] as JsonObject, own));
            var attrs = new JsonObject { ["at"] = new JsonArray(at.X, at.Y), ["rotation"] = Json.Number(a["rotation"]) ?? 0, ["spec"] = own, ["exportAs"] = "IfcElementAssembly", ["objectType"] = "Dome" };
            if (Json.Number(a["baseOffset"]) is { } bo) attrs["baseOffset"] = bo;
            var count = ctx.Model.OfClass(Class).Count() + 1;
            var e = new Entity(ctx.NewId(), Class, ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : $"Dome {count}", attrs, "USERDEFINED");
            ctx.Add(e);
            Spatial.Contain(ctx, storey, e.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
            EnsureMaterials(ctx, DomeSpec.Read(type.Attrs["spec"] as JsonObject, own));
            return new JsonObject { ["id"] = e.Id, ["typeId"] = type.Id };
        });

        // A dome changed: {id, spec?, at?, rotation?, baseOffset?, typeId?}: its own settings on it, the type's on its type (every dome of the type follows), one step.
        r.Command("updateDome", "Change dome", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var attrs = e.CloneAttrs();
            if ((string?)a["typeId"] is { Length: > 0 } tid)
            {
                var t = Spatial.Require(ctx.Model, tid, TypeClass);
                ctx.Unrelate(IfcClass.RelDefinesByType, e.Id);
                ctx.Relate(IfcClass.RelDefinesByType, t.Id, e.Id);
            }
            var type = ctx.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType) is { Class: TypeClass } ty ? ty : null;
            if (a["spec"] is JsonObject spec)
            {
                var own = attrs["spec"] as JsonObject ?? [];
                foreach (var (k, v) in Part(spec, false)) own[k] = v?.DeepClone();
                foreach (var (k, v) in spec) if (v == null && DomeSpec.IsTypeKey(k) == false) own.Remove(k);
                attrs["spec"] = own;
                if (type != null)
                {
                    var ta = type.CloneAttrs();
                    var ts = ta["spec"] as JsonObject ?? [];
                    foreach (var (k, v) in spec)
                        if (DomeSpec.IsTypeKey(k) == true) { if (v == null) ts.Remove(k); else ts[k] = v.DeepClone(); }
                    ta["spec"] = ts;
                    Check(DomeSpec.Read(ts, own));
                    ctx.Replace(type.With(attrs: ta));
                }
                else Check(DomeSpec.Read(null, own));
            }
            if (Args.TryPoint(a["at"]) is { } at) attrs["at"] = new JsonArray(at.X, at.Y);
            if (Json.Number(a["rotation"]) is { } rot) attrs["rotation"] = rot;
            if (a.ContainsKey("baseOffset")) { if (Json.Number(a["baseOffset"]) is { } bo) attrs["baseOffset"] = bo; else attrs.Remove("baseOffset"); }
            ctx.Replace(e.With(attrs: attrs));
            EnsureMaterials(ctx, SpecOf(ctx.Model, ctx.Model.Get(e.Id)!));
            return null;
        });

        // Cells given a fill of their own (glass, opaque, open, vent), cycled to the next (cycle), or given back to the rule (rule):
        // {id, cells?: [cell ids], point?: [x, y] or [x, y, z] (the cell there), kind}. The picks are kept by the cells' ids.
        r.Command("setDomeCells", "Dome cells", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            var b = BuildOf(ctx.Model, e);
            if (b.Shell == null) throw new CommandException(b.Problems.FirstOrDefault() ?? "The dome cannot be built.");
            var ids = (a["cells"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
            if (a["point"] is JsonArray pa && pa.Count >= 2 && CellAt(ctx.Model, e, b, pa) is { } picked) ids.Add(picked);
            if (ids.Count == 0) throw new CommandException("Pick a cell of the dome.");
            var kind = (string?)a["kind"] ?? "cycle";
            if (kind is not ("cycle" or "rule") && !DomeSpec.PanelKinds.Contains(kind)) throw new CommandException($"„{kind}” is not a fill ({string.Join(", ", DomeSpec.PanelKinds)}, cycle or rule).");
            var attrs = e.CloneAttrs();
            var own = attrs["spec"] as JsonObject ?? [];
            var cells = own["cells"] as JsonObject ?? [];
            var set = new JsonObject();
            foreach (var id in ids.Distinct())
            {
                var current = b.Cells.FirstOrDefault(c => c.Id == id) ?? throw new CommandException($"The dome has no cell {id}.");
                var next = kind == "cycle" ? DomeSpec.PanelKinds[(Array.IndexOf(DomeSpec.PanelKinds, current.Kind) + 1) % DomeSpec.PanelKinds.Length] : kind;
                if (next == "rule") cells.Remove(id); else cells[id] = next;
                set[id] = next;
            }
            if (cells.Count > 0) own["cells"] = cells; else own.Remove("cells");
            attrs["spec"] = own;
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["cells"] = set };
        });

        // The dome's settings as one flat spec (the type's under its own), its type and the type's other domes: what the configurator edits.
        r.Query("domeSpec", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { Class: Class } e) return null;
            var type = q.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType);
            var flat = new JsonObject();
            foreach (var (k, v) in type?.Attrs["spec"] as JsonObject ?? []) flat[k] = v?.DeepClone();
            foreach (var (k, v) in e.Attrs["spec"] as JsonObject ?? []) flat[k] = v?.DeepClone();
            return new JsonObject
            {
                ["spec"] = flat, ["typeId"] = type?.Id, ["typeName"] = type?.Name, ["rotation"] = e.Num("rotation"), ["baseOffset"] = e.Num("baseOffset"),
                ["sharing"] = type == null ? 0 : q.Model.Relations.Where(x => x.Class == IfcClass.RelDefinesByType && x.Relating == type.Id).Sum(x => x.Related.Count) - 1,
            };
        });

        // The configurator's numbers (docs/plan-studio-domes.md §8): {id} a dome's, or {spec, typeId?} the settings being edited.
        r.Query("domeReport", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is { Class: Class } e) return BuildOf(q.Model, e).Report();
            var type = (string?)a["typeId"] is { Length: > 0 } tid ? q.Model.Get(tid) : null;
            var spec = DomeSpec.Read(type?.Attrs["spec"] as JsonObject, a["spec"] as JsonObject);
            return DomeBuild.Of(spec, Location.Base(q.Model).NorthAngle ?? 0, Json.Number(a["rotation"]) ?? 0).Report();
        });
    }

    /// <summary>The keys of <paramref name="spec"/> that are the type's (true) or the element's (false).</summary>
    static JsonObject Part(JsonObject spec, bool typeKeys)
    {
        var o = new JsonObject();
        foreach (var (k, v) in spec)
            if (v != null && DomeSpec.IsTypeKey(k) == typeKeys) o[k] = v.DeepClone();
        return o;
    }

    static void Check(DomeSpec spec)
    {
        if (DomeShell.Of(spec.Shell, spec.Span, spec.SpanY > 0 ? spec.SpanY : spec.Span, spec.Rise).Problem is { } p) throw new CommandException(p);
    }

    /// <summary>The panels' and members' materials, made when the project has none (the glass clear, as joinery's glass is).</summary>
    static void EnsureMaterials(ICommandContext ctx, DomeSpec s)
    {
        void Make(string name, string color, JsonObject? look = null)
        {
            if (Materials.Find(ctx.Model, name) != null) return;
            var attrs = new JsonObject { ["color"] = color };
            foreach (var (k, v) in look ?? []) attrs[k] = v?.DeepClone();
            ctx.Add(new Entity(ctx.NewId(), IfcClass.Material, name, attrs));
        }
        Make(s.GlassMaterial, GlassColor, new JsonObject { ["roughness"] = 0.05, ["transparency"] = 0.6, ["transmission"] = 0.9, ["ior"] = 1.52 });
        Make(s.OpaqueMaterial, OpaqueColor);
        Make(s.MemberMaterial, Materials.DefaultColor(s.MemberMaterial));
    }

    public static DomeSpec SpecOf(IModelView m, Entity e) =>
        DomeSpec.Read(m.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Attrs["spec"] as JsonObject, e.Attrs["spec"] as JsonObject);

    public static DomeBuild BuildOf(IModelView m, Entity e) => DomeBuild.Of(SpecOf(m, e), Location.Base(m).NorthAngle ?? 0, e.Num("rotation"));

    /// <summary>The dome's frame in the model: its base's middle in plan, its base's height, its turn.</summary>
    static Func<Vec3, Vec3> Frame(IModelView m, Entity e)
    {
        var at = Args.TryPoint(e.Attrs["at"]) ?? new Vec2(0, 0);
        var z0 = Spatial.Base(m, e);
        var t = e.Num("rotation") * Math.PI / 180;
        var (c, s) = (Math.Cos(t), Math.Sin(t));
        return p => new Vec3(at.X + p.X * c - p.Y * s, at.Y + p.X * s + p.Y * c, z0 + p.Z);
    }

    /// <summary>The cell at a point: in 3D the nearest cell's middle; in plan the highest cell over the point, else the nearest in plan.</summary>
    static string? CellAt(IModelView m, Entity e, DomeBuild b, JsonArray p)
    {
        var w = Frame(m, e);
        var cells = b.Cells.Select(c => (c.Id, Pts: c.Corners.Select(w).ToList())).ToList();
        if (cells.Count == 0) return null;
        var x = Json.Number(p[0]) ?? 0;
        var y = Json.Number(p[1]) ?? 0;
        if (p.Count >= 3 && Json.Number(p[2]) is { } z)
        {
            var at = new Vec3(x, y, z);
            return cells.MinBy(c => (DomeTessellation.Centroid(c.Pts) - at).Length).Id;
        }
        var q = new Vec2(x, y);
        var over = cells.Where(c => Inside(c.Pts.Select(v => v.Xy).ToList(), q)).ToList();
        return over.Count > 0 ? over.MaxBy(c => DomeTessellation.Centroid(c.Pts).Z).Id : cells.MinBy(c => (DomeTessellation.Centroid(c.Pts).Xy - q).Length).Id;
    }

    /// <summary>
    /// The hinge of a vent and its turn by <paramref name="degrees"/> about its highest side (the side whose middle is highest; Sense: +1 turning right-handed about A → B), its
    /// foot going out of the dome (along the shell's outward normal at the cell); null when the panel has no side to hang from.
    /// </summary>
    static (Vec3 A, Vec3 B, Vec3 Axis, double Angle, int Sense)? Hinged(IReadOnlyList<Vec3> outer, DomeBuiltCell c, DomeBuild b, Func<Vec3, Vec3> dir, double degrees)
    {
        if (outer.Count < 3) return null;
        var k = Enumerable.Range(0, outer.Count).MaxBy(i => outer[i].Z + outer[(i + 1) % outer.Count].Z);
        var (a, z) = (outer[k], outer[(k + 1) % outer.Count]);
        if ((z - a).Length < 1e-6) return null;
        var axis = (z - a).Normalized();
        var middle = DomeTessellation.Centroid(c.Corners);
        var outward = dir(b.Shell!.Normal(b.Shell.Project(middle)));
        var centre = outer.Aggregate(default(Vec3), (q, p) => q + p) * (1.0 / outer.Count);
        // The way round that swings the panel's middle outwards (tried at 30° when the vent is shut, for its sign).
        var trial = Math.PI / 6;
        var sign = Vec3.Dot(Features.Turn(centre, a, axis, trial) - centre, outward) < 0 ? -1 : 1;
        return (a, z, axis, sign * degrees * Math.PI / 180, sign);
    }

    static bool Inside(IReadOnlyList<Vec2> poly, Vec2 p)
    {
        var inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if ((poly[i].Y > p.Y) != (poly[j].Y > p.Y) && p.X < (poly[j].X - poly[i].X) * (p.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) inside = !inside;
        return inside;
    }

    // ------------------------------------------------------------ geometry

    public static ElementGeometry? Geometry(Entity e, IModelView m, IServices? services)
    {
        var b = BuildOf(m, e);
        if (b.Shell == null) return new ElementGeometry([], Diagnostics: b.Problems);
        var s = b.Spec;
        var w = Frame(m, e);
        var turn = e.Num("rotation") * Math.PI / 180;
        Vec3 Dir(Vec3 v) => new(v.X * Math.Cos(turn) - v.Y * Math.Sin(turn), v.X * Math.Sin(turn) + v.Y * Math.Cos(turn), v.Z);
        string? Mat(string name) => Materials.Find(m, name)?.Id;
        var glass = Mat(s.GlassMaterial);
        var opaque = Mat(s.OpaqueMaterial);
        var steel = Mat(s.MemberMaterial);
        var parts = new List<GeometryPart>();
        var tol = s.Tolerance / 1000;
        var gap = b.MemberHalfWidth + 0.005;

        // Panels: each cell with one, flattened onto its own plane, kept clear of the members, its middle plane on the members' centreline (less the inset).
        foreach (var c in b.Cells)
        {
            if (c.Kind is not ("glass" or "opaque" or "vent")) continue;
            var pts = c.Corners.Select(w).ToList();
            var (centre, n) = DomePlanarity.Plane(pts);
            var (u, v) = VecMath.PlaneBasis(n);
            var flat = pts.Select(p => VecMath.Project(p - centre, u, v)).ToList();
            var ccw = Polygon2.SignedArea(flat) < 0;
            if (ccw) flat.Reverse();
            var inset = Inset(flat, gap);
            if (inset == null) continue;
            var t = s.PanelThickness;
            var outer = inset.Select(q => centre + u * q.X + v * q.Y - n * (s.PanelInset - t / 2)).ToList();
            if (Prism.Extrude(outer, null, -n * t, "dome") is not { } solid) continue;
            // An open vent: turned out about its highest side (a top-hung sash), its foot swung away from the dome.
            // Its hinge (the top side) and signed opening are said in its properties, so a presenter can swing it (Lapin Render).
            var hinge = c.Kind == "vent" ? Hinged(outer, c, b, Dir, s.VentOpen) : null;
            if (hinge is { } hg && s.VentOpen > 0) solid = SolidBuilder.Transform(solid, p => Features.Turn(p, hg.A, hg.Axis, hg.Angle));
            var mat = c.Kind == "opaque" ? opaque : glass;
            var off = s.MarkOffPlane && c.After > tol;
            var name = c.Kind switch { "opaque" => "Opaque panel", "vent" => "Vent", _ => "Glass panel" };
            parts.Add(new GeometryPart(name, off ? OffPlaneColor : mat != null ? Materials.ColorOf(m, mat) : c.Kind == "opaque" ? OpaqueColor : GlassColor, solid, mat, $"dome-panel:{c.Id}")
            {
                PropertySet = "Lapin_DomePanel",
                Properties = [("Cell", c.Id), ("Fill", c.Kind), ("Operable", c.Kind == "vent" ? "true" : "false"),
                    ("Area", (c.Area).ToString("0.###", CultureInfo.InvariantCulture)), ("PlanarityDeviation", (c.After * 1000).ToString("0.###", CultureInfo.InvariantCulture)),
                    .. hinge is { } h ? new[] { ("Hinge", string.Join(",", new[] { h.A.X, h.A.Y, h.A.Z, h.B.X, h.B.Y, h.B.Z }.Select(v => v.ToString("0.######", CultureInfo.InvariantCulture)))),
                        ("Opening", s.VentOpen.ToString("0.###", CultureInfo.InvariantCulture)), ("OpeningSense", h.Sense > 0 ? "1" : "-1") } : []],
            });
        }

        // Members: straight from node to node, their section square to the shell.
        var section = b.Section();
        foreach (var mb in b.Members)
        {
            var (pa, pb) = (b.Mesh.Nodes[mb.A], b.Mesh.Nodes[mb.B]);
            var (a, z) = (w(pa), w(pb));
            var d = z - a;
            if (d.Length < 1e-4) continue;
            var dn = d.Normalized();
            var up = Dir(b.Shell.Normal(b.Shell.Project((pa + pb) * 0.5)));
            up = (up - dn * Vec3.Dot(up, dn)).Normalized();
            var side = Vec3.Cross(dn, up);
            List<Vec3> Ring(List<Vec2> r) => r.Select(q => a + side * q.X + up * q.Y).ToList();
            var solid = Prism.Extrude(Ring(section[0]), section.Skip(1).Select(h => (IReadOnlyList<Vec3>)Ring(h)).ToList(), d, "dome");
            if (solid == null) continue;
            parts.Add(new GeometryPart(mb.OnBase ? "Base ring" : "Member", steel != null ? Materials.ColorOf(m, steel) : "#8c939b", solid, steel, $"dome-member:{mb.Key}")
            {
                PropertySet = "Lapin_DomeMember",
                Properties = [("Section", b.SectionName), ("Length", mb.Length.ToString("0.###", CultureInfo.InvariantCulture)), ("Role", mb.OnBase ? "Base ring" : "Member")],
            });
        }

        // Nodes: a sphere or a plate square to the shell at each node.
        if (s.Node != "none")
        {
            var r0 = s.NodeSize / 2;
            foreach (var i in b.Nodes)
            {
                var p = w(b.Mesh.Nodes[i]);
                Solid? solid;
                if (s.Node == "sphere") solid = Solids.Primitive("sphere", p - new Vec3(0, 0, r0), 0, 0, 0, 0, r0, 0).Solid;
                else
                {
                    var n = Dir(b.Shell.Normal(b.Shell.Project(b.Mesh.Nodes[i])));
                    var (u, v) = VecMath.PlaneBasis(n);
                    var ring = Chords.Ring(new Vec2(0, 0), r0).Select(q => p + u * q.X + v * q.Y - n * 0.006).ToList();
                    solid = Prism.Extrude(ring, null, n * 0.012, "dome");
                }
                if (solid == null) continue;
                parts.Add(new GeometryPart("Node", steel != null ? Materials.ColorOf(m, steel) : "#8c939b", solid, steel, $"dome-node:{b.Mesh.NodeIds[i]}"));
            }
        }

        // In plan: its base outline and, overhead, its net.
        var plan = new List<PlanItem>();
        var baseNodes = Enumerable.Range(0, b.Mesh.Nodes.Count).Where(b.Mesh.OnBase).Select(i => w(b.Mesh.Nodes[i]).Xy).ToList();
        var middle = w(Vec3.Zero).Xy;
        if (baseNodes.Count >= 3) plan.Add(new PlanItem("outline", true, baseNodes.OrderBy(p => Math.Atan2(p.Y - middle.Y, p.X - middle.X)).ToList()));
        foreach (var mb in b.Members.Where(x => !x.OnBase)) plan.Add(new PlanItem("overhead", false, [w(b.Mesh.Nodes[mb.A]).Xy, w(b.Mesh.Nodes[mb.B]).Xy]));
        var snaps = new List<Vec2> { middle };
        snaps.AddRange(baseNodes);
        var problems = b.Problems.Count > 0 ? b.Problems.ToList() : null;
        return new ElementGeometry(parts, plan, snaps, problems);
    }

    /// <summary>A panel's outline kept <paramref name="gap"/> in from its cell's sides; null when nothing worth a panel is left.</summary>
    static IReadOnlyList<Vec2>? Inset(List<Vec2> ccw, double gap)
    {
        var area = Polygon2.SignedArea(ccw);
        if (area < 1e-4) return null;
        var o = Polygon2.Offset(ccw, [-gap]);
        var inner = Polygon2.SignedArea(o);
        // A short side's mitre can cross the far side: then shrunk towards the middle instead.
        var bad = inner <= 0 || inner >= area || o.Any(p => !InsideCcw(ccw, p));
        if (bad)
        {
            var c = ccw.Aggregate(new Vec2(0, 0), (s, p) => s + p) * (1.0 / ccw.Count);
            var reach = ccw.Min(p => (p - c).Length);
            if (reach <= gap * 1.5) return null;
            var k = (reach - gap) / reach;
            return ccw.Select(p => c + (p - c) * k).ToList();
        }
        return inner < 1e-4 ? null : o;
    }

    static bool InsideCcw(IReadOnlyList<Vec2> poly, Vec2 p) => Inside(poly, p);

    // ------------------------------------------------------------ quantities

    /// <summary>The dome's derived quantities (indicative): cells by fill, panel areas by kind, members, nodes, distinct panels, footprint, surface, volume.</summary>
    static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var b = BuildOf(m, e);
        if (b.Shell == null) yield break;
        yield return new QuantitySet("Lapin_DomeQuantities",
        [
            new("CellCount", b.Cells.Count, "COUNT", "Cells"),
            new("GlassPanels", b.Count("glass"), "COUNT", "Glass panels"),
            new("OpaquePanels", b.Count("opaque"), "COUNT", "Opaque panels"),
            new("Vents", b.Count("vent"), "COUNT", "Vents"),
            new("OpenCells", b.Count("open"), "COUNT", "Open cells"),
            new("GlassArea", b.Area("glass") + b.Area("vent"), "AREA", "Glass area"),
            new("OpaqueArea", b.Area("opaque"), "AREA", "Opaque area"),
            new("MemberCount", b.Members.Count, "COUNT", "Members"),
            new("MemberLength", b.MemberLength, "LENGTH", "Members' length"),
            new("NodeCount", b.Nodes.Count, "COUNT", "Nodes"),
            new("DistinctPanels", b.DistinctPanels(), "COUNT", "Distinct panels"),
            new("Footprint", b.Footprint, "AREA", "Footprint"),
            new("SurfaceArea", b.SurfaceArea, "AREA", "Surface area"),
            new("Volume", b.Volume, "VOLUME", "Enclosed volume"),
        ]);
    }
}

/// <summary>A dome moved, turned or mirrored: its base's middle carried, its turn turned.</summary>
sealed class DomePlacement : IElementPlacement
{
    public bool Handles(Entity e) => e.Class == Domes.Class;

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        var attrs = e.CloneAttrs();
        var at = t.Point(Args.TryPoint(e.Attrs["at"]) ?? new Vec2(0, 0));
        attrs["at"] = new JsonArray(at.X, at.Y);
        var turn = t.Angle(e.Num("rotation") * Math.PI / 180) * 180 / Math.PI;
        attrs["rotation"] = Math.Round(((turn % 360) + 360) % 360, 9);
        ctx.Replace(e.With(attrs: attrs));
    }
}

/// <summary>The configurator's preview (decision 529): the dome as the settings build it, stood on a scratch project's storey, cut across its middle.</summary>
sealed class DomePreview : ITypePreview
{
    public bool Handles(string typeClass) => typeClass == Domes.Class;

    public TypePreviewSample Build(TypePreviewScratch s, JsonObject type, JsonObject sample)
    {
        var spec = (JsonObject)type.DeepClone();
        var r = s.Run("studio.addDome", new JsonObject { ["spec"] = spec, ["at"] = new JsonArray(0.0, 0.0), ["storeyId"] = s.Storey });
        var id = (string?)r?["id"] ?? throw new CommandException("The dome could not be built with these settings.");
        var d = DomeSpec.Read(null, spec);
        var half = Math.Max(d.Span, d.SpanY) / 2 + 1;
        return new TypePreviewSample([id], new Vec2(-half, 0), new Vec2(half, 0), half);
    }
}
