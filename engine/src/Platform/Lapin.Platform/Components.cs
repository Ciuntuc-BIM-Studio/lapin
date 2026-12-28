using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>What a module keeps right round an instance's members, in the command's undo step (a room's doors, which stand in walls that are not members).</summary>
public interface IInstanceMembers
{
    /// <summary>Before instances are compared: what an edit said of something outside them written on the member it belongs to, so it is carried as any edit is.</summary>
    void Edited(ICommandContext ctx, IEdit edit) { }
    /// <summary>An instance placed, moved, brought up to another or with a building wall changed near it, its inner walls already stopped.</summary>
    void Placed(ICommandContext ctx, Entity group) { }
}

/// <summary>
/// Components (docs/components.md), SketchUp's way and as Revit's model groups: anything of the project's own on a storey,
/// walls with the doors and windows they host included; never a reference from a file. A component is a
/// <c>LapinComponent</c> and its instances are groups (<see cref="Groups"/>) carrying it and where they stand, so they are
/// picked, moved, copied and opened as groups are, and their members stay real elements: plans, quantities, schedules and
/// exports read them like any other. What changes inside one instance is carried to the others in the same undo step, each
/// member keeping its GlobalId (found by <c>componentKey</c>, the same in every instance). Walls inside an instance join
/// among themselves as the component says; where one meets a wall outside every instance is the instance's own: it stops in
/// that wall, found after each placing and never carried to the others (<see cref="StopInnerWalls"/>). An apartment type
/// (docs/plan-units.md) is a component of <c>kind: "unit"</c>, the same thing named and listed as a flat.
/// </summary>
public static class Components
{
    public const string Class = "LapinComponent";
    /// <summary>On an instance's group: its component.</summary>
    public const string Key = "component";
    /// <summary>On an instance's group: where it stands, [x, y, z, degrees, mirrored (0 or 1)]; mirrored first, about its own x axis, then turned.</summary>
    public const string XfKey = "componentXf";
    /// <summary>On a member: which member it is, the same in every instance.</summary>
    public const string MemberKey = "componentKey";
    /// <summary>On a component: "unit" for an apartment type (docs/plan-units.md).</summary>
    public const string KindKey = "kind";
    public const string UnitKind = "unit";
    /// <summary>On a member drawn in 2D: the detail set it is in (forum #224, Revit's attached detail groups).</summary>
    public const string DetailSetKey = "detailSet";
    /// <summary>
    /// The view a detail is kept on: none of the project's. It belongs to its instance, and every plan of the instance's storey
    /// draws it there, or (a side detail) every section and elevation that looks at its side (<see cref="DetailsIn"/>), so
    /// deleting, duplicating or saving a view never touches it.
    /// </summary>
    public const string DetailView = "component-detail";
    /// <summary>On a detail: the view it was drawn on, where it goes back when it leaves its instance and its storey has no plan to take it.</summary>
    const string DetailFromKey = "detailFrom";
    /// <summary>
    /// On a detail drawn in a section or an elevation: the side of the component it is drawn on, as the view looked at it in the
    /// component's own frame (<see cref="Sides"/>). None: a plan's detail.
    /// </summary>
    public const string DetailSideKey = "detailSide";
    /// <summary>
    /// On a side detail: how its points are kept, [x0, y0, s], from the side's own (x along the side from the instance's point,
    /// y up from its level): x = x0 + s·x', y = y0 + y'. The way the view it was drawn on saw the instance it was added to, so
    /// it is kept as drawn; the same in every instance's copy.
    /// </summary>
    public const string DetailFrameKey = "detailFrame";
    /// <summary>
    /// The sides of a component, each by the plan direction (in the component's own frame, before it is turned or mirrored) a
    /// view looks along to see it: the front from in front of it (south of it, unturned), looking north.
    /// </summary>
    public static readonly (string Name, Vec2 Look)[] Sides = [("front", new(0, 1)), ("back", new(0, -1)), ("left", new(1, 0)), ("right", new(-1, 0))];
    /// <summary>What may be a detail: 2D drafting (lines, hatches, texts, symbols, tags, dimensions).</summary>
    static readonly string[] DetailKinds = ["DRAFT", "TEXT", Symbols.Predefined, "TAG", "DIMENSION"];

    /// <summary>Whether an entity is a detail of a component: an annotation in a detail set.</summary>
    public static bool IsDetail(Entity e) => e.Class == IfcClass.Annotation && e.Str(DetailSetKey) != null;

    /// <summary>Whether a detail is drawn on a side of its component (a section's or an elevation's), not on its plan.</summary>
    public static bool IsSideDetail(Entity e) => e.Class == IfcClass.Annotation && e.Str(DetailSideKey) != null && e.Str("viewId") == DetailView;

    /// <summary>The detail sets of a component, by name, as its instances have them.</summary>
    public static IEnumerable<string> DetailSets(IModelView m, string component) =>
        Instances(m, component).SelectMany(g => Groups.MembersOf(m, g.Id)).Select(m.Get).OfType<Entity>().Where(IsDetail).Select(e => e.Str(DetailSetKey)!).Distinct().Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>The storey an instance stands on: its first member's that has one.</summary>
    static string? StoreyOfInstance(IModelView m, string group) =>
        Groups.MembersOf(m, group).Select(id => Spatial.StoreyOf(m, id)?.Id).FirstOrDefault(s => s != null);

    /// <summary>
    /// The model as a view draws its annotations: each instance's details as if drawn on the view, in the instance's own place
    /// (each instance has its own copy, carried by <see cref="Settle"/>), when the view's graphics show their set
    /// (<c>detailSets</c>, <see cref="VisibilityGraphics.HidesDetailSet"/>). A plan of an instance's storey draws its plan
    /// details as they are. A section or an elevation (<paramref name="spec"/>: as it is drawn) draws the side details of each
    /// instance it sees whose side it looks at (<see cref="SideMap"/>), mapped from the side to the view as the instance is
    /// turned and mirrored (<see cref="IElementPlacement.Carried"/>). The model itself when there are none.
    /// </summary>
    public static IModelView DetailsIn(IModelView m, Entity view, JsonObject? graphics, ViewSpec? spec = null, IServices? services = null)
    {
        var kind = view.Str("kind") ?? "plan";
        if (kind == "plan") return PlanDetailsIn(m, view, graphics);
        if (kind is not ("section" or "elevation") || spec == null) return m;
        List<Entity>? put = null;
        Dictionary<string, (string Side, double X0, double Y0, double S)?>? maps = null;
        foreach (var e in m.OfClass(IfcClass.Annotation))
        {
            if (!IsSideDetail(e) || e.Str(DetailSetKey) is not { } set || VisibilityGraphics.HidesDetailSet(graphics, set)) continue;
            if (Groups.Of(m, e.Id) is not { } g || Of(g) == null) continue;
            maps ??= [];
            if (!maps.TryGetValue(g.Id, out var map)) maps[g.Id] = map = SideMap(m, g, spec.Frame) is { } sm && Sees(m, g, spec) ? sm : null;
            if (map is not { } a || a.Side != e.Str(DetailSideKey) || Shown(e, a) is not { } t) continue;
            var attrs = CarriedAttrs(m, services, e, t);
            attrs["viewId"] = view.Id;
            (put ??= []).Add(e.With(attrs: attrs));
        }
        return put == null ? m : new OverlayModel(m, put);
    }

    static IModelView PlanDetailsIn(IModelView m, Entity view, JsonObject? graphics)
    {
        if (view.Str("storeyId") is not { } storey) return m;
        List<Entity>? put = null;
        Dictionary<string, string?>? storeys = null;
        foreach (var e in m.OfClass(IfcClass.Annotation))
        {
            if (e.Str("viewId") != DetailView || IsSideDetail(e) || e.Str(DetailSetKey) is not { } set || VisibilityGraphics.HidesDetailSet(graphics, set)) continue;
            if (Groups.Of(m, e.Id) is not { } g || Of(g) == null) continue;
            storeys ??= [];
            if (!storeys.TryGetValue(g.Id, out var on)) storeys[g.Id] = on = StoreyOfInstance(m, g.Id);
            if (on != storey) continue;
            var attrs = e.CloneAttrs();
            attrs["viewId"] = view.Id;
            (put ??= []).Add(e.With(attrs: attrs));
        }
        return put == null ? m : new OverlayModel(m, put);
    }

    /// <summary>
    /// How a view's drawing (<paramref name="frame"/>) sees an instance: the side it looks at, and the map from that side's
    /// own points (x along it from the instance's point, y up from the instance's level) to the drawing's, x = x0 + s·x',
    /// y = y0 + y' (s = -1 for a mirrored instance). Null when the view does not look square at one of its sides.
    /// </summary>
    public static (string Side, double X0, double Y0, double S)? SideMap(IModelView m, Entity group, ViewFrame frame) =>
        Of(group) == null ? null : SideMap(Xf(group), LevelOf(m, group, Groups.MembersOf(m, group.Id)), frame);

    static (string Side, double X0, double Y0, double S)? SideMap(double[] xf, double level, ViewFrame frame)
    {
        var look = new Vec2(frame.Dir.X, frame.Dir.Y);
        if (look.Length < 1e-9 || Math.Abs(frame.Dir.Z) > 1e-6 || Math.Abs(frame.Up.Z - 1) > 1e-6) return null;
        look = look.Normalized();
        var turn = xf[3] * Math.PI / 180;
        var mirrored = xf[4] != 0;
        var (c, sn) = (Math.Cos(turn), Math.Sin(turn));
        // The look in the component's own frame: turned back, then mirrored back about its own x axis.
        var own = new Vec2(look.X * c + look.Y * sn, -look.X * sn + look.Y * c);
        if (mirrored) own = new Vec2(own.X, -own.Y);
        foreach (var (name, side) in Sides)
        {
            if (Vec2.Dot(own, side) < 1 - 1e-6) continue;
            // The side's x runs along its look turned clockwise, as a view's right does; in the model, turned and mirrored.
            var along = new Vec2(side.Y, -side.X);
            if (mirrored) along = new Vec2(along.X, -along.Y);
            var world = new Vec2(along.X * c - along.Y * sn, along.X * sn + along.Y * c);
            var s = Vec2.Dot(world, new Vec2(frame.Right.X, frame.Right.Y)) < 0 ? -1.0 : 1.0;
            var x0 = Vec3.Dot(new Vec3(xf[0], xf[1], 0) - frame.Origin, frame.Right);
            return (name, x0, level - frame.Origin.Z, s);
        }
        return null;
    }

    /// <summary>The level an instance stands at: its storey's, raised by its own height.</summary>
    static double LevelOf(IModelView m, Entity group, IEnumerable<string> members) =>
        (members.Select(id => Spatial.StoreyOf(m, id)).FirstOrDefault(s => s != null)?.Num("elevation") ?? 0) + Xf(group)[2];

    /// <summary>Whether a section or an elevation sees an instance: some of it lies within its depth (and its ends, when it has them).</summary>
    static bool Sees(IModelView m, Entity group, ViewSpec spec)
    {
        var points = Groups.MembersOf(m, group.Id).Select(m.Get).OfType<Entity>().Where(e => e.Class != IfcClass.Annotation).SelectMany(PointsOf).ToList();
        if (points.Count == 0) return true;
        var f = spec.Frame;
        var depths = points.Select(p => f.Depth(new Vec3(p.X, p.Y, f.Origin.Z))).ToList();
        if (depths.Max() < -1e-6 || depths.Min() > spec.Below + 1e-6) return false;
        if (spec.Span is var (lo, hi))
        {
            var xs = points.Select(p => f.Map(new Vec3(p.X, p.Y, f.Origin.Z)).X).ToList();
            if (xs.Max() < lo - 1e-6 || xs.Min() > hi + 1e-6) return false;
        }
        return true;
    }

    /// <summary>The map of a side's own points to the drawing's, x = x0 + s·x', y = y0 + y', as a placement.</summary>
    static Placement2D MapOf(double x0, double y0, double s) =>
        new(p => new Vec2(x0 + s * p.X, y0 + p.Y), 0, s < 0, Math.PI / 2);

    /// <summary>How a side detail's points as kept (<see cref="DetailFrameKey"/>) go to a drawing that sees its side as <paramref name="a"/> says; null when it has no frame.</summary>
    static Placement2D? Shown(Entity e, (string Side, double X0, double Y0, double S) a)
    {
        if (FrameOf(e) is not var (hx, hy, hs)) return null;
        // Kept → the side's own: x' = hs·(x − hx), y' = y − hy; then to the drawing.
        var s = a.S * hs;
        return MapOf(a.X0 - s * hx, a.Y0 - hy, s);
    }

    static (double X0, double Y0, double S)? FrameOf(Entity e) =>
        e.Attrs[DetailFrameKey] is JsonArray { Count: 3 } f && Json.Number(f[0]) is { } x && Json.Number(f[1]) is { } y && Json.Number(f[2]) is { } s ? (x, y, s < 0 ? -1 : 1) : null;

    /// <summary>A detail's attributes carried by a placement, as its module carries them, without an edit.</summary>
    static JsonObject CarriedAttrs(IModelView m, IServices? services, Entity e, Placement2D t) =>
        services?.All<IElementPlacement>().FirstOrDefault(p => p.Handles(e))?.Carried(m, e, t) ?? Placement.Carry(e, t);

    /// <summary>
    /// How a side detail is carried by element.transform: in a section or an elevation (<paramref name="frame"/>, its
    /// origin, right and up) that sees its side, the view's own placement taken to the way it is kept; anywhere else (its
    /// instance moved, turned or mirrored as a whole, in a plan; brought up to another instance) it stays as it is, kept in
    /// the component's own frame.
    /// </summary>
    public static Placement2D SideCarry(IModelView m, Entity e, Placement2D t, (Vec3 Origin, Vec3 Right, Vec3 Up)? frame)
    {
        var still = Placement2D.Move(new Vec2(0, 0));
        if (frame is not { } fr || Groups.Of(m, e.Id) is not { } g || Of(g) == null) return still;
        var dir = new Vec3(-fr.Right.Y, fr.Right.X, 0);
        if (SideMap(m, g, new ViewFrame(fr.Origin, fr.Right, fr.Up, dir)) is not { } a || a.Side != e.Str(DetailSideKey) || Shown(e, a) is not { } d) return still;
        // d: kept → drawing; the view's placement seen from the kept points.
        var back = Inverse(d);
        var s = d.Mirrored ? -1.0 : 1.0;
        return new Placement2D(p => back.Point(t.Point(d.Point(p))), s > 0 ? t.Turn : -t.Turn, t.Mirrored, s > 0 ? t.Axis : Math.PI - t.Axis, t.Rise);
    }

    /// <summary>The way back of a side's map (x = x0 + s·x', y = y0 + y'): a drawing's points to the kept ones.</summary>
    static Placement2D Inverse(Placement2D d)
    {
        var o = d.Point(new Vec2(0, 0));
        var s = d.Mirrored ? -1.0 : 1.0;
        return MapOf(-s * o.X, -o.Y, s);
    }

    /// <summary>
    /// How points given in a view's drawing (a grip dragged, a shape written afresh, <c>drafting.updateDraft</c> with its
    /// <c>viewId</c>) go to a side detail's kept points: through the side the view sees of the detail's instance, as it stands
    /// now. Null for anything else (a plan's detail, plain drafting, a view that does not see its side): the points as given.
    /// </summary>
    public static Placement2D? FromView(ICommandContext ctx, Entity e, string? viewId)
    {
        if (viewId == null || !IsSideDetail(e) || Views.Find(ctx.Model, viewId) is not { } view || view.Str("kind") is not ("section" or "elevation")) return null;
        if (Groups.Of(ctx.Model, e.Id) is not { } g || Of(g) == null || Views.SpecOf(ctx.Query, view) is not { } spec) return null;
        return SideMap(ctx.Model, g, spec.Frame) is { } a && a.Side == e.Str(DetailSideKey) && Shown(e, a) is { } d ? Inverse(d) : null;
    }

    /// <summary>
    /// Details left without an instance (ungrouped, taken out, made plain): plain drafting again, on a plan of the storey their
    /// instance stood on (its floor plan, else the storey's own), or the view they were drawn on.
    /// </summary>
    static void Unkeep(ICommandContext ctx, IEdit edit)
    {
        var m = ctx.Model;
        foreach (var e in m.OfClass(IfcClass.Annotation).Where(x => x.Str("viewId") == DetailView).ToList())
        {
            if (Groups.Of(m, e.Id) is { } g && Of(g) != null) continue;
            var storey = edit.RelationChanges.Select(r => r.Before).Where(r => r is { Class: Groups.Rel } && r.Related.Contains(e.Id))
                .SelectMany(r => r!.Related).Where(x => x != e.Id).Select(x => Spatial.StoreyOf(m, x)?.Id).FirstOrDefault(s => s != null);
            var attrs = e.CloneAttrs();
            var from = attrs[DetailFromKey]?.GetValue<string>();
            if (IsSideDetail(e)) attrs = Unside(ctx, edit, e, from) ?? attrs;
            else attrs["viewId"] = storey != null ? StoreyPlans.Of(m, storey)?.Id ?? "plan:" + storey
                : from != null && Views.Find(m, from) != null ? from : Spatial.Storeys(m).FirstOrDefault() is { } first ? "plan:" + first.Id : from;
            attrs.Remove(DetailSetKey);
            attrs.Remove(DetailFromKey);
            attrs.Remove(DetailSideKey);
            attrs.Remove(DetailFrameKey);
            attrs.Remove(MemberKey);
            ctx.Replace(e.With(attrs: attrs));
        }
    }

    /// <summary>
    /// A side detail left without its instance: plain drafting on a section or an elevation that looks at its side of the
    /// instance it left (the one it was drawn on first), where that view drew it; on the view it was drawn on, as kept, when
    /// none does.
    /// </summary>
    static JsonObject? Unside(ICommandContext ctx, IEdit edit, Entity e, string? from)
    {
        var m = ctx.Model;
        var rel = edit.RelationChanges.Select(r => r.Before).FirstOrDefault(r => r is { Class: Groups.Rel } && r.Related.Contains(e.Id));
        var group = rel == null ? null : m.Get(rel.Relating) ?? edit.EntityChanges.FirstOrDefault(c => c.Id == rel.Relating)?.Before;
        if (group == null || Of(group) == null) return null;
        var level = LevelOf(m, group, rel!.Related.Where(x => x != e.Id));
        var views = m.OfClass(Views.Class).Where(v => v.Str("kind") is "section" or "elevation").OrderBy(v => v.Id == from ? 0 : 1);
        foreach (var view in views)
        {
            if (Views.SpecOf(ctx.Query, view) is not { } spec || SideMap(Xf(group), level, spec.Frame) is not { } a || a.Side != e.Str(DetailSideKey) || Shown(e, a) is not { } t) continue;
            var attrs = CarriedAttrs(m, ctx.Services, e, t);
            attrs["viewId"] = view.Id;
            return attrs;
        }
        var kept = e.CloneAttrs();
        if (from != null) kept["viewId"] = from;
        return kept;
    }

    /// <summary>An instance copied by a command that leaves drafting out (Copy to storeys): its details copied into its twin, naming the twin's members.</summary>
    public static void CopyDetails(ICommandContext ctx, string group, string twin, IReadOnlyDictionary<string, string> names)
    {
        var m = ctx.Model;
        if (m.Get(group) is not { } g || Of(g) == null) return;
        var made = new List<string>();
        foreach (var d in Groups.MembersOf(m, group).Select(m.Get).OfType<Entity>().Where(IsDetail).ToList())
        {
            var text = d.Attrs.ToJsonString();
            foreach (var (a, b) in names) text = text.Replace(a, b, StringComparison.Ordinal);
            var copy = new Entity(ctx.NewId(), d.Class, d.Name, JsonNode.Parse(text)!.AsObject(), d.PredefinedType);
            ctx.Add(copy);
            made.Add(copy.Id);
        }
        if (made.Count > 0) ctx.RelateAll(Groups.Rel, twin, made);
    }

    public static string? Of(Entity group) => group.Class == Groups.Class ? group.Str(Key) : null;

    public static IEnumerable<Entity> Instances(IModelView m, string component) => Groups.All(m).Where(g => Of(g) == component);

    static bool IsUnit(IModelView m, string? component) => component != null && m.Get(component)?.Str(KindKey) == UnitKind;

    /// <summary>
    /// Whether an element can be part of a component (an apartment type as well): anything of the project's own that stands
    /// on a storey, walls included; what a wall hosts comes with its wall. A reference from a file is refused: it stays where
    /// the file put it, so it cannot be copied to another instance.
    /// </summary>
    public static bool Takes(IModelView m, Entity e) =>
        !StoredBodies.Has(e) && e.Attrs["reference"] == null && Hosts(m, e) == null && Groups.Groupable(m, e);

    /// <summary>The wall an element is hosted by: a door through its opening, an opening directly.</summary>
    static Entity? Hosts(IModelView m, Entity e) =>
        m.RelatingOf(e.Id, IfcClass.RelFillsElement) is { } opening ? m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) ?? opening : m.RelatingOf(e.Id, IfcClass.RelVoidsElement);

    /// <summary>What a member hosts, its openings and what fills them, each found again by its own key.</summary>
    static IEnumerable<Entity> HostedBy(IModelView m, string member)
    {
        foreach (var o in m.RelatedOf(member, IfcClass.RelVoidsElement).ToList())
        {
            yield return o;
            foreach (var f in m.RelatedOf(o.Id, IfcClass.RelFillsElement).ToList()) yield return f;
        }
    }

    static void GiveKey(ICommandContext ctx, Entity e)
    {
        if (e.Str(MemberKey) != null) return;
        var a = e.CloneAttrs();
        a[MemberKey] = ctx.NewId();
        ctx.Replace(e.With(attrs: a));
    }

    static double[] Xf(Entity g)
    {
        if (g.Attrs[XfKey] is not JsonArray { Count: >= 4 } a) return [0, 0, 0, 0, 0];
        var x = a.Select(v => Json.Number(v) ?? 0).ToList();
        return [x[0], x[1], x[2], x[3], x.Count > 4 ? x[4] : 0];
    }

    static JsonArray Write(double[] x) => new(Math.Round(x[0], 9), Math.Round(x[1], 9), Math.Round(x[2], 9), Math.Round(x[3], 9), x[4]);

    /// <summary>Where an instance stands once carried by a placement; a mirror turns its handedness over.</summary>
    static double[] Carry(double[] xf, Placement2D t, double up)
    {
        var p = t.Point(new Vec2(xf[0], xf[1]));
        return t.Mirrored
            ? [p.X, p.Y, xf[2] + up, 2 * t.Axis * 180 / Math.PI - xf[3], xf[4] == 0 ? 1 : 0]
            : [p.X, p.Y, xf[2] + up, xf[3] + t.Turn * 180 / Math.PI, xf[4]];
    }

    /// <summary>An instance moved or turned as a whole: where it stands now. Its members are as they were, seen from it, so nothing follows.</summary>
    public static void MovedInstance(ICommandContext ctx, string groupId, Placement2D t, double up)
    {
        if (ctx.Model.Get(groupId) is not { } g || Of(g) == null) return;
        var attrs = g.CloneAttrs();
        attrs[XfKey] = Write(Carry(Xf(g), t, up));
        ctx.Replace(g.With(attrs: attrs));
    }

    /// <summary>An instance copied: the copy is another instance of the same component.</summary>
    public static void CopiedInstance(ICommandContext ctx, Entity group, Entity twin, Placement2D t, double up)
    {
        if (Of(group) is not { } c) return;
        var attrs = twin.CloneAttrs();
        attrs[Key] = c;
        attrs[XfKey] = Write(Carry(Xf(group), t, up));
        ctx.Replace(twin.With(attrs: attrs));
    }

    /// <summary>The component a group is an instance of (an apartment type or another), and where it stands; null for any other group.</summary>
    public static (Entity Type, double X, double Y, double Z, double Degrees, bool Mirrored, bool Unit)? InstanceOf(IModelView m, Entity group)
    {
        if (Of(group) is not { } c || m.Get(c) is not { } type) return null;
        var x = Xf(group);
        return (type, x[0], x[1], x[2], x[3], x[4] != 0, IsUnit(m, c));
    }

    /// <summary>An instance read back from a file that says so, under the group's GlobalId: its type made once, the members its own again.</summary>
    public static void Restore(IEdit edit, string groupId, string name, string typeId, string typeName, IReadOnlyList<string> members, double[] xf, bool unit = true)
    {
        var m = edit.Model;
        var there = members.Select(m.Get).OfType<Entity>().Where(e => Groups.Groupable(m, e) && e.Str(MemberKey) != null).Select(e => e.Id).ToList();
        if (there.Count == 0 || m.Get(groupId) != null) return;
        if (m.Get(typeId) == null) edit.Add(new Entity(typeId, Class, typeName, unit ? new JsonObject { [KindKey] = UnitKind } : []));
        edit.Add(new Entity(groupId, Groups.Class, name, new JsonObject { [Key] = typeId, [XfKey] = Write(xf) }));
        edit.RelateAll(Groups.Rel, groupId, there);
    }

    /// <summary>The placement that takes what is in one instance to where it is in another.</summary>
    static Placement2D Between(double[] from, double[] to)
    {
        // One mirrored and the other not: a reflection about the line halfway between their turns; else a turn.
        if ((from[4] != 0) != (to[4] != 0))
        {
            var axis = (to[3] + from[3]) * Math.PI / 360;
            var (c2, s2) = (Math.Cos(2 * axis), Math.Sin(2 * axis));
            return new Placement2D(p =>
            {
                var (dx, dy) = (p.X - from[0], p.Y - from[1]);
                return new Vec2(to[0] + dx * c2 + dy * s2, to[1] + dx * s2 - dy * c2);
            }, 0, true, axis);
        }
        var turn = (to[3] - from[3]) * Math.PI / 180;
        var (c, s) = (Math.Cos(turn), Math.Sin(turn));
        return new Placement2D(p =>
        {
            var (dx, dy) = (p.X - from[0], p.Y - from[1]);
            return new Vec2(to[0] + dx * c - dy * s, to[1] + dx * s + dy * c);
        }, turn, false);
    }

    static IEnumerable<string> DependentsOf(ICommandContext ctx, Entity e) =>
        ctx.Services.All<IElementPlacement>().FirstOrDefault(p => p.Handles(e))?.Dependents(ctx.Model, e) ?? [];

    /// <summary>
    /// After a command: the instances it changed from within (a member edited, added or taken out, a member's sketch redrawn)
    /// carried to the other instances of their components. An instance moved, copied or just made is not an edit of its
    /// component; a component left without instances goes.
    /// </summary>
    public static void Settle(ICommandContext ctx, IEdit edit)
    {
        var m = ctx.Model;
        if (!m.OfClass(Class).Any()) return;
        var hooks = ctx.Services.All<IInstanceMembers>();
        foreach (var h in hooks) h.Edited(ctx, edit);
        var changed = edit.EntityChanges;
        // A group made, changed or taken away, a component's own entity, or a member joining or leaving a group.
        // Or a kept detail made or changed outside any instance (a copy of one): plain drafting again (audit 28.12.2026).
        var groupsChanged = changed.Any(c => (c.After ?? c.Before)?.Class is Groups.Class or Class)
            || edit.RelationChanges.Any(r => (r.After ?? r.Before)?.Class == Groups.Rel)
            || changed.Any(c => c.After is { Class: IfcClass.Annotation } a && a.Str("viewId") == DetailView && !InInstance(m, c.Id));
        // Instances this command made, moved or took away: their members changed with them.
        var whole = changed.Where(c => (c.After ?? c.Before)?.Class == Groups.Class && (c.After?.Str(Key) != null || c.Before?.Str(Key) != null)
            && (c.Before == null || c.After == null || c.Before.Attrs[XfKey]?.ToJsonString() != c.After.Attrs[XfKey]?.ToJsonString() || c.Before.Str(Key) != c.After.Str(Key))).Select(c => c.Id).ToHashSet();
        // The instances whose place in the building is to be looked at again.
        var placed = new List<string>(whole);
        var touched = new List<Entity>();
        // The members of each instance that changed: only they are made again in the others.
        var dirty = new Dictionary<string, HashSet<string>>();
        void Touch(string? groupId, string? member = null)
        {
            if (groupId == null || whole.Contains(groupId) || m.Get(groupId) is not { } g || Of(g) == null) return;
            if (touched.All(x => Of(x) != Of(g))) touched.Add(g);
            if (touched.First(x => Of(x) == Of(g)).Id != g.Id) return;
            if (!dirty.TryGetValue(g.Id, out var set)) dirty[g.Id] = set = [];
            if (member != null) set.Add(member);
        }
        void TouchMember(string id) { if (Groups.Of(m, id) is { } g) Touch(g.Id, id); }
        var ids = changed.Select(c => c.Id).ToHashSet();
        foreach (var c in changed)
        {
            if (c.After == null) continue;
            // A wall's end following the building's wall it stops in is that instance's own.
            if (!whole.Contains(Groups.Of(m, c.Id)?.Id ?? "") && FollowsLimit(ctx, edit, c)) continue;
            TouchMember(c.Id);
            // What a wall hosts, and what belongs to a member without being one (its layer usage).
            if (Hosts(m, c.After) is { } host) TouchMember(host.Id);
            else if (c.After.Class == IfcClass.MaterialLayerSetUsage)
                foreach (var e in m.RelatedOf(c.Id, IfcClass.RelAssociatesMaterial).ToList()) TouchMember(e.Id);
        }
        // A member joining or leaving shows on the group's relationship, a door coming or going on its wall's, a type changed on the element's.
        foreach (var r in edit.RelationChanges)
        {
            var rel = (r.After ?? r.Before)!;
            if (rel.Class == Groups.Rel)
            {
                Touch(rel.Relating);
                foreach (var e in rel.Related) if (m.Get(e) != null && Groups.Of(m, e)?.Id == rel.Relating) Touch(rel.Relating, e);
            }
            else if (rel.Class == IfcClass.RelVoidsElement) TouchMember(rel.Relating);
            else if (rel.Class == IfcClass.RelFillsElement && m.RelatingOf(rel.Relating, IfcClass.RelVoidsElement) is { } wall) TouchMember(wall.Id);
            else if (rel.Class is IfcClass.RelDefinesByType or IfcClass.RelAssociatesMaterial)
                foreach (var e in rel.Related.Append(rel.Relating).Where(x => m.Get(x) != null && Groups.Of(m, x) != null)) TouchMember(e);
            // A join inside an instance is the type's; one that leaves it, to the building, is the instance's own.
            else if (rel.Class == IfcClass.RelConnectsPathElements)
            {
                var ends = rel.Related.Append(rel.Relating).ToList();
                if (ends.All(x => m.Get(x) != null) && ends.Select(x => Groups.Of(m, x)?.Id).Distinct().ToList() is [{ }]) foreach (var e in ends) TouchMember(e);
            }
            // A member on another storey stands among that storey's walls.
            else if (rel.Class == IfcClass.RelContainedInSpatialStructure)
                foreach (var e in (r.After?.Related ?? []).Except(r.Before?.Related ?? []))
                    if (Groups.Of(m, e) is { } g && Of(g) != null) placed.Add(g.Id);
        }
        // A member's sketch redrawn: the solid itself did not change. Looked for only when the command changed something that is in
        // no instance (a sketch is not a member), and only on the members a placement gives dependents to (audit E19).
        if (changed.Any(c => c.After != null && !InInstance(m, c.Id)))
        {
            var placements = ctx.Services.All<IElementPlacement>();
            foreach (var g in Groups.All(m).Where(g => Of(g) != null).ToList())
                foreach (var id in Groups.MembersOf(m, g.Id).ToList())
                    if (m.Get(id) is { } member && placements.FirstOrDefault(p => p.Handles(member)) is { } p && p.Dependents(m, member).Any(ids.Contains)) Touch(g.Id, id);
        }
        foreach (var source in touched)
        {
            placed.Add(source.Id);
            placed.AddRange(Carry(ctx, source, dirty.GetValueOrDefault(source.Id) ?? []));
        }
        placed.AddRange(NearChangedWalls(ctx, changed));
        foreach (var id in placed.Distinct().ToList())
            if (m.Get(id) is { } g && Of(g) != null)
            {
                StopInnerWalls(ctx, g);
                foreach (var h in hooks) h.Placed(ctx, m.Get(id)!);
            }
        // What leaves an instance, and a component left with none, only when a group or its members changed (audit E19).
        if (groupsChanged)
        {
            Unkeep(ctx, edit);
            var used = Groups.All(m).Select(Of).OfType<string>().ToHashSet(StringComparer.Ordinal);
            foreach (var c in m.OfClass(Class).ToList()) if (!used.Contains(c.Id)) ctx.Remove(c.Id);
        }
    }

    /// <summary>Whether an element is a member of an instance of a component.</summary>
    static bool InInstance(IModelView m, string id) => Groups.Of(m, id) is { } g && Of(g) != null;

    /// <summary>The members of every component's instances: their walls stop in the building as <see cref="StopInnerWalls"/> says, not by <see cref="Joins.Auto"/>.</summary>
    public static IEnumerable<string> InstanceMemberIds(IModelView m) =>
        Groups.All(m).Where(g => Of(g) != null).SelectMany(g => Groups.MembersOf(m, g.Id));

    /// <summary>The instances near a wall of the building this command made, moved or took away (their members may meet it).</summary>
    static IEnumerable<string> NearChangedWalls(ICommandContext ctx, IReadOnlyList<Change<Entity>> changed)
    {
        var m = ctx.Model;
        if (ctx.Services.Get<IPathElements>() is not { } paths) return [];
        var ends = new List<(Vec2 A, Vec2 B)>();
        foreach (var c in changed)
        {
            if (c.After != null && InInstance(m, c.Id)) continue;
            foreach (var e in new[] { c.Before, c.After })
                if (e != null && paths.IsPath(e.Class) && e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray) ends.Add((Joins.Start(e), Joins.End(e)));
        }
        if (ends.Count == 0) return [];
        const double Reach = 1.5;
        var near = new List<string>();
        foreach (var g in Groups.All(m).Where(g => Of(g) != null))
        {
            var points = Groups.MembersOf(m, g.Id).Select(m.Get).OfType<Entity>().SelectMany(PointsOf).ToList();
            if (points.Count == 0) continue;
            var (x0, x1, y0, y1) = (points.Min(p => p.X) - Reach, points.Max(p => p.X) + Reach, points.Min(p => p.Y) - Reach, points.Max(p => p.Y) + Reach);
            if (ends.Any(w => Math.Max(w.A.X, w.B.X) >= x0 && Math.Min(w.A.X, w.B.X) <= x1 && Math.Max(w.A.Y, w.B.Y) >= y0 && Math.Min(w.A.Y, w.B.Y) <= y1)) near.Add(g.Id);
        }
        return near;
    }

    /// <summary>
    /// What a command left of a member's axis, when all it did was take an end along with the building's wall the end stops in:
    /// that end moved along the member's own line, or the wall moved too (its end, carried with the wall, then put back on the
    /// member's line, so a wall slid along itself does not skew it). Not an edit of the type. Anything else (the member turned,
    /// its free end moved, a free end drawn out to the wall) is one.
    /// </summary>
    static bool FollowsLimit(ICommandContext ctx, IEdit edit, Change<Entity> c)
    {
        var m = ctx.Model;
        if (c.Before is not { } before || c.After is not { } after || before.Attrs["start"] is not JsonArray || before.Attrs["end"] is not JsonArray
            || after.Attrs["start"] is not JsonArray || after.Attrs["end"] is not JsonArray) return false;
        if (Groups.Of(m, c.Id) is not { } g || Of(g) == null || PathCurve.Of(after).IsArc) return false;
        var (was, now) = (before.CloneAttrs(), after.CloneAttrs());
        foreach (var k in new[] { "start", "end" }) { was.Remove(k); now.Remove(k); }
        if (!JsonNode.DeepEquals(was, now)) return false;
        var line = Joins.End(before) - Joins.Start(before);
        if (line.Length < 1e-9) return false;
        var dir = line.Normalized();
        // Both ends gone the same way: the member itself was moved, whatever moved with it.
        var (byStart, byEnd) = (Joins.Start(after) - Joins.Start(before), Joins.End(after) - Joins.End(before));
        if (byStart.Length > 1e-9 && (byStart - byEnd).Length < 1e-9) return false;
        var moved = false;
        var put = new List<(string Key, Vec2 At)>();
        foreach (var (key, end) in new[] { ("start", 0), ("end", 1) })
        {
            var (from, to) = (end == 0 ? Joins.Start(before) : Joins.End(before), end == 0 ? Joins.Start(after) : Joins.End(after));
            if ((to - from).Length < 1e-9) continue;
            moved = true;
            if (LimitAt(m, edit, c.Id, g.Id, end) is not { } wall) return false;
            if (Math.Abs(Vec2.Cross(dir, to - from)) < 1e-6) continue;
            if (!edit.EntityChanges.Any(x => x.Id == wall.Id)) return false;
            var along = Joins.End(wall) - Joins.Start(wall);
            var sin = Vec2.Cross(dir, along.Normalized());
            if (Math.Abs(sin) < 1e-6) return false;
            put.Add((key, from + dir * (Vec2.Cross(Joins.Start(wall) - from, along.Normalized()) / sin)));
        }
        if (!moved) return false;
        if (put.Count > 0)
        {
            var attrs = after.CloneAttrs();
            foreach (var (key, at) in put) attrs[key] = new JsonArray(at.X, at.Y);
            ctx.Replace(after.With(attrs: attrs));
        }
        return true;
    }

    /// <summary>The wall outside the instance a member's end is joined to, or was until this command: one the join did not just reach, unless that wall changed too (one just drawn or moved).</summary>
    static Entity? LimitAt(IModelView m, IEdit edit, string member, string group, int end)
    {
        var at = end == 0 ? "ATSTART" : "ATEND";
        var changes = edit.RelationChanges;
        var gone = changes.Where(x => x.Before is { Class: IfcClass.RelConnectsPathElements } && x.After == null && x.Before.Touches(member)).Select(x => x.Before!);
        foreach (var r in Joins.Of(m, member).Concat(gone))
        {
            if ((string?)r.Attrs?[r.Relating == member ? "relatingConnection" : "relatedConnection"] != at) continue;
            if (m.Get(Joins.Other(r, member)) is not { } wall || Groups.Of(m, wall.Id)?.Id == group) continue;
            var isNew = changes.Any(x => x.Id == r.Id && x.Before == null);
            if (!isNew || edit.EntityChanges.Any(x => x.Id == wall.Id)) return wall;
        }
        return null;
    }

    /// <summary>
    /// A component's walls in their place (an apartment type's inner walls): each end joined outside the instance and no longer meeting goes free,
    /// a T drawn on a building wall becomes a stop, and each free end stops in the nearest wall of the building on its storey
    /// (not another flat's). Only the member changes; the building's wall is left as it is.
    /// </summary>
    static void StopInnerWalls(ICommandContext ctx, Entity group)
    {
        var m = ctx.Model;
        if (Of(group) == null || ctx.Services.Get<IPathElements>() is not { } paths) return;
        var members = Groups.MembersOf(m, group.Id).ToHashSet();
        foreach (var id in members)
        {
            if (m.Get(id) is not { } e || !paths.IsPath(e.Class) || e.Attrs["start"] is not JsonArray || e.Attrs["end"] is not JsonArray) continue;
            foreach (var r in Joins.Of(m, id).ToList())
            {
                var other = Joins.Other(r, id);
                if (members.Contains(other)) continue;
                if (Joins.Compute(m, r, paths, out _) is not { } join) { ctx.RemoveRelation(r.Id); continue; }
                if (r.Related[0] != id || m.Get(other) is not { } wall || InInstance(m, other) || (string?)r.Attrs?["kind"] != "T") continue;
                var tip = join.B.Connection == Connection.AtStart ? join.B.Wall.Start : join.B.Wall.End;
                var mine = join.B.Connection == Connection.AtStart ? Joins.Start(m.Get(id)!) : Joins.End(m.Get(id)!);
                if (!Joins.Stops(r) || (tip - mine).Length > 1e-9) Joins.Join(ctx, paths, wall, m.Get(id)!, JoinStyle.Butt, stop: true);
            }
            if (Spatial.StoreyOf(m, id) is not { } storey) continue;
            var building = m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure).Where(w => w.Class == e.Class && !InInstance(m, w.Id) && !StoredBodies.Has(w)).ToList();
            foreach (var end in new[] { 0, 1 })
                if (!Joins.JoinedEnds(m, m.Get(id)!)[end]) Joins.Stop(ctx, paths, m.Get(id)!, end, building);
        }
    }

    /// <summary>An instance about to move away: its joins to walls that stay go, so nothing of the building is dragged; found again once it stands (<see cref="StopInnerWalls"/>).</summary>
    public static void Leaving(ICommandContext ctx, IEnumerable<string> groups, IReadOnlySet<string> moving)
    {
        var m = ctx.Model;
        foreach (var g in groups)
        {
            if (m.Get(g) is not { } group || Of(group) == null) continue;
            var members = Groups.MembersOf(m, g).ToHashSet();
            foreach (var id in members)
                foreach (var r in Joins.Of(m, id).ToList())
                    if (Joins.Other(r, id) is var other && !members.Contains(other) && !moving.Contains(other)) ctx.RemoveRelation(r.Id);
        }
    }

    /// <summary>The other instances brought up to this one: the members that changed made again, under the ids they had; the rest left alone.</summary>
    static List<string> Carry(ICommandContext ctx, Entity source, IReadOnlySet<string> changedMembers)
    {
        var reached = new List<string>();
        var m = ctx.Model;
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("The modules are not at hand.");
        var from = Xf(source);
        var members = Groups.MembersOf(m, source.Id).ToList();
        foreach (var id in members)
        {
            if (m.Get(id) is not { } e) continue;
            if (!Takes(m, e))
                throw new CommandException($"„{e.Name}” cannot be part of a component: references from a file cannot.");
            GiveKey(ctx, e);
            foreach (var hosted in HostedBy(m, id).ToList()) GiveKey(ctx, hosted);
        }
        foreach (var other in Instances(m, Of(source)!).Where(g => g.Id != source.Id).ToList())
        {
            var to = Xf(other);
            var all = Groups.MembersOf(m, other.Id).Select(m.Get).OfType<Entity>().ToList();
            var storey = all.Select(e => Spatial.StoreyOf(m, e.Id)?.Id).FirstOrDefault(s => s != null);
            var keys = members.Select(id => m.Get(id)?.Str(MemberKey)).ToHashSet();
            var there = all.Select(e => e.Str(MemberKey)).ToHashSet();
            // What changed, and what the other instance does not have yet; what it has and this one no longer does goes.
            var carried = members.Where(id => changedMembers.Contains(id) || !there.Contains(m.Get(id)?.Str(MemberKey))).ToList();
            var carriedKeys = carried.Select(id => m.Get(id)?.Str(MemberKey)).ToHashSet();
            var old = all.Where(e => carriedKeys.Contains(e.Str(MemberKey)) || !keys.Contains(e.Str(MemberKey))).ToList();
            if (carried.Count == 0 && old.Count == 0) continue;
            reached.Add(other.Id);
            var result = ElementTransform.Run(ctx, new JsonObject { ["ids"] = new JsonArray([.. carried.Select(x => (JsonNode)x)]), ["op"] = "copy" }, Between(from, to));
            var copies = result.Copies;
            // A join between what was carried and what stayed: the copy joins the member that stayed.
            var stayed = all.Where(e => !old.Contains(e) && e.Str(MemberKey) != null).ToDictionary(e => e.Str(MemberKey)!, e => e.Id);
            foreach (var r in copies.Keys.SelectMany(id => m.RelationsOf(id, IfcClass.RelConnectsPathElements)).DistinctBy(r => r.Id).ToList())
            {
                var ends = r.Related.Append(r.Relating).ToList();
                if (ends.All(copies.ContainsKey) || !ends.All(e => copies.ContainsKey(e) || (m.Get(e)?.Str(MemberKey) is { } k && stayed.ContainsKey(k)))) continue;
                string Target(string e) => copies.TryGetValue(e, out var c) ? c : stayed[m.Get(e)!.Str(MemberKey)!];
                ctx.AddRelation(new Relation(ctx.NewId(), r.Class, Target(r.Relating), [.. r.Related.Select(Target)], r.Attrs?.DeepClone() as JsonObject));
            }
            // On the instance's own storey, with the storey's heights.
            if (storey != null && m.Get(storey) is { } target)
                StoreyMove.Move(ctx, [.. copies.Values.Select(m.Get).OfType<Entity>().Where(e => Spatial.StoreyOf(m, e.Id) is { } s && s.Id != storey)], target, "storey");
            // Under the ids the instance had, its GlobalIds staying: the copies join it, what it had goes with its sketches.
            ctx.RelateAll(Groups.Rel, other.Id, copies.Values);
            var keep = new Dictionary<string, string>();
            foreach (var (original, copy) in copies)
                if (m.Get(original)?.Str(MemberKey) is { } key && old.FirstOrDefault(e => e.Str(MemberKey) == key) is { } was)
                {
                    keep[copy] = was.Id;
                    // What it hosts keeps its ids too, found by key.
                    var hostedThere = HostedBy(m, was.Id).Where(h => h.Str(MemberKey) != null).ToDictionary(h => h.Str(MemberKey)!, h => h.Id);
                    foreach (var h in HostedBy(m, copy).ToList())
                        if (h.Str(MemberKey) is { } hk && hostedThere.TryGetValue(hk, out var hid)) keep[h.Id] = hid;
                }
            var gone = old.Select(e => e.Id).ToList();
            var sketches = old.SelectMany(e => DependentsOf(ctx, e)).Distinct().ToList();
            catalog.Command("element.delete")!.Handler(ctx, new JsonObject { ["ids"] = new JsonArray([.. gone.Select(x => (JsonNode)x)]) });
            foreach (var s in sketches) if (m.Get(s) != null) ctx.Remove(s);
            // What the copies say of the source's ids (a room naming its door) says it of this instance's.
            var names = new Dictionary<string, string>(keep);
            foreach (var (original, copy) in copies)
            {
                if (keep.TryGetValue(copy, out var kept)) names[original] = kept;
                var hostedHere = HostedBy(m, copy).Where(h => h.Str(MemberKey) != null).ToDictionary(h => h.Str(MemberKey)!, h => keep.GetValueOrDefault(h.Id, h.Id));
                foreach (var h in HostedBy(m, original).ToList())
                    if (h.Str(MemberKey) is { } hk && hostedHere.TryGetValue(hk, out var here)) names[h.Id] = here;
            }
            foreach (var e in members.Select(m.Get).OfType<Entity>())
                if (!names.ContainsKey(e.Id) && e.Str(MemberKey) is { } mk && stayed.TryGetValue(mk, out var stay)) names[e.Id] = stay;
            foreach (var (copy, id) in keep) Rename(ctx, copy, id, names);
            // A copy with nothing to replace still names the source's ids.
            foreach (var copy in copies.Values.Where(c => !keep.ContainsKey(c))) if (m.Get(copy) is { } fresh) Reword(ctx, fresh, names);
            foreach (var hostedId in copies.Values.Select(c => keep.GetValueOrDefault(c, c)).SelectMany(c => HostedBy(m, c).ToList()).Where(h => h.Str("roomOpening") != null).Select(h => h.Id).ToList())
                if (m.Get(hostedId) is { } h) Reword(ctx, h, names);
            // At the instance's own height.
            foreach (var id in copies.Values.Select(c => keep.GetValueOrDefault(c, c)))
            {
                var dz = to[2] - from[2];
                if (Math.Abs(dz) > 1e-9 && m.Get(id) is { } placed) ElementRise.Lift(ctx, placed, dz);
            }
        }
        return reached;
    }

    static void Reword(ICommandContext ctx, Entity e, IReadOnlyDictionary<string, string> names)
    {
        var text = e.Attrs.ToJsonString();
        var next = text;
        foreach (var (a, b) in names) next = next.Replace(a, b, StringComparison.Ordinal);
        if (next != text) ctx.Replace(e.With(attrs: JsonNode.Parse(next)!.AsObject()));
    }

    /// <summary>A copy takes the id of the member it replaces, in its relationships and wherever the instance's members name it.</summary>
    static void Rename(ICommandContext ctx, string from, string to, IReadOnlyDictionary<string, string> names)
    {
        var m = ctx.Model;
        if (m.Get(from) is not { } e) return;
        var relations = m.RelationsOf(from).ToList();
        foreach (var r in relations) ctx.RemoveRelation(r.Id);
        ctx.Remove(from);
        var text = e.Attrs.ToJsonString();
        foreach (var (a, b) in names) text = text.Replace(a, b, StringComparison.Ordinal);
        ctx.Add(new Entity(to, e.Class, e.Name, JsonNode.Parse(text)!.AsObject(), e.PredefinedType));
        foreach (var r in relations)
            ctx.AddRelation(r with { Relating = r.Relating == from ? to : r.Relating, Related = [.. r.Related.Select(x => x == from ? to : x)] });
    }

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Component", [], "#888888", Kind: "resource", Template: false));

        // What is selected made a component: one instance, standing where it is.
        r.Command("component.make", "Make component", (ctx, a) =>
        {
            // A module's own elements or groups: its module says (docs/overrides.md, Driven elements).
            var (elements, groups) = Groups.Expand(ctx.Model, Driven.Rest(Args.Ids(a), Driven.Before(ctx, new DrivenEdit("component.make", Args.Ids(a), a))));
            var unit = (string?)a["kind"] == UnitKind;
            var selected = elements.Select(ctx.Model.Get).OfType<Entity>().ToList();
            // A door selected with its wall comes with it; on its own it would be left in a wall that is not part of the component.
            if (selected.FirstOrDefault(e => Hosts(ctx.Model, e) is { } h && !selected.Any(x => x.Id == h.Id)) is { } alone)
                throw new CommandException($"„{alone.Name}” is in a wall that is not selected: select the wall too, or let a room carry it.");
            var entities = selected.Where(e => Hosts(ctx.Model, e) == null).ToList();
            elements = [.. entities.Select(e => e.Id)];
            if (entities.Count == 0) throw new CommandException(unit ? "Select the apartment's walls, rooms and furniture to make an apartment type." : "Select walls, floors, rooms or Studio solids to make a component.");
            if (entities.FirstOrDefault(e => !Takes(ctx.Model, e)) is { } no)
                throw new CommandException(unit ? $"„{no.Name}” cannot be part of an apartment type: references from a file cannot." : $"„{no.Name}” cannot be part of a component: references from a file cannot.");
            if (groups.Select(ctx.Model.Get).OfType<Entity>().Concat(entities.Select(e => Groups.Of(ctx.Model, e.Id)).OfType<Entity>()).FirstOrDefault(g => Of(g) != null) is { } taken)
                throw new CommandException($"„{taken.Name}” is already an instance of a component.");
            // A group given a class made a component: the component takes its class, so every instance has it, and its type's name (decision 1203).
            var classed = groups.Concat(entities.Select(e => Groups.Of(ctx.Model, e.Id)?.Id).OfType<string>()).Select(ctx.Model.Get).OfType<Entity>().FirstOrDefault(g => ClassedGroups.Is(ctx.Model, g));
            var name = (string?)a["name"] is { Length: > 0 } n ? n
                : classed?.Str(ClassedGroups.TypeKey) is { Length: > 0 } typeName && !ctx.Model.OfClass(Class).Any(c => c.Name == typeName) ? typeName : NextName(ctx.Model, unit);
            var componentAttrs = unit ? new JsonObject { [KindKey] = UnitKind } : [];
            if (classed?.Str(ClassedGroups.ClassKey) is { Length: > 0 } classedAs) componentAttrs[ClassedGroups.ClassKey] = classedAs;
            var component = new Entity(ctx.NewId(), Class, name, componentAttrs, classed?.PredefinedType);
            ctx.Add(component);
            var group = Groups.Make(ctx, name, elements) ?? throw new CommandException("Select elements placed on a storey to make a component.");
            Groups.DropEmpty(ctx, groups);
            foreach (var e in entities)
            {
                var attrs = e.CloneAttrs();
                attrs[MemberKey] = ctx.NewId();
                ctx.Replace(e.With(attrs: attrs));
                foreach (var hosted in HostedBy(ctx.Model, e.Id).ToList()) GiveKey(ctx, hosted);
            }
            // 2D drafting selected with the elements: a detail set of the component (forum #224), "Details" unless named.
            var detailSet = ((string?)a["detailSet"])?.Trim() is { Length: > 0 } ds ? ds : "Details";
            foreach (var e in entities.Where(e => e.Class == IfcClass.Annotation && DetailKinds.Contains(e.PredefinedType) && e.Str("viewId") is { } v && v != DetailView && (Views.Find(ctx.Model, v)?.Str("kind") ?? "") == "plan"))
                if (ctx.Model.Get(e.Id) is { } now)
                {
                    var attrs = now.CloneAttrs();
                    attrs[DetailSetKey] = detailSet;
                    attrs[DetailFromKey] = now.Str("viewId");
                    attrs["viewId"] = DetailView;
                    ctx.Replace(now.With(attrs: attrs));
                }
            var at = Middle(ctx, entities.Where(e => e.Class != IfcClass.Annotation).DefaultIfEmpty().OfType<Entity>().ToList() is { Count: > 0 } placed ? placed : entities);
            var g = group.CloneAttrs();
            g[Key] = component.Id;
            g[XfKey] = Write([at.X, at.Y, 0, 0, 0]);
            ctx.Replace(group.With(attrs: g));
            return new JsonObject { ["id"] = group.Id, ["component"] = component.Id };
        });

        // An instance on its own: a component of its own, the others left as they are.
        r.Command("component.makeUnique", "Make unique", (ctx, a) =>
        {
            if (Driven.Before(ctx, new DrivenEdit("component.makeUnique", Args.Ids(a), a)).Handled.Count > 0) return null;
            var group = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Groups.Class } x && Of(x) != null ? x : throw new CommandException("Select an instance of a component.");
            var from = ctx.Model.Get(Of(group)!);
            var name = $"{from?.Name ?? group.Name} (unique)";
            var kept = new JsonObject();
            if (from?.Str(KindKey) is { } keptKind) kept[KindKey] = keptKind;
            // Its IFC class with it (decision 1203).
            if (from?.Str(ClassedGroups.ClassKey) is { Length: > 0 } keptClass) kept[ClassedGroups.ClassKey] = keptClass;
            var component = new Entity(ctx.NewId(), Class, name, kept, from?.PredefinedType);
            ctx.Add(component);
            var attrs = group.CloneAttrs();
            attrs[Key] = component.Id;
            ctx.Replace(new Entity(group.Id, group.Class, name, attrs, group.PredefinedType));
            return new JsonObject { ["component"] = component.Id };
        });

        // 2D drafting put in a detail set of an instance's component (forum #224): {id: the instance, ids, set}. It becomes the
        // component's: every instance has it, in its own place, and every plan of its storey that shows the set draws it.
        r.Command("component.addDetail", "Add to detail set", (ctx, a) =>
        {
            var m = ctx.Model;
            var group = m.Get((string?)a["id"] ?? "") is { Class: Groups.Class } x && Of(x) != null ? x : throw new CommandException("Open or select an instance of a component to add details to it.");
            var set = ((string?)a["set"])?.Trim() is { Length: > 0 and <= 80 } n ? n : throw new CommandException("A detail set needs a name.");
            var ids = Args.Ids(a).Where(x => x != group.Id).ToList();
            if (ids.Count == 0) throw new CommandException("Select the 2D drafting to add to the detail set.");
            var adding = new List<string>();
            var frames = new Dictionary<string, (string Side, double X0, double Y0, double S)>();
            foreach (var id in ids)
            {
                if (m.Get(id) is not { } e) continue;
                var view = e.Str("viewId") is { } vid && vid != DetailView ? Views.Find(m, vid) : null;
                var kind = view?.Str("kind") ?? "plan";
                if (e.Class != IfcClass.Annotation || !DetailKinds.Contains(e.PredefinedType) || (e.Str("viewId") != DetailView && (view == null || kind is not ("plan" or "section" or "elevation"))))
                    throw new CommandException($"„{e.Name}” cannot be in a detail set: only 2D drafting drawn on a plan, a section or an elevation can (lines, hatches, texts, symbols, tags, dimensions).");
                if (Groups.Of(m, id) is { } was && was.Id != group.Id && Of(was) != null) throw new CommandException($"„{e.Name}” is in another instance.");
                var attrs = e.CloneAttrs();
                attrs[DetailSetKey] = set;
                // Drawn in a section or an elevation: kept on the side of the component the view looks at, as drawn (DetailFrameKey).
                if (view != null && kind != "plan")
                {
                    if (!frames.TryGetValue(view.Id, out var side))
                        frames[view.Id] = side = (Views.SpecOf(ctx.Query, view) is { } spec ? SideMap(m, group, spec.Frame) : null)
                            ?? throw new CommandException($"„{view.Name}” does not look square at a side of the instance (its front, back, left or right): a detail in a section or an elevation is drawn on one of them.");
                    attrs[DetailSideKey] = side.Side;
                    attrs[DetailFrameKey] = new JsonArray(Math.Round(side.X0, 9), Math.Round(side.Y0, 9), side.S);
                }
                if (view != null) { attrs[DetailFromKey] = view.Id; attrs["viewId"] = DetailView; }
                ctx.Replace(e.With(attrs: attrs));
                adding.Add(id);
            }
            var left = adding.Select(id => Groups.Of(m, id)?.Id).OfType<string>().Where(g => g != group.Id).Distinct().ToList();
            var fresh = adding.Where(id => Groups.Of(m, id)?.Id != group.Id).ToList();
            if (fresh.Count > 0) ctx.RelateAll(Groups.Rel, group.Id, fresh);
            Groups.DropEmpty(ctx, left);
            return new JsonObject { ["set"] = set };
        });

        r.Command("component.rename", "Rename component", (ctx, a) =>
        {
            var c = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such component.");
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A component needs a name.");
            ctx.Replace(new Entity(c.Id, c.Class, name, c.CloneAttrs(), c.PredefinedType));
            foreach (var g in Instances(ctx.Model, c.Id).ToList()) ctx.Replace(new Entity(g.Id, g.Class, name, g.CloneAttrs(), g.PredefinedType));
            return null;
        });

        r.Query("component.list", (q, _) => new JsonArray([.. q.Model.OfClass(Class).OrderBy(c => c.Name).Select(c =>
        {
            var instances = Instances(q.Model, c.Id).ToList();
            return (JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["name"] = c.Name, ["kind"] = c.Str(KindKey),
                ["instances"] = new JsonArray([.. instances.Select(g => (JsonNode)g.Id)]),
                ["members"] = instances.Select(g => Groups.MembersOf(q.Model, g.Id).Count()).FirstOrDefault(),
                ["detailSets"] = new JsonArray([.. DetailSets(q.Model, c.Id).Select(x => (JsonNode)x)]),
            };
        })]));
    }

    static Vec2 Middle(ICommandContext ctx, List<Entity> entities)
    {
        var points = entities.SelectMany(PointsOf).ToList();
        return points.Count == 0 ? new Vec2(0, 0) : new Vec2(points.Average(p => p.X), points.Average(p => p.Y));
    }

    /// <summary>The plan points an element's attributes place it by.</summary>
    static IEnumerable<Vec2> PointsOf(Entity e)
    {
        if (Args.TryPoint(e.Attrs["start"]) is { } s0) yield return s0;
        if (Args.TryPoint(e.Attrs["end"]) is { } e0) yield return e0;
        foreach (var key in new[] { "contour", "outline" })
            foreach (var p in Args.StoredPoints(e.Attrs[key])) yield return p;
        if (Args.TryPoint(e.Attrs["at"]) is { } at) yield return at;
    }

    static string NextName(IModelView m, bool unit)
    {
        var taken = m.OfClass(Class).Select(c => c.Name).ToHashSet();
        var word = unit ? "Apartment type" : "Component";
        for (var i = 1; ; i++) if (!taken.Contains($"{word} {i}")) return $"{word} {i}";
    }
}
