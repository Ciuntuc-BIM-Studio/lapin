using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The shape of a wall's free end in plan (forum topic 396, decision 1280): a parameter of each end, on the wall
/// (<see cref="Key"/>: <c>{start, end}</c>) or on its type (<see cref="TypeKey"/>: both ends of its walls). The engine builds it in
/// the wall's layers, so 3D, plans, sections, quantities and IFC follow with no other path:
/// <list type="bullet">
/// <item><c>straight</c>: each layer shows its own end, as an IfcMaterialLayerSetUsage lays it (every wall made before).</item>
/// <item><c>wrap</c> {face}: the outer layer of one face caps the end (decision 862's <c>wrapEnds</c>, which stays read).</item>
/// <item><c>return</c> {face, layers?}: that face's layers turn the end one inside the other, the outermost over all (Revit's
/// wrapping, Archicad's skins to turn); by default every layer of the face up to the core, and a number of layers may take the
/// core in (GitHub #380, decision 4938).</item>
/// <item>Where a wrap or a return turns a layer ranked as a core (priority 50 or more: <see cref="Layers.Rank"/>), the turned layers
/// keep the layers' priorities as a join does (GitHub #380, decision 4938): they cross the layers ranked under the highest of them
/// and stop at the first ranked as high or higher, which runs on to the end with every layer past it. Finishes and insulation
/// (ranked under a core) turning alone wrap over all, as before.</item>
/// <item>The face of a <c>wrap</c> or a <c>return</c> may be <c>both</c> (GitHub #333, decision 4740): each face's layers turn, nested,
/// and meet those of the other face on the middle of what they leave, so a render and an insulation on both faces each close
/// round the core in a loop. When any layer of the wall's set is marked <see cref="MaterialLayer.Wraps"/>, either shape turns the
/// marked layers of its face(s), from the face inwards to the first one not marked, and no others (Revit's per-layer Wraps).</item>
/// <item><c>chamfer</c> {size, corners}: a corner (or both) cut at 45°, each layer cut by the chamfer.</item>
/// <item><c>bullnose</c> {radius?, corners}: a corner (or both) rounded; a radius of half the thickness, the default, rounds the
/// whole end. Square ends only.</item>
/// <item><c>pointed</c> {depth?}: the end comes to a point on its middle line, from <c>depth</c> back on each face (default half
/// the thickness: 45°).</item>
/// <item><c>cased</c> {thickness, material?, legs?}: a casing across the end (a board, a metal cap), the layers stopping its
/// thickness short, with legs over both faces when given; a part of its own (<c>end:start</c>, <c>end:end</c>).</item>
/// <item><c>custom</c> {profileId?, profile}: a drawn profile (Manage → Profiles, use <c>wallEnd</c>), the end's outline in plan:
/// u across the wall from layer 1's face (the R face), v along it, 0 at the end line and negative into the wall (a drawing's
/// top edge is the end); the wall is cut back to its deepest point and the profile's area put on, each layer within it.</item>
/// </list>
/// Lapin's own design intent (Lapin_Intent): the IFC layer set and usage are unchanged, and nothing is added to an imported wall.
/// A joined end is the join's. Not shaped: a curved wall, a wall whose layers end as its file says, an end where a layer has an
/// extent of its own; a shape that does not fit (a chamfer past half the wall, a bullnose on a skewed end) is built straight and
/// the Problems panel says why.
/// </summary>
public static class WallEndShapes
{
    public const string Key = "endShapes", TypeKey = "endShape";
    public const string Straight = "straight", Wrap = "wrap", Return = "return", Chamfer = "chamfer", Bullnose = "bullnose", Pointed = "pointed", Cased = "cased", Custom = "custom";
    public static readonly string[] Kinds = [Straight, Wrap, Return, Chamfer, Bullnose, Pointed, Cased, Custom];
    /// <summary>The profiles' use a custom end is drawn for (<see cref="Profiles.Uses"/>).</summary>
    public const string ProfileUse = "wallEnd";
    public const string Start = "start", End = "end";
    /// <summary>A wrap's or a return's face: both faces at once (decision 4740).</summary>
    public const string Both = "both";
    /// <summary>A cased end's part keys.</summary>
    public static string CasingKey(int end) => end == 0 ? "end:start" : "end:end";

    public const double DefaultChamfer = 0.05, DefaultCasing = 0.02;

    /// <summary>One end's shape as stored.</summary>
    public sealed record Spec(string Kind, string Face = WallEndWraps.First, int? Layers = null, double? Size = null, string Corners = "both",
        string? Material = null, double Legs = 0, string? ProfileId = null, ProfileShape? Profile = null)
    {
        public static readonly Spec None = new(Straight);

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["shape"] = Kind };
            switch (Kind)
            {
                case Wrap: o["face"] = Face; break;
                case Return: o["face"] = Face; if (Layers is { } n) o["layers"] = n; break;
                case Chamfer: o["size"] = Size ?? DefaultChamfer; o["corners"] = Corners; break;
                case Bullnose: if (Size is { } r) o["radius"] = r; o["corners"] = Corners; break;
                case Pointed: if (Size is { } d) o["depth"] = d; break;
                case Cased: o["thickness"] = Size ?? DefaultCasing; if (Material != null) o["material"] = Material; if (Legs > 0) o["legs"] = Legs; break;
                case Custom: if (ProfileId != null) o[Profiles.IdKey] = ProfileId; if (Profile != null) o[Profiles.Key] = Profile.ToJson(); break;
            }
            return o;
        }

        /// <summary>A stored shape read back; null when it is not one (an unknown kind).</summary>
        public static Spec? From(JsonNode? n)
        {
            if (n is not JsonObject o || (string?)o["shape"] is not { } kind || !Kinds.Contains(kind)) return null;
            var face = (string?)o["face"] switch { WallEndWraps.Last => WallEndWraps.Last, Both => Both, _ => WallEndWraps.First };
            var corners = (string?)o["corners"] is "first" or "last" ? (string)o["corners"]! : "both";
            double? Num(string k) => Json.Number(o[k]) is { } d && double.IsFinite(d) && d > 0 ? d : null;
            return kind switch
            {
                Wrap => new Spec(kind, face),
                Return => new Spec(kind, face, Layers: Json.Number(o["layers"]) is { } l && l >= 1 ? (int)l : null),
                Chamfer => new Spec(kind, Size: Num("size") ?? DefaultChamfer, Corners: corners),
                Bullnose => new Spec(kind, Size: Num("radius"), Corners: corners),
                Pointed => new Spec(kind, Size: Num("depth")),
                Cased => new Spec(kind, Size: Num("thickness") ?? DefaultCasing, Material: (string?)o["material"], Legs: Num("legs") ?? 0),
                Custom => new Spec(kind, ProfileId: (string?)o[Profiles.IdKey], Profile: ProfileShape.From(o[Profiles.Key])),
                _ => None,
            };
        }
    }

    /// <summary>
    /// A shape given in a command, checked and made storable: <c>{shape, …}</c> (a kind's own values, see the class), or a bare kind's
    /// name; null clears it. A material named is the project's (made when it has none of that name); a custom end names a profile
    /// (<c>profileId</c>) or gives one (<c>profile</c>), and keeps a copy of it.
    /// </summary>
    public static JsonObject? Normalize(ICommandContext ctx, JsonNode? n)
    {
        if (n is null) return null;
        var o = n is JsonValue v && v.TryGetValue<string>(out var bare) ? new JsonObject { ["shape"] = bare } : n as JsonObject
            ?? throw new CommandException("An end shape is {shape, …} or the name of one.");
        var kind = (string?)o["shape"];
        if (kind == null || !Kinds.Contains(kind)) throw new CommandException($"An end shape is one of {string.Join(", ", Kinds)}.");
        if ((string?)o["face"] is { } f && f is not (WallEndWraps.First or WallEndWraps.Last or Both)) throw new CommandException("The face is first (layer 1's, R), last (the last layer's, L) or both.");
        if ((string?)o["corners"] is { } c && c is not ("both" or "first" or "last")) throw new CommandException("The corners are both, first (layer 1's face) or last.");
        foreach (var k in new[] { "size", "radius", "depth", "thickness", "legs", "layers" })
            if (o[k] is { } x && (Json.Number(x) is not { } d || !double.IsFinite(d) || d < 0 || d > 10 || (k != "legs" && d == 0)))
                throw new CommandException($"The end's {k} is a length over 0 (metres; the number of layers for layers).");
        if (kind == Cased && (string?)o["material"] is { Length: > 0 } mat)
        {
            var found = ctx.Model.Get(mat) is { Class: IfcClass.Material } byId ? byId : Materials.Ensure(ctx, mat);
            o = (JsonObject)o.DeepClone();
            o["material"] = found.Id;
        }
        if (kind == Custom)
        {
            var given = Profiles.FromArgs(ctx, o) ?? throw new CommandException("A custom end needs a profile: draw one (Manage → Profiles, use Wall end) and choose it.");
            var spec = new Spec(Custom, ProfileId: given.Id, Profile: given.Shape);
            if (!(given.Shape.Bounds.V0 < -1e-6)) throw new CommandException("A custom end's profile goes back into the wall from its end (v below 0): draw it with its top edge on the end.");
            return spec.ToJson();
        }
        return (Spec.From(o) ?? Spec.None).ToJson();
    }

    /// <summary>
    /// Sets (or, for null, clears) a wall's own shape at one end or both (<paramref name="which"/>: start, end, both). A wall's own
    /// <c>wrapEnds</c> becomes its ends' own shapes first, so the end not set keeps what it had and the one set is free of it.
    /// </summary>
    public static void SetOnWall(JsonObject attrs, string which, JsonObject? shape)
    {
        var o = attrs[Key] as JsonObject is { } had ? (JsonObject)had.DeepClone() : new JsonObject();
        if (attrs[WallEndWraps.Key] is JsonValue wv && wv.TryGetValue<string>(out var w) && WallEndWraps.Values.Contains(w))
            foreach (var e in new[] { Start, End })
                if (o[e] == null) o[e] = FromWrap(w).ToJson();
        attrs.Remove(WallEndWraps.Key);
        foreach (var e in which == "both" ? new[] { Start, End } : [which])
            if (shape != null) o[e] = shape.DeepClone(); else o.Remove(e);
        if (o.Count > 0) attrs[Key] = o; else attrs.Remove(Key);
    }

    /// <summary>Sets (or clears: straight) a wall type's shape, its walls' default at both ends; it takes the place of the type's <c>wrapEnds</c>.</summary>
    public static void SetOnType(JsonObject attrs, JsonObject? shape)
    {
        if (shape != null) attrs[TypeKey] = shape; else attrs.Remove(TypeKey);
        attrs.Remove(WallEndWraps.Key);
    }

    /// <summary>
    /// The shape at one end (0 start, 1 end) as set: the wall's own for that end, else its own <c>wrapEnds</c>, else its type's
    /// shape, else its type's <c>wrapEnds</c>, else straight.
    /// </summary>
    public static Spec Of(IModelView m, Entity wall, int end)
    {
        if (Spec.From((wall.Attrs[Key] as JsonObject)?[end == 0 ? Start : End]) is { } own) return own;
        if (wall.Str(WallEndWraps.Key) is { } w && WallEndWraps.Values.Contains(w)) return FromWrap(w);
        var type = Walls.TypeOf(m, wall.Id);
        if (Spec.From(type?.Attrs[TypeKey]) is { } typed) return typed;
        if (type?.Str(WallEndWraps.Key) is { } tw && WallEndWraps.Values.Contains(tw)) return FromWrap(tw);
        return Spec.None;
    }

    static Spec FromWrap(string w) => w == WallEndWraps.None ? Spec.None : new Spec(Wrap, w);

    /// <summary>Whether either end of the wall is set to anything but straight.</summary>
    public static bool Any(IModelView m, Entity wall) => Of(m, wall, 0).Kind != Straight || Of(m, wall, 1).Kind != Straight;

    /// <summary>A band that turns an end: its index, how far short of the end it stops (the layers outside it), its thickness, its face.</summary>
    internal readonly record struct Turn(int Band, double Offset, double T, bool Low);

    /// <summary>One end's shape as built: what each band loses there, which bands turn it, what clips them, its casing.</summary>
    /// <remarks><see cref="Split"/>: a wrap's or a return's turns across the wall: the yMin face's reach up to <see cref="Across.LowTo"/>,
    /// the yMax face's down to <see cref="Across.HighFrom"/> (equal: both faces' turns meet there, decision 4740; apart: a layer ranked
    /// higher stopped them and runs on to the end between, decision 4938), and how far a band not turning stops short on each side
    /// (Low: the yMin side); null: every band not turning stops <see cref="Short"/> short.</remarks>
    internal sealed record Built(Spec Spec, double Short, IReadOnlyList<Turn> Turns, IReadOnlyList<Func<Vec2, double>> Halves, IReadOnlyList<List<Vec2>>? Keep,
        List<Vec2>? Casing, string? CasingMaterial, Across? Split = null);

    /// <summary>How far each face's turns reach across the wall and how far they put the bands within that reach back.</summary>
    internal readonly record struct Across(double LowTo, double HighFrom, double Low, double High)
    {
        public bool Meets => Math.Abs(LowTo - HighFrom) < 1e-9;
    }

    /// <summary>
    /// A straight wall's two ends as shaped: <see cref="Short"/> how far a band stops short of an end (negative: on past it),
    /// <see cref="Corners"/> a turning band's outline round the end, <see cref="Clip"/> a band's footprint cut to the end's shape,
    /// <see cref="Casings"/> the cased ends' outlines.
    /// </summary>
    internal sealed class Shaping(Built?[] ends, Func<int, double, double> endX, Func<double, double, Vec2> p, double yMin, double yMax)
    {
        public Built? this[int end] => ends[end];

        /// <summary>How far a band's edge (its From edge when <paramref name="atFrom"/>, else its To) stops short of an end.</summary>
        public double Short(int end, Walls.Band b, bool atFrom)
        {
            if (ends[end] is not { } x) return 0;
            if (x.Turns.FirstOrDefault(t => t.Band == b.Index) is { T: > 0 } t) return t.Offset;
            if (x.Split is not { } s) return x.Short;
            // A band edge within the yMin face's reach stops as that face's turns, within the other's as theirs, between them not at all.
            return atFrom ? (b.From < s.LowTo - 1e-9 ? s.Low : b.From >= s.HighFrom - 1e-9 ? s.High : 0)
                : (b.To <= s.LowTo + 1e-9 ? s.Low : b.To > s.HighFrom + 1e-9 ? s.High : 0);
        }

        /// <summary>Whether a band not turning crosses the meeting line where the two faces' turns stop short by different depths (its end then steps there).</summary>
        bool Steps(Walls.Band band, int end) => ends[end] is { Split: { Meets: true } s } x && Math.Abs(s.Low - s.High) > 1e-9 && band.From < s.LowTo - 1e-9 && band.To > s.LowTo + 1e-9
            && !x.Turns.Any(t => t.Band == band.Index && t.T > 0);

        /// <summary>
        /// A band's outline (start From, end From, end To, start To) as corners, a turning band's turned round its ends: from its
        /// own band across to the other face, its thickness deep.
        /// </summary>
        public List<Vec2>[] Corners(Vec2[] whole, Walls.Band band)
        {
            var c = whole.Select(q => new List<Vec2> { q }).ToArray();
            if (whole.Length != 4) return c;
            for (var end = 0; end < 2; end++)
            {
                if (Steps(band, end) && ends[end]!.Split is { } s)
                {
                    // Its end in two steps, each side as far back as that side's turns go (outline: From edge, end, To edge, start).
                    var m = s.LowTo;
                    if (end == 1) c[1] = [whole[1], p(endX(1, m) - s.Low, m), p(endX(1, m) - s.High, m)];
                    else c[0] = [p(endX(0, m) + s.High, m), p(endX(0, m) + s.Low, m), whole[0]];
                    continue;
                }
                if (ends[end]?.Turns.FirstOrDefault(t => t.Band == band.Index) is not { T: > 0 } turn) continue;
                // Across the wall to its other face, or, when both faces turn, to where they meet.
                var (inner, opp) = turn.Low ? (band.To, ends[end]!.Split?.LowTo ?? yMax) : (band.From, ends[end]!.Split?.HighFrom ?? yMin);
                // Stopped at once by a layer ranked higher (decision 4938): the band ends square, its turn taken by the layers outside it.
                if (Math.Abs(opp - inner) < 1e-9) continue;
                var T = turn.T;
                if (end == 1)
                {
                    double E(double y) => endX(1, y) - turn.Offset;
                    if (turn.Low) c[2] = [p(E(opp), opp), p(E(opp) - T, opp), p(E(inner) - T, inner)];
                    else c[1] = [p(E(inner) - T, inner), p(E(opp) - T, opp), p(E(opp), opp)];
                }
                else
                {
                    double S(double y) => endX(0, y) + turn.Offset;
                    if (turn.Low) c[3] = [p(S(inner) + T, inner), p(S(opp) + T, opp), p(S(opp), opp)];
                    else c[0] = [p(S(opp), opp), p(S(opp) + T, opp), p(S(inner) + T, inner)];
                }
            }
            return c;
        }

        /// <summary>Whether a band turns either end (its outline then has more than four corners).</summary>
        public bool Turns(Walls.Band band) => ends.Any(x => x?.Turns.Any(t => t.Band == band.Index && t.T > 0) == true) || Steps(band, 0) || Steps(band, 1);

        /// <summary>A band's footprint cut to both ends' shapes: one piece, or none when the shape takes it all, or several (a custom end).</summary>
        public List<IReadOnlyList<Vec2>> Clip(IReadOnlyList<Vec2> footprint)
        {
            List<IReadOnlyList<Vec2>> pieces = [footprint];
            foreach (var x in ends)
            {
                if (x == null) continue;
                foreach (var h in x.Halves)
                    pieces = [.. pieces.Select(q => (IReadOnlyList<Vec2>)Polygon2.ClipHalf(q, h, 1e-12)).Where(Solid2)];
                if (x.Keep is { } keep)
                    pieces = [.. pieces.SelectMany(q => keep.SelectMany(k => Intersect(q, k))).Where(Solid2)];
            }
            return pieces;
        }

        public IEnumerable<(int End, List<Vec2> Outline, string? Material)> Casings()
        {
            for (var end = 0; end < 2; end++)
                if (ends[end] is { Casing: { } c } x) yield return (end, c, x.CasingMaterial);
        }

        public bool Clips => ends.Any(x => x != null && (x.Halves.Count > 0 || x.Keep != null));
    }

    static bool Solid2(IReadOnlyList<Vec2> q) => q.Count >= 3 && Math.Abs(Polygon2.SignedArea(q)) > 1e-9;

    /// <summary>
    /// The shaping of a straight wall laid out from <paramref name="start"/> along <paramref name="dir"/>, <paramref name="length"/>
    /// long; <paramref name="joined"/>: its ends as its joins leave them, <paramref name="corners"/>: where its layers turn a corner,
    /// <paramref name="endX"/>: where an end's line is (0 start, 1 end) at a distance across the axis. Null when neither end is shaped.
    /// </summary>
    internal static Shaping? Of(IModelView m, Entity wall, IReadOnlyList<Walls.Band> bands, (Vec2 Point, EndCut Cut)?[] joined,
        Func<Walls.Band, (double From, double To)>?[] corners, IReadOnlyList<LayerExtents.Extent> extents, double length,
        Func<int, double, double> endX, Func<double, double, Vec2> p, Vec2 start, Vec2 dir, List<string>? problems)
    {
        var specs = new[] { Of(m, wall, 0), Of(m, wall, 1) };
        if (specs.All(s => s.Kind == Straight) || wall.Attrs[Walls.LayerEndsKey] != null || bands.Count == 0) return null;
        if (PathCurve.Of(wall).IsArc)
        {
            problems?.Add("A curved wall's free ends are built straight (End shape: straight).");
            return null;
        }
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        var built = new Built?[2];
        bool Free(int end) => joined[end] == null && corners[end] == null && !extents.Any(x => x.Edge == (end == 0 ? LayerExtents.Start : LayerExtents.End));
        for (var end = 0; end < 2; end++)
        {
            if (specs[end].Kind == Straight || !Free(end)) continue;
            try { built[end] = Build(m, specs[end], end, bands, yMin, yMax, length, endX, p, start, dir); }
            catch (CommandException ex) { problems?.Add($"„{wall.Name}”, its {(end == 0 ? "start" : "end")}: {ex.Message} It is built straight."); }
        }
        return built.Any(b => b != null) ? new Shaping(built, endX, p, yMin, yMax) : null;
    }

    static Built Build(IModelView m, Spec s, int end, IReadOnlyList<Walls.Band> bands, double yMin, double yMax, double length,
        Func<int, double, double> endX, Func<double, double, Vec2> p, Vec2 start, Vec2 dir)
    {
        var T = yMax - yMin;
        var mid = (yMin + yMax) / 2;
        // Inwards along the axis from this end.
        var inward = end == 0 ? 1.0 : -1.0;
        var left = dir.Perp;
        Vec2 Local(Vec2 q) => new(Vec2.Dot(q - start, dir), Vec2.Dot(q - start, left));
        // A point of the wall well inside, on the side every half kept.
        var inside = new Vec2(length / 2, mid);
        Func<Vec2, double> Half(Vec2 a, Vec2 b)
        {
            // The side of the line a→b that the wall's middle is on, in the wall's frame (x along, y across).
            var sign = Math.Sign(Vec2.Cross(b - a, inside - a));
            if (sign == 0) sign = 1;
            return q => sign * Vec2.Cross(b - a, Local(q) - a);
        }
        double X(double y, double back = 0) => endX(end, y) + inward * back;
        bool Square() => Math.Abs(endX(end, yMin) - endX(end, yMax)) < 1e-9;
        IEnumerable<double> Faces(string corners) => corners switch { "first" => [FirstFace()], "last" => [LastFace()], _ => [yMin, yMax] };
        // Layer 1's face: the face its band lies on.
        double FirstFace() => bands.OrderBy(b => b.Index).First() is var b1 && Math.Abs(b1.From - yMin) < 1e-9 ? yMin : yMax;
        double LastFace() => FirstFace() == yMin ? yMax : yMin;
        void Fits(double d, string what)
        {
            if (d * 4 > length + 1e-9) throw new CommandException($"The {what} ({Mm(d)}) is more than a quarter of the wall's length.");
        }

        switch (s.Kind)
        {
            case Wrap or Return:
            {
                var (turns, offset, across) = Turned(s, bands, yMin, yMax, "end", d => Fits(d, "turned layers' thickness"));
                return new Built(s, offset, turns, [], null, null, null, across);
            }
            case Chamfer:
            {
                var a = s.Size ?? DefaultChamfer;
                if (a > (s.Corners == "both" ? T / 2 : T) + 1e-9) throw new CommandException($"A chamfer of {Mm(a)} is more than {(s.Corners == "both" ? "half " : "")}the wall's thickness.");
                Fits(a, "chamfer");
                var halves = new List<Func<Vec2, double>>();
                foreach (var f in Faces(s.Corners))
                {
                    var g = f == yMin ? f + a : f - a;
                    halves.Add(Half(new Vec2(X(f, a), f), new Vec2(X(g), g)));
                }
                return new Built(s, 0, [], halves, null, null, null);
            }
            case Pointed:
            {
                var d = s.Size ?? T / 2;
                Fits(d, "point's depth");
                var tip = new Vec2(X(mid), mid);
                return new Built(s, 0, [], [Half(new Vec2(X(yMin, d), yMin), tip), Half(new Vec2(X(yMax, d), yMax), tip)], null, null, null);
            }
            case Bullnose:
            {
                if (!Square()) throw new CommandException("A bullnose needs a square end.");
                var r = s.Size ?? (s.Corners == "both" ? T / 2 : T);
                if (r > (s.Corners == "both" ? T / 2 : T) + 1e-9) throw new CommandException($"A radius of {Mm(r)} is more than {(s.Corners == "both" ? "half " : "")}the wall's thickness.");
                Fits(r, "radius");
                var halves = new List<Func<Vec2, double>>();
                foreach (var f in Faces(s.Corners))
                {
                    // Outwards: along the axis past the end, across the wall out of this face.
                    var (ox, oy) = (-inward, f == yMin ? -1.0 : 1.0);
                    var centre = new Vec2(X(f) - ox * r, f - oy * r);
                    var (a0, a1) = (Math.Atan2(oy, 0), Math.Atan2(0, ox));
                    var sweep = Math.IEEERemainder(a1 - a0, 2 * Math.PI);
                    var steps = Chords.Count(r, Math.Abs(sweep), 2);
                    var pts = Enumerable.Range(0, steps + 1).Select(i => centre + new Vec2(Math.Cos(a0 + sweep * i / steps), Math.Sin(a0 + sweep * i / steps)) * r).ToList();
                    for (var i = 0; i + 1 < pts.Count; i++) halves.Add(Half(pts[i], pts[i + 1]));
                }
                return new Built(s, 0, [], halves, null, null, null);
            }
            case Cased:
            {
                var t = s.Size ?? DefaultCasing;
                Fits(t, "casing");
                var legs = Math.Max(0, s.Legs);
                var (e0, e1) = (X(yMin), X(yMax));
                // Round the end from the face of yMin to that of yMax: the legs over each face (when given), the cap across.
                List<Vec2> local = legs > 1e-9
                    ? [new(X(yMin, legs), yMin - t), new(e0, yMin - t), new(e1, yMax + t), new(X(yMax, legs), yMax + t), new(X(yMax, legs), yMax), new(X(yMax, t), yMax), new(X(yMin, t), yMin), new(X(yMin, legs), yMin)]
                    : [new(X(yMin, t), yMin), new(e0, yMin), new(e1, yMax), new(X(yMax, t), yMax)];
                // Legs shorter than the cap is deep add nothing to it but their sides.
                if (legs > 1e-9 && legs < t) local = [new(X(yMin, t), yMin - t), new(e0, yMin - t), new(e1, yMax + t), new(X(yMax, t), yMax + t)];
                var ring = local.Select(q => p(q.X, q.Y)).ToList();
                if (Polygon2.SignedArea(ring) < 0) ring.Reverse();
                var material = s.Material is { } id && m.Get(id) is { Class: IfcClass.Material } ? id
                    : bands.OrderBy(b => b.Index).FirstOrDefault(b => b.To - b.From > 1e-9).Material;
                return new Built(s, t, [], [], null, ring, material);
            }
            case Custom:
            {
                var shape = (s.ProfileId is { } pid && m.Get(pid) is { Class: Profiles.Class } pe ? Profiles.Read(pe) : null) ?? s.Profile
                    ?? throw new CommandException("Its custom end has no profile.");
                if (!Square()) throw new CommandException("A custom end needs a square end.");
                var outline = shape.Outline();
                var (v0, v1) = (outline.Min(q => q.Y), outline.Max(q => q.Y));
                var depth = -v0;
                if (depth <= 1e-9) throw new CommandException("Its custom end's profile does not go back into the wall (v below 0).");
                Fits(depth, "custom end's depth");
                var reach = Math.Max(0, v1);
                // Layer 1's face is u = 0; u runs to the other face.
                var f1 = FirstFace();
                var across = f1 == yMin ? 1.0 : -1.0;
                Vec2 Place(Vec2 uv) => p(X(f1 + across * uv.X) - inward * uv.Y, f1 + across * uv.X);
                var placed = outline.Select(Place).ToList();
                if (Polygon2.SignedArea(placed) < 0) placed.Reverse();
                // What stays of the wall behind the profile's deepest point, from well past its other end and wider than it.
                var pad = T + 1;
                var behind = new List<Vec2> { p(X(yMin - pad, depth), yMin - pad), p(X(yMin - pad, depth + length + pad), yMin - pad), p(X(yMax + pad, depth + length + pad), yMax + pad), p(X(yMax + pad, depth), yMax + pad) };
                if (Polygon2.SignedArea(behind) < 0) behind.Reverse();
                var keep = Union(behind, placed);
                if (keep.Count == 0) throw new CommandException("Its custom end's profile could not be laid on it.");
                return new Built(s, -reach, [], [], keep, null, null);
            }
        }
        return new Built(s, 0, [], [], null, null, null);
    }

    /// <summary>
    /// A wrap's or a return's turns across the wall's layers, from one face or both: the free ends' (decisions 862, 1280, 4740, 4938)
    /// and, the same reckoning across the wall, a free top's and bottom's (GitHub #381, decision 4993). Each turn's band, how far it
    /// is set back from the edge (the layers outside it), its thickness, its face; <c>Short</c>: how far the bands within the
    /// turns' reach are put back; <c>Split</c>: how far each face's turns reach across. A turned layer ranked as a core (50 or more)
    /// crosses the layers ranked under the highest turned and stops at the first ranked as high or higher (decision 4938), a plain
    /// wrap's single layer as a return's (decision 4992); finishes and insulation turning alone go over all.
    /// <paramref name="edge"/> names the edge in the messages (end, top, bottom); <paramref name="fits"/> refuses a depth too deep.
    /// </summary>
    /// <remarks><paramref name="plain"/>: neither the marks nor the priorities (the old wrap at the top, decision 1831, built as it was).</remarks>
    internal static (List<Turn> Turns, double Short, Across Split) Turned(Spec s, IReadOnlyList<Walls.Band> bands, double yMin, double yMax, string edge, Action<double> fits, bool plain = false)
    {
        var thick = bands.Where(b => b.To - b.From > 1e-9).OrderBy(b => b.Index).ToList();
        if (thick.Count < 2) throw new CommandException($"A wall of one layer has nothing to turn its {edge}.");
        // Layers marked to wrap (decision 4740): the marked ones turn, from the face inwards; else as the shape says.
        var marked = !plain && thick.Any(b => b.Wraps);
        var want = s.Kind == Return ? s.Layers ?? int.MaxValue : marked ? int.MaxValue : 1;
        // A number of layers given may take the core in (GitHub #380, decision 4938); "every layer" stops at it, as before.
        var coreTurns = s.Kind == Return && s.Layers != null;
        // A face's turns, and how far across they reach: the other face, or the first layer past them ranked as high as the
        // highest of them when that is a core's rank or more (decision 4938: the layers' priorities, as at a join).
        (List<Turn> Turns, double Reach) Side(bool lastFace)
        {
            var ordered = lastFace ? Enumerable.Reverse(thick).ToList() : thick;
            var low = Math.Abs(ordered[0].From - yMin) < 1e-9;
            if (!low && Math.Abs(ordered[0].To - yMax) >= 1e-9) throw new CommandException("Its face's outer layer is not on the face.");
            var turns = new List<Turn>();
            var offset = 0.0;
            var rank = int.MinValue;
            var k = 0;
            for (; k < ordered.Count; k++)
            {
                var b = ordered[k];
                if (turns.Count >= want || b.Core && !coreTurns || b.Z0 != null || b.Z1 != null || marked && !b.Wraps) break;
                turns.Add(new Turn(b.Index, offset, b.To - b.From, low));
                offset += b.To - b.From;
                rank = Math.Max(rank, b.Rank);
            }
            var reach = low ? yMax : yMin;
            if (turns.Count > 0 && rank >= Layers.CoreRank && !plain)
                for (; k < ordered.Count; k++)
                    if (ordered[k].Rank >= rank) { reach = low ? ordered[k].From : ordered[k].To; break; }
            return (turns, reach);
        }
        // One face's turns reaching across to reach, putting the bands within it back by offset.
        static Across Single(bool low, double reach, double offset) => low ? new Across(reach, double.PositiveInfinity, offset, 0) : new Across(double.NegativeInfinity, reach, 0, offset);
        if (s.Face != Both)
        {
            var (turns, reach) = Side(s.Face == WallEndWraps.Last);
            if (turns.Count == 0) throw new CommandException(marked
                ? $"Its face's outer layer is not marked to wrap, or is the core: nothing turns the {edge}."
                : $"Its face's outer layer is the core, or of a height of its own: nothing turns the {edge}.");
            var offset = turns.Sum(t => t.T);
            fits(offset);
            return (turns, offset, Single(turns[0].Low, reach, offset));
        }
        var (first, last) = (Side(false), Side(true));
        if (first.Turns.Count + last.Turns.Count == 0) throw new CommandException(marked
            ? $"Neither face's outer layer is marked to wrap: nothing turns the {edge}."
            : $"Both faces' outer layers are the core, or of a height of their own: nothing turns the {edge}.");
        // One face turning alone turns across the wall, as when it is named.
        if (first.Turns.Count == 0 || last.Turns.Count == 0)
        {
            var (one, reach) = first.Turns.Count > 0 ? first : last;
            fits(one.Sum(t => t.T));
            return (one, one.Sum(t => t.T), Single(one[0].Low, reach, one.Sum(t => t.T)));
        }
        // Both: each face's turns go across to the middle of what the two leave between them, and meet there, unless a layer
        // ranked higher stops either face's short of it (decision 4938): then each reaches its own stop, or they meet between.
        var lowSide = first.Turns[0].Low ? first : last;
        var highSide = first.Turns[0].Low ? last : first;
        var (sLow, sHigh) = (lowSide.Turns.Sum(t => t.T), highSide.Turns.Sum(t => t.T));
        fits(Math.Max(sLow, sHigh));
        if (lowSide.Reach <= highSide.Reach + 1e-9) return ([.. first.Turns, .. last.Turns], Math.Max(sLow, sHigh), new Across(lowSide.Reach, highSide.Reach, sLow, sHigh));
        var meet = Math.Clamp((yMin + sLow + yMax - sHigh) / 2, highSide.Reach, lowSide.Reach);
        var across = new Across(meet, meet, sLow, sHigh);
        return ([.. first.Turns, .. last.Turns], Math.Max(sLow, sHigh), across);
    }

    static string Mm(double d) => (d * 1000).ToString("0.#", CultureInfo.InvariantCulture) + " mm";

    static List<RegionBooleans.Seg> Segs(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        var segs = new List<RegionBooleans.Seg>();
        for (var i = 0; i < a.Count; i++) segs.Add(new(a[i], a[(i + 1) % a.Count], 0, 0));
        for (var i = 0; i < b.Count; i++) segs.Add(new(b[i], b[(i + 1) % b.Count], 1, 1));
        return segs;
    }

    static List<List<Vec2>> Union(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b) =>
        [.. RegionBooleans.Apply(Segs(a, b), 2, RegionBooleans.Op.Union).Select(r => r.Outer.Pts)];

    static IEnumerable<List<Vec2>> Intersect(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b) =>
        RegionBooleans.Apply(Segs(a, b), 2, RegionBooleans.Op.Intersect).Select(r => r.Outer.Pts);
}
