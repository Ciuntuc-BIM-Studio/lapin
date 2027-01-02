using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Analysis.Solver;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Platform.ProfileLibraries;

namespace Lapin.Analysis.Design;

/// <summary>A section and material a steel or timber bar's checks are tried on (the optimisation's fast estimate): its shape, material and timber class.</summary>
public sealed record OptimisationCandidate(SectionShape Shape, StructuralMaterial Material, TimberClass? Timber);

/// <summary>One parameter a proposal changes: <c>section</c> (a profile's name, or a timber size b×h in mm) or <c>material</c> (its grade), from and to.</summary>
public sealed record ParamChange(string Parameter, string From, string To)
{
    public JsonObject ToJson() => new() { ["parameter"] = Parameter, ["from"] = From, ["to"] = To };
}

/// <summary>
/// The section optimisation loop, stage O2 (docs/plan-fem-optimization.md §4, §5, §7): for each steel or timber bar out of the economic
/// band (an undersized one always), the cheapest change of its section (profiles of the libraries the project uses, its own family unless
/// the project allows others; timber's market sizes) and its material's grade (when allowed) that passes every check inside the band.
/// The candidates are ordered by a fast estimate (this run's forces, the candidate's resistance: its class, buckling and lateral
/// torsional buckling worked out again), priced by the project's estimate when it prices the bar (else its mass decides), and the ones
/// chosen are rechecked on the structural problem with the changes applied (stiffness, self-weight and mass changed) by a what-if: the
/// same command as Apply run on a copy of the model, the model untouched. The utilisation shown is the rechecked one. Indicative.
/// </summary>
public static partial class Proposals
{
    public const string ApplyCommand = "analysis.applyOptimisation";
    static string F(double v, string fmt = "0.00") => v.ToString(fmt, CultureInfo.InvariantCulture);
    static double R(double v, int digits = 4) => double.IsFinite(v) ? Math.Round(v, digits) : 999;

    // ── The libraries' profiles ──

    /// <summary>A profile a steel bar may take: its name, family, shape for the checks, kg per metre (at 7850 kg/m³) and the section a type keeps.</summary>
    public sealed record Profile(string Name, string Family, SectionShape Shape, double Area, JsonNode Section, bool Own);

    static readonly Lazy<List<Profile>> _builtIn = new(() => BuiltInProfiles.All
        .Where(p => p.Material == "steel")
        .Select(p => (P: p, S: p.Shape()))
        .Select(x => (x.P, x.S, Props: SectionProperties.Of(x.S)))
        .Where(x => x.Props != null)
        .Select(x => new Profile(x.P.Name, x.P.Family ?? ProfileTables.FamilyOrKind(x.P.Name, x.P.Kind), x.S, x.Props!.Area, JsonValue.Create(x.P.Name)!, false))
        .ToList());

    /// <summary>
    /// The steel profiles the project uses: its own copies of library profiles (those of the user's libraries it holds), then the
    /// built-in library's (by the standards the project's pickers offer, when it names them); a name once, the project's copy first.
    /// </summary>
    public static List<Profile> Library(IModelView m)
    {
        var o = new List<Profile>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in m.OfClass(ProjectProfiles.Class))
        {
            if (ProjectProfiles.Read(e) is not { Material: "steel" } p || !names.Add(p.Name)) continue;
            var s = p.Shape();
            if (SectionProperties.Of(s) is not { } props) continue;
            o.Add(new Profile(p.Name, p.Family ?? ProfileTables.FamilyOrKind(p.Name, p.Kind), s, props.Area, p.SectionJson(e.Id), true));
        }
        var standards = ProfileStandards.OfProject(m);
        foreach (var p in _builtIn.Value)
            if (names.Add(p.Name) && (standards == null || standards.Contains(ProfileStandards.En))) o.Add(p);
        return o;
    }

    [GeneratedRegex(@"^\s*(\d+(?:[.,]\d+)?)\s*[x×*]\s*(\d+(?:[.,]\d+)?)\s*$")] private static partial Regex Size();

    static double Mm(string s) => double.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture) / 1000;

    /// <summary>A timber size as a proposal writes it, b×h in mm (120×240).</summary>
    public static string SizeLabel(double b, double h) => $"{F(b * 1000, "0.#")}×{F(h * 1000, "0.#")}";

    /// <summary>
    /// The section a proposal's <c>to</c> names, as a type keeps it: a profile of the project's copies or of the built-in library by its
    /// name, or a rectangle b×h in millimetres (120×240). Null when it names none.
    /// </summary>
    public static JsonNode? SectionOf(IModelView m, string to)
    {
        if (Size().Match(to) is { Success: true } sm)
        {
            var (b, h) = (Mm(sm.Groups[1].Value), Mm(sm.Groups[2].Value));
            return b > 0 && h > 0 ? new JsonObject { ["kind"] = "rectangle", ["width"] = Math.Round(b, 6), ["depth"] = Math.Round(h, 6) } : null;
        }
        foreach (var e in m.OfClass(ProjectProfiles.Class))
            if (ProjectProfiles.Read(e) is { } p && string.Equals(p.Name, to.Trim(), StringComparison.OrdinalIgnoreCase)) return p.SectionJson(e.Id);
        return BuiltInProfiles.Find(to) is { } b2 ? JsonValue.Create(b2.Name) : null;
    }

    /// <summary>A proposal's section as the checks read it: a profile's shape, or the rectangle.</summary>
    public static SectionShape? ShapeOf(IModelView m, string to)
    {
        if (Size().Match(to) is { Success: true } sm) return new SectionShape("rectangle", Mm(sm.Groups[1].Value), Mm(sm.Groups[2].Value));
        return Library(m).FirstOrDefault(p => string.Equals(p.Name, to.Trim(), StringComparison.OrdinalIgnoreCase))?.Shape;
    }

    // ── Grades and materials ──

    [GeneratedRegex(@"\bS\s?(235|275|355|420|450|460)\b", RegexOptions.IgnoreCase)] private static partial Regex SteelGrade();
    [GeneratedRegex(@"\b(C(?:14|16|18|20|22|24|27|30|35|40|45|50)|GL\s?\d{2}[hc])\b(?!\s?/)", RegexOptions.IgnoreCase)] private static partial Regex TimberGrade();

    /// <summary>
    /// The material's name with another grade: its grade's word replaced (Steel S235 → Steel S355, Timber C24 → Timber C30), else the grade
    /// added to the name (Steel → Steel S355); a name that is a grade alone becomes the new one.
    /// </summary>
    public static string MaterialName(string current, string kind, string grade)
    {
        var re = kind == "steel" ? SteelGrade() : TimberGrade();
        if (re.IsMatch(current)) return re.Replace(current, grade, 1);
        return string.IsNullOrWhiteSpace(current) ? grade : $"{current.Trim()} {grade}";
    }

    /// <summary>The material a name reads as: the project's of that name (its own values), else the name's grade alone.</summary>
    public static StructuralMaterial MaterialOf(IModelView m, string name) =>
        m.OfClass(IfcClass.Material).FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is { } e
            ? StructuralMaterials.Of(m, e)
            : StructuralMaterials.Of(m, new Entity("optimisation:" + name, IfcClass.Material, name, new JsonObject()));

    // ── Who is resized ──

    /// <summary>A bar a proposal is sought for: its row, its pieces' checks, the element and its type, what it is now.</summary>
    internal sealed class Subject
    {
        public required Optimisation.Row Row;
        public required List<MemberDesign> Pieces;
        public required Entity Element;
        public Entity? Type;
        public required string Kind;              // steel | timber
        public required SectionShape Shape;
        public required string Section;           // its label: IPE 300, 120×240
        public required string Family;            // IPE, HEB; timber or glulam
        public required StructuralMaterial Mat;
        public required string MaterialName;
        public required string Grade;
        public TimberClass? Timber;
        public required double Length;
        public double Mass;
        public double? Cost;
        public bool Glulam => Family == "glulam";
    }

    /// <summary>A candidate: its section's label and shape, family, grade and material, kg per metre.</summary>
    internal sealed record Option(string Section, string Family, SectionShape Shape, string Grade, string MaterialName, StructuralMaterial Mat, TimberClass? Timber, double KgPerM)
    {
        public bool Same(Subject s) => string.Equals(Section, s.Section, StringComparison.OrdinalIgnoreCase) && string.Equals(Grade, s.Grade, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What the estimate says of a candidate over a group's pieces: the worst utilisation and its check; null when it cannot be checked.</summary>
    internal sealed record Estimated(Option Option, double U, Check? Governing);

    /// <summary>The label a section's shape is shown by: its designation (IPE 300), a rectangle's b×h in mm.</summary>
    public static string Label(SectionShape s, string fallback) => s.Kind == "rectangle" ? SizeLabel(s.Width, s.Depth) : s.Designation ?? fallback;

    static double Density(StructuralMaterial mat, string kind) => mat.Density?.Value ?? (kind == "steel" ? 7850 : 420);

    static double AreaOf(SectionShape s) => s.Kind == "rectangle" ? s.Width * s.Depth : SectionProperties.Of(s)?.Area ?? 0;

    /// <summary>Each element's mass (kg) as the run has it: its pieces' lengths times their section's area times their material's density.</summary>
    public static Dictionary<string, double> Masses(AnalysisRun run, IModelView m)
    {
        var o = new Dictionary<string, double>();
        var sp = run.Problem;
        var densities = new Dictionary<string, double>();
        for (var k = 0; k < sp.Members.Count && k < sp.Frames.Count; k++)
        {
            var src = sp.Frames[k].Source;
            if (src.MaterialId is not { } mid) continue;
            if (!densities.TryGetValue(mid, out var rho))
            {
                var mat = StructuralMaterials.Of(m, StructuralMaterials.EntityOf(m, mid));
                densities[mid] = rho = mat.Density?.Value ?? 0;
            }
            o[src.SourceId] = o.GetValueOrDefault(src.SourceId) + sp.Members[k].L * AreaOf(src.Section.Shape) * rho;
        }
        return o;
    }

    /// <summary>The bars of the run a proposal may be sought for (steel and timber, unlocked, resizable), by element.</summary>
    internal static Dictionary<string, Subject> Subjects(DesignRun run, IQueryContext q, IReadOnlyList<Optimisation.Row> rows, Dictionary<string, double> masses, out Dictionary<string, (string Reason, string Why)> refused)
    {
        var m = q.Model;
        refused = [];
        var resizers = q.Services.All<IMemberResizing>();
        var pieces = run.Members.GroupBy(x => x.SourceId).ToDictionary(g => g.Key, g => g.ToList());
        var sp = run.Run.Problem;
        var frames = new Dictionary<string, AFrame>();
        var lengths = new Dictionary<string, double>();
        for (var k = 0; k < sp.Members.Count && k < sp.Frames.Count; k++)
        {
            frames.TryAdd(sp.Frames[k].Source.SourceId, sp.Frames[k]);
            lengths[sp.Frames[k].Source.SourceId] = lengths.GetValueOrDefault(sp.Frames[k].Source.SourceId) + sp.Members[k].L;
        }
        var o = new Dictionary<string, Subject>();
        foreach (var r in rows)
        {
            if (r.Material is not ("steel" or "timber") || !pieces.TryGetValue(r.SourceId, out var ps) || !frames.TryGetValue(r.SourceId, out var f)) continue;
            if (r.Locked) { refused[r.SourceId] = ("locked", "Locked against resizing: checked, never proposed."); continue; }
            if (m.Get(r.SourceId) is not { } e || !resizers.Any(x => x.Handles(m, e)))
            {
                refused[r.SourceId] = ("notResizable", "Its section is not a type's Lapin can change here (a roof's framing, a tapered member, a reference)."); continue;
            }
            if (f.Source.Section.Key.Contains('@')) { refused[r.SourceId] = ("notResizable", "A tapered member keeps its taper: not resized."); continue; }
            if (ps.Any(p => p.Estimate == null)) { refused[r.SourceId] = ("notChecked", "Its checks could not be made on another section (no fy, a shape without rules)."); continue; }
            var mat = StructuralMaterials.Of(m, StructuralMaterials.EntityOf(m, f.Source.MaterialId!));
            var shape = f.Source.Section.Shape;
            var timber = r.Material == "timber" ? TimberDesign.Find(m, mat.Grade, mat.Name) : null;
            var family = r.Material == "timber" ? (timber?.Glulam == true ? "glulam" : "timber") : shape.Family ?? ProfileTables.FamilyOf(shape.Designation ?? f.Source.Section.Name) ?? shape.Kind;
            o[r.SourceId] = new Subject
            {
                Row = r, Pieces = ps, Element = e, Type = Types.Of(m, e), Kind = r.Material, Shape = shape, Section = Label(shape, f.Source.Section.Name), Family = family,
                Mat = mat, MaterialName = mat.Name, Grade = mat.Grade ?? timber?.Name ?? "", Timber = timber, Length = lengths.GetValueOrDefault(r.SourceId),
                Mass = masses.GetValueOrDefault(r.SourceId),
            };
        }
        return o;
    }

    // ── The candidates ──

    /// <summary>
    /// A group's candidates (its subjects share one): the sections allowed (the family, or the project's families for the kind; timber's
    /// market sizes of its kind, solid or glulam) times the grades allowed, the lightest first; the current one among them.
    /// </summary>
    internal static List<Option> Candidates(IModelView m, OptimisationSettings settings, Subject s)
    {
        var parameters = settings.Parameters(s.Kind);
        var sizesChange = parameters.Contains("section");
        var gradeChange = parameters.Contains("material");
        var set = s.Kind == "steel" ? "steel" : s.Glulam ? "glulam" : "timber";
        var grades = (gradeChange ? settings.Grades(set) : []).Prepend(s.Grade).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var mats = new List<(string Grade, string Name, StructuralMaterial Mat, TimberClass? Timber)>();
        foreach (var g in grades)
        {
            if (string.Equals(g, s.Grade, StringComparison.OrdinalIgnoreCase)) { mats.Add((s.Grade, s.MaterialName, s.Mat, s.Timber)); continue; }
            var name = MaterialName(s.MaterialName, s.Kind, g);
            var mat = MaterialOf(m, name);
            // Only a grade the checks read as the same kind of material, with its stiffness (GL32h without a class of the project's is left out).
            if (mat.Kind != s.Kind || mat.E == null) continue;
            if (s.Kind == "steel") { if (mat.Fy == null) continue; mats.Add((mat.Grade ?? g, name, mat, null)); }
            else if (TimberDesign.Find(m, mat.Grade, mat.Name) is { } tc && tc.Glulam == s.Glulam) mats.Add((tc.Name, name, mat, tc));
        }
        var o = new List<Option>();
        if (s.Kind == "steel")
        {
            var families = settings.Families(s.Row.Kind) is { } fs ? fs.Append(s.Family).ToArray() : [s.Family];
            var profiles = sizesChange
                ? Library(m).Where(p => families.Contains(p.Family, StringComparer.OrdinalIgnoreCase)).ToList()
                : [];
            if (!profiles.Any(p => string.Equals(p.Name, s.Section, StringComparison.OrdinalIgnoreCase)))
                profiles.Add(new Profile(s.Section, s.Family, s.Shape, AreaOf(s.Shape), JsonValue.Create(s.Section)!, false));
            foreach (var p in profiles)
                foreach (var (g, name, mat, _) in mats)
                    o.Add(new Option(p.Name, p.Family, p.Shape, g, name, mat, null, p.Area * Density(mat, "steel")));
        }
        else
        {
            var (widths, depths) = settings.Sizes(set);
            var sizes = sizesChange
                ? widths.SelectMany(b => depths.Where(h => s.Row.Kind == "column" || h >= b - 1e-9).Select(h => (B: b, H: h))).ToList()
                : [];
            if (!sizes.Any(x => Math.Abs(x.B - s.Shape.Width) < 1e-6 && Math.Abs(x.H - s.Shape.Depth) < 1e-6)) sizes.Add((s.Shape.Width, s.Shape.Depth));
            foreach (var (b, h) in sizes)
                foreach (var (g, name, mat, tc) in mats)
                    o.Add(new Option(SizeLabel(b, h), s.Family, new SectionShape("rectangle", b, h), g, name, mat, tc, b * h * Density(mat, "timber")));
        }
        return o.OrderBy(x => x.KgPerM).ThenBy(x => x.Section, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// A candidate's checks over the group's pieces by the estimate: the worst done check; null when a check the bar has now cannot be made
    /// on it (a class 4 section, a shape without rules).
    /// </summary>
    internal static Estimated? Estimate(IEnumerable<Subject> group, Option o)
    {
        double worst = 0;
        Check? gov = null;
        var c = new OptimisationCandidate(o.Shape, o.Mat, o.Timber);
        foreach (var s in group)
            foreach (var p in s.Pieces)
            {
                if (p.Estimate!(c) is not { } checks) return null;
                var doneNow = p.Checks.Where(x => x.Done).Select(x => x.Key).ToHashSet();
                if (checks.Any(x => !x.Done && (doneNow.Contains(x.Key) || p.Checks.All(y => y.Key != x.Key)))) return null;
                foreach (var x in checks.Where(x => x.Done))
                    if (gov == null || x.Utilisation > worst) (worst, gov) = (x.Utilisation, x);
            }
        return new Estimated(o, worst, gov);
    }

    /// <summary>What the search found for a group: the options that pass (the lightest of each family and grade), in the order they are chosen by, and why there is none.</summary>
    internal sealed record Found(List<Estimated> Options, Estimated? Largest, bool Tight);

    /// <summary>
    /// The lightest candidate of each family and grade that passes inside the band (η ≤ the tight limit), by the estimate; where none does,
    /// the lightest that passes at all (tight). Oversized bars only lighter than they are.
    /// </summary>
    internal static Found Search(List<Subject> group, List<Option> candidates, BandLimits limits)
    {
        var lead = group[0];
        var mass = lead.Shape.Kind == "rectangle" ? lead.Shape.Width * lead.Shape.Depth * Density(lead.Mat, lead.Kind) : AreaOf(lead.Shape) * Density(lead.Mat, lead.Kind);
        var oversized = group.All(s => s.Row.Classed.Band == Bands.Oversized);
        var inBand = new List<Estimated>();
        var passing = new List<Estimated>();
        Estimated? largest = null;
        foreach (var g in candidates.GroupBy(c => (c.Family, c.Grade)))
        {
            var list = g.ToList();
            Estimated? first = null, firstPass = null;
            foreach (var o in list)
            {
                if (oversized && o.KgPerM >= mass - 1e-9 && !o.Same(lead)) continue;
                if (Estimate(group, o) is not { } e) continue;
                if (e.U <= 1 + 1e-9) firstPass ??= e;
                if (e.U <= limits.High + 1e-9) { first = e; break; }
            }
            if (first != null) inBand.Add(first);
            else if (firstPass != null) passing.Add(firstPass);
            // The largest of the family in this grade: what "nothing passes" names.
            if (first == null && firstPass == null && list.Count > 0 && Estimate(group, list[^1]) is { } big && (largest == null || big.U < largest.U)) largest = big;
        }
        return inBand.Count > 0 ? new Found(inBand, largest, false) : new Found(passing, largest, true);
    }

    // ── The report ──

    /// <summary>A row's proposal: what changes, its estimate and the recheck, mass and cost.</summary>
    internal sealed class Proposal
    {
        public required Subject Lead;
        public required List<Subject> Group;
        public required Estimated Chosen;
        public required List<Estimated> Options;
        public required bool Tight;
        public Rechecked? Recheck;
        public int Rounds;
    }

    /// <summary>An element as the what-if's run has it: its utilisation, governing check and band, mass and cost.</summary>
    public sealed record Rechecked(string SourceId, double U, Check? Governing, string Band, string Reason, string Why, double Mass, double? Cost);

    /// <summary>The changes a proposal makes on one element, as Apply takes them.</summary>
    internal static List<ParamChange> Changes(Subject s, Option o)
    {
        var l = new List<ParamChange>();
        if (!string.Equals(o.Section, s.Section, StringComparison.OrdinalIgnoreCase)) l.Add(new("section", s.Section, o.Section));
        if (!string.Equals(o.Grade, s.Grade, StringComparison.OrdinalIgnoreCase)) l.Add(new("material", s.Grade, o.Grade));
        return l;
    }

    static JsonObject Item(string id, IEnumerable<ParamChange> changes) => new() { ["id"] = id, ["changes"] = new JsonArray(changes.Select(c => (JsonNode)new JsonObject { ["parameter"] = c.Parameter, ["to"] = c.To }).ToArray()) };

    /// <summary>
    /// The what-if: <paramref name="items"/> applied (Apply's command) on a copy, the analysis and the checks run there, each item's element
    /// read back with its mass and, when the project prices it, its cost. Null where there is no session to copy.
    /// </summary>
    public static Dictionary<string, Rechecked>? Recheck(IQueryContext q, JsonArray items, bool price)
    {
        if (items.Count == 0) return [];
        var ids = items.Select(x => (string?)x!["id"]).OfType<string>().ToList();
        return q.WhatIf(ApplyCommand, new JsonObject { ["items"] = items.DeepClone() }, copy =>
        {
            var run = DesignRun.Of(copy);
            var rows = Optimisation.Rows(run, copy.Model).ToDictionary(r => r.SourceId);
            var masses = Masses(run.Run, copy.Model);
            var costs = price ? copy.Services.Get<IElementCosts>()?.Of(copy, ids) : null;
            var o = new Dictionary<string, Rechecked>();
            foreach (var id in ids)
            {
                if (!rows.TryGetValue(id, out var r)) { o[id] = new Rechecked(id, double.NaN, null, Bands.Unverified, "unverified", "Not checked after the change.", masses.GetValueOrDefault(id), null); continue; }
                o[id] = new Rechecked(id, r.Utilisation, r.Governing, r.Classed.Band, r.Classed.Reason, r.Classed.Why, masses.GetValueOrDefault(id), costs?.Costs.TryGetValue(id, out var c) == true ? c : null);
            }
            return o;
        });
    }

    /// <summary>Each element's cost after <paramref name="items"/> were applied (a what-if without the analysis), for the options' prices; null without a session.</summary>
    static Dictionary<string, double>? Price(IQueryContext q, JsonArray items)
    {
        if (items.Count == 0) return [];
        var ids = items.Select(x => (string?)x!["id"]).OfType<string>().ToList();
        return q.WhatIf(ApplyCommand, new JsonObject { ["items"] = items.DeepClone() }, copy =>
            copy.Services.Get<IElementCosts>()?.Of(copy, ids)?.Costs.ToDictionary(kv => kv.Key, kv => kv.Value) ?? []);
    }

    /// <summary>What a run's proposals are: the elements' (by source) proposals and why there are none, timings.</summary>
    public sealed class Result
    {
        internal Dictionary<string, Proposal> Made { get; } = [];
        public Dictionary<string, (string Reason, string Why)> None { get; } = [];
        internal Dictionary<string, Subject> Subjects { get; set; } = [];
        public string? Currency { get; set; }
        public Dictionary<string, double> CurrentCosts { get; } = [];
        public double Ms { get; set; }
        public int WhatIfs { get; set; }
        public List<string> Notes { get; } = [];
    }

    /// <summary>
    /// Every steel and timber bar out of the economic band given its proposal (by element, or by type: the most loaded element governs).
    /// The search's choice for each group is rechecked all together on the what-if (Apply's command on a copy); one that the recheck finds
    /// over its band (forces redistributed, self-weight up) takes the next heavier candidate, up to three rounds.
    /// </summary>
    public static Result Compute(DesignRun run, IQueryContext q, string scope)
    {
        var sw = Stopwatch.StartNew();
        var m = q.Model;
        var res = new Result();
        var settings = OptimisationSettings.Of(DesignSettings.Project(m));
        var rows = run.OptimisationRows(m);
        var masses = Masses(run.Run, m);
        var subjects = Subjects(run, q, rows, masses, out var refused);
        res.Subjects = subjects;
        foreach (var (k, v) in refused) res.None[k] = v;
        // Today's prices of the bars, when the project's estimate prices them.
        var costs = q.Services.Get<IElementCosts>()?.Of(q, subjects.Keys.ToList());
        res.Currency = costs?.Currency;
        foreach (var (id, c) in costs?.Costs ?? new Dictionary<string, double>()) { res.CurrentCosts[id] = c; if (subjects.TryGetValue(id, out var s)) s.Cost = c; }
        var byCost = settings.Criterion == "cost" && costs != null;

        // The groups: each element alone, or the elements of a type together.
        var wanted = subjects.Values.Where(s => s.Row.Classed.Band is Bands.Undersized or Bands.Tight or Bands.Oversized).ToList();
        var groups = scope == "type"
            ? wanted.GroupBy(s => s.Type?.Id ?? s.Row.SourceId).Select(g => g.OrderByDescending(x => x.Row.Utilisation).ToList()).ToList()
            : wanted.Select(s => new List<Subject> { s }).ToList();
        var candidatesOf = new Dictionary<Subject, List<Option>>();
        foreach (var group in groups)
        {
            var lead = group[0];
            // A type's elements all fail or all pass together: undersized when any is, oversized only when all are.
            var cands = candidatesOf[lead] = Candidates(m, settings, lead);
            var found = Search(group, cands, lead.Row.Limits);
            if (found.Options.Count == 0)
            {
                var why = lead.Row.Classed.Band == Bands.Oversized
                    ? $"No lighter section passes within the band: {lead.Section} is the lightest of its {lead.Family} that does."
                    : found.Largest is { } big
                        ? $"The largest {big.Option.Family} in the libraries fails: {F(big.U)}, {big.Governing?.Name ?? "its checks"} ({big.Option.Section} {big.Option.Grade})."
                        : $"Nothing in the libraries can be checked for it.";
                foreach (var s in group) res.None[s.Row.SourceId] = (lead.Row.Classed.Band == Bands.Oversized ? "noLighter" : "nothingPasses", why);
                continue;
            }
            var ordered = found.Options.OrderBy(o => o.Option.KgPerM).ThenBy(o => o.Option.Same(lead) ? 0 : 1).ToList();
            res.Made[lead.Row.SourceId] = new Proposal { Lead = lead, Group = group, Chosen = ordered[0], Options = ordered, Tight = found.Tight };
        }

        // By cost: each option priced by the estimate on a what-if (the option applied, the estimate worked out on the copy), layer by layer.
        if (byCost && res.Made.Count > 0)
        {
            var layers = res.Made.Values.Max(p => p.Options.Count);
            var priced = new Dictionary<(string Lead, int Option), double>();
            for (var i = 0; i < layers; i++)
            {
                var items = new JsonArray();
                foreach (var p in res.Made.Values.Where(p => i < p.Options.Count))
                    foreach (var s in p.Group)
                        if (Changes(s, p.Options[i].Option) is { Count: > 0 } ch) items.Add((JsonNode)Item(s.Row.SourceId, ch));
                Dictionary<string, double>? layer;
                try { layer = Price(q, items); res.WhatIfs++; }
                catch (CommandException ex) { res.Notes.Add($"The options could not be priced: {ex.Message}"); layer = null; }
                if (layer == null) break;
                foreach (var p in res.Made.Values.Where(p => i < p.Options.Count))
                {
                    var sum = 0.0;
                    var all = true;
                    foreach (var s in p.Group)
                    {
                        if (Changes(s, p.Options[i].Option).Count == 0) { if (s.Cost is { } c0) sum += c0; else all = false; }
                        else if (layer.TryGetValue(s.Row.SourceId, out var c)) sum += c;
                        else all = false;
                    }
                    if (all) priced[(p.Lead.Row.SourceId, i)] = sum;
                }
            }
            foreach (var p in res.Made.Values)
            {
                // Priced for every option: the cheapest; otherwise mass decides, as without prices.
                if (Enumerable.Range(0, p.Options.Count).All(i => priced.ContainsKey((p.Lead.Row.SourceId, i))))
                {
                    var best = Enumerable.Range(0, p.Options.Count).MinBy(i => (priced[(p.Lead.Row.SourceId, i)], p.Options[i].Option.KgPerM));
                    p.Chosen = p.Options[best];
                    p.Options = [.. Enumerable.Range(0, p.Options.Count).OrderBy(i => priced[(p.Lead.Row.SourceId, i)]).Select(i => p.Options[i])];
                }
            }
        }

        // The proposals that change nothing (the bar is already the best) are none.
        foreach (var (id, p) in res.Made.ToList())
            if (p.Chosen.Option.Same(p.Lead))
            {
                res.Made.Remove(id);
                foreach (var s in p.Group) res.None[s.Row.SourceId] = ("noLighter", p.Lead.Row.Classed.Band == Bands.Oversized
                    ? $"No lighter or cheaper section passes within the band: {p.Lead.Section} {p.Lead.Grade} stays."
                    : $"{p.Lead.Section} {p.Lead.Grade} stays the best there is.");
            }

        // The recheck on the structural problem with every proposal applied; those over their band take the next heavier candidate, those
        // still under it (a lighter bar draws less of the load, a slab or a frame giving it to the stiffer parts) the lightest lighter one the
        // estimate, scaled by what the recheck said of it, keeps inside; one that rechecks over its band after a lighter step goes back.
        var good = new Dictionary<Proposal, (Estimated Chosen, Rechecked Recheck)>();
        const int Rounds = 4;
        for (var round = 1; round <= Rounds && res.Made.Count > 0; round++)
        {
            var items = new JsonArray();
            foreach (var p in res.Made.Values)
                foreach (var s in p.Group)
                    if (Changes(s, p.Chosen.Option) is { Count: > 0 } ch) items.Add((JsonNode)Item(s.Row.SourceId, ch));
            Dictionary<string, Rechecked>? rechecked;
            try { rechecked = Recheck(q, items, costs != null); res.WhatIfs++; }
            catch (CommandException ex) { res.Notes.Add($"The proposals could not be rechecked: {ex.Message}"); break; }
            if (rechecked == null) { res.Notes.Add("The proposals are the estimate's: there is no model to recheck them on."); break; }
            var again = false;
            foreach (var p in res.Made.Values)
            {
                var worst = p.Group.Select(s => rechecked.GetValueOrDefault(s.Row.SourceId)).OfType<Rechecked>().MaxBy(r => r.U);
                p.Recheck = worst;
                p.Rounds = round;
                var limit = p.Tight ? 1.0 : p.Lead.Row.Limits.High;
                if (worst != null && worst.U <= limit + 1e-9) good[p] = (p.Chosen, worst);
                if (worst == null || round == Rounds) continue;
                if (worst.U <= limit + 1e-9)
                {
                    if (worst.U >= p.Lead.Row.Limits.Low - 1e-9 || round >= Rounds - 1) continue;
                    var scale = worst.U / Math.Max(p.Chosen.U, 1e-9);
                    var lighter = candidatesOf[p.Lead].Where(o => o.Family == p.Chosen.Option.Family && o.Grade == p.Chosen.Option.Grade && o.KgPerM < p.Chosen.Option.KgPerM - 1e-9)
                        .Select(o => Estimate(p.Group, o)).OfType<Estimated>().Where(e => e.U * scale <= limit + 1e-9).MinBy(e => e.Option.KgPerM);
                    if (lighter == null) continue;
                    p.Chosen = lighter;
                    again = true;
                    continue;
                }
                // The next heavier of the same family and grade that the estimate passes.
                var next = candidatesOf[p.Lead].Where(o => o.Family == p.Chosen.Option.Family && o.Grade == p.Chosen.Option.Grade && o.KgPerM > p.Chosen.Option.KgPerM + 1e-9)
                    .Select(o => Estimate(p.Group, o)).OfType<Estimated>().FirstOrDefault(e => e.U <= limit * p.Chosen.U / Math.Max(worst.U, 1e-9) + 1e-9);
                if (next == null) continue;
                p.Chosen = next;
                again = true;
            }
            if (!again) break;
        }
        // Over its band at the end, after a lighter step: the last option that rechecked inside.
        foreach (var p in res.Made.Values)
        {
            var limit = p.Tight ? 1.0 : p.Lead.Row.Limits.High;
            if (p.Recheck is { } r && r.U > limit + 1e-9 && good.TryGetValue(p, out var g)) (p.Chosen, p.Recheck) = g;
        }
        res.Ms = sw.Elapsed.TotalMilliseconds;
        return res;
    }

    /// <summary>A row's current section, material and mass (and cost when asked and priced).</summary>
    public static JsonObject? CurrentJson(AnalysisRun run, IModelView m, Optimisation.Row r, IReadOnlyDictionary<string, double> masses, double? cost,
        IReadOnlyDictionary<string, AFrame> frames)
    {
        if (r.Material is not ("steel" or "timber") || !frames.TryGetValue(r.SourceId, out var f))
        {
            // Concrete, a slab or a wall: O3 proposes their sections and reinforcement.
            return null;
        }
        var matName = f.Source.MaterialId is { } mid ? StructuralMaterials.EntityOf(m, mid).Name : null;
        var shape = f.Source.Section.Shape;
        string? family = null, set = null;
        if (r.Material == "timber" && f.Source.MaterialId is { } tid)
        {
            var mat = StructuralMaterials.Of(m, StructuralMaterials.EntityOf(m, tid));
            set = family = TimberDesign.Find(m, mat.Grade, mat.Name)?.Glulam == true ? "glulam" : "timber";
        }
        else if (r.Material == "steel") { set = "steel"; family = shape.Family ?? ProfileTables.FamilyOf(shape.Designation ?? f.Source.Section.Name) ?? shape.Kind; }
        return new JsonObject
        {
            ["section"] = Label(shape, f.Source.Section.Name), ["material"] = matName, ["grade"] = r.Grade, ["family"] = family, ["set"] = set,
            ["mass"] = R(masses.GetValueOrDefault(r.SourceId), 2), ["cost"] = cost is { } c ? R(c, 2) : null,
        };
    }

    /// <summary>A row's proposal, or why there is none, as the report gives it (null when none was sought).</summary>
    public static void AddJson(JsonObject row, Result res, string sourceId, string scope)
    {
        var proposal = res.Made.Values.FirstOrDefault(p => p.Group.Any(s => s.Row.SourceId == sourceId));
        if (proposal == null)
        {
            if (res.None.TryGetValue(sourceId, out var none)) row["noProposal"] = new JsonObject { ["reason"] = none.Reason, ["why"] = none.Why };
            return;
        }
        var s = proposal.Group.First(x => x.Row.SourceId == sourceId);
        var o = proposal.Chosen.Option;
        var re = proposal.Recheck;
        var u = re?.U ?? proposal.Chosen.U;
        var kg = re?.Mass ?? o.KgPerM * s.Length;
        var reason = s.Row.Classed.Band == Bands.Oversized ? "lighter" : proposal.Tight || u > s.Row.Limits.High + 1e-9 ? "stillTight" : "passes";
        var gov = re?.Governing ?? proposal.Chosen.Governing;
        var changes = Changes(s, o);
        var said = string.Join(" and ", changes.Select(c => $"{c.From} → {c.To}"));
        var why = reason switch
        {
            "lighter" => $"{said}: η {F(u)} rechecked ({gov?.Name ?? "its checks"}), {F(s.Mass - kg, "0.#")} kg lighter.",
            "stillTight" => $"{said}: η {F(u)} rechecked ({gov?.Name ?? "its checks"}): it passes, but nothing in the libraries brings it inside the band.",
            _ => $"{said}: η {F(u)} rechecked ({gov?.Name ?? "its checks"}), {F(kg - s.Mass, "+0.#;-0.#")} kg.",
        };
        row["proposal"] = new JsonObject
        {
            ["changes"] = new JsonArray(changes.Select(c => (JsonNode)c.ToJson()).ToArray()),
            ["utilisation"] = R(u), ["estimate"] = R(proposal.Chosen.U), ["rechecked"] = re != null,
            ["governing"] = gov == null ? null : new JsonObject { ["key"] = gov.Key, ["name"] = gov.Name, ["combination"] = gov.Combination, ["combinationName"] = gov.CombinationName },
            ["band"] = re?.Band ?? (u > 1 + 1e-9 ? Bands.Undersized : u > s.Row.Limits.High + 1e-9 ? Bands.Tight : u < s.Row.Limits.Low - 1e-9 ? Bands.Oversized : Bands.Economic),
            ["mass"] = R(kg, 2), ["cost"] = re?.Cost is { } c ? R(c, 2) : null,
            ["reason"] = reason, ["why"] = why, ["scope"] = scope, ["rounds"] = proposal.Rounds,
            ["section"] = o.Section, ["grade"] = o.Grade, ["family"] = o.Family,
        };
    }

    /// <summary>What the rows' pickers offer: every library profile (name, family, kg/m), the grades by list, timber's sizes.</summary>
    public static JsonObject ChoicesJson(IModelView m, OptimisationSettings settings) => new()
    {
        ["profiles"] = new JsonArray(Library(m).Select(p => (JsonNode)new JsonObject { ["name"] = p.Name, ["family"] = p.Family, ["mass"] = R(p.Area * 7850, 2) }).ToArray()),
        ["grades"] = new JsonObject(OptimisationSettings.GradeSets.Select(g => KeyValuePair.Create(g, (JsonNode?)new JsonArray(settings.Grades(g).Select(x => (JsonNode)x).ToArray())))),
        ["sizes"] = new JsonObject(OptimisationSettings.SizeSets.Select(g => KeyValuePair.Create(g, (JsonNode?)new JsonObject
        {
            ["widths"] = new JsonArray(settings.Sizes(g).Widths.Select(x => (JsonNode)x).ToArray()), ["depths"] = new JsonArray(settings.Sizes(g).Depths.Select(x => (JsonNode)x).ToArray()),
        }))),
    };

    // ── Apply and the hand-edited rows ──

    /// <summary>An item of Apply or of the check: an element and the changes asked of it.</summary>
    public sealed record ItemChanges(string Id, IReadOnlyList<(string Parameter, string To)> Changes);

    public static List<ItemChanges> ReadItems(JsonNode? n)
    {
        if (n is not JsonArray a || a.Count == 0) throw new CommandException("items is a list of {id, changes: [{parameter: section | material, to}]}.");
        var o = new List<ItemChanges>();
        foreach (var x in a)
        {
            if (x is not JsonObject item || (string?)item["id"] is not { Length: > 0 } id) throw new CommandException("Each item names its element: {id, changes}.");
            var changes = new List<(string, string)>();
            foreach (var c in item["changes"] as JsonArray ?? throw new CommandException($"The item of „{id}” lists its changes: [{{parameter, to}}]."))
            {
                var p = (string?)c?["parameter"];
                if (p is not ("section" or "material")) throw new CommandException($"„{p}” is not a parameter a proposal changes on a bar: section or material.");
                if ((string?)c!["to"] is not { Length: > 0 } to) throw new CommandException($"The {p} change of „{id}” says what it changes to.");
                changes.Add((p, to.Trim()));
            }
            if (changes.Count == 0) throw new CommandException($"The item of „{id}” changes nothing.");
            if (o.Any(i => i.Id == id)) throw new CommandException($"„{id}” is given twice.");
            o.Add(new ItemChanges(id, changes));
        }
        return o;
    }

    /// <summary>
    /// <c>analysis.applyOptimisation {items: [{id, changes: [{parameter: section | material, to}]}]}</c>, one command and one undo step:
    /// each element's section (a profile's name, a timber size b×h in mm) and grade changed through its module (<see cref="IMemberResizing"/>):
    /// the elements that end with the same section and material go onto a type of theirs that has exactly it (same class), else onto a new
    /// one named after the section (IPE 220, GL24h 120×240); the elements keep their GlobalIds, the type they leave stays. A locked element,
    /// or one no module resizes, is refused, and nothing changes.
    /// </summary>
    public static JsonObject Apply(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var items = ReadItems(a["items"]);
        var resizers = ctx.Services.All<IMemberResizing>();
        var plans = new List<(IMemberResizing Resizer, Entity Element, string TypeClass, JsonNode Section, string Material, string Name)>();
        foreach (var item in items)
        {
            var e = m.Get(item.Id) ?? throw Refusal.Gone(item.Id);
            var type = Types.Of(m, e);
            if (Optimisation.Locked(m, e.Id, type?.Id)) throw new CommandException($"„{e.Name}” is locked against resizing: free it first.");
            var resizer = resizers.FirstOrDefault(r => r.Handles(m, e)) ?? throw new CommandException($"„{e.Name}” cannot be resized here: its section is not a type's Lapin changes.");
            if (type?.Attrs["section"]?.DeepClone() is not { } section) throw new CommandException($"„{e.Name}” has no type with a section to change.");
            var matEntity = type.Str("material") is { } mid ? m.Get(mid) : null;
            var matName = matEntity?.Name ?? "";
            var mat = matEntity != null ? StructuralMaterials.Of(m, matEntity) : null;
            var kind = mat?.Kind ?? "steel";
            var sectionLabel = LabelOf(section, type.Name);
            foreach (var (p, to) in item.Changes)
            {
                if (p == "section")
                {
                    section = SectionOf(m, to) ?? throw new CommandException($"„{to}” is no profile of the project's libraries, nor a size b×h in mm.");
                    sectionLabel = Size().IsMatch(to) ? SizeLabel(Json.Number(section["width"]) ?? 0, Json.Number(section["depth"]) ?? 0) : to;
                }
                else
                {
                    var name = MaterialName(matName, kind, to);
                    var read = MaterialOf(m, name);
                    if (mat != null && read.Kind != mat.Kind) throw new CommandException($"„{to}” is not a grade of {mat.Kind}.");
                    matName = name;
                    mat = read;
                }
            }
            var grade = mat?.Grade ?? "";
            var label = sectionLabel ?? "";
            var baseName = kind == "timber" ? $"{grade} {label}".Trim() : label;
            plans.Add((resizer, e, type.Class, section, matName, baseName));
        }
        var made = new JsonArray();
        foreach (var g in plans.GroupBy(x => (x.Resizer, x.TypeClass, Section: x.Section.ToJsonString(), x.Material)))
        {
            var first = g.First();
            var name = UniqueName(ctx.Model, first.TypeClass, first.Name, MaterialOf(ctx.Model, first.Material).Grade);
            var type = first.Resizer.Assign(ctx, g.Select(x => x.Element).ToList(), new ResizeTo(first.Section, first.Material, name));
            made.Add((JsonNode)new JsonObject { ["typeId"] = type.Id, ["typeName"] = ctx.Model.Get(type.Id)?.Name, ["ids"] = new JsonArray(g.Select(x => (JsonNode)x.Element.Id).ToArray()) });
        }
        return new JsonObject { ["types"] = made, ["count"] = plans.Count };
    }

    /// <summary>A type's section's name as a new type takes it: a profile's name, a rectangle's b×h in mm, else the type's own name.</summary>
    static string LabelOf(JsonNode section, string fallback) => section switch
    {
        JsonValue v when v.TryGetValue<string>(out var n) => n,
        JsonObject o when (string?)o["name"] is { Length: > 0 } n => n,
        JsonObject o when ((string?)o["kind"] ?? "rectangle") == "rectangle" && Json.Number(o["width"]) is { } b && Json.Number(o["depth"]) is { } h => SizeLabel(b, h),
        _ => fallback,
    };

    /// <summary>A new type's name: the section's (IPE 220, GL24h 120×240), its grade added when another type of the class has that name, then a number.</summary>
    static string UniqueName(IModelView m, string typeClass, string name, string? grade)
    {
        var taken = m.OfClass(typeClass).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name)) return name;
        if (grade is { Length: > 0 } && !name.Contains(grade, StringComparison.OrdinalIgnoreCase) && !taken.Contains($"{name} {grade}")) return $"{name} {grade}";
        for (var i = 2; ; i++) if (!taken.Contains($"{name} ({i})")) return $"{name} ({i})";
    }

    /// <summary>
    /// <c>analysis.optimisationCheck {items}</c> (answer 6: a row's value changed by hand): the items applied together on a what-if and
    /// rechecked there, each element's utilisation, governing check, band, mass and cost; <c>{problem}</c> when Apply would refuse them.
    /// </summary>
    public static JsonObject CheckJson(IQueryContext q, JsonObject a)
    {
        var items = a["items"] as JsonArray ?? throw new CommandException("items is a list of {id, changes: [{parameter, to}]}.");
        ReadItems(items);
        Dictionary<string, Rechecked>? rechecked;
        try { rechecked = Recheck(q, items, true); }
        catch (CommandException ex) { return new JsonObject { ["problem"] = ex.Message }; }
        if (rechecked == null) return new JsonObject { ["problem"] = "There is no model to recheck the changes on." };
        return new JsonObject
        {
            ["indicative"] = true,
            ["items"] = new JsonArray(rechecked.Values.Select(r => (JsonNode)new JsonObject
            {
                ["id"] = r.SourceId, ["utilisation"] = R(r.U), ["band"] = r.Band, ["reason"] = r.Reason, ["why"] = r.Why,
                ["governing"] = r.Governing == null ? null : new JsonObject { ["key"] = r.Governing.Key, ["name"] = r.Governing.Name, ["combination"] = r.Governing.Combination, ["combinationName"] = r.Governing.CombinationName },
                ["mass"] = R(r.Mass, 2), ["cost"] = r.Cost is { } c ? R(c, 2) : null,
            }).ToArray()),
        };
    }
}
