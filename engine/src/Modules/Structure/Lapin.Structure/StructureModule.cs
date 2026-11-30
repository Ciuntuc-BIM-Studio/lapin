using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>Structure: columns, beams, strip and pad foundations.</summary>
public sealed class StructureModule : ILapinModule
{
    public string Id => "structure";
    public string Name => "Structure";

    public void Register(IModuleRegistry r)
    {
        r.Service<IIfcRecognizer>(new ForeignMembers());
        // Drafted linework made beams, columns and footings (docs/plan-user-extensibility.md §7.4).
        LineworkConverters.Register(r);
        // Column, beam and lintel types from a CSV or XLSX, and back (report #135).
        TypeTables.Register(r);
        r.Service<ITypeAssigner>(new TypeAssigner());
        r.Service<Lapin.Platform.Analysis.IAnalyticalElements>(new StructureAnalytical());
        FieldDescriptor priority = new("cutPriority", "Cut priority", "number", Min: 0, Max: 100);
        r.Class(new(IfcClass.Column, "Column", [new("height", "Height (own)", "length", Min: 0.01), new("baseOffset", "Base offset", "length"), new("rotation", "Rotation", "angle"), priority], "#a8a8a8"));
        r.Class(new(IfcClass.ColumnType, "Column type", [new("height", "Height", "length", Min: 0.01)], "#a8a8a8", Kind: "type"));
        r.Class(new(IfcClass.Beam, "Beam", [new("topOffset", "Top offset", "length"), new(PathCurve.Key, "Arc rise", "length"), priority], "#a8a8a8"));
        r.Class(new(IfcClass.BeamType, "Beam type", [], "#a8a8a8", Kind: "type"));
        r.Class(new(IfcClass.Footing, "Footing", [new("offset", "Offset from level", "length"), new("rotation", "Rotation", "angle"), new(PathCurve.Key, "Arc rise (strip)", "length"), priority], "#a8a8a8"));
        r.Class(new(IfcClass.FootingType, "Footing type", [new("bottom", "Bottom level", "length")], "#a8a8a8", Kind: "type"));

        r.Service<IStoreyLevels>(new Levels());
        r.Service<IElementFaces>(new StructureFaces());
        r.Service<IIfcSweptBodies>(new FootingIfcBodies());
        r.Service<IIfcSweptBodies>(new FrameIfcBodies());
        // A column's top and bottom attached to bodies (docs/plan-attach-to.md, stage A2).
        r.Service<IAttachable>(new ColumnAttach());
        r.Service<IProjectUpgrade>(new CatalogueSectionUpgrade());
        r.Geometry(IfcClass.Column, Columns.Geometry);
        r.Geometry(IfcClass.Beam, Beams.Geometry);
        r.Geometry(IfcClass.Footing, (f, m, s) => IsPad(m, f) ? PadFootings.Geometry(f, m, s) : StripFootings.Geometry(f, m, s));
        r.Quantities(IfcClass.Column, Columns.Quantities);
        r.Quantities(IfcClass.Beam, Beams.Quantities);
        r.Quantities(IfcClass.Footing, (f, g, m) => IsPad(m, f) ? PadFootings.Quantities(f, g, m) : StripFootings.Quantities(f, g, m));

        // Cut priorities (the old Lapin's): footing 95, column 90, beam 80.
        r.Cutter(IfcClass.Footing, 95, (f, m) => IsPad(m, f) ? PadFootings.Envelope(f, m) : StripFootings.Envelope(f, m));
        r.Cutter(IfcClass.Column, 90, Columns.Envelope);
        r.Cutter(IfcClass.Beam, 80, Beams.Envelope);
        // Beams and strip foundations join as walls do.
        r.PathElement(IfcClass.Beam, Beams.Frame);
        r.PathElement(IfcClass.Footing, StripFootings.Frame);
        // Columns and beams in the temporary dimensions in plan (decision 733).
        r.Service<IDimLineProvider>(new MemberDimLines());

        // ------------------------------------------------------------ columns
        r.Command("createColumnType", "New column type", (ctx, a) =>
        {
            // `mark` and `params` (issues #146, #147): the new type's mark and parameters, in the same step (every type below takes them).
            var given = NewTypeArgs.Read(a, IfcClass.ColumnType);
            var cs = Section.FromArgs(ctx, a, out var cm);
            var type = Columns.CreateType(ctx, (string?)a["name"], cs, Json.Number(a["height"]), StructureTypes.MaterialOr((string?)a["material"], cm ?? (cs.IsProfile ? "Steel" : "Reinforced concrete")));
            // Its finish layers round the core (decision 719).
            if (ColumnLayers.Parse(ctx, a[ColumnLayers.Key]) is { Count: > 0 } layers)
            {
                var attrs = type.CloneAttrs();
                attrs[ColumnLayers.Key] = ColumnLayers.Write(layers);
                ctx.Replace(type.With(attrs: attrs));
            }
            return NewTypeArgs.Made(ctx, type, given);
        });

        // A column, beam or footing type changed after it was made: its size, its name; its elements follow.
        r.Command("updateType", "Change type", (ctx, a) =>
        {
            StructureTypes.Update(ctx, ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such type."), a);
            return null;
        });

        r.Command("addColumn", "Column", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            // {section: a catalogue name} without a type: the project's column type of that section, else a new one (as Steel's column tool makes).
            var type = a["typeId"] == null && (string?)a["section"] is { Length: > 0 } sectionName ? ColumnTypes.ColumnTypeOf(ctx, sectionName)
                : Place.TypeFor(ctx, a, IfcClass.ColumnType, () => Columns.DefaultType(ctx));
            var attrs = new JsonObject { ["at"] = Place.Json2(Place.P(a, "x", "y")), ["rotation"] = Json.Number(a["rotation"]) ?? 0 };
            // The Column tool's Base offset (report #185), as Properties keeps it; 0 or none stores nothing, as before.
            if (Json.Number(a["baseOffset"]) is { } bo && bo != 0) attrs["baseOffset"] = bo;
            var c = new Entity(ctx.NewId(), IfcClass.Column, type.Name, attrs, "COLUMN");
            ctx.Add(c);
            Spatial.Contain(ctx, storey.Id, c.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, c.Id);
            return new JsonObject { ["id"] = c.Id };
        });

        // A column at every crossing of the grid's axes (only those named in `tags`, when given) on the storey, except where one stands already.
        r.Command("addColumnsAtGrid", "Columns at grid", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var type = Place.TypeFor(ctx, a, IfcClass.ColumnType, () => Columns.DefaultType(ctx));
            var only = (a["tags"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet();
            static Vec2 P(JsonNode? n) => Args.PointOf(n);
            var axes = ctx.Model.OfClass(IfcClass.Grid).SelectMany(g => (g.Attrs["axes"] as JsonArray)?.OfType<JsonObject>() ?? [])
                .Where(x => only == null || only.Contains((string?)x["tag"] ?? "")).Select(x => (A: P(x["a"]), B: P(x["b"]))).ToList();
            var existing = ctx.Model.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure).Where(e => e.Class == IfcClass.Column).Select(e => P(e.Attrs["at"])).ToList();
            var ids = new JsonArray();
            for (var i = 0; i < axes.Count; i++)
                for (var j = i + 1; j < axes.Count; j++)
                {
                    var (a1, a2, b1, b2) = (axes[i].A, axes[i].B, axes[j].A, axes[j].B);
                    var (d1, d2) = (a2 - a1, b2 - b1);
                    var den = Vec2.Cross(d1, d2);
                    if (Math.Abs(den) < 1e-9 * d1.Length * d2.Length) continue;
                    var t = Vec2.Cross(b1 - a1, d2) / den;
                    var u = Vec2.Cross(b1 - a1, d1) / den;
                    if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) continue;
                    var at = a1 + d1 * t;
                    if (existing.Any(p => (p - at).Length < 1e-3)) continue;
                    existing.Add(at);
                    var c = new Entity(ctx.NewId(), IfcClass.Column, type.Name, new JsonObject { ["at"] = Place.Json2(at), ["rotation"] = Math.Atan2(d1.Y, d1.X) * 180 / Math.PI }, "COLUMN");
                    ctx.Add(c);
                    Spatial.Contain(ctx, storey.Id, c.Id);
                    ctx.Relate(IfcClass.RelDefinesByType, type.Id, c.Id);
                    ids.Add((JsonNode)c.Id);
                }
            if (ids.Count == 0) throw new CommandException("No grid crossing without a column on this storey.");
            return new JsonObject { ["ids"] = ids };
        });

        r.Command("updateColumn", "Move column", (ctx, a) =>
        {
            var c = Spatial.Require(ctx.Model, (string?)a["id"], IfcClass.Column);
            var attrs = c.CloneAttrs();
            var at = Place.Point(c);
            attrs["at"] = Place.Json2(new Vec2(Json.Number(a["x"]) ?? at.X, Json.Number(a["y"]) ?? at.Y));
            if (Json.Number(a["rotation"]) is { } rot) attrs["rotation"] = rot;
            ctx.Replace(c.With(attrs: attrs));
            return null;
        });

        // ------------------------------------------------------------ beams
        r.Command("createBeamType", "New beam type", (ctx, a) =>
        {
            var given = NewTypeArgs.Read(a, IfcClass.BeamType);
            var bs = Section.FromArgs(ctx, a, out var bm);
            return NewTypeArgs.Made(ctx, Beams.CreateType(ctx, (string?)a["name"], bs, StructureTypes.MaterialOr((string?)a["material"], bm ?? (bs.IsProfile ? "Steel" : "Reinforced concrete"))), given);
        });

        r.Command("addBeam", "Beam", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var (s, e) = (Place.P(a, "x1", "y1"), Place.P(a, "x2", "y2"));
            if ((e - s).Length < 1e-3) throw new CommandException("A beam needs two different points.");
            var type = Place.TypeFor(ctx, a, IfcClass.BeamType, () => Beams.DefaultType(ctx));
            var b = new Entity(ctx.NewId(), IfcClass.Beam, type.Name, new JsonObject { ["start"] = Place.Json2(s), ["end"] = Place.Json2(e), ["topOffset"] = Json.Number(a["topOffset"]) ?? 0 }, "BEAM");
            if (Args.Rise(a, s, e) is var rise && rise != 0) b.Attrs[PathCurve.Key] = rise;
            ctx.Add(b);
            Spatial.Contain(ctx, storey.Id, b.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, b.Id);
            Joins.Auto(ctx, Paths(ctx), b.Id, Style(a["joinStyle"]));
            return new JsonObject { ["id"] = b.Id };
        });

        // ------------------------------------------------------------ foundations
        r.Command("createStripType", "New strip foundation type", (ctx, a) =>
        {
            var given = NewTypeArgs.Read(a, IfcClass.FootingType);
            var type = Profiles.FromArgs(ctx, a) is { } profile
                ? StripFootings.CreateProfileType(ctx, (string?)a["name"], profile.Shape, profile.Id, Json.Number(a["bottom"]) ?? -1.8, StructureTypes.MaterialOr((string?)a["material"], "Reinforced concrete"))
                : StripFootings.CreateType(ctx, (string?)a["name"], LayerSets.Parse(a["layers"], "A strip foundation"),
                    Json.Number(a["stemHeight"]) ?? 1.4, Json.Number(a["footingWidth"]) ?? 0.6, Json.Number(a["footingHeight"]) ?? 0.4, Json.Number(a["bottom"]) ?? -1.8,
                    StructureTypes.MaterialOr((string?)a["material"], "Reinforced concrete"));
            return NewTypeArgs.Made(ctx, type, given);
        });

        r.Command("addStripFooting", "Strip foundation", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            // "stem": false: the concrete footing alone, without the wall (its stem) the standard type carries; true: a type with its wall; none: the project's first strip type as before.
            var stem = a["stem"] is JsonValue sv && sv.TryGetValue<bool>(out var sb) ? sb : (bool?)null;
            var named = (string?)a["typeId"] != null;
            var type = stem == false && !named ? StripFootings.FootingAloneType(ctx)
                : stem == true && !named ? Place.TypeFor(ctx, a, IfcClass.FootingType, () => StripFootings.DefaultType(ctx), t => StripFootings.IsStrip(t) && StripFootings.ProfileOf(ctx.Model, t) == null)
                : Place.TypeFor(ctx, a, IfcClass.FootingType, () => StripFootings.DefaultType(ctx), StripFootings.IsStrip);
            var (p1, p2) = (Place.P(a, "x1", "y1"), Place.P(a, "x2", "y2"));
            var f = StripFootings.Add(ctx, Paths(ctx), storey, p1, p2, type, Style(a["joinStyle"]), Args.Rise(a, p1, p2));
            return new JsonObject { ["id"] = f.Id };
        });

        r.Command("createPadType", "New pad footing type", (ctx, a) =>
        {
            var given = NewTypeArgs.Read(a, IfcClass.FootingType);
            var steps = a["steps"] is JsonArray arr
                ? arr.OfType<JsonObject>().Select(s => new PadStep(Json.Number(s["length"]) ?? 0, Json.Number(s["width"]) ?? 0, Json.Number(s["height"]) ?? 0)).ToList()
                : PadFootings.DefaultSteps;
            return NewTypeArgs.Made(ctx, PadFootings.CreateType(ctx, (string?)a["name"], steps, Json.Number(a["bottom"]) ?? -1.8, StructureTypes.MaterialOr((string?)a["material"], "Reinforced concrete")), given);
        });

        r.Command("addPadFooting", "Pad footing", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var type = Place.TypeFor(ctx, a, IfcClass.FootingType, () => PadFootings.DefaultType(ctx), PadFootings.IsPad);
            var p = new Entity(ctx.NewId(), IfcClass.Footing, type.Name, new JsonObject { ["at"] = Place.Json2(Place.P(a, "x", "y")), ["rotation"] = Json.Number(a["rotation"]) ?? 0 }, "PAD_FOOTING");
            ctx.Add(p);
            Spatial.Contain(ctx, storey.Id, p.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, p.Id);
            return new JsonObject { ["id"] = p.Id };
        });

        // A pad's level (decision 507): its own top (an absolute elevation), or back to following the column over it.
        r.Command("setPadLevel", "Pad footing level", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select the pad footings.");
            var top = Json.Number(a["top"]);
            var follow = a["follow"] is JsonValue fv && fv.TryGetValue<bool>(out var fb) && fb;
            if (top == null && !follow) throw new CommandException("Give the pad footing's top, or follow: true to put it at the column's base.");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { Class: IfcClass.Footing } x && IsPad(ctx.Model, x) ? x : throw new CommandException("Not a pad footing.");
                var attrs = e.CloneAttrs();
                if (follow) { attrs.Remove(PadFootings.TopKey); attrs[PadFootings.FollowKey] = true; }
                else attrs[PadFootings.TopKey] = top;
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // A pad footing under each column given (or, none given, each column of the storey; a storey without columns: of the
        // storey above), at its point and turned with it, unless one is under it already; in the infrastructure storey.
        r.Command("padsUnderColumns", "Pad footings under columns", (ctx, a) =>
        {
            var m = ctx.Model;
            var given = Args.Ids(a);
            List<Entity> columns;
            if (given.Count > 0) columns = given.Select(m.Get).OfType<Entity>().Where(e => e.Class == IfcClass.Column).ToList();
            else
            {
                var storey = Place.Storey(ctx, a);
                List<Entity> On(Entity s) => m.RelatedOf(s.Id, IfcClass.RelContainedInSpatialStructure).Where(e => e.Class == IfcClass.Column).ToList();
                columns = On(storey);
                if (columns.Count == 0 && Spatial.Storeys(m).SkipWhile(s => s.Id != storey.Id).Skip(1).FirstOrDefault() is { } above) columns = On(above);
            }
            if (columns.Count == 0) throw new CommandException("Select the columns to put pad footings under.");
            var type = Place.TypeFor(ctx, a, IfcClass.FootingType, () => PadFootings.DefaultType(ctx), PadFootings.IsPad);
            var h = PadFootings.Height(type);
            // The columns the project's pads are under already.
            var taken = m.OfClass(IfcClass.Footing).Where(f => IsPad(m, f)).Select(f => PadFootings.ColumnAt(m, Place.Point(f))?.Id).OfType<string>().ToHashSet();
            var ids = new JsonArray();
            foreach (var c in columns)
            {
                // The pad goes under the lowest column at this one's point (a column on another stands on it).
                var under = PadFootings.ColumnAt(m, Place.Point(c)) ?? c;
                if (!taken.Add(under.Id)) continue;
                var storey = PadFootings.InfrastructureStorey(m, PadFootings.ColumnBase(m, under) - h) ?? throw new CommandException("The project has no storey.");
                var p = new Entity(ctx.NewId(), IfcClass.Footing, type.Name, new JsonObject { ["at"] = Place.Json2(Place.Point(under)), ["rotation"] = under.Num("rotation") }, "PAD_FOOTING");
                ctx.Add(p);
                Spatial.Contain(ctx, storey.Id, p.Id);
                ctx.Relate(IfcClass.RelDefinesByType, type.Id, p.Id);
                ids.Add((JsonNode)p.Id);
            }
            if (ids.Count == 0) throw new CommandException("Every column has a pad footing under it already.");
            return new JsonObject { ["ids"] = ids };
        });

        // A pad's level as the properties panel shows it: top and bottom (absolute), the rule, the column it follows.
        r.Query("padLevel", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { Class: IfcClass.Footing } pad || PadFootings.Level(pad, q.Model) is not { } level) return null;
            var o = new JsonObject { ["top"] = level.Top, ["bottom"] = level.Bottom, ["rule"] = level.Rule, ["follows"] = PadFootings.Follows(pad) };
            if (level.Column is { } c)
                o["column"] = new JsonObject { ["id"] = c.Id, ["name"] = c.Name, ["storey"] = Spatial.StoreyOf(q.Model, c.Id)?.Name };
            return o;
        });

        // ------------------------------------------------------------ path elements: ends, types
        r.Command("updatePath", "Change", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Beam or IfcClass.Footing } x && Paths(ctx).FrameOf(x, ctx.Model) != null ? x : throw new CommandException("Not a beam or a strip foundation.");
            var (s, en) = (Joins.Start(e), Joins.End(e));
            var start = new Vec2(Json.Number(a["x1"]) ?? s.X, Json.Number(a["y1"]) ?? s.Y);
            var end = new Vec2(Json.Number(a["x2"]) ?? en.X, Json.Number(a["y2"]) ?? en.Y);
            var keep = a["moveJoinedEnds"] is not JsonValue mj || !mj.TryGetValue<bool>(out var k) || k;
            // The arc of a beam or a strip foundation.
            if (a.ContainsKey(PathCurve.Key) || a["x3"] != null)
            {
                var attrs = e.CloneAttrs();
                if (Args.Rise(a, start, end) is var rise && rise != 0) attrs[PathCurve.Key] = rise; else attrs.Remove(PathCurve.Key);
                ctx.Replace(e.With(attrs: attrs));
                e = ctx.Model.Get(e.Id)!;
            }
            Joins.MoveEnds(ctx, Paths(ctx), e, start, end, keep, a["detachJoinedEnds"] is JsonValue dj && dj.TryGetValue<bool>(out var detach) && detach);
            return null;
        });

        // Flip across the axis: a beam's section is mirrored, a strip foundation's layers swap faces.
        r.Command("flip", "Flip", (ctx, a) =>
        {
            foreach (var id in Args.Ids(a))
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException($"There is no {id}.");
                if (e.Class == IfcClass.Beam)
                {
                    var attrs = e.CloneAttrs();
                    if (e.Bool("flipped")) attrs.Remove("flipped"); else attrs["flipped"] = true;
                    ctx.Replace(e.With(attrs: attrs));
                }
                else if (e.Class == IfcClass.Footing && e.Attrs["start"] != null) LayerSets.Flip(ctx, e.Id);
                else throw new CommandException($"„{e.Name}” does not flip.");
            }
            return null;
        });

        r.Command("restyleJoins", "Join style", (ctx, a) =>
        {
            var swap = a["swap"] is JsonValue v && v.TryGetValue<bool>(out var sw) && sw;
            var style = Args.JoinStyle(a["style"]);
            var ids = Args.Ids(a);
            if (Joins.Restyle(ctx, Paths(ctx), ids, style, swap) == 0) throw new CommandException("The selection has no corner to restyle.");
            return null;
        });

        r.Command("setType", "Change type", (ctx, a) =>
        {
            var type = ctx.Model.Get((string?)a["typeId"] ?? "") ?? throw new CommandException("There is no such type.");
            foreach (var id in a["ids"] is JsonArray ids ? ids.Select(n => (string?)n).OfType<string>() : [(string?)a["id"] ?? ""])
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException($"There is no {id}.");
                var fits = (e.Class, type.Class) switch
                {
                    (IfcClass.Column, IfcClass.ColumnType) or (IfcClass.Beam, IfcClass.BeamType) => true,
                    (IfcClass.Footing, IfcClass.FootingType) => (e.PredefinedType == "PAD_FOOTING") == PadFootings.IsPad(type),
                    _ => false,
                };
                if (!fits) throw new CommandException($"„{type.Name}” is not a type for „{e.Name}”.");
                if (e.Class == IfcClass.Footing && StripFootings.IsStrip(type)) StripFootings.SetType(ctx, e, type);
                else ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
            }
            return null;
        });

        r.Catalog("defaults", new JsonObject
        {
            ["column"] = Section.Rectangle(0.3, 0.3).ToJson(),
            ["beam"] = Section.Rectangle(0.25, 0.4).ToJson(),
        });
        r.Catalog("profiles", new JsonArray(Section.Catalogue.Values.Select(p => (JsonNode)p.ToJson()).ToArray()));
    }

    static bool IsPad(IModelView m, Entity footing) => footing.PredefinedType == "PAD_FOOTING" || Place.TypeOf(m, footing.Id) is { } t && PadFootings.IsPad(t);

    static IPathElements Paths(ICommandContext ctx) => ctx.Services.Get<IPathElements>()!;

    static JoinStyle Style(JsonNode? n) => Args.JoinStyle(n) ?? JoinStyle.Mitre;
}

/// <summary>Heights over the storey: a column's base, a beam's top (under the storey's top).</summary>
sealed class Levels : IStoreyLevels
{
    public IEnumerable<(string Key, bool FromTop)> LevelsOf(Entity e) => e.Class switch
    {
        IfcClass.Column => [("baseOffset", false)],
        IfcClass.Beam => [("topOffset", true)],
        _ => [],
    };
}

/// <summary>Column types by their section (structure.addColumn with a section and no type).</summary>
public static class ColumnTypes
{
    /// <summary>The project's column type of a catalogue section (by its name), else a new one named after it.</summary>
    public static Entity ColumnTypeOf(ICommandContext ctx, string sectionName)
    {
        var section = Section.Parse(JsonValue.Create(sectionName));
        return ctx.Model.OfClass(IfcClass.ColumnType).FirstOrDefault(t => Section.From(t.Attrs["section"]) is { } x && x.Name == section.Name && x.Equals(section))
            ?? Columns.CreateType(ctx, $"Column {section.Name ?? sectionName}", section, null, section.IsProfile ? "Steel" : "Reinforced concrete");
    }
}
