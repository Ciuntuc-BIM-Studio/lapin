using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// How a view draws its grid axes and level marks, in part (forum topic 552, decision 3871): which ends carry
/// the bubble or the level's marker (<c>start</c>, <c>end</c>, <c>both</c> or <c>none</c>) and whether the line is drawn,
/// kept on the view (<c>markDisplay: {grids: {ends, line}, levels: {ends, line}, items: {"&lt;id&gt;": {ends, line}}}</c>):
/// one axis (<c>grid#tag</c>) or one level (its storey's id) first, then every axis or level of the view, then what the
/// mark draws without it (an axis its own ends or its style's in a plan, its top in a section or an elevation; a level its
/// marker on the right). Nothing kept: the view draws as before. The engine draws it, so sheets, the PDF and the DXF agree.
/// In a section or an elevation an axis starts at the bottom and a level on the left.
/// A view marks the sections the same way (forum topic 565): <c>sections</c> and a section's id among the items, with its heads'
/// <c>ends</c> and its <c>cut</c> line (<c>whole</c>, <c>ends</c> or <c>none</c>), over the section's own and the project's
/// (<see cref="SectionEnds"/>); in a section or an elevation, where another section's mark stands, its start is the bottom.
/// </summary>
public static class MarkDisplay
{
    public const string Key = "markDisplay";
    public const string Grids = "grids";
    public const string Levels = "levels";
    public const string Sections = "sections";
    public static readonly string[] EndChoices = ["both", "start", "end", "none"];

    /// <summary>What a view says of a mark: its ends and its line (a section's cut line: whole, ends, none), each null where it says nothing.</summary>
    public readonly record struct Look(string? Ends, bool? Line, string? Cut = null);

    static Look Read(JsonNode? n) => n is JsonObject o
        ? new((string?)o["ends"] is { } e && EndChoices.Contains(e) ? e : null, o["line"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null,
            (string?)(o["cut"] as JsonValue) is { } c && Standards.SectionLineChoices.Contains(c) ? c : null)
        : default;

    /// <summary>The look of the mark <paramref name="id"/> of a category (<see cref="Grids"/>, <see cref="Levels"/>) in a view: its own, else the category's.</summary>
    public static Look Of(Entity view, string category, string id)
    {
        if (view.Attrs[Key] is not JsonObject o) return default;
        var own = Read((o["items"] as JsonObject)?[id]);
        var all = Read(o[category]);
        return new(own.Ends ?? all.Ends, own.Line ?? all.Line, own.Cut ?? all.Cut);
    }

    /// <summary>Whether ends (both, start, end, none) carry the start's, or the end's, bubble or marker.</summary>
    public static bool AtStart(string ends) => ends is "both" or "start";
    public static bool AtEnd(string ends) => ends is "both" or "end";

    static JsonObject? Write(Look l)
    {
        if (l.Ends == null && l.Line == null && l.Cut == null) return null;
        var o = new JsonObject();
        if (l.Ends != null) o["ends"] = l.Ends;
        if (l.Line != null) o["line"] = l.Line.Value;
        if (l.Cut != null) o["cut"] = l.Cut;
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        // A view's grids or levels drawn in part: {viewId, ids?: [grid#tag | storey id] (those marks), category?: "grids" |
        // "levels" (every one of them in the view), ends?: "both" | "start" | "end" | "none", line?: bool, reset?: bool (back
        // to the view's default, or for a category to how marks draw without it)}. One undo step; a level's default plan is
        // kept as its plan view. Nothing drawn at all (no end and no line) is refused: Hide in view does that.
        // Sections the same (forum topic 565): a section's id among the ids, or category "sections", with ends? and
        // cut?: "whole" | "ends" | "none" (its cut line), in a plan, a section or an elevation.
        r.Command("view.markDisplay", "Grid and level display in view", (ctx, a) =>
        {
            var m = ctx.Model;
            var view = Views.Find(m, (string?)a["viewId"] ?? "") is { } v && (v.Str("kind") ?? "plan") is "plan" or "section" or "elevation" && v.Id != GraphicsSets.View3d
                ? v : throw new CommandException("Grids and levels are drawn in part in a plan, a section or an elevation.");
            var plan = (view.Str("kind") ?? "plan") == "plan";
            var category = (string?)a["category"];
            if (category != null && category is not (Grids or Levels or Sections)) throw new CommandException("Every grid axis (grids), every level (levels) or every section (sections) of the view.");
            var ids = (a["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Where(s => s.Length > 0).Distinct().ToList() ?? [];
            if (category == null && ids.Count == 0) throw new CommandException("Select a grid axis or a level first.");
            var kinds = new List<string>();
            foreach (var id in ids)
            {
                if (m.Get(id) is { Class: IfcClass.BuildingStorey }) kinds.Add(Levels);
                else if (m.Get(id) is { Class: Views.Class } sv && sv.Str("kind") == "section" && sv.Id != view.Id) kinds.Add(Sections);
                else if (id.Contains('#') && VisibilityGraphics.OwnerOf(m, id) is { Class: IfcClass.Grid }) kinds.Add(Grids);
                else throw new CommandException("Only grid axes, levels and sections' marks are drawn in part.");
            }
            if (plan && (category == Levels || kinds.Contains(Levels))) throw new CommandException("Levels are marked in sections and elevations.");
            var reset = a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var rb) && rb;
            string? ends = null;
            if (a["ends"] is JsonValue ev) ends = (string?)ev is { } e && EndChoices.Contains(e) ? e : throw new CommandException("A mark's ends: both, start, end or none.");
            bool? line = a["line"] is JsonValue lv ? (lv.TryGetValue<bool>(out var lb) ? lb : throw new CommandException("The line: shown or not.")) : null;
            string? cut = null;
            if (a["cut"] is JsonValue cv) cut = (string?)cv is { } cs && Standards.SectionLineChoices.Contains(cs) ? cs : throw new CommandException("A section's cut line is drawn whole, as its ends or not at all (whole, ends, none).");
            if (cut != null && !(category == Sections || (category == null && kinds.All(k => k == Sections)))) throw new CommandException("Only a section's mark has a cut line drawn whole, as its ends or not at all.");
            if (!reset && ends == null && line == null && cut == null) throw new CommandException("Say which ends, or whether the line is drawn.");
            const string nothing = "With no end and no line nothing is drawn: hide it in the view instead.";
            Look Changed(Look was)
            {
                var now = reset ? default : new Look(ends ?? was.Ends, line ?? was.Line, cut ?? was.Cut);
                if (now.Ends == "none" && (now.Line == false || now.Cut == "none")) throw new CommandException(nothing);
                return now;
            }
            var book = DraftingResources.Book(m);
            var id0 = Views.OwnView(ctx, view, attrs =>
            {
                var o = attrs[Key]?.DeepClone() as JsonObject ?? new JsonObject();
                if (category != null)
                {
                    if (Write(Changed(Read(o[category]))) is { } w) o[category] = w; else o.Remove(category);
                }
                var items = o["items"]?.DeepClone() as JsonObject ?? new JsonObject();
                for (var i = 0; i < ids.Count; i++)
                {
                    // An item's own look is checked as it will be drawn, over its category's.
                    var own = Read(items[ids[i]]);
                    var now = reset ? default : new Look(ends ?? own.Ends, line ?? own.Line, cut ?? own.Cut);
                    var all = Read(o[kinds[i]]);
                    if (kinds[i] == Sections)
                    {
                        // A section's mark as it will be drawn: the view's, else the section's own and the project's.
                        var section = m.Get(ids[i])!;
                        var drawn = SectionEnds.Resolve(book, section, new Look(now.Ends ?? all.Ends, null, now.Cut ?? all.Cut), plan);
                        if (drawn.Ends == "none" && drawn.Line == "none") throw new CommandException(nothing);
                    }
                    else if ((now.Ends ?? all.Ends) == "none" && (now.Line ?? all.Line) == false) throw new CommandException(nothing);
                    if (Write(now) is { } w) items[ids[i]] = w; else items.Remove(ids[i]);
                }
                if (items.Count > 0) o["items"] = items; else o.Remove("items");
                if (o.Count > 0) attrs[Key] = o; else attrs.Remove(Key);
            });
            return new JsonObject { ["id"] = id0 };
        });
    }
}
