using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// The property line and its setback lines (forum topic 384, decision 1168). The property line is a terrain's parcel
/// (<c>civil.setParcel</c>); its setbacks are kept on the terrain beside it (<see cref="Key"/>): each edge of the parcel
/// (from its corner k to the next) a role (front, side, rear: <see cref="Roles"/>), a distance of its own or its role's, and
/// a label of its own. The setback lines are never stored: each edge's line is worked out on every ask, the parcel offset
/// inwards by each edge's distance and the offset edges mitred where they meet (an edge of no distance holds its neighbours'
/// ends on the parcel), so they follow the parcel and the distances. Both draw in every plan of every storey and in the site
/// plans, under the categories <see cref="PropertyCategory"/> and <see cref="SetbackCategory"/> of Visibility / Graphics
/// (hidden, coloured, halftone, their lines by object style per view or view style); their marks are
/// <c>&lt;terrain&gt;:parcel</c> and <c>&lt;terrain&gt;:setback:&lt;edge&gt;</c>, so a click takes the terrain and the ids
/// stay while the parcel keeps its edges. Snaps and dimensions take their lines as any drawn line's.
/// </summary>
public static class PropertyLines
{
    /// <summary>The terrain's attribute holding the setbacks: {roles: {front, side, rear: m}, edges: [{role?, distance?, label?} | null], labels?: bool}.</summary>
    public const string Key = "setbacks";
    public static readonly string[] Roles = ["front", "side", "rear"];
    public const string PropertyCategory = "propertyLines", SetbackCategory = "setbackLines";
    /// <summary>The classes the two categories' line styles are resolved by (<see cref="LineStyles.CategoryOf"/>): no element has them.</summary>
    public const string PropertyClass = "LapinPropertyLine", SetbackClass = "LapinSetbackLine";
    public const string PropertyColor = "#6b4e2e", SetbackColor = "#c0392b";
    static readonly double[] PropertyDash = [6, 2, 1, 2];
    static readonly double[] SetbackDash = [3, 1.5];

    /// <summary>One edge's setback as kept: its role (null: none), its own distance (null: its role's), its own label (null: its role's name).</summary>
    public sealed record Edge(int Index, string? Role, double? Own, string? Label)
    {
        /// <summary>The distance it is set back by (0: none), its own over its role's.</summary>
        public double Distance { get; init; }
    }

    /// <summary>A setback line as worked out: the parcel's edge it belongs to, its distance, the text it is labelled with, its points (one edge, or its chords along an arc).</summary>
    public sealed record Line(int Edge, string? Role, double Distance, string Text, IReadOnlyList<Vec2> Points);

    public static bool Has(Entity t) => t.Attrs[Key] is JsonObject;

    /// <summary>The distance each role gives (absent: none).</summary>
    public static Dictionary<string, double> RoleDistances(Entity t)
    {
        var o = new Dictionary<string, double>();
        if (t.Attrs[Key]?["roles"] is JsonObject roles)
            foreach (var r in Roles)
                if (Json.Number(roles[r]) is { } d && double.IsFinite(d) && d > 0) o[r] = d;
        return o;
    }

    /// <summary>Whether the setback lines carry their distance text (on unless turned off).</summary>
    public static bool Labels(Entity t) => t.Attrs[Key]?["labels"] is not JsonValue v || !v.TryGetValue<bool>(out var b) || b;

    /// <summary>The parcel's corners and its edges' rises.</summary>
    static (List<Vec2> Corners, double[]? Rises) Parcel(Entity t) => (ArcOutline.CornersOf(t, "parcel"), ArcOutline.RisesOf(t, "parcel", Terrains.ParcelArcs));

    /// <summary>Each edge of the terrain's parcel with its setback (empty: no parcel).</summary>
    public static List<Edge> Edges(Entity t)
    {
        var n = Parcel(t).Corners.Count;
        if (n < 3) return [];
        var roles = RoleDistances(t);
        var kept = t.Attrs[Key]?["edges"] as JsonArray;
        var o = new List<Edge>(n);
        for (var k = 0; k < n; k++)
        {
            var row = kept != null && k < kept.Count ? kept[k] as JsonObject : null;
            var role = (string?)row?["role"] is { } r && Roles.Contains(r) ? r : null;
            var own = Json.Number(row?["distance"]) is { } d && double.IsFinite(d) && d >= 0 ? d : (double?)null;
            var label = ((string?)row?["label"])?.Trim() is { Length: > 0 } l ? l : null;
            o.Add(new Edge(k, role, own, label) { Distance = own ?? (role != null && roles.TryGetValue(role, out var rd) ? rd : 0) });
        }
        return o;
    }

    /// <summary>A role's name as a drawing writes it.</summary>
    public static string RoleName(string? role) => role switch { "front" => "Front setback", "side" => "Side setback", "rear" => "Rear setback", _ => "Setback" };

    static string M(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The text a setback line carries: its label (or its role's name) and its distance.</summary>
    public static string TextOf(Edge e) => $"{e.Label ?? RoleName(e.Role)} {M(e.Distance)} m";

    /// <summary>
    /// The setback lines of a terrain's parcel, worked out: the parcel laid in chords (an arc's along it), turned counter-clockwise,
    /// each chord offset inwards by its edge's distance and mitred to the next; one line for each edge set back by more than nothing,
    /// its chords' offset points in the parcel's order. An edge whose offset turns back (the setbacks pass each other) gives none.
    /// </summary>
    public static List<Line> Lines(Entity t) => Lines(t, out _);

    /// <summary>The setback lines, and the outline they close (<paramref name="inside"/>: the parcel offset by every edge's distance, counter-clockwise; null without a parcel).</summary>
    public static List<Line> Lines(Entity t, out IReadOnlyList<Vec2>? inside)
    {
        inside = null;
        var (corners, rises) = Parcel(t);
        if (corners.Count < 3) return [];
        var edges = Edges(t);
        var edgeOf = new List<int>();
        var ring = ArcOutline.Points(corners, rises, edgeOf);
        var n = ring.Count;
        if (n < 3) return [];
        // Counter-clockwise, its chords' edges following: reversed, chord k runs back along chord n−2−k.
        var ccw = Polygon2.SignedArea(ring) >= 0;
        var pts = ccw ? ring : [.. Enumerable.Reverse(ring)];
        var of = ccw ? edgeOf : [.. Enumerable.Range(0, n).Select(k => edgeOf[((n - 2 - k) % n + n) % n])];
        // Inwards: Polygon2.Offset sets out by a positive distance.
        var off = Polygon2.Offset(pts, [.. of.Select(e => -edges[e].Distance)]);
        inside = off;
        var o = new List<Line>();
        foreach (var e in edges)
        {
            if (e.Distance <= 1e-9) continue;
            var chords = Enumerable.Range(0, n).Where(k => of[k] == e.Index).ToList();
            if (chords.Count == 0) continue;
            // The chords of one edge run on round the ring: start after the gap when they wrap past its end.
            var start = chords.FirstOrDefault(k => of[(k - 1 + n) % n] != e.Index, chords[0]);
            var line = new List<Vec2> { off[start] };
            var turned = false;
            for (var i = 0; i < chords.Count; i++)
            {
                var k = (start + i) % n;
                var a = off[k]; var b = off[(k + 1) % n];
                if (Vec2.Dot(b - a, pts[(k + 1) % n] - pts[k]) <= 0) { turned = true; break; }
                line.Add(b);
            }
            if (turned || line.Count < 2) continue;
            // In the parcel's own order, as its edges run.
            if (!ccw) line.Reverse();
            o.Add(new Line(e.Index, e.Role, e.Distance, TextOf(e), line));
        }
        return o;
    }

    /// <summary>The setbacks checked and written onto a terrain's attributes: {roles?, edges?, edge? + role/distance/label, labels?}; null fields cleared.</summary>
    public static void Apply(JsonObject attrs, Entity t, JsonObject a)
    {
        var n = Parcel(t).Corners.Count;
        if (n < 3) throw new CommandException("The terrain has no parcel: draw it first (Parcel), then set it back from its edges.");
        if (a["clear"] is JsonValue cv && cv.TryGetValue<bool>(out var clear) && clear) { attrs.Remove(Key); return; }
        var s = (attrs[Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        static double? Distance(JsonNode? v, string what)
        {
            if (v == null) return null;
            var d = Json.Number(v) ?? throw new CommandException($"{what} is a distance in metres.");
            if (!double.IsFinite(d) || d < 0) throw new CommandException($"{what} must be a distance of nothing or more.");
            if (d > 10_000) throw new CommandException($"{what} is more than 10 km.");
            return d;
        }
        if (a["roles"] is JsonObject roles)
        {
            var r = s["roles"] as JsonObject ?? new JsonObject();
            foreach (var (k, v) in roles)
            {
                if (!Roles.Contains(k)) throw new CommandException($"„{k}” is not a role of a parcel's edge ({string.Join(", ", Roles)}).");
                if (Distance(v, $"The {k} setback") is { } d) r[k] = d; else r.Remove(k);
            }
            s["roles"] = r;
        }
        var edges = s["edges"] as JsonArray ?? new JsonArray();
        void Set(int k, JsonObject row)
        {
            while (edges.Count <= k) edges.Add(null);
            var e = edges[k]?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (f, v) in row)
            {
                switch (f)
                {
                    case "role":
                        var role = (string?)v;
                        if (string.IsNullOrEmpty(role) || role == "none") e.Remove("role");
                        else if (Roles.Contains(role)) e["role"] = role;
                        else throw new CommandException($"„{role}” is not a role of a parcel's edge ({string.Join(", ", Roles)}).");
                        break;
                    case "distance":
                        if (Distance(v, $"Edge {k + 1}'s setback") is { } d) e["distance"] = d; else e.Remove("distance");
                        break;
                    case "label":
                        if (((string?)v)?.Trim() is { Length: > 0 } l) e["label"] = l.Length > 120 ? l[..120] : l; else e.Remove("label");
                        break;
                    case "edge": break;
                    default: throw new CommandException($"„{f}” is not a field of an edge's setback (role, distance, label).");
                }
            }
            edges[k] = e.Count > 0 ? e : null;
        }
        if (a["edges"] is JsonArray given)
        {
            if (given.Count > n) throw new CommandException($"The parcel has {n} edges, not {given.Count}.");
            edges = new JsonArray();
            for (var k = 0; k < given.Count; k++)
                if (given[k] is JsonObject row) Set(k, row);
                else if (given[k] != null) throw new CommandException("Each edge's setback is {role?, distance?, label?} or null.");
        }
        if (a["edge"] != null)
        {
            var k = Json.Number(a["edge"]) is { } ek && ek >= 0 && ek == Math.Floor(ek) && ek < n ? (int)ek : throw new CommandException($"Say which edge of the parcel (0 to {n - 1}).");
            var row = new JsonObject();
            foreach (var f in new[] { "role", "distance", "label" }) if (a.ContainsKey(f)) row[f] = a[f]?.DeepClone();
            Set(k, row);
        }
        while (edges.Count > 0 && edges[^1] == null) edges.RemoveAt(edges.Count - 1);
        if (edges.Count > 0) s["edges"] = edges; else s.Remove("edges");
        if (a["labels"] is JsonValue lv) { if (lv.TryGetValue<bool>(out var on)) { if (on) s.Remove("labels"); else s["labels"] = false; } else throw new CommandException("Labels are true or false."); }
        if (s.Count > 0) attrs[Key] = s; else attrs.Remove(Key);
    }

    /// <summary>The setbacks as a query gives them: each edge with its length, role, distance and text, each line's points, the area they leave.</summary>
    public static JsonObject ToJson(Entity t)
    {
        var (corners, rises) = Parcel(t);
        var lines = Lines(t, out var inside);
        var roles = RoleDistances(t);
        return new JsonObject
        {
            ["id"] = t.Id,
            ["roles"] = new JsonObject(roles.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
            ["labels"] = Labels(t),
            ["edges"] = new JsonArray([.. Edges(t).Select(e => (JsonNode)new JsonObject
            {
                ["index"] = e.Index, ["length"] = Math.Round(ArcOutline.Edge(corners, rises, e.Index).Length, 4), ["role"] = e.Role, ["own"] = e.Own,
                ["distance"] = e.Distance, ["label"] = e.Label, ["text"] = e.Distance > 0 ? TextOf(e) : null,
            })]),
            ["lines"] = new JsonArray([.. lines.Select(l => (JsonNode)new JsonObject
            {
                ["id"] = $"{t.Id}:setback:{l.Edge}", ["edge"] = l.Edge, ["text"] = l.Text,
                ["points"] = new JsonArray([.. l.Points.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4)))]),
            })]),
            // The area inside the setbacks (what may be built on, before any other rule); null when they pass each other.
            ["area"] = inside is { Count: >= 3 } && lines.Count > 0 && ArcOutline.Simple([.. inside]) && Polygon2.SignedArea(inside) > 0 ? Math.Round(Polygon2.SignedArea(inside), 2) : null,
        };
    }

    // ------------------------------------------------------------ drawing

    static bool True(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>How one of the two categories draws in a view: its object style's and the view's lines (projection), its colour or halftone, else the default.</summary>
    sealed record Look(double Width, string Color, double[]? Dash);

    static Look LookOf(ViewContext c, JsonObject? graphics, string category, string cls, double width, string color, double[] dash)
    {
        var m = c.Model;
        var project = Spatial.Project(m);
        var styled = LineStyles.For(project?.Attrs["objectStyles"] as JsonObject, graphics?["categories"] as JsonObject, null,
            LineStyles.ReadTable(project?.Attrs["penTable"]), c.Scale, c.Book.LineTypes)?.Invoke(LineRole.Projection, cls, null);
        var row = graphics?["categories"]?[category];
        var g = CategoryGraphics.From(row);
        var col = True(row?["halftone"]) ? Halftones.ColorOf(m) : styled?.Color ?? g?.LineColor ?? color;
        var w = styled?.WidthMm ?? Pens.WeightMm(g?.LineWeight) ?? width;
        return new Look(w, col, styled?.Dash ?? dash);
    }

    /// <summary>
    /// The property lines and the setback lines in a plan: every terrain's parcel, in a plan of any storey and in a site plan
    /// (the area and, in a site plan, the corners' numbers where the terrain is drawn: its storey's plans and the site plans),
    /// and its setback lines with their distance along them when they are labelled.
    /// </summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c, string? storey, TextStyle text)
    {
        if (c.Kind != "plan") yield break;
        var m = c.Model;
        var site = SitePlans.Of(c.View);
        var graphics = GraphicsSets.Of(m, c.View);
        var hidden = (c.View.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        Look? property = null, setback = null;
        foreach (var t in Terrains.All(m))
        {
            if (hidden.Contains(t.Id)) continue;
            var parcel = ArcOutline.BuiltOf(t, "parcel", Terrains.ParcelArcs);
            if (parcel.Count < 3) continue;
            var own = site != null || Spatial.StoreyOf(m, t.Id)?.Id == storey;
            // The property line: dash-dotted; a site view that highlights the project draws it in its colour, twice as heavy.
            var pl = property ??= LookOf(c, graphics, PropertyCategory, PropertyClass, Pens.Default.Cut, PropertyColor, PropertyDash);
            var mk = new ViewMark($"{t.Id}:parcel") { Data = new JsonObject { ["category"] = PropertyCategory } };
            if (site != null && SitePlans.Highlight(c.View) && pl.Color == PropertyColor) mk.Polyline(parcel, true, "PARCEL", pl.Width * 2, SitePlans.ProjectColor, pl.Dash);
            else mk.Polyline(parcel, true, "PARCEL", pl.Width, pl.Color, pl.Dash);
            var corners = ArcOutline.CornersOf(t, "parcel");
            mk.Snaps.AddRange(corners);
            if (own)
            {
                var centre = new Vec2(parcel.Average(p => p.X), parcel.Average(p => p.Y));
                var tc = pl.Color == SitePlans.ProjectColor ? PropertyColor : pl.Color;
                mk.Text(new PenText(centre, $"S = {ArcOutline.AreaOf(t, "parcel", Terrains.ParcelArcs):0.0} m²", text.Height, 0, "middle", "middle", true, text.Font), tc);
                // On a site plan its corners are numbered, as the coordinate inventory lists them (ParcelCoordinates).
                if (site == SitePlans.Situation)
                    for (var k = 0; k < corners.Count; k++)
                    {
                        var away = corners[k] - centre;
                        var at = corners[k] + (away.Length > 1e-9 ? away.Normalized() : new Vec2(1, 0)) * (2.5 * c.Mm);
                        mk.Text(new PenText(at, (k + 1).ToString(CultureInfo.InvariantCulture), text.Height * 0.8, 0, "middle", "middle", false, text.Font), tc);
                    }
            }
            yield return mk;
            if (!Has(t)) continue;
            var labels = Labels(t);
            var sl = setback ??= LookOf(c, graphics, SetbackCategory, SetbackClass, Pens.Default.Seen, SetbackColor, SetbackDash);
            foreach (var line in Lines(t))
            {
                var lm = new ViewMark($"{t.Id}:setback:{line.Edge}") { Data = new JsonObject { ["category"] = SetbackCategory } };
                lm.Polyline(line.Points, false, "SETBACK", sl.Width, sl.Color, sl.Dash);
                lm.Snaps.Add(line.Points[0]);
                lm.Snaps.Add(line.Points[^1]);
                if (labels && Middle(line.Points) is var (at, dir, length) && length > 1e-6)
                {
                    // Along the line, upright, between it and the parcel's edge it is set back from.
                    var deg = LabelParts.Upright(Math.Atan2(dir.Y, dir.X) * 180 / Math.PI);
                    var across = new Vec2(-dir.Y, dir.X);
                    var edge = ArcOutline.Edge(corners, ArcOutline.RisesOf(t, "parcel", Terrains.ParcelArcs), line.Edge);
                    var toEdge = edge.PointAt(Math.Clamp(edge.Project(at), 0, edge.Length)) - at;
                    var side = Vec2.Dot(toEdge, across) >= 0 ? across : across * -1;
                    var gap = (text.Height * 0.4 + 0.6) * c.Mm;
                    lm.Text(new PenText(at + side * gap, line.Text, text.Height * 0.8, deg, "middle", "middle", false, text.Font), sl.Color);
                }
                yield return lm;
            }
        }
    }

    /// <summary>A polyline's middle point, its direction there and its length.</summary>
    static (Vec2 At, Vec2 Dir, double Length) Middle(IReadOnlyList<Vec2> pts)
    {
        double total = 0;
        for (var i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).Length;
        var half = total / 2;
        double acc = 0;
        for (var i = 1; i < pts.Count; i++)
        {
            var seg = pts[i] - pts[i - 1];
            var len = seg.Length;
            if (len > 1e-12 && acc + len >= half - 1e-12) return (pts[i - 1] + seg * ((half - acc) / len), seg * (1 / len), total);
            acc += len;
        }
        return (pts[0], new Vec2(1, 0), total);
    }
}
