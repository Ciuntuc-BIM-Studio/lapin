using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Family Types and Flex in the Parts editor window (docs/plan-parts-editor-window.md §4.3, stage P3, decisions 5326–5331): every size
/// of a part worked out and built on a copy, reported as building or not with the reason (Revit's Flex of each type), and a placed
/// part's test values put back to the part's defaults in one step.
/// </summary>
public static class PartFlex
{
    /// <summary>
    /// <c>{partId, build?}</c> (a placed part or a part) → <c>{sizes: [{name, ok, reason?, problems?, values, volume?}], test?}</c>: the
    /// part with its defaults (<c>name</c> null) and with each of its sizes, in the sizes' order. <c>values</c> are each parameter's value
    /// for that size (derived ones worked out, as <c>studio.partValues</c> gives them), <c>ok</c> whether it builds: its values within
    /// their bounds, its formulas reading, its planes not driven past each other, its bodies and members made (<c>build</c> false: the
    /// values only, no body built, for a table redrawn on every change). <c>problems</c>: the steps passed over, which a build tells but
    /// does not refuse. For a placed part, <c>test</c> is the same for its own values and size (<c>own</c>: the values it has of its own), always built:
    /// what the editor's part is now.
    /// A query: nothing is kept.
    /// </summary>
    public static JsonNode Sizes(IQueryContext q, JsonObject a)
    {
        var e = q.Model.Get((string?)a["partId"] ?? "") ?? throw new CommandException("There is no such part.");
        var placed = Parts.IsInstance(e) ? e : null;
        var type = placed != null ? Parts.TypeOf(q.Model, placed) ?? throw new CommandException("Its part is gone.") : Parts.Require(q.Model, e.Id);
        var def = Parts.DefOf(type) ?? throw new CommandException($"„{type.Name}” is a solid type with no part definition.");
        var build = a["build"] is not JsonValue bv || !bv.TryGetValue<bool>(out var b) || b;
        PartBodies.Use(q.Services);
        var sizes = new JsonArray { (JsonNode)One(def, null, null, build) };
        foreach (var z in (def["sizes"] as JsonArray ?? []).OfType<JsonObject>())
            sizes.Add((JsonNode)One(def, (string?)z["name"], z["values"] as JsonObject, build));
        var o = new JsonObject { ["sizes"] = sizes };
        if (placed != null)
        {
            // The placed part itself, built as the model builds it (its shared body cached), whatever build says.
            var test = One(def, placed.Str("size"), Parts.OwnOf(def, placed), build: false, Parts.Followed(q.Model, def, placed));
            if ((bool)test["ok"]!)
            {
                var (parts, problems) = Parts.Build(placed, q.Model);
                if (parts.Count == 0 && problems.Count > 0) { test["ok"] = false; test["reason"] = problems[0]; }
                else
                {
                    test["volume"] = Math.Round(parts.Sum(x => Measure.Volume(x.Solid)), 9);
                    if (problems.Count > 0) test["problems"] = new JsonArray([.. problems.Select(x => (JsonNode)x)]);
                }
            }
            test["own"] = placed.Attrs["values"]?.DeepClone();
            o["test"] = test;
        }
        return o;
    }

    /// <summary>One size (or the defaults) worked out and, with <paramref name="build"/>, built.</summary>
    internal static JsonObject One(JsonObject def, string? name, JsonObject? own, bool build, JsonObject? follow = null)
    {
        var r = PartParams.Resolve(def, own, null, follow);
        var o = new JsonObject
        {
            ["name"] = name,
            ["values"] = new JsonArray([.. PartParams.ParamsOf(def).Select(p => (JsonNode)PartParams.ValueJson(p, r))]),
        };
        string? reason = r.Problems.Count > 0 ? r.Problems.Values.First() : null;
        if (reason == null) reason = PartPlanes.Crossing(def, r.Numbers);
        if (reason == null && build)
        {
            try
            {
                var made = PartBodies.Build(def, r.Numbers);
                if (PartMembers.MembersOf(def) is { Count: > 0 } members) PartMembers.Check(members, r.Numbers);
                var bodies = made.Items.Where(i => !i.IsCutter && !i.IsDriving).ToList();
                if (bodies.Count == 0 && !PartMembers.HasMembers(def)) reason = "It makes no body with these values.";
                else o["volume"] = Math.Round(bodies.Sum(i => Measure.Volume(i.Solid)), 9);
                if (made.Problems.Count > 0) o["problems"] = new JsonArray([.. made.Problems.Select(p => (JsonNode)p)]);
            }
            catch (CommandException ex) { reason = ex.Message; }
        }
        o["ok"] = reason == null;
        if (reason != null) o["reason"] = reason;
        return o;
    }

    /// <summary>
    /// <c>{ids}</c>: placed parts put back to their part's defaults (Family Types' Reset): their own values and their size let go, in
    /// one step. Refused when the part does not build with its defaults (it always should: a part's defaults are checked).
    /// </summary>
    static JsonNode? Reset(ICommandContext ctx, JsonObject a)
    {
        PartBodies.Use(ctx.Services);
        foreach (var id in Args.Ids(a))
        {
            var e = ctx.Model.Get(id) is { } x && Parts.IsInstance(x) ? x : throw new CommandException("Not a placed part.");
            if (e.Attrs["values"] == null && e.Str("size") == null) continue;
            var attrs = e.CloneAttrs();
            attrs.Remove("values");
            attrs.Remove("size");
            ctx.Replace(e.With(attrs: attrs));
            if (Parts.Build(ctx.Model.Get(id)!, ctx.Model).Problems is [{ } problem, ..]) throw new CommandException(problem);
        }
        return null;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("flexSizes", Sizes);
        r.Command("resetPartValues", "Reset part values", Reset);
    }
}
