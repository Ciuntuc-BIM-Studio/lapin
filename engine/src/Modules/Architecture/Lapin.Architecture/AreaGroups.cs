using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A group of a scheme's areas (a building, a garage, a phase): its name (what formulas read, its letters and digits:
/// <c>Building_1.counted</c>), the label shown, and optionally a point that names the enclosure holding it (the building
/// standing there takes this name instead of <c>Building N</c>).
/// </summary>
public sealed record AreaGroup(string Name, string Label, Vec2? At);

/// <summary>
/// Area plans, stage 3, R3 (forum topic 385 post 6, Leo9idas): several buildings in one plan. An area's group is its own
/// (<c>group</c>, typed) or, absent, the enclosure it stands in, worked out on every ask: the ground storey's outer loops of
/// walls and columns, west to east, <c>Building 1</c>, <c>Building 2</c>… (or the name the scheme gives the one under a
/// group's point); an area on a storey above takes the enclosure under it. Formulas read each group's totals as
/// <c>Group.counted</c>, <c>Group.exempt</c>, <c>Group.excluded</c>, <c>Group.total</c>, <c>Group.areas</c>,
/// <c>Group.footprint</c> and <c>Group.type.Name</c>, beside the site's; the schedule lists Group → storey → type with a
/// subtotal per group when there are two groups or more (or the scheme names its groups).
/// </summary>
public static partial class AreaPlans
{
    public const string GroupKey = "group";
    static readonly string[] GroupStats = ["counted", "exempt", "excluded", "void", "total", "areas", "footprint"];
    static readonly Regex Numbered = new(@"^Building_\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>An enclosure of the ground storey: the name its group takes, the name it is derived as, its outline and area.</summary>
    public sealed record Enclosure(string Name, string Derived, IReadOnlyList<Vec2> Loop, double Area);

    static readonly RevisionCache<List<IReadOnlyList<Vec2>>> GroundCache = new();

    /// <summary>The ground storey's outer loops of material (each building's outline once, courtyards inside it), west to east.</summary>
    public static List<IReadOnlyList<Vec2>> GroundLoops(IModelView m, IServices? services)
    {
        if (services == null || Ground(m) is not { } ground) return [];
        return GroundCache.Get(ground, m, t =>
        {
            // The building's walls: a fence or a garden wall on the ground storey is no building (decision 5308).
            if (BuildingSpace(t, services, ground.Id).Space is not { } free) return [];
            var outer = free.Loops.Where(l => Polygon2.SignedArea(l) < 0).ToList();
            return outer.Where(l => !outer.Any(o => !ReferenceEquals(o, l) && Math.Abs(Polygon2.SignedArea(o)) > Math.Abs(Polygon2.SignedArea(l)) && Polygon2.Contains(o, l[0])))
                .OrderBy(l => Math.Round(l.Min(p => p.X), 3)).ThenBy(l => l.Min(p => p.Y)).ToList();
        });
    }

    /// <summary>The scheme's enclosures: each ground loop named <c>Building N</c>, or by the group whose point lies in it.</summary>
    public static List<Enclosure> Enclosures(IModelView m, IServices? services, AreaScheme scheme) =>
        GroundLoops(m, services).Select((l, i) =>
        {
            var derived = $"Building {i + 1}";
            var named = scheme.GroupList.FirstOrDefault(g => g.At is { } at && Polygon2.Contains(l, at))?.Name;
            return new Enclosure(named ?? derived, derived, l, Math.Abs(Polygon2.SignedArea(l)));
        }).ToList();

    /// <summary>An area's own group (typed), else null.</summary>
    public static string? OwnGroup(Entity area) => area.Str(GroupKey)?.Trim() is { Length: > 0 } g ? g : null;

    /// <summary>
    /// The area's group: its own, else the enclosure holding its point (its seed, else the middle of its outline), else one its
    /// outline overlaps; null when it stands in none.
    /// </summary>
    public static (string? Group, bool Derived) GroupOf(Entity area, Rooms.Outline? o, IReadOnlyList<Enclosure> enclosures)
    {
        if (OwnGroup(area) is { } own) return (own, false);
        if (o == null || enclosures.Count == 0) return (null, true);
        var at = area.Bool("auto") && Args.TryPoint(area.Attrs["seed"]) is { } seed ? seed : Centre(o);
        if (enclosures.FirstOrDefault(e => Polygon2.Contains(e.Loop, at)) is { } holding) return (holding.Name, true);
        var over = enclosures.FirstOrDefault(e => o.Outer.Any(p => Polygon2.Contains(e.Loop, p)) || e.Loop.Any(p => Polygon2.Contains(o.Outer, p)));
        return (over?.Name, true);
    }

    /// <summary>The groups a scheme knows now: those it names, the enclosures', the areas' own; in that order, each once.</summary>
    public static List<string> GroupNames(AreaScheme scheme, IReadOnlyList<Enclosure> enclosures, IEnumerable<Measured> measured)
    {
        var o = new List<string>();
        void Add(string? n) { if (n != null && !o.Any(x => string.Equals(TypeKey(x), TypeKey(n), StringComparison.OrdinalIgnoreCase))) o.Add(n); }
        foreach (var g in scheme.GroupList) Add(g.Name);
        foreach (var e in enclosures) Add(e.Name);
        foreach (var x in measured) Add(x.Group);
        return o;
    }

    /// <summary>A group worked out: its totals per status, its footprint and its types' totals, as formulas read them.</summary>
    public sealed record GroupResult(string Name, string Key, double Counted, double Exempt, double Excluded, double Footprint, int Areas, Dictionary<string, double> Types)
    {
        public double Total => Counted + Exempt + Excluded;

        public Dictionary<string, double> Bases() => new(StringComparer.OrdinalIgnoreCase)
        {
            ["counted"] = Counted, ["exempt"] = Exempt, ["excluded"] = Excluded, ["void"] = Excluded, ["total"] = Total, ["areas"] = Areas, ["footprint"] = Footprint,
        };
    }

    /// <summary>
    /// Each group's totals: its areas' per status and type; its footprint, its areas of a footprint type (any scheme) when it has
    /// some, else its enclosures' outlines on the ground storey.
    /// </summary>
    static List<GroupResult> Groups(IModelView m, IServices? services, AreaScheme scheme, IReadOnlyList<Measured> measured, double? step, string unit)
    {
        var enclosures = Enclosures(m, services, scheme);
        var flagged = Of(m).SelectMany(s => s.Types.Where(t => t.Footprint).Select(t => (s.Id, t.Name))).ToList();
        var prints = new List<(string? Group, double Area)>();
        if (flagged.Count > 0)
            foreach (var a in m.OfClass(Class).Where(a => flagged.Any(f => f.Id == SchemeIdOf(a) && string.Equals(f.Name, TypeOf(a), StringComparison.OrdinalIgnoreCase))))
            {
                var outline = Live(a, m, services);
                prints.Add((GroupOf(a, outline, enclosures).Group, outline?.NetArea ?? 0));
            }
        var o = new List<GroupResult>();
        foreach (var name in GroupNames(scheme, enclosures, measured))
        {
            var key = TypeKey(name);
            bool Same(string? g) => g != null && string.Equals(TypeKey(g), key, StringComparison.OrdinalIgnoreCase);
            var its = measured.Where(x => Same(x.Group)).ToList();
            double S(string cat) => AreaRounding.Sum(its.Where(a => a.Category == cat).Select(a => a.Area2), step, unit);
            var ownPrints = prints.Where(p => Same(p.Group)).ToList();
            var footprint = ownPrints.Count > 0 ? AreaRounding.Sum(ownPrints.Select(p => p.Area), step, unit)
                : AreaRounding.Sum(enclosures.Where(e => Same(e.Name)).Select(e => e.Area), step, unit);
            var types = scheme.Types.ToDictionary(t => TypeKey(t.Name), _ => 0.0, StringComparer.OrdinalIgnoreCase);
            foreach (var g in its.GroupBy(x => TypeKey(x.Type), StringComparer.OrdinalIgnoreCase)) types[g.Key] = AreaRounding.Sum(g.Select(x => x.Area2), step, unit);
            o.Add(new GroupResult(name, key, S("counted"), S("exempt"), S("excluded"), footprint, its.Count, types));
        }
        return o;
    }

    /// <summary>Whether a schedule or a legend lists the scheme's areas by group: it names groups, or its areas fall in two or more.</summary>
    public static bool Grouped(AreaScheme scheme, IEnumerable<Measured> measured) =>
        scheme.GroupList.Count > 0 || measured.Select(x => x.Group).OfType<string>().Select(TypeKey).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 2;

    /// <summary>What a formula reads of a group, <c>Group.stat</c> or <c>Group.type.Name</c>; a numbered building not there yet reads 0.</summary>
    static double? GroupName(string n, IReadOnlyDictionary<string, GroupResult>? groups)
    {
        var dot = n.IndexOf('.');
        if (dot <= 0) return null;
        var (head, rest) = (n[..dot], n[(dot + 1)..]);
        if (groups != null && groups.TryGetValue(head, out var g))
        {
            if (rest.StartsWith("type.", StringComparison.OrdinalIgnoreCase)) return g.Types.TryGetValue(rest[5..], out var t) ? t : null;
            return g.Bases().TryGetValue(rest, out var v) ? v : null;
        }
        if (Numbered.IsMatch(head) && (GroupStats.Contains(rest, StringComparer.OrdinalIgnoreCase) || rest.StartsWith("type.", StringComparison.OrdinalIgnoreCase))) return 0;
        return null;
    }

    // ─── Reading and writing ─────────────────────────────────────────────

    static AreaScheme ReadStage3(JsonObject o, AreaScheme s)
    {
        AreaFaces? faces = null;
        if (o["faces"] is JsonObject fo)
        {
            string F(string key, string fallback) => (string?)fo[key] is { } v && RoleFaces.Contains(v) ? v : fallback;
            var d = AreaFaces.Default;
            faces = new AreaFaces(F("external", d.External), F("party", d.Party), F("internal", d.Internal), F("site", d.Site));
        }
        var groups = (o["groups"] as JsonArray)?.OfType<JsonObject>().Select(ReadGroup).OfType<AreaGroup>().ToList();
        return s with { WallFaces = faces, Groups = groups is { Count: > 0 } ? groups : null };
    }

    static AreaGroup? ReadGroup(JsonObject g) =>
        ((string?)g["name"])?.Trim() is { Length: > 0 } n && TypeKey(n).Length > 0 ? new AreaGroup(n, Label(g, n)!, Args.TryPoint(g["at"])) : null;

    static JsonObject WriteStage3(AreaScheme s, JsonObject o)
    {
        if (s.WallFaces is { } f) o["faces"] = new JsonObject { ["external"] = f.External, ["party"] = f.Party, ["internal"] = f.Internal, ["site"] = f.Site };
        if (s.GroupList.Count > 0)
            o["groups"] = new JsonArray(s.GroupList.Select(g =>
            {
                var j = new JsonObject { ["name"] = g.Name, ["label"] = g.Label };
                if (g.At is { } at) j["at"] = new JsonArray(Math.Round(at.X, 6), Math.Round(at.Y, 6));
                return (JsonNode)j;
            }).ToArray());
        return o;
    }

    /// <summary>The stage-3 parts of an <c>updateAreaScheme</c>: the faces per role of wall and the groups (each null clears it).</summary>
    static AreaScheme ParseStage3(AreaScheme s, JsonObject a)
    {
        if (a.ContainsKey("faces"))
        {
            if (a["faces"] is not JsonObject fo) s = s with { WallFaces = null };
            else
            {
                var d = s.WallFaces ?? AreaFaces.Default;
                string F(string key, string current)
                {
                    if (!fo.ContainsKey(key)) return current;
                    var v = (string?)fo[key];
                    return v != null && RoleFaces.Contains(v) ? v : throw new CommandException($"A wall role is measured to the outside face, the centreline, the inside face or ignored (outside, centre, inside, ignore), not „{v}”.");
                }
                s = s with { WallFaces = new AreaFaces(F("external", d.External), F("party", d.Party), F("internal", d.Internal), F("site", d.Site)) };
            }
        }
        if (a.ContainsKey("groups"))
        {
            var groups = new List<AreaGroup>();
            foreach (var g in (a["groups"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var n = ((string?)g["name"])?.Trim() ?? "";
                if (TypeKey(n).Length == 0 || !char.IsLetter(TypeKey(n)[0])) throw new CommandException($"A group's name starts with a letter („{n}”).");
                if (Reserved.Contains(TypeKey(n))) throw new CommandException($"„{n}” is a name formulas know already: give the group another.");
                if (groups.Any(x => string.Equals(TypeKey(x.Name), TypeKey(n), StringComparison.OrdinalIgnoreCase))) throw new CommandException($"Two of the scheme's groups read as „{TypeKey(n)}”: each needs a name of its own.");
                groups.Add(new AreaGroup(n, Label(g, n)!, Args.TryPoint(g["at"])));
            }
            s = s with { Groups = groups.Count > 0 ? groups : null };
        }
        var names = s.CoefficientList.Select(c => c.Name).Concat(s.TotalList.Select(t => t.Name)).Concat(s.TargetList.Select(t => t.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (s.GroupList.FirstOrDefault(g => names.Contains(TypeKey(g.Name))) is { } clash)
            throw new CommandException($"The group „{clash.Name}” reads as a coefficient, total or target of the scheme: give one of them another name.");
        return s;
    }
}
