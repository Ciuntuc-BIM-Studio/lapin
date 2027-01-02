using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Openings in walls, and the doors and windows that fill them, as IFC has
/// them: an IfcOpeningElement voids its wall (IfcRelVoidsElement), an IfcDoor
/// or IfcWindow fills the opening (IfcRelFillsElement) and is of a door or
/// window type that carries the configurator's spec.
/// <para>
/// An opening keeps its place on its wall: <c>along</c>, its centre's
/// distance from the wall's start along the axis, and <c>sill</c>, its bottom
/// above the wall's base, or above the finished floor when it is measured from it (<see cref="OpeningSills"/>). Its width and height are its fill's: the element's
/// own size where it has one (forum topic 140), else its type's (a changed type
/// refits every opening it fills); an opening with no fill keeps its own. So an
/// opening follows its wall through any edit.
/// </para>
/// </summary>
public static class Openings
{
    /// <summary>
    /// The height above the storey a door's or window's geometry draws its plan symbols at (a plan's default cut); a plan cut
    /// elsewhere asks for them at its own height (<see cref="FillPlanAt"/>, <see cref="IPlanAtCut"/>).
    /// </summary>
    public const double PlanCut = Views.DefaultCut;

    /// <summary>An opening's place and size on its wall; <paramref name="Shape"/>: its outline, the fill's type's or a bare opening's own (null: a rectangle).</summary>
    /// <remarks>
    /// Along, Sill, Width and Height are the hole's. A door's or window's is its size (its own, else its type's) unless its opening is the file's own
    /// (<see cref="HoleWidthKey"/>, <see cref="HoleHeightKey"/>); the fill stands centred on it, <see cref="FillOffset"/> over its
    /// bottom (<see cref="FillOffsetKey"/>: a door on the finished floor in a hole the file cuts down to the slab), at <see cref="FillSill"/>.
    /// </remarks>
    /// <remarks>
    /// Sill is over the wall's base whatever the opening's sill is measured from (forum topic 192, <see cref="OpeningSills"/>):
    /// <see cref="SillBase"/> is the finished floor's height over the base for one measured from it, else 0.
    /// </remarks>
    /// <remarks>
    /// <see cref="Drop"/> (GitHub #149, <see cref="OpeningSills.ReachKey"/>): how far a door's or window's hole was taken down below
    /// its sill to the structure, the finished floor's height; it is in Sill, Height and FillOffset already, so the fill stands where it did.
    /// </remarks>
    public readonly record struct Placed(Entity Opening, Entity? Fill, JoinerySpec? Spec, double Along, double Sill, double Width, double Height, JoineryShape? Shape = null, double FillOffset = 0, double SillBase = 0, double Drop = 0,
        MonoblockCover? Cover = null)
    {
        /// <summary>The top of what goes right through the wall: under a monoblock box the wall covers in front, the box's bottom.</summary>
        public double ThroughTop => Sill + Height - (Cover?.BoxHeight ?? 0);

        /// <summary>Where the door or window stands, over the wall's base: the hole's sill, raised by its offset.</summary>
        public double FillSill => Sill + FillOffset;

        /// <summary>The door's or window's sill (a bare opening's) over what it is measured from: what architecture.moveOpening's sill is.</summary>
        public double OwnSill => (Fill != null ? FillSill : Sill) - SillBase;
    }

    /// <summary>
    /// The wall running on in front of a monoblock roller shutter's box (forum topic 388, decision 1624): over the opening's top
    /// <see cref="BoxHeight"/> high, the hole stops <see cref="Depth"/> short of the outer face (the box's „Set into the reveal”),
    /// so the outer layers (the finish, then the brick when the box sits deeper) close the recess; <see cref="OnMax"/>: that face is
    /// the wall's left one (YMax), else its right one (YMin).
    /// </summary>
    public readonly record struct MonoblockCover(double BoxHeight, double Depth, bool OnMax);

    /// <summary>
    /// A monoblock roller shutter box in a door's or window's wall (<see cref="Sunshades.MonoblockOf"/>): its height, its set-back from
    /// the face it is on (<see cref="OnMax"/>: the wall's left one), whether its type has the wall run on in front of it
    /// (<see cref="WallInFront"/>) and the finish returned under that covering to the box's front (<see cref="Return"/>, decision 1832).
    /// </summary>
    public readonly record struct Monoblock(double BoxHeight, double Inset, bool OnMax, bool WallInFront, bool Return);

    public static IEnumerable<Entity> Of(IModelView m, string wallId) => m.RelatedOf(wallId, IfcClass.RelVoidsElement).Where(o => o.Class == IfcClass.OpeningElement);

    public static Entity? WallOf(IModelView m, string openingId) => m.RelatingOf(openingId, IfcClass.RelVoidsElement);

    public static Entity? FillOf(IModelView m, string openingId) => m.RelatedOf(openingId, IfcClass.RelFillsElement).FirstOrDefault();

    public static Entity? OpeningOf(IModelView m, string fillId) => m.RelatingOf(fillId, IfcClass.RelFillsElement);

    public static JoinerySpec? SpecOf(IModelView m, string fillId)
    {
        if (m.RelatingOf(fillId, IfcClass.RelDefinesByType) is not { } type || JoinerySpec.From(type.Attrs["spec"]) is not { } spec) return null;
        // The frame's place in the wall (report #76): the element's own value over the type's, worked out from the wall's build-up.
        var fill = m.Get(fillId);
        // A curtain wall's door (report #133): its type at the size it stands in its cell.
        if (fill != null && CurtainCells.SeatOf(m, fill) is { } seat) return seat.Spec ?? spec;
        // Its own size (forum topic 140): the type's construction at the element's width and height.
        if (fill != null) spec = Sized(spec, fill);
        var own = JoineryPosition.From_(fill?.Attrs["position"]);
        if (own == null && spec.Position == null) return spec;
        return OpeningOf(m, fillId) is { } opening && WallOf(m, opening.Id) is { } wall ? spec.Positioned(m, wall, own, fill?.Bool("flipSide") == true) : spec;
    }

    /// <summary>
    /// A door's or window's own size (forum topic 140, decision 664): <c>width</c> and <c>height</c> on the element, metres, each
    /// over its type's. The type is the construction (frame, sashes, profiles, materials, data) and the default size of new ones;
    /// an element without them is its type's size, as every element was before. Kept through a change of type until reset.
    /// </summary>
    public const string OwnWidthKey = "width", OwnHeightKey = "height";

    /// <summary>The type's spec at the element's own size, where it has one.</summary>
    public static JoinerySpec Sized(JoinerySpec typeSpec, Entity fill) =>
        fill.NumOrNull(OwnWidthKey) is null && fill.NumOrNull(OwnHeightKey) is null ? typeSpec
            : typeSpec with { Width = fill.NumOrNull(OwnWidthKey) ?? typeSpec.Width, Height = fill.NumOrNull(OwnHeightKey) ?? typeSpec.Height };

    /// <summary>Whether a door or window has a size of its own (either dimension).</summary>
    public static bool HasOwnSize(Entity fill) => fill.NumOrNull(OwnWidthKey) is not null || fill.NumOrNull(OwnHeightKey) is not null;

    /// <summary>
    /// A door's or window's own size set (forum topic 140): <paramref name="width"/>, <paramref name="height"/> (null: kept), or
    /// back to its type's (<paramref name="reset"/>). A value equal to the type's is not kept, so the element follows the type
    /// there. The type's construction is checked at the new size and the opening against its wall, as a resized opening is. Its
    /// opening becomes the door's or window's size: an imported file's own hole round it goes (as with another type).
    /// </summary>
    public static void SetSize(IEdit edit, Entity fill, double? width, double? height, bool reset = false)
    {
        if (fill.Class is not (IfcClass.Door or IfcClass.Window)) throw new CommandException("Select doors or windows.");
        // A corner window's leg (forum topic 677): its width is that leg's, its height both legs'.
        if (CornerWindows.IsLeg(fill) && !reset)
        {
            if (height is { } ch) CornerWindows.Update(edit, fill, null, null, null, null, ch);
            if (width is { } cw) CornerWindows.SetLegWidth(edit, edit.Model.Get(fill.Id)!, cw);
            return;
        }
        if (CornerWindows.IsLeg(fill)) throw new CommandException($"„{fill.Name}” is a corner window: its legs set its size.");
        if (CurtainCells.SeatOf(edit.Model, fill) is not null) throw new CommandException($"„{fill.Name}” is the size of its curtain wall cell: change the cell.");
        if (edit.Model.RelatingOf(fill.Id, IfcClass.RelDefinesByType) is not { } type || JoinerySpec.From(type.Attrs["spec"]) is not { } typeSpec)
            throw new CommandException($"„{fill.Name}” has no type with a configuration.");
        var current = Sized(typeSpec, fill);
        var (w, h) = reset ? (width ?? typeSpec.Width, height ?? typeSpec.Height) : (width ?? current.Width, height ?? current.Height);
        if (!(w > 0 && h > 0) || !double.IsFinite(w) || !double.IsFinite(h)) throw new CommandException("A door or window needs a width and a height.");
        if (Joinery.Problem(typeSpec with { Width = w, Height = h }) is { } problem) throw new CommandException($"At {w * 1000:0} × {h * 1000:0}: {problem}");
        var attrs = fill.CloneAttrs();
        if (Math.Abs(w - typeSpec.Width) < 1e-9) attrs.Remove(OwnWidthKey); else attrs[OwnWidthKey] = w;
        if (Math.Abs(h - typeSpec.Height) < 1e-9) attrs.Remove(OwnHeightKey); else attrs[OwnHeightKey] = h;
        if (OpeningOf(edit.Model, fill.Id) is { } opening)
        {
            var wall = WallOf(edit.Model, opening.Id) ?? throw new CommandException("The opening is in no wall.");
            var placed = Place(edit.Model, opening);
            // The door or window stays standing where it stood: its sill becomes the opening's.
            var sill = placed.FillSill;
            if (HoleKept(opening)) CheckInHole(edit.Model, opening, typeSpec with { Width = w, Height = h });
            else CheckFits(edit.Model, wall, placed.Along, sill, w, h, opening.Id);
            ClearOwnHole(edit, opening);
        }
        edit.Replace(fill.With(attrs: attrs));
    }

    /// <summary>An opening's own hole (an imported file's, <see cref="HoleWidthKey"/>) dropped: the door or window filling it sets its size again, standing where it stood.</summary>
    static void ClearOwnHole(IEdit edit, Entity opening)
    {
        if (opening.Attrs[HoleWidthKey] == null && opening.Attrs[HoleHeightKey] == null && opening.Attrs[FillOffsetKey] == null) return;
        // A hole kept as it is (decision 4460) stays: the door or window stands inside it.
        if (HoleKept(opening)) return;
        var attrs = opening.CloneAttrs();
        attrs["sill"] = opening.Num("sill") + opening.Num(FillOffsetKey);
        attrs.Remove(HoleWidthKey);
        attrs.Remove(HoleHeightKey);
        attrs.Remove(FillOffsetKey);
        edit.Replace(opening.With(attrs: attrs));
    }

    /// <summary>
    /// A door's or window's opening of its own size (<c>holeWidth</c>, <c>holeHeight</c> on the opening, metres): the hole
    /// an imported file cuts round its fill, kept as the file has it where it differs from the fill's size (docs/spec-ifc.md,
    /// Recunoașterea). The fill stays its type's size, centred on the opening at its sill. An opening drawn in Lapin has
    /// neither and is its type's size; choosing another type clears them.
    /// </summary>
    public const string HoleWidthKey = "holeWidth", HoleHeightKey = "holeHeight", FillOffsetKey = "fillOffset";

    /// <summary>
    /// An opening whose own hole a door or window fills without reshaping it (decision 4460, <c>openingToFill {keepHole: true}</c>):
    /// its size (<see cref="HoleWidthKey"/>, <see cref="HoleHeightKey"/>), its head or outline (<c>shape</c>, <c>rise</c>, <c>profile</c>)
    /// and its finish and lintel stay its own; the fill stands at its type's size centred on it, at its sill, inside it.
    /// </summary>
    public const string HoleKeptKey = "holeKept";

    /// <summary>Whether a door or window fills this opening's own hole, kept as it is (<see cref="HoleKeptKey"/>).</summary>
    public static bool HoleKept(Entity opening) => opening.Bool(HoleKeptKey);

    /// <summary>
    /// What the hole is cut by when it is not a rectangle: a kept hole's own head or outline (decision 4460), else the door's or window's
    /// type's, else a bare opening's head; null for a rectangle (or a kept rectangular hole round a shaped door).
    /// </summary>
    public static JoinerySpec? HoleSpec(Placed p) =>
        p.Fill != null && HoleKept(p.Opening) ? (p.Shape is { } kept ? BareSpec with { Shape = kept } : null)
        : p.Spec ?? (p.Shape is { } bare ? BareSpec with { Shape = bare } : null);

    /// <summary>The door's or window's type's own lintel over its opening: none of its own in a hole it keeps (the hole's is the opening's, decision 4460).</summary>
    public static LintelRule? TypeLintel(Placed p) => p.Fill != null && HoleKept(p.Opening) ? null : p.Spec?.Lintel;

    /// <summary>
    /// A door or window of <paramref name="spec"/> standing in the kept hole of <paramref name="opening"/> (decision 4460): centred on it, at
    /// its sill, it must lie inside the hole's outline (its head or own outline; taken in by the hole's reveal finish where it has one), to
    /// 1 mm. Refused otherwise, saying both sizes.
    /// </summary>
    public static void CheckInHole(IModelView m, Entity opening, JoinerySpec spec)
    {
        var p = Place(m, opening);
        var hole = BareSpec with { Width = p.Width, Height = p.Height, Shape = p.Shape };
        var t = BareOpenings.RevealOf(opening)?.Thickness ?? 0;
        const double tol = 0.001;
        var room = JoineryShapes.Outline(hole, t - tol, (p.Sill > 1e-6 ? t : 0) - tol).ToArray();
        var fill = JoineryShapes.Outline(spec, 0, 0);
        var inner = JoineryShapes.Outline(spec, tol, tol).ToArray();
        var clear = JoineryShapes.Outline(hole, t, p.Sill > 1e-6 ? t : 0);
        if (fill.All(q => Polygon2.Inside([room], q)) && !clear.Any(q => Polygon2.Inside([inner], q))) return;
        throw new CommandException($"A {(spec.IsDoor ? "door" : "window")} {spec.Width * 1000:0} × {spec.Height * 1000:0} does not fit inside the opening's hole ({p.Width * 1000:0} × {p.Height * 1000:0}, its head kept): choose a smaller type.");
    }

    /// <summary>
    /// A bare opening's own outline in plan (decision 1103: a recess, a beam pocket), [[u, n], …]: along the wall from the opening's
    /// centre, across it from the wall's line (left positive); taken out from its sill to its head instead of the box through the
    /// wall. It may run to the wall's end and stop short of a face. Without it, the box through the whole thickness, as before.
    /// </summary>
    public const string OutlineKey = "outline";

    /// <summary>A bare opening's size when none is said (a door's: 900 × 2100).</summary>
    public const double BareWidth = 0.9, BareHeight = 2.1;

    public static Placed Place(IModelView m, Entity opening)
    {
        var fill = FillOf(m, opening.Id);
        var spec = fill == null ? null : SpecOf(m, fill.Id);
        var (width, height) = spec == null ? (opening.Num("width", BareWidth), opening.Num("height", BareHeight))
            : (opening.NumOrNull(HoleHeightKey) is { } own ? (opening.NumOrNull(HoleWidthKey) ?? spec.Width, own)
                // A monoblock roller shutter's box over a rectangular door or window (forum topic 388, decision 1199): its opening that much higher, the fill at its bottom.
                : (opening.NumOrNull(HoleWidthKey) ?? spec.Width, spec.Height + (JoineryShapes.Shaped(spec) ? 0 : Sunshades.BoxInWall(m, fill!))));
        // Over the finished floor (forum topic 192): raised by the floor's height over the wall's base, worked out now.
        var sillBase = OpeningSills.BaseOf(m, opening);
        var sill = OpeningSills.FromFinished(opening) ? opening.Num("sill") + sillBase : opening.Num("sill");
        var offset = spec == null ? 0 : opening.Num(FillOffsetKey);
        // Its hole down to the structure (GitHub #149): the finished floor's height below the door, which stays on the floor.
        var drop = spec != null && OpeningSills.ReachesStructure(opening) ? Math.Clamp(sillBase, 0, Math.Max(0, sill)) : 0;
        // The wall in front of a monoblock box set into the reveal (decision 1624): only where the opening grew by it.
        var cover = spec != null && opening.NumOrNull(HoleHeightKey) == null && !JoineryShapes.Shaped(spec) && Sunshades.CoverOf(m, fill!) is { } c
            && c.BoxHeight < height - 1e-6 ? c : (MonoblockCover?)null;
        return new Placed(opening, fill, spec, opening.Num("along"), sill - drop, width, height + drop, fill == null || HoleKept(opening) ? BareShape(opening) : spec?.Shape,
            offset + drop, sillBase, drop, cover);
    }

    /// <summary>
    /// The head kinds a bare opening takes (decision 253): "round" is the semicircle; "pointed" (the Sagrada Família's finding 14,
    /// decision 4369) two arcs meeting at the apex, equilateral unless its rise is given, as a pointed window's head.
    /// </summary>
    public static readonly string[] BareKinds = ["rect", "segmental", "elliptical", "pointed", "round", "radiused", "circle"];

    /// <summary>A bare opening's own outline (its <c>shape</c> and <c>rise</c>); null for a rectangle.</summary>
    public static JoineryShape? BareShape(Entity opening) =>
        opening.Str("shape") == OutlineKind ? ProfileShape(opening)
        : opening.Str("shape") is { } k && k != "rect" && BareKinds.Contains(k) ? new JoineryShape(k, opening.NumOrNull("rise")) : null;

    /// <summary>A bare opening of its own outline (audit S4): <c>shape</c> "outline", its loop in <c>profile</c> and <c>profileArcs</c>.</summary>
    public const string OutlineKind = "outline";

    /// <summary>
    /// A bare opening's own outline: its <c>profile</c> (corners in metres, x across from its middle, y up from its sill) and its
    /// edges' rises (<c>profileArcs</c>), laid by the one rule and taken to the unit box its width and height stretch.
    /// </summary>
    static JoineryShape? ProfileShape(Entity opening)
    {
        var corners = Args.StoredPoints(opening.Attrs["profile"]);
        if (corners.Count < 3) return null;
        var laid = ArcOutline.Points(corners, ArcOutline.Rises(opening.Attrs["profileArcs"], corners.Count));
        var (x0, x1, y0, y1) = (laid.Min(p => p.X), laid.Max(p => p.X), laid.Min(p => p.Y), laid.Max(p => p.Y));
        if (x1 - x0 < 1e-6 || y1 - y0 < 1e-6) return null;
        var mid = (x0 + x1) / 2;
        return new JoineryShape(OutlineKind, Profile: [.. laid.Select(p => new Vec2((p.X - mid) / (x1 - x0), (p.Y - y0) / (y1 - y0)))]);
    }

    /// <summary>
    /// A bare opening of its own outline in a wall (audit S4): <paramref name="pts"/> its corners on the wall's face (x along the wall
    /// from its start, y up from its base, as an elevation reads it), <paramref name="rises"/> its edges' arcs. Its place, sill, width
    /// and height are the outline's bounds; the outline kept relative to them.
    /// </summary>
    public static Entity AddOutlined(IEdit edit, Entity wall, IReadOnlyList<Vec2> pts, IReadOnlyList<double>? rises)
    {
        var (c, r) = ArcOutline.Check(pts, rises, "An opening");
        var laid = ArcOutline.Points(c, r);
        var (x0, x1, y0, y1) = (laid.Min(p => p.X), laid.Max(p => p.X), laid.Min(p => p.Y), laid.Max(p => p.Y));
        var (along, sill) = ((x0 + x1) / 2, y0);
        var opening = AddBare(edit, wall, along, sill, x1 - x0, y1 - y0);
        var attrs = opening.CloneAttrs();
        attrs["shape"] = OutlineKind;
        attrs["profile"] = new JsonArray([.. c.Select(p => (JsonNode)new JsonArray(Math.Round(p.X - along, 9), Math.Round(p.Y - sill, 9)))]);
        if (ArcOutline.ToJson(r) is { } arcs) attrs["profileArcs"] = arcs;
        var o = opening.With(attrs: attrs);
        edit.Replace(o);
        return o;
    }

    /// <summary>A bare opening's outline as the joinery's outline code takes it.</summary>
    static readonly JoinerySpec BareSpec = JoinerySpec.DefaultWindow("Opening");

    public static IReadOnlyList<Placed> PlacedOn(IModelView m, string wallId) => Of(m, wallId).Select(o => Place(m, o)).ToList();

    /// <summary>
    /// Refused unless the opening lies within its wall, along it and up its
    /// height, and clear of the wall's other openings (<paramref name="except"/>:
    /// the opening itself, when it is already there). An opening that cuts the
    /// walls it passes through (<see cref="ThroughOpenings"/>, forum topic 64)
    /// may run out of its wall into those: a door from a concrete wall up into
    /// the masonry on it. <paramref name="alone"/>: within its wall only (an opening read from a file).
    /// </summary>
    public static void CheckFits(IModelView m, Entity wall, double along, double sill, double width, double height, string? except = null, bool alone = false)
    {
        var length = PathCurve.Of(wall).Length;
        var wallHeight = Walls.HeightOf(m, wall);
        if (!(width > 0 && height > 0)) throw new CommandException("An opening needs a width and a height.");
        var through = !alone && (except == null || m.Get(except) is not { } self || ThroughOpenings.On(self));
        var (x0, x1, z0, z1) = ThroughOpenings.Reach(m, wall, along, sill, width, height, through);
        // A corner window's leg (forum topic 677) runs on to the outer corner past its wall's axis end: its corner settles where it goes (CornerWindows.Settle).
        var leg = except != null && m.Get(except) is { } own && own.NumOrNull(CornerWindows.CornerAtKey) != null;
        if (!leg && (along - width / 2 < x0 - 1e-9 || along + width / 2 > x1 + 1e-9)) throw new CommandException($"The opening, {width * 1000:0} mm wide, does not fit along the wall ({length * 1000:0} mm) there.");
        if (sill < z0 - 1e-9 || sill + height > z1 + 1e-9) throw new CommandException($"The opening, {height * 1000:0} mm high from {sill * 1000:0} mm, does not fit in the wall's height ({wallHeight * 1000:0} mm).");
        foreach (var o in PlacedOn(m, wall.Id))
        {
            if (o.Opening.Id == except) continue;
            var acrossEachOther = Math.Abs(o.Along - along) < (o.Width + width) / 2 - 1e-9;
            var overEachOther = sill < o.Sill + o.Height - 1e-9 && o.Sill < sill + height - 1e-9;
            if (acrossEachOther && overEachOther) throw new CommandException($"The opening would overlap „{o.Fill?.Name ?? o.Opening.Name}” on this wall.");
        }
        // A corner window's hole running on to its corner (forum topic 677) is the window's too.
        foreach (var (o, _) in CornerWindows.Reaches(m, wall))
        {
            if (o.Opening.Id == except) continue;
            if (Math.Abs(o.Along - along) < (o.Width + width) / 2 - 1e-9 && sill < o.Sill + o.Height - 1e-9 && o.Sill < sill + height - 1e-9)
                throw new CommandException($"The opening would overlap the corner window „{o.Fill?.Name}” on this wall.");
        }
    }

    /// <summary>
    /// Where the openings of straight walls recognised from a file (their <c>imported</c> record) stand in plan, to keep across an
    /// edit that moves a wall's start (decision 546). An opening is placed by its distance from its wall's start (<c>along</c>),
    /// so a start that moves (a length typed, a joined neighbour's end dragged) would carry the openings with it; the file put
    /// them where they are, and they stay there (<see cref="KeepPlaces"/>). Openings in walls drawn in Lapin go with the start.
    /// </summary>
    public static List<(string Opening, string Wall, Vec2 At)> PlacesOnRecognised(IModelView m, IEnumerable<string> wallIds)
    {
        var o = new List<(string, string, Vec2)>();
        foreach (var id in wallIds.Distinct())
        {
            if (m.Get(id) is not { Class: IfcClass.Wall } w || w.Attrs["imported"] == null || PathCurve.Of(w).IsArc) continue;
            var a = Walls.Start(w);
            var d = Walls.End(w) - a;
            if (d.Length < 1e-9) continue;
            d = d * (1 / d.Length);
            foreach (var p in PlacedOn(m, id)) o.Add((p.Opening.Id, id, a + d * p.Along));
        }
        return o;
    }

    /// <summary>
    /// Where an opening of <paramref name="places"/> falls along its wall as it is now: the same point in plan when the wall is
    /// still straight and still runs through it (only its ends moved along it), else null (turned, bent: it goes with the start).
    /// </summary>
    public static double? AlongKept(Entity wall, Vec2 at)
    {
        if (PathCurve.Of(wall).IsArc) return null;
        var a = Walls.Start(wall);
        var d = Walls.End(wall) - a;
        if (d.Length < 1e-9 || Math.Abs(Vec2.Cross(d, at - a)) / d.Length > 1e-6) return null;
        return AlongOf(wall, at);
    }

    /// <summary>The openings of <see cref="PlacesOnRecognised"/> brought back to where they stood in plan; refused where one would no longer fit its wall.</summary>
    public static void KeepPlaces(IEdit edit, IEnumerable<(string Opening, string Wall, Vec2 At)> places)
    {
        foreach (var (openingId, wallId, at) in places)
        {
            if (edit.Model.Get(wallId) is not { } w || edit.Model.Get(openingId) is not { } opening) continue;
            if (AlongKept(w, at) is not { } along || Math.Abs(along - opening.Num("along")) < 1e-9) continue;
            var placed = Place(edit.Model, opening);
            CheckFits(edit.Model, w, along, placed.Sill, placed.Width, placed.Height, openingId);
            var attrs = opening.CloneAttrs();
            attrs["along"] = along;
            edit.Replace(opening.With(attrs: attrs));
        }
    }

    /// <summary>
    /// The ends and length of walls drawn in Lapin (not recognised from a file: <see cref="PlacesOnRecognised"/> keeps those), taken
    /// before an edit that may move their ends, for <see cref="KeepFromEnds"/> (GitHub #256).
    /// </summary>
    public static List<(string Wall, Vec2 Start, Vec2 End, double Length)> DrawnEnds(IModelView m, IEnumerable<string> wallIds)
    {
        var o = new List<(string, Vec2, Vec2, double)>();
        foreach (var id in wallIds.Distinct())
            if (m.Get(id) is { Class: IfcClass.Wall } w && w.Attrs["imported"] == null && Of(m, id).Any())
                o.Add((id, Walls.Start(w), Walls.End(w), PathCurve.Of(w).Length));
        return o;
    }

    /// <summary>Whether a wall of <see cref="DrawnEnds"/> moved its start alone (the end where it was), as it is in <paramref name="m"/> now.</summary>
    public static bool StartAloneMoved(Entity wall, Vec2 start, Vec2 end) =>
        (Walls.End(wall) - end).Length <= 1e-9 && (Walls.Start(wall) - start).Length > 1e-9;

    /// <summary>
    /// GitHub #256: an opening is stored by its distance from its wall's start, so a wall whose start alone moved (its start grip
    /// dragged, or a joined neighbour's end that drags it) carried its openings with the start, while its end dragged left them
    /// where they stood: the same wall behaving by the way it was drawn. A wall whose start moved and whose end stayed now keeps its
    /// openings as far from that end as they were (for a wall stretched along itself, where they stand in plan), as dragging the
    /// end keeps them as far from the start. A wall moved by both ends takes its openings with it. Refused where one would no longer fit.
    /// </summary>
    public static void KeepFromEnds(IEdit edit, IEnumerable<(string Wall, Vec2 Start, Vec2 End, double Length)> before)
    {
        foreach (var (wallId, start, end, length) in before)
        {
            if (edit.Model.Get(wallId) is not { } w || !StartAloneMoved(w, start, end)) continue;
            var delta = PathCurve.Of(w).Length - length;
            if (Math.Abs(delta) < 1e-12) continue;
            // All moved first, then each checked against the others where they now are (moved one by one, two close
            // openings would seem to run into each other on the way).
            foreach (var opening in Of(edit.Model, wallId).ToList())
            {
                var attrs = opening.CloneAttrs();
                attrs["along"] = Math.Round(opening.Num("along") + delta, 9);
                edit.Replace(opening.With(attrs: attrs));
            }
            foreach (var p in PlacedOn(edit.Model, wallId)) CheckFits(edit.Model, w, p.Along, p.Sill, p.Width, p.Height, p.Opening.Id);
        }
    }

    /// <summary>Where a point falls along the wall's axis, metres from its start.</summary>
    public static double AlongOf(Entity wall, Vec2 p)
    {
        if (PathCurve.Of(wall) is { IsArc: true } c) return c.Project(p);
        var a = Walls.Start(wall);
        var d = Walls.End(wall) - a;
        return Vec2.Dot(p - a, d) / Math.Max(d.Length, 1e-12);
    }

    // ------------------------------------------------------------ types

    /// <summary>The project's first door or window type, or a default one made on first use.</summary>
    public static Entity EnsureType(IEdit edit, string kind)
    {
        var cls = kind == "door" ? IfcClass.DoorType : IfcClass.WindowType;
        return edit.Model.OfClass(cls).FirstOrDefault() ?? CreateType(edit, kind == "door" ? JoinerySpecs.Door : JoinerySpecs.Window);
    }

    public static Entity CreateType(IEdit edit, JoinerySpec spec)
    {
        if (Joinery.Problem(spec) is { } problem) throw new CommandException(problem);
        spec = WithDefaultMaterials(edit, spec);
        BayWindows.EnsureMaterials(edit, spec);
        var (cls, predefined) = spec.IsDoor ? (IfcClass.DoorType, "DOOR") : (IfcClass.WindowType, "WINDOW");
        var type = new Entity(edit.NewId(), cls, spec.Name, TypeAttrs(spec), predefined);
        edit.Add(type);
        return type;
    }

    /// <summary>The type's spec and what IFC calls its arrangement (partitioning, operation), kept with it.</summary>
    static JsonObject TypeAttrs(JoinerySpec spec)
    {
        var o = new JsonObject { ["spec"] = spec.ToJson(), ["mark"] = spec.Mark };
        if (spec.IsDoor) o["operationType"] = Joinery.DoorOperation(spec).Type;
        else o["partitioningType"] = Joinery.WindowPartitioning(spec).Type;
        return o;
    }

    /// <summary>A changed type: every opening it fills is refitted (refused when one no longer fits its wall).</summary>
    public static void UpdateType(IEdit edit, Entity type, JoinerySpec spec)
    {
        if (Joinery.Problem(spec) is { } problem) throw new CommandException(problem);
        if ((type.Class == IfcClass.DoorType) != spec.IsDoor) throw new CommandException("A door type stays a door type, a window type a window type.");
        BayWindows.EnsureMaterials(edit, spec);
        // What the configurator does not set stays (issue #141): the type's parameters, classification and the rest of its attributes.
        var attrs = type.CloneAttrs();
        foreach (var (k, v) in TypeAttrs(spec).ToList()) attrs[k] = v?.DeepClone();
        edit.Replace(type.With(name: spec.Name, attrs: attrs));
        foreach (var fill in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).ToList())
            if (OpeningOf(edit.Model, fill.Id) is { } opening && WallOf(edit.Model, opening.Id) is { } wall)
            {
                // One of its own size keeps it (forum topic 140), checked with the type's construction at that size.
                var sized = Sized(spec, fill);
                if (!ReferenceEquals(sized, spec) && Joinery.Problem(sized) is { } atSize) throw new CommandException($"„{fill.Name}”, {sized.Width * 1000:0} × {sized.Height * 1000:0}: {atSize}");
                CheckFits(edit.Model, wall, opening.Num("along"), OpeningSills.StructuralSill(edit.Model, opening, wall), sized.Width, sized.Height, opening.Id);
            }
            // A curtain wall's door: still in its cell (report #133).
            else CurtainCells.CheckDoor(edit.Model, fill);
    }

    // ------------------------------------------------------------ placing

    /// <summary>
    /// A door or window in the wall: its opening (voiding the wall), the fill
    /// itself (filling it) of the type, on the wall's storey. Refused when it
    /// does not fit.
    /// </summary>
    /// <remarks><paramref name="sillFrom"/> (forum topic 192): what <paramref name="sill"/> (else the type's) is measured from; null: the wall's base.</remarks>
    public static Entity AddFill(IEdit edit, Entity wall, Entity type, double along, double? sill, double? width = null, double? height = null, string? sillFrom = null, string? id = null)
    {
        var spec = JoinerySpec.From(type.Attrs["spec"]) ?? throw new CommandException($"„{type.Name}” has no configuration.");
        var s = sill ?? spec.SillHeight;
        // Its own size (forum topic 140): kept on the element where it differs from the type's.
        var own = new JsonObject { ["flipHand"] = false, ["flipSide"] = false };
        if (width is { } w && Math.Abs(w - spec.Width) >= 1e-9) own[OwnWidthKey] = w;
        if (height is { } h && Math.Abs(h - spec.Height) >= 1e-9) own[OwnHeightKey] = h;
        var sized = spec with { Width = width ?? spec.Width, Height = height ?? spec.Height };
        if (!(sized.Width > 0 && sized.Height > 0) || !double.IsFinite(sized.Width) || !double.IsFinite(sized.Height)) throw new CommandException("A door or window needs a width and a height.");
        if ((width != null || height != null) && Joinery.Problem(sized) is { } problem) throw new CommandException($"At {sized.Width * 1000:0} × {sized.Height * 1000:0}: {problem}");
        CheckFits(edit.Model, wall, along, sillFrom == OpeningSills.Finished ? s + OpeningSills.FinishedFloor(edit.Model, wall) : s, sized.Width, sized.Height);
        var openingAttrs = new JsonObject { ["along"] = along, ["sill"] = s };
        OpeningSills.Write(openingAttrs, sillFrom);
        var opening = new Entity(edit.NewId(), IfcClass.OpeningElement, "Opening", openingAttrs, "OPENING");
        edit.Add(opening);
        edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelVoidsElement, wall.Id, [opening.Id]));
        var cls = spec.IsDoor ? IfcClass.Door : IfcClass.Window;
        var marks = Numbering.Next(edit.Model.OfClass(cls));
        // Its id given (a free solid made a door, decision 1401: its GlobalId kept), else a new one.
        var fill = new Entity(id is { Length: > 0 } && edit.Model.Get(id) == null ? id : edit.NewId(), cls, $"{spec.Mark}{marks}", own, spec.IsDoor ? "DOOR" : "WINDOW");
        edit.Add(fill);
        edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelFillsElement, opening.Id, [fill.Id]));
        edit.Relate(IfcClass.RelDefinesByType, type.Id, fill.Id);
        if (Spatial.StoreyOf(edit.Model, wall.Id) is { } storey) Spatial.Contain(edit, storey.Id, fill.Id);
        return fill;
    }

    /// <summary>
    /// An opening alone (a tester's report, decision 247): a hole of its own width and height through the wall, at a
    /// sill, with nothing filling it (a passage, a hatch, a niche's place); an IfcOpeningElement voiding the wall, as a
    /// door's is. Refused when it does not fit.
    /// </summary>
    public static Entity AddBare(IEdit edit, Entity wall, double along, double sill, double width, double height, string? shape = null, double? rise = null, string? sillFrom = null)
    {
        CheckFits(edit.Model, wall, along, sillFrom == OpeningSills.Finished ? sill + OpeningSills.FinishedFloor(edit.Model, wall) : sill, width, height);
        var attrs = new JsonObject { ["along"] = along, ["sill"] = sill, ["width"] = width, ["height"] = height };
        OpeningSills.Write(attrs, sillFrom);
        SetShape(attrs, shape ?? "rect", rise);
        var opening = new Entity(edit.NewId(), IfcClass.OpeningElement, "Opening", attrs, "OPENING");
        edit.Add(opening);
        edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelVoidsElement, wall.Id, [opening.Id]));
        return opening;
    }

    /// <summary>
    /// An opening resized, checked as it is placed: an opening alone keeps its width and height by itself; one a door or window
    /// fills is that element's size, which takes the size as its own (forum topic 140, <see cref="SetSize"/>).
    /// </summary>
    public static void Resize(IEdit edit, Entity opening, double? width, double? height)
    {
        var kept = HoleKept(opening);
        if (FillOf(edit.Model, opening.Id) is { } fill && !kept) { SetSize(edit, fill, width, height); return; }
        var wall = WallOf(edit.Model, opening.Id) ?? throw new CommandException("The opening is in no wall.");
        var p = Place(edit.Model, opening);
        var (w, h) = (width ?? p.Width, height ?? p.Height);
        CheckFits(edit.Model, wall, p.Along, p.Sill, w, h, opening.Id);
        var attrs = opening.CloneAttrs();
        // A hole kept round its door or window (decision 4460) is resized itself, the door or window still inside it.
        attrs[kept ? HoleWidthKey : "width"] = w;
        attrs[kept ? HoleHeightKey : "height"] = h;
        edit.Replace(opening.With(attrs: attrs));
        if (kept && FillOf(edit.Model, opening.Id) is { } inside && SpecOf(edit.Model, inside.Id) is { } spec) CheckInHole(edit.Model, edit.Model.Get(opening.Id)!, spec);
    }

    /// <summary>
    /// A bare opening's head (decision 253): <paramref name="kind"/> one of <see cref="BareKinds"/> (null: kept),
    /// <paramref name="rise"/> the head's rise or a radiused head's corner radius (null with <paramref name="clearRise"/>: the kind's own).
    /// </summary>
    public static void Reshape(IEdit edit, Entity opening, string? kind, double? rise, bool clearRise)
    {
        var kept = HoleKept(opening);
        if (FillOf(edit.Model, opening.Id) is { } fill && !kept) throw new CommandException($"„{fill.Name}” sets its opening's shape: change its type.");
        var attrs = opening.CloneAttrs();
        SetShape(attrs, kind ?? opening.Str("shape") ?? "rect", rise ?? (clearRise || kind != null && kind != opening.Str("shape") ? null : opening.NumOrNull("rise")));
        edit.Replace(opening.With(attrs: attrs));
        // A kept hole's head (decision 4460) is its own: reshaped, the door or window must still lie inside it.
        if (kept && FillOf(edit.Model, opening.Id) is { } inside && SpecOf(edit.Model, inside.Id) is { } spec) CheckInHole(edit.Model, edit.Model.Get(opening.Id)!, spec);
    }

    /// <summary>The head's kind and rise into a bare opening's attributes, checked; a rectangle keeps neither.</summary>
    static void SetShape(JsonObject attrs, string kind, double? rise)
    {
        if (!BareKinds.Contains(kind)) throw new CommandException($"An opening's head is one of: {string.Join(", ", BareKinds)} (not „{kind}”).");
        if (rise is { } r && !(r > 0)) throw new CommandException("The head's rise must be more than zero.");
        attrs.Remove("shape");
        attrs.Remove("rise");
        // Another head given: its own outline goes (audit S4).
        attrs.Remove("profile");
        attrs.Remove("profileArcs");
        if (kind == "rect") return;
        attrs["shape"] = kind;
        if (rise is { } v && kind != "round") attrs["rise"] = v;
    }

    /// <summary>
    /// Moves a door's, a window's (or a bare opening's) opening along its wall or up it. <paramref name="sill"/> is over what the
    /// sill is measured from, <paramref name="sillFrom"/> (forum topic 192; null: as it is). Another reference with no sill given
    /// leaves the element standing where it stands, its sill read from the other one; the same one keeps its sill over it.
    /// </summary>
    public static void Move(IEdit edit, Entity fillOrOpening, double? along, double? sill, string? sillFrom = null)
    {
        var opening = fillOrOpening.Class == IfcClass.OpeningElement ? fillOrOpening : OpeningOf(edit.Model, fillOrOpening.Id) ?? throw new CommandException("It fills no opening.");
        var wall = WallOf(edit.Model, opening.Id) ?? throw new CommandException("The opening is in no wall.");
        // A corner window (forum topic 677) stays at its corner; its sill is both legs'.
        if (FillOf(edit.Model, opening.Id) is { } cornerLeg && CornerWindows.IsLeg(cornerLeg))
        {
            if (along is { } al && Math.Abs(al - opening.Num("along")) > 1e-6) throw new CommandException($"„{cornerLeg.Name}” is a corner window: it stays at its corner (change its legs' widths).");
            if (sill is { } cs) CornerWindows.Update(edit, cornerLeg, null, null, null, cs + (OpeningSills.FromFinished(opening) && sillFrom != OpeningSills.Structural ? OpeningSills.BaseOf(edit.Model, opening) : 0), null);
            return;
        }
        var placed = Place(edit.Model, opening);
        var a = along ?? placed.Along;
        var wasFinished = OpeningSills.FromFinished(opening);
        var finished = sillFrom == null ? wasFinished : sillFrom == OpeningSills.Finished;
        // The wall's finished floor (its own, else its type's).
        var floor = finished && wall.Class == IfcClass.Wall ? OpeningSills.FinishedFloor(edit.Model, wall) : 0;
        // A door's or window's sill is its own: its opening's lies its offset under it (Openings.FillOffsetKey).
        // Its hole taken down to the structure (GitHub #149) is not in the stored sill: the offset and the sill without it.
        var s = sill is { } given ? given - (fillOrOpening.Class == IfcClass.OpeningElement ? 0 : placed.FillOffset - placed.Drop) + (finished ? floor : 0)
            : finished && wasFinished ? opening.Num("sill") + floor : placed.Sill + placed.Drop;
        CheckFits(edit.Model, wall, a, s, placed.Width, placed.Height - placed.Drop, opening.Id);
        var attrs = opening.CloneAttrs();
        attrs["along"] = a;
        attrs["sill"] = finished ? s - floor : s;
        if (finished != wasFinished) OpeningSills.Write(attrs, finished ? OpeningSills.Finished : null);
        edit.Replace(opening.With(attrs: attrs));
    }

    public static void Flip(IEdit edit, Entity fill, string axis)
    {
        if (CornerWindows.IsLeg(fill)) throw new CommandException($"„{fill.Name}” is a corner window: its exterior is the corner's outside.");
        var key = axis == "x" ? "flipHand" : "flipSide";
        var attrs = fill.CloneAttrs();
        attrs[key] = !fill.Bool(key);
        edit.Replace(fill.With(attrs: attrs));
    }

    public static void SetType(IEdit edit, Entity fill, Entity type)
    {
        var spec = JoinerySpec.From(type.Attrs["spec"]) ?? throw new CommandException($"„{type.Name}” has no configuration.");
        if ((fill.Class == IfcClass.Door) != spec.IsDoor) throw new CommandException("A door takes a door type, a window a window type.");
        // A corner window (forum topic 677): both legs take the type, the corner places them again (or refuses it).
        if (CornerWindows.IsLeg(fill))
        {
            CornerWindows.TypeSpec(type);
            foreach (var leg in new[] { fill, CornerWindows.OtherOf(edit.Model, fill) }.OfType<Entity>()) edit.Relate(IfcClass.RelDefinesByType, type.Id, leg.Id);
            if (CornerWindows.PrimaryOf(edit.Model, edit.Model.Get(fill.Id)!) is { } primary) CornerWindows.Settle(edit, primary, true);
            return;
        }
        // An element of its own size keeps it in the new type (forum topic 140), until reset.
        var sized = Sized(spec, fill);
        if (!ReferenceEquals(sized, spec) && Joinery.Problem(sized) is { } problem) throw new CommandException($"„{fill.Name}”, {sized.Width * 1000:0} × {sized.Height * 1000:0}: {problem}");
        // Where it will stand: its hole's sill raised by the offset the hole's clearing below folds into it (as SetSize checks).
        if (OpeningOf(edit.Model, fill.Id) is { } kept && HoleKept(kept)) CheckInHole(edit.Model, kept, sized);
        else if (OpeningOf(edit.Model, fill.Id) is { } opening && WallOf(edit.Model, opening.Id) is { } wall && Place(edit.Model, opening) is var placed)
            CheckFits(edit.Model, wall, placed.Along, placed.FillSill, sized.Width, sized.Height, opening.Id);
        // Another type: its opening is the door's or window's size again, the file's own hole (an imported one's) left behind.
        if (OpeningOf(edit.Model, fill.Id) is { } own) ClearOwnHole(edit, own);
        edit.Relate(IfcClass.RelDefinesByType, type.Id, fill.Id);
        // A curtain wall's door takes its new type in its cell (report #133).
        CurtainCells.CheckDoor(edit.Model, edit.Model.Get(fill.Id)!);
    }

    // ------------------------------------------------------------ geometry

    /// <summary>The wall's frame for what it hosts: its start, direction, left normal, base height, body across it.</summary>
    /// <remarks>In a wall whose thickness varies along its length (decision 1480): its faces where the opening is, and how far each moves across per metre along (<see cref="KMin"/>, <see cref="KMax"/>).</remarks>
    public readonly record struct WallFrame(Vec2 Start, Vec2 Dir, Vec2 Left, double Base, double YMin, double YMax, double KMin = 0, double KMax = 0)
    {
        public Vec3 At(double x, double y, double z) => (Start + Dir * x + Left * y).At(Base + z);
        public double Centre => (YMin + YMax) / 2;
    }

    /// <summary>The wall's frame; a curved wall's is its tangent at <paramref name="along"/> (where what it hosts sits), set back so that <c>along</c> still lands there.</summary>
    public static WallFrame FrameOf(IModelView m, Entity wall, double along = 0)
    {
        var start = Walls.Start(wall);
        var dir = (Walls.End(wall) - start).Normalized();
        if (PathCurve.Of(wall) is { IsArc: true } c)
        {
            dir = c.TangentAt(along);
            start = c.PointAt(along) - dir * along;
        }
        var bands = Walls.Section(m, wall);
        var z = Spatial.Base(m, wall);
        // A tapered wall's (plan-wall-lean-taper, L2): its faces over its whole height, so its openings go right through it.
        if (WallTaper.Of(m, wall) is { } taper && taper.Envelope is var (lo, hi)) return new WallFrame(start, dir, dir.Perp, z, lo, hi);
        // One whose thickness varies along its length (forum topic 336, decision 1480): its faces at along.
        if (bands.Any(b => b.Sloped) && bands.MinBy(b => b.From) is var lo0 && bands.MaxBy(b => b.To) is var hi0)
            return new WallFrame(start, dir, dir.Perp, z, lo0.FromAt(along), hi0.ToAt(along), lo0.KFrom, hi0.KTo);
        return new WallFrame(start, dir, dir.Perp, z, bands.Min(b => b.From), bands.Max(b => b.To));
    }

    /// <summary>What an opening takes out of a curved wall: the wall's band between its sides, cut radially, a little past both faces.</summary>
    public static Solid? ArcCutter(PathCurve c, double baseZ, double yMin, double yMax, Placed p) =>
        ShapedArcCutter(c, baseZ, yMin - 0.05, yMax + 0.05, p)
        ?? Prism.ExtrudeFootprint(c.Band(_ => p.Along - p.Width / 2, _ => p.Along + p.Width / 2, yMin - 0.05, yMax + 0.05), baseZ + p.Sill, p.Height, "opening");

    /// <summary>
    /// A shaped opening's hole in a curved wall (forum topic 528): its outline (an arched or round head, a circle, its own outline)
    /// drawn on the wall's developed face and carried across the wall on the lines across it (radial), as its band is: at each
    /// station along the arc (the chord rule, and each corner of the outline) the outline's height there, from <paramref name="y0"/>
    /// to <paramref name="y1"/>. Null for a rectangle, or an outline a line up the face crosses more than once (its band is cut then).
    /// </summary>
    static Solid? ShapedArcCutter(PathCurve c, double baseZ, double y0, double y1, Placed p)
    {
        var shaped = HoleSpec(p);
        if (shaped is not { } spec || !JoineryShapes.Shaped(spec)) return null;
        var outline = JoineryShapes.Outline(spec with { Width = p.Width, Height = p.Height }, 0, 0);
        if (outline.Count < 3) return null;
        var edges = outline.Select((a, i) => (A: a, B: outline[(i + 1) % outline.Count])).Where(e => (e.B - e.A).Length > 1e-9).ToList();
        var (xMin, xMax) = (outline.Min(q => q.X), outline.Max(q => q.X));
        if (!(xMax - xMin > 1e-6)) return null;
        // Where it is laid across: every corner's X and the arc's stations, so no step is longer than the chord rule allows.
        var xs = outline.Select(q => q.X).Concat(c.Stations(p.Along + xMin, p.Along + xMax).Select(s => s - p.Along))
            .Where(x => x >= xMin - 1e-12 && x <= xMax + 1e-12).Order().ToList();
        var steps = new List<double> { xs[0] };
        foreach (var x in xs.Skip(1)) if (x - steps[^1] > 1e-7) steps.Add(x);
        if (Math.Abs(steps[^1] - xMax) > 1e-12) steps[^1] = xMax;
        // The outline's span up the face at x: one interval, or null when a line up it crosses the outline more than once.
        (double Lo, double Hi)? Span(double x, bool strict)
        {
            var zs = new List<double>();
            foreach (var (a, b) in edges)
            {
                var (lo, hi) = a.X <= b.X ? (a, b) : (b, a);
                if (x < lo.X - 1e-9 || x > hi.X + 1e-9) continue;
                if (hi.X - lo.X < 1e-9) { zs.Add(a.Y); zs.Add(b.Y); continue; }
                zs.Add(lo.Y + (hi.Y - lo.Y) * Math.Clamp((x - lo.X) / (hi.X - lo.X), 0, 1));
            }
            if (zs.Count == 0) return null;
            if (strict)
            {
                // Between two corners a line up the face crosses an x-monotone outline exactly twice.
                var crossings = edges.Count(e => (e.A.X < x) != (e.B.X < x));
                if (crossings != 2) return null;
            }
            return (zs.Min(), zs.Max());
        }
        for (var i = 0; i + 1 < steps.Count; i++)
            if (Span((steps[i] + steps[i + 1]) / 2, true) == null) return null;

        var vertices = new List<Vec3>();
        var index = new Dictionary<(long, long, long), int>();
        int V(double x, double y, double z)
        {
            var q = c.At(p.Along + x, y).At(baseZ + p.Sill + z);
            var key = ((long)Math.Round(q.X * 1e7), (long)Math.Round(q.Y * 1e7), (long)Math.Round(q.Z * 1e7));
            if (index.TryGetValue(key, out var k)) return k;
            vertices.Add(q);
            return index[key] = vertices.Count - 1;
        }
        // Each station's section across the wall: inner foot, inner head, outer head, outer foot.
        var sections = steps.Select(x => Span(x, false) is var (lo, hi) ? new[] { V(x, y0, lo), V(x, y0, hi), V(x, y1, hi), V(x, y1, lo) } : null).ToList();
        if (sections.Any(s => s == null)) return null;
        var tris = new List<(int A, int B, int C)>();
        void Quad(int a, int b, int cc, int d)
        {
            foreach (var t in new[] { (a, b, cc), (a, cc, d) })
                if (t.Item1 != t.Item2 && t.Item2 != t.Item3 && t.Item1 != t.Item3) tris.Add(t);
        }
        for (var i = 0; i + 1 < sections.Count; i++)
        {
            var (s, n) = (sections[i]!, sections[i + 1]!);
            for (var k = 0; k < 4; k++) Quad(s[k], n[k], n[(k + 1) % 4], s[(k + 1) % 4]);
        }
        var (first, last) = (sections[0]!, sections[^1]!);
        Quad(first[0], first[1], first[2], first[3]);
        Quad(last[3], last[2], last[1], last[0]);
        // Faces outwards: flipped when the mesh's volume comes out negative (the arc's sense and the side it is cut from vary).
        var signed = tris.Sum(t => Vec3.Dot(vertices[t.A], Vec3.Cross(vertices[t.B], vertices[t.C]))) / 6;
        if (signed < 0) tris = tris.Select(t => (t.A, t.C, t.B)).ToList();
        return SolidFromMesh.Build(vertices, tris, "opening");
    }

    /// <summary>
    /// What an opening takes out of a curved wall (forum topic 288): its band (<see cref="ArcCutter"/>) and, for a door or window, the
    /// room its details need, as <see cref="Cutters"/> gives a straight wall's: the reveal's finish beside the jambs and over the head,
    /// the sills let into the wall, each with the opening's reach in height.
    /// </summary>
    public static IEnumerable<(Placed Reach, Solid Box)> ArcCutters(IModelView m, Entity wall, PathCurve c, double baseZ, double yMin, double yMax, Placed p)
    {
        if (ArcCutter(c, baseZ, yMin, yMax, p) is { } box) yield return (p, box);
        if (p.Spec == null || p.Fill == null) yield break;
        var d = new Dressing(m, wall, FrameOf(m, wall, p.Along), p, p.Spec, p.Fill.Bool("flipHand") ? -1 : 1, p.Fill.Bool("flipSide") ? -1 : 1, BayWindows.Projecting(p.Spec)).WithPlaced(p);
        foreach (var x in d.Cutters()) yield return x;
    }

    /// <summary>The body an opening takes out of its wall, straight or curved.</summary>
    public static Solid? CutterIn(IModelView m, Entity wall, Placed p)
    {
        var f = FrameOf(m, wall, p.Along);
        if (PathCurve.Of(wall) is { IsArc: true } c) return ArcCutter(c, f.Base, f.YMin, f.YMax, p);
        // Through the layers past the faces too (decision 3868), so IFC's void cuts them as the body is cut.
        if (WallFaceExtents.Reach(wall, m) is var (lo, hi) && lo + hi > 1e-9) f = f with { YMin = f.YMin - lo, YMax = f.YMax + hi };
        // A leaning wall's hole leans with it (plan-wall-lean-taper, L1), as its body is cut.
        return WallLean.Leaned(m, wall, Cutter(f, p));
    }

    /// <summary>
    /// Everything an opening cuts its wall with, as the wall's body is cut (forum topic 612): its box through the wall
    /// (<see cref="CutterIn"/>, past the layers beyond the faces too) and the room its door's or window's details need (the
    /// reveals, the sills let in, the rebates; <see cref="Cutters"/> or <see cref="ArcCutters"/>), leaned with a leaning wall.
    /// What IFC's void for the opening is made from (<c>VoidShapes.ExportShape</c>), less what the wall keeps.
    /// </summary>
    public static List<Solid> AllCutters(IModelView m, Entity wall, Placed p)
    {
        var o = new List<Solid>();
        if (CutterIn(m, wall, p) is { } box) o.Add(box);
        if (p.Spec == null || p.Fill == null) return o;
        if (PathCurve.Of(wall) is { IsArc: true } c)
        {
            var f = FrameOf(m, wall, p.Along);
            o.AddRange(ArcCutters(m, wall, c, f.Base, f.YMin, f.YMax, p).Select(x => x.Box));
            return o;
        }
        // A leaning wall's are the plumb wall's leaned with it (WallsLean), a straight one's in its frame where the opening is.
        var lean = WallLean.Of(m, wall) != null;
        foreach (var (_, b) in Cutters(m, wall, FrameOf(m, wall, lean ? 0 : p.Along), p))
            if ((lean ? WallLean.Leaned(m, wall, b) : b) is { } x) o.Add(x);
        return o;
    }

    /// <summary>
    /// What an opening takes out of a straight wall: its box through the whole
    /// thickness, and the room its details need (the reveal's finish on each
    /// side, widening the opening by the skin; the sills let into the wall),
    /// each with the opening's reach in height so every part it crosses is cut.
    /// </summary>
    public static List<(Placed Reach, Solid Box)> Cutters(IModelView m, Entity wall, WallFrame f, Placed p)
    {
        var o = new List<(Placed, Solid)>();
        if (Cutter(f, p) is { } box) o.Add((p, box));
        if (p.Spec == null || p.Fill == null) return o;
        if (PathCurve.Of(wall) is { IsArc: true }) return o;
        var d = new Dressing(m, wall, f, p, p.Spec, p.Fill.Bool("flipHand") ? -1 : 1, p.Fill.Bool("flipSide") ? -1 : 1, BayWindows.Projecting(p.Spec)).WithPlaced(p);
        o.AddRange(d.Cutters());
        return o;
    }

    /// <summary>How deep the wall stays in front of a monoblock box: its set-back, never the whole wall.</summary>
    public static double CoverDepth(WallFrame f, MonoblockCover c) => Math.Clamp(c.Depth, 0, Math.Max(0, f.YMax - f.YMin - 0.01));

    /// <summary>
    /// What a plan cut through a monoblock box the wall covers in front finds of the hole (decision 1624): its footprint behind the
    /// covering, across the box's width, its face side run on a little past the inner face; null when the cut is not in the box.
    /// </summary>
    public static List<Vec2>? CoverOutline(WallFrame f, Placed p, double cut)
    {
        if (p.Cover is not { } c || !(cut > p.ThroughTop && cut < p.Sill + p.Height) || CoverDepth(f, c) is not (> 1e-4 and var d)) return null;
        var (x0, x1) = (p.Along - p.Width / 2, p.Along + p.Width / 2);
        var (a, b) = c.OnMax ? (f.YMin - 0.05, f.YMax - d) : (f.YMin + d, f.YMax + 0.05);
        var ring = new List<Vec2> { f.Start + f.Dir * x0 + f.Left * a, f.Start + f.Dir * x1 + f.Left * a, f.Start + f.Dir * x1 + f.Left * b, f.Start + f.Dir * x0 + f.Left * b };
        if (Polygon2.SignedArea(ring) < 0) ring.Reverse();
        return ring;
    }

    /// <summary>The box an opening takes out of its wall, through the whole thickness and a little past it.</summary>
    /// <summary>A recess's outline in plan (decision 1103), anticlockwise, its corners on a face run on past it along their edge; null without one.</summary>
    public static List<Vec2>? RecessOutline(WallFrame f, Placed p)
    {
        if (p.Fill != null || p.Opening.Attrs[OutlineKey] is not System.Text.Json.Nodes.JsonArray { Count: >= 3 } given) return null;
        var pts = given.OfType<System.Text.Json.Nodes.JsonArray>().Select(q => new Vec2(Json.Number(q[0]) ?? 0, Json.Number(q[1]) ?? 0)).ToList();
        int Face(Vec2 q) => q.Y <= f.YMin + 1e-4 ? -1 : q.Y >= f.YMax - 1e-4 ? 1 : 0;
        // A corner on a face runs on past it along its edges that leave that face (into the wall, a chamfered pocket keeping its slope,
        // or across it to the other face, decision 1181: a recess right through the wall whose side runs askew keeps its skew), one
        // point for each such edge; straight out when neither leaves it.
        var moved = new List<Vec2>();
        for (var i = 0; i < pts.Count; i++)
        {
            var q = pts[i];
            if (Face(q) == 0) { moved.Add(q); continue; }
            var outY = Face(q) < 0 ? f.YMin - 0.05 : f.YMax + 0.05;
            Vec2? Along(Vec2 r) => Face(r) == Face(q) || Math.Abs(q.Y - r.Y) < 1e-9 ? null : new Vec2(q.X + (q.X - r.X) * (outY - q.Y) / (q.Y - r.Y), outY);
            var (a, b) = (Along(pts[(i + pts.Count - 1) % pts.Count]), Along(pts[(i + 1) % pts.Count]));
            if (a == null && b == null) moved.Add(new Vec2(q.X, outY));
            if (a is { } pa) moved.Add(pa);
            if (b is { } pb && (a is not { } pa2 || (pb - pa2).Length > 1e-9)) moved.Add(pb);
        }
        var ring = moved.Select(q => f.Start + f.Dir * (p.Along + q.X) + f.Left * q.Y).ToList();
        if (ring.Count < 3) return null;
        if (Polygon2.SignedArea(ring) < 0) ring.Reverse();
        return ring;
    }

    public static Solid? Cutter(WallFrame f, Placed p)
    {
        // An arched or round door or window, or a bare opening with a shaped head (decision 253), takes its own outline out of the wall.
        var shaped = HoleSpec(p);
        if (shaped is { } spec && JoineryShapes.Shaped(spec))
        {
            var sized = spec with { Width = p.Width, Height = p.Height };
            var near = f.YMin - 0.05 - Math.Abs(f.KMin) * p.Width / 2;
            var outline = JoineryShapes.Outline(sized, 0, 0).Select(q => f.At(p.Along + q.X, near, p.Sill + q.Y)).ToList();
            return Prism.Extrude(outline, null, f.At(0, f.YMax + 0.05 + Math.Abs(f.KMax) * p.Width / 2, 0) - f.At(0, near, 0), "opening");
        }
        // A recess of its own outline (decision 1103): what reaches a face runs on a little past it, so the face is cut clean.
        if (RecessOutline(f, p) is { } recessRing) return Prism.ExtrudeFootprint(recessRing, f.Base + p.Sill, p.Height, "opening");
        // A face that is not parallel to the axis (decision 1480) moves across over the opening's width: the box goes past it all along.
        double x0 = p.Along - p.Width / 2, x1 = p.Along + p.Width / 2, y0 = f.YMin - 0.05 - Math.Abs(f.KMin) * p.Width / 2, y1 = f.YMax + 0.05 + Math.Abs(f.KMax) * p.Width / 2;
        // Over a monoblock box set into the reveal (decision 1624): through the wall up to the box, then short of the outer face by
        // its set-back, so the outer layers run on in front of the box; one stepped body, so the opening is one solid in IFC too.
        if (p.Cover is { } cover && CoverDepth(f, cover) is var d && d > 1e-4)
        {
            var (zLow, zTop) = (p.ThroughTop, p.Sill + p.Height);
            var stopY = cover.OnMax ? f.YMax - d : f.YMin + d;
            var (backY, frontY) = cover.OnMax ? (y0, y1) : (y1, y0);
            (double Y, double Z)[] section = [(backY, p.Sill), (frontY, p.Sill), (frontY, zLow), (stopY, zLow), (stopY, zTop), (backY, zTop)];
            var profile = section.Select(q => f.At(x0, q.Y, q.Z)).ToList();
            return Prism.Extrude(profile, null, f.At(x1, 0, 0) - f.At(x0, 0, 0), "opening");
        }
        Vec2[] footprint = [(f.Start + f.Dir * x0 + f.Left * y0), (f.Start + f.Dir * x1 + f.Left * y0), (f.Start + f.Dir * x1 + f.Left * y1), (f.Start + f.Dir * x0 + f.Left * y1)];
        return Prism.ExtrudeFootprint(footprint, f.Base + p.Sill, p.Height, "opening");
    }

    static readonly Dictionary<string, string> HandleColor = new() { ["handle"] = "#5a5a5a", ["board"] = "#dcdcdc" };

    /// <summary>The id of the project's material a part of the type is made of (its role's), or null.</summary>
    public static string? MaterialOfPart(IModelView m, JoinerySpec spec, string role) =>
        spec.Materials?.Of(role) is { Length: > 0 } name ? Materials.Find(m, name.Trim())?.Id
        // A louvre bank's blades without a material of their own (forum topic 408): the glass's for glass blades, else the frame's.
        : role == "blade" ? MaterialOfPart(m, spec, (spec.Louvre?.Blade ?? "glass") == "glass" ? "glass" : "frame") : null;

    /// <summary>A material by name, made in the colour and look given when the project has none; its name.</summary>
    public static string EnsureMaterial(IEdit edit, string name, string color, JsonObject? look = null)
    {
        if (Materials.Find(edit.Model, name) is { } found) return found.Name;
        var attrs = new JsonObject { ["color"] = color };
        foreach (var (k, v) in look ?? []) attrs[k] = v?.DeepClone();
        edit.Add(new Entity(edit.NewId(), IfcClass.Material, name, attrs));
        return name;
    }

    /// <summary>The look of the glass every new door, window and curtain wall shares.</summary>
    public static JsonObject GlassLook() => new() { ["roughness"] = 0.05, ["transparency"] = 0.6, ["transmission"] = 0.9, ["ior"] = 1.52 };

    /// <summary>
    /// The materials a new type is made with (report #76): one per part, shared by every type of its kind, so all window frames
    /// (or all glass) change at once in Manage → Materials and a renderer finds them by name. Made when the project has none,
    /// in the type's colours and with a look that suits them (glass clear, hardware metal).
    /// </summary>
    public static JoinerySpec WithDefaultMaterials(IEdit edit, JoinerySpec spec)
    {
        if (spec.Materials != null) return spec;
        string Make(string name, string color, JsonObject? look = null) => EnsureMaterial(edit, name, color, look);
        var door = spec.IsDoor;
        var frame = Make(door ? "Door frame" : "Window frame", spec.Colors.Frame, new JsonObject { ["roughness"] = 0.4 });
        var glass = Make("Glass", spec.Colors.Glass, GlassLook());
        var hardware = Make("Hardware", spec.Hardware?.Color ?? HandleColor["handle"], new JsonObject { ["roughness"] = 0.35, ["metalness"] = 1 });
        string? leaf = door ? Make("Door leaf", spec.Colors.Leaf, new JsonObject { ["roughness"] = 0.6, ["texture"] = "wood" }) : null;
        string? board = door ? null : Make("Window board", HandleColor["board"], new JsonObject { ["roughness"] = 0.5 });
        // A louvre bank's blades of aluminium or timber (forum topic 408): a material of their own; glass blades are the glass.
        string? blade = spec.Louvre is { Blade: "aluminium" } ? Make("Aluminium louvre blade", "#c9ccd0", new JsonObject { ["roughness"] = 0.35, ["metalness"] = 0.8 })
            : spec.Louvre is { Blade: "timber" } ? Make("Timber louvre blade", spec.Colors.Leaf, new JsonObject { ["roughness"] = 0.6, ["texture"] = "wood" }) : null;
        return spec with { Materials = new JoineryMaterials(frame, glass, leaf, hardware, board, Blade: blade) };
    }

    /// <summary>
    /// A door's or window's body in its wall: the configurator's boxes, from
    /// the type frame (X along the opening, Y to the exterior, Z up) into the
    /// wall's, the exterior on the wall's right face; mirrored for a flipped
    /// hand (X) or side (Y). One part per role.
    /// </summary>
    /// <summary>
    /// What a bare wall opening is in the views (a tester's report, decision 312): no body (its wall is cut by it), but
    /// a hit area over the gap in plan and its outline on the wall's middle plane in 3D (drawn when selected), so it is
    /// clicked and edited as a door or a window is; its jambs' middles snap. An opening a door or window fills has none (the
    /// fill is picked). An opening with an outline of its own (a floor's, a shaft's, in any host) or in a host that is no
    /// wall (forum topic 72) has a hit outline too: its outline in plan, closed on itself, so its edge picks it and what stands
    /// in it (a stair in its stairwell) keeps its own clicks; without an outline, the plan's footprint of its void's body.
    /// </summary>
    public static ElementGeometry? BareGeometry(Entity opening, IModelView m, IServices? services = null)
    {
        if (FillOf(m, opening.Id) != null || WallOf(m, opening.Id) is not { } host) return null;
        if (opening.Attrs["contour"] != null || host.Class != IfcClass.Wall) return OutlineGeometry(opening, host, m, services);
        var wall = host;
        var p = Place(m, opening);
        var f = FrameOf(m, wall, p.Along);
        var (lo, hi) = (p.Along - p.Width / 2, p.Along + p.Width / 2);
        var plan = new List<Vec2> { f.At(lo, f.YMin, 0).Xy, f.At(hi, f.YMin, 0).Xy, f.At(hi, f.YMax, 0).Xy, f.At(lo, f.YMax, 0).Xy };
        var c = f.Centre;
        var outline = new List<Vec3> { f.At(lo, c, p.Sill), f.At(hi, c, p.Sill), f.At(hi, c, p.Sill + p.Height), f.At(lo, c, p.Sill + p.Height), f.At(lo, c, p.Sill) };
        return new ElementGeometry([], [new PlanItem("hit", true, plan)], [f.At(lo, c, 0).Xy, f.At(hi, c, 0).Xy, f.At(p.Along, c, 0).Xy], Lines: [outline], LineColor: "#b5532d");
    }

    /// <summary>
    /// The hit outline of an opening that is not a wall's gap (<see cref="BareGeometry"/>): its own outline (a floor's at the
    /// floor's top, drawn in 3D when selected), else the footprint of its void's body as its host's module makes it; null when neither.
    /// </summary>
    static ElementGeometry? OutlineGeometry(Entity opening, Entity host, IModelView m, IServices? services)
    {
        var contour = Slabs.HoleContour(m, opening);
        if (contour.Count >= 3)
        {
            var z = host.Class == IfcClass.Slab ? Slabs.Top(m, host) : Spatial.Elevation(m, host);
            return new ElementGeometry([], [new PlanItem("hit", false, [.. contour, contour[0]])],
                Lines: [[.. contour.Select(q => new Vec3(q.X, q.Y, z)), new Vec3(contour[0].X, contour[0].Y, z)]], LineColor: "#b5532d");
        }
        var body = services?.All<IVoidShapes>().Select(v => v.Shape(opening, m)).FirstOrDefault(s => s is { Vertices.Length: > 0 });
        if (body == null) return null;
        var hull = Polygon2.ConvexHull(body.Vertices.Select(v => v.Xy));
        return hull.Length >= 3 ? new ElementGeometry([], [new PlanItem("hit", true, hull)]) : null;
    }

    /// <remarks>In a leaning wall (plan-wall-lean-taper, L1) it leans with it, or stands plumb where the wall's middle is (<see cref="WallLean.Follow"/>).</remarks>
    public static ElementGeometry? FillGeometry(Entity fill, IModelView m)
    {
        var plumb = PlumbFillGeometry(fill, m);
        var g = WallLean.Follow(m, fill, plumb);
        // Leaning or tapered (moved after it was built): drawn by its own parts, not as a copy of the body built upright.
        return ReferenceEquals(g, plumb) || g?.Instance == null ? g : g with { Instance = null };
    }

    static ElementGeometry? PlumbFillGeometry(Entity fill, IModelView m)
    {
        // A curtain wall's door (report #133): in its cell, drawn as any door is.
        if (CurtainCells.SeatOf(m, fill) is { } seat) return CurtainDoorGeometry(fill, m, seat);
        var spec = SpecOf(m, fill.Id);
        var opening = OpeningOf(m, fill.Id);
        var wall = opening == null ? null : WallOf(m, opening.Id);
        if (spec == null || opening == null || wall == null) return new ElementGeometry([], Diagnostics: ["A door or window needs its type and its opening in a wall."]);
        var p = Place(m, opening);
        var f = FrameOf(m, wall, p.Along);
        var sx = fill.Bool("flipHand") ? -1 : 1;
        var sy = fill.Bool("flipSide") ? -1 : 1;
        var bay = BayWindows.Projecting(spec);
        var openMode = fill.Str("openMode") ?? "auto";
        // A curved wall's too (forum topic 288): its reveal, sills, surround and threshold follow the arc.
        var dressing = new Dressing(m, wall, f, p, spec, sx, sy, bay);
        var parts = FillParts(m, spec, wall, f, p, sx, sy, bay, openMode, dressing);
        // The 3D view draws it as a copy of its body (decision 2431): the same build in the opening's own frame, placed by a turn and
        // a move. Every other reader (plans, sections, quantities, schedules, exports) keeps the parts built where it stands.
        var shared = dressing.Curved ? null : CopyOf(m, fill, f, p, parts, local => FillParts(m, spec, wall, local, p, sx, sy, bay, openMode, new Dressing(m, wall, local, p, spec, sx, sy, bay)));
        if (bay)
        {
            Vec2 P(double x, double y) => f.Start + f.Dir * (p.Along + sx * x) + f.Left * (f.Centre - sy * y);
            var line = BayWindows.Line(spec, (f.YMax - f.YMin) / 2);
            return new ElementGeometry(parts, BayPlan(spec, wall, f, p, sx, sy, CutOverSill(wall, p, PlanCut)), [f.At(p.Along, f.Centre, 0).Xy, .. line.Select(q => P(q.X, q.Y))], Instance: shared);
        }
        // A curved wall's door or window has no facade dressings (shutters, a grille, a box, a canopy: flat pieces), so none in plan either.
        return new ElementGeometry(parts, Symbol(m, spec, f, p, sx, sy, !dressing.Curved, Joinery.WindowSwing(m), openMode, CutOverSill(wall, p, PlanCut)), [f.At(p.Along, f.Centre, 0).Xy],
            dressing.Problems.Count > 0 ? dressing.Problems : null, shared);
    }

    /// <summary>A door's or window's parts in its wall's frame <paramref name="f"/>: the type's body (a bay's faces and pieces), then the details round it.</summary>
    static List<GeometryPart> FillParts(IModelView m, JoinerySpec spec, Entity wall, WallFrame f, Placed p, int sx, int sy, bool bay, string openMode, Dressing dressing)
    {
        if (bay) return BayParts(m, spec, wall, f, p, sx, sy, dressing);
        // Type Y (+ to the exterior) is the wall's right: −left.
        Vec3 Map(double x, double y, double z) => f.At(p.Along + sx * x, f.Centre - sy * y, p.FillSill + z);
        var parts = new List<GeometryPart>();
        // The plain boards cover the parapet under them in plan as the detailed sills do (decision 1640).
        parts.AddRange(BodyParts(m, spec, Joinery.Boxes(spec, open: openMode == "open").Where(b => !dressing.Replaces(b)), Map).Select(x => x.Key == "board" ? x with { CoversInPlan = true } : x));
        parts.AddRange(dressing.Parts());
        // A corner window's post (forum topic 677), with leg A.
        if (p.Fill != null && CornerWindows.PostPart(m, p.Fill, spec, f, p) is { } post) parts.Add(post);
        return parts;
    }

    // ---- Copies of a body (decision 2431, docs/plan-instancing.md "Doors and windows drawn as copies") ----

    /// <summary>The most bodies kept; past it the cache starts again (a project has a few dozen: a type, a size, a wall, a hand each).</summary>
    const int BodyCacheSize = 4096;
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<GeometryPart>> Bodies = new();

    /// <summary>
    /// A door's or window's body as a copy for the 3D view (decision 2431): <paramref name="build"/> run again in the opening's own
    /// frame (its middle on the wall's axis line at its bottom, x along the wall, y to the wall's left, z up), the same code as the
    /// parts built where it stands, so the body placed by a turn about z and a move is those parts. Two doors or windows share a body
    /// when their bodies are the same: the key is the body itself (every part's points to a micrometre, faces, name, colour, material
    /// and its version, key, and the layers modes that leave it out), so whatever the build reads (the type, its size, the wall's
    /// thickness and layers, the hand, the closure, the sills…) is in it without being named. Null when it cannot be a copy: a frame
    /// that is not a turn (never from <see cref="FrameOf"/>), a part made of a mesh or of copies, a grain laid in the world.
    /// </summary>
    static SharedInstance? CopyOf(IModelView m, Entity fill, WallFrame f, Placed p, IReadOnlyList<GeometryPart> placed, Func<WallFrame, List<GeometryPart>> build)
    {
        if (placed.Count == 0 || placed.Any(x => x.Mesh != null || x.Unit != null || x.Grain != null)) return null;
        if (Math.Abs(f.Left.X + f.Dir.Y) > 1e-12 || Math.Abs(f.Left.Y - f.Dir.X) > 1e-12 || Math.Abs(f.Dir.Length - 1) > 1e-12) return null;
        // f.At(p.Along + x, f.Centre + y, p.FillSill + z) = (x, y, z).
        var local = f with { Start = new Vec2(-p.Along, -f.Centre), Dir = new Vec2(1, 0), Left = new Vec2(0, 1), Base = -p.FillSill };
        var parts = build(local);
        if (parts.Count != placed.Count) return null;
        for (var i = 0; i < parts.Count; i++)
            if (parts[i].Key != placed[i].Key || parts[i].Name != placed[i].Name || parts[i].Mesh != null || parts[i].Grain != null) return null;
        var key = BodyKey(m, fill, parts);
        if (Bodies.Count >= BodyCacheSize) Bodies.Clear();
        var body = Bodies.GetOrAdd(key, parts);
        var o = f.At(p.Along, f.Centre, p.FillSill);
        return new SharedInstance("joinery:" + key, [f.Dir.X, f.Dir.Y, 0, f.Left.X, f.Left.Y, 0, 0, 0, 1, o.X, o.Y, o.Z]) { Local = body, Element = true };
    }

    /// <summary>What a body is, hashed: everything of its parts a render reads (<see cref="CopyOf"/>).</summary>
    static string BodyKey(IModelView m, Entity fill, IReadOnlyList<GeometryPart> parts)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var buf = new byte[8];
        void L(long v) { BitConverter.TryWriteBytes(buf, v); h.AppendData(buf); }
        void D(double v) => L((long)Math.Round(v * 1e6));
        void S(string? s) { L(s?.Length ?? -1); if (s != null) h.AppendData(System.Text.Encoding.UTF8.GetBytes(s)); }
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        foreach (var p in parts)
        {
            S(p.Name); S(p.Color); S(p.Key); S(p.Material);
            // The material as it is (its name and every field): any change to it is a new body, and the same material in two sessions the same key.
            S(p.Material is { } id && m.Get(id) is { } mat ? mat.Name + "|" + CanonicalJson.Text(mat.Attrs) : null);
            S(string.Join(",", ViewStyles.HiddenBy(m, fill.Id, p, bands) ?? []));
            L((p.Smooth ? 1 : 0) | (p.LodKeepsEdges ? 2 : 0));
            var s = p.Solid;
            S(s.Tag);
            L(s.Vertices.Length);
            foreach (var v in s.Vertices) { D(v.X); D(v.Y); D(v.Z); }
            L(s.Faces.Length);
            foreach (var face in s.Faces)
            {
                S(face.Tag);
                L(face.Outer.Length);
                foreach (var i in face.Outer) L(i);
                L(face.Holes.Length);
                foreach (var hole in face.Holes) { L(hole.Length); foreach (var i in hole) L(i); }
            }
        }
        return Convert.ToHexString(h.GetHashAndReset())[..24].ToLowerInvariant();
    }

    /// <summary>A plan's cut (over the storey's level) over a door's or window's bottom, its wall's base offset counted.</summary>
    static double CutOverSill(Entity wall, Placed p, double cut) => cut - wall.Num("baseOffset") - p.FillSill;

    /// <summary>
    /// A door's or window's plan symbols with the plan cut at <paramref name="cut"/> over its storey's level (audit 22.11.2026):
    /// its dressings and a bay's faces cut or seen as that plan has them; null when nothing of it depends on the cut.
    /// </summary>
    public static IReadOnlyList<PlanItem>? FillPlanAt(Entity fill, IModelView m, double cut) => WallLean.FollowPlan(m, fill, PlumbFillPlanAt(fill, m, cut), cut);

    static IReadOnlyList<PlanItem>? PlumbFillPlanAt(Entity fill, IModelView m, double cut)
    {
        if (CurtainCells.SeatOf(m, fill) != null || SpecOf(m, fill.Id) is not { } spec || OpeningOf(m, fill.Id) is not { } opening || WallOf(m, opening.Id) is not { } wall) return null;
        var p = Place(m, opening);
        var f = FrameOf(m, wall, p.Along);
        var (sx, sy) = (fill.Bool("flipHand") ? -1 : 1, fill.Bool("flipSide") ? -1 : 1);
        var below = CutOverSill(wall, p, cut);
        if (BayWindows.Projecting(spec)) return BayPlan(spec, wall, f, p, sx, sy, below);
        // No dressings (or a curved wall, which takes no facade dressings: forum topic 288): nothing of its symbol depends on the cut.
        if (PathCurve.Of(wall) is { IsArc: true } || !DressingPlan(spec, f.YMax - f.YMin, below).Any()) return null;
        return Symbol(m, spec, f, p, sx, sy, true, Joinery.WindowSwing(m), fill.Str("openMode") ?? "auto", below);
    }

    /// <summary>The joinery's boxes as parts, one per role, each in its material (by name, report #76) or the type's colour for the part.</summary>
    static IEnumerable<GeometryPart> BodyParts(IModelView m, JoinerySpec spec, IEnumerable<JoineryBox> boxes, Func<double, double, double, Vec3> map)
    {
        foreach (var group in boxes.GroupBy(b => b.Role))
        {
            var solids = group.Select(b => Box(b, map)).OfType<Solid>().ToList();
            if (solids.Count == 0) continue;
            var material = MaterialOfPart(m, spec, group.Key);
            yield return new GeometryPart(group.Key, RoleColor(m, spec, group.Key, material), Combine(solids, group.Key), material, group.Key);
        }
    }

    /// <summary>
    /// A curtain wall door's or window's body (report #133, forum topic 380): its type's joinery at the size it stands, in its cell's frame (the bay's chord, the
    /// wall's axis its middle plane), flipped as any door, with the plan symbol and swing; nothing, and why, where it cannot stand.
    /// </summary>
    static ElementGeometry CurtainDoorGeometry(Entity fill, IModelView m, CurtainCells.CellSeat s)
    {
        if (s.Problem != null || s.Spec is not { } spec) return new ElementGeometry([], Diagnostics: [s.Problem ?? "A door or window needs its type."]);
        var (f, p) = (s.Frame, s.Placed);
        var sx = fill.Bool("flipHand") ? -1 : 1;
        var sy = fill.Bool("flipSide") ? -1 : 1;
        Vec3 Map(double x, double y, double z) => f.At(p.Along + sx * x, f.Centre - sy * y, p.FillSill + z);
        var openMode = fill.Str("openMode") ?? "auto";
        return new ElementGeometry([.. BodyParts(m, spec, Joinery.Boxes(spec, open: openMode == "open"), Map)], Symbol(m, spec, f, p, sx, sy, false, Joinery.WindowSwing(m), openMode, PlanCut - p.FillSill), [f.At(p.Along, f.Centre, 0).Xy]);
    }

    /// <summary>The colour of a part of a door's or window's body by its role: its material's, else the type's for the part.</summary>
    static string RoleColor(IModelView m, JoinerySpec spec, string role, string? material) => material != null ? Materials.ColorOf(m, material) : role switch
    {
        "glass" => spec.Colors.Glass, "leaf" => spec.Colors.Leaf,
        "blade" => (spec.Louvre?.Blade ?? "glass") switch { "glass" => spec.Colors.Glass, "timber" => spec.Colors.Leaf, _ => spec.Colors.Frame },
        "handle" or "hardware" => spec.Hardware?.Color ?? HandleColor["handle"],
        _ => HandleColor.GetValueOrDefault(role, spec.Colors.Frame),
    };

    /// <summary>
    /// A bay, bow or box window's body (report #60): each face's joinery grouped by role as a flat window's is (one part per
    /// role, its material by the type's), the corner posts with the frames, then the seat, sill, base, roof and flashing as
    /// parts of their own with their materials, and the reveal's finish in the wall's opening.
    /// </summary>
    static List<GeometryPart> BayParts(IModelView m, JoinerySpec spec, Entity wall, WallFrame f, Placed p, int sx, int sy, Dressing? dressing)
    {
        Vec3 Map(double x, double y, double z) => f.At(p.Along + sx * x, f.Centre - sy * y, p.FillSill + z);
        var t = f.YMax - f.YMin;
        var zFloor = -(p.FillSill + wall.Num("baseOffset"));
        var faces = BayWindows.Faces(spec, t / 2);
        var parts = new List<GeometryPart>();
        foreach (var group in BayWindows.Pieces(spec, t, zFloor).GroupBy(x => x.Key))
        {
            var solids = group.Select(x => BayWindows.Make(x, faces, Map)).OfType<Solid>().ToList();
            if (solids.Count == 0) continue;
            var first = group.First();
            var named = first.Key.StartsWith("bay:", StringComparison.Ordinal);
            var material = named
                ? (first.Material is { Length: > 0 } name ? Materials.Find(m, name.Trim())?.Id : null) ?? (first.Key is "bay:side" or "bay:seat" ? MaterialOfPart(m, spec, first.Key == "bay:seat" ? "board" : "frame") : null)
                : MaterialOfPart(m, spec, first.Key);
            var fallback = first.Key switch
            {
                "bay:seat" => HandleColor["board"], "bay:sill" => "#b8b8b8", "bay:base" or "bay:corbels" => "#c9c3b6",
                "bay:head" => "#6f7378", "bay:flashing" => "#9a9fa6", "bay:side" => spec.Colors.Frame, _ => null,
            };
            var color = named ? (material != null ? Materials.ColorOf(m, material) : first.Material is { Length: > 0 } n2 ? Materials.DefaultColor(n2) : fallback!) : RoleColor(m, spec, first.Key, material);
            parts.Add(new GeometryPart(first.Name, color, Combine(solids, first.Key), material, first.Key));
        }
        if (dressing != null) parts.AddRange(dressing.Parts());
        return parts;
    }

    /// <summary>A bay window's plan: its hit areas, its jambs across the wall and its faces as the cut (<paramref name="cutOverSill"/> over its bottom) finds them.</summary>
    static List<PlanItem> BayPlan(JoinerySpec spec, Entity wall, WallFrame f, Placed p, int sx, int sy, double cutOverSill)
    {
        var t = f.YMax - f.YMin;
        var zFloor = -(p.FillSill + wall.Num("baseOffset"));
        Vec2 P(double x, double y) => f.Start + f.Dir * (p.Along + sx * x) + f.Left * (f.Centre - sy * y);
        var o = new List<PlanItem>();
        var half = spec.Width / 2;
        o.Add(new PlanItem("hit", true, [P(-half, -t / 2), P(half, -t / 2), P(half, t / 2), P(-half, t / 2)]));
        var line = BayWindows.Line(spec, t / 2);
        o.Add(new PlanItem("hit", true, [.. line.Select(q => P(q.X, q.Y))]));
        o.Add(new PlanItem("symbol", false, [P(-half, -t / 2), P(-half, t / 2)]));
        o.Add(new PlanItem("symbol", false, [P(half, -t / 2), P(half, t / 2)]));
        foreach (var (kind, closed, pts) in BayWindows.Plan(spec, t, zFloor, cutOverSill))
            o.Add(new PlanItem(kind, closed, [.. pts.Select(q => P(q.X, q.Y))]));
        return o;
    }

    /// <summary>
    /// The details around one door or window in its wall (docs/plan-views-and-joinery.md §3):
    /// the reveal's finish on the jambs and head, each side of the frame with
    /// its own material (the wall's face layer by default), the interior and
    /// exterior sills, a surround on the facade, a door's threshold. Each is a
    /// part with its material, so it shows in 3D, is cut in plans and sections,
    /// is measured and goes to IFC. The wall is cut to make room for what sits
    /// inside it (<see cref="Cutters"/>). In the type's frame: X along the
    /// opening, Y to the exterior, Z up from the opening's bottom; the wall's
    /// faces at ±T/2.
    /// </summary>
    sealed class Dressing
    {
        readonly IModelView _m;
        readonly JoinerySpec _spec;
        readonly JoineryDetails _d;
        readonly Func<double, double, double, Vec3> _map;
        readonly double _t, _yFE, _yFI;
        readonly (double Thickness, string? Material)[] _finish; // [0] the exterior side, [1] the interior
        // A closure's sides (forum topic 393, decision 1281): [0] the exterior, [1] the interior; null: the reveal as its type says.
        readonly OpeningClosures.Round[]? _closure;
        // The installation joint round the frame and the masonry rebate (decision 1284): the closure's, when it has them.
        readonly OpeningClosures.Joint? _gap;
        readonly (double Y0, double Y1, double Width, string? Material)? _rebate;
        readonly List<string> _closureProblems = [];
        /// <summary>What a closure could not build as it says (a layer named the wall has not, an overlap behind the frame).</summary>
        public IReadOnlyList<string> Problems => [.. (_closure?.SelectMany(x => x.Problems) ?? []), .. _closureProblems];
        // A curved wall's (forum topic 288): its axis, and the opening's place on it; null in a straight wall.
        readonly PathCurve? _arc;
        readonly WallFrame _f;
        readonly double _along, _z;
        readonly int _sx, _sy;
        // A monoblock roller shutter box over the door or window (forum topic 388, decision 1832): the side it is on (0 the exterior,
        // 1 the interior, -1 none), its set-back from that face, whether the wall covers it in front and the finish returns under that.
        readonly int _boxSide = -1;
        readonly double _boxInset;
        readonly bool _boxCovered, _boxReturn;

        public Dressing(IModelView m, Entity wall, WallFrame f, Placed p, JoinerySpec spec, int sx, int sy, bool revealOnly = false)
        {
            _m = m;
            _arc = PathCurve.Of(wall) is { IsArc: true } c ? c : null;
            (_f, _along, _z, _sx, _sy) = (f, p.Along, f.Base + p.FillSill, sx, sy);
            // In a hole kept as it is (decision 4460): nothing of the type's dressing round its own outline (finishes, closures, sills,
            // surrounds, linings, architraves, wings, shutters, boxes), which would reshape the hole or stand in its void; its threshold
            // and grille only. The hole's faces are its own (its reveal finish, its lintel).
            var kept = p.Fill != null && HoleKept(p.Opening);
            if (kept) spec = spec with { Details = new JoineryDetails(Reveal: new JoineryReveal(Mode: "none"), Threshold: spec.Details?.Threshold, Grille: spec.Details?.Grille) };
            if (!kept && p.Fill is { } fe && _arc == null && !JoineryShapes.Shaped(spec) && Sunshades.MonoblockOf(m, fe) is { } mb)
                (_boxSide, _boxInset, _boxCovered, _boxReturn) = (mb.OnMax == (sy < 0) ? 0 : 1, mb.Inset, p.Cover != null, mb.Return);
            // A bay, bow or box window (report #60) keeps only the reveal: its sills, seat and roof are its own.
            if (revealOnly) spec = spec with { Details = new JoineryDetails(Reveal: spec.Details?.Reveal) };
            _spec = spec;
            _map = (x, y, z) => f.At(p.Along + sx * x, f.Centre - sy * y, p.FillSill + z);
            _t = f.YMax - f.YMin;
            _yFE = spec.Frame.Offset + spec.Frame.Depth / 2;
            _yFI = spec.Frame.Offset - spec.Frame.Depth / 2;
            // A sill of a fixed depth from the frame reads as one past the wall's face (decision 1642).
            _d = (spec.Details ?? new JoineryDetails()).SillsIn(_t, _yFI, _yFE);
            // A shaped opening's reveal stays the wall's own cut faces: a finish box would square its head again.
            _finish = JoineryShapes.Shaped(spec) ? [(0, null), (0, null)] : Finishes(m, wall, sy, _d.Reveal ?? new JoineryReveal());
            // A closure (forum topic 393): each layer's own rule at the jambs and head, on a straight wall's rectangular opening; it
            // takes the place of the reveal's finish. A bay window keeps its own reveal, a curved wall today's skin.
            // Each edge may have its own (decision 1282): left and right (in the door's or window's frame, so they follow its hand), the
            // head, and the sill, whose bottom stays open unless one is given (a door's always does).
            if (!revealOnly && !kept && _arc == null && !JoineryShapes.Shaped(spec))
            {
                var reveal = _d.Reveal ?? new JoineryReveal();
                var whole = OpeningClosures.Of(m, p.Fill, wall, reveal);
                var edges = OpeningClosures.EdgesOf(m, p.Fill);
                if (spec.IsDoor) edges[3] = null;
                // The wall's finish layers (GitHub #340, decision 4742): a reveal of the wall's turns every finish layer of each face,
                // nested, as a closure returning each does; a face of one finish layer alone keeps the finish it always had.
                var finishes = reveal.Mode == "wall" ? WallFinishes(m, wall) : null;
                if (whole != null || edges.Any(e => e != null) || finishes is { Exterior.Count: > 1 } or { Interior.Count: > 1 })
                {
                    // An edge of none of its own: the element's (or its wall type's) closure, else the reveal's default (the wall's finish layers).
                    var rest = whole ?? finishes ?? new OpeningClosures.Closure("", [], []);
                    var byEdge = Enumerable.Range(0, 4).Select(e => edges[e] ?? (e < 3 ? rest : null)).ToArray();
                    _closure =
                    [
                        ClosureSide(m, wall, byEdge.Select(x => x?.Exterior).ToArray(), true, "exterior", SillOutsideOn),
                        ClosureSide(m, wall, byEdge.Select(x => x?.Interior).ToArray(), false, "interior", SillInsideOn),
                    ];
                    _finish = [(0, null), (0, null)];
                    var main = whole ?? edges.FirstOrDefault(e => e != null);
                    _gap = main?.Gap;
                    if (main?.Rebate is { } rebate)
                    {
                        // The core's part in front of the frame on the exterior: the rebate stands in from its exterior face.
                        if (SideLayers(m, wall, true).FirstOrDefault(l => l.Core) is { } core && core.D1 - rebate.Depth >= -1e-9)
                            _rebate = (_yFE + core.D1 - rebate.Depth, _yFE + core.D1, rebate.Width, core.Material);
                        else _closureProblems.Add($"The rebate needs the frame behind it: set the frame From the core, set back by the rebate's depth ({OpeningClosures.Mm(rebate.Depth)}) or more.");
                    }
                }
            }
        }

        /// <summary>
        /// The wall's finish layers as a closure (GitHub #340, decision 4742): on each face, the outermost layer with a thickness
        /// returning, as the reveal's finish always took it (at most 25 mm), and, when it is a finish (<see cref="LayerSets.IsFinish"/>),
        /// each finish layer inside it up to the first that is not, each returning likewise, nested from the face inwards. The core never.
        /// </summary>
        OpeningClosures.Closure WallFinishes(IModelView m, Entity wall)
        {
            var bands = LayerSets.BandsOf(m, wall.Id);
            bool Finish(Walls.Band b) => bands != null && b.Index < bands.Count && LayerSets.IsFinish(m, bands[b.Index]);
            double TypeY(double wy) => _sy * (_f.Centre - wy);
            var thick = Walls.Section(m, wall).Where(b => b.To - b.From > 1e-9).ToList();
            List<OpeningClosures.Rule> Side(bool exterior)
            {
                if (thick.Count < 2) return [];
                var ordered = thick.OrderByDescending(b => exterior ? Math.Max(TypeY(b.From), TypeY(b.To)) : -Math.Min(TypeY(b.From), TypeY(b.To))).ToList();
                var rules = new List<OpeningClosures.Rule>();
                for (var i = 0; i < ordered.Count; i++)
                {
                    var b = ordered[i];
                    if (b.Core || b.Material == null || i > 0 && !(Finish(b) && Finish(ordered[0]))) break;
                    rules.Add(new OpeningClosures.Rule(i + 1, OpeningClosures.Return, "= min(0.025, layer.thickness)"));
                }
                return rules;
            }
            return new OpeningClosures.Closure("Wall finish layers", Side(true), Side(false));
        }

        /// <summary>The wall's layers on one side of the frame, from that face inwards, their depth from the frame's face (negative: behind it).</summary>
        List<OpeningClosures.SideLayer> SideLayers(IModelView m, Entity wall, bool exterior)
        {
            // The type's Y of a wall's Y (to the left of its axis): + to the exterior.
            double TypeY(double wy) => _sy * (_f.Centre - wy);
            var bands = Walls.Section(m, wall).Where(b => b.To - b.From > 1e-9)
                .Select(b => (Band: b, Y0: Math.Min(TypeY(b.From), TypeY(b.To)), Y1: Math.Max(TypeY(b.From), TypeY(b.To))))
                .OrderByDescending(b => exterior ? b.Y1 : -b.Y0).ToList();
            return [.. bands.Select((b, i) => exterior
                ? new OpeningClosures.SideLayer(i + 1, b.Y0 - _yFE, b.Y1 - _yFE, b.Band.Material, b.Band.Core, b.Y1 - b.Y0)
                : new OpeningClosures.SideLayer(i + 1, _yFI - b.Y1, _yFI - b.Y0, b.Band.Material, b.Band.Core, b.Y1 - b.Y0))];
        }

        /// <summary>One side's closure: the wall's layers on that side, from its face inwards, their depth from the frame's face.</summary>
        OpeningClosures.Round ClosureSide(IModelView m, Entity wall, IReadOnlyList<OpeningClosures.Rule>?[] edges, bool exterior, string side, bool sillOn)
        {
            var layers = SideLayers(m, wall, exterior);
            Func<string, double?> Names(OpeningClosures.SideLayer l) => n => n switch
            {
                "layer.thickness" => l.Thickness, "wall.thickness" => _t, "frame.depth" => _spec.Frame.Depth, "frame.offset" => _spec.Frame.Offset, _ => null,
            };
            return OpeningClosures.Assemble(layers, edges, Names, side, sillOn);
        }

        /// <summary>The type's Y range of a closure's depth range on a side (from the frame's face outwards).</summary>
        (double Y0, double Y1) ClosureY(int side, double d0, double d1) => side == 0 ? (_yFE + d0, _yFE + d1) : (_yFI - d1, _yFI - d0);

        /// <summary>
        /// A closure's ring round the opening (decision 1282), each edge (left, right, head, sill) from its U0 to its U1 into the
        /// opening: the jambs own the corners, the head and the bottom run between them; no bottom when the sill is left open.
        /// </summary>
        IEnumerable<Solid?> AroundOpening(double[] u0, double[] u1, double y0, double y1, bool bottom, string role, int side = -1)
        {
            double xl0 = -W / 2 + u0[0], xl1 = -W / 2 + u1[0], xr0 = W / 2 - u0[1], xr1 = W / 2 - u1[1];
            double zt0 = H - u0[2], zt1 = H - u1[2], zb0 = bottom ? u0[3] : 0, zb1 = bottom ? u1[3] : 0;
            var (left, right) = (xl1 - xl0 > 1e-9, xr0 - xr1 > 1e-9);
            var (hx0, hx1) = (left ? xl1 : xl0, right ? xr1 : xr0);
            if (left) yield return Box(xl0, xl1, y0, y1, zb0, zt0, role);
            if (right) yield return Box(xr1, xr0, y0, y1, zb0, zt0, role);
            // Over a monoblock box, only under the wall covering it (decision 1832).
            if ((side < 0 ? (y0, y1) : HeadY(side, y0, y1)) is var (ha, hb)) yield return Box(hx0, hx1, ha, hb, zt1, zt0, role);
            if (bottom) yield return Box(hx0, hx1, y0, y1, zb0, zb1, role);
        }

        /// <summary>A layer laid under a sill (decision 1282): its section (Y, Z) under the exterior sill's underside, or under the interior board.</summary>
        IReadOnlyList<(double Y, double Z)>? UnderProfile(int side, double t, double past = 0)
        {
            if (side == 0 && _d.SillOutside is { On: true } so)
            {
                var yOut = YExt + Math.Max(0, so.Projection);
                var slope = Math.Tan(Math.Clamp(so.Slope, 0, 45) * Math.PI / 180);
                double Under(double y) => -so.Thickness - (y - _yFE) * slope;
                var face = YExt + past;
                return [(_yFE, Under(_yFE)), (face, Under(face)), (face, Under(face) - t), (_yFE, Under(_yFE) - t)];
            }
            if (side == 1 && _d.SillInside is { On: true } si)
                return [(YInt - past, -si.Thickness), (_yFI, -si.Thickness), (_yFI, -si.Thickness - t), (YInt - past, -si.Thickness - t)];
            return null;
        }

        double YExt => _t / 2;
        double YInt => -_t / 2;

        /// <summary>
        /// The head's finish on a side across the wall (the type's Y): the whole of it, or, on the side of a monoblock roller shutter's
        /// box (decision 1832), only under the wall covering the box in front, from the face to the box's front, when the finish
        /// returns there; null when nothing lines the head on that side (the box is not covered, or its type leaves the covering bare).
        /// </summary>
        (double Y0, double Y1)? HeadY(int side, double y0, double y1)
        {
            if (side != _boxSide) return (y0, y1);
            if (!_boxCovered || !_boxReturn) return null;
            var (a, b) = side == 0 ? (Math.Max(y0, YExt - _boxInset), y1) : (y0, Math.Min(y1, YInt + _boxInset));
            return b - a > 1e-6 ? (a, b) : null;
        }
        double W => _spec.Width;
        double H => _spec.Height;

        /// <summary>The reveal's finish on each side: from the wall's face layers (a layer that is not the core, at the face), or the named material, or none.</summary>
        static (double, string?)[] Finishes(IModelView m, Entity wall, int sy, JoineryReveal r)
        {
            if (r.Mode == "none") return [(0, null), (0, null)];
            if (r.Mode == "material") { var id = MaterialNamed(m, r.Material); return [(Math.Max(0, r.Thickness), id), (Math.Max(0, r.Thickness), id)]; }
            // A layer of no thickness (paint, a membrane; decision 291) lines nothing: the face's layer is the outermost with a thickness.
            var bands = Walls.Section(m, wall).Where(b => b.To - b.From > 1e-9).ToList();
            if (bands.Count < 2) return [(0, null), (0, null)];
            // The exterior is the wall's right face's layer, the left's when the side is flipped (by place: a flipped wall's first layer is on its left).
            var (right, left) = (bands.MinBy(b => b.From), bands.MaxBy(b => b.To));
            var (ext, inte) = sy > 0 ? (right, left) : (left, right);
            (double, string?) Of(Walls.Band b) => b.Core || b.Material == null ? (0, null) : (Math.Min(0.025, Math.Abs(b.To - b.From)), b.Material);
            return [Of(ext), Of(inte)];
        }

        static string? MaterialNamed(IModelView m, string? name) =>
            string.IsNullOrWhiteSpace(name) ? null : m.OfClass(IfcClass.Material).FirstOrDefault(x => string.Equals(x.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;

        string ColorOf(string? materialId, string? name, string fallback) =>
            materialId != null ? Materials.ColorOf(_m, materialId) : !string.IsNullOrWhiteSpace(name) ? Materials.DefaultColor(name) : fallback;

        /// <summary>Whether its wall is curved (forum topic 288).</summary>
        public bool Curved => _arc != null;

        /// <summary>
        /// A box of the type's frame as a solid, or null when flat. In a curved wall, bent with it: its ends on the lines across the
        /// wall (radial) at its X, its sides following the arc at its Y, its chords by the one rule (<see cref="PathCurve.Stations"/>).
        /// </summary>
        Solid? Box(double x0, double x1, double y0, double y1, double z0, double z1, string role)
        {
            if (!(x1 - x0 > 1e-6 && y1 - y0 > 1e-6 && z1 - z0 > 1e-6)) return null;
            if (_arc is not { } c) return Openings.Box(new JoineryBox(role, new Vec3(x0, y0, z0), new Vec3(x1, y1, z1)), _map);
            var (sa, sb) = Ordered(S(x0), S(x1));
            var (wa, wb) = Ordered(Wy(y0), Wy(y1));
            return Foot(c.Band(_ => sa, _ => sb, wa, wb), z0, z1, role);
        }

        // ------------------------------------------------ a curved wall's (forum topic 288)
        // The door or window stands flat, on the tangent at its middle (FrameOf); the wall's hole is cut radially (ArcCutter). So a
        // detail runs from the frame's plane (straight in plan) to the wall's face (the arc), between the lines across the wall.

        static (double, double) Ordered(double a, double b) => a <= b ? (a, b) : (b, a);

        /// <summary>The distance along the wall's axis of the type's X.</summary>
        double S(double x) => _along + _sx * x;

        /// <summary>The wall's Y (to the left of its axis) of the type's Y.</summary>
        double Wy(double y) => _f.Centre - _sy * y;

        /// <summary>Where the line across the wall at <paramref name="s"/> meets the door's or window's plane at the type's Y <paramref name="y"/>: the wall's Y there.</summary>
        double FlatWy(double s, double y)
        {
            var c = _arc!.Value;
            var n = _f.Left;
            return (Wy(y) - Vec2.Dot(c.PointAt(s) - c.PointAt(_along), n)) / Vec2.Dot(c.TangentAt(s).Perp, n);
        }

        /// <summary>A plan outline extruded from <paramref name="z0"/> to <paramref name="z1"/> over the door's or window's bottom.</summary>
        Solid? Foot(IReadOnlyList<Vec2> footprint, double z0, double z1, string role) =>
            footprint.Count >= 3 && z1 - z0 > 1e-6 && Math.Abs(Polygon2.SignedArea(footprint)) > 1e-12 ? Prism.ExtrudeFootprint(Polygon2.EnsureCcw(footprint), _z + z0, z1 - z0, role) : null;

        /// <summary>The plan between the lines across the wall at x0 and x1, from the frame's plane at <paramref name="yFlat"/> to the arc at <paramref name="yArc"/>.</summary>
        List<Vec2> BetweenPlan(double x0, double x1, double yFlat, double yArc)
        {
            var c = _arc!.Value;
            var (sa, sb) = Ordered(S(x0), S(x1));
            var o = new List<Vec2> { c.At(sa, FlatWy(sa, yFlat)), c.At(sb, FlatWy(sb, yFlat)) };
            var arc = c.Line(sa, sb, Wy(yArc));
            arc.Reverse();
            o.AddRange(arc);
            return o;
        }

        Solid? Between(double x0, double x1, double yFlat, double yArc, double z0, double z1, string role) =>
            Math.Abs(x1 - x0) > 1e-6 ? Foot(BetweenPlan(x0, x1, yFlat, yArc), z0, z1, role) : null;

        /// <summary>
        /// A jamb's finish: its face on the line across the wall at <paramref name="xb"/> (the hole's side, radial), from the frame's
        /// plane to the wall's face, <paramref name="t"/> thick square to that face, away from the opening (<paramref name="outward"/> ±1 in X).
        /// </summary>
        Solid? Jamb(double xb, int outward, double yFlat, double yArc, double t, double z0, double z1, string role)
        {
            var c = _arc!.Value;
            var s = S(xb);
            var (a, b) = (c.At(s, FlatWy(s, yFlat)), c.At(s, Wy(yArc)));
            var d = c.TangentAt(s) * (_sx * outward * t);
            return Foot([a, b, b + d, a + d], z0, z1, role);
        }

        /// <summary>A profile in the Y–Z plane swept along the arc from x0 to x1, given at each station the frame's plane's Y there (the sloped exterior sill).</summary>
        Solid? SweptArc(double x0, double x1, Func<double, IReadOnlyList<(double Y, double Z)>> profileAt, string role)
        {
            var c = _arc!.Value;
            var (sa, sb) = Ordered(S(x0), S(x1));
            if (sb - sa < 1e-6) return null;
            var rings = c.Stations(sa, sb).Select(s => (IReadOnlyList<Vec3>)profileAt(BackAt(s)).Select(q => c.At(s, Wy(q.Y)).At(_z + q.Z)).ToList()).ToList();
            return Lofts.Rings(rings, role);
        }

        /// <summary>The type's Y of the frame's exterior face on the line across the wall at <paramref name="s"/>.</summary>
        double BackAt(double s) => _sy * (_f.Centre - FlatWy(s, _yFE));

        /// <summary>The reveal's finish on a curved wall's side: both jambs, then the head.</summary>
        IEnumerable<Solid?> ArcReveal(double t, double yFlat, double yArc, string role) =>
            [Jamb(-W / 2, -1, yFlat, yArc, t, 0, H + t, role), Jamb(W / 2, 1, yFlat, yArc, t, 0, H + t, role), Between(-W / 2, W / 2, yFlat, yArc, H, H + t, role)];

        /// <summary>A curved wall's measures of the details (<see cref="DetailQuantities"/>): the reveal's finished area on a side.</summary>
        public double RevealArea(bool outside)
        {
            var (flat, face) = outside ? (_yFE, YExt) : (_yFI, YInt);
            double Depth(double x) { var s = S(x); return Math.Abs(FlatWy(s, flat) - Wy(face)); }
            return H * (Depth(-W / 2) + Depth(W / 2)) + Math.Abs(Polygon2.SignedArea(BetweenPlan(-W / 2, W / 2, flat, face)));
        }

        /// <summary>A length along the opening (the type's X) measured on the arc at the type's Y <paramref name="y"/> (a curved wall's).</summary>
        public double AlongArc(double length, double y)
        {
            var c = _arc!.Value;
            return length * (c.At(_along, Wy(y)) - c.Centre).Length / c.Radius;
        }

        public double YExtFace => YExt;
        public double YIntFace => YInt;

        /// <summary>A profile in the Y–Z plane at x0, swept to x1 (the sloped exterior sill).</summary>
        Solid? Swept(double x0, double x1, IReadOnlyList<(double Y, double Z)> profile, string role)
        {
            if (x1 - x0 < 1e-6) return null;
            var pts = profile.Select(q => _map(x0, q.Y, q.Z)).ToList();
            return Prism.Extrude(pts, null, _map(x1, 0, 0) - _map(x0, 0, 0), role);
        }

        bool SillInsideOn => _d.SillInside is { On: true };
        bool SillOutsideOn => _d.SillOutside is { On: true };
        bool ThresholdOn => _spec.IsDoor && _d.Threshold is { On: true };

        /// <summary>Whether a box of the type's body gives way to a detail: the boards to the detailed sills, the frame's bottom member to the threshold.</summary>
        public bool Replaces(JoineryBox b) =>
            b.Role == "board" && (b.Min.Y < 0 ? SillInsideOn : SillOutsideOn)
            || ThresholdOn && b.Role == "frame" && b.Min.Z < 1e-9 && b.Max.Z <= _spec.Threshold + 1e-9 && b.Max.X - b.Min.X > W - _spec.Frame.Width * 2 - 1e-9;

        /// <summary>The exterior sill's section (Y, Z): from under the frame, out past the face, sloping down.</summary>
        /// <remarks><paramref name="back"/>: the frame's face it starts from (a curved wall's, station by station; else the frame's own).</remarks>
        IReadOnlyList<(double Y, double Z)> OutsideSillProfile(JoinerySill sill, double past, bool cutter = false, double? back = null)
        {
            var yb = back ?? _yFE;
            var yOut = YExt + Math.Max(0, sill.Projection) + past;
            var drop = (yOut - yb) * Math.Tan(Math.Clamp(sill.Slope, 0, 45) * Math.PI / 180);
            // What the wall gives up is the sill and the wedge over it, up to the opening's bottom: a sloped sill falls away from the
            // frame, and the wall above its top face (report #76) would stand proud of it.
            if (cutter && drop > 1e-9) return [(yb, 0), (yOut, 0), (yOut, -drop - sill.Thickness), (yb, -sill.Thickness)];
            return [(yb, 0), (yOut, -drop), (yOut, -drop - sill.Thickness), (yb, -sill.Thickness)];
        }

        /// <summary>
        /// The pieces, the reveal's cut in plans as the wall is (forum topic 393, decision 1641), where the plan draws every layer: a
        /// reveal of the wall's material joins its layer there as in 3D, a closure's returns show at the jambs; the layer laid under a
        /// sill stays under it, never cut.
        /// </summary>
        // A reveal's pieces go on from the wall's layers: their texture lies in the world as the wall's does, also when the door or
        // window is drawn as a copy (GitHub #340, decision 4743), so a render's or a tile's pattern runs on round the corner.
        public IEnumerable<GeometryPart> Parts() => Made().Select(p => p.Key is { } k && k.StartsWith("reveal", StringComparison.Ordinal)
            ? !k.StartsWith("reveal:under", StringComparison.Ordinal) ? p with { CutInPlan = true, CutInPlanWithLayers = true, CoversInPlan = true, WorldTexture = true } : p with { WorldTexture = true } : p);

        IEnumerable<GeometryPart> Made()
        {
            // The reveal's finish: the jambs and the head, each side from the frame's face to the wall's.
            foreach (var (side, (t, material), y0, y1) in new[] { ("outside", _finish[0], _yFE, YExt), ("inside", _finish[1], YInt, _yFI) })
            {
                if (t <= 0 || y1 - y0 < 1e-3) continue;
                // Over a monoblock box, the head lined only under the wall covering it (decision 1832); the jambs then stop at the head.
                var head = HeadY(side == "outside" ? 0 : 1, y0, y1);
                var jambTop = head == null ? H : H + t;
                var solids = (_arc == null
                    ? new[] { Box(-W / 2 - t, -W / 2, y0, y1, 0, jambTop, "reveal"), Box(W / 2, W / 2 + t, y0, y1, 0, jambTop, "reveal"), head is var (hy0, hy1) ? Box(-W / 2, W / 2, hy0, hy1, H, H + t, "reveal") : null }
                    : ArcReveal(t, side == "outside" ? y0 : y1, side == "outside" ? y1 : y0, "reveal")).OfType<Solid>().ToList();
                if (solids.Count > 0) yield return new GeometryPart($"Reveal ({side})", ColorOf(material, null, "#e8e2d6"), Combine(solids, "reveal"), material, "reveal:" + side);
            }
            // A closure's pieces (forum topic 393): one part per layer, outermost first, each in its layer's material.
            for (var side = 0; side < 2 && _closure != null; side++)
            {
                var name = side == 0 ? "outside" : "inside";
                var n = 0;
                foreach (var g in _closure[side].Rings.GroupBy(x => x.Place).OrderBy(g => g.Key))
                {
                    var solids = g.SelectMany(x => { var (y0, y1) = ClosureY(side, x.D0, x.D1); return AroundOpening(x.U0, x.U1, y0, y1, _closure[side].Bottom, "reveal", side); }).OfType<Solid>().ToList();
                    if (solids.Count == 0) continue;
                    var material = g.First().Material;
                    var label = material != null && _m.Get(material) is { } mat ? $"Reveal ({name}): {mat.Name}" : $"Reveal ({name})";
                    yield return new GeometryPart(label, ColorOf(material, null, "#e8e2d6"), Combine(solids, "reveal"), material, ++n == 1 ? "reveal:" + name : $"reveal:{name}:{n}");
                }
                // The installation joint and the rebate (decision 1284), once, with the exterior side.
                if (side == 0 && _gap is { } gap && gap.Width > 0)
                {
                    var id = MaterialNamed(_m, gap.Material ?? "PU foam");
                    var g = gap.Width;
                    var bottom = !_spec.IsDoor;
                    var joint = AroundOpening([-g, -g, -g, -g], [0, 0, 0, 0], _yFI, _yFE, bottom, "reveal").OfType<Solid>().ToList();
                    if (joint.Count > 0) yield return new GeometryPart("Installation joint", ColorOf(id, gap.Material ?? "PU foam", "#f2e6b8"), Combine(joint, "reveal"), id, "reveal:joint");
                }
                if (side == 0 && _rebate is { } rb)
                {
                    var step = AroundOpening([0, 0, 0, 0], [rb.Width, rb.Width, rb.Width, 0], rb.Y0, rb.Y1, false, "reveal").OfType<Solid>().ToList();
                    if (step.Count > 0) yield return new GeometryPart("Rebate", ColorOf(rb.Material, null, "#b5654a"), Combine(step, "reveal"), rb.Material, "reveal:rebate");
                }
                // A layer laid under the sill (decision 1282): XPS under the exterior sill, the plaster under the window board.
                var u = 0;
                foreach (var (material, t) in _closure[side].Under)
                    if (UnderProfile(side, t) is { } profile && Swept(-W / 2, W / 2, profile, "reveal") is { } under)
                        yield return new GeometryPart(material != null && _m.Get(material) is { } mat ? $"Under the sill ({name}): {mat.Name}" : $"Under the sill ({name})",
                            ColorOf(material, null, "#e8e2d6"), under, material, ++u == 1 ? "reveal:under:" + name : $"reveal:under:{name}:{u}");
            }
            if (SillInsideOn)
            {
                var sill = _d.SillInside!;
                var id = MaterialNamed(_m, sill.Material);
                var (x0, x1, yIn) = (-W / 2 - sill.Overhang, W / 2 + sill.Overhang, YInt - Math.Max(0, sill.Projection));
                if ((_arc == null ? Box(x0, x1, yIn, _yFI, -sill.Thickness, 0, "sill") : _yFI - yIn > 1e-6 ? Between(x0, x1, _yFI, yIn, -sill.Thickness, 0, "sill") : null) is { } b)
                    yield return new GeometryPart("Sill (inside)", ColorOf(id, sill.Material, "#dcdcdc"), b, id, "sill:inside") { CoversInPlan = true };
            }
            if (SillOutsideOn)
            {
                var sill = _d.SillOutside!;
                var id = MaterialNamed(_m, sill.Material);
                var (x0, x1) = (-W / 2 - sill.Overhang, W / 2 + sill.Overhang);
                if ((_arc == null ? Swept(x0, x1, OutsideSillProfile(sill, 0), "sill") : SweptArc(x0, x1, back => OutsideSillProfile(sill, 0, back: back), "sill")) is { } b)
                    yield return new GeometryPart("Sill (outside)", ColorOf(id, sill.Material, "#b8b8b8"), b, id, "sill:outside") { CoversInPlan = true };
            }
            if (_d.Surround is { On: true } sur)
            {
                var (w, dpt) = (Math.Max(0.01, sur.Width), Math.Max(0.005, sur.Projection));
                var id = MaterialNamed(_m, sur.Material);
                var z0 = sur.Sill && !_spec.IsDoor ? -w : 0;
                // A shaped one's outline stands flat on the facade: not on a curved wall's (forum topic 288).
                if (JoineryShapes.Shaped(_spec) && _arc != null) { }
                else if (JoineryShapes.Shaped(_spec))
                {
                    var shaped = new List<Solid>();
                    if (Openings.Box(SurroundOutline(_spec, w, YExt, YExt + dpt), _map) is { } arch) shaped.Add(arch);
                    if (sur.Sill && !_spec.IsDoor && !JoineryShapes.Ringed(_spec) && Box(-W / 2 - w, W / 2 + w, YExt, YExt + dpt, -w, 0, "surround") is { } band) shaped.Add(band);
                    if (shaped.Count > 0) yield return new GeometryPart("Surround", ColorOf(id, sur.Material, "#e0d8c8"), Combine(shaped, "surround"), id, "surround");
                }
                else
                {
                var solids = new[]
                {
                    Box(-W / 2 - w, -W / 2, YExt, YExt + dpt, z0, H + w, "surround"), Box(W / 2, W / 2 + w, YExt, YExt + dpt, z0, H + w, "surround"),
                    Box(-W / 2, W / 2, YExt, YExt + dpt, H, H + w, "surround"), sur.Sill && !_spec.IsDoor ? Box(-W / 2, W / 2, YExt, YExt + dpt, -w, 0, "surround") : null,
                }.OfType<Solid>().ToList();
                if (solids.Count > 0) yield return new GeometryPart("Surround", ColorOf(id, sur.Material, "#e0d8c8"), Combine(solids, "surround"), id, "surround");
                }
            }
            // A lining (decision 972): the opening's sides and head (a window's bottom too) from the frame's faces to the wall's, inside the opening.
            if (_d.Lining is { On: true } lin && _arc == null && !JoineryShapes.Shaped(_spec))
            {
                var lw = Math.Max(0.005, lin.Width);
                var id = MaterialNamed(_m, lin.Material);
                var bottom = _spec.IsDoor ? 0 : lw;
                var solids = new List<Solid?>();
                foreach (var (y0, y1) in new[] { (YInt, _yFI), (_yFE, YExt) })
                {
                    if (y1 - y0 < 1e-3) continue;
                    solids.Add(Box(-W / 2, -W / 2 + lw, y0, y1, 0, H - lw, "lining"));
                    solids.Add(Box(W / 2 - lw, W / 2, y0, y1, 0, H - lw, "lining"));
                    solids.Add(Box(-W / 2, W / 2, y0, y1, H - lw, H, "lining"));
                    if (bottom > 0) solids.Add(Box(-W / 2 + lw, W / 2 - lw, y0, y1, 0, bottom, "lining"));
                }
                var made = solids.OfType<Solid>().ToList();
                if (made.Count > 0) yield return new GeometryPart("Lining", ColorOf(id, lin.Material, "#d8c8a8"), Combine(made, "lining"), id, "lining");
            }
            // Architraves (decision 972): a moulding around the opening on the chosen faces, reaching its overlap into the opening.
            if (_d.Architrave is { } arc && (arc.Inside || arc.Outside) && _arc == null && !JoineryShapes.Shaped(_spec))
            {
                var (aw, at, ov) = (Math.Max(0.01, arc.Width), Math.Max(0.003, arc.Thickness), Math.Clamp(arc.Overlap, 0, arc.Width));
                var id = MaterialNamed(_m, arc.Material);
                var out_ = aw - ov;
                var z0 = arc.Foot ?? (_spec.IsDoor ? 0 : -out_);
                var solids = new List<Solid?>();
                foreach (var (on, y0, y1) in new[] { (arc.Outside, YExt, YExt + at), (arc.Inside, YInt - at, YInt) })
                {
                    if (!on) continue;
                    solids.Add(Box(-W / 2 - out_, -W / 2 + ov, y0, y1, z0, H + out_, "architrave"));
                    solids.Add(Box(W / 2 - ov, W / 2 + out_, y0, y1, z0, H + out_, "architrave"));
                    solids.Add(Box(-W / 2 + ov, W / 2 - ov, y0, y1, H - ov, H + out_, "architrave"));
                    if (!_spec.IsDoor && arc.Foot == null) solids.Add(Box(-W / 2 + ov, W / 2 - ov, y0, y1, -out_, ov, "architrave"));
                }
                var made = solids.OfType<Solid>().ToList();
                if (made.Count > 0) yield return new GeometryPart("Architrave", ColorOf(id, arc.Material, "#ece6da"), Combine(made, "architrave"), id, "architrave");
            }
            // The frame's wings (decision 1098): its jambs run on past the opening over the wall's face, one piece with the frame (its part, its material).
            if (_d.Wings is { } wg && _arc == null && !JoineryShapes.Shaped(_spec))
            {
                var (past, proud, ov) = (Math.Max(0, wg.Past), Math.Max(0.001, wg.Proud), Math.Max(0, wg.Overlap));
                var (y0, y1) = wg.Exterior ? (YExt, YExt + proud) : (YInt - proud, YInt);
                var top = wg.Height is > 0 and var wh ? Math.Min(wh, H) : wg.Head ? H + past : H;
                var made = new[]
                {
                    Box(-W / 2 - past, -W / 2 + ov, y0, y1, 0, top, "frame"), Box(W / 2 - ov, W / 2 + past, y0, y1, 0, top, "frame"),
                    wg.Head && wg.Height is null ? Box(-W / 2 + ov, W / 2 - ov, y0, y1, H - ov, H + past, "frame") : null,
                }.OfType<Solid>().ToList();
                var fm = MaterialOfPart(_m, _spec, "frame");
                if (made.Count > 0) yield return new GeometryPart("Frame wings", RoleColor(_m, _spec, "frame", fm), Combine(made, "frame"), fm, "frame");
            }
            if (ThresholdOn)
            {
                var th = _d.Threshold!;
                var id = MaterialNamed(_m, th.Material);
                var (ty0, ty1) = th.Across(_spec, _t);
                if (Box(-W / 2, W / 2, ty0, ty1, 0, Math.Max(0.005, th.Height), "threshold") is { } b)
                    yield return new GeometryPart("Threshold", ColorOf(id, th.Material, "#8a8a8a"), b, id, "threshold");
            }
            // The dressings on the facade (shutters, a grille, a window box, a canopy), by the wall's faces here; flat pieces, so none on a curved wall's (forum topic 288).
            if (_arc == null)
            foreach (var piece in WindowDressings.Pieces(_spec, WindowDressings.Of(_spec, _t)))
            {
                var id = MaterialNamed(_m, piece.Material);
                var solids = piece.Boxes.Select(x => Openings.Box(x, _map)).OfType<Solid>().ToList();
                if (piece.Swept is { } sw && Swept(sw.X0, sw.X1, sw.Profile, piece.Key) is { } swept) solids.Add(swept);
                if (solids.Count > 0) yield return new GeometryPart(piece.Name, ColorOf(id, piece.Material, piece.Color), Combine(solids, piece.Key), id, piece.Key);
            }
        }

        /// <summary>What the wall gives up for the details inside it, each with the height it reaches.</summary>
        public IEnumerable<(Placed Reach, Solid Box)> Cutters()
        {
            foreach (var ((t, _), y0, y1, past) in new[] { (_finish[0], _yFE, YExt, 0.05), (_finish[1], YInt, _yFI, -0.05) })
            {
                if (t <= 0 || y1 - y0 < 1e-3) continue;
                // No head lined on a monoblock box's side (decision 1832): the wall over it is not cut back for one.
                var top = HeadY(past > 0 ? 0 : 1, y0, y1) == null ? H : H + t;
                // A curved wall's: beside each jamb and over the head, out past the face (forum topic 288).
                if (_arc != null)
                {
                    foreach (var piece in past > 0 ? ArcReveal(t, y0, y1 + past, "opening") : ArcReveal(t, y1, y0 + past, "opening"))
                        if (piece != null) yield return (Reach(0, t), piece);
                    continue;
                }
                var box = past > 0 ? Box(-W / 2 - t, W / 2 + t, y0, y1 + past, 0, top, "opening") : Box(-W / 2 - t, W / 2 + t, y0 + past, y1, 0, top, "opening");
                if (box != null) yield return (Reach(0, top - H), box);
            }
            // A closure's: each layer cut back by what lines it (forum topic 393), the outermost on out past the face.
            for (var side = 0; side < 2 && _closure != null; side++)
            {
                var round = _closure[side];
                var outer = round.Cuts.Count > 0 ? round.Cuts.Max(x => x.D1) : 0;
                foreach (var (d0, d1, end) in round.Cuts)
                {
                    if (end.All(e => e > -1e-9)) continue;
                    var (y0, y1) = ClosureY(side, d0, d1 + (d1 >= outer - 1e-9 ? 0.05 : 0));
                    var below = round.Bottom ? Math.Max(0, -end[3]) : 0;
                    if (Box(-W / 2 + Math.Min(0, end[0]), W / 2 - Math.Min(0, end[1]), y0, y1, -below, H - Math.Min(0, end[2]), "opening") is { } box) yield return (Reach(below, Math.Max(0, -end[2])), box);
                }
                // The installation joint's room: the hole grown by its width round the frame's depth (decision 1284).
                if (side == 0 && _gap is { Width: > 0 } gp)
                {
                    var below = _spec.IsDoor ? 0 : gp.Width;
                    if (Box(-W / 2 - gp.Width, W / 2 + gp.Width, _yFI, _yFE, -below, H + gp.Width, "opening") is { } jb) yield return (Reach(below, gp.Width), jb);
                }
                // What a layer under the sill takes out of the wall, out past the face.
                var depth = 0.0;
                foreach (var (_, t) in round.Under) depth = Math.Max(depth, t);
                if (depth > 0 && UnderProfile(side, depth, 0.05) is { } profile && Swept(-W / 2, W / 2, profile, "opening") is { } cut)
                    yield return (Reach(-profile.Min(q => q.Z), 0), cut);
            }
            if (SillInsideOn)
            {
                var sill = _d.SillInside!;
                var (x0, x1, yIn) = (-W / 2 - sill.Overhang, W / 2 + sill.Overhang, YInt - Math.Max(0, sill.Projection) - 0.05);
                var box = _arc == null ? Box(x0, x1, yIn, _yFI, -sill.Thickness, 0, "opening") : Between(x0, x1, _yFI, yIn, -sill.Thickness, 0, "opening");
                if (box != null) yield return (Reach(sill.Thickness, 0), box);
            }
            if (SillOutsideOn)
            {
                var sill = _d.SillOutside!;
                var (x0, x1) = (-W / 2 - sill.Overhang, W / 2 + sill.Overhang);
                var box = _arc == null ? Swept(x0, x1, OutsideSillProfile(sill, 0.05, true), "opening") : SweptArc(x0, x1, back => OutsideSillProfile(sill, 0.05, true, back), "opening");
                // On a curved wall the frame stands flat while the facade bends: its face is at another depth at each end, the deepest drop counted.
                var back = _arc == null ? _yFE : Math.Min(_yFE, Math.Min(BackAt(S(x0)), BackAt(S(x1))));
                if (box != null) yield return (Reach(sill.Thickness + (YExt + sill.Projection + 0.05 - back) * Math.Tan(Math.Clamp(sill.Slope, 0, 45) * Math.PI / 180), 0), box);
            }

            // Round the fill (its opening may be the file's, larger: Openings.HoleWidthKey).
            Placed Reach(double below, double above) => _placed with { Sill = _placed.FillSill - below, Height = H + below + above, FillOffset = 0 };
        }

        Placed _placed;
        public Dressing WithPlaced(Placed p) { _placed = p; return this; }
    }

    /// <summary>A shaped opening's surround on the facade: a band <paramref name="w"/> wide round its outline (the jambs and the head; a round window's whole ring), from y0 to y1.</summary>
    public static JoineryBox SurroundOutline(JoinerySpec s, double w, double y0, double y1)
    {
        if (JoineryShapes.Ringed(s)) return JoineryShapes.Prism("surround", JoineryShapes.Outline(s, -w), y0, y1) with { Holes = [JoineryShapes.Outline(s, 0)] };
        var half = s.Width / 2;
        List<Vec2> pts = [new(half + w, 0), .. JoineryShapes.Outline(s, -w, 0).Skip(1).SkipLast(1), new(-half - w, 0), new(-half, 0), .. JoineryShapes.Outline(s, 0, 0).Skip(1).SkipLast(1).Reverse(), new(half, 0)];
        return JoineryShapes.Prism("surround", pts, y0, y1);
    }

    /// <summary>The details' measures for the schedules and quantities: the reveal's finished area each side, the sills' lengths, the surround's face, the threshold's length.</summary>
    public static IEnumerable<(string Name, double Value, string Unit)> DetailQuantities(IModelView m, Entity fill)
    {
        if (SpecOf(m, fill.Id) is not { } spec || OpeningOf(m, fill.Id) is not { } opening || WallOf(m, opening.Id) is not { } wall) yield break;
        var p = Place(m, opening);
        var f = FrameOf(m, wall, p.Along);
        // A bay, bow or box window's own measures (report #60).
        if (BayWindows.Projecting(spec)) foreach (var q in BayWindows.Quantities(spec, f.YMax - f.YMin)) yield return q;
        // A curved wall's (forum topic 288): the reveal's faces as they stand, the lengths along the arc.
        var arc = PathCurve.Of(wall).IsArc ? new Dressing(m, wall, f, p, spec, fill.Bool("flipHand") ? -1 : 1, fill.Bool("flipSide") ? -1 : 1, BayWindows.Projecting(spec)) : null;
        var fillParts = FillGeometry(fill, m)?.Parts ?? [];
        // A closure's pieces by material (decision 1285): each material's volume round the opening (the render, the EPS, the foam…),
        // and their sum; only with a closure, so the details of every other door and window stay as they were.
        if (OpeningClosures.Of(m, fill, wall, spec.Details?.Reveal ?? new JoineryReveal()) != null || OpeningClosures.EdgesOf(m, fill).Any(e => e != null))
        {
            var pieces = fillParts.Where(x => x.Key?.StartsWith("reveal", StringComparison.Ordinal) == true).ToList();
            foreach (var g in pieces.GroupBy(x => x.Material).OrderBy(g => g.Key is { } id ? m.Get(id)?.Name : null, StringComparer.Ordinal))
                yield return ($"RevealVolume {(g.Key is { } id && m.Get(id) is { } mat ? mat.Name : "(no material)")}", g.Sum(x => Measure.Volume(x.Solid)), "VOLUME");
            if (pieces.Count > 0) yield return ("RevealVolume", pieces.Sum(x => Measure.Volume(x.Solid)), "VOLUME");
        }
        foreach (var part in fillParts.Where(x => x.Key != null && (x.Key.StartsWith("reveal", StringComparison.Ordinal) || x.Key.StartsWith("sill", StringComparison.Ordinal) || x.Key is "surround" or "threshold" or "shutters" or "grille" or "windowbox" or "canopy")))
        {
            var (w, h, t) = (spec.Width, spec.Height, f.YMax - f.YMin);
            var d = spec.Details ?? new JoineryDetails();
            switch (part.Key)
            {
                case "reveal:outside": yield return ("RevealAreaOutside", arc?.RevealArea(true) ?? (2 * h + w) * Math.Max(0, t / 2 - (spec.Frame.Offset + spec.Frame.Depth / 2)), "AREA"); break;
                // The installation joint's length all round the frame (decision 1284), for the foam or the tape.
                case "reveal:joint": yield return ("InstallationJointLength", 2 * h + w + (spec.IsDoor ? 0 : w), "LENGTH"); break;
                case "reveal:inside": yield return ("RevealAreaInside", arc?.RevealArea(false) ?? (2 * h + w) * Math.Max(0, (spec.Frame.Offset - spec.Frame.Depth / 2) + t / 2), "AREA"); break;
                // Along the face it is laid on.
                case "sill:inside": { var l = w + 2 * (d.SillInside?.Overhang ?? 0); yield return ("SillInsideLength", arc?.AlongArc(l, arc.YIntFace) ?? l, "LENGTH"); break; }
                case "sill:outside": { var l = w + 2 * (d.SillOutside?.Overhang ?? 0); yield return ("SillOutsideLength", arc?.AlongArc(l, arc.YExtFace) ?? l, "LENGTH"); break; }
                case "surround":
                {
                    var sw = d.Surround?.Width ?? 0;
                    var withSill = d.Surround?.Sill == true && !spec.IsDoor;
                    var area = (w + 2 * sw) * (h + sw + (withSill ? sw : 0)) - w * h;
                    yield return ("SurroundArea", arc?.AlongArc(area, arc.YExtFace) ?? area, "AREA");
                    break;
                }
                case "threshold":
                {
                    var (ty0, ty1) = d.Threshold is { } th ? th.Across(spec, t) : (0, 0);
                    yield return ("ThresholdLength", arc?.AlongArc(w, (ty0 + ty1) / 2) ?? w, "LENGTH");
                    break;
                }
                case "shutters": yield return ("ShutterArea", (w + 2 * (d.Shutters?.Overlap ?? 0)) * (d.Shutters?.Height ?? h), "AREA"); break;
                case "grille":
                {
                    var lap = d.Grille?.Side is "outside" or "inside" ? d.Grille.Overlap : 0;
                    yield return ("GrilleArea", (w + 2 * lap) * (h + 2 * lap), "AREA");
                    break;
                }
                case "windowbox": yield return ("WindowBoxLength", d.WindowBox?.Width ?? w, "LENGTH"); break;
                case "canopy": yield return ("CanopyArea", (w + 2 * (d.Canopy?.Overhang ?? 0)) * (d.Canopy?.Projection ?? 0), "AREA"); break;
            }
        }
    }

    internal static Solid? Box(JoineryBox b, Func<double, double, double, Vec3> map)
    {
        // A leaf's or sash's part shown open (GitHub #199): the closed part, every point turned about the hinge.
        if (b.Opened is { } turn)
            return Box(turn.Closed, (x, y, z) => { var q = turn.At(x, y); return map(q.X, q.Y, z); });
        // A library profile's real outline along the member (decision 417), through the box from end to end.
        if (b.Member is { } member)
        {
            Vec3 At(Vec2 q)
            {
                var (across, y) = member.On(b, q);
                return member.Upright ? map(across, y, b.Min.Z) : map(b.Min.X, y, across);
            }
            var sweep = member.Upright ? map(0, 0, b.Max.Z) - map(0, 0, b.Min.Z) : map(b.Max.X, 0, 0) - map(b.Min.X, 0, 0);
            return Prism.Extrude(member.Outline.Outer.Select(At).ToList(), member.Outline.Holes.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList(), sweep, b.Role);
        }
        // An outline (an arch, a slanting bar): its points mapped at the near face, swept to the far one.
        if (b.Profile is { Count: >= 3 } outline)
        {
            var d = map(0, b.Max.Y, 0) - map(0, b.Min.Y, 0);
            var holes = b.Holes?.Select(h => (IReadOnlyList<Vec3>)h.Select(q => map(q.X, b.Min.Y, q.Y)).ToList()).ToList();
            return Prism.Extrude(outline.Select(q => map(q.X, b.Min.Y, q.Y)).ToList(), holes, d, b.Role);
        }
        Vec3[] c =
        [
            map(b.Min.X, b.Min.Y, b.Min.Z), map(b.Max.X, b.Min.Y, b.Min.Z), map(b.Max.X, b.Max.Y, b.Min.Z), map(b.Min.X, b.Max.Y, b.Min.Z),
            map(b.Min.X, b.Min.Y, b.Max.Z), map(b.Max.X, b.Min.Y, b.Max.Z), map(b.Max.X, b.Max.Y, b.Max.Z), map(b.Min.X, b.Max.Y, b.Max.Z),
        ];
        // A mirror turns the box inside out; the footprint is taken counter-clockwise again.
        var footprint = new[] { c[0], c[1], c[2], c[3] }.Select(v => v.Xy).ToList();
        if (Polygon2.SignedArea(footprint) < 0) footprint.Reverse();
        return Prism.ExtrudeFootprint(footprint, c[0].Z, c[4].Z - c[0].Z, b.Role);
    }

    /// <summary>Several closed shells as one solid (their faces side by side).</summary>
    public static Solid Combine(IReadOnlyList<Solid> solids, string? tag)
    {
        if (solids.Count == 1) return solids[0];
        var vertices = new List<Vec3>();
        var faces = new List<Face>();
        foreach (var s in solids)
        {
            var at = vertices.Count;
            vertices.AddRange(s.Vertices);
            foreach (var f in s.Faces)
            {
                var holes = new int[f.Holes.Length][];
                for (int h = 0; h < holes.Length; h++) holes[h] = Shift(f.Holes[h], at);
                faces.Add(f with { Outer = Shift(f.Outer, at), Holes = holes });
            }
        }
        return new Solid([.. vertices], [.. faces], tag);
    }

    static int[] Shift(int[] loop, int by)
    {
        var o = new int[loop.Length];
        for (int i = 0; i < loop.Length; i++) o[i] = loop[i] + by;
        return o;
    }

    /// <summary>
    /// The dressings' outlines in plan, in the type's frame: each piece's footprint (its boxes' bounds per leaf or
    /// frame side), "heavy" where it spans the cut height <paramref name="cutZ"/> (over the opening's bottom), "symbol" below, "overhead" above.
    /// </summary>
    public static IEnumerable<(string Kind, double X0, double X1, double Y0, double Y1)> DressingPlan(JoinerySpec spec, double thickness, double cutZ)
    {
        foreach (var piece in WindowDressings.Pieces(spec, WindowDressings.Of(spec, thickness)))
        {
            var boxes = piece.Boxes.Select(b => (b.Min.X, b.Max.X, b.Min.Y, b.Max.Y, b.Min.Z, b.Max.Z)).ToList();
            if (piece.Swept is { } sw) boxes.Add((sw.X0, sw.X1, sw.Profile.Min(q => q.Y), sw.Profile.Max(q => q.Y), sw.Profile.Min(q => q.Z), sw.Profile.Max(q => q.Z)));
            if (boxes.Count == 0) continue;
            // One outline per run of boxes side by side along the wall (a leaf, a frame side), so open leaves stay apart.
            foreach (var g in Runs(boxes))
            {
                var (z0, z1) = (g.Min(b => b.Item5), g.Max(b => b.Item6));
                var kind = z0 <= cutZ && z1 >= cutZ ? "heavy" : z1 < cutZ ? "symbol" : "overhead";
                yield return (kind, g.Min(b => b.Item1), g.Max(b => b.Item2), g.Min(b => b.Item3), g.Max(b => b.Item4));
            }
        }

        static List<List<(double, double, double, double, double, double)>> Runs(List<(double, double, double, double, double, double)> boxes)
        {
            var runs = new List<List<(double, double, double, double, double, double)>>();
            foreach (var b in boxes.OrderBy(b => b.Item1))
            {
                var last = runs.LastOrDefault();
                if (last != null && b.Item1 <= last.Max(x => x.Item2) + 0.02) last.Add(b);
                else runs.Add([b]);
            }
            return runs;
        }
    }

    /// <summary>
    /// The plan symbol: the jambs across the wall, then the symbol engine's plan
    /// (<see cref="JoinerySymbols.Plan"/>: the frame cut, the glass, a door's
    /// leaves open at 90° with their arcs), in the wall's frame, mirrored with
    /// the occurrence.
    /// </summary>
    static List<PlanItem> Symbol(IModelView m, JoinerySpec spec, WallFrame f, Placed p, int sx, int sy, bool dressed, string windowSwing, string openMode, double cutOverSill)
    {
        var o = new List<PlanItem>();
        Vec2 P(double x, double y) => f.Start + f.Dir * (p.Along + sx * x) + f.Left * (f.Centre - sy * y);
        double half = spec.Width / 2, depth = f.YMax - f.YMin;
        // Where a click in plan picks it: the opening across the wall (not drawn).
        o.Add(new PlanItem("hit", true, [P(-half, -depth / 2), P(half, -depth / 2), P(half, depth / 2), P(-half, depth / 2)]));
        // A corner window's post (forum topic 677), cut where the plan's cut crosses it.
        if (p.Fill != null && CornerWindows.PostPlan(p.Fill, f, cutOverSill, spec.Height) is { } post) o.Add(post);
        // The jambs across the wall: a door's. A window's are left to the wall's cut, which draws its reveals (Akani, forum chat
        // 18.12.2026: a thin line across the whole wall at the hole's edge ran through the reveal's recess beside the frame).
        if (spec.IsDoor)
        {
            o.Add(new PlanItem("symbol", false, [P(-half, -depth / 2), P(-half, depth / 2)]));
            o.Add(new PlanItem("symbol", false, [P(half, -depth / 2), P(half, depth / 2)]));
        }
        // The symbol engine's plan (docs/simboluri-tamplarie.md): the frame cut, the glass, a door's leaves and their arcs; once
        // for each level a view may draw it at (decision 405: LOD 100 the opening and its swing, 200 simplified, 300 and up whole).
        // A level the type gives a symbol of the user's draws that one instead (decision 943), mirrored with the element.
        // A window's plain sill boards (the built-in symbol's outlines at LOD 300) keep the view's level where the scale draws the
        // window simpler (Akani, forum chat 18.12.2026), as the detailed sills below do.
        var boardsKeep = !spec.IsDoor && !BayWindows.Projecting(spec);
        foreach (var level in new[] { PlanDetail.Coarse, PlanDetail.Medium, PlanDetail.Fine })
        {
            var (strokes, chosen) = JoineryTaxonomy.PlanAt(m, spec, level, () => JoinerySymbols.Plan(spec, level: level, windowSwing: windowSwing, sill: p.FillSill, openMode: openMode, sillsApart: dressed));
            var builtin = chosen?.Symbol == null;
            foreach (var st in strokes)
                o.Add(new PlanItem(st.Weight == "cut" ? "heavy" : st.Dashed ? "dashed" : "symbol", st.Closed, st.Pts.Select(q => P(q.X, q.Y)).ToList(), level, level)
                    { KeepsLevel = boardsKeep && builtin && level == PlanDetail.Fine && st.Weight == "outline" });
        }
        // A door's threshold seen under the cut, when its type asks for it (forum topic 204): at LOD 200 and up.
        foreach (var st in JoinerySymbols.ThresholdPlan(spec, depth))
            o.Add(new PlanItem("symbol", true, st.Pts.Select(q => P(q.X, q.Y)).ToList(), PlanDetail.Medium));
        // The sills seen under the cut where the body has them (GitHub issue #153): the detailed ones at LOD 300 and up (the plain
        // boards the symbol engine draws there), from LOD 200 with the boards too when the type asks for it.
        if (dressed)
        {
            foreach (var st in JoinerySymbols.SillsPlan(spec, depth))
                o.Add(new PlanItem("symbol", true, st.Pts.Select(q => P(q.X, q.Y)).ToList(), PlanDetail.Fine) { KeepsLevel = true });
            if (spec.SillsInPlan == true)
                foreach (var st in JoinerySymbols.SillsPlan(spec, depth, boards: true))
                    o.Add(new PlanItem("symbol", true, st.Pts.Select(q => P(q.X, q.Y)).ToList(), PlanDetail.Medium, PlanDetail.Medium));
        }
        // The dressings seen in plan: what crosses the cut (shutters, a grille) cut, a window box below it seen, a canopy above it overhead.
        if (dressed)
            foreach (var (kind, x0, x1, y0, y1) in DressingPlan(spec, depth, cutOverSill))
            o.Add(new PlanItem(kind, true, [P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)], PlanDetail.Fine) { KeepsLevel = true });
        return o;
    }
}

/// <summary>The default door and window types a project starts with.</summary>
public static class JoinerySpecs
{
    public static JoinerySpec Door => JoinerySpec.DefaultDoor("Door 900×2100");
    public static JoinerySpec Window => JoinerySpec.DefaultWindow("Window 1200×1500");

    /// <summary>
    /// A double door (decision 466): two leaves of 700, no mullion between them, a rebated meeting, the right leaf active (seen
    /// from the side it is pushed open from, the leaf most used in Romania and the rest of Europe), flush bolts on the left one.
    /// </summary>
    public static JoinerySpec DoubleDoor => JoinerySpec.DefaultDoor("Double door 1500×2100") with
    {
        Mark = "DD", Width = 1.5, Columns = [1, 1], Panels = [new(0, 0, "swing-left"), new(1, 0, "swing-right")], Mullions = [0], Meeting = new JoineryMeeting(),
    };

    /// <summary>
    /// A frameless glass door on a floor spring (topic #28): one 1000 × 2100 leaf of 12 mm toughened glass, double acting, the
    /// spring the lightest that carries it, the pivot 55 mm in, a top patch fitting and a bottom one, held open at 90°.
    /// </summary>
    /// <summary>
    /// A garage door's frame: a steel angle 40 mm on the face, 80 mm deep, hung behind the opening (its inner face on the wall's
    /// interior face, decision 530), no threshold; steel grey, a white curtain.
    /// </summary>
    static JoinerySpec Garage(string name, string mark, double width, double height, string op, JoineryGarage garage) => JoinerySpec.DefaultDoor(name) with
    {
        Mark = mark, Width = width, Height = height, Columns = [1], Rows = [1], Panels = [new(0, 0, op)], Threshold = 0, IsExternal = true,
        Frame = new JoineryFrame(0.08, 0.04, 0.06, 0.06, 0), Colors = new JoineryColors("#8c9096", "#9cc8e8", "#e9e9e6"),
        Position = new JoineryPosition("interior", 0), Hardware = new JoineryHardware("lever"), Garage = garage,
    };

    /// <summary>A sectional overhead garage door (topic #48: a steel sectional panel lift door), 2400 × 2100 as Australia's standard size; ribbed panels, a standard track.</summary>
    public static JoinerySpec SectionalGarageDoor => Garage("Sectional garage door 2400×2100", "GD", 2.4, 2.1, "sectional-overhead", new JoineryGarage());

    /// <summary>A roller garage door, 2400 × 2100, its roll box inside.</summary>
    public static JoinerySpec RollerGarageDoor => Garage("Roller garage door 2400×2100", "GD", 2.4, 2.1, "roller", new JoineryGarage(Finish: "flat"));

    /// <summary>An up-and-over (tilting) garage door, 2500 × 2125 as Europe's common size; canopy, vertical ribs.</summary>
    public static JoinerySpec UpAndOverGarageDoor => Garage("Up-and-over garage door 2500×2125", "GD", 2.5, 2.125, "up-and-over", new JoineryGarage());

    /// <summary>A side-sliding sectional garage door, 2500 × 2125, running to the left.</summary>
    public static JoinerySpec SideSlidingGarageDoor => Garage("Side-sliding garage door 2500×2125", "GD", 2.5, 2.125, "sectional-side-left", new JoineryGarage(Finish: "v-groove"));

    /// <summary>Side-hinged garage doors: a pair of leaves, 2400 × 2100, meeting rebated, no mullion (a double door the size of a garage's).</summary>
    public static JoinerySpec SideHingedGarageDoors => DoubleDoor with
    {
        Name = "Side-hinged garage doors 2400×2100", Mark = "GD", Width = 2.4, Height = 2.1, Threshold = 0, IsExternal = true,
        Frame = new JoineryFrame(0.09, 0.06, 0.06, 0.06, 0), Sash = new JoinerySash(0.1, 0.06, 0.045, 0.024),
    };

    /// <summary>
    /// A balcony door and window in one frame (forum topic 34): a glazed leaf full height on the left, beside it a tilt-and-turn
    /// sash over an opaque panel (the parapet) with the window boards on the transom over it; PVC, 4-16-4 glass. One door, one mark.
    /// </summary>
    public static JoinerySpec BalconyDoorWindow
    {
        get
        {
            var (frame, sash, profile) = Joinery.ProfileSystems["pvc"];
            return JoinerySpec.DefaultDoor("Balcony door + window 1600×2200") with
            {
                Mark = "DW", Width = 1.6, Height = 2.2, Columns = [0.85, 0.75], Rows = [0.85, 1.3], IsExternal = true, Threshold = 0.02,
                Frame = frame, Sash = sash with { Glazing = "4-16-4" }, Profile = profile, Board = new JoineryBoard(0.2, 0.05),
                Panels = [new(0, 0, "swing-left", RowSpan: 2, Infill: "glass"), new(1, 0, "fixed", Infill: "solid"), new(1, 1, "tilt-turn-right")],
                Colors = new JoineryColors("#f2f2f2", "#9cc8e8", "#f2f2f2"), ThermalTransmittance = 1.1,
            };
        }
    }

    /// <summary>An entrance door with a glazed sidelight each side and a fixed transom light over all three (forum topic 34).</summary>
    public static JoinerySpec DoorWithSidelights => JoinerySpec.DefaultDoor("Door with sidelights and transom 1900×2500") with
    {
        Mark = "DS", Width = 1.9, Height = 2.5, Columns = [0.4, 1.0, 0.4], Rows = [2.1, 0.35], IsExternal = true,
        Sash = new JoinerySash(0.1, 0.06, 0.06, 0.024, "4-16-4"),
        Panels = [new(0, 0, "fixed"), new(1, 0, "swing-left"), new(2, 0, "fixed"), new(0, 1, "fixed", ColSpan: 3)],
    };

    /// <summary>
    /// A lift-and-slide (HS) portal (forum topic 34): a fixed pane on the outer track and a glazed leaf on the inner one running over
    /// it, a flush threshold, the long handle on the leaf's stile; a deep aluminium frame, 4-16-4 glass.
    /// </summary>
    public static JoinerySpec LiftSlidePortal => JoinerySpec.DefaultDoor("Lift-and-slide portal 3000×2200") with
    {
        Mark = "HS", Width = 3.0, Height = 2.2, Columns = [1, 1], Rows = [1], IsExternal = true, Threshold = 0,
        Frame = new JoineryFrame(0.16, 0.07, 0.08, 0.08, 0), Sash = new JoinerySash(0.09, 0.07, 0.07, 0.024, "4-16-4"),
        Panels = [new(0, 0, "fixed"), new(1, 0, "lift-slide-left")], Colors = new JoineryColors("#5c6066", "#9cc8e8", "#5c6066"),
        ThermalTransmittance = 1.2,
    };

    /// <summary>A French window (forum topic 34): two side-hung sashes to the floor, the left one tilting too, no window boards; its swings show in plan.</summary>
    public static JoinerySpec FrenchWindow
    {
        get
        {
            var (frame, sash, profile) = Joinery.ProfileSystems["pvc"];
            return JoinerySpec.DefaultWindow("French window 1400×2200") with
            {
                Mark = "FW", Width = 1.4, Height = 2.2, SillHeight = 0, Columns = [1, 1], Rows = [1], Board = new JoineryBoard(0, 0),
                Frame = frame, Sash = sash with { Glazing = "4-16-4" }, Profile = profile,
                Panels = [new(0, 0, "tilt-turn-left"), new(1, 0, "side-right")],
            };
        }
    }

    /// <summary>
    /// A louvred (jalousie) window (forum topic 408, decision 1569): one bank of glass blades 152 mm wide, lapping 12 mm, in an aluminium
    /// frame, 600 × 1200, shown closed, opening to 85°; indicative, as makers' catalogues give them.
    /// </summary>
    public static JoinerySpec LouvreWindow => Louvred("Louvred window 600×1200", 0.6, 1.2, new JoineryLouvre());

    /// <summary>A louvred window with aluminium blades (forum topic 408): 900 × 1200, blades 152 mm lapping 12 mm, shown open at 45°; indicative.</summary>
    public static JoinerySpec AluminiumLouvreWindow => Louvred("Aluminium louvred window 900×1200", 0.9, 1.2, new JoineryLouvre(Blade: "aluminium", Angle: 45));

    static JoinerySpec Louvred(string name, double width, double height, JoineryLouvre louvre)
    {
        var (frame, sash, _) = Joinery.ProfileSystems["aluminium"];
        return JoinerySpec.DefaultWindow(name) with
        {
            Mark = "LW", Width = width, Height = height, Columns = [1], Rows = [1], Frame = frame, Sash = sash,
            Panels = [new(0, 0, "louvre")], Louvre = louvre, Colors = new JoineryColors("#c9ccd0", "#9cc8e8", "#c8a27a"),
        };
    }

    public static JoinerySpec FloorSpringDoor =>JoinerySpec.DefaultDoor("Frameless door on floor spring 1000×2100") with
    {
        Mark = "GD", Width = 1.0, Columns = [1], Rows = [1], Panels = [new(0, 0, "double-acting-left")], Threshold = 0, Style = "frameless-glass",
        Frameless = new JoineryFrameless("floor-spring", HoldOpen: 90),
    };
}
