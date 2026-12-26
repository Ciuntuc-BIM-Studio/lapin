using Lapin.Geometry;
using Lapin.Platform.Analysis;
using Lapin.Analysis.Design;
using Lapin.Analysis.Seismic;

namespace Lapin.Analysis.Solver;

/// <summary>A node's reaction in a combination: where it is and its force and moment, [Fx, Fy, Fz, Mx, My, Mz].</summary>
public sealed record NodeReaction(Vec3 At, double[] R);

/// <summary>
/// A combination's reactions at the nodes a support holds. In a seismic bound <see cref="Nodes"/> are the static part's, and the
/// spectral part is each mode's signed reactions combined only after a footing has formed its resultant from them
/// (<see cref="Resultant"/>), as <see cref="AnalysisRun.JointActions"/> does for a joint: the combined reaction of a node is a
/// magnitude, and the resultant of magnitudes at two nodes is not the magnitude of their resultant.
/// </summary>
public sealed record SupportReaction(string Key, string Name, bool Seismic, IReadOnlyList<NodeReaction> Nodes)
{
    /// <summary>+1 or −1 in a seismic bound's upper or lower side, and the static part's alone otherwise.</summary>
    public double Sign { get; init; } = 1;

    /// <summary>
    /// The factor the combination puts on its permanent cases (1.35 γG,sup, ξ γG,sup in 6.10b, 1.0 γG,inf in the wind-uplift
    /// combination and in a seismic bound's G + ψ2 Q); null when it holds no permanent case. A footing's own weight is a permanent
    /// action and takes it.
    /// </summary>
    public double? PermanentFactor { get; init; }

    /// <summary>The seismic action's AEd of a quantity formed from the nodes' signed reactions, each mode's value combined as the run combines them; null in a static combination.</summary>
    public Func<Func<IReadOnlyList<NodeReaction>, double[]>, double[]>? Spectral { get; init; }

    /// <summary>A quantity formed from the nodes' reactions (a resultant force and moments): the static part's, and in a seismic bound ± the spectral part's AEd of the same quantity.</summary>
    public double[] Resultant(Func<IReadOnlyList<NodeReaction>, double[]> quantity)
    {
        var o = quantity(Nodes);
        if (Spectral == null) return o;
        var e = Spectral(quantity);
        for (var i = 0; i < o.Length; i++) o[i] += Sign * e[i];
        return o;
    }

    /// <summary>
    /// <see cref="Resultant"/> with the components <paramref name="onEitherSide"/> names (a footing's moments, of which it reads
    /// only the size) taking the spectral part on the side that adds to the static one, whichever the bound's sign. The combined
    /// spectral values are magnitudes: one mode can lower a force while it raises a moment, which no single sign for all the
    /// components gives, so a bound that lowers the axial force (and has the most eccentricity) would have taken the moment's
    /// least size.
    /// </summary>
    public double[] Resultant(Func<IReadOnlyList<NodeReaction>, double[]> quantity, Func<int, bool> onEitherSide)
    {
        var o = quantity(Nodes);
        if (Spectral == null) return o;
        var e = Spectral(quantity);
        for (var i = 0; i < o.Length; i++) o[i] += onEitherSide(i) ? (o[i] < 0 ? -e[i] : e[i]) : Sign * e[i];
        return o;
    }
}

/// <summary>
/// What the design checks (S4, docs/plan-fem.md §12) read of an analysis: a member's internal forces along it in every ultimate
/// combination (and the seismic combination's bounds, when given), each with the duration of its shortest action (timber's
/// kmod), and the members' deflections in each case (timber's wfin).
/// </summary>
public sealed partial class AnalysisRun
{
    sealed record DesignSets(List<(string Key, string Name, List<(int Case, double Factor)> Terms)> Sets, List<State> States, List<string> Durations, List<bool> Seismic);
    DesignSets? _uls;

    /// <summary>The duration class of a case's action (EN 1995-1-1 Table 2.2, §12.4): permanent, long, medium, short, instantaneous.</summary>
    public static string DurationOf(LoadCase c, string snow = "short") =>
        c.Permanent ? "permanent"
        : c.Wind ? "instantaneous"
        : c.ActionSource == "EARTHQUAKE_E" || !c.Variable ? "instantaneous"
        : c.Takes(LoadCases.Snow) || c.Category == Categories.Snow || c.ActionSource == "SNOW_S" ? snow
        : c.Category == "E1" ? "long"
        : "medium";

    /// <summary>The snow's duration class for timber's kmod (short by default; medium for a mountain site, the project's choice). Set before the forces are first asked.</summary>
    public string SnowDuration { get; set; } = "short";

    public static readonly string[] Durations = ["permanent", "long", "medium", "short", "instantaneous"];

    DesignSets Uls()
    {
        lock (_gate)
        {
            if (_uls != null) return _uls;
            var sel = Select(new Ask(null, null, "uls"));
            var states = States(sel);
            var durations = new List<string>();
            var seismic = new List<bool>();
            foreach (var (key, _, terms) in sel.Sets)
            {
                var isSeismic = key.StartsWith("seismic/");
                seismic.Add(isSeismic);
                if (isSeismic) { durations.Add("instantaneous"); continue; }
                var shortest = 0;
                foreach (var (ci, k) in Underlying(terms))
                {
                    if (Math.Abs(k) < 1e-12) continue;
                    var c = Report.Cases.First(x => x.Id == SubCases.Parent(Solution!.Cases[ci].Id));
                    shortest = Math.Max(shortest, Array.IndexOf(Durations, DurationOf(c, SnowDuration)));
                }
                durations.Add(Durations[shortest]);
            }
            return _uls = new DesignSets(sel.Sets, states, durations, seismic);
        }
    }

    /// <summary>
    /// A support's reactions in each ultimate combination (and seismic bound): at each node it holds, the force and moment the
    /// support gives the structure (kN, kN·m, global axes; a gravity load gives Fz > 0). The footing checks take the soil's pressure from them.
    /// A seismic bound's nodes carry its static part; its spectral part comes by <see cref="SupportReaction.Spectral"/>, mode by mode.
    /// </summary>
    public IReadOnlyList<SupportReaction> UlsReactions(AnalyticalSupport support)
    {
        var nodes = Problem.NodesHeldBy(support);
        if (nodes.Count == 0) return [];
        var u = Uls();
        var at = Problem.Problem.Nodes;
        var o = new List<SupportReaction>();
        for (var i = 0; i < u.States.Count; i++)
        {
            var state = u.States[i];
            var held = nodes.Select(n => new NodeReaction(at[n], StaticReactionOf(state, n))).ToList();
            var reaction = new SupportReaction(u.Sets[i].Key, u.Sets[i].Name, u.Seismic[i], held) { PermanentFactor = PermanentFactorOf(u.Sets[i].Terms) };
            if (state.Seismic is { } sp)
                reaction = reaction with
                {
                    Sign = state.Sign,
                    Spectral = quantity => sp.Run.Combine(mode => quantity(nodes.Select(n => new NodeReaction(at[n], mode.Reactions.TryGetValue(n, out var x) ? x : new double[6])).ToList())),
                };
            o.Add(reaction);
        }
        return o;
    }

    /// <summary>
    /// The largest vertical load the supports carry in an ultimate combination (kN, down positive; the seismic bounds left out,
    /// as their design is EN 1998's) and the combination. Null with no support reaction.
    /// </summary>
    public (double Load, string Key, string Name)? UlsVerticalLoad()
    {
        var u = Uls();
        (double Load, string Key, string Name)? most = null;
        for (var i = 0; i < u.States.Count; i++)
        {
            var reactions = u.States[i].Reactions;
            if (u.Seismic[i] || reactions.Count == 0) continue;
            var load = reactions.Values.Sum(r => r[2]);
            if (most == null || load > most.Value.Load) most = (load, u.Sets[i].Key, u.Sets[i].Name);
        }
        return most;
    }

    /// <summary>The factor a combination's terms put on its permanent cases (the largest when they differ); null when it holds none.</summary>
    double? PermanentFactorOf(List<(int Case, double Factor)> terms)
    {
        double? o = null;
        foreach (var (ci, k) in Underlying(terms))
        {
            if (!(k > 1e-12) || !Report.Cases.First(x => x.Id == SubCases.Parent(Solution!.Cases[ci].Id)).Permanent) continue;
            o = Math.Max(o ?? 0, k);
        }
        return o;
    }

    /// <summary>A member's internal forces in each ultimate combination (and seismic bound): at 21 points and where the extremes are.</summary>
    public List<ForceSet> MemberForces(int member) => MemberForces(member, Uls());

    /// <summary>
    /// A member's internal forces in each quasi-permanent SLS combination (slsq): what EN 1992-1-1 7.3.4's crack width reads.
    /// Empty when the model has no quasi-permanent combination.
    /// </summary>
    public List<ForceSet> MemberQuasiPermanentForces(int member) => MemberForces(member, Slsq());

    List<ForceSet> MemberForces(int member, DesignSets u)
    {
        var l = Problem.Members[member].L;
        var o = new List<ForceSet>();
        for (var i = 0; i < u.States.Count; i++)
        {
            var s = u.States[i];
            var xs = Enumerable.Range(0, 21).Select(k => l * k / 20).ToList();
            foreach (var ex in MemberExtremes(member, s.Elements)) { xs.Add(ex.XMax); xs.Add(ex.XMin); }
            var secs = xs.Select(x => Math.Clamp(x, 0, l)).Distinct().Order().Select(x => MemberAt(member, s, x)).ToList();
            o.Add(new ForceSet(u.Sets[i].Key, u.Sets[i].Name, secs, l) { Duration = u.Durations[i], Seismic = u.Seismic[i] });
        }
        return o;
    }

    DesignSets? _slsq;

    /// <summary>The quasi-permanent SLS combinations (slsq, EN 1990 6.5.3) as states: crack control's load combination.</summary>
    DesignSets Slsq()
    {
        lock (_gate)
        {
            if (_slsq != null) return _slsq;
            var sets = QuasiSelection().Sets;
            var sel = new Selection("envelope", "slsq", "SLS quasi-permanent", sets);
            var states = States(sel);
            return _slsq = new DesignSets(sets, states, sets.Select(_ => "long").ToList(), sets.Select(_ => false).ToList());
        }
    }

    /// <summary>The quasi-permanent SLS combinations as factors on the cases; empty when the model has none.</summary>
    Selection QuasiSelection()
    {
        var list = Combinations.Where(c => c.Kind == UserCombinations.SlsQuasi && !Failed(c.Key)).ToList();
        return new Selection("envelope", "slsq", "SLS quasi-permanent", list.SelectMany(SetsOf).ToList());
    }

    List<ShellForces[]>? _slsqNodal;

    /// <summary>The shells' recovered values at their nodes in each quasi-permanent SLS combination (crack control, 7.3.4).</summary>
    public List<ShellForces[]> SlsqShellNodal()
    {
        lock (_gate)
            return _slsqNodal ??= SetsNodal(QuasiSelection()).Select(x => x.F).ToList();
    }

    /// <summary>The quasi-permanent combinations' keys and names (in the order <see cref="SlsqShellNodal"/> returns them).</summary>
    public List<(string Key, string Name)> SlsqCombinations() => QuasiSelection().Sets.Select(s => (s.Key, s.Name)).ToList();

    /// <summary>One bar end at a joint: its member, the end (0 the start, 1 the far end) and the factor that turns the section's forces there into the joint's own action.</summary>
    public readonly record struct JointEnd(int Member, int End, double Action);

    /// <summary>What the bar ends at a joint hand it: the axial force (kN) and the plan moment's components along a reference bar's axes 2 and 3 (kN·m, <c>M2</c> along its Ey and <c>M3</c> along its Ez).</summary>
    public readonly record struct JointAction(double N, double M2, double M3);

    /// <summary>
    /// What the bar ends at a joint hand it in each ultimate combination (and seismic bound), in the order of <see cref="MemberForces"/>'s
    /// sets, the moment given on the axes of <paramref name="reference"/> (a member of the joint, a column's own turned axes).
    /// Each end's section moments are turned into the plan, summed, and projected on the reference's axes 2 and 3; a static set
    /// sums them signed. A seismic bound adds ± AEd of the joint's own action: the ends' actions summed mode by mode and combined
    /// on those axes, where each mode's value still has its sign. A section's AEd is a magnitude without one, so summing the ends'
    /// AEd would cancel the pieces that act the same way and add those that act against each other, whatever the modes did, and
    /// combining on the plan axes first would lose the sign a turned column's axes need to project them back.
    /// </summary>
    public List<JointAction> JointActions(IReadOnlyList<JointEnd> ends, int reference)
    {
        var u = Uls();
        var r = Problem.Members[reference];
        double At(JointEnd e) => e.End == 0 ? 0 : Problem.Members[e.Member].L;
        JointAction Sum(Func<JointEnd, Section> section)
        {
            double n = 0, mx = 0, my = 0;
            foreach (var e in ends)
            {
                var (s, m) = (section(e), Problem.Members[e.Member]);
                n += e.Action * s.N;
                mx += e.Action * (s.My * m.Ey.X + s.Mz * m.Ez.X);
                my += e.Action * (s.My * m.Ey.Y + s.Mz * m.Ez.Y);
            }
            return new JointAction(n, mx * r.Ey.X + my * r.Ey.Y, mx * r.Ez.X + my * r.Ez.Y);
        }
        double[]? aed = null;
        var o = new List<JointAction>();
        foreach (var s in u.States)
        {
            var gravity = Sum(e => MemberAt(e.Member, s.Elements, At(e)));
            if (s.Seismic is not { } sp) { o.Add(gravity); continue; }
            aed ??= sp.Run.Combine(c =>
            {
                var a = Sum(e => sp.Run.MemberAt(e.Member, c, At(e)));
                return [a.N, a.M2, a.M3];
            });
            o.Add(new JointAction(gravity.N + s.Sign * aed[0], gravity.M2 + s.Sign * aed[1], gravity.M3 + s.Sign * aed[2]));
        }
        return o;
    }

    /// <summary>
    /// A member's deflection (m, square to its axis from the chord between the ends of its span) at 21 points in each case, by the
    /// case's id, as its two local components (v, w): what timber's final deflection combines with kdef (§12.4), summed as vectors
    /// over a combination's cases before the magnitude is taken. A span is the member's own length, or more pieces of its bar where a
    /// support placed to cut it holds nothing along that component (<see cref="SpanAround"/>).
    /// </summary>
    public Dictionary<string, (double[] V, double[] W)> MemberCaseDeflections(int member)
    {
        var m = Problem.Members[member];
        var l = m.L;
        var (spanV, spanW) = (SpanAround(member, m.Ey), SpanAround(member, m.Ez));
        var o = new Dictionary<string, (double[] V, double[] W)>();
        for (var ci = 0; ci < Solution!.Cases.Count; ci++)
        {
            var els = Solution.Cases[ci].Elements;
            var (v0, v1) = (MemberEnds(spanV.First, els)[1], MemberEnds(spanV.Last, els)[7]);
            var (w0, w1) = (MemberEnds(spanW.First, els)[2], MemberEnds(spanW.Last, els)[8]);
            var (sv, sw) = (new double[21], new double[21]);
            for (var i = 0; i <= 20; i++)
            {
                var x = l * i / 20;
                var (_, v, ww) = MemberDeflection(member, els, x);
                var (tv, tw) = ((spanV.Offset + x) / spanV.Length, (spanW.Offset + x) / spanW.Length);
                (sv[i], sw[i]) = (v - (v0 + (v1 - v0) * tv), ww - (w0 + (w1 - w0) * tw));
            }
            o[Solution.Cases[ci].Id] = (sv, sw);
        }
        return o;
    }

    /// <summary>The ultimate combinations (and the seismic bounds) as factors on the cases, the seismic run when its bounds are in.</summary>
    public (List<(string Key, string Name, List<(int Case, double Factor)> Terms)> Sets, List<string> Durations, List<bool> Seismic, SeismicRun? Run) UlsTerms()
    {
        var u = Uls();
        var run = u.States.FirstOrDefault(s => s.Seismic != null)?.Seismic?.Run;
        return (u.Sets, u.Durations, u.Seismic, run);
    }

    /// <summary>
    /// The largest load per unit area (kN/m², downwards) an ultimate combination spreads over these shells, and that combination:
    /// its surface loads (self weight, area loads and line loads spread over a slab) over their area. Loads on nodes and bars are not
    /// in it. Null when no ultimate combination loads them.
    /// </summary>
    public (double P, string Key, string Name)? UltimateSurfaceLoad(IReadOnlyList<int> shells)
    {
        var p = Problem.Problem;
        var area = shells.ToDictionary(k => k, k => VecMath.NewellNormal(p.Shells[k].Nodes.Select(n => p.Nodes[n]).ToList()).Length);
        var total = area.Values.Sum();
        var cases = Problem.Cases.ToDictionary(c => c.Loads.Id, c => c.Loads.Surface.Where(x => area.ContainsKey(x.Shell)).Sum(x => -x.Q.Z * area[x.Shell]));
        var best = Combinations.Where(c => c.Kind == UserCombinations.Uls)
            .Select(c => (P: c.Factors.Sum(f => f.Value * cases.GetValueOrDefault(f.Case.Id)) / total, c.Key, c.Name))
            .OrderByDescending(x => x.P).FirstOrDefault();
        return total > 0 && best.P > 0 ? best : null;
    }

    /// <summary>The characteristic SLS combinations as factors on the cases.</summary>
    public List<(string Key, string Name, List<(int Case, double Factor)> Terms)> CharacteristicTerms()
    {
        int CaseIndex(string id) => Solution!.Cases.FindIndex(c => c.Id == id);
        return Combinations.Where(c => c.Kind == UserCombinations.SlsCharacteristic)
            .Select(c => (c.Key, c.Name, c.Factors.Select(f => (CaseIndex(f.Case.Id), f.Value)).Where(x => x.Item1 >= 0).ToList())).ToList();
    }

    /// <summary>The shells' surfaces and nodes, in the order the nodal values below come.</summary>
    public (string Group, int Node)[] ShellKeys() => Keys();

    /// <summary>The shells' recovered values at their nodes in each ultimate combination (and seismic bound).</summary>
    public List<ShellForces[]> UlsShellNodal()
    {
        var sel = Select(new Ask(null, null, "uls"));
        return SetsNodal(sel).Select(x => x.F).ToList();
    }
}
