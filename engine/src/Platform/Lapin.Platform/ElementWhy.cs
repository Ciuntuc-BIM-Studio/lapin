using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// "Why is it like this?" (audit 24.12.2026, P18): <c>element.why {ids | id, viewId?}</c> answers, for each element of a selection,
/// what makes it look or behave as it does where a user would not guess: hidden in the view (by Hide in view, or by the one
/// resolver <see cref="VisibilityGraphics"/> and the modules' view filters, saying which rule), on another storey than the plan's,
/// cut or not by the plan's cut plane, a wall end left unjoined (joining automatically switched off, the other wall on another
/// storey or at other heights) or a join that cannot be made, pinned, from a link, a reference from a file, a body that could not
/// be built. Derived on every ask from the model as it is, never stored. Each reason is <c>{kind, text, args?, action?}</c>:
/// <c>text</c> a phrase the interface translates (its <c>{…}</c> filled from <c>args</c> after), <c>action</c> the one-click way
/// out: <c>{label, command, args}</c> to run, <c>{label, dialog}</c> to open, <c>{label, tool}</c> to start, or <c>{label, storeyId}</c>.
/// </summary>
public static class ElementWhy
{
    /// <summary>At most this many elements are explained in one ask (a selection of thousands is not walked).</summary>
    public const int MaxIds = 50;

    /// <summary>How near (m, in plan) another wall's end must be for an unjoined end to be said to meet it.</summary>
    public const double MeetTolerance = 0.05;

    public static void Register(IModuleRegistry r) => r.Query("element.why", (q, a) =>
    {
        var ids = Args.Ids(a).ToList();
        if ((string?)a["id"] is { Length: > 0 } one && !ids.Contains(one)) ids.Insert(0, one);
        var view = (string?)a["viewId"] is { Length: > 0 } vid ? Views.Find(q.Model, vid) : null;
        var vg = view != null ? VisibilityGraphics.Of(q.Model, view) : null;
        var items = new JsonArray();
        foreach (var id in ids.Take(MaxIds))
        {
            if (q.Model.Get(id) is not { } e) continue;
            items.Add((JsonNode)new JsonObject { ["id"] = id, ["reasons"] = new JsonArray([.. Reasons(q, e, view, vg)]) });
        }
        return new JsonObject { ["items"] = items };
    });

    static JsonObject Reason(string kind, string text, JsonObject? args = null, JsonObject? action = null)
    {
        var o = new JsonObject { ["kind"] = kind, ["text"] = text };
        if (args is { Count: > 0 }) o["args"] = args;
        if (action != null) o["action"] = action;
        return o;
    }

    static JsonObject Run(string label, string command, JsonObject args) => new() { ["label"] = label, ["command"] = command, ["args"] = args };
    static JsonObject Dialog(string label, string dialog) => new() { ["label"] = label, ["dialog"] = dialog };
    static JsonArray Ids(string id) => new JsonArray(JsonValue.Create(id));

    /// <summary>Every reason that holds for <paramref name="e"/> (in <paramref name="view"/> when one is given), in the order Properties lists them.</summary>
    public static IEnumerable<JsonObject> Reasons(IQueryContext q, Entity e, Entity? view, VisibilityGraphics? vg)
    {
        var m = q.Model;
        if (view != null && vg != null)
            foreach (var x in Hidden(q, e, view, vg)) yield return x;
        if (view != null && view.Str("kind") is "plan" or null && view.Str("storeyId") is { } planStorey)
            foreach (var x in InPlan(q, e, view, planStorey)) yield return x;
        if (Pins.Is(e))
            yield return Reason("pinned", "Pinned: it is not moved, turned or deleted until it is unpinned.",
                action: Run("Unpin", "element.pin", new() { ["ids"] = Ids(e.Id), ["pinned"] = false }));
        // Let go by its host (docs/plan-hosting.md §2): the host deleted, split away or the room redrawn without it.
        if (e.Str(Hosts.UnhostedFromKey) is { } wasOn)
            yield return Reason("unhosted", "Unhosted: was on {host}.", new() { ["host"] = wasOn },
                Run("Pick host", "host.set", new() { ["ids"] = Ids(e.Id), ["host"] = "auto" }));
        // A kept host formula that no longer works out (docs/plan-hosting.md H3): the element stays where it last was.
        if (e.Attrs[HostRefs.FormulasKey] != null && HostRefs.Failing(m, q.Services, e) is { } bad)
            yield return Reason("hostFormula", "Its host formula does not work out: {error}", new() { ["error"] = bad.Error });
        if (Links.Of(m, e) is { } link)
            yield return Reason("linked", "From the link “{link}”: read-only in this project.", new() { ["link"] = link.Name }, Dialog("Manage links", "links"));
        else if (Pins.IsReference(e))
            yield return Reason("reference", "A reference from a file: its body is the file's. Convert it to native to edit it.",
                action: new JsonObject { ["label"] = "Convert to native", ["tool"] = "modify.convertToNative" });
        if (q.Services.Get<IPathElements>() is { } paths && paths.IsPath(e.Class))
            foreach (var x in JoinReasons(m, e, paths)) yield return x;
        foreach (var x in Builds(q, e)) yield return x;
    }

    /// <summary>What hides it in the view: Hide in view, the resolver's rules (<see cref="VisibilityGraphics.HiddenBy"/>), a module's view filter.</summary>
    static IEnumerable<JsonObject> Hidden(IQueryContext q, Entity e, Entity view, VisibilityGraphics vg)
    {
        var m = q.Model;
        if (ViewHiding.Hidden(view).Contains(e.Id))
        {
            yield return Reason("hidden-element", "Hidden in this view by Hide in view.",
                action: Run("Show", "view.unhideElements", new() { ["viewId"] = view.Id, ["ids"] = Ids(e.Id) }));
            yield break;
        }
        if (vg.HiddenBy(e) is var (kind, detail))
        {
            var linkRules = vg.LinkRow(e.Str(Links.Key)) is { } lr && (string?)lr["display"] == "custom" ? e.Str(Links.Key) : null;
            JsonObject Shown(string key, string name)
            {
                // The row as it is, its hidden taken off (its colours and weights kept); none left, the row goes.
                var rules = vg.RulesFor(e);
                var row = rules?[key]?[name]?.DeepClone() as JsonObject;
                row?.Remove("hidden");
                var args = new JsonObject { ["id"] = view.Id, [key == "categories" ? "category" : "class"] = name, ["value"] = row is { Count: > 0 } ? row : null };
                if (linkRules != null) args["link"] = linkRules;
                return Run("Show", "view.graphics", args);
            }
            yield return kind switch
            {
                "category" when detail != null => Reason("hidden-category", "Hidden in this view: its category “{category}” is turned off in Visibility / Graphics.",
                    new() { ["category"] = detail }, Shown("categories", detail)),
                "class" => Reason("hidden-class", "Hidden in this view: its IFC class is turned off in Visibility / Graphics.",
                    new() { ["class"] = detail }, Shown("classes", detail!)),
                "hiddenIn3d" => Reason("hidden-3d", "Hidden in 3D until its category is turned on in Visibility / Graphics.",
                    new() { ["category"] = detail }, Dialog("Visibility / Graphics", "visibility")),
                "filter" => Reason("hidden-filter", "Hidden in this view by the filter “{filter}”.",
                    new() { ["filter"] = ViewFilters.All(m).FirstOrDefault(f => f.Id == detail)?.Name ?? detail }, Dialog("Visibility / Graphics", "visibility")),
                "link" => Reason("hidden-link", "Hidden in this view: its link is turned off here.", action: Dialog("Visibility / Graphics", "visibility")),
                "group" => Reason("hidden-group", "Hidden: its group is hidden (Group Manager).", action: Dialog("Visibility / Graphics", "visibility")),
                "layer" => Reason("hidden-layer", "Hidden: its layer “{layer}” is switched off.", new() { ["layer"] = detail }, Dialog("Layers", "classLayers")),
                "subject" => Reason("hidden-subject", "Hidden: this view shows only its own subject."),
                "structure" => Reason("hidden-structure", "Hidden: this view draws only the cores of load-bearing elements.", action: Dialog("View settings", "viewSettings")),
                "subcategory" => Reason("hidden-subcategory", "Hidden in this view: its subcategory is turned off in Visibility / Graphics.", action: Dialog("Visibility / Graphics", "visibility")),
                "finishes" => Reason("hidden-finishes", "Hidden: this view's style leaves the finishes out.", action: Dialog("View styles", "viewStyles")),
                "superseded" => Reason("hidden-superseded", "Hidden behind the layered wall made from it."),
                _ => Reason("hidden-graphics", "Hidden in this view by its Visibility / Graphics.", action: Dialog("Visibility / Graphics", "visibility")),
            };
            yield break;
        }
        foreach (var f in q.Services.All<IViewElementFilter>())
        {
            if (f.For(q, view, e) is not { Hide: true }) continue;
            yield return f.Why switch
            {
                "phase" => Reason("hidden-phase", "Hidden in this view by its phase filter.", action: Dialog("View settings", "viewSettings")),
                "design-option" => Reason("hidden-option", "Hidden in this view: it belongs to a design option the view does not show.", action: Dialog("View settings", "viewSettings")),
                "link" => Reason("hidden-link-off", "Hidden: its link is hidden (Manage → Links).", action: Dialog("Manage links", "links")),
                "date" => Reason("hidden-date", "Hidden in this view: it is not built yet on the date the view shows."),
                _ => Reason("hidden-module", "Hidden in this view by a module's filter."),
            };
            yield break;
        }
    }

    /// <summary>In a plan: on another storey, and where its body stands from the plan's cut plane.</summary>
    static IEnumerable<JsonObject> InPlan(IQueryContext q, Entity e, Entity view, string planStorey)
    {
        var m = q.Model;
        var storey = Spatial.ShownOn(m, e);
        if (storey == null) yield break;
        if (storey.Id != planStorey)
        {
            yield return Reason("other-storey", "On the storey “{storey}”, not the one this plan shows.", new() { ["storey"] = storey.Name },
                new JsonObject { ["label"] = "Open its plan", ["storeyId"] = storey.Id });
            yield break;
        }
        if (q.Geometry(e.Id) is not { Parts.Count: > 0 } g || Measure.Bounds(g.Parts.Where(p => p.HasSolid).Select(p => p.Solid)) is not { } b) yield break;
        var cut = Views.Range(m, view).Cut;
        var args = new JsonObject { ["height"] = Math.Round(cut, 4) };
        if (b.Min.Z <= cut + 1e-9 && b.Max.Z >= cut - 1e-9)
            yield return Reason("cut", "Cut by this plan's cut plane at {height}.", args, Dialog("View range", "viewRange"));
        else if (b.Max.Z < cut)
            yield return Reason("below-cut", "Below this plan's cut plane at {height}: drawn as seen from above.", args, Dialog("View range", "viewRange"));
        else
            yield return Reason("above-cut", "Wholly above this plan's cut plane at {height}: not cut.", args, Dialog("View range", "viewRange"));
    }

    /// <summary>A path element's joins (a wall's): one that cannot be made, and each free end and why it stayed free.</summary>
    static IEnumerable<JsonObject> JoinReasons(IModelView m, Entity e, IPathElements paths)
    {
        foreach (var r in Joins.Of(m, e.Id))
        {
            if (Joins.Compute(m, r, paths, out var problem) != null || problem == null) continue;
            var other = m.Get(Joins.Other(r, e.Id));
            yield return Reason("join-refused", "Not joined to “{other}”: {problem}", new() { ["other"] = other?.Name ?? "", ["problem"] = problem });
        }
        if (e.Attrs["start"] is not JsonArray || e.Attrs["end"] is not JsonArray) yield break;
        var joined = Joins.JoinedEnds(m, e);
        var frame = paths.FrameOf(e, m);
        var storey = Spatial.StoreyOf(m, e.Id);
        for (var end = 0; end < 2; end++)
        {
            if (joined[end] || Joins.IsNode(m, e, end)) continue;
            var which = end == 0 ? "start" : "end";
            var at = end == 0 ? Joins.Start(e) : Joins.End(e);
            // Another of its kind with an end there: on another storey, or at other heights (forum topic 590).
            var meets = m.OfClass(e.Class).Where(o => o.Id != e.Id && o.Attrs["start"] is JsonArray && o.Attrs["end"] is JsonArray)
                .FirstOrDefault(o => (Joins.Start(o) - at).Length <= MeetTolerance || (Joins.End(o) - at).Length <= MeetTolerance);
            if (meets != null)
            {
                var args = new JsonObject { ["other"] = meets.Name };
                if (Spatial.StoreyOf(m, meets.Id)?.Id != storey?.Id)
                {
                    yield return Reason("join-other-storey", end == 0
                        ? "Its start meets “{other}”, which is on another storey: walls on different storeys are not joined."
                        : "Its end meets “{other}”, which is on another storey: walls on different storeys are not joined.", args);
                    continue;
                }
                if (frame != null && paths.FrameOf(meets, m) is { } of && JoinWall.Apart(frame, of))
                {
                    yield return Reason("join-apart", end == 0
                        ? "Its start meets “{other}”, but their heights do not overlap, so they are not joined."
                        : "Its end meets “{other}”, but their heights do not overlap, so they are not joined.", args);
                    continue;
                }
            }
            if (!Joins.AutoAt(e, end))
                yield return Reason("join-auto-off", end == 0 ? "Its start does not join automatically." : "Its end does not join automatically.",
                    action: Run("Join automatically", "element.setAutoJoin", new() { ["ids"] = Ids(e.Id), [which] = true }));
        }
    }

    /// <summary>What its build said went wrong: its body not built at all, or built with a problem.</summary>
    static IEnumerable<JsonObject> Builds(IQueryContext q, Entity e)
    {
        var problems = q.BuildProblems(e.Id);
        if (problems.Count == 0) yield break;
        var failed = q.Geometry(e.Id) == null;
        yield return failed
            ? Reason("build-failed", "Its body could not be built: {problem}", new() { ["problem"] = problems[0] })
            : Reason("build-warning", "Built with a problem: {problem}", new() { ["problem"] = problems[0] });
    }
}
