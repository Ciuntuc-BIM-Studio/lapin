using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Where a section's marker shows (docs/sections.md, decision 223): in every plan, and in every other section and
/// elevation whose window its plane crosses, as a trace (a fine dashed line where the plane cuts the view, the name
/// and an arrow looking the section's way at the top), never in itself. Each section sits on a marker layer
/// (<c>markerLayer</c>, "Sections" unless set); each view says what it hides, by section or by layer
/// (<c>sectionMarkers: {hidden: [ids], hiddenLayers: [names]}</c>; everything shown when absent). A section says where
/// its own marker shows (in-app report 244, decision 1571: one made for a shop drawing marked on every plan, hidden one plan
/// at a time): <c>markShownIn</c> "all" (absent: every view, as always), "views" (only the views in <c>markViews</c>; a level's
/// default plan <c>plan:&lt;storey&gt;</c> there stands for that level's floor plan, saved or not) or "none"; each view's own
/// hiding still applies. A section a shop drawing makes starts at "views" (decision 1631), its drawing's own views counting as
/// listed, so it never marks the project's plans unless the user says so.
/// </summary>
public static class SectionMarkers
{
    public const string DefaultLayer = "Sections";
    public const string Key = "sectionMarkers";
    public const string ShownInKey = "markShownIn";
    public const string ViewsKey = "markViews";
    public static readonly string[] ShownInChoices = ["all", "views", "none"];

    /// <summary>The views a section's marker is limited to (<c>markViews</c>).</summary>
    public static HashSet<string> MarkViews(Entity section) =>
        section.Attrs[ViewsKey] is JsonArray a ? a.Select(x => (string?)x).OfType<string>().ToHashSet() : [];

    /// <summary>Whether the section's own setting lets its marker show in the view (<c>markShownIn</c>).</summary>
    public static bool OwnSettingShows(IModelView m, Entity view, Entity section) => section.Str(ShownInKey) switch
    {
        "none" => false,
        "views" => MarkViews(section) is var only && (only.Contains(view.Id)
            || view.Str("storeyId") is { } sid && only.Contains(StoreyPlans.Prefix + sid) && StoreyPlans.Of(m, sid)?.Id == view.Id
            // A shop drawing's section (decision 1631): the drawing's own views count as listed.
            || section.Str("shopDrawing") is { Length: > 0 } sd && view.Str("shopDrawing") == sd),
        _ => true,
    };

    /// <summary>
    /// A marker's symbol size and text height (paper mm, decisions 455, 460): the section's or elevation's own
    /// (<c>markSize</c>, <c>markTextSize</c>), else the drafting standards' for its kind (<see cref="StyleBook.SectionMarkSize"/>
    /// and the rest), else 10 mm and the text style's height.
    /// </summary>
    public static (double Size, double Text) Sizes(StyleBook book, Entity marked, TextStyle text)
    {
        var elevation = marked.Str("kind") == "elevation";
        return (Standards.MarkValue(marked.Attrs["markSize"], Standards.MinMarkSize, Standards.MaxMarkSize) ?? (elevation ? book.ElevationMarkSize : book.SectionMarkSize) ?? Standards.DefaultMarkSize,
            Standards.MarkValue(marked.Attrs["markTextSize"], Standards.MinMarkText, Standards.MaxMarkText) ?? (elevation ? book.ElevationMarkText : book.SectionMarkText) ?? text.Height);
    }

    public static string LayerOf(Entity section) => section.Str("markerLayer") is { Length: > 0 } l ? l : DefaultLayer;

    /// <summary>What the view hides: the sections by id, and the layers by name.</summary>
    public static (HashSet<string> Hidden, HashSet<string> HiddenLayers) Of(Entity view)
    {
        static HashSet<string> Set(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x).OfType<string>().ToHashSet() : [];
        var o = view.Attrs[Key] as JsonObject;
        return (Set(o?["hidden"]), Set(o?["hiddenLayers"]));
    }

    public static bool Shows(IModelView m, Entity view, Entity section)
    {
        // A callout's detail of a section is marked by its callout, not by a line of its own (forum topic 107).
        if (Callouts.IsDetail(section)) return false;
        if (!OwnSettingShows(m, view, section)) return false;
        var (hidden, layers) = Of(view);
        return !hidden.Contains(section.Id) && !layers.Contains(LayerOf(section));
    }

    static JsonObject? ToJson(HashSet<string> hidden, HashSet<string> layers)
    {
        if (hidden.Count == 0 && layers.Count == 0) return null;
        var o = new JsonObject();
        if (hidden.Count > 0) o["hidden"] = new JsonArray(hidden.Order().Select(x => (JsonNode)x).ToArray());
        if (layers.Count > 0) o["hiddenLayers"] = new JsonArray(layers.Order().Select(x => (JsonNode)x).ToArray());
        return o;
    }

    /// <summary>The views that keep what they show: plans, sections and elevations of their own (never an implicit plan, nor the 3D).</summary>
    public static bool Keeps(Entity view) => view.Class == Views.Class && view.Str("kind") is "plan" or "section" or "elevation";

    static Entity Target(IModelView m, string? id) =>
        m.Get(id ?? "") is { } v && Keeps(v) ? v : throw new CommandException("Section markers are shown or hidden on a plan, a section or an elevation of its own.");

    /// <summary>
    /// Where the sections' planes cut this section or elevation: one trace per piece of each other section, within the
    /// view's extent (a developed view piece by piece), a spanned piece (one of a jogged section) only between its ends.
    /// </summary>
    public static IEnumerable<ViewMark> Traces(ViewContext c)
    {
        var m = c.Model;
        if (c.Kind is not ("section" or "elevation") || c.View.Str("kind") == RefPlanes.Kind || c.Drawing.Bounds is not { } bounds) yield break;
        var sections = m.OfClass(Views.Class).Where(v => v.Str("kind") == "section" && v.Id != c.View.Id && Shows(m, c.View, v)).ToList();
        if (sections.Count == 0) yield break;
        var k = c.Scale / 100;
        var text = Standards.ResolveText(c.Book, []);
        var margin = 1.0 * k;
        var (x0, x1, y0, y1) = (bounds.Min.X - margin, bounds.Max.X + margin, bounds.Min.Y - margin, bounds.Max.Y + margin);
        var frames = Views.ViewPlanes(c, x0, x1);
        foreach (var v in sections)
        {
            var (size, textHeight) = Sizes(c.Book, v, text);
            var u = size * c.Mm;
            var (arrow, head) = (0.7 * u, 0.25 * u);
            var (path, _, _) = SectionPaths.Resolve(m, c.Services, v);
            if (path == null) continue;
            // Its cuts: a projected jogged section's parallel pieces only (its jogs cut nothing), a developed one's every piece.
            var (pieces, spanned) = SectionPaths.Cuts(v, path);
            // A plain line limited to its ends (decision 802) is clipped at them where a view cuts across it; an elevation sees
            // its whole marker from the side, wherever its own plane lies.
            if (spanned && pieces.Count == 1 && c.Kind == "elevation") spanned = false;
            var mk = new ViewMark(v.Id);
            // Its mark moved in this view (forum topic 552, decision 3871): its line drawn longer or shorter at either
            // end, its head moved off the top end with a fine leader back; the section cuts the same.
            var moved = HeadsIn(c.View, v.Id);
            // Its heads and its line in this view (forum topic 565): the view's own, else its head at the top (none when the
            // section has none) and the whole dashed trace; the view's start is the bottom.
            var drawn = SectionEnds.In(c.Book, c.View, v, plan: false);
            var (headBottom, headTop) = (MarkDisplay.AtStart(drawn.Ends), MarkDisplay.AtEnd(drawn.Ends));
            var traces = new JsonArray();
            foreach (var piece in pieces)
            {
                var along = (piece.B - piece.A) * (1 / piece.Length);
                var look = along.Perp;
                var look3 = new Vec3(look.X, look.Y, 0);
                var plane = new WorkPlane(new Vec3(piece.A.X, piece.A.Y, 0), new Vec3(along.X, along.Y, 0), Vec3.UnitZ, look3);
                foreach (var (view, fx0, fx1) in frames)
                {
                    if (fx1 - fx0 < 1e-6 || Views.PlaneCut(view, plane, fx0, fx1, y0, y1) is not var (a, b)) continue;
                    if (spanned && Clip(view, piece, a, b) is var (ca, cb)) (a, b) = (ca, cb);
                    else if (spanned) continue;
                    // The arrow at the end that lies up (or to the right), across the trace the way the section looks; the name past its tip.
                    var (top, bottom) = b.Y > a.Y + 1e-9 || (Math.Abs(b.Y - a.Y) <= 1e-9 && b.X >= a.X) ? (b, a) : (a, b);
                    var run = top - bottom;
                    var up = run.Length > 1e-9 ? run * (1 / run.Length) : new Vec2(0, 1);
                    // Shortened, never below a tenth of the scale (10 cm at 1:100), nor turned over.
                    var least = Math.Min(0.1 * k, run.Length);
                    var bottomBy = moved.Bottom < 0 ? Math.Max(moved.Bottom, least - run.Length) : moved.Bottom;
                    var topBy = moved.Top < 0 ? Math.Max(moved.Top, least - run.Length - bottomBy) : moved.Top;
                    (top, bottom) = (top + up * topBy, bottom - up * bottomBy);
                    switch (drawn.Line)
                    {
                        case "whole": mk.Line(bottom, top, "SECTION", Pens.Default.Hatch, "#333333", LineStyles.DashOf("dashed")); break;
                        case "ends":
                            foreach (var seg in SectionEnds.Segments([bottom, top], drawn.Length * c.Mm, headBottom, headTop)) mk.Polyline(seg, false, "SECTION", Pens.Default.Hatch, "#333333");
                            break;
                    }
                    var foot = top + moved.Head;
                    var dir = new Vec2(Vec3.Dot(look3, view.Right), Vec3.Dot(look3, view.Up)).Normalized();
                    var tip = foot + dir * arrow;
                    traces.Add((JsonNode)new JsonObject
                    {
                        ["top"] = Pt(top), ["bottom"] = Pt(bottom), ["up"] = Pt(up), ["tip"] = Pt(tip),
                        ["topBy"] = Math.Round(moved.Top, 6), ["bottomBy"] = Math.Round(moved.Bottom, 6), ["head"] = Pt(moved.Head),
                        ["topHead"] = headTop,
                    });
                    void Head(Vec2 from, Vec2 at)
                    {
                        if ((at - from).Length > 1e-9) mk.Line(from, at, "SECTION", Pens.Default.Hatch, "#333333");
                        var t = at + dir * arrow;
                        mk.Line(at, t, "SECTION", Pens.Default.Seen, "#333333")
                          .Line(t, t - dir * head + dir.Perp * (head * 0.5), "SECTION", Pens.Default.Seen, "#333333")
                          .Line(t, t - dir * head - dir.Perp * (head * 0.5), "SECTION", Pens.Default.Seen, "#333333")
                          .Text(new PenText(t + dir * (0.35 * u), SymbolSlots.MarkerText(v), textHeight, Anchor: dir.X < -0.5 ? "end" : "start", Baseline: "middle", Font: text.Font), "#333333");
                    }
                    // Its head at the top (moved off it in this view, a fine leader back), and at the bottom when the view asks.
                    if (headTop) Head(top, foot);
                    if (headBottom) Head(bottom, bottom);
                    mk.Snaps.AddRange([bottom, top]);
                }
            }
            if (traces.Count > 0) mk.Data = new JsonObject { ["traces"] = traces };
            if (mk.Lines.Count > 0) yield return mk;
        }
    }

    /// <summary>
    /// How a section's mark is moved in a view that draws it (forum topic 552, decision 3871), kept on that view
    /// (<c>markHeads: {"&lt;section id&gt;": {top, bottom, head: [dx, dy]}}</c>, drawing metres): its line longer (+) or shorter
    /// (−) at the top and the bottom, its head off the top end. Nothing kept: drawn as before.
    /// </summary>
    public const string HeadsKey = "markHeads";

    public static (double Top, double Bottom, Vec2 Head) HeadsIn(Entity view, string sectionId) =>
        (view.Attrs[HeadsKey] as JsonObject)?[sectionId] is JsonObject o
            ? (Json.Number(o["top"]) ?? 0, Json.Number(o["bottom"]) ?? 0, o["head"] is JsonArray { Count: >= 2 } h ? Args.PointOf(h) : default)
            : (0, 0, default);

    static JsonArray Pt(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));

    /// <summary>The trace held between the piece's ends (its stations 0..length along it); null when it lies wholly past one.</summary>
    static (Vec2 A, Vec2 B)? Clip(WorkPlane view, SectionPaths.Piece piece, Vec2 a, Vec2 b)
    {
        var along = (piece.B - piece.A) * (1 / piece.Length);
        double T(Vec2 p) { var w = view.World(p); return Vec2.Dot(new Vec2(w.X, w.Y) - piece.A, along); }
        var (ta, tb) = (T(a), T(b));
        if (Math.Abs(tb - ta) < 1e-9) return ta >= -1e-9 && ta <= piece.Length + 1e-9 ? (a, b) : null;
        var (s0, s1) = ((0 - ta) / (tb - ta), (piece.Length - ta) / (tb - ta));
        if (s0 > s1) (s0, s1) = (s1, s0);
        (s0, s1) = (Math.Max(0, s0), Math.Min(1, s1));
        if (s0 >= s1) return null;
        return (a + (b - a) * s0, a + (b - a) * s1);
    }

    public static void Register(IModuleRegistry r)
    {
        // One section's marker shown or hidden in a view: {viewId, sectionId, shown}.
        r.Command("view.showSection", "Section marker", (ctx, a) =>
        {
            var v = Target(ctx.Model, (string?)a["viewId"]);
            var s = ctx.Model.Get((string?)a["sectionId"] ?? "") is { Class: Views.Class } x && x.Str("kind") == "section" ? x : throw new CommandException("Not a section.");
            var shown = a["shown"] is JsonValue sv && sv.TryGetValue<bool>(out var b) ? b : throw new CommandException("Shown, or not?");
            var (hidden, layers) = Of(v);
            if (shown) hidden.Remove(s.Id); else hidden.Add(s.Id);
            Write(ctx, v, hidden, layers);
            return null;
        });

        // Where a section's marker shows, set on the section (decision 1571): {sectionId, shownIn: "all" | "views" | "none",
        // viewIds?: [ids] (the views of "views"), viewId?: one view added to them}; a level's default plan is kept as plan:<storey>,
        // which stands for that level's plans. One undo step.
        r.Command("view.sectionMarkShownIn", "Section marker shown in", (ctx, a) =>
        {
            var s = ctx.Model.Get((string?)a["sectionId"] ?? "") is { Class: Views.Class } x && x.Str("kind") == "section" ? x : throw new CommandException("Not a section.");
            var shownIn = (string?)a["shownIn"] ?? "all";
            if (!ShownInChoices.Contains(shownIn)) throw new CommandException("A section's marker shows in all views, in the views listed, or in none.");
            var only = a["viewIds"] is JsonArray ids ? ids.Select(i => (string?)i).OfType<string>().ToHashSet() : shownIn == "views" ? MarkViews(s) : [];
            if ((string?)a["viewId"] is { Length: > 0 } one) only.Add(one);
            foreach (var id in only)
                if (Views.Find(ctx.Model, id) is not { } v || !(Keeps(v) || id.StartsWith(StoreyPlans.Prefix, StringComparison.Ordinal))) throw new CommandException("A section's marker shows in plans, sections and elevations.");
            var attrs = s.CloneAttrs();
            if (shownIn == "all") attrs.Remove(ShownInKey); else attrs[ShownInKey] = shownIn;
            if (shownIn == "views" && only.Count > 0) attrs[ViewsKey] = new JsonArray(only.Order(StringComparer.Ordinal).Select(i => (JsonNode)i).ToArray());
            else attrs.Remove(ViewsKey);
            ctx.Replace(s.With(attrs: attrs));
            return null;
        });

        // Another section's mark moved in this section or elevation (forum topic 552, decision 3871): {viewId,
        // sectionId, top?: m, bottom?: m (the line longer or shorter there), head?: [dx, dy] (the head off the top end)}, each
        // null for back as drawn. Only the mark moves, never the section's cut. One undo step.
        r.Command("view.moveTraceMark", "Move section mark in view", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["viewId"] ?? "") is { Class: Views.Class } w && w.Str("kind") is "section" or "elevation"
                ? w : throw new CommandException("A section's mark is moved this way in a section or an elevation; in a plan, drag its head.");
            var s = ctx.Model.Get((string?)a["sectionId"] ?? "") is { Class: Views.Class } x && x.Str("kind") == "section" && x.Id != v.Id ? x : throw new CommandException("Not another section.");
            var all = v.Attrs[HeadsKey]?.DeepClone() as JsonObject ?? new JsonObject();
            var o = all[s.Id]?.DeepClone() as JsonObject ?? new JsonObject();
            var any = false;
            foreach (var key in new[] { "top", "bottom" })
            {
                if (!a.ContainsKey(key)) continue;
                any = true;
                if (a[key] == null) o.Remove(key);
                else if (Json.Number(a[key]) is { } d && double.IsFinite(d)) { if (Math.Abs(d) > 1e-9) o[key] = Math.Round(d, 6); else o.Remove(key); }
                else throw new CommandException($"How much longer at the {key}, in metres.");
            }
            if (a.ContainsKey("head"))
            {
                any = true;
                if (a["head"] is JsonArray { Count: >= 2 } h && Json.Number(h[0]) is { } dx && Json.Number(h[1]) is { } dy && double.IsFinite(dx) && double.IsFinite(dy))
                {
                    if (Math.Abs(dx) > 1e-9 || Math.Abs(dy) > 1e-9) o["head"] = new JsonArray(Math.Round(dx, 6), Math.Round(dy, 6)); else o.Remove("head");
                }
                else if (a["head"] == null) o.Remove("head");
                else throw new CommandException("A head's offset is [dx, dy].");
            }
            if (!any) throw new CommandException("Say what moves: top, bottom or head.");
            if (o.Count > 0) all[s.Id] = o; else all.Remove(s.Id);
            var attrs = v.CloneAttrs();
            if (all.Count > 0) attrs[HeadsKey] = all; else attrs.Remove(HeadsKey);
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // A marker layer shown or hidden in a view: {viewId, layer, shown}.
        r.Command("view.showSectionLayer", "Section marker layer", (ctx, a) =>
        {
            var v = Target(ctx.Model, (string?)a["viewId"]);
            var layer = (string?)a["layer"] is { Length: > 0 } l ? l : throw new CommandException("Which layer?");
            var shown = a["shown"] is JsonValue sv && sv.TryGetValue<bool>(out var b) ? b : throw new CommandException("Shown, or not?");
            var (hidden, layers) = Of(v);
            if (shown) layers.Remove(layer); else layers.Add(layer);
            Write(ctx, v, hidden, layers);
            return null;
        });

        // What a view shows of the sections' markers: each section with its layer, whether this view shows it and how many
        // views hide it; the layers with whether this view shows them.
        r.Query("view.sectionMarkers", (q, a) =>
        {
            var m = q.Model;
            var v = Views.Find(m, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var (hidden, hiddenLayers) = Of(v);
            var views = m.OfClass(Views.Class).Where(Keeps).Select(Of).ToList();
            var sections = m.OfClass(Views.Class).Where(x => x.Str("kind") == "section" && x.Id != v.Id).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
            var layers = sections.Select(LayerOf).Append(DefaultLayer).Distinct().OrderBy(l => l == DefaultLayer ? 0 : 1).ThenBy(l => l, StringComparer.OrdinalIgnoreCase).ToList();
            return new JsonObject
            {
                ["sections"] = new JsonArray(sections.Select(s => (JsonNode)new JsonObject
                {
                    ["id"] = s.Id, ["name"] = s.Name, ["layer"] = LayerOf(s),
                    ["shown"] = !hidden.Contains(s.Id) && !hiddenLayers.Contains(LayerOf(s)) && OwnSettingShows(m, v, s),
                    ["shownIn"] = s.Str(ShownInKey) ?? "all",
                    ["hiddenIn"] = views.Count(w => w.Hidden.Contains(s.Id) || w.HiddenLayers.Contains(LayerOf(s))),
                }).ToArray()),
                ["layers"] = new JsonArray(layers.Select(l => (JsonNode)new JsonObject { ["name"] = l, ["shown"] = !hiddenLayers.Contains(l) }).ToArray()),
            };
        });
    }

    static void Write(ICommandContext ctx, Entity v, HashSet<string> hidden, HashSet<string> layers)
    {
        var attrs = v.CloneAttrs();
        if (ToJson(hidden, layers) is { } o) attrs[Key] = o; else attrs.Remove(Key);
        ctx.Replace(v.With(attrs: attrs));
    }
}
