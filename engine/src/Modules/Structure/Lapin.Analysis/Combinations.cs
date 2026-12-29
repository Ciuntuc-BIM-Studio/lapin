using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis;

/// <summary>
/// The combinations of the load cases (docs/plan-fem.md §8.5), derived on every ask, after EN 1990 Annex A1 (buildings) with
/// its recommended values, indicative: the ultimate limit state's fundamental combination (6.10) with each variable case as the
/// leading one, Σ 1.35 Gk + 1.5 Qk,1 + Σ 1.5 ψ0,i Qk,i; the permanent cases alone, 1.35 Gk; with wind, 1.0 Gk + 1.5 W (the
/// permanent actions favourable); the serviceability characteristic (Σ Gk + Qk,1 + Σ ψ0,i Qk,i), frequent (Σ Gk + ψ1,1 Qk,1 +
/// Σ ψ2,i Qk,i) and quasi-permanent (Σ Gk + Σ ψ2,i Qk,i) combinations. A zoned permanent case takes γG,sup on the zones its span
/// pattern loads and γG,inf on the others, one span pattern per combination (the suffix /inf:&lt;zones&gt; names those). A zoned
/// variable case that accompanies a lead takes each of its arrangements, or none, as well (+&lt;caseId&gt;:&lt;zones&gt;, or :- for
/// none). The equilibrium combinations (equ/…, kind equ) are made when the project asks. Only the cases holding something take
/// part; a factor of zero is left out. Keys are stable: uls/&lt;caseId&gt;, uls/permanent, uls/wind-uplift, slsc/&lt;caseId&gt;,
/// slsf/&lt;caseId&gt;, slsq; the ULS keys take the span suffix, the serviceability ones never do.
/// </summary>
public static class Combinations
{
    /// <summary>EN 1990 Annex A1's recommended values, the set <c>en</c>'s (a project's own: <see cref="CombinationSettings"/>).</summary>
    public const double GammaG = 1.35, GammaQ = 1.5, GammaGFavourable = 1.0;

    public sealed record Factor(LoadCase Case, double Value);

    /// <summary>
    /// A combination: generated (its key stable, its name written from its factors) or the user's (<see cref="Source"/> user,
    /// key user/&lt;id&gt;, its own name); <see cref="Enabled"/> false when the project switched it off, <see cref="Missing"/>
    /// the cases a user's combination names that are gone. Only the active ones (<see cref="Active"/>) take part in results.
    /// </summary>
    public sealed record Combination(string Key, string Kind, string Name, IReadOnlyList<Factor> Factors)
    {
        public string Source { get; init; } = "generated";
        public string? Id { get; init; }
        public bool Enabled { get; init; } = true;
        public IReadOnlyList<string> Missing { get; init; } = [];
        public bool User => Source == "user";
        /// <summary>
        /// A user's combination's factors as the user entered them, one per case, where <see cref="Factors"/> (what is solved)
        /// differs: a zoned case's factor is repeated on each loaded zone's sub-case, a moving load's moved to one position's.
        /// What the Combinations tab lists and its edit writes back, so a case is never named by a sub-case id that is no
        /// case of the project. Null on a generated combination, which has no entered factors.
        /// </summary>
        public IReadOnlyList<Factor>? Entered { get; init; }
        /// <summary>The factors as a person reads them: the entered ones when there are any, else the solved ones.</summary>
        public IReadOnlyList<Factor> Shown => Entered ?? Factors;
        /// <summary>The shown factors as a name writes them: 1.35 G1 + 1.5 Q-A.</summary>
        public string Formula => string.Join(" + ", Shown.Select(Term));
        /// <summary>Whether it takes part in results, envelopes, checks and the export (a seismic one: with AEd, by the analysis).</summary>
        public bool Active => Enabled && Missing.Count == 0;
    }

    /// <summary>The active combinations but the seismic ones (those need AEd: <see cref="Solver.AnalysisRun"/> adds them).</summary>
    public static List<Combination> Static(IEnumerable<Combination> all) => all.Where(c => c.Active && c.Kind != UserCombinations.Seismic).ToList();

    static double R(double v) => Math.Round(v, 4);
    static string N(double v) => R(v).ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>A factor as a name writes it: none when it is 1 ("G1"), else its digits ("1.35 G1").</summary>
    static string Term(Factor f) => Math.Abs(f.Value - 1) < 1e-9 ? f.Case.Code : $"{R(f.Value).ToString("0.####", CultureInfo.InvariantCulture)} {f.Case.Code}";

    static Combination Make(string key, string kind, IEnumerable<Factor> factors)
    {
        var list = factors.Where(f => Math.Abs(f.Value) > 1e-12).Select(f => f with { Value = R(f.Value) }).ToList();
        return new Combination(key, kind, string.Join(" + ", list.Select(Term)), list);
    }

    /// <summary>A sub-case as a load case for a combination: its id the solver's (caseId or caseId:zone), its code naming the zone.</summary>
    static LoadCase Sub(LoadCase c, string? zone) => zone == null
        ? c with { ZoneGroup = [] }
        : c with { Id = SubCases.Of(c.Id, zone), Code = SubCases.Of(c.Code, zone), Name = $"{c.Name} ({zone})", ZoneGroup = [] };

    /// <summary>
    /// The loaded zones of each arrangement of a pattern-loaded lead, in the group's order (which follows the spans). The
    /// default (<see cref="LoadCases.PatternsAdjacent"/>) is EN 1992-1-1 5.1.3's simplified set: every zone loaded, alternate
    /// zones loaded (the odd ones, then the even ones), and any two adjacent zones loaded, each set once; <see cref="LoadCases.PatternsAll"/>
    /// is every non-empty subset (2^n − 1).
    /// </summary>
    public static List<List<string>> Arrangements(IReadOnlyList<string> zones, string patterns)
    {
        var o = new List<List<string>>();
        void Take(IEnumerable<string> on)
        {
            var list = on.ToList();
            if (list.Count > 0 && !o.Any(x => x.SequenceEqual(list))) o.Add(list);
        }
        Take(zones);
        if (patterns == LoadCases.PatternsAll)
            for (var mask = 1; mask < (1 << zones.Count) - 1; mask++)
                Take(zones.Where((_, i) => (mask & (1 << i)) != 0));
        else
        {
            Take(zones.Where((_, i) => i % 2 == 0));
            Take(zones.Where((_, i) => i % 2 == 1));
            for (var i = 0; i + 1 < zones.Count; i++) Take([zones[i], zones[i + 1]]);
        }
        return o;
    }


    /// <summary>A case's factors at one value: a zoned case's whole-case load and each loaded zone's sub-case, else the case itself.</summary>
    static IEnumerable<Factor> At(LoadsReport report, LoadCase c, double value) => Over(report, c, value, report.Zones(c));

    /// <summary>
    /// A case's factors with its zones <paramref name="on"/> loaded and the others off (their factor nought), its whole-case
    /// load with them; a case without zones is itself.
    /// </summary>
    static IEnumerable<Factor> Over(LoadsReport report, LoadCase c, double value, IReadOnlyList<string> on)
    {
        var zones = report.Zones(c);
        if (zones.Count == 0) return [new Factor(c, value)];
        var factors = new List<Factor>();
        if (report.WholeCase(c)) factors.Add(new Factor(Sub(c, null), value));
        factors.AddRange(zones.Select(z => new Factor(Sub(c, z), on.Contains(z) ? value : 0.0)));
        return factors;
    }

    /// <summary>
    /// The factors of the permanent cases (part 2): a zoned case's whole-case loads at <paramref name="whole"/> and each loaded
    /// zone's sub-case at <paramref name="zone"/>; a case with no zones is the case itself at <paramref name="whole"/>, as before.
    /// </summary>
    static IEnumerable<Factor> PermanentOf(LoadsReport report, IEnumerable<LoadCase> g, Func<LoadCase, double> whole, Func<LoadCase, string, double> zone)
    {
        foreach (var c in g)
        {
            var zones = report.Zones(c);
            if (zones.Count == 0) { yield return new Factor(c, whole(c)); continue; }
            if (report.WholeCase(c)) yield return new Factor(Sub(c, null), whole(c));
            foreach (var z in zones) yield return new Factor(Sub(c, z), zone(c, z));
        }
    }

    /// <summary>
    /// A per-span choice of the zoned permanent cases (part 2): <see cref="Favourable"/> the sub-case ids that take γG,inf, the
    /// other zones γG,sup; <see cref="Suffix"/> names them in the key (/inf:G1:L+G1:R), empty when none is favourable.
    /// </summary>
    sealed record SpanPattern(string Suffix, IReadOnlySet<string> Favourable);

    /// <summary>
    /// Most span patterns a project may have. Each pattern is made once per ULS lead's arrangement, so the cap bounds the
    /// combinations a project's zones can produce; a project over it gets the generator's combinations without spans, and a note.
    /// </summary>
    public const int MaxSpanPatterns = 256;

    /// <summary>
    /// Most ultimate combinations the arrangements of the accompanying zoned cases may give. Over it, an accompanying case
    /// loads all its zones, and a note says so.
    /// </summary>
    public const int MaxArranged = 1024;

    /// <summary>Most equilibrium combinations a project may have; over it none is made, and a note says so.</summary>
    public const int MaxEquilibrium = 2048;

    /// <summary>
    /// The per-span patterns of the zoned permanent cases (part 2): a case given zones has its zones taken as individual actions,
    /// the favourable and unfavourable parts of EN 1990 6.4.3.1(4) (a verification sensitive to the action's variation from place
    /// to place, a cantilever's back span); a permanent case without zones stays one action at one factor, Table A1.2(B) note 3's
    /// single source (the self weight is always such a case: it has no zone). Each case's zones take γG,sup or γG,inf zone by zone, in the sets of its own pattern (the zones at γG,sup
    /// are each arrangement of its zones, EN 1992-1-1 5.1.3's by default) and in the set where every zone takes γG,inf; the
    /// choices of the several cases combine. The first is all γG,sup, which is the generator's combination without spans. A
    /// project without a zoned permanent case has that one pattern alone, and so has one whose patterns pass
    /// <see cref="MaxSpanPatterns"/> (the note says so). Every key names its sub-cases (/inf:G1:L+G1:R), so a pattern's key
    /// depends only on its own favourable zones, whatever other cases hold.
    /// </summary>
    static List<SpanPattern> SpanPatterns(LoadsReport report, IEnumerable<LoadCase> g, List<string> notes)
    {
        var zoned = g.Where(c => report.Zones(c).Count > 0).ToList();
        if (zoned.Count == 0) return [new SpanPattern("", new HashSet<string>())];
        List<List<string>> Options(LoadCase c)
        {
            var zones = report.Zones(c);
            return Arrangements(zones, c.ZonePatterns).Select(on => zones.Where(z => !on.Contains(z)).ToList())
                .Append(zones.ToList())
                .DistinctBy(x => string.Join("+", x))
                .ToList();
        }
        // Counted up to just past the cap: eight cases of eight zones with every arrangement would overflow a long.
        var count = zoned.Aggregate(1L, (n, c) => Math.Min(n * Options(c).Count, MaxSpanPatterns + 1L));
        if (count > MaxSpanPatterns)
        {
            notes.Add($"The zoned permanent cases make more than {MaxSpanPatterns} span patterns, over the {MaxSpanPatterns} allowed: they are left out, and their zones take the factors of the cases without spans.");
            return [new SpanPattern("", new HashSet<string>())];
        }
        IEnumerable<List<string>> acc = [[]];
        foreach (var c in zoned)
        {
            var opts = Options(c);
            acc = acc.SelectMany(prefix => opts.Select(opt => prefix.Concat(opt.Select(z => SubCases.Of(c.Id, z))).ToList())).ToList();
        }
        return acc.Select(ids => new SpanPattern(
            ids.Count == 0 ? "" : "/inf:" + string.Join("+", ids),
            ids.ToHashSet())).ToList();
    }

    /// <summary>Every combination of the project, generated and the user's, the inactive ones among them (<see cref="Combination.Active"/>).</summary>
    public static (List<Combination> Combinations, List<string> Notes) Of(LoadsReport report, IModelView m)
    {
        var settings = CombinationSettings.Of(m);
        var (o, notes) = Generated(report, settings);
        o = o.Select(c => settings.Disabled.Contains(c.Key) ? c with { Enabled = false } : c).ToList();
        var byId = report.Cases.ToDictionary(c => c.Id);
        foreach (var u in UserCombinations.All(m))
        {
            var missing = u.Factors.Where(f => !byId.ContainsKey(f.CaseId)).Select(f => f.CaseId).ToList();
            var entered = u.Factors.Where(f => byId.ContainsKey(f.CaseId)).Select(f => new Factor(byId[f.CaseId], R(f.Factor))).ToList();
            var factors = entered.SelectMany(f => At(report, f.Case, f.Value)).ToList();
            // A case with a moving load: one combination per position (the positions are alternatives, never summed).
            foreach (var (key, picked, at) in Positions(report, u.Key, factors))
                o.Add(new Combination(key, u.Kind, picked.Length == 0 ? u.Name : $"{u.Name} ({picked})", at) { Source = "user", Id = u.Id, Enabled = !settings.Disabled.Contains(key), Missing = missing, Entered = entered });
            if (missing.Count > 0)
                notes.Add($"„{u.Name}” names {(missing.Count == 1 ? "a load case that is" : $"{missing.Count} load cases that are")} gone: left out of the results until its factors are set again.");
            else if (u.Kind == UserCombinations.Seismic)
                notes.Add($"„{u.Name}” is a seismic combination: its factors ± AEd, in the seismic and ULS envelopes once the seismic parameters are given.");
            else if (u.Kind == UserCombinations.Accidental)
                notes.Add($"„{u.Name}” is an accidental combination: checked as an ultimate one, with the persistent situation's γM (on the safe side).");
        }
        var off = o.Count(c => !c.Enabled);
        if (off > 0) notes.Add($"{off} combination{(off == 1 ? "" : "s")} switched off: left out of the results, the envelopes, the checks and the export.");
        return (o, notes);
    }

    /// <summary>The generated combinations by the project's factors (a project without settings: EN 1990 recommended, as before §13).</summary>
    static (List<Combination> Combinations, List<string> Notes) Generated(LoadsReport report, CombinationSettings settings)
    {
        var listed = settings.Factors.Listed;
        if (settings.Set == CombinationSettings.Asce7 && listed.Count == 0)
        {
            var asce = Asce7(report);
            if (settings.Equilibrium) asce.Notes.Add(NoEquilibriumFactors(settings));
            return asce;
        }
        var (gSup, gInf, gQ) = (settings.GammaGSup, settings.GammaGInf, settings.GammaQ);
        // γd of the safety class (1 without one): on the unfavourable actions of the ultimate combinations; the favourable
        // permanent ones (the wind's uplift) keep γG,inf, and the serviceability ones are as they are.
        var gd = settings.GammaD;
        var notes = new List<string>();
        var used = new List<LoadCase>();
        foreach (var c in report.Cases)
        {
            if (report.Empty(c)) notes.Add($"„{c.Code}” holds nothing: left out of the combinations.");
            else used.Add(c);
        }
        var g = used.Where(c => c.Permanent).ToList();
        var variable = used.Where(c => c.Variable).ToList();
        // The listed combinations take the rule pack's own factors and never the span patterns, so those are built only without a list.
        var spans = listed.Count == 0 ? SpanPatterns(report, g, notes) : new List<SpanPattern>();
        foreach (var c in used.Where(c => !c.Permanent && !c.Variable))
            notes.Add($"„{c.Code}” is an accidental action: the accidental combination is not made yet.");
        foreach (var c in variable.Where(c => c.OwnPsi == null && Categories.TableOf(c.Category) == null))
            notes.Add($"„{c.Code}” has no category: its ψ are category A's (0.7, 0.5, 0.3).");
        // A variable case with a moving point load: one sub-case per listed position, the positions one action's alternatives
        // (a snow or wind case's positions join its own action's alternatives).
        var q = new List<LoadCase>();
        foreach (var c in variable)
        {
            var positions = report.MovingPositions(c);
            if (positions.Count == 0) { q.Add(c); continue; }
            for (var i = 0; i < positions.Count; i++) q.Add(PositionCase(c, i));
        }

        // The variable actions: each case its own, but the derived snow's arrangements (undrifted, drifted) are one action and
        // the derived wind's directions another: a combination takes one case of each (EN 1990 6.4.3.2, one leading action
        // at a time; the arrangements are alternatives, never added together).
        var slots = new List<List<LoadCase>>();
        foreach (var c in q)
        {
            var slot = c.Exclusive is { } x ? slots.FirstOrDefault(s => s[0].Exclusive == x) : null;
            if (slot != null) slot.Add(c); else slots.Add([c]);
        }
        // Every choice of one case from each slot but the leading one's (the lead's own slot gives the lead).
        IEnumerable<HashSet<LoadCase>> Choices(LoadCase? lead)
        {
            IEnumerable<HashSet<LoadCase>> acc = [[]];
            foreach (var slot in slots)
            {
                if (lead != null && slot.Contains(lead)) continue;
                acc = acc.SelectMany(x => slot.Select(c => new HashSet<LoadCase>(x) { c })).ToList();
            }
            return acc;
        }
        var multi = slots.Where(s => s.Count > 1).SelectMany(s => s).ToHashSet();
        var o = new List<Combination>();
        // The keys made by Add: a set keeps the span loop from comparing each new key with every one made before it.
        var keys = new HashSet<string>();
        // A combination of the permanent cases (each its factor gp) and the variable cases in their order: the lead's factors at its
        // place, the others chosen each its factors. Its key says the alternatives it took (those with a factor) only, so a project
        // without alternatives keeps its keys.
        // An ultimate (uls) combination is made once per span pattern of the zoned permanent cases (part 2): its zones at γG,inf
        // where the pattern says so, the rest at gp; the serviceability ones are not spanned (every zone at gp, which is 1 there).
        // The keys of the combinations with an accompanying case not fully loaded: those whose factors another one holds are left out.
        var arrangements = new HashSet<string>();
        // The zoned cases an ultimate combination has beside its lead, in their order: each takes an arrangement of its zones or none.
        List<LoadCase> Accompanying(LoadCase? lead, HashSet<LoadCase> others, Func<LoadCase, double> fo) =>
            q.Where(c => c != lead && others.Contains(c) && report.Zones(c).Count > 0 && Math.Abs(fo(c)) > 1e-12).ToList();
        List<List<string>> Loadings(LoadCase c) => Arrangements(report.Zones(c), c.ZonePatterns).Append([]).ToList();
        void Add(string key, string kind, LoadCase? lead, IEnumerable<Factor> leadFactors, HashSet<LoadCase> others, Func<LoadCase, double> gp, Func<LoadCase, double> fo,
            IReadOnlyDictionary<LoadCase, List<string>>? on = null)
        {
            var suffix = string.Concat(q.Where(c => c != lead && others.Contains(c) && multi.Contains(c) && Math.Abs(fo(c)) > 1e-12).Select(c => "+" + c.Id));
            var partial = on == null ? "" : string.Concat(q.Where(c => on.TryGetValue(c, out var zones) && zones.Count < report.Zones(c).Count)
                .Select(c => "+" + SubCases.Of(c.Id, on[c].Count == 0 ? "-" : string.Join("+", on[c]))));
            var patterns = kind == "uls" ? spans.Cast<SpanPattern?>().ToList() : new List<SpanPattern?> { null };
            foreach (var span in patterns)
            {
                var factors = PermanentOf(report, g, gp, (c, z) => span != null && span.Favourable.Contains(SubCases.Of(c.Id, z)) ? settings.GammaFavourable(c) : gp(c))
                    .Concat(q.Where(c => c == lead || others.Contains(c)).SelectMany(c => c == lead ? leadFactors
                        : on != null && on.TryGetValue(c, out var zones) ? Over(report, c, fo(c), zones) : At(report, c, fo(c))))
                    .ToList();
                var full = key + suffix + partial + (span?.Suffix ?? "");
                if (!keys.Add(full)) continue;
                if (partial.Length > 0) arrangements.Add(full);
                o.Add(Make(full, kind, factors));
            }
        }
        // A ULS lead: a zoned variable case pattern-loaded (EN 1992-1-1 5.1.3), each arrangement its loaded zones at fl and the others
        // off, the whole-case load always on; the fully loaded one keeps the key uls/<id> (as before zones), the others name their
        // zones (uls/<id>:L+C). A case without zones is one combination as before.
        // The ultimate combinations of the expression, made below once it is known how many the accompanying arrangements give.
        var ultimate = new List<(string Key, LoadCase? Lead, IEnumerable<Factor> Factors, HashSet<LoadCase> Others, Func<LoadCase, double> Gp, Func<LoadCase, double> Fo)>();
        void Lead(LoadCase lead, HashSet<LoadCase> others, Func<LoadCase, double> gp, double fl, Func<LoadCase, double> fo)
        {
            var zones = report.Zones(lead);
            if (zones.Count == 0) { ultimate.Add(("uls/" + lead.Id, lead, [new Factor(lead, fl)], others, gp, fo)); return; }
            foreach (var on in Arrangements(zones, lead.ZonePatterns))
                ultimate.Add(("uls/" + lead.Id + (on.Count == zones.Count ? "" : SubCases.Separator + string.Join("+", on)), lead, Over(report, lead, fl, on), others, gp, fo));
        }
        // The set's own list (docs/plan-national-packs.md P4): each listed combination with every choice among the alternatives,
        // its groups' factors on their cases, named by the list and its factors; one the same as another made already is left out.
        var listedSls = listed.Any(c => c.Kind != "uls");
        if (listed.Count > 0)
            foreach (var (lc, i) in listed.Select((c, i) => (c, i + 1)))
            {
                var prefix = lc.Kind switch { "sls-characteristic" => "slsc", "sls-frequent" => "slsf", "sls-quasi" => "slsq", _ => "uls" };
                foreach (var others in Choices(null))
                {
                    var factors = PermanentOf(report, g, _ => lc.Of("G"), (_, _) => lc.Of("G")).Concat(q.Where(others.Contains).SelectMany(c => At(report, c, lc.Of(GroupOf(c))))).ToList();
                    var suffix = string.Concat(q.Where(c => others.Contains(c) && multi.Contains(c) && Math.Abs(lc.Of(GroupOf(c))) > 1e-12).Select(c => "+" + c.Id));
                    var made = Make($"{prefix}/list/{i}{suffix}", lc.Kind, factors);
                    if (made.Factors.Count == 0 || o.Any(x => x.Key == made.Key || x.Kind == made.Kind && x.Formula == made.Formula)) continue;
                    o.Add(made with { Name = $"{lc.Name}: {made.Name}" });
                }
            }
        else if (settings.Split)
        {
            // 6.10a: the permanent actions with γG,sup, every variable one at its combination value; 6.10b: ξ γG,sup, each lead in turn.
            if (q.Count > 0)
                foreach (var others in Choices(null))
                    ultimate.Add(("uls/6.10a", null, [], others, c => gd * settings.GammaUnfavourable(c), c => gd * gQ * c.Psi.Psi0));
            foreach (var lead in q)
                foreach (var others in Choices(lead))
                    Lead(lead, others, c => gd * settings.Xi * settings.GammaUnfavourable(c), gd * gQ, c => gd * gQ * c.Psi.Psi0);
        }
        else
            foreach (var lead in q)
                foreach (var others in Choices(lead))
                    Lead(lead, others, c => gd * settings.GammaUnfavourable(c), gd * gQ, c => gd * gQ * c.Psi.Psi0);

        long asked = 0;
        foreach (var u in ultimate)
        {
            var n = Accompanying(u.Lead, u.Others, u.Fo).Aggregate((long)spans.Count, (x, c) => Math.Min(x * Loadings(c).Count, MaxArranged + 1L));
            asked = Math.Min(asked + n, MaxArranged + 1L);
        }
        var arranged = asked <= MaxArranged;
        foreach (var u in ultimate)
        {
            IEnumerable<Dictionary<LoadCase, List<string>>> picks = [[]];
            if (arranged)
                foreach (var c in Accompanying(u.Lead, u.Others, u.Fo))
                    picks = picks.SelectMany(x => Loadings(c).Select(on => new Dictionary<LoadCase, List<string>>(x) { [c] = on })).ToList();
            foreach (var on in picks) Add(u.Key, "uls", u.Lead, u.Factors, u.Others, u.Gp, u.Fo, on);
        }
        if (!arranged)
            notes.Add($"The accompanying arrangements would make more than {MaxArranged} ultimate combinations: each accompanying case loads all its zones.");
        if (listed.Count == 0)
        {
            if (g.Count > 0)
                foreach (var span in spans)
                    o.Add(Make("uls/permanent" + span.Suffix, "uls", PermanentOf(report, g,
                        c => gd * settings.GammaUnfavourable(c),
                        (c, z) => span.Favourable.Contains(SubCases.Of(c.Id, z)) ? settings.GammaFavourable(c) : gd * settings.GammaUnfavourable(c))));
            // Wind with the permanent actions favourable: the uplift (every zone at γG,inf, as the whole case was); a wind case of the
            // roofs' pressure set lifts nothing.
            var winds = q.Where(c => c.Wind && c.RoofCpe != "max").ToList();
            foreach (var wind in winds)
                o.Add(Make(winds.Count == 1 ? "uls/wind-uplift" : $"uls/wind-uplift/{wind.Id}", "uls", PermanentOf(report, g, settings.GammaFavourable, (c, _) => settings.GammaFavourable(c)).Concat(At(report, wind, gd * gQ))));
        }
        if (!listedSls)
        {
        foreach (var lead in q)
            foreach (var others in Choices(lead))
                Add($"slsc/{lead.Id}", "sls-characteristic", lead, At(report, lead, 1), others, _ => 1, c => c.Psi.Psi0);
        foreach (var lead in q)
            foreach (var others in Choices(lead))
                Add($"slsf/{lead.Id}", "sls-frequent", lead, At(report, lead, lead.Psi.Psi1), others, _ => 1, c => c.Psi.Psi2);
        if (g.Count > 0 || q.Count > 0)
            foreach (var others in Choices(null))
                Add("slsq", "sls-quasi", null, [], others, _ => 1, c => c.Psi.Psi2);
        }
        var held = o.Where(c => c.Kind == "uls" && !arrangements.Contains(c.Key)).Select(Signature).ToHashSet();
        o.RemoveAll(c => arrangements.Contains(c.Key) && !held.Add(Signature(c)));
        if (settings.Equilibrium) Equilibrium(report, settings, g, q, slots, o, notes);
        o.RemoveAll(c => c.Factors.Count == 0);
        // Pattern loading said plainly: in the ultimate combinations a zoned case's arrangements, and everywhere else
        // (serviceability, the rules' listed combinations) all its zones.
        foreach (var c in q)
        {
            var zones = report.Zones(c);
            if (zones.Count == 0) continue;
            var lead = $"uls/{c.Id}";
            var count = o.Count(x => x.Key.StartsWith(lead, StringComparison.Ordinal) && (x.Key.Length == lead.Length || x.Key[lead.Length] is SubCases.Separator or '+' or '/'));
            var how = c.ZonePatterns == LoadCases.PatternsAll
                ? "every arrangement"
                : "EN 1992-1-1 5.1.3: all zones, alternate zones, each two adjacent zones";
            notes.Add(listed.Count > 0
                ? ZonesAllOn(c, zones, "the rules' listed combinations")
                : $"„{c.Code}” is pattern-loaded over its zones {string.Join(", ", zones)} where it leads an ultimate combination ({how}): {count} combination{(count == 1 ? "" : "s")}. "
                    + (arranged
                        ? "Where it accompanies one, or in 6.10a, those arrangements or none (EN 1990 6.4.3.2). Elsewhere all its zones are loaded (serviceability)."
                        : "Elsewhere all its zones are loaded (accompanying, 6.10a, serviceability)."));
        }
        // A zoned permanent case: its zones take γG,sup or γG,inf per span in the ultimate combinations (part 2); the others load all.
        // Past the cap there is the one pattern without spans: the cap's note says so, and the case loads all its zones as before.
        foreach (var c in g.Where(c => report.Zones(c).Count > 0))
        {
            var zones = report.Zones(c);
            var ownPatterns = spans.Select(s => string.Join("+", s.Favourable.Where(id => SubCases.Parent(id) == c.Id).Order(StringComparer.Ordinal))).Distinct().Count();
            notes.Add(listed.Count > 0
                ? ZonesAllOn(c, zones, "the rules' listed combinations")
                : spans.Count == 1
                    ? $"„{c.Code}” has zones ({string.Join(", ", zones)}): with no span patterns every combination loads all of them at the case's factor."
                    : $"„{c.Code}” takes γG,sup or γG,inf zone by zone ({string.Join(", ", zones)}) in the ultimate combinations, its zones as individual actions (EN 1990 6.4.3.1(4)): {ownPatterns} pattern{(ownPatterns == 1 ? "" : "s")} of its own, {spans.Count} with the other zoned permanent cases', the envelope keeping the worst. Its whole-case loads, as a case without zones, are one action at the unfavourable factor (Table A1.2(B) note 3); the wind's uplift takes γG,inf on every zone and the serviceability combinations load every zone.");
        }
        // The snow and wind notes stay as they were (the golden files read them); a moving point load's positions add their own.
        if (multi.Any(c => c.Exclusive == LoadCases.Snow || c.Exclusive == LoadCases.Wind))
            notes.Add($"The arrangements of the snow and the directions of the wind are alternatives: each combination takes one of them ({o.Count} combinations).");
        if (used.Any(c => report.MovingPositions(c).Count > 0))
            notes.Add($"A moving point load's positions are alternatives: each combination takes one of them ({o.Count} combinations).");

        var own = settings.OwnGammaGSup != null || settings.OwnGammaGInf != null || settings.OwnGammaQ != null || settings.OwnPsi.Count > 0;
        // A permanent case that is earth or water pressure: the set's own γ for it, or a word that the set gives it none and γG applies.
        if (listed.Count == 0)
            foreach (var c in g.Where(c => c.Category is { } k && Categories.PermanentKinds.Contains(k)))
            {
                var what = c.Category == Categories.Earth ? "earth pressure" : "water pressure";
                notes.Add(settings.KindOf(c) is { } kf
                    ? $"„{c.Code}” is {what}: γ {N(kf.Unfavourable)} unfavourable and {N(kf.Favourable)} favourable ({settings.Factors.Label})."
                    : $"„{c.Code}” is {what} and {settings.Factors.Label} gives it no factors of its own: it takes γG.");
            }
        if (settings.MissingSet != null)
            notes.Add($"The rules in use have no set of factors „{settings.MissingSet}”: the combinations take {settings.Factors.Label}.");
        if (listed.Count > 0)
        {
            notes.Add($"Indicative: {settings.Factors.Label}, the rules' list of {listed.Count} combination{(listed.Count == 1 ? "" : "s")}, each factor on its group as written (G permanent, Q imposed, S snow, W wind); yours to check against the edition in force.");
            notes.Add(listedSls
                ? "The serviceability combinations are the list's too."
                : "The list holds no serviceability combination: those are made from the set's ψ, as for EN 1990.");
            if (own || settings.SafetyClass != null || settings.OwnExpression != null)
                notes.Add("The project's own γ, γd and expression do not change a listed combination: change the list in the rules, or write the project's own combinations.");
            notes.Add("A seismic combination stays the project's own (with the seismic parameters).");
            return (o, notes);
        }
        if (settings.Set == CombinationSettings.En && !own && settings.BuiltinFactors)
            notes.Add("Indicative: EN 1990 Annex A1, the recommended values (γG 1.35, γQ 1.5, ψ by Table A1.1, snow for sites up to 1000 m).");
        else if (settings.Set == CombinationSettings.Cr0 && !own && settings.BuiltinFactors)
            notes.Add("Indicative: CR 0-2012 (γG 1.35, γQ 1.5 by its Table 7.2, ψ by its Table 7.1: snow 0.7, 0.5, 0.4; wind 0.7, 0.2, 0).");
        else if (settings.Set == CombinationSettings.Es && !own && settings.BuiltinFactors)
            notes.Add("Indicative: CTE DB SE (Spain), its Tables 4.1 and 4.2: γG 1.35 unfavourable and 0.80 favourable, γQ 1.5, ψ by its table (snow for sites up to 1000 m; wind 0.6, 0.5, 0); earth pressure 1.35 and 0.70 and water pressure 1.20 and 0.90 for the permanent cases of those kinds.");
        else if (!own)
            notes.Add($"Indicative: {settings.Factors.Label}, the rules' values: γG,sup {N(gSup)}, γG,inf {N(gInf)}, γQ {N(gQ)}; yours to check against the edition in force.");
        else
            notes.Add($"Indicative: {settings.Factors.Label}, with the project's own factors: γG,sup {N(gSup)}, γG,inf {N(gInf)}, γQ {N(gQ)}.");
        if (settings.SafetyClass != null)
            notes.Add(settings.Factors.SafetyClasses.ContainsKey(settings.SafetyClass)
                ? $"Safety class {settings.SafetyClass}: γd {N(gd)} on the unfavourable actions of the ultimate combinations (the favourable permanent ones keep γG,inf)."
                : $"The set has no safety class „{settings.SafetyClass}”: γd 1.");
        if (settings.SnowZone is { } zone)
            notes.Add($"ψ of snow by the site's s0,k {N(settings.SnowS0k ?? 0)} kN/m² (the set's zone from {N(zone.From)}): {N(zone.Psi.Psi0)}, {N(zone.Psi.Psi1)}, {N(zone.Psi.Psi2)}.");
        else if (settings.Factors.SnowZones.Count > 0 && settings.SnowS0k == null)
            notes.Add("The set gives ψ of snow by the site's s0,k: with no snow given for the site, its table's value is taken.");
        if (settings.Split)
            notes.Add(settings.Set == CombinationSettings.Cr0
                ? $"Expressions 6.10a and 6.10b (EN 1990), ξ = {N(settings.Xi)}: the project's choice; CR 0-2012 itself has only its expression 6.9 (EN's 6.10)."
                : $"Expressions 6.10a and 6.10b (EN 1990), ξ = {N(settings.Xi)}, instead of 6.10.");
        notes.Add("Not made yet: snow with the imposed load on roofs (EN 1991-1-1 3.3.2); the seismic combination comes with the seismic parameters (its own envelope).");
        return (o, notes);
    }

    static string Signature(Combination c) => string.Join(";", c.Factors.OrderBy(f => f.Case.Id, StringComparer.Ordinal).Select(f => f.Case.Id + "=" + N(f.Value)));

    static string NoEquilibriumFactors(CombinationSettings settings) => $"{settings.Factors.Label} has no equilibrium (EQU) factors: no equilibrium combinations are made.";

    /// <summary>
    /// The equilibrium combinations (EN 1990 6.4.2(1)a, Table A1.2(A)): each permanent case without zones, and each zone and
    /// whole-case load of a zoned one, is an action of its own, γG,sup where it destabilises or γG,inf where it stabilises
    /// (6.4.3.1(4); the derived self weight is one with its case's whole-case load). A variable action is taken only where it
    /// destabilises: one leading at γQ, the others at γQ ψ0, each case's parts in any choice. Every choice is made, so the
    /// envelope holds the worst at every point; past <see cref="MaxEquilibrium"/> none is made.
    /// </summary>
    static void Equilibrium(LoadsReport report, CombinationSettings settings, IReadOnlyList<LoadCase> g, IReadOnlyList<LoadCase> q,
        IReadOnlyList<List<LoadCase>> slots, List<Combination> o, List<string> notes)
    {
        if (settings.Factors.Equilibrium is not { } e) { notes.Add(NoEquilibriumFactors(settings)); return; }
        var gd = settings.GammaD;
        List<LoadCase> PartsOf(LoadCase c)
        {
            var zones = report.Zones(c);
            if (zones.Count == 0) return [c];
            var parts = zones.Select(z => Sub(c, z)).ToList();
            if (report.WholeCase(c)) parts.Insert(0, Sub(c, null));
            return parts;
        }
        var permanent = g.SelectMany(c => PartsOf(c).Select(part =>
            (Part: part, Factors: c.Category is { } k && e.PermanentKinds.TryGetValue(k, out var own) ? own : new CombinationSettings.KindFactors(e.GammaGSup, e.GammaGInf)))).ToList();
        if (permanent.Count == 0 && q.Count == 0) return;

        // The limit is counted before anything is made: the parts' choices grow as powers of two.
        const long over = MaxEquilibrium + 1L;
        long Product(long a, long b) => a >= over || b >= over ? over : Math.Min(a * b, over);
        long Choices(int parts) => parts >= 12 ? over : (1L << parts) - 1;
        var perSlot = slots.Select(slot => slot.Aggregate(0L, (n, c) => Math.Min(n + Choices(PartsOf(c).Count), over))).ToList();
        var variableChoices = 1L;
        for (var i = 0; i < slots.Count; i++)
            variableChoices = Math.Min(variableChoices + perSlot.Where((_, j) => j != i).Aggregate(perSlot[i], (n, x) => Product(n, x + 1)), over);
        if (Product(permanent.Count >= 12 ? over : 1L << permanent.Count, variableChoices) > MaxEquilibrium)
        {
            notes.Add($"The equilibrium (EQU) combinations are not made: the permanent parts and variable arrangements give more than {MaxEquilibrium}. Give fewer zones or permanent cases.");
            return;
        }

        // A case with some of its parts, the full one first.
        IEnumerable<(LoadCase Case, List<LoadCase> Parts)> SubsetsOf(LoadCase c)
        {
            var parts = PartsOf(c);
            for (var mask = (1 << parts.Count) - 1; mask > 0; mask--)
                yield return (c, parts.Where((_, i) => (mask & (1 << i)) != 0).ToList());
        }
        var options = slots.Select(slot => slot.SelectMany(SubsetsOf).ToList()).ToList();
        string Named((LoadCase Case, List<LoadCase> Parts) x) => x.Case.Id
            + (x.Parts.Count == PartsOf(x.Case).Count ? "" : SubCases.Separator + string.Join("+", x.Parts.Select(p => SubCases.Part(p.Id) ?? "*")));
        var made = new HashSet<string>();
        void Take((LoadCase Case, List<LoadCase> Parts)? lead, List<(LoadCase Case, List<LoadCase> Parts)> others)
        {
            var key = "equ/" + (lead is { } l ? Named(l) : "permanent") + string.Concat(others.Select(x => "+" + Named(x)));
            var variable = (lead is { } first ? first.Parts.Select(p => new Factor(p, gd * e.GammaQ)) : [])
                .Concat(others.SelectMany(x => x.Parts.Select(p => new Factor(p, gd * e.GammaQ * x.Case.Psi.Psi0)))).ToList();
            for (var mask = 0; mask < 1 << permanent.Count; mask++)
            {
                var low = permanent.Where((_, i) => (mask & (1 << i)) != 0).Select(p => p.Part.Id).ToList();
                var c = Make(key + (low.Count == 0 ? "" : "/inf:" + string.Join("+", low)), UserCombinations.Equilibrium,
                    permanent.Select((p, i) => new Factor(p.Part, (mask & (1 << i)) != 0 ? p.Factors.Favourable : gd * p.Factors.Unfavourable)).Concat(variable));
                if (c.Factors.Count > 0 && made.Add(Signature(c))) o.Add(c);
            }
        }
        Take(null, []);
        for (var i = 0; i < slots.Count; i++)
            foreach (var lead in options[i])
            {
                IEnumerable<List<(LoadCase Case, List<LoadCase> Parts)>> others = [[]];
                for (var j = 0; j < slots.Count; j++)
                    if (j != i)
                    {
                        var slot = options[j];
                        others = others.SelectMany(x => slot.Select(y => new List<(LoadCase Case, List<LoadCase> Parts)>(x) { y }).Prepend(x)).ToList();
                    }
                foreach (var x in others) Take(lead, x);
            }
        var count = o.Count(c => c.Kind == UserCombinations.Equilibrium);
        notes.Add($"Equilibrium (EQU), {e.Source}: γG,sup {N(e.GammaGSup)} or γG,inf {N(e.GammaGInf)} on each permanent case and zone as an action of its own, γQ {N(e.GammaQ)} on the variable actions where they destabilise (ψ0 on the accompanying ones) and none where they stabilise: {count} combination{(count == 1 ? "" : "s")}, in the EQU envelope only; the design checks take the ULS ones.");
    }

    /// <summary>
    /// ASCE/SEI 7-22 §2.3.1's basic combinations for strength design (docs/plan-aci-aisc.md §5), indicative: the permanent cases
    /// are D; a case of the roofs' category (H) is Lr; a snow case S (its arrangements alternatives); a wind case W (its
    /// directions alternatives); every other variable case L. (1) 1.4D; (2) 1.2D + 1.6L + 0.5(Lr or S); (3) 1.2D + 1.6(Lr or S) +
    /// (L or 0.5W); (4) 1.2D + 1.0W + L + 0.5(Lr or S); (5) 0.9D + 1.0W. L keeps 1.0 in (3) and (4) (the 0.5 the exception allows
    /// is the user's: switch the generated ones off and write them). Serviceability: D + L + (Lr or S) as the characteristic
    /// one, D + 0.5L as the long-term one (Appendix CC's commentary). Rain R and the seismic ones (6, 7) are not made here.
    /// </summary>
    static (List<Combination> Combinations, List<string> Notes) Asce7(LoadsReport report)
    {
        var notes = new List<string>();
        var used = new List<LoadCase>();
        foreach (var c in report.Cases)
        {
            if (report.Empty(c)) notes.Add($"„{c.Code}” holds nothing: left out of the combinations.");
            else used.Add(c);
        }
        var d = used.Where(c => c.Permanent).ToList();
        var q = used.Where(c => c.Variable).ToList();
        var w = q.Where(c => c.Wind).ToList();
        var s = q.Where(c => !c.Wind && (c.Category == Categories.Snow || c.Takes(LoadCases.Snow))).ToList();
        var lr = q.Where(c => !c.Wind && !s.Contains(c) && c.Category == "H").ToList();
        var l = q.Where(c => !w.Contains(c) && !s.Contains(c) && !lr.Contains(c)).ToList();
        foreach (var c in used.Where(c => !c.Permanent && !c.Variable))
            notes.Add($"„{c.Code}” is an accidental action: ASCE/SEI 7-22 §2.5's extraordinary events are not made.");
        // The roof's alternatives: the roof live loads together, or each snow arrangement.
        var roofs = new List<(string Key, List<LoadCase> Cases)>();
        if (lr.Count > 0) roofs.Add(("Lr", lr));
        roofs.AddRange(s.Select(c => (c.Id, new List<LoadCase> { c })));
        var o = new List<Combination>();
        void Add(string key, string kind, params (IEnumerable<LoadCase> Cases, double F)[] parts)
        {
            var factors = new List<Factor>();
            foreach (var (cases, f) in parts)
                foreach (var c in cases)
                    foreach (var fc in At(report, c, f))
                    {
                        var had = factors.FindIndex(x => x.Case.Id == fc.Case.Id);
                        if (had >= 0) factors[had] = factors[had] with { Value = factors[had].Value + fc.Value };
                        else factors.Add(fc);
                    }
            if (factors.All(x => Math.Abs(x.Value) < 1e-12) || o.Any(x => x.Key == key)) return;
            o.Add(Make(key, kind, factors));
        }
        if (d.Count > 0) Add("uls/asce7/1", "uls", (d, 1.4));
        var roofOrNone = roofs.Count > 0 ? roofs : [("none", new List<LoadCase>())];
        foreach (var (rk, rc) in roofOrNone)
        {
            if (l.Count > 0) Add($"uls/asce7/2/{rk}", "uls", (d, 1.2), (l, 1.6), (rc, 0.5));
            if (rc.Count > 0)
            {
                Add($"uls/asce7/3/{rk}/L", "uls", (d, 1.2), (rc, 1.6), (l, 1.0));
                foreach (var wc in w) Add($"uls/asce7/3/{rk}/{wc.Id}", "uls", (d, 1.2), (rc, 1.6), ([wc], 0.5));
            }
            foreach (var wc in w) Add($"uls/asce7/4/{rk}/{wc.Id}", "uls", (d, 1.2), ([wc], 1.0), (l, 1.0), (rc, 0.5));
            if (l.Count > 0 || rc.Count > 0) Add($"slsc/asce7/{rk}", "sls-characteristic", (d, 1.0), (l, 1.0), (rc, 1.0));
        }
        foreach (var wc in w) Add($"uls/asce7/5/{wc.Id}", "uls", (d, 0.9), ([wc], 1.0));
        if (d.Count > 0 || l.Count > 0) Add("slsq/asce7", "sls-quasi", (d, 1.0), (l, 0.5));
        o.RemoveAll(c => c.Factors.Count == 0);
        notes.Add("Indicative: ASCE/SEI 7-22 §2.3.1's basic combinations (LRFD): D the permanent cases, Lr the roofs' (category H), S the snow, W the wind, L the other variable ones; L at 1.0 in (3) and (4), its exception's 0.5 the engineer's to write; rain and the seismic combinations (6, 7) not made.");
        foreach (var c in report.Cases.Where(c => report.Zones(c).Count > 0 && !report.Empty(c)))
            notes.Add(ZonesAllOn(c, report.Zones(c), "ASCE 7's combinations"));
        // A case with a moving load: each combination once per position.
        o = o.SelectMany(c => Positions(report, c.Key, c.Factors.ToList()).Select(x => x.Key == c.Key ? c : Make(x.Key, c.Kind, x.Factors))).ToList();
        if (report.Cases.Any(c => report.MovingPositions(c).Count > 0))
            notes.Add($"A moving point load's positions are alternatives: each combination takes one of them ({o.Count} combinations).");
        return (o, notes);
    }

    /// <summary>A moving load's position as a load case for a combination: its id the solver's (caseId:@n), its code naming it.</summary>
    static LoadCase PositionCase(LoadCase c, int i) => c with
    {
        Id = SubCases.OfPosition(c.Id, i), Code = SubCases.Of(c.Code, SubCases.Position(i)), Name = $"{c.Name} ({SubCases.Position(i)})",
        ExclusiveOverride = c.Exclusive ?? "moving:" + c.Id,
    };

    /// <summary>
    /// A combination's factors once per choice of the positions of the moving loads among its cases (each case's factor moved
    /// to that position's sub-case), its key then followed by +caseId:@n for each; the factors as they are when none moves.
    /// </summary>
    static IEnumerable<(string Key, string Picked, List<Factor> Factors)> Positions(LoadsReport report, string key, List<Factor> factors)
    {
        var moving = factors.Select(f => f.Case).Where(c => report.MovingPositions(c).Count > 0).DistinctBy(c => c.Id).ToList();
        if (moving.Count == 0) { yield return (key, "", factors); yield break; }
        IEnumerable<List<LoadCase>> picks = [[]];
        foreach (var c in moving)
            picks = picks.SelectMany(x => Enumerable.Range(0, report.MovingPositions(c).Count).Select(i => new List<LoadCase>(x) { PositionCase(c, i) })).ToList();
        foreach (var pick in picks)
        {
            var by = pick.ToDictionary(p => SubCases.Parent(p.Id));
            yield return (key + string.Concat(pick.Select(p => "+" + p.Id)), string.Join(", ", pick.Select(p => p.Code)),
                factors.Select(f => by.TryGetValue(f.Case.Id, out var p) ? f with { Case = p } : f).ToList());
        }
    }

    /// <summary>The note of a zoned case that a set of combinations loads whole.</summary>
    static string ZonesAllOn(LoadCase c, IReadOnlyList<string> zones, string which) =>
        $"„{c.Code}” has zones ({string.Join(", ", zones)}): {which} load all of them; pattern loading is made for EN 1990's own combinations only.";

    /// <summary>The action group a variable case is in, for a listed combination: S its snow, W its wind, Q every other.</summary>
    static string GroupOf(LoadCase c) => c.Permanent ? "G" : c.Wind ? "W" : c.Category == Categories.Snow || c.Takes(LoadCases.Snow) ? "S" : "Q";

    public static JsonObject ToJson(Combination c)
    {
        var o = new JsonObject
        {
            ["key"] = c.Key, ["kind"] = c.Kind, ["name"] = c.Name,
            ["factors"] = new JsonArray(c.Shown.Select(f => (JsonNode)new JsonObject { ["caseId"] = f.Case.Id, ["code"] = f.Case.Code, ["factor"] = f.Value }).ToArray()),
            ["formula"] = c.Formula, ["source"] = c.Source, ["enabled"] = c.Enabled,
        };
        if (c.Id != null) o["id"] = c.Id;
        if (c.Missing.Count > 0) o["missing"] = new JsonArray(c.Missing.Select(x => (JsonNode)x).ToArray());
        return o;
    }

    /// <summary>
    /// The combination for the IFC structural view: its factors on the cases and sub-cases as the export writes them (a zone's
    /// sub-case is a load case of its own there).
    /// A moving load's position sub-case is its case's other loads and the moving load at that position: written as the case's
    /// factor and the position's (the export's position load case holds the moving load alone).
    /// </summary>
    public static StructuralCombinationData ToData(Combination c)
    {
        var factors = new List<(string, double)>();
        void Put(string id, double v)
        {
            var i = factors.FindIndex(x => x.Item1 == id);
            if (i >= 0) factors[i] = (id, factors[i].Item2 + v); else factors.Add((id, v));
        }
        foreach (var f in c.Factors)
        {
            if (SubCases.IsPosition(f.Case.Id)) Put(SubCases.Parent(f.Case.Id), f.Value);
            Put(f.Case.Id, f.Value);
        }
        return new(c.Key, c.Kind, c.Name, factors);
    }
}
