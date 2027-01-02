using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>Drafting: grid axes, dimensions (strings of points, one object each) that follow what they measure, texts.</summary>
public sealed class DraftingModule : ILapinModule, IViewAnnotations, IView3dAnnotations
{
    public string Id => "drafting";
    public string Name => "Drafting";

    public void Register(IModuleRegistry r)
    {
        // A grid's own axis style (audit 22.11.2026; none: the project's default, as grids were drawn before).
        r.Class(new(IfcClass.Grid, "Grid", [new("axisStyle", "Axis style", "text")], "#555555", Kind: "annotation"));
        r.Class(new(IfcClass.Annotation, "Annotation",
            [new("text", "Text", "text"), new("textStyle", "Text style", "text"), new("dimStyle", "Dimension style", "text"), new("angle", "Angle", "angle"),
             new("format", "Slope written as", "choice", Choices: DimensionKinds.SlopeFormats), new("z", "Level written", "length"),
             // A level dimension's own datum over the view's (decision 867; forum topic 364: the panel sent it and the engine refused
             // it), and the element a spot level stands on (decision 1070; null frees it).
             new("datum", "Written as", "choice", Choices: LevelDatum.Modes, ShowIf: FieldDescriptor.When("dimKind", "level")),
             new(DimensionKinds.HostKey, "On element", "text", ShowIf: FieldDescriptor.When("dimKind", "level")), new("textHeight", "Text height", "number", Min: 0.5, Max: 50),
             // What a spot level reads, the finish or the structure's top, and its own mark (decision 1123; null: the standards' by what it reads).
             new(DimensionKinds.ReadsKey, "Reads", "choice", Choices: DimensionKinds.Readings, ShowIf: FieldDescriptor.When("dimKind", "level")),
             new(DimensionKinds.MarkKey, "Mark", "text", ShowIf: FieldDescriptor.When("dimKind", "level")),
             // A dimension's extension lines left out (issue #66), over its style's.
             new("extSuppress", "Extension lines left out", "choice", Choices: Standards.ExtSuppressChoices),
             // A text's box width (its lines wrap at it), its lines' alignment, and its leader taken off (forum topic 148: the
             // properties panel sent them and the engine refused them, "Annotation has no field „width”").
             new("width", "Width", "length", Min: 0, ShowIf: Texts.OnTexts), new("align", "Alignment", "choice", Choices: Texts.Alignments, ShowIf: Texts.OnTexts),
             new("leader", "Leader", Texts.LeaderKind, ShowIf: Texts.OnTexts),
             // How its leader ends (forum topic 560, decision 3870) over its text style's; null: the style's.
             new("leaderEnd", "Leader end", "choice", Choices: Standards.LeaderEnds, ShowIf: Texts.OnTexts),
             // Its point on its box (nine anchors), its own formatting, and its box's frame, background and margin (GitHub issue 95).
             new("anchor", "Anchor", "choice", Choices: Texts.Anchors, ShowIf: Texts.OnTexts),
             new("bold", "Bold", "bool", ShowIf: Texts.OnTexts), new("italic", "Italic", "bool", ShowIf: Texts.OnTexts),
             new("underline", "Underline", "bool", ShowIf: Texts.OnTexts), new("overline", "Overline", "bool", ShowIf: Texts.OnTexts),
             new("strike", "Strikethrough", "bool", ShowIf: Texts.OnTexts),
             new("frame", "Border", "bool", ShowIf: Texts.OnTexts), new("frameWeight", "Border weight", "number", Min: 0.05, Max: 2, ShowIf: Texts.OnTexts),
             new("frameColor", "Border colour", "color", ShowIf: Texts.OnTexts), new("background", "Background", "color", ShowIf: Texts.OnTexts),
             new("margin", "Margin", "number", Min: 0, Max: 50, ShowIf: Texts.OnTexts),
             // An angle held on two elements keeps its value while locked (decision 739).
             new(AngleLocks.Key, "Locked", "bool", ShowIf: FieldDescriptor.When("dimKind", "angular"))], "#555555", Kind: "annotation"));
        // A draft with heights (a DXF's 3D lines) shows in 3D as lines; the rest have no geometry.
        r.Geometry(IfcClass.Annotation, Cad.Drafts.Geometry3d);
        r.Service<IViewAnnotations>(this);
        // Tag by Category's slopes and levels (decision 1189).
        r.Service<ICategoryTags>(new CategoryTags());
        // Tag by category's Materials (decision 1197), and tags drawn on a saved 3D view's drawing.
        r.Service<ICategoryTags>(new MaterialTags());
        // Tag by category's Rooms in a section (forum topic 634, decision 4664).
        r.Service<ICategoryTags>(new RoomSectionTags());
        r.Service<IView3dAnnotations>(this);
        r.Service<ISectionPaths>(new ShapeSectionPaths());
        r.Service<IArrayPaths>(new ShapeArrayPaths());
        r.Service<IDraftedGeometry>(new ShapeDraftedGeometry());
        r.Service<IDraftingImport>(new Cad.DraftingImport());
        Cad.DraftCommands.Register(r);
        // A plan region from a drafted closed shape (docs/plan-plan-regions.md R2, decision 1661).
        Cad.PlanRegionShapes.Register(r);
        // Texts edited in place on the drawing, their box dragged by its sides (forum topic 409).
        Texts.Register(r);
        Cad.DxfImport.Register(r);
        // Linked DXFs (forum topic 434): read-only, kept outside the model, drawn by the plan from tiles, printed on sheets.
        Cad.DxfXrefs.Register(r);
        r.Service<IViewAnnotations>(new Cad.DxfXrefs.PrintMarks());
        // A plan's references printed when its row says so (forum topic 270).
        r.Service<IViewAnnotations>(new Cad.DxfXrefs.ReferencePrints());
        // A linked DXF moved, turned, copied or deleted as an object of the plan (in-app report #274).
        r.Service<IDrivenElements>(new Cad.DxfXrefs.Driver());
        Cad.Underlays3d.Register(r);
        // Pictures and PDFs to trace over (decision 371).
        Cad.ViewImages.Register(r);
        // Symbols placed on views and sheets, and drafting saved as a symbol (docs/plan-user-extensibility.md §3).
        Cad.SymbolInstances.Register(r);
        Cad.SymbolBoards.Register(r);
        Cad.TitleBlockBoards.Register(r);
        // Drafting converted into elements by the modules' converters, by shapes or by layers (docs/plan-user-extensibility.md §7.4).
        Cad.LineworkConvert.Register(r);
        r.Service<IElementPlacement>(new Cad.AnnotationPlacement());
        r.Service<IDeletion>(new AxisDeletion());
        r.Service<IPartPlacement>(new AxisPlacement());
        r.Service<IProjectUpgrade>(new DimensionUpgrade());
        // Locked angles kept after every command (decision 739).
        AngleLocks.Register(r);
        // Ends held on a turned element by an older Lapin, in today's frame (forum 102).
        r.Service<IProjectUpgrade>(new DimensionFrameUpgrade());
        // Tags follow their elements (report #93).
        r.Service<ITransformFollowers>(new TagFollowers());
        r.Service<IProjectUpgrade>(new TagHoldUpgrade());
        r.Service<IProjectUpgrade>(new TagLeaderUpgrade());
        Tags.Register(r);
        // Drafting tables: cells, formulas, merges, on views and sheets (issue #71, docs/plan-drafting-tables.md).
        TableCommands.Register(r);
        TableSuggest.Register(r);

        // ------------------------------------------------------------ grids
        r.Command("addAxis", "Grid axis", (ctx, a) =>
        {
            var (p, q) = (new Vec2(Json.Number(a["x1"]) ?? 0, Json.Number(a["y1"]) ?? 0), new Vec2(Json.Number(a["x2"]) ?? 0, Json.Number(a["y2"]) ?? 0));
            if ((q - p).Length < 1e-3) throw new CommandException("An axis needs two different points.");
            var grid = WithStyle(ctx, Grids.Ensure(ctx), a);
            var axes = Grids.Axes(grid);
            var book = DraftingResources.Book(ctx.Model);
            var tag = ((string?)a["tag"])?.Trim() is { Length: > 0 } t ? t : Grids.NextTag(axes, (q - p).Normalized(), Grids.StyleOf(book, grid).FirstLabel);
            if (axes.Any(x => x.Tag == tag)) throw new CommandException($"The grid has an axis {tag} already.");
            axes.Add(new Axis(tag, p, q));
            Write(ctx, grid, axes);
            return new JsonObject { ["gridId"] = grid.Id, ["tag"] = tag };
        });

        r.Command("updateAxis", "Change grid axis", (ctx, a) =>
        {
            var grid = Spatial.Require(ctx.Model, (string?)a["gridId"], IfcClass.Grid);
            var axes = Grids.Axes(grid);
            var i = axes.FindIndex(x => x.Tag == (string?)a["tag"]);
            if (i < 0) throw new CommandException("The grid has no such axis.");
            var x = axes[i];
            var tag = ((string?)a["newTag"])?.Trim() is { Length: > 0 } nt ? nt : x.Tag;
            if (tag != x.Tag && axes.Any(y => y.Tag == tag)) throw new CommandException($"The grid has an axis {tag} already.");
            var ends = a.ContainsKey("ends") ? (string?)a["ends"] is "both" or "start" or "end" or "none" ? (string?)a["ends"] : null : x.Ends;
            var (p, q) = (new Vec2(Json.Number(a["x1"]) ?? x.A.X, Json.Number(a["y1"]) ?? x.A.Y), new Vec2(Json.Number(a["x2"]) ?? x.B.X, Json.Number(a["y2"]) ?? x.B.Y));
            if ((q - p).Length < 1e-3) throw new CommandException("An axis needs two different points.");
            // A pinned grid's axes stay where they are (decisions 449, 5288); a label and the ends shown still change.
            if ((p - x.A).Length > 1e-9 || (q - x.B).Length > 1e-9) Pins.Refuse([grid]);
            axes[i] = new Axis(tag, p, q, ends);
            Write(ctx, grid, axes);
            // What is locked to it follows the line as it now lies: moved with its middle and turned with it (audit P11: a turned
            // axis took them only sideways). A line's way does not matter: its ends swapped are the same line.
            var (wasMid, nowMid) = ((x.A + x.B) * 0.5, (p + q) * 0.5);
            var turn = Math.Atan2((q - p).Y, (q - p).X) - Math.Atan2((x.B - x.A).Y, (x.B - x.A).X);
            turn = Math.IEEERemainder(turn, Math.PI);
            var delta = nowMid - wasMid;
            var follow = Math.Abs(turn) < 1e-12 ? Placement2D.Move(delta) : new Placement2D(v => Placement2D.Rotate(wasMid, turn).Point(v) + delta, turn, false);
            Pins.FollowAxis(ctx, grid.Id, tag, follow);
            // Dimensions on the axis follow its new name (forum #75).
            if (tag != x.Tag) Grids.Retag(ctx, grid.Id, new Dictionary<string, string> { [x.Tag] = tag });
            return null;
        });

        // Axes renumbered in order across their family (forum #75): the axes named (tags), or all of a direction (x: those
        // spaced along x, numbered left to right; y: along y, bottom to top), in numbers or letters (scheme; I and O left out
        // unless skipIO is false) from start, after an optional prefix. With reverse (issue #64) the other way: right to left, top
        // to bottom; with descending the labels count down from start (or down to 1 or A when no start is given). What names
        // them by their tag (dimensions) follows. One undo step.
        r.Command("renumberAxes", "Renumber grid axes", (ctx, a) =>
        {
            var grid = (string?)a["gridId"] is { Length: > 0 } gid ? Spatial.Require(ctx.Model, gid, IfcClass.Grid)
                : ctx.Model.OfClass(IfcClass.Grid).FirstOrDefault() ?? throw new CommandException("The project has no grid.");
            if (ctx.Services.All<IDrivenElements>().Any(d => d.Drives(ctx.Model, grid))) throw new CommandException("This grid is made from its own settings (a hall's): renumber it there.");
            var axes = Grids.Axes(grid);
            var tags = (a["tags"] as JsonArray)?.Select(t => (string?)t).OfType<string>().ToList();
            var direction = (string?)a["direction"];
            var x = direction == "x" || (direction == null && tags is { Count: > 0 } && axes.FirstOrDefault(ax => tags.Contains(ax.Tag)) is { } first && Grids.AlongX(first));
            var scheme = (string?)a["scheme"] is { Length: > 0 } sc ? sc : x ? "numbers" : "letters";
            var skip = a["skipIO"] is not JsonValue sv || !sv.TryGetValue<bool>(out var skipIO) || skipIO;
            var reverse = a["reverse"] is JsonValue rv && rv.TryGetValue<bool>(out var rev) && rev;
            var descending = a["descending"] is JsonValue dv && dv.TryGetValue<bool>(out var desc) && desc;
            var map = Grids.Renumber(axes, tags, direction, scheme, (string?)a["start"], ((string?)a["prefix"])?.Trim() ?? "", skip, reverse, descending);
            var changed = map.Count(p => p.Key != p.Value);
            if (changed > 0)
            {
                Write(ctx, grid, axes.Select(ax => map.TryGetValue(ax.Tag, out var nt) ? ax with { Tag = nt } : ax).ToList());
                Grids.Retag(ctx, grid.Id, map);
            }
            var o = new JsonObject();
            foreach (var (k, v) in map) o[k] = v;
            return new JsonObject { ["gridId"] = grid.Id, ["tags"] = o, ["changed"] = changed };
        });

        // A whole grid at once (report #68, Annotate → Grid…): axes square to x at the origin and after each spacing (labelled
        // from firstX, numbers by default), axes square to y likewise (from firstY, letters), each running past the outer ones by
        // `extend`; the grid turned by `angle` (degrees) about the origin. With `replace`, the grid's axes so far go. Each family's
        // labels may run the other way (reverseX: right to left, reverseY: top to bottom) and count down from their first label
        // (descendingX, descendingY; issue #64). Each family's labels may stand between a prefix and a suffix of their own
        // (prefixX, suffixX, prefixY, suffixY; issue #83): X-1, X-2…; A', B'….
        r.Command("makeGrid", "Grid", (ctx, a) =>
        {
            static List<double> Spacings(JsonNode? n) => n is JsonArray arr ? arr.Select(v => Json.Number(v) ?? double.NaN).ToList() : [];
            var (xs, ys) = (Spacings(a["x"]), Spacings(a["y"]));
            if (xs.Any(v => !(v > 1e-3)) || ys.Any(v => !(v > 1e-3))) throw new CommandException("A spacing is a length above zero.");
            if (xs.Count + ys.Count > 400) throw new CommandException("At most 400 spacings.");
            if (xs.Count + ys.Count == 0) throw new CommandException("Give the spacings across, along or both.");
            var origin = a["origin"] is JsonArray ? P(a["origin"]) : default;
            var extend = Json.Number(a["extend"]) ?? 1.5;
            if (!(extend >= 0)) throw new CommandException("The axes run past the grid by a length of zero or more.");
            var turn = (Json.Number(a["angle"]) ?? 0) * Math.PI / 180;
            var (u, v) = (new Vec2(Math.Cos(turn), Math.Sin(turn)), new Vec2(-Math.Sin(turn), Math.Cos(turn)));
            var grid = WithStyle(ctx, Grids.Ensure(ctx), a);
            var replacing = a["replace"] is JsonValue rv && rv.TryGetValue<bool>(out var replace) && replace;
            // Replacing a pinned grid's axes moves and removes them (decisions 449, 5288): refused; adding axes to it is not.
            if (replacing && Grids.Axes(grid).Count > 0) Pins.Refuse([grid]);
            var axes = replacing ? [] : Grids.Axes(grid);
            var (width, depth) = (xs.Sum(), ys.Sum());
            if (Math.Min(xs.Count > 0 ? depth : double.MaxValue, ys.Count > 0 ? width : double.MaxValue) + 2 * extend < 1e-3) throw new CommandException("The axes need a length: give spacings both ways, or let them run past the grid.");
            Vec2 W(double s, double t) => origin + u * s + v * t;
            string Label(string? asked, string fallback) => asked?.Trim() is { Length: > 0 } t ? t : fallback;
            var made = new JsonArray();
            void Line(string tag, Vec2 p, Vec2 q)
            {
                if (axes.Any(x => x.Tag == tag)) throw new CommandException($"The grid has an axis {tag} already: start the labels after it, or replace the grid.");
                axes.Add(new Axis(tag, p, q));
                made.Add((JsonNode)tag);
            }
            static IEnumerable<double> Stations(List<double> spacings) { double at = 0; yield return 0; foreach (var d in spacings) yield return at += d; }
            var reverseX = a["reverseX"] is JsonValue rxv && rxv.TryGetValue<bool>(out var rx) && rx;
            var reverseY = a["reverseY"] is JsonValue ryv && ryv.TryGetValue<bool>(out var ry) && ry;
            var descendingX = a["descendingX"] is JsonValue dxv && dxv.TryGetValue<bool>(out var dx) && dx;
            var descendingY = a["descendingY"] is JsonValue dyv && dyv.TryGetValue<bool>(out var dy) && dy;
            // A family's labels, in the order its stations are made (left to right, bottom to top): counted from the first
            // label, each between the family's prefix and suffix (issue #83), which are never counted themselves.
            static List<string> Tags(string first, int count, bool reverse, bool descending, string prefix, string suffix)
            {
                var list = Grids.Series(first, count, descending).Select(t => prefix + t + suffix).ToList();
                if (list.Any(t => t.Contains('#'))) throw new CommandException("An axis label cannot hold #.");
                if (reverse) list.Reverse();
                return list;
            }
            static string Around(JsonNode? n) => (string?)n ?? "";
            var sx = Stations(xs).ToList();
            var tx = Tags(Label((string?)a["firstX"], "1"), sx.Count, reverseX, descendingX, Around(a["prefixX"]), Around(a["suffixX"]));
            for (var i = 0; i < tx.Count; i++) Line(tx[i], W(sx[i], -extend), W(sx[i], depth + extend));
            var sy = Stations(ys).ToList();
            var ty = Tags(Label((string?)a["firstY"], "A"), sy.Count, reverseY, descendingY, Around(a["prefixY"]), Around(a["suffixY"]));
            for (var i = 0; i < ty.Count; i++) Line(ty[i], W(-extend, sy[i]), W(width + extend, sy[i]));
            Write(ctx, grid, axes);
            // Replaced, the locks to an axis no longer there go (audit P11).
            if (replacing) Pins.DropLocks(ctx, o => (string?)o["kind"] == "axis" && (string?)o["gridId"] == grid.Id && !axes.Any(x => x.Tag == (string?)o["tag"]));
            return new JsonObject { ["gridId"] = grid.Id, ["tags"] = made };
        });

        r.Command("alignAxes", "Line up grid axes", (ctx, a) =>
        {
            var grid = Spatial.Require(ctx.Model, (string?)a["gridId"], IfcClass.Grid);
            var only = a["tags"] is JsonArray tags ? tags.Select(t => (string?)t).OfType<string>().ToHashSet() : null;
            // The axis the others line up to (decision 531): its tag, or its id (the grid's id, #, the tag).
            var to = (string?)a["to"] is { Length: > 0 } ref0 ? ref0.IndexOf('#') is var h and >= 0 ? ref0[(h + 1)..] : ref0 : null;
            var axes = Grids.Align(Grids.Axes(grid), only, out var n, to);
            if (n > 0) { Pins.Refuse([grid]); Write(ctx, grid, axes); }
            return new JsonObject { ["aligned"] = n };
        });

        // One axis end dragged with every end lined up with it (forum topic 421 §5a): the family's ends on the same line move
        // together, by (metres along the axis, start to end) or to a point (its foot on the axis); tags: only those axes
        // (a selection), the dragged one always. One undo step.
        r.Command("moveAxisEnds", "Move grid axis ends", (ctx, a) =>
        {
            var grid = Spatial.Require(ctx.Model, (string?)a["gridId"], IfcClass.Grid);
            var axes = Grids.Axes(grid);
            var tag = (string?)a["tag"] ?? throw new CommandException("Which axis?");
            var end = (string?)a["end"] ?? "end";
            var x = axes.Find(y => y.Tag == tag) ?? throw new CommandException("The grid has no such axis.");
            var by = Json.Number(a["by"]) ?? (a["to"] is JsonArray ? Vec2.Dot(Args.PointOf(a["to"]) - (end == "start" ? x.A : x.B), x.Dir)
                : throw new CommandException("Give by (metres along the axis) or to (a point)."));
            var only = a["tags"] is JsonArray tags ? tags.Select(t => (string?)t).OfType<string>().ToHashSet() : null;
            var result = Grids.MoveEnds(axes, tag, end, by, only, out var moved);
            if (moved.Count > 0) { Pins.Refuse([grid]); Write(ctx, grid, result); }
            return new JsonObject { ["moved"] = new JsonArray(moved.Select(t => (JsonNode)t).ToArray()) };
        });

        r.Command("removeAxis", "Remove grid axis", (ctx, a) =>
        {
            var grid = Spatial.Require(ctx.Model, (string?)a["gridId"], IfcClass.Grid);
            var axes = Grids.Axes(grid);
            if (axes.RemoveAll(x => x.Tag == (string?)a["tag"]) == 0) throw new CommandException("The grid has no such axis.");
            Pins.Refuse([grid]);
            if (axes.Count == 0) ctx.Remove(grid.Id); else Write(ctx, grid, axes);
            // What was locked to it keeps its pin and loses the lock (audit P11: it named an axis no longer there), as Unlink does.
            var removed = (string?)a["tag"];
            Pins.DropLocks(ctx, o => (string?)o["kind"] == "axis" && (string?)o["gridId"] == grid.Id && (axes.Count == 0 || (string?)o["tag"] == removed));
            return null;
        });

        // ------------------------------------------------------------ dimensions and texts
        // A linear or aligned dimension is a string of points (two or more), one object: made at once (pts, or a and b),
        // or one point after another (after: the points go on that string's end); its points moved, inserted and taken out like a polyline's.
        r.Command("addDimension", "Dimension", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("A dimension is drawn on a view.");
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
            // An angle, a radius, a diameter, an arc length, a slope, a level, an ordinate.
            if (DimensionKinds.Attrs(ctx, viewId, a) is { } kindAttrs)
            {
                var names = new Dictionary<string, string> { ["angular"] = "Angle", ["radial"] = "Radius", ["diameter"] = "Diameter", ["arc"] = "Arc length", ["slope"] = "Slope", ["level"] = "Level", ["ordinate"] = "Ordinate", ["coordinate"] = "Spot coordinate" };
                var made = new Entity(ctx.NewId(), IfcClass.Annotation, names[(string)kindAttrs["dimKind"]!], kindAttrs, "DIMENSION");
                ctx.Add(made);
                return new JsonObject { ["id"] = made.Id };
            }
            var pts = a["pts"] is JsonArray pa ? pa.Select(P).ToList() : [P(a["a"]), P(a["b"])];
            // In a string: the points go on the end of the dimension named (its first one, the string's last, is not doubled).
            if ((string?)a["after"] is { } after && ctx.Model.Get(after) is { } prev && Dimensions.IsLinear(prev))
            {
                var added = Extend(ctx, prev, pts);
                return new JsonObject { ["id"] = prev.Id, ["associated"] = added };
            }
            // holds: per point, the element the Dimension tool was told it holds on (forum topic 432), or null; kept with its point.
            // Consecutive points that are one point (within a tenth of a millimetre, what a dimension can tell apart) are taken once.
            var holdsIn = a["holds"] as JsonArray;
            var told = new List<(Vec2 P, string? Element)>();
            for (var i = 0; i < pts.Count; i++)
                if (told.Count == 0 || (pts[i] - told[^1].P).Length > 1e-4) told.Add((pts[i], holdsIn != null && i < holdsIn.Count ? (string?)holdsIn[i] : null));
            pts = told.Select(x => x.P).ToList();
            if (pts.Count < 2) throw new CommandException("A dimension needs two different points.");
            var attrs = new JsonObject { ["viewId"] = viewId, ["at"] = J(P(a["at"])) };
            // Its style, else the project's for new dimensions ("★ Use for new", audit P13), else none (Standard).
            if (((string?)a["dimStyle"] ?? ToolDefaults.Style(ctx.Model, "dimStyle")) is { } ds) attrs["dimStyle"] = ds;
            // Linear: measured along a direction (horizontal, vertical…) rather than end to end.
            if (a["dir"] is JsonArray) { var d = P(a["dir"]); if (d.Length > 1e-9) attrs["dir"] = J(d.Normalized()); }
            // Each point on an edge the view cuts, a grid axis or a wall's centre line follows it: at a corner or a T, the face
            // across the string (forum topic 432), as the exterior dimensions take it.
            var hold = Holder(ctx, view, Dimensions.Along(attrs, pts[0], pts[^1]));
            var stations = told.Select(x => (x.P, hold(x.P, x.Element))).ToList();
            Dimensions.Write(attrs, stations);
            var dim = new Entity(ctx.NewId(), IfcClass.Annotation, "Dimension", attrs, "DIMENSION");
            ctx.Add(dim);
            return new JsonObject { ["id"] = dim.Id, ["associated"] = new JsonArray(stations.Select(s => (JsonNode)(s.Item2 != null)).ToArray()) };
        });

        // Rooms' interior dimensions (decision 249): {viewId (a plan), ids? (rooms; none: every room of its storey), offset? (m),
        // settings? (the room rules for this run over the project's, forum topic 78)}.
        // Kept to a plan region ({region}, forum topic 635, decision 4782): the rooms of the storey it shows that lie inside its
        // outline (of the ids, when given), on its plan; the plan's other rooms' strings stay as they are.
        r.Command("dimensionRooms", "Dimension rooms", (ctx, a) =>
        {
            var scope = PlanRegions.ScopeOf(ctx.Model, a["region"], (string?)a["viewId"] is { Length: > 0 } vid0 ? Views.Find(ctx.Model, vid0) : null);
            var view = scope?.Plan ?? (Views.Find(ctx.Model, (string?)a["viewId"] ?? "") is { } v && v.Str("kind") is "plan" or null ? v
                : throw new CommandException("Rooms are dimensioned on a plan of their storey."));
            var ids = a["ids"] is JsonArray ia && ia.Count > 0 ? ia.Select(x => (string?)x).OfType<string>().ToList() : null;
            if (scope != null)
            {
                var m0 = ctx.Model;
                ids = [.. (ids ?? m0.OfClass(IfcClass.Space).Where(s => Spatial.StoreyOf(m0, s.Id)?.Id == scope.StoreyId).Select(s => s.Id))
                    .Where(id => ctx.Query.Geometry(id)?.Plan?.FirstOrDefault(p => p.Kind == "room") is { } o && scope.HoldsArea(o.Points))];
                if (ids.Count == 0) return new JsonObject { ["rooms"] = 0, ["strings"] = 0 };
            }
            var offset = Json.Number(a["offset"]) is { } o ? (o > 0 ? o : throw new CommandException("The strings lie inside the room: the offset must be positive.")) : (double?)null;
            // A site plan sees the whole model from above and cuts nothing: its rooms are dimensioned on their storeys'
            // floor plans instead (a tester's report, decision 271), and the strings it was given before go.
            var targets = new List<(Entity View, IReadOnlyCollection<string>? Ids)>();
            if (SitePlans.Of(view) != null)
            {
                var m = ctx.Model;
                var chosen = ids ?? m.OfClass(IfcClass.Space).Where(s => Spatial.StoreyOf(m, s.Id)?.Id == view.Str("storeyId")).Select(s => s.Id).ToList();
                foreach (var old in m.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && x.Str("viewId") == view.Id && x.Str(RoomDimensions.RoomKey) is { } rid && chosen.Contains(rid)).ToList())
                    ctx.Remove(old.Id);
                foreach (var g in chosen.GroupBy(id => Spatial.StoreyOf(m, id)?.Id))
                    if (g.Key != null) targets.Add((FloorPlan(m, g.Key), g.ToList()));
            }
            else targets.Add((view, ids));
            var (rooms, strings) = (0, 0);
            foreach (var (target, only) in targets)
            {
                var (drawing, spec, _) = Views.Generate(ctx.Query, target);
                var tolerance = Tolerance(target);
                Func<Vec2, Vec2, DimEndRef?> hold = drawing == null || spec == null ? (_, _) => null : (p, u) => Dimensions.Associate(ctx.Model, spec.Kind, drawing, p, tolerance, u);
                var (rc, sc) = RoomDimensions.Add(ctx, target, only, offset, hold, drawing, DimensionRules.Rooms(ctx.Model, a["settings"]), settings: a["settings"]);
                (rooms, strings) = (rooms + rc, strings + sc);
            }
            var result = new JsonObject { ["rooms"] = rooms, ["strings"] = strings };
            if (targets.Count > 0 && targets[0].View != view) result["views"] = new JsonArray(targets.Select(t => t.View.Name).Distinct().Select(n => (JsonNode)JsonValue.Create(n)!).ToArray());
            return result;
        });

        // The rules of the dimensions made at once (forum topic 78): which strings, their order, distances, style.
        DimensionRules.Register(r);
        // Generated dimensions kept up to date (forum topic 413, D4): after the angle locks, which may turn walls.
        r.Service<ICommandFollowUp>(new DimensionGroups.Live());

        // Dimension lines moved off what they measure (forum topic 415, D3; AutoCAD's dimension stretch): {ids, distance (plan m,
        // negative: towards it)}: each string's line, square to it; in a group, the chain and those beyond it (the whole group
        // when its first is selected). The measured points stay; one undo step.
        r.Command("offsetDimensions", "Offset dimensions", (ctx, a) =>
        {
            var dims = Args.Ids(a).Select(id => ctx.Model.Get(id)).Where(Dimensions.IsLinear).Cast<Entity>().DistinctBy(x => x.Id).ToList();
            if (dims.Count == 0) throw new CommandException("Select linear or aligned dimensions.");
            var distance = Json.Number(a["distance"]) is { } dd && double.IsFinite(dd) ? dd : throw new CommandException("How far? A distance, negative towards what they measure.");
            if (Math.Abs(distance) < 1e-9) return new JsonObject { ["ids"] = new JsonArray() };
            var moved = DimensionGroups.Offset(ctx, dims, distance, d => Current(ctx.Query, d).Select(s => s.P).ToList());
            return new JsonObject { ["ids"] = new JsonArray(moved.Select(x => (JsonNode)x).ToArray()) };
        });

        // Strings made one group (forum topic 415, D3): {ids} parallel strings of one view, on one side of what they measure.
        r.Command("groupDimensions", "Group dimensions", (ctx, a) =>
        {
            var dims = Args.Ids(a).Select(id => ctx.Model.Get(id)).Where(Dimensions.IsLinear).Cast<Entity>().DistinctBy(x => x.Id).ToList();
            return new JsonObject { ["group"] = DimensionGroups.Group(ctx, dims) };
        });

        // Strings taken out of their group (forum topic 415, D3): {ids}. A generated one becomes the user's, and the group made
        // again leaves it alone.
        r.Command("ungroupDimensions", "Take out of group", (ctx, a) =>
        {
            var dims = Args.Ids(a).Select(id => ctx.Model.Get(id)).Where(Dimensions.IsLinear).Cast<Entity>().DistinctBy(x => x.Id).ToList();
            if (dims.Count == 0) throw new CommandException("Select dimension strings in a group.");
            return new JsonObject { ["ids"] = new JsonArray(DimensionGroups.Ungroup(ctx, dims).Select(x => (JsonNode)x).ToArray()) };
        });

        // A string's group as it lies now (forum topic 415, D3: the temporary dimensions of a selected chain): {id} → {group?, u, n,
        // chains: [{id, line, ref, lo, hi, distance}]} from the reference outward, `line` and `ref` along n, `lo` and `hi` along u.
        r.Query("drafting.dimensionGroup", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { } dim || !Dimensions.IsLinear(dim)) return null;
            var chains = DimensionGroups.Chains(DimensionGroups.Members(q.Model, dim), d => Current(q, d).Select(s => s.P).ToList());
            if (chains.Count == 0) return null;
            var (u, n) = (chains[0].Lie.U, chains[0].Lie.N);
            return new JsonObject
            {
                ["group"] = DimensionGroups.GroupOf(dim), ["u"] = J(u), ["n"] = J(n),
                ["chains"] = new JsonArray(chains.Select((c, i) => (JsonNode)new JsonObject
                {
                    ["id"] = c.Dim.Id, ["line"] = c.Lie.Line, ["ref"] = c.Lie.Ref, ["lo"] = Vec2.Dot(c.Lie.U, u) < 0 ? -c.Lie.Hi : c.Lie.Lo,
                    ["hi"] = Vec2.Dot(c.Lie.U, u) < 0 ? -c.Lie.Lo : c.Lie.Hi, ["distance"] = DimensionGroups.Distance(chains, i),
                }).ToArray()),
            };
        });

        // A building's exterior dimensions (forum topic 78): {viewId (a plan), wallIds? (those walls' facades; none: every
        // exterior wall of the plan), settings? (the rules for this run over the project's)}. A site plan sends them to its
        // storey's floor plan, as rooms' are.
        // Kept to a plan region ({region}, forum topic 635, decision 4783): the facades the region draws, each cut to its outline;
        // done again, only the strings it made in that region are replaced.
        r.Command("exteriorDimensions", "Exterior dimensions", (ctx, a) =>
        {
            var scope = PlanRegions.ScopeOf(ctx.Model, a["region"], (string?)a["viewId"] is { Length: > 0 } vid0 ? Views.Find(ctx.Model, vid0) : null);
            var view = scope?.Plan ?? (Views.Find(ctx.Model, (string?)a["viewId"] ?? "") is { } v && v.Str("kind") is "plan" or null ? v
                : throw new CommandException("Exterior dimensions are made on a plan."));
            var rules = DimensionRules.Exterior(ctx.Model, a["settings"]);
            var walls = a["wallIds"] is JsonArray wa && wa.Count > 0 ? wa.Select(x => (string?)x).OfType<string>().ToList() : null;
            if (walls != null && walls.Any(id => ctx.Model.Get(id)?.Class != IfcClass.Wall)) throw new CommandException("Only walls' facades are dimensioned this way: select walls, or none for every exterior wall of the plan.");
            var target = view;
            if (SitePlans.Of(view) != null && view.Str("storeyId") is { } st)
            {
                foreach (var old in ctx.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && x.Str("viewId") == view.Id && x.Str(ExteriorDimensions.Key) != null).ToList())
                    ctx.Remove(old.Id);
                target = FloorPlan(ctx.Model, st);
            }
            var (drawing, _, _) = Views.Generate(ctx.Query, target);
            var (facades, strings) = ExteriorDimensions.Add(ctx, target, walls, rules, drawing, Tolerance(target), settings: a["settings"], scope: scope);
            var result = new JsonObject { ["facades"] = facades, ["strings"] = strings };
            if (target != view) result["views"] = new JsonArray(JsonValue.Create(target.Name)!);
            return result;
        });

        // Annotations moved or copied to another plan (decision 274): {ids, viewId, copy?}. Plans share their coordinates, so
        // each keeps where it is; a dimension's points hold on what the new plan cuts there (free where it cuts nothing).
        r.Command("toView", "Annotations to view", (ctx, a) =>
        {
            var m = ctx.Model;
            var target = Views.Find(m, (string?)a["viewId"] ?? "") is { } tv && IsPlan(tv) ? tv : throw new CommandException("Annotations go from one plan to another: choose a plan.");
            var copy = a["copy"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c;
            var items = Args.Ids(a).Select(id => m.Get(id)).OfType<Entity>().Where(e => e.Class == IfcClass.Annotation && e.Str("viewId") != null).ToList();
            if (items.Count == 0) throw new CommandException("Select dimensions, texts or drafted lines on a plan.");
            var drawings = new Dictionary<string, ViewDrawing?>();
            ViewDrawing? DrawingOf(Entity view) =>
                drawings.TryGetValue(view.Id, out var d) ? d : drawings[view.Id] = Views.Generate(ctx.Query, view).Drawing;
            var (targetDrawing, tolerance) = (DrawingOf(target), Tolerance(target));
            var ids = new JsonArray();
            foreach (var e in items)
            {
                var source = Views.Find(m, e.Str("viewId")!) ?? throw new CommandException($"„{e.Name}” has lost its view.");
                if (!IsPlan(source)) throw new CommandException("Only a plan's annotations go to another plan: sections and elevations have coordinates of their own.");
                if (source.Id == target.Id && !copy) { ids.Add((JsonNode)e.Id); continue; }
                var attrs = e.CloneAttrs();
                attrs["viewId"] = target.Id;
                if (Dimensions.IsLinear(e) && DrawingOf(source) is { } sd)
                {
                    // Each point as drawn now, but one held on a wall's centre line where it was put: on a site plan, which cuts
                    // nothing, a click on a wall's face holds on its axis, and the face is what the floor plan should hold on.
                    var (now, _) = Dimensions.Points(m, "plan", e, sd);
                    var pts = Dimensions.Stations(e).Select((s, i) => s.Ref is { Kind: "axis" } ? s.P : now[i]).ToList();
                    var u = pts.Count > 1 && (pts[^1] - pts[0]).Length > 1e-9 ? (pts[^1] - pts[0]).Normalized() : (Vec2?)null;
                    Dimensions.Write(attrs, pts.Select(p => (p, targetDrawing == null ? null : Dimensions.Associate(m, "plan", targetDrawing, p, tolerance, u))).ToList());
                }
                if (copy)
                {
                    var made = new Entity(ctx.NewId(), IfcClass.Annotation, e.Name, attrs, e.PredefinedType);
                    ctx.Add(made);
                    foreach (var rel in m.RelationsOf(e.Id).Where(x => x.Related.Contains(e.Id))) ctx.Relate(rel.Class, rel.Relating, made.Id);
                    ids.Add((JsonNode)made.Id);
                }
                else
                {
                    ctx.Replace(e.With(attrs: attrs));
                    ids.Add((JsonNode)e.Id);
                }
            }
            return new JsonObject { ["ids"] = ids };
        });

        // A driving dimension: typing a segment's value moves what it measures (and, in a string, what follows).
        r.Command("setDimensionValue", "Dimension value", (ctx, a) =>
        {
            var dim = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "DIMENSION" } d ? d : throw new CommandException("Not a dimension.");
            var value = Json.Number(a["value"]) ?? throw new CommandException("Which value?");
            if (value <= 0) throw new CommandException("A dimension's value must be positive.");
            if (DimensionKinds.IsKind(dim)) { DimensionKinds.Drive(ctx, dim, value); return null; }
            var view = Views.Find(ctx.Model, dim.Str("viewId") ?? "") ?? throw new CommandException("The dimension's view is gone.");
            var (drawing, spec, problem) = Views.Generate(ctx.Query, view);
            if (drawing == null || spec == null) throw new CommandException(problem ?? "The view cannot be drawn.");
            // move (forum topic 404, decision 4947): the element selected, whose end alone moves.
            Dimensions.Drive(ctx, dim, drawing, spec.Kind, value, (int)(Json.Number(a["segment"]) ?? 0), (string?)a["move"] is { Length: > 0 } mv ? mv : null);
            return null;
        });

        // EQ (in-app report #321, Revit's equality): {id, on}. On: the string's ends stay and what its points between hold on moves
        // along it so its segments are equal, each then written "EQ" while they stay equal (a value given to a segment stays its
        // own); off: the values again, nothing moves. One undo step. Nothing keeps them equal afterwards: moved apart, the
        // values come back, and EQ again spaces them anew.
        r.Command("setDimensionEq", "Dimension EQ", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var on = a["on"] is not JsonValue ov || !ov.TryGetValue<bool>(out var o) || o;
            if (!on)
            {
                var attrs = dim.CloneAttrs();
                attrs.Remove(Dimensions.EqAttr);
                ctx.Replace(dim.With(attrs: attrs));
                return null;
            }
            var view = View(ctx.Model, dim);
            var (drawing, spec, problem) = Views.Generate(ctx.Query, view);
            if (drawing == null || spec == null) throw new CommandException(problem ?? "The view cannot be drawn.");
            Dimensions.Equalize(ctx, dim, drawing, spec.Kind);
            return null;
        });

        // The text written over a segment instead of its measure (empty: the measure again); with <> or {value} in it, the
        // measure goes there, so a prefix or a suffix keeps the value live (forum topic 415).
        r.Command("setDimensionText", "Dimension text", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var st = Dimensions.Stations(dim);
            var texts = Dimensions.TextsOf(dim.Attrs, st.Count - 1);
            var i = a["segment"] == null ? 0 : Json.Number(a["segment"]) is { } sg && sg >= 0 && sg < texts.Count ? (int)sg : throw new CommandException("The dimension has no such segment.");
            texts[i] = ((string?)a["text"])?.Trim() is { Length: > 0 } t ? t : null;
            Save(ctx, dim, st, texts);
            return null;
        });

        // How segments of a string are drawn (forum topic 415, decision 1780): {id, segment | segments, hide?, line?, arrows?}.
        // hide: the segment left out of the drawing (its value, its piece of line, the ticks and extension lines no other
        // segment needs), the string one object still; line: "first", "second" or "both" halves of its dimension line left
        // out, its value kept ("" or null: whole); arrows: "inside" or "outside" its extension lines ("" or null: as the
        // style's arrow fit). What is not given stays; one undo step. A string keeps one segment drawn.
        r.Command("setDimensionSegment", "Dimension segment", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var n = Dimensions.Stations(dim).Count - 1;
            var which = a["segments"] is JsonArray sa ? sa.Select(x => Json.Number(x)).ToList() : [a["segment"] == null ? 0 : Json.Number(a["segment"])];
            if (which.Count == 0 || which.Any(x => x is not { } v || v < 0 || v >= n || v != Math.Floor(v))) throw new CommandException($"The dimension has segments 0 to {n - 1}.");
            var looks = DimensionSegments.Of(dim.Attrs, n);
            static string? Choice(string? v, string key, string[] choices) =>
                v is { Length: > 0 } ? choices.Contains(v) ? v : throw new CommandException($"{key} is one of {string.Join(", ", choices)}, or empty.") : null;
            var (line, arrows) = ((string?)a["line"], (string?)a["arrows"]);
            foreach (var i in which.Select(x => (int)x!.Value).Distinct())
            {
                var l = looks[i] ?? new SegLook();
                if (a["hide"] is JsonValue hv && hv.TryGetValue<bool>(out var hide)) l = l with { Hide = hide };
                if (a.ContainsKey("line")) l = l with { Line = Choice(line, "line", SegLook.LineChoices) };
                if (a.ContainsKey("arrows")) l = l with { Arrows = Choice(arrows, "arrows", SegLook.ArrowChoices) };
                looks[i] = l.IsPlain ? null : l;
            }
            if (looks.All(l => l?.Hide == true)) throw new CommandException("A dimension keeps one segment drawn: delete it instead.");
            var attrs = dim.CloneAttrs();
            DimensionSegments.Write(attrs, looks);
            ctx.Replace(dim.With(attrs: attrs));
            return null;
        });

        // A segment's value moved by hand, to stand clear of its neighbours (by: plan metres, added to where it stands; reset: back on its line).
        r.Command("moveDimensionText", "Move dimension text", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var st = Dimensions.Stations(dim);
            var offsets = Dimensions.OffsetsOf(dim.Attrs, st.Count - 1);
            var i = a["segment"] == null ? 0 : Json.Number(a["segment"]) is { } sg && sg >= 0 && sg < offsets.Count ? (int)sg : throw new CommandException("The dimension has no such segment.");
            if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) offsets[i] = null;
            else offsets[i] = (offsets[i] ?? default) + P(a["by"]);
            var attrs = dim.CloneAttrs();
            Dimensions.WriteOffsets(attrs, offsets);
            ctx.Replace(dim.With(attrs: attrs));
            return null;
        });

        // A string's point moved: it holds on what it lands on.
        r.Command("moveDimensionPoint", "Move dimension point", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var st = Current(ctx.Query, dim);
            var i = Index(a, st.Count);
            var p = P(a["point"]);
            st[i] = (p, Associator(ctx, View(ctx.Model, dim), Dimensions.Along(dim.Attrs, st[0].P, st[^1].P))(p));
            Save(ctx, dim, st, Dimensions.TextsOf(dim.Attrs, st.Count - 1));
            return null;
        });

        // Points put into a string: before the point at `index` (0: before the first; the count: after the last), or,
        // without one, each where it falls along the dimension line, as ArchiCAD inserts a point (one beyond an end: the new end).
        r.Command("insertDimensionPoint", "Add dimension point", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var st = Current(ctx.Query, dim);
            var texts = Dimensions.TextsOf(dim.Attrs, st.Count - 1);
            var offsets = Dimensions.OffsetsOf(dim.Attrs, st.Count - 1);
            var looks = DimensionSegments.Of(dim.Attrs, st.Count - 1);
            var u = Dimensions.Along(dim.Attrs, st[0].P, st[^1].P);
            var hold = Associator(ctx, View(ctx.Model, dim), u);
            var pts = a["points"] is JsonArray pa ? pa.Select(P).ToList() : [P(a["point"])];
            var added = new JsonArray();
            foreach (var p in pts)
            {
                int i;
                if (a["index"] != null)
                    i = Json.Number(a["index"]) is { } ix && ix >= 0 && ix <= st.Count ? (int)ix : throw new CommandException("Where in the string?");
                else
                {
                    if (u is not { } dir) throw new CommandException("The dimension has no direction.");
                    var t = st.Select(s => Vec2.Dot(s.P - st[0].P, dir)).ToList();
                    var tp = Vec2.Dot(p - st[0].P, dir);
                    // A point the string measures already is not doubled.
                    if (t.Any(x => Math.Abs(x - tp) < 1e-4)) continue;
                    // The string runs one way along the line (first to last); the point goes where it falls in it.
                    var sign = t[^1] >= t[0] ? 1 : -1;
                    i = 0;
                    while (i < st.Count && sign * t[i] < sign * tp) i++;
                }
                var r = hold(p);
                st.Insert(i, (p, r));
                // The segment split in two measures anew; one added at an end has no text of its own.
                if (i == 0) { texts.Insert(0, null); offsets.Insert(0, null); }
                else if (i == st.Count - 1) { texts.Add(null); offsets.Add(null); }
                else { texts.RemoveAt(i - 1); texts.InsertRange(i - 1, [null, null]); offsets.RemoveAt(i - 1); offsets.InsertRange(i - 1, [null, null]); }
                DimensionSegments.Insert(looks, i, st.Count);
                added.Add((JsonNode)(r != null));
                // A point the user took out of a generated string, put back (forum topic 413).
                if (DimensionGroups.IsGenerated(dim) && dim.Attrs[DimensionGroups.OutKey] is JsonArray) { var ga = dim.CloneAttrs(); DimensionGroups.PutBack(ga, r); dim = dim.With(attrs: ga); }
            }
            if (added.Count == 0) throw new CommandException("The string measures that point already.");
            // An aligned string measures from its first point to its last: a new end off that line keeps the direction it had.
            if (dim.Attrs["dir"] is not JsonArray && u is { } keep && Dimensions.Along(dim.Attrs, st[0].P, st[^1].P) is { } now && Math.Abs(Vec2.Cross(keep, now)) > 1e-9)
            {
                var attrs = dim.CloneAttrs();
                attrs["dir"] = J(keep);
                dim = dim.With(attrs: attrs);
            }
            Save(ctx, dim, st, texts, offsets, looks);
            return new JsonObject { ["associated"] = added };
        });

        // A point taken out of a string; a dimension keeps two.
        r.Command("removeDimensionPoint", "Remove dimension point", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var st = Current(ctx.Query, dim);
            var i = Index(a, st.Count);
            if (st.Count <= 2) throw new CommandException("A dimension keeps two points at least.");
            // A generated string's point taken out stays out when its group is made again (forum topic 413, D4).
            if (DimensionGroups.IsGenerated(dim)) { var ga = dim.CloneAttrs(); DimensionGroups.TookOut(ga, st[i].Ref); dim = dim.With(attrs: ga); }
            var texts = Dimensions.TextsOf(dim.Attrs, st.Count - 1);
            var offsets = Dimensions.OffsetsOf(dim.Attrs, st.Count - 1);
            var looks = DimensionSegments.Of(dim.Attrs, st.Count - 1);
            DimensionSegments.Remove(looks, i, st.Count - 1);
            // A string keeps one segment drawn.
            if (looks.All(l => l?.Hide == true)) looks[0] = null;
            st.RemoveAt(i);
            if (i == 0) { texts.RemoveAt(0); offsets.RemoveAt(0); }
            else if (i == texts.Count) { texts.RemoveAt(texts.Count - 1); offsets.RemoveAt(offsets.Count - 1); }
            else { texts.RemoveAt(i); texts[i - 1] = null; offsets.RemoveAt(i); offsets[i - 1] = null; }
            Save(ctx, dim, st, texts, offsets, looks);
            return null;
        });

        // A string as single dimensions, one per segment (the first keeps the string's id).
        r.Command("splitDimension", "Split dimension", (ctx, a) =>
        {
            var dim = Linear(ctx.Model, a);
            var parts = DimensionStrings.Split(dim);
            var ids = new JsonArray(dim.Id);
            if (parts.Count < 2) return new JsonObject { ["ids"] = ids };
            ctx.Replace(dim.With(attrs: parts[0]));
            var rels = ctx.Model.RelationsOf(dim.Id).Where(x => x.Related.Contains(dim.Id)).ToList();
            foreach (var attrs in parts.Skip(1))
            {
                var e = new Entity(ctx.NewId(), IfcClass.Annotation, dim.Name, attrs, "DIMENSION");
                ctx.Add(e);
                foreach (var rel in rels) ctx.Relate(rel.Class, rel.Relating, e.Id);
                ids.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = ids };
        });

        // Dimensions on one dimension line, along one direction, each going on from where another ends: one string (the first's id).
        r.Command("joinDimensions", "Join dimensions", (ctx, a) =>
        {
            var dims = (a["ids"] as JsonArray)?.Select(x => ctx.Model.Get((string?)x ?? "")).Where(Dimensions.IsLinear).Cast<Entity>().DistinctBy(x => x.Id).ToList() ?? [];
            if (dims.Count < 2) throw new CommandException("Select two dimensions or more to join.");
            var attrs = DimensionStrings.Joined(dims.Select(DimensionStrings.PieceOf).ToList(), 1e-4)
                ?? throw new CommandException("These dimensions do not go on from one another on one dimension line.");
            ctx.Replace(dims[0].With(attrs: attrs));
            foreach (var d in dims.Skip(1)) ctx.Remove(d.Id);
            return new JsonObject { ["id"] = dims[0].Id };
        });

        // Dimensions that lost their element let go of it: they measure where they are drawn.
        r.Command("freeDimensions", "Free dimensions", (ctx, a) =>
        {
            var ids = (a["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? Orphans(ctx.Query, (string?)a["viewId"]);
            var freed = 0;
            foreach (var id in ids)
            {
                if (ctx.Model.Get(id) is not { } dim) continue;
                // A spot level that lost its element (forum topic 364): it writes its storey's level again.
                if (dim.Str("dimKind") == "level" && dim.Str(DimensionKinds.HostKey) != null && DimensionKinds.Measure(null, ctx.Model, dim, ctx.Services, "plan").Orphan)
                {
                    var own = dim.CloneAttrs();
                    own.Remove(DimensionKinds.HostKey);
                    ctx.Replace(dim.With(attrs: own));
                    freed++;
                    continue;
                }
                // A slope tag that lost its element (decision 1187): it measures its own line again, holding on nothing.
                if (dim.Str("dimKind") == "slope" && dim.Str(DimensionKinds.HostKey) != null && DimensionKinds.Measure(null, ctx.Model, dim, ctx.Services, "plan").Orphan)
                {
                    var own = dim.CloneAttrs();
                    own[DimensionKinds.HostKey] = false;
                    ctx.Replace(dim.With(attrs: own));
                    freed++;
                    continue;
                }
                if (!Dimensions.IsLinear(dim)) continue;
                var view = Views.Find(ctx.Model, dim.Str("viewId") ?? "");
                var (drawing, spec, _) = view == null ? (null, null, null) : Views.Generate(ctx.Query, view);
                var st = Dimensions.Stations(dim);
                for (var i = 0; i < st.Count; i++)
                    if (st[i].Ref is { } r && (drawing == null || spec == null || Dimensions.Resolve(ctx.Model, spec.Kind, drawing, r) == null)) { st[i] = (st[i].P, null); freed++; }
                var attrs = dim.CloneAttrs();
                Dimensions.Write(attrs, st);
                ctx.Replace(dim.With(attrs: attrs));
            }
            return new JsonObject { ["freed"] = freed };
        });

        r.Query("drafting.orphans", (q, a) => new JsonArray(Orphans(q, (string?)a["viewId"]).Select(x => (JsonNode)x).ToArray()));

        // What a dimension measures now (for editing its value): each segment's value, and the one asked for (by
        // `segment`, or the one nearest `at`), whether it drives (an end of it holds on something).
        r.Query("drafting.dimension", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { Class: IfcClass.Annotation, PredefinedType: "DIMENSION" } dim || Views.Find(q.Model, dim.Str("viewId") ?? "") is not { } view) return null;
            if (DimensionKinds.IsKind(dim))
            {
                var (v, lost) = DimensionKinds.Measure(null, q.Model, dim, q.Services, view.Str("kind") ?? "plan");
                var info = new JsonObject { ["value"] = double.IsInfinity(v) ? null : v, ["orphan"] = lost, ["driving"] = (dim.Str("dimKind") is "radial" or "diameter" && dim.Str("shape") != null) || (dim.Str("dimKind") == "angular" && dim.Attrs["holds"] != null), ["kind"] = dim.Str("dimKind") };
                // An angle held on two elements: where it stands now (its vertex and its arc's middle, for the padlock) and whether it is locked (decision 739).
                if (dim.Str("dimKind") == "angular" && dim.Attrs["holds"] != null)
                {
                    info["locked"] = AngleLocks.IsLocked(dim);
                    if (DimensionKinds.Held(q.Model, dim) is { } held) (info["vertex"], info["at"]) = (J(held.C), J(held.At));
                }
                // A spot level on an element (forum topic 364): which one, by its name.
                if (dim.Str(DimensionKinds.HostKey) is { } hid) info["host"] = new JsonObject { ["id"] = hid, ["name"] = q.Model.Get(hid)?.Name };
                // What it stands on and the mark it is drawn with (decision 1123), and how much a reading of the structure takes off (its element's layers over the core).
                if (dim.Str("dimKind") == "level")
                {
                    info["reads"] = DimensionKinds.StandsOn(q.Model, dim);
                    info["mark"] = DimensionKinds.MarkOf(DraftingResources.Book(q.Model), q.Model, dim);
                    if (dim.Str(DimensionKinds.HostKey) is { } h2 && q.Model.Get(h2) is { } host) info["finishOver"] = DimensionKinds.FinishOver(q.Model, host);
                }
                return info;
            }
            var (drawing, spec, _) = Views.Generate(q, view);
            if (drawing == null || spec == null) return null;
            var (pts, orphan) = Dimensions.Points(q.Model, spec.Kind, dim, drawing);
            var values = Dimensions.Values(dim, pts);
            if (values.Count == 0) return null;
            var segment = Json.Number(a["segment"]) is { } sg ? Math.Clamp((int)sg, 0, values.Count - 1)
                : a["at"] is JsonArray && Dimensions.Lay(dim, pts) is { } lay ? Dimensions.SegmentAt(lay, P(a["at"])) : 0;
            var stations = Dimensions.Stations(dim);
            var refs = stations.Select(s => s.Ref).ToList();
            // Who moves when the value is typed, with the element selected (move) or not, and why it cannot (forum topic 404, decision 4947).
            var plan = Dimensions.PlanDrive(q.Model, stations, segment, (string?)a["move"] is { Length: > 0 } mv ? mv : null);
            JsonNode Named(DimEndRef r) { var (id, name) = Dimensions.Shown(q.Model, r); return new JsonObject { ["id"] = id, ["name"] = name }; }
            return new JsonObject
            {
                ["ends"] = new JsonArray(refs.Select(r => r == null ? null : (JsonNode)new JsonArray(Dimensions.EndIds(q.Model, r).Select(x => (JsonNode)x).ToArray())).ToArray()),
                ["moves"] = new JsonArray(plan.Movers.GroupBy(r => Dimensions.Shown(q.Model, r).Id).Select(g => Named(g.First())).ToArray()),
                ["stays"] = plan.Stays is { } st ? new JsonArray(Named(st)) : new JsonArray(),
                ["refused"] = plan.Refused,
                ["value"] = values[segment], ["values"] = new JsonArray(values.Select(v => (JsonNode)v).ToArray()), ["segment"] = segment, ["segments"] = values.Count,
                ["orphan"] = orphan, ["driving"] = refs[segment] != null || refs[segment + 1] != null,
                ["drives"] = new JsonArray(values.Select((_, i) => (JsonNode)(refs[i] != null || refs[i + 1] != null)).ToArray()),
                // Its points where the view draws them now (each on what it holds on), and what each holds on (null: a free point).
                ["points"] = new JsonArray(pts.Select(p => (JsonNode)J(p)).ToArray()),
                ["holds"] = new JsonArray(refs.Select(r => (JsonNode?)(r == null ? null : JsonValue.Create(r.Kind))).ToArray()),
                // Its group (forum topic 415, D3): its place in it and its distance (the first's from the reference, another's from the chain before).
                ["group"] = DimensionGroups.Info(q.Model, dim, d => d.Id == dim.Id ? pts : Dimensions.Points(q.Model, spec.Kind, d, drawing).Pts),
            };
        });

        r.Command("moveDimension", "Move dimension", (ctx, a) =>
        {
            var dim = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "DIMENSION" } d ? d : throw new CommandException("Not a dimension.");
            var attrs = dim.CloneAttrs();
            attrs["at"] = J(P(a["at"]));
            ctx.Replace(dim.With(attrs: attrs));
            return null;
        });

        // Draw order (report #44, decision 339): {ids, move: front|forward|backward|back|behind|above|under, refs? (for above and
        // under)}: drafted elements on their views brought to the front, a step forward past what they overlap, a step back,
        // to the back of the drafting (over the model) or behind the model; each view's stack numbered again, one undo step.
        r.Command("drawOrder", "Draw order", (ctx, a) =>
        {
            var m = ctx.Model;
            var move = (string?)a["move"] ?? throw new CommandException($"How? One of {string.Join(", ", DrawOrder.Moves)}.");
            if (!DrawOrder.Moves.Contains(move)) throw new CommandException($"An order is one of {string.Join(", ", DrawOrder.Moves)}.");
            var items = Args.Ids(a).Select(id => m.Get(id)).OfType<Entity>().Where(e => e.Class == IfcClass.Annotation && e.Str("viewId") != null).ToList();
            if (items.Count == 0) throw new CommandException("Select drafted elements on a view: lines, hatches, texts, dimensions, tags.");
            var refs = a["refs"] is JsonArray ra ? ra.Select(x => (string?)x).OfType<string>().ToList() : null;
            var changed = 0;
            foreach (var g in items.GroupBy(e => e.Str("viewId")!))
            {
                var view = Views.Find(m, g.Key) ?? throw new CommandException("A drafted element has lost its view.");
                var boxes = move is "forward" or "backward" ? Boxes(ctx.Query, view) : null;
                changed += DrawOrder.Apply(ctx, view.Id, g.Select(e => e.Id).ToList(), move, refs, boxes);
            }
            return new JsonObject { ["changed"] = changed };
        });

        r.Command("addText", "Text", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("A text is written on a view.");
            if (Views.Find(ctx.Model, viewId) == null) throw new CommandException("There is no such view.");
            var attrs = new JsonObject { ["viewId"] = viewId, ["at"] = J(P(a["at"])), ["angle"] = Json.Number(a["angle"]) ?? 0 };
            // Its words, and their formatting when given (forum topic 409): paragraphs of runs, `text` their plain words.
            var body = RichText.Write(attrs, (string?)a["text"], a["rich"]);
            if (Json.Number(a["width"]) is { } w && w > 0) attrs["width"] = w;
            // Its style, else the project's for new texts ("★ Use for new", audit P13), else none (Standard).
            var textStyle = (string?)a["textStyle"] ?? ToolDefaults.Style(ctx.Model, "textStyle");
            if (textStyle is { } ts) attrs["textStyle"] = ts;
            // Its own height on the paper (mm, decision 271), over its style's.
            if (Json.Number(a["textHeight"]) is { } th) attrs["textHeight"] = th > 0 && th <= 500 ? th : throw new CommandException("A text's height is more than 0 and at most 500 mm on paper.");
            // Laid between its point and a second one (in-app report #249, TEXT's Align and Fit): turned along them, its height worked out.
            if (a["to"] is JsonArray)
            {
                var view = Views.Find(ctx.Model, viewId)!;
                var fit = (string?)a["between"] == "fit";
                var (at, angle, height, align) = Texts.Between(DraftingResources.Book(ctx.Model), textStyle, body, view.NumOrNull("scale") ?? 100, P(a["at"]), P(a["to"]), fit, Json.Number(a["textHeight"]));
                attrs["at"] = J(at);
                attrs["angle"] = Math.Round(angle, 6);
                attrs["textHeight"] = height;
                if (align != null) attrs["align"] = align;
            }
            // Its anchor and box (GitHub issue 95), as the tool's options set them.
            if ((string?)a["anchor"] is { } an) attrs["anchor"] = Texts.Anchors.Contains(an) ? an : throw new CommandException($"An anchor is one of {string.Join(", ", Texts.Anchors)}.");
            if ((string?)a["align"] is { } al) attrs["align"] = Texts.Alignments.Contains(al) ? al : throw new CommandException($"An alignment is one of {string.Join(", ", Texts.Alignments)}.");
            // A leader note (decision 620): the arrow's point, then any bends, to the text.
            if (a["leader"] is JsonArray la && la.Count > 0) attrs["leader"] = new JsonArray([.. la.Select(x => (JsonNode)J(P(x)))]);
            // Its own leader end over its text style's (forum topic 560, decision 3870).
            if ((string?)a["leaderEnd"] is { } le) attrs["leaderEnd"] = Standards.LeaderEnds.Contains(le) ? le : throw new CommandException($"A leader ends in one of {string.Join(", ", Standards.LeaderEnds)}.");
            var t = new Entity(ctx.NewId(), IfcClass.Annotation, Texts.NameOf(body), attrs, "TEXT");
            ctx.Add(t);
            return new JsonObject { ["id"] = t.Id };
        });

        // A note's leader point moved by its grip (audit §16 leftovers): {id, index (0: the arrow's tip, then its bends), at} → null, one undo step.
        r.Command("moveLeaderPoint", "Move leader", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "TEXT" } x ? x : throw new CommandException("Not a text.");
            var leader = Texts.Leader(t);
            if (leader.Count == 0) throw new CommandException("The text has no leader.");
            var k = Json.Number(a["index"]) is { } n && n >= 0 && n < leader.Count && n == Math.Floor(n) ? (int)n : throw new CommandException($"Which point of the leader? It has {leader.Count}, from 0 (its arrow's tip).");
            leader[k] = P(a["at"]);
            var attrs = t.CloneAttrs();
            attrs["leader"] = new JsonArray([.. leader.Select(p => (JsonNode)J(p))]);
            ctx.Replace(t.With(attrs: attrs));
            return null;
        });
    }

    /// <summary>On a saved 3D view's drawing (decision 1197): its tags alone (a material tag, a text tag), in the drawing's coordinates.</summary>
    public IEnumerable<ViewMark> Marks3d(ViewContext c) => Tags.Marks(c);

    public IEnumerable<ViewMark> Marks(ViewContext c) => Cad.ViewImages.Marks(c).Concat(Cad.Drafts.Marks(c)).Concat(Grids.Marks(c)).Concat(Dimensions.Marks(c)).Concat(PartDimensions.Marks(c)).Concat(DimensionKinds.Marks(c)).Concat(Texts.Marks(c)).Concat(TableCommands.Marks(c)).Concat(Cad.SymbolInstances.Marks(c)).Concat(Tags.Marks(c));

    /// <summary>What each drafted element covers in a view, from what it draws there (its lines, fills and texts' anchors).</summary>
    static Dictionary<string, (Vec2 Min, Vec2 Max)> Boxes(IQueryContext q, Entity view)
    {
        var o = new Dictionary<string, (Vec2 Min, Vec2 Max)>();
        void Add(string id, Vec2 p) => o[id] = o.TryGetValue(id, out var b) ? (new Vec2(Math.Min(b.Min.X, p.X), Math.Min(b.Min.Y, p.Y)), new Vec2(Math.Max(b.Max.X, p.X), Math.Max(b.Max.Y, p.Y))) : (p, p);
        var mm = (view.NumOrNull("scale") ?? 100) / 1000;
        foreach (var mk in Views.Render(q, view, withMarks: false).Marks)
        {
            if (mk.Owner is not { } id) continue;
            foreach (var l in mk.Lines) { Add(id, l.A); Add(id, l.B); }
            foreach (var (loops, _) in mk.Fills) foreach (var loop in loops) foreach (var p in loop) Add(id, p);
            foreach (var (t, _) in mk.Texts) { var w = TextMeasure.Width(t.Text, t.Height, t.Font, t.Bold, t.Italic) * mm; Add(id, t.At - new Vec2(w, 0)); Add(id, t.At + new Vec2(w, t.Height * mm)); }
            foreach (var img in mk.Images) foreach (var p in img.Corners) Add(id, p);
        }
        return o;
    }

    /// <summary>A grid given the axis style a command names (<c>axisStyle</c>: one of the project's; "" or null: back to the default); unchanged without one.</summary>
    static Entity WithStyle(ICommandContext ctx, Entity grid, JsonObject a)
    {
        if (!a.ContainsKey("axisStyle")) return grid;
        var attrs = grid.CloneAttrs();
        if ((string?)a["axisStyle"] is { Length: > 0 } id)
        {
            var book = DraftingResources.Book(ctx.Model);
            if (!book.AxisStyles.Any(s => s.Id == id)) throw new CommandException($"The project has no axis style „{id}”.");
            attrs["axisStyle"] = id;
        }
        else attrs.Remove("axisStyle");
        var styled = grid.With(attrs: attrs);
        ctx.Replace(styled);
        return styled;
    }

    static void Write(ICommandContext ctx, Entity grid, List<Axis> axes)
    {
        var attrs = grid.CloneAttrs();
        attrs["axes"] = new JsonArray(axes.Select(x => (JsonNode)x.ToJson()).ToArray());
        ctx.Replace(grid.With(attrs: attrs));
    }

    /// <summary>The dimensions on a view (every view when none is named) that lost an element.</summary>
    static List<string> Orphans(IQueryContext q, string? viewId)
    {
        var o = new List<string>();
        foreach (var g in q.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && (viewId == null || x.Str("viewId") == viewId)).GroupBy(x => x.Str("viewId") ?? ""))
        {
            if (Views.Find(q.Model, g.Key) is not { } view) { o.AddRange(g.Select(x => x.Id)); continue; }
            var (drawing, spec, _) = Views.Generate(q, view);
            if (drawing == null || spec == null) continue;
            o.AddRange(g.Where(x => Dimensions.IsLinear(x) && Dimensions.Points(q.Model, spec.Kind, x, drawing).Orphan).Select(x => x.Id));
        }
        return o;
    }

    /// <summary>The dimension string an edit names (<c>id</c>).</summary>
    static Entity Linear(IModelView m, JsonObject a) =>
        m.Get((string?)a["id"] ?? "") is { } d && Dimensions.IsLinear(d) ? d : throw new CommandException("Not a linear or aligned dimension.");

    static Entity View(IModelView m, Entity dim) => Views.Find(m, dim.Str("viewId") ?? "") ?? throw new CommandException("The dimension's view is gone.");

    static int Index(JsonObject a, int count) =>
        Json.Number(a["index"]) is { } ix && ix >= 0 && ix < count ? (int)ix : throw new CommandException("The dimension has no such point.");


    /// <summary>
    /// What a point placed on <paramref name="view"/> holds on: a drafted line's point on the view, an edge the view cuts (as drawn
    /// when the command began), a grid axis, a wall's centre line; null: nothing. With <paramref name="along"/> (the direction the
    /// string measures), of two faces as near (a corner, a T), the one across it: the wall that closes the side, not the wall
    /// measured along (forum topic 432: a point on a T's corner held on the wall it ends on, so typing the value moved nothing).
    /// </summary>
    static Func<Vec2, DimEndRef?> Associator(ICommandContext ctx, Entity view, Vec2? along = null)
    {
        var hold = Holder(ctx, view, along);
        return p => hold(p, null);
    }

    /// <summary>
    /// <see cref="Associator"/>, and a point the Dimension tool says holds on an element (its id: the reference chosen at the
    /// cursor, forum topic 432) held on that element (<see cref="Dimensions.HoldAt"/>), else found as any point is.
    /// </summary>
    static Func<Vec2, string?, DimEndRef?> Holder(ICommandContext ctx, Entity view, Vec2? along = null)
    {
        var (drawing, spec, _) = Views.Generate(ctx.Query, view);
        if (drawing == null || spec == null) return (_, _) => null;
        var tolerance = Tolerance(view);
        // A point on a door's or window's jamb holds on its opening (in-app report #250).
        var openings = spec.Kind == "plan" ? ctx.Services.All<IWallOpenings>().SelectMany(s => s.Openings(ctx.Model)).ToList() : null;
        return (p, element) => (element != null ? Dimensions.HoldAt(ctx.Model, spec.Kind, drawing, element, p, along) : null)
            ?? Dimensions.Associate(ctx.Model, spec.Kind, drawing, p, tolerance, along, viewId: view.Id, openings: openings);
    }

    /// <summary>A plan of any sort (a floor plan, a site or location plan, a ceiling plan): they all share the model's x and y.</summary>
    static bool IsPlan(Entity view) => view.Str("kind") is "plan" or null;

    /// <summary>A storey's floor plan: its first plan view that is not a site view, else the storey's own plan.</summary>
    static Entity FloorPlan(IModelView m, string storey) =>
        m.OfClass(Views.Class).FirstOrDefault(v => v.Str("kind") == "plan" && v.Str("storeyId") == storey && SitePlans.Of(v) == null)
        ?? Views.Find(m, "plan:" + storey)!;

    /// <summary>How near (m) a dimension's point must be to an edge to hold on it: 1 mm on the paper, at least 1 cm.</summary>
    static double Tolerance(Entity view) => Math.Max(0.01, 1.0 * (view.NumOrNull("scale") ?? 100) / 1000);

    /// <summary>A string's points where they are drawn now (each on what it holds on; one that lost it where it was), with what they hold on.</summary>
    static List<(Vec2 P, DimEndRef? Ref)> Current(IQueryContext q, Entity dim)
    {
        var st = Dimensions.Stations(dim);
        if (Views.Find(q.Model, dim.Str("viewId") ?? "") is not { } view) return st;
        var (drawing, spec, _) = Views.Generate(q, view);
        if (drawing == null || spec == null) return st;
        return st.Select(s => s.Ref != null && Dimensions.Resolve(q.Model, spec.Kind, drawing, s.Ref, s.P) is { } p ? (p, s.Ref) : s).ToList();
    }

    static void Save(ICommandContext ctx, Entity dim, List<(Vec2 P, DimEndRef? Ref)> stations, List<string?> texts, List<Vec2?>? offsets = null, List<SegLook?>? looks = null)
    {
        var attrs = dim.CloneAttrs();
        Dimensions.Write(attrs, stations, texts);
        if (offsets != null) Dimensions.WriteOffsets(attrs, offsets);
        if (looks != null) DimensionSegments.Write(attrs, looks);
        ctx.Replace(dim.With(attrs: attrs));
    }

    /// <summary>Points on the end of a string (the first not doubled when it is the string's last); whether each new one holds on something.</summary>
    static JsonArray Extend(ICommandContext ctx, Entity dim, List<Vec2> pts)
    {
        var st = Current(ctx.Query, dim);
        var texts = Dimensions.TextsOf(dim.Attrs, st.Count - 1);
        var stored = Dimensions.Stations(dim)[^1].P;
        var hold = Associator(ctx, View(ctx.Model, dim), Dimensions.Along(dim.Attrs, st[0].P, pts.Count > 0 ? pts[^1] : st[^1].P));
        var added = new JsonArray();
        foreach (var p in pts)
        {
            if ((p - st[^1].P).Length < 1e-4 || (added.Count == 0 && (p - stored).Length < 1e-4)) continue;
            var r = hold(p);
            st.Add((p, r));
            texts.Add(null);
            added.Add((JsonNode)(r != null));
        }
        if (added.Count == 0) throw new CommandException("The string goes on to a point it does not have yet.");
        Save(ctx, dim, st, texts);
        return added;
    }

    static Vec2 P(JsonNode? n) => n is JsonArray a && a.Count >= 2 && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y
        ? new Vec2(x, y) : throw new CommandException("A point is [x, y].");
    static JsonArray J(Vec2 p) => new(p.X, p.Y);
}

/// <summary>
/// One grid axis (selected as grid#tag) moved, turned or mirrored on its own;
/// a copy is a new axis on the same grid, labelled after the last one that
/// runs its way (1, 2, 3 → 4; A, B → C), never a label the grid has.
/// </summary>
sealed class AxisPlacement : IPartPlacement
{
    public string? Transform(ICommandContext ctx, string id, Placement2D t, bool copy)
    {
        if (Grids.ParseAxisId(id) is not var (gridId, tag) || ctx.Model.Get(gridId) is not { Class: IfcClass.Grid } grid) return null;
        var axes = Grids.Axes(grid);
        var i = axes.FindIndex(x => x.Tag == tag);
        if (i < 0) return null;
        var moved = axes[i] with { A = t.Point(axes[i].A), B = t.Point(axes[i].B) };
        if (copy)
        {
            var book = DraftingResources.Book(ctx.Model);
            var newTag = Grids.NextTag(axes, moved.Dir, Grids.StyleOf(book, grid).FirstLabel);
            while (axes.Any(x => x.Tag == newTag)) newTag = Grids.Next(newTag);
            moved = moved with { Tag = newTag };
            axes.Add(moved);
        }
        else axes[i] = moved;
        var attrs = grid.CloneAttrs();
        attrs["axes"] = new JsonArray(axes.Select(x => (JsonNode)x.ToJson()).ToArray());
        ctx.Replace(grid.With(attrs: attrs));
        if (!copy) Pins.FollowAxis(ctx, grid.Id, tag, t);
        return Grids.AxisId(grid.Id, moved.Tag);
    }
}

/// <summary>Deleting one grid axis (selected as grid#tag): the grid goes with its last one.</summary>
sealed class AxisDeletion : IDeletion
{
    public bool Delete(ICommandContext ctx, string id)
    {
        if (Grids.ParseAxisId(id) is not var (gridId, tag) || ctx.Model.Get(gridId) is not { Class: IfcClass.Grid } grid) return false;
        var axes = Grids.Axes(grid);
        if (axes.RemoveAll(x => x.Tag == tag) == 0) return false;
        if (axes.Count == 0) ctx.Remove(grid.Id);
        else
        {
            var attrs = grid.CloneAttrs();
            attrs["axes"] = new JsonArray(axes.Select(x => (JsonNode)x.ToJson()).ToArray());
            ctx.Replace(grid.With(attrs: attrs));
        }
        return true;
    }
}

/// <summary>
/// A drafted line, polyline, arc or circle in a plan, as an array follows it (decision 481): an arc and a circle exactly
/// (a circle from its east point, counter-clockwise), the rest by their points. A shape drawn on a section or an
/// elevation is in that view's coordinates, not in plan: refused.
/// </summary>
sealed class ShapeArrayPaths : IArrayPaths
{
    public ArrayPath? PathOf(IModelView m, Entity e)
    {
        if (e.Class != IfcClass.Annotation || Cad.Drafts.ShapeOf(e) is not { } shape) return null;
        if (e.Str("viewId") is { } viewId && m.Get(viewId) is { } view && (view.Str("kind") ?? "plan") != "plan")
            throw new CommandException($"„{e.Name}” is drawn on a section or an elevation: an array follows a line drawn in a plan.");
        switch (shape)
        {
            case Cad.Arc a:
                return new ArrayPath(a.R * a.Sweep, s => { var t = a.Start + s / a.R; return (a.At(t), new Vec2(-Math.Sin(t), Math.Cos(t))); }, Cad.Geo.Polylines(a)[0]);
            case Cad.Circle c:
                return new ArrayPath(2 * Math.PI * c.R, s => { var t = s / c.R; return (c.C + new Vec2(Math.Cos(t), Math.Sin(t)) * c.R, new Vec2(-Math.Sin(t), Math.Cos(t))); }, Cad.Geo.Polylines(c)[0], Closed: true);
            default:
                return Cad.Geo.Polylines(shape) is { Count: > 0 } lines && SectionPaths.Clean(lines[0]).Count >= 2 ? ArrayPath.Polyline(lines[0]) : null;
        }
    }
}

/// <summary>A drafted line, polyline or arc can be followed by a section (a circle as its polyline).</summary>
sealed class ShapeSectionPaths : ISectionPaths
{
    public FollowedPath? PathOf(IModelView m, Entity e) =>
        e.Class == IfcClass.Annotation && Cad.Drafts.ShapeOf(e) is { } shape && Cad.Geo.Polylines(shape) is { Count: > 0 } lines && lines[0].Count >= 2 ? new FollowedPath(lines[0]) : null;
}

/// <summary>Drafted shapes as graphs read them (decision 534): <see cref="Cad.Drafts.Runs"/>.</summary>
sealed class ShapeDraftedGeometry : IDraftedGeometry
{
    public IReadOnlyList<DraftedRun>? RunsOf(IModelView model, IServices services, Entity element) => Cad.Drafts.Runs(element, model, services);
}
