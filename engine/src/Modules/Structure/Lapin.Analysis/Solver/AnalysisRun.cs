using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Analysis.Seismic;
using Combination = Lapin.Analysis.Combinations.Combination;

namespace Lapin.Analysis.Solver;

/// <summary>
/// One linear static analysis of the model (docs/plan-fem.md §9): the solver's model and loads (<see cref="StructuralProblem"/>),
/// solved once for every case (<see cref="FrameSolver"/>), the combinations of S0 by superposition and the envelopes of the
/// ultimate and serviceability ones. Derived, never stored: kept in memory for the model's revision only.
/// </summary>
public sealed partial class AnalysisRun
{
    public const double Balanced = 1e-6;

    public required LoadsReport Report { get; init; }
    public required StructuralProblem Problem { get; init; }
    public FrameSolution? Solution { get; init; }
    /// <summary>The active combinations but the seismic ones (§13): what results, envelopes, checks and the export take.</summary>
    public required List<Combination> Combinations { get; init; }
    /// <summary>The user's active seismic combinations: their factors ± AEd, with the seismic analysis (§13.3).</summary>
    public List<Combination> SeismicCombinations { get; init; } = [];
    public required List<string> Notes { get; init; }
    public double TotalMs { get; init; }
    public bool Ok => Solution is { Ok: true };

    sealed class Hit(long revision, AnalysisRun run)
    {
        public long Revision { get; } = revision;
        public AnalysisRun Run { get; } = run;
    }
    static readonly ConditionalWeakTable<IModelView, Hit> Cache = new();

    /// <summary>The analysis at the model's revision: worked out the first time it is asked for, then kept until the model changes.</summary>
    public static AnalysisRun Of(IQueryContext q)
    {
        var m = q.Model;
        if (Cache.TryGetValue(m, out var hit) && hit.Revision == m.Revision) return hit.Run;
        var run = Compute(q);
        Cache.AddOrUpdate(m, new Hit(m.Revision, run));
        return run;
    }

    /// <summary>The analysis worked out anew, not kept (what <see cref="Of"/> keeps): to compare one way of solving with another.</summary>
    public static AnalysisRun Fresh(IQueryContext q) => Compute(q);

    static AnalysisRun Compute(IQueryContext q)
    {
        var sw = Stopwatch.StartNew();
        var rep = LoadsReport.Compute(q);
        var (allCombos, comboNotes) = global::Lapin.Analysis.Combinations.Of(rep, q.Model);
        var combos = global::Lapin.Analysis.Combinations.Static(allCombos);
        var seismicCombos = allCombos.Where(c => c.Active && c.Kind == UserCombinations.Seismic).ToList();
        var sp = StructuralProblem.Build(q.Model, rep);
        var notes = new List<string>(sp.Notes);
        var detached = sp.Model.PlacedSupports.Where(p => p.Detached).ToList();
        if (detached.Count > 0)
            notes.Add($"{detached.Count} placed support{(detached.Count == 1 ? " is" : "s are")} detached ({string.Join(", ", detached.Take(6).Select(p => $"„{p.Name}”"))}{(detached.Count > 6 ? "…" : "")}): could not be resolved to an analysis node within 1 cm of where {(detached.Count == 1 ? "it was" : "they were")} placed. Move {(detached.Count == 1 ? "it" : "them")} onto a node or delete {(detached.Count == 1 ? "it" : "them")}; the analysis does not run.");
        var conflicts = sp.Model.PlacedSupports.Where(p => p.Conflict).ToList();
        if (conflicts.Count > 0)
            notes.Add($"{conflicts.Count} placed supports conflict ({string.Join(", ", conflicts.Take(6).Select(p => $"„{p.Name}”"))}{(conflicts.Count > 6 ? "…" : "")}): two or more resolve to the same analysis node. Delete or move all but one at each node; the analysis does not run.");
        FrameSolution? sol = null;
        if (sp.Refused.Count == 0 && detached.Count == 0 && conflicts.Count == 0)
        {
            sp.Problem.Cases.AddRange(sp.Cases.Select(c => c.Loads));
            try { sol = FrameSolver.Solve(sp.Problem); }
            catch (InvalidOperationException ex) { notes.Add(ex.Message); }
        }
        if (sp.Refused.Count == 0 && detached.Count == 0 && conflicts.Count == 0 && sp.Problem.Elements.Count == 0 && sp.Problem.Shells.Count == 0)
            notes.Add(sp.Model.Shells.Any(x => x.Source.Kind == "wall")
                ? "No bars and no shells: the slabs' loads go straight into the load-bearing walls under them, their reactions."
                : "No bars, no shells and no load-bearing walls: nothing carries the loads.");

        if (sp.Problem.Shells.Count == 0)
            notes.Add("No shells: the bars carry everything; the slabs only carry loads to them (the 45° rule), the load-bearing walls are line supports (every node of theirs held in translation, free to turn).");
        if (sp.Problem.Elements.Count > 0) notes.Add("Bars as Timoshenko beams, their shear areas from the section (EN 1993-1-1 §6.2.6(3) for steel, 5/6·A for a rectangle).");
        if (sp.Model.LevelJoins > 0) notes.Add($"{sp.Model.LevelJoins} beam end{(sp.Model.LevelJoins == 1 ? "" : "s")} of another depth meet{(sp.Model.LevelJoins == 1 ? "s" : "")} a column at its joint: {(sp.Model.LevelJoins == 1 ? "its" : "their")} own level kept, a rigid arm to the joint.");
        if (sp.Model.Frames.Any(f => f.Eccentric)) notes.Add($"{sp.Model.Frames.Count(f => f.Eccentric)} bars with eccentric ends, joined to their nodes by rigid arms.");
        var pinned = sp.Releases.Values.Count(r => r.Source.StartsWith("pinned: "));
        var strong = sp.Releases.Values.Count(r => r.Source.StartsWith("pinned about"));
        if (pinned > 0) notes.Add($"{pinned} bar end piece{(pinned == 1 ? "" : "s")} pinned by default (the members a connection joins); analysis.setReleases changes them.");
        if (strong > 0) notes.Add($"{strong} timber roof member piece{(strong == 1 ? "" : "s")} pinned at their ends about their strong axis by default, held across it (S1 has no deck to hold the roof sideways); analysis.setReleases changes them.");
        if (sol is { Springs: > 0 } s) notes.Add($"{s.Springs} node{(s.Springs == 1 ? "" : "s")} free to turn without moving anything (only pinned ends meet there): held by a spring that takes no force.");
        if (sol?.Refused is { } refused) notes.Add(refused);
        foreach (var c in sp.Cases)
        {
            var code = rep.Cases.First(x => x.Id == SubCases.Parent(c.Loads.Id)).Code;
            if (c.Unmapped > 1e-6)
                notes.Add($"„{code}”: {R(c.Unmapped, 3)} kN of {c.UnmappedLoads} load{(c.UnmappedLoads == 1 ? "" : "s")} find nothing under them (no bar, slab or wall within reach) and are left out: {string.Join(", ", c.UnmappedSources.Take(6).Select(id => q.Model.Get(id)?.Name ?? id))}{(c.UnmappedSources.Count > 6 ? "…" : "")}.");
            if (c.RoofsExpected > 1e-9 && Math.Abs(c.RoofsPlaced - c.RoofsExpected) > 0.01 * c.RoofsExpected)
                notes.Add($"„{code}”: {R(c.RoofsPlaced, 2)} kN placed on the framed roofs' members where their area calls for {R(c.RoofsExpected, 2)} kN: check that the roof's members meet.");
            if (c.ToGround.Length > 1e-6) notes.Add($"„{code}”: {R(c.ToGround.Length, 2)} kN of the wind on the façades goes straight to the ground (the strip at their foot), outside the bars' sums.");
            if (c.WallsOwn > 1e-6) notes.Add($"„{code}”: the load-bearing walls' own weight ({R(c.WallsOwn, 2)} kN) goes straight to what holds them in S1, outside the bars' sums.");
        }
        if (sp.Cases.Sum(c => c.Spread) is var spread and > 0)
            notes.Add($"{spread} stretch{(spread == 1 ? "" : "es")} of line loads on a slab with no bar under {(spread == 1 ? "it" : "them")}: shared by the slab piece's corners as the point loads are, integrated along {(spread == 1 ? "it" : "them")}.");
        if (sp.Cases.Sum(c => c.OnCorners) is var corners and > 0)
            notes.Add($"{corners} point load{(corners == 1 ? "" : "s")} on a slab with no bar under {(corners == 1 ? "it" : "them")}: shared by the slab piece's corners (barycentric, bilinear on a quadrilateral), statically consistent.");
        if (sp.Cases.Any(c => c.OnRoofs > 0))
            notes.Add("Area loads on a framed roof: each rafter (or truss top chord; purlins where there are none) takes the load over its tributary width, half way to its neighbours (an edge one to the roof's edge); snow per horizontal projection (q·w·cos α along a sloping bar), other loads per true area.");
        if (sol is { Ok: true })
            foreach (var r in sol.Cases.Where(r => r.Balance > Balanced))
                notes.Add($"„{rep.Cases.First(x => x.Id == SubCases.Parent(r.Id)).Code}”: the reactions do not balance the loads (off by {r.Balance:0.###e+0} of them).");
        // S5 (§14.1): each static combination on its own when the analysis is nonlinear.
        var nonlinear = sol is { Ok: true } && CallsForNonlinear(sp) ? SolveNonlinear(sp, sol, combos, notes, q.Cancellation) : [];
        notes.AddRange(comboNotes);
        return new AnalysisRun
        {
            Report = rep, Problem = sp, Solution = sol, Combinations = combos, SeismicCombinations = seismicCombos, Notes = notes, NonlinearSets = nonlinear,
            TotalMs = sw.Elapsed.TotalMilliseconds,
        };
    }

    static double R(double v, int digits = 6) => Math.Round(v, digits);
    static JsonArray V3(Vec3 v, int digits = 6) => new(R(v.X, digits), R(v.Y, digits), R(v.Z, digits));
    static JsonArray Arr(IEnumerable<double> xs, int digits = 6) => new(xs.Select(x => (JsonNode)R(x, digits)).ToArray());

    // ------------------------------------------------------------ analysis.run

    public JsonObject RunJson()
    {
        var p = Problem.Problem;
        var o = new JsonObject
        {
            ["ok"] = Ok,
            ["dofs"] = Solution?.Dofs ?? 0,
            ["elements"] = Problem.Members.Count,
            ["nodes"] = Problem.Members.SelectMany(e => new[] { e.I, e.J }).Distinct().Count(),
            ["settings"] = Problem.Settings.ToJson(),
            ["solveMs"] = R(Solution?.SolveMs ?? 0, 2),
            ["totalMs"] = R(TotalMs, 2),
            ["profile"] = Solution?.Profile ?? 0,
        };
        var cases = new JsonArray();
        foreach (var c in Report.Cases)
        {
            // A zoned case's sub-cases (caseId:zone) summed for its row: the case holds its whole-case loads, each zone its own.
            var mcs = Problem.Cases.Where(x => SubCases.Parent(x.Loads.Id) == c.Id).ToList();
            var rs = Solution?.Cases.Where(x => SubCases.Parent(x.Id) == c.Id).ToList() ?? [];
            var unmapped = mcs.Sum(m => m.Unmapped);
            // A moving load's positions are alternatives, each the whole case: the row shows the first, its unmapped the worst.
            if (mcs.Any(m => SubCases.IsPosition(m.Loads.Id)))
            {
                unmapped = mcs.Max(m => m.Unmapped);
                var first = SubCases.OfPosition(c.Id, 0);
                mcs = mcs.Where(m => m.Loads.Id == first).ToList();
                rs = rs.Where(r => r.Id == first).ToList();
            }
            var sumLoads = rs.Count > 0
                ? rs.Aggregate(Vec3.Zero, (a, r) => a + r.SumLoads)
                : mcs.Aggregate(Vec3.Zero, (a, m) => a + m.Loads.Sum);
            var sumReactions = rs.Count > 0 ? rs.Aggregate(Vec3.Zero, (a, r) => a + r.SumReactions) : Vec3.Zero;
            var toGround = mcs.Aggregate(Vec3.Zero, (a, m) => a + m.ToGround);
            cases.Add((JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["code"] = c.Code,
                ["sumLoads"] = V3(sumLoads),
                ["sumReactions"] = rs.Count > 0 ? V3(sumReactions) : null,
                ["balance"] = rs.Count > 0 ? rs.Max(r => r.Balance) : null,
                ["balanced"] = rs.Count > 0 ? rs.All(r => r.Balance <= Balanced) : null,
                ["unmapped"] = R(unmapped),
                ["toGround"] = toGround.Length > 1e-9 ? V3(toGround) : null,
            });
        }
        o["cases"] = cases;
        var perGroup = p.Shells.GroupBy(s => s.Group ?? "").ToDictionary(g => g.Key, g => g.Count());
        if (Problem.ShellInfo is { } si)
            o["shells"] = new JsonObject
            {
                ["surfaces"] = si.Surfaces, ["elements"] = si.Elements, ["quads"] = si.Quads, ["triangles"] = si.Triangles, ["nodes"] = si.Nodes, ["meshSize"] = si.MeshSize,
                ["list"] = new JsonArray(Problem.Surfaces.OrderBy(x => x.Value.Name, StringComparer.Ordinal).Select(x => (JsonNode)new JsonObject
                {
                    ["id"] = x.Key, ["sourceId"] = x.Value.SourceId, ["name"] = x.Value.Name, ["kind"] = x.Value.Kind,
                    ["elements"] = perGroup.GetValueOrDefault(x.Key),
                }).ToArray()),
            };
        o["combinations"] = new JsonArray(Combinations.Select(c => (JsonNode)new JsonObject { ["key"] = c.Key, ["kind"] = c.Kind, ["name"] = c.Name }).ToArray());
        if (NonlinearJson() is { } nl) o["nonlinear"] = nl;
        if (SupportsJson() is { } su) o["supports"] = su;
        if (SheetingJson() is { } sh) o["sheeting"] = sh;
        if (Solution?.Mechanism is { } mech)
        {
            var node = p.Nodes[mech.Node];
            o["mechanism"] = new JsonObject
            {
                ["node"] = p.NodeIds[mech.Node], ["at"] = V3(node), ["dof"] = FrameSolver.DofName(mech.Dof),
                ["elements"] = new JsonArray(mech.Elements.Select(k => (JsonNode)p.Elements[k].Id).ToArray()),
                ["sources"] = new JsonArray(mech.Elements.Select(k => p.Elements[k].SourceId).Distinct().Select(x => (JsonNode)x!).ToArray()),
                ["names"] = new JsonArray(mech.Elements.Select(k => p.Elements[k].Name).Distinct().Select(x => (JsonNode)x!).ToArray()),
                ["moving"] = new JsonArray(mech.Moving.Select(n => (JsonNode)new JsonObject { ["node"] = p.NodeIds[n], ["at"] = V3(p.Nodes[n]) }).ToArray()),
                ["movingElements"] = new JsonArray(mech.MovingElements.Select(k => (JsonNode)p.Elements[k].Id).ToArray()),
                ["movingNames"] = new JsonArray(mech.MovingElements.Select(k => p.Elements[k].Name).Distinct().Select(x => (JsonNode)x!).ToArray()),
                ["message"] = $"A mechanism at node {p.NodeIds[mech.Node]} ({R(node.X, 3)}, {R(node.Y, 3)}, {R(node.Z, 3)}), {FrameSolver.DofName(mech.Dof)}: nothing holds it" +
                    (mech.Elements.Count > 0 ? $" ({string.Join(", ", mech.Elements.Select(k => p.Elements[k].Name).Distinct().Take(6))})." : " (no bar reaches it)."),
            };
        }
        if (Problem.Refused.Count > 0)
            o["refused"] = new JsonArray(Problem.Refused.Select(r => (JsonNode)new JsonObject { ["id"] = r.Frame.Id, ["sourceId"] = r.Frame.Source.SourceId, ["name"] = r.Frame.Source.Name, ["reason"] = r.Reason }).ToArray());
        if (Problem.Model.PlacedSupports.Any(p => p.Detached))
            o["detachedSupports"] = new JsonArray(Problem.Model.PlacedSupports.Where(p => p.Detached).Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.Name, ["at"] = V3(p.At), ["hostId"] = p.HostId,
            }).ToArray());
        if (Problem.Model.PlacedSupports.Any(p => p.Conflict))
            o["conflictingSupports"] = new JsonArray(Problem.Model.PlacedSupports.Where(p => p.Conflict).Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.Name, ["at"] = V3(p.At), ["node"] = p.Node?.Id,
            }).ToArray());
        o["notes"] = new JsonArray(Notes.Select(n => (JsonNode)n).ToArray());
        return o;
    }

    // ------------------------------------------------------------ what a result is of

    /// <summary>A case, a combination or an envelope's combinations, each as factors on the cases.</summary>
    sealed record Selection(string Kind, string Key, string Name, List<(string Key, string Name, List<(int Case, double Factor)> Terms)> Sets)
    {
        /// <summary>The seismic combination's two bounds (§11.3), the last two sets: G + ψ2 Q + AEd and G + ψ2 Q − AEd, AEd from this run.</summary>
        public SeismicRun? Seismic { get; init; }
    }

    /// <summary>Where the seismic analysis comes from when a result asks for it (set by the queries; the model's revision is the run's).</summary>
    Func<SeismicRun>? _seismicOf;

    public static AnalysisRun For(IQueryContext q)
    {
        var run = Of(q);
        run._seismicOf = () => SeismicRun.Of(q);
        return run;
    }

    /// <summary>The sign of AEd in a set of the seismic combinations (seismic/+, seismic/&lt;id&gt;/−…); 0 for any other.</summary>
    internal static double SeismicSign(string key) => !key.StartsWith("seismic/") ? 0 : key.EndsWith("/+") ? 1 : key.EndsWith("/-") ? -1 : 0;

    /// <summary>The seismic combination's sets (+ and −), and those of the user's seismic combinations, when its parameters are given and the modal analysis ran.</summary>
    (SeismicRun Run, List<(string, string, List<(int, double)>)> Sets)? SeismicSets(bool required)
    {
        if (_seismicOf == null) { if (required) throw new CommandException("The seismic results are asked through the analysis queries."); return null; }
        var sr = _seismicOf();
        if (!sr.Ok)
        {
            if (required) throw new CommandException(sr.Settings.Given ? "The seismic analysis did not run: analysis.modal says why." : "Give the seismic parameters first (analysis.setSeismic).");
            return null;
        }
        List<(string, string, List<(int, double)>)> sets = [("seismic/+", $"{sr.GravityName} + AEd", sr.Gravity.ToList()), ("seismic/-", $"{sr.GravityName} − AEd", sr.Gravity.ToList())];
        foreach (var c in SeismicCombinations)
        {
            var terms = Terms(c);
            sets.Add(($"seismic/{c.Id}/+", $"{c.Name}: {c.Formula} + AEd", terms));
            sets.Add(($"seismic/{c.Id}/-", $"{c.Name}: {c.Formula} − AEd", terms));
        }
        return (sr, sets);
    }

    /// <summary>What a result is asked of: a case (its id or code), a combination (its key) or an envelope (uls, sls, equ); one bar's element or piece, or all.</summary>
    public sealed record Ask(string? Case, string? Combination, string? Envelope, string? ElementId = null, string? ShellId = null);

    /// <summary>A combination's factors on the solution's cases (by their index); its nonlinear result's when it has one (not its imperfection variants': <see cref="SetsOf"/>).</summary>
    List<(int, double)> Terms(Combination c) =>
        NonlinearSets.Count > 0 && NonlinearIndex().TryGetValue(c.Key, out var nl) ? [(nl, 1.0)]
        : c.Factors.Select(f => (Solution!.Cases.FindIndex(x => x.Id == f.Case.Id), f.Value)).Where(x => x.Item1 >= 0).ToList();

    Selection Select(Ask ask)
    {
        var (caseArg, comboArg, envArg) = (ask.Case, ask.Combination, ask.Envelope);
        if (!Ok) throw new CommandException(Solution?.Mechanism != null ? "The analysis met a mechanism: analysis.run says where." : "The analysis did not run: analysis.run says why.");
        var cases = Solution!.Cases;
        int CaseIndex(string id) => cases.FindIndex(c => c.Id == id);
        if (caseArg is { } cid)
        {
            var c = Report.Cases.FirstOrDefault(x => x.Id == cid) ?? Report.Cases.FirstOrDefault(x => x.Code == cid) ?? throw new CommandException($"There is no load case „{cid}”.");
            // A zoned case is its sub-cases summed (its whole-case load and each zone's), else its one solve.
            var terms = new List<(int, double)>();
            for (var i = 0; i < cases.Count; i++)
                if (SubCases.Parent(cases[i].Id) == c.Id) terms.Add((i, 1.0));
            if (terms.Count == 0) terms.Add((CaseIndex(c.Id), 1.0));
            // A case with a moving load: its positions are alternatives (each the whole case, the load at one position), so the
            // case is the envelope of them, never their sum.
            if (terms.Any(t => SubCases.IsPosition(cases[t.Item1].Id)))
                return new Selection("envelope", c.Id, c.Code, terms.Select(t => (cases[t.Item1].Id, $"{c.Code} {SubCases.Part(cases[t.Item1].Id)}", new List<(int, double)> { t })).ToList());
            return new Selection("case", c.Id, c.Code, [(c.Id, c.Code, terms)]);
        }
        if (comboArg is { } key)
        {
            if (SeismicCombinations.FirstOrDefault(x => x.Key == key) is { } sc)
            {
                var (sr, sets) = SeismicSets(true)!.Value;
                // Its two bounds, ± AEd: an envelope of them.
                return new Selection("envelope", sc.Key, sc.Name, sets.Where(x => x.Item1.StartsWith($"seismic/{sc.Id}/")).ToList()) { Seismic = sr };
            }
            var c = Combinations.FirstOrDefault(x => x.Key == key) ?? throw new CommandException($"There is no combination „{key}”.");
            if (Failed(c.Key)) throw new CommandException($"„{c.Name}”: {NonlinearSets.First(x => x.Base == c.Key && !x.Ok).Result.Message}");
            // With the global imperfections (§14.14) an ultimate combination is its four variants: an envelope of them.
            var own = SetsOf(c);
            return new Selection(own.Count > 1 ? "envelope" : "combination", c.Key, c.Name, own);
        }
        if (envArg is { } env)
        {
            if (env == "seismic")
            {
                var (sr, sets) = SeismicSets(true)!.Value;
                return new Selection("envelope", env, "Seismic combination", sets) { Seismic = sr };
            }
            var list = env switch
            {
                "uls" => Combinations.Where(c => UserCombinations.Ultimate(c.Kind) && !Failed(c.Key)).ToList(),
                "sls" => Combinations.Where(c => c.Kind.StartsWith("sls") && !Failed(c.Key)).ToList(),
                "equ" => Combinations.Where(c => c.Kind == UserCombinations.Equilibrium && !Failed(c.Key)).ToList(),
                _ => throw new CommandException("An envelope is „uls”, „sls”, „equ” or „seismic”."),
            };
            if (list.Count == 0) throw new CommandException($"There are no {env.ToUpperInvariant()} combinations.");
            var all = list.SelectMany(SetsOf).ToList();
            // The seismic design situation is an ultimate one: its combination joins the ULS envelope when it is given (§11.3).
            if (env == "uls" && SeismicSets(false) is var (srun, ssets))
            {
                all.AddRange(ssets);
                return new Selection("envelope", env, "ULS envelope", all) { Seismic = srun };
            }
            return new Selection("envelope", env, env == "uls" ? "ULS envelope" : env == "equ" ? "EQU envelope" : "SLS envelope", all);
        }
        throw new CommandException("Say a case, a combination or an envelope (uls, sls, equ).");
    }

    sealed class State
    {
        public required double[] U;
        public required Dictionary<int, double[]> Reactions;
        public required ElementResult[] Elements;
        /// <summary>The nodes whose support this state's solve lifted (compression-only supports the load pulled off): free in it, whatever the problem holds there. Null where none.</summary>
        public IReadOnlySet<int>? Lifted;
        /// <summary>A bound of the seismic combination: these values ± AEd (<see cref="Sign"/>), AEd kept in <see cref="Spectral"/> for both bounds.</summary>
        public Spectral? Seismic;
        public double Sign;
    }

    /// <summary>AEd of a seismic run, worked out once for each node, section or deflection a result asks.</summary>
    sealed class Spectral(SeismicRun run)
    {
        public SeismicRun Run { get; } = run;
        readonly Dictionary<int, double[]> _nodes = [], _reactions = [];
        readonly Dictionary<(int, double), double[]> _sections = [], _deflections = [];
        public double[] Node(int n) => _nodes.TryGetValue(n, out var v) ? v : _nodes[n] = Run.NodeAt(n);
        public double[] Reaction(int n) => _reactions.TryGetValue(n, out var v) ? v : _reactions[n] = Run.ReactionAt(n);
        public double[] Section(int m, double x) => _sections.TryGetValue((m, x), out var v) ? v : _sections[(m, x)] = Run.SectionAt(m, x);
        public double[] Deflection(int m, double x) => _deflections.TryGetValue((m, x), out var v) ? v : _deflections[(m, x)] = Run.DeflectionAt(m, x);
    }

    /// <summary>A selection's states: each set's combination; the seismic bounds with AEd attached.</summary>
    List<State> States(Selection sel)
    {
        var states = sel.Sets.Select(x => Combine(x.Terms)).ToList();
        if (sel.Seismic is { } sr)
        {
            var spectral = new Spectral(sr);
            for (var i = 0; i < states.Count; i++)
            {
                var key = sel.Sets[i].Key;
                if (SeismicSign(key) is var sign and not 0) { states[i].Seismic = spectral; states[i].Sign = sign; }
            }
        }
        return states;
    }

    double NodeU(State s, int n, int d) => s.U[n * 6 + d] + (s.Seismic is { } sp ? s.Sign * sp.Node(n)[d] : 0);

    /// <summary>A node's reaction in a state without its seismic action (the gravity and other static cases').</summary>
    double[] StaticReactionOf(State s, int n) => s.Reactions.TryGetValue(n, out var x) ? (double[])x.Clone() : new double[6];

    double[] ReactionOf(State s, int n)
    {
        var r = StaticReactionOf(s, n);
        if (s.Seismic is { } sp && Problem.Problem.Held[n] != null) { var e = sp.Reaction(n); for (var d = 0; d < 6; d++) r[d] += s.Sign * e[d]; }
        return r;
    }

    Section MemberAt(int member, State s, double x)
    {
        var b = MemberAt(member, s.Elements, x);
        if (s.Seismic is not { } sp) return b;
        var e = sp.Section(member, x);
        return new Section(b.X, b.N + s.Sign * e[0], b.Vy + s.Sign * e[1], b.Vz + s.Sign * e[2], b.T + s.Sign * e[3], b.My + s.Sign * e[4], b.Mz + s.Sign * e[5]);
    }

    List<Section> MemberAlong(int member, State s)
    {
        if (s.Seismic == null) return MemberAlong(member, s.Elements);
        var l = Problem.Members[member].L;
        return Enumerable.Range(0, Stations.Count).Select(i => MemberAt(member, s, l * i / (Stations.Count - 1))).ToList();
    }

    Extreme[] MemberExtremes(int member, State s)
    {
        if (s.Seismic == null) return MemberExtremes(member, s.Elements);
        // The bounds of the seismic combination: sampled at 21 points and where the gravity loads' own extremes and breaks are.
        var l = Problem.Members[member].L;
        var xs = Enumerable.Range(0, 21).Select(i => l * i / 20).Concat(MemberExtremes(member, s.Elements).SelectMany(x => new[] { x.XMax, x.XMin })).Distinct().ToList();
        var secs = xs.Select(x => MemberAt(member, s, x)).ToList();
        return Enumerable.Range(0, 6).Select(q =>
        {
            var hi = secs.MaxBy(x => x[q]);
            var lo = secs.MinBy(x => x[q]);
            return new Extreme(hi.X, hi[q], lo.X, lo[q]);
        }).ToArray();
    }

    /// <summary>A piece's extremes over the states, each quantity's: the state whose maximum is the largest, and the one whose minimum is the smallest.</summary>
    (Extreme Hi, Extreme Lo)[] EnvelopeExtremes(int k, List<State> states)
    {
        var extremes = states.Select(s => MemberExtremes(k, s)).ToList();
        return Enumerable.Range(0, 6).Select(q => (extremes.MaxBy(x => x[q].Max)![q], extremes.MinBy(x => x[q].Min)![q])).ToArray();
    }

    static JsonObject ExtremesJson((Extreme Hi, Extreme Lo)[] envelope)
    {
        var ext = new JsonObject();
        for (var q = 0; q < 6; q++)
        {
            var (hi, lo) = envelope[q];
            ext[Section.Names[q]] = new JsonObject { ["max"] = R(hi.Max), ["xMax"] = R(hi.XMax), ["min"] = R(lo.Min), ["xMin"] = R(lo.XMin) };
        }
        return ext;
    }

    (double U, double V, double W) MemberDeflection(int member, State s, double x)
    {
        var b = MemberDeflection(member, s.Elements, x);
        if (s.Seismic is not { } sp) return b;
        var e = sp.Deflection(member, x);
        return (b.U + s.Sign * e[0], b.V + s.Sign * e[1], b.W + s.Sign * e[2]);
    }

    State Combine(List<(int Case, double Factor)> terms)
    {
        var p = Problem.Problem;
        var u = new double[p.Nodes.Count * 6];
        var reactions = new Dictionary<int, double[]>();
        foreach (var (ci, k) in terms)
        {
            var c = CaseAt(ci);
            for (var i = 0; i < u.Length; i++) u[i] += c.U[i] * k;
            foreach (var (n, r) in c.Reactions)
            {
                var acc = reactions.TryGetValue(n, out var had) ? had : reactions[n] = new double[6];
                for (var d = 0; d < 6; d++) acc[d] += r[d] * k;
            }
        }
        var els = new ElementResult[p.Elements.Count];
        for (var e = 0; e < els.Length; e++) els[e] = ElementResult.Combine(terms.Select(t => (CaseAt(t.Case).Elements[e], t.Factor)));
        var lifted = terms.SelectMany(t => LiftedAt(t.Case)).ToHashSet();
        return new State { U = u, Reactions = reactions, Elements = els, Lifted = lifted.Count > 0 ? lifted : null };
    }

    /// <summary>The members (the analytical model's bars) asked for: one bar's (its element's GlobalId or its piece's id), or all.</summary>
    List<int> ElementsFor(string? id)
    {
        var ms = Problem.Members;
        if (id == null) return Enumerable.Range(0, ms.Count).ToList();
        var list = Enumerable.Range(0, ms.Count).Where(k => ms[k].Id == id || ms[k].SourceId == id).ToList();
        return list.Count > 0 ? list : throw new CommandException("That element is not a bar of the analysis.");
    }

    // ------------------------------------------------------------ a member through its pieces

    /// <summary>The piece of a member at x (from its i end; at a node between two pieces, the one before it).</summary>
    (FrameElement E, int K, double X0) PieceAt(int member, double x)
    {
        var ps = Problem.PieceMap[member];
        var pc = ps.Count == 1 ? ps[0] : ps.FirstOrDefault(q => x <= q.X1 + 1e-12) ?? ps[^1];
        return (Problem.Problem.Elements[pc.Element], pc.Element, pc.X0);
    }

    Section MemberAt(int member, ElementResult[] els, double x)
    {
        var (e, k, x0) = PieceAt(member, x);
        return Stations.At(e, els[k], x - x0) with { X = x };
    }

    List<Section> MemberAlong(int member, ElementResult[] els)
    {
        var l = Problem.Members[member].L;
        return Enumerable.Range(0, Stations.Count).Select(i => MemberAt(member, els, l * i / (Stations.Count - 1))).ToList();
    }

    Extreme[] MemberExtremes(int member, ElementResult[] els)
    {
        Extreme[]? best = null;
        foreach (var pc in Problem.PieceMap[member])
        {
            var ex = Stations.Extremes(Problem.Problem.Elements[pc.Element], els[pc.Element]);
            if (best == null) { best = ex.Select(x => x with { XMax = x.XMax + pc.X0, XMin = x.XMin + pc.X0 }).ToArray(); continue; }
            for (var q = 0; q < 6; q++)
            {
                if (ex[q].Max > best[q].Max) best[q] = best[q] with { Max = ex[q].Max, XMax = ex[q].XMax + pc.X0 };
                if (ex[q].Min < best[q].Min) best[q] = best[q] with { Min = ex[q].Min, XMin = ex[q].XMin + pc.X0 };
            }
        }
        return best!;
    }

    List<double> MemberBreaks(int member, ElementResult[] els) =>
        Problem.PieceMap[member].SelectMany(pc => Stations.Breaks(Problem.Problem.Elements[pc.Element], els[pc.Element]).Select(b => b + pc.X0)).Distinct().Order().ToList();

    /// <summary>A member's displacement at x in its local axes (metres) in one of the solution's cases.</summary>
    public (double U, double V, double W) MemberDeflection(int member, int caseIndex, double x) => MemberDeflection(member, Solution!.Cases[caseIndex].Elements, x);

    (double U, double V, double W) MemberDeflection(int member, ElementResult[] els, double x)
    {
        var (e, k, x0) = PieceAt(member, x);
        return Stations.Deflection(e, els[k], x - x0);
    }

    /// <summary>A member's own ends' local displacements: its first piece's i end, its last piece's j end.</summary>
    double[] MemberEnds(int member, ElementResult[] els)
    {
        var ps = Problem.PieceMap[member];
        var (a, b) = (els[ps[0].Element].ULocal, els[ps[^1].Element].ULocal);
        return [.. a.Take(6), .. b.Skip(6).Take(6)];
    }

    // ------------------------------------------------------------ analysis.results

    /// <summary>{case | combination | envelope, elementId?}: the analysis at the model's revision, its results.</summary>
    public static JsonObject Results(IQueryContext q, JsonObject a) =>
        For(q).Results(new Ask((string?)a["case"], (string?)a["combination"], (string?)a["envelope"], (string?)a["elementId"], (string?)a["shellId"]));

    public JsonObject Results(Ask ask)
    {
        var sel = Select(ask);
        var p = Problem.Problem;
        var ms = Problem.Members;
        var onlyShell = ask.ShellId != null && ask.ElementId == null;
        var els = onlyShell ? [] : ElementsFor(ask.ElementId);
        var nodes = (onlyShell ? [] : ask.ElementId != null ? els.SelectMany(k => new[] { ms[k].I, ms[k].J }) : ms.SelectMany(e => new[] { e.I, e.J })).Distinct().OrderBy(n => n).ToList();
        var states = States(sel);
        var envelope = sel.Kind == "envelope";
        var o = new JsonObject
        {
            ["kind"] = sel.Kind, ["key"] = sel.Key, ["name"] = sel.Name,
            ["units"] = new JsonObject { ["length"] = "m", ["rotation"] = "rad", ["force"] = "kN", ["moment"] = "kN·m" },
        };
        if (envelope) o["combinations"] = new JsonArray(sel.Sets.Select(s => (JsonNode)s.Key).ToArray());

        // The nodes' displacements.
        var nodeArr = new JsonArray();
        (string Node, double Value)? maxDisp = null;
        foreach (var n in nodes)
        {
            var ds = states.Select(s => Enumerable.Range(0, 6).Select(d => NodeU(s, n, d)).ToArray()).ToList();
            foreach (var d in ds)
            {
                var v = Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
                if (maxDisp == null || v > maxDisp.Value.Value) maxDisp = (p.NodeIds[n], v);
            }
            var no = new JsonObject { ["id"] = p.NodeIds[n], ["at"] = V3(p.Nodes[n]) };
            if (envelope) { no["min"] = Arr(Enumerable.Range(0, 6).Select(d => ds.Min(x => x[d])), 9); no["max"] = Arr(Enumerable.Range(0, 6).Select(d => ds.Max(x => x[d])), 9); }
            else no["d"] = Arr(ds[0], 9);
            nodeArr.Add((JsonNode)no);
        }
        o["nodes"] = nodeArr;

        // The reactions.
        var nodeSet = nodes.ToHashSet();
        var reactArr = new JsonArray();
        foreach (var n in states.SelectMany(s => s.Reactions.Keys).Distinct().OrderBy(n => n))
        {
            if ((ask.ElementId != null || onlyShell) && !nodeSet.Contains(n)) continue;
            var rs = states.Select(s => ReactionOf(s, n)).ToList();
            var ro = new JsonObject { ["node"] = p.NodeIds[n], ["at"] = V3(p.Nodes[n]) };
            if (envelope) { ro["min"] = Arr(Enumerable.Range(0, 6).Select(d => rs.Min(x => x[d]))); ro["max"] = Arr(Enumerable.Range(0, 6).Select(d => rs.Max(x => x[d]))); }
            else ro["f"] = Arr(rs[0]);
            reactArr.Add((JsonNode)ro);
        }
        o["reactions"] = reactArr;

        // The bars.
        var frames = new JsonArray();
        var maxima = new (string Frame, double X, double Value)?[6];
        var minima = new (string Frame, double X, double Value)?[6];
        (string Frame, double X, double Value, double? Span)? maxDefl = null;
        foreach (var k in els)
        {
            var e = ms[k];
            var fo = new JsonObject
            {
                ["id"] = e.Id, ["sourceId"] = e.SourceId, ["name"] = e.Name, ["length"] = R(e.L),
                ["piece"] = Problem.Frames[k].Piece, ["pieces"] = Problem.Frames[k].Pieces, ["member"] = Problem.Frames[k].Member, ["offset"] = R(PieceOffsets()[k]),
            };
            var stations = states.Select(s => MemberAlong(k, s)).ToList();
            var arr = new JsonArray();
            for (var i = 0; i < Stations.Count; i++)
            {
                var so = new JsonObject { ["x"] = R(stations[0][i].X) };
                for (var q = 0; q < 6; q++)
                    so[Section.Names[q]] = envelope ? new JsonArray(R(stations.Min(st => st[i][q])), R(stations.Max(st => st[i][q]))) : R(stations[0][i][q]);
                arr.Add((JsonNode)so);
            }
            fo["stations"] = arr;
            var envelopeOf = EnvelopeExtremes(k, states);
            for (var q = 0; q < 6; q++)
            {
                var (hi, lo) = envelopeOf[q];
                if (maxima[q] == null || hi.Max > maxima[q]!.Value.Value) maxima[q] = (e.Id, hi.XMax, hi.Max);
                if (minima[q] == null || lo.Min < minima[q]!.Value.Value) minima[q] = (e.Id, lo.XMin, lo.Min);
            }
            fo["extremes"] = ExtremesJson(envelopeOf);
            // The largest deflection (of 21 points along it): the axis' displacement square to it, from the chord between the displaced ends of
            // its span. A span is the piece, or more pieces where a support placed to cut the bar holds nothing along that direction. The
            // largest is the one whose ratio to its span is the greatest, which is the greatest deflection where one span serves every state and
            // both directions. Where the two directions have spans of their own, each component is over its own, the span told the one at which
            // the deflection meets the ratio of the two together, √((v/Lv)² + (w/Lw)²).
            var (dx, dv, dSpan) = (0.0, 0.0, e.L);
            var dKey = 0.0;
            foreach (var s in states)
            {
                // A support that works in compression only and that this state's load pulled off holds nothing in it: the span runs through it.
                var (spanV, spanW) = (SpanAround(k, e.Ey, s.Lifted), SpanAround(k, e.Ez, s.Lifted));
                var sameSpan = Math.Abs(spanV.Length - spanW.Length) < 1e-9;
                double v0, w0, v1, w1;
                if (s.Seismic == null)
                {
                    (v0, v1) = (MemberEnds(spanV.First, s.Elements)[1], MemberEnds(spanV.Last, s.Elements)[7]);
                    (w0, w1) = (MemberEnds(spanW.First, s.Elements)[2], MemberEnds(spanW.Last, s.Elements)[8]);
                }
                else
                {
                    v0 = MemberDeflection(spanV.First, s, 0).V; v1 = MemberDeflection(spanV.Last, s, ms[spanV.Last].L).V;
                    w0 = MemberDeflection(spanW.First, s, 0).W; w1 = MemberDeflection(spanW.Last, s, ms[spanW.Last].L).W;
                }
                for (var i = 0; i <= 20; i++)
                {
                    var x = e.L * i / 20;
                    var (_, v, w) = MemberDeflection(k, s, x);
                    var (tv, tw) = ((spanV.Offset + x) / spanV.Length, (spanW.Offset + x) / spanW.Length);
                    var (rv, rw) = (v - (v0 + (v1 - v0) * tv), w - (w0 + (w1 - w0) * tw));
                    var d = Math.Sqrt(rv * rv + rw * rw);
                    var span = sameSpan ? spanV.Length : d < 1e-15 ? Math.Max(spanV.Length, spanW.Length) : d / Math.Sqrt(Math.Pow(rv / spanV.Length, 2) + Math.Pow(rw / spanW.Length, 2));
                    var key = d / span;
                    if (key > dKey) (dx, dv, dSpan, dKey) = (x, d, span, key);
                }
            }
            // The span is told only where it is longer than the piece (a support that holds nothing across the beam); otherwise the piece is it.
            fo["deflection"] = new JsonObject { ["max"] = R(dv, 9), ["x"] = R(dx) };
            if (dSpan > e.L + 1e-9) fo["deflection"]!["span"] = R(dSpan);
            // The model's largest deflection is the largest value, as its name says; the ratio to a span only chooses which point of a bar is its own.
            if (maxDefl == null || dv > maxDefl.Value.Value) maxDefl = (e.Id, dx, dv, dSpan > e.L + 1e-9 ? dSpan : null);
            frames.Add((JsonNode)fo);
        }
        o["frames"] = frames;
        // A member is its whole bar however the ask was made: a piece asked for by its id keeps its sibling pieces' extremes in the member.
        var wholeBars = frames.Select(f => f!.AsObject()).ToList();
        var asked = els.ToHashSet();
        foreach (var j in els.SelectMany(j => BarPieces()[Problem.Frames[j].Member]).Distinct().Where(j => !asked.Contains(j)))
            wholeBars.Add(new JsonObject
            {
                ["id"] = ms[j].Id, ["sourceId"] = ms[j].SourceId, ["name"] = ms[j].Name, ["length"] = R(ms[j].L), ["piece"] = Problem.Frames[j].Piece,
                ["member"] = Problem.Frames[j].Member, ["offset"] = R(PieceOffsets()[j]), ["extremes"] = ExtremesJson(EnvelopeExtremes(j, states)),
            });
        o["members"] = MembersOf(wholeBars);
        var mx = new JsonObject();
        if (maxDisp is { } md) mx["displacement"] = new JsonObject { ["node"] = md.Node, ["value"] = R(md.Value, 9) };
        if (maxDefl is { } mdf)
        {
            mx["deflection"] = new JsonObject { ["frame"] = mdf.Frame, ["x"] = R(mdf.X), ["value"] = R(mdf.Value, 9) };
            if (mdf.Span is { } mspan) mx["deflection"]!["span"] = R(mspan);
        }
        for (var q = 0; q < 6; q++)
            if (maxima[q] is { } h && minima[q] is { } l)
                mx[Section.Names[q]] = new JsonObject
                {
                    ["max"] = new JsonObject { ["frame"] = h.Frame, ["x"] = R(h.X), ["value"] = R(h.Value) },
                    ["min"] = new JsonObject { ["frame"] = l.Frame, ["x"] = R(l.X), ["value"] = R(l.Value) },
                };
        if (p.Shells.Count > 0 && (ask.ElementId == null || ask.ShellId != null))
        {
            var (shells, shellMax) = ShellResults(sel, ask.ShellId);
            o["shells"] = shells;
            foreach (var (key, value) in shellMax) mx[key] = value;
        }
        o["maxima"] = mx;
        return o;
    }

    double[]? _pieceOffsets;

    /// <summary>
    /// The pieces around piece k that a measure along <paramref name="dir"/> (a unit vector) takes as one span, with the span's length
    /// and how far along it the piece starts. A bar cut by a support placed on it has its pieces in line, and such a support holds
    /// nothing along a direction it leaves free: a deflection or a buckling length there does not end at it. Any other node ends the span
    /// (one no placed support stands on, a column, a wall or another bar reaching it, a shell, a translation along the direction held
    /// or on a spring), so a bar's own pieces are the span as before. In a state that lifted a compression-only support (<paramref name="lifted"/>
    /// holds its nodes) that node is free in it and the span runs through it.
    /// </summary>
    public (int First, int Last, double Length, double Offset) SpanAround(int k, Vec3 dir, IReadOnlySet<int>? lifted = null)
    {
        var ms = Problem.Members;
        var pieces = BarPieces()[Problem.Frames[k].Member];
        if (pieces.Count == 1) return (k, k, ms[k].L, 0);
        if (_nodeDegree == null)
        {
            _nodeDegree = [];
            foreach (var m in ms) foreach (var n in new[] { m.I, m.J }) _nodeDegree[n] = _nodeDegree.GetValueOrDefault(n) + 1;
            foreach (var n in Problem.Problem.Shells.SelectMany(sh => sh.Nodes)) _nodeDegree[n] = _nodeDegree.GetValueOrDefault(n) + 2;
        }
        _placedNodes ??= Problem.Model.PlacedSupports.Where(ps => ps.Node != null).Select(ps => ps.Node!.Id).ToHashSet();
        _springs ??= Problem.Problem.Links.Where(l => l.Ground).GroupBy(l => l.Nodes[0]).ToDictionary(g => g.Key, g => Enumerable.Range(0, 3).Select(d => g.Any(l => Enumerable.Range(0, 6).Any(c => l.K[d * 6 + c] != 0))).ToArray());
        bool Holds(int node) =>
            (Problem.Problem.Held[node] is { } h && (Math.Abs(dir.X) > 1e-3 && h[0] || Math.Abs(dir.Y) > 1e-3 && h[1] || Math.Abs(dir.Z) > 1e-3 && h[2]))
            || (_springs.TryGetValue(node, out var k3) && (Math.Abs(dir.X) > 1e-3 && k3[0] || Math.Abs(dir.Y) > 1e-3 && k3[1] || Math.Abs(dir.Z) > 1e-3 && k3[2]));
        bool Passes(int node) =>
            _placedNodes.Contains(Problem.Problem.NodeIds[node]) && _nodeDegree[node] == 2 && (lifted?.Contains(node) == true || !Holds(node));
        // Two pieces are one span only where they continue in line: a curved bar's chords meet at an angle, so only the pieces a support cut
        // into one chord make that chord again.
        bool InLine(int a, int b) => ms[a].J == ms[b].I && Vec3.Dot(ms[a].Ex, ms[b].Ex) >= 1 - 1e-9;
        var at = pieces.IndexOf(k);
        var (lo, hi) = (at, at);
        while (lo > 0 && InLine(pieces[lo - 1], pieces[lo]) && Passes(ms[pieces[lo]].I)) lo--;
        while (hi + 1 < pieces.Count && InLine(pieces[hi], pieces[hi + 1]) && Passes(ms[pieces[hi]].J)) hi++;
        return (pieces[lo], pieces[hi], pieces.Skip(lo).Take(hi - lo + 1).Sum(j => ms[j].L), pieces.Skip(lo).Take(at - lo).Sum(j => ms[j].L));
    }
    Dictionary<int, List<int>>? _barPieces;
    Dictionary<int, int>? _nodeDegree;
    HashSet<string>? _placedNodes;
    /// <summary>Each node's translations a spring to the ground acts on (x, y, z): such a support holds the direction as a held one does, by its stiffness.</summary>
    Dictionary<int, bool[]>? _springs;

    /// <summary>The pieces of each bar (its member's number) in the order of their numbers.</summary>
    Dictionary<int, List<int>> BarPieces() => _barPieces ??= Enumerable.Range(0, Problem.Members.Count).GroupBy(j => Problem.Frames[j].Member).ToDictionary(g => g.Key, g => g.OrderBy(j => Problem.Frames[j].Piece).ToList());

    /// <summary>
    /// How far along its member each piece's i end is: a bar cut into pieces (by a column or a support on its span, a crossing) has
    /// them end to end in the order of their numbers, so a place on one is a place on the bar. An element with several bars (a framed
    /// roof's rafters and plates share the roof's id) is not one bar: each starts at 0.
    /// </summary>
    double[] PieceOffsets()
    {
        if (_pieceOffsets != null) return _pieceOffsets;
        var offsets = new double[Problem.Members.Count];
        foreach (var g in Enumerable.Range(0, offsets.Length).GroupBy(k => Problem.Frames[k].Member))
        {
            var run = 0.0;
            foreach (var k in g.OrderBy(k => Problem.Frames[k].Piece)) { offsets[k] = run; run += Problem.Members[k].L; }
        }
        return _pieceOffsets = offsets;
    }

    /// <summary>
    /// The members of the bars in <paramref name="frames"/> (this result's, with the pieces of those bars it was not asked for), each whole whatever its pieces: its length, the number
    /// of pieces, and the extremes of every quantity with their places measured along it from its first end. A member is one bar:
    /// most elements have one, a framed roof one for each of its rafters, plates and purlins.
    /// </summary>
    JsonArray MembersOf(IEnumerable<JsonObject> frames)
    {
        var members = new JsonArray();
        foreach (var g in frames.GroupBy(f => (int)f["member"]!))
        {
            var pieces = g.OrderBy(f => (int)f["piece"]!).ToList();
            var mo = new JsonObject
            {
                ["sourceId"] = (string?)pieces[0]["sourceId"], ["member"] = g.Key, ["name"] = (string?)pieces[0]["name"], ["length"] = R(pieces.Sum(f => (double)f["length"]!)), ["pieces"] = pieces.Count,
                ["frames"] = new JsonArray(pieces.Select(f => (JsonNode)(string)f["id"]!).ToArray()),
            };
            var ext = new JsonObject();
            foreach (var q in Section.Names)
            {
                var (hi, lo) = (pieces.MaxBy(f => (double)f["extremes"]![q]!["max"]!)!, pieces.MinBy(f => (double)f["extremes"]![q]!["min"]!)!);
                ext[q] = new JsonObject
                {
                    ["max"] = hi["extremes"]![q]!["max"]!.DeepClone(), ["xMax"] = R((double)hi["offset"]! + (double)hi["extremes"]![q]!["xMax"]!),
                    ["min"] = lo["extremes"]![q]!["min"]!.DeepClone(), ["xMin"] = R((double)lo["offset"]! + (double)lo["extremes"]![q]!["xMin"]!),
                };
            }
            mo["extremes"] = ext;
            members.Add((JsonNode)mo);
        }
        return members;
    }

    // ------------------------------------------------------------ analysis.diagram

    public static readonly string[] Quantities = [.. Section.Names, "deformed"];

    /// <summary>{case | combination | envelope, quantity, scale?, elementId?}: the analysis at the model's revision, a diagram of it.</summary>
    public static JsonObject Diagram(IQueryContext q, JsonObject a) =>
        For(q).Diagram(new Ask((string?)a["case"], (string?)a["combination"], (string?)a["envelope"], (string?)a["elementId"]), (string?)a["quantity"],
            a["scale"] is JsonNode sn && Json.Number(sn) is { } sv && double.IsFinite(sv) ? sv : null);

    public JsonObject Diagram(Ask ask, string? quantityArg, double? scaleArg)
    {
        var sel = Select(ask);
        var quantity = quantityArg ?? throw new CommandException($"Say the quantity: {string.Join(", ", Quantities)}.");
        if (!Quantities.Contains(quantity)) throw new CommandException($"„{quantity}” is not a quantity: one of {string.Join(", ", Quantities)}.");
        var p = Problem.Problem;
        var els = ElementsFor(ask.ElementId);
        var states = States(sel);
        var envelope = sel.Kind == "envelope";
        var pts = Problem.Members.SelectMany(e => new[] { e.Pi, e.Pj }).Concat(p.Shells.SelectMany(s => s.Nodes.Select(n => p.Nodes[n]))).ToList();
        var extent = pts.Count == 0 ? 1 : Math.Max((new Vec3(pts.Max(x => x.X), pts.Max(x => x.Y), pts.Max(x => x.Z)) - new Vec3(pts.Min(x => x.X), pts.Min(x => x.Y), pts.Min(x => x.Z))).Length, 1);
        var polylines = new JsonArray();
        var scale = scaleArg;
        string unit;
        if (quantity == "deformed")
        {
            unit = "m";
            var maxD = 0.0;
            var samples = new Dictionary<(int, int), List<(double X, double U, double V, double W)>>();
            for (var si = 0; si < states.Count; si++)
                foreach (var k in els)
                {
                    var e = Problem.Members[k];
                    var list = new List<(double, double, double, double)>();
                    for (var i = 0; i <= 20; i++)
                    {
                        var x = e.L * i / 20;
                        var (u, v, w) = MemberDeflection(k, states[si], x);
                        list.Add((x, u, v, w));
                        maxD = Math.Max(maxD, Math.Sqrt(u * u + v * v + w * w));
                    }
                    samples[(si, k)] = list;
                }
            var s = scale ?? (maxD > 1e-15 ? 0.05 * extent / maxD : 1);
            foreach (var ((si, k), list) in samples)
            {
                var e = Problem.Members[k];
                var line = new JsonObject
                {
                    ["frame"] = e.Id, ["sourceId"] = e.SourceId, ["base"] = new JsonArray(V3(e.Pi), V3(e.Pj)),
                    ["points"] = new JsonArray(list.Select(x => (JsonNode)V3(e.Pi + e.Ex * x.X + (e.Ex * x.U + e.Ey * x.V + e.Ez * x.W) * s)).ToArray()),
                    ["values"] = Arr(list.Select(x => Math.Sqrt(x.U * x.U + x.V * x.V + x.W * x.W)), 9),
                };
                if (envelope) line["combination"] = sel.Sets[si].Key;
                polylines.Add((JsonNode)line);
            }
            return new JsonObject { ["kind"] = sel.Kind, ["key"] = sel.Key, ["quantity"] = quantity, ["unit"] = unit, ["scale"] = s, ["max"] = R(maxD, 9), ["polylines"] = polylines };
        }

        var q = Section.IndexOf(quantity);
        unit = q is 0 or 1 or 2 ? "kN" : "kN·m";
        var values = new Dictionary<int, (List<double> X, List<double> Lo, List<double> Hi)>();
        var max = 0.0;
        foreach (var k in els)
        {
            var e = Problem.Members[k];
            var xs = new List<double>();
            for (var i = 0; i <= 20; i++) xs.Add(e.L * i / 20);
            foreach (var s in states)
            {
                foreach (var b in MemberBreaks(k, s.Elements)) { xs.Add(Math.Max(0, b - 1e-6)); xs.Add(Math.Min(e.L, b + 1e-6)); }
                foreach (var ex in MemberExtremes(k, s)) { xs.Add(ex.XMax); xs.Add(ex.XMin); }
            }
            xs = xs.Distinct().OrderBy(x => x).ToList();
            var (lo, hi) = (new List<double>(), new List<double>());
            foreach (var x in xs)
            {
                var vs = states.Select(s => MemberAt(k, s, x)[q]).ToList();
                lo.Add(vs.Min());
                hi.Add(vs.Max());
                max = Math.Max(max, Math.Max(Math.Abs(vs.Min()), Math.Abs(vs.Max())));
            }
            values[k] = (xs, lo, hi);
        }
        var sc = scale ?? (max > 1e-12 ? 0.1 * extent / max : 1);
        foreach (var k in els)
        {
            var e = Problem.Members[k];
            // Moments on the tension side: Mz (σ = −Mz·y/I33) along −local 2, My (σ = My·z/I22) along local 3; forces along local 2 (Vz along local 3).
            var dir = q switch { 5 => -e.Ey, 4 or 2 => e.Ez, _ => e.Ey };
            var (xs, lo, hi) = values[k];
            void Line(List<double> vs, string? bound)
            {
                var line = new JsonObject
                {
                    ["frame"] = e.Id, ["sourceId"] = e.SourceId, ["base"] = new JsonArray(V3(e.Pi), V3(e.Pj)),
                    ["points"] = new JsonArray(xs.Select((x, i) => (JsonNode)V3(e.Pi + e.Ex * x + dir * (vs[i] * sc))).ToArray()),
                    ["values"] = Arr(vs),
                };
                if (bound != null) line["bound"] = bound;
                polylines.Add((JsonNode)line);
            }
            if (envelope) { Line(hi, "max"); Line(lo, "min"); }
            else Line(hi, null);
        }
        return new JsonObject { ["kind"] = sel.Kind, ["key"] = sel.Key, ["quantity"] = quantity, ["unit"] = unit, ["scale"] = sc, ["max"] = R(max), ["polylines"] = polylines };
    }
}
