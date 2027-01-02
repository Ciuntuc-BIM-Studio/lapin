using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/*
 * Corner windows (forum topic 677, docs/plan-corner-windows.md): one window wrapping the corner where two walls meet in an L,
 * cutting both walls. IFC fills one opening with one window (IfcRelFillsElement, FillsVoids [0:1]) and voids one element with one
 * opening (IfcRelVoidsElement, VoidsElements [1:1]), so a window that cuts two walls is two IfcWindows, one leg in each wall, each
 * filling its wall's opening; Lapin holds them as one corner window: leg A (the primary, in the wall clicked) carries the corner's
 * values (both legs' widths from the outer corner, the post), leg B names it back. Both are ordinary windows of one type at their
 * own width, so the joinery engine builds each leg unchanged (frames, sashes, glass, profiles, plan symbols, copies in 3D).
 *
 * What is worked out on every command (Settle) and written on the legs: where each stands along its wall and how wide it is (from
 * the outer corner, the frames' places across the walls and the post), its side (the exterior to the outside of the L), the outer
 * corner's place on each wall (cornerAt, on the opening) and the post's box. A wall moved, re-typed or flipped moves the legs with
 * the corner; a corner that is no longer an L at a right angle refuses the command with its reason. Each leg's hole runs on to the
 * outer corner through the join (ThroughOpenings.Into gives that part, the corner reach, as a piece of the leg's own wall), so no
 * wall stays inside the window's box, in 3D, plans, sections, quantities and IFC (an opening element of its own voiding the wall).
 */
public static class CornerWindows
{
    /// <summary>On both legs' windows: <c>{leg: "A", other, legA, legB, post, postBox?}</c> on the primary, <c>{leg: "B", other}</c> on leg B.</summary>
    public const string Key = "corner";

    /// <summary>On each leg's opening: the outer corner's place along its wall (m from the wall's start), where its hole ends.</summary>
    public const string CornerAtKey = "cornerAt";

    /// <summary>Default legs (m, from the outer corner along the exterior faces).</summary>
    public const double DefaultLegA = 1.2, DefaultLegB = 0.9;

    /// <summary>How far the corner reach runs past the outer corner and into the leg's own hole, so the cuts overlap (m).</summary>
    const double Past = 0.02, Into = 0.001;

    /// <summary>How far from square the two walls may be (the cosine of their angle): about 0.6°.</summary>
    const double Square = 0.01;

    public static JsonObject? DataOf(Entity fill) => fill.Attrs[Key] as JsonObject;

    /// <summary>Whether a window is a leg of a corner window.</summary>
    public static bool IsLeg(Entity fill) => fill.Class == IfcClass.Window && DataOf(fill) is { } d && (string?)d["other"] is { Length: > 0 };

    /// <summary>Whether a window is a corner window's leg B (the one that names the primary back): left out of schedules and tags.</summary>
    public static bool IsLegB(Entity fill) => IsLeg(fill) && (string?)DataOf(fill)!["leg"] == "B";

    /// <summary>The corner window's primary leg (leg A) of a leg; null for a window that is not one.</summary>
    public static Entity? PrimaryOf(IModelView m, Entity fill)
    {
        if (!IsLeg(fill)) return null;
        if (!IsLegB(fill)) return fill;
        return m.Get((string)DataOf(fill)!["other"]!) is { } a && IsLeg(a) && !IsLegB(a) ? a : null;
    }

    /// <summary>The other leg of a leg, when it names this one back.</summary>
    public static Entity? OtherOf(IModelView m, Entity fill) =>
        IsLeg(fill) && m.Get((string)DataOf(fill)!["other"]!) is { } o && IsLeg(o) && (string?)DataOf(o)!["other"] == fill.Id ? o : null;

    /// <summary>The corner window's values, read on its primary.</summary>
    public readonly record struct Values(double LegA, double LegB, double Post, double Sill, double Height);

    /// <summary>One leg as the corner places it: its wall, where its window stands and how wide it is, the outer corner along its wall, its side.</summary>
    public sealed record Leg(Entity Wall, int End, double Along, double Width, double CornerAlong, bool FlipSide, double FrameIn, double FrameDepth)
    {
        /// <summary>+1 when the wall runs on from the corner towards its end (the corner at its start), −1 the other way.</summary>
        public int Away => End == 0 ? 1 : -1;
    }

    /// <summary>The two legs, the post (0: none) and its box in wall A (along from, along to, across from, across to).</summary>
    public sealed record Layout(Leg A, Leg B, double Post, double[]? PostBox, Vec2 OuterCorner);

    /// <summary>The window type a corner window takes, checked: a flat rectangular window with a frame.</summary>
    public static JoinerySpec TypeSpec(Entity type)
    {
        var spec = JoinerySpec.From(type.Attrs["spec"]) ?? throw new CommandException($"„{type.Name}” has no configuration.");
        if (spec.IsDoor || type.Class != IfcClass.WindowType) throw new CommandException("A corner window takes a window type.");
        if (BayWindows.Projecting(spec)) throw new CommandException($"„{type.Name}” projects from its wall (a bay window): a corner window takes a flat window type.");
        if (spec.Frameless != null) throw new CommandException($"„{type.Name}” is frameless glass: a corner window takes a framed window type.");
        if (JoineryShapes.Shaped(spec)) throw new CommandException($"„{type.Name}” is not a rectangle: a corner window takes a rectangular window type.");
        if (GarageDoors.Of(spec)) throw new CommandException("A corner window takes a window type.");
        return spec;
    }

    /// <summary>
    /// The L corner where <paramref name="wallA"/> and <paramref name="wallB"/> meet, and the two legs of a corner window of
    /// <paramref name="spec"/> there; refused with the reason when the walls do not meet in an L at a right angle, or the legs do not fit.
    /// </summary>
    public static Layout Solve(IModelView m, Entity wallA, Entity wallB, JoinerySpec spec, Values v, JoineryPosition? ownA = null, JoineryPosition? ownB = null)
    {
        if (wallA.Id == wallB.Id) throw new CommandException("A corner window needs two walls.");
        foreach (var w in new[] { wallA, wallB })
        {
            if (w.Class != IfcClass.Wall) throw new CommandException("A corner window goes where two walls meet.");
            if (PathCurve.Of(w).IsArc) throw new CommandException($"„{w.Name}” is curved: a corner window goes where two straight walls meet.");
            if (Walls.Section(m, w).Count == 0) throw new CommandException($"„{w.Name}” has no layers to cut.");
        }
        var join = Joins.Between(m, wallA.Id, wallB.Id) ?? throw new CommandException($"„{wallA.Name}” and „{wallB.Name}” are not joined: a corner window goes where two walls meet in an L.");
        string? Conn(Entity w) => (string?)join.Attrs?[join.Relating == w.Id ? "relatingConnection" : "relatedConnection"];
        var (ca, cb) = (Conn(wallA), Conn(wallB));
        if (ca is not ("ATSTART" or "ATEND") || cb is not ("ATSTART" or "ATEND"))
            throw new CommandException($"„{wallA.Name}” and „{wallB.Name}” meet in a T, not at a corner: a corner window goes where two walls end in an L.");
        var (dirA, dirB) = ((Walls.End(wallA) - Walls.Start(wallA)).Normalized(), (Walls.End(wallB) - Walls.Start(wallB)).Normalized());
        var cos = Vec2.Dot(dirA, dirB);
        if (Math.Abs(cos) > Square)
            throw new CommandException($"„{wallA.Name}” and „{wallB.Name}” meet at {Math.Acos(Math.Clamp(Math.Abs(cos), 0, 1)) * 180 / Math.PI:0.#}°: a corner window goes at a right-angled corner.");
        var (endA, endB) = (ca == "ATSTART" ? 0 : 1, cb == "ATSTART" ? 0 : 1);
        Vec2 Away(Vec2 dir, int end) => end == 0 ? dir : -dir;
        var (uA, uB) = (Away(dirA, endA), Away(dirB, endB));
        // Each wall's outer face: the one away from the other wall (the L's outside).
        (double Out, int Inward, bool Flip, double Half) Faces(Entity w, Vec2 dir, Vec2 otherAway)
        {
            var bands = Walls.Section(m, w);
            var (lo, hi) = (bands.Min(b => b.From), bands.Max(b => b.To));
            var side = Vec2.Dot(otherAway, dir.Perp) > 0 ? 1 : -1;
            // The other wall on its left: its outer face is its right one (YMin), the window's exterior there (not flipped).
            return (side > 0 ? lo : hi, side, side < 0, (hi - lo) / 2);
        }
        var fa = Faces(wallA, dirA, uB);
        var fb = Faces(wallB, dirB, uA);
        var (sa, sb) = (Walls.Start(wallA), Walls.Start(wallB));
        var (pa, pb) = (sa + dirA.Perp * fa.Out, sb + dirB.Perp * fb.Out);
        var t = Vec2.Cross(pb - pa, dirB) / Vec2.Cross(dirA, dirB);
        var o = pa + dirA * t;
        // Where each leg's frame stands in from its wall's outer face, and how deep it is.
        (double In, double Depth) Frame(Entity w, (double Out, int Inward, bool Flip, double Half) f, JoineryPosition? own)
        {
            var placed = spec.Positioned(m, w, own, f.Flip);
            return (f.Half - (placed.Frame.Offset + placed.Frame.Depth / 2), placed.Frame.Depth);
        }
        var (inA, depthA) = Frame(wallA, fa, ownA);
        var (inB, depthB) = Frame(wallB, fb, ownB);
        var post = v.Post;
        if (post < 0 || !double.IsFinite(post)) throw new CommandException("A corner post's size is 0 (none) or more.");
        if (post > 1e-9 && post < Math.Max(depthA, depthB) - 1e-9)
            throw new CommandException($"A corner post is at least as deep as the frames ({Math.Max(depthA, depthB) * 1000:0} mm): {post * 1000:0} mm is less.");
        // From the outer corner along each wall, where its leg's window starts: against the post, else leg A running on to leg B's
        // frame face and leg B stopping against leg A's frame (the frames meet at the corner).
        var startA = post > 1e-9 ? inB + post : inB;
        var startB = post > 1e-9 ? inA + post : inA + depthA;
        Leg Make(Entity w, int end, Vec2 dir, Vec2 u, double leg, double from, (double Out, int Inward, bool Flip, double Half) f, double frameIn, double depth, string which)
        {
            var width = leg - from;
            if (!(leg > 0) || !double.IsFinite(leg)) throw new CommandException($"Leg {which} needs a width.");
            if (width < 0.2) throw new CommandException($"Leg {which}, {leg * 1000:0} mm from the outer corner, leaves its window {width * 1000:0} mm wide: at least {(from + 0.2) * 1000:0} mm.");
            if (Joinery.Problem(spec with { Width = width, Height = v.Height }) is { } problem) throw new CommandException($"Leg {which}, {width * 1000:0} × {v.Height * 1000:0}: {problem}");
            var cornerAlong = Vec2.Dot(o - Walls.Start(w), dir);
            var sign = Vec2.Dot(u, dir) > 0 ? 1 : -1;
            var far = cornerAlong + sign * leg;
            var length = PathCurve.Of(w).Length;
            if (far < -1e-9 || far > length + 1e-9) throw new CommandException($"Leg {which}, {leg * 1000:0} mm, runs past the end of „{w.Name}”.");
            return new Leg(w, end, cornerAlong + sign * (leg + from) / 2, width, cornerAlong, f.Flip, frameIn, depth);
        }
        var a = Make(wallA, endA, dirA, uA, v.LegA, startA, fa, inA, depthA, "A");
        var b = Make(wallB, endB, dirB, uB, v.LegB, startB, fb, inB, depthB, "B");
        foreach (var (w, leg) in new[] { (wallA, a), (wallB, b) })
        {
            var h = Walls.HeightOf(m, w);
            if (v.Sill < -1e-9 || v.Sill + v.Height > h + 1e-9) throw new CommandException($"The corner window, {v.Height * 1000:0} mm high from {v.Sill * 1000:0} mm, does not fit in the height of „{w.Name}” ({h * 1000:0} mm).");
        }
        double[]? box = null;
        if (post > 1e-9)
        {
            // In wall A: along it from the corner past leg B's frame face, across it from its outer face in to leg A's frame face.
            var sign = Vec2.Dot(uA, dirA) > 0 ? 1 : -1;
            var (x0, x1) = (a.CornerAlong + sign * inB, a.CornerAlong + sign * (inB + post));
            var (y0, y1) = (fa.Out + fa.Inward * inA, fa.Out + fa.Inward * (inA + post));
            box = [Math.Min(x0, x1), Math.Max(x0, x1), Math.Min(y0, y1), Math.Max(y0, y1)];
        }
        return new Layout(a, b, post, box, o);
    }

    /// <summary>The corner window's values from its primary and its opening.</summary>
    public static Values ValuesOf(IModelView m, Entity primary)
    {
        var d = DataOf(primary)!;
        var spec = m.RelatingOf(primary.Id, IfcClass.RelDefinesByType) is { } type ? JoinerySpec.From(type.Attrs["spec"]) : null;
        var opening = Openings.OpeningOf(m, primary.Id);
        var height = primary.NumOrNull(Openings.OwnHeightKey) ?? spec?.Height ?? 1.5;
        var sill = opening == null ? 0 : opening.Num("sill") + (OpeningSills.FromFinished(opening) ? OpeningSills.BaseOf(m, opening) : 0);
        return new Values(Json.Number(d["legA"]) ?? DefaultLegA, Json.Number(d["legB"]) ?? DefaultLegB, Json.Number(d["post"]) ?? 0, sill, height);
    }

    /// <summary>The corner window's layout now, from its legs as they stand (null, and why, when it cannot be worked out).</summary>
    public static Layout? LayoutOf(IModelView m, Entity primary, out string? problem)
    {
        problem = null;
        try { return Resolve(m, primary, ValuesOf(m, primary)); }
        catch (CommandException e) { problem = e.Message; return null; }
    }

    static Layout Resolve(IModelView m, Entity primary, Values v)
    {
        var other = OtherOf(m, primary) ?? throw new CommandException($"„{primary.Name}” has lost its other leg.");
        var (oa, ob) = (Openings.OpeningOf(m, primary.Id), Openings.OpeningOf(m, other.Id));
        var (wa, wb) = (oa == null ? null : Openings.WallOf(m, oa.Id), ob == null ? null : Openings.WallOf(m, ob.Id));
        if (wa == null || wb == null) throw new CommandException($"„{primary.Name}”: a corner window's legs stand in walls.");
        var type = m.RelatingOf(primary.Id, IfcClass.RelDefinesByType) ?? throw new CommandException($"„{primary.Name}” has no type.");
        return Solve(m, wa, wb, TypeSpec(type), v, JoineryPosition.From_(primary.Attrs["position"]), JoineryPosition.From_(other.Attrs["position"]));
    }

    // ------------------------------------------------------------ commands

    /// <summary>
    /// The L corner nearest <paramref name="at"/> (its joint within <paramref name="reach"/>): its two walls, the one whose axis the
    /// point lies nearer first (leg A goes in it).
    /// </summary>
    public static (Entity A, Entity B)? CornerNear(IModelView m, Vec2 at, double reach = 1.5)
    {
        (Entity, Entity)? best = null;
        var bestD = double.MaxValue;
        foreach (var r in m.OfClass(IfcClass.Wall).SelectMany(w => Joins.Of(m, w.Id).Where(r => r.Relating == w.Id)))
        {
            if ((string?)r.Attrs?["kind"] != "L" || r.Related.Count == 0 || m.Get(r.Relating) is not { Class: IfcClass.Wall } a || m.Get(r.Related[0]) is not { Class: IfcClass.Wall } b) continue;
            var ca = (string?)r.Attrs?["relatingConnection"] == "ATSTART" ? Walls.Start(a) : Walls.End(a);
            var d = (ca - at).Length;
            if (d > reach || d >= bestD) continue;
            bestD = d;
            static double Off(Entity w, Vec2 p)
            {
                var (s, e) = (Walls.Start(w), Walls.End(w));
                var dir = (e - s).Normalized();
                var t = Math.Clamp(Vec2.Dot(p - s, dir), 0, (e - s).Length);
                return (s + dir * t - p).Length;
            }
            best = Off(a, at) <= Off(b, at) ? (a, b) : (b, a);
        }
        return best;
    }

    /// <summary>
    /// A corner window at the L corner of two walls: leg A in <paramref name="wallA"/>, leg B in <paramref name="wallB"/>, of one window
    /// type, each its own IfcWindow filling its own opening; one undo step (the caller's). Returns leg A's window.
    /// </summary>
    public static (Entity A, Entity B) Add(IEdit edit, Entity wallA, Entity wallB, Entity type, Values v, string? sillFrom)
    {
        var m = edit.Model;
        var spec = TypeSpec(type);
        var layout = Solve(m, wallA, wallB, spec, v);
        foreach (var (w, leg, name) in new[] { (wallA, layout.A, "A"), (wallB, layout.B, "B") }) CheckClear(m, w, leg, v, null, name);
        var cls = IfcClass.Window;
        var marks = Numbering.Next(m.OfClass(cls));
        var name0 = $"{spec.Mark}{marks}";
        var (idA, idB) = (edit.NewId(), edit.NewId());
        Entity Place(Entity w, Leg leg, string id, string other, JsonObject data, string name)
        {
            var oAttrs = new JsonObject { ["along"] = leg.Along, ["sill"] = v.Sill, [CornerAtKey] = leg.CornerAlong };
            var finished = sillFrom == OpeningSills.Finished;
            if (finished) oAttrs["sill"] = v.Sill - OpeningSills.FinishedFloor(m, w);
            OpeningSills.Write(oAttrs, sillFrom);
            var opening = new Entity(edit.NewId(), IfcClass.OpeningElement, "Opening", oAttrs, "OPENING");
            edit.Add(opening);
            edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelVoidsElement, w.Id, [opening.Id]));
            var attrs = new JsonObject
            {
                ["flipHand"] = false, ["flipSide"] = leg.FlipSide, [Openings.OwnWidthKey] = leg.Width, [Openings.OwnHeightKey] = v.Height, [Key] = data,
            };
            var fill = new Entity(id, cls, name, attrs, "WINDOW");
            edit.Add(fill);
            edit.AddRelation(new Relation(edit.NewId(), IfcClass.RelFillsElement, opening.Id, [fill.Id]));
            edit.Relate(IfcClass.RelDefinesByType, type.Id, fill.Id);
            if (Spatial.StoreyOf(m, w.Id) is { } storey) Spatial.Contain(edit, storey.Id, fill.Id);
            return fill;
        }
        var a = Place(wallA, layout.A, idA, idB, new JsonObject
        {
            ["leg"] = "A", ["other"] = idB, ["legA"] = v.LegA, ["legB"] = v.LegB, ["post"] = v.Post,
            ["postBox"] = layout.PostBox is { } pb ? new JsonArray([.. pb.Select(x => (JsonNode)x)]) : null,
        }, name0);
        var b = Place(wallB, layout.B, idB, idA, new JsonObject { ["leg"] = "B", ["other"] = idA }, name0);
        return (a, b);
    }

    /// <summary>
    /// A leg's box clear of its wall's other openings (and their corner reaches): its window and its reach to the corner.
    /// <paramref name="except"/>: the corner window's own openings.
    /// </summary>
    static void CheckClear(IModelView m, Entity wall, Leg leg, Values v, IReadOnlySet<string>? except, string which)
    {
        var (x0, x1) = Span(leg);
        foreach (var o in Openings.PlacedOn(m, wall.Id))
        {
            if (except?.Contains(o.Opening.Id) == true) continue;
            var across = Math.Min(x1, o.Along + o.Width / 2) - Math.Max(x0, o.Along - o.Width / 2) > 1e-9;
            var over = v.Sill < o.Sill + o.Height - 1e-9 && o.Sill < v.Sill + v.Height - 1e-9;
            if (across && over) throw new CommandException($"Leg {which} would overlap „{o.Fill?.Name ?? o.Opening.Name}” in „{wall.Name}”.");
        }
        foreach (var (o, _) in Reaches(m, wall))
        {
            if (except?.Contains(o.Opening.Id) == true) continue;
            if (Math.Min(x1, o.Along + o.Width / 2) - Math.Max(x0, o.Along - o.Width / 2) > 1e-9 && v.Sill < o.Sill + o.Height - 1e-9 && o.Sill < v.Sill + v.Height - 1e-9)
                throw new CommandException($"Leg {which} would overlap the corner window „{o.Fill?.Name}” in „{wall.Name}”.");
        }
    }

    /// <summary>A leg's whole hole along its wall: from the outer corner to its far jamb.</summary>
    static (double X0, double X1) Span(Leg leg)
    {
        var far = leg.Along + (leg.Along > leg.CornerAlong ? leg.Width / 2 : -leg.Width / 2);
        return (Math.Min(leg.CornerAlong, far), Math.Max(leg.CornerAlong, far));
    }

    /// <summary>A corner window's values changed (null: kept), both legs at once; refused when they no longer fit.</summary>
    public static void Update(IEdit edit, Entity anyLeg, double? legA, double? legB, double? post, double? sill, double? height)
    {
        var m = edit.Model;
        var primary = PrimaryOf(m, anyLeg) ?? throw new CommandException($"„{anyLeg.Name}” is not a corner window.");
        var v0 = ValuesOf(m, primary);
        var v = new Values(legA ?? v0.LegA, legB ?? v0.LegB, post ?? v0.Post, sill ?? v0.Sill, height ?? v0.Height);
        if (!(v.Height > 0)) throw new CommandException("A corner window needs a height.");
        var d = (JsonObject)DataOf(primary)!.DeepClone();
        d["legA"] = v.LegA;
        d["legB"] = v.LegB;
        d["post"] = v.Post;
        var attrs = primary.CloneAttrs();
        attrs[Key] = d;
        attrs[Openings.OwnHeightKey] = v.Height;
        edit.Replace(primary.With(attrs: attrs));
        if (sill != null)
            foreach (var leg in new[] { primary, OtherOf(m, primary) }.OfType<Entity>())
                if (Openings.OpeningOf(m, leg.Id) is { } opening)
                {
                    var oa = opening.CloneAttrs();
                    oa["sill"] = v.Sill - (OpeningSills.FromFinished(opening) ? OpeningSills.BaseOf(m, opening) : 0);
                    edit.Replace(opening.With(attrs: oa));
                }
        Settle(edit, edit.Model.Get(primary.Id)!, true);
    }

    /// <summary>
    /// A leg's width asked of it (its grip, its Properties' width, element.update): the leg's width from the outer corner is the
    /// window's asked width and the part of the leg the corner takes (the other leg's frame, the post).
    /// </summary>
    public static void SetLegWidth(IEdit edit, Entity leg, double width)
    {
        var m = edit.Model;
        var primary = PrimaryOf(m, leg) ?? throw new CommandException($"„{leg.Name}” is not a corner window.");
        var layout = Resolve(m, primary, ValuesOf(m, primary));
        var isA = leg.Id == primary.Id;
        var l = isA ? layout.A : layout.B;
        var from = (isA ? ValuesOf(m, primary).LegA : ValuesOf(m, primary).LegB) - l.Width;
        if (isA) Update(edit, leg, width + from, null, null, null, null);
        else Update(edit, leg, null, width + from, null, null, null);
    }

    /// <summary>
    /// Both legs placed as the corner has them now (after any command, in its step): each leg's place and width, its side, the outer
    /// corner on its wall, the post's box; the other leg's sill and height its primary's. Refused, with the reason, when the corner
    /// no longer takes it (the walls parted, no longer square, the legs past a wall's end or over another opening).
    /// </summary>
    public static void Settle(IEdit edit, Entity primary, bool check)
    {
        var m = edit.Model;
        var other = OtherOf(m, primary);
        if (other == null) return;
        var v = ValuesOf(m, primary);
        Layout layout;
        try { layout = Resolve(m, primary, v); }
        catch (CommandException e) { throw new CommandException($"„{primary.Name}” is a corner window: {e.Message}"); }
        var mine = new HashSet<string>([.. new[] { primary, other }.Select(x => Openings.OpeningOf(m, x.Id)?.Id).OfType<string>()]);
        if (check)
            foreach (var (leg, which) in new[] { (layout.A, "A"), (layout.B, "B") })
                try { CheckClear(m, leg.Wall, leg, v, mine, which); }
                catch (CommandException e) { throw new CommandException($"„{primary.Name}” is a corner window: {e.Message}"); }
        static bool Same(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b);
        void Write(Entity e, Action<JsonObject> change)
        {
            var attrs = e.CloneAttrs();
            change(attrs);
            if (!Same(attrs, e.Attrs)) edit.Replace(e.With(attrs: attrs));
        }
        static double R(double x) => Math.Round(x, 9);
        foreach (var (fill, leg) in new[] { (primary, layout.A), (other, layout.B) })
        {
            var f = m.Get(fill.Id)!;
            Write(f, a =>
            {
                a[Openings.OwnWidthKey] = R(leg.Width);
                a[Openings.OwnHeightKey] = R(v.Height);
                a["flipSide"] = leg.FlipSide;
                a["flipHand"] = false;
                if (fill.Id == primary.Id && a[Key] is JsonObject d)
                    d["postBox"] = layout.PostBox is { } pb ? new JsonArray([.. pb.Select(x => (JsonNode)R(x))]) : null;
            });
            if (Openings.OpeningOf(m, fill.Id) is { } opening)
                Write(opening, a =>
                {
                    a["along"] = R(leg.Along);
                    a[CornerAtKey] = R(leg.CornerAlong);
                    a["sill"] = R(v.Sill - (OpeningSills.FromFinished(opening) ? OpeningSills.BaseOf(m, opening) : 0));
                });
        }
    }

    // ------------------------------------------------------------ the walls' cuts

    /// <summary>
    /// The corner reaches in <paramref name="wall"/>: for each leg standing in it, the part of its hole from its window's corner-side
    /// edge on to the outer corner (a little past it, and a little into the window's own hole), at its sill and height, so the wall
    /// is cut through its whole thickness up to the corner; the join there with it.
    /// </summary>
    public static IEnumerable<(Openings.Placed Placed, Entity Host)> Reaches(IModelView m, Entity wall)
    {
        foreach (var opening in Openings.Of(m, wall.Id))
        {
            if (opening.NumOrNull(CornerAtKey) is not { } at || Openings.FillOf(m, opening.Id) is not { } fill || !IsLeg(fill)) continue;
            var p = Openings.Place(m, opening);
            if (!(p.Width > 0 && p.Height > 0)) continue;
            var toward = at >= p.Along ? 1 : -1;
            var edge = p.Along + toward * p.Width / 2;
            var (x0, x1) = (edge - toward * Into, at + toward * Past);
            yield return (p with { Along = (x0 + x1) / 2, Width = Math.Abs(x1 - x0) }, wall);
        }
    }

    /// <summary>
    /// The corner post (a corner window's with one), as a part of leg A's window: a member of the frame's material, square in plan,
    /// flush with both frames' outer faces, from the sill to the head. <paramref name="f"/>: leg A's wall's frame (or the copy's own).
    /// </summary>
    public static GeometryPart? PostPart(IModelView m, Entity fill, JoinerySpec spec, Openings.WallFrame f, Openings.Placed p)
    {
        if (PostBoxOf(fill) is not { } b) return null;
        var pts = new[] { new Vec2(b[0], b[2]), new Vec2(b[1], b[2]), new Vec2(b[1], b[3]), new Vec2(b[0], b[3]) }.Select(q => f.At(q.X, q.Y, 0).Xy).ToArray();
        if (Prism.ExtrudeFootprint(pts, f.Base + p.FillSill, spec.Height, "corner post") is not { } solid) return null;
        var material = Openings.MaterialOfPart(m, spec, "frame");
        return new GeometryPart("Corner post", spec.Colors.Frame, solid, material, "frame");
    }

    /// <summary>The post's outline in plan (world), when a plan's cut (<paramref name="over"/> the window's bottom) crosses it.</summary>
    public static PlanItem? PostPlan(Entity fill, Openings.WallFrame f, double over, double height)
    {
        if (PostBoxOf(fill) is not { } b || over <= 0 || over >= height) return null;
        return new PlanItem("heavy", true, [f.At(b[0], b[2], 0).Xy, f.At(b[1], b[2], 0).Xy, f.At(b[1], b[3], 0).Xy, f.At(b[0], b[3], 0).Xy]);
    }

    static double[]? PostBoxOf(Entity fill) =>
        IsLeg(fill) && !IsLegB(fill) && DataOf(fill)!["postBox"] is JsonArray { Count: 4 } a && a.Select(x => Json.Number(x)).ToArray() is var n && n.All(x => x != null)
            ? [.. n.Select(x => x!.Value)] : null;

    /// <summary>The glass of both legs (m²), for the quantities.</summary>
    public static double GlassArea(IModelView m, Entity primary)
    {
        var sum = 0.0;
        foreach (var leg in new[] { primary, OtherOf(m, primary) }.OfType<Entity>())
            if (Openings.SpecOf(m, leg.Id) is { } spec)
                sum += Joinery.Boxes(spec).Where(b => b.Role == "glass").Sum(b => Math.Abs((b.Max.X - b.Min.X) * (b.Max.Z - b.Min.Z)));
        return sum;
    }
}

/// <summary>After every command: each corner window placed as its corner has it now (<see cref="CornerWindows.Settle"/>), or the command refused.</summary>
sealed class CornerWindowsFollowUp : ICommandFollowUp
{
    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        if (edit.EntityChanges.Count == 0 && edit.RelationChanges.Count == 0) return result;
        var m = ctx.Model;
        foreach (var w in m.OfClass(IfcClass.Window).Where(CornerWindows.IsLeg).ToList())
        {
            if (m.Get(w.Id) is not { } fill || !CornerWindows.IsLeg(fill)) continue;
            // A leg whose other leg no longer names it back (a copy, the other taken out of the corner): an ordinary window again.
            if (CornerWindows.OtherOf(m, fill) == null)
            {
                var attrs = fill.CloneAttrs();
                attrs.Remove(CornerWindows.Key);
                ctx.Replace(fill.With(attrs: attrs));
                if (Openings.OpeningOf(m, fill.Id) is { } o && o.Attrs[CornerWindows.CornerAtKey] != null)
                {
                    var oa = o.CloneAttrs();
                    oa.Remove(CornerWindows.CornerAtKey);
                    ctx.Replace(o.With(attrs: oa));
                }
                continue;
            }
            if (CornerWindows.IsLegB(fill)) continue;
            // Only those the command touched are checked against their walls' other openings (the rest stand as they stood).
            var touched = Touched(edit, m, fill);
            CornerWindows.Settle(edit, fill, touched);
        }
        return result;
    }

    static bool Touched(IEdit edit, IModelView m, Entity primary)
    {
        var ids = new HashSet<string> { primary.Id };
        if (CornerWindows.OtherOf(m, primary) is { } b) ids.Add(b.Id);
        foreach (var id in ids.ToList())
            if (Openings.OpeningOf(m, id) is { } o) { ids.Add(o.Id); if (Openings.WallOf(m, o.Id) is { } w) ids.Add(w.Id); }
        return edit.EntityChanges.Any(c => ids.Contains(c.Id));
    }
}

/// <summary>A corner window goes as one: either leg deleted, or either wall (which takes its leg), takes the other leg too.</summary>
sealed class CornerWindowsDeletion : IDeletionFollowers
{
    public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
    {
        var m = ctx.Model;
        var going = new HashSet<string>();
        foreach (var w in m.OfClass(IfcClass.Window).Where(CornerWindows.IsLeg).ToList())
        {
            var opening = Openings.OpeningOf(m, w.Id);
            var wall = opening == null ? null : Openings.WallOf(m, opening.Id);
            if (!deleting.Contains(w.Id) && !(wall != null && deleting.Contains(wall.Id)) && !(opening != null && deleting.Contains(opening.Id))) continue;
            if (CornerWindows.OtherOf(m, w) is { } other && !deleting.Contains(other.Id)) going.Add(other.Id);
        }
        foreach (var id in going) if (m.Get(id) != null) ctx.Remove(id);
    }
}
