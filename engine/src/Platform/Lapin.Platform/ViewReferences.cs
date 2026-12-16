using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// References (forum topic 270, Rychlas; docs/plan-trace-reference.md, Design B, B1–B2): a drawing kept apart from every view,
/// shown under or over the plans that choose it. A reference is a drafting view marked <c>reference: true</c>: what is drawn or
/// imported into it (a PDF, an image, a DXF, lines and texts) is its content, in the plan's coordinates (a drafting view's are
/// the plan's x and y), edited by opening it, with a level's plan as its backdrop (its <c>underlay</c>). A linked DXF (an XREF,
/// docs/links.md) is a reference too. Each plan remembers which references it shows and how: <c>references</c> on the view,
/// {id: {visible, opacity (0.05–1), over, print}}. A drafting reference with no row is not shown there; a linked DXF with no
/// row is shown on its level's plans as before. Never written to IFC, never in quantities; printed only when a plan's row says.
/// </summary>
public static class ViewReferences
{
    public const string Key = "references";
    public const string Flag = "reference";

    /// <summary>Whether a view is a reference (a drafting view made as one).</summary>
    public static bool Is(Entity e) => e.Class == Views.Class && e.Str("kind") == "drafting" && e.Attrs[Flag] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static IEnumerable<Entity> All(IModelView m) => m.OfClass(Views.Class).Where(Is);

    /// <summary>How a plan shows one reference.</summary>
    public sealed record Use(bool Visible, double Opacity, bool Over, bool Print)
    {
        public JsonObject ToJson() => new() { ["visible"] = Visible, ["opacity"] = Math.Round(Opacity, 4), ["over"] = Over, ["print"] = Print };

        public static Use From(JsonObject? o, Use? was = null)
        {
            var w = was ?? new Use(true, 1, false, false);
            static bool? B(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
            var op = Json.Number(o?["opacity"]) is { } x && double.IsFinite(x) ? Math.Clamp(x, 0.05, 1) : w.Opacity;
            return new Use(B(o?["visible"]) ?? w.Visible, op, B(o?["over"]) ?? w.Over, B(o?["print"]) ?? w.Print);
        }
    }

    /// <summary>A view's row for a reference, or null when it has none.</summary>
    public static Use? UseOf(Entity view, string refId) => view.Attrs[Key]?[refId] is JsonObject o ? Use.From(o) : null;

    /// <summary>Every row a view keeps.</summary>
    public static IEnumerable<(string Id, Use Use)> Uses(Entity view) =>
        (view.Attrs[Key] as JsonObject)?.Where(kv => kv.Value is JsonObject).Select(kv => (kv.Key, Use.From((JsonObject)kv.Value!))) ?? [];

    /// <summary>What a reference may be: a reference view, or a linked DXF.</summary>
    static bool IsReference(Entity e) => Is(e) || e.Class == Links.Class && e.Str("kind") == "xref";

    static string NextName(IModelView m)
    {
        var taken = All(m).Select(v => v.Name).ToHashSet();
        for (var i = 1; ; i++) if (!taken.Contains($"Reference {i}")) return $"Reference {i}";
    }

    public static void Register(IModuleRegistry r)
    {
        // A new reference: {name?, viewId? (a plan: shown there at once, its level's plan the reference's backdrop), opacity?}. One
        // undo step; its id and the id of the plan that keeps its row.
        r.Command("reference.create", "New reference", (ctx, a) =>
        {
            var attrs = new JsonObject { ["kind"] = "drafting", [Flag] = true, ["scale"] = Json.Number(a["scale"]) ?? 100 };
            Entity? plan = null;
            if ((string?)a["viewId"] is { Length: > 0 } vid)
            {
                plan = Views.Find(ctx.Model, vid) is { } p && p.Str("kind") == "plan" ? p : throw new CommandException("A reference is shown in a plan: open one.");
                // Its backdrop while it is edited: the plan it was made from as it is shown (a level's default plan: the level).
                attrs["underlay"] = ctx.Model.Get(plan.Id) != null ? plan.Id : plan.Str("storeyId");
            }
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model);
            var made = new Entity(ctx.NewId(), Views.Class, name, attrs);
            ctx.Add(made);
            var o = new JsonObject { ["id"] = made.Id };
            if (plan != null)
            {
                var use = new Use(true, Json.Number(a["opacity"]) is { } op ? Math.Clamp(op, 0.05, 1) : 0.6, false, false);
                o["viewId"] = Views.OwnView(ctx, plan, pa => { var rows = pa[Key] as JsonObject ?? []; rows[made.Id] = use.ToJson(); pa[Key] = rows; });
            }
            return o;
        });

        // How a plan shows a reference: {id (the plan), ref, visible?, opacity?, over?, print?} (what is left out keeps its value), or
        // {id, ref, clear: true}: the plan's row taken away (a reference view then not shown there; a linked DXF as before). A level's
        // default plan is saved as its plan view to keep it. One undo step.
        r.Command("view.setReference", "Reference in view", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["id"] ?? "") is { } v && v.Str("kind") == "plan" && SitePlans.Of(v) == null ? v : throw new CommandException("References are shown in a plan.");
            var refId = (string?)a["ref"] ?? throw new CommandException("Which reference?");
            if (ctx.Model.Get(refId) is not { } re || !IsReference(re)) throw new CommandException("There is no such reference.");
            var clear = a["clear"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c;
            var id = Views.OwnView(ctx, view, attrs =>
            {
                var rows = attrs[Key] as JsonObject ?? [];
                if (clear) rows.Remove(refId);
                else rows[refId] = Use.From(a, UseOf(view, refId) ?? new Use(true, Is(re) ? 0.6 : 1, false, false)).ToJson();
                if (rows.Count == 0) attrs.Remove(Key); else attrs[Key] = rows;
            });
            return new JsonObject { ["id"] = id };
        });
    }
}
