using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The project's views (part of core): plans of a storey cut at a height with
/// a view range, sections along a line, elevations from a side, each with its
/// scale, hidden lines and graphics overrides. A view is a <c>LapinView</c>
/// entity (not exported to IFC), so it undoes and saves with the model. A
/// storey without a plan of its own still has one: <c>plan:&lt;storey id&gt;</c>.
/// Its drawing is generated on demand from the elements' geometry.
/// </summary>
public static class Views
{
    public const string Class = "LapinView";
    public static readonly string[] Kinds = ["plan", "section", "elevation", "3d", RefPlanes.Kind];
    /// <summary>The disciplines the browser's default sets group by, the first a view's when it names none; a view or sheet may name any other. The product may say others (<see cref="ProductManifest.Disciplines"/>).</summary>
    public static string[] Disciplines { get; private set; } = ["Architecture", "Structure", "MEP"];

    /// <summary>The product's own disciplines, said once by the host that runs it (one product per engine process).</summary>
    public static void UseProduct(ProductManifest product)
    {
        if (product.Disciplines is { Length: > 0 } own) Disciplines = own;
    }
    public static readonly string[] Directions = ["north", "south", "east", "west"];
    public const double DefaultCut = 1.2;

    /// <summary>Hidden lines by kind: shown in plans and sections, left out of elevations; the project's default over that, the view's over both.</summary>
    public static bool ShowsHidden(Entity? project, string kind, string? own)
    {
        if (own is "show" or "hide") return own == "show";
        var p = (string?)project?.Attrs["viewDefaults"]?["hiddenLines"]?[kind];
        if (p is "show" or "hide") return p == "show";
        return kind != "elevation";
    }

    static IReadOnlyList<double> Levels(IModelView m) => Spatial.Storeys(m).Select(s => s.Num("elevation")).ToList();

    /// <summary>A view by id, or the implicit plan of a storey.</summary>
    public static Entity? Find(IModelView m, string id)
    {
        if (m.Get(id) is { Class: Class } v) return v;
        if (id == GraphicsSets.View3d) return GraphicsSets.As3dView(m);
        // A sheet's paper (decision 620): what is drawn on the sheet itself, in paper coordinates.
        if (id.StartsWith(PaperViews.Prefix, StringComparison.Ordinal)) return PaperViews.Find(m, id);
        if (id.StartsWith("plan:", StringComparison.Ordinal) && m.Get(id[5..]) is { Class: IfcClass.BuildingStorey } storey)
            return new Entity(id, Class, storey.Name, new JsonObject { ["kind"] = "plan", ["storeyId"] = storey.Id, ["cutHeight"] = DefaultCut, ["scale"] = DefaultPlanScale(m) });
        return null;
    }

    /// <summary>
    /// A setting kept on a view (its crop, its hidden elements): <paramref name="change"/> made to its attributes, in the command's
    /// step. A level's default plan (<c>plan:&lt;storey&gt;</c>) has no entity to keep it: the level's floor plan view takes it
    /// when there is one, else the default plan is saved as its plan view with it, what was drawn on it going along (decision
    /// 386, as <c>view.setOrientation</c> does). The id of the view that keeps it.
    /// </summary>
    public static string OwnView(ICommandContext ctx, Entity view, Action<JsonObject> change)
    {
        if (ctx.Model.Get(view.Id) is { Class: Class } saved)
        {
            var attrs = saved.CloneAttrs();
            change(attrs);
            ctx.Replace(saved.With(attrs: attrs));
            return saved.Id;
        }
        if (!view.Id.StartsWith(StoreyPlans.Prefix, StringComparison.Ordinal) || view.Str("storeyId") == null) throw new CommandException("That view keeps no settings of its own.");
        // The level's own plan, as it is: the view given may be it as a plan region sees it (another storey, a cut of its own,
        // decision 4784), whose settings are not the plan's.
        var storeyId = view.Id[StoreyPlans.Prefix.Length..];
        if (StoreyPlans.Of(ctx.Model, storeyId) is { } plan) return OwnView(ctx, plan, change);
        var pa = (Find(ctx.Model, view.Id) ?? view).CloneAttrs();
        change(pa);
        var made = new Entity(ctx.NewId(), Class, view.Name, pa);
        ctx.Add(made);
        StoreyPlans.Rehome(ctx, storeyId, made.Id);
        return made.Id;
    }

    /// <summary>A level's default plan's scale: the project's for new plans (Drafting standards → Project, decision 492), else 1:100.</summary>
    static double DefaultPlanScale(IModelView m) => Standards.ViewScale(Spatial.Project(m)?.Attrs["drafting"]?["planScale"]) ?? 100;

    public static ResolvedRange Range(IModelView m, Entity view)
    {
        var storey = m.Get(view.Str("storeyId") ?? "");
        return ViewRanges.Resolve(storey?.Num("elevation") ?? 0, view.NumOrNull("cutHeight") ?? DefaultCut, ViewRange.From(view.Attrs["viewRange"]), Levels(m),
            id => m.Get(id) is { Class: IfcClass.BuildingStorey } s ? s.Num("elevation") : null);
    }

    static (Vec3 Min, Vec3 Max)? Bounds(IEnumerable<DrawPart> parts) => Measure.Bounds(parts.Select(p => p.Solid));

    /// <summary>The view's spec: where it looks from and how deep; null with a reason when it cannot be drawn.</summary>
    public static (ViewSpec? Spec, string? Problem) Spec(IModelView m, Entity view, IReadOnlyList<DrawPart> parts, IServices? services = null)
    {
        var project = Spatial.Project(m);
        var kind = view.Str("kind") ?? "plan";
        var hidden = ShowsHidden(project, kind, view.Str("hiddenLines"));
        switch (kind)
        {
            case "plan":
            {
                if (m.Get(view.Str("storeyId") ?? "") is not { Class: IfcClass.BuildingStorey }) return (null, "The plan's storey is gone.");
                // A site plan: cut over the highest point, so everything is seen from above, and no hidden lines.
                if (SitePlans.Of(view) != null) return (ViewSpec.Plan((Bounds(parts)?.Max.Z ?? 0) + 1, new RangeBands(ViewRanges.Unlimited, 0, null), false), null);
                var r = Range(m, view);
                var bands = ViewRanges.Bands(r);
                // A view style may leave out what lies above the cut (its overhead).
                var up = view.Str("look") == "up";
                if (!up && !ViewStyles.Of(m, view).Overhead) bands = bands with { Above = 0 };
                return (ViewSpec.Plan(r.Cut, bands, hidden, up), null);
            }
            case "section":
            {
                // An element view (decision 579): its plane from the element's own frame, as it is now.
                if (ElementViews.Is(view)) return Seeing(m, view, ElementViews.Spec(m, view, parts, services, hidden));
                // Across an element at a station: the plane perpendicular to its axis, the window round its section.
                if (AcrossSections.Is(view)) return Seeing(m, view, AcrossSections.Spec(m, view, parts, services, hidden));
                // The first piece of its line; a developed section (more pieces) is drawn piece by piece (Generate).
                var (path, _, problem) = SectionPaths.Resolve(m, services, view);
                if (path == null) return (null, problem);
                // Projected (a jogged line's default, report #146): its first cut, whose frame is the whole drawing's.
                var (pieces, spanned) = SectionPaths.Cuts(view, path);
                if (pieces.Count == 0) return (null, "A section needs two different points.");
                return (Seeing(m, view, ViewSpec.Section(pieces[0].A, pieces[0].B, view.NumOrNull("depth") ?? ViewRanges.Unlimited, hidden, spanned)), null);
            }
            case "elevation":
            {
                if (Bounds(parts) is not { } bounds)
                {
                    // An elevation with its own plane draws on it even with nothing to see yet.
                    if (view.NumOrNull("originX") == null) return (null, "There is nothing to see.");
                    bounds = (new Vec3(-1, -1, 0), new Vec3(1, 1, 1));
                }
                var spec = ViewSpec.Elevation(LookOf(view), bounds, hidden, view.NumOrNull("originX"));
                // Its marker moved into the building: it starts seeing at the marker's line and cuts there, as Revit's (decision 460).
                var look = LookOf(view);
                var front = Front(bounds, look);
                var clip = ElevationMarkers.Clip(view, front);
                if (clip is { } c)
                {
                    var f = spec.Frame;
                    var at = f.Origin + f.Dir * (c - (f.Origin.X * look.X + f.Origin.Y * look.Y));
                    spec = spec with { Frame = new ViewFrame(at, f.Right, f.Up, f.Dir), Cut = true };
                }
                // Its depth (decision 721): how far it sees from where it starts seeing (the model's front, or its marker's line moved in).
                var from = (clip ?? front) - (spec.Frame.Origin.X * look.X + spec.Frame.Origin.Y * look.Y);
                if (view.NumOrNull("depth") is { } depth && depth > 0) spec = spec with { Below = from + depth };
                spec = Seeing(m, view, spec, from);
                // As far as its marker's line reaches (decision 456): its extent along its right, from the model's origin.
                if (ElevationMarkers.Extent(view) is var (lo, hi))
                {
                    var o = Vec3.Dot(spec.Frame.Origin, spec.Frame.Right);
                    spec = spec with { Span = (lo - o, hi - o) };
                }
                return (spec, null);
            }
            case RefPlanes.Kind:
                return (RefPlanes.Spec(view, hidden), null);
            case "drafting":
                return (DraftingSpec, null);
        }
        // A saved 3D view drawn from its camera (forum topic 91): a sheet, its PDF and the drawing pane show it.
        if (kind == "3d") return (View3dDrawings.Prepare(m, view, parts, services).Spec, null);
        return (null, $"„{kind}” is not a kind of view.");
    }

    /// <summary>
    /// What a section or an elevation draws beyond its cut (issue #93, decision 721), as its style and its own settings say:
    /// everything up to its depth; the near part, what lies wholly farther than <c>nearDepth</c> from <paramref name="from"/>
    /// (where it starts seeing, along its look from its frame's origin) in the background pen; or only what its plane cuts
    /// (a view that cuts nothing, an elevation outside the building, draws everything).
    /// </summary>
    static ViewSpec Seeing(IModelView m, Entity view, ViewSpec spec, double from = 0)
    {
        var style = ViewStyles.Of(m, view);
        return style.Beyond switch
        {
            "cut" when spec.Cut => spec with { CutOnly = true },
            "near" => spec with { BeyondFrom = from + style.NearDepth },
            _ => spec,
        };
    }

    static (ViewSpec? Spec, string? Problem) Seeing(IModelView m, Entity view, (ViewSpec? Spec, string? Problem) r) =>
        r.Spec is { } s ? (Seeing(m, view, s), r.Problem) : r;

    /// <summary>The plan direction a section or an elevation looks along (a section looks left of its line, drawn from start to end; a developed one, of its first piece); null for a plan or a 3D view.</summary>
    public static Vec2? Look(Entity view)
    {
        switch (view.Str("kind"))
        {
            case "section":
                var pts = SectionPaths.Points(view);
                if (pts.Count < 2) return null;
                var along = pts[1] - pts[0];
                return along.Length < 1e-9 ? null : along.Normalized().Perp;
            case "elevation":
                return LookOf(view);
            default: return null;
        }
    }

    /// <summary>Whether a view takes an orientation (decision 526): a plan (a floor, ceiling, foundation, site or location plan); a section or an elevation looks where its line or side says.</summary>
    public static bool Orientable(Entity view) => (view.Str("kind") ?? "plan") == "plan";

    /// <summary>An underlay's opacity when its plan keeps none: the faded grey drawn before it could be chosen (decision 2300).</summary>
    public const double DefaultUnderlayOpacity = 0.32;
    /// <summary>The faintest an underlay is drawn (5 %).</summary>
    public const double MinUnderlayOpacity = 0.05;

    /// <summary>
    /// How a plan draws its reference level (decisions 2300, 2591): its tint colour (#rrggbb, lower case; null: the drawing in
    /// grey) and its opacity (0.05-1), from its <c>underlayStyle</c>; the default (grey, 32 %) for a plan that keeps none.
    /// </summary>
    public static (string? Color, double Opacity) UnderlayStyleOf(Entity view)
    {
        var s = view.Attrs["underlayStyle"] as JsonObject;
        var color = (string?)(s?["color"] as JsonValue) is { } c ? UnderlayColour(c) : null;
        var opacity = Json.Number(s?["opacity"]) is { } o && double.IsFinite(o) ? Math.Clamp(o, MinUnderlayOpacity, 1) : DefaultUnderlayOpacity;
        return (color, opacity);
    }

    /// <summary>A colour as #rrggbb in lower case; null when it is not one.</summary>
    static string? UnderlayColour(string c) =>
        c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c.ToLowerInvariant() : null;

    /// <summary>
    /// The reference level a command's <c>underlay</c> names, kept by a level's default plan when it is saved as its plan view (the
    /// level its browser chose for it, which the view then shows); null when none is named or the view is a saved one already.
    /// </summary>
    static string? CarriedUnderlay(ICommandContext ctx, Entity view, string? sid) =>
        ctx.Model.Get(view.Id) is null && sid is { Length: > 0 } && sid != view.Str("storeyId")
            ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey).Id : null;

    /// <summary>Whether a plan is shown turned to true north (decision 447; kept with the view since decision 2591): off unless it says so.</summary>
    public static bool TrueNorthUp(Entity view) => view.Attrs["trueNorth"] is JsonValue v && v.TryGetValue<bool>(out var on) && on;

    /// <summary>The value of <c>orientation</c> that follows the UCS's X axis (as AutoCAD's PLAN to the current UCS), as it changes.</summary>
    public const string FollowUcs = "ucs";

    /// <summary>
    /// A plan's orientation (decision 526): the model direction (degrees anticlockwise from +X) it shows horizontal, to the
    /// right, on screen and on paper; 0 when it is not turned (project north up). Its <c>orientation</c> is an angle, or
    /// <see cref="FollowUcs"/>: the UCS's X axis (none: not turned).
    /// </summary>
    /// <summary>Whether a plan nudges its levelled labels apart where they overlap (forum topic 641): with Adjust annotations on, unless switched off (<c>nudgeLabels: false</c>).</summary>
    public static bool NudgesLabels(Entity view) => view.Bool("levelLabels") && (view.Attrs["nudgeLabels"] is not JsonValue v || !v.TryGetValue<bool>(out var on) || on);

    public static double Orientation(IModelView m, Entity view)
    {
        if (!Orientable(view)) return 0;
        var o = view.Attrs["orientation"];
        if (o is JsonValue v && v.TryGetValue<string>(out var s) && s == FollowUcs) return Location.Ucs(m)?.Angle ?? 0;
        return Json.Number(o) ?? 0;
    }

    /// <summary>An orientation as a command gives it ({angle: °} or {ucs: true}; an angle of 0 or null: none), as kept on the view.</summary>
    static JsonNode? OrientationArg(JsonNode? angleArg, JsonNode? ucsArg)
    {
        if (ucsArg is JsonValue uv && uv.TryGetValue<bool>(out var ucs) && ucs) return FollowUcs;
        if (angleArg is null) return null;
        var angle = Json.Number(angleArg) is { } n && double.IsFinite(n) ? n : throw new CommandException("A view's orientation is an angle in degrees.");
        var norm = Math.Round(Turning.Normalize(angle), 9);
        return Math.Abs(norm) < 1e-9 ? null : JsonValue.Create(norm);
    }

    /// <summary>
    /// The plans turned to show true north up stay so when the project's north is corrected: those turned by the angle it had
    /// (<paramref name="was"/>) take the one it has now. Corrected to 0, when north is up the drawing, they keep an orientation of 0 and so follow the next
    /// correction too; a plan as drawn has none, and stays as drawn.
    /// </summary>
    public static void FollowNorth(ICommandContext ctx, double was)
    {
        var now = Turning.Normalize(Location.Base(ctx.Model).NorthAngle ?? 0);
        was = Turning.Normalize(was);
        if (Math.Abs(Turning.Normalize(now - was)) < 1e-9) return;
        foreach (var v in ctx.Model.OfClass(Class).Where(Orientable).ToList())
            if (Json.Number(v.Attrs["orientation"]) is { } o && Math.Abs(Turning.Normalize(o - was)) < 1e-5)
            {
                var attrs = v.CloneAttrs();
                attrs["orientation"] = Math.Round(now, 9);
                ctx.Replace(v.With(attrs: attrs));
            }
    }

    /// <summary>The turn (radians, anticlockwise) a view's drawing takes on screen and on paper: minus its orientation; 0 when it is not turned.</summary>
    public static double Turn(IModelView m, Entity view)
    {
        var a = Turning.Normalize(Orientation(m, view));
        return Math.Abs(a) < 1e-9 ? 0 : -a * Math.PI / 180;
    }

    /// <summary>The nearest the bounds come along a plan direction (the front an elevation sees).</summary>
    static double Front((Vec3 Min, Vec3 Max) b, Vec2 look) =>
        new[] { b.Min.X, b.Max.X }.SelectMany(x => new[] { b.Min.Y, b.Max.Y }.Select(y => x * look.X + y * look.Y)).Min();

    /// <summary>The nearest the model an elevation sees comes along its look (null: nothing to see).</summary>
    internal static double? ModelFront(IQueryContext q, Entity view) =>
        view.Str("kind") == "elevation" && Bounds(Gather(q, view).Parts) is { } b ? Front(b, LookOf(view)) : null;

    /// <summary>The plan direction an elevation looks along.</summary>
    static Vec2 LookOf(Entity view)
    {
        // An elevation drawn along a line of its own (in-app report #319, view.addFreeElevation): it looks across its line.
        if (view.Str("direction") == CustomDirection && Args.TryPoint(view.Attrs["lookAlong"]) is { Length: > 1e-9 } along)
            return along.Normalized();
        return view.Str("direction") switch { "south" => new(0, 1), "east" => new(-1, 0), "west" => new(1, 0), _ => new(0, -1) };
    }

    /// <summary>An elevation that looks along a direction of its own rather than north, south, east or west.</summary>
    public const string CustomDirection = "custom";

    /// <summary>
    /// The plane an elevation's drawing lies on in the model, once it has one (<see cref="FixElevationPlane"/>): standing
    /// across its look, <c>planeDepth</c> along it from the model's origin, facing the viewer; its x measured from
    /// <c>originX</c>, its y the height. Null before: an elevation's drawing then moves with the model's bounds.
    /// </summary>
    public static WorkPlane? ElevationPlane(Entity view)
    {
        if (view.Str("kind") != "elevation" || view.NumOrNull("originX") is not { } ox) return null;
        var d = LookOf(view);
        var dir = new Vec3(d.X, d.Y, 0);
        var right = new Vec3(d.Y, -d.X, 0);
        return new WorkPlane(right * ox + dir * view.Num("planeDepth"), right, Vec3.UnitZ, -dir);
    }

    /// <summary>
    /// Gives an elevation a plane of its own where it is drawn now (its x origin where the model's bounds put it, so
    /// nothing drawn on it moves), its depth at the front of the model, or <paramref name="depth"/>. Returns the view after.
    /// </summary>
    public static Entity FixElevationPlane(ICommandContext ctx, Entity view, double? depth = null)
    {
        if (view.Str("kind") != "elevation") throw new CommandException("Only an elevation takes a sketch plane: a plan, a section and a reference plane have theirs.");
        var attrs = view.CloneAttrs();
        var (ox, dp) = ElevationPlaceNow(ctx.Query, view, depth);
        attrs["originX"] = ox;
        attrs["planeDepth"] = dp;
        var after = view.With(attrs: attrs);
        ctx.Replace(after);
        return after;
    }

    /// <summary>
    /// Where an elevation's plane is, or would be once fixed (<see cref="FixElevationPlane"/>): its x origin where the model's
    /// bounds put it now, its depth at the front of the model, unless the view has them already or <paramref name="depth"/> is given.
    /// </summary>
    static (double OriginX, double Depth) ElevationPlaceNow(IQueryContext q, Entity view, double? depth = null)
    {
        var d = LookOf(view);
        var dir = new Vec3(d.X, d.Y, 0);
        var right = new Vec3(d.Y, -d.X, 0);
        var originX = view.NumOrNull("originX");
        if (originX == null || (depth == null && view.NumOrNull("planeDepth") == null))
        {
            var (parts, _, _, _) = Gather(q, view);
            var bounds = Bounds(parts);
            originX ??= bounds is { } b ? Math.Round(Vec3.Dot(ViewSpec.Elevation(d, b).Frame.Origin, right), 9) : 0;
            // The front of the model as the elevation sees it: the nearest corner of its bounds along the look.
            depth ??= view.NumOrNull("planeDepth") ?? (bounds is { } bb
                ? new[] { bb.Min.X, bb.Max.X }.SelectMany(x => new[] { bb.Min.Y, bb.Max.Y }.Select(y => Vec3.Dot(new Vec3(x, y, 0), dir))).Min()
                : 0);
        }
        return (originX.Value, Math.Round(depth ?? view.Num("planeDepth"), 9));
    }

    /// <summary>
    /// The plane an elevation is drawn on now: its own once fixed, else the one <see cref="FixElevationPlane"/> would give it,
    /// without storing it (what is drafted on it is read where it shows).
    /// </summary>
    public static WorkPlane? ElevationPlaneNow(IQueryContext q, Entity view)
    {
        if (view.Str("kind") != "elevation") return null;
        if (ElevationPlane(view) is { } fixedPlane) return fixedPlane;
        var (ox, dp) = ElevationPlaceNow(q, view);
        var attrs = view.CloneAttrs();
        attrs["originX"] = ox;
        attrs["planeDepth"] = dp;
        return ElevationPlane(view.With(attrs: attrs));
    }

    /// <summary>A reference plane's fields from <c>view.create</c>'s arguments: three <c>points</c>, a <c>point</c> and its <c>normal</c> (a face picked), or a view's plane (<c>fromView</c>) and an <c>offset</c>.</summary>
    static JsonObject PlaneFrom(ICommandContext ctx, JsonObject a)
    {
        static Vec3? V(JsonNode? n) => n is JsonArray { Count: >= 3 } v && Json.Number(v[0]) is { } x && Json.Number(v[1]) is { } y && Json.Number(v[2]) is { } z ? new Vec3(x, y, z) : null;
        if (a["points"] is JsonArray pts)
        {
            var ps = pts.Select(V).ToList();
            if (ps.Count != 3 || ps.Any(p => p == null)) throw new CommandException("A plane through points takes three [x, y, z].");
            return RefPlanes.Through(ps[0]!.Value, ps[1]!.Value, ps[2]!.Value);
        }
        if (V(a["point"]) is { } at)
        {
            var n = V(a["normal"]) ?? throw new CommandException("A plane on a face needs the face's normal [x, y, z].");
            (at, n) = OnNamedFace(ctx.Model, ctx.Services, (string?)a["elementId"], at, n);
            return RefPlanes.OnFace(at, n);
        }
        if ((string?)a["fromView"] is { } vid)
        {
            var v = Find(ctx.Model, vid) ?? throw new CommandException("There is no such view.");
            // An elevation's plane where it is drawn now, fixed or not (decision 3777's one reading, decision 3801).
            var p = PlaneNow(ctx.Query, v) ?? throw new CommandException("That view lies on no plane (a 3D view).");
            return RefPlanes.Offset(p, Json.Number(a["offset"]) ?? 0);
        }
        throw new CommandException("A reference plane is made through three points, on a face (a point and its normal), or from a view's plane.");
    }

    /// <summary>
    /// A point picked on an element's named face, with the triangle's normal: the face's own normal, exactly, and the point put
    /// on the face's plane (a mesh's rounding taken off), so picking the same face twice gives the same plane. Else as given.
    /// </summary>
    public static (Vec3 At, Vec3 Normal) OnNamedFace(IModelView m, IServices services, string? elementId, Vec3 at, Vec3 normal)
    {
        if (elementId == null || m.Get(elementId) is not { } el || ElementFaces.At(ElementFaces.Of(services, el, m), at, normal) is not { IsEdge: false, Curve: false } face) return (at, normal);
        var n = face.Normal.Normalized();
        var off = Vec3.Dot(at - face.Outline[0], n);
        return (Math.Abs(off) < 0.01 ? at - n * off : at, n);
    }

    /// <summary>
    /// The plane a view is drawn on now (decision 3801): <see cref="PlaneOf"/>, and an elevation's where it is drawn even before
    /// its plane is fixed (<see cref="ElevationPlaneNow"/>), so drawing on an elevation never says "no plane". Null for a 3D view.
    /// </summary>
    public static WorkPlane? PlaneNow(IQueryContext q, Entity view, double? atX = null) =>
        PlaneOf(q.Model, q.Services, view, atX) ?? ElevationPlaneNow(q, view);

    /// <summary>
    /// The plane a view's drawing lies on in the model, what is drawn on it stands on: a plan's its storey's level (facing
    /// up), a section's its line's first piece (facing the viewer; <paramref name="atX"/>, a developed section's piece at that
    /// station, its x running on from the station), an elevation's once it has one, a reference plane's. Null for a 3D view.
    /// </summary>
    public static WorkPlane? PlaneOf(IModelView m, IServices? services, Entity view, double? atX = null)
    {
        switch (view.Str("kind") ?? "plan")
        {
            case "plan":
            {
                var storey = m.Get(view.Str("storeyId") ?? "");
                return new WorkPlane(new Vec3(0, 0, storey?.Num("elevation") ?? 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), Vec3.UnitZ);
            }
            case "section":
            {
                var (path, _, _) = SectionPaths.Resolve(m, services, view);
                if (path == null) return null;
                var (pieces, _) = SectionPaths.Cuts(view, path);
                if (pieces.Count == 0) return null;
                var piece = atX is { } x ? pieces.LastOrDefault(p => p.Station <= x + 1e-9) ?? pieces[0] : pieces[0];
                var f = ViewSpec.Section(piece.A, piece.B, 1).Frame;
                return new WorkPlane(f.Origin - f.Right * piece.Station, f.Right, f.Up, -f.Dir);
            }
            case "elevation": return ElevationPlane(view);
            case RefPlanes.Kind: return RefPlanes.Of(view);
            case "drafting": return new WorkPlane(Vec3.Zero, new Vec3(1, 0, 0), new Vec3(0, 1, 0), Vec3.UnitZ);
        }
        return null;
    }

    /// <summary>"name copy", then "name copy 2", "name copy 3"…, the first not taken by an entity of <paramref name="cls"/>.</summary>
    /// <summary>
    /// A copy of a view (view.duplicate): its settings (kind, storey, range, scale, line, graphics, hidden elements, line
    /// edits, discipline); with detailing, its annotations too. The implicit plan of a storey copies as a plan view of its
    /// own; the 3D view as a saved 3D view. The copy, and how many annotations went with it.
    /// </summary>
    public static (Entity Copy, int Annotations) Duplicate(ICommandContext ctx, string id, string? name, string? discipline, bool withDetailing)
    {
        var src = Find(ctx.Model, id) ?? throw new CommandException("There is no such view.");
        var attrs = src.CloneAttrs();
        if (id == GraphicsSets.View3d) attrs["kind"] = "3d";
        // {3D}'s lens alone is no camera of the copy's (decision 5040): the interface sets the camera it shows.
        if (id == GraphicsSets.View3d && !Cameras.HasPose(attrs["camera"] as JsonObject)) attrs.Remove("camera");
        if (discipline is { Length: > 0 }) attrs["discipline"] = discipline;
        var copy = new Entity(ctx.NewId(), Class, name is { Length: > 0 } ? name : CopyName(ctx.Model, src.Name, Class), attrs);
        ctx.Add(copy);
        var annotations = 0;
        // Its north arrows and scale bars go with it always (decision 722: a site plan's are its settings); with detailing, every annotation.
        foreach (var ann in ctx.Model.OfClass(IfcClass.Annotation).Where(x => x.Str("viewId") == id && (withDetailing || x.PredefinedType is DrawingKeys.NorthArrow or DrawingKeys.ScaleBar)).ToList())
            {
                var aa = ann.CloneAttrs();
                aa["viewId"] = copy.Id;
                var ac = new Entity(ctx.NewId(), ann.Class, ann.Name, aa, ann.PredefinedType);
                ctx.Add(ac);
                foreach (var rel in ctx.Model.RelationsOf(ann.Id).Where(x => x.Related.Contains(ann.Id)).ToList()) ctx.Relate(rel.Class, rel.Relating, ac.Id);
                annotations++;
            }
        return (copy, annotations);
    }

    /// <summary>A new drafting view's scale when none is asked for (a detail's).</summary>
    public const double DraftingScale = 20;

    /// <summary>Whether a view is a drafting view of the user's own (decision 3874): drafting, not a reference.</summary>
    public static bool IsDraftingView(Entity v) => v.Class == Class && v.Str("kind") == "drafting" && !ViewReferences.Is(v);

    /// <summary>What was drawn or imported into a drafting view (a reference too) goes with it, in the same step (decision 3874).</summary>
    sealed class DraftingDeletion : IDeletion
    {
        public bool Delete(ICommandContext ctx, string id)
        {
            if (ctx.Model.Get(id) is not { Class: Class } v || v.Str("kind") != "drafting") return false;
            var owned = ctx.Model.OfClass(IfcClass.Annotation).Concat(ctx.Model.OfClass(PaperViews.ViewImageClass))
                .Where(e => e.Str("viewId") == id).Select(e => e.Id).ToList();
            foreach (var e in owned) if (ctx.Model.Get(e) != null) ctx.Remove(e);
            return false;
        }
    }

    /// <summary>The first free "Drafting view N".</summary>
    static string NextDraftingName(IModelView m)
    {
        var taken = m.OfClass(Class).Where(IsDraftingView).Select(v => v.Name).ToHashSet();
        for (var i = 1; ; i++) if (!taken.Contains($"Drafting view {i}")) return $"Drafting view {i}";
    }

    public static string CopyName(IModelView m, string name, string cls)
    {
        var taken = m.OfClass(cls).Select(e => e.Name).ToHashSet();
        var stem = System.Text.RegularExpressions.Regex.Replace(name, @" copy( \d+)?$", "");
        var candidate = stem + " copy";
        for (var n = 2; taken.Contains(candidate); n++) candidate = $"{stem} copy {n}";
        return candidate;
    }

    /// <summary>
    /// A 3D view's section box as a command gives it: {min: [x, y, z], max: [x, y, z], rot?} (metres; rot,
    /// radians, turns the box about the vertical through the world's origin: min and max are in its turned axes).
    /// </summary>
    public static JsonObject SectionBox(JsonNode? n)
    {
        const string Shape = "A section box is {min: [x, y, z], max: [x, y, z], rot}.";
        if (n is not JsonObject o || o["min"] is not JsonArray lo || o["max"] is not JsonArray hi || lo.Count < 3 || hi.Count < 3) throw new CommandException(Shape);
        double At(JsonArray v, int k) => Json.Number(v[k]) is { } d && double.IsFinite(d) ? d : throw new CommandException(Shape);
        var min = new double[3];
        var max = new double[3];
        for (var k = 0; k < 3; k++)
        {
            double p = At(lo, k), q = At(hi, k);
            min[k] = Math.Min(p, q);
            max[k] = Math.Max(Math.Max(p, q), Math.Min(p, q) + 0.05);
        }
        var box = new JsonObject { ["min"] = new JsonArray(min[0], min[1], min[2]), ["max"] = new JsonArray(max[0], max[1], max[2]) };
        if (Json.Number(o["rot"]) is { } rot && double.IsFinite(rot) && Math.Abs(rot) > 1e-9) box["rot"] = Math.IEEERemainder(rot, 2 * Math.PI);
        return box;
    }

    /// <summary>A 3D view's camera as a command gives it: {azimuth, pitch, distance, target: [x, y, z], ortho?, fov? (degrees), aspect?} (radians, metres).</summary>
    /// <summary>A 3D view's surfaces set (decision 1197): lines, the default, stores nothing.</summary>
    static void SetSurfaces(JsonObject attrs, JsonNode? n)
    {
        var mode = View3dDrawings.SurfacesArg(n);
        if (mode == View3dDrawings.Lines) attrs.Remove("surfaces"); else attrs["surfaces"] = mode;
    }

    public static JsonObject Camera(JsonNode? n)
    {
        if (n is not JsonObject o) throw new CommandException("A camera is {azimuth, pitch, distance, target: [x, y, z], ortho}.");
        double Num(string k) => Json.Number(o[k]) ?? throw new CommandException($"The camera needs its {k}.");
        if (o["target"] is not JsonArray t || t.Count < 3) throw new CommandException("The camera needs its target [x, y, z].");
        var camera = new JsonObject
        {
            ["azimuth"] = Num("azimuth"), ["pitch"] = Num("pitch"), ["distance"] = Math.Max(0.01, Num("distance")),
            ["target"] = new JsonArray(Json.Number(t[0]) ?? 0, Json.Number(t[1]) ?? 0, Json.Number(t[2]) ?? 0),
        };
        if (o["ortho"] is JsonValue ov && ov.TryGetValue<bool>(out var ortho)) camera["ortho"] = ortho;
        // Its vertical field of view (degrees) and the window's width over its height: what a perspective drawn on a sheet takes in.
        if (Json.Number(o["fov"]) is { } fov && fov is > 1 and < 179) camera["fov"] = fov;
        if (Json.Number(o["aspect"]) is { } aspect && aspect is > 0.05 and < 20) camera["aspect"] = aspect;
        // Two-point perspective (forum topic 488, decision 3132): kept only when on, so a camera saved without it reads as before.
        if (o["twoPoint"] is JsonValue tv && tv.TryGetValue<bool>(out var twoPoint) && twoPoint) camera["twoPoint"] = true;
        return camera;
    }

    /// <summary>
    /// What a plan shows of the other storeys (as ArchiCAD's "show on
    /// stories"): its own storey's elements only ("home", the default), those
    /// of the storeys listed besides ("some"), or every storey's ("all");
    /// <see cref="Halftone"/>: the other storeys' elements draw grey. What
    /// stands on no storey (the site's) is always shown. A plan view keeps it
    /// in <c>storeys</c>; it is drawn, so it prints on sheets as on screen.
    /// </summary>
    public sealed record StoreyDisplay(string Mode, IReadOnlySet<string> Storeys, bool Halftone)
    {
        public static readonly StoreyDisplay Home = new("home", new HashSet<string>(), false);
        public static readonly string[] Modes = ["home", "some", "all"];

        public static StoreyDisplay Of(Entity view)
        {
            // A site plan shows every storey as it is.
            if (SitePlans.Of(view) != null) return new StoreyDisplay("all", new HashSet<string>(), false);
            if (view.Attrs["storeys"] is not JsonObject o) return Home;
            var mode = (string?)o["mode"] is { } md && Modes.Contains(md) ? md : "home";
            var ids = (o["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
            var halftone = o["halftone"] is JsonValue hv && hv.TryGetValue<bool>(out var h) && h;
            return new StoreyDisplay(mode, ids, halftone);
        }

        public JsonObject ToJson() => new()
        {
            ["mode"] = Mode, ["ids"] = new JsonArray(Storeys.Order(StringComparer.Ordinal).Select(x => (JsonNode)x).ToArray()), ["halftone"] = Halftone,
        };

        /// <summary>How a plan of <paramref name="home"/> shows an element on <paramref name="storey"/> (null: on none): null hidden, false as it is, true halftone.</summary>
        public bool? Shows(string? home, string? storey)
        {
            if (storey == null || storey == home) return false;
            var shown = Mode switch { "all" => true, "some" => Storeys.Contains(storey), _ => false };
            return shown ? Halftone : null;
        }
    }

    /// <summary>
    /// Which storeys a 3D view shows (report #29): every storey ("all", the
    /// default), those listed ("some"), the active storey alone ("active") or
    /// the active storey and those below it ("below", a building cut at a
    /// level). The active storey is the interface's, so the view follows it.
    /// <see cref="Unplaced"/>: what stands on no storey (the site, the terrain,
    /// links) shows too. <see cref="Cut"/>: the model cut above the highest
    /// storey shown, that far over its level (1.20 m: like a plan), or not cut.
    /// A saved 3D view keeps it in <c>storeys</c>; {3D} in the project's <c>view3d</c>.
    /// </summary>
    public sealed record Storeys3d(string Mode, IReadOnlySet<string> Storeys, bool Unplaced, double? Cut)
    {
        public static readonly Storeys3d All = new("all", new HashSet<string>(), true, null);
        public static readonly string[] Modes = ["all", "some", "active", "below"];

        public static Storeys3d Of(Entity view)
        {
            if (view.Attrs["storeys"] is not JsonObject o) return All;
            var mode = (string?)o["mode"] is { } md && Modes.Contains(md) ? md : "all";
            var ids = (o["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
            var unplaced = !(o["unplaced"] is JsonValue uv && uv.TryGetValue<bool>(out var u) && !u);
            return new Storeys3d(mode, ids, unplaced, Json.Number(o["cut"]));
        }

        public bool IsDefault => Mode == "all" && Unplaced && Cut == null;

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["mode"] = Mode, ["ids"] = new JsonArray(Storeys.Order(StringComparer.Ordinal).Select(x => (JsonNode)x).ToArray()), ["unplaced"] = Unplaced };
            if (Cut is { } c) o["cut"] = c;
            return o;
        }
    }

    /// <summary>
    /// The storeys a view.setStoreys call ticks: those it gives, each checked; none given, those the view kept that are still in the
    /// model (one deleted since it was ticked is dropped, not refused: audit 24.12.2026, E8).
    /// </summary>
    static HashSet<string> GivenOrKept(IModelView m, JsonObject a, IEnumerable<string> kept)
    {
        if (a["ids"] is JsonArray arr)
        {
            var given = arr.Select(n => (string?)n).OfType<string>().ToHashSet();
            foreach (var id in given) Spatial.Require(m, id, IfcClass.BuildingStorey);
            return given;
        }
        return kept.Where(id => m.Get(id) is { Class: IfcClass.BuildingStorey }).ToHashSet();
    }

    /// <summary>A 3D view's storeys shown set: {id ("3d" or a saved 3D view), mode?, ids?, unplaced?, cut? (metres; null: no cut)}.</summary>
    static void SetStoreys3d(ICommandContext ctx, JsonObject a, Entity view, Action<JsonObject> write)
    {
        var old = Storeys3d.Of(view);
        var mode = (string?)a["mode"] ?? old.Mode;
        if (!Storeys3d.Modes.Contains(mode)) throw new CommandException($"„{mode}” is not all, some, active or below.");
        var ids = GivenOrKept(ctx.Model, a, old.Storeys);
        if (mode == "some" && ids.Count == 0) throw new CommandException("Tick at least one storey.");
        var unplaced = a["unplaced"] is JsonValue uv && uv.TryGetValue<bool>(out var u) ? u : old.Unplaced;
        var cut = a.ContainsKey("cut") ? Json.Number(a["cut"]) : old.Cut;
        if (cut is { } c && (!(c >= -5 && c <= 50))) throw new CommandException("The cut is between −5 and 50 m above the storey's level.");
        var next = new Storeys3d(mode, ids, unplaced, cut);
        var attrs = view.CloneAttrs();
        if (next.IsDefault) attrs.Remove("storeys"); else attrs["storeys"] = next.ToJson();
        // {3D}'s settings live on the project, without a kind; a saved view keeps its own.
        if (view.Id == GraphicsSets.View3d) attrs.Remove("kind");
        write(attrs);
    }

    /// <summary>How a view shows an element by its storey (null: hidden; true: halftone); every element shows in a section, an elevation or a 3D view.</summary>
    public static bool? ShowsByStorey(IModelView m, Entity view, Entity element) =>
        view.Str("kind") is "plan" or null ? StoreyDisplay.Of(view).Shows(view.Str("storeyId"), Spatial.StoreyOf(m, element.Id)?.Id) : false;

    /// <summary>
    /// Every element's parts, and in a plan the symbols of the doors, windows and roofs of its storey; an element with its
    /// own 2D from an IFC file (<see cref="Plan2d"/>) draws that in a plan instead of its parts, unless the view's style says not.
    /// </summary>
    static (List<DrawPart> Parts, List<DrawSymbol> Symbols, List<DFill> Fills, List<DText> Texts) Gather(IQueryContext q, Entity view) =>
        Gather(q, view, null);

    /// <summary>As <see cref="Gather(IQueryContext, Entity)"/>, the silhouettes an elevation or a section draws added to <paramref name="silhouettes"/> (decision 341).</summary>
    /// <param name="outlines">In a plan, what the symbols of kind <c>outline</c> are (a stair's whole outline, drawn by its marks): kept for the dimensions to hold on (forum 102).</param>
    /// <param name="masks">In a plan whose style masks under the furniture (forum topic 294), the outlines of its plan items of kind <c>mask</c> (<see cref="PlanMasks"/>).</param>
    static (List<DrawPart> Parts, List<DrawSymbol> Symbols, List<DFill> Fills, List<DText> Texts) Gather(IQueryContext q, Entity view, List<DrawSilhouette>? silhouettes, List<DLine>? outlines = null, List<Vec2[]>? masks = null)
    {
        var m = q.Model;
        var parts = new List<DrawPart>();
        var symbols = new List<DrawSymbol>();
        var fills = new List<DFill>();
        var texts = new List<DText>();
        var storey = view.Str("storeyId");
        var vg = VisibilityGraphics.Of(m, view);
        var hiddenElements = (view.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var filters = q.Services.All<IViewElementFilter>();
        var partFilters = q.Services.All<IViewPartFilter>();
        bool PartShown(Entity e, string? key, bool cut = true) => (partFilters.Count == 0 || !partFilters.Any(f => f.Hides(q, view, e, key))) && !vg.HidesPart(e, key, cut);
        var plan = view.Str("kind") is "plan" or null;
        // A site plan: the model from above, what lies under the ground left out, the site's own symbols from every storey.
        var site = plan && SitePlans.Of(view) != null;
        var display = StoreyDisplay.Of(view);
        // The view's level of development (decision 404), never by its scale.
        var lod = ViewDetail.Of(m, view, vg);
        // How much a plan's drawn symbols draw (a track's sleepers, a plant's leaves): by the view's own level when it sets one,
        // else by the scale, as their legibility on paper asks.
        var detail = ViewDetail.Own(view, vg) is { } ownLod ? PlanDetail.SymbolsOf(ownLod) : PlanDetail.Of(view.NumOrNull("scale") ?? 100);
        // What is sized on paper (PlanItem.Paper: an MEP device's symbol) is drawn at the plan's scale.
        var paperScale = view.NumOrNull("scale") ?? 100;
        // How much of the building's elements draws (decision 401): coarse, one outline hatched as the core; medium, the
        // layers; fine, the layers with the details of doors and windows, and the bars a linked structural model brings.
        var building = lod;
        var coreMaterials = new Dictionary<string, string?>();
        // A script's element (element.createBody): a part that names no material is drawn in its element's (IfcRelAssociatesMaterial).
        var ownMaterials = new Dictionary<string, string?>();
        string? OwnMaterial(Entity e) => ownMaterials.TryGetValue(e.Id, out var om) ? om : ownMaterials[e.Id] = ExternalBodies.MaterialOfElement(m, e);
        string? MaterialOf(Entity e, GeometryPart p) =>
            building <= PlanDetail.Lod100 && p.Key is { } k && k.StartsWith("layer:", StringComparison.Ordinal)
                ? (coreMaterials.TryGetValue(e.Id, out var cm) ? cm : coreMaterials[e.Id] = CoreMaterial(m, e)) ?? p.Material
                : p.Material ?? OwnMaterial(e);
        bool Detailed(Entity e, GeometryPart p) => PlanDetail.Shows(e.Class, p.Key, building);
        // At LOD 100 a steel member is a single line on its axis (decision 405), where the view sees it along its length.
        var sticks = building <= PlanDetail.Lod100 ? q.Services.All<IStickAxes>() : [];
        // Doors' and windows' plan symbols at the view's level (frame and sashes simplified at 200, the opening and swing at 100).
        var joinerySymbols = PlanDetail.SymbolsOf(building);
        // A window's (Akani, forum chat 18.12.2026): at most the simple symbol (the frame cut, one glass line) in a plan at a scale
        // smaller than 1:50, where the sashes' and the glazing unit's lines would run together, as the other drawn symbols go by
        // their legibility on paper; not in a view that sets its own level, nor where the project draws windows by the level of
        // development alone (joinerySymbols.windowPlan "level").
        var windowSymbols = paperScale > WindowPlan.DetailedTo + 1e-9 && ViewDetail.Own(view, vg) == null && WindowPlan.Of(m) == WindowPlan.Auto ? Math.Min(joinerySymbols, PlanDetail.Medium) : joinerySymbols;
        ViewFrame? frame = null;
        // The view's style: which layers of layered elements draw (all, all but the finishes, the cores).
        var style = ViewStyles.Of(m, view);
        // People, cars and plants (decision 341): their symbols and silhouettes in the style's mode, thin.
        var entourage = style.Entourage;
        var thin = new LineStyleSpec(Pen: EntouragePen);
        var bandCache = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        double? cutZ = plan && !site && style.Ifc2d && m.Get(storey ?? "") is { Class: IfcClass.BuildingStorey } ? Range(m, view).Cut : null;
        // Elements standing on several storeys (a lift's shaft): drawn by the plans of each storey they reach.
        IReadOnlyList<IStoreySpans> spans = plan ? q.Services.All<IStoreySpans>() : [];
        // A plan cut at another height than the geometry's symbols are drawn at asks the modules for them at its own (audit 22.11.2026).
        var planCut = view.NumOrNull("cutHeight") ?? DefaultCut;
        IReadOnlyList<IPlanAtCut> atCut = plan && !site && Math.Abs(planCut - DefaultCut) > 1e-9 ? q.Services.All<IPlanAtCut>() : [];
        var planStorey = plan && storey != null && m.Get(storey) is { Class: IfcClass.BuildingStorey } ps ? ps : null;
        // What a module draws of an element by the view (an MEP device's coverage, as the view or its system says).
        IReadOnlyList<IPlanInView> inView = plan ? q.Services.All<IPlanInView>() : [];
        // What a plan draws of another storey's element by marks alone (a stair coming up from the storey below: forum topic 404):
        // its lines in the drawing's outlines, for a dimension's point to hold on it there as in its own storey's plan.
        IReadOnlyList<IPlanMarkedOutline> marked = plan && !site && planStorey != null && outlines != null ? q.Services.All<IPlanMarkedOutline>() : [];
        void MarkedOnly(Entity e)
        {
            if (marked.Count == 0 || marked.FirstOrDefault(x => x.Handles(e)) is not { } mk) return;
            if (filters.Select(f => f.For(q, view, e)).FirstOrDefault(x => x != null) is { Hide: true } || vg.Hides(e)) return;
            foreach (var (a, b) in mk.OutlineIn(m, view, e) ?? [])
                if ((b - a).Length >= 1e-6) outlines!.Add(new DLine(a, b, "outline", e.Id, e.Class));
        }
        // Where a symbol drawn by its heights (PlanItem.Heights) leaves the cut's reach: over the plan's cut, under its level (a plan seen from above).
        (double Cut, double Floor)? reach = plan && !site && planStorey != null && view.Str("look") != "up" ? (Range(m, view).Cut, planStorey.Num("elevation")) : null;
        // In a plan the partial structure display and the finishes by kind of view rule what the cut plane cuts (decision 500):
        // a floor seen under it, a soffit over it, shows as it is, so a plan without the finishes still sees its floors.
        double? structureCut = plan && !site && planStorey != null && (style.Layers != "all" || vg.FinishesHidden.Count > 0) ? Range(m, view).Cut : null;
        // A separate finish element (decision 502: a room's floor, a skirting) is ruled the same way, all its parts.
        // A plan looking down on a roof (forum topic 367, decision 1100): its cut and its range's bottom, for a roof wholly under the
        // cut to draw by its body seen from above (its covering, gutters, roof windows) rather than its overhead symbols.
        var lookingDown = plan && !site && planStorey != null ? PlanRoofs.LookingDown(m, view) : null;
        // A reflected ceiling plan (forum topic 537): the roofs over its cut drawn by their bodies seen from below.
        var lookingUp = plan && !site && view.Str("look") == "up";
        // A plan whose range reaches under its own level (forum topic 367, decision 1186): the other storeys' elements lying in it,
        // drawn seen from above as a section draws what its range holds, whatever storey they stand on.
        var rangeBelow = plan && !site && planStorey != null ? PlanReach.Below(m, view) : null;
        // The tall elements of the other storeys its cut plane passes through (in-app report #383, decisions 4638 and 4730: a column
        // from the ground floor to +6.61 was missing from the plan of a storey at +2.82; walls, beams and members too): drawn as its
        // own storey's elements, cut where they rise through it, once, whether or not the plan also shows their storey.
        var crossing = plan && !site && planStorey != null ? PlanCrossing.Crossing(q, planStorey, Range(m, view).Cut) : null;
        bool Cut(GeometryPart p, bool wholeFinish) => structureCut is not { } sc || !(wholeFinish || p.Key is { } pk && pk.StartsWith("layer:", StringComparison.Ordinal))
            || Measure.Bounds(p.Solid) is not { } pb || (pb.Min.Z <= sc + 1e-9 && pb.Max.Z >= sc - 1e-9);
        foreach (var e in m.Entities)
        {
            // Rooms draw as their fills and stamps (their module's marks), never as a body cut or seen.
            if (e.Class is IfcClass.OpeningElement or IfcClass.Space || hiddenElements.Contains(e.Id)) continue;
            var span = planStorey != null && spans.Count > 0 ? spans.FirstOrDefault(x => x.Handles(e)) : null;
            var spanned = span != null && span.On(m, e, planStorey!) || crossing is { Count: > 0 } && crossing.Contains(e.Id);
            // A plan shows its own storey's elements, and the other storeys' only as it says (StoreyDisplay); a roof of another
            // storey also when the plan looks down on it (decided once its body is known, below).
            var es = plan ? Spatial.StoreyOf(m, e.Id) : null;
            var shownHere = !plan || spanned || display.Shows(storey, es?.Id) != null;
            // Another storey's element the plan shows by its Storeys shown (in-app report #329, decision 3678): one whose class a plan
            // draws by its symbol (a door, a window, a stair, a sofa) draws that symbol, as one the range holds does (below); a roof
            // keeps its own way (its symbols as its own storey's plan draws them).
            var otherShown = plan && !site && !spanned && planStorey != null && es != null && es.Id != storey && shownHere && e.Class != IfcClass.Roof;
            // Another storey's element the range may hold: one of a storey under the cut (decided once its body is known, below),
            // whether or not the plan also shows its storey.
            var byRange = (!shownHere || otherShown) && rangeBelow is { } rb && e.Class != IfcClass.Roof && es != null && es.Num("elevation") < rb.Cut;
            if (!shownHere && !(lookingDown != null && e.Class == IfcClass.Roof) && !byRange) { MarkedOnly(e); continue; }
            if (filters.Select(f => f.For(q, view, e)).FirstOrDefault(x => x != null) is { Hide: true }) continue;
            if (vg.Hides(e)) continue;
            var stored = StoredBodies.Has(e);
            // A linked or imported model's bars: thousands of small cuts, drawn only in a fine view.
            if (stored && building < PlanDetail.Lod400 && ReferenceLayers.CategoryOf(e) == "rebar") continue;
            // The project's own bars in the model (free-form bars, decision 928): from LOD 300.
            if (!stored && building < PlanDetail.Lod300 && e.Class == "IfcReinforcingBar") continue;
            // Connections (steel nodes, fasteners) from LOD 350.
            if (building < PlanDetail.Lod350 && ReferenceLayers.CategoryOf(e) == "steelConnections") continue;
            // LOD 400 draws a member's real section, its root fillets and sloping flanges (decision 415); every lower level the light one.
            // The plants as the view's vegetation style has them (decision 818): coloured, or the maquette's bodies.
            if (vg.Shaped(q, e.Id, building >= PlanDetail.Lod400 ? q.FineGeometry(e.Id) : q.Geometry(e.Id)) is not { } g) continue;
            var smooth = building >= PlanDetail.Lod400 && g.FineShape;
            var fromAbove = lookingDown is { } ld && e.Class == IfcClass.Roof && PlanRoofs.SeenFromAbove(g, ld.Cut, ld.Bottom);
            var held = byRange && PlanReach.Holds(g, rangeBelow!.Value.Cut, rangeBelow.Value.Lowest);
            // Its body drawn seen from above, never cut, only for one the plan shows by its range alone: a storey it shows keeps its
            // elements' bodies as they are.
            var inRange = held && !shownHere;
            if (!shownHere && !fromAbove && !inRange) { MarkedOnly(e); continue; }
            // An element of another storey the range holds whose class a plan draws by its symbol (forum topic 367, ravk's post 5;
            // decision 2390): drawn as its own storey's plan draws it, by its symbol at the view's level of development (a stair's
            // treads and walking line, a door's swing, a sofa's outline), seen from above and never cut, where nothing the plan sees
            // lies over it; only one with no symbol draws by its body, seen from above.
            // One of a storey the plan shows draws its symbol too, whether or not the range holds it (in-app report #329): as its own
            // storey's plan draws it, never cut, and not hidden by what lies over it unless the range alone shows it (the plan's own
            // floor would hide a storey the user asked to see).
            var heldSymbol = (held || otherShown) && !stored && Generator.SymbolicInPlan.Contains(e.Class) && g.Plan is { Count: > 0 };
            var underlying = heldSymbol && held && !otherShown;
            // A storey over the plan's: what its own plan draws overhead stays overhead here.
            var storeyAbove = otherShown && es!.Num("elevation") > planStorey!.Num("elevation") + 1e-6;
            if (cutZ is { } cz && stored && Plan2d.Read(e) is { Count: > 0 } own)
            {
                OwnPlan(e, g, own, cz, symbols, fills, texts);
                continue;
            }
            if (site)
            {
                // By its symbols when it has them (a stored terrain from an IFC file has only its body).
                var bySymbol = SiteSymbols.Contains(e.Class) && g.Plan is { Count: > 0 };
                foreach (var p in g.Parts)
                    if (!bySymbol && Measure.Bounds(p.Solid) is { } b && b.Max.Z > SitePlans.Underground && ViewStyles.Draws(m, style, e.Id, p.Key, bandCache) && PartShown(e, p.Key) && Detailed(e, p))
                        parts.Add(new DrawPart(p.Solid, e.Id, e.Class, p.Key, MaterialOf(e, p), CutInPlan: true) { Smooth = smooth || p.Smooth || SmoothBodies.Is(p.Solid) });
                // What a module draws of it by the view (a terrain's contours at round altitudes in an absolute view, decision 867).
                var sitePlan = bySymbol && inView.Count > 0 && inView.FirstOrDefault(x => x.Handles(e)) is { } siteIn ? siteIn.PlanIn(m, view, e, g.Plan!) : g.Plan;
                if (bySymbol)
                    foreach (var item0 in sitePlan!)
                    {
                        if (!item0.At(detail) || !item0.In(entourage)) continue;
                        var item = item0.OnPaper(paperScale);
                        if (SymbolFill(item, e) is { } sf) { fills.Add(sf); continue; }
                        var role = item.Kind switch { "symbol" or "contour" or "terrainEdge" => LineRole.Projection, "contourMajor" or "heavy" => LineRole.Cut, _ => null };
                        // A symbol with a line style of its own keeps it here as in a plan (a feature line, T2).
                        if (role != null) symbols.Add(new DrawSymbol(item.Points, item.Closed, e.Id, e.Class, role, item.Mode != null ? item.Style ?? thin : item.Style));
                    }
                continue;
            }
            // An element with silhouettes (decision 341) draws them in an elevation or a section, unless the style draws the
            // entourage detailed (its body's edges, as before) or not at all; its parts still size the view.
            var bySilhouette = !plan && !stored && g.Silhouettes != null && entourage != "detailed";
            if (sticks.Count > 0 && sticks.Select(s => s.StickOf(m, e)).FirstOrDefault(x => x != null) is var (sa, sb) && Stick(e, sa, sb) is { } stick)
            {
                symbols.Add(stick);
                continue;
            }
            var wholeFinish = structureCut != null && style.FinishElements && ViewStyles.FinishElementSub(m, e) != null;
            // A roof a reflected ceiling plan sees (forum topic 537): it has no symbol seen from below, so it draws by its body as
            // seen from below (its framing, its deck's or soffits' underside), only where seen.
            var fromBelow = lookingUp && e.Class == IfcClass.Roof && !stored;
            // A roof seen from above whose covering the view hides (Visibility / Graphics, the roofs' subcategories): its framing seen.
            var framingSeen = fromAbove && g.Parts.Where(p => PlanRoofs.Framing(p.Key)).Any() && !g.Parts.Any(p => PlanRoofs.Covers(p.Key) && PartShown(e, p.Key, cut: false));
            foreach (var p in g.Parts)
            {
                // A roof seen from above: what lies on top (the covering, gutters, roof windows), drawn where seen; its framing
                // under the covering is drawn only where the view hides the covering (a roof framing plan, docs/plan-roof-drawings.md, stage 2).
                if (fromAbove && PlanRoofs.Framing(p.Key) && !framingSeen) continue;
                if ((Cut(p, wholeFinish) ? ViewStyles.Draws(m, style, e.Id, p.Key, bandCache) && PartShown(e, p.Key) : PartShown(e, p.Key, cut: false)) && Detailed(e, p)) parts.Add(new DrawPart(p.Solid, e.Id, e.Class, p.Key, MaterialOf(e, p), CutInPlan: stored || p.CutInPlan && (!p.CutInPlanWithLayers || style.Layers == "all") || fromAbove || fromBelow || inRange && !heldSymbol) { BySilhouette = bySilhouette, Smooth = smooth || p.Smooth || SmoothBodies.Is(p.Solid), NoHidden = (fromAbove || fromBelow || inRange && !heldSymbol) && !stored || plan && p.CutInPlanWithLayers, Covers = p.CoversInPlan && building >= PlanDetail.Lod300, CutBand = plan ? null : p.CutBand, OverheadInPlan = plan ? LintelOverhead(p.Key, style.Lintels) : null });
            }
            if (bySilhouette && silhouettes != null)
                foreach (var sh in g.Silhouettes!)
                    if (sh.Mode == null || sh.Mode == entourage) silhouettes.Add(new DrawSilhouette(sh, e.Id, e.Class, style.EntourageFill, thin));
            // A type's drawn side (decision 1022: a furniture type's elevation symbol) in place of its body's edges, when the view
            // sees that side and does not cut the body; its parts still size the view.
            if (!bySilhouette && !plan && !stored && g.Elevations is { } elevations && DrawnSide(e, g, elevations) is { } drawnSide)
            {
                for (var i = parts.Count - 1; i >= 0 && parts[i].Element == e.Id; i--) parts[i] = parts[i] with { BySilhouette = true };
                silhouettes?.Add(new DrawSilhouette(new Silhouette(elevations.Foot, drawnSide), e.Id, e.Class));
            }
            // A roof seen from above draws by its body, not its symbols; one of a storey the plan shows (StoreyDisplay) by its
            // symbols as one of its own storey does (its eaves overhead, its ridges and hips).
            var symbolsHere = fromAbove ? null : spanned ? span?.PlanOn(m, e, planStorey!) ?? g.Plan
                : es?.Id is { } s && (s == storey || e.Class == IfcClass.Roof && shownHere) || heldSymbol ? g.Plan : null;
            // Its own storey's cut height is not this plan's: its symbol as its own plan at the default cut draws it.
            if (symbolsHere != null && !spanned && !heldSymbol && atCut.FirstOrDefault(x => x.Handles(e)) is { } hook && hook.PlanAt(m, e, planCut) is { } cutHere) symbolsHere = cutHere;
            if (symbolsHere != null && inView.Count > 0 && inView.FirstOrDefault(x => x.Handles(e)) is { } drawsIn) symbolsHere = drawsIn.PlanIn(m, view, e, symbolsHere);
            double? heldTop = null;
            if (view.Str("kind") == "plan" && !stored && Generator.SymbolicInPlan.Contains(e.Class) && symbolsHere != null)
                foreach (var item0 in symbolsHere)
                {
                    if (!item0.At(e.Class == IfcClass.Window ? (item0.KeepsLevel ? joinerySymbols : windowSymbols) : e.Class == IfcClass.Door ? joinerySymbols : detail) || !item0.In(entourage) || !item0.AtLod(building)) continue;
                    var item = item0.OnPaper(paperScale);
                    // A drawn symbol's letter (an MEP symbol of the user's own): a text of the element's.
                    if (item.Kind == "text")
                    {
                        if (item.Text is { Length: > 0 } words && item.Points.Count > 0) texts.Add(new DText(item.Points[0], words, item.TextHeight > 0 ? item.TextHeight : null, item.TextAngle, e.Id, e.Class, item.Style?.Color));
                        continue;
                    }
                    // What the piece masks under it (forum topic 294), when the view's style says so: its outline, and its type's fill.
                    if (item.Kind == PlanMasks.Kind)
                    {
                        // What it masks is its own storey's floor; a plan seeing it from above masks nothing of its own with it.
                        if (masks != null && !heldSymbol && style.FurnitureMask && item.Points.Count >= 3)
                        {
                            masks.Add([.. item.Points]);
                            if (item.Style?.Color is { } maskFill) fills.Add(new DFill([[.. item.Points]], e.Id, e.Class, maskFill));
                        }
                        continue;
                    }
                    if (item.Kind == "outline")
                    {
                        if (outlines != null)
                            for (var i = 0; i + 1 < item.Points.Count + (item.Closed ? 1 : 0); i++)
                                outlines.Add(new DLine(item.Points[i], item.Points[(i + 1) % item.Points.Count], "outline", e.Id, e.Class));
                        continue;
                    }
                    if (SymbolFill(item, e) is { } sf) { fills.Add(sf); continue; }
                    var role = item.Kind switch { "symbol" or "contour" or "terrainEdge" => LineRole.Projection, "contourMajor" => LineRole.Cut, "heavy" => LineRole.Cut, "dashed" or "reach" => LineRole.Hidden, "overhead" or "ridge" or "hip" or "valley" or "break" => LineRole.Overhead, _ => null };
                    var symbolStyle = item.Mode != null ? item.Style ?? thin : item.Style;
                    // Held by the range under the plan's level: all of it lies under this plan's cut, seen from above; what its own plan
                    // draws cut (a frame) or overhead (over its own storey's cut) is seen here.
                    if (heldSymbol && (role == LineRole.Cut || role == LineRole.Overhead && !storeyAbove)) role = LineRole.Projection;
                    // Drawn by where it lies (an MEP run on the ceiling): over the cut as overhead, under the level as beyond, in its style
                    // for that; one the range holds under the level is beyond only under the range's bottom.
                    // One shown by its storey alone is drawn whole, as its own plan draws it.
                    (double Cut, double Floor)? rz0 = heldSymbol ? held ? (rangeBelow!.Value.Cut, rangeBelow.Value.Lowest) : null : reach;
                    if (role != null && item.Heights is { } hz && rz0 is { } rz && (hz.Lo > rz.Cut + 1e-6 || hz.Hi < rz.Floor - 1e-6))
                    {
                        role = hz.Lo > rz.Cut + 1e-6 ? LineRole.Overhead : LineRole.Beyond;
                        symbolStyle = item.AboveStyle ?? (symbolStyle == null ? null : symbolStyle with { Pattern = null });
                    }
                    if (role != null) symbols.Add(new DrawSymbol(item.Points, item.Closed, e.Id, e.Class, role, symbolStyle) { Under = underlying ? heldTop ??= Top(g) : null });
                }
        }
        // The floor under a door's gap (forum topic 549, decision 4147): the wall's and the floor's edges at floor level there are no
        // lines in a plan, as in Revit. A mask over each door's (and floor-level bare opening's) box across its wall hides the seen,
        // hidden and beyond lines of the bodies there (DrawPart.Covers); cut and overhead lines and the door's symbol stay.
        if (plan && !site && !lookingUp && planStorey != null)
            foreach (var o in q.Services.All<IWallOpenings>().SelectMany(w => w.Openings(m)))
            {
                if (o.StoreyId != null && o.StoreyId != storey) continue;
                var door = o.FillId != null && m.Get(o.FillId)?.Class == IfcClass.Door;
                if (!door && !(o.FillId == null && o.Sill <= 0.01)) continue;
                if (GapMask(o) is { } mask) parts.Add(new DrawPart(mask, o.FillId ?? o.OpeningId, IfcClass.Door) { Covers = true, BySilhouette = true });
            }
        return (parts, symbols, fills, texts);

        // The highest point of an element's body, for its symbol to hide under what lies over it.
        static double Top(ElementGeometry g)
        {
            var top = double.NegativeInfinity;
            foreach (var p in g.Parts) if (p.Bounds() is { } b) top = Math.Max(top, b.Max.Z);
            return top;
        }

        // The side of an element with drawn sides (decision 1022) an elevation or a section sees, laid in the view; null where its
        // body draws: a 3D or an element view, a side it has no strokes for, or a body the view's plane cuts.
        IReadOnlyList<SilhouetteStroke>? DrawnSide(Entity e, ElementGeometry g, ElementElevations ev)
        {
            if (view.Str("kind") is not ("elevation" or "section") || ElementViews.Is(view)) return null;
            frame ??= StickFrame(q, view);
            if (frame == null || ev.Seen(frame.Dir, frame.Right) is not { } seen) return null;
            if (view.Str("kind") == "section" || view.NumOrNull("originX") != null)
                foreach (var p in g.Parts)
                    if (p.Bounds() is { } pb)
                        foreach (var x in new[] { pb.Min.X, pb.Max.X })
                            foreach (var y in new[] { pb.Min.Y, pb.Max.Y })
                                if (Vec3.Dot(new Vec3(x, y, pb.Min.Z) - frame.Origin, frame.Dir) < -1e-6) return null;
            return seen.Strokes;
        }

        // A member's axis as the view sees it (its role worked out by the drawing: cut, seen or overhead); none when it is seen end
        // on (a column in plan, a beam across a section), its body drawing then.
        DrawSymbol? Stick(Entity e, Vec3 a, Vec3 b)
        {
            frame ??= StickFrame(q, view);
            if (frame == null || (frame.Map(b) - frame.Map(a)).Length < 0.05) return null;
            return new DrawSymbol([], false, e.Id, e.Class, Generator.StickRole) { Points3 = [a, b] };
        }
    }


    /// <summary>Which way a view looks, for a stick seen end on: its spec's frame (an elevation with nothing yet, along its look).</summary>
    static ViewFrame? StickFrame(IQueryContext q, Entity view)
    {
        if (Spec(q.Model, view, [], q.Services).Spec is { } s) return s.Frame;
        return view.Str("kind") == "elevation" ? ViewSpec.Elevation(LookOf(view), (new Vec3(-1, -1, 0), new Vec3(1, 1, 1)), false, null).Frame : null;
    }

    /// <summary>The material a layered element's core is of (a native one's band, a reference's layer by its material's name), for a coarse view's one hatch.</summary>
    static string? CoreMaterial(IModelView m, Entity e)
    {
        if (LayerSets.BandsOf(m, e.Id) is { Count: > 0 } bands) return (bands.FirstOrDefault(b => b.Core) is { Core: true } c ? c : bands.OrderByDescending(b => Math.Abs(b.To - b.From)).First()).Material;
        return ReferenceLayers.Of(m, e) is { Layers.Count: > 0 } rs ? (rs.Layers.FirstOrDefault(l => l.Core) ?? rs.Layers.OrderByDescending(l => l.Thickness).First()).Material : null;
    }

    /// <summary>The pen people, cars and plants draw with unless the object styles say another (decision 341): pen 2, 0.13 mm at 1:100.</summary>
    public const int EntouragePen = 2;

    /// <summary>A symbol's solid area (a plant's dark core, a trunk's dot): its plan item of kind <c>fill</c>, in its style's colour, black by default.</summary>
    static DFill? SymbolFill(PlanItem item, Entity e) =>
        item.Kind == "fill" && item.Points.Count >= 3 ? new DFill([item.Points.ToArray()], e.Id, e.Class, item.Style?.Color ?? "#000000") : null;

    /// <summary>What a site plan draws by its symbols rather than its body: the terrain, paths, plants and the site's features (parcels, neighbours); the roofs and the rest by their bodies, seen from above.</summary>
    static readonly ClassSet SiteSymbols = SitePlans.SiteClasses;

    /// <summary>
    /// An element's own 2D in a plan (docs/spec-ifc.md, Reprezentările 2D): its lines with the file's colour and pattern, its
    /// fills and texts. A footprint's lines are cut lines where the element's body crosses the plan's cut (a wall's outline),
    /// seen lines otherwise; any other line (a door's swing, a fixture's symbol) is seen.
    /// </summary>
    static void OwnPlan(Entity e, ElementGeometry g, IReadOnlyList<Plan2dItem> items, double cutZ, List<DrawSymbol> symbols, List<DFill> fills, List<DText> texts)
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
        foreach (var p in g.Parts) foreach (var v in p.Solid.Vertices) { lo = Math.Min(lo, v.Z); hi = Math.Max(hi, v.Z); }
        var crosses = lo < cutZ && hi > cutZ && !Generator.SymbolicInPlan.Contains(e.Class);
        foreach (var i in items)
            switch (i.Kind)
            {
                case Plan2dItem.Fill:
                    fills.Add(new DFill(i.Loops.Select(l => l.ToArray()).ToList(), e.Id, e.Class, i.Color));
                    break;
                case Plan2dItem.Label when i.Text != null:
                    texts.Add(new DText(i.Points[0], i.Text, i.Height, i.Angle, e.Id, e.Class, i.Color));
                    break;
                case Plan2dItem.Line when i.Points.Count >= 2:
                    var own = i.Color != null || i.Pattern != null ? new LineStyleSpec(Color: i.Color, Pattern: i.Pattern) : null;
                    symbols.Add(new DrawSymbol(i.Points, i.Closed, e.Id, e.Class, i.Footprint && crosses ? LineRole.Cut : LineRole.Projection, own));
                    break;
            }
    }

    /// <summary>How a plan draws a lintel part over its cut by the style's <c>lintels</c> (forum topic 549): off none, inside only within the opening, full as any overhead part.</summary>
    internal static string? LintelOverhead(string? key, string mode) =>
        key != null && (key.StartsWith("lintel:", StringComparison.Ordinal) || key.StartsWith("downstand:", StringComparison.Ordinal))
            ? mode switch { "full" => null, "inside" => "open", _ => "none" }
            : null;

    /// <summary>
    /// A thin box over a wall opening's bottom: its width (a millimetre in from each jamb) by its wall's thickness (two millimetres
    /// out over each face, so the faces' edges lie inside), at its sill. Null when the opening has no box.
    /// </summary>
    static Solid? GapMask(WallOpening o)
    {
        var w = new Vec2(o.Right.X - o.Left.X, o.Right.Y - o.Left.Y);
        if (w.Length < 1e-6 || o.Corners.Count == 0) return null;
        var u = w.Normalized();
        var n = u.Perp;
        var pts = o.Corners.Select(c => new Vec2(c.X, c.Y)).ToList();
        var (t0, t1) = (pts.Min(q => Vec2.Dot(q, u)) + 0.001, pts.Max(q => Vec2.Dot(q, u)) - 0.001);
        var (n0, n1) = (pts.Min(q => Vec2.Dot(q, n)) - 0.002, pts.Max(q => Vec2.Dot(q, n)) + 0.002);
        if (t1 - t0 < 1e-4 || n1 - n0 < 0.005) return null;
        var z = o.Corners.Min(c => c.Z);
        Vec3 P(double t, double s) { var p = u * t + n * s; return new Vec3(p.X, p.Y, z - 1e-4); }
        return Prism.Extrude([P(t0, n0), P(t1, n0), P(t1, n1), P(t0, n1)], [], new Vec3(0, 0, 2e-4), "doorGap");
    }

    /// <summary>How a view draws (its frame, its depth), without drawing it; null when it cannot.</summary>
    public static ViewSpec? SpecOf(IQueryContext q, Entity view) => Spec(q.Model, view, Gather(q, view).Parts, q.Services).Spec;

    /// <summary>The view's generated drawing (cut areas and lines, before materials and pens), or why there is none.</summary>
    public static (ViewDrawing? Drawing, ViewSpec? Spec, string? Problem) Generate(IQueryContext q, Entity view)
    {
        var (drawing, spec, problem, _, _) = GenerateWith(q, view);
        return (drawing, spec, problem);
    }

    /// <summary>As <see cref="Generate"/>, with the parts it drew and, laid in pieces (a developed section), each piece's spec, station and own drawing (before it was laid).</summary>
    /// <param name="regions">Filled with the plan's regions as drawn (<see cref="RegionsDrawn"/>), for the surfaces, shadows and
    /// furniture masks each region draws by its own range.</param>
    static (ViewDrawing? Drawing, ViewSpec? Spec, string? Problem, List<DrawPart> Parts, List<(ViewSpec Spec, double Station, ViewDrawing Drawing)>? Pieces) GenerateWith(IQueryContext q, Entity view, List<Vec2[]>? masks = null, RegionsDrawn? regions = null)
    {
        // A sheet's paper draws nothing of the model: only what is drawn on it (PaperViews).
        if (PaperViews.Is(view)) return (new ViewDrawing([], []), PaperSpec, null, [], null);
        // A drafting view draws only its annotations and drafted linework, not the 3D model.
        if (view.Str("kind") == "drafting") return (new ViewDrawing([], []), DraftingSpec, null, [], null);
        var silhouettes = new List<DrawSilhouette>();
        var outlines = new List<DLine>();
        var (parts, symbols, fills, texts) = Gather(q, view, silhouettes, outlines, masks);
        ViewSpec? spec;
        string? problem = null;
        if (view.Str("kind") == "3d")
        {
            // A 3D view (forum topic 91): its parts as its camera sees them (a perspective's mapped), bodies only, no plan symbols.
            (spec, parts) = View3dDrawings.Prepare(q.Model, view, parts, q.Services);
            (symbols, fills, texts) = ([], [], []);
            silhouettes.Clear();
        }
        else (spec, problem) = Spec(q.Model, view, parts, q.Services);
        // What is drawn by its silhouettes only sizes the view: the surface hatches and shadows never see its body.
        var drawn = parts.Any(p => p.BySilhouette) ? parts.Where(p => !p.BySilhouette).ToList() : parts;
        if (spec == null) return (null, null, problem, drawn, null);
        var keys = new Dictionary<string, string?>();
        // Without the view style's joins, a surface goes on only within its own element.
        var joins = ViewStyles.Of(q.Model, view).Joins;
        string? Key(DrawPart p) => SeamKeyOf(q.Model, p.Material, p.Class, keys) is { } k ? (joins ? k : k + "\u0000" + p.Element) : null;
        ViewDrawing drawing;
        List<(ViewSpec, double, ViewDrawing)>? laid = null;
        if (spec.Kind == "section" && Pieces(q, view) is { Count: > 1 } pieces)
        {
            // A developed section: each piece a planar cut seen between its ends, laid at its station.
            laid = new(pieces.Count);
            foreach (var (piece, station) in pieces) laid.Add((piece, station, Generator.Draw(parts, piece, symbols, Key, silhouettes)));
            drawing = ViewDrawing.Join(laid.Select(p => p.Item3.Shifted(p.Item2)).ToList());
        }
        else drawing = Generator.Draw(parts, spec, symbols, Key, silhouettes);
        if (spec.Kind == "plan" && (fills.Count > 0 || texts.Count > 0)) drawing = drawing with { Fills = fills, Texts = texts };
        if (spec.Kind == "plan" && outlines.Count > 0) drawing = drawing with { Outlines = outlines };
        // A plan's regions (decision 1661): each part of it drawn with its own range, merged into the one drawing.
        if (spec.Kind == "plan" && laid == null && SitePlans.Of(view) == null && PlanRegions.Of(q.Model, view.Id) is { Count: > 0 } planRegions)
            drawing = WithRegions(q, view, drawing, planRegions, Key, regions, masks);
        return (drawing, spec, null, drawn, laid);
    }

    /// <summary>
    /// A plan region as its plan drew it (decision 4124): its outline, the plan as the region sees it, its spec, the parts it drew
    /// (those over its box, its silhouettes' left out) and its drawing before it was cut to the outline; its surface hatches, its
    /// shadows and its furniture masks are made from these, then cut to the outline. <see cref="Masks"/>: the furniture masks the
    /// region draws, cut to its outline (each piece's rings: outer, then holes).
    /// </summary>
    public sealed record RegionPiece(Entity Region, Vec2[] Loop, Entity View, ViewSpec Spec, List<DrawPart> Parts, ViewDrawing Drawing)
    {
        public List<Vec2[][]> Masks { get; init; } = [];
    }

    /// <summary>A plan's regions as drawn: each region's piece, and the plan's own furniture masks cut away inside the regions (rings: outer, then holes).</summary>
    sealed class RegionsDrawn
    {
        public List<RegionPiece> Pieces { get; } = [];
        public List<Vec2[][]> OutsideMasks { get; set; } = [];
        /// <summary>The elements drawn only inside regions showing another storey halftone (decision 4731): greyed when the plan is rendered.</summary>
        public HashSet<string> Halftone { get; } = [];
    }

    /// <summary>
    /// A plan with regions (docs/plan-plan-regions.md): its drawing with the regions' outlines cut out, and each region drawn as the
    /// plan with its range, of what lies within the region's box, cut to its outline; one drawing, which the annotations, picking
    /// and snaps read as any plan's. A region whose range cannot be drawn leaves its part of the plan empty.
    /// </summary>
    static ViewDrawing WithRegions(IQueryContext q, Entity view, ViewDrawing drawing, List<Entity> regions, Func<DrawPart, string?> key, RegionsDrawn? into = null, List<Vec2[]>? masks = null)
    {
        var loops = regions.Select(r => (Region: r, Loop: PlanRegions.Loop(r))).Where(x => x.Loop.Length >= 3).ToList();
        if (loops.Count == 0) return drawing;
        var allLoops = loops.Select(x => x.Loop).ToList();
        var pieces = new List<ViewDrawing>(loops.Count + 1) { PlanRegions.Clip(drawing, allLoops, inside: false) };
        // The plan's own furniture masks kept outside the regions: inside one, the region's own range says what masks.
        if (into != null && masks is { Count: > 0 }) into.OutsideMasks = [.. masks.SelectMany(l => PlanRegions.ClipAreas(l, allLoops, inside: false))];
        var greyed = new List<ViewDrawing>();
        var kept = new List<ViewDrawing> { pieces[0] };
        foreach (var (region, loop) in loops)
        {
            var seen = PlanRegions.AsView(q.Model, view, region);
            var outlines = new List<DLine>();
            var ownMasks = into != null && masks != null ? new List<Vec2[]>() : null;
            var (parts, symbols, fills, texts) = Gather(q, seen, null, outlines, ownMasks);
            if (Spec(q.Model, seen, parts, q.Services).Spec is not { } spec) continue;
            // Only what lies over the region's box: a plan sees straight down (or up), so nothing beside it hides anything in it.
            var box = PlanRegions.Box(loop);
            bool Near(IEnumerable<Vec2> pts) => pts.Any() && PlanRegions.Overlaps(PlanRegions.Box(pts), box);
            parts = [.. parts.Where(p => Measure.Bounds(p.Solid) is { } b && PlanRegions.Overlaps((new Vec2(b.Min.X, b.Min.Y), new Vec2(b.Max.X, b.Max.Y)), box))];
            symbols = [.. symbols.Where(s => Near(s.Points3 is { } p3 ? p3.Select(p => new Vec2(p.X, p.Y)) : s.Points))];
            var d = Generator.Draw(parts, spec, symbols, key);
            fills = [.. fills.Where(f => Near(f.Loops.SelectMany(l => l)))];
            texts = [.. texts.Where(t => Near([t.At]))];
            if (fills.Count > 0 || texts.Count > 0) d = d with { Fills = fills, Texts = texts };
            if (outlines.Count > 0) d = d with { Outlines = outlines };
            var inside = PlanRegions.Clip(d, [loop], inside: true);
            pieces.Add(inside);
            // Another storey shown halftone (forum topic 635, decision 4731): what it draws inside the outline greyed.
            if (into != null && PlanRegions.OtherStorey(q.Model, view, region) != null && PlanRegions.HalftoneOf(region)) greyed.Add(inside);
            else if (into != null) kept.Add(inside);
            into?.Pieces.Add(new RegionPiece(region, loop, seen, spec, parts.Any(p => p.BySilhouette) ? [.. parts.Where(p => !p.BySilhouette)] : parts, d)
            {
                Masks = ownMasks == null ? [] : [.. ownMasks.Where(l => Near(l)).SelectMany(l => PlanRegions.ClipAreas(l, [loop], inside: true))],
            });
        }
        if (into != null && greyed.Count > 0)
        {
            // Greyed by element: one also drawn outside those regions (the plan's own, or cut at another region's range) keeps its pens.
            static IEnumerable<string> Ids(ViewDrawing d) => d.Cuts.Select(c => c.Element).Concat(d.Lines.Select(l => l.Element)).Concat((d.Fills ?? []).Select(f => f.Element)).Concat((d.Texts ?? []).Select(t => t.Element));
            var elsewhere = kept.SelectMany(Ids).ToHashSet();
            foreach (var id in greyed.SelectMany(Ids)) if (!elsewhere.Contains(id)) into.Halftone.Add(id);
        }
        return PlanRegions.Join(pieces);
    }

    /// <summary>
    /// A plan's floor hatches and shadows with its regions (decision 4124): the plan's own (<paramref name="surfaces"/>,
    /// <paramref name="shadows"/>) cut away inside the regions, and each region's made from its own parts and drawing, seen by
    /// its own range, kept inside its outline; the shadows one pen as before.
    /// </summary>
    static Pen? RegionSurfaces(IModelView m, Entity view, List<RegionPiece> regions, List<Pen> surfaces, Pen? shadows, Pens.Options options)
    {
        var loops = regions.Select(r => r.Loop).ToList();
        foreach (var p in surfaces) PlanRegions.Clip(p, loops, inside: false);
        surfaces.RemoveAll(p => p.Segments.Count == 0 && p.Loops.Count == 0 && p.Texts.Count == 0);
        if (shadows != null) PlanRegions.Clip(shadows, loops, inside: false);
        foreach (var r in regions)
        {
            foreach (var p in SurfaceHatches.PlanPensOf(m, r.View, r.Spec, r.Drawing, r.Parts, options, view.Id + "#region:" + r.Region.Id))
            {
                PlanRegions.Clip(p, [r.Loop], inside: true);
                if (p.Segments.Count > 0 || p.Loops.Count > 0) surfaces.Add(p);
            }
            ViewFaces? scene = null;
            // Its faces cut to its box (a little wider, for what casts across the outline): a floor under the whole plan is not
            // shaded again for each region, only where the region keeps it.
            var (lo, hi) = PlanRegions.Box(r.Loop);
            (lo, hi) = (lo - new Vec2(RegionShadowMargin, RegionShadowMargin), hi + new Vec2(RegionShadowMargin, RegionShadowMargin));
            ViewFaces Scene()
            {
                var faces = ClipFaces(ViewFaces.FacesOf(r.Parts.Select((p, k) => (p.Solid, k)).ToList()), lo, hi);
                var cut = r.Spec.Cut;
                return new ViewFaces(faces, r.Spec.Frame, cut, cut ? r.Spec.Below : double.PositiveInfinity, cut ? r.Drawing.Cuts.Select(c => c.Loops) : null);
            }
            // A piece index of its own, so its shadows' cache is its own: by the region, its box and its range (the cache knows
            // its solids, frame and sun, not how deep it sees nor where its faces were cut).
            var key = RegionPieceIndex + (HashCode.Combine(r.Region.Id, Math.Round(r.Spec.Below, 6), Math.Round(r.Spec.Frame.Origin.Z, 6), Math.Round(lo.X, 4), Math.Round(lo.Y, 4), Math.Round(hi.X, 4), Math.Round(hi.Y, 4)) & 0x7FFF);
            var piece = new SurfaceHatches.Piece(r.Spec, 0, () => scene ??= Scene(), key);
            if (ViewShadows.PenOf(m, r.View, [piece]) is not { } own) continue;
            PlanRegions.Clip(own, [r.Loop], inside: true);
            if (shadows == null) shadows = own;
            else shadows.Loops.AddRange(own.Loops);
        }
        return shadows is { Loops.Count: > 0 } ? shadows : null;
    }

    /// <summary>The first piece index a plan's regions take for their shadows' caches, clear of a developed section's pieces.</summary>
    const int RegionPieceIndex = 1 << 16;

    /// <summary>How far past a region's box its shadows' faces reach (m): what stands just outside casts across the outline.</summary>
    const double RegionShadowMargin = 1.0;

    /// <summary>Faces cut to a box in plan (x and y; their heights kept along each edge), each loop by itself; a face left with nothing goes.</summary>
    static List<ViewFaces.Face> ClipFaces(List<ViewFaces.Face> faces, Vec2 lo, Vec2 hi)
    {
        var o = new List<ViewFaces.Face>(faces.Count);
        foreach (var f in faces)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var p in f.Loops[0]) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            if (x1 < lo.X || x0 > hi.X || y1 < lo.Y || y0 > hi.Y) continue;
            if (x0 >= lo.X && x1 <= hi.X && y0 >= lo.Y && y1 <= hi.Y) { o.Add(f); continue; }
            // Its outer loop first: nothing left of it, nothing of the face.
            var outer = ClipLoop(f.Loops[0], lo, hi);
            if (outer.Length < 3) continue;
            var loops = new List<Vec3[]>(f.Loops.Count) { outer };
            for (var i = 1; i < f.Loops.Count; i++) if (ClipLoop(f.Loops[i], lo, hi) is { Length: >= 3 } hole) loops.Add(hole);
            o.Add(f with { Loops = loops });
        }
        return o;
    }

    /// <summary>A loop cut to a box in plan by its four sides in turn (Sutherland–Hodgman), its heights along each cut edge.</summary>
    static Vec3[] ClipLoop(Vec3[] loop, Vec2 lo, Vec2 hi)
    {
        IEnumerable<Vec3> pts = loop;
        foreach (var (axis, bound, keepAbove) in new[] { (0, lo.X, true), (0, hi.X, false), (1, lo.Y, true), (1, hi.Y, false) })
        {
            var input = pts as IList<Vec3> ?? pts.ToList();
            var output = new List<Vec3>(input.Count + 2);
            double V(Vec3 p) => axis == 0 ? p.X : p.Y;
            bool In(Vec3 p) => keepAbove ? V(p) >= bound : V(p) <= bound;
            for (var i = 0; i < input.Count; i++)
            {
                var (a, b) = (input[i], input[(i + 1) % input.Count]);
                if (In(a)) output.Add(a);
                if (In(a) != In(b))
                {
                    var t = (bound - V(a)) / (V(b) - V(a));
                    output.Add(a + (b - a) * t);
                }
            }
            if (output.Count < 3) return [];
            pts = output;
        }
        return [.. pts];
    }

    /// <summary>A sheet's paper: a plan's frame at 0, y up, cutting nothing.</summary>
    static readonly ViewSpec PaperSpec = new(PaperViews.Kind, new ViewFrame(new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ), false, 0, Hidden: false);
    /// <summary>A drafting view: 2D XY frame at 0, y up, cutting nothing.</summary>
    static readonly ViewSpec DraftingSpec = new("drafting", new ViewFrame(new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ), false, 0, Hidden: false);

    /// <summary>A developed section's pieces: each straight piece's spec (seeing only between its ends) and the station it is laid at; a projected jogged section's cuts (<see cref="SectionPaths.Cuts"/>); one piece (or none) for a plain section.</summary>
    public static List<(ViewSpec Spec, double Station)> Pieces(IQueryContext q, Entity view)
    {
        var o = new List<(ViewSpec, double)>();
        if (view.Str("kind") != "section") return o;
        var (path, _, _) = SectionPaths.Resolve(q.Model, q.Services, view);
        if (path == null) return o;
        var (pieces, spanned) = SectionPaths.Cuts(view, path);
        var hidden = ShowsHidden(Spatial.Project(q.Model), "section", view.Str("hiddenLines"));
        var depth = view.NumOrNull("depth") ?? ViewRanges.Unlimited;
        foreach (var p in pieces) o.Add((Seeing(q.Model, view, ViewSpec.Section(p.A, p.B, depth, hidden, spanned)), p.Station));
        return o;
    }

    /// <summary>
    /// What an element's part joins by where its surface goes on in one plane
    /// (<see cref="MaterialDrawing.SeamKey"/>): the same for the elevations'
    /// seams and the 3D view's. <paramref name="cache"/> keeps one answer per
    /// material and class for a drawing.
    /// </summary>
    public static string? SeamKeyOf(IModelView m, string? material, string ifcClass, Dictionary<string, string?> cache)
    {
        var k = material + "|" + ifcClass;
        if (cache.TryGetValue(k, out var key)) return key;
        return cache[k] = MaterialDrawing.SeamKey(material == null ? null : m.Get(material) is { } mat ? MaterialGraphics.Resolve(mat, "elevation", standard: MaterialStandards.Of(m)) : null, ifcClass);
    }

    /// <summary>
    /// A view rendered: its pens (view coordinates, m; widths paper mm), annotations, bounds and scale, or why it cannot be drawn;
    /// where it looks from (its frame, so the drawing can be laid back into the model), and, for a section, how deep it sees (null: unlimited).
    /// </summary>
    public sealed record Rendered(List<Pen> Pens, List<ViewMark> Marks, (Vec2 Min, Vec2 Max)? Bounds, double Scale, string Kind, string? Problem, List<string> RangeProblems, List<string>? LineworkOrphans = null, ViewFrame? Frame = null, double? Depth = null, List<(ViewFrame Frame, double X0, double X1, double? Clip)>? Frames = null)
    {
        /// <summary>The finite far clip along <see cref="Frame"/>'s Dir from its origin (metres), for a section or an elevation; null: unlimited.</summary>
        public double? Clip { get; init; }
        /// <summary>A section across an element: the window it sees (its span and rise), whose middle is the element's section; null for any other view.</summary>
        public (Vec2 Min, Vec2 Max)? Window { get; init; }
        /// <summary>The drawing as generated, its line edits made: each cut area with its element and part key (a type's preview lights a layer up by it).</summary>
        public ViewDrawing? Generated { get; init; }
        /// <summary>What the drawing shows of its materials: the one seen at a point, those its cuts and seen faces show (forum topic 255).</summary>
        public SeenSurfaces? Seen { get; init; }
        /// <summary>
        /// What the view is framed on when opened or fitted (decision 3882): the model drawn and the annotations near it,
        /// a level far under a section of a track or a road left out (<see cref="Bounds"/> still holds everything); null: the bounds.
        /// </summary>
        public (Vec2 Min, Vec2 Max)? Fit { get; init; }
    }

    /// <summary>
    /// The model drawn and the annotations that lie near it (within a tenth of its size and a metre): a section's levels, its
    /// dimensions and tags, not a level ten metres under the ground the section cuts. Null without a model drawn.
    /// </summary>
    static (Vec2 Min, Vec2 Max)? FitOf((Vec2 Min, Vec2 Max)? model, IEnumerable<ViewMark> marks)
    {
        if (model is not var (lo, hi)) return null;
        var grow = 0.1 * Math.Max(hi.X - lo.X, hi.Y - lo.Y) + 1;
        var (g0, g1) = (new Vec2(lo.X - grow, lo.Y - grow), new Vec2(hi.X + grow, hi.Y + grow));
        var (min, max) = (lo, hi);
        foreach (var mk in marks)
        {
            var pts = mk.Lines.SelectMany(l => new[] { l.A, l.B }).Concat(mk.Texts.Select(t => t.Item1.At)).ToList();
            if (pts.Count == 0) continue;
            var (m0, m1) = (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
            if (m1.X < g0.X || m0.X > g1.X || m1.Y < g0.Y || m0.Y > g1.Y) continue;
            (min, max) = (new Vec2(Math.Min(min.X, m0.X), Math.Min(min.Y, m0.Y)), new Vec2(Math.Max(max.X, m1.X), Math.Max(max.Y, m1.Y)));
        }
        return (min, max);
    }

    /// <summary>
    /// A section's or an elevation's background (decision 721): the elements it draws only in the background pen (wholly
    /// farther than its near depth) have their surface hatches greyed as their lines are; a colour of their own (a filter's,
    /// a phase's) stays.
    /// </summary>
    static Pens.Options Background(ViewDrawing drawing, ViewSpec spec, Pens.Options options)
    {
        if (spec.Kind == "plan" || spec.BeyondFrom == null) return options;
        var near = drawing.Lines.Where(l => l.Role != LineRole.Beyond).Select(l => l.Element).ToHashSet();
        var far = drawing.Lines.Where(l => l.Role == LineRole.Beyond && !near.Contains(l.Element)).Select(l => l.Element).ToHashSet();
        if (far.Count == 0) return options;
        var colors = options.ElementColors?.ToDictionary(kv => kv.Key, kv => kv.Value) ?? [];
        foreach (var id in far) colors.TryAdd(id, Links.Halftone);
        return options with { ElementColors = colors };
    }

    /// <summary>The mark layer of construction lines (drafted shapes whose role is draft): on screen, never printed.</summary>
    public const string ConstructionLayer = "CONSTRUCTION";

    /// <summary>A view's drawing with its annotations; for print (sheets, PDF, DXF) construction lines are left out.</summary>
    /// <param name="insets">Whether the views inset in this one are drawn (an inset does not draw its source's own insets).</param>
    /// <param name="withMarks">Whether the annotations' pens join the drawing's (an inset takes the drawing alone and lays the marks out itself); the marks are returned either way.</param>
    /// <summary>
    /// A module's marks that could not be drawn (audit E16): the view is drawn without them, never blanked with its sheets and PDFs.
    /// A refusal (<see cref="CommandException"/>) is the module's own word and stays quiet, as before; anything else is a fault,
    /// written to the engine's log and told beside the drawing, as <see cref="PaperViews"/> does on paper.
    /// </summary>
    static void AnnotationFailed(IQueryContext q, object source, Exception ex)
    {
        if (ex is CommandException) return;
        Console.Error.WriteLine($"[engine] {source.GetType().Name} could not draw on the view: {ex}");
        q.Warn($"Part of what is drawn on the view is missing: {source.GetType().Name} failed ({ex.Message}).");
    }

    public static Rendered Render(IQueryContext q, Entity view, bool print = false, bool insets = true, bool withMarks = true)
        => RenderCore(q, view, print, insets, withMarks, true);

    static Rendered RenderCore(IQueryContext q, Entity view, bool print, bool insets, bool withMarks, bool viewAxes)
    {
        var m = q.Model;
        // A sheet's paper on the screen: its views placed once, for the sheet under it and for its legends (decision 620).
        if (PaperViews.Is(view) && !print && PaperViews.SheetOf(m, view) is { } paperSheet && !PaperViews.Placing(paperSheet))
            return PaperViews.With(paperSheet, Sheets.Place(q, paperSheet), () => Render(q, view, print, insets, withMarks));
        var scale = view.NumOrNull("scale") ?? 100;
        var maskLoops = new List<Vec2[]>();
        var regionsDrawn = new RegionsDrawn();
        var (generated, spec, problem, drawnParts, laid) = GenerateWith(q, view, maskLoops, regionsDrawn);
        if (generated == null || spec == null) return new Rendered([], [], null, scale, view.Str("kind") ?? "plan", problem, []);
        // The view's line edits (Linework) over its generated lines.
        var (drawing, lineworkOrphans) = Linework.Apply(generated, ViewLinework.Edits(view));
        // An elevation cut by its marker's line (decision 460) hatches its cut as a section does.
        var kind = spec.Kind == "plan" ? "plan" : spec.Kind is "elevation" or "3d" && !spec.Cut ? "elevation" : "section";
        // The view's material graphics (decision 680): one precedence for every band, the material's step for the view's scale and its style's small-scale cut.
        var viewMaterials = ViewMaterialGraphics.For(m, view, kind, scale);
        // Each element's layers, so a layer thinner than a membrane (or of a membrane's material) draws as one.
        var layerSets = new Dictionary<string, IReadOnlyList<LayerRef>?>();
        IReadOnlyList<LayerRef>? LayersOf(string element) => layerSets.TryGetValue(element, out var ls) ? ls
            : layerSets[element] = LayerSets.BandsOf(m, element)?.Select(b => new LayerRef(b.Material, b.Name, Math.Abs(b.To - b.From))).ToList();
        // An element's axis in a plan (a wall's, a beam's): the angle and origin of a hatch aligned with it (decision 369, and a
        // material's "element" alignment, decision 725: along the axis, from its start), and the frame its batts are laid along.
        var axes = new Dictionary<string, ElementHatch?>();
        ElementHatch? AxisOf(string element)
        {
            if (axes.TryGetValue(element, out var h)) return h;
            h = null;
            if (kind == "plan" && m.Get(element) is { } e && e.Attrs["start"] != null && e.Attrs["end"] != null)
            {
                var (a, b) = (Args.PointOf(e.Attrs["start"]), Args.PointOf(e.Attrs["end"]));
                if ((b - a).Length >= 1e-9)
                {
                    // A curved wall's hatch runs along its chord (its tangent at the middle); its batts follow the arc.
                    var along = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
                    // The axis's direction, not its sense: a wall drawn either way hatches alike.
                    if (along > 90 + 1e-9 || along <= -90 + 1e-9) along += along > 0 ? -180 : 180;
                    // Its own hatch origin (decision 679): along the axis from its start, and across it to its left.
                    var from = HatchOrigins.OnAxis(e, a, b) ?? (along == Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI ? a : b);
                    h = new ElementHatch(along, from, new PathCurve(a, b, e.NumOrNull(PathCurve.Key) ?? 0).BandAxis());
                }
            }
            return axes[element] = h;
        }
        // An element's own hatch alignment over its materials' (decision 369): along its axis in a plan, or from the view's origin.
        var ownHatch = new Dictionary<string, ElementHatch?>();
        ElementHatch? OwnHatch(string element)
        {
            if (ownHatch.TryGetValue(element, out var h)) return h;
            h = null;
            if (m.Get(element) is { } e)
                switch (e.Str("hatchAlign"))
                {
                    case HatchAlign.View: h = new ElementHatch(0, null); break;
                    case HatchAlign.Axis: h = AxisOf(element); break;
                }
            return ownHatch[element] = h;
        }
        // An element's own hatch origin (decision 679) where its cut is hatched from the view's origin (in-app report #221, decision
        // 1053): the point its grip shows, in a plan along its axis (or from its lowest left corner), in a section along it and up from its base.
        var origins = new Dictionary<string, Vec2?>();
        Vec2? OriginOf(string element)
        {
            if (origins.TryGetValue(element, out var o)) return o;
            o = m.Get(element) is { } e && HatchOrigins.Of(e) is { } own ? HatchOrigins.PointIn(q, e, spec.Frame, kind == "plan", own) : null;
            return origins[element] = o;
        }
        // A coarse view (decision 401): a layered element's layers one area, no membranes drawn between them.
        // A small-scale cut drawn solid or as outlines (decision 680) merges them the same way.
        var coarse = ViewDetail.Of(m, view) <= PlanDetail.Lod100 || viewMaterials.MergesBands;
        var materials = MaterialDrawing.Apply(drawing, viewMaterials.Band, coarse ? null : LayersOf,
            l => l.Thickness < MaterialGraphics.MembraneThickness || viewMaterials.Material(l.Material)?.Membrane == true, joins: ViewStyles.Of(m, view).Joins, elementHatch: OwnHatch, mergeOwn: coarse, elementAxis: AxisOf, elementOrigin: OriginOf);
        // A cut left without a fill: the fill a module gives its elements (a Studio solid's white), asked once per element.
        if (q.Services.All<ICutFill>() is { Count: > 0 } cutFills)
        {
            var fillOf = new Dictionary<string, string?>();
            for (var i = 0; i < drawing.Cuts.Count; i++)
            {
                if (materials.HidePolygons.Contains(i) || materials.Fills.GetValueOrDefault(i) != null) continue;
                var el = drawing.Cuts[i].Element;
                if (!fillOf.TryGetValue(el, out var fill))
                    fillOf[el] = fill = m.Get(el) is { } e ? cutFills.Select(f => f.FillOf(m, e)).FirstOrDefault(x => x != null) : null;
                if (fill != null) materials.Fills[i] = fill;
            }
        }
        var project = Spatial.Project(m);
        var graphics = GraphicsSets.Of(m, view);
        var categories = CategoryGraphics.WithParents((graphics?["categories"] as JsonObject)?.Select(c => (c.Key, G: CategoryGraphics.From(c.Value))).Where(x => x.G != null).ToDictionary(x => x.Key, x => x.G!));
        var table = LineStyles.ReadTable(project?.Attrs["penTable"]);
        // Elements a module draws in another colour (a phase's override): their lines and fills.
        var colors = new Dictionary<string, string>();
        var filters = q.Services.All<IViewElementFilter>();
        var halftoneOthers = spec.Kind == "plan" && StoreyDisplay.Of(view).Halftone;
        HashSet<string>? crossingHere = null;
        var vg = VisibilityGraphics.Of(m, view);
        // The view's filters' line styles (decision 394), per element, under the elements' own overrides.
        var elementLines = graphics?["elements"]?.DeepClone() as JsonObject;
        // An element's own lines in this view (decision 718): its cut and projection lines over the rows above.
        if (vg.ElementRows is { } ownRows)
            foreach (var (id, row) in ownRows)
                if (ElementGraphics.LinesOf(row as JsonObject) is { } own)
                {
                    elementLines ??= [];
                    if (elementLines[id] is not JsonObject into) elementLines[id] = into = [];
                    foreach (var (role, ownSpec) in own) into[role] = ownSpec?.DeepClone();
                }
        // Reveal hidden (forum topic 73): what the view hides drawn in its colour, so it can be picked and shown again.
        var revealed = ViewHiding.Revealed(view);
        if (filters.Count > 0 || halftoneOthers || vg.HasOverrides || revealed.Count > 0)
            foreach (var id in drawing.Cuts.Select(c => c.Element).Concat(drawing.Lines.Select(l => l.Element)).Concat((drawing.Fills ?? []).Select(f => f.Element)).Concat((drawing.Texts ?? []).Select(t => t.Element)).Distinct())
            {
                if (m.Get(id) is not { } el) continue;
                if (revealed.Contains(id)) colors[id] = ViewHiding.RevealColor;
                else if (filters.Select(f => f.For(q, view, el)).FirstOrDefault(x => x != null) is { Color: { } c }) colors[id] = c;
                // A filter's colour or halftone, a category's halftone, a link halftone in this view (decisions 391, 394).
                else if (vg.ColorOf(el) is { } vc) colors[id] = vc;
                // Another storey's element in a plan that shows it halftone: grey, as a halftone link.
                // One the plan cuts as its own (PlanCrossing, decision 4730) keeps its pens: it is cut here, not seen from its storey.
                else if (halftoneOthers && ShowsByStorey(m, view, el) == true && !(crossingHere ??= PlanCrossing.InView(q, view)).Contains(id)) colors[id] = vg.HalftoneColor;
                if (vg.LinesOf(el) is { } lines && !(elementLines?.ContainsKey(id) ?? false)) (elementLines ??= [])[id] = lines;
            }
        // What a plan region shows of another storey halftone (decision 4731): grey, unless a filter or an override gave it a colour.
        foreach (var id in regionsDrawn.Halftone) colors.TryAdd(id, vg.HalftoneColor);
        var lineTypes = DraftingResources.Book(m).LineTypes;
        // The diagram look (decision 885): its own thin light pens in place of the project's Object styles (the technical drawing's);
        // the view's own Visibility / Graphics lines, line edits and elements' colours still win.
        var diagram = viewMaterials.Diagram != null;
        var styles = LineStyles.For(diagram ? null : project?.Attrs["objectStyles"] as JsonObject, graphics?["categories"] as JsonObject, elementLines, table, scale, lineTypes);
        // A DXF write with a profile (decision 1510) keeps pens apart by class or element, and the materials' hatches as HATCH.
        var penOptions = DxfExports.Apply(q, spec.Kind, new Pens.Options(scale, spec.Hidden, styles, categories, DraftingResources.Patterns(m), ElementColors: colors, Table: table, LineTypes: lineTypes,
            MinHatchSpacing: ViewStyles.Of(m, view).MinHatchSpacing, TextHeight: Standards.TextOf(DraftingResources.Book(m), Standards.Standard).Height,
            Diagram: diagram ? new Pens.DiagramLines(DiagramLook.CutColor, DiagramLook.CutWidth, DiagramLook.SeenColor, DiagramLook.SeenWidth) : null));
        var pens = Pens.Of(drawing, materials, penOptions);
        // The faces the drawing sees, worked out once for its shadows and its surface hatches: a developed section's on each
        // piece (its own cut areas hiding what is behind them), the parts' faces gathered once for all of them.
        List<ViewFaces.Face>? allFaces = null;
        List<ViewFaces.Face> AllFaces() => allFaces ??= ViewFaces.FacesOf(drawnParts.Select((p, i) => (p.Solid, i)).ToList());
        SurfaceHatches.Piece PieceOf(ViewSpec s, double station, ViewDrawing d, int index)
        {
            ViewFaces? scene = null;
            return new SurfaceHatches.Piece(s, station, () => scene ??= ViewShadows.Scene(s, drawnParts, d, AllFaces()), index);
        }
        List<SurfaceHatches.Piece> scenes = laid == null ? [PieceOf(spec, 0, drawing, 0)] : laid.Select((p, i) => PieceOf(p.Spec, p.Station, p.Drawing, i)).ToList();
        // The faces' surface hatches (SurfaceHatches): under the lines, the hatches over their fills.
        // A 3D view draws its lines alone: its parts may be a perspective's, mapped (View3dDrawings).
        // Cut only (decision 721): no face seen beyond the cut, so none hatched or shadowed.
        var flat = spec.Kind != "3d";
        var faced = flat && !spec.CutOnly;
        var surfaces = faced ? SurfaceHatches.PensOf(m, view, scenes, drawnParts, Background(drawing, spec, penOptions), new Dictionary<string, string?>()) : [];
        // A plan's floors seen from above hatched by their top layer's surface pattern (forum topic 259), under everything it draws.
        if (faced && spec.Kind == "plan" && laid == null) surfaces.AddRange(SurfaceHatches.PlanPensOf(m, view, spec, drawing, drawnParts, penOptions));
        // The sun's shadows on what the view sees (ViewShadows), filled under everything it draws: over the surfaces' fills, under their hatches.
        var shadows = faced ? ViewShadows.PenOf(m, view, scenes) : null;
        // A plan's regions (decision 4124): the plan's floor hatches and shadows kept outside them, each region's own made from
        // what it draws by its range and kept inside its outline.
        if (faced && regionsDrawn.Pieces.Count > 0)
            shadows = RegionSurfaces(m, view, regionsDrawn.Pieces, surfaces, shadows, penOptions);
        pens.InsertRange(0, [.. surfaces.Where(p => p.Layer == SurfaceHatches.FillLayer), .. shadows != null ? [shadows] : Array.Empty<Pen>(), .. surfaces.Where(p => p.Layer != SurfaceHatches.FillLayer)]);
        // A 3D view in colour (in-app question #236, decision 1197): the faces it sees filled with their materials' colours under its
        // lines (a part with no material its body's colour, an element's override colour over both), flat or shaded; and each
        // element's visible areas, so a click inside a face takes it.
        Dictionary<string, List<Vec2[]>>? areas3d = null;
        if (spec.Kind == "3d" && laid == null && View3dDrawings.SurfacesOf(view) is var surfaces3d && surfaces3d != View3dDrawings.Lines && drawnParts.Count > 0)
        {
            var bodies = new Dictionary<string, ElementGeometry?>();
            string? ColourOf(int i)
            {
                var p = drawnParts[i];
                if (colors.TryGetValue(p.Element, out var own)) return own;
                if (p.Material is { Length: > 0 } mat && m.Get(mat) is { Class: IfcClass.Material }) return Materials.ColorOf(m, mat);
                if (!bodies.TryGetValue(p.Element, out var g)) bodies[p.Element] = g = q.Geometry(p.Element);
                return g?.Parts.FirstOrDefault(x => x.Key == p.Key)?.Color ?? g?.Parts.FirstOrDefault()?.Color ?? Materials.ColorOf(m, null);
            }
            var (colourPens, visible) = View3dDrawings.ColoursOf(scenes[0].Scene(), spec.Frame, drawnParts, ColourOf, surfaces3d == View3dDrawings.Shaded);
            pens.InsertRange(0, colourPens);
            areas3d = visible;
        }
        // The furniture's masks (forum topic 294): in the view's coordinates, for the floors' surface hatch here and the marks drawn under the model below.
        PlanMasks.Mask MaskOf(IEnumerable<Vec2> l) => PlanMasks.Mask.Of([.. l.Select(p => spec.Frame.Map(new Vec3(p.X, p.Y, 0)))]);
        var masks = spec.Kind != "plan" || laid != null ? []
            // With regions, each side's masks: the plan's outside them, each region's inside its outline (decision 4124).
            : regionsDrawn.Pieces.Count > 0 ? [.. regionsDrawn.OutsideMasks.Concat(regionsDrawn.Pieces.SelectMany(r => r.Masks))
                .Select(rings => MaskOf(rings[0]) with { Holes = rings.Length > 1 ? [.. rings.Skip(1).Select(h => h.Select(p => spec.Frame.Map(new Vec3(p.X, p.Y, 0))).ToArray())] : null })]
            : maskLoops.Select(MaskOf).ToList();
        if (masks.Count > 0) foreach (var floorPen in surfaces) if (floorPen.Layer == SurfaceHatches.FloorLayer) PlanMasks.Clip(floorPen, masks);
        // The view's crop region (forum topic 68): the model's lines and fills cut at its edge.
        var crop = ViewCrops.ActiveOf(m, view, scale);
        if (crop != null) pens = [.. pens.Select(p => crop.Clip(p, crop.Model)).OfType<Pen>()];

        // Annotations: the views' own marks, then each module's (grids, dimensions, texts), over the drawing.
        // Each component instance's details (forum #224) drawn as this view's own when it is a plan of their storey that shows their set.
        var marked = Components.DetailsIn(m, view, graphics, spec, q.Services);
        // What the drawing shows of its materials (forum topic 255): its cuts', and on a section or an elevation the faces it sees.
        // A 3D view's too (decision 1197), for its material tags: its faces as it sees them (a perspective's mapped).
        var seenSurfaces = (faced && spec.Kind != "plan") || (spec.Kind == "3d" && laid == null) ? new SeenSurfaces(drawing, scenes, drawnParts, view.Id) : SeenSurfaces.CutsOnly(drawing, view.Id);
        var ctx = new ViewContext(marked, view, spec.Kind, spec.Frame, scale, DraftingResources.Book(m), drawing, q.Geometry) { Services = q.Services, Query = ReferenceEquals(marked, m) ? q : new OverlayQuery(q, marked), Seen = seenSurfaces, Print = print,
            LabelAxis = viewAxes && spec.Kind == "plan" && view.Bool("levelLabels") ? Orientation(m, view) : 0 };
        // A sheet's paper (decision 620): only what is drawn on it, none of the views' own marks.
        var paper = spec.Kind == PaperViews.Kind;
        // A 3D view's drawing has none of the views' marks (grids, levels, markers): its drawing's frame need not be the model's (a
        // perspective). What is placed on the view itself is drawn on it (decision 1197: tags, a material tag reading the face it points at).
        var marks = paper ? PaperViews.Marks(q, ctx) : flat ? Marks(ctx).Concat(Location.Marks(ctx)).Concat(SitePlans.Marks(ctx)).Concat(insets ? Insets.Marks(q, ctx, print) : []).Concat(Callouts.Marks(ctx)).ToList() : [];
        if (spec.Kind == "3d" && laid == null)
            foreach (var source in q.Services.All<IView3dAnnotations>())
                try { marks.AddRange(source.Marks3d(ctx)); }
                catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException)) { AnnotationFailed(q, source, ex); }
        if (flat && !paper)
        {
            // Legends and scale bars (decision 620).
            marks.AddRange(DrawingKeys.Marks(ctx));
            // The reference planes where they cut this view, on the screen only: never on a sheet.
            if (!print) marks.AddRange(RefPlaneMarks(ctx));
            // The view's named boundaries (decision 236), on the screen only.
            if (!print) marks.AddRange(ViewBoundaries.Marks(ctx));
            // The cameras put on a plan's level (decision 5040), on the screen only.
            if (!print) marks.AddRange(Cameras.Marks(ctx));
            // A plan's regions' outlines (decision 1661): on the screen, on paper when the plan prints them.
            marks.AddRange(PlanRegions.Marks(ctx));
            foreach (var source in q.Services.All<IViewAnnotations>())
                try { marks.AddRange(source.Marks(ctx)); }
                catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException)) { AnnotationFailed(q, source, ex); }
            // An element of a design option the view does not show goes with its marks, as its body does (a room's fill and stamp, a
            // module's symbol, which the element filters never see), and so do the tags of it (docs/plan-design-options.md).
            if (DesignOptions.Any(m))
            {
                var optionHidden = new Dictionary<string, bool>();
                bool Hidden(string id)
                {
                    if (optionHidden.TryGetValue(id, out var h)) return h;
                    var e = VisibilityGraphics.OwnerOf(m, id);
                    if (e is { Class: IfcClass.Annotation } && e.Str("element") is { } tagged && m.Get(tagged) is { } of) e = of;
                    return optionHidden[id] = e != null && DesignOptions.HiddenIn(m, view, e);
                }
                marks.RemoveAll(mk => mk.Owner is { } owner && Hidden(owner));
            }
            // The openings' voids when the view's style draws them (decision 290): a coordination drawing's provisions for voids.
            if (ViewStyles.Of(m, view) is { Voids: true } voidStyle)
                try { marks.AddRange(Coordination.VoidDrawings.Marks(q, ctx, spec, Pieces(q, view), voidStyle.VoidSizes, styles, categories?.GetValueOrDefault(Coordination.VoidDrawings.Category), marks)); }
                catch (CommandException) { }
            // The clash report's open problems as red clouds with their numbers (decision 293): on the screen, printed only when asked.
            if (Coordination.ClashMarks.Shows(view, print))
                try { marks.AddRange(Coordination.ClashMarks.Marks(q, ctx, spec, Pieces(q, view))); }
                catch (CommandException) { }
        }
        // Every element the drawing shows can be picked by what it drew: its cut outlines and its seen lines, as a
        // mark on the PICK layer (never drawn, only hit and highlighted). Hidden and overhead lines pick nothing.
        marks.AddRange(PickMarks(drawing, spec.Hidden, areas3d));
        // A bare opening draws nothing of its own (its host's lines draw the hole): its outline where the view cuts or sees it (forum topic 72).
        if (flat && !paper && spec.Kind != "plan") marks.AddRange(OpeningPickMarks(q, view, laid?.Select(p => (p.Spec, p.Station, p.Drawing)).ToList() ?? [(spec, 0.0, generated)], vg));
        // What the view's Visibility / Graphics hides goes with its marks (decision 391): a hidden category's tags and bars, a link hidden here.
        marks.RemoveAll(vg.HidesMark);
        // Hide in view (issue #111): an annotation hidden here by itself (a text, a dimension, a grid, a level's mark, a north arrow,
        // another view's marker) goes with the elements it hides; with Reveal hidden on, drawn in the reveal colour instead.
        var hiddenHere = ViewHiding.Hidden(view);
        if (hiddenHere.Count > 0) marks.RemoveAll(mk => mk.Owner != null && (hiddenHere.Contains(mk.Owner) || VisibilityGraphics.OwnerOf(m, mk.Owner) is { } ho && hiddenHere.Contains(ho.Id)));
        // Levelled labels that come to overlap, nudged apart (forum topic 641, decision 4830): those nobody placed by hand, worked
        // out here each time, so the screen, sheets, the PDF and the plan DXF show the same; nothing is written to the model.
        if (ctx.LabelAxis != 0 && NudgesLabels(view)) LabelNudges.Resolve(marks, ctx.LabelAxis, 0.5 * ctx.Mm);
        if (revealed.Count > 0)
            foreach (var mk in marks)
                if (mk.Owner != null && (revealed.Contains(mk.Owner) || VisibilityGraphics.OwnerOf(m, mk.Owner) is { } ro && revealed.Contains(ro.Id))) ViewHiding.Recolor(mk);
        // The point clouds the view's cut takes, as dots under the drawing (decision 396; the view's Point clouds tab hides them, not its categories): a plan's or a section's slice, an elevation's front.
        if (laid == null && flat && !paper)
            try { marks.AddRange(PointCloudSlices.Marks(ctx, spec, vg)); }
            catch (CommandException) { }
        // A 3D or camera view's Gaussian splats (docs/plan-gaussian-splats.md, G4): a picture made by the engine as the 3D view
        // draws them, under the view's lines, hidden behind its faces, for its sheets and their PDF.
        if (!flat && laid == null)
            try { marks.AddRange(SplatSheets.Marks(ctx, spec, vg, drawnParts)); }
            catch (CommandException) { }
        // An annotation category's colour or halftone (decision 394).
        if (vg.Graphics?["annotations"] is JsonObject { Count: > 0 }) foreach (var mk in marks) vg.Recolor(mk);
        // Cropped: the model's marks to the region, annotations to the annotation crop when it is on; the region's frame when it is visible.
        if (crop != null)
        {
            crop.Marks(marks);
            if (crop.Crop.Visible) marks.Add(crop.Frame(view.Id));
        }
        // The marks' pens: those drawn under the model (rooms' fills) go first, the others over it; fills before lines in each.
        // A drafted element given a place in the view's draw order (decision 339) draws in that order instead, in runs: a
        // run takes the next element until one with a fill or a picture comes after lines, so a fill covers what is under it.
        var underPens = new Dictionary<string, Pen>();
        var markPens = new Dictionary<string, Pen>();
        static void Into(Dictionary<string, Pen> into, ViewMark mk, string fillLayer, bool print)
        {
            foreach (var (loops, color) in mk.Fills)
            {
                // A mark's own fill layer (a wipeout's, in-app report #310) is a pen of its own; the others share their colour's.
                var key = mk.FillLayer == null ? "FILL:" + color : $"FILL:{mk.FillLayer}:{color}";
                if (!into.TryGetValue(key, out var pen)) into[key] = pen = new Pen(mk.FillLayer ?? fillLayer, null, 0, color, null);
                pen.Loops.AddRange(loops);
                // A solid hatch goes with the fill pens: DXF finds its loops there (decision 1054).
                if (mk.Hatches.Count > 0) foreach (var h in mk.Hatches.Where(h => h.Solid)) if (!pen.Hatches.Contains(h)) pen.Hatches.Add(h);
            }
            HashSet<Pen>? curved = mk.Curves.Count > 0 || mk.Paths.Count > 0 || mk.Hatches.Count > 0 || mk.Dimensions.Count > 0 ? [] : null;
            foreach (var (la, lb, layer, width, color, dash) in mk.Lines)
            {
                if (layer == "PICK" || (print && layer == ConstructionLayer)) continue;
                var key = $"{layer}:{color}:{width}:{(dash == null ? "" : string.Join(" ", dash))}";
                if (!into.TryGetValue(key, out var pen)) into[key] = pen = new Pen(layer, color, width, null, dash);
                pen.Segments.Add((la, lb));
                curved?.Add(pen);
            }
            // The mark's exact curves go with every pen its lines went to: DXF finds which of their chords lie on them.
            if (curved != null) foreach (var pen in curved) { pen.Curves.AddRange(mk.Curves); pen.Paths.AddRange(mk.Paths); pen.Hatches.AddRange(mk.Hatches.Where(h => !h.Solid)); pen.Dimensions.AddRange(mk.Dimensions); }
            foreach (var (t, color) in mk.Texts)
            {
                var key = "TEXT:" + color;
                if (!into.TryGetValue(key, out var pen)) into[key] = pen = new Pen("TEXT", color, 0, null, null);
                pen.Texts.Add(t);
            }
        }
        // The drafting not numbered draws in its stack's order too, over the numbered (in-app report #231, decision 1162): two
        // filled shapes, the later on top, its fill over the earlier's fill and outline; each fill a pen of its own where it
        // overlaps another, so two of one colour no longer cancel (even-odd) where they overlap.
        // What a mark covers in the view (its fills, lines, pictures, texts by their height and length); null when nothing.
        (Vec2 Min, Vec2 Max)? MarkBox(ViewMark mk)
        {
            var (x0, y0, x1, y1) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            void Add(Vec2 p) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            foreach (var (loops, _) in mk.Fills) foreach (var l in loops) foreach (var p in l) Add(p);
            foreach (var l in mk.Lines) if (l.Layer != "PICK") { Add(l.A); Add(l.B); }
            foreach (var img in mk.Images) foreach (var p in img.Corners) Add(p);
            foreach (var (t, _) in mk.Texts)
            {
                var r = t.Height * scale / 1000 * (t.Text.Length * 0.6 + 1);
                Add(t.At - new Vec2(r, r));
                Add(t.At + new Vec2(r, r));
            }
            return x0 <= x1 ? (new Vec2(x0, y0), new Vec2(x1, y1)) : null;
        }
        static bool Overlap((Vec2 Min, Vec2 Max)? a, (Vec2 Min, Vec2 Max)? b) =>
            a is { } p && b is { } q && p.Min.X <= q.Max.X && q.Min.X <= p.Max.X && p.Min.Y <= q.Max.Y && q.Min.Y <= p.Max.Y;
        static (Vec2 Min, Vec2 Max)? Union((Vec2 Min, Vec2 Max)? a, (Vec2 Min, Vec2 Max)? b) =>
            a is not { } p ? b : b is not { } q ? a : (new Vec2(Math.Min(p.Min.X, q.Min.X), Math.Min(p.Min.Y, q.Min.Y)), new Vec2(Math.Max(p.Max.X, q.Max.X), Math.Max(p.Max.Y, q.Max.Y)));
        var stackAt = new Dictionary<string, int>();
        {
            var (stack, _) = DrawOrder.Stack(m, view.Id);
            for (var i = 0; i < stack.Count; i++) stackAt[stack[i].Id] = i;
        }
        const double Unnumbered = 1e9;
        double OrderOf(ViewMark mk) => !mk.Under && !mk.Pick && mk.Owner != null && m.Get(mk.Owner) is { } owner && DrawOrder.OnView(owner, view.Id)
            ? DrawOrder.Of(owner) is var n && n != 0 ? n : Unnumbered + stackAt.GetValueOrDefault(owner.Id) : 0;
        var ordered = new List<(ViewMark Mark, double Order)>();
        var free = new List<ViewMark>();
        foreach (var mk in marks)
        {
            var o = OrderOf(mk);
            if (o != 0) ordered.Add((mk, o)); else free.Add(mk);
        }
        ordered = [.. ordered.OrderBy(x => x.Order)];
        var behindPens = new List<Pen>();
        var overPens = new List<Pen>();
        if (withMarks)
        {
            Dictionary<string, Pen>? run = null;
            var runBehind = false;
            // What the run has drawn so far (its ink and its fills): a fill or a picture coming over it starts the next run.
            (Vec2 Min, Vec2 Max)? drawn = null;
            void Close()
            {
                if (run == null) return;
                (runBehind ? behindPens : overPens).AddRange(run.Values.OrderBy(p => p.Images.Count > 0 ? 0 : p.Fill != null ? 1 : 2));
                run = null;
            }
            foreach (var (mk, order) in ordered)
            {
                var covers = mk.Fills.Count > 0 || mk.Images.Count > 0;
                var box = MarkBox(mk);
                if (run == null || runBehind != order < 0 || covers && Overlap(drawn, box)) { Close(); run = []; (drawn, runBehind) = (null, order < 0); }
                Into(run, mk, "DRAFT-FILL", print);
                if (mk.Images.Count > 0)
                {
                    if (!run.TryGetValue("IMAGE", out var pic)) run["IMAGE"] = pic = new Pen("IMAGE", null, 0, null, null);
                    pic.Images.AddRange(mk.Images);
                }
                drawn = Union(drawn, box);
            }
            Close();
        }
        // A mark that masks (a text's background) after the others, each its own pens: its fill covers their lines and the masks before it.
        var maskPens = new List<Pen>();
        // A surface's marks drawn under the model hidden where the plan sees the model over the surface (forum topic 421, decision 1771).
        if (withMarks && spec.Kind == "plan" && laid == null && free.Any(mk => mk.Under && mk.Top != null))
        {
            var over = new PlanMasks.Over(drawnParts, spec);
            foreach (var mk in free) if (mk.Under) over.Hide(mk);
        }
        foreach (var mk in withMarks ? free : [])
            if (mk.Masks && !mk.Under)
            {
                var own = new Dictionary<string, Pen>();
                Into(own, mk, "DRAFT-FILL", print);
                maskPens.AddRange(own.Values.OrderBy(p => p.Fill != null ? 0 : 1));
            }
            else Into(mk.Under ? underPens : markPens, mk, mk.Under ? "ROOM-FILL" : "DRAFT-FILL", print);
        // What is drawn under the model (a room's finish hatch, its pattern) cut away under the furniture (forum topic 294).
        if (masks.Count > 0) foreach (var up in underPens.Values) PlanMasks.Clip(up, masks);
        pens.InsertRange(0, underPens.Values.OrderBy(p => p.Fill != null ? 0 : 1));
        // Drafting sent behind the model: over the rooms' fills, under the model's own pens.
        pens.InsertRange(underPens.Count, behindPens);
        // Pictures (an orthophoto) under all of it.
        if (withMarks && free.SelectMany(mk => mk.Images).ToList() is { Count: > 0 } images)
        {
            var pictures = new Pen("IMAGE", null, 0, null, null);
            pictures.Images.AddRange(images);
            if (crop is { Turn: 0 }) pictures.Clip = (crop.Model.Min.X, crop.Model.Min.Y, crop.Model.Max.X, crop.Model.Max.Y);
            pens.Insert(0, pictures);
        }
        pens.AddRange(overPens);
        pens.AddRange(markPens.Values.OrderBy(p => p.Fill != null ? 0 : 1));
        pens.AddRange(maskPens);
        // On the screen, a sheet's paper shows the sheet under what is drawn on it (never printed: the sheet prints itself).
        if (paper && !print) pens.InsertRange(0, PaperViews.Underlay(q, view));
        // What a click takes first: what is on top (the unnumbered marks, then the numbered ones from the top down, those behind the model last).
        marks = [.. free, .. Enumerable.Reverse(ordered).Select(x => x.Mark)];
        // What the view shows: the drawing and its annotations (a text counted by its anchor and height).
        var pts = new List<Vec2>();
        // Cropped: the region itself, and the annotations left (the model drawn inside it).
        if (crop != null) pts.AddRange(crop.Corners(crop.Model));
        else if (drawing.Bounds is { } b) pts.AddRange([b.Min, b.Max]);
        foreach (var mk in marks)
        {
            if (crop != null && ViewCrops.Active.OfModel(mk)) continue;
            foreach (var l in mk.Lines) pts.AddRange([l.A, l.B]);
            foreach (var (t, _) in mk.Texts) pts.AddRange([t.At, t.At + new Vec2(0, t.Height * scale / 1000)]);
            // A point cloud's slice is what the view shows of it (an orthophoto is not counted: it reaches far past the model).
            foreach (var img in mk.Images) if (img.ImageId.StartsWith("pointcloud:", StringComparison.Ordinal)) pts.AddRange(img.Corners);
        }
        (Vec2, Vec2)? bounds = pts.Count > 0 ? (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y))) : null;
        // A sheet's paper fits the paper; a board's (audit S11 stage 2) what is drawn on it and its guides.
        if (paper) bounds = !PaperViews.IsBoard(m, view) ? PaperViews.Bounds(m, view)
            : PaperViews.Bounds(m, view) is not var (g0, g1) ? bounds
            : bounds is var (b0, b1) ? (new Vec2(Math.Min(b0.X, g0.X), Math.Min(b0.Y, g0.Y)), new Vec2(Math.Max(b1.X, g1.X), Math.Max(b1.Y, g1.Y))) : (g0, g1);
        // Drawn outlines' arcs and elliptical edges (floors, ceilings, rooms, balconies, platforms) beside their chords, for DXF: on a plan.
        if (spec.Kind == "plan" && !paper && laid == null) OutlineCurves.Attach(m, pens, p => spec.Frame.Map(new Vec3(p.X, p.Y, 0)));
        double? depth = spec.Kind == "section" && spec.Below < ViewRanges.Unlimited ? spec.Below : null;
        // A section or elevation always sees forward from its cut; with no depth its far limit is open (PositiveInfinity here, null in the drawing).
        double? clip = spec.Kind is "section" or "elevation" ? (spec.Below < ViewRanges.Unlimited ? spec.Below : double.PositiveInfinity) : null;
        // A developed section: where each piece lies in the model, and the stations (developed x) it covers.
        var frames = spec.Kind == "section" && Pieces(q, view) is { Count: > 1 } ps
            ? ps.Select(p => (p.Spec.Frame, p.Station, p.Station + p.Spec.Span!.Value.Max, p.Spec.Below < ViewRanges.Unlimited ? p.Spec.Below : (double?)double.PositiveInfinity)).ToList()
            : null;
        return new Rendered(pens, marks, bounds, scale, spec.Kind, null, spec.Kind == "plan" ? ViewRanges.Problems(Range(m, view)) : [], lineworkOrphans, paper ? null : spec.Frame, depth, frames)
        {
            Window = spec.Span is { } sp && spec.Rise is { } rs ? (new Vec2(sp.Min, rs.Min), new Vec2(sp.Max, rs.Max)) : null,
            Generated = drawing,
            Seen = seenSurfaces,
            Fit = !paper && crop == null && spec.Kind is "section" or "elevation" ? FitOf(drawing.Bounds, marks) : null,
            Clip = clip,
        };
    }

    /// <summary>The visible interval along a view's direction as the interface reads it: from its cut, to its far limit (null when open).</summary>
    static JsonObject ClipJson(double clip) => new() { ["from"] = 0, ["to"] = double.IsPositiveInfinity(clip) ? (JsonNode?)null : JsonValue.Create(Math.Round(clip, 9)) };

    /// <summary>The view drawn, for the interface: its pens, annotations, bounds and problems.</summary>
    public static JsonObject Drawing(IQueryContext q, Entity view) => DrawingOf(q, view, Render(q, view));

    /// <summary>A view already rendered (<see cref="Render"/>), for the interface: as <see cref="Drawing"/>.</summary>
    public static JsonObject DrawingOf(IQueryContext q, Entity view, Rendered r)
    {
        if (r.Problem != null) return new JsonObject { ["problem"] = r.Problem, ["pens"] = new JsonArray() };
        var book = DraftingResources.Book(q.Model);
        // The categories whose finish layers the view leaves out (its style by its kind, topic #30; or every finish): what the interface does not snap to.
        var style = ViewStyles.Of(q.Model, view);
        var hiddenFinishes = style.Layers != "all" ? ["walls", "slabs"] : VisibilityGraphics.Of(q.Model, view).FinishesHidden.Order().ToList();
        // The layers' roles its partial structure display leaves out of every layered element (decision 500): the core modes the insulation and membranes too.
        string[] hiddenSubs = style.Layers switch { "noFinishes" => ["finishes"], "core" or "coreLoadBearing" => ["finishes", "insulation", "membranes"], _ => [] };
        var o = new JsonObject
        {
            ["hiddenFinishes"] = new JsonArray(hiddenFinishes.Select(c => (JsonNode)c).ToArray()),
            ["structure"] = style.Layers,
            ["hiddenSubs"] = new JsonArray(hiddenSubs.Select(c => (JsonNode)c).ToArray()),
            ["kind"] = r.Kind,
            ["scale"] = r.Scale,
            // Its level of development: the plan items drawn only at some levels (decision 1022) are picked and snapped to by it.
            ["lod"] = ViewDetail.Of(q.Model, view),
            ["lineCap"] = book.LineCap,
            ["units"] = book.Units,
            ["pens"] = new JsonArray(r.Pens.Select(p => (JsonNode)p.ToJson()).ToArray()),
            // What a click on an annotation selects, and where its points snap.
            ["marks"] = new JsonArray(r.Marks.Where(x => x.Owner != null).Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.Owner,
                ["segments"] = new JsonArray(x.Lines.Select(l => (l.A, l.B)).Concat(x.Edges).SelectMany(l => new[] { l.A.X, l.A.Y, l.B.X, l.B.Y }).Select(v => (JsonNode)Math.Round(v, 5)).ToArray()),
                ["hit"] = x.Hit is { } hit ? new JsonObject
                {
                    ["solid"] = hit.Solid,
                    ["loops"] = new JsonArray(hit.Loops.Select(l => (JsonNode)new JsonArray(l.SelectMany(p => new[] { p.X, p.Y }).Select(v => (JsonNode)Math.Round(v, 5)).ToArray())).ToArray()),
                } : null,
                ["snaps"] = new JsonArray(x.Snaps.SelectMany(p => new[] { p.X, p.Y }).Select(v => (JsonNode)Math.Round(v, 5)).ToArray()),
                ["shapes"] = x.Shapes.Count > 0 ? new JsonArray(x.Shapes.Select(sh => (JsonNode)sh.DeepClone()).ToArray()) : null,
                ["data"] = x.Data?.DeepClone(),
                ["pick"] = x.Pick ? true : null,
                // Drafting sent behind the model (decision 339): a click takes the model's element there first.
                ["behind"] = x.Owner != null && q.Model.Get(x.Owner) is { } oe && DrawOrder.OnView(oe, view.Id) && DrawOrder.Of(oe) < 0 ? true : null,
            }).ToArray()),
        };
        if (r.Bounds is { } b) o["bounds"] = new JsonArray(b.Min.X, b.Min.Y, b.Max.X, b.Max.Y);
        // The links held apart it shows, by their boxes (decision 4490: their elements' pick marks are asked near the cursor instead).
        if (LinkedModels.BoxesIn(q, view, r.Frame) is { } linkBoxes) o["links"] = linkBoxes;
        if (r.Fit is { } fb && fb != r.Bounds) o["fit"] = new JsonArray(fb.Min.X, fb.Min.Y, fb.Max.X, fb.Max.Y);
        if (r.Kind == "plan") o["problems"] = new JsonArray(r.RangeProblems.Select(x => (JsonNode)x).ToArray());
        if (r.LineworkOrphans is { Count: > 0 } lo) o["lineworkOrphans"] = new JsonArray(lo.Select(x => (JsonNode)x).ToArray());
        // Where the drawing lies in the model: a drawing point (x, y) is origin + right·x + up·y; dir looks into the scene (the 3D view's section box).
        if (r.Frame is { } fr)
        {
            static JsonArray V(Vec3 v) => new(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9));
            o["frame"] = new JsonObject { ["origin"] = V(fr.Origin), ["right"] = V(fr.Right), ["up"] = V(fr.Up), ["dir"] = V(fr.Dir) };
            if (r.Depth is { } dp) o["depth"] = dp;
            if (r.Clip is { } clip) o["clip"] = ClipJson(clip);
            // A developed section: each piece's frame and the stretch of x (its stations) it covers; a drawing point (x, y) lies on the piece whose stretch holds x, at x − x0.
            if (r.Frames is { Count: > 1 } frames)
                o["frames"] = new JsonArray(frames.Select(f => (JsonNode)new JsonObject
                {
                    ["origin"] = V(f.Frame.Origin), ["right"] = V(f.Frame.Right), ["up"] = V(f.Frame.Up), ["dir"] = V(f.Frame.Dir), ["x0"] = Math.Round(f.X0, 6), ["x1"] = Math.Round(f.X1, 6),
                    ["clip"] = f.Clip is { } fc ? ClipJson(fc) : null,
                }).ToArray());
        }
        return o;
    }

    /// <summary>The systems a plan's DXF can be written in: the plan's own (its internal origin), the project base point's, the map's.</summary>
    public static readonly string[] DxfCoords = ["internal", "project", "map"];

    /// <summary>
    /// A view as DXF at real size, y up, its texts and dashes as high as on paper at its scale. In the plan's own
    /// coordinates (millimetres from the internal origin), the project base point's (millimetres from it), or, for
    /// a plan of a georeferenced project, the map's (decision 447): eastings and northings in metres through the
    /// survey point, turned to true north (<see cref="GeoRef.ToMap"/>), so the drawing lands on a cadastral DXF.
    /// </summary>
    /// <param name="profile">A DXF export profile's id (forum topic 361, decision 1512): its layer map, colours, hatches, metadata; null: the classic DXF.</param>
    public static byte[] Dxf(IQueryContext q, Entity view, string coords = "internal", string? profile = null)
    {
        var chosen = DxfExports.Find(q.Model, profile);
        Rendered r;
        using (DxfExports.Scope(chosen?.Profile)) r = RenderCore(q, view, false, true, true, coords == "internal");
        if (!DxfCoords.Contains(coords)) throw new CommandException($"A DXF is written in internal, project or map coordinates, not {coords}.");
        if (coords != "internal" && r.Kind != "plan") throw new CommandException("Only a plan is written in project or map coordinates: a section or elevation has no place on the map.");
        if (coords == "map" && Location.Survey(q.Model) == null) throw new CommandException("The project has no survey point: Manage → Location ties it to the map first.");
        var basePt = Location.Base(q.Model).At;
        var north = Location.Base(q.Model).NorthAngle ?? 0;
        // A model point (metres) in the file's units; an angle (degrees, anticlockwise) turned as the plan turns to the map.
        Func<Vec2, Vec2> place = coords switch
        {
            "map" => p => { var (e, n) = GeoRef.ToMap(q.Model, p); return new Vec2(e, n); },
            "project" => p => (p - basePt) * 1000,
            _ => p => p * 1000,
        };
        var unit = coords == "map" ? 1.0 : 1000.0;
        var turn = coords == "map" ? -north : 0;
        // A turned plan (decision 526) is written in its own coordinates as it shows, turned about the internal origin, its texts readable;
        // the base point's and the map's are systems of their own, to lay over other drawings, so they stay as they are.
        var viewTurn = coords == "internal" ? Turn(q.Model, view) : 0;
        var source = viewTurn == 0 ? r.Pens : r.Pens.Select(p => Turning.Turned(p, viewTurn, r.Scale / 1000)).ToList();
        var pens = source.Select(p =>
        {
            var o = new Pen(p.Layer, p.Stroke, p.Width, p.Fill, p.Dash?.Select(v => v * r.Scale * unit / 1000).ToArray()) { Source = p.Source?.Map(place) };
            o.Segments.AddRange(p.Segments.Select(s => (place(s.A), place(s.B))));
            o.Curves.AddRange(p.Curves.Select(c => c.Map(place)));
            o.Paths.AddRange(p.Paths.Select(x => x.Map(place)).OfType<PenPath>());
            o.Hatches.AddRange(p.Hatches.Select(x => x.Map(place)).OfType<PenHatch>());
            o.Dimensions.AddRange(p.Dimensions.Select(x => x.Map(place)));
            o.Loops.AddRange(p.Loops.Select(l => (IReadOnlyList<Vec2>)l.Select(place).ToList()));
            o.Texts.AddRange(p.Texts.Select(t => t with { At = place(t.At), Height = t.Height * r.Scale * unit / 1000, Angle = t.Angle + turn }));
            return o;
        }).ToList();
        // DxfWriter.Page flips y on a page; a model drawing is y up already: give it a page of height 0 mirrored back.
        var flipped = pens.Select(p =>
        {
            var o = new Pen(p.Layer, p.Stroke, p.Width, p.Fill, p.Dash) { Source = p.Source?.Map(v => new Vec2(v.X, -v.Y)) };
            o.Segments.AddRange(p.Segments.Select(s => (new Vec2(s.A.X, -s.A.Y), new Vec2(s.B.X, -s.B.Y))));
            o.Curves.AddRange(p.Curves.Select(c => c.Map(v => new Vec2(v.X, -v.Y))));
            o.Paths.AddRange(p.Paths.Select(x => x.Map(v => new Vec2(v.X, -v.Y))).OfType<PenPath>());
            o.Hatches.AddRange(p.Hatches.Select(x => x.Map(v => new Vec2(v.X, -v.Y))).OfType<PenHatch>());
            o.Dimensions.AddRange(p.Dimensions.Select(x => x.Map(v => new Vec2(v.X, -v.Y))));
            o.Loops.AddRange(p.Loops.Select(l => (IReadOnlyList<Vec2>)l.Select(v => new Vec2(v.X, -v.Y)).ToList()));
            o.Texts.AddRange(p.Texts.Select(t => t with { At = new Vec2(t.At.X, -t.At.Y) }));
            return o;
        }).ToList();
        var where = coords switch
        {
            "map" => $" · {Location.CrsLabel(q.Model) ?? "map"} coordinates, metres",
            "project" => " · from the project base point, mm",
            _ => "",
        };
        var comment = $"Lapin · {view.Name} · 1:{r.Scale:0}{where}" + (chosen is { } c ? DxfExports.Comment(c.Profile, c.Map) : "");
        return Lapin.Drawing.Export.DxfWriter.Page(new Lapin.Drawing.Export.PaperPage(0, 0, flipped), comment, coords == "map" ? 6 : 4,
            options: chosen is { } o ? DxfExports.Options(q.Model, o.Profile, o.Map, q.Services) : null);
    }

    /// <summary>
    /// The views' own marks: on a plan, every section's line (a thin chain line,
    /// a heavy stroke at either end, an arrow at either end looking the way the
    /// section looks, its name beyond); on a section or elevation, the levels
    /// (a fine line across, a marker and the level's name and elevation).
    /// Sized from the view's scale, so they read the same on paper.
    /// </summary>
    static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        var m = c.Model;
        var text = Standards.ResolveText(c.Book, []);
        var k = c.Scale / 100;
        if (c.Kind == "plan")
        {
            foreach (var v in m.OfClass(Class).Where(v => v.Str("kind") == "section" && SectionMarkers.Shows(m, c.View, v)))
            {
                // Its line (a jogged or curved one as drawn, an alignment as it is now), the strokes and arrows at its ends, each arrow looking left of its piece.
                var (path, _, _) = SectionPaths.Resolve(m, c.Services, v);
                if (path == null) continue;
                var pieces = SectionPaths.Pieces(path);
                if (pieces.Count == 0) continue;
                var (first, last) = (pieces[0], pieces[^1]);
                var mk = new ViewMark(v.Id);
                // Its symbol's size and its text's height: its own, else the project's (decision 455).
                var (size, textHeight) = SectionMarkers.Sizes(c.Book, v, text);
                var u = size * c.Mm;
                var (arrow, head) = (0.7 * u, 0.25 * u);
                var u0 = (first.B - first.A) * (1 / first.Length);
                var u1 = (last.B - last.A) * (1 / last.Length);
                // Its heads and its cut line as this plan draws them (forum topic 565): the plan's own, else the section's, else
                // the project's; nothing set, both heads and the whole line, as always.
                var drawn = SectionEnds.In(c.Book, c.View, v, plan: true);
                var (headA, headB) = (MarkDisplay.AtStart(drawn.Ends), MarkDisplay.AtEnd(drawn.Ends));
                switch (drawn.Line)
                {
                    case "whole":
                        mk.Polyline(path, false, "SECTION", Pens.Default.Hatch, dash: LineStyles.DashOf("center"));
                        mk.Line(first.A, first.A + u0 * Math.Min(0.8 * u, first.Length / 3), "SECTION", Pens.Default.Cut).Line(last.B, last.B - u1 * Math.Min(0.8 * u, last.Length / 3), "SECTION", Pens.Default.Cut);
                        break;
                    case "ends":
                        // Short heavy segments at its ends only (GB/T 50001's cut position lines), at the ends with a head.
                        foreach (var piece in SectionEnds.Segments(path, drawn.Length * c.Mm, headA, headB)) mk.Polyline(piece, false, "SECTION", Pens.Default.Cut);
                        break;
                }
                // Each head (its arrow and name) where its end is, or moved off it (decision 460: headA, headB), a fine leader back.
                var heads = new JsonArray();
                foreach (var (key, end, look) in new[] { ("a", first.A, u0.Perp), ("b", last.B, u1.Perp) })
                {
                    if (key == "a" ? !headA : !headB) continue;
                    // A symbol of the user's for the head (docs/plan-user-extensibility.md §3.3): this end's own, else the section's, else the project's; none, Lapin's arrow.
                    var headSymbol = SymbolSlots.SectionHeadFor(m, v, key);
                    var off = SectionHeads.Offset(v, key);
                    var foot = end + off;
                    if (off.Length > 1e-9) mk.Line(end, foot, "SECTION", Pens.Default.Hatch);
                    var tip = foot + look * arrow;
                    // Its +y the way the section looks, its +x out along the line at either end (turned over at the start).
                    if (headSymbol != null) SymbolSlots.Draw(c, mk, headSymbol, foot, look, key == "a", size / Standards.DefaultMarkSize, "SECTION", "#000000", SymbolSlots.MarkTokens(m, v));
                    else
                    mk.Line(foot, tip, "SECTION", Pens.Default.Seen)
                      .Line(tip, tip - look * head + look.Perp * (head * 0.5), "SECTION", Pens.Default.Seen)
                      .Line(tip, tip - look * head - look.Perp * (head * 0.5), "SECTION", Pens.Default.Seen)
                      .Text(new PenText(tip + look * (0.35 * u), SymbolSlots.MarkerText(v), textHeight, Baseline: "middle", Font: text.Font));
                    heads.Add((JsonNode)new JsonObject { ["end"] = key, ["at"] = new JsonArray(Math.Round(tip.X, 6), Math.Round(tip.Y, 6)), ["offset"] = new JsonArray(Math.Round(off.X, 6), Math.Round(off.Y, 6)) });
                }
                mk.Data = new JsonObject { ["heads"] = heads };
                mk.Snaps.AddRange(path);
                yield return mk;
            }
            // The elevations' markers (decision 456): their line, as far as each reaches, and the symbol looking at the building.
            foreach (var mark in ElevationMarkers.Marks(c, text)) yield return mark;
        }
        else if (c.Drawing.Bounds is { } bounds && c.View.Str("kind") != RefPlanes.Kind)
        {
            if (c.Kind == "section" && SectionMarks(c, bounds, k, text) is { } section) yield return section;
            // The other sections' markers where their planes cut this view (decision 223).
            foreach (var trace in SectionMarkers.Traces(c)) yield return trace;
            var (x0, x1) = (bounds.Min.X - 1.0 * k, bounds.Max.X + 1.5 * k);
            // The levels across a drawing whose up is the model's (not on a level or a leaning work plane), as the view's datum writes them.
            var datum = LevelDatum.Of(c);
            foreach (var storey in Math.Abs(c.Frame.Up.Z) > 0.999 ? Spatial.Storeys(m) : [])
            {
                var z = storey.Num("elevation");
                var y = c.Frame.Map(new Vec3(c.Frame.Origin.X, c.Frame.Origin.Y, z)).Y;
                // A section across an element is a window: only the levels within it, and none on a horizontal cut.
                if (AcrossSections.Is(c.View) && (Math.Abs(c.Frame.Dir.Z) > 0.5 || y < bounds.Min.Y - 1.0 * k || y > bounds.Max.Y + 1.0 * k)) continue;
                var mk = new ViewMark(storey.Id);
                // The view may draw it in part (forum topic 552, decision 3871): its line or not, its marker on the
                // right (as always), on the left, on both sides or on neither.
                var part = MarkDisplay.Of(c.View, MarkDisplay.Levels, storey.Id);
                if (part.Line ?? true) mk.Line(new Vec2(x0, y), new Vec2(x1, y), "LEVEL", Pens.Default.Hidden, "#555555", LineStyles.DashOf("center"));
                var ends = part.Ends ?? "end";
                // The marker standing on the line (its style and size the project's: an open triangle, one half black as the
                // Romanian standard has it, a black one, or a tick), the level's name and elevation beside it (outward on the left).
                var (style, size) = LevelMark(Spatial.Project(m));
                var t = size * c.Mm;
                var w = t / Math.Sqrt(3);
                const string ink = "#222222";
                // A symbol of the user's for the marker (the storey's own, else the project's): standing on the line's end, with the level's name and elevation.
                var levelSymbol = SymbolSlots.SymbolFor(m, "levelHead", storey);
                // Where the interface finds the level (forum topic 404, decision 4984): its line's ends and height in the view, its
                // elevation, and each marker's label (its anchor point and side), so a click on the marker's number types a new one.
                var labels = new JsonArray();
                mk.Data = new JsonObject { ["level"] = new JsonObject { ["z"] = z, ["y"] = Math.Round(y, 6), ["x0"] = Math.Round(x0, 6), ["x1"] = Math.Round(x1, 6), ["labels"] = labels } };
                foreach (var (x, left) in new[] { (x0, true), (x1, false) })
                {
                    if (left ? !MarkDisplay.AtStart(ends) : !MarkDisplay.AtEnd(ends)) continue;
                    var (apex, lo, hi, mid) = (new Vec2(x, y), new Vec2(x - w, y + t), new Vec2(x + w, y + t), new Vec2(x, y + t));
                    if (levelSymbol != null)
                    {
                        var levelName = storey.Name;
                        var levelText = datum.Text(z, c.Book);
                        SymbolSlots.Draw(c, mk, levelSymbol, apex, new Vec2(0, 1), false, size / DefaultLevelMarkSize, "LEVEL", ink, key => key switch
                        {
                            "level.name" or "attr.name" => (true, levelName),
                            "level.elevation" or "attr.level" => (true, levelText),
                            "level.z" => (true, z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                            "level.altitude" => (true, datum.AltitudeOf(z, c.Book)),
                            "level.relative" => (true, datum.LevelOf(z, c.Book)),
                            "level.tie" => (true, datum.Tie(c.Book)),
                            _ => (false, null),
                        });
                        continue;
                    }
                    switch (style)
                    {
                        case "tick": mk.Line(apex, mid, "LEVEL", Pens.Default.Cut, ink); break;
                        case "filled": mk.Fills.Add(([new[] { apex, lo, hi }], ink)); mk.Polyline([apex, lo, hi], true, "LEVEL", Pens.Default.Seen, ink); break;
                        case "half": mk.Fills.Add(([new[] { apex, lo, mid }], ink)); mk.Polyline([apex, lo, hi], true, "LEVEL", Pens.Default.Seen, ink); mk.Line(apex, mid, "LEVEL", Pens.Default.Seen, ink); break;
                        default: mk.Polyline([apex, lo, hi], true, "LEVEL", Pens.Default.Seen, ink); break;
                    }
                    var label = $"{storey.Name} {datum.Text(z, c.Book, plusAtZero: true)}";
                    labels.Add((JsonNode)new JsonObject { ["at"] = new JsonArray(Math.Round(left ? x - w - 1.0 * c.Mm : x + w + 1.0 * c.Mm, 6), Math.Round(y + t * 0.2, 6)), ["side"] = left ? "start" : "end", ["height"] = text.Height });
                    mk.Text(left
                        ? new PenText(new Vec2(x - w - 1.0 * c.Mm, y + t * 0.2), label, text.Height, Anchor: "end", Font: text.Font)
                        : new PenText(new Vec2(x + w + 1.0 * c.Mm, y + t * 0.2), label, text.Height, Anchor: "start", Font: text.Font), "#555555");
                }
                yield return mk;
            }
        }
    }

    public static readonly string[] LevelMarkStyles = ["open", "half", "filled", "tick"];
    public const double DefaultLevelMarkSize = 5;

    /// <summary>The level marker's style and size (paper mm) from the project's view defaults (<c>viewDefaults.levelMark</c>): an open triangle of 5 mm unless set.</summary>
    public static (string Style, double Size) LevelMark(Entity? project)
    {
        var o = project?.Attrs["viewDefaults"]?["levelMark"] as JsonObject;
        var style = (string?)o?["style"] is { } s && LevelMarkStyles.Contains(s) ? s : "open";
        var size = Json.Number(o?["size"]) is { } n && n >= 1 && n <= 20 ? n : DefaultLevelMarkSize;
        return (style, size);
    }

    /// <summary>The colour reference planes are drawn in, in 2D (the 3D view draws them in the same).</summary>
    public const string RefPlaneColor = "#2b7a9e";

    /// <summary>
    /// The reference planes (docs/plan-studio-thick.md) where they cut the view's plane: a dashed line across the view's
    /// extent with the plane's name beyond its end, picked as the plane (the mark's owner), on the construction layer and
    /// only for the screen, so it is never printed. A plane parallel to the view is not drawn (it cuts nothing of it); a
    /// developed section shows the cut on each of its pieces; a plane's own view draws no other plane.
    /// </summary>
    static IEnumerable<ViewMark> RefPlaneMarks(ViewContext c)
    {
        var m = c.Model;
        if (c.Kind == "3d" || c.View.Str("kind") == RefPlanes.Kind) yield break;
        var planes = m.OfClass(Class).Where(v => v.Str("kind") == RefPlanes.Kind).ToList();
        if (planes.Count == 0 || c.Drawing.Bounds is not { } bounds) yield break;
        var k = c.Scale / 100;
        var text = Standards.ResolveText(c.Book, []);
        var margin = 1.0 * k;
        var (x0, x1, y0, y1) = (bounds.Min.X - margin, bounds.Max.X + margin, bounds.Min.Y - margin, bounds.Max.Y + margin);
        var frames = ViewPlanes(c, x0, x1);
        // Where each plane cuts the view's first piece: what a labelled dimension between two is drawn across.
        var cuts = new Dictionary<string, (Vec2 A, Vec2 B)>();
        var marks = new List<ViewMark>();
        // A plane named as a storey (a part document's Ref. Level) lies on that storey's level line: the level's head names it once.
        var levels = m.OfClass(IfcClass.BuildingStorey).Select(s => s.Name).Where(n => !string.IsNullOrEmpty(n)).ToHashSet();
        foreach (var v in planes)
        {
            var plane = RefPlanes.Of(v);
            var named = !(Math.Abs(plane.Normal.Z) > 0.999 && levels.Contains(v.Name ?? ""));
            var mk = new ViewMark(v.Id);
            var first = true;
            foreach (var (view, fx0, fx1) in frames)
            {
                if (fx1 - fx0 < 1e-6 || PlaneCut(view, plane, fx0, fx1, y0, y1) is not var (a, b)) { first = false; continue; }
                if (first) cuts[v.Id] = (a, b);
                first = false;
                mk.Line(a, b, ConstructionLayer, Pens.Default.Hatch, RefPlaneColor, LineStyles.DashOf("dashed"));
                // The name past the end that lies up or to the right.
                var (tail, head) = b.Y > a.Y + 1e-9 || (Math.Abs(b.Y - a.Y) <= 1e-9 && b.X >= a.X) ? (a, b) : (b, a);
                var u = (head - tail).Normalized();
                if (named) mk.Text(new PenText(head + u * (0.3 * k), v.Name ?? "", text.Height, Anchor: u.X < -0.5 ? "end" : "start", Baseline: "middle", Font: text.Font), RefPlaneColor);
                mk.Snaps.AddRange([a, b]);
            }
            if (mk.Lines.Count > 0) marks.Add(mk);
        }
        // A labelled dimension between two parallel planes (a part document's, docs/plan-parts-editor-window.md §4.2): from the plane
        // it is measured from to this one, near the traces' start, its label over its middle, in the planes' colour.
        foreach (var v in planes)
        {
            if (v.Str(DimFromKey) is not { } fromId || v.Str(DimTextKey) is not { Length: > 0 } label) continue;
            if (!cuts.TryGetValue(v.Id, out var to) || !cuts.TryGetValue(fromId, out var from)) continue;
            var dir = to.B - to.A;
            if (dir.Length < 1e-9) continue;
            var u = dir.Normalized();
            var fu = from.B - from.A;
            if (fu.Length < 1e-9 || Math.Abs(Math.Abs(u.X * fu.Normalized().Y - u.Y * fu.Normalized().X)) > 1e-6) continue;
            var p = to.A + u * (0.6 * k);
            var q = from.A + u * Vec2.Dot(p - from.A, u);
            if ((p - q).Length < 1e-6) continue;
            var mk = marks.FirstOrDefault(x => x.Owner == v.Id) ?? new ViewMark(v.Id);
            var along = (p - q).Normalized();
            var across = new Vec2(-along.Y, along.X);
            // A slash at each end (45°), as the view's dimensions are ticked.
            var slash = (along + across) * (0.1 * k);
            mk.Line(q, p, ConstructionLayer, Pens.Default.Hatch, RefPlaneColor, null);
            foreach (var end in new[] { p, q }) mk.Line(end - slash, end + slash, ConstructionLayer, Pens.Default.Hatch, RefPlaneColor, null);
            mk.Text(new PenText(q + (p - q) * 0.5 + across * (0.25 * k), label, text.Height, Anchor: "middle", Baseline: "middle", Font: text.Font), RefPlaneColor);
            if (!marks.Contains(mk)) marks.Add(mk);
        }
        foreach (var mk in marks) yield return mk;
    }

    /// <summary>On a reference plane: the plane a labelled dimension measures it from (a part document's, Studio's PartPlaneViews), and its label.</summary>
    public const string DimFromKey = "dimFrom";
    public const string DimTextKey = "dimText";

    /// <summary>
    /// The view's plane (its drawing's x and y on it), or a developed section's pieces, each over the x it covers within
    /// <paramref name="x0"/>..<paramref name="x1"/>: what the reference planes' and the sections' traces are cut against.
    /// </summary>
    internal static List<(WorkPlane Plane, double X0, double X1)> ViewPlanes(ViewContext c, double x0, double x1)
    {
        var m = c.Model;
        var frames = new List<(WorkPlane Plane, double X0, double X1)>();
        // A jogged line's cuts each over its stretch (a projected L's one cut too), a developed line's pieces.
        var developed = c.Kind == "section" && SectionPaths.Resolve(m, c.Services, c.View).Path is { } path && SectionPaths.Cuts(c.View, path) is { Spanned: true } cuts ? cuts.Pieces : null;
        if (developed is { Count: > 0 })
        {
            foreach (var piece in developed)
                if (PlaneOf(m, c.Services, c.View, piece.Station + piece.Length / 2) is { } wp)
                    frames.Add((wp, Math.Max(x0, piece.Station), Math.Min(x1, piece.Station + piece.Length)));
        }
        else if (c.Kind == "plan") { if (PlaneOf(m, c.Services, c.View) is { } wp) frames.Add((wp, x0, x1)); }
        else frames.Add((new WorkPlane(c.Frame.Origin, c.Frame.Right, c.Frame.Up, -c.Frame.Dir), x0, x1));
        return frames;
    }

    /// <summary>
    /// The drawing's x where a line in plan (<paramref name="a"/> to <paramref name="b"/>, a grid's axis) crosses the section's
    /// cut: its plane, or the piece whose stretch holds the crossing (a jogged section, projected or developed; a projected
    /// one's jogs cut nothing, so an axis crossing only a jog is not drawn). Null when it crosses none.
    /// </summary>
    public static double? CrossingX(ViewContext c, Vec2 a, Vec2 b)
    {
        foreach (var (wp, x0, x1) in ViewPlanes(c, double.NegativeInfinity, double.PositiveInfinity))
        {
            var (pa, pb) = (new Vec3(a.X, a.Y, wp.Origin.Z), new Vec3(b.X, b.Y, wp.Origin.Z));
            var (da, db) = (Vec3.Dot(pa - wp.Origin, wp.Normal), Vec3.Dot(pb - wp.Origin, wp.Normal));
            if (Math.Abs(da - db) < 1e-9 || da * db > 0) continue;
            var x = wp.Local(pa + (pb - pa) * (da / (da - db))).At.X;
            if (x >= x0 - 1e-6 && x <= x1 + 1e-6) return x;
        }
        return null;
    }

    /// <summary>
    /// Where <paramref name="plane"/> cuts the <paramref name="view"/>'s plane, in the view's drawing coordinates, clipped to the
    /// rectangle; null when the planes are parallel or the cut misses the rectangle.
    /// </summary>
    public static (Vec2 A, Vec2 B)? PlaneCut(WorkPlane view, WorkPlane plane, double x0, double x1, double y0, double y1)
    {
        var d = Vec3.Cross(plane.Normal, view.Normal);
        if (d.Length < 1e-6) return null;
        // A point on both: from the view's origin, within the view's plane, straight towards the other plane.
        var n = plane.Normal;
        var w = n - view.Normal * Vec3.Dot(n, view.Normal);
        var t = Vec3.Dot(plane.Origin - view.Origin, n) / Vec3.Dot(w, n);
        var at = view.Local(view.Origin + w * t).At;
        var dir = new Vec2(Vec3.Dot(d, view.Right), Vec3.Dot(d, view.Up)).Normalized();
        // Liang–Barsky: the line at + dir·s against the rectangle.
        double smin = double.NegativeInfinity, smax = double.PositiveInfinity;
        foreach (var (p0, dd, lo, hi) in new[] { (at.X, dir.X, x0, x1), (at.Y, dir.Y, y0, y1) })
        {
            if (Math.Abs(dd) < 1e-12) { if (p0 < lo || p0 > hi) return null; continue; }
            var (s0, s1) = ((lo - p0) / dd, (hi - p0) / dd);
            if (s0 > s1) (s0, s1) = (s1, s0);
            smin = Math.Max(smin, s0);
            smax = Math.Min(smax, s1);
        }
        if (smin >= smax) return null;
        return (at + dir * smin, at + dir * smax);
    }

    /// <summary>
    /// What a developed section writes over itself: a fine dashed line down each jog (where one piece ends and the next
    /// begins; none on a projected jogged section, whose pieces share one frame), and the stations along the bottom when it has them (a tick and "0+020" every step, from the station its
    /// line starts at). Null when it is a plain section with no stations.
    /// </summary>
    static ViewMark? SectionMarks(ViewContext c, (Vec2 Min, Vec2 Max) bounds, double k, TextStyle text)
    {
        var (path, station0, _) = SectionPaths.Resolve(c.Model, c.Services, c.View);
        if (path == null) return null;
        var (pieces, _) = SectionPaths.Cuts(c.View, path);
        // Projected (a jogged line's default, report #146): one frame, no jog to mark.
        var jogs = SectionPaths.Projects(c.View) ? 0 : pieces.Count - 1;
        var step = SectionPaths.Stations(c.View, c.Scale);
        if (jogs < 1 && step == null) return null;
        var mk = new ViewMark(null);
        var (y0, y1) = (bounds.Min.Y - 0.5 * k, bounds.Max.Y + 0.5 * k);
        foreach (var p in pieces.Skip(jogs < 1 ? pieces.Count : 1))
            mk.Line(new Vec2(p.Station, y0), new Vec2(p.Station, y1), "SECTION", Pens.Default.Hidden, "#777777", LineStyles.DashOf("dashed"));
        if (step is { } st)
        {
            var length = pieces.Count == 0 ? 0 : pieces[^1].Station + pieces[^1].Length;
            var tick = 1.0 * k;
            // Every round station from the line's start, and its two ends.
            var at = new SortedSet<double> { 0, length };
            for (var s = Math.Ceiling(station0 / st) * st; s <= station0 + length + 1e-9; s += st) at.Add(Math.Round(s - station0, 6));
            foreach (var x in at)
            {
                if (x < -1e-9 || x > length + 1e-9) continue;
                mk.Line(new Vec2(x, y0), new Vec2(x, y0 - tick), "SECTION", Pens.Default.Seen, "#333333");
                mk.Text(new PenText(new Vec2(x, y0 - tick - 0.4 * k), SectionPaths.Station(station0 + x), text.Height * 0.8, 0, "middle", "bottom", false, text.Font), "#333333");
            }
            mk.Line(new Vec2(0, y0), new Vec2(length, y0), "SECTION", Pens.Default.Seen, "#333333");
        }
        return mk;
    }

    /// <summary>
    /// A mark per element from its cut loops and seen lines, so a section or an elevation picks what it draws; its cut and
    /// filled loops go in the mark's data too (<c>loops</c>: x y x y … each), so a click inside a cut takes the element.
    /// </summary>
    static IEnumerable<ViewMark> PickMarks(Lapin.Drawing.Views.ViewDrawing drawing, bool hiddenLines, Dictionary<string, List<Vec2[]>>? areas = null)
    {
        var byElement = new Dictionary<string, ViewMark>();
        var loops = new Dictionary<string, JsonArray>();
        ViewMark Of(string id) => byElement.TryGetValue(id, out var mk) ? mk : byElement[id] = new ViewMark(id) { Pick = true };
        void Loop(string id, IReadOnlyList<Vec2> loop)
        {
            if (loop.Count < 3) return;
            if (!loops.TryGetValue(id, out var all)) loops[id] = all = [];
            all.Add((JsonNode)new JsonArray(loop.SelectMany(p => new[] { p.X, p.Y }).Select(v => (JsonNode)Math.Round(v, 4)).ToArray()));
        }
        foreach (var c in drawing.Cuts)
            foreach (var loop in c.Loops)
                if (loop.Length >= 2) { Of(c.Element).Polyline(loop, true, "PICK", 0); Loop(c.Element, loop); }
        // Hidden and overhead lines pick nothing, but the element they draw is shown (a beam above a plan's cut): its mark, with no
        // lines, says so, so the plan's selection and snaps take it by its own modelling lines (decision 498). Hidden lines count
        // only where the view draws them.
        foreach (var l in drawing.Lines)
            if (l.Role is not (LineRole.Hidden or LineRole.Overhead)) Of(l.Element).Line(l.A, l.B, "PICK", 0);
            else if (l.Role == LineRole.Overhead || hiddenLines) Of(l.Element);
        foreach (var f in drawing.Fills ?? [])
            foreach (var loop in f.Loops)
                if (loop.Length >= 2) { Of(f.Element).Polyline(loop, true, "PICK", 0); Loop(f.Element, loop); }
        // A 3D view in colour (decision 1197): the faces each element shows, so a click inside one takes it (no lines: its edges pick it already).
        foreach (var (id, faces) in areas ?? [])
            foreach (var loop in faces) { Of(id); Loop(id, loop); }
        foreach (var (id, all) in loops) Of(id).Data = new JsonObject { ["loops"] = all };
        return byElement.Values;
    }

    /// <summary>
    /// A pick mark per bare opening (nothing filling it) a section or an elevation shows (forum topic 72): its void's body (the
    /// host's module's, <see cref="IVoidShapes"/>) cut by the view's plane where the view cuts it, else its outline seen on the view,
    /// as lines on the PICK layer and loops in its data, so a click inside or a box takes it. Shown means its host draws lines on
    /// that outline (the jambs, a cut's edges at the sill and the head): an opening behind another element, or in a host the
    /// view hides (its Visibility / Graphics, its own hidden elements), has none. <paramref name="pieces"/>: each piece's spec,
    /// station and own drawing (one for a plain view).
    /// </summary>
    static List<ViewMark> OpeningPickMarks(IQueryContext q, Entity view, IReadOnlyList<(ViewSpec Spec, double Station, ViewDrawing Drawing)> pieces, VisibilityGraphics vg)
    {
        var o = new List<ViewMark>();
        var voids = q.Services.All<IVoidShapes>();
        if (voids.Count == 0) return o;
        var m = q.Model;
        var hidden = (view.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        // Each piece's lines its elements draw and see (hidden and overhead lines show nothing), by element.
        var seen = pieces.Select(p => p.Drawing.Lines.Where(l => l.Role is not (LineRole.Hidden or LineRole.Overhead)).ToLookup(l => l.Element)).ToList();
        const double tol = 2e-3;
        static double ToEdge(Vec2 p, Vec2[] loop)
        {
            var best = double.PositiveInfinity;
            for (var i = 0; i < loop.Length; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Length]);
                var ab = b - a;
                var t = ab.Length < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / Vec2.Dot(ab, ab), 0, 1);
                best = Math.Min(best, (p - (a + ab * t)).Length);
            }
            return best;
        }
        foreach (var opening in m.OfClass(IfcClass.OpeningElement))
        {
            if (hidden.Contains(opening.Id) || m.RelatedOf(opening.Id, IfcClass.RelFillsElement).Any()) continue;
            if (m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) is not { } host || hidden.Contains(host.Id) || vg.Hides(opening)) continue;
            if (!seen.Any(s => s.Contains(host.Id))) continue;
            Solid? body = null;
            foreach (var v in voids)
                try { if ((body = v.Shape(opening, m)) is { Vertices.Length: > 0 }) break; }
                catch (ModelException) { body = null; }
            if (body is not { Vertices.Length: > 0 }) continue;
            ViewMark? mk = null;
            var loops = new JsonArray();
            for (var k = 0; k < pieces.Count; k++)
            {
                var (s, station, _) = pieces[k];
                var lines = seen[k][host.Id].ToList();
                if (lines.Count == 0) continue;
                double d0 = double.PositiveInfinity, d1 = double.NegativeInfinity;
                foreach (var p in body.Vertices) { var d = s.Frame.Depth(p); d0 = Math.Min(d0, d); d1 = Math.Max(d1, d); }
                List<Vec2[]> outlines;
                var cut = s.Cut && d0 < -1e-9 && d1 > 1e-9;
                if (cut) outlines = HiddenLines.Section(body, s.Frame);
                else if ((!s.Cut || d0 >= -1e-9) && d0 <= s.Below) outlines = [Polygon2.ConvexHull(body.Vertices.Select(s.Frame.Map))];
                else continue;
                // Seen beyond the cut: by its host's seen lines only (a cut face in front of it hides it).
                if (!cut) lines = lines.Where(l => l.Role != LineRole.Cut).ToList();
                foreach (var loop in outlines)
                {
                    if (loop.Length < 3) continue;
                    if (s.Span is { } span && (loop.Max(p => p.X) < span.Min - 1e-9 || loop.Min(p => p.X) > span.Max + 1e-9)) continue;
                    // Shown only where its host draws on its outline.
                    if (!lines.Any(l => ToEdge(l.A, loop) < tol && ToEdge(l.B, loop) < tol && (l.B - l.A).Length > tol)) continue;
                    var at = loop.Select(p => new Vec2(p.X + station, p.Y)).ToArray();
                    (mk ??= new ViewMark(opening.Id) { Pick = true }).Polyline(at, true, "PICK", 0);
                    loops.Add((JsonNode)new JsonArray(at.SelectMany(p => new[] { p.X, p.Y }).Select(v => (JsonNode)Math.Round(v, 4)).ToArray()));
                }
            }
            if (mk == null) continue;
            mk.Data = new JsonObject { ["loops"] = loops };
            o.Add(mk);
        }
        return o;
    }

    static JsonArray P2(JsonNode? n, string what) => n is JsonArray a && a.Count >= 2 && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y
        ? new JsonArray(x, y) : throw new CommandException($"A section needs its {what} point [x, y].");

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "View",
        [
            new("kind", "Kind", "choice", Choices: Kinds, ReadOnly: true),
            new("scale", "Scale 1:", "number", Min: 1, Max: 10000),
            new("cutHeight", "Cut height", "length"),
            new("depth", "Depth", "length", Min: 0),
            new("direction", "Looking", "choice", Choices: Directions),
            new("hiddenLines", "Hidden lines", "choice", Choices: ["auto", "show", "hide"]),
            new("discipline", "Discipline", "text"),
            new("openingSymbols", "Opening symbols", "choice", Choices: ["show", "hide"]),
            // The layer a section's marker is on, so views hide markers by layer (SectionMarkers).
            new("markerLayer", "Marker layer", "text"),
            // Where a section's marker shows (decision 1571): every view, only the views it lists (markViews), or none (SectionMarkers).
            new(SectionMarkers.ShownInKey, "Marker shown in", "choice", Choices: SectionMarkers.ShownInChoices),
            // The view's mark of its own (report #167): what its markers write over its name, and its symbols, callouts and title over
            // its number on its sheet; empty: as before (SymbolSlots.OwnMark).
            new(SymbolSlots.MarkKey, "Mark", "text"),
            // A section's or elevation's marker: its symbol's size and its text's height (paper mm; empty: the drafting standards', decision 455).
            new("markSize", "Marker size (mm)", "number", Min: Standards.MinMarkSize, Max: Standards.MaxMarkSize),
            new("markTextSize", "Marker text (mm)", "number", Min: Standards.MinMarkText, Max: Standards.MaxMarkText),
            // An elevation's sketch plane, along its look; a reference plane's place and turn (docs/plan-studio-thick.md).
            new("planeDepth", "Sketch plane depth", "length"),
            new("x", "Origin x", "length"), new("y", "Origin y", "length"), new("z", "Origin z", "length"),
            new("bearing", "Faces (° from +X)", "number", Min: -360, Max: 360),
            new("tilt", "Tilt (°)", "number", Min: -90, Max: 90),
            new("spin", "Spin (°)", "number", Min: -360, Max: 360),
            // How large the 3D view draws a reference plane (empty: as large as the model, 2 m at least).
            new("width", "Drawn width (3D)", "length", Min: 0), new("height", "Drawn height (3D)", "length", Min: 0),
            // A plan's regions' outlines printed on its sheets, PDF and DXF (decision 1661; off: on the screen only).
            new(PlanRegions.PrintKey, "Print plan regions", "bool"),
        ], "#555555", Kind: "view"));

        r.Command("view.create", "New view", (ctx, a) =>
        {
            var kind = (string?)a["kind"] ?? "plan";
            // No scale asked for: the project's for the kind (Drafting standards → Project, decision 492), else 1:100.
            var attrs = new JsonObject { ["kind"] = kind, ["scale"] = Json.Number(a["scale"]) ?? Standards.DefaultScaleOf(DraftingResources.Book(ctx.Model), kind) ?? 100 };
            if ((string?)a["discipline"] is { Length: > 0 } discipline) attrs["discipline"] = discipline;
            string name;
            switch (kind)
            {
                case "3d":
                    // A saved 3D view: its camera (when given), its own hidden elements and graphics; {3D} itself stays on the project.
                    attrs.Remove("scale");
                    if (a["camera"] != null) attrs["camera"] = Camera(a["camera"]);
                    if (a["sectionBox"] is JsonObject) attrs["sectionBox"] = SectionBox(a["sectionBox"]);
                    // How its drawing shows its faces (decision 1197): lines (the default), colours or shaded.
                    if (a["surfaces"] != null && View3dDrawings.SurfacesArg(a["surfaces"]) is var made3d && made3d != View3dDrawings.Lines) attrs["surfaces"] = made3d;
                    name = (string?)a["name"] ?? $"3D view {ctx.Model.OfClass(Class).Count(v => v.Str("kind") == "3d") + 1}";
                    break;
                case "plan" when (string?)a["site"] is { } purpose:
                {
                    if (!SitePlans.Purposes.Contains(purpose)) throw new CommandException("A site view is a site plan (situation) or a location plan (location).");
                    var host = (string?)a["storeyId"] is { Length: > 0 } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey) : SitePlans.Host(ctx.Model) ?? throw new CommandException("The project has no storey.");
                    var (siteAttrs, siteName) = SitePlans.New(purpose, host.Id, Json.Number(a["scale"]), (string?)a["name"]);
                    foreach (var (k, val) in attrs) if (!siteAttrs.ContainsKey(k)) siteAttrs[k] = val?.DeepClone();
                    attrs = siteAttrs;
                    name = siteName;
                    break;
                }
                case "plan":
                {
                    var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"], IfcClass.BuildingStorey);
                    attrs["storeyId"] = storey.Id;
                    attrs["cutHeight"] = Json.Number(a["cutHeight"]) ?? DefaultCut;
                    // A foundation plan: cut 0.5 m under its level, seeing 2.5 m down.
                    if (a["foundation"] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f)
                    {
                        attrs["foundation"] = true;
                        attrs["cutHeight"] = -0.5;
                        attrs["viewRange"] = new ViewRange(new("self", 0), new("self", -3.0), new("self", -3.0)).ToJson();
                        // It shows the level under it too (the Foundations of a new project): what is drawn in it goes there (decision 437, report #117).
                        var elevation = storey.Num("elevation");
                        if (Spatial.Storeys(ctx.Model).Where(x => x.Num("elevation") < elevation - 1e-6).OrderByDescending(x => x.Num("elevation")).FirstOrDefault() is { } below)
                            attrs["storeys"] = new StoreyDisplay("some", new HashSet<string> { below.Id }, false).ToJson();
                    }
                    name = (string?)a["name"] ?? storey.Name;
                    // Turned on screen and paper from the start (decision 526): {orientation: {angle} | {ucs: true}}.
                    if (a["orientation"] is JsonObject orient && OrientationArg(orient["angle"], orient["ucs"]) is { } turned) attrs["orientation"] = turned;
                    break;
                }
                case "section" when a[AcrossSections.Key] != null:
                    // Across an element at a station (across, station, flip, margin, depth), drawn at 1:20 unless asked otherwise.
                    if (a["scale"] == null) attrs["scale"] = 20;
                    name = AcrossSections.Set(ctx, attrs, a);
                    break;
                case "section":
                    // Its line: start and end, or pts (jogged), an arc through three points (curve), or an element it follows (along: a road, a wall, a drafted polyline); its depth.
                    // A new section sees only between its ends unless asked otherwise (decision 802); one saved before has no field and sees across.
                    if (!a.ContainsKey("limitEnds")) attrs[SectionPaths.LimitEndsKey] = true;
                    SectionPaths.Set(ctx.Model, ctx.Services, attrs, a, create: true);
                    if (Json.Number(a["depth"]) is { } d) attrs["depth"] = d;
                    name = (string?)a["name"] ?? $"Section {ctx.Model.OfClass(Class).Count(v => v.Str("kind") == "section") + 1}";
                    break;
                case "elevation":
                    var dir = (string?)a["direction"] ?? "south";
                    if (!Directions.Contains(dir)) throw new CommandException("An elevation looks north, south, east or west.");
                    attrs["direction"] = dir;
                    name = (string?)a["name"] ?? $"{char.ToUpperInvariant(dir[0])}{dir[1..]} elevation";
                    break;
                case RefPlanes.Kind:
                {
                    // A reference plane: through three points, on a face, or a view's plane moved by an offset.
                    attrs["scale"] = Json.Number(a["scale"]) ?? 50;
                    var placed = PlaneFrom(ctx, a);
                    foreach (var (k, val) in placed) attrs[k] = val?.DeepClone();
                    if (Json.Number(a["depth"]) is { } pd) attrs["depth"] = pd;
                    name = (string?)a["name"] ?? RefPlanes.NextName(ctx.Model);
                    // reuse (CPLANE, Pick a face, the auto work plane; decision 3801): a plane already lying there is the one
                    // answered, none made; a new one on an element's face is named after it and kept as the face's, as Studio's.
                    if (a["reuse"] is JsonValue rv && rv.TryGetValue<bool>(out var reuse) && reuse)
                    {
                        var wp = RefPlanes.Of(new Entity("", Class, "", placed));
                        if (RefPlanes.Find(ctx.Model, wp.Origin, wp.Normal, RefPlanes.SameTolerance, a["point"] != null ? (string?)a["elementId"] : null) is { } same)
                            return new JsonObject { ["id"] = same.Id, ["name"] = same.Name, ["reused"] = true };
                        if (a["point"] != null && (string?)a["elementId"] is { } onId && ctx.Model.Get(onId) is { } onEl)
                        {
                            attrs[RefPlanes.OnFaceKey] = onEl.Id;
                            name = (string?)a["name"] ?? $"{onEl.Name}, {RefPlanes.SideOf(wp.Normal)}";
                            // Hosted by the face (decision 3802, §10 answer 4): it follows the element; host: false keeps it free.
                            if (!(a["host"] is JsonValue hv && hv.TryGetValue<bool>(out var hb) && !hb)
                                && PlaneHosts.HostFor(ctx.Model, ctx.Services, onEl, wp.Origin, wp.Normal) is { } host)
                                attrs[PlaneHosts.HostKey] = host;
                        }
                    }
                    break;
                }
                case "drafting":
                    // A drafting view (forum topic 548, Revit's Drafting View; decision 3874): a drawing space of its own,
                    // apart from every level, for details drawn by hand; 1:20 unless asked otherwise. Never a reference (those are made by
                    // reference.create), so a flag passed is not taken.
                    attrs["scale"] = Json.Number(a["scale"]) is { } ds && ds > 0 ? ds : DraftingScale;
                    name = ((string?)a["name"])?.Trim() is { Length: > 0 } dn ? dn : NextDraftingName(ctx.Model);
                    break;
                default: throw new CommandException("A view is a plan, a section, an elevation, a reference plane, a drafting view or a 3D view.");
            }
            // Its own partial structure display (decision 500: a level's default plan given one from its corner becomes its plan view with it, one step).
            if (a["layers"] != null) attrs["styleOverrides"] = new JsonObject { ["layers"] = ViewStyles.LayersOf(a["layers"]) };
            // The level's first floor plan view becomes its plan: what was drawn on its default plan goes onto it (decision 386).
            var first = kind == "plan" && attrs["site"] == null && !attrs.ContainsKey("foundation") && (string?)attrs["storeyId"] is { } onStorey && StoreyPlans.Of(ctx.Model, onStorey) == null ? onStorey : null;
            var v = new Entity(ctx.NewId(), Class, name, attrs);
            ctx.Add(v);
            // A site view's north arrow and scale bar (decision 722): annotations of its own, standing by themselves until moved (drafting's class: a product with it).
            if (SitePlans.Of(v) != null && ctx.Describe(IfcClass.Annotation) != null) foreach (var key in DrawingKeys.SiteKeys(ctx.NewId, v.Id)) ctx.Add(key);
            if (first != null) StoreyPlans.Rehome(ctx, first, v.Id);
            return kind == RefPlanes.Kind ? new JsonObject { ["id"] = v.Id, ["name"] = v.Name } : new JsonObject { ["id"] = v.Id };
        });

        WorkPlanes.Register(r);
        // Hosted or free (decision 3802): planes on a face follow their element; view.hostPlane lets them go and hosts them again.
        PlaneHosts.Register(r);

        Insets.Register(r);
        Callouts.Register(r);
        ElementViews.Register(r);
        DxfExports.Register(r);
        ShopDrawings.Register(r);
        ViewBoundaries.Register(r);
        ViewCrops.Register(r);
        PlanRegions.Register(r);
        SectionBoxViews.Register(r);
        ViewHiding.Register(r);
        ElementWhy.Register(r);
        Hosts.Register(r);
        // References kept apart from the views, shown under or over the plans that choose them (forum topic 270).
        ViewReferences.Register(r);
        // A drafting view (and a reference) deleted takes what was drawn or imported into it: it is drawn nowhere else.
        r.Service<IDeletion>(new DraftingDeletion());
        QuickSelect.Register(r);
        SectionMarkers.Register(r);
        ElevationMarkers.Register(r);
        Cameras.Register(r);
        SectionHeads.Register(r);
        MarkDisplay.Register(r);
        SectionEnds.Register(r);

        // A section across an element moved along it or widened: {id, station?, marginA?, marginB?} (AcrossSections).
        r.Command("view.updateAcross", "Move section", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && AcrossSections.Is(x) ? x : throw new CommandException("Not a section across an element.");
            var attrs = v.CloneAttrs();
            var auto = AcrossSections.Set(ctx, attrs, new JsonObject { [AcrossSections.Key] = v.Str(AcrossSections.Key) });
            var args = new JsonObject();
            foreach (var key in new[] { "station", "marginA", "marginB" }) if (a.ContainsKey(key)) args[key] = a[key]?.DeepClone();
            var name = AcrossSections.Set(ctx, attrs, args);
            // A name of the engine's own follows the station; the user's stays.
            ctx.Replace(v.With(name: v.Name == auto ? name : v.Name, attrs: attrs));
            return null;
        });

        // A site plan's or a location plan's settings: {id, site?, gridStep?, northArrow?, scaleBar?} (SitePlans).
        r.Command("view.setSite", "Site plan", (ctx, a) => { SitePlans.Set(ctx, a); return null; });

        // An elevation's sketch plane fixed where it is drawn now ({id, depth?}): what is sketched on it then stands on that plane.
        r.Command("view.fixPlane", "Sketch plane", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("Not a view.");
            var after = FixElevationPlane(ctx, v, Json.Number(a["depth"]));
            return new JsonObject { ["originX"] = after.Num("originX"), ["planeDepth"] = after.Num("planeDepth") };
        });

        // A reference plane moved ({id, by?: [dx, dy, dz], along?: m towards its viewer}) and turned about the vertical ({turn?: °, about?: [x, y, z]}).
        r.Command("view.movePlane", "Move plane", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") == RefPlanes.Kind ? x : throw new CommandException("Not a reference plane.");
            static Vec3 V(JsonNode? n) => n is JsonArray { Count: >= 3 } q ? new Vec3(Json.Number(q[0]) ?? 0, Json.Number(q[1]) ?? 0, Json.Number(q[2]) ?? 0) : default;
            var by = V(a["by"]) + RefPlanes.Of(v).Normal * (Json.Number(a["along"]) ?? 0);
            Vec3? about = a["about"] is JsonArray ? V(a["about"]) : null;
            var attrs = v.CloneAttrs();
            foreach (var (k, val) in RefPlanes.Moved(v, by, Json.Number(a["turn"]) ?? 0, about)) attrs[k] = val?.DeepClone();
            // A flat face's host kept while the plane stays parallel to it (decision 3802); a named face's keeps the plane where it is put.
            PlaneHosts.Moved(attrs, RefPlanes.Of(v), RefPlanes.Of(v.With(attrs: attrs)));
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A saved 3D view's camera: where it looks from.
        // Part of one (forum topic 660, decision 5040): the eye and/or the target, the lens (fov, ortho, twoPoint, aspect), the rest
        // kept (Cameras.Merge). {3D} ("3d") keeps its lens alone (fov, ortho, twoPoint), the session's pose its own.
        r.Command("view.setCamera", "View camera", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? "";
            if (a["camera"] is not JsonObject given) throw new CommandException("A camera is {azimuth, pitch, distance, target: [x, y, z], ortho}.");
            if (id == GraphicsSets.View3d)
            {
                var (view3d, write) = GraphicsSets.Target(ctx, id);
                var a3 = view3d.CloneAttrs();
                a3.Remove("kind");
                if (Cameras.Lens(view3d.Attrs["camera"] as JsonObject, given) is { } lens) a3["camera"] = lens; else a3.Remove("camera");
                write(a3);
                return null;
            }
            var v = ctx.Model.Get(id) is { Class: Class } x && x.Str("kind") == "3d" ? x : throw new CommandException("Not a 3D view.");
            var attrs = v.CloneAttrs();
            attrs["camera"] = Cameras.HasPose(given) ? Camera(given) : Cameras.Merge(v.Attrs["camera"] as JsonObject, given);
            // Saved from the 3D as it shows it (decision 1197): its drawing's faces with the camera, when given.
            if (a["surfaces"] != null) SetSurfaces(attrs, a["surfaces"]);
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // How a saved 3D view's drawing shows its faces on sheets and in the PDF (in-app question #236, decision 1197): {id, surfaces:
        // lines (its edges alone, the default) | colours (each face its material's colour) | shaded (the same, darker turned from the light)}.
        r.Command("view.setSurfaces3d", "3D view surfaces", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? "";
            if (id == GraphicsSets.View3d) throw new CommandException("The project's 3D view is not drawn on sheets: save it as a 3D view of its own first.");
            var v = ctx.Model.Get(id) is { Class: Class } x && x.Str("kind") == "3d" ? x : throw new CommandException("Not a 3D view.");
            var attrs = v.CloneAttrs();
            SetSurfaces(attrs, a["surfaces"]);
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A saved 3D view's section box: what of the model it shows, cut ({min, max, rot}; null: none).
        r.Command("view.setSectionBox", "Section box", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? "";
            if (id == GraphicsSets.View3d) throw new CommandException("The project's 3D view keeps no section box: save it as a 3D view of its own first.");
            var v = ctx.Model.Get(id) is { Class: Class } x && x.Str("kind") == "3d" ? x : throw new CommandException("Not a 3D view.");
            var attrs = v.CloneAttrs();
            if (a["box"] is JsonObject) attrs["sectionBox"] = SectionBox(a["box"]); else attrs.Remove("sectionBox");
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A copy of a view: its settings (kind, storey, range, scale, line, graphics, hidden elements, line edits,
        // discipline); with detailing, its annotations too (dimensions, texts, tags, drafted shapes). The implicit
        // plan of a storey copies as a plan view of its own; {3D} as a saved 3D view.
        r.Command("view.duplicate", "Duplicate view", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("Which view?");
            var (copy, annotations) = Duplicate(ctx, id, (string?)a["name"], (string?)a["discipline"],
                a["withDetailing"] is JsonValue dv && dv.TryGetValue<bool>(out var detailing) && detailing);
            return new JsonObject { ["id"] = copy.Id, ["annotations"] = annotations };
        });

        // A section's line moved or redrawn: {id, start?, end?} or {id, pts}, {curve: "arc" | null}, {along: element | null}, {stations: m | null},
        // {jogged: "projected" | "developed" | null}: how a jogged line is drawn (report #146; projected, the default, stores nothing),
        // {limitEnds: bool}: a plain line seeing only between its ends (decision 802).
        r.Command("view.setLine", "Move section", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") == "section" ? x : throw new CommandException("Not a section.");
            var attrs = v.CloneAttrs();
            SectionPaths.Set(ctx.Model, ctx.Services, attrs, a, create: false);
            var next = SectionViewAnchor.KeepOnModel(ctx, v, v.With(attrs: attrs));
            ctx.Replace(next);
            return null;
        });

        // A section turned to look the other way (forum topic 247): {id}. Its line runs the other way round (its ends swap, a
        // jogged line's points reversed, an arc's ends swapped round its middle point) and its heads' offsets go with their ends;
        // across an element, its flip toggled. One undo step; pinned, refused; one following an element is refused.
        r.Command("view.flipSection", "Flip section", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") == "section" ? x : throw new CommandException("Not a section.");
            Pins.Refuse([v]);
            if (ElementViews.Is(v)) throw new CommandException($"„{v.Name}” is a shop drawing's view: it looks the way its element does.");
            if (AcrossSections.Is(v))
            {
                var across = v.CloneAttrs();
                AcrossSections.Set(ctx, across, new JsonObject { ["flip"] = !v.Bool("flip") });
                ctx.Replace(v.With(attrs: across));
                return null;
            }
            if (SectionPaths.Along(v) != null) throw new CommandException($"„{v.Name}” follows its element and looks the way the element runs: stop following it first.");
            ctx.Replace(SectionPaths.Flipped(v));
            return null;
        });

        // A section's or an elevation's depth, its far clip (issue #93, decision 721): {id, depth: m | null}; null sees without
        // end. A section's from its cut, an elevation's from where it starts seeing. Typed, or its far line dragged in plan; one undo step.
        r.Command("view.setDepth", "View depth", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") is "section" or "elevation" ? x : throw new CommandException("Only a section or an elevation has a depth.");
            var attrs = v.CloneAttrs();
            if (a["depth"] is null) attrs.Remove("depth");
            else attrs["depth"] = Json.Number(a["depth"]) is { } d && d > 0 && double.IsFinite(d) ? Math.Round(d, 6) : throw new CommandException("A view's depth is a length over 0.");
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A plan's view range: Top, Bottom and Depth, each a level and an offset; reset: the default. Its problems are reported, not refused (Revit's).
        // A plan's view range as set (its edges on levels) and what it resolves to, with its problems.
        r.Query("view.range", (q, a) =>
        {
            if (Find(q.Model, (string?)a["id"] ?? "") is not { } v || v.Str("kind") != "plan") return null;
            var cut = v.NumOrNull("cutHeight") ?? DefaultCut;
            var range = ViewRange.From(v.Attrs["viewRange"]) ?? ViewRanges.Default(cut);
            var resolved = Range(q.Model, v);
            return new JsonObject
            {
                ["cutHeight"] = cut, ["range"] = range.ToJson(), ["custom"] = v.Attrs["viewRange"] != null,
                ["resolved"] = new JsonObject { ["cut"] = resolved.Cut, ["top"] = resolved.Top, ["bottom"] = range.Bottom.Level == "unlimited" ? null : resolved.Bottom, ["depth"] = resolved.Depth },
                ["problems"] = new JsonArray(ViewRanges.Problems(resolved).Select(p => (JsonNode)p).ToArray()),
            };
        });

        // What a plan shows of the other storeys: {id, mode: home|some|all, ids?: [storey ids], halftone?}; the plan's own storey is always shown.
        // A 3D view's ({3D}'s, id "3d", or a saved one's): {id, mode: all|some|active|below, ids?, unplaced?, cut?} (Storeys3d).
        r.Command("view.setStoreys", "Storeys shown", (ctx, a) =>
        {
            var vid = (string?)a["id"] ?? "";
            if (vid == GraphicsSets.View3d || ctx.Model.Get(vid) is { Class: Class } v3 && v3.Str("kind") == "3d")
            {
                var (view3d, write) = GraphicsSets.Target(ctx, vid);
                SetStoreys3d(ctx, a, view3d, write);
                return null;
            }
            var v = ctx.Model.Get(vid) is { Class: Class } x && x.Str("kind") == "plan" ? x : throw new CommandException("Not a plan or a 3D view.");
            if (SitePlans.Of(v) != null) throw new CommandException("A site plan shows every storey.");
            var old = StoreyDisplay.Of(v);
            var mode = (string?)a["mode"] ?? old.Mode;
            if (!StoreyDisplay.Modes.Contains(mode)) throw new CommandException($"„{mode}” is not home, some or all.");
            var ids = GivenOrKept(ctx.Model, a, old.Storeys);
            ids.Remove(v.Str("storeyId") ?? "");
            var halftone = a["halftone"] is JsonValue hv && hv.TryGetValue<bool>(out var h) ? h : old.Halftone;
            var attrs = v.CloneAttrs();
            var next = new StoreyDisplay(mode, ids, halftone);
            if (next.Mode == "home" && next.Storeys.Count == 0 && !next.Halftone) attrs.Remove("storeys");
            else attrs["storeys"] = next.ToJson();
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A plan's reference: another storey's plan, or any other plan view or a reference (docs/plan-trace-reference.md, stage 4),
        // drawn under this one on screen, faded, snapped to, never printed ({id, storeyId | viewId}; neither: none). A drafting view
        // (a reference's own, edited) takes one too, as the backdrop it is placed against. A level's default plan is saved as its
        // plan view to keep it. One undo step; the id of the view that keeps it.
        r.Command("view.setUnderlay", "Reference level", (ctx, a) =>
        {
            var v = Find(ctx.Model, (string?)a["id"] ?? "") is { } x && x.Str("kind") is "plan" or "drafting" ? x : throw new CommandException("Not a plan view.");
            string? under = null;
            if ((string?)a["storeyId"] is { Length: > 0 } sid)
            {
                if (sid == v.Str("storeyId")) throw new CommandException("A plan cannot reference its own level.");
                under = Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey).Id;
            }
            else if ((string?)a["viewId"] is { Length: > 0 } vid)
            {
                if (vid == v.Id) throw new CommandException("A view cannot be its own reference.");
                under = ctx.Model.Get(vid) is { Class: Class } rv && rv.Str("kind") is null or "plan" or "drafting" && SitePlans.Of(rv) == null
                    ? rv.Id : throw new CommandException("A plan's reference is a level, another plan view or a reference.");
            }
            var id = OwnView(ctx, v, attrs => { if (under == null) attrs.Remove("underlay"); else attrs["underlay"] = under; });
            return new JsonObject { ["id"] = id };
        });

        // How a plan draws its reference level (decisions 2300, 2591): a tint colour (#rrggbb; null: the drawing in grey) and an
        // opacity (0.05-1), kept with the view as `underlayStyle` (before, in the browser); on screen only, never printed.
        // {id, color?, opacity?, underlay?}: what is left out keeps the view's value (else the default, grey at 32 %). A level's
        // default plan is saved as its plan view with it (OwnView, as a crop is), and `underlay`, the reference level chosen for
        // that default plan in a browser, goes along so the plan keeps showing it.
        r.Command("view.setUnderlayStyle", "Underlay colour and opacity", (ctx, a) =>
        {
            var v = Find(ctx.Model, (string?)a["id"] ?? "") is { } x && x.Str("kind") == "plan" ? x : throw new CommandException("Not a plan view.");
            if (SitePlans.Of(v) != null) throw new CommandException("A site plan has no underlay.");
            var (color, opacity) = UnderlayStyleOf(v);
            if (a.ContainsKey("color"))
                color = a["color"] is null ? null
                    : a["color"] is JsonValue cv && cv.TryGetValue<string>(out var c) && UnderlayColour(c) is { } ok ? ok
                    : throw new CommandException("An underlay's colour is #rrggbb.");
            if (a["opacity"] is not null)
                opacity = Json.Number(a["opacity"]) is { } o && double.IsFinite(o) ? Math.Clamp(o, MinUnderlayOpacity, 1) : throw new CommandException("An underlay's opacity is a number from 0.05 to 1.");
            var carried = CarriedUnderlay(ctx, v, (string?)a["underlay"]);
            var id = OwnView(ctx, v, attrs =>
            {
                var style = new JsonObject { ["opacity"] = Math.Round(opacity, 4) };
                if (color != null) style["color"] = color;
                attrs["underlayStyle"] = style;
                if (carried != null && attrs["underlay"] is null) attrs["underlay"] = carried;
            });
            return new JsonObject { ["id"] = id };
        });

        // A plan turned on screen to true north (decision 447), kept with the view as `trueNorth` (decision 2591; before, on the
        // computer): {id, on, underlay?}. On screen only: sheets and the PDF keep project north up. A level's default plan is saved
        // as its plan view with it, the reference level its browser chose going along, as with view.setUnderlayStyle.
        r.Command("view.setTrueNorth", "True north up", (ctx, a) =>
        {
            var v = Find(ctx.Model, (string?)a["id"] ?? "") is { } x && x.Str("kind") == "plan" ? x : throw new CommandException("Not a plan view.");
            var on = a["on"] is JsonValue jv && jv.TryGetValue<bool>(out var b) ? b : throw new CommandException("Say on: true or false.");
            var carried = SitePlans.Of(v) == null ? CarriedUnderlay(ctx, v, (string?)a["underlay"]) : null;
            var id = OwnView(ctx, v, attrs =>
            {
                // Kept when off too: a view that says off is not read again from what a browser remembered before (the interface's fallback).
                attrs["trueNorth"] = on;
                if (carried != null && attrs["underlay"] is null) attrs["underlay"] = carried;
            });
            return new JsonObject { ["id"] = id };
        });

        // A plan's orientation (decision 526: AutoCAD's PLAN, Revit's rotated crop, ArchiCAD's Set Orientation): {id, angle: ° (the model
        // direction shown horizontal, to the right) | null or 0 (north up)} or {id, ucs: true} (the UCS's X axis, followed as it changes).
        // The plan turns on screen and on its sheets, PDF and DXF alike. A level's default plan (plan:<storey>) becomes its plan view with it, one step.
        r.Command("view.setOrientation", "Rotate view", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? "";
            var value = OrientationArg(a["angle"], a["ucs"]);
            if (ctx.Model.Get(id) is { Class: Class } v)
            {
                if (!Orientable(v)) throw new CommandException("Only a plan is rotated: a section or an elevation looks where its line or side says.");
                var attrs = v.CloneAttrs();
                if (a["levelLabels"] is JsonValue option && option.TryGetValue<bool>(out var enabled))
                {
                    if (v.Bool("levelLabels") == enabled) return new JsonObject { ["id"] = v.Id };
                    if (enabled) attrs["levelLabels"] = true; else attrs.Remove("levelLabels");
                }
                // Whether its levelled labels that overlap are nudged apart (forum topic 641, decision 4830): on unless switched off.
                else if (a["nudgeLabels"] is JsonValue nudge && nudge.TryGetValue<bool>(out var parting))
                {
                    if ((v.Attrs["nudgeLabels"] is not JsonValue nv || !nv.TryGetValue<bool>(out var was) || was) == parting) return new JsonObject { ["id"] = v.Id };
                    if (parting) attrs.Remove("nudgeLabels"); else attrs["nudgeLabels"] = false;
                }
                else if (value is null)
                {
                    attrs.Remove("orientation");
                    // As drawn means as drawn: the turn to true north, on screen only, would show again once the view's own went. Said
                    // also where the view says nothing of it: what a browser remembered of the plan before would count there.
                    attrs["trueNorth"] = false;
                }
                else attrs["orientation"] = value;
                ctx.Replace(v.With(attrs: attrs));
                return new JsonObject { ["id"] = v.Id };
            }
            if (!id.StartsWith("plan:", StringComparison.Ordinal) || Find(ctx.Model, id) is not { } implicitPlan) throw new CommandException("There is no such view.");
            // The level's default plan saved as its plan view with the orientation (decision 386: what was drawn on it goes onto it).
            if (value is null) return new JsonObject { ["id"] = id };
            var storeyId = implicitPlan.Str("storeyId")!;
            var first = StoreyPlans.Of(ctx.Model, storeyId) == null;
            var pa = implicitPlan.CloneAttrs();
            pa["orientation"] = value;
            var saved = new Entity(ctx.NewId(), Class, implicitPlan.Name, pa);
            ctx.Add(saved);
            if (first) StoreyPlans.Rehome(ctx, storeyId, saved.Id);
            return new JsonObject { ["id"] = saved.Id };
        });

        r.Command("view.setRange", "View range", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") == "plan" ? x : throw new CommandException("Not a plan.");
            if (SitePlans.Of(v) != null) throw new CommandException("A site plan sees the whole model from above: it has no view range.");
            var attrs = v.CloneAttrs();
            if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) attrs.Remove("viewRange");
            else
            {
                var current = ViewRange.From(attrs["viewRange"]) ?? new ViewRange(new("above", 0), new("self", 0), new("self", 0));
                // A level: self, above, below, unlimited, or any storey of the project as storey:<id> (forum topic 640).
                string Level(string l) => !RangeEdge.Valid(l) ? throw new CommandException($"„{l}” is not self, above, below, unlimited or storey:<id>.")
                    : l.StartsWith(RangeEdge.StoreyPrefix, StringComparison.Ordinal) && ctx.Model.Get(l[RangeEdge.StoreyPrefix.Length..]) is not { Class: IfcClass.BuildingStorey }
                        ? throw new CommandException($"„{l[RangeEdge.StoreyPrefix.Length..]}” is not a storey of this project.") : l;
                RangeEdge Edge(JsonNode? n, RangeEdge old) => n is JsonObject o
                    ? new RangeEdge((string?)o["level"] is { } l ? Level(l) : old.Level, Json.Number(o["offset"]) ?? 0)
                    : old;
                attrs["viewRange"] = new ViewRange(Edge(a["top"], current.Top), Edge(a["bottom"], current.Bottom), Edge(a["depth"], current.Depth)).ToJson();
            }
            if (Json.Number(a["cutHeight"]) is { } cut) attrs["cutHeight"] = cut;
            // Seen from above (a plan) or from below (a reflected ceiling plan).
            if ((string?)a["look"] is { } look)
            {
                if (look is not ("up" or "down")) throw new CommandException("A plan is seen from above (down) or from below (up).");
                if (look == "up") attrs["look"] = "up"; else attrs.Remove("look");
            }
            var next = v.With(attrs: attrs);
            ctx.Replace(next);
            return new JsonObject { ["problems"] = new JsonArray(ViewRanges.Problems(Range(ctx.Model, next)).Select(p => (JsonNode)p).ToArray()) };
        });

        // An elevation in any direction (in-app report #319): from a line, as a section is drawn, looking left across it (from its
        // start to its end), seeing the model as the elevations do. One step. North, south, east or west chosen in its
        // properties makes it one of those again.
        r.Command("view.addFreeElevation", "Add free elevation", (ctx, a) =>
        {
            var p0 = Args.TryPoint(a["start"]) ?? throw new CommandException("view.addFreeElevation needs start: [x, y].");
            var p1 = Args.TryPoint(a["end"]) ?? throw new CommandException("view.addFreeElevation needs end: [x, y].");
            var along = p1 - p0;
            if (along.Length < 1e-4) throw new CommandException("A free elevation needs two different points.");
            var look = along.Normalized().Perp;
            var name = (string?)a["name"] ?? $"Elevation {ctx.Model.OfClass(Class).Count(v => v.Str("kind") == "elevation") + 1}";
            var attrs = new JsonObject
            {
                ["kind"] = "elevation",
                ["direction"] = CustomDirection,
                ["lookAlong"] = new JsonArray(Math.Round(look.X, 6), Math.Round(look.Y, 6)),
                ["scale"] = Json.Number(a["scale"]) is { } sc && sc > 0 ? sc : 100,
            };
            if (Json.Number(a["depth"]) is { } depth && depth > 0) attrs["depth"] = depth;
            if ((string?)a["discipline"] is { Length: > 0 } discipline) attrs["discipline"] = discipline;
            // Drawn in plan (View → Free elevation): its marker stands on the line drawn and reaches as far as it (decision 456's ends, decision
            // 460's line); drawn into the building, the elevation starts seeing at the line, as a moved marker does.
            if (a["atLine"] is JsonValue al && al.TryGetValue<bool>(out var atLine) && atLine)
            {
                var right = new Vec2(look.Y, -look.X);
                var (lo, hi) = (Vec2.Dot(p0, right), Vec2.Dot(p1, right));
                attrs[ElevationMarkers.MinKey] = Math.Round(Math.Min(lo, hi), 6);
                attrs[ElevationMarkers.MaxKey] = Math.Round(Math.Max(lo, hi), 6);
                attrs[ElevationMarkers.DepthKey] = Math.Round(Vec2.Dot(p0, look), 6);
            }
            var entity = new Entity(ctx.NewId(), Class, name, attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id, ["look"] = attrs["lookAlong"]!.DeepClone() };
        });

        // An elevation's direction (Properties → Direction): {id, direction: north | south | east | west | custom, angle?: ° the look makes
        // anticlockwise from +X, for custom}. A marker put on a line of its own (moved, its reach set) turns about the line's middle, keeping
        // its place and reach; otherwise it stands in front of the model again, seeing the whole building. One undo step; pinned, refused.
        r.Command("view.setDirection", "Elevation direction", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x && x.Str("kind") == "elevation" ? x : throw new CommandException("Only an elevation looks in a direction.");
            Pins.Refuse([v]);
            var direction = (string?)a["direction"] ?? throw new CommandException("Which direction: north, south, east, west or custom?");
            if (direction != CustomDirection && !Directions.Contains(direction)) throw new CommandException($"„{direction}” is not north, south, east, west or custom.");
            var attrs = v.CloneAttrs();
            if (a["angle"] is { } an)
            {
                if (direction != CustomDirection) throw new CommandException("Only a custom direction takes an angle.");
                var deg = Json.Number(an) is { } n && double.IsFinite(n) ? n : throw new CommandException("An angle is in degrees.");
                var rad = deg * Math.PI / 180;
                attrs["lookAlong"] = new JsonArray(Math.Round(Math.Cos(rad), 9), Math.Round(Math.Sin(rad), 9));
            }
            else if (direction == CustomDirection && Args.TryPoint(attrs["lookAlong"]) is not { Length: > 1e-9 })
                throw new CommandException("A custom direction needs its angle.");
            attrs["direction"] = direction;
            var after = ElevationMarkers.Turned(v, v.With(attrs: attrs));
            ctx.Replace(after);
            return null;
        });

        // A view's graphics: a category's line colour, weight, fill, cut hatch, lines by role, or hidden; an element's lines by role.
        // The project's object styles: one role of a category ({pen, color, pattern}; null clears it), and its defaults for hidden lines by kind.
        // The project's pen table: one pen's width at one of the table's scales; reset: ISO again.
        r.Command("view.penTable", "Pen table", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) attrs.Remove("penTable");
            else
            {
                var t = LineStyles.ReadTable(attrs["penTable"]) ?? LineStyles.DefaultPenTable();
                var pen = (int)(Json.Number(a["pen"]) ?? 0);
                var i = t.Scales.ToList().IndexOf((int)(Json.Number(a["scale"]) ?? 0));
                var w = Json.Number(a["width"]) ?? 0;
                if (!(pen >= 1 && pen <= LineStyles.PenCount)) throw new CommandException("A pen is 1 to 16.");
                if (i < 0) throw new CommandException($"The pen table has scales {string.Join(", ", t.Scales.Select(x => "1:" + x))}.");
                if (!(w > 0 && w <= 10)) throw new CommandException("A pen's width is more than 0 and at most 10 mm.");
                var widths = t.Widths.Select(r => r.ToList()).ToList();
                widths[pen - 1][i] = w;
                attrs["penTable"] = LineStyles.ToJson(new LineStyles.PenTable(t.Scales, widths.Select(r => (IReadOnlyList<double>)r).ToList()));
            }
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });

        // What the Object Styles dialog shows: the styles, the pen table in force, the hidden-line defaults, and the lists they choose from.
        r.Query("view.objectStyles", (q, _) =>
        {
            var project = Spatial.Project(q.Model);
            return new JsonObject
            {
                ["objectStyles"] = project?.Attrs["objectStyles"]?.DeepClone() ?? new JsonObject(),
                ["penTable"] = LineStyles.ToJson(LineStyles.ReadTable(project?.Attrs["penTable"]) ?? LineStyles.DefaultPenTable()),
                ["customTable"] = project?.Attrs["penTable"] != null,
                ["hiddenLines"] = project?.Attrs["viewDefaults"]?["hiddenLines"]?.DeepClone() ?? new JsonObject(),
                ["levelMark"] = new JsonObject { ["style"] = LevelMark(project).Style, ["size"] = LevelMark(project).Size },
                // How light halftone draws, and a sketch board's colour (forum topic 392, decision 1218).
                ["halftone"] = Halftones.BrightnessOf(q.Model), ["halftoneColor"] = Halftones.ColorOf(q.Model), ["halftoneOpacity"] = Halftones.OpacityOf(q.Model),
                ["sketchColor"] = Halftones.SketchColorOf(q.Model),
                ["categories"] = new JsonArray(LineStyles.Categories.Select(c => (JsonNode)c).ToArray()),
                ["roles"] = new JsonArray(LineStyles.Roles.Select(c => (JsonNode)c).ToArray()),
                // Lapin's line types and the project's own (dash-dot among them: report #76, decision 1300); solid stands for continuous.
                ["patterns"] = new JsonArray(LineStyles.Patterns.Concat(Standards.LineTypeNames(DraftingResources.Book(q.Model))).Where(n => n != "continuous").Distinct(StringComparer.OrdinalIgnoreCase).Select(c => (JsonNode)c).ToArray()),
            };
        });

        r.Command("view.objectStyle", "Object styles", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            if ((string?)a["category"] is { } cat)
            {
                var role = (string?)a["role"] ?? "";
                if (!(LineStyles.Categories.Contains(cat) || cat == LineStyles.AllCategories) || !LineStyles.Roles.Contains(role)) throw new CommandException("An object style is a category and a role (cut, separation: the lines between layers, projection, hidden, overhead, beyond).");
                var styles = attrs["objectStyles"] as JsonObject ?? new JsonObject();
                var c = styles[cat] as JsonObject ?? new JsonObject();
                if (a["spec"] is JsonObject spec)
                {
                    if ((string?)spec["pattern"] is { } pat && !LineStyles.Patterns.Contains(pat) && !Standards.LineTypeNames(DraftingResources.Book(ctx.Model)).Contains(pat, StringComparer.OrdinalIgnoreCase)) throw new CommandException($"„{pat}” is not a line pattern.");
                    if (Json.Number(spec["pen"]) is { } pen && (!(pen >= 1 && pen <= LineStyles.PenCount))) throw new CommandException("A pen is 1 to 16.");
                    c[role] = spec.DeepClone();
                }
                else c.Remove(role);
                if (c.Count > 0) styles[cat] = c; else styles.Remove(cat);
                if (styles.Count > 0) attrs["objectStyles"] = styles; else attrs.Remove("objectStyles");
            }
            // How light halftone draws (0–100) and a sketch board's colour (#rrggbb); null resets (forum topic 392, decision 1218).
            if (a.ContainsKey("halftone") || a.ContainsKey("sketchColor"))
            {
                var defaults = attrs["viewDefaults"] as JsonObject ?? new JsonObject();
                Halftones.Write(defaults, a);
                if (defaults.Count > 0) attrs["viewDefaults"] = defaults; else attrs.Remove("viewDefaults");
            }
            // The level marker in sections and elevations: {levelMark: {style, size}}.
            if (a["levelMark"] is JsonObject lm)
            {
                var style = (string?)lm["style"] ?? LevelMark(project).Style;
                if (!LevelMarkStyles.Contains(style)) throw new CommandException("A level marker is an open, half or filled triangle, or a tick.");
                var size = Json.Number(lm["size"]) ?? LevelMark(project).Size;
                if (!(size >= 1 && size <= 20)) throw new CommandException("A level marker is 1 to 20 mm on paper.");
                var defaults = attrs["viewDefaults"] as JsonObject ?? new JsonObject();
                defaults["levelMark"] = new JsonObject { ["style"] = style, ["size"] = size };
                attrs["viewDefaults"] = defaults;
            }
            if ((string?)a["kind"] is { } kind && (string?)a["hiddenLines"] is var hl)
            {
                var defaults = attrs["viewDefaults"] as JsonObject ?? new JsonObject();
                var h = defaults["hiddenLines"] as JsonObject ?? new JsonObject();
                if (hl is "show" or "hide") h[kind] = hl; else h.Remove(kind);
                defaults["hiddenLines"] = h;
                attrs["viewDefaults"] = defaults;
            }
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });

        r.Query("view.drawing", (q, a) =>
        {
            var id = (string?)a["id"] ?? ((string?)a["storeyId"] is { } s ? "plan:" + s : "");
            var view = Find(q.Model, id) ?? throw new CommandException("There is no such view.");
            // With the interface's temporary hide and isolate, and Reveal hidden (ViewHiding): for the screen only, never kept.
            view = ViewHiding.Temporary(q.Model, view, a);
            // As another plan's reference level (`underlay: true`, forum topic 421 §5c): its model without its annotations.
            if (a["underlay"] is JsonValue uv && uv.TryGetValue<bool>(out var asUnder) && asUnder)
            {
                var attrs = view.CloneAttrs();
                attrs[VisibilityGraphics.UnderlayDrawingKey] = true;
                view = view.With(attrs: attrs);
            }
            return Drawing(q, view);
        });
    }
}
