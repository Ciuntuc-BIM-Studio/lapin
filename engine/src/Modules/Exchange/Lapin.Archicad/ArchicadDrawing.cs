using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Archicad;

/// <summary>
/// What a read of Archicad's 2D needs beside the elements' details (decision 882, A4; Q3 answered yes on 26.11.2026): the pens the
/// elements name (colour, width on paper: Tapir's <c>GetPens</c>, else the model pen set's from <c>GetPenTables</c>), the line types and fills by guid (names; a fill's kind), and each
/// linear dimension's witness points (<c>GetDimensionData</c>).
/// </summary>
public sealed record ArchicadDrawingData(IReadOnlyDictionary<int, (string Color, double Width)> Pens, IReadOnlyDictionary<string, string> LineTypes,
    IReadOnlyDictionary<string, (string Name, string? Kind)> Fills, IReadOnlyDictionary<string, JsonObject> Dimensions)
{
    public static readonly ArchicadDrawingData None = new(new Dictionary<int, (string, double)>(), new Dictionary<string, string>(), new Dictionary<string, (string, string?)>(), new Dictionary<string, JsonObject>());
}

/// <summary>
/// Archicad's 2D elements as Lapin's drafting on their story's plan (decision 882, A4), through the drafting module's
/// <see cref="IDraftingImport"/>: lines, polylines (their arcs as arcs), arcs, circles and ellipses, hatches (their fill the
/// project's nearest pattern, <see cref="IDraftingImport.Pattern"/>; a solid one solid; their contour when it is drawn), texts,
/// text labels (their text and leader) and linear dimensions. Each keeps its pen's colour and width and its line type (the nearest
/// of Lapin's: continuous, dashed, dotted, dash-dot), its Archicad layer as a drafting layer of that name (and in its
/// <c>archicad</c> attribute), and comes in again in place by its guid. Left out, counted: splines (Tapir gives their points, not the
/// curve Archicad draws through them), symbol labels, and radial, angle and level dimensions.
/// </summary>
public static class ArchicadDrawing
{
    /// <summary>The 2D types a receive brings when it brings the drawing.</summary>
    public static readonly HashSet<string> Types = ["Line", "PolyLine", "Arc", "Circle", "Hatch", "Text", "Label", "Dimension"];

    /// <summary>The 2D types counted as left out, and why.</summary>
    public static string? LeftOut(string type) => type switch
    {
        "Spline" => "a spline (Tapir gives its points, not the curve Archicad draws through them)",
        "RadialDimension" or "AngleDimension" or "LevelDimension" => "a radial, angle or level dimension (Lapin's drafting makes linear ones from Archicad)",
        _ => null,
    };

    public static bool Is(ArchicadElement e) => Types.Contains(e.Type);

    static Vec2 P(JsonNode? n) => new(Json.Number(n?["x"]) ?? 0, Json.Number(n?["y"]) ?? 0);

    static double N(JsonObject d, string key, double fallback = 0) => Json.Number(d[key]) ?? fallback;

    /// <summary>The pens, line types, fills and dimensions the read's 2D elements name (each command once, only when some are there).</summary>
    public static ArchicadDrawingData Read(ArchicadClient c, IReadOnlyList<(string Guid, JsonObject Detail)> keep, List<string> notes, CancellationToken ct)
    {
        var drawn = keep.Where(k => Types.Contains((string?)k.Detail["type"] ?? "")).ToList();
        if (drawn.Count == 0) return ArchicadDrawingData.None;
        var pens = new HashSet<int>();
        var fills = new HashSet<string>();
        void Collect(JsonNode? n)
        {
            switch (n)
            {
                case JsonObject o:
                    foreach (var (k, v) in o)
                    {
                        if (v is JsonValue && k.EndsWith("Pen", StringComparison.Ordinal) || k is "pen" or "linePenIndex" or "penIndex" or "fillPenIndex" or "fillBackgroundPenIndex" or "contourPenIndex" or "textPen")
                            if (Json.Number(v) is { } p && p >= 1 && p <= 255) pens.Add((int)p);
                        if (k == "fillId" && (string?)v?["guid"] is { } fg) fills.Add(fg);
                        Collect(v);
                    }
                    break;
                case JsonArray a: foreach (var v in a) Collect(v); break;
            }
        }
        foreach (var (_, d) in drawn) Collect(d["details"]);
        var dims = drawn.Where(k => (string?)k.Detail["type"] == "Dimension").Select(k => k.Guid).ToList();
        var dimData = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        if (dims.Count > 0)
            try
            {
                var list = c.Each("GetDimensionData", dims, "dimensionsData", b => new JsonObject { ["elements"] = b }, c.Batch, ct);
                for (var i = 0; i < dims.Count && i < list.Count; i++)
                    if (list[i] is JsonObject dd)
                    {
                        dimData[dims[i]] = dd;
                        if (Json.Number(dd["linePen"]) is { } lp && lp >= 1) pens.Add((int)lp);
                    }
            }
            catch (CommandException ex) { notes.Add($"The dimensions' witness points were not read ({ex.Message}): the dimensions are left out."); }
        var penTable = new Dictionary<int, (string, double)>();
        if (pens.Count > 0)
            try
            {
                foreach (var p in (c.Tapir("GetPens", new JsonObject { ["indices"] = new JsonArray([.. pens.Order().Select(x => (JsonNode)x)]) }, ct)?["pens"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (Json.Number(p["index"]) is not { } ix) continue;
                    static int B(JsonNode? x) => (int)Math.Round(Math.Clamp(Json.Number(x) ?? 0, 0, 1) * 255);
                    var col = p["color"];
                    penTable[(int)ix] = ($"#{B(col?["red"]):x2}{B(col?["green"]):x2}{B(col?["blue"]):x2}", Json.Number(p["width"]) ?? 0.25);
                }
            }
            catch (CommandException ex)
            {
                // Tapir's schemas name no GetPens: the pen set active for model views instead (GetPenTables, report #385).
                var penNotes = new List<string>();
                var (table, _) = ArchicadGraphics.ModelPens(c, penNotes, ct);
                foreach (var (ix, pen) in table) if (pens.Contains(ix)) penTable[ix] = pen;
                if (penTable.Count == 0) notes.Add($"Archicad's pens were not read ({ex.Message}): the 2D drawing takes its layers' colours and pens.");
            }
        var lineTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var l in (c.Tapir("GetAttributesByType", new JsonObject { ["attributeType"] = "Line" }, ct)?["attributes"] as JsonArray ?? []).OfType<JsonObject>())
                if ((string?)l["attributeId"]?["guid"] is { } g) lineTypes[g] = (string?)l["name"] ?? "";
        }
        catch (CommandException) { }
        var fillTable = new Dictionary<string, (string, string?)>(StringComparer.OrdinalIgnoreCase);
        if (fills.Count > 0)
            try
            {
                var r = c.Tapir("GetFills", new JsonObject
                {
                    ["attributeIds"] = new JsonArray([.. fills.Order(StringComparer.Ordinal).Select(g => (JsonNode)new JsonObject { ["attributeId"] = new JsonObject { ["guid"] = g } })]),
                    ["fields"] = new JsonArray("name", "subType"),
                }, ct);
                foreach (var fo in (r?["fills"] as JsonArray ?? []).OfType<JsonObject>())
                    if ((string?)fo["attributeId"]?["guid"] is { } g) fillTable[g] = ((string?)fo["name"] ?? "", (string?)fo["subType"]);
            }
            catch (CommandException ex) { notes.Add($"Archicad's fills were not read ({ex.Message}): the hatches are drawn with 45° lines."); }
        return new ArchicadDrawingData(penTable, lineTypes, fillTable, dimData);
    }

    /// <summary>A line type's name as the nearest of Lapin's: dashed, dotted, dash-dot, else continuous.</summary>
    public static string LineType(string? name)
    {
        var n = (name ?? "").ToLowerInvariant();
        if (n.Length == 0 || n.Contains("solid")) return "continuous";
        if (n.Contains("dash") && n.Contains("dot") || n.Contains("center") || n.Contains("centre") || n.Contains("axis") || n.Contains("chain")) return "dashdot";
        if (n.Contains("dot")) return "dotted";
        if (n.Contains("dash") || n.Contains("hidden")) return "dashed";
        return "continuous";
    }

    static DraftStyle Style(ArchicadDrawingData data, JsonNode? pen, JsonNode? lineType = null)
    {
        string? color = null; double? width = null;
        if (Json.Number(pen) is { } p && data.Pens.TryGetValue((int)p, out var pe)) (color, width) = (pe.Color, pe.Width);
        var lt = (string?)lineType?["guid"] is { } g && data.LineTypes.TryGetValue(g, out var ln) ? LineType(ln) : null;
        return new DraftStyle(color, width, lt);
    }

    /// <summary>
    /// The arc of a polygon's or polyline's segment from <paramref name="a"/> to <paramref name="b"/> that Archicad's <c>arcAngle</c>
    /// gives (positive: the arc on the right-hand side of the segment): its centre, radius, and its start and end angles anticlockwise.
    /// </summary>
    public static (Vec2 Centre, double Radius, double Start, double End) ArcOf(Vec2 a, Vec2 b, double arcAngle)
    {
        var chord = (b - a).Length;
        var t = Math.Abs(arcAngle);
        var r = chord / (2 * Math.Sin(t / 2));
        var u = (b - a).Normalized();
        var left = new Vec2(-u.Y, u.X);
        var side = arcAngle > 0 ? -1.0 : 1.0;
        var h = r * (1 - Math.Cos(t / 2));
        var apex = (a + b) * 0.5 + left * (side * h);
        var c = apex - left * (side * r);
        double Ang(Vec2 p) => Math.Atan2(p.Y - c.Y, p.X - c.X);
        double Norm(double x) { while (x < 0) x += 2 * Math.PI; while (x >= 2 * Math.PI) x -= 2 * Math.PI; return x; }
        var (sa, sb, sp) = (Ang(a), Ang(b), Ang(apex));
        // Anticlockwise from a to b holds the apex, or the other way.
        return Norm(sp - sa) <= Norm(sb - sa) ? (c, r, sa, sb) : (c, r, sb, sa);
    }

    /// <summary>A polygon's points with its arcs (Archicad's <c>arcs</c>/<c>polygonArcs</c>) followed by chords (<see cref="Chords"/>).</summary>
    public static List<Vec2> Loop(List<Vec2> pts, JsonArray? arcs, bool closed)
    {
        var bySeg = new Dictionary<int, double>();
        foreach (var x in (arcs ?? []).OfType<JsonObject>())
            if (Json.Number(x["begIndex"]) is { } bi && Json.Number(x["arcAngle"]) is { } aa && Math.Abs(aa) > 1e-9) bySeg[(int)bi] = aa;
        if (bySeg.Count == 0) return pts;
        var o = new List<Vec2>();
        var n = pts.Count;
        for (var i = 0; i < (closed ? n : n - 1); i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % n]);
            o.Add(a);
            if (!bySeg.TryGetValue(i, out var angle) || (b - a).Length < 1e-9) continue;
            var (c, r, s, e) = ArcOf(a, b, angle);
            var sweep = e - s; while (sweep <= 0) sweep += 2 * Math.PI;
            var steps = Chords.Count(r, sweep, 2);
            // From a to b: anticlockwise when a is the start, else back.
            var forward = (new Vec2(Math.Cos(s), Math.Sin(s)) * r + c - a).Length < 1e-6;
            for (var k = 1; k < steps; k++)
            {
                var ang = forward ? s + sweep * k / steps : e - sweep * k / steps;
                o.Add(c + new Vec2(Math.Cos(ang), Math.Sin(ang)) * r);
            }
        }
        if (!closed) o.Add(pts[^1]);
        return o;
    }

    /// <summary>
    /// One 2D element drawn on its plan: its entities (the first <paramref name="id"/>, the others derived from it), each with
    /// <paramref name="meta"/> as its <c>archicad</c> attribute; none (with why) for what is left out.
    /// </summary>
    public static (List<string> Made, string? Why) Make(IEdit edit, IDraftingImport draft, ArchicadModel a, ArchicadElement el, string id, string viewId, JsonObject meta, Vec2 shift)
    {
        var d = el.Details;
        var data = a.Drawing;
        var layerName = a.Layers.TryGetValue(el.Layer, out var ln) && ln.Length > 0 ? ln : "Archicad";
        var layer = draft.Layer(edit, layerName);
        var made = new List<string>();
        var n = 0;
        JsonObject Extra() => new() { [ArchicadReceive.Key] = meta.DeepClone(), ["source"] = $"Archicad: {a.Source.Label}" };
        string Next() => n++ == 0 ? id : ArchicadForeign.Derived(id, $"part {n}");
        void Keep(Entity? e) { if (e != null) made.Add(e.Id); else n--; }
        Vec2 At(JsonNode? p) => P(p) + shift;
        switch (el.Type)
        {
            case "Line":
                Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Line(At(d["begCoordinate"]), At(d["endCoordinate"])), layer, Style(data, d["linePenIndex"], d["lineTypeId"]), Extra()));
                break;
            case "PolyLine":
            {
                var pts = (d["coordinates"] as JsonArray ?? []).Select(At).ToList();
                var closed = pts.Count > 2 && (pts[0] - pts[^1]).Length < 1e-9;
                if (closed) pts.RemoveAt(pts.Count - 1);
                if (pts.Count < 2) return ([], "an empty polyline");
                var style = Style(data, d["linePenIndex"], d["lineTypeId"]);
                var arcs = (d["arcs"] as JsonArray ?? []).OfType<JsonObject>().Where(x => Math.Abs(N(x, "arcAngle")) > 1e-9).ToDictionary(x => (int)N(x, "begIndex"), x => N(x, "arcAngle"));
                var segs = closed ? pts.Count : pts.Count - 1;
                if (arcs.Count == 0) { Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Polyline(pts, closed), layer, style, Extra())); break; }
                // Straight runs as polylines, each arc as an arc.
                var run = new List<Vec2> { pts[0] };
                void Flush() { if (run.Count >= 2) Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Polyline([.. run], false), layer, style, Extra())); }
                for (var i = 0; i < segs; i++)
                {
                    var (p, q) = (pts[i], pts[(i + 1) % pts.Count]);
                    if (arcs.TryGetValue(i, out var angle))
                    {
                        Flush();
                        var (c, r, s, e) = ArcOf(p, q, angle);
                        Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Arc(c, r, s, e), layer, style, Extra()));
                        run = [q];
                    }
                    else run.Add(q);
                }
                Flush();
                break;
            }
            case "Arc":
            case "Circle":
            {
                var c = At(d["origin"]);
                var r = N(d, "radius");
                var ratio = N(d, "ratio", 1);
                var style = Style(data, d["linePenIndex"], d["lineTypeId"]);
                var whole = el.Type == "Circle" || d["begAngle"] == null;
                var (s, e) = (N(d, "begAngle"), N(d, "endAngle", 2 * Math.PI));
                DraftCurve curve = Math.Abs(ratio - 1) < 1e-9
                    ? whole ? DraftCurve.Circle(c, r) : DraftCurve.Arc(c, r, s, e)
                    : new DraftCurve("ellipse", [], Centre: c, Radius: r, Start: whole ? 0 : s, End: whole ? 2 * Math.PI : e, Ratio: ratio > 1e-9 ? 1 / ratio : 1, Angle: N(d, "angle"));
                Keep(draft.Curve(edit, Next(), viewId, curve, layer, style, Extra()));
                break;
            }
            case "Hatch":
            {
                var outline = Loop((d["coordinates"] as JsonArray ?? []).Select(At).ToList() is var o && o.Count > 1 && (o[0] - o[^1]).Length < 1e-9 ? o[..^1] : o, d["arcs"] as JsonArray, true);
                var loops = new List<IReadOnlyList<Vec2>> { outline };
                foreach (var h in (d["holes"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var hp = ArchicadForeign.Polygon(h["polygonOutline"] ?? h["polygonCoordinates"]).Select(q => q + shift).ToList();
                    if (hp.Count >= 3) loops.Add(Loop(hp, h["polygonArcs"] as JsonArray, true));
                }
                if (outline.Count < 3) return ([], "an empty hatch");
                var fill = (string?)d["fillId"]?["guid"] is { } fg && data.Fills.TryGetValue(fg, out var fv) ? fv : ((string Name, string? Kind)?)null;
                var material = (string?)d["buildingMaterialId"]?["guid"] is { } bg && a.BuildingMaterials.TryGetValue(bg, out var bm) ? bm : null;
                var foreground = Style(data, d["fillPenIndex"]);
                if (d["foregroundColor"] is JsonObject fc) foreground = foreground with { Color = Color(fc) };
                var orient = d["fillOrientation"] as JsonObject;
                var angle = orient != null ? Math.Atan2(N(orient, "matrix10"), N(orient, "matrix00", 1)) * 180 / Math.PI : 0;
                if (fill?.Kind == "Empty")
                {
                    // An empty fill shows its background only.
                    var back = Style(data, d["fillBackgroundPenIndex"]);
                    if (d["backgroundColor"] is JsonObject bc) back = back with { Color = Color(bc) };
                    if (N(d, "fillBackgroundPenIndex") > 0 || d["backgroundColor"] is JsonObject) Keep(draft.Hatch(edit, Next(), viewId, loops, "SOLID", 0, layer, back with { Weight = null }, Extra()));
                }
                else
                {
                    var pattern = fill?.Kind == "Solid" ? "SOLID" : draft.Pattern(edit.Model, fill?.Name ?? material ?? "");
                    Keep(draft.Hatch(edit, Next(), viewId, loops, pattern, pattern == "SOLID" ? 0 : angle, layer, foreground with { Weight = null, LineType = null }, Extra()));
                }
                // Its contour, where Archicad draws one.
                if (N(d, "contourPenIndex") > 0)
                {
                    var cs = Style(data, d["contourPenIndex"], d["contourLineTypeId"]);
                    foreach (var l in loops) Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Polyline(l, true), layer, cs, Extra()));
                }
                break;
            }
            case "Text":
            {
                var text = (string?)d["text"] ?? "";
                var style = d["style"] as JsonObject;
                var align = ((string?)d["justification"] ?? (string?)style?["justification"]) switch { "Center" => "center", "Right" => "right", _ => "left" };
                Keep(draft.Text(edit, Next(), viewId, At(d["position"]), text, N(d, "height", Json.Number(style?["height"]) ?? 2.5), N(d, "angle") * 180 / Math.PI, align, layer,
                    Style(data, d["pen"] ?? style?["penIndex"]), Extra()));
                break;
            }
            case "Label":
            {
                if ((string?)d["labelClass"] != "Text") return ([], "a symbol label (a library part's 2D)");
                var style = d["style"] as JsonObject;
                var text = (string?)d["text"] ?? "";
                var tip = At(d["begCoordinate"]); var mid = At(d["midCoordinate"]); var end = At(d["endCoordinate"]);
                var align = ((string?)style?["justification"]) switch { "Center" => "center", "Right" => "right", _ => "left" };
                Keep(draft.Text(edit, Next(), viewId, end, text, Json.Number(style?["height"]) ?? 2.5, (Json.Number(style?["angle"]) ?? 0) * 180 / Math.PI, align, layer, Style(data, style?["penIndex"]), Extra()));
                if (d["hasLeaderLine"] is JsonValue hv && hv.TryGetValue<bool>(out var has) && has)
                {
                    var leader = d["leaderLine"] as JsonObject;
                    List<Vec2> pts = (mid - tip).Length > 1e-9 && (end - mid).Length > 1e-9 ? [tip, mid, end] : [tip, end];
                    Keep(draft.Curve(edit, Next(), viewId, DraftCurve.Polyline(pts, false), layer, Style(data, leader?["pen"], leader?["lineTypeId"]), Extra()));
                }
                break;
            }
            case "Dimension":
            {
                if (!data.Dimensions.TryGetValue(el.Guid, out var dd)) return ([], "a dimension whose witness points Archicad did not give");
                if ((string?)dd["appearance"] is { } ap && ap != "Linear") return ([], "a cumulative, baseline or elevation dimension (Lapin's drafting makes linear ones from Archicad)");
                var pts = (dd["witnessPoints"] as JsonArray ?? []).OfType<JsonObject>().Select(w => At(w["coordinate"])).ToList();
                var dir = P(dd["direction"]);
                if (pts.Count < 2) return ([], "a dimension of fewer than two points");
                Keep(draft.Dimension(edit, Next(), viewId, pts, At(dd["dimensionLinePosition"]), dir.Length > 1e-9 ? dir : null, layer, Style(data, dd["linePen"]), Extra()));
                break;
            }
            default: return ([], LeftOut(el.Type) ?? "a 2D element Lapin does not draw");
        }
        return made.Count == 0 ? ([], "nothing Lapin can draw") : (made, null);
    }

    static string Color(JsonObject c)
    {
        static int B(JsonNode? x) => (int)Math.Round(Math.Clamp(Json.Number(x) ?? 0, 0, 1) * 255);
        return $"#{B(c["red"]):x2}{B(c["green"]):x2}{B(c["blue"]):x2}";
    }
}
