using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>Structure: columns (with capitals and drop panels), beams, strip and pad foundations, piles and pile caps.</summary>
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
        r.Class(new(IfcClass.Column, "Column", [
            // Its own height: what it stands to unconnected (decision 4980), so shown only then.
            new("height", "Height (own)", "length", Min: 0.01, ShowIf: FieldDescriptor.When(ColumnTop.Key, "")), new("baseOffset", "Base offset", "length"),
            // Its top level, as a wall's (in-app report #391, decision 4980): the storey above, a storey of the project, or unconnected (its height);
            // its top offset from that level (blank on an unconnected column: it keeps its height, as decision 4931 had it).
            new(ColumnTop.Key, "Top", "storeyTop"), new(Columns.TopOffsetKey, "Top offset", "length"), new("rotation", "Rotation", "angle"),
            // A leaning column (decision 3779, S3): degrees from vertical towards a plan direction; its ends level (blank) or square to its axis.
            new(ColumnLean.Key, "Lean", "angle", Min: 0, Max: ColumnLean.Max), new(ColumnLean.TowardKey, "Lean towards", "angle"),
            new(ColumnLean.BaseCutKey, "Base cut", "choice", Choices: ColumnLean.Cuts), new(ColumnLean.TopCutKey, "Top cut", "choice", Choices: ColumnLean.Cuts), priority], "#a8a8a8"));
        r.Class(new(IfcClass.ColumnType, "Column type", [new("height", "Height", "length", Min: 0.01)], "#a8a8a8", Kind: "type"));
        // A sloped beam (decision 3778): its end's own top offset (blank: level) and the line of the section the heights give.
        r.Class(new(IfcClass.Beam, "Beam", [new("topOffset", "Top offset", "length"), new(Beams.TopEndKey, "Top offset (end)", "length"), new(Beams.InsertionKey, "Reference line", "choice", Choices: Beams.Insertions),
            // Its free ends' cuts on a slope (decision 3780, S2): plumb (blank), square to its axis, or level.
            new(Beams.StartCutKey, "Start cut", "choice", Choices: Beams.EndCuts), new(Beams.EndCutKey, "End cut", "choice", Choices: Beams.EndCuts),
            new(PathCurve.Key, "Arc rise", "length"), priority], "#a8a8a8"));
        r.Class(new(IfcClass.BeamType, "Beam type", [], "#a8a8a8", Kind: "type"));
        r.Class(new(IfcClass.Footing, "Footing", [new("offset", "Offset from level", "length"), new("rotation", "Rotation", "angle"), new(PathCurve.Key, "Arc rise (strip)", "length"), priority], "#a8a8a8"));
        r.Class(new(IfcClass.FootingType, "Footing type", [new("bottom", "Bottom level", "length")], "#a8a8a8", Kind: "type"));
        // Piles (decision 1018): their top under the footing they carry, else their storey's elevation plus their offset.
        r.Class(new(IfcClass.Pile, "Pile", [new("topOffset", "Top offset (no footing)", "length"), new("length", "Length (own)", "length", Min: 0.1), new(Piles.EmbedKey, "Into the footing", "length", Min: 0), new("rotation", "Rotation", "angle")], "#a8a8a8"));
        r.Class(new(IfcClass.PileType, "Pile type", [new("length", "Length", "length", Min: 0.1)], "#a8a8a8", Kind: "type"));

        r.Service<IStoreyLevels>(new Levels());
        r.Service<IElementFaces>(new StructureFaces());
        r.Service<IElementParts>(new StructureParts());
        r.Service<IIfcSweptBodies>(new FootingIfcBodies());
        r.Service<IIfcSweptBodies>(new FrameIfcBodies());
        // A sloped beam's axis as a Curve3D (decision 3782).
        r.Service<IIfcAxes>(new BeamIfcAxes());
        r.Service<IIfcSweptBodies>(new PileIfcBodies());
        // A round column's or pile's chords and a file's facets: two facetings of one arc for the fidelity gate (decision 955).
        r.Service<IPlanArcs>(new StructurePlanArcs());
        // The configurators' previews (decision 529): a pile type, a column type with its capital and drop panel.
        r.Service<ITypePreview>(new PileTypePreview());
        // A footing moved, turned or mirrored takes the piles it carries with it, in the same undo step (decision 1026).
        r.Service<ICommandFollowUp>(new PilesFollowFootings());
        // Through element.transform exactly, a mirror and a copy too (decision 1034).
        r.Service<ITransformFollowers>(new PilesWithFootings());
        r.Service<ITypePreview>(new ColumnTypePreview());
        // A column's top and bottom attached to bodies (docs/plan-attach-to.md, stage A2).
        r.Service<IAttachable>(new ColumnAttach());
        r.Service<IProjectUpgrade>(new CatalogueSectionUpgrade());
        // A column's top level (decision 4980): let go with a storey deleted, kept when typed by hand, remapped by Copy to storeys; older columns read as theirs.
        var columnTops = new ColumnTopFollowers();
        r.Service<IDeletion>(columnTops);
        r.Service<IElementUpdate>(columnTops);
        r.Service<IStoreyCopy>(columnTops);
        r.Service<IProjectUpgrade>(new ColumnTopUpgrade());
        // A level moved that would leave a column no height is refused (forum topic 404, decision 4983).
        r.Service<ILevelHeights>(new ColumnLevelHeights());
        r.Geometry(IfcClass.Column, Columns.Geometry);
        r.Geometry(IfcClass.Beam, Beams.Geometry);
        r.Geometry(IfcClass.Pile, Piles.Geometry);
        r.Geometry(IfcClass.Footing, (f, m, s) => IsPad(m, f) ? PadFootings.Geometry(f, m, s) : StripFootings.Geometry(f, m, s));
        r.Quantities(IfcClass.Column, Columns.Quantities);
        r.Quantities(IfcClass.Beam, Beams.Quantities);
        r.Quantities(IfcClass.Pile, Piles.Quantities);
        r.Quantities(IfcClass.Footing, (f, g, m) => IsPad(m, f) ? PadFootings.Quantities(f, g, m) : StripFootings.Quantities(f, g, m));

        // Cut priorities (the old Lapin's): footing 95, column 90, beam 80; a pile 96, so its head stays whole in the footing it carries.
        r.Cutter(IfcClass.Pile, 96, Piles.Envelope);
        r.Cutter(IfcClass.Footing, 95, (f, m) => IsPad(m, f) ? PadFootings.Envelope(f, m) : StripFootings.Envelope(f, m));
        r.Cutter(IfcClass.Column, 90, Columns.Envelope);
        r.Cutter(IfcClass.Beam, 80, Beams.Envelope);
        // Beams and strip foundations join as walls do.
        r.PathElement(IfcClass.Beam, Beams.Frame);
        r.PathElement(IfcClass.Footing, StripFootings.Frame);
        // Columns and beams in the temporary dimensions in plan (decision 733).
        r.Service<IDimLineProvider>(new MemberDimLines());
        // Members from lines (docs/plan-members-from-lines.md, decisions 3262–3266): trusses and frames drawn as lines, one assembly.
        MemberFrameCommands.Register(r);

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
                type = ctx.Model.Get(type.Id)!;
            }
            // Its capital and drop panel (decision 1019).
            if (a.ContainsKey(ColumnHeads.CapitalKey) || a.ContainsKey(ColumnHeads.DropKey))
            {
                var attrs = type.CloneAttrs();
                ColumnHeads.Apply(attrs, a, cs);
                ctx.Replace(type.With(attrs: attrs));
                type = ctx.Model.Get(type.Id)!;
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
            // catalogue top: the column's top level (decision 4980): "above" (the storey above, the default), a storey's id, or null / "unconnected" (its own height, its type's, its storey's); left out, the storey above unless a height is given or its type has one.
            // catalogue topOffset: where the column's top stands from its top level (metres); given alone, the top level is the storey above.
            var topLevel = ColumnTop.ForNew(a, type);
            if (topLevel != null)
            {
                if (topLevel != ColumnTop.Above && ctx.Model.Get(topLevel) is not { Class: IfcClass.BuildingStorey }) throw new CommandException("A column's top level is the storey above, a storey of the project, or unconnected.");
                attrs[ColumnTop.Key] = topLevel;
                if (Json.Number(a["topOffset"]) is { } to && Math.Abs(to) > 1e-12) attrs[Columns.TopOffsetKey] = to;
            }
            // catalogue height: the column's own height (metres), in place of its type's or its storey's; what it stands to when unconnected.
            if (Json.Number(a["height"]) is { } own) attrs["height"] = own > 0.01 ? own : throw new CommandException("A column's height must be over 1 cm.");
            // A leaning column (decision 3779, S3), stored as its angle and direction; or its top's plan point, worked out from its height.
            // catalogue lean: degrees from vertical the column leans (0 to 60; 0 or none: plumb), from its base point.
            // catalogue leanToward: the plan direction it leans to, degrees from +x (absolute: its rotation does not swing it).
            // catalogue topX: the top's plan point x (metres), in place of lean and leanToward: the column leans from its base to there.
            // catalogue topY: the top's plan point y (metres), with topX.
            // catalogue baseCut: a leaning column's base: "level" (default) or "square" to its axis.
            // catalogue topCut: its top: "level" (default) or "square".
            var (lean, toward) = (Json.Number(a["lean"]) ?? 0, Json.Number(a["leanToward"]) ?? 0);
            if (Json.Number(a["topX"]) is { } tx && Json.Number(a["topY"]) is { } ty)
            {
                var off = (Json.Number(attrs[Columns.TopOffsetKey]) ?? 0) - (Json.Number(attrs["baseOffset"]) ?? 0);
                var height = topLevel == ColumnTop.Above ? storey.Num("height", 3) + off
                    : topLevel != null ? ctx.Model.Get(topLevel)!.Num("elevation") - storey.Num("elevation") + off
                    : Json.Number(attrs["height"]) ?? type.NumOrNull("height") ?? storey.Num("height", 3);
                (lean, toward) = ColumnLean.FromTop(Place.P(a, "x", "y"), new Vec2(tx, ty), height);
            }
            if (lean < 0 || lean > ColumnLean.Max + 1e-9) throw new CommandException($"A column leans 0 to {ColumnLean.Max}° from vertical.");
            if (lean > 1e-9) { attrs[ColumnLean.Key] = lean; attrs[ColumnLean.TowardKey] = toward; }
            foreach (var (k, key) in new[] { ("baseCut", ColumnLean.BaseCutKey), ("topCut", ColumnLean.TopCutKey) })
                if ((string?)a[k] is { } cut && cut != "level")
                    attrs[key] = cut == "square" ? cut : throw new CommandException("A column's end is cut level or square.");
            var c = new Entity(ctx.NewId(), IfcClass.Column, type.Name, attrs, "COLUMN");
            ctx.Add(c);
            Spatial.Contain(ctx, storey.Id, c.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, c.Id);
            // A top at or under its base is refused, naming it (decision 4980).
            ColumnTop.Check(ctx.Model, ctx.Model.Get(c.Id)!);
            return new JsonObject { ["id"] = c.Id };
        });

        // A column at every crossing of the grid's axes (only those named in `tags`, when given) on the storey, except where one stands already.
        r.Command("addColumnsAtGrid", "Columns at grid", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var type = Place.TypeFor(ctx, a, IfcClass.ColumnType, () => Columns.DefaultType(ctx));
            // Each on the storey above, as a column placed alone (decision 4980), unless its type has a height.
            JsonObject Grid(Vec2 at, double rotation)
            {
                var o = new JsonObject { ["at"] = Place.Json2(at), ["rotation"] = rotation };
                if (ColumnTop.ForNew(new JsonObject(), type) is { } top) o[ColumnTop.Key] = top;
                return o;
            }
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
                    var c = new Entity(ctx.NewId(), IfcClass.Column, type.Name, Grid(at, Math.Atan2(d1.Y, d1.X) * 180 / Math.PI), "COLUMN");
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
            // catalogue viewId: a section, an elevation or a reference plane the two points a and b ([x, y] of its drawing) are clicked on, in place of x1..y2: their heights become z1, z2 and the storey the one holding the lower end.
            if ((string?)a["viewId"] is { } viewId && a["a"] is JsonArray && a["b"] is JsonArray)
            {
                var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
                var (vs, ve, vz1, vz2) = BeamPlacing.FromView(ctx.Query, view, Args.Point(a["a"], "the beam's start"), Args.Point(a["b"], "the beam's end"));
                a = (JsonObject)a.DeepClone();
                (a["x1"], a["y1"], a["x2"], a["y2"]) = (vs.X, vs.Y, ve.X, ve.Y);
                if (vz1 is { } h1 && vz2 is { } h2)
                {
                    (a["z1"], a["z2"]) = (h1, h2);
                    storey = BeamPlacing.StoreyFor(ctx.Model, h1, h2, (string?)a["storeyId"] is { } sid ? ctx.Model.Get(sid) : null);
                }
            }
            var (s, e) = (Place.P(a, "x1", "y1"), Place.P(a, "x2", "y2"));
            if ((e - s).Length < 1e-3) throw new CommandException("A beam needs two different points.");
            var type = Place.TypeFor(ctx, a, IfcClass.BeamType, () => Beams.DefaultType(ctx));
            var attrs = new JsonObject { ["start"] = Place.Json2(s), ["end"] = Place.Json2(e), ["topOffset"] = Json.Number(a["topOffset"]) ?? 0 };
            // A sloped beam (decision 3778): its end's top offset, or the two ends' heights in the model (z1, z2) as offsets on its storey.
            // catalogue topOffset: the start's height as an offset from the top of the storey (metres; 0 by default).
            // catalogue topOffsetEnd: the end's height as an offset from the top of the storey (metres); left out, the beam is level.
            // catalogue z1: the start's height in the model (metres), in place of topOffset; on the reference line (insertion).
            // catalogue z2: the end's height in the model (metres), in place of topOffsetEnd.
            // catalogue insertion: the section's line the heights give: "top" (default), "center" or "bottom".
            var reference = storey.Num("elevation") + storey.Num("height", 3);
            if (Json.Number(a["z1"]) is { } z1) attrs["topOffset"] = Math.Round(z1 - reference, 9);
            var end = Json.Number(a["z2"]) is { } z2 ? Math.Round(z2 - reference, 9) : Json.Number(a["topOffsetEnd"]);
            if (end is { } te && Math.Abs(te - (Json.Number(attrs["topOffset"]) ?? 0)) > 1e-9) attrs[Beams.TopEndKey] = te;
            if ((string?)a["insertion"] is { } ins && ins != "top")
                attrs[Beams.InsertionKey] = Beams.Insertions.Contains(ins) ? ins : throw new CommandException("A beam's reference line is its top, center or bottom.");
            // catalogue startCut: how a sloped beam's free start is cut: "plumb" (default), "square" (to its axis) or "level".
            // catalogue endCut: the same at its end.
            if (BeamPlacing.Cut(a["startCut"]) is { } sc) attrs[Beams.StartCutKey] = sc;
            if (BeamPlacing.Cut(a["endCut"]) is { } ec) attrs[Beams.EndCutKey] = ec;
            var b = new Entity(ctx.NewId(), IfcClass.Beam, type.Name, attrs, "BEAM");
            if (Args.Rise(a, s, e) is var rise && rise != 0)
            {
                if (b.Attrs[Beams.TopEndKey] != null) throw new CommandException("A curved beam cannot slope yet: give its ends one top.");
                b.Attrs[PathCurve.Key] = rise;
            }
            ctx.Add(b);
            Spatial.Contain(ctx, storey.Id, b.Id);
            ctx.Relate(IfcClass.RelDefinesByType, type.Id, b.Id);
            // catalogue under: "roof" (the lowest roof over both ends) or an element's id (a roof, a slab, a beam): both tops set under its underside, once (in place of the heights).
            // catalogue underOffset: how far under the target's underside the beam's top stands (metres; 0 by default).
            if ((string?)a["under"] is { Length: > 0 } under)
            {
                var placed = ctx.Model.Get(b.Id)!;
                var (t1, t2, _) = BeamPlacing.Under(ctx.Model, ctx.Services, placed, storey, under == "roof" ? null : under, Json.Number(a["underOffset"]) ?? 0);
                var fitted = placed.CloneAttrs();
                fitted["topOffset"] = t1;
                if (Math.Abs(t2 - t1) > 1e-9) fitted[Beams.TopEndKey] = t2; else fitted.Remove(Beams.TopEndKey);
                ctx.Replace(placed.With(attrs: fitted));
            }
            Joins.Auto(ctx, Paths(ctx), b.Id, Style(a["joinStyle"]));
            return new JsonObject { ["id"] = b.Id };
        });

        // A beam's two tops set under a target once (decision 3783, S2; docs/plan-slanted-members.md §5): a roof's underside, a slab's
        // soffit, another beam's bottom, at each of its drawn ends, less an offset. Several beams, one step; it does not follow the
        // target afterwards (a live attachment is S7).
        r.Command("beamToPlanes", "Beam under a roof", (ctx, a) =>
        {
            // catalogue targetId: the roof, slab or beam to set the beams under; left out: the lowest roof over both ends of each.
            // catalogue offset: how far under the target's underside each beam's top stands (metres; 0 by default).
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select the beams to set under a roof.");
            var target = (string?)a["targetId"] is { Length: > 0 } t ? t : null;
            var offset = Json.Number(a["offset"]) ?? 0;
            var names = new HashSet<string>();
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { Class: IfcClass.Beam } x ? x : throw new CommandException("Only beams are set under a roof.");
                var storey = Spatial.StoreyOf(ctx.Model, e.Id) ?? throw new CommandException($"„{e.Name}” is on no storey.");
                var (t1, t2, under) = BeamPlacing.Under(ctx.Model, ctx.Services, e, storey, target, offset);
                names.Add(under.Name);
                var attrs = e.CloneAttrs();
                attrs["topOffset"] = t1;
                if (Math.Abs(t2 - t1) > 1e-9) attrs[Beams.TopEndKey] = t2; else attrs.Remove(Beams.TopEndKey);
                ctx.Replace(e.With(attrs: attrs));
            }
            return new JsonObject { ["under"] = new JsonArray([.. names.Select(n => (JsonNode)n)]) };
        });

        // A sloped beam's slope (decision 3783): rise over run (positive rising from start to end), the end's top worked out for each
        // beam from its start's and its length in plan; 0 or none: level again. Several beams, one step.
        r.Command("setBeamSlope", "Beam slope", (ctx, a) =>
        {
            // catalogue slope: rise over run from the start to the end (0.25 is 25 %; negative falls; 0 makes the beam level), the start's height kept.
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select the beams to slope.");
            var slope = Json.Number(a["slope"]) ?? 0;
            if (Math.Abs(slope) > 57) throw new CommandException("A beam slopes less than 89°.");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { Class: IfcClass.Beam } x ? x : throw new CommandException("Only beams slope.");
                var attrs = e.CloneAttrs();
                if (Math.Abs(slope) < 1e-12) attrs.Remove(Beams.TopEndKey);
                else
                {
                    if (Math.Abs(e.Num(PathCurve.Key)) > 1e-9) throw new CommandException("A curved beam cannot slope yet: give its ends one top.");
                    attrs[Beams.TopEndKey] = Math.Round(e.Num("topOffset") + slope * (Joins.End(e) - Joins.Start(e)).Length, 9);
                }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // A beam's two end heights at once (forum topic 556): the start's and the end's, as heights in the model (z1, z2) or as
        // offsets from the top of its storey (topOffset, topOffsetEnd), on the line its reference line names; what is not given
        // stays. Ends at one height make it level. Several beams, one step.
        r.Command("setBeamEnds", "Beam end heights", (ctx, a) =>
        {
            // catalogue z1: the start's height in the model (metres), on the beam's reference line (its top unless insertion says center or bottom).
            // catalogue z2: the end's height in the model (metres), as z1.
            // catalogue topOffset: the start's height as an offset from the top of the beam's storey (metres).
            // catalogue topOffsetEnd: the end's height as an offset from the top of the beam's storey (metres).
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select the beams whose ends to set.");
            if (a["z1"] == null && a["z2"] == null && a["topOffset"] == null && a["topOffsetEnd"] == null)
                throw new CommandException("Give the start's or the end's height: z1, z2 (in the model) or topOffset, topOffsetEnd (from the top of the storey).");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { Class: IfcClass.Beam } x ? x : throw new CommandException("Only beams have end heights.");
                var reference = Place.Elevation(ctx.Model, e) + Place.StoreyHeight(ctx.Model, e);
                var start = Json.Number(a["z1"]) is { } z1 ? Math.Round(z1 - reference, 9) : Json.Number(a["topOffset"]) ?? e.Num("topOffset");
                var end = Json.Number(a["z2"]) is { } z2 ? Math.Round(z2 - reference, 9) : Json.Number(a["topOffsetEnd"]) ?? e.NumOrNull(Beams.TopEndKey) ?? e.Num("topOffset");
                var attrs = e.CloneAttrs();
                attrs["topOffset"] = start;
                if (Math.Abs(end - start) <= 1e-9) attrs.Remove(Beams.TopEndKey);
                else
                {
                    if (Math.Abs(e.Num(PathCurve.Key)) > 1e-9) throw new CommandException("A curved beam cannot slope yet: give its ends one top.");
                    attrs[Beams.TopEndKey] = end;
                }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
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

        // Strip foundations under walls (decision 5253): each on its wall's core centre, the cores' corners met, the top at the
        // wall's base, on the storey under the walls'. Run again, each wall's foundation is moved under it, its id kept.
        r.Command("footingsUnderWalls", "Foundations under walls", (ctx, a) =>
        {
            // catalogue wallIds: the walls to found (ids); none: every wall of storeyId.
            // catalogue storeyId: the storey whose walls are founded when no walls are named (default: the storey nearest ±0.00).
            // catalogue foundationStoreyId: the storey the foundations go on (default: the one under the walls' storey, else theirs).
            // catalogue typeId: a strip foundation type (default: the project's first, else the standard one with its stem).
            // catalogue stem: false: the concrete footing alone (a profile type), without the stem wall.
            // catalogue joinStyle: how the foundations join at corners (mitre, butt…), as walls do.
            return FootingsUnderWalls.Found(ctx, a, Paths(ctx), Style(a["joinStyle"]));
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
                var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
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
                var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
                var fits = (e.Class, type.Class) switch
                {
                    (IfcClass.Column, IfcClass.ColumnType) or (IfcClass.Beam, IfcClass.BeamType) or (IfcClass.Pile, IfcClass.PileType) => true,
                    // A pad (or a pile cap, decision 1018) stands at a point, a strip along an axis.
                    (IfcClass.Footing, IfcClass.FootingType) => (e.Attrs["at"] != null) == PadFootings.IsPad(type),
                    _ => false,
                };
                if (!fits) throw new CommandException($"„{type.Name}” is not a type for „{e.Name}”.");
                if (e.Class == IfcClass.Footing && StripFootings.IsStrip(type)) StripFootings.SetType(ctx, e, type);
                else ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
                // A pile is of its type's kind (BORED, DRIVEN…).
                if (e.Class == IfcClass.Pile && type.PredefinedType is { } kind && ctx.Model.Get(e.Id) is { } p && p.PredefinedType != kind) ctx.Replace(p.With(predefinedType: kind));
            }
            return null;
        });

        // ------------------------------------------------------------ piles and pile caps (decision 1018)
        r.Command("createPileType", "New pile type", (ctx, a) =>
        {
            var given = NewTypeArgs.Read(a, IfcClass.PileType);
            var ps = a["section"] == null && a["profile"] == null ? Section.Circle(0.6) : Section.FromArgs(ctx, a, out var pm);
            var length = Json.Number(a["length"]) ?? 12;
            var type = Piles.CreateType(ctx, (string?)a["name"], ps, length, (string?)a["predefinedType"], (string?)a[Piles.ConstructionKey] ?? (ps.IsProfile ? "PREFAB_STEEL" : "CAST_IN_PLACE"),
                PileBell.From(a[Piles.BellKey]), StructureTypes.MaterialOr((string?)a["material"], ps.IsProfile ? "Steel" : "Reinforced concrete"),
                (string?)a[Piles.ConnectionKey], Json.Number(a[Piles.EmbedKey]));
            // The study's soil stiffness or a load test (decision 1034): {kind: soil, k} | {kind: test, load, settlement}.
            if (a["soil"] is JsonObject soil)
            {
                var ta = type.CloneAttrs();
                ta[Piles.SoilKey] = PileSoil.Parse(soil);
                ctx.Replace(type.With(attrs: ta));
                type = ctx.Model.Get(type.Id)!;
            }
            return NewTypeArgs.Made(ctx, type, given);
        });

        // A pile at a point: under the footing given (capId), else the one over the point, else hanging from its storey (topOffset).
        r.Command("addPile", "Pile", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var type = Place.TypeFor(ctx, a, IfcClass.PileType, () => Piles.DefaultType(ctx));
            var at = Place.P(a, "x", "y");
            var cap = (string?)a["capId"] is { Length: > 0 } capId
                ? ctx.Model.Get(capId) is { Class: IfcClass.Footing } f ? f : throw new CommandException("There is no such footing.")
                : a["capId"] is null && a.ContainsKey("capId") ? null : Piles.FootingOver(ctx.Model, at);
            var p = Piles.Add(ctx, storey, type, at, Json.Number(a["rotation"]) ?? cap?.Num("rotation") ?? 0, cap, Json.Number(a["topOffset"]), Json.Number(a[Piles.EmbedKey]));
            return new JsonObject { ["id"] = p.Id };
        });

        // A pile moved or turned, its offset, its own length, how far it goes into its footing, or its footing changed (capId null: none).
        r.Command("updatePile", "Change pile", (ctx, a) =>
        {
            var p = Spatial.Require(ctx.Model, (string?)a["id"], IfcClass.Pile);
            var attrs = p.CloneAttrs();
            var at = Place.Point(p);
            if (a["x"] != null || a["y"] != null) attrs["at"] = Place.Json2(new Vec2(Json.Number(a["x"]) ?? at.X, Json.Number(a["y"]) ?? at.Y));
            if (Json.Number(a["rotation"]) is { } rot) attrs["rotation"] = rot;
            if (Json.Number(a["topOffset"]) is { } to) attrs["topOffset"] = to;
            if (a.ContainsKey("length")) { if (Json.Number(a["length"]) is { } l) attrs["length"] = l > 0 ? l : throw new CommandException("A pile's length must be positive."); else attrs.Remove("length"); }
            if (a.ContainsKey(Piles.EmbedKey))
            {
                // null: back to its type's (or its connection's default).
                if (Json.Number(a[Piles.EmbedKey]) is { } em) attrs[Piles.EmbedKey] = em >= 0 ? em : throw new CommandException("A pile's head goes into its footing, not out of it.");
                else attrs.Remove(Piles.EmbedKey);
            }
            // Its own soil stiffness or load test (decision 1034); null: its type's.
            if (a.ContainsKey("soil")) { if (PileSoil.Parse(a["soil"]) is { } soil) attrs[Piles.SoilKey] = soil; else attrs.Remove(Piles.SoilKey); }
            if (a.ContainsKey("capId"))
            {
                if ((string?)a["capId"] is { Length: > 0 } capId)
                    attrs[Piles.CapKey] = ctx.Model.Get(capId) is { Class: IfcClass.Footing } ? capId : throw new CommandException("There is no such footing.");
                else attrs.Remove(Piles.CapKey);
            }
            ctx.Replace(p.With(attrs: attrs));
            return null;
        });

        // Piles under footings: each footing given (a pad or a pile cap) gets a pattern of columns × rows piles under its lowest step,
        // `edge` from its sides (default NP 123 9.4.3's, Piles.DefaultEdge), unless piles carry it already; in the footing's storey.
        r.Command("pilesUnderFootings", "Piles under footings", (ctx, a) =>
        {
            var m = ctx.Model;
            var footings = Args.Ids(a).Select(m.Get).OfType<Entity>().Where(e => e.Class == IfcClass.Footing && Place.TypeOf(m, e.Id) is { } t && PadFootings.IsPad(t)).ToList();
            if (footings.Count == 0) throw new CommandException("Select the pad footings or pile caps to put piles under.");
            var type = Place.TypeFor(ctx, a, IfcClass.PileType, () => Piles.DefaultType(ctx));
            var (cols, rows) = ((int)(Json.Number(a["columns"]) ?? 1), (int)(Json.Number(a["rows"]) ?? 1));
            if (cols is < 1 or > 20 || rows is < 1 or > 20) throw new CommandException("A footing takes 1 to 20 piles each way.");
            var ids = new JsonArray();
            foreach (var f in footings)
            {
                if (Piles.Under(m, f.Id).Any()) continue;
                var step = PadFootings.Steps(Place.TypeOf(m, f.Id)!)[0];
                var section = Section.From(type.Attrs["section"]) ?? Section.Circle(0.6);
                var edge = Json.Number(a["edge"]) ?? Piles.DefaultEdge(section);
                var along = cols > 1 ? (step.Length - 2 * edge) / (cols - 1) : 0;
                var across = rows > 1 ? (step.Width - 2 * edge) / (rows - 1) : 0;
                if (cols > 1 && along < Math.Max(section.Width, section.Depth) || rows > 1 && across < Math.Max(section.Width, section.Depth))
                    throw new CommandException($"„{f.Name}” is too small for {cols} × {rows} piles {edge * 1000:0} mm from its edges.");
                var storey = Spatial.StoreyOf(m, f.Id) ?? throw new CommandException("The footing has no storey.");
                foreach (var p in Piles.Pattern(Place.Point(f), f.Num("rotation"), cols, rows, along, across))
                    ids.Add((JsonNode)Piles.Add(ctx, storey, type, p, f.Num("rotation"), f, null, Json.Number(a[Piles.EmbedKey])).Id);
            }
            if (ids.Count == 0) throw new CommandException("Every footing given has piles under it already.");
            return new JsonObject { ["ids"] = ids };
        });

        // A pile cap (an IfcFooting PILE_CAP, one step) on columns × rows piles `spacing` apart and `edge` from its sides (defaults
        // NP 123 9.3.1 and 9.4.3's, Piles.DefaultSpacing and DefaultEdge), `depth` deep (0.8 m), its top on the storey's elevation plus `top` (0), or on the base of a column over it as
        // a pad's (decision 507); its piles follow it. One step to undo.
        r.Command("addPileCap", "Pile cap", (ctx, a) =>
        {
            var storey = Place.Storey(ctx, a);
            var type = Place.TypeFor(ctx, a, IfcClass.PileType, () => Piles.DefaultType(ctx));
            var section = Section.From(type.Attrs["section"]) ?? Section.Circle(0.6);
            var size = Math.Max(section.Width, section.Depth);
            var (cols, rows) = ((int)(Json.Number(a["columns"]) ?? 2), (int)(Json.Number(a["rows"]) ?? 2));
            if (cols is < 1 or > 20 || rows is < 1 or > 20) throw new CommandException("A pile cap takes 1 to 20 piles each way.");
            var spacing = Json.Number(a["spacing"]) ?? Piles.DefaultSpacing(section, type.Num("length", 12), type.PredefinedType ?? "BORED");
            var edge = Json.Number(a["edge"]) ?? Piles.DefaultEdge(section);
            var depth = Json.Number(a["depth"]) ?? 0.8;
            if (!(spacing >= size && edge >= size / 2 && depth > 0)) throw new CommandException("Piles stand at least their width apart, their axes at least half of it in from the cap's sides, and a cap has a depth.");
            var (length, width) = ((cols - 1) * spacing + 2 * edge, (rows - 1) * spacing + 2 * edge);
            var bottom = Json.Number(a["top"]) ?? 0;
            bottom -= depth;
            var capType = (string?)a["capTypeId"] is { } ct ? ctx.Model.Get(ct) is { Class: IfcClass.FootingType } t && PadFootings.IsPad(t) ? t : throw new CommandException("There is no such pad footing type.")
                : ctx.Model.OfClass(IfcClass.FootingType).FirstOrDefault(t => t.PredefinedType == "PILE_CAP" && PadFootings.IsPad(t) && PadFootings.Steps(t) is [var s] && Math.Abs(s.Length - length) < 1e-6 && Math.Abs(s.Width - width) < 1e-6 && Math.Abs(s.Height - depth) < 1e-6 && Math.Abs(t.Num("bottom") - bottom) < 1e-6)
                  ?? PileCapType(ctx, length, width, depth, bottom, StructureTypes.MaterialOr((string?)a["material"], "Reinforced concrete"));
            var at = Place.P(a, "x", "y");
            var rotation = Json.Number(a["rotation"]) ?? 0;
            var cap = new Entity(ctx.NewId(), IfcClass.Footing, capType.Name, new JsonObject { ["at"] = Place.Json2(at), ["rotation"] = rotation }, "PILE_CAP");
            ctx.Add(cap);
            Spatial.Contain(ctx, storey.Id, cap.Id);
            ctx.Relate(IfcClass.RelDefinesByType, capType.Id, cap.Id);
            var piles = new JsonArray();
            foreach (var p in Piles.Pattern(at, rotation, cols, rows, spacing, spacing))
                piles.Add((JsonNode)Piles.Add(ctx, storey, type, p, rotation, cap, null, Json.Number(a[Piles.EmbedKey])).Id);
            return new JsonObject { ["id"] = cap.Id, ["piles"] = piles };
        });

        // A pile's level as the properties panel shows it: top and toe (absolute), the rule, the footing it carries.
        r.Query("pileLevel", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { Class: IfcClass.Pile } pile) return null;
            var level = Piles.Level(pile, q.Model);
            var connection = Piles.ConnectionOf(Place.TypeOf(q.Model, pile.Id));
            var (am, ad, rule) = Piles.BarAnchorage(connection);
            var o = new JsonObject
            {
                ["top"] = level.Top, ["bottom"] = level.Bottom, ["rule"] = level.Rule, ["length"] = Piles.Spec(q.Model, pile).Length,
                ["embed"] = Piles.EmbedOf(q.Model, pile), ["connection"] = connection,
                // The bars' least anchorage into the footing (NP 123 9.4.4), indicative.
                ["barAnchorage"] = new JsonObject { ["metres"] = am, ["diameters"] = ad, ["rule"] = rule },
            };
            if (level.Cap is { } c) o["cap"] = new JsonObject { ["id"] = c.Id, ["name"] = c.Name };
            return o;
        });

        r.Catalog("defaults", new JsonObject
        {
            ["column"] = Section.Rectangle(0.3, 0.3).ToJson(),
            ["beam"] = Section.Rectangle(0.25, 0.4).ToJson(),
        });
        r.Catalog("profiles", new JsonArray(Section.Catalogue.Values.Select(p => (JsonNode)p.ToJson()).ToArray()));
    }

    /// <summary>A pile cap's type: one step, PILE_CAP, named after its size.</summary>
    static Entity PileCapType(ICommandContext ctx, double length, double width, double depth, double bottom, string material)
    {
        var unit = SizeNames.Unit(ctx.Model);
        var t = PadFootings.CreateType(ctx, $"PC {SizeNames.Length(length, unit)}×{SizeNames.Length(width, unit)}×{SizeNames.Length(depth, unit)}", [new PadStep(length, width, depth)], bottom, material);
        ctx.Replace(t.With(predefinedType: "PILE_CAP"));
        return ctx.Model.Get(t.Id)!;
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
        // A column's top offset (in-app report #391) is from the storey's top, as a beam's is.
        // One whose top level is named (decision 4980) has its top offset from that storey, which stays where it is.
        IfcClass.Column => ColumnTop.Of(e) != ColumnTop.Above || e.Attrs[Columns.TopOffsetKey] is null ? [("baseOffset", false)] : [("baseOffset", false), (Columns.TopOffsetKey, true)],
        // A sloped beam's end height goes with its start's (decision 3784); a level beam has none to move.
        IfcClass.Beam => e.Attrs[Beams.TopEndKey] is null ? [("topOffset", true)] : [("topOffset", true), (Beams.TopEndKey, true)],
        IfcClass.Pile => [("topOffset", false)],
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
