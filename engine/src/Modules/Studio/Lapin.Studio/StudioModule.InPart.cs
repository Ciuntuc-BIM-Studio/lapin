using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// 3D commands from the same lines, in every place (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803): Extrude,
/// Revolve, Sweep and Loft take the same arguments in the model and in the Parts editor, and the place decides what is made,
/// never the tool: a profile drafted in the model makes a Studio solid (as before); a profile drafted on a part's sketch board
/// (<see cref="PartSketches.Key"/>), or a command naming <c>partId</c> and <c>sketchId</c>, makes a body of the part
/// (<c>studio.addPartBody</c>) with the same operation, <c>mode</c> New, Join, Cut or Intersect (default New) and <c>of</c>. On a
/// board the sketch is written back into the part first (<c>studio.finishPartSketch</c>, Inventor's Extrude from an open sketch),
/// its shapes keeping their ids, so the body names the shape the profile became; both are one undo step.
/// <para>The booleans: with bodies of the part edited given as <c>partId#part:Name</c>, <c>studio.boolean</c> makes each tool a Cut,
/// Join or Intersect of the target (its <c>mode</c> and <c>of</c>), as Studio's live booleans do between solids.</para>
/// </summary>
public sealed partial class StudioModule
{
    static readonly string[] BodyModes = ["new", "join", "cut", "intersect"];

    /// <summary>A body made in the Parts editor, or null when the command is the model's (a Studio solid).</summary>
    static JsonNode? InPart(ICommandContext ctx, JsonObject a, string op)
    {
        var m = ctx.Model;
        JsonObject? of = null;
        string? board = null;
        if ((string?)a["profileId"] is { } pid && m.Get(pid) is { } d && IsDraft(d) && Views.Find(m, d.Str("viewId") ?? "") is { } v && v.Attrs[PartSketches.Key] is JsonObject o)
            (board, of) = (v.Id, o);
        if (board == null && a["partId"] == null) return null;

        // Each draft of the board → the shape it becomes in the part's sketch.
        var shapes = new Dictionary<string, string>();
        string partId, sketchId;
        if (board != null)
        {
            var drafts = Drafts.On(m, board).Select(x => x.Id).ToList();
            var done = PartSketches.FinishSketch(ctx, new JsonObject { ["viewId"] = board }) as JsonObject;
            var ids = (done?["ids"] as JsonArray ?? []).Select(x => (string?)x).ToList();
            for (var i = 0; i < drafts.Count && i < ids.Count; i++) if (ids[i] is { } s) shapes[drafts[i]] = s;
            (partId, sketchId) = ((string?)of!["partId"] ?? (string?)of["typeId"] ?? "", (string?)of["sketchId"] ?? "");
        }
        else
        {
            partId = (string?)a["partId"] ?? "";
            sketchId = (string?)a["sketchId"] ?? throw new CommandException("Which of the part's sketches? Give its sketchId, or draw the profile on the sketch.");
        }
        // A draft of the board named its shape; else a shape of the sketch named as is.
        string? Shape(string key, string what)
        {
            if ((string?)a[key] is not { } id) return null;
            if (shapes.TryGetValue(id, out var s)) return s;
            if (board != null && m.Get(id) is { } dd && IsDraft(dd)) throw new CommandException($"The {what} is drawn on the part's sketch, the one the profile is on.");
            return id;
        }
        var mode = ((string?)a["mode"])?.ToLowerInvariant() ?? "new";
        if (!BodyModes.Contains(mode)) throw new CommandException($"„{mode}” is not New, Join, Cut or Intersect.");
        var args = new JsonObject { ["partId"] = partId, ["sketchId"] = sketchId, ["op"] = op, ["holes"] = PartBodies.AutoHoles };
        if ((board != null ? Shape("profileId", "profile") : (string?)a["shape"]) is { } shape) args["shape"] = shape;
        if (mode != "new") args["mode"] = mode;
        if ((string?)a["of"] is { Length: > 0 } target) args["of"] = target;
        if (((string?)a["name"])?.Trim() is { Length: > 0 } name) args["name"] = name;
        if (a["material"] != null) args["material"] = a["material"]!.DeepClone();
        switch (op)
        {
            case "extrude":
                args["depth"] = a["depth"]?.DeepClone() ?? 1;
                if (Flag(a["symmetric"])) args["symmetric"] = true;
                if (a["taper"] != null) args["taper"] = a["taper"]!.DeepClone();
                // Twisted and grown as in the model (decision 4349); a rise and turns are a sweep's.
                foreach (var k in new[] { "rise", "turns" })
                    if (a[k] != null) throw new CommandException($"An extrusion takes no {k}: that is a sweep's.");
                foreach (var k in new[] { "twist", "scaleEnd", "twistAbout", "twistSteps" }) if (a[k] != null) args[k] = a[k]!.DeepClone();
                break;
            case "revolve":
                // A line of the sketch, or its own u or v axis.
                args["axis"] = Shape("axisId", "axis") ?? (string?)a["axis"] ?? "v";
                args["angle"] = a["angle"]?.DeepClone() ?? 360;
                break;
            case "sweep":
            {
                // A line of this sketch, or another sketch of the part (its line, carried on through others: pathMore).
                var path = (string?)a["pathSketchId"] is { } ps ? new JsonObject { ["sketch"] = ps }
                    : Shape("pathId", "path") is { } line ? new JsonObject { ["sketch"] = sketchId, ["shape"] = line }
                    : throw new CommandException("Pick the path: a line of the part's sketch, or another sketch of the part.");
                if ((string?)a["pathShape"] is { } pshape) path["shape"] = pshape;
                if (a["pathMore"] is JsonArray more) path["more"] = more.DeepClone();
                args["path"] = path;
                foreach (var k in new[] { "twist", "scaleEnd", "rise", "turns" }) if (a[k] != null) args[k] = a[k]!.DeepClone();
                break;
            }
            case "loft":
            {
                var through = (a["profileSketchIds"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Where(x => x != sketchId).Distinct().ToList();
                if (through.Count == 0) throw new CommandException("A loft in a part goes through another of its sketches at least: name them in order.");
                args["profiles"] = new JsonArray([.. through.Select(x => (JsonNode)x)]);
                if (Flag(a["smooth"])) args["smooth"] = true;
                if (Solids.MatchByIndex((string?)a["match"]) ?? throw new CommandException("A loft's match is \"index\" (corner to corner, as given) or \"length\" (the default).")) args["match"] = "index";
                break;
            }
        }
        var r = (JsonObject)PartSketches.AddBody(ctx, args)!;
        return new JsonObject { ["partId"] = partId, ["sketchId"] = sketchId, ["body"] = (string?)r["name"], ["shape"] = (string?)args["shape"], ["inPart"] = true };
    }

    /// <summary>A body of a part named in a selection (<c>partId#part:Name</c>): the part and the body's name; null for anything else.</summary>
    static (string Part, string Body)? BodyRef(string? id)
    {
        if (id == null || id.IndexOf('#') is not (> 0 and var at)) return null;
        var key = id[(at + 1)..];
        if (!key.StartsWith("part:", StringComparison.Ordinal) || key.Length <= 5) return null;
        return (id[..at], key[5..]);
    }

    /// <summary>Whether a body after the one at <paramref name="index"/> intersects it: by name, or as the very next body, naming none.</summary>
    static bool Intersected(JsonObject def, int index)
    {
        var bodies = (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var name = Parts.BodyName(bodies[index], index + 1);
        return bodies.Skip(index + 1).Select((b, i) => (b, i)).Any(x => (string?)x.b["mode"] == PartBodies.Intersect
            && ((string?)x.b["of"] is { } of ? string.Equals(of, name, StringComparison.OrdinalIgnoreCase) : x.i == 0));
    }

    /// <summary>
    /// <c>studio.boolean {target, tools, op}</c> on bodies of a part: each tool made Cut (subtract), Join (union) or Intersect of the
    /// target, which comes before it; one undo step. Null when the target is not a part's body.
    /// </summary>
    static JsonNode? PartBoolean(ICommandContext ctx, JsonObject a)
    {
        if (BodyRef((string?)a["target"]) is not { } target) return null;
        var mode = ((string?)a["op"])?.ToLowerInvariant() switch
        {
            "subtract" or "difference" => "cut", "union" => "join", "intersect" or "intersection" => "intersect",
            var x => throw new CommandException($"„{x}” is not subtract, union or intersect."),
        };
        if (a["extrude"] is JsonValue) throw new CommandException("A body of a part is not cut upward or downward: give the cutting body the depth it needs.");
        var tools = (a["tools"] as JsonArray ?? []).Select(x => BodyRef((string?)x)).ToList();
        if (tools.Count == 0) throw new CommandException("Select the target body first, then the bodies to combine with it.");
        if (tools.Any(t => t is not { } x || x.Part != target.Part)) throw new CommandException("The bodies combined are bodies of the same part.");
        var (type, def) = PartSketches.PartOf(ctx.Model, target.Part);
        var names = (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => Parts.BodyName(b, i + 1)).ToList();
        int Index(string n) => names.FindIndex(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase)) is >= 0 and var i ? i : throw new CommandException($"„{type.Name}” has no body „{n}”.");
        var ti = Index(target.Body);
        var done = 0;
        foreach (var t in tools.Select(x => x!.Value).DistinctBy(x => x.Body.ToLowerInvariant()))
        {
            if (string.Equals(t.Body, target.Body, StringComparison.OrdinalIgnoreCase)) continue;
            if (Index(t.Body) < ti) throw new CommandException($"„{t.Body}” comes before „{target.Body}”: a body joins, cuts or intersects only those before it. Move it after, then try again.");
            // A union of a body an intersection acts on after it (a section turned one way and the other): joined, the intersection
            // would cut the target away; a union step of the part unites them once both are made (decision 4367).
            if (mode == "join" && Intersected(def, Index(t.Body)))
            {
                (type, def) = PartSketches.PartOf(ctx.Model, target.Part);
                var steps = def["features"] as JsonArray ?? (JsonArray)(def["features"] = new JsonArray());
                var union = steps.OfType<JsonObject>().FirstOrDefault(f => (string?)f["op"] == PartBodies.Union && f["of"] is JsonArray of
                    && of.Any(x => string.Equals((string?)x, names[ti], StringComparison.OrdinalIgnoreCase)));
                if (union == null) steps.Add((JsonNode)new JsonObject { ["op"] = PartBodies.Union, ["of"] = new JsonArray(names[ti], t.Body) });
                else if (!((JsonArray)union["of"]!).Any(x => string.Equals((string?)x, t.Body, StringComparison.OrdinalIgnoreCase))) ((JsonArray)union["of"]!).Add((JsonNode)t.Body);
                PartSketches.Commit(ctx, type, def);
            }
            else PartSketches.UpdateBody(ctx, new JsonObject { ["partId"] = target.Part, ["name"] = t.Body, ["mode"] = mode, ["of"] = names[ti] });
            done++;
        }
        if (done == 0) throw new CommandException("Select the target body first, then the bodies to combine with it.");
        return new JsonObject { ["added"] = done, ["inPart"] = true };
    }
}
