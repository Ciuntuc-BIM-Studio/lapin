using System.Globalization;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// The roofs' timber as a cutting list (decision 229): every member of every framed roof, grouped by roof, role, section,
/// grade and length (to 10 mm), with the pieces, the total length and the volume; the totals per section and grade after.
/// </summary>
public sealed class RoofTimberSchedule : IScheduleSource
{
    public string Kind => "roofTimber";
    public string Label => "Roof timber";

    /// <summary>
    /// A line of the cutting list: its pieces' length to 10 mm (<see cref="Length"/>, what groups them) and, when known, their exact
    /// lengths added up (<see cref="TotalLength"/>; forum topic 512): the total length is that sum, not the rounded length times the pieces.
    /// </summary>
    public sealed record Row(string Roof, string Role, string Section, string Grade, double Length, int Count, double Volume, double? TotalLength = null)
    {
        public double Total => TotalLength ?? Length * Count;
    }

    /// <summary>
    /// A length to 10 mm as Lapin's tables write it (a half up, as the number reads: 2.065 m is 2.07), what the cutting list groups
    /// its pieces by, so a line's length is the one its column shows.
    /// </summary>
    public static double To10mm(double length) => double.Parse(length.ToString("0.00", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    public static List<Row> Rows(IModelView m)
    {
        var o = new List<Row>();
        foreach (var roof in m.OfClass(IfcClass.Roof).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (Roof.Resolve(roof, m) is not { Framed: true } r || Roof.Solve(r).Shape is not { } shape) continue;
            // As built (decision 4310): where the roof is trimmed to a main roof, its jack rafters as long as they are cut, its valley boards.
            var members = RoofJunctions.Framing(r, shape, m, RoofOpenings.Place(roof, shape, m, [])).Select(x => x.Member);
            o.AddRange(members.GroupBy(x => (Label: RoofParts.LabelOf(x), Section: Roof.TimberSection(x), Length: To10mm(x.Length)))
                .OrderBy(g => Order(g.First())).ThenBy(g => g.Key.Section, NaturalOrder.IgnoreCase).ThenByDescending(g => g.Key.Length)
                .Select(g => new Row(roof.Name, g.Key.Label, g.Key.Section, r.Grade, g.Key.Length, g.Count(), g.Sum(x => x.Volume), g.Sum(x => x.Length))));
        }
        return o;
    }

    /// <summary>
    /// A timber member as a part a field schedule lists (audit S1): what it is (its role's name, and the role's place in the
    /// list), its section, grade, length (to 10 mm, as the cutting list groups them) and volume, and which kind of element it is
    /// of (walls, floors, roofs: the order the timber schedule lists them in).
    /// </summary>
    public static ElementPart Part(string key, string role, object roleOrder, string section, string grade, double length, double volume, int elementOrder) =>
        ElementPart.Of(key, ("memberRole", role), ("memberRoleOrder", roleOrder), ("timberSection", section), ("timberGrade", grade),
            // Its exact length, shown (and grouped) to 10 mm: a column adding lengths up adds the exact ones (forum topic 512).
            ("timberLength", new FieldValue(length, To10mm(length).ToString("0.00", CultureInfo.InvariantCulture))),
            ("timberVolume", volume), ("timberElementOrder", elementOrder));

    public static readonly (string Key, string Label)[] PartFields =
    [
        ("memberRole", "Member"), ("memberRoleOrder", "Member's place in the list"), ("timberSection", "Section"), ("timberGrade", "Grade"),
        ("timberLength", "Length (m, to 10 mm)"), ("timberVolume", "Volume (m³)"), ("timberElementOrder", "Walls, floors, roofs: its element's place"),
    ];

    /// <summary>The members of a framed roof, each a part.</summary>
    public static IEnumerable<ElementPart> MemberParts(IModelView m, Entity roof)
    {
        if (roof.Class != IfcClass.Roof || Roof.Resolve(roof, m) is not { Framed: true } r || Roof.Solve(r).Shape is not { } shape) yield break;
        var i = 0;
        foreach (var x in RoofJunctions.Framing(r, shape, m, RoofOpenings.Place(roof, shape, m, [])).Select(x => x.Member))
            yield return Part((i++).ToString(CultureInfo.InvariantCulture), RoofParts.LabelOf(x), Order(x), Roof.TimberSection(x), r.Grade, x.Length, x.Volume, 2);
    }

    /// <summary>The roofs' members (<c>roofTimber</c>).</summary>
    sealed class Parts : IPartSource
    {
        public string Source => "roofTimber";
        public string Label => "Roof timber members";
        public IReadOnlyList<(string Key, string Label)> Fields => PartFields;
        public IEnumerable<ElementPart> PartsOf(IQueryContext q, Entity element) => MemberParts(q.Model, element);
    }

    /// <summary>
    /// The columns of the cutting list as a field schedule (the timber schedule's too): by element, member, section, grade and
    /// length, the pieces, total length and volume, a totals line per section and grade.
    /// </summary>
    public static string TemplateFields(string source, string elementHeading, string? classes) => $$"""
        {
          "source": "{{source}}",
          {{(classes != null ? $"\"filter\": {{ \"classes\": [\"{classes}\"] }}," : "")}}
          "groupBy": ["name", "memberRole", "timberSection", "timberGrade", "timberLength"], "groupColumns": false, "count": false, "totals": false,
          "sort": ["timberElementOrder", "name", "memberRoleOrder", "timberSection", { "field": "timberLength", "desc": true }],
          "subtotals": ["timberSection", "timberGrade"],
          "columns": [
            { "field": "name", "heading": "{{elementHeading}}", "aggregate": "first" },
            { "field": "memberRole", "heading": "Member", "aggregate": "first" },
            { "field": "timberSection", "heading": "Section", "aggregate": "first" },
            { "field": "timberGrade", "heading": "Grade", "aggregate": "first" },
            { "field": "timberLength", "heading": "Length (m)", "aggregate": "first", "decimals": 2 },
            { "field": "timberLength", "heading": "Pieces", "aggregate": "rows" },
            { "field": "timberLength", "heading": "Total length (m)", "aggregate": "sum", "decimals": 2 },
            { "field": "timberVolume", "heading": "Volume (m³)", "aggregate": "sum", "decimals": 3 }
          ]
        }
        """;

    /// <summary>The roofs' members as parts, and the field schedule that gives this table (audit S1).</summary>
    public static void RegisterTemplate(IModuleRegistry r)
    {
        r.Service<IPartSource>(new Parts());
        r.Service(ShippedScheduleTemplate.Of("roofTimber", "Roof timber", "roofTimber", TemplateFields("roofTimber", "Roof", IfcClass.Roof)));
    }

    static int Order(string role) => Array.IndexOf(["plate", "rafter", "jack", "topChord", "bottomChord", "web", "collar", "purlin", "ridge", "hip", "valley", "valleyBoard", "trimmer"], role) is var i and >= 0 ? i : 99;

    /// <summary>A member's place in the list: a jack rafter after the rafters (decision 4310).</summary>
    static int Order(RoofParts.Member x) => Order(x.Jack ? "jack" : x.Role);

    public ScheduleGrid Grid(IQueryContext q)
    {
        string N(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = Rows(q.Model);
        var grid = rows.Select(x => (IReadOnlyList<string>)[x.Roof, x.Role, x.Section, x.Grade, N(x.Length), x.Count.ToString(CultureInfo.InvariantCulture), N(x.Total), N(x.Volume, "0.000")]).ToList();
        foreach (var t in rows.GroupBy(x => (x.Section, x.Grade)).OrderBy(g => g.Key.Section, NaturalOrder.IgnoreCase))
            grid.Add(["Total", "", t.Key.Section, t.Key.Grade, "", t.Sum(x => x.Count).ToString(CultureInfo.InvariantCulture), N(t.Sum(x => x.Total)), N(t.Sum(x => x.Volume), "0.000")]);
        return new ScheduleGrid(Label, ["Roof", "Member", "Section", "Grade", "Length (m)", "Pieces", "Total length (m)", "Volume (m³)"], grid);
    }
}
