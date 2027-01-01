using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// The lines of a job as an import makes them (issue #293): its codes corrected (recode: {point: code}, for the project alone, the
/// file stays as surveyed), its lines read with the project's letters (or letters: {top, foot}), each name's use (lineUses: {name:
/// both | foot | points | ignore}, else the project's), and which of them hold the surface. A name nobody has said anything of makes
/// no line: its points go by their codes, as in a job without lines. A line with something in doubt is drawn, out of the surface,
/// until the user says it is right (trust: its label); lines that cross at different heights stay out whatever is said: a surface has
/// one there.
/// </summary>
public sealed record LineImport(string Top, string Foot, IReadOnlyList<Rw5.Point> Points, Dictionary<string, string> FieldCodes, List<LineCodes.Line> All,
    List<LineImport.Made> Lines, List<Rw5.Point> Singles, HashSet<string> Taken, int LeftOut, List<string> BySigma, List<LineCodes.Doubt> Doubts, HashSet<string> Slips)
{
    /// <summary>A line to draw; Surface: a breakline too; Held: it would have been one but is in doubt, or crosses another.</summary>
    public sealed record Made(LineCodes.Line Line, bool Surface, bool Held);

    /// <summary>The kinds of doubt that keep a line out of the surface until it is trusted.</summary>
    static readonly string[] Holding = ["near", "unpaired", "upside", "long", "crosses"];

    public static LineImport Of(IModelView m, Rw5.Job job, JsonObject a, double? maxSigmaZ)
    {
        var table = SurveyLines.Of(m);
        var (top, foot) = a["letters"] != null ? SurveyLines.Letters(a["letters"]) : table != null ? (table.Top, table.Foot) : ("T", "F");
        var own = a["lineUses"] == null ? [] : SurveyLines.ReadUses(a["lineUses"]);
        string? Use(string name) => own.FindIndex(x => SurveyCodes.Same.Equals(x.Name, name)) is >= 0 and var i ? own[i].Use : table?.UseOf(name);

        // The codes corrected; the one typed in the field is kept beside.
        var field = new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<Rw5.Point> points = job.Points;
        if (a["recode"] is { } rc)
        {
            if (rc is not JsonObject given || given.Any(x => x.Value is not JsonValue v || !v.TryGetValue<string>(out _))) throw new CommandException("The codes corrected are {point: code}.");
            foreach (var (name, _) in given)
                if (points.All(p => p.Name != name)) throw new CommandException($"Point “{name}” is not in the job.");
            points = [.. points.Select(p =>
            {
                if (given[p.Name] is not { } to || (string)to! == p.Code) return p;
                field[p.Name] = p.Code;
                return p with { Code = (string)to! };
            })];
        }

        // An import that lists the codes to take reads no lines: it says itself what each point is.
        var all = a["codes"] != null ? [] : LineCodes.Lines(points.Select(p => new LineCodes.Shot(p.Name, p.Code, new Vec3(p.E, p.N, p.Z))), top, foot);
        // Shots less precise than the limit are out of the lines too: the line joins the ones beside them.
        var poor = maxSigmaZ is { } lim ? points.Where(p => p.SigmaZ > lim).Select(p => p.Name).ToHashSet() : [];
        var bySigma = new List<string>();
        var taken = new HashSet<string>();
        var singles = new List<string>();
        var leftOut = 0;
        var lines = new List<LineCodes.Line>();
        foreach (var l in all)
        {
            if (Use(l.Code.Name) is not { } use) { lines.Add(l); continue; }
            taken.UnionWith(l.Shots.Select(s => s.Point));
            if (use == SurveyLines.Ignore) { leftOut += l.Shots.Count; continue; }
            if (use == SurveyLines.Points) { singles.AddRange(l.Shots.Select(s => s.Point)); continue; }
            bySigma.AddRange(l.Shots.Where(s => poor.Contains(s.Point)).Select(s => s.Point));
            var good = l with { Shots = [.. l.Shots.Where(s => !poor.Contains(s.Point))] };
            if (good.Shots.Count > 0) lines.Add(good);
            if (good.Shots.Count == 1) singles.Add(good.Shots[0].Point);
        }

        // What each line not left aside is meant to be; one nobody has said anything of is looked at all the same.
        bool Wanted(LineCodes.Line l) => l.Shots.Count > 1 && Use(l.Code.Name) is { } u && (u == SurveyLines.Both || u == SurveyLines.FootOnly && !l.Code.Top);
        var doubts = LineCodes.Doubts(lines, [.. table?.Names.Select(x => x.Name) ?? []])
            // A wall whose top is only drawn may well be shot at its foot alone.
            .Where(d => d.Kind != "unpaired" || lines.First(l => l.Label == d.Line) is var l && !(Use(l.Code.Name) == SurveyLines.FootOnly && !l.Code.Top)).ToList();
        if (a["codes"] == null)
            doubts.AddRange(LineCodes.Misshapen(points.Where(p => !taken.Contains(p.Name)).Select(p => (p.Name, p.Code)),
                [.. (table?.Names.Select(x => x.Name) ?? []).Concat(all.Select(l => l.Code.Name)).Distinct(SurveyCodes.Same)], top, foot));
        // What the surface cannot hold whatever is said: told before the import, by the point to look at, in place of a plain crossing.
        // One height at each place: both lines are barred, but of a wall's own top and foot the foot stays.
        var wanted = lines.Where(Wanted).ToList();
        var barred = new HashSet<string>();
        for (var i = 0; i < wanted.Count; i++)
        {
            if (LineCodes.SelfAt(wanted[i]) is { } self) Clashes(wanted[i], wanted[i], self);
            for (var j = 0; j < i; j++)
            {
                var (x, y) = LineCodes.Pair(wanted[i], wanted[j]) && wanted[j].Code.Top ? (wanted[j], wanted[i]) : (wanted[i], wanted[j]);
                if (LineCodes.ClashAt(x, y) is { } at) Clashes(x, y, at);
            }
        }
        void Clashes(LineCodes.Line x, LineCodes.Line y, string at)
        {
            doubts.RemoveAll(d => d.Kind == "crosses" && (d.Line == x.Label && d.Other == y.Label || d.Line == y.Label && d.Other == x.Label));
            doubts.Add(new LineCodes.Doubt("clash", x.Label, at, y.Label));
            barred.Add(x.Label);
            if (!LineCodes.Pair(x, y)) barred.Add(y.Label);
        }
        var trust = (a["trust"] as JsonArray)?.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>().ToHashSet(SurveyCodes.Same) ?? [];
        var held = doubts.Where(d => Holding.Contains(d.Kind)).SelectMany(d => d.Kind switch
        {
            "crosses" or "upside" => new[] { d.Line, d.Other! },
            _ => [d.Line],
        }).ToHashSet(SurveyCodes.Same);
        held.ExceptWith(trust);
        var made = lines.Where(l => l.Shots.Count > 1 && Use(l.Code.Name) != null)
            .Select(l => Wanted(l) && !held.Contains(l.Label) && !barred.Contains(l.Label) ? new Made(l, true, false) : new Made(l, false, Wanted(l))).ToList();
        var by = points.ToDictionary(p => p.Name, StringComparer.Ordinal);
        // The names worth keeping: not one that looks like a slip, unless one of its lines was vouched for (a top only drawn is not asked about).
        var slips = doubts.Where(d => d.Kind == "near").GroupBy(d => lines.First(l => l.Label == d.Line).Code.Name, SurveyCodes.Same)
            .Where(g => !g.Any(d => trust.Contains(d.Line))).Select(g => g.Key).ToHashSet(SurveyCodes.Same);
        return new LineImport(top, foot, points, field, all, made, [.. singles.Select(n => by[n])], taken, leftOut, bySigma, doubts, slips);
    }

    /// <summary>The points of the lines to draw, line after line.</summary>
    public IEnumerable<Rw5.Point> Drawn
    {
        get
        {
            var by = Points.ToDictionary(p => p.Name, StringComparer.Ordinal);
            return Lines.SelectMany(l => l.Line.Shots).Select(s => by[s.Point]);
        }
    }

    /// <summary>
    /// The uses this import was given that are kept with the project, with its letters: those of the lines the job has once its codes
    /// are corrected, so a slip corrected away is not learned as a name.
    /// </summary>
    public SurveyLines? Learn(SurveyLines? table, JsonObject a)
    {
        var given = a["lineUses"] == null ? [] : SurveyLines.ReadUses(a["lineUses"]).Where(x => !Slips.Contains(x.Name) && All.Any(l => SurveyCodes.Same.Equals(l.Code.Name, x.Name))).ToList();
        return given.Count == 0 && a["letters"] == null ? table : new SurveyLines(Top, Foot, given).Into(table);
    }
}
