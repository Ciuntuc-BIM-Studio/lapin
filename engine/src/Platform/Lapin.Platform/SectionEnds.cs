using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// How a section is marked at its ends (forum topic 565: the one-sided detail mark of GB/T 50001-2017 fig. 7.2.2): its heads
/// at both ends, at the start, at the end or none (<c>markEnds</c>), its cut line drawn whole, as short segments at its ends
/// only (<c>markLine</c> "ends", <c>markLineLength</c> paper mm long, in the heavy pen of the line's ends) or not at all, each
/// end's head with a symbol of its own if wanted (<see cref="SymbolSlots.SectionHeadFor"/>). A view's own choice
/// (<see cref="MarkDisplay"/>, category <c>sections</c>) goes first, then the section's, then the project's (Drafting standards:
/// <see cref="StyleBook.SectionHeads"/>, <see cref="StyleBook.SectionLine"/>, <see cref="StyleBook.SectionLineEnds"/>); nothing set:
/// both heads and the whole line, as Lapin always drew them. With the line's ends only, an end without its head drops its
/// segment too (fig. 7.2.2's single cut), both ends keeping theirs when neither has a head. Where another section or an
/// elevation marks the section (its trace), the trace keeps its head at the top unless the section has none, and the view's
/// own choice there counts from the bottom (start) to the top (end).
/// </summary>
public static class SectionEnds
{
    public const string EndsKey = "markEnds", LineKey = "markLine", LengthKey = "markLineLength";

    /// <summary>How a section's mark is drawn in one view: its heads' ends, its line (whole, ends, none) and its ends' length (paper mm).</summary>
    public readonly record struct Drawn(string Ends, string Line, double Length);

    static string? OneOf(JsonNode? n, string[] choices) => Standards.OneOfOrNull(n, choices);

    /// <summary>The section's own heads (or the project's), its own line (or the project's), its own ends' length (or the project's).</summary>
    public static Drawn Own(StyleBook book, Entity section) => new(
        OneOf(section.Attrs[EndsKey], Standards.SectionHeadChoices) ?? book.SectionHeads ?? "both",
        OneOf(section.Attrs[LineKey], Standards.SectionLineChoices) ?? book.SectionLine ?? "whole",
        Standards.MarkValue(section.Attrs[LengthKey], Standards.MinSectionLineEnds, Standards.MaxSectionLineEnds) ?? book.SectionLineEnds ?? Standards.DefaultSectionLineEnds);

    /// <summary>
    /// How the section's mark is drawn under a view's choice <paramref name="view"/>: in a plan, the view's over the section's
    /// own and the project's; in a section or an elevation (a trace), the view's over the head at the top (none when the section
    /// has none) and the whole dashed trace.
    /// </summary>
    public static Drawn Resolve(StyleBook book, Entity section, MarkDisplay.Look view, bool plan)
    {
        var own = Own(book, section);
        return plan
            ? new(view.Ends ?? own.Ends, view.Cut ?? own.Line, own.Length)
            : new(view.Ends ?? (own.Ends == "none" ? "none" : "end"), view.Cut ?? "whole", own.Length);
    }

    /// <summary>How <paramref name="view"/> draws the section's mark (a plan, or a section or an elevation it crosses).</summary>
    public static Drawn In(StyleBook book, Entity view, Entity section, bool plan) =>
        Resolve(book, section, MarkDisplay.Of(view, MarkDisplay.Sections, section.Id), plan);

    /// <summary>
    /// The pieces of a line drawn as its ends only: <paramref name="length"/> along it from the start and back from the end, at
    /// the ends asked for (both when neither is); the whole line once when they would meet or overlap.
    /// </summary>
    public static List<List<Vec2>> Segments(IReadOnlyList<Vec2> path, double length, bool atStart, bool atEnd)
    {
        if (path.Count < 2) return [];
        if (!atStart && !atEnd) (atStart, atEnd) = (true, true);
        var total = 0.0;
        for (var i = 0; i + 1 < path.Count; i++) total += (path[i + 1] - path[i]).Length;
        if (length <= 0 || total < 1e-9) return [];
        if (length >= total || (atStart && atEnd && 2 * length >= total)) return [path.ToList()];
        var r = new List<List<Vec2>>();
        if (atStart) r.Add(Between(path, 0, length));
        if (atEnd) r.Add(Between(path, total - length, total));
        return r;
    }

    /// <summary>The stretch of a polyline between two distances along it.</summary>
    static List<Vec2> Between(IReadOnlyList<Vec2> path, double from, double to)
    {
        var r = new List<Vec2>();
        var s = 0.0;
        for (var i = 0; i + 1 < path.Count; i++)
        {
            var (a, b) = (path[i], path[i + 1]);
            var l = (b - a).Length;
            if (l < 1e-12) continue;
            var (s0, s1) = (s, s + l);
            s = s1;
            if (s1 < from - 1e-12 || s0 > to + 1e-12) continue;
            var p = a + (b - a) * ((Math.Max(from, s0) - s0) / l);
            var q = a + (b - a) * ((Math.Min(to, s1) - s0) / l);
            if (r.Count == 0) r.Add(p);
            r.Add(q);
        }
        return r;
    }

    public static void Register(IModuleRegistry r)
    {
        // How sections are marked at their ends (forum topic 565): {ids: [section ids], ends?: "both" | "start" | "end" | "none"
        // (their heads), line?: "whole" | "ends" | "none" (their cut line), length?: paper mm (its ends' length)}, each null for the
        // project's (Drafting standards). One undo step for them all; a section with no head and no line is refused (Marker shown
        // in none hides it).
        r.Command("view.sectionMarkLook", "Section marker ends", (ctx, a) =>
        {
            var m = ctx.Model;
            var ids = (a["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if ((string?)a["id"] is { Length: > 0 } one) ids.Add(one);
            if (ids.Count == 0) throw new CommandException("Select a section first.");
            var sections = ids.Select(id => m.Get(id) is { Class: Views.Class } v && v.Str("kind") == "section" ? v : throw new CommandException("Only a section has heads and a cut line.")).ToList();
            if (!a.ContainsKey("ends") && !a.ContainsKey("line") && !a.ContainsKey("length")) throw new CommandException("Say which heads, which line or how long its ends are.");
            static string? Choice(JsonNode? given, string[] choices, string what) => given is null ? null
                : OneOf(given, choices) ?? throw new CommandException($"{what} ({string.Join(", ", choices)}).");
            var ends = Choice(a["ends"], Standards.SectionHeadChoices, "A section's heads are at both ends, the start, the end or none");
            var line = Choice(a["line"], Standards.SectionLineChoices, "A section's cut line is drawn whole, as its ends or not at all");
            double? length = null;
            if (a["length"] is not null)
                length = Standards.MarkValue(a["length"], Standards.MinSectionLineEnds, Standards.MaxSectionLineEnds)
                    ?? throw new CommandException($"A section's cut line ends are {Standards.MinSectionLineEnds}–{Standards.MaxSectionLineEnds} mm on paper.");
            var book = DraftingResources.Book(m);
            foreach (var s in sections)
            {
                var attrs = s.CloneAttrs();
                void Set(string key, JsonNode? value) { if (value is null) attrs.Remove(key); else attrs[key] = value; }
                if (a.ContainsKey("ends")) Set(EndsKey, ends);
                if (a.ContainsKey("line")) Set(LineKey, line);
                if (a.ContainsKey("length")) Set(LengthKey, length);
                var now = s.With(attrs: attrs);
                var drawn = Own(book, now);
                if (drawn.Ends == "none" && drawn.Line == "none")
                    throw new CommandException("With no head and no line the section is not marked at all: set Marker shown in to none instead.");
                ctx.Replace(now);
            }
            return null;
        });
    }
}
