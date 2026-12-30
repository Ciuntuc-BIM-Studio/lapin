using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Planning;

/// <summary>
/// What the site reports beside progress (docs/plan-4d5d.md, stage 5; the site simulation's "site talking back"): a
/// <b>shortage</b> (a material run out or about to: how much is needed by when, the tasks it holds, when it is expected to be
/// resolved), an <b>issue</b> (a problem holding work: its kind, the tasks or elements it holds, when it is expected to be
/// resolved, when it was) and a <b>delivery</b> received on site (or expected: a material, a quantity, the supplier, the
/// delivery note). Each is one <c>LapinSiteReport</c> entity (a resource: never exported to IFC), naming its tasks (IfcTask ids)
/// and elements; progress itself stays on the tasks (<c>planning.setProgress</c>, the elements' marks). The daily log is
/// planning-pro's site diary. Commands are one undo step each, and open to a shared session's guest, as the marks are
/// (<c>EngineDispatcher.SiteCommands</c>). What other tools make of them (a schedule from today, the plan against the actual)
/// is theirs: this module keeps the reports.
/// </summary>
public static class SiteReports
{
    public const string Class = "LapinSiteReport";
    public static readonly string[] Kinds = ["shortage", "issue", "delivery"];
    /// <summary>What an issue is: why it holds the work (a delay's cause, as the plan against the actual attributes it).</summary>
    public static readonly string[] IssueKinds = ["weather", "shortage", "subcontractor", "design", "breakdown", "crew", "accident", "permit", "other"];
    /// <summary>A delivery received on site, or expected on its date.</summary>
    public static readonly string[] DeliveryStatuses = ["received", "expected"];

    /// <summary>The fields a report keeps, by kind (every kind: date, by, notes, tasks, elements).</summary>
    public static readonly string[] TextFields = ["material", "unit", "supplier", "note", "issueKind", "status", "by", "notes"];
    public static readonly string[] DateFields = ["date", "neededBy", "expected", "resolved"];
    public static readonly string[] NumberFields = ["qty"];

    public static JsonObject ToJson(Entity e, IModelView m)
    {
        var o = new JsonObject { ["id"] = e.Id, ["kind"] = e.Str("kind"), ["title"] = e.Name };
        foreach (var k in DateFields.Concat(TextFields)) if (e.Str(k) is { } v) o[k] = v;
        if (e.NumOrNull("qty") is { } q) o["qty"] = q;
        o["tasks"] = new JsonArray([.. Ids(e.Attrs["tasks"]).Where(id => m.Get(id) is { Class: Plan.TaskClass }).Select(x => (JsonNode?)x)]);
        o["elements"] = new JsonArray([.. Ids(e.Attrs["elements"]).Where(id => m.Get(id) != null).Select(x => (JsonNode?)x)]);
        o["open"] = Open(e);
        return o;
    }

    /// <summary>Whether a shortage or an issue still holds work (no resolved day); a delivery is never open.</summary>
    public static bool Open(Entity e) => e.Str("kind") is "shortage" or "issue" && WorkCalendar.ParseDate(e.Str("resolved")) == null;

    static IEnumerable<string> Ids(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x).OfType<string>().Distinct() : [];

    /// <summary>The reports, oldest first (by day, then as they were made); only one kind, only between two days, when asked.</summary>
    public static JsonObject List(IModelView m, string? kind, DateOnly? from, DateOnly? to)
    {
        var all = m.OfClass(Class).Where(e => WorkCalendar.ParseDate(e.Str("date")) is { } d && (from == null || d >= from) && (to == null || d <= to))
            .Where(e => kind == null || e.Str("kind") == kind)
            .OrderBy(e => e.Str("date"), StringComparer.Ordinal).ThenBy(e => m.Order(e.Id)).ToList();
        return new JsonObject
        {
            ["reports"] = new JsonArray([.. all.Select(e => (JsonNode?)ToJson(e, m))]),
            ["open"] = all.Count(Open),
            ["kinds"] = new JsonArray([.. Kinds.Select(k => (JsonNode?)k)]),
            ["issueKinds"] = new JsonArray([.. IssueKinds.Select(k => (JsonNode?)k)]),
        };
    }
}

public sealed partial class PlanningModule
{
    static string? ReportText(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;

    /// <summary>A report's fields from a command's args: each one given is set (null or "" takes it off), checked by its kind.</summary>
    static void ReportFields(JsonObject attrs, JsonObject a, IModelView m, string kind)
    {
        foreach (var k in SiteReports.DateFields.Where(a.ContainsKey))
        {
            if (ReportText(a[k]) == null) { if (k == "date") throw new CommandException("A report has a date."); attrs.Remove(k); }
            else attrs[k] = D(DateArg(a[k], k == "neededBy" ? "day it is needed by" : k == "expected" ? "expected day" : k == "resolved" ? "day it was resolved" : "date"));
        }
        foreach (var k in SiteReports.TextFields.Where(a.ContainsKey))
            if (ReportText(a[k]) is { } s) attrs[k] = s; else attrs.Remove(k);
        if (a.ContainsKey("qty"))
        {
            if (a["qty"] is null || ReportText(a["qty"]) is null && a["qty"] is JsonValue sv && sv.TryGetValue<string>(out _)) attrs.Remove("qty");
            else attrs["qty"] = Json.Number(a["qty"]) is { } q && double.IsFinite(q) && q >= 0 ? q : throw new CommandException("The quantity is a number, 0 or more.");
        }
        if (a.ContainsKey("tasks")) attrs["tasks"] = new JsonArray([.. IdList(a["tasks"]).Where(id => m.Get(id) is { Class: Plan.TaskClass }).Select(x => (JsonNode?)x)]);
        if (a.ContainsKey("elements")) attrs["elements"] = new JsonArray([.. IdList(a["elements"]).Where(id => m.Get(id) != null).Select(x => (JsonNode?)x)]);
        if (kind == "issue" && attrs["issueKind"] is not null && !SiteReports.IssueKinds.Contains((string?)attrs["issueKind"]))
            throw new CommandException($"An issue is one of {string.Join(", ", SiteReports.IssueKinds)}.");
        if (kind == "delivery")
        {
            if (attrs["status"] is not null && !SiteReports.DeliveryStatuses.Contains((string?)attrs["status"])) throw new CommandException("A delivery is received or expected.");
            if (attrs["material"] is null) throw new CommandException("A delivery names its material.");
        }
        if (kind == "shortage" && attrs["material"] is null) throw new CommandException("A shortage names its material.");
        if (WorkCalendar.ParseDate((string?)attrs["date"]) is { } d0 && WorkCalendar.ParseDate((string?)attrs["resolved"]) is { } r0 && r0 < d0)
            throw new CommandException("A report is resolved on or after the day it was made.");
    }

    static void RegisterSiteReports(IModuleRegistry r)
    {
        r.Class(new(SiteReports.Class, "Site report", [], "#5b7a99", Kind: "resource", Template: false));

        // A shortage, an issue or a delivery reported from site: {kind, date?, title?, material?, qty?, unit?, neededBy?, expected?, resolved?,
        // issueKind?, supplier?, status?, note?, tasks?, elements?, by?, notes?} → {id}. The day is today when not given.
        r.Command("addSiteReport", "Site report", (ctx, a) =>
        {
            var kind = ReportText(a["kind"]) is { } k && SiteReports.Kinds.Contains(k) ? k : throw new CommandException($"A site report is a {string.Join(", a ", SiteReports.Kinds)}.");
            var attrs = new JsonObject { ["kind"] = kind, ["date"] = D(Plan.Today()) };
            if (kind == "delivery") attrs["status"] = "received";
            ReportFields(attrs, a, ctx.Model, kind);
            var title = ReportText(a["title"]) ?? kind switch
            {
                "shortage" => $"Short of {(string?)attrs["material"]}",
                "delivery" => $"{(string?)attrs["material"]} delivered",
                _ => "Issue",
            };
            var e = new Entity(ctx.NewId(), SiteReports.Class, title, attrs);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id };
        });

        // A report changed by the fields given (resolved: the day it stopped holding work; "" takes a field off).
        r.Command("updateSiteReport", "Site report", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: SiteReports.Class } x ? x : throw new CommandException("There is no such site report.");
            var attrs = e.CloneAttrs();
            ReportFields(attrs, a, ctx.Model, e.Str("kind") ?? "issue");
            ctx.Replace(e.With(name: a.ContainsKey("title") ? ReportText(a["title"]) ?? e.Name : null, attrs: attrs));
            return null;
        });

        r.Command("removeSiteReport", "Remove site report", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: SiteReports.Class } x ? x : throw new CommandException("There is no such site report.");
            ctx.Remove(e.Id);
            return null;
        });

        // The reports: {kind?, from?, to?} → {reports, open, kinds, issueKinds}.
        r.Query("siteReports", (q, a) => SiteReports.List(q.Model, ReportText(a["kind"]), WorkCalendar.ParseDate((string?)a["from"]), WorkCalendar.ParseDate((string?)a["to"])));
    }
}
