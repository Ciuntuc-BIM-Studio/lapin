using System.Globalization;
using Lapin.Architecture.Roofs;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Wood;

/// <summary>
/// Every piece of timber in the project as a cutting list (docs/plan-wood.md): the timber-frame walls' members and the
/// roofs' (RoofTimberSchedule), and the timber member frames' (trusses drawn as lines, decision 3264), grouped by element, member,
/// section, grade and length (to 10 mm), with the pieces, the total length and the volume; the totals per section and grade after.
/// </summary>
public sealed class TimberSchedule : IScheduleSource
{
    public string Kind => "timber";
    public string Label => "Timber";

    /// <summary>Every member of timber as a part (audit S1), and the field schedule that gives this cutting list.</summary>
    public static void RegisterTemplate(IModuleRegistry r)
    {
        r.Service<IPartSource>(new Parts());
        r.Service(ShippedScheduleTemplate.Of("timber", "Timber", "timber", RoofTimberSchedule.TemplateFields("timber", "Element", null)));
    }

    /// <summary>
    /// The timber (<c>timber</c>): a timber-frame wall's members, a joisted floor's, a framed roof's (a CLT roof's wall plates
    /// only: its rafters are its panels), each a part.
    /// </summary>
    sealed class Parts : IPartSource
    {
        public string Source => "timber";
        public string Label => "Timber members";
        public IReadOnlyList<(string Key, string Label)> Fields => [.. RoofTimberSchedule.PartFields, (RowField, "Row")];

        public IEnumerable<ElementPart> PartsOf(IQueryContext q, Entity e)
        {
            var i = 0;
            string Key() => (i++).ToString(CultureInfo.InvariantCulture);
            // A double stud wall's rows (decision 3740): each member says its row, in its name and in the Row field.
            if (e.Class == IfcClass.Wall && WoodModule.Of(q.Model, e, q.Geometry(e.Id), q.Services) is { } wall)
                return [.. wall.AllRows.SelectMany(r => r.Result.Members.Select(m => WithRow(RoofTimberSchedule.Part(Key(), Member(wall, r.Number, m.Role), Order(r.Number, m.Role), WoodModule.Section(m.Section), r.Spec.Grade, m.Length, m.Volume, 0), r.Number)))];
            if (e.Class == IfcClass.Slab && Joists.Of(q.Model, e) is { } floor)
                return [.. floor.Result.Members.Select(m => RoofTimberSchedule.Part(Key(), Joists.Label(m.Role), m.Role, WoodModule.Section(m.Section), floor.Spec.Grade, m.Length, m.Volume, 1))];
            if (e.Class == IfcClass.Roof)
            {
                var clt = CltSpec.OfRoof(e) != null;
                return RoofTimberSchedule.MemberParts(q.Model, e).Where(p => !clt || p.Fields["memberRole"].Text == "Wall plate");
            }
            // A timber member frame's members (decision 3264): its type's, built once for every frame of it.
            if (e.Class == MemberFrames.Class && MemberFrameCommands.TypeOf(q.Model, e) is { } frame && frame.Str("kind") == "timber")
                return [.. MemberFrames.BuildOf(frame).Where(b => b.Body != null).Select(b => RoofTimberSchedule.Part(Key(), MemberFrames.RoleLabel(b.Member.Role),
                    Array.IndexOf(MemberFrames.Roles, b.Member.Role), MemberFrames.Label(b.Member.Section), b.Member.Grade ?? frame.Str("grade") ?? "", b.Length, b.Volume, 3))];
            return [];
        }
    }

    /// <summary>The part field that says a wall member's row (decision 3740): 1 for the core's, 2, 3… for the further rows.</summary>
    public const string RowField = "timberRow";

    static ElementPart WithRow(ElementPart p, int row)
    {
        var fields = new Dictionary<string, FieldValue>(p.Fields, StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in ElementPart.Of("", (RowField, row)).Fields) fields[k] = v;
        return p with { Fields = fields };
    }

    /// <summary>A wall member's name in the list: its role's, and on a wall of more than one row, its row's (decision 3740): "Stud (row 2)".</summary>
    static string Member(WoodModule.WallFrame f, int row, string role) => f.Rows is { Count: > 0 } ? $"{WoodModule.Label(role)} (row {row})" : WoodModule.Label(role);

    /// <summary>A wall member's place in the list: the rows one after the other, each by its roles.</summary>
    static int Order(int row, string role) => (row - 1) * 100 + Array.IndexOf(Framing.Roles, role);

    public static List<RoofTimberSchedule.Row> Rows(IQueryContext q)
    {
        var o = new List<RoofTimberSchedule.Row>();
        foreach (var wall in q.Model.OfClass(IfcClass.Wall).OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ThenBy(w => w.Id))
        {
            if (WoodModule.Of(q.Model, wall, q.Geometry(wall.Id), q.Services) is not { } f) continue;
            foreach (var (number, spec, result) in f.AllRows)
                o.AddRange(result.Members.GroupBy(m => (m.Role, Section: WoodModule.Section(m.Section), Length: RoofTimberSchedule.To10mm(m.Length)))
                    .OrderBy(g => Array.IndexOf(Framing.Roles, g.Key.Role)).ThenBy(g => g.Key.Section, NaturalOrder.IgnoreCase).ThenByDescending(g => g.Key.Length)
                    .Select(g => new RoofTimberSchedule.Row(wall.Name, Member(f, number, g.Key.Role), g.Key.Section, spec.Grade, g.Key.Length, g.Count(), g.Sum(m => m.Volume), g.Sum(m => m.Length))));
        }
        // The joisted floors' members (decision 244).
        foreach (var slab in q.Model.OfClass(IfcClass.Slab).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Id))
        {
            if (Joists.Of(q.Model, slab) is not { } f) continue;
            o.AddRange(f.Result.Members.GroupBy(m => (m.Role, Section: WoodModule.Section(m.Section), Length: RoofTimberSchedule.To10mm(m.Length)))
                .OrderBy(g => g.Key.Role).ThenByDescending(g => g.Key.Length)
                .Select(g => new RoofTimberSchedule.Row(slab.Name, Joists.Label(g.Key.Role), g.Key.Section, f.Spec.Grade, g.Key.Length, g.Count(), g.Sum(m => m.Volume), g.Sum(m => m.Length))));
        }
        // A CLT roof's rafters and trusses are its panels now (decision 246): only its wall plates stay timber.
        var clt = q.Model.OfClass(IfcClass.Roof).Where(r => CltSpec.OfRoof(r) != null).Select(r => r.Name).ToHashSet();
        o.AddRange(RoofTimberSchedule.Rows(q.Model).Where(r => !clt.Contains(r.Roof) || r.Role == "Wall plate"));
        // The timber member frames (decision 3264): by frame name, so a truss repeated along a building adds its pieces.
        var frames = new List<(string Frame, string Role, int Order, string Section, string Grade, double Length, double Volume, double Exact)>();
        foreach (var e in q.Model.OfClass(MemberFrames.Class))
        {
            if (MemberFrameCommands.TypeOf(q.Model, e) is not { } type || type.Str("kind") != "timber") continue;
            foreach (var b in MemberFrames.BuildOf(type).Where(b => b.Body != null))
                frames.Add((e.Name, MemberFrames.RoleLabel(b.Member.Role), Array.IndexOf(MemberFrames.Roles, b.Member.Role), MemberFrames.Label(b.Member.Section),
                    b.Member.Grade ?? type.Str("grade") ?? "", RoofTimberSchedule.To10mm(b.Length), b.Volume, b.Length));
        }
        o.AddRange(frames.GroupBy(x => (x.Frame, x.Role, x.Order, x.Section, x.Grade, x.Length))
            .OrderBy(g => g.Key.Frame, NaturalOrder.IgnoreCase).ThenBy(g => g.Key.Order).ThenBy(g => g.Key.Section, NaturalOrder.IgnoreCase).ThenByDescending(g => g.Key.Length)
            .Select(g => new RoofTimberSchedule.Row(g.Key.Frame, g.Key.Role, g.Key.Section, g.Key.Grade, g.Key.Length, g.Count(), g.Sum(x => x.Volume), g.Sum(x => x.Exact))));
        return o;
    }

    public ScheduleGrid Grid(IQueryContext q)
    {
        string N(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = Rows(q);
        var grid = rows.Select(x => (IReadOnlyList<string>)[x.Roof, x.Role, x.Section, x.Grade, N(x.Length), x.Count.ToString(CultureInfo.InvariantCulture), N(x.Total), N(x.Volume, "0.000")]).ToList();
        foreach (var t in rows.GroupBy(x => (x.Section, x.Grade)).OrderBy(g => g.Key.Section, NaturalOrder.IgnoreCase))
            grid.Add(["Total", "", t.Key.Section, t.Key.Grade, "", t.Sum(x => x.Count).ToString(CultureInfo.InvariantCulture), N(t.Sum(x => x.Total)), N(t.Sum(x => x.Volume), "0.000")]);
        return new ScheduleGrid(Label, ["Element", "Member", "Section", "Grade", "Length (m)", "Pieces", "Total length (m)", "Volume (m³)"], grid);
    }
}
