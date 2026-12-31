using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>Moving, turning and mirroring what drafting draws: shapes and hatches, texts, dimensions, grid axes.</summary>
public sealed class AnnotationPlacement : IElementPlacement
{
    public bool Handles(Entity e) => e.Class is IfcClass.Annotation or IfcClass.Grid;

    public static Shape Map(Shape s, Placement2D t) => s switch
    {
        Line l => new Line(t.Point(l.A), t.Point(l.B)),
        // Its arc sides bend the other way round when it is mirrored.
        Polyline p => new Polyline(p.Pts.Select(t.Point).ToList(), p.Closed, t.Mirrored ? p.Bulges?.Select(b => -b).ToList() : p.Bulges),
        Spline e => new Spline(e.Pts.Select(t.Point).ToList(), e.Closed),
        Circle c => c with { C = t.Point(c.C) },
        Arc a => t.Mirrored
            ? new Arc(t.Point(a.C), a.R, Geo.NormAngle(t.Angle(a.End)), Geo.NormAngle(t.Angle(a.Start)))
            : new Arc(t.Point(a.C), a.R, Geo.NormAngle(t.Angle(a.Start)), Geo.NormAngle(t.Angle(a.End))),
        // Its parameters run from its own major axis; mirrored, that axis is taken the other way and t goes to π − t.
        Ellipse el => t.Mirrored
            ? new Ellipse(t.Point(el.C), t.Dir(el.M) * -1, el.Ratio, el.Whole ? 0 : Geo.NormAngle(Math.PI - el.End), el.Whole ? 0 : Geo.NormAngle(Math.PI - el.Start))
            : el with { C = t.Point(el.C), M = t.Dir(el.M) },
        _ => s,
    };

    static Vec2 P(JsonNode? n) => Args.PointOf(n);

    /// <summary>
    /// A transformation of the paper's view (m, y up) as a sheet's own symbol takes it (audit §16 leftovers): its point is kept in
    /// paper mm, y down, so the move is taken across (turns and mirrors the other way round); any other symbol's as it is.
    /// </summary>
    public static Placement2D OnPaper(IModelView m, JsonObject attrs, Placement2D t)
    {
        if ((string?)attrs["sheetId"] is not { } sheetId || m.Get(sheetId) is not { Class: Sheets.Class } sheet) return t;
        var h = Sheets.PaperOf(sheet).H;
        return new Placement2D(p => PaperViews.ToPaper(t.Point(PaperViews.ToView(p, h)), h), -t.Turn, t.Mirrored, -t.Axis, t.Rise);
    }
    static JsonArray J(Vec2 p) => new(p.X, p.Y);

    public static JsonObject Carry(IModelView m, Entity e, Placement2D t, IReadOnlySet<string> moving, bool copying = false)
    {
        var attrs = e.CloneAttrs();
        if (e.Class == IfcClass.Grid)
        {
            if (attrs["axes"] is JsonArray axes)
                foreach (var ax in axes.OfType<JsonObject>()) { ax["a"] = J(t.Point(P(ax["a"]))); ax["b"] = J(t.Point(P(ax["b"]))); }
            return attrs;
        }
        switch (e.PredefinedType)
        {
            case Drafts.Predefined:
                if (Drafts.ShapeOf(e) is { } s) attrs["shape"] = Map(s, t).ToJson();
                if (attrs["hatch"] is JsonObject h)
                {
                    // A bound hatch (decision 1260) carried without its outlines lets go of them, where they draw it now.
                    var free = !Drafts.BoundIds(h).All(moving.Contains);
                    if (free) h.Remove(Drafts.BoundKey);
                    h["loops"] = new JsonArray((free ? Drafts.HatchLoops(m, e) : Drafts.HatchLoops(e)).Select(l => (JsonNode)new JsonArray(l.Select(q => (JsonNode)J(t.Point(q))).ToArray())).ToArray());
                }
                break;
            case "TAG" or "LEGEND":
                attrs["at"] = J(t.Point(P(attrs["at"])));
                // Moved by hand: the user's place, never nudged by a levelled plan (decision 4830).
                if (e.PredefinedType == "TAG") attrs[LabelNudges.ByHandKey] = true;
                // A tag's leader: its elbow goes with the tag; its end stays on the element unless the element goes too, or the wall it is in (or it tags nothing now).
                if (attrs["elbow"] is JsonArray) attrs["elbow"] = J(t.Point(P(attrs["elbow"])));
                if (attrs["end"] is JsonArray && ((string?)attrs["element"] is not { } tagged || TagHold.Moves(m, tagged, moving) || m.Get(tagged) == null))
                    attrs["end"] = J(t.Point(P(attrs["end"])));
                break;
            case SymbolInstances.Predefined:
                SymbolInstances.Carry(attrs, OnPaper(m, attrs, t));
                break;
            // A legend, a scale bar or a north arrow (issue #111): its point; one standing by itself (no point) stays so.
            case DrawingKeys.Legend or DrawingKeys.ScaleBar or DrawingKeys.NorthArrow:
                if (attrs["at"] is JsonArray) attrs["at"] = J(t.Point(P(attrs["at"])));
                break;
            case "TEXT" or DraftingTables.Predefined or DraftingTables.PartPredefined:
                attrs["at"] = J(t.Point(P(attrs["at"])));
                if (e.PredefinedType == "TEXT") attrs[LabelNudges.ByHandKey] = true;
                // A leader note's arrow and bends are free points on its view: they go with it, so a copy is a note of its own
                // (forum topic 655, decision 4953; drafting.transform carried them already, decision 620).
                if (e.PredefinedType == "TEXT" && Texts.Leader(e) is { Count: > 0 } leader)
                    attrs["leader"] = new JsonArray([.. leader.Select(p => (JsonNode)J(t.Point(p)))]);
                var deg = Json.Number(attrs["angle"]) ?? 0;
                var turned = t.Angle(deg * Math.PI / 180) * 180 / Math.PI;
                // A text mirrored stays readable, as a symbol's and a DXF's do: never upside down (a component's mirrored instance, forum #224).
                if (t.Mirrored && e.PredefinedType == "TEXT")
                {
                    turned = Math.IEEERemainder(turned, 360);
                    if (turned > 90 + 1e-9 || turned <= -90 + 1e-9)
                    {
                        turned += turned > 0 ? -180 : 180;
                        // Turned back to read, its box is the mirror of what it was: a box of its own drawn back from its point, else its lines aligned the other way.
                        var dir = new Vec2(Math.Cos(turned * Math.PI / 180), Math.Sin(turned * Math.PI / 180));
                        if (Json.Number(attrs["width"]) is { } w && w > 0) attrs["at"] = J(P(attrs["at"]) - dir * w);
                        else if ((string?)attrs["align"] is not "center") attrs["align"] = (string?)attrs["align"] == "right" ? "left" : "right";
                    }
                }
                attrs["angle"] = turned;
                break;
            case "DIMENSION" when Dimensions.IsLinear(e) && !copying && Held(m, e, t, moving) is { } shift:
                // Moved on its own while it measures elements that stay: it keeps measuring them, and only its line slides square to it (report #37).
                attrs["at"] = J(P(attrs["at"]) + shift);
                break;
            case "DIMENSION" when Dimensions.IsLinear(e):
            {
                // The whole string: every point, its line, its direction; a point whose element stays behind measures where it is now.
                var stations = Dimensions.Stations(e).Select(s => (t.Point(s.P), s.Ref is { } r && Goes(m, r.Element, moving) ? r : null)).ToList();
                Dimensions.Write(attrs, stations);
                if (attrs["at"] is JsonArray) attrs["at"] = J(t.Point(P(attrs["at"])));
                if (attrs["dir"] is JsonArray) attrs["dir"] = J(t.Dir(P(attrs["dir"])));
                // Texts moved by hand turn and mirror with the string.
                Dimensions.WriteOffsets(attrs, Dimensions.OffsetsOf(attrs, stations.Count - 1).Select(o => o is { } v ? t.Dir(v) : (Vec2?)null).ToList());
                break;
            }
            case "DIMENSION":
                foreach (var k in new[] { "a", "b", "at" }) if (attrs[k] is JsonArray) attrs[k] = J(t.Point(P(attrs[k])));
                break;
        }
        return attrs;
    }

    /// <summary>
    /// A move of a string some of whose points hang on elements that are not moving with it: the part of the move
    /// square to the string, which is all that moving it may do; null for a turn, a mirror, a copy or a free string.
    /// </summary>
    static Vec2? Held(IModelView m, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        if (t.Turn != 0 || t.Mirrored || moving.Count == 0 || e.Attrs["at"] is not JsonArray) return null;
        var stations = Dimensions.Stations(e);
        if (stations.Count < 2 || !stations.Any(s => s.Ref is { } r && !Goes(m, r.Element, moving))) return null;
        if (Dimensions.Along(e.Attrs, stations[0].P, stations[^1].P) is not { } u) return null;
        var by = t.Point(default);
        var n = u.Perp;
        return n * Vec2.Dot(by, n);
    }

    /// <summary>
    /// Whether what a dimension's point holds on goes with <paramref name="moving"/>: it, or the wall a door, window or
    /// opening is in (a jamb's point copied with its wall measures the copy's door; in-app report #250).
    /// </summary>
    static bool Goes(IModelView m, string id, IReadOnlySet<string> moving) =>
        moving.Contains(id) || (Dimensions.HostOf(m, id) is { } wall && moving.Contains(wall.Id));

    /// <summary>Carried as a whole with everything it hangs on (a component's detail drawn where a view sees its instance).</summary>
    public JsonObject? Carried(IModelView m, Entity e, Placement2D t) => Carry(m, e, t, Everything.Set);

    sealed class Everything : IReadOnlySet<string>
    {
        public static readonly Everything Set = new();
        public int Count => int.MaxValue;
        public bool Contains(string item) => true;
        public bool IsProperSubsetOf(IEnumerable<string> other) => false;
        public bool IsProperSupersetOf(IEnumerable<string> other) => true;
        public bool IsSubsetOf(IEnumerable<string> other) => false;
        public bool IsSupersetOf(IEnumerable<string> other) => true;
        public bool Overlaps(IEnumerable<string> other) => other.Any();
        public bool SetEquals(IEnumerable<string> other) => false;
        public IEnumerator<string> GetEnumerator() => Enumerable.Empty<string>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        if (e.PredefinedType == Drafts.Predefined) Drafts.Require(ctx.Model, e.Id);
        ctx.Replace(e.With(attrs: Carry(ctx.Model, e, t, moving)));
    }

    public string? Copy(ICommandContext ctx, Entity e, Placement2D t) => Copy(ctx, e, t, new HashSet<string>());

    /// <summary>A copy whose dimension points stay on what is copied with it (still the originals' ids, named again for their copies by element.transform).</summary>
    public string? Copy(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> copied)
    {
        var copy = new Entity(ctx.NewId(), e.Class, e.Name, Carry(ctx.Model, e, t, copied, copying: true), e.PredefinedType);
        ctx.Add(copy);
        return copy.Id;
    }
}
