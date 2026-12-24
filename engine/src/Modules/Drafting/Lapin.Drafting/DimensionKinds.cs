using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drafting.Cad;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// The dimensions beside the aligned and linear ones (a dimension's
/// <c>dimKind</c>), each drawn in the view's dimension style:
/// <list type="bullet">
/// <item><c>angular</c>: the angle at <c>c</c> between the rays to <c>a</c> and <c>b</c>, its arc through <c>at</c>; held on two straight path
/// elements (<c>holds</c>: each its element and <c>way</c> along its axis from where they meet; decision 738, an angular temporary
/// dimension's padlock), its vertex where their axes cross and its rays along them, so it follows them, and its value typed turns
/// the second about the vertex;</item>
/// <item><c>radial</c> and <c>diameter</c>: a circle's or arc's radius (R) or diameter (Ø), its centre <c>c</c> and a point <c>a</c> on it, the text at <c>at</c>; held on a drafted circle or arc (<c>shape</c>), it follows the shape and drives its radius;</item>
/// <item><c>arc</c>: an arc's length (⌒), held on a drafted arc (<c>shape</c>) or its centre, radius and angles;</item>
/// <item><c>slope</c>: the slope of the line from <c>a</c> to <c>b</c>, in % or degrees (<c>format</c>: auto, %, deg, ratio; auto: % under 15 %, degrees above), its arrow pointing down the slope;</item>
/// <item><c>level</c>: the level at <c>a</c> (in a section or elevation its height; in a plan the top of the element it stands on,
/// <c>host</c>, at that point, following the element's offsets and slopes (forum topic 364, decision 1070), else its storey's;
/// <c>z</c> when given), with the level mark;</item>
/// <item><c>ordinate</c>: how far <c>a</c> lies from the origin <c>o</c> along x or y (<c>axis</c>), its leader to <c>at</c>;</item>
/// <item><c>coordinate</c> (a spot coordinate, decision 447): where <c>a</c> lies on a plan, its leader to <c>at</c> and two lines of text, in the
/// system it keeps (<c>system</c>): the map's eastings and northings (through the survey point, turned to true north), the project base
/// point's X and Y, or the plan's own; worked out on every drawing, so moving the survey point or the base point rewrites them.</item>
/// </list>
/// </summary>
public static class DimensionKinds
{
    public static readonly string[] Kinds = ["angular", "radial", "diameter", "arc", "slope", "level", "ordinate", "coordinate"];
    public static readonly string[] CoordinateSystems = ["map", "project", "internal"];

    /// <summary>
    /// A spot coordinate's two lines: E and N on the map, X and Y from the base point or the plan's origin. In the style's
    /// <paramref name="unit"/> when it is imperial (feet and inches, or inches, to 1/16"); else in metres with three decimals,
    /// as a survey writes coordinates whatever unit the lengths are dimensioned in.
    /// </summary>
    public static (string First, string Second) CoordinateText(IModelView m, Vec2 p, string? system, string unit = "m")
    {
        string F(double v) => Standards.IsImperial(unit) ? Standards.FormatImperial(v, unit == "ft-in", 2) : Standards.FormatFixed(v, 3);
        switch (system)
        {
            case "map" when Location.Survey(m) != null:
            {
                var (e, n) = GeoRef.ToMap(m, p);
                return ($"E {F(e)}", $"N {F(n)}");
            }
            case "internal": return ($"X {F(p.X)}", $"Y {F(p.Y)}");
            default:
            {
                var d = p - Location.Base(m).At;
                return ($"X {F(d.X)}", $"Y {F(d.Y)}");
            }
        }
    }
    public static readonly string[] SlopeFormats = ["auto", "%", "deg", "ratio"];

    static Vec2 P(JsonNode? n) => Args.PointOf(n);
    static JsonArray J(Vec2 p) => new(p.X, p.Y);

    public static bool IsKind(Entity dim) => dim.Str("dimKind") is { } k && Kinds.Contains(k);

    /// <summary>A circle or arc the dimension holds on, as drawn now: its centre and radius (and an arc's angles); null when it holds on none or it is gone.</summary>
    static (Vec2 C, double R, Arc? Arc)? Round(IModelView m, Entity dim)
    {
        if (dim.Str("shape") is not { } id) return null;
        return Drafts.ShapeOf(m.Get(id) ?? new Entity("", "", "", [])) switch
        {
            Circle c => (c.C, c.R, null),
            Arc a => (a.C, a.R, a),
            _ => null,
        };
    }

    /// <summary>
    /// The value a dimension of these kinds shows, in its own unit (m, degrees or the slope's number), and whether it lost what it
    /// held on. <paramref name="services"/> (else the view's) read a spot level's element; <paramref name="viewKind"/> (else the
    /// view's) says whether it stands on a plan.
    /// </summary>
    public static (double Value, bool Orphan) Measure(ViewContext? c, IModelView m, Entity dim, IServices? services = null, string? viewKind = null)
    {
        var kind = dim.Str("dimKind");
        var round = Round(m, dim);
        var orphan = dim.Str("shape") != null && round == null;
        var (cc, a, b) = (P(dim.Attrs["c"]), P(dim.Attrs["a"]), P(dim.Attrs["b"]));
        var atStored = P(dim.Attrs["at"]);
        if (kind == "angular" && dim.Attrs["holds"] != null)
        {
            if (Held(m, dim) is { } h) (cc, a, b, atStored) = h;
            else orphan = true;
        }
        switch (kind)
        {
            case "angular":
            {
                var (u, v) = (a - cc, b - cc);
                if (u.Length < 1e-9 || v.Length < 1e-9) return (0, orphan);
                var ang = Math.Abs(Math.Atan2(Vec2.Cross(u, v), Vec2.Dot(u, v))) * 180 / Math.PI;
                // The sector the arc's point lies in: the smaller angle, or the reflex one.
                var at = atStored - cc;
                if (at.Length > 1e-9 && !Between(u, v, at)) ang = 360 - ang;
                return (ang, orphan);
            }
            case "radial": return (round?.R ?? (a - cc).Length, orphan);
            case "diameter": return (2 * (round?.R ?? (a - cc).Length), orphan);
            case "arc":
            {
                if (round is { Arc: { } arc }) return (arc.R * arc.Sweep, orphan);
                return (dim.Num("r") * Math.Abs(dim.Num("sweep")), orphan);
            }
            case "slope":
            {
                // On a plan, on an element (forum topic 367, decision 1187): the slope of its face the plan sees at the point, read
                // on every drawing, never the plan line's own rise over run (∞ for a line drawn up the sheet).
                if ((c?.Kind ?? viewKind) == "plan" && (services ?? c?.Services) is { } ss && (c?.View ?? Views.Find(m, dim.Str("viewId") ?? "")) is { } sv
                    && SlopeHost(m, ss, sv, dim) is var (host, held))
                {
                    if (host != null && SlopeAt(m, ss, sv, host, a) is { } on) return (on.Ratio, orphan);
                    if (held) orphan = true;
                }
                var d = b - a;
                return (Math.Abs(d.X) < 1e-12 ? double.PositiveInfinity : Math.Abs(d.Y / d.X), orphan);
            }
            case "level":
            {
                if (dim.NumOrNull("z") is { } z) return (z, orphan);
                var plan = (c?.Kind ?? viewKind) == "plan";
                // On an element (forum topic 364): its top at the point, read from its body on every drawing, so it follows the element.
                if (plan && dim.Str(HostKey) is { } hid && (services ?? c?.Services) is { } sv)
                {
                    // Reading the structure (decision 1123): a layered floor's core top, the layers over its core taken off.
                    var lv = c?.View ?? Views.Find(m, dim.Str("viewId") ?? "");
                    if (m.Get(hid) is { } host && ((lv != null ? SeenTop(m, sv, lv, host, a) : null) ?? TopAt(m, sv, host, a)) is { } top) return (top - (dim.Str(ReadsKey) == "structure" ? FinishOver(m, host) : 0), orphan);
                    orphan = true;
                }
                if (plan) return (m.Get((c?.View ?? Views.Find(m, dim.Str("viewId") ?? ""))?.Str("storeyId") ?? "")?.Num("elevation") ?? 0, orphan);
                return (a.Y, orphan);
            }
            case "ordinate":
            {
                var o = P(dim.Attrs["o"]);
                return (dim.Str("axis") == "y" ? a.Y - o.Y : a.X - o.X, orphan);
            }
        }
        return (0, orphan);
    }

    /// <summary>The element a spot level stands on (forum topic 364, decision 1070): its top at the point is the level written.</summary>
    public const string HostKey = "host";

    /// <summary>
    /// What a spot level reads (forum topic 364, decision 1123): <c>finish</c>, the top of what it stands on, or <c>structure</c>,
    /// a layered floor's top of its core (the layers over the core taken off: the Polish practice writes it with a filled
    /// triangle). Its mark is chosen by it unless it names its own (<see cref="MarkKey"/>).
    /// </summary>
    public const string ReadsKey = "reads";
    public static readonly string[] Readings = ["finish", "structure"];

    /// <summary>A spot level's own mark (decision 1123): open, filled, half or a symbol's id; none: the standards' by what it reads.</summary>
    public const string MarkKey = "levelMark";

    /// <summary>The elements that are the structure themselves, a spot on one reading the structure unless it says otherwise.</summary>
    static readonly HashSet<string> Structural = [IfcClass.Slab, IfcClass.Beam, IfcClass.Column, IfcClass.Footing, IfcClass.Wall, IfcClass.Pile, "IfcMember", "IfcPlate"];

    /// <summary>
    /// How thick the layers over a floor's core are (its finishes, screed, insulation): what a spot reading the structure takes off its
    /// top; 0 for an element whose layers do not lie one over another, or without layers.
    /// </summary>
    public static double FinishOver(IModelView m, Entity e)
    {
        if (LayerSets.UsageOf(m, e.Id)?.Str("layerSetDirection") != "AXIS3" || LayerSets.BandsOf(m, e.Id) is not { Count: > 0 } bands) return 0;
        var core = bands.FirstOrDefault(b => b.Core);
        if (!core.Core) return 0;
        return Math.Max(0, bands.Max(b => Math.Max(b.From, b.To)) - Math.Max(core.From, core.To));
    }

    /// <summary>
    /// What a spot level stands on, to choose its mark (decision 1123): what it says it reads; else, on an element, the structure when
    /// nothing lies over its core (a floor without finishes, a beam, a column) and a finish when something does or it is not the
    /// structure (furniture, a stair's tread); else (a section's point, a typed level) a finish.
    /// </summary>
    public static string StandsOn(IModelView m, Entity dim)
    {
        if (dim.Str(ReadsKey) is { } r && Readings.Contains(r)) return r;
        if (dim.Str(HostKey) is not { } hid || m.Get(hid) is not { } host) return "finish";
        if (LayerSets.UsageOf(m, host.Id)?.Str("layerSetDirection") == "AXIS3" && LayerSets.BandsOf(m, host.Id) is { Count: > 0 })
            return FinishOver(m, host) > 1e-9 ? "finish" : "structure";
        return Structural.Contains(host.Class) ? "structure" : "finish";
    }

    static bool MarkUsable(IModelView m, string? mark) => mark is { Length: > 0 } && (Standards.SpotMarkStyles.Contains(mark) || Symbols.DefOf(m, mark) != null);

    /// <summary>The mark a spot level is drawn with (decision 1123): its own, else the standards' for what it stands on, else (or one whose symbol is gone) an open triangle, as before.</summary>
    public static string MarkOf(StyleBook book, IModelView m, Entity dim)
    {
        if (dim.Str(MarkKey) is { } own && MarkUsable(m, own)) return own;
        var byReading = StandsOn(m, dim) == "structure" ? book.SpotMarkStructure : book.SpotMarkFinish;
        return MarkUsable(m, byReading) ? byReading! : "open";
    }

    /// <summary>What a spot level never stands on: annotations, rooms and zones, openings, grids.</summary>
    static readonly HashSet<string> NoSurface = [IfcClass.Annotation, IfcClass.Space, IfcClass.OpeningElement, IfcClass.Grid];

    /// <summary>The highest face of <paramref name="e"/>'s body looking up over the plan point (its top there, slopes and offsets as built); null when the point is off it.</summary>
    public static double? TopAt(IModelView m, IServices services, Entity e, Vec2 p) =>
        BodySampler.OverAt(BodySampler.TrianglesOf(e, m, services), p, double.PositiveInfinity);

    /// <summary>Elements a plan draws by their symbols up through its cut (a stair, a ramp): a point on one over the cut reads it (its landing, its upper treads).</summary>
    static readonly HashSet<string> RisingThrough = [IfcClass.Stair, "IfcStairFlight", "IfcRamp", "IfcRampFlight"];

    /// <summary>
    /// The face of a body a plan cut at <paramref name="cut"/> shows at a plan point, as its top (forum topic 364 post 7, decision 1187):
    /// the highest face looking up under the cut (a floor, a table, a lower tread); else, where the body passes through the cut
    /// there (a box 1.48 m high, a wall), or it is a stair or a ramp (<paramref name="rising"/>: its landing over the cut), the
    /// lowest face looking up over the cut, its top there. Null where the plan sees none of it at the point.
    /// </summary>
    public static (double Z, BodySampler.Tri Face)? SeenFace(List<BodySampler.Tri> tris, Vec2 p, double cut, bool rising)
    {
        (double Z, BodySampler.Tri Face)? under = null, over = null;
        var bottom = double.PositiveInfinity;
        var ups = new List<(double Z, BodySampler.Tri Face)>();
        var downs = new List<double>();
        foreach (var t in tris)
        {
            if (p.X < t.X0 - 1e-9 || p.X > t.X1 + 1e-9 || p.Y < t.Y0 - 1e-9 || p.Y > t.Y1 + 1e-9 || BodySampler.ZAt(t, p) is not { } z) continue;
            bottom = Math.Min(bottom, z);
            if (t.Up) ups.Add((z, t)); else downs.Add(z);
        }
        foreach (var (z, t) in ups)
        {
            if (z < cut - 1e-6) { if (under is not { } u || z > u.Z) under = (z, t); }
            // Over the cut, the first face not covered by another part lying on it (a tread's finish on its structure).
            else if ((over is not { } o || z < o.Z) && !downs.Any(d => Math.Abs(d - z) < 2e-3)) over = (z, t);
        }
        if (under != null) return under;
        return over != null && (bottom < cut - 1e-6 || rising) ? over : null;
    }

    /// <summary>The top of <paramref name="e"/> a plan view shows at the point (<see cref="SeenFace"/>, at the view's cut); null when it shows none of it there.</summary>
    public static double? SeenTop(IModelView m, IServices services, Entity view, Entity e, Vec2 p) =>
        SeenFace(BodySampler.TrianglesOf(e, m, services), p, CutAt(m, view, p), RisingThrough.Contains(e.Class))?.Z;

    /// <summary>A plan's cut at a point: a plan region's there (decision 4123), else the plan's.</summary>
    public static double CutAt(IModelView m, Entity view, Vec2 p) => Views.Range(m, PlanRegions.At(m, view, p)).Cut;

    /// <summary>
    /// The slope of the face of <paramref name="e"/> a plan shows at the point (forum topic 367, decision 1187): its rise over run
    /// and the plan direction down it (zero on a level face); null when the plan shows none of the element there.
    /// </summary>
    public static (double Ratio, Vec2 Down)? SlopeAt(IModelView m, IServices services, Entity view, Entity e, Vec2 p)
    {
        if (SeenFace(BodySampler.TrianglesOf(e, m, services), p, CutAt(m, view, p), RisingThrough.Contains(e.Class)) is not { } f) return null;
        return Gradient(f.Face);
    }

    /// <summary>A face's rise over run and the plan direction down it (zero on a level face).</summary>
    public static (double Ratio, Vec2 Down) Gradient(BodySampler.Tri t)
    {
        var (u, v) = (t.B - t.A, t.C - t.A);
        var det = u.X * v.Y - u.Y * v.X;
        if (Math.Abs(det) < 1e-12) return (0, new Vec2(0, 0));
        var gx = (u.Z * v.Y - v.Z * u.Y) / det;
        var gy = (v.Z * u.X - u.Z * v.X) / det;
        var g = Math.Sqrt(gx * gx + gy * gy);
        return g < 1e-9 ? (0, new Vec2(0, 0)) : (g, new Vec2(-gx / g, -gy / g));
    }

    /// <summary>
    /// What a slope tag on a plan reads (decision 1187): the element it holds on (<see cref="HostKey"/>; <c>held</c>, so it turns an
    /// orphan when the element is gone or moved off), else, for a tag drawn on a plan before slope tags held on anything (no
    /// <c>host</c> at all, ravk's), the element the plan shows under its point now; null for one told to hold on nothing (<c>host: false</c>).
    /// </summary>
    public static (Entity? Host, bool Held)? SlopeHost(IModelView m, IServices services, Entity view, Entity dim)
    {
        if (dim.Str(HostKey) is { } id) return (m.Get(id), true);
        if (dim.Attrs.ContainsKey(HostKey)) return null;
        return SurfaceUnder(m, services, view, P(dim.Attrs["a"])) is { } under ? (under, false) : null;
    }

    /// <summary>
    /// The elements a plan shows from above, with the lowest height each may be seen at (forum topics 364 and 367, decision 1187):
    /// its own storey's (no limit), those of the storeys it shows (Storeys shown), and, where its range reaches under its own level
    /// (<see cref="PlanReach"/>) or it looks down on a roof (<see cref="PlanRoofs"/>), the other storeys' under its cut, down to its
    /// range's bottom.
    /// </summary>
    public static IEnumerable<(Entity Element, double Lowest)> Shown(IModelView m, Entity view)
    {
        if (view.Str("storeyId") is not { } sid || m.Get(sid) is null) yield break;
        var display = Views.StoreyDisplay.Of(view);
        var reach = PlanReach.Below(m, view);
        var looking = PlanRoofs.LookingDown(m, view);
        var cut = Views.Range(m, view).Cut;
        foreach (var storey in Spatial.Storeys(m))
        {
            var own = storey.Id == sid;
            var byDisplay = !own && display.Shows(sid, storey.Id) != null;
            var byRange = !own && !byDisplay && reach != null && storey.Num("elevation") < cut;
            var roofs = !own && !byDisplay && !byRange && looking != null;
            if (!own && !byDisplay && !byRange && !roofs) continue;
            foreach (var e in m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure))
            {
                if (NoSurface.Contains(e.Class) || roofs && e.Class != IfcClass.Roof) continue;
                yield return (e, own || byDisplay ? double.NegativeInfinity : byRange ? reach!.Value.Lowest : looking!.Value.Bottom);
            }
        }
    }

    /// <summary>
    /// The element a spot level or a slope tag placed at <paramref name="p"/> on a plan stands on: of what the plan shows (<see cref="Shown"/>),
    /// the one whose top it sees there (<see cref="SeenFace"/>) is highest: a floor, a box or a wall its cut runs through, a stair's
    /// tread or landing, a table, a roof seen from a level over it; null when none is.
    /// </summary>
    public static Entity? SurfaceUnder(IModelView m, IServices services, Entity view, Vec2 p)
    {
        if (view.Str("storeyId") is not { } sid || m.Get(sid) is null) return null;
        // Within a plan region, what the region shows there by its own range (decision 4123).
        view = PlanRegions.At(m, view, p);
        var cut = Views.Range(m, view).Cut;
        Entity? best = null;
        var bestZ = double.NegativeInfinity;
        foreach (var (e, lowest) in Shown(m, view))
        {
            if (SeenFace(BodySampler.TrianglesOf(e, m, services), p, cut, RisingThrough.Contains(e.Class)) is { } f && f.Z > lowest + 1e-6 && f.Z > bestZ) (best, bestZ) = (e, f.Z);
        }
        return best;
    }

    /// <summary>
    /// An angle held on two straight path elements (decision 738): its vertex where their axes (start → end) cross, a point on
    /// each ray (the element's axis that <c>way</c> from the vertex) and the arc's point on the bisector, <c>r</c> from the vertex;
    /// null when either element is gone, has no straight axis, or they have turned parallel.
    /// </summary>
    public static (Vec2 C, Vec2 A, Vec2 B, Vec2 At)? Held(IModelView m, Entity dim)
    {
        if (dim.Attrs["holds"] is not JsonArray { Count: 2 } holds) return null;
        var rays = new List<(Vec2 O, Vec2 U)>(2);
        foreach (var n in holds)
        {
            if (n is not JsonObject o || (string?)o["element"] is not { } id || m.Get(id) is not { } e || e.Attrs["start"] is not JsonArray || e.Attrs["end"] is not JsonArray) return null;
            if (PathCurve.Of(e).IsArc) return null;
            var (s0, s1) = (P(e.Attrs["start"]), P(e.Attrs["end"]));
            if ((s1 - s0).Length < 1e-9) return null;
            rays.Add((s0, (s1 - s0).Normalized() * ((Json.Number(o["way"]) ?? 1) < 0 ? -1 : 1)));
        }
        var ((o1, u1), (o2, u2)) = (rays[0], rays[1]);
        var cr = Vec2.Cross(u1, u2);
        if (Math.Abs(cr) < 1e-6) return null;
        var c = o1 + u1 * (Vec2.Cross(o2 - o1, u2) / cr);
        var r = dim.NumOrNull("r") is > 1e-6 and var rr ? rr : Math.Max((P(dim.Attrs["at"]) - P(dim.Attrs["c"])).Length, 0.5);
        var bis = (u1 + u2).Length > 1e-9 ? (u1 + u2).Normalized() : u1.Perp;
        return (c, c + u1 * r, c + u2 * r, c + bis * r);
    }

    /// <summary>Whether w lies in the smaller sector from u to v.</summary>
    static bool Between(Vec2 u, Vec2 v, Vec2 w)
    {
        var cuv = Vec2.Cross(u, v);
        return cuv >= 0 ? Vec2.Cross(u, w) >= 0 && Vec2.Cross(w, v) >= 0 : Vec2.Cross(u, w) <= 0 && Vec2.Cross(w, v) <= 0;
    }

    /// <summary>
    /// A level dimension's value (follow-up to forum #81): as the project's levels are written (their decimals and trailing
    /// zeros), unless the dimension says its own (levelDecimals, levelZeros); in feet and inches when its style's unit is. Read
    /// from the view's datum (decision 867: relative, absolute or both), or the dimension's own (<c>datum</c>).
    /// </summary>
    public static string LevelText(StyleBook book, Entity dim, double value, string unit, LevelDatum? datum = null)
    {
        Func<double, string> number;
        if (Standards.IsImperial(unit)) number = v => LevelDatum.InUnits(v, unit);
        else
        {
            var decimals = dim.NumOrNull("levelDecimals") is { } d ? (int)Math.Round(d) : book.LevelDecimals;
            var zeros = dim.Str("levelZeros") switch { "keep" => false, "suppress" => true, _ => Standards.SuppressesLevelZeros(book) };
            number = v => LevelDatum.Number(v, decimals, zeros);
        }
        return datum is { } dd ? dd.As(dim.Str("datum")).TextWith(value, number) : number(value);
    }

    /// <summary>
    /// A slope as written: 12.5 %, 30.0°, 1:8; with the style's <paramref name="precision"/> (0–6 decimals) when it gives one,
    /// else (−1) one decimal for a percentage and an angle, up to one for a ratio, as before.
    /// </summary>
    public static string FormatSlope(double ratio, string format, int precision = -1)
    {
        if (double.IsInfinity(ratio)) return "∞";
        var f = format == "auto" ? (ratio < 0.15 ? "%" : "deg") : format;
        // Half up on the written digit, as lengths (issue #180, decision 996): "0.0" one decimal, "0.#" up to one.
        string N(double v, string usual) => precision >= 0 ? Standards.FormatFixed(v, precision) : usual == "0.#" ? Standards.TrimZeros(Standards.FormatFixed(v, 1)) : Standards.FormatFixed(v, 1);
        return f switch
        {
            "deg" => $"{N(Math.Atan(ratio) * 180 / Math.PI, "0.0")}°",
            "ratio" => ratio < 1e-9 ? "0" : $"1:{N(1 / ratio, "0.#")}",
            _ => $"{N(ratio * 100, "0.0")} %",
        };
    }

    /// <summary>An angle as written: the style's <paramref name="precision"/> (0–6 decimals) when it gives one, else (−1) up to one decimal, as before.</summary>
    public static string FormatAngle(double degrees, int precision = -1) =>
        (precision >= 0 ? Standards.FormatFixed(degrees, precision) : Standards.TrimZeros(Standards.FormatFixed(degrees, 1))) + "°";

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        foreach (var dim in c.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "DIMENSION" && x.Str("viewId") == c.View.Id && IsKind(x)))
        {
            var style = Standards.ResolveDim(c.Book, Dimensions.ParamsOf(dim));
            var text = Standards.ResolveText(c.Book, Dimensions.ParamsOf(dim));
            var (value, orphan) = Measure(c, c.Model, dim);
            var color = orphan ? "#c0392b" : style.Color ?? "#000000";
            var mm = c.Mm;
            var w = style.DimLineWeightOr(Pens.Default.Hatch);
            // The extension lines' and the dimension line's own pens (issue #66); unset: as before.
            var extColor = orphan ? color : style.ExtColor ?? color;
            var extW = style.ExtWeightOr(Pens.Default.Hatch);
            var (lineDash, extDash) = (Standards.DashOf(c.Book, style.DimLineType), Standards.DashOf(c.Book, style.ExtLineType));
            var lineColor = orphan ? color : style.DimLineColor ?? color;
            // The value's colour (forum topic 173): the dimension's, else its style's text colour, else its text style's, else the style's.
            var textColor = orphan ? color : Standards.DimTextColor(Dimensions.ParamsOf(dim), style, text) ?? color;
            var mk = new ViewMark(dim.Id);
            // Raised millimetres (forum topic 625) as smaller digits lifted.
            void Label(Vec2 at, string s, double angleDeg = 0, string anchor = "middle", string baseline = "bottom")
            {
                var t = new PenText(at, dim.Str("text") is { Length: > 0 } over ? over : s, text.Height, Standards.ReadableUpDeg(angleDeg), anchor, baseline, text.Bold, text.Font, text.Italic);
                foreach (var piece in style.RaisesMillimetres ? RaisedDigits.Pieces(t, mm) : [t]) mk.Text(piece, textColor);
            }
            // The terminator pointing along dir at its tip (a string's own, DimArrow): its barbs back along it, its tick leaning 45°; "none" draws none.
            void Arrow(Vec2 tip, Vec2 dir) => DimArrow.Draw(mk, style, mm, tip, -dir, -dir.Perp, w, lineColor);
            // Where a radial extension line starts: from the gap (<paramref name="gapStart"/>), or a fixed length back from the
            // dimension line at <paramref name="reach"/> along the ray, never nearer the centre than the gap (issue #66).
            Vec2 Fixed(Vec2 centre, Vec2 ray, double reach, Vec2 gapStart, double from) =>
                style.ExtFixed is > 0 and var f && reach - f * mm > from + style.ExtGap * mm ? centre + ray * (reach - f * mm) : gapStart;
            var (cc, a, b, at) = (P(dim.Attrs["c"]), P(dim.Attrs["a"]), P(dim.Attrs["b"]), P(dim.Attrs["at"]));
            if (dim.Str("dimKind") == "angular" && Held(c.Model, dim) is { } held) (cc, a, b, at) = held;
            switch (dim.Str("dimKind"))
            {
                case "angular":
                {
                    var r = Math.Max((at - cc).Length, 4 * mm);
                    var (u, v) = ((a - cc).Normalized(), (b - cc).Normalized());
                    var (a0, a1) = (Math.Atan2(u.Y, u.X), Math.Atan2(v.Y, v.X));
                    var sweep = value * Math.PI / 180;
                    // Run from the ray that makes the measured sector counter-clockwise.
                    var ccwFromU = (((a1 - a0) % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
                    var start = Math.Abs(ccwFromU - sweep) < 1e-6 ? a0 : a1;
                    // By the one chord rule (Lapin.Geometry/Chords), at least 8 pieces.
                    var n = Chords.Count(r, sweep, 8);
                    var pts = Enumerable.Range(0, n + 1).Select(i => cc + new Vec2(Math.Cos(start + sweep * i / n), Math.Sin(start + sweep * i / n)) * r).ToList();
                    mk.Polyline(pts, false, "DIMENSION", w, lineColor, lineDash);
                    // Extension lines along the rays out to the arc (from the gap, or a fixed length back from the arc), unless left out.
                    foreach (var (k, ray, p) in new[] { (0, u, a), (1, v, b) })
                        if ((p - cc).Length < r && !style.SuppressesExtension(k, 2))
                            mk.Line(Fixed(cc, ray, r, p + ray * (style.ExtGap * mm), (p - cc).Length), cc + ray * (r + style.ExtOver * mm), "DIMENSION", extW, extColor, extDash);
                    Arrow(pts[0], (pts[0] - pts[1]).Normalized());
                    Arrow(pts[^1], (pts[^1] - pts[^2]).Normalized());
                    var mid = start + sweep / 2;
                    var tat = cc + new Vec2(Math.Cos(mid), Math.Sin(mid)) * (r + style.TextGap * mm);
                    Label(tat, FormatAngle(value, style.Precision), mid * 180 / Math.PI - 90);
                    mk.Snaps.AddRange([cc, pts[0], pts[^1]]);
                    break;
                }
                case "radial" or "diameter":
                {
                    var round = Round(c.Model, dim);
                    var centre = round?.C ?? cc;
                    var r = round?.R ?? (a - cc).Length;
                    var dir = ((at - centre).Length > 1e-9 ? at - centre : a - centre).Normalized();
                    if (dir.Length < 1e-9) dir = new Vec2(1, 0);
                    var onCircle = centre + dir * r;
                    var diameter = dim.Str("dimKind") == "diameter";
                    var from = diameter ? centre - dir * r : centre;
                    var to = (at - centre).Length > r ? at : onCircle;
                    mk.Line(from, to, "DIMENSION", w, lineColor, lineDash);
                    Arrow(onCircle, dir);
                    if (diameter) Arrow(centre - dir * r, -dir);
                    var s = (diameter ? "Ø" : "R") + Standards.FormatDimension(value, style);
                    var ang = Math.Atan2(dir.Y, dir.X) * 180 / Math.PI;
                    Label(to + dir * (style.TextGap * mm), s, ang, dir.X >= 0 ? "start" : "end", "middle");
                    mk.Snaps.AddRange([centre, onCircle]);
                    break;
                }
                case "arc":
                {
                    var round = Round(c.Model, dim);
                    var (centre, r, s0, sw) = round is { Arc: { } arc } ? (arc.C, arc.R, arc.Start, arc.Sweep) : (cc, dim.Num("r"), dim.Num("start"), dim.Num("sweep"));
                    if (r < 1e-9 || Math.Abs(sw) < 1e-9) break;
                    var off = Math.Max((at - centre).Length, r + 4 * mm);
                    var n = Chords.Count(off, sw, 8);
                    var pts = Enumerable.Range(0, n + 1).Select(i => centre + new Vec2(Math.Cos(s0 + sw * i / n), Math.Sin(s0 + sw * i / n)) * off).ToList();
                    mk.Polyline(pts, false, "DIMENSION", w, lineColor, lineDash);
                    foreach (var (k, t) in new[] { (0, s0), (1, s0 + sw) })
                    {
                        if (style.SuppressesExtension(k, 2)) continue;
                        var ray = new Vec2(Math.Cos(t), Math.Sin(t));
                        mk.Line(Fixed(centre, ray, off, centre + ray * (r + style.ExtGap * mm), r), centre + ray * (off + style.ExtOver * mm), "DIMENSION", extW, extColor, extDash);
                    }
                    Arrow(pts[0], (pts[0] - pts[1]).Normalized());
                    Arrow(pts[^1], (pts[^1] - pts[^2]).Normalized());
                    var mid = s0 + sw / 2;
                    Label(centre + new Vec2(Math.Cos(mid), Math.Sin(mid)) * (off + style.TextGap * mm), "⌒" + Standards.FormatDimension(value, style), mid * 180 / Math.PI - 90);
                    break;
                }
                case "slope" when c.Kind == "plan" && c.Services is { } cs && SlopeHost(c.Model, cs, c.View, dim) is { Host: { } sh } && SlopeAt(c.Model, cs, c.View, sh, a) is { } on:
                {
                    // A slope tag on a plan (decision 1187): an arrow down the face it stands on, centred on its point, the slope beside
                    // it; on a level face, along its own line.
                    var down = on.Down.Length > 1e-9 ? on.Down : (b - a).Length > 1e-9 ? (b - a).Normalized() : new Vec2(1, 0);
                    var len = 10 * mm;
                    var (p, q) = (a - down * (len / 2), a + down * (len / 2));
                    var n = down.Perp.Y >= 0 ? down.Perp : -down.Perp;
                    mk.Line(p, q, "DIMENSION", w, lineColor);
                    Arrow(q, down);
                    Label(a + n * (style.TextGap * mm), FormatSlope(value, dim.Str("format") ?? "auto", style.Precision), Math.Atan2(down.Y, down.X) * 180 / Math.PI);
                    mk.Snaps.Add(a);
                    break;
                }
                case "slope":
                {
                    var d = b - a;
                    if (d.Length < 1e-9) break;
                    var u = d.Normalized();
                    var down = u.Y <= 0 ? u : -u;
                    var mid = (a + b) * 0.5;
                    var n = u.Perp.Y >= 0 ? u.Perp : -u.Perp;
                    var lift = n * (style.TextGap * mm * 2);
                    var len = Math.Min(d.Length * 0.5, 18 * mm);
                    var (p, q) = (mid - down * (len / 2) + lift, mid + down * (len / 2) + lift);
                    mk.Line(p, q, "DIMENSION", w, lineColor);
                    Arrow(q, down);
                    Label(mid + lift + n * (style.TextGap * mm), FormatSlope(value, dim.Str("format") ?? "auto", style.Precision), Math.Atan2(u.Y, u.X) * 180 / Math.PI);
                    mk.Snaps.AddRange([a, b]);
                    break;
                }
                case "level":
                {
                    // The level mark: a triangle on the point (open, filled or half black, decision 1123), a line out to the text;
                    // or a symbol standing on the point, its {point.elevation} the level.
                    var levelText = LevelText(c.Book, dim, value, style.Unit, LevelDatum.Of(c));
                    var markOf = MarkOf(c.Book, c.Model, dim);
                    if (!Standards.SpotMarkStyles.Contains(markOf))
                    {
                        var written = dim.Str("text") is { Length: > 0 } over ? over : levelText;
                        var z = value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                        SymbolSlots.Draw(c, mk, markOf, a, new Vec2(0, 1), false, 1, "DIMENSION", lineColor, key => key switch
                        {
                            "point.elevation" or "level.elevation" or "attr.level" => (true, written),
                            "point.z" or "level.z" => (true, z),
                            "point.altitude" or "level.altitude" => (true, LevelDatum.Of(c).AltitudeOf(value, c.Book)),
                            _ => (false, null),
                        });
                        mk.Snaps.Add(a);
                        break;
                    }
                    var s = 2.5 * mm;
                    var side = at.X >= a.X ? 1 : -1;
                    var (tl, tr, top) = (a + new Vec2(-s * 0.6, s), a + new Vec2(s * 0.6, s), a + new Vec2(0, s));
                    if (markOf == "filled") mk.Fills.Add(([new[] { a, tl, tr }], lineColor));
                    else if (markOf == "half") mk.Fills.Add(([new[] { a, tl, top }], lineColor));
                    mk.Polyline([a, tl, tr], true, "DIMENSION", w, lineColor);
                    if (markOf == "half") mk.Line(a, top, "DIMENSION", w, lineColor);
                    var end = a + new Vec2(side * Math.Max(Math.Abs(at.X - a.X), 12 * mm), s);
                    mk.Line(a + new Vec2(side * s * 0.6, s), end, "DIMENSION", w, lineColor);
                    Label(a + new Vec2(side * s, s + style.TextGap * mm), levelText, 0, side > 0 ? "start" : "end");
                    mk.Snaps.Add(a);
                    break;
                }
                case "coordinate":
                {
                    // The point marked with a small circle and cross, a leader to a shoulder, the two lines above and below it.
                    var r0 = 1.2 * mm;
                    mk.Polyline(ViewMark.Circle(a, r0, 16), true, "DIMENSION", w, lineColor);
                    mk.Line(a - new Vec2(r0 * 1.6, 0), a + new Vec2(r0 * 1.6, 0), "DIMENSION", w, lineColor).Line(a - new Vec2(0, r0 * 1.6), a + new Vec2(0, r0 * 1.6), "DIMENSION", w, lineColor);
                    var (l1, l2) = CoordinateText(c.Model, a, dim.Str("system"), style.Unit);
                    var side = at.X >= a.X ? 1 : -1;
                    var shoulder = Math.Max(TextMeasure.Width(l1, text), TextMeasure.Width(l2, text)) * mm;
                    var dir = at - a;
                    if (dir.Length > r0) mk.Line(a + dir.Normalized() * r0, at, "DIMENSION", w, lineColor);
                    var end = at + new Vec2(side * shoulder, 0);
                    mk.Line(at, end, "DIMENSION", w, lineColor);
                    var anchor = side > 0 ? "start" : "end";
                    var from = at + new Vec2(side * style.TextGap * mm, 0);
                    mk.Text(new PenText(from + new Vec2(0, style.TextGap * mm), l1, text.Height, 0, anchor, "bottom", text.Bold, text.Font, text.Italic), color);
                    // Both on their baselines (every reader of a drawing honours that): the second a text's height and a gap under the shoulder.
                    mk.Text(new PenText(from - new Vec2(0, style.TextGap * mm + text.Height * mm), l2, text.Height, 0, anchor, "bottom", text.Bold, text.Font, text.Italic), color);
                    mk.Snaps.Add(a);
                    break;
                }
                case "ordinate":
                {
                    mk.Line(a, at, "DIMENSION", w, lineColor);
                    var dir = (at - a).Length > 1e-9 ? (at - a).Normalized() : new Vec2(0, 1);
                    Label(at + dir * (style.TextGap * mm), Standards.FormatDimension(value, style), Math.Atan2(dir.Y, dir.X) * 180 / Math.PI, dir.X >= 0 ? "start" : "end", "middle");
                    mk.Snaps.Add(a);
                    break;
                }
            }
            // A symbol of text alone (a spot level's, decision 1123) draws no line: still drawn.
            if (mk.Lines.Count > 0 || mk.Texts.Count > 0) yield return mk;
        }
    }

    /// <summary>A new dimension of these kinds from the command's arguments (null when the kind is not one of these).</summary>
    public static JsonObject? Attrs(ICommandContext ctx, string viewId, JsonObject a)
    {
        var kind = (string?)a["dimKind"];
        if (kind == null || kind == "linear" || kind == "aligned") return null;
        if (!Kinds.Contains(kind)) throw new CommandException($"„{kind}” is not a kind of dimension (aligned, linear, {string.Join(", ", Kinds)}).");
        var attrs = new JsonObject { ["viewId"] = viewId, ["dimKind"] = kind, ["at"] = J(P(a["at"])) };
        foreach (var k in new[] { "c", "a", "b", "o" }) if (a[k] is JsonArray) attrs[k] = J(P(a[k]));
        if (((string?)a["dimStyle"] ?? ToolDefaults.Style(ctx.Model, "dimStyle")) is { } ds) attrs["dimStyle"] = ds;
        switch (kind)
        {
            case "angular":
                if (a["c"] is null || a["a"] is null || a["b"] is null) throw new CommandException("An angle needs its vertex and a point on each side.");
                // Held on two straight path elements (decision 738): each its element and the way along its axis from the vertex.
                if (a["holds"] is JsonArray held)
                {
                    if (held.Count != 2) throw new CommandException("An angle holds on two elements.");
                    var keep = new JsonArray();
                    foreach (var n in held)
                    {
                        var id = (string?)n?["element"] ?? throw new CommandException("Which element does the angle hold on?");
                        if (ctx.Model.Get(id) is not { } e || e.Attrs["start"] is not JsonArray || e.Attrs["end"] is not JsonArray)
                            throw new CommandException("An angle holds on straight elements with an axis (walls, beams).");
                        keep.Add((JsonNode)new JsonObject { ["element"] = id, ["way"] = (Json.Number(n!["way"]) ?? 1) < 0 ? -1 : 1 });
                    }
                    attrs["holds"] = keep;
                    // Its padlock closed (decision 739): the angle kept from now on, at what it reads.
                    if (a[AngleLocks.Key] is JsonValue lv && lv.TryGetValue<bool>(out var locked) && locked) attrs[AngleLocks.Key] = true;
                    attrs["r"] = Math.Max((P(a["at"]) - P(a["c"])).Length, 0.05);
                    var made = new Entity("", IfcClass.Annotation, "", attrs, "DIMENSION");
                    if (Held(ctx.Model, made) is null) throw new CommandException("The two elements are parallel: there is no angle between them.");
                }
                break;
            case "radial" or "diameter" or "arc":
                if ((string?)a["shape"] is { } sid)
                {
                    var d = Drafts.Require(ctx.Model, sid, editable: false);
                    var shape = Drafts.ShapeOf(d);
                    if (kind == "arc" ? shape is not Arc : shape is not (Circle or Arc)) throw new CommandException(kind == "arc" ? "An arc length is measured on an arc." : "A radius is measured on a circle or an arc.");
                    attrs["shape"] = d.Id;
                }
                else if (kind == "arc")
                {
                    if (Json.Number(a["r"]) is not { } r || Json.Number(a["sweep"]) is not { } sw) throw new CommandException("An arc length needs an arc.");
                    (attrs["r"], attrs["start"], attrs["sweep"]) = (r, Json.Number(a["start"]) ?? 0, sw);
                }
                else if (a["c"] is null || a["a"] is null) throw new CommandException("A radius needs a centre and a point on the circle, or the circle.");
                break;
            case "slope":
                if (a["a"] is null || a["b"] is null) throw new CommandException("A slope needs two points on its line.");
                if ((string?)a["format"] is { } f) attrs["format"] = SlopeFormats.Contains(f) ? f : throw new CommandException($"A slope is written as {string.Join(", ", SlopeFormats)}.");
                // On a plan (forum topic 367, decision 1187): the element under its first point (given, or the one the plan shows
                // there) holds it, its slope read from it; host: false keeps the plan line's own.
                if (Views.Find(ctx.Model, viewId) is { } sv && (sv.Str("kind") ?? "plan") == "plan")
                {
                    if (a[HostKey] is JsonValue shv && shv.TryGetValue<string>(out var shid) && shid.Length > 0)
                        attrs[HostKey] = ctx.Model.Get(shid) is { } she && SlopeAt(ctx.Model, ctx.Services, sv, she, P(a["a"])) != null ? she.Id : throw new CommandException("The point is not on that element.");
                    else if (a[HostKey] is null && SurfaceUnder(ctx.Model, ctx.Services, sv, P(a["a"])) is { } sunder) attrs[HostKey] = sunder.Id;
                    // Told to hold on nothing: kept so, its own line's slope (an old tag without host reads the element under it).
                    else if (a[HostKey] is JsonValue nh && nh.TryGetValue<bool>(out var hold) && !hold) attrs[HostKey] = false;
                }
                break;
            case "level":
                if (a["a"] is null) throw new CommandException("A level needs its point.");
                if (Json.Number(a["z"]) is { } z) attrs["z"] = z;
                // On a plan, without a typed level: the element under the point (given, or the one the plan shows there) holds it (forum topic 364).
                else if (Views.Find(ctx.Model, viewId) is { } lv && (lv.Str("kind") ?? "plan") == "plan")
                {
                    if (a[HostKey] is JsonValue hv && hv.TryGetValue<string>(out var hid) && hid.Length > 0)
                        attrs[HostKey] = ctx.Model.Get(hid) is { } he && (SeenTop(ctx.Model, ctx.Services, lv, he, P(a["a"])) ?? TopAt(ctx.Model, ctx.Services, he, P(a["a"]))) != null ? he.Id : throw new CommandException("The point is not on that element.");
                    else if (a[HostKey] is null && SurfaceUnder(ctx.Model, ctx.Services, lv, P(a["a"])) is { } under) attrs[HostKey] = under.Id;
                }
                // What it reads and its own mark (decision 1123): the structure's top on a layered floor; open, filled, half or a symbol.
                if ((string?)a["reads"] is { } reads && reads != "auto") attrs[ReadsKey] = Readings.Contains(reads) ? reads : throw new CommandException("A spot level reads the finish or the structure (finish, structure).");
                if ((string?)a["mark"] is { Length: > 0 } ownMark) attrs[MarkKey] = MarkUsable(ctx.Model, ownMark) ? ownMark : throw new CommandException($"A spot level's mark is {string.Join(", ", Standards.SpotMarkStyles)} or a symbol.");
                // Its own decimals and trailing zeros over the project's levels' (follow-up to forum #81).
                if (a["decimals"] is { } dn) attrs["levelDecimals"] = Standards.LevelDecimalsOf(dn) ?? throw new CommandException($"A level is written with 0 to {Standards.MaxLevelDecimals} decimals.");
                if ((string?)a["zeros"] is { } zs && zs != "project") attrs["levelZeros"] = zs is "keep" or "suppress" ? zs : throw new CommandException("A level's trailing zeros are kept, suppressed or as the project's.");
                // Its own datum over the view's (decision 867): relative, absolute or both.
                if ((string?)a["datum"] is { } levelDatum && levelDatum != LevelDatum.Project) attrs["datum"] = LevelDatum.ModeOf(levelDatum) ?? throw new CommandException("A level is written relative to ±0.00, as an altitude or both.");
                break;
            case "ordinate":
                if (a["a"] is null) throw new CommandException("An ordinate needs its point.");
                if (a["o"] is null) attrs["o"] = J(new Vec2(0, 0));
                attrs["axis"] = (string?)a["axis"] == "y" ? "y" : "x";
                break;
            case "coordinate":
            {
                if (a["a"] is null) throw new CommandException("A spot coordinate needs its point.");
                var view = Views.Find(ctx.Model, viewId);
                if (view == null || view.Str("kind") is not ("plan" or null)) throw new CommandException("A spot coordinate is written on a plan: a section or elevation has no place on the map.");
                var system = (string?)a["system"] ?? (Location.Survey(ctx.Model) != null ? "map" : "project");
                if (!CoordinateSystems.Contains(system)) throw new CommandException("A spot coordinate reads the map (map), the project base point (project) or the plan's origin (internal).");
                if (system == "map" && Location.Survey(ctx.Model) == null) throw new CommandException("The project has no survey point: Manage → Location ties it to the map first.");
                attrs["system"] = system;
                break;
            }
        }
        return attrs;
    }

    /// <summary>A radius or diameter typed: the drafted circle or arc it holds on takes it.</summary>
    public static void Drive(ICommandContext ctx, Entity dim, double value)
    {
        var kind = dim.Str("dimKind");
        if (kind == "angular" && dim.Attrs["holds"] != null) { DriveAngle(ctx, dim, value); return; }
        if (kind is not ("radial" or "diameter")) throw new CommandException("Only a radius or a diameter held on a drafted circle, or an angle held on two elements, drives it.");
        if (dim.Str("shape") is not { } id || ctx.Model.Get(id) is not { } d) throw new CommandException("The dimension holds on no drafted circle: there is nothing to change.");
        var r = kind == "diameter" ? value / 2 : value;
        if (r <= 0) throw new CommandException("A radius is above zero.");
        Shape next = Drafts.ShapeOf(d) switch
        {
            Circle c => c with { R = r },
            Arc a => a with { R = r },
            _ => throw new CommandException("The dimension holds on no drafted circle."),
        };
        Drafts.Set(ctx, Drafts.Require(ctx.Model, id), next);
    }

    /// <summary>
    /// An angle held on two elements typed (decision 738): the second element turned about the vertex until the angle reads
    /// <paramref name="value"/> degrees, as element.transform turns it (its joins worked out again); one undo step.
    /// </summary>
    static void DriveAngle(ICommandContext ctx, Entity dim, double value)
    {
        if (value <= 0 || value >= 180) throw new CommandException("An angle between two elements is above 0° and under 180°.");
        if (Held(ctx.Model, dim) is not { } held) throw new CommandException("The angle lost one of its elements: there is nothing to turn.");
        var (c, a, b, _) = held;
        var (u, v) = ((a - c).Normalized(), (b - c).Normalized());
        var now = Math.Abs(Math.Atan2(Vec2.Cross(u, v), Vec2.Dot(u, v))) * 180 / Math.PI;
        var turn = (Vec2.Cross(u, v) >= 0 ? 1 : -1) * (value - now);
        if (Math.Abs(turn) < 1e-9) return;
        var id = (string)dim.Attrs["holds"]![1]!["element"]!;
        // Locked (decision 739): kept at the new value from now on, which the lock's follow-up then holds to.
        if (AngleLocks.IsLocked(dim)) AngleLocks.Record(ctx, ctx.Model.Get(dim.Id)!, value);
        var t = ElementTransform.Run(ctx, new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = J(c), ["angle"] = turn });
        ElementTransform.JoinWhatMeets(ctx, t);
    }
}
