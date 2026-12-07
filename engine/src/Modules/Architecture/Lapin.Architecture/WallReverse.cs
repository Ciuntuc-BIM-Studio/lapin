using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Reverse direction (forum topic 366, point 5; decision 1075; AutoCAD Architecture's Wall Reverse): the wall's exterior and
/// interior swap while its body stays where it is. It is the wall drawn the other way with its outline kept: its start and end
/// change places (a curved one bulges the same way), its layers come out mirrored across its body (the exterior layer on the face
/// that was the interior), and its axis, which stays on the middle of its core (Lapin's layer rule), is set across by twice the
/// distance from the core's centre to the body's middle (nothing, for a core in the middle). Flip, beside it, mirrors the wall
/// across its axis instead, the body moving when the core is off its middle.
/// <list type="bullet">
/// <item>Its joins stay: each one's end at this wall is the other end now, and the joins are worked out again on the axis as set
/// across, so a neighbour's end slides along its own line and both faces of the corner stay where they were. Nothing new is
/// joined.</item>
/// <item>Its doors and windows stay where they are: the same point in plan, each turned end for end and side for side (its hand
/// and its side flipped), which is the same door seen from the wall's other direction. Its own sweeps stay on the face they are
/// on, from and to the same points; a type's sweeps follow the type's faces, as on a flipped wall.</item>
/// <item>What the wall keeps by its ends or its sides is carried: each end's automatic joining, its capture distance and its own
/// cut angle (turned: the angle is taken from the other face), its layers' extents at its start and end, a lean (towards the
/// other face, so it leans the same way), the face a taper keeps plumb, a top profile (read from the other end), the hatches'
/// origin (the same point along it).</item>
/// <item>A reference line it keeps stays on the same side: the exterior face becomes the interior face (the same line), a core
/// face the core's face on that side, a layer face the face counted as far from that side, an offset the same line.</item>
/// </list>
/// One undo step, however many walls.
/// </summary>
public static class WallReverse
{
    static JsonArray J(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));

    /// <summary>How far left of its axis the middle of the wall's body lies, at its base.</summary>
    public static double BodyMiddle(IModelView m, Entity wall)
    {
        var bands = Walls.SectionPlumb(m, wall);
        var mid = (bands.Min(b => b.From) + bands.Max(b => b.To)) / 2;
        // A leaning wall's footprint at its base is its layers widened by 1/cos of its lean (WallLean.Lean.At).
        return WallLean.Of(m, wall) is { } lean ? mid / lean.Cos : mid;
    }

    public static void Reverse(ICommandContext ctx, IPathElements paths, IEnumerable<string> ids)
    {
        var any = false;
        foreach (var id in ids.Distinct())
        {
            any = true;
            One(ctx, paths, Spatial.Require(ctx.Model, id, IfcClass.Wall));
        }
        if (!any) throw new CommandException("Which wall?");
    }

    static void One(ICommandContext ctx, IPathElements paths, Entity wall)
    {
        var m = ctx.Model;
        if (wall.Str("operation") != null) throw new CommandException($"„{wall.Name}” is not a wall drawn along an axis: it cannot be reversed.");
        var curve = PathCurve.Of(wall);
        var length = curve.Length;
        if (length < 1e-6) throw new CommandException($"„{wall.Name}” has no length.");
        var shift = 2 * BodyMiddle(m, wall);
        // Where things stand in plan before: by their distance along the axis from its start (and across, to its left).
        Vec2 Plan(double s) => s < 0 ? curve.Start + curve.TangentAt(0) * s : s > length ? curve.End + curve.TangentAt(length) * (s - length) : curve.PointAt(s);
        var openings = Openings.PlacedOn(m, wall.Id).Select(p => (p.Opening, At: Plan(p.Along))).ToList();
        var sweeps = m.RelatedOf(wall.Id, IfcClass.RelVoidsElement).Where(x => x.Class == WallSweeps.Class).ToList();
        var sweepEnds = sweeps.ToDictionary(s => s.Id, s => (Start: s.NumOrNull("start") is { } a ? Plan(a) : (Vec2?)null, End: s.NumOrNull("end") is { } b ? Plan(b) : (Vec2?)null));
        var profile = WallTops.TopProfileKey is var pk && wall.Attrs[pk] is JsonArray prof && !curve.IsArc
            ? prof.OfType<JsonArray>().Where(q => q.Count >= 2).Select(q => (At: Plan(Json.Number(q[0]) ?? 0), V: Json.Number(q[1]) ?? 0)).ToList()
            : null;
        // Its own bottom the same way (forum topic 407, decision 1562).
        var bottomProfile = wall.Attrs[WallBottoms.BottomProfileKey] is JsonArray bprof && !curve.IsArc
            ? bprof.OfType<JsonArray>().Where(q => q.Count >= 2).Select(q => (At: Plan(Json.Number(q[0]) ?? 0), V: Json.Number(q[1]) ?? 0)).ToList()
            : null;
        // The hatches' origin: u along the axis (the same point), v as it was (across in a plan, up in an elevation).
        (Vec2 At, JsonNode? V)? hatch = wall.Attrs[HatchOrigins.Key] is JsonArray { Count: >= 2 } ho && Json.Number(ho[0]) is { } hu ? (Plan(hu), ho[1]?.DeepClone()) : null;
        var bands = Walls.SectionPlumb(m, wall);
        var reference = WallReference.Stored(wall);
        double? referenceLeft = reference is { } r0 ? WallReference.LeftOf(Walls.Section(m, wall), r0.Kind == "layer" && r0.Layer > bands.Count ? r0 with { Layer = bands.Count } : r0) : null;
        var lean = WallLean.Angle(m, wall);
        var tapered = WallTaper.TopOf(m, wall) != null;
        var plumb = WallTaper.FaceOf(m, wall);

        // 1. The wall drawn the other way, its axis where it is: the ends change places, the joins' ends with them.
        foreach (var rel in Joins.Of(m, wall.Id).ToList())
        {
            var key = rel.Relating == wall.Id ? "relatingConnection" : "relatedConnection";
            var conn = (string?)rel.Attrs?[key];
            if (conn is not ("ATSTART" or "ATEND")) continue;
            var attrs = rel.Attrs?.DeepClone().AsObject() ?? [];
            attrs[key] = conn == "ATSTART" ? "ATEND" : "ATSTART";
            ctx.ReplaceRelation(rel with { Attrs = attrs });
        }
        var shifted = WallReference.Offset(curve, shift);
        var w = wall.CloneAttrs();
        w["start"] = J(curve.End);
        w["end"] = J(curve.Start);
        // An arc bulging left of its way bulges right of the way back: the same arc.
        if (curve.IsArc) w[PathCurve.Key] = Math.Round(-shifted.Rise, 9);
        SwapEnds(w, Joins.AutoKey);
        SwapEnds(w, Joins.CaptureKey);
        SwapEnds(w, WallEndShapes.Key);
        // An end's own cut angle: positive took the left face on past the end, which is the right face the other way round.
        var (sa, ea) = (wall.NumOrNull(Joins.StartAngle), wall.NumOrNull(Joins.EndAngle));
        Put(w, Joins.StartAngle, ea is { } e0 ? -e0 : null);
        Put(w, Joins.EndAngle, sa is { } s0 ? -s0 : null);
        if (w[LayerExtents.Key] is JsonArray extents)
            foreach (var x in extents.OfType<JsonObject>())
                if ((string?)x["edge"] is LayerExtents.Start or LayerExtents.End) x["edge"] = (string?)x["edge"] == LayerExtents.Start ? LayerExtents.End : LayerExtents.Start;
        if (w[Walls.LayerEndsKey] is JsonArray layerEnds)
            foreach (var x in layerEnds.OfType<JsonArray>().Where(x => x.Count == 4).ToList())
            {
                var v = x.Select(n => n?.DeepClone()).ToArray();
                x.Clear();
                foreach (var n in new[] { v[2], v[3], v[0], v[1] }) x.Add(n);
            }
        // A lean towards its left face leans towards its right one the other way round: the same lean.
        if (Math.Abs(lean) > 1e-12) w[WallLean.Key] = -lean;
        // The face a taper keeps plumb stays: its layer is now the other one.
        if (tapered) w[WallTaper.FaceKey] = plumb == WallTaper.First ? WallTaper.Last : WallTaper.First;
        if (reference is { } r)
            w[WallReference.Key] = (r.Kind switch
            {
                "exteriorFace" => new WallReference.Line("interiorFace"),
                "interiorFace" => new WallReference.Line("exteriorFace"),
                "coreExterior" => new WallReference.Line("coreInterior"),
                "coreInterior" => new WallReference.Line("coreExterior"),
                "layer" => r with { Layer = Math.Max(0, bands.Count - Math.Min(r.Layer, bands.Count)) },
                // The same line: as far left of the axis set across as it was right of it before.
                _ => new WallReference.Line("offset", Math.Round(shift - (referenceLeft ?? 0), 9)),
            }).ToJson();
        ctx.Replace(wall.With(attrs: w));

        // 2. The axis set across, the joins worked out again on it (a neighbour's end slides along its own line); nothing new joined.
        var turned = ctx.Model.Get(wall.Id)!;
        if (Math.Abs(shift) > 1e-12)
            Joins.MoveEnds(ctx, paths, turned, Round(shifted.End), Round(shifted.Start), moveJoinedEnds: true, detach: true, auto: false);
        var now = ctx.Model.Get(wall.Id)!;
        var after = PathCurve.Of(now);

        // 3. What stood along it, back where it stood.
        double Along(Vec2 p) => after.Project(p);
        foreach (var (opening, at) in openings)
        {
            var current = ctx.Model.Get(opening.Id)!;
            var along = Math.Round(Along(at), 9);
            var placed = Openings.Place(ctx.Model, current);
            Openings.CheckFits(ctx.Model, now, along, placed.Sill, placed.Width, placed.Height, current.Id);
            var oa = current.CloneAttrs();
            oa["along"] = along;
            ctx.Replace(current.With(attrs: oa));
            if (Openings.FillOf(ctx.Model, opening.Id) is { } fill)
            {
                // Turned end for end and side for side: the same door seen from the other way along the wall.
                var fa = fill.CloneAttrs();
                fa["flipHand"] = !fill.Bool("flipHand");
                fa["flipSide"] = !fill.Bool("flipSide");
                ctx.Replace(fill.With(attrs: fa));
            }
        }
        foreach (var sweep in sweeps)
        {
            var current = ctx.Model.Get(sweep.Id)!;
            var sa2 = current.CloneAttrs();
            var own = WallSweeps.OwnOf(sa2);
            // The wall's own sweep stays on its face; a type's follows the type's faces (rebuilt below), unless its face is the wall's own.
            if (current.Str("typeSweep") == null || own.Contains("side"))
                sa2["side"] = current.Str("side") == "right" ? "left" : "right";
            var (ps, pe) = sweepEnds[sweep.Id];
            Put(sa2, "start", pe is { } p1 ? Math.Round(Math.Max(0, Along(p1)), 9) : null);
            Put(sa2, "end", ps is { } p0 ? Math.Round(Math.Max(0, Along(p0)), 9) : null);
            var (b0, b1) = (sa2["setbackStart"]?.DeepClone(), sa2["setbackEnd"]?.DeepClone());
            if (b1 != null) sa2["setbackStart"] = b1; else sa2.Remove("setbackStart");
            if (b0 != null) sa2["setbackEnd"] = b0; else sa2.Remove("setbackEnd");
            if ((string?)sa2["returns"] is "start" or "end") sa2["returns"] = (string?)sa2["returns"] == "start" ? "end" : "start";
            ctx.Replace(current.With(attrs: sa2));
        }
        WallSweepTypes.Rebuild(ctx, ctx.Model.Get(wall.Id)!);

        var last = ctx.Model.Get(wall.Id)!;
        var la = last.CloneAttrs();
        var changed = false;
        if (profile != null)
        {
            var total = after.Length;
            var pts = profile.Select(q => (U: Math.Clamp(Along(q.At), 0, total), q.V)).Reverse().ToList();
            la[WallTops.TopProfileKey] = WallTops.ProfileJson(pts);
            changed = true;
        }
        if (bottomProfile != null)
        {
            var total = after.Length;
            la[WallBottoms.BottomProfileKey] = WallTops.ProfileJson(bottomProfile.Select(q => (U: Math.Clamp(Along(q.At), 0, total), q.V)).Reverse());
            changed = true;
        }
        if (hatch is { } h)
        {
            la[HatchOrigins.Key] = new JsonArray(Math.Round(after.Project(h.At), 9), h.V);
            changed = true;
        }
        if (changed) ctx.Replace(last.With(attrs: la));
    }

    static Vec2 Round(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));

    static void Put(JsonObject o, string key, double? v)
    {
        if (v is { } x) o[key] = x; else o.Remove(key);
    }

    /// <summary>A per-end setting {start, end} with its two ends changed over.</summary>
    static void SwapEnds(JsonObject o, string key)
    {
        if (o[key] is not JsonObject e) return;
        var (s, t) = (e["start"]?.DeepClone(), e["end"]?.DeepClone());
        var next = new JsonObject();
        if (t != null) next["start"] = t;
        if (s != null) next["end"] = s;
        o[key] = next;
    }
}
