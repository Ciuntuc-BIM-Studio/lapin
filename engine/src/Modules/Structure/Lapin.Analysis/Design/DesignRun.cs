using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Analysis.Seismic;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>A bar's checks: its piece (the analytical model's member), element, name, material and kind, its checks and what reinforcement it needs.</summary>
public sealed record MemberDesign(int Index, string Id, string SourceId, string Name, string Material, string? Grade, string Kind, string? StoreyId, List<Check> Checks, Required? Need, List<string> Notes)
{
    /// <summary>Its buckling lengths as the checks took them (§14.24): k·L, the αcr ones when asked, which is used.</summary>
    public LengthsInfo? Lengths { get; init; }
    /// <summary>The standard it was checked by, as the results name it (docs/plan-aci-aisc.md §2).</summary>
    public string? Standard { get; init; }
    /// <summary>What a concrete bar's steel says of its section (ρ, As,min governing, compression steel), for the optimisation bands; null for the rest.</summary>
    public ConcreteReading? Concrete { get; init; }
    /// <summary>A column whose axial check could not be made (a mechanism), so its longitudinal steel is unknown.</summary>
    public bool Unverified => Checks.Any(c => c is { Key: "concrete.column", Done: false });
    public Check? Governing
    {
        get
        {
            // Where the 7.4.3 calculation is complete it decides deflection; the 7.4.2 span/depth row stays visible
            // but does not fail the member over it.
            var calcDone = Checks.Any(c => c.Key == "concrete.deflectionCalc" && c.Done);
            var done = Checks.Where(c => c.Done && !(calcDone && c.Key == "concrete.deflection")).ToList();
            var worst = done.Count > 0 ? done.MaxBy(c => c.Utilisation) : Checks.MaxBy(c => c.Utilisation);
            // With no axial check the member is not verified, unless another check already fails it.
            return Unverified && !(worst?.Utilisation > 1 + 1e-9) ? Checks.First(c => c is { Key: "concrete.column", Done: false }) : worst;
        }
    }
    public double Utilisation => Governing?.Utilisation ?? 0;
    /// <summary>
    /// The optimisation's fast estimate (docs/plan-fem-optimization.md O2): the piece's checks again under this run's forces with another
    /// section or material (its class, buckling and lateral torsional buckling worked out on it; timber's deflection scaled by EI), for
    /// steel and timber; null where there is none, or the candidate cannot be checked.
    /// </summary>
    public Func<OptimisationCandidate, List<Check>?>? Estimate { get; init; }
}

/// <summary>
/// A member's buckling lengths as shown (§14.24): its k·L about each axis (or the lengths given), whether the αcr lengths were
/// asked (and, for concrete, only shown), and the lengths of the design set that governs its buckling check (or its most
/// compressed one): about each axis the one used, where it came from and the αcr one.
/// </summary>
public sealed record LengthsInfo(double KLy, double KLz, string HowY, string HowZ, bool FromAlpha, bool Informative, SetLengths? Set, string? Combination, string? CombinationName)
{
    /// <summary>A concrete column's l0 from its end restraints (5.8.3.2), which it takes instead of k·L; null otherwise.</summary>
    public UsedLength? UsedY { get; init; }
    public UsedLength? UsedZ { get; init; }
}

/// <summary>A concrete slab's or wall's reinforcement (m²/m at each node, four layers) and its checks.</summary>
public sealed record SurfaceDesign(string Group, string SourceId, string Name, string Kind, string Material, string? StoreyId, int[] Nodes, double[][] Layers, List<Check> Checks, List<string> Notes)
{
    /// <summary>A flat slab's virtual frames (Annex I), a reading beside the checks; null for a surface that is not one.</summary>
    public FlatSlabResult? Frames { get; init; }
    public static readonly string[] LayerNames = ["asxBottom", "asyBottom", "asxTop", "asyTop"];
    /// <summary>False for a slab with no effective depth to design the bars at: its layers are zeros that mean nothing, and its summary says not verified rather than 0 and ok.</summary>
    public bool Designed { get; init; } = true;
    /// <summary>What a designed slab's or wall's steel says of its thickness (ρ, As,min governing), for the optimisation bands; null for a ribbed or undesigned one.</summary>
    public ConcreteReading? Concrete { get; init; }
    public Check? Governing => Checks.Where(c => c.Done).MaxBy(c => c.Utilisation);
    public double Utilisation => Governing?.Utilisation ?? 0;
    /// <summary>Whether the surface was verified at all: designed, and at least one of its checks complete.</summary>
    public bool Done => Designed && Checks.Any(c => c.Done);
}

/// <summary>
/// A pad or strip footing's checks (EN 1992-1-1 9.8.2): its base, the bottom steel each direction needs (m², as the whole bars of
/// the project's diameter that cover it) and its checks.
/// </summary>
public sealed record FootingChecked(string SourceId, string Name, string Kind, string? StoreyId, double Length, double Width, double Height, List<Check> Checks, double[] As, int[] Bars)
{
    public Check? Governing => Checks.Where(c => c.Done).MaxBy(c => c.Utilisation);
    public double Utilisation => Governing?.Utilisation ?? 0;
    /// <summary>Every check was done: one a footing could not verify (no pressing combination, a resultant past the base, a footing no deeper than its cover) leaves it not verified, whatever else passed.</summary>
    public bool Done => Checks.All(c => c.Done);
}

/// <summary>A masonry (or concrete) wall's forces at its foot, middle and head in the governing combinations, and its checks.</summary>
public sealed record WallDesign(string Group, string SourceId, string Name, string Material, string? StoreyId, string Direction, double Length, double Thickness, double Height,
    List<WallForceSet> Sets, List<Check> Checks, MasonryWall? Wall, List<string> Notes)
{
    public Check? Governing => Checks.Where(c => c.Done).MaxBy(c => c.Utilisation);
    public double Utilisation => Governing?.Utilisation ?? 0;
}

/// <summary>
/// S4 (docs/plan-fem.md §12): every bar, slab and wall of the analysis checked by its material's norm, derived from the
/// analysis' results on every ask and kept in memory for the model's revision only (never stored), as the analysis itself.
/// </summary>
public sealed class DesignRun
{
    public required AnalysisRun Run { get; init; }
    public List<MemberDesign> Members { get; } = [];
    public List<SurfaceDesign> Surfaces { get; } = [];
    public List<WallDesign> Walls { get; } = [];
    /// <summary>The pad and strip footings (EN 1992-1-1 9.8.2), each checked in the ultimate combinations of its reactions.</summary>
    public List<FootingChecked> Footings { get; } = [];
    public List<string> Notes { get; } = [];
    /// <summary>The project's best practices as its rule pack lists them (§12.12), and each against the design as it stands.</summary>
    public IReadOnlyList<BestPracticeRuleSection.Rule> BestPracticeRules { get; private set; } = [];
    public IReadOnlyList<BestPracticeRuleSection.Result> BestPractices { get; private set; } = [];
    /// <summary>What each listed practice reads and what it leaves out (§12.12), reported on every run.</summary>
    public IReadOnlyList<BestPracticeRuleSection.Scope> BestPracticeScope { get; private set; } = [];
    public bool Ok { get; private set; }
    public double Ms { get; private set; }

    /// <summary>A steel member without fy, and where to give it (report #189): the Data tab's Yield strength fy, or a grade in the name.</summary>
    public const string NoFy = "No fy: add Yield strength fy (MPa) in Manage → Materials → Data, or name its grade in the material's name (S235, S355): not checked.";

    /// <summary>A concrete member without fck, and where to give it: the Data tab's Compressive strength, or a class in the name.</summary>
    public const string NoFck = "No fck: add Compressive strength (MPa) in Manage → Materials → Data, or name its class in the material's name (C25/30): not checked.";

    sealed class Hit(long revision, DesignRun run)
    {
        public long Revision { get; } = revision;
        public DesignRun Run { get; } = run;
    }
    static readonly ConditionalWeakTable<IModelView, Hit> Cache = new();

    public static DesignRun Of(IQueryContext q)
    {
        var m = q.Model;
        if (Cache.TryGetValue(m, out var hit) && hit.Revision == m.Revision) return hit.Run;
        var run = new DesignRun { Run = AnalysisRun.For(q) };
        run._checkers = q.Services.All<IWallChecker>().GroupBy(c => c.Kind).ToDictionary(g => g.Key, g => g.Last());
        run.Compute(q.Model);
        Cache.AddOrUpdate(m, new Hit(m.Revision, run));
        return run;
    }

    readonly Dictionary<string, (StructuralMaterial Mat, Entity Entity)?> _materials = [];
    /// <summary>The project's concrete NDP profile, which names the concrete standard of the run (the Código Estructural under <c>es</c>).</summary>
    ConcreteNdp _concreteNdp = ConcreteNdp.RecommendedProfile;
    /// <summary>The wall checkers modules add, by material kind (docs/plan-earth-buildings.md S1).</summary>
    Dictionary<string, IWallChecker> _checkers = [];
    /// <summary>Whether a wall of this kind is checked: masonry, or a kind a module's checker takes.</summary>
    bool WallChecked(string kind) => kind == "masonry" || _checkers.ContainsKey(kind);
    /// <summary>The prefix of a checked wall's keys: „masonry”, or its kind's.</summary>
    static string Prefix(string kind) => kind;
    /// <summary>Whether walls of this kind are checked (masonry, or a module's kind), as the checks list them.</summary>
    internal bool WallIsChecked(string kind) => WallChecked(kind);
    List<Optimisation.Row>? _optimisation;
    /// <summary>The optimisation bands of every checked element (docs/plan-fem-optimization.md O1), worked out once for the run.</summary>
    public List<Optimisation.Row> OptimisationRows(IModelView m) => _optimisation ??= Optimisation.Rows(this, m);
    readonly Dictionary<string, Proposals.Result> _proposals = [];
    readonly Lock _proposalsLock = new();
    /// <summary>The optimisation's proposals (O2) by scope, worked out once for the run (so per model revision).</summary>
    public Proposals.Result ProposalsFor(IQueryContext q, string scope)
    {
        lock (_proposalsLock)
            return _proposals.TryGetValue(scope, out var had) ? had : _proposals[scope] = Design.Proposals.Compute(this, q, scope);
    }
    readonly List<BestPracticeRuleSection.Measure> _bestPracticeMeasures = [];
    (StructuralMaterial Mat, Entity Entity)? MaterialOf(IModelView m, string? id)
    {
        if (id == null) return null;
        if (_materials.TryGetValue(id, out var had)) return had;
        var e = StructuralMaterials.EntityOf(m, id);
        return _materials[id] = (StructuralMaterials.Of(m, e), e);
    }

    void Compute(IModelView m)
    {
        var sw = Stopwatch.StartNew();
        var run = Run;
        if (!run.Ok) { Notes.Add("The analysis did not run: analysis.run says why."); return; }
        if (!run.Combinations.Any(c => UserCombinations.Ultimate(c.Kind))) { Notes.Add("There are no ULS combinations: nothing to check."); return; }
        Ok = true;
        var project = DesignSettings.Project(m);
        var ndp = ConcreteNdp.Of(m, DesignSettings.Choice(project, ConcreteNdp.Key, ConcreteNdp.NamesFor(m)));
        _concreteNdp = ndp;
        if (DesignStandards.ConcreteOf(project, ndp) == DesignStandards.Ec2SpainStandard)
        {
            // Spain's profile: the concrete is the Código Estructural's, not the Eurocodes' recommended values, and its own values
            // are as indicative as CR 0's combination set (docs/plan-fem.md §12.3). XA3's wmax is Lapin's, not the guide's.
            Notes.Add("Indicative checks (docs/plan-fem.md §12): the concrete by the Código Estructural, Anejo 19 (Spain), the rest by the Eurocodes' recommended values and CR 6-2013; the signed design remains the engineer's.");
            Notes.Add("Indicative: Código Estructural, Anejo 19 (Spain), its values as the Ministry's application guide (2025) prints them, and XA3's wmax 0.1 mm Lapin's own (the guide's Table 7.1.1.a stops at XA2); yours to check against the edition in force.");
        }
        else
            Notes.Add("Indicative checks (docs/plan-fem.md §12): the Eurocodes' recommended values (kept by the Romanian annexes where Lapin could read them) and CR 6-2013; the signed design remains the engineer's.");
        // A project keeps the profile it named even when the pack in use no longer lists it (it switched packs, or the profile was
        // removed): the checks then take the recommended values, which changes the reinforcement, so the run says so.
        if (project?[ConcreteNdp.Key] is JsonValue nv && nv.TryGetValue<string>(out var named) && named.Trim() is { Length: > 0 } stored
            && !ConcreteNdp.NamesFor(m).Contains(stored, StringComparer.Ordinal))
            Notes.Add($"The project names the concrete NDP profile „{stored}”, which the rules in use do not list: the recommended values are taken.");
        if (ndp.Name != ConcreteNdp.RecommendedName)
            Notes.Add($"The concrete checks take the „{ndp.Label}” NDP profile (analysis.setDesign {ConcreteNdp.Key}).");
        _steelNdp = DesignSettings.SteelProfile(m, project);
        _timberNdp = DesignSettings.TimberProfile(m, project);
        ProfileNotes(project, SteelNdp.Key, "steel", SteelNdp.NamesFor(m), _steelNdp.Name, _steelNdp.Label, SteelNdp.RecommendedName);
        ProfileNotes(project, TimberNdp.Key, "timber", TimberNdp.NamesFor(m), _timberNdp.Name, _timberNdp.Label, TimberNdp.RecommendedName);
        Run.SnowDuration = DesignSettings.SnowDuration(project, _timberNdp);
        StandardNotes(m, project);
        try { Bars(m, project); }
        catch (CommandException ex) { Notes.Add(ex.Message); }
        try { Shells(m, project); }
        catch (CommandException ex) { Notes.Add(ex.Message); }
        try { CheckFootings(m, project); }
        catch (CommandException ex) { Notes.Add(ex.Message); }
        try { CheckGlobalSecondOrder(m, project); }
        catch (CommandException ex) { Notes.Add(ex.Message); }
        try { Practices(m); }
        catch (CommandException ex) { Notes.Add(ex.Message); }
        Ms = sw.Elapsed.TotalMilliseconds;
    }

    List<GlobalSecondOrder.Row> _secondOrder = [];

    /// <summary>EN 1992-1-1 5.8.3.3 on the whole building; ACI 318 has its own stability index, which is not computed.</summary>
    void CheckGlobalSecondOrder(IModelView m, JsonObject? project)
    {
        if (DesignStandards.ConcreteOf(project).Key == DesignStandards.Aci318) return;
        _secondOrder = GlobalSecondOrder.Rows(Run, _concreteNdp, id => MaterialOf(m, id)?.Mat);
        var over = _secondOrder.Where(r => r.Check.Done && r.Check.Utilisation > 1 + 1e-9).ToList();
        if (over.Count > 0)
            Notes.Add($"{over[0].Check.Clause}: second-order effects may not be ignored along {string.Join(" and ", over.Select(r => r.Direction))}, FV,Ed being over eq. (5.18)'s limit: take them into the design (5.8.2(6)); the column checks here assume a braced frame.");
    }

    SteelNdp _steelNdp = SteelNdp.RecommendedProfile;
    TimberNdp _timberNdp = TimberNdp.RecommendedProfile;

    /// <summary>What the run says of a material's NDP profile (decision 1410): one the rules no longer list, and one not the recommended.</summary>
    void ProfileNotes(JsonObject? project, string key, string material, string[] names, string name, string label, string recommended)
    {
        if (project?[key] is JsonValue nv && nv.TryGetValue<string>(out var named) && named.Trim() is { Length: > 0 } stored && !names.Contains(stored, StringComparer.Ordinal))
            Notes.Add($"The project names the {material} NDP profile „{stored}”, which the rules in use do not list: the recommended values are taken.");
        if (name != recommended)
            Notes.Add($"The {material} checks take the „{label}” NDP profile (analysis.setDesign {key}).");
    }

    /// <summary>
    /// The project's best practices (§12.12) against what the checks measured. Advisory: they only report, so no check, bar or
    /// utilisation above reads them back (the "extend, never break" rule: a project that lists none reports none).
    /// </summary>
    /// <summary>Why a bar's lever arm is not read: As,min sets its bars, so no arm does (§12.12).</summary>
    public const string AsMinGoverns = "As,min governs";

    void Practices(IModelView m)
    {
        BestPracticeRules = BestPracticeRuleSection.Rules(m);
        if (BestPracticeRules.Count == 0) return;
        BestPracticeScope = BestPracticeRuleSection.ScopeOf(BestPracticeRules);
        // Said whatever came back, so that a table of passes is never taken for a verdict on the elements a practice leaves out
        // (issue #185).
        if (BestPracticeScope.Count > 0)
            Notes.Add($"{string.Join(" ", BestPracticeScope.Select(s => s.Sentence))} A Pass covers the rows listed and nothing else.");
        // One result an element (a bar of several pieces reports its worst piece, as its checks do; a piece where As,min governs
        // only when no piece of it gives a value).
        var worst = _bestPracticeMeasures.GroupBy(x => (x.Key, x.ElementId))
            .Select(g => g.Where(x => x.Value != null).MaxBy(x => x.Value) ?? g.First());
        BestPractices = BestPracticeRuleSection.Evaluate(BestPracticeRules, worst);
        if (BestPractices.Count == 0)
            Notes.Add($"The project's best practices ({string.Join(", ", BestPracticeRules.Select(r => r.Label))}) read no element here: {string.Join("; ", BestPracticeRules.Select(r => BestPracticeRuleSection.MetricOf(r.Key)?.Reads).Distinct())}.");
    }

    /// <summary>
    /// What the project's standards say of the run (docs/plan-aci-aisc.md §2): the standard and edition of each material that is
    /// not the Eurocode, what it leaves out, and the combinations it expects.
    /// </summary>
    void StandardNotes(IModelView m, JsonObject? project)
    {
        var concrete = ConcreteStandard = DesignStandards.ConcreteOf(project, _concreteNdp);
        var steel = SteelStandard = DesignStandards.SteelOf(project);
        foreach (var s in new[] { concrete, steel }.Where(s => s.Key is DesignStandards.Aci318 or DesignStandards.Aisc360))
            Notes.Add($"{(s.Material == "concrete" ? "Concrete" : "Steel")}: {s.Edition}, indicative: {s.Checks}. Not checked: {s.NotChecked}.");
        if (concrete.Key == DesignStandards.Aci318 || steel.Key == DesignStandards.Aisc360)
        {
            var set = CombinationSettings.Of(m).Set;
            if (set != CombinationSettings.Asce7)
                Notes.Add("The combinations are not ASCE/SEI 7-22's: ACI 318-25 and AISC 360-22 (LRFD) take the strength combinations of ASCE/SEI 7-22 §2.3.1 (Combinations → Set of factors: ASCE/SEI 7-22 LRFD, or combinations of your own).");
        }
    }

    // ------------------------------------------------------------ bars

    enum End { Free, Fixed, Pinned, Joined }

    void Bars(IModelView m, JsonObject? project)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        var members = sp.Members;
        // How many bars and shells meet at each node.
        var at = new Dictionary<int, int>();
        foreach (var e in members) { at[e.I] = at.GetValueOrDefault(e.I) + 1; at[e.J] = at.GetValueOrDefault(e.J) + 1; }
        // The vertical bars by the node they rise from, for a column to find the one standing on its top without searching them all.
        var risingFrom = new Dictionary<int, List<int>>();
        for (var o = 0; o < members.Count && o < sp.Frames.Count; o++)
        {
            var q = members[o];
            if (Math.Abs((q.Pj - q.Pi).Normalized().Z) <= Math.Sqrt(0.5)) continue;
            var lower = q.Pi.Z <= q.Pj.Z ? q.I : q.J;
            if (!risingFrom.TryGetValue(lower, out var list)) risingFrom[lower] = list = [];
            list.Add(o);
        }
        var shellNodes = p.Shells.SelectMany(s => s.Nodes).ToHashSet();
        var slabNodes = sp.Model.Shells.Where(s => s.Source.Kind == "slab").SelectMany(s => s.Nodes).ToHashSet();
        var serviceDefault = (int)(DesignSettings.Num(project, "serviceClass") ?? 1);
        var cv = Values(m, project);
        if (DesignSettings.Fyk(m, project, cv.Fyk).Note is { } fykNote) Notes.Add(fykNote);
        var concreteStd = DesignStandards.ConcreteOf(project, _concreteNdp);
        var steelStd = DesignStandards.SteelOf(project);
        var unchecked_ = new HashSet<string>();
        var alphaMembers = 0;
        var unbracedDirs = Unbraced(sp);
        EndRestraints? restraints = null;
        _whole ??= members.Select((x, i) => (x, i)).GroupBy(t => sp.Frames[t.i].Source.SourceId).ToDictionary(g => g.Key, g => g.Sum(t => t.x.L));
        for (var k = 0; k < members.Count && k < sp.Frames.Count; k++)
        {
            var e = members[k];
            var f = sp.Frames[k];
            var src = f.Source;
            var own = DesignSettings.Element(m, src.SourceId);
            var mat = MaterialOf(m, src.MaterialId);
            var notes = new List<string>();
            var storey = src.StoreyId ?? Spatial.StoreyOf(m, src.SourceId)?.Id;
            if (mat is not { } mm) continue;
            var kind = mm.Mat.Kind;
            if (kind is not ("steel" or "concrete" or "timber")) { unchecked_.Add($"{src.Name} ({mm.Mat.Name})"); continue; }
            var sets = Run.MemberForces(k);
            var l = e.L;
            var vertical = Math.Abs((e.Pj - e.Pi).Normalized().Z) > Math.Sqrt(0.5);
            End EndOf(int node, bool released)
            {
                if (released) return End.Pinned;
                if (p.Held[node] is { } h) return h[3] && h[4] && h[5] ? End.Fixed : End.Pinned;
                return at.GetValueOrDefault(node) <= 1 && !shellNodes.Contains(node) ? End.Free : End.Joined;
            }
            // Whether another column stands on this piece's top: a vertical bar of another element that rises from its top node.
            bool ColumnStandsAbove(int index)
            {
                var id = sp.Frames[index].Source.SourceId;
                var top = members[index].Pj.Z >= members[index].Pi.Z ? members[index].J : members[index].I;
                return risingFrom.TryGetValue(top, out var above) && above.Any(o => o != index && sp.Frames[o].Source.SourceId != id);
            }
            // The span a buckling or a lateral torsional length is taken over: the piece, or more where a support placed on the bar holds
            // nothing across it (strong-axis buckling bends the bar along its local 2 axis, weak-axis buckling and lateral torsional
            // buckling along its local 3).
            var (spanY, spanZ) = (Run.SpanAround(k, e.Ey), Run.SpanAround(k, e.Ez));
            (double K, string How) Factor(int r, (int First, int Last, double Length, double Offset) span)
            {
                var (a, b) = (EndOf(members[span.First].I, members[span.First].ReleaseI[r]), EndOf(members[span.Last].J, members[span.Last].ReleaseJ[r]));
                if (a == End.Free || b == End.Free) return (2.0, "a cantilever (one end free): k = 2.0");
                if (a == End.Fixed && b == End.Fixed) return (0.7, "fixed at both ends: k = 0.7");
                if (a == End.Fixed || b == End.Fixed) return (0.85, "fixed at one end: k = 0.85");
                return (1.0, "k = 1.0 (ends joined or pinned)");
            }
            var (ky, hy) = Factor(5, spanY);
            var (kz, hz) = Factor(4, spanZ);
            if (DesignSettings.Num(own, "ky") is { } oky) (ky, hy) = (oky, "k given");
            if (DesignSettings.Num(own, "kz") is { } okz) (kz, hz) = (okz, "k given");
            var bracing = DesignSettings.Bracing(project, own);
            bool Sways(Vec3 deflects) => bracing == "unbraced" || bracing == "auto" && unbracedDirs.Contains(Math.Abs(deflects.X) >= Math.Abs(deflects.Y) ? "X" : "Y");
            // 5.8.3.2: a concrete column's l0 from what restrains its ends, unless it is given or an end is free.
            var restrainable = kind == "concrete" && vertical && concreteStd.Key != DesignStandards.Aci318;
            UsedLength? FromRestraints(int r, (int First, int Last, double Length, double Offset) span, Vec3 deflects, double inertia, string factor, string length)
            {
                if (!restrainable || DesignSettings.Num(own, factor) != null || DesignSettings.Num(own, length) != null) return null;
                var (first, last) = (members[span.First], members[span.Last]);
                if (EndOf(first.I, first.ReleaseI[r]) == End.Free || EndOf(last.J, last.ReleaseJ[r]) == End.Free) return null;
                restraints ??= new EndRestraints(sp, id => MaterialOf(m, id)?.Mat);
                var d = deflects.Xy.Normalized();
                double K(int node, bool released)
                {
                    if (released) return double.PositiveInfinity;
                    var (stiffness, rigid) = restraints.At(node, d);
                    if (rigid) return EffectiveLength.MinK;
                    return stiffness > 0 ? Math.Max(EffectiveLength.MinK, e.E * inertia / span.Length / stiffness) : double.PositiveInfinity;
                }
                var (k1, k2) = (K(first.I, first.ReleaseI[r]), K(last.J, last.ReleaseJ[r]));
                var sways = Sways(deflects);
                var l0 = sways ? EffectiveLength.Unbraced(span.Length, k1, k2) : EffectiveLength.Braced(span.Length, k1, k2);
                static string Said(double k) => double.IsPositiveInfinity(k) ? "∞" : Checks.F(k, "0.00");
                return new UsedLength(l0, "restraints", $"{(sways ? "unbraced" : "braced")}, EN 1992-1-1 5.8.3.2(3) eq. {(sways ? "5.16" : "5.15")}: k1 = {Said(k1)}, k2 = {Said(k2)}");
            }
            var restraintY = FromRestraints(5, spanY, e.Ey, e.I33, "ky", "lcrY");
            var restraintZ = FromRestraints(4, spanZ, e.Ez, e.I22, "kz", "lcrZ");
            _unbracedColumns |= restraintY != null && Sways(e.Ey) || restraintZ != null && Sways(e.Ez);
            var lcrY = DesignSettings.Num(own, "lcrY") ?? restraintY?.Lcr ?? ky * spanY.Length;
            var lcrZ = DesignSettings.Num(own, "lcrZ") ?? restraintZ?.Lcr ?? kz * spanZ.Length;
            var cantilever = EndOf(e.I, false) == End.Free || EndOf(e.J, false) == End.Free;
            var restrained = !vertical && slabNodes.Contains(f.I) && slabNodes.Contains(f.J);
            var llt = DesignSettings.Num(own, "llt") ?? (restrained ? 0 : spanZ.Length);
            if (Math.Abs(spanY.Length - l) > 1e-9 || Math.Abs(spanZ.Length - l) > 1e-9)
                notes.Add($"Cut at a support that holds nothing across it: the unbraced lengths run over {Checks.F(spanY.Length, "0.##")} m for the strong axis and {Checks.F(spanZ.Length, "0.##")} m for the weak axis and lateral torsional buckling, not this piece's {Checks.F(l, "0.##")} m (give lcrY, lcrZ or llt with analysis.setDesign to say otherwise).");
            var (howY, howZ) = (DesignSettings.Num(own, "lcrY") != null ? "given" : restraintY?.How ?? hy, DesignSettings.Num(own, "lcrZ") != null ? "given" : restraintZ?.How ?? hz);
            var lengths = restraintY == null && restraintZ == null
                ? $"Buckling lengths: strong axis {Checks.F(lcrY, "0.##")} m ({hy}), weak axis {Checks.F(lcrZ, "0.##")} m ({hz}); a braced frame assumed (a sway frame's k > 1 is the user's to give)."
                : $"Buckling lengths: strong axis {Checks.F(lcrY, "0.##")} m ({howY}), weak axis {Checks.F(lcrZ, "0.##")} m ({howZ}). k at each end is the column's EI/l over the rotational stiffness of the cracked beams, slab strips, walls and supports there (at least 0.1), without the columns above or below (5.8.3.2(3) to (5)).";
            var fromAlpha = DesignSettings.FromAlpha(project, own);
            IReadOnlyDictionary<string, SetLengths>? bySet = null;
            if (fromAlpha && kind is "steel" or "timber" or "concrete")
            {
                if (!_prepared) { Run.PrepareLengths(); _prepared = true; }
                bySet = AlphaLengths(k, e, spanY.Length, spanZ.Length, _whole.GetValueOrDefault(src.SourceId, l), ky, kz, hy, hz, own, sets);
                alphaMembers++;
            }
            if (restrained && DesignSettings.Num(own, "llt") == null) notes.Add("Laterally restrained by the slab it carries: no lateral torsional buckling.");
            var shape = src.Section.Shape;
            List<Check> checks;
            Required? need = null;
            ConcreteReading? reading = null;
            Func<OptimisationCandidate, List<Check>?>? estimate = null;
            switch (kind)
            {
                case "steel":
                {
                    var props = SectionProperties.Of(shape);
                    // The analysis refuses a bar without E, so E is there; G is the analysis' own (the material's ν).
                    if (props != null && mm.Mat.Fy == null) { notes.Add(NoFy); checks = []; break; }
                    if (props == null || mm.Mat.Fy is not { } fy || mm.Mat.E is not { } es) { notes.Add("No fy or no section properties: not checked."); checks = []; break; }
                    if (steelStd.Key == DesignStandards.Aisc360)
                    {
                        // AISC 360-22 (docs/plan-aci-aisc.md §4): k·L as the user's (the αcr lengths are EN 1993's), Lb the unrestrained length.
                        var am = new AiscMember(shape, props, fy.Value, l, lcrY, lcrZ, llt)
                        {
                            Fu = AiscDesign.FuOfGrade(mm.Mat.Grade), Cb = DesignSettings.Num(own, "cb"), LengthsSource = lengths,
                        };
                        checks = AiscDesign.Check(am, sets);
                        estimate = c => SectionProperties.Of(c.Shape) is { } cp && c.Material.Fy is { } cfy
                            ? AiscDesign.Check(am with { Shape = c.Shape, P = cp, Fy = cfy.Value, Fu = AiscDesign.FuOfGrade(c.Material.Grade) }, sets) : null;
                        break;
                    }
                    var member = new SteelMember(shape, props, fy.Value, es.Value, l, lcrY, lcrZ, llt)
                    {
                        G = StructuralMaterials.ShearModulus(mm.Mat, es.Value, out _), LengthsSource = lengths, Method = DesignSettings.SteelMethod(project, _steelNdp),
                        GammaM0 = DesignSettings.Num(project, "gammaM0") ?? _steelNdp.GammaM0, GammaM1 = DesignSettings.Num(project, "gammaM1") ?? _steelNdp.GammaM1,
                        GammaM2 = DesignSettings.Num(project, "gammaM2") ?? _steelNdp.GammaM2, BySet = bySet,
                        LambdaLt0 = _steelNdp.LambdaLt0, BetaLt = _steelNdp.BetaLt, LtbModification = _steelNdp.LtbModification,
                    };
                    checks = SteelDesign.Check(member, sets);
                    estimate = c => SectionProperties.Of(c.Shape) is { } cp && c.Material.Fy is { } cfy && c.Material.E is { } ce
                        ? SteelDesign.Check(member with { Shape = c.Shape, P = cp, Fy = cfy.Value, E = ce.Value, G = StructuralMaterials.ShearModulus(c.Material, ce.Value, out _) }, sets) : null;
                    break;
                }
                case "concrete":
                {
                    if (shape.Kind != "rectangle") { notes.Add($"A „{shape.Kind}” concrete section: only rectangles are checked."); checks = []; break; }
                    if (mm.Mat.Fc is not { } fc) { notes.Add(NoFck); checks = []; break; }
                    var c = cv with { Fck = fc.Value };
                    var column = src.Kind == "column" || vertical;
                    var surface = (string?)own?["jointSurface"];
                    if (column && surface != null) notes.Add("The joint between concretes (EN 1992-1-1 6.2.5) is checked on beams only.");
                    if (concreteStd.Key == DesignStandards.Aci318)
                    {
                        if (column)
                        {
                            checks = [new Check("aci.column", "Column", "ACI 318-25 Chapter 10, 22.4", 0, [],
                                "ACI 318-25 columns (axial force with biaxial bending, ties) are not in this stage (docs/plan-aci-aisc.md §6): not verified.", false)];
                            break;
                        }
                        (checks, need) = AciDesign.Check(AciBeamOf(m, project, own, src.SourceId, shape, l, fc.Value, k, e, cantilever, members, c.Ndp), sets);
                        if (surface != null) checks.Add(new Check("concrete.joint", "Shear at the joint between concretes", "ACI 318-25 16.4", 0, [],
                            "The joint is checked under EN 1992-1-1 6.2.5 only: ACI 318-25's horizontal shear (16.4) is not verified.", false));
                        break;
                    }
                    // After the ACI branch, which takes its cover from the project's setting or the rebar layout.
                    var ownDiameters = OwnDiameters(m, src.SourceId, column);
                    c = WithCover(c, project, slab: false, ownDiameters.Bar, ownDiameters.Stirrup);
                    var (sys, sk, systemKey) = SystemOf(own, k, e, cantilever, members, c.Ndp);
                    var flange = column ? default : Flange(f, e, sys, members, sp.Model);
                    var endI = EndOf(e.I, e.ReleaseI[5]);
                    var endJ = EndOf(e.J, e.ReleaseJ[5]);
                    var fixedAtStart = true;
                    var rootKnown = true;
                    if (endI == End.Free && endJ == End.Free) rootKnown = false;
                    else if (endJ == End.Free) { fixedAtStart = true; rootKnown = endI == End.Fixed; }
                    else if (endI == End.Free) { fixedAtStart = false; rootKnown = endJ == End.Fixed; }
                    else if (endI == End.Fixed && endJ != End.Fixed) fixedAtStart = true;
                    else if (endJ == End.Fixed && endI != End.Fixed) fixedAtStart = false;
                    else rootKnown = false;
                    var cm = new ConcreteMember(shape.Width, shape.Depth, l, column, c, lcrY, lcrZ, sk, sys)
                    {
                        LengthsSource = lengths,
                        FromRestraints = restraintY != null || restraintZ != null, Beff = flange.Beff, FlangeH1 = flange.Hf1, FlangeH2 = flange.Hf2, Flange1 = flange.Side1, Flange2 = flange.Side2,
                        SourceLength = _whole.GetValueOrDefault(src.SourceId, l),
                        CantileverFixedAtStart = fixedAtStart, CantileverRootKnown = rootKnown,
                        SystemKey = systemKey, Partitions = (string?)own?[DesignSettings.PartitionsKey] == "yes", BendingSpan = spanY.Length,
                    };
                    var (pst, pbars) = Provided(m, src.SourceId, l);
                    // The starter bars are lapped only where the column's bars go on into one above (the type's starter bars always, auto where a
                    // column stands on this one's top); hooks end them, and so does auto at the top storey, where there is no lap to compare with.
                    var laps = column && pbars is { } && (pbars.Top == "starter" || (pbars.Top == "auto" && ColumnStandsAbove(k)));
                    var (modelledBottom, modelledTop, _, _) = column ? default : ModelledBars(m, src.SourceId);
                    cm = cm with
                    {
                        ProvidedStirrups = pst, ProvidedBars = column ? pbars?.Area : null,
                        ProvidedBarDiameter = column ? pbars?.Diameter : null, ProvidedBarsPerFace = column ? pbars?.PerFace : null, ProvidedLap = laps ? pbars!.Lap : null,
                        ProvidedBottom = modelledBottom, ProvidedTop = modelledTop,
                        Joint = column ? null : JointOf(m, own, shape.Width, fc.Value, f, e, sp.Model),
                    };
                    var asked = FireResistanceAsked(own, project);
                    if (!column && asked >= 90) cm = cm with { ContinuousSpan = ContinuousSpan(own, k) };
                    if (ConcreteMembers.NoDepth(cm) is { } shallow)
                    {
                        checks = shallow;
                        break;
                    }
                    List<ForceSet> quasi = Run.MemberQuasiPermanentForces(k);
                    (checks, need) = ConcreteMembers.Check(cm, sets, quasi, DesignSettings.Exposure(project), asked);
                    reading = Optimisation.ReadBar(cm, checks, need);
                    if (ConcreteMembers.LeverArmRatio(cm, sets) is { } arm)
                        _bestPracticeMeasures.Add(new BestPracticeRuleSection.Measure("concrete.leverArm", src.SourceId, src.Name, arm.Ratio, arm.Set.Key, arm.Set.Name,
                            arm.AsMinGoverns ? AsMinGoverns : null));
                    break;
                }
                default:
                {
                    if (shape.Kind != "rectangle") { notes.Add($"A „{shape.Kind}” timber section: only rectangles are checked."); checks = []; break; }
                    var tc = TimberDesign.Find(m, mm.Mat.Grade, mm.Mat.Name);
                    if (tc == null) { notes.Add("No strength class (C24, GL24h…) in the material's name, nor one of the project's rules (Manage → Rules → Timber classes): not checked."); checks = []; break; }
                    if (!TimberDesign.Classes.Contains(tc)) notes.Add($"Strength class {tc.Name}: the project's own values ({tc.Source}), indicative: fm,k {Checks.F(tc.Fmk, "0.##")}, fc,0,k {Checks.F(tc.Fc0k, "0.##")}, fv,k {Checks.F(tc.Fvk, "0.##")}, E0,05 {Checks.F(tc.E005, "0")} MPa.");
                    var sc = (int)(DesignSettings.Num(own, "serviceClass") ?? serviceDefault);
                    var lef = DesignSettings.Num(own, "llt");
                    // Cut at a support that holds nothing sideways, the beam is as unbraced as before: Table 6.1's lef (a fraction of the span,
                    // by the shape of the moment over it) is for one span, so across the pieces the span itself is taken.
                    var acrossCut = lef == null && !restrained && spanZ.Length > l + 1e-9;
                    var tm = new TimberMember(shape.Width, shape.Depth, l, tc, sc, lcrY, lcrZ, restrained && lef == null ? 0 : acrossCut ? spanZ.Length : lef)
                    {
                        LengthsSource = lengths, Cantilever = cantilever, BySet = bySet,
                        InstLimit = DesignSettings.Num(own, "timberInst") ?? DesignSettings.Num(project, "timberInst") ?? _timberNdp.InstLimit,
                        FinLimit = DesignSettings.Num(own, "timberFin") ?? DesignSettings.Num(project, "timberFin") ?? _timberNdp.FinLimit,
                        GammaM = _timberNdp.GammaM(tc), Kcr = _timberNdp.Kcr,
                    };
                    checks = TimberDesign.Check(tm, sets);
                    var keepLtb = !(restrained && lef == null);
                    var snow = Run.SnowDuration;
                    checks = checks.Select(c => c.Note != null && c.Note.Contains("kmod") ? c with { Note = c.Note + $" Snow taken as a {snow}-term action (EN 1995-1-1 Table 2.2; the project's choice, analysis.setDesign snowDuration)." } : c).ToList();
                    if (restrained && lef == null) checks.RemoveAll(x => x.Key == "timber.ltb");
                    if (acrossCut)
                        checks = checks.Select(c => c.Key == "timber.ltb" ? c with { Note = c.Note + $" lef is the {Checks.F(spanZ.Length, "0.##")} m the support holds nothing sideways across, not Table 6.1's fraction of it." } : c).ToList();
                    bool Tip((int First, int Last, double Length, double Offset) span) => EndOf(members[span.First].I, false) == End.Free || EndOf(members[span.Last].J, false) == End.Free;
                    var deflections = TimberDeflections(k, TimberDesign.Kdef(sc), (spanY.Length, Tip(spanY)), (spanZ.Length, Tip(spanZ)));
                    checks.Add(TimberDesign.Deflection(tm, deflections));
                    // The estimate on another size or class: its deflections scaled by its stiffness over this one's (E0,mean · b h³).
                    var ei = tc.E0mean * shape.Width * Math.Pow(shape.Depth, 3);
                    estimate = c =>
                    {
                        if (c.Shape.Kind != "rectangle" || c.Timber is not { } ct) return null;
                        var ctm = tm with { B = c.Shape.Width, H = c.Shape.Depth, T = ct, GammaM = _timberNdp.GammaM(ct) };
                        var cc = TimberDesign.Check(ctm, sets);
                        if (!keepLtb) cc.RemoveAll(x => x.Key == "timber.ltb");
                        var f = ei / (ct.E0mean * c.Shape.Width * Math.Pow(c.Shape.Depth, 3));
                        cc.Add(TimberDesign.Deflection(ctm, deflections.Select(d => (d.Key, d.Name, d.Inst.Select(v => v * f).ToArray(), d.Fin.Select(v => v * f).ToArray(), d.InstSpans, d.FinSpans)).ToList()));
                        return cc;
                    };
                    break;
                }
            }
            var informative = kind == "concrete";
            var shownKey = checks.FirstOrDefault(c => c.Key is "steel.buckling" or "timber.buckling")?.Combination
                ?? (sets.Count > 0 ? sets.Where(x => !x.Seismic).DefaultIfEmpty(sets[0]).MaxBy(x => x!.Compression)!.Key : null);
            SetLengths? shown = bySet != null && shownKey != null && bySet.TryGetValue(shownKey, out var sl) ? sl : null;
            if (informative && shown != null && (shown.Y.FromAlpha != null || shown.Z.FromAlpha != null))
                notes.Add($"From αcr (shown only, not used): l0 {(shown.Y.FromAlpha is { } ay ? Checks.F(ay, "0.##") + " m" : "–")} about the strong axis, {(shown.Z.FromAlpha is { } az ? Checks.F(az, "0.##") + " m" : "–")} about the weak one, under „{sets.First(x => x.Key == shownKey).Name}”: the analysis' EI is uncracked, and EN 1992-1-1 5.8.3.2 gives l0 by its own formulae (the checks keep {(restraintY != null || restraintZ != null ? "those" : "k·L")}).");
            Members.Add(new MemberDesign(k, e.Id, src.SourceId, src.Name, kind, mm.Mat.Grade, src.Kind, storey, checks, need, notes)
            {
                Standard = kind switch { "steel" => steelStd.Label, "concrete" => concreteStd.Label, _ => "SR EN 1995-1-1" },
                Concrete = reading, Estimate = estimate,
                Lengths = new LengthsInfo(DesignSettings.Num(own, "lcrY") ?? ky * spanY.Length, DesignSettings.Num(own, "lcrZ") ?? kz * spanZ.Length,
                    DesignSettings.Num(own, "lcrY") != null ? "given" : hy, DesignSettings.Num(own, "lcrZ") != null ? "given" : hz, bySet != null, informative && bySet != null,
                    informative ? (shown == null ? null : new SetLengths(Informed(shown.Y, lcrY, restraintY), Informed(shown.Z, lcrZ, restraintZ), shown.Text)) : shown,
                    shown != null ? shownKey : null, shown != null ? sets.First(x => x.Key == shownKey).Name : null) { UsedY = restraintY, UsedZ = restraintZ },
            });
        }
        Sway(sp);
        if (alphaMembers > 0) AlphaNote(alphaMembers);
        if (Members.Any(x => x.Material == "steel")) SecondOrderNote();
        if (unchecked_.Count > 0) Notes.Add($"Not checked (a material Lapin has no rules for): {string.Join(", ", unchecked_.Take(8))}{(unchecked_.Count > 8 ? "…" : "")}.");
    }

    bool _prepared;
    Dictionary<string, double>? _whole;
    /// <summary>A concrete column took eq. 5.16's unbraced length (<see cref="Sway"/> says so).</summary>
    bool _unbracedColumns;
    ILookup<int, int>? _barsAtNode;
    HashSet<int>? _carried;

    /// <summary>
    /// For the piece of a continuous beam at a support the beam runs on over (a support, a column, a wall, with another bar in line
    /// beyond it): the span it belongs to between carriers, its pieces joined across the nodes nothing carries (another beam framing
    /// in). Null for every other piece, whose own steel is not that support's. A bar's span system overrides what the model shows: a
    /// piece at any carrier for an end or interior span, none otherwise.
    /// </summary>
    double? ContinuousSpan(JsonObject? own, int k)
    {
        var sp = Run.Problem;
        var members = sp.Members;
        _barsAtNode ??= members.SelectMany((x, i) => new[] { (Node: x.I, i), (Node: x.J, i) }).ToLookup(t => t.Node, t => t.i);
        // What carries: a support's node, and a node of a column (a bar nearer upright than level) or of a wall.
        _carried ??= Enumerable.Range(0, sp.Problem.Held.Count).Where(n => sp.Problem.Held[n] != null)
            .Concat(members.Where(x => Math.Abs((x.Pj - x.Pi).Normalized().Z) > Math.Sqrt(0.5)).SelectMany(x => new[] { x.I, x.J }))
            .Concat(sp.Problem.Shells.Where(s => sp.Surfaces.TryGetValue(s.Group ?? "", out var surface) && surface.Kind == "wall").SelectMany(s => s.Nodes))
            .ToHashSet();
        var dir = (members[k].Pj - members[k].Pi).Normalized();
        int? Beyond(int piece, int node) => _barsAtNode[node].Where(i => i != piece && Math.Abs(Vec3.Dot((members[i].Pj - members[i].Pi).Normalized(), dir)) > 0.99)
            .Select(i => (int?)i).FirstOrDefault();
        var (length, continuous, reaches) = (members[k].L, false, false);
        foreach (var start in new[] { members[k].I, members[k].J })
        {
            var (piece, node) = (k, start);
            if (_carried.Contains(node))
            {
                reaches = true;
                continuous |= Beyond(k, node) != null;
            }
            while (!_carried.Contains(node) && Beyond(piece, node) is { } next)
            {
                piece = next;
                node = members[piece].I == node ? members[piece].J : members[piece].I;
                length += members[piece].L;
            }
        }
        if ((string?)own?["system"] is { } given) continuous = given is "end" or "interior";
        return reaches && continuous ? length : null;
    }

    /// <summary>A concrete member's αcr length beside the length it keeps (shown only, §14.24).</summary>
    static UsedLength Informed(UsedLength u, double used, UsedLength? restraints) => restraints != null
        ? restraints with { FromAlpha = u.FromAlpha, Alpha = u.Alpha, Mode = u.Mode }
        : new(used, "k", "EN 1992-1-1 5.8.3.2: l0 by its own rules; the αcr one shown only", u.FromAlpha, u.Alpha, u.Mode);

    /// <summary>
    /// A member's lengths in each design set from the structure's buckling (§14.24, <see cref="BucklingLengthRule"/>): the set's
    /// combination's αcr lengths (its +X variant's for the imperfections' variants; none for the seismic bounds).
    /// </summary>
    /// <param name="whole">The element's whole length (all its pieces between nodes): what an αcr length is compared with.</param>
    Dictionary<string, SetLengths> AlphaLengths(int k, FrameElement e, double lY, double lZ, double whole, double ky, double kz, string hy, string hz, JsonObject? own, List<ForceSet> sets)
    {
        var givenY = DesignSettings.Num(own, "lcrY");
        var givenZ = DesignSettings.Num(own, "lcrZ");
        var second = Run.Problem.Settings.SecondOrder;
        var o = new Dictionary<string, SetLengths>();
        static string Said(UsedLength u) => u.Source switch { "alpha" => u.How, "given" => "given", _ => $"k·L: {u.How}" };
        foreach (var f in sets)
        {
            var all = f.Seismic ? null : Run.MemberLengths(f.Key);
            var ml = all != null && k < all.Length ? all[k] : null;
            var why = f.Seismic ? "the seismic bounds have no buckling of their own" : ml == null ? "the combination has no buckling of its own" : ml.Why;
            var y = BucklingLengthRule.Choose(whole, ky * lY, givenY, ml?.Y, second, why);
            var z = BucklingLengthRule.Choose(whole, kz * lZ, givenZ, ml?.Z, second, why);
            var text = $"Buckling lengths (from αcr asked, docs/plan-fem.md §14.24): strong axis {Checks.F(y.Lcr, "0.##")} m ({Said(y)}), weak axis {Checks.F(z.Lcr, "0.##")} m ({Said(z)}); k·L {Checks.F(ky * lY, "0.##")} m ({hy}) and {Checks.F(kz * lZ, "0.##")} m ({hz}).";
            o[f.Key] = new SetLengths(y, z, text);
        }
        return o;
    }

    /// <summary>What the lengths from αcr are, and how they sit with second order (§14.24).</summary>
    void AlphaNote(int count)
    {
        var st = Run.Problem.Settings;
        if (st.SecondOrder)
        {
            Notes.Add($"Buckling lengths from αcr asked ({count} member{(count == 1 ? "" : "s")}), but second order (P-Δ) is on: the sway effects are in the forces, so the members keep their non-sway lengths k·L (EN 1993-1-1 5.2.2(3)b){(st.Imperfections ? "" : "; turn the global imperfections on (analysis.setOptions imperfections) for 5.2.2(3)b to hold")}.");
            return;
        }
        Notes.Add($"Buckling lengths from αcr ({count} member{(count == 1 ? "" : "s")}; EN 1993-1-1 5.2.2(3)c, 5.2.2(8)): Lcr = π √(EI/(αcr NEd)) of each ultimate combination's lowest global buckling mode that bends the member about that axis (its mean squared slope at least {Checks.F(BucklingLengths.Participation, "0.##")} of the frame's, its compression at least {Checks.F(BucklingLengths.MinForce, "0.##")} of the most compressed member's that the mode bends), never under k·L; the sway effects are in the members' checks, the forces stay first order: the beams' and the connections' sway moments are not amplified by them (5.2.2(5B) or P-Δ for that). Concrete members show theirs only.");
    }

    /// <summary>
    /// A note when the model looks unbraced along X or Y (§12.10): columns, but no wall and no diagonal bar working along that
    /// direction. The buckling lengths assume a braced frame; a sway frame's (k > 1) are the user's to give.
    /// </summary>
    void Sway(StructuralProblem sp)
    {
        var unbraced = Unbraced(sp);
        if (unbraced.Count > 0 && _unbracedColumns)
            Notes.Add($"No wall or bracing along {string.Join(" and ", unbraced)}: the frame looks unbraced (sway) that way. Concrete columns with no free end and no k or length of their own take EN 1992-1-1 eq. 5.16's unbraced lengths there unless set braced (analysis.setDesign bracing). Other buckling lengths assume a braced frame unless taken from αcr; give them their own (k > 1, analysis.setDesign ky / kz or lcrY / lcrZ).");
        else if (unbraced.Count > 0)
            Notes.Add(Members.Any(x => x.Lengths?.FromAlpha == true && !x.Lengths.Informative)
                ? $"No wall or bracing along {string.Join(" and ", unbraced)}: the frame looks unbraced (sway) that way; the members with their lengths from αcr take the sway modes (§14.24), the others assume a braced frame (k > 1 theirs to give, analysis.setDesign)."
                : $"No wall or bracing along {string.Join(" and ", unbraced)}: the frame looks unbraced (sway) that way. The buckling lengths assume a braced frame; give the columns' own (k > 1, analysis.setDesign ky / kz or lcrY / lcrZ).");
    }

    /// <summary>
    /// The plan directions the model has neither a wall nor a diagonal bar working along: columns and beams only, so the frames
    /// are what holds it sideways there. The punching check also reads it, as 6.4.3 lets an interior column take the simplified
    /// β only where the lateral stability does not depend on frame action between the slabs and the columns.
    /// </summary>
    static List<string> Unbraced(StructuralProblem sp)
    {
        var bars = sp.Members.Select(e => (e.Pj - e.Pi).Normalized()).ToList();
        var unbraced = new List<string>();
        if (!bars.Any(d => Math.Abs(d.Z) > 0.97)) return unbraced;
        foreach (var (name, ax) in new[] { ("X", new Vec3(1, 0, 0)), ("Y", new Vec3(0, 1, 0)) })
        {
            var walls = sp.Model.Shells.Any(s => s.Source.Kind == "wall" && s.Source.Line is { Count: >= 2 } line
                && Math.Abs(Vec2.Dot((line[^1] - line[0]).Normalized(), new Vec2(ax.X, ax.Y))) > Math.Cos(Math.PI / 4));
            var braces = bars.Any(d => Math.Abs(d.Z) is > 0.2 and < 0.97 && Math.Abs(Vec3.Dot(new Vec3(d.X, d.Y, 0), ax)) > 0.5);
            if (!walls && !braces) unbraced.Add(name);
        }
        return unbraced;
    }

    /// <summary>
    /// EN 1993-1-1 5.2.1(3) for the steel checks (§14.3): with second order off, αcr of the heaviest ultimate combination when
    /// it is under 10 (second-order effects must be taken: P-Δ); with it on, that the forces are second order and the members'
    /// own buckling stays their check's.
    /// </summary>
    void SecondOrderNote()
    {
        if (Run.Problem.Settings.SecondOrder)
        {
            Notes.Add(Run.Problem.Settings.Imperfections
                ? "Second order (P-Δ) on, with the global sway imperfections (EN 1993-1-1 5.3.2, ±X and ±Y): the steel members' forces are second order; their own buckling (6.3.1) stays with their buckling lengths."
                : "Second order (P-Δ) on: the steel members' forces are second order; their own buckling (EN 1993-1-1 6.3.1) stays with their buckling lengths; the global imperfections (5.3.2) are off (analysis.setOptions imperfections).");
            return;
        }
        (Combinations.Combination Combination, double Alpha, bool Bound)? g;
        try { g = Run.HeaviestGlobal(); }
        catch (CommandException) { return; }
        if (g is not { } x || x.Alpha >= 10) return;
        Notes.Add($"EN 1993-1-1 5.2.1(3): αcr {(x.Bound ? "≥ " : "= ")}{x.Alpha:0.##} under „{x.Combination.Name}”, below 10: second-order effects must be taken (analysis.setOptions secondOrder, or the sway effects × 1/(1 − 1/αcr) when αcr ≥ 3); analysis.buckling gives every combination's.");
    }

    /// <summary>
    /// The diameters a member's own reinforcement gives: its type's stirrups when they are on, and its largest bar (a column's, from
    /// its type's column bars, or a beam's, from the bars modelled on its faces); null for what the model does not give.
    /// </summary>
    (double? Bar, double? Stirrup) OwnDiameters(IModelView m, string sourceId, bool column)
    {
        double? bar = null, stirrup = null;
        if (m.RelatingOf(sourceId, IfcClass.RelDefinesByType) is { } type)
        {
            if (type.Attrs[StirrupLayout.Key] is JsonObject s && StirrupLayout.From(s) is { Enabled: true } sl) stirrup = sl.Diameter;
            if (column && type.Attrs[ColumnBarLayout.Key] is JsonObject b && ColumnBarLayout.From(b) is { Enabled: true } bl) bar = bl.Diameter;
        }
        if (!column)
        {
            var modelled = ModelledBars(m, sourceId);
            bar = modelled.BottomBar is { } bb ? Math.Max(bb, modelled.TopBar ?? 0) : modelled.TopBar;
        }
        return (bar, stirrup);
    }

    /// <summary>
    /// The values with the cover to the stirrups that EN 1992-1-1 4.4.1 derives for this concrete when the project asks for it
    /// (<c>coverFrom: design</c>), said once in the run's notes; the project's own cover when it does not, or when cmin,dur is neither
    /// given nor in Table 4.4N (the note says so).
    /// </summary>
    ConcreteValues WithCover(ConcreteValues c, JsonObject? project, bool slab, double? bar = null, double? stirrup = null)
    {
        // cmin,b is the bond of the member's own bars and stirrups where the model gives them; the project's diameters stand for the rest.
        // The effective depth keeps the project's, as it does when the cover is the setting's.
        if (CoverDesign.Basis(project, c.Ndp, bar ?? c.Bar, stirrup ?? c.Stirrup) is not { } basis) return c;
        var r = CoverDesign.Design(basis, c.FckMpa, slab);
        var note = CoverDesign.Describe(basis, r, c.FckMpa, c.Cover);
        if (!Notes.Contains(note)) Notes.Add(note);
        return r.Why is null ? c with { Cover = r.Specified } : c;
    }

    /// <summary>
    /// The project's concrete values (analysis.setDesign): its NDP profile's values, with fyk, the cover and diameters, γc, γs and
    /// αcc the project's own when given; the profile defaults to EN 1992-1-1's recommended values.
    /// </summary>
    internal static ConcreteValues Values(IModelView m, JsonObject? project)
    {
        var ndp = ConcreteNdp.Of(m, DesignSettings.Choice(project, ConcreteNdp.Key, ConcreteNdp.NamesFor(m)));
        var d = new ConcreteValues(25e6) { Ndp = ndp };
        return d with
        {
            Fyk = DesignSettings.Fyk(m, project, d.Fyk).Fyk, Cover = DesignSettings.Num(project, "cover") ?? d.Cover, Bar = DesignSettings.Num(project, "bar") ?? d.Bar,
            Stirrup = DesignSettings.Num(project, "stirrup") ?? d.Stirrup, FootingCover = DesignSettings.Num(project, "footingCover") ?? d.FootingCover, GammaC = DesignSettings.Num(project, "gammaC") ?? ndp.GammaC,
            GammaS = DesignSettings.Num(project, "gammaS") ?? ndp.GammaS, AlphaCc = DesignSettings.Num(project, "alphaCc") ?? ndp.AlphaCc,
        };
    }

    /// <summary>
    /// A concrete beam's effective flange width in sagging bending (EN 1992-1-1 5.3.2.1 eq. 5.7, with l0 of Figure 5.2), or 0 when
    /// it carries no level slab and stays a plain rectangle. The analytical model lays a horizontal bar in the mid-plane of the
    /// slab it carries, so that slab, with the bar's own axis below it, is its compression flange; on each side of the axis b_i is
    /// the lesser of half the distance to the next parallel beam's axis and the distance to the slab's edge (outline or hole).
    /// </summary>
    /// <param name="f">The bar's frame: where the slab it was laid in is, and the section's width.</param>
    /// <param name="e">Its element: the whole span l0 is drawn from (a bar may be cut into pieces at the shells), and its ends' level.</param>
    static (double Beff, double Hf1, double Hf2, double Side1, double Side2) Flange(AFrame f, FrameElement e, string system, List<FrameElement> members, AnalyticalModel model)
    {
        // A slab below the axis is not a compression flange, and a member with no plan direction has no sides.
        var none = (0.0, 0.0, 0.0, 0.0, 0.0);
        var d = e.Pj.Xy - e.Pi.Xy;
        var span = d.Length;
        if (f.OffsetZ > 1e-6 || span < 1e-9) return none;
        var dir = new Vec2(d.X / span, d.Y / span);
        var n = new Vec2(-dir.Y, dir.X);
        var mid = (e.Pi.Xy + e.Pj.Xy) * 0.5;
        if (LevelSlab(model, mid, f.I.At.Z) is not { } slabs) return none;
        var rings = slabs.SelectMany(s => s.Rings).ToList();
        var l0 = system switch
        {
            "cantilever" => 2 * e.L,
            "end span of a continuous beam" => 0.85 * e.L,
            "interior span" => 0.7 * e.L,
            _ => e.L,
        };
        // Past b_i = 0.5 l0 every b_eff,i is capped at 0.2 l0, so the search for an edge or a web stops there.
        var reach = Math.Min(0.5 * l0, 200);
        var neighbours = members.Where(x => x.SourceId != e.SourceId && Math.Abs(x.Pj.Z - x.Pi.Z) < 1e-6 && Math.Abs(x.Pi.Z - e.Pi.Z) < 0.1)
            .Select(x => (Mid: (x.Pi.Xy + x.Pj.Xy) * 0.5, Dir: x.Pj.Xy - x.Pi.Xy)).ToList();
        double Side(List<Vec2[]> of, Vec2 side)
        {
            // From the axis outwards: the slab's first stretch on that side ends at its edge, or runs past the search's reach,
            // where eq. 5.7a's 0.2 l0 cap governs and a b_i of 0.5 l0 already yields it; a side the slab does not reach is 0.
            var into = new List<(double, double)>();
            Polygon2.InsideIntervals(of, mid, mid + side * reach, 0, 1, into);
            double edge = double.NaN;
            foreach (var (from, to) in into)
            {
                if (from * reach > 0.05) break;
                edge = to < 1 - 1e-9 ? to * reach : 0.5 * l0;
                break;
            }
            if (double.IsNaN(edge)) return 0;
            var web = double.PositiveInfinity;
            foreach (var (at, gd) in neighbours)
            {
                var len = gd.Length;
                if (len < 1e-9 || Math.Abs(Vec2.Dot(new Vec2(gd.X / len, gd.Y / len), dir)) < 0.98) continue;
                var off = Vec2.Dot(at - mid, side);
                if (off > 0.05) web = Math.Min(web, off / 2);
            }
            return Math.Min(edge, web);
        }
        // Each side's own b_eff,i, kept apart: 6.2.4's web–flange shear takes the larger overhang's force, not the two summed.
        var bw = f.Source.Section.Shape.Width;
        var side1 = ConcreteDesign.FlangeSide(Side(rings, n), l0);
        var side2 = ConcreteDesign.FlangeSide(Side(rings, -n), l0);
        // 6.2.4's hf is the depth of the slab at the junction, taken per overhang: two slabs of different depths may meet one beam,
        // and the thinner divides the stress the higher.
        double Hf(Vec2 side)
        {
            var depths = slabs.Where(s => Side(s.Rings, side) > 0).Select(s => s.Hf).ToList();
            return depths.Count == 0 ? 0 : depths.Min();
        }
        var (hf1, hf2) = (Hf(n), Hf(-n));
        return side1 + side2 > 0 ? (bw + side1 + side2, side1 > 0 ? hf1 : 0, side2 > 0 ? hf2 : 0, side1, side2) : none;
    }

    /// <summary>
    /// A beam's joint as its design values give it (analysis.setDesign jointSurface and jointWidth, the web's width unless
    /// given), with the fck of the weaker of its own concrete and the slabs' it carries (6.2.5(1)).
    /// </summary>
    BeamJoint? JointOf(IModelView m, JsonObject? own, double bw, double fck, AFrame f, FrameElement e, AnalyticalModel model)
    {
        if ((string?)own?["jointSurface"] is not { } surface || !JointShear.Surfaces.Contains(surface)) return null;
        foreach (var slab in LevelSlab(model, (e.Pi.Xy + e.Pj.Xy) * 0.5, f.I.At.Z) ?? [])
            if (MaterialOf(m, slab.MaterialId) is { } sm && sm.Mat.Kind == "concrete" && sm.Mat.Fc is { } fc) fck = Math.Min(fck, fc.Value);
        return new BeamJoint(surface, DesignSettings.Num(own, "jointWidth") ?? bw, fck);
    }

    /// <summary>
    /// The plan rings (outsides anticlockwise, holes clockwise) of the slabs at the level of a point, whose plan reaches it, each
    /// with its thickness and material; null when no slab is there.
    /// </summary>
    static List<(List<Vec2[]> Rings, double Hf, string? MaterialId)>? LevelSlab(AnalyticalModel model, Vec2 at, double z)
    {
        var found = new List<(List<Vec2[]>, double, string?)>();
        foreach (var s in model.Shells.GroupBy(s => s.Source.SourceId).Select(g => g.First().Source))
        {
            if (s.Kind != "slab" || s.Outline is not { Count: >= 3 } outline || Math.Abs(s.Z + Vec2.Dot(s.Gradient, at) - z) > 0.02) continue;
            var slab = new List<Vec2[]> { Polygon2.EnsureCcw(outline).ToArray() };
            slab.AddRange(s.Holes.Where(h => h.Count >= 3).Select(h => Polygon2.EnsureCcw(h).Reverse().ToArray()));
            // The beam's axis may lie on the slab's edge; a point just inside each side tells whether the slab reaches it.
            if (Polygon2.Inside(slab, at) || Polygon2.Inside(slab, at + new Vec2(0.03, 0)) || Polygon2.Inside(slab, at - new Vec2(0.03, 0))
                || Polygon2.Inside(slab, at + new Vec2(0, 0.03)) || Polygon2.Inside(slab, at - new Vec2(0, 0.03)))
            {
                found.Add((slab, s.Thickness, s.MaterialId));
            }
        }
        return found.Count > 0 ? found : null;
    }

    /// <summary>The span/depth system (Table 7.4N): given, or from its ends (a free end a cantilever; an end continuing into another beam in line).</summary>
    static (string Name, double K, string Key) SystemOf(JsonObject? own, int k, FrameElement e, bool cantilever, List<FrameElement> members, ConcreteNdp ndp)
    {
        var given = (string?)own?["system"];
        if (given != null) return Sys(given);
        if (cantilever) return Sys("cantilever");
        var dir = (e.Pj - e.Pi).Normalized();
        bool Continues(int node, bool released) => !released && members.Where((x, i) => i != k && (x.I == node || x.J == node))
            .Any(x => Math.Abs(Vec3.Dot((x.Pj - x.Pi).Normalized(), dir)) > 0.9);
        var n = (Continues(e.I, e.ReleaseI[5]) ? 1 : 0) + (Continues(e.J, e.ReleaseJ[5]) ? 1 : 0);
        return Sys(n == 2 ? "interior" : n == 1 ? "end" : "simple");
        (string, double, string) Sys(string s) => s switch
        {
            "cantilever" => ("cantilever", ndp.KOf(s), s), "end" => ("end span of a continuous beam", ndp.KOf(s), s), "interior" => ("interior span", ndp.KOf(s), s),
            "flat" => ("flat slab", ndp.KOf(s), s), _ => ("simply supported", ndp.KOf(s), "simple"),
        };
    }

    /// <summary>
    /// What the element's type provides (the rebar module's settings on it, read as it lays them): the stirrups' Asw/s zone by zone
    /// over the bar's length <paramref name="l"/>, and a column's bars.
    /// </summary>
    static (IReadOnlyList<StirrupZone>? Stirrups, ColumnBarLayout? Bars) Provided(IModelView m, string sourceId, double l)
    {
        if (m.RelatingOf(sourceId, IfcClass.RelDefinesByType) is not { } type) return (null, null);
        IReadOnlyList<StirrupZone>? st = null;
        ColumnBarLayout? bars = null;
        if (type.Attrs[StirrupLayout.Key] is JsonObject s && StirrupLayout.From(s) is { Enabled: true } sl)
            st = sl.Along(l).Where(z => z.Step > 0).Select(z => new StirrupZone(z.From, z.To, sl.AswS(z.Step), z.Step)).ToList();
        if (type.Attrs[ColumnBarLayout.Key] is JsonObject b && ColumnBarLayout.From(b) is { Enabled: true } bl) bars = bl;
        return (st is { Count: > 0 } ? st : null, bars);
    }

    /// <summary>
    /// An ACI 318-25 beam from the model (docs/plan-aci-aisc.md §3): its rectangle, f'c, fy and fyt (the project's fyk, else
    /// 420 MPa, Grade 60), the depths to the bars from the cover and the stirrups of its type (else the project's, 40 mm by
    /// default) and the bars modelled on each face (their diameter, else the project's), the stirrups zone by zone, the span system.
    /// </summary>
    AciBeam AciBeamOf(IModelView m, JsonObject? project, JsonObject? own, string sourceId, SectionShape shape, double l, double fc, int k, FrameElement e, bool cantilever,
        List<FrameElement> members, ConcreteNdp ndp)
    {
        var fy = DesignSettings.Fyk(m, project, 420e6).Fyk;
        var layout = m.RelatingOf(sourceId, IfcClass.RelDefinesByType) is { } type && type.Attrs[StirrupLayout.Key] is JsonObject so && StirrupLayout.From(so) is { Enabled: true } sl ? sl : null;
        var cover = layout?.Cover ?? DesignSettings.Num(project, "cover") ?? 0.040;
        var stirrup = layout?.Diameter ?? DesignSettings.Num(project, "stirrup") ?? 0.010;
        var bars = ModelledBars(m, sourceId);
        var bar = DesignSettings.Num(project, "bar") ?? 0.016;
        double D(double? dia) => shape.Depth - (cover + stirrup + (dia ?? bar) / 2);
        var zones = layout?.Along(l).Where(z => z.Step > 0).Select(z => new AciStirrupZone(z.From, z.To, layout.AswS(z.Step), z.Step)).ToList();
        var (_, _, system) = SystemOf(own, k, e, cantilever, members, ndp);
        return new AciBeam(shape.Width, shape.Depth, l, fc, fy, fy, D(bars.BottomBar), D(bars.TopBar))
        {
            System = system, BottomProvided = bars.Bottom, TopProvided = bars.Top, Stirrups = zones is { Count: > 0 } ? zones : null, Cover = layout?.Cover,
        };
    }

    Dictionary<string, List<Entity>>? _barsByHost;

    /// <summary>
    /// The bars hosted by a beam or slab, by host, cached for this run's model revision, each bar once across any one section. Two kinds of
    /// entity keep a bar's host, layer, diameter and counts without being steel beside it: a copy made by <c>rebar.duplicateAs</c>, which only
    /// stands for the bar already in place, and the second piece of a bar <c>rebar.split</c> cut, which continues the first end to end (it is
    /// the one carrying a lap offset). The first piece stands for the bar, as a section away from the lap sees it.
    /// </summary>
    List<Entity>? BarsOf(IModelView m, string sourceId)
    {
        _barsByHost ??= m.OfClass("LapinRebar").Where(b => b.Str("host") is { Length: > 0 } && b.Str("original") == null && !(b.NumOrNull("lapOffset") is { } lo && Math.Abs(lo) > 1e-9))
            .GroupBy(b => b.Str("host")!).ToDictionary(g => g.Key, g => g.ToList());
        return _barsByHost.GetValueOrDefault(sourceId);
    }

    /// <summary>
    /// The bars the rebar module models on a beam's faces (<c>LapinRebar</c> hosted by it, layer Top or Bottom): each face's area
    /// (m², the bars × their copies across, as if all cross one section) and its largest diameter; null for a face without bars.
    /// </summary>
    (double? Bottom, double? Top, double? BottomBar, double? TopBar) ModelledBars(IModelView m, string sourceId)
    {
        if (BarsOf(m, sourceId) is not { } list) return (null, null, null, null);
        (double? Area, double? Bar) Face(string layer)
        {
            double area = 0, dia = 0;
            foreach (var b in list.Where(b => string.Equals(b.Str("layer"), layer, StringComparison.OrdinalIgnoreCase)))
            {
                var d = b.NumOrNull("diameter") ?? 0.012;
                var count = Math.Clamp(Math.Round(b.Num("count", 1)), 1, 10_000);
                var across = b.Attrs["across"] is JsonObject a && Json.Number(a["count"]) is { } ac ? Math.Max(1, Math.Round(ac)) : 1;
                area += count * across * Math.PI * d * d / 4;
                dia = Math.Max(dia, d);
            }
            return area > 0 ? (area, dia) : (null, null);
        }
        var (bottom, bb) = Face("Bottom");
        var (top, tb) = Face("Top");
        return (bottom, top, bb, tb);
    }

    Dictionary<string, List<Entity>>? _setsByHost;

    /// <summary>
    /// The rebar sets the rebar module lays in a surface (<c>LapinRebarSet</c> hosted by it, read by its class name as the bars
    /// above are), cached by host for this run's model revision.
    /// </summary>
    List<Entity> SlabSets(IModelView m, string sourceId)
    {
        _setsByHost ??= m.OfClass(ProvidedSlabSteel.Class).Where(s => s.Str("host") is { Length: > 0 }).GroupBy(s => s.Str("host")!).ToDictionary(g => g.Key, g => g.ToList());
        return _setsByHost.GetValueOrDefault(sourceId) ?? [];
    }

    /// <summary>
    /// Timber's deflections in each characteristic combination: winst, and wfin with kdef on the quasi-permanent part (2.3.2.2), with, at
    /// each of the 21 points, the span the deflection there is limited over. Each component is judged against its own span (the strong
    /// axis' <paramref name="spanV"/>, the weak axis' <paramref name="spanW"/>, a cantilever's twice its length): the span returned is the
    /// one at which the deflection's magnitude meets the same ratio as the two components' together, √((v/Lv)² + (w/Lw)²), so a deflection
    /// across a support that holds only one direction is never limited over the other's longer span.
    /// </summary>
    List<(string Key, string Name, double[] Inst, double[] Fin, double[] InstSpans, double[] FinSpans)> TimberDeflections(int member, double kdef, (double Length, bool Tip) spanV, (double Length, bool Tip) spanW)
    {
        var w = Run.MemberCaseDeflections(member);
        var o = new List<(string, string, double[], double[], double[], double[])>();
        var cases = Run.Solution!.Cases;
        var (lv, lw) = (spanV.Tip ? 2 * spanV.Length : spanV.Length, spanW.Tip ? 2 * spanW.Length : spanW.Length);
        foreach (var (key, name, terms) in Run.CharacteristicTerms())
        {
            // The local components (v, w) summed over the combination's cases and sub-cases, the magnitude taken once at the end.
            var (iv, iw, fv, fw) = (new double[21], new double[21], new double[21], new double[21]);
            foreach (var (ci, k) in terms)
            {
                if (Math.Abs(k) < 1e-12) continue; // a zone left unloaded creeps under nothing
                var id = cases[ci].Id;
                var lc = Run.Report.Cases.First(c => c.Id == SubCases.Parent(id));
                var phi = lc.Permanent ? 1 : lc.Psi.Psi2;
                var (cv, cw) = w[id];
                for (var i = 0; i < 21; i++)
                {
                    iv[i] += k * cv[i]; iw[i] += k * cw[i];
                    fv[i] += (k + kdef * phi) * cv[i]; fw[i] += (k + kdef * phi) * cw[i];
                }
            }
            static double Signed(double v, double w) => Math.Sqrt(v * v + w * w) * (Math.Abs(w) >= Math.Abs(v) ? Math.Sign(w) : Math.Sign(v));
            var (inst, fin) = (Enumerable.Range(0, 21).Select(i => Signed(iv[i], iw[i])).ToArray(), Enumerable.Range(0, 21).Select(i => Signed(fv[i], fw[i])).ToArray());
            // With one span for both there is nothing to combine, and it is that span exactly.
            double[] Spans(double[] v, double[] w2) => Math.Abs(lv - lw) < 1e-9 ? Enumerable.Repeat(lv, 21).ToArray() : Enumerable.Range(0, 21).Select(i =>
            {
                var mag = Math.Sqrt(v[i] * v[i] + w2[i] * w2[i]);
                return mag < 1e-15 ? Math.Max(lv, lw) : mag / Math.Sqrt(Math.Pow(v[i] / lv, 2) + Math.Pow(w2[i] / lw, 2));
            }).ToArray();
            o.Add((key, name, inst, fin, Spans(iv, iw), Spans(fv, fw)));
        }
        return o;
    }

    // ------------------------------------------------------------ shells

    void Shells(IModelView m, JsonObject? project)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        if (p.Shells.Count == 0) return;
        var byGroup = p.Shells.Select((s, i) => (s, i)).GroupBy(x => x.s.Group ?? "").ToDictionary(g => g.Key, g => g.Select(x => x.i).ToList());
        var cv = Values(m, project);
        var (sets, durations, seismic, srun) = Run.UlsTerms();
        var keys = Run.ShellKeys();
        List<ShellForces[]>? nodal = null;
        var slabTop = sp.Surfaces.Where(s => s.Value.Kind == "slab").SelectMany(s => byGroup.GetValueOrDefault(s.Key) ?? []).SelectMany(i => p.Shells[i].Nodes).ToHashSet();
        var settings = SeismicSettings.Of(m);
        // The rebar module's project cover: a set laid without its own lies that far in from the faces (rebarSettings).
        var rebarCover = Json.Number((Spatial.Project(m)?.Attrs["rebarSettings"] as JsonObject)?["cover"]) ?? ProvidedSlabSteel.DefaultCover;
        var aci = DesignStandards.ConcreteOf(project).Key == DesignStandards.Aci318;
        var aciSkipped = new List<string>();
        var unchecked_ = new Dictionary<string, List<string>>();
        foreach (var (g, info) in sp.Surfaces.OrderBy(x => x.Value.Name, StringComparer.Ordinal))
        {
            if (!byGroup.TryGetValue(g, out var shells)) continue;
            var srcShell = sp.Model.Shells.FirstOrDefault(s => s.Source.SourceId == info.SourceId);
            var mat = MaterialOf(m, srcShell?.Source.MaterialId);
            if (mat is not { } mm) continue;
            var storey = srcShell?.Source.StoreyId ?? Spatial.StoreyOf(m, info.SourceId)?.Id;
            if (info.Kind == "wall")
            {
                Walls.Add(Wall(m, project, g, info.SourceId, info.Name, mm, storey, shells, sets, seismic, srun, slabTop, settings));
                // A module's kind whose checker is not in this product (docs/overrides.md, an absent module): said, not checked.
                if (!WallChecked(mm.Mat.Kind) && StructuralMaterials.Kinds.Any(k => k.Kind == mm.Mat.Kind))
                    (unchecked_.TryGetValue(mm.Mat.Kind, out var l) ? l : unchecked_[mm.Mat.Kind] = []).Add(info.Name);
            }
            if (mm.Mat.Kind == "concrete" && mm.Mat.Fc != null && aci)
            {
                aciSkipped.Add(info.Name);
                continue;
            }
            if (mm.Mat.Kind == "concrete" && mm.Mat.Fc is { } fc)
            {
                nodal ??= Run.UlsShellNodal();
                // A roof's planes are one source and one surface; any plane that rises takes the whole deck out of the rib checks.
                var sloping = sp.Model.Shells.Any(x => x.Source.SourceId == info.SourceId && x.Source.Gradient.Length > 1e-6);
                Surfaces.Add(Reinforcement(m, rebarCover, g, info, WithCover(cv with { Fck = fc.Value }, project, slab: info.Kind == "slab", SlabSets(m, info.SourceId).Select(x => x.NumOrNull("diameter")).Max()), storey, shells, keys, nodal, sets, srcShell?.Source, sloping));
            }
        }
        foreach (var (kind, names) in unchecked_)
            Notes.Add($"Walls of {kind} ({string.Join(", ", names.Take(8))}{(names.Count > 8 ? "…" : "")}): not checked: the {kind} module is not in this product.");
        if (aciSkipped.Count > 0)
            Notes.Add($"Not checked by ACI 318-25 in this stage: the concrete slabs and walls ({string.Join(", ", aciSkipped.Take(8))}{(aciSkipped.Count > 8 ? "…" : "")}): their flexure, shear and punching come in a later stage (docs/plan-aci-aisc.md §6).");
    }

    readonly Dictionary<(FrameProblem, int), double[]> _k = new(ReferenceEqualityComparerTuple.Instance);
    double[] Stiffness(FrameProblem p, int s)
    {
        if (_k.TryGetValue((p, s), out var k)) return k;
        return _k[(p, s)] = p.Shells[s].GlobalStiffness();
    }

    sealed class ReferenceEqualityComparerTuple : IEqualityComparer<(FrameProblem, int)>
    {
        public static readonly ReferenceEqualityComparerTuple Instance = new();
        public bool Equals((FrameProblem, int) a, (FrameProblem, int) b) => ReferenceEquals(a.Item1, b.Item1) && a.Item2 == b.Item2;
        public int GetHashCode((FrameProblem, int) x) => HashCode.Combine(RuntimeHelpers.GetHashCode(x.Item1), x.Item2);
    }

    WallDesign Wall(IModelView m, JsonObject? project, string g, string sourceId, string name, (StructuralMaterial Mat, Entity Entity) mm, string? storey, List<int> shells,
        List<(string Key, string Name, List<(int Case, double Factor)> Terms)> sets, List<bool> seismic, SeismicRun? srun, HashSet<int> slabTop, SeismicSettings settings)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        var e0 = p.Shells[shells[0]];
        var along = e0.Ex;
        var cuts = WallForces.Cuts(p, shells, along);
        var notes = new List<string>();
        var dir = Math.Abs(along.X) >= Math.Cos(Math.PI / 6) ? "X" : Math.Abs(along.Y) >= Math.Cos(Math.PI / 6) ? "Y" : "–";
        var zs = shells.SelectMany(s => p.Shells[s].Nodes).Select(n => p.Nodes[n].Z).ToList();
        var height = zs.Max() - zs.Min();
        var foot = cuts.FirstOrDefault(c => c.Where == "foot");
        var length = foot?.Length ?? 0;
        // Each case's resultants at each cut, then each combination's by its factors.
        // (S5: past the cases, the nonlinear combinations' results, each with its own loads.)
        var perCase = new WallSection[Run.ResultCount][];
        for (var ci = 0; ci < perCase.Length; ci++)
        {
            var loads = Run.LoadsOf(ci).Surface.GroupBy(x => x.Shell).ToDictionary(x => x.Key, x => x.Aggregate(Vec3.Zero, (a, b) => a + b.Q));
            var u = Run.CaseAt(ci).U;
            perCase[ci] = cuts.Select(c => WallForces.Of(p, c, u, s => loads.TryGetValue(s, out var q) ? q : default, s => Stiffness(p, s))).ToArray();
        }
        WallSection[]? aed = null;
        if (srun is { Problem: { } sp2 } && seismic.Any(x => x))
            aed = cuts.Select(c => WallSection.Of(srun.Combine(r => WallForces.Of(sp2, c, r.U, null, s => Stiffness(sp2, s)).ToArray()))).ToArray();
        List<WallForceSet> Plain(List<(string Key, string Name, List<(int Case, double Factor)> Terms)> terms)
        {
            var o = new List<WallForceSet>();
            foreach (var (key, nm, ts) in terms)
            {
                var sums = new WallSection[cuts.Count];
                foreach (var (ci, k) in ts) for (var c = 0; c < cuts.Count; c++) sums[c] += perCase[ci][c] * k;
                WallSection? At(string w) { var j = cuts.FindIndex(c => c.Where == w); return j >= 0 ? sums[j] : null; }
                if (At("foot") is { } ft) o.Add(new WallForceSet(key, nm, false, ft, At("middle"), At("head")));
            }
            return o;
        }
        var fsets = new List<WallForceSet>();
        for (var i = 0; i < sets.Count; i++)
        {
            var sums = new WallSection[cuts.Count];
            foreach (var (ci, k) in sets[i].Terms) for (var c = 0; c < cuts.Count; c++) sums[c] += perCase[ci][c] * k;
            if (seismic[i] && aed != null)
            {
                // The seismic bounds, each the unfavourable side: the axial force less (or more) by AEd, the shear and moments more.
                var sign = sets[i].Key.EndsWith('-') ? -1 : 1;
                for (var c = 0; c < cuts.Count; c++)
                {
                    var (s0, a) = (sums[c], aed[c]);
                    sums[c] = new WallSection(s0.N + sign * a.N, Math.Abs(s0.V) + a.V, Math.Abs(s0.M) + a.M, Math.Abs(s0.MOut) + a.MOut, Math.Abs(s0.VOut) + a.VOut);
                }
            }
            WallSection? At(string w) { var j = cuts.FindIndex(c => c.Where == w); return j >= 0 ? sums[j] : null; }
            if (At("foot") is { } ft) fsets.Add(new WallForceSet(sets[i].Key, sets[i].Name, seismic[i], ft, At("middle"), At("head")));
        }
        MasonryWall? wall = null;
        var checks = new List<Check>();
        if (mm.Mat.Kind == "masonry" && fsets.Count > 0 && length > 1e-6)
        {
            var lower = $"{mm.Entity.Name} {MaterialFields.Of(mm.Entity).Category}".ToLowerInvariant();
            var group = Masonry.GroupOf(lower) ?? Masonry.Find("clay1")!;
            var vals = Masonry.Of(MaterialFields.Of(mm.Entity), group, notes);
            var gr = vals.Of ?? group;
            var fm = gr.Fm;
            var fvk0 = DesignSettings.Num(project, "fvk0") is { } own ? own / 1e6 : gr.Key == "aac" ? 0.15 : fm >= 10 ? 0.30 : 0.20;
            var gm = DesignSettings.Num(project, "gammaM") ?? 2.2;
            // CR 6 2.4.2.3.1(2): in the seismic design situation where ag ≤ 0.12 g, γM 1.65 (the project's when it says), never above the persistent one.
            var gms = settings.Ag is { } ag && ag <= 0.12 ? Math.Min(gm, DesignSettings.Num(project, "gammaMSeismic") ?? MasonryDesign.GammaMSeismic) : gm;
            var headNodes = cuts.FirstOrDefault(c => c.Where == "head")?.Nodes ?? [];
            var rho2 = headNodes.Any(slabTop.Contains) ? 0.75 : 1.0;
            var t = e0.Thickness;
            wall = new MasonryWall(length, t, height, rho2, vals.Fk.Value / 1e6, vals.E.Value / 1e6, vals.Fb, fvk0, gm, gms);
            checks = MasonryDesign.Check(wall, fsets);
            notes.Add($"fk = {Checks.F(wall.Fk, "0.##")} MPa, E = {Checks.F(wall.E, "0")} MPa, fvk0 = {Checks.F(fvk0, "0.##")} MPa (CR 6 Table 4.5, indicative), γM = {Checks.F(gm, "0.##")}{(gms != gm ? $" ({Checks.F(gms, "0.##")} seismic, ag ≤ 0.12 g: CR 6 2.4.2.3.1(2), analysis.setDesign gammaMSeismic)" : "")}.");
        }
        else if (_checkers.TryGetValue(mm.Mat.Kind, out var checker) && fsets.Count > 0 && length > 1e-6)
        {
            // A module's material (earth): its checker, with the characteristic combinations when it asks, and the bars resting on it.
            var headNodes = cuts.FirstOrDefault(c => c.Where == "head")?.Nodes ?? [];
            // A mid-height row that crosses only part of the wall (it meets the mesh only beside an opening) gives no section of the
            // whole wall: the foot's forces stand for it then, on the safe side for N.
            var partial = cuts.FirstOrDefault(c => c.Where == "middle") is { } mc && mc.Length < 0.8 * length;
            List<WallForceSet> Whole(IEnumerable<WallForceSet> xs) => [.. xs.Select(x => partial ? x with { Middle = x.Foot } : x)];
            if (partial) notes.Add("The mid-height row of the wall's mesh crosses only part of it (beside an opening): the mid-height checks take the foot's forces.");
            var r = checker.Check(new WallCheckInput(m, project, mm.Entity, mm.Mat, sourceId, name, storey, length, e0.Thickness, height, headNodes.Any(slabTop.Contains), Whole(fsets),
                () => Whole(Plain(Run.CharacteristicTerms())), Bearings(shells)));
            checks = r.Checks;
            notes.AddRange(r.Notes);
        }
        else if (WallChecked(mm.Mat.Kind)) notes.Add("No cut through the wall's mesh: not checked.");
        // Keep the governing combinations' forces only: the largest N, |V|, |M| at the foot.
        var keep = new HashSet<string>();
        if (fsets.Count > 0)
        {
            keep.Add(fsets.MaxBy(x => x.Foot.N)!.Key);
            keep.Add(fsets.MaxBy(x => Math.Abs(x.Foot.V))!.Key);
            keep.Add(fsets.MaxBy(x => Math.Abs(x.Foot.M))!.Key);
            foreach (var c in checks) if (c.Combination != null) keep.Add(c.Combination);
        }
        return new WallDesign(g, sourceId, name, mm.Mat.Kind, storey, dir, length, e0.Thickness, height, fsets.Where(x => keep.Contains(x.Key)).ToList(), checks, wall, notes) { };
    }

    /// <summary>
    /// The bars whose end meets the wall's mesh in its upper half (a beam, a lintel, a joist, a post resting on it): each end's whole force in every
    /// ultimate combination, and its section's width.
    /// </summary>
    List<WallBearing> Bearings(List<int> shells)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        // The wall's upper half only: what rests on it, not a ground beam or footing under its foot.
        var all = shells.SelectMany(s => p.Shells[s].Nodes).ToHashSet();
        var (z0, z1) = (all.Min(n => p.Nodes[n].Z), all.Max(n => p.Nodes[n].Z));
        var nodes = all.Where(n => p.Nodes[n].Z > (z0 + z1) / 2).ToHashSet();
        var o = new List<WallBearing>();
        for (var k = 0; k < sp.Members.Count && k < sp.Frames.Count; k++)
        {
            var e = sp.Members[k];
            var (atI, atJ) = (nodes.Contains(e.I), nodes.Contains(e.J));
            if (!atI && !atJ) continue;
            var src = sp.Frames[k].Source;
            var forces = new List<(string, string, double)>();
            foreach (var f in Run.MemberForces(k))
            {
                var end = 0.0;
                foreach (var sec in new[] { atI ? f.Sections[0] : (Section?)null, atJ ? f.Sections[^1] : null })
                    if (sec is { } x) end = Math.Max(end, Math.Sqrt(x.N * x.N + x.Vy * x.Vy + x.Vz * x.Vz));
                forces.Add((f.Key, f.Name, end));
            }
            o.Add(new WallBearing(src.Name, src.Width, forces));
        }
        return o;
    }

    static readonly string[] RibNumbers = ["ribSpacing", "ribWidth", "ribFlange", "ribAngle", "ribSpan", "ribTransverse", "ribSpacing2", "ribWidth2", "ribSpan2"];

    /// <summary>
    /// A slab's ribs: the first way (<see cref="RibInput"/>) and, for a two-way (waffle) floor, the second across it with its span
    /// (<see cref="Second"/> null for a one-way floor).
    /// </summary>
    sealed record SlabRibs(RibInput First, RibSection? Second, double SecondSpan);

    /// <summary>
    /// A slab's ribs for the ribbed floor's checks (issue #120): the slab's own design values (<c>ribSpacing</c>, <c>ribWidth</c>,
    /// <c>ribFlange</c>, <c>ribAngle</c>, <c>ribSpan</c>, <c>ribTransverse</c>, <c>ribBlocks</c>) one at a time over what its floor type
    /// gives (a beam-and-block floor's joists), the ribs' way else the short way of the outline's box (as a joist floor lays them), and
    /// their span else the slab's extent along them. Spacing, width and flange are needed together: a slab that names some and has no
    /// type to give the rest is checked as a solid slab, and the note says so. Where the slab says its ribs run both ways
    /// (<c>ribWays</c> two, a waffle floor) the first way runs along x unless the slab says otherwise, and the second way across it has
    /// the spacing, width and span of its own (<c>ribSpacing2</c>, <c>ribWidth2</c>, <c>ribSpan2</c>) or else the first's, with the
    /// flange and depth of the one slab. Null with a note too when they do not make a section, when
    /// the slab is too shallow for its bars to have a lever arm, when the ribs run along neither x nor y (a slab reports its bars along
    /// those two only, so the ribs' bars of an oblique floor would be filed in a layer they do not lie in), or when the slab slopes (a
    /// roof's deck: the shell's axes follow each plane's slope, so the plan's x and y that the ribs' forces are read in are not its own,
    /// and the planes of one roof have different spans).
    /// </summary>
    static (SlabRibs? Ribs, string? Note) RibsOf(IModelView m, ConcreteValues c, string sourceId, AnalyticalShell? source, double depth, bool sloping)
    {
        var own = DesignSettings.Element(m, sourceId);
        var type = source?.Ribs;
        var (spacing, width, flange) = (DesignSettings.Num(own, "ribSpacing") ?? type?.Spacing, DesignSettings.Num(own, "ribWidth") ?? type?.Width, DesignSettings.Num(own, "ribFlange") ?? type?.Flange);
        if (spacing is not { } sp || width is not { } bw || flange is not { } hf)
            return (null, RibNumbers.Any(k => own?[k] != null) || own?[DesignSettings.RibBlocksKey] != null || (string?)own?[DesignSettings.RibWaysKey] == "two"
                ? "The slab states some of its ribs but not all three of spacing, width and flange, so it is checked as a solid slab (analysis.setDesign: ribSpacing, ribWidth, ribFlange)."
                : null);
        if (bw >= sp || hf >= depth)
            return (null, $"The slab's ribs do not make a section (the width {Checks.F(bw * 1000, "0.#")} mm must be under the spacing {Checks.F(sp * 1000, "0.#")} mm and the flange {Checks.F(hf * 1000, "0.#")} mm under the overall depth {Checks.F(depth * 1000, "0.#")} mm), so it is checked as a solid slab.");
        var blocks = (string?)own?[DesignSettings.RibBlocksKey] is { } yn ? yn == "yes" : type?.PermanentBlocks ?? false;
        var section = new RibSection(sp, bw, hf, depth, blocks);
        var twoWays = (string?)own?[DesignSettings.RibWaysKey] == "two";
        // The second way of a waffle floor: its own spacing and width (the first's where not given), under the same flange.
        var second = twoWays ? new RibSection(DesignSettings.Num(own, "ribSpacing2") ?? sp, DesignSettings.Num(own, "ribWidth2") ?? bw, hf, depth, blocks) : null;
        if (second != null && second.Width >= second.Spacing)
            return (null, $"The slab's ribs do not make a section (the width {Checks.F(second.Width * 1000, "0.#")} mm must be under the spacing {Checks.F(second.Spacing * 1000, "0.#")} mm and the flange {Checks.F(hf * 1000, "0.#")} mm under the overall depth {Checks.F(depth * 1000, "0.#")} mm), so it is checked as a solid slab.");
        if (!RibbedSlab.Designable(section, c))
            return (null, $"The slab is too shallow for its ribs' bars: the {Checks.F(depth * 1000, "0.#")} mm slab's bars lie {Checks.F(c.Edge * 1000, "0.#")} mm from a face (cover, stirrup and half a bar), so a rib has no lever arm between them (6.1), and it is checked as a solid slab.");
        // The ribs along y of a waffle lie over those along x, a bar's diameter higher.
        if (second != null && !RibbedSlab.Designable(second, c, c.Bar))
            return (null, $"The slab is too shallow for its two ways of ribs: the {Checks.F(depth * 1000, "0.#")} mm slab's second layer of bars lies {Checks.F((c.Edge + c.Bar) * 1000, "0.#")} mm from a face (cover, stirrup, a bar and half a bar), so the ribs that carry it have no lever arm between their bars (6.1), and it is checked as a solid slab.");
        if (sloping)
            return (null, "The slab slopes (a roof's deck): its shell's axes follow the slope, not the plan's x and y, so its ribs' forces, spans and bars are read for level slabs only, and it is checked as a solid slab.");
        var outline = source?.Outline;
        // A waffle has no short way to lay its ribs in: its first way runs along x, the second along y.
        var angle = DesignSettings.Num(own, "ribAngle") ?? type?.Angle
            ?? (!twoWays && outline is { Count: > 0 } o && o.Max(q => q.X) - o.Min(q => q.X) > o.Max(q => q.Y) - o.Min(q => q.Y) + 1e-9 ? 90 : 0);
        if (!RibbedSlab.OnAxis(angle))
            return (null, $"The slab's ribs run at {Checks.F(angle, "0.##")}° and its bars are reported along x and along y: only ribs along x or along y (0°, 90° or 180°) are checked as ribs, so it is checked as a solid slab.");
        var (cos, sin) = (Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));
        var span = DesignSettings.Num(own, "ribSpan")
            ?? (outline is { Count: > 0 } ol ? ol.Max(q => q.X * cos + q.Y * sin) - ol.Min(q => q.X * cos + q.Y * sin) : 0);
        var system = (string?)own?["system"] is { } given && DesignSettings.Systems.Contains(given) ? given : "simple";
        var name = system switch { "cantilever" => "cantilever", "end" => "end span of a continuous slab", "interior" => "interior span", "flat" => "flat slab", _ => "simply supported" };
        var first = new RibInput(section, angle, span, name, c.Ndp.KOf(system), DesignSettings.Num(own, "ribTransverse"));
        var span2 = DesignSettings.Num(own, "ribSpan2")
            ?? (outline is { Count: > 0 } o2 ? o2.Max(q => q.X * -sin + q.Y * cos) - o2.Min(q => q.X * -sin + q.Y * cos) : 0);
        return (new SlabRibs(first, second, span2), null);
    }

    /// <summary>
    /// A slab's crack width under the quasi-permanent SLS combinations (EN 1992-1-1 7.3.4): at each node, each face's and
    /// direction's Wood–Armer moment, the required steel in that layer (at least As,min), the cracked section's steel stress
    /// and sr,max (eq. 7.11) against Table 7.1N's wmax of the project's exposure class. The worst node, face, direction and
    /// combination govern.
    /// </summary>
    Check SlabCrack(ConcreteValues c, string? exposureClass, int[] idx, double[][] layers, double t, double dx, double dy,
        List<ShellForces[]> quasi, List<(string Key, string Name)> combos)
    {
        var N = c.Ndp.Norm;
        var exposure = (exposureClass ?? DesignSettings.DefaultExposure).Trim().ToUpperInvariant();
        if (dx <= 0 || dy <= 0)
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("dx", dx * 1000, "mm"), new("dy", dy * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Slab; quasi-permanent combination (slsq); exposure class {exposure}. Effective depth is not positive (dx = {Checks.F(dx * 1000, "0.###")} mm, dy = {Checks.F(dy * 1000, "0.###")} mm); crack width is not verified.", false)
                { Combination = combos[0].Key, CombinationName = combos[0].Name, X = 0 };
        // Membrane tension below 0.1% of fctm's force is solver noise; any larger tension invalidates the bending-only row.
        var tensionLimit = 1e-3 * c.Fctm * 1000 * t;
        (double N1, int Combo)? tension = null;
        for (var ci = 0; ci < quasi.Count && ci < combos.Count; ci++)
            for (var j = 0; j < idx.Length; j++)
            {
                var f = quasi[ci][idx[j]];
                var n1 = (f.Nx + f.Ny) / 2 + Math.Sqrt((f.Nx - f.Ny) * (f.Nx - f.Ny) / 4 + f.Nxy * f.Nxy);
                if (n1 > tensionLimit && (tension is not { } tn || n1 > tn.N1)) tension = (n1, ci);
            }
        // x bars lie directly on the link or cover; y bars lie on them, one diameter further in from the face.
        var coverX = c.Cover + c.Stirrup;
        (ConcreteDesign.CrackWidthResult R, double Mqp, double As, int Combo, bool XBar, bool Bottom)? best = null;
        var anyMoment = false;
        (int Combo, int Node)? rejected = null;
        for (var ci = 0; ci < quasi.Count && ci < combos.Count; ci++)
            for (var j = 0; j < idx.Length; j++)
            {
                var f = quasi[ci][idx[j]];
                var (xb, yb, xt, yt) = ConcreteDesign.WoodArmer(-f.Mx, -f.My, -f.Mxy);
                void Take(double m, bool xbar, bool bottom)
                {
                    if (m <= 1e-9) return;
                    anyMoment = true;
                    var (lT, lC, d, cv) = xbar
                        ? (bottom ? 0 : 2, bottom ? 2 : 0, dx, coverX)
                        : (bottom ? 1 : 3, bottom ? 3 : 1, dy, coverX + c.Bar);
                    if (ConcreteDesign.CrackWidth(1.0, t, d, t - d, layers[lT][j], layers[lC][j], m, cv, c.Bar, exposureClass, c) is not { } r) { rejected ??= (ci, idx[j]); return; }
                    var take = best is not { } b || r.Utilisation > b.R.Utilisation + 1e-12
                        || (Math.Abs(r.Utilisation - b.R.Utilisation) <= 1e-12 && m > b.Mqp);
                    if (take) best = (r, m, layers[lT][j], ci, xbar, bottom);
                }
                Take(xb, true, true); Take(yb, false, true); Take(xt, true, false); Take(yt, false, false);
            }
        if (rejected is { } rj)
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("dx", dx * 1000, "mm"), new("dy", dy * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Slab; quasi-permanent combination (slsq); exposure class {exposure}. A demanded direction has an invalid effective depth or no usable tension steel; crack width is not verified.", false)
                { Combination = combos[rj.Combo].Key, CombinationName = combos[rj.Combo].Name, X = 0 };
        if (best is not { } w)
        {
            if (!anyMoment)
            {
                if (tension is { } tm)
                    return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                        [new("N1 tension", tm.N1, "kN/m"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                        $"Slab; quasi-permanent combination (slsq); exposure class {exposure}. Membrane tension (N1 = {Checks.F(tm.N1, "0.###")} kN/m) is present and the bending-only crack check does not include membrane forces, so it is not verified.", false)
                        { Combination = combos[tm.Combo].Key, CombinationName = combos[tm.Combo].Name, X = 0 };
                return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                    [new("wk", 0, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                    $"Slab; quasi-permanent combination (slsq); exposure class {exposure}. No node had a quasi-permanent moment to read.");
            }
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("dx", dx * 1000, "mm"), new("dy", dy * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Slab; quasi-permanent combination (slsq); exposure class {exposure}. Effective depth or section geometry is not positive, or no usable tension steel; crack width is not verified.", false)
                { Combination = combos[0].Key, CombinationName = combos[0].Name, X = 0 };
        }
        var r = w.R;
        var face = $"{(w.XBar ? "x" : "y")} {(w.Bottom ? "bottom" : "top")}";
        var values = new List<Shown>
        {
            new("Mqp", w.Mqp, "kN·m/m"), new("wk", r.Wk * 1000, "mm"), new("wmax", r.Wmax * 1000, "mm"),
            new("σs", r.SigmaS / 1000, "MPa"), new("x", r.X * 1000, "mm"), new("hc,ef", r.HcEff * 1000, "mm"),
            new("ρp,eff", r.RhoEff * 100, "%"), new("s", r.Spacing * 1000, "mm"), new("sr,max", r.SrMax * 1000, "mm"), new("εsm−εcm", r.EpsDiff * 1e3, "‰"),
            new("Mcr", r.Mcr, "kN·m/m"), new("As", w.As * 1e4, "cm²/m"),
        };
        var note = $"Slab, {face} bars on a metre's strip; quasi-permanent combination (slsq); exposure class {exposure} (wmax {Checks.F(r.Wmax * 1000, "0.###")} mm, Table 7.1N); "
            + (r.Cracked ? (r.WideSpacing ? "wide bar spacing: eq. 7.14." : "cracked transformed section (7.3.4).") : "Mqp ≤ Mcr: uncracked.");
        if (tension is { } tx)
        {
            values.Add(new("N1 tension", tx.N1, "kN/m"));
            note += $" Membrane tension (N1 = {Checks.F(tx.N1, "0.###")} kN/m, combination {combos[tx.Combo].Key} ({combos[tx.Combo].Name})) is present; the bending-only crack check does not include membrane forces, so the row is not verified.";
        }
        return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", r.Utilisation, values, note, tension is null)
            { Combination = combos[w.Combo].Key, CombinationName = combos[w.Combo].Name, X = 0 };
    }

    /// <summary>The fire resistance R (minutes) an element must hold: its own, else the project's; 0 where neither asks one.</summary>
    static int FireResistanceAsked(JsonObject? own, JsonObject? project) =>
        (int)Math.Ceiling(DesignSettings.Num(own, "fireResistance") ?? DesignSettings.Num(project, "fireResistance") ?? 0);

    SurfaceDesign Reinforcement(IModelView m, double rebarCover, string g, (string SourceId, string Name, string Kind, Vec3 Normal) info, ConcreteValues c, string? storey, List<int> shells,
        (string Group, int Node)[] keys, List<ShellForces[]> nodal, List<(string Key, string Name, List<(int Case, double Factor)> Terms)> sets, AnalyticalShell? source, bool sloping)
    {
        var p = Run.Problem.Problem;
        var t = p.Shells[shells[0]].Thickness;
        var idx = Enumerable.Range(0, keys.Length).Where(i => keys[i].Group == g).ToArray();
        var nodes = idx.Select(i => keys[i].Node).ToArray();
        var layers = Enumerable.Range(0, 4).Select(_ => new double[idx.Length]).ToArray();
        var (dx, dy) = (t - c.Edge, t - c.Edge - c.Bar);
        var slab = info.Kind == "slab";
        var notes = new List<string>();
        var fire = FireResistanceAsked(DesignSettings.Element(m, info.SourceId), DesignSettings.Project(m));
        var asMin = slab ? ConcreteDesign.MinAs(1, dx, c) : 0.001 * t;
        // A wall's local x is horizontal. A profile's share of Ac is both faces together, so half goes in each. By height, a node's share
        // is the wall's own (9.21's reduced one in the upper part, where the profile states it): its z above the lowest node of the wall.
        var zBase = nodes.Length > 0 ? nodes.Min(n => p.Nodes[n].Z) : 0;
        var wallHeight = nodes.Length > 0 ? nodes.Max(n => p.Nodes[n].Z) - zBase : 0;
        var wallShares = nodes.Select(n => slab ? null : ConcreteDesign.WallHorizontalMinAt(t, c, p.Nodes[n].Z - zBase, wallHeight)).ToArray();
        var wallHorizontal = wallShares.Select(s => s / 2 ?? Math.Max(0.25 * asMin, 0.0005 * t)).ToArray();
        var reducedNote = !slab && c.Ndp.WallHorizontalRatioReduced is { } reducedShare && wallHeight > 2.5 && wallShares.Any(s => s is not null)
            ? $" Above {Checks.F(Math.Max(wallHeight / 2, 2.5), "0.0")} m, half the wall or 2.5 m whichever is higher, the least share is the reduced {Checks.F(reducedShare, "0.###")} Ac (the Spanish guide's eq. 9.21, Figure 9.5.2.a); "
              + "the reduction between vertical joints closer than 7.5 m is not checked, since no joints are modelled."
            : "";
        var fyd = c.Fyd;
        var (worstV, worstVAt, worstVSet) = (0.0, -1, -1);
        var (worstC, worstCAt, worstCSet) = (0.0, -1, -1);
        // The shear is read off the supports' lines (the nodes bars or other surfaces share): there the slab hands it to them, and
        // the values at a point support are the mesh's singularity, not a design shear (the column nodes get the punching check,
        // 6.4, after the reinforcement below).
        var supported = p.Elements.SelectMany(e => new[] { e.I, e.J }).Concat(p.Shells.Where(x => x.Group != g).SelectMany(x => x.Nodes)).ToHashSet();
        if (slab)
        {
            var (ribs, ribNote) = RibsOf(m, c, info.SourceId, source, t, sloping);
            if (ribs != null)
            {
                var combos = sets.Select(x => (x.Key, x.Name)).ToList();
                var (ribLayers, ribChecks) = ribs.Second is { } second
                    ? RibbedSlab.DesignTwoWay(ribs.First, second, ribs.SecondSpan, c, nodes, idx, supported, nodal, combos)
                    : RibbedSlab.Design(ribs.First, c, nodes, idx, supported, nodal, combos);
                ribChecks.AddRange(RibRowsNotVerified(c, nodes));
                if (fire > 0)
                    ribChecks.Add(FireResistance.RibbedFloor(c, fire, Math.Min(ribs.First.Section.Width, ribs.Second?.Width ?? ribs.First.Section.Width), ribs.First.Section.Flange, ribs.Second != null));
                var ribNotes = new List<string>
                {
                    ribs.Second != null
                        ? "A two-way (waffle) ribbed floor (EN 1992-1-1 5.3.1(6)): its weight and stiffness in the analysis are the solid slab's of its overall depth, so each way's moments a metre are Wood–Armer's design moments of the slab's (the twisting moment added) and taken a rib, the bars of the ribs along y a layer above those along x; "
                        + "the crack width (7.3.4) of the ribs, their shear between web and flange (6.2.4) and the solid zones at the supports are not checked here, nor the punching (6.4) of its columns."
                        : "A one-way ribbed floor (EN 1992-1-1 5.3.1(6)): its weight and stiffness in the analysis are the solid slab's of its overall depth, so its moments a metre are read along the ribs and taken a rib; "
                        + "the crack width (7.3.4) of the ribs, their shear between web and flange (6.2.4) and the solid zones at the supports are not checked here, nor the punching (6.4) of its columns.",
                };
                // A joist floor's ribs come from its type; the checks are a reinforced-concrete rib's, and prestressed joists are another design.
                if (source?.Ribs != null)
                    ribNotes.Add("A beam-and-block floor's joists are designed as plain reinforced-concrete ribs: this does not suit prestressed joists (EN 15037).");
                return new SurfaceDesign(g, info.SourceId, info.Name, info.Kind, "concrete", storey, nodes, ribLayers, ribChecks, ribNotes);
            }
            if (ribNote != null) notes.Add(ribNote);
        }
        // A slab no deeper than its cover and bars (the cover from the design, 4.4.1, can take it all) has no effective depth to design
        // the bars or check the shear at: the rows stay, not verified, where bars of zero area and a shear that passes would say it is fine.
        var noDepth = slab && (dx <= 1e-6 || dy <= 1e-6);
        for (var j = 0; j < (noDepth ? 0 : idx.Length); j++)
        {
            for (var si = 0; si < nodal.Count; si++)
            {
                var f = nodal[si][idx[j]];
                double[] a;
                if (slab)
                {
                    // The engineer's sign: the bottom in tension positive (the slab's normal up, mechanics' positive on top).
                    var (xb, yb, xt, yt) = ConcreteDesign.WoodArmer(-f.Mx, -f.My, -f.Mxy);
                    a = [ConcreteDesign.Bending(xb, 1, dx, c.Edge, c).As, ConcreteDesign.Bending(yb, 1, dy, c.Edge, c).As, ConcreteDesign.Bending(xt, 1, dx, c.Edge, c).As, ConcreteDesign.Bending(yt, 1, dy, c.Edge, c).As];
                    var v = Math.Sqrt(f.Qx * f.Qx + f.Qy * f.Qy);
                    var (vrdc, _, _) = ConcreteDesign.VRdc(1, dx, Math.Max(asMin, Math.Max(a[0], a[2])), c);
                    if (!supported.Contains(nodes[j]) && v / vrdc > worstV) (worstV, worstVAt, worstVSet) = (v / vrdc, j, si);
                }
                else
                {
                    // A wall (simplified, §12.3): each face's bars from the membrane force and the moment, n tension positive; − the face away from the normal.
                    var z = Math.Max(0.5 * t, t - 2 * c.Edge);
                    a = [Math.Max(0, f.Nx / 2 - f.Mx / z) / fyd, Math.Max(0, f.Ny / 2 - f.My / z) / fyd, Math.Max(0, f.Nx / 2 + f.Mx / z) / fyd, Math.Max(0, f.Ny / 2 + f.My / z) / fyd];
                    var sc = Math.Max(-f.Ny / t + 6 * Math.Abs(f.My) / (t * t), -f.Nx / t + 6 * Math.Abs(f.Mx) / (t * t));
                    if (sc / c.Fcd > worstC) (worstC, worstCAt, worstCSet) = (sc / c.Fcd, j, si);
                }
                for (var l = 0; l < 4; l++) layers[l][j] = Math.Max(layers[l][j], a[l]);
            }
            for (var l = 0; l < 4; l++) layers[l][j] = Math.Max(layers[l][j], slab || l % 2 == 1 ? asMin : wallHorizontal[j]);
        }
        var checks = new List<Check>();
        var max = layers.Select(x => x.Length > 0 ? x.Max() : 0).ToArray();
        var asMax = 0.04 * t;
        if (noDepth)
        {
            var depths = new Shown[] { new("dx", dx * 1000, "mm"), new("dy", dy * 1000, "mm") };
            var shallow = $"The slab ({Checks.F(t * 1000, "0.###")} mm) is too shallow for its cover and bars (cover {Checks.F(c.Cover * 1000, "0.###")} mm, stirrup {Checks.F(c.Stirrup * 1000, "0.###")} mm, bar {Checks.F(c.Bar * 1000, "0.###")} mm): "
                + $"the effective depth is {Checks.F(dx * 1000, "0.###")} mm along x and {Checks.F(dy * 1000, "0.###")} mm along y, so there is no depth to ";
            checks.Add(new Check("concrete.shellBars", "Slab reinforcement (Wood–Armer)", $"{c.Ndp.Norm} 6.1, 9.3.1.1", 0, depths, shallow + "design the bars at: the row is not verified.", false));
            checks.Add(new Check("concrete.slabShear", "Slab shear without shear reinforcement", $"{c.Ndp.Norm} 6.2.2", 0, depths, shallow + "check the shear at: the row is not verified.", false));
        }
        else
        {
            checks.Add(new Check("concrete.shellBars", slab ? "Slab reinforcement (Wood–Armer)" : "Wall reinforcement (simplified)", slab ? $"{c.Ndp.Norm} 6.1, 9.3.1.1" : $"{c.Ndp.Norm} 9.6",
                Math.Max(max[0] + max[2], max[1] + max[3]) / asMax,
                [new("as,x bottom", max[0] * 1e4, "cm²/m"), new("as,y bottom", max[1] * 1e4, "cm²/m"), new("as,x top", max[2] * 1e4, "cm²/m"), new("as,y top", max[3] * 1e4, "cm²/m"), new("as,min", asMin * 1e4, "cm²/m"),
                 .. wallShares.Any(s => s is not null) ? [new("as,min x", wallHorizontal.Max() * 1e4, "cm²/m")] : Array.Empty<Shown>()],
                slab ? "Wood–Armer's moments at each node (the patch-recovered values), the rectangular block on a metre's strip; utilisation: the bars needed over 0.04 Ac."
                     : "Each face's bars from n/2 ± m/z (n tension positive, z the bars' lever arm); bottom: the face away from the wall's normal; minimum 9.6.2 / 9.6.3." + reducedNote));
        }
        if (slab && worstVAt >= 0)
            checks.Add(new Check("concrete.slabShear", "Slab shear without shear reinforcement", $"{c.Ndp.Norm} 6.2.2", worstV, [new("vEd/VRd,c", worstV, "")], "v = √(vx² + vy²) on a metre's strip, off the supports' lines (where the slab hands its shear to them); the columns' punching (6.4) is checked beside.")
            { Combination = sets[Math.Min(worstVSet, sets.Count - 1)].Key, CombinationName = sets[Math.Min(worstVSet, sets.Count - 1)].Name, X = 0 });
        if (!slab && worstCAt >= 0)
            checks.Add(new Check("concrete.wallCompression", "Wall compression", $"{c.Ndp.Norm} 6.1", worstC, [new("σc/fcd", worstC, "")], "Elastic stress n/t + 6m/t² against fcd; the wall's slenderness not taken.")
            { Combination = sets[Math.Min(worstCSet, sets.Count - 1)].Key, CombinationName = sets[Math.Min(worstCSet, sets.Count - 1)].Name });
        if (slab)
        {
            if (Run.SlsqShellNodal() is { Count: > 0 } quasi)
                checks.Add(SlabCrack(c, DesignSettings.Exposure(DesignSettings.Project(m)), idx, layers, t, dx, dy, quasi, Run.SlsqCombinations()));
            Punching(m, rebarCover, c, info.SourceId, nodes, idx, layers, sets, nodal, t, checks, notes);
        }
        if (fire > 0) checks.Add(slab ? FireResistance.SolidSlab(c, fire, t) : FireResistance.Wall(c, fire, t));
        return new SurfaceDesign(g, info.SourceId, info.Name, info.Kind, "concrete", storey, nodes, layers, checks, notes)
        {
            Designed = !noDepth,
            // A slab's ρ is its largest layer over a metre's dx; a wall's, its vertical bars (both faces) over its thickness.
            Concrete = noDepth ? null : slab
                ? new ConcreteReading(max.Max() / dx, asMin, max.All(a => a <= asMin * (1 + 1e-6)), false, "slab")
                : new ConcreteReading((max[1] + max[3]) / t, asMin, max[1] <= asMin * (1 + 1e-6) && max[3] <= asMin * (1 + 1e-6), false, "wall"),
            Frames = slab && !sloping ? FlatSlabFrames(c, info.SourceId, g, nodes, shells, dx, dy) : null,
        };
    }

    /// <summary>
    /// The virtual frames of a level flat slab on columns under the largest load an ultimate combination spreads over it. Null for a slab
    /// that is not one (fewer than four columns under it, beams two ways into all of them or into one inside the grid) or with no such load.
    /// </summary>
    FlatSlabResult? FlatSlabFrames(ConcreteValues c, string sourceId, string group, int[] nodes, List<int> shells, double dx, double dy)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        var outline = sp.Model.Shells.FirstOrDefault(x => x.Source.SourceId == sourceId)?.Source.Outline;
        if (outline is not { Count: >= 3 }) return null;
        var onSlab = nodes.ToHashSet();
        // The columns that carry the slab: a piece going down from its node (a column standing on the slab is a load, not a support).
        var ends = ColumnEnds(onSlab).Where(x => x.Value.Any(y => (y.End == 0 ? sp.Frames[y.Member].J : sp.Frames[y.Member].I).At.Z < p.Nodes[x.Key].Z))
            .ToDictionary(x => x.Key, x => x.Value);
        if (ends.Count < 4) return null;
        var beams = BeamDirections(ends);
        var twoWays = ends.Keys.Where(n => beams.TryGetValue(n, out var dirs) && TwoWays(dirs)).ToHashSet();
        if (twoWays.Count == ends.Count) return null;
        if (Run.UltimateSurfaceLoad(shells) is not { } load) return null;

        // The grid's first axis: the outline's longest side, turned into the quarter about +x.
        var longest = Enumerable.Range(0, outline.Count).Select(k => outline[(k + 1) % outline.Count] - outline[k]).MaxBy(e => e.Length);
        var angle = Math.Atan2(longest.Y, longest.X);
        angle -= Math.Round(angle / (Math.PI / 2)) * (Math.PI / 2);
        var axis = new Vec2(Math.Cos(angle), Math.Sin(angle));
        var order = ends.Keys.Order().ToList();
        var columns = order.Select(n =>
        {
            var frame = sp.Frames[ends[n][ColumnSupport(n, ends[n])].Member];
            var (sh, turn) = (frame.Source.Section.Shape, frame.RotationDeg * Math.PI / 180 - angle);
            var (along, across) = sh.Kind == "circle" ? (sh.Width, sh.Width)
                : (Math.Abs(sh.Depth * Math.Cos(turn)) + Math.Abs(sh.Width * Math.Sin(turn)), Math.Abs(sh.Depth * Math.Sin(turn)) + Math.Abs(sh.Width * Math.Cos(turn)));
            return new FlatSlabColumn(new Vec2(p.Nodes[n].X, p.Nodes[n].Y), along, across, beams.ContainsKey(n));
        }).ToList();
        var (alongD, acrossD) = Math.Abs(axis.X) >= Math.Abs(axis.Y) ? (dx, dy) : (dy, dx);
        var result = FlatSlab.Frames(columns, outline, axis, load.P, alongD, acrossD, c);
        // Beams into a column inside the grid make a beam-and-slab floor, whose beams carry what the frames would give the slab.
        if (result.Reason == null && twoWays.Any(n => Inside(columns, axis, order.IndexOf(n)))) return null;
        var walls = p.Shells.Where(x => x.Group != group && x.Group != null && sp.Surfaces.TryGetValue(x.Group, out var other) && other.Kind == "wall").Any(x => x.Nodes.Any(onSlab.Contains));
        return result with { Combination = load.Key, CombinationName = load.Name, Walls = walls };

        // Columns on both sides of it along both axes: not on an edge line of the grid.
        static bool Inside(List<FlatSlabColumn> columns, Vec2 axis, int k)
        {
            var at = columns[k].At;
            bool Both(Vec2 way) => columns.Any(x => Vec2.Dot(x.At - at, way) > 0.5) && columns.Any(x => Vec2.Dot(x.At - at, way) < -0.5);
            return Both(axis) && Both(axis.Perp);
        }
    }

    /// <summary>
    /// The rows a ribbed slab leaves out of its design, kept as rows <em>not verified</em> where the solid slab has them (a note alone
    /// would leave them out of its list): the crack width (7.3.4) wherever the quasi-permanent combinations exist, and the punching
    /// shear (6.4) of each column that meets the slab and has no beams framing in along two plan ways (where the solid slab makes no row
    /// either: it is not a flat slab there). They keep the solid slab's keys and names, so a ribbed floor lists what a solid one does.
    /// </summary>
    List<Check> RibRowsNotVerified(ConcreteValues c, int[] nodes)
    {
        var rows = new List<Check>();
        var norm = c.Ndp.Norm;
        if (Run.SlsqShellNodal() is { Count: > 0 })
            rows.Add(new Check("concrete.crack", "Crack width", $"{norm} 7.3.4, Table 7.1N", 0, [],
                "The ribs of a ribbed floor are not checked for crack width here (7.3.4 of the rib's T-section is not worked out), so the row is not verified.", false));
        rows.AddRange(PunchingRowsNotVerified(c, nodes,
            "The slab is a ribbed floor: the punching shear at this column is not checked (the ribs' bars are not a slab's top mesh across the column, and the solid zone round it is not read), so the row is not verified."));
        return rows;
    }

    /// <summary>
    /// A punching row (6.4), not verified and with <paramref name="note"/> as its reason, for each column that meets the slab and has no
    /// beams framing in along two plan ways: the columns the solid slab checks, under the keys and names of its rows.
    /// </summary>
    List<Check> PunchingRowsNotVerified(ConcreteValues c, int[] nodes, string note)
    {
        var rows = new List<Check>();
        var ends = ColumnEnds(nodes.ToHashSet());
        var beams = BeamDirections(ends);
        var shown = ColumnNames(ends);
        foreach (var n in ends.Keys.Order())
        {
            if (beams.TryGetValue(n, out var framed) && TwoWays(framed)) continue;
            rows.Add(PunchingRowNotVerified(c, n, shown[n], note));
        }
        return rows;
    }

    /// <summary>One column's punching row (6.4), not verified, under the key and name of the row the solid slab makes for it.</summary>
    Check PunchingRowNotVerified(ConcreteValues c, int node, string shown, string note) =>
        new($"concrete.punching:{Run.Problem.Problem.NodeIds[node]}", $"Punching shear (column {shown})", $"{c.Ndp.Norm} 6.4", 0, [], note, false);

    /// <summary>
    /// The column pieces that meet a slab: an end whose solver node is one of the slab's (the mesher makes a bar's node a hard point
    /// of the shells it meets). Every piece counts, whatever its section: the slab hands the node the difference of their forces, and
    /// leaving one out would misstate the shear even where the check itself cannot run.
    /// </summary>
    Dictionary<int, List<(int Member, int End)>> ColumnEnds(HashSet<int> onSlab)
    {
        var sp = Run.Problem;
        var ends = new Dictionary<int, List<(int Member, int End)>>();
        for (var k = 0; k < sp.Members.Count && k < sp.Frames.Count; k++)
        {
            var f = sp.Frames[k];
            if (f.Source.Kind != "column") continue;
            for (var e = 0; e < 2; e++)
            {
                if (!sp.NodeIndex.TryGetValue(e == 0 ? f.I : f.J, out var node) || !onSlab.Contains(node)) continue;
                if (!ends.TryGetValue(node, out var list)) ends[node] = list = [];
                list.Add((k, e));
            }
        }
        return ends;
    }

    /// <summary>
    /// The piece that carries the slab down from a column's node: the first one that goes down, else the first. Its section is the
    /// loaded area at the slab (a column above the slab only adds its own load to the difference).
    /// </summary>
    int ColumnSupport(int node, List<(int Member, int End)> list)
    {
        var sp = Run.Problem;
        for (var i = 0; i < list.Count; i++)
        {
            var f = sp.Frames[list[i].Member];
            if (sp.Problem.Nodes[node].Z >= (list[i].End == 0 ? f.J : f.I).At.Z) return i;
        }
        return 0;
    }

    /// <summary>
    /// The beam pieces that frame into a column on a slab: an end on the column's node (a beam under a meshed slab sits on the
    /// slab's nodes and keeps its own axis below by rigid arms, so its end is still the column's node), with its plan direction
    /// away from it. Where beams frame in along two plan directions (<see cref="TwoWays"/>) the slab is not a flat slab there: the
    /// beams carry its load to the column and the control perimeter would cross them, so 6.4 is not checked (the column's reaction
    /// holds the beams' shear as well, which the slab never hands it). Beams along one direction only (a beam line through the
    /// column, or a single beam) leave the slab bearing on the column across them: the check stays, on the safe side, with the
    /// whole reaction, and says so.
    /// </summary>
    Dictionary<int, List<(double X, double Y)>> BeamDirections(Dictionary<int, List<(int Member, int End)>> ends)
    {
        var sp = Run.Problem;
        var beamDirs = new Dictionary<int, List<(double X, double Y)>>();
        for (var k = 0; k < sp.Frames.Count; k++)
        {
            var f = sp.Frames[k];
            if (f.Source.Kind != "beam") continue;
            for (var e = 0; e < 2; e++)
            {
                if (!sp.NodeIndex.TryGetValue(e == 0 ? f.I : f.J, out var node) || !ends.ContainsKey(node)) continue;
                var (from, to) = e == 0 ? (f.I.At, f.J.At) : (f.J.At, f.I.At);
                var (dx, dy) = (to.X - from.X, to.Y - from.Y);
                var len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-6) continue;
                if (!beamDirs.TryGetValue(node, out var dirs)) beamDirs[node] = dirs = [];
                dirs.Add((dx / len, dy / len));
            }
        }
        return beamDirs;
    }

    /// <summary>
    /// Each punching check is keyed by the support node and named after the column's own name (what the element list shows), so every
    /// interior column of one type keeps its own check and is told apart; two columns that still share a name get the node id.
    /// </summary>
    Dictionary<int, string> ColumnNames(Dictionary<int, List<(int Member, int End)>> ends)
    {
        var sp = Run.Problem;
        var nameOf = ends.ToDictionary(x => x.Key, x => sp.Frames[x.Value[ColumnSupport(x.Key, x.Value)].Member].Source.Name);
        var doubled = nameOf.Values.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return nameOf.ToDictionary(x => x.Key, x => doubled.Contains(x.Value) ? $"{x.Value} · node {sp.Problem.NodeIds[x.Key]}" : x.Value);
    }

    /// <summary>Two directions: some pair of the beams more than 30° off parallel.</summary>
    static bool TwoWays(List<(double X, double Y)> dirs) => dirs.Any(a => dirs.Any(b => Math.Abs(a.X * b.Y - a.Y * b.X) > 0.5));

    /// <summary>
    /// Punching shear (6.4) of a flat slab at its columns: one check each rectangular or circular column — interior, edge or
    /// corner — with the reaction the
    /// slab hands that column in each ultimate combination, the mean effective depth of 6.4.4(1) (from the top bars laid,
    /// <see cref="ProvidedSlabSteel"/>) and the tension steel ratio ρl. The reaction is the column below's compression at the slab
    /// less the one above's (N tension positive in the solver), so a storey's slab gets the load it actually passes down. ρl is the
    /// top steel in the column's strip: the bars a rebar set lays there (T1 along x, T2 along
    /// y, <see cref="ProvidedSlabSteel"/>), or, where no set reaches the column in a direction, the top bars the flexural design
    /// needs there (at least As,min); the check shows both ratios and its note names the source of each direction. β is the
    /// simplified 1.15 of an interior column (Figure 6.21N) only where 6.4.3's conditions hold — the lateral stability not from the
    /// slabs and columns' frames, the adjacent spans within 25% — and otherwise 6.4.3's general expression from the unbalanced moment
    /// the slab hands the column (eq. 6.39 with W1 of eq. 6.41 at a rectangular column, one β a column axis; eq. 6.42 at a round
    /// one), in a seismic bound with the pieces' modes summed before they are combined (<see cref="AnalysisRun.JointActions"/>);
    /// the check's note says which and why, and shows the moment. Where vEd at u1 passes vRd,c the check designs the punching shear
    /// reinforcement of 6.4.5 and lays it out as 9.4.3 asks (<see cref="ConcreteDesign.PunchingReinforcement"/>): the area of one
    /// perimeter of legs, the radial and tangential spacings, at least two perimeters, and uout, the perimeter beyond which no leg
    /// is needed, the outermost one kd inside it (6.4.5(4)). It also reads the bottom bars through each column, which 9.4.1(3) asks
    /// for two of each way and which carry the internal ties of 9.10.2.3, checked once for the slab. σcp is the slab's in-plane stress
    /// at the column's node (6.4.4(1): σcp = (σcy + σcz)/2, compression positive, from the shells' nodal membrane forces in each
    /// combination — the node's value, not the full-bay mean the clause defines, exact for a uniform field), which raises vRd,c in compression and lowers it in tension; column capitals and drop panels are not read, and
    /// the note says so. Every column left out is named in the surface's notes with the reason: an edge or a corner column whose
    /// control perimeter of 6.4.2(4) (Figure 6.15) this check cannot take (a round column, one standing across the edge, one whose
    /// faces do not run along it, one cut at a re-entrant corner, one near more than two sides), a column whose control perimeter an
    /// opening shortens, and a section neither rectangular nor circular (u0 and u1 are worked out for those two). A column that beams
    /// frame into along two plan directions on this
    /// slab is left out (a beam-and-slab floor, not a flat slab: the beams carry the slab's load to it), named in the surface's notes;
    /// beams along one direction only keep the check, with the whole reaction, on the safe side.
    /// </summary>
    void Punching(IModelView m, double rebarCover, ConcreteValues c, string sourceId, int[] nodes, int[] idx, double[][] layers,
        List<(string Key, string Name, List<(int Case, double Factor)> Terms)> sets, List<ShellForces[]> nodal, double t, List<Check> checks, List<string> notes)
    {
        var sp = Run.Problem;
        var p = sp.Problem;
        var shell = sp.Model.Shells.FirstOrDefault(x => x.Source.SourceId == sourceId)?.Source;
        var outline = shell?.Outline;
        var holes = shell?.Holes ?? [];
        var setsOnSlab = SlabSets(m, sourceId);
        // 6.4.4(1)'s effective depth is the mean of the two directions', measured to the top bars laid that way: each set's own
        // cover (the rebar settings' where it names none), its bar and its layer (T2 sits on T1's). A direction no set reaches keeps
        // the design's cover and bar, as the check always had them. The strip those bars are counted in is 3d either side and they
        // set d, so the two settle in turns (three at most): at the project's depth, then at the depth its bars give. Not c.Edge,
        // which takes the stirrups out as well. The JRC's 210 mm slab of 30 mm cover and Ø16 settles at the 0.164 m it prints.
        var projectDepth = c.Cover + c.Bar;
        if (outline is not { Count: >= 3 }) return;
        var onSlab = nodes.ToHashSet();
        var at = nodes.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
        var ends = ColumnEnds(onSlab);
        int Support(int node, List<(int Member, int End)> list) => ColumnSupport(node, list);
        // A section this check can measure: a rectangle or a circle (6.4.2(1)). Any other is named in the surface's notes, with
        // its kind, rather than passed over in silence.
        var otherSections = new Dictionary<int, (string Name, string Kind)>();
        var beamDirs = BeamDirections(ends);
        // Edge and corner columns whose control perimeter of 6.4.2(4) (Figure 6.15) this check cannot take, each with what stops it.
        var uncovered = new List<(string Name, string Why)>();
        var openings = new List<string>();
        // The internal tie of 9.10.2.3 runs in the bottom bars through every column: the least of them governs the slab.
        var (tieX, tieY, tieAt) = (double.MaxValue, double.MaxValue, "");
        var onBeams = new List<string>();
        // 6.4.3 lets an interior column keep the simplified β of Figure 6.21N only where the lateral stability does not depend on
        // frame action between the slabs and the columns, and the adjacent spans differ by no more than 25%: both are tested at
        // each column below, against the model's bracing and the column's neighbours on this slab.
        var unbraced = Unbraced(sp);
        var columnNodes = ends.Keys.Order().ToList();
        var columnAt = columnNodes.ToDictionary(k => k, k => new Vec2(p.Nodes[k].X, p.Nodes[k].Y));
        // Each column's plan half-size, so the span test can tell a column on the same grid line from one that merely stands nearer.
        var halfSize = ends.ToDictionary(x => x.Key, x => x.Value
            .SelectMany(y => { var s = sp.Frames[y.Member].Source.Section.Shape; return new[] { s.Width, s.Depth }; }).Max() / 2);
        var shownOf = ColumnNames(ends);
        foreach (var n in ends.Keys.Order())
        {
            var list = ends[n];
            var centre = new Vec2(p.Nodes[n].X, p.Nodes[n].Y);
            var shown = shownOf[n];
            var frame = sp.Frames[list[Support(n, list)].Member];
            var (sh, turn) = (frame.Source.Section.Shape, frame.RotationDeg * Math.PI / 180);
            // A section whose loaded area this check cannot measure (neither a rectangle nor a circle) leaves the column out here,
            // named, and adds nothing to the check.
            if (sh.Kind is not ("rectangle" or "circle"))
            {
                otherSections[n] = (shown, sh.Kind);
                continue;
            }
            // The column's own extents in plan: its depth lies along the frame's local 2 and its width along local 3, and the frame
            // turns with the element, so a 400 wide x 800 deep column is 800 on x lying with its depth on x (a vertical member's
            // rotation reads 90° at that). They set the strip the rebar sets are counted in.
            var round = sh.Kind == "circle";
            var (cw, cd) = round ? (sh.Width, sh.Width)
                : (Math.Abs(sh.Depth * Math.Cos(turn)) + Math.Abs(sh.Width * Math.Sin(turn)),
                   Math.Abs(sh.Depth * Math.Sin(turn)) + Math.Abs(sh.Width * Math.Cos(turn)));
            // The rectangle's two side directions (depth on local 2, width on local 3) and its half-size along any plan direction:
            // the edge and corner perimeters of 6.4.2(4) (Figure 6.15) are those of the column's sides, so the sides have to run
            // along the slab's edge and this is the column's width across it.
            var (eDepth, eWidth) = (new Vec2(Math.Cos(turn), Math.Sin(turn)), new Vec2(-Math.Sin(turn), Math.Cos(turn)));
            double HalfExtent(Vec2 u) => round
                ? sh.Width / 2
                : (Math.Abs(sh.Depth * Vec2.Dot(u, eDepth)) + Math.Abs(sh.Width * Vec2.Dot(u, eWidth))) / 2;
            // A side of the rectangle runs along the slab's edge (within a degree): no edge, or an edge at an angle to every face,
            // would leave the loaded area's perimeter u0 of 6.4.5(3) with no face length to take.
            static bool Along(Vec2 u, Vec2 v) => Math.Abs(Vec2.Dot(u, v)) > Math.Cos(Math.PI / 180);
            // The loaded area's perimeter u0 (6.4.2(1)) and how far the control perimeter reaches from the column's axis: a
            // rectangle's 2(w + d) half its longer side out at a face, or half its diagonal out at a corner where the rounded offset
            // goes farthest; a circle's πD its radius out. The farther figure is what an opening can cross.
            var (u0, far) = round
                ? (Math.PI * sh.Width, sh.Width / 2)
                : (2 * (sh.Width + sh.Depth), Math.Sqrt(sh.Width * sh.Width + sh.Depth * sh.Depth) / 2);
            // 6.4.4(1)'s d and the strip its ρl is counted over are found by turns: a set's bars count in a strip 3d wide, and
            // counting them moves d. A set whose region edge meets the strip's edge that way makes the two trade places for ever, so
            // each pass is remembered; a depth seen twice means no settled pair exists, and the shallowest of them is taken, because
            // a shallower d raises vEd faster than vRd,c (vEd ∝ 1/d, vRd,c ∝ d^(-1/3) through ρl = As/(b d)) at a fixed load.
            // A slab no deeper than the project's cover and bar (the cover from the design, 4.4.1, can take it all) has no strip to
            // start from: it starts at the slab's thickness, the most a depth can be, so top bars laid with a smaller cover can still set one.
            var noProjectDepth = t - projectDepth <= 1e-6;
            var d = noProjectDepth ? t : t - projectDepth;
            var laid = ProvidedSlabSteel.TopAt(setsOnSlab, outline, centre, cw, cd, d, rebarCover);
            // A set round the column over a region smaller than 3t either side does not hold the first strip: it is tried again over strips
            // of half, a quarter and an eighth of the thickness, the first where bars are found setting the depth the passes below refine.
            for (var shrink = 2; noProjectDepth && laid.DepthX == null && laid.DepthY == null && shrink <= 8; shrink *= 2)
            {
                d = t / shrink;
                laid = ProvidedSlabSteel.TopAt(setsOnSlab, outline, centre, cw, cd, d, rebarCover);
            }
            var seen = new List<double> { d };
            var unsettled = false;
            for (var pass = 0; pass < 8; pass++)
            {
                var settled = t - ((laid.DepthX ?? projectDepth) + (laid.DepthY ?? projectDepth)) / 2;
                if (settled <= 1e-6) { d = settled; break; }
                if (Math.Abs(settled - d) < 1e-9) break;
                var repeat = seen.Exists(v => Math.Abs(v - settled) < 1e-9);
                seen.Add(settled);
                d = settled;
                laid = ProvidedSlabSteel.TopAt(setsOnSlab, outline, centre, cw, cd, d, rebarCover);
                if (repeat) { unsettled = true; break; }
            }
            if (unsettled && d > 1e-6 && seen.Min() < d)
            {
                d = seen.Min();
                laid = ProvidedSlabSteel.TopAt(setsOnSlab, outline, centre, cw, cd, d, rebarCover);
            }
            // A set at another angle holds at every column, so the surface says it once, whatever this column's check does.
            foreach (var said in laid.Skew) if (!notes.Contains(said)) notes.Add(said);
            // An opening that comes within the control perimeter's far reach cuts it (6.4.2(1), Figure 6.19), which is not worked out
            // here: the column is named rather than checked against a perimeter the opening would shorten.
            if (d > 1e-6 && holes.Any(hole => hole.Count >= 3 && PlanDistance(hole, centre) < far + 2 * d))
            {
                openings.Add(shown);
                continue;
            }
            // A column that beams frame into along two plan directions is not a slab-on-columns case at all, whatever its position
            // on the slab: it is left out here, before the perimeters of an edge or a corner column are read.
            var framed = beamDirs.GetValueOrDefault(n);
            if (framed != null && TwoWays(framed))
            {
                onBeams.Add(shown);
                continue;
            }
            // The bars at this column reach no deeper than the slab is thick: the row stays, not verified, with the depth it was worked
            // from (the laid top bars', else the project's cover and bar), where leaving the column out would drop it from the list.
            if (d <= 1e-6)
            {
                var laidHere = laid.DepthX != null || laid.DepthY != null;
                checks.Add(PunchingRowNotVerified(c, n, shown,
                    $"The slab ({Checks.F(t * 1000, "0.###")} mm) is no deeper than the depth of the top bars at this column ({Checks.F((t - d) * 1000, "0.###")} mm to their axis, "
                    + (laidHere ? "from the top bars laid here and the cover and the bar where none reaches" : $"from the cover and the bar, {Checks.F(c.Cover * 1000, "0.###")} + {Checks.F(c.Bar * 1000, "0.###")} mm")
                    + "), so there is no effective depth to check the punching shear at this column: the row is not verified."));
                continue;
            }
            var forces = list.Select(x => Run.MemberForces(x.Member)).ToList();
            // The slab hands the column below its load less what the column above already brings, both compressions: the piece that
            // goes down from the node counts +, the one that goes up − (one column below alone gives −N at its top end).
            var sign = list.Select(x => p.Nodes[n].Z >= (x.End == 0 ? sp.Frames[x.Member].J : sp.Frames[x.Member].I).At.Z ? 1 : -1).ToList();
            // What the pieces hand the node in each ultimate set (a section's forces are read on its positive face, the part after
            // it acting on the part before, and the pieces stand on either side of the joint, so each is turned into the joint's own
            // action by the sign the reaction VEd takes). A seismic bound's AEd is combined from the pieces' summed modes, never
            // from each piece's own AEd, a magnitude that would cancel what the modes add (and add what they cancel).
            // The moment is given on the column's own axes 2 and 3 — the axes the solver turned by the frame's rotation, so a turned
            // column's moment lands on its own sides too — and a seismic bound's modes are combined there, where they keep their signs.
            var joint = Run.JointActions(list.Select((x, i) => new AnalysisRun.JointEnd(x.Member, x.End, -sign[i])).ToList(), list[Support(n, list)].Member);
            var j = at[n];
            // A region that misses this column's strip is told of here, where the check reaches the column: a top-up set drawn round
            // one interior column says nothing about the edge columns the check leaves out.
            foreach (var missed in laid.Missed)
            {
                var said = $"A top rebar set's region does not cover the column's strip (the column plus 3d either side, 6.4.4(1)), so its bars are not counted at column {shown}: {missed}.";
                if (!notes.Contains(said)) notes.Add(said);
            }
            var (requiredX, requiredY) = (layers[2][j], layers[3][j]);
            // Provided steel replaces the design's need in a direction only where a set reaches the column (6.4.4(1) takes the steel
            // that is there); the other direction keeps the top bars the design needs, at least As,min.
            var (asx, asy) = (laid.X ?? requiredX, laid.Y ?? requiredY);
            // The bottom bars at the column, for 9.4.1(3) and the internal tie of 9.10.2.3: as laid by the bottom sets (B1, B2), or
            // the bottom bars the flexural design needs where no set reaches the column.
            var under = ProvidedSlabSteel.BottomAt(setsOnSlab, outline, centre, cw, cd, d, rebarCover);
            var (barsX, barsY) = BarsThrough(under, cw, cd, c.Bar);
            var (tieXHere, tieYHere) = (under.X ?? layers[0][j], under.Y ?? layers[1][j]);
            if (Math.Min(tieXHere, tieYHere) < Math.Min(tieX, tieY)) (tieX, tieY, tieAt) = (tieXHere, tieYHere, shown);
            // 6.4.2(4), Figure 6.15: at an interior column the basic control perimeter at 2d (u1 = u0 + 4πd) stays inside the slab's
            // outline. Where an edge of the slab cuts it, only the part inside the slab counts: a column at one edge keeps the three
            // sides of its face and two quarter arcs of radius 2d, u1 = c2 + 2c1 + 2πd, at two edges (a corner column) two sides and
            // one arc, u1 = c1 + c2 + πd, and u0 is the face perimeter there, 1.5d up each side at most (6.4.5(3)). β is Figure
            // 6.21N's simplified value for the position, 1.4 at an edge column and 1.5 at a corner one (6.4.3(3)).
            var sides = NearEdges(outline, centre, double.MaxValue);
            // A side cuts the basic control perimeter where the rounded offset of the column by 2d leaves the slab across it: the
            // side's segment, its ends included, comes within 2d of the column's section. The side's supporting line sets the
            // setback the control perimeter is measured from; the segment's nearest point sets the ring's clearance.
            var cutAt = Enumerable.Range(0, sides.Count)
                .Where(i => SectionDistance(outline[sides[i].At], outline[(sides[i].At + 1) % outline.Count], centre, turn, round, sh.Depth, sh.Width) < 2 * d - 1e-9)
                .ToList();
            var cut = cutAt.Select(i => sides[i]).ToList();
            var position = cut.Count == 0 ? "interior" : cut.Count == 1 ? "edge" : "corner";
            var (u1full, u0Here, u1Here) = (u0 + 4 * Math.PI * d, u0, u0 + 4 * Math.PI * d);
            var (c1Here, c2Here) = (0.0, 0.0);
            var (c1Loaded, c2Loaded) = (0.0, 0.0);
            if (position != "interior")
            {
                // The edge and corner perimeters of 6.4.2(4) (Figure 6.15) are the rectangle's own, so a round column keeps out, as
                // does one standing across the slab's edge (part of the loaded area is not in the slab) and one whose faces do not
                // run along the edges it is near. Each is named in the surface's notes with what stops it, rather than passed over.
                var why = round ? "the edge and corner perimeters of 6.4.2(4) (Figure 6.15) are worked out for a rectangular column"
                    : cut.Count > 2 ? "the control perimeter leaves the slab across more than two of its sides, which Figure 6.15 does not cover"
                    : cut.Count >= 2 && Math.Abs(Vec2.Dot(cut[0].Out, cut[1].Out)) > Math.Sin(Math.PI / 180)
                        ? "its two nearest slab edges are not at a right angle, so the corner perimeter of Figure 6.15 does not apply"
                    : cut.Count == 2 && Reentrant(outline, cut[0].At, cut[1].At)
                        ? "the control perimeter is cut at a re-entrant corner of the slab, which Figure 6.15 does not cover"
                    : cut.Any(e => !Along(e.Along, eDepth) && !Along(e.Along, eWidth))
                        ? "its sides do not run along the slab's edge, so the face perimeters of 6.4.2(4) (Figure 6.15) are not worked out"
                    : cut.Any(e => e.Line < HalfExtent(e.Out) - 1e-3)
                        ? "the column stands across the slab's edge, so its loaded area is not wholly in the slab"
                        : null;
                if (why != null)
                {
                    uncovered.Add((shown, why));
                    continue;
                }
                // The side the edge cuts is the column's own only where its face stands on the edge: a column set back by e keeps e
                // more of the slab and one standing a little over the edge less, so the side taken is the distance from the edge to
                // the column's far face, Distance + HalfExtent — the full side, 2 HalfExtent, when it is flush.
                (c1Here, c2Here) = (cut[0].Line + HalfExtent(cut[0].Out),
                    position == "corner" ? cut[1].Line + HalfExtent(cut[1].Out) : 2 * HalfExtent(cut[0].Along));
                // u0 is the loaded area's own perimeter: a column set back from the edge is wholly in the slab, so its loaded area
                // is the whole section, not the setback-inclusive face c1Here/c2Here the control perimeter is measured from.
                (c1Loaded, c2Loaded) = (2 * HalfExtent(cut[0].Out), position == "corner" ? 2 * HalfExtent(cut[1].Out) : 2 * HalfExtent(cut[0].Along));
                var (face, control) = position == "corner"
                    ? ConcreteDesign.CornerPerimeters(c1Here, c2Here, d, c1Loaded, c2Loaded)
                    : ConcreteDesign.EdgePerimeters(c1Here, c2Here, d, c1Loaded, c2Loaded);
                (u0Here, u1Here) = (face, control);
            }
            var (simplified, because) = Transfer(n, columnAt, columnNodes, halfSize, unbraced);
            var u1 = u1full;
            var (worstUtil, worstSet, worstVEd, worstBeta, worstMEd, worstSigmaCp) = (-1.0, -1, 0.0, Beta, 0.0, 0.0);
            // Crushing at u0 (6.4.5(3)) is tracked apart from the worst utilisation: a combination whose resistance floors at
            // zero reads infinite utilisation, and the strict worst-utilisation pick would hide another combination's crushing.
            var worstVEd0Ratio = 0.0;
            for (var si = 0; si < sets.Count && si < joint.Count && si < nodal.Count; si++)
            {
                var vEd = joint[si].N;
                if (vEd <= 0) continue;
                var beta = Beta;
                var moment = 0.0;
                if (!simplified)
                {
                    // The unbalanced moment the slab hands the column in this combination, on the column's axes 2 and 3.
                    var (m2, m3) = (Math.Abs(joint[si].M2), Math.Abs(joint[si].M3));
                    // 6.4.3's c1 is the column's side parallel to the eccentricity: the moment about its axis 2 bends it along axis 3
                    // (its width) and the one about axis 3 along axis 2 (its depth), whatever the column's turn — the bounding extents
                    // cw and cd stay the rebar strip's. One β an axis, and the larger governs a biaxial transfer; each keeps its moment.
                    if (round)
                    {
                        // A round column has no sides to tell the axes apart: eq. 6.42 takes the moment's resultant in plan.
                        moment = Math.Sqrt(m2 * m2 + m3 * m3);
                        beta = ConcreteDesign.BetaCircle(moment, vEd, sh.Width, d);
                    }
                    else
                    {
                        var (beta2, beta3) = (
                            ConcreteDesign.BetaGeneral(ConcreteDesign.MomentK(sh.Width, sh.Depth), m2, vEd, u1, ConcreteDesign.W1Rectangle(sh.Width, sh.Depth, d)),
                            ConcreteDesign.BetaGeneral(ConcreteDesign.MomentK(sh.Depth, sh.Width), m3, vEd, u1, ConcreteDesign.W1Rectangle(sh.Depth, sh.Width, d)));
                        beta = Math.Max(beta2, beta3);
                        moment = beta2 >= beta3 ? m2 : m3;
                    }
                }
                // β at an edge or a corner column is Figure 6.21N's 1.4 or 1.5 whatever the unbalanced moment: 6.4.3(4)-(5)'s general
                // expressions for those positions (β = u1/u1* + k1 (u1/W1) e_par, and u1/u1*) are not worked out here, and the note
                // says so where 6.4.3(3)'s conditions for the simplified values do not hold. The moment above is then not read.
                if (position != "interior") beta = position == "corner" ? 1.5 : 1.4;
                // 6.4.4(1): σcp = (σcy + σcz)/2, the slab's in-plane stress at the column's node, not the clause's full-bay mean (equal for a
                // uniform field; its trace is the same in any plan axes). The shell's
                // Nx, Ny are tension positive in kN/m, so compression reads negative and σcp comes out in MPa, compression positive.
                var f = nodal[si][idx[j]];
                var sigmaCp = -(f.Nx + f.Ny) / (2 * t * 1000);
                var r = ConcreteDesign.PunchingAt(u0Here, u1Here, d, vEd, beta, asx, asy, c, sigmaCp);
                // u0's limit is the other way it fails: the slab crushing at the loaded area.
                var util = Math.Max(r.VEd1 / r.VRdc, r.VEd0 / r.VRdMax);
                if (util > worstUtil) (worstUtil, worstSet, worstVEd, worstBeta, worstMEd, worstSigmaCp) = (util, si, vEd, beta, moment, sigmaCp);
                worstVEd0Ratio = Math.Max(worstVEd0Ratio, r.VEd0 / r.VRdMax);
            }
            if (worstSet < 0) continue;
            var res = ConcreteDesign.PunchingAt(u0Here, u1Here, d, worstVEd, worstBeta, asx, asy, c, worstSigmaCp);
            var need = ConcreteDesign.PunchingAt(u0Here, u1Here, d, worstVEd, worstBeta, requiredX, requiredY, c, worstSigmaCp);
            // 6.4.5: the links themselves and the layout 9.4.3 details them in, or null when vEd at u1 is under vRd,c (or the slab
            // crushes at u0, where no reinforcement helps). The rings take the column's own shape, so at an edge or a corner column
            // they stand where its control perimeter reaches uout.
            var links = position switch
            {
                "edge" => ConcreteDesign.PunchingReinforcementEdge(c1Here, c2Here, d, worstVEd, worstBeta, asx, asy, c, worstSigmaCp, c1Loaded, c2Loaded),
                "corner" => ConcreteDesign.PunchingReinforcementCorner(c1Here, c2Here, d, worstVEd, worstBeta, asx, asy, c, worstSigmaCp, c1Loaded, c2Loaded),
                _ => ConcreteDesign.PunchingReinforcement(u0Here, d, worstVEd, worstBeta, asx, asy, c, worstSigmaCp),
            };
            var source = (laid.X, laid.Y) switch
            {
                (not null, not null) => "the top bars laid on the slab here (its rebar sets)",
                (not null, null) => "the top bars laid on the slab here in x (a rebar set) and the top bars the design needs in y (no set reaches the column in y)",
                (null, not null) => "the top bars laid on the slab here in y (a rebar set) and the top bars the design needs in x (no set reaches the column in x)",
                _ => "the top bars the design needs here (no rebar set reaches the column)",
            };
            // A detail that lays less than the design needs is said here rather than left to the two ratios' arithmetic.
            var short_ = new List<string>();
            if (laid.X is { } px && px < requiredX - 1e-12) short_.Add($"x ({px * 1e4:0.00} against {requiredX * 1e4:0.00} cm²/m)");
            if (laid.Y is { } py && py < requiredY - 1e-12) short_.Add($"y ({py * 1e4:0.00} against {requiredY * 1e4:0.00} cm²/m)");
            // Where d comes from, said beside ρl's own source: the sets' bars both ways, one of them, or the project's settings.
            var dFrom = (laid.DepthX, laid.DepthY) switch
            {
                (not null, not null) => "the top bars laid on the slab in both directions",
                (not null, null) => "the top bars laid in x, and the project's cover and bar in y (no top set reaches the column that way)",
                (null, not null) => "the top bars laid in y, and the project's cover and bar in x (no top set reaches the column that way)",
                _ => "the project's cover and bar (no top set reaches the column)",
            };
            // The outermost ring is the rounded offset of the column: every face and every corner stands Last out from the
            // column's own, so toward any direction u it reaches the column's half extent there plus Last. At an edge or a corner
            // column the sides it opens onto (the cut) are where the layout is drawn to stop, so only the other sides are asked.
            // A chamfer or any other side is asked like the rest.
            double RingToward(Vec2 u, double last) => HalfExtent(u) + last;
            (double Distance, double Need)? over = null;
            if (links is { } l0)
                for (var i = 0; i < sides.Count; i++)
                {
                    if (cutAt.Contains(i)) continue;
                    var reaches = RingToward(sides[i].Out, l0.Last);
                    if (reaches > sides[i].Distance - 1e-9 && (over is not { } was || reaches - sides[i].Distance > was.Need - was.Distance))
                        over = (sides[i].Distance, reaches);
                }
            var crushes = worstVEd0Ratio > 1 + 1e-9;
            var note = (res.VEd0 > res.VRdMax
                    ? "vEd at u0 is over vRd,max: the slab crushes at the loaded area, where no punching shear reinforcement helps"
                    : (links != null ? "Punching shear reinforcement is required" : "No punching shear reinforcement required")
                      + (crushes ? "; in another combination vEd at u0 is over vRd,max: the slab crushes at the loaded area" : ""))
                + ". " + (position != "interior"
                    ? $"β = {(position == "corner" ? 1.5 : 1.4):0.00}, Figure 6.21N's simplified value for {(position == "corner" ? "a corner" : "an edge")} column"
                      + (simplified
                          ? $", its 6.4.3 conditions met: {because}."
                          : $" (6.4.3(3)'s conditions for the simplified values do not hold — {because} — and 6.4.3(4)-(5)'s general expressions for an edge or a corner column are not worked out, so the check is not verified here).")
                    : simplified
                    ? $"β = 1.15, the simplified interior column (Figure 6.21N), its 6.4.3 conditions met: {because}."
                    : round
                        ? $"β = {Checks.F(worstBeta, "0.00")} by 6.4.3's expression for a round column, 1 + 0.6π e/(D + 4d) with e = MEd/VEd (eq. 6.42; MEd {Checks.F(worstMEd, "0.#")} kN·m, VEd {Checks.F(worstVEd, "0.#")} kN): {because}."
                        : $"β = {Checks.F(worstBeta, "0.00")} by 6.4.3's general expression, 1 + k (MEd/VEd)(u1/W1) from the column's unbalanced moment (MEd {Checks.F(worstMEd, "0.#")} kN·m, VEd {Checks.F(worstVEd, "0.#")} kN): {because}.")
                + $" σcp = {worstSigmaCp:0.###} MPa from the slab's membrane forces (6.4.4(1), compression positive); ρl from {source}; d = {d:0.###} m from {dFrom}. "
                + (unsettled ? "The depth and the strip its bars are counted in alternate as a set's region edge meets the strip's edge, so the shallowest depth the passes reached is taken, on the safe side. " : "")
                + (round ? $"The loaded area is the column's circle of Ø{sh.Width:0.###} m: u0 = πD, u1 = u0 + 4πd. " : "")
                + (position == "edge"
                    ? $"The column stands at the slab's edge: u0 = min(2c1 + c2, c2 + 3d) = {u0Here:0.####} m (6.4.5(3)) and the basic control perimeter u1 = c2 + 2c1 + 2πd = {u1Here:0.####} m (6.4.2(4), Figure 6.15), against the interior column's u1 = {u1full:0.####} m, c1 = {c1Here:0.###} m across the edge and c2 = {c2Here:0.###} m along it. "
                    : position == "corner"
                        ? $"The column stands at a corner of the slab: u0 = min(c1 + c2, 3d) = {u0Here:0.####} m (6.4.5(3)) and the basic control perimeter u1 = c1 + c2 + πd = {u1Here:0.####} m (6.4.2(4), Figure 6.15), against the interior column's u1 = {u1full:0.####} m, c1 = {c1Here:0.###} m and c2 = {c2Here:0.###} m its two sides. "
                        : "")
                + (short_.Count > 0 ? $"The bars laid are below the design's need in {string.Join(" and ", short_)}: ρl takes the bars that are there. " : "")
                + Links(links)
                + (barsX is { } bx && bx < 2 - 1e-9 || barsY is { } by && by < 2 - 1e-9
                    ? $"9.4.1(3) asks two bottom bars each way through an internal column; the bottom sets here give {Under(barsX!.Value, barsY!.Value)} bars of Ø{c.Bar * 1000:0} mm. "
                    : "")
                + (barsX is null || barsY is null
                    ? $"9.4.1(3) asks two bottom bars each way through an internal column; no bottom rebar set reaches the column in {(barsX is null ? "x" : "y")}, so the check reads none. "
                    : "")
                + (links != null && t < 0.2 - 1e-9 ? "A slab under 200 mm deep takes no shear reinforcement (9.3.2(1)). " : "")
                + (over is { } ov
                    ? $"The outermost perimeter of links reaches {ov.Need:0.00} m from the column's centre toward a slab side, past that side at {ov.Distance:0.00} m: the layout does not fit in this slab. "
                    : "")
                + "Not checked: column capitals and drop panels, the links as laid (this check designs them), bent-up bars and stud rails (6.4.5, 9.4.3, 9.4.1(3))."
                + (framed != null ? " Beams frame into the column along one direction only: checked as a flat slab with the column's whole reaction, the beams' shear included (on the safe side)." : "");
            var values = new List<Shown>
            {
                new("VEd", worstVEd, "kN"), new("β", worstBeta, ""), new("σcp", worstSigmaCp, "MPa"), new("u0", res.U0, "m"), new("u1", res.U1, "m"), new("d", d, "m"), new("k", res.K, ""),
                new("ρl", res.RhoL * 100, "%"), new("ρl (required steel)", need.RhoL * 100, "%"),
                new("vEd,u0", res.VEd0, "kN/m²"), new("vEd,u1", res.VEd1, "kN/m²"), new("vRd,c", res.VRdc, "kN/m²"), new("vRd,max", res.VRdMax, "kN/m²"),
            };
            // The moment that set β, shown only where it did: with the simplified value it is not read.
            if (position == "interior" && !simplified) values.Insert(2, new Shown("MEd", worstMEd, "kN·m"));
            if (position != "interior") values.Insert(5, new Shown("u1 (interior)", u1full, "m"));
            if (links is { } lk)
                values.AddRange([
                    new("uout", lk.Uout, "m"), new("fywd,ef", lk.FywdEf, "MPa"), new("sr", lk.Sr, "m"), new("Asw", lk.Asw * 1e4, "cm²"),
                    new("Asw,min", lk.AswMin * 1e4, "cm²"), new("perimeters", lk.Perimeters, ""), new("outermost", lk.Last, "m"), new("vRd,cs", lk.VRdcs, "kN/m²"),
                ]);
            // The utilisation: vEd at the loaded area over vRd,max, which no reinforcement changes (6.4.5(3)), and, with no links
            // needed, vEd at u1 over vRd,c (6.4.4(1)). Where the links are designed they carry all that is over the concrete, so the
            // slab reads as what its concrete takes; a slab that crushes, is too thin, or whose layout does not fit still fails.
            var limit = Math.Max(worstVEd0Ratio, links is null ? Math.Max(res.VEd0 / res.VRdMax, res.VEd1 / res.VRdc) : res.VEd0 / res.VRdMax);
            // An edge or a corner column keeps Figure 6.21N's simplified β only where 6.4.3(3) holds; where it does not, the check
            // is not verified: 6.4.3(4)-(5)'s general expressions for those positions are not worked out here, so nothing shows
            // the fixed β is the right one.
            var located = position == "interior" || simplified;
            var fits = located && (links is not { } l2 || (t >= 0.2 - 1e-9 && over == null));
            checks.Add(new Check($"concrete.punching:{p.NodeIds[n]}", $"Punching shear (column {shown})", $"{c.Ndp.Norm} 6.4", limit,
                values, note, fits)
            { Combination = sets[worstSet].Key, CombinationName = sets[worstSet].Name });
        }
        // 9.10.2.3's internal ties at each floor and roof, in two directions at right angles: the bottom bars through the columns
        // are what carries them (9.10.1(5) counts reinforcement provided for other purposes), at their characteristic strength
        // (9.10.1(4)). One check for the slab, at the column where they are thinnest.
        if (tieAt.Length > 0 && Math.Min(tieX, tieY) < double.MaxValue)
        {
            // c.Fyk is N/m² and the steel is kN per metre of width (m²/m times kN/m²).
            var fyk = c.Fyk / 1000;
            var (fx, fy) = (tieX * fyk, tieY * fyk);
            var res = Math.Min(fx, fy);
            checks.Add(new Check("concrete.ties", "Ties at the columns", $"{c.Ndp.Norm} 9.10.2.3", res > 1e-9 ? c.Ndp.FtieInt / res : 99,
                [new("Ftie,int", c.Ndp.FtieInt, "kN/m"), new("asx bottom", tieX * 1e4, "cm²/m"), new("asy bottom", tieY * 1e4, "cm²/m"), new("fyk", fyk / 1000, "MPa")],
                $"The internal ties at this floor, {c.Ndp.FtieInt:0.#} kN/m in each direction (9.10.2.3(3), the recommended value), in the bottom bars through column {tieAt} at their characteristic strength (9.10.1(4), (5)); the least steel of the checked columns governs. Not checked: the peripheral tie of 9.10.2.2, the horizontal ties of edge and corner columns (9.10.2.4) and the vertical ties of 9.10.2.5, and the ties' continuity and anchorage at the slab's perimeter (9.10.3)."));
        }
        if (uncovered.Count > 0)
            notes.Add($"Punching (6.4) is not checked at {uncovered.Count} {(uncovered.Count == 1 ? "column" : "columns")} the edge or corner control perimeter of 6.4.2(4) (Figure 6.15) does not reach: {string.Join("; ", uncovered.Distinct().Select(x => $"{x.Name} ({x.Why})"))}.");
        if (openings.Count > 0)
            notes.Add($"Punching (6.4) is not checked at {openings.Count} {(openings.Count == 1 ? "column" : "columns")} ({string.Join(", ", openings.Distinct())}): an opening in the slab comes within 2d of it, so its control perimeter is shortened (6.4.2(1), Figure 6.19), which this check does not work out.");
        if (otherSections.Count > 0)
            notes.Add($"Punching (6.4) is not checked at {otherSections.Count} {(otherSections.Count == 1 ? "column" : "columns")} whose section is neither a rectangle nor a circle ({string.Join(", ", otherSections.Values.Select(x => $"{x.Name} ({x.Kind})").Distinct())}): the loaded area's perimeter u0 and the control perimeter u1 at 2d (6.4.2(1)) are worked out for those two sections only.");
        if (onBeams.Count > 0)
            notes.Add($"Punching (6.4) is not checked at {onBeams.Count} {(onBeams.Count == 1 ? "column" : "columns")} ({string.Join(", ", onBeams.Distinct())}): beams frame into the column, so the slab is not a flat slab there (EN 1992-1-1 6.4 is for slabs on columns); the beams carry its load to the column and are checked for it.");
    }

    /// <summary>
    /// The links 6.4.5 designs as a sentence for the check's note: how many perimeters of legs, where they start and end, the area
    /// of one perimeter, the least area of one leg (9.4.3(2)) and the spacings 9.4.3(1) allows round a perimeter. Empty when the
    /// slab needs none.
    /// </summary>
    static string Links(ConcreteDesign.PunchingLinks? links) => links is not { } l ? "" : $"{l.Perimeters} perimeters of vertical links, the first {l.First:0.000} m from the column's face and one every {l.Sr:0.000} m at most, the outermost {l.Last:0.000} m (kd inside uout, 6.4.5(4)): {l.Asw * 1e4:0.0} cm² of legs a perimeter, no leg under {l.AswMin * 1e4:0.00} cm² (fywd,ef {l.FywdEf:0} MPa), legs no more than {l.StInner:0.000} m apart round a perimeter inside u1 and {l.StOuter:0.000} m outside (9.4.3(1)). ";

    /// <summary>
    /// How many bottom bars pass through the column in each direction, from the bars per metre a bottom set lays there times the
    /// column's width or depth over one bar of the project's own diameter: a count from an area, since the reader takes the sets'
    /// area and not their bar positions. Null in a direction no set reaches, where there are no bars to count — the design's need
    /// is an area, and 9.4.1(3) is about the bars a detailer lays.
    /// </summary>
    static (double? X, double? Y) BarsThrough(ProvidedSlabSteel.Outcome under, double cw, double cd, double bar)
    {
        var one = Math.Max(1e-12, Math.PI * bar * bar / 4);
        return (under.X is { } x ? x * cw / one : null, under.Y is { } y ? y * cd / one : null);
    }

    /// <summary>The bottom bars through the column as the note says them: how many each way of the project's diameter.</summary>
    static string Under(double barsX, double barsY) => $"{barsX:0.0} in x and {barsY:0.0} in y";

    /// <summary>The simplified moment-transfer factor of an interior column (Figure 6.21N): β = 1.15, where 6.4.3's conditions hold.</summary>
    const double Beta = 1.15;

    /// <summary>
    /// The slab's sides within <paramref name="reach"/> (m) of a plan point, one entry a side: its segment's distance from the
    /// point (m) for the ring's clearance, its supporting line's distance from the point (m) for the setback the edge or corner
    /// control perimeter is measured from, its unit direction, its outward normal — the normal no edge direction can tell (two edges of
    /// one corner point different ways), so it is the side the point is not on — and the side's starting vertex in the outline.
    /// Pieces of one straight side differ by a hair at a shared corner and are kept once; two parallel sides on opposite sides of
    /// the point are two sides, not one, and so is a chamfer.
    /// </summary>
    static List<(double Distance, double Line, Vec2 Along, Vec2 Out, int At)> NearEdges(IReadOnlyList<Vec2> ring, Vec2 p, double reach)
    {
        // Pieces of one straight side are collinear to within a hair at a shared corner; a chamfer is another side and stays its own.
        const double Collinear = 1e-3;
        var found = new List<(double Distance, double Line, Vec2 Along, Vec2 Out, int At)>();
        for (var i = 0; i < ring.Count; i++)
        {
            var (a, ab) = (ring[i], ring[(i + 1) % ring.Count] - ring[i]);
            var l2 = Vec2.Dot(ab, ab);
            if (l2 < 1e-18) continue;
            var t = Math.Clamp(Vec2.Dot(p - a, ab) / l2, 0, 1);
            var distance = (p - (a + ab * t)).Length;
            if (distance >= reach) continue;
            var along = ab.Normalized();
            if (along.Y < -1e-12 || (Math.Abs(along.Y) <= 1e-12 && along.X < 0)) along = -along;
            // Which way is out is the side the column is not on: at an edge through the column's own centre neither reads, and such
            // a column is left out before its perimeters are read.
            var n = along.Perp;
            if (Vec2.Dot(n, p - a) > 0) n = -n;
            var line = Math.Abs(Vec2.Dot(p - a, n));
            var at = found.FindIndex(e => Math.Abs(Vec2.Cross(e.Along, along)) < Math.Sin(Collinear)
                && Vec2.Dot(e.Along, along) > 0 && Vec2.Dot(e.Out, n) > 0);
            if (at < 0) found.Add((distance, line, along, n, i));
            else if (distance < found[at].Distance) found[at] = (distance, line, along, n, i);
        }
        return found;
    }

    /// <summary>
    /// The plan distance (m) from the slab side a→b to the column's section at <paramref name="centre"/>: its rectangle (the
    /// depth along the frame's <paramref name="turn"/>, the width across it) or its circle of diameter <paramref name="width"/>.
    /// The side is a finite segment, so a control perimeter crossing the slab outline at a re-entrant corner shows up in the
    /// distance to the corner, which a supporting line at the centre's side would miss.
    /// </summary>
    static double SectionDistance(Vec2 a, Vec2 b, Vec2 centre, double turn, bool round, double depth, double width)
    {
        var (e1, e2) = (new Vec2(Math.Cos(turn), Math.Sin(turn)), new Vec2(-Math.Sin(turn), Math.Cos(turn)));
        double At(double t)
        {
            var q = a + (b - a) * t - centre;
            if (round) return Math.Max(0, q.Length - width / 2);
            var (u, v) = (Math.Abs(Vec2.Dot(q, e1)) - depth / 2, Math.Abs(Vec2.Dot(q, e2)) - width / 2);
            return Math.Sqrt(Math.Max(0, u) * Math.Max(0, u) + Math.Max(0, v) * Math.Max(0, v));
        }
        // The distance from a point of the segment to the convex section is convex in t, so narrowing to thirds finds its least.
        var (lo, hi) = (0.0, 1.0);
        for (var k = 0; k < 80; k++)
        {
            var (m1, m2) = (lo + (hi - lo) / 3, hi - (hi - lo) / 3);
            if (At(m1) < At(m2)) hi = m2; else lo = m1;
        }
        return At((lo + hi) / 2);
    }

    /// <summary>
    /// Whether the two slab sides starting at vertices <paramref name="a"/> and <paramref name="b"/> of the outline meet at a
    /// re-entrant corner of the slab: the turn there goes the other way from the outline's own winding (a counter-clockwise
    /// outline turns right into a notch). Two sides that do not share a vertex, or meet at a corner of the slab, are false.
    /// </summary>
    static bool Reentrant(IReadOnlyList<Vec2> ring, int a, int b)
    {
        var n = ring.Count;
        var v = (a + 1) % n == b ? (a + 1) % n : (b + 1) % n == a ? (b + 1) % n : -1;
        if (v < 0) return false;
        var area = 0.0;
        for (var i = 0; i < n; i++) area += Vec2.Cross(ring[i], ring[(i + 1) % n]);
        var turn = Vec2.Cross(ring[v] - ring[(v - 1 + n) % n], ring[(v + 1) % n] - ring[v]);
        return area * turn < 0;
    }

    /// <summary>
    /// Whether the simplified β of Figure 6.21N may be used at the column of node <paramref name="n"/>, and what decides it
    /// (6.4.3): the lateral stability must not depend on frame action between the slabs and the columns, and the adjacent spans
    /// must not differ by more than 25%. The first is read from the model's bracing (<paramref name="unbraced"/>: the plan
    /// directions with no wall and no diagonal bar in them, as the sway note reads them); the second from the distance along each
    /// plan axis to the nearest other column of this slab on its own line either side (<paramref name="halfSize"/>: a column whose
    /// centre stands further off that line than the two columns' halves let them touch is another line's, not this span's), its
    /// spans there. A side with no column on the line leaves the spans untested, which keeps the general β: the safe side.
    /// </summary>
    static (bool Simplified, string Because) Transfer(int n, Dictionary<int, Vec2> columnAt, List<int> columnNodes, Dictionary<int, double> halfSize, List<string> unbraced)
    {
        var reasons = new List<string>();
        if (unbraced.Count > 0)
            reasons.Add($"the model has no wall or bracing along {string.Join(" or ", unbraced.Select(x => x.ToLowerInvariant()))}, so its lateral stability rests on the slabs and columns' frames");
        var centre = columnAt[n];
        foreach (var (axis, alongX) in new[] { ("x", true), ("y", false) })
        {
            var (before, after) = (double.MaxValue, double.MaxValue);
            foreach (var k in columnNodes)
            {
                if (k == n) continue;
                var a = columnAt[k];
                var off = alongX ? Math.Abs(a.Y - centre.Y) : Math.Abs(a.X - centre.X);
                if (off > halfSize[n] + halfSize[k] + 0.05) continue;
                var d = alongX ? a.X - centre.X : a.Y - centre.Y;
                if (d < -1e-6) before = Math.Min(before, -d);
                else if (d > 1e-6) after = Math.Min(after, d);
            }
            if (before == double.MaxValue || after == double.MaxValue)
            {
                reasons.Add($"there is no other column of the slab on {(before == double.MaxValue ? "one" : "the other")} side of it along {axis} on the same line to compare the adjacent spans with");
                continue;
            }
            if (Math.Abs(after - before) > 0.25 * Math.Max(after, before))
                reasons.Add($"the adjacent spans differ by more than 25% along {axis} ({Checks.F(before, "0.00")} m and {Checks.F(after, "0.00")} m)");
        }
        return reasons.Count == 0
            ? (true, "the adjacent spans are within 25% either way and a wall or bracing works along both plan directions anywhere in the model")
            : (false, string.Join("; ", reasons));
    }

    /// <summary>The distance (m) from a plan point to a ring's edges.</summary>
    static double PlanDistance(IReadOnlyList<Vec2> ring, Vec2 p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < ring.Count; i++)
        {
            var (a, ab) = (ring[i], ring[(i + 1) % ring.Count] - ring[i]);
            var l2 = Vec2.Dot(ab, ab);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / l2, 0, 1);
            best = Math.Min(best, (p - (a + ab * t)).Length);
        }
        return best;
    }

    // ------------------------------------------------------------ footings

    /// <summary>
    /// The pad and strip footings of the analytical model (EN 1992-1-1 9.8.2, <see cref="FootingDesign"/>): each takes the
    /// reactions of the nodes it holds in the ultimate combinations as its soil pressure. A footing on piles or springs, of a
    /// material without fck, or under ACI 318 (not in this stage) is left out with a note saying why; one under a wall held as a line support (S1) stays, not verified.
    /// </summary>
    void CheckFootings(IModelView m, JsonObject? project)
    {
        // The footings the nodes stand in first, then those no node stands in (a pad away from every column), which the loop below names as holding none of the model.
        var supports = Run.Problem.Model.Nodes.Select(n => n.Support).OfType<AnalyticalSupport>().Concat(Run.Problem.Model.GroundSupports)
            .Where(s => s.ForFrame == null && (s.Footing != null || s.FootingLeftOut != null)).Distinct().ToList();
        if (supports.Count == 0) return;
        if (DesignStandards.ConcreteOf(project).Key == DesignStandards.Aci318)
        {
            Notes.Add("Footings: ACI 318-25's (Chapter 13) are not in this stage: not verified.");
            return;
        }
        var cv = Values(m, project);
        var left = new List<string>();
        foreach (var s in supports)
        {
            if (s.Footing is not { } f) { left.Add($"{s.Name} ({s.FootingLeftOut})"); continue; }
            if (MaterialOf(m, f.MaterialId) is not { } mm || mm.Mat.Kind != "concrete") { left.Add($"{s.Name} (not concrete)"); continue; }
            if (mm.Mat.Fc is not { } fc) { left.Add($"{s.Name} (no fck: {mm.Mat.Name})"); continue; }
            if (s.Piles is { Count: > 0 } || s.PilesWithoutSpring) { left.Add($"{s.Name} (on piles)"); continue; }
            if (SupportSettings.Of(m.Get(s.SourceId)) != null) { left.Add($"{s.Name} (on springs)"); continue; }
            var sets = Run.UlsReactions(s);
            if (sets.Count == 0) { left.Add($"{s.Name} (holds none of the model)"); continue; }
            var r = FootingDesign.Check(f, FootingDesign.Loads(s, sets), cv with { Fck = fc.Value });
            // A wall analysed as in S1 is a line support whose own weight goes straight to it, outside the solver's loads: the reactions are short of it.
            if (Run.Problem.HoldsLineWall(s))
                r.Checks.Add(new Check("footing.wall", "Footing: the wall's weight", $"{cv.Ndp.Norm} 9.8.2", 0, [],
                    "The footing stands under a wall that the analysis holds as a line support (not a shell): the wall's own weight goes straight to it and is not in the reactions, so the soil's pressure is short of it: not verified. Analyse the walls as shells (analysis.setOptions shells) to check this footing.", false));
            Footings.Add(new FootingChecked(s.SourceId, s.Name, f.Kind, Spatial.StoreyOf(m, s.SourceId)?.Id, f.Length, f.Width, f.Height, r.Checks, r.As, r.Bars));
        }
        // Footings of one kind repeat under every column: one entry with the count, not the same words four times.
        var names = left.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key).ToList();
        if (left.Count > 0)
            Notes.Add($"Footings not checked: {string.Join(", ", names.Take(8))}{(names.Count > 8 ? "…" : "")}. A footing is checked when its concrete has a compressive strength (Manage → Materials → Data, or a class in its name) and it stands on the ground without piles or springs, whose pressure is theirs.");
        if (Footings.Count > 0)
            Notes.Add("Footings: the bottom steel and its anchorage by EN 1992-1-1 9.8.2 (a stepped pad by its lowest step), from the reactions as the soil pressure, indicative; the soil's bearing capacity (EN 1997), the footing's shear and punching (6.2, 6.4) and its top steel are not checked.");
    }

    // ------------------------------------------------------------ JSON

    static JsonObject Gov(Check? c) => c == null ? new JsonObject() : new JsonObject
    {
        ["key"] = c.Key, ["name"] = c.Name, ["clause"] = c.Clause, ["combination"] = c.Combination, ["combinationName"] = c.CombinationName, ["utilisation"] = double.IsFinite(c.Utilisation) ? Math.Round(c.Utilisation, 4) : 999,
    };

    static JsonArray Strings(IEnumerable<string> xs) => new(xs.Select(x => (JsonNode)x).ToArray());

    public JsonObject ChecksJson(string? material, string? storeyId)
    {
        var o = new JsonObject { ["ok"] = Ok, ["indicative"] = true, ["ms"] = Math.Round(Ms, 1), ["standards"] = StandardsJson() };
        bool Takes(string mat, string? storey) => (material == null || material == mat) && (storeyId == null || storeyId == storey);
        o["members"] = new JsonArray(Members.Where(x => Takes(x.Material, x.StoreyId)).Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Id, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["material"] = x.Material, ["grade"] = x.Grade, ["kind"] = x.Kind, ["storeyId"] = x.StoreyId,
            ["utilisation"] = Math.Round(x.Utilisation, 4), ["ok"] = x.Utilisation <= 1 + 1e-9, ["done"] = x.Governing is { Done: true }, ["governing"] = Gov(x.Governing),
            ["lengths"] = LengthsJson(x.Lengths), ["standard"] = x.Standard,
        }).ToArray());
        o["surfaces"] = new JsonArray(Surfaces.Where(x => Takes(x.Material, x.StoreyId)).Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Group, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["kind"] = x.Kind, ["material"] = x.Material, ["storeyId"] = x.StoreyId,
            ["utilisation"] = double.IsFinite(x.Utilisation) ? Math.Round(x.Utilisation, 4) : 999, ["ok"] = x.Done && x.Utilisation <= 1 + 1e-9, ["done"] = x.Done, ["governing"] = Gov(x.Governing),
            ["reinforcement"] = x.Designed ? new JsonObject(SurfaceDesign.LayerNames.Select((n, i) => KeyValuePair.Create(n, (JsonNode?)Math.Round((x.Layers[i].Length > 0 ? x.Layers[i].Max() : 0) * 1e4, 3)))) : null,
        }).ToArray());
        o["walls"] = new JsonArray(Walls.Where(x => WallChecked(x.Material) && Takes(x.Material, x.StoreyId)).Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Group, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["material"] = x.Material, ["storeyId"] = x.StoreyId,
            ["utilisation"] = Math.Round(x.Utilisation, 4), ["ok"] = x.Utilisation <= 1 + 1e-9, ["governing"] = Gov(x.Governing),
        }).ToArray());
        o["footings"] = new JsonArray(Footings.Where(x => Takes("concrete", x.StoreyId)).Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.SourceId, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["material"] = "concrete", ["kind"] = x.Kind, ["storeyId"] = x.StoreyId,
            ["utilisation"] = Math.Round(x.Utilisation, 4), ["ok"] = x.Done && x.Utilisation <= 1 + 1e-9, ["done"] = x.Done, ["governing"] = Gov(x.Governing),
        }).ToArray());
        // A verdict on the whole building, so no storey filters it.
        o["globalSecondOrder"] = new JsonArray(_secondOrder.Where(_ => material is null or "concrete").Select(r =>
        {
            var row = r.Check.ToJson();
            row["direction"] = r.Direction;
            return (JsonNode)row;
        }).ToArray());
        // The notices of the modules whose walls are listed (an experimental module's), for every table and colouring to show.
        o["notices"] = Strings(_checkers.Values.Where(c => c.Notice != null && Walls.Any(w => w.Material == c.Kind)).Select(c => c.Notice!));
        o["bestPracticeRules"] = BestPracticeRules.Count;
        o["bestPracticeScope"] = new JsonArray(BestPracticeScope.Select(x => (JsonNode)new JsonObject
        {
            ["key"] = x.Key, ["name"] = x.Name, ["measured"] = x.Measured, ["notMeasured"] = x.NotMeasured,
        }).ToArray());
        o["bestPractices"] = new JsonArray(BestPractices.Select(x => (JsonNode)new JsonObject
        {
            ["key"] = x.Key, ["name"] = x.Label, ["source"] = x.Source, ["elementId"] = x.ElementId, ["elementName"] = x.ElementName,
            ["value"] = x.Value is { } v ? Math.Round(v, 4) : null, ["limit"] = x.Limit, ["ok"] = x.Ok, ["notMeasured"] = x.NotMeasured,
            ["combination"] = x.Combination, ["combinationName"] = x.CombinationName,
        }).ToArray());
        o["notes"] = Strings(Notes);
        return o;
    }

    /// <summary>The standards the run took, by material: {concrete, steel}, each {key, label, edition, checks, notChecked}.</summary>
    public JsonObject StandardsJson() => new() { ["concrete"] = ConcreteStandard.ToJson(), ["steel"] = SteelStandard.ToJson() };

    public DesignStandard ConcreteStandard { get; private set; } = DesignStandards.Ec2Standard;
    public DesignStandard SteelStandard { get; private set; } = DesignStandards.Ec3Standard;

    /// <summary>One element's checks in detail: each piece's (or surface's, or wall's) checks with their values.</summary>
    public JsonObject CheckJson(string id)
    {
        var ms = Members.Where(x => x.Id == id || x.SourceId == id).ToList();
        var ss = Surfaces.Where(x => x.Group == id || x.SourceId == id).ToList();
        var ws = Walls.Where(x => x.Group == id || x.SourceId == id).ToList();
        var fs = Footings.Where(x => x.SourceId == id).ToList();
        if (ms.Count == 0 && ss.Count == 0 && ws.Count == 0 && fs.Count == 0) throw new CommandException("That element is not checked (not a bar, slab, wall or footing of the analysis, or of a material without rules).");
        return new JsonObject
        {
            ["id"] = id, ["indicative"] = true,
            ["members"] = new JsonArray(ms.Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.Id, ["name"] = x.Name, ["material"] = x.Material, ["grade"] = x.Grade, ["kind"] = x.Kind, ["utilisation"] = Math.Round(x.Utilisation, 4), ["done"] = x.Governing is { Done: true }, ["governing"] = Gov(x.Governing),
                ["standard"] = x.Standard, ["checks"] = new JsonArray(x.Checks.Select(c => (JsonNode)c.ToJson()).ToArray()), ["notes"] = Strings(x.Notes),
                ["reinforcement"] = x.Need is null ? null : NeedJson(x), ["lengths"] = LengthsJson(x.Lengths),
            }).ToArray()),
            ["surfaces"] = new JsonArray(ss.Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.Group, ["name"] = x.Name, ["kind"] = x.Kind, ["utilisation"] = double.IsFinite(x.Utilisation) ? Math.Round(x.Utilisation, 4) : 999,
                ["ok"] = x.Done && x.Utilisation <= 1 + 1e-9, ["done"] = x.Done, ["governing"] = Gov(x.Governing),
                ["checks"] = new JsonArray(x.Checks.Select(c => (JsonNode)c.ToJson()).ToArray()), ["notes"] = Strings(x.Notes),
                ["frames"] = x.Frames == null ? null : FramesJson(x.Frames),
            }).ToArray()),
            ["walls"] = new JsonArray(ws.Select(x => (JsonNode)WallJson(x, true)).ToArray()),
            ["footings"] = new JsonArray(fs.Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.SourceId, ["name"] = x.Name, ["material"] = "concrete", ["kind"] = x.Kind, ["utilisation"] = Math.Round(x.Utilisation, 4), ["ok"] = x.Done && x.Utilisation <= 1 + 1e-9, ["done"] = x.Done, ["governing"] = Gov(x.Governing),
                ["length"] = Math.Round(x.Length, 3), ["width"] = Math.Round(x.Width, 3), ["height"] = Math.Round(x.Height, 3),
                ["checks"] = new JsonArray(x.Checks.Select(c => (JsonNode)c.ToJson()).ToArray()),
                ["reinforcement"] = new JsonObject { ["asL"] = Math.Round(x.As[0] * 1e4, 3), ["asB"] = Math.Round(x.As[1] * 1e4, 3), ["barsL"] = x.Bars[0], ["barsB"] = x.Bars[1], ["unit"] = x.Kind == "strip" ? "cm²/m (bars: whole bars of the project's diameter, per metre of the strip)" : "cm² (bars: whole bars of the project's diameter)" },
            }).ToArray()),
        };
    }

    /// <summary>
    /// A flat slab's virtual frames: {p (kN/m²), combination, combinationName, spanish, walls, unevenSpans, reason, frames: [{axis,
    /// line, lines, width, spans, sections: [{kind: exterior | interior | span, support, total (kN·m), column, middle: {width (m),
    /// m (kN·m/m), as (cm²/m)}, concentrated (cm²/m), halfWidth (m), limit, over (kN·m)}]}]}.
    /// </summary>
    static JsonObject FramesJson(FlatSlabResult f)
    {
        static double R(double v) => Math.Round(v, 3);
        static JsonObject Strip(FlatSlabStrip s) => new() { ["width"] = R(s.Width), ["m"] = R(s.M), ["as"] = R(s.As * 1e4) };
        return new JsonObject
        {
            ["p"] = R(f.P), ["combination"] = f.Combination, ["combinationName"] = f.CombinationName, ["spanish"] = f.Spanish, ["walls"] = f.Walls,
            ["unevenSpans"] = f.UnevenSpans, ["reason"] = f.Reason,
            ["frames"] = new JsonArray(f.Frames.Select(x => (JsonNode)new JsonObject
            {
                ["axis"] = x.Axis, ["line"] = x.Line, ["lines"] = x.Lines, ["width"] = R(x.Width), ["spans"] = new JsonArray(x.Spans.Select(l => (JsonNode)R(l)).ToArray()),
                ["sections"] = new JsonArray(x.Sections.Select(s => (JsonNode)new JsonObject
                {
                    ["kind"] = s.Kind == FrameMoment.Span ? "span" : s.Kind == FrameMoment.ExteriorSupport ? "exterior" : "interior", ["support"] = s.Support, ["total"] = R(s.Total),
                    ["column"] = Strip(s.Column), ["middle"] = Strip(s.Middle), ["concentrated"] = s.Concentrated is { } a ? R(a * 1e4) : null,
                    ["halfWidth"] = s.ConcentratedHalf is { } h ? R(h) : null, ["limit"] = s.Limit is { } t ? R(t) : null, ["over"] = s.Over is { } o ? R(o) : null,
                }).ToArray()),
            }).ToArray()),
        };
    }

    /// <summary>
    /// A member's buckling lengths (§14.24): {fromAlpha, informative, combination, combinationName, y, z}, each axis {used,
    /// source: given | k | restraints | alpha, how, kL, alpha (the αcr length), alphaCr, mode}.
    /// </summary>
    static JsonObject? LengthsJson(LengthsInfo? x)
    {
        if (x == null) return null;
        static double? R3(double? v) => v is { } d && double.IsFinite(d) ? Math.Round(d, 3) : null;
        JsonObject Axis(double kL, string how, UsedLength? u) => u == null
            ? new JsonObject { ["used"] = R3(kL), ["source"] = how == "given" ? "given" : "k", ["how"] = how, ["kL"] = R3(kL) }
            : new JsonObject
            {
                ["used"] = R3(u.Lcr), ["source"] = u.Source, ["how"] = u.How, ["kL"] = R3(kL), ["alpha"] = R3(u.FromAlpha), ["alphaCr"] = R3(u.Alpha), ["mode"] = u.Mode,
            };
        return new JsonObject
        {
            ["fromAlpha"] = x.FromAlpha, ["informative"] = x.Informative, ["combination"] = x.Combination, ["combinationName"] = x.CombinationName,
            ["y"] = Axis(x.KLy, x.HowY, x.Set?.Y ?? x.UsedY), ["z"] = Axis(x.KLz, x.HowZ, x.Set?.Z ?? x.UsedZ),
        };
    }

    static JsonObject NeedJson(MemberDesign x)
    {
        var n = x.Need!;
        var o = new JsonObject
        {
            ["bottom"] = Math.Round(n.Bottom * 1e4, 3), ["top"] = Math.Round(n.Top * 1e4, 3), ["total"] = Math.Round(n.Total * 1e4, 3), ["stirrups"] = Math.Round(n.Stirrups * 1e4, 3),
            ["side"] = Math.Round(n.Side * 1e4, 3), ["unit"] = "cm² (stirrups cm²/m)",
        };
        // A column with no axial check holds only As,min as its total, which would read as the steel it needs.
        if (x.Unverified) o.Remove("total");
        return o;
    }

    static JsonObject SectionJson(WallSection s) => new()
    {
        ["N"] = Math.Round(s.N, 3), ["V"] = Math.Round(s.V, 3), ["M"] = Math.Round(s.M, 3), ["mOut"] = Math.Round(s.MOut, 4), ["vOut"] = Math.Round(s.VOut, 3),
    };

    JsonObject WallJson(WallDesign x, bool detail)
    {
        var o = new JsonObject
        {
            ["id"] = x.Group, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["material"] = x.Material, ["storeyId"] = x.StoreyId, ["direction"] = x.Direction,
            ["length"] = Math.Round(x.Length, 3), ["thickness"] = Math.Round(x.Thickness, 3), ["height"] = Math.Round(x.Height, 3),
            ["utilisation"] = Math.Round(x.Utilisation, 4), ["governing"] = Gov(x.Governing),
        };
        // The foot's forces in the combinations giving the largest N, |V| and |M|, and each check's resistance.
        if (x.Sets.Count > 0)
        {
            var n = x.Sets.MaxBy(s => s.Foot.N)!;
            var v = x.Sets.MaxBy(s => Math.Abs(s.Foot.V))!;
            var mm = x.Sets.MaxBy(s => Math.Abs(s.Foot.M))!;
            o["N"] = new JsonObject { ["value"] = Math.Round(n.Foot.N, 3), ["combination"] = n.Key, ["combinationName"] = n.Name };
            o["V"] = new JsonObject { ["value"] = Math.Round(Math.Abs(v.Foot.V), 3), ["combination"] = v.Key, ["combinationName"] = v.Name };
            o["M"] = new JsonObject { ["value"] = Math.Round(Math.Abs(mm.Foot.M), 3), ["combination"] = mm.Key, ["combinationName"] = mm.Name };
            o["mOut"] = Math.Round(x.Sets.Max(s => Math.Abs(s.Foot.MOut)), 4);
        }
        double? Res(string key, string value) => x.Checks.FirstOrDefault(c => c.Key == key)?.Values.FirstOrDefault(s => s.Name == value).Value;
        var pre = Prefix(x.Material);
        o["NRd"] = Res($"{pre}.vertical.foot", "NRd");
        o["NRdMiddle"] = Res($"{pre}.vertical.middle", "NRd");
        o["VRd"] = Res($"{pre}.shear", "VRd");
        o["MRd"] = Res($"{pre}.bending", "MRd");
        o["utilisations"] = new JsonObject(x.Checks.Select(c => KeyValuePair.Create(c.Key, (JsonNode?)Math.Round(c.Utilisation, 4))));
        if (detail)
        {
            o["checks"] = new JsonArray(x.Checks.Select(c => (JsonNode)c.ToJson()).ToArray());
            o["sets"] = new JsonArray(x.Sets.Select(s => (JsonNode)new JsonObject
            {
                ["key"] = s.Key, ["name"] = s.Name, ["seismic"] = s.Seismic, ["foot"] = SectionJson(s.Foot),
                ["middle"] = s.Middle is { } mi ? SectionJson(mi) : null, ["head"] = s.Head is { } h ? SectionJson(h) : null,
            }).ToArray());
            o["notes"] = Strings(x.Notes);
        }
        return o;
    }

    /// <summary>The masonry designer's table (§12.5): by storey, each wall's forces at its foot and its resistances, the shears summed by direction.</summary>
    public JsonObject WallsJson(IModelView m)
    {
        var storeys = new JsonArray();
        var order = Spatial.Storeys(m).Select(s => s.Id).ToList();
        foreach (var g in Walls.GroupBy(w => w.StoreyId ?? "").OrderBy(g => order.IndexOf(g.Key)))
        {
            var rows = g.OrderBy(w => w.Direction).ThenBy(w => w.Name, StringComparer.Ordinal).ToList();
            var sum = new JsonObject();
            foreach (var d in new[] { "X", "Y" })
            {
                var ws = rows.Where(w => w.Direction == d && WallChecked(w.Material)).ToList();
                sum[d] = new JsonObject
                {
                    ["walls"] = ws.Count,
                    ["V"] = Math.Round(ws.Sum(w => w.Sets.Count > 0 ? w.Sets.Max(s => Math.Abs(s.Foot.V)) : 0), 3),
                    ["VRd"] = Math.Round(ws.Sum(w => w.Checks.FirstOrDefault(c => c.Key == $"{Prefix(w.Material)}.shear")?.Values.FirstOrDefault(v => v.Name == "VRd").Value ?? 0), 3),
                    ["area"] = Math.Round(ws.Sum(w => w.Length * w.Thickness), 4),
                };
            }
            storeys.Add((JsonNode)new JsonObject
            {
                ["id"] = g.Key, ["name"] = m.Get(g.Key)?.Name ?? "", ["walls"] = new JsonArray(rows.Select(w => (JsonNode)WallJson(w, false)).ToArray()), ["sums"] = sum,
            });
        }
        return new JsonObject { ["ok"] = Ok, ["indicative"] = true, ["storeys"] = storeys, ["notes"] = Strings(Notes) };
    }

    /// <summary>The reinforcement the bars and surfaces need (§12.3), for the rebar module and the interface; one element's when asked.</summary>
    public JsonObject ReinforcementJson(string? id)
    {
        var p = Run.Problem.Problem;
        bool Takes(string a, string b) => id == null || id == a || id == b;
        return new JsonObject
        {
            ["indicative"] = true, ["unit"] = "cm² (bars), cm²/m (stirrups, surfaces)",
            ["members"] = new JsonArray(Members.Where(x => x.Need != null && Takes(x.Id, x.SourceId)).Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.Id, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["kind"] = x.Kind, ["required"] = NeedJson(x),
                ["provided"] = x.Checks.FirstOrDefault(c => c.Key is "concrete.stirrupsProvided" or "concrete.barsProvided") is { } pc ? pc.ToJson() : null,
            }).ToArray()),
            ["surfaces"] = new JsonArray(Surfaces.Where(x => x.Designed && Takes(x.Group, x.SourceId)).Select(x =>
            {
                var so = new JsonObject { ["id"] = x.Group, ["sourceId"] = x.SourceId, ["name"] = x.Name, ["kind"] = x.Kind };
                for (var l = 0; l < 4; l++) so[SurfaceDesign.LayerNames[l]] = Math.Round((x.Layers[l].Length > 0 ? x.Layers[l].Max() : 0) * 1e4, 3);
                if (id != null)
                    so["nodes"] = new JsonArray(x.Nodes.Select((n, j) => (JsonNode)new JsonObject
                    {
                        ["at"] = new JsonArray(Math.Round(p.Nodes[n].X, 4), Math.Round(p.Nodes[n].Y, 4), Math.Round(p.Nodes[n].Z, 4)),
                        ["as"] = new JsonArray(Enumerable.Range(0, 4).Select(l => (JsonNode)Math.Round(x.Layers[l][j] * 1e4, 3)).ToArray()),
                    }).ToArray());
                return (JsonNode)so;
            }).ToArray()),
        };
    }

    /// <summary>A surface's required reinforcement at a node (cm²/m), for the contours; null when the surface is not designed.</summary>
    public double? LayerAt(string group, int node, string layer)
    {
        var l = Array.IndexOf(SurfaceDesign.LayerNames, layer);
        if (l < 0) return null;
        var s = Surfaces.FirstOrDefault(x => x.Group == group);
        if (s is not { Designed: true }) return null;
        var j = Array.IndexOf(s.Nodes, node);
        return j >= 0 ? s.Layers[l][j] * 1e4 : null;
    }
}
