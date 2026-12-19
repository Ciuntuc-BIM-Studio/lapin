using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Geometry.Constraints;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Draft's dimensions in a sketch (decision 3804, docs/plan-unified-modelling.md §4.5, stage U6). A drafted linear dimension whose
/// two ends hold on drafted lines' or polylines' points (<see cref="DimEndRef"/> kind <c>vertex</c>) can be <b>made driving</b>:
/// it becomes the sketch's <c>distance</c> (aligned), <c>distanceX</c> or <c>distanceY</c> (a horizontal or vertical one) with its
/// value, drawn where it stood (<c>place</c>), and the dimension annotation is kept inside the constraint (<c>dimension</c>: its id,
/// name and attributes) so <b>Make driven</b> gives the same object back, with the same GlobalId, as a measuring dimension. A sketch's
/// own dimension made driven is a reference (<c>driving: false</c>); a driven one made driving holds what it measures (or the value
/// given). <b>EQ</b> on a drafted string held on drafted points is kept: an <c>equal</c> constraint on each three points in a row
/// along the string's direction (<c>dir</c>), marked <c>eqOf</c> the string, solved with its ends held, beside the string's EQ
/// text (<see cref="Dimensions.EqAttr"/>). Strings on elements keep <c>drafting.setDimensionEq</c> (decision 3715).
/// </summary>
public static partial class SketchConstraints
{
    /// <summary>A drafted dimension's end as a sketch reference: a drafted line's start or end, a polyline's vertex, on the same view.</summary>
    static (string Shape, string Part)? SketchRefOf(IModelView m, string viewId, DimEndRef? r)
    {
        if (r is not { Kind: "vertex" }) return null;
        if (m.Get(r.Element) is not { Class: IfcClass.Annotation, PredefinedType: Drafts.Predefined } e || e.Attrs["hatch"] != null || e.Str("viewId") != viewId) return null;
        var i = (int)r.S;
        return Drafts.ShapeOf(e) switch
        {
            Line when i == 0 => (e.Id, "start"),
            Line when i == 1 => (e.Id, "end"),
            Polyline p when i >= 0 && i < p.Pts.Count => (e.Id, $"vertex:{i}"),
            _ => null,
        };
    }

    static Entity DraftDimension(IModelView m, string? id) =>
        m.Get(id ?? "") is { } d && Dimensions.IsLinear(d) ? d : throw new CommandException("Make driving takes a linear or aligned dimension, or a sketch's dimension.");

    /// <summary>The kind a drafted dimension's measure is in a sketch: aligned a distance, along x or y a horizontal or vertical one.</summary>
    static string KindOf(Entity dim)
    {
        if (dim.Attrs["dir"] is not JsonArray || Args.TryPoint(dim.Attrs["dir"]) is not { } d || d.Length < 1e-9) return "distance";
        d = d.Normalized();
        if (Math.Abs(d.Y) < 1e-9) return "distanceX";
        if (Math.Abs(d.X) < 1e-9) return "distanceY";
        throw new CommandException("The dimension measures along neither the view's x nor its y: Make driving takes an aligned dimension, or a horizontal or vertical one.");
    }

    /// <summary>The stored constraint of that id, or null when there is none (an annotation's id).</summary>
    static (Entity Carrier, List<JsonObject> List, int Index)? FindOrNull(IModelView m, string? id)
    {
        if (id == null) return null;
        foreach (var carrier in m.OfClass(Class))
        {
            var list = ListOf(carrier);
            var i = list.FindIndex(c => (string?)c["id"] == id);
            if (i >= 0) return (carrier, list, i);
        }
        return null;
    }

    static Shape? ShapeIn(IModelView m, string id) => m.Get(id) is { } e ? Drafts.ShapeOf(e) : null;

    /// <summary>The value a driving dimension takes: the one given (its sign the measure's for a horizontal or vertical one), else what it measures.</summary>
    static void TakeValue(JsonObject c, JsonObject a, double measured)
    {
        c.Remove("value"); c.Remove("formula");
        if ((string?)a["formula"] is { Length: > 0 } f) { c["formula"] = f.Trim(); return; }
        if (Json.Number(a["value"]) is { } v)
        {
            if ((string?)c["kind"] is "distanceX" or "distanceY" && measured < 0) v = -Math.Abs(v);
            c["value"] = v;
            return;
        }
        c["value"] = Math.Round(measured, 9);
    }

    static void RegisterDriving(IModuleRegistry r)
    {
        // {id, value?, formula?}: a drafted dimension on a sketch's points becomes a driving dimension of the sketch (the annotation
        // kept inside it for Make driven), or a sketch's driven dimension becomes driving. One undo step; the sketch is solved.
        r.Command("makeDriving", "Make driving", (ctx, a) =>
        {
            var id = (string?)a["id"];
            if (FindOrNull(ctx.Model, id) is var (carrier, list, i))
            {
                var view = carrier.Str("viewId")!;
                var c = (JsonObject)list[i].DeepClone();
                if (!ValueKinds.Contains((string?)c["kind"] ?? "")) throw new CommandException("Only a dimension is driving or driven.");
                var measured = Measure(ctx.Model, c) ?? throw new CommandException("The dimension's shapes are gone.");
                c["driving"] = true;
                if (a["value"] != null || a["formula"] != null || (c["value"] == null && c["formula"] == null)) TakeValue(c, a, measured);
                Check(ctx.Model, c, view);
                list[i] = c;
                Write(ctx, view, list);
                AfterChange(ctx, view);
                return Attach(ctx, new JsonObject { ["id"] = id });
            }
            var dim = DraftDimension(ctx.Model, id);
            var viewId = dim.Str("viewId") ?? throw new CommandException("The dimension's view is gone.");
            var st = Dimensions.Stations(dim);
            if (st.Count != 2) throw new CommandException("Make driving takes a dimension of two points: split the string first.");
            var r0 = SketchRefOf(ctx.Model, viewId, st[0].Ref);
            var r1 = SketchRefOf(ctx.Model, viewId, st[1].Ref);
            if (r0 == null || r1 == null)
                throw new CommandException("Make driving takes a dimension whose two ends hold on drafted lines' or polylines' points; a dimension on an element stays the element's.");
            if (r0 == r1) throw new CommandException("The dimension's two ends hold on one point.");
            var kind = KindOf(dim);
            var made = new JsonObject
            {
                ["kind"] = kind,
                ["refs"] = RefsJson([r0.Value, r1.Value]),
                ["driving"] = true,
            };
            var measuredNow = Measure(ctx.Model, made) ?? 0;
            TakeValue(made, a, measuredNow);
            // Drawn where the dimension stood: its line's distance from its first end, across what it measures.
            if (Args.TryPoint(dim.Attrs["at"]) is { } at && LinearFrame(made, sid => ShapeIn(ctx.Model, sid)) is (var from, var n))
                made["place"] = new JsonObject { ["offset"] = Math.Round(Vec2.Dot(at - from, n), 9) };
            made["dimension"] = new JsonObject
            {
                ["id"] = dim.Id, ["name"] = dim.Name, ["predefinedType"] = dim.PredefinedType, ["attrs"] = dim.CloneAttrs(),
            };
            var view2 = Check(ctx.Model, made, viewId);
            var cid = ctx.NewId();
            var stored = new JsonObject { ["id"] = cid };
            foreach (var (k, v) in made) stored[k] = v?.DeepClone();
            ctx.Remove(dim.Id);
            var all = ListOf(CarrierOf(ctx.Model, view2));
            all.Add(stored);
            Write(ctx, view2, all);
            AfterChange(ctx, view2);
            return Attach(ctx, new JsonObject { ["id"] = cid, ["kind"] = kind });
        });

        // {id}: a sketch's driving dimension made driven: one made from a drafted dimension gives that dimension back (its id, so its
        // GlobalId, kept; drawn where the constraint stood), any other becomes a reference (driving: false). One undo step.
        r.Command("makeDriven", "Make driven", (ctx, a) =>
        {
            var (carrier, list, i) = FindOrNull(ctx.Model, (string?)a["id"]) ?? throw new CommandException("There is no such constraint.");
            var view = carrier.Str("viewId")!;
            var c = list[i];
            if (!ValueKinds.Contains((string?)c["kind"] ?? "")) throw new CommandException("Only a dimension is driving or driven.");
            if (c["dimension"] is JsonObject dj && (string?)dj["id"] is { } did && dj["attrs"] is JsonObject da)
            {
                var attrs = (JsonObject)da.DeepClone();
                var refs = Refs(c).ToList();
                // Its points where its shapes are now, and its line where the constraint was drawn.
                var pts = refs.Select(x => ShapeIn(ctx.Model, x.Shape) is { } s ? PointOf(s, x.Part) : null).ToList();
                if (pts.All(p => p != null))
                {
                    var stations = Dimensions.Stations(attrs).Select((s, k) => (k < pts.Count ? pts[k]!.Value : s.P, s.Ref)).ToList();
                    Dimensions.Write(attrs, stations);
                    if (c["place"] is JsonObject pl && Json.Number(pl["offset"]) is { } off && LinearFrame(c, sid => ShapeIn(ctx.Model, sid)) is (var from, var n))
                        attrs["at"] = new JsonArray(Math.Round(from.X + n.X * off, 9), Math.Round(from.Y + n.Y * off, 9));
                }
                list.RemoveAt(i);
                Write(ctx, view, list);
                var back = ctx.Model.Get(did) == null ? did : ctx.NewId();
                ctx.Add(new Entity(back, IfcClass.Annotation, (string?)dj["name"] ?? "Dimension", attrs, (string?)dj["predefinedType"] ?? "DIMENSION"));
                return new JsonObject { ["id"] = back, ["dimension"] = true };
            }
            var d = (JsonObject)c.DeepClone();
            d["driving"] = false;
            Check(ctx.Model, d, view);
            list[i] = d;
            Write(ctx, view, list);
            return new JsonObject { ["id"] = (string?)c["id"] };
        });

        // {id, on}: EQ on a drafted string whose points all hold on drafted points: on, an equal spacing kept for each three points
        // in a row (along the string's direction), solved with its ends held, and the string written EQ; off, those constraints
        // removed and the values shown again, nothing moving. One undo step.
        r.Command("dimensionEq", "Dimension EQ", (ctx, a) =>
        {
            var dim = ctx.Model.Get((string?)a["id"] ?? "") is { } d && Dimensions.IsLinear(d) ? d : throw new CommandException("EQ takes a dimension string.");
            var viewId = dim.Str("viewId") ?? throw new CommandException("The dimension's view is gone.");
            var on = a["on"] is not JsonValue ov || !ov.TryGetValue<bool>(out var o) || o;
            var list = ListOf(CarrierOf(ctx.Model, viewId));
            var mine = list.Where(c => (string?)c["eqOf"] == dim.Id).ToList();
            var attrs = dim.CloneAttrs();
            if (!on)
            {
                if (mine.Count > 0) Write(ctx, viewId, list.Except(mine).ToList());
                attrs.Remove(Dimensions.EqAttr);
                ctx.Replace(dim.With(attrs: attrs));
                return null;
            }
            var st = Dimensions.Stations(dim);
            if (st.Count < 3) throw new CommandException("EQ needs a string of three points or more.");
            var refs = st.Select(s => SketchRefOf(ctx.Model, viewId, s.Ref)).ToList();
            if (refs.Any(x => x == null)) throw new CommandException("EQ in a sketch takes a string whose every point holds on a drafted line's or polyline's point.");
            if (refs.Distinct().Count() < refs.Count) throw new CommandException("Two of the string's points hold on one point.");
            var pts = refs.Select(x => PointOf(ShapeIn(ctx.Model, x!.Value.Shape)!, x.Value.Part)!.Value).ToList();
            var u = Dimensions.Along(dim, pts) ?? throw new CommandException("The dimension measures nothing.");
            var kept = list.Except(mine).ToList();
            var ids = new List<string>();
            for (var k = 0; k + 2 < refs.Count; k++)
            {
                var c = new JsonObject
                {
                    ["kind"] = "equal",
                    ["refs"] = RefsJson([refs[k]!.Value, refs[k + 1]!.Value, refs[k + 2]!.Value]),
                    ["dir"] = new JsonArray(u.X, u.Y),
                };
                Check(ctx.Model, c, viewId);
                var id = ctx.NewId();
                var stored = new JsonObject { ["id"] = id };
                foreach (var (key, v) in c) stored[key] = v?.DeepClone();
                stored["eqOf"] = dim.Id;
                kept.Add(stored);
                ids.Add(id);
            }
            Write(ctx, viewId, kept);
            // Solved with the string's ends held where they are (as EQ on elements keeps them).
            var s = Build(ctx.Model, kept, null, null, viewId);
            var goals = new List<DragGoal>();
            foreach (var end in new[] { refs[0]!.Value, refs[^1]!.Value })
                if (s.PointAt(end.Shape, end.Part) is { } pi) goals.Add(new DragGoal(pi, s.Points[pi].X, s.Points[pi].Y));
            var res = Run(s, goals);
            if (!res.Succeeded) throw new CommandException(Failure(s, res) + " Nothing was changed.");
            WriteBack(ctx, s, res);
            attrs[Dimensions.EqAttr] = true;
            if (ctx.Model.Get(dim.Id) is { } now) { var na = now.CloneAttrs(); na[Dimensions.EqAttr] = true; ctx.Replace(now.With(attrs: na)); }
            return Attach(ctx, new JsonObject { ["ids"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()) });
        });
    }
}
