using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>
/// Strut-and-tie models, EN 1992-1-1 6.5 (Anejo 19 of the Código Estructural under Spain's profile): the clause's strengths, and
/// <c>analysis.strutAndTie</c>, which checks a plane model the caller gives (nodes, struts, ties). The forces come from
/// equilibrium alone, so the model is statically determinate; choosing it is the engineer's (5.6.4(5)), and compatibility, crack
/// widths (7.3) and the ties' bond length (8.4) are not checked. Lengths are in m, forces in kN and stresses in MPa.
/// </summary>
public static class StrutAndTie
{
    /// <summary>6.5.4(5): the most a node's strength is raised by where one of its conditions holds (not a national parameter).</summary>
    public const double Raise = 1.1;

    const int MaxItems = 200;

    /// <summary>ν' = 1 − fck/250, 6.5.2(2) eq. 6.57N. Its own parameter: a national annex's ν1 (6.6N, shear) does not move it.</summary>
    public static double NuPrime(ConcreteValues c) => 1 - c.FckMpa / c.Ndp.NuPrimeFck;

    /// <summary>A strut's σRd,max: fcd with no transverse tension (6.5.2(1)), 0.6 ν' fcd across a cracked zone (6.5.2(2)).</summary>
    public static double StrutLimit(ConcreteValues c, bool cracked) => (cracked ? 0.6 * NuPrime(c) : 1) * c.Fcd / 1000;

    /// <summary>A node's σRd,max by the number of directions of the ties anchored in it: k1, k2 or k3 times ν' fcd (6.5.4(4)).</summary>
    public static double NodeLimit(ConcreteValues c, int tieDirections) => NodeFactor(c, tieDirections) * NuPrime(c) * c.Fcd / 1000;

    static double NodeFactor(ConcreteValues c, int tieDirections) =>
        tieDirections <= 0 ? c.Ndp.NodeK1 : tieDirections == 1 ? c.Ndp.NodeK2 : c.Ndp.NodeK3;

    /// <summary>
    /// The strength of a node in triaxial compression under the lateral stress σ2 (MPa), 6.5.4(6): the confined concrete's design
    /// strength (3.1.9, eqs. 3.24-3.25), up to k4 ν' fcd.
    /// </summary>
    public static double TriaxialLimit(ConcreteValues c, double sigma2)
    {
        var ratio = Math.Max(0, sigma2) / c.FckMpa;
        var gain = ratio <= 0.05 ? 1 + 5 * ratio : 1.125 + 2.5 * ratio;
        return Math.Min(gain, c.Ndp.NodeK4 * NuPrime(c)) * c.Fcd / 1000;
    }

    /// <summary>
    /// The transverse tension of a strut of force f that spreads from a width a in a region b wide and <paramref name="length"/>
    /// long (the three lengths in one unit), 6.5.3(3): (b − a) f/4b where b ≤ H/2 (eq. 6.58), else ¼ (1 − 0.7 a/h) f with
    /// h = H/2 (eq. 6.59). The two do not meet at b = H/2; the clause has that step.
    /// </summary>
    public static double TransverseTie(double b, double a, double length, double f) =>
        b <= length / 2 ? (b - a) / (4 * b) * f : (1 - 0.7 * a / (length / 2)) * f / 4;

    /// <summary>The width of that spreading stress field (Figure 6.25): b where b ≤ H/2, else 0.5 H + 0.65 a.</summary>
    public static double FieldWidth(double b, double a, double length) => b <= length / 2 ? b : 0.5 * length + 0.65 * a;

    /// <summary>6.5.4(7): a tie's bars run over the node's whole length from where it starts; above 1 they stop short.</summary>
    public static double AnchorageUse(double nodeLength, double barLength) => nodeLength / barLength;

    sealed record Joint(string Id, double X, double Y, bool HoldsX, bool HoldsY, double Fx, double Fy, double? Bearing, bool Raised, double? Sigma2);

    sealed record Member(string Id, bool Tie, int From, int To, double Ux, double Uy, double Length, JsonObject Given);

    /// <summary>
    /// <c>analysis.strutAndTie {fck | material, thickness, nodes, struts, ties}</c>: the forces of the members and reactions by
    /// equilibrium, and every strut, tie, node and bearing against 6.5. Nodes: {id, x, y, support?: x | y | xy, fx?, fy?,
    /// bearing?, raise?, sigma2?}. Struts: {id, from, to, width, cracked?, spread?: {b, steel?}}. Ties: {id, from, to, bars?,
    /// diameter?, anchorage?: [{node, nodeLength, barLength}]}. m, kN; fck and sigma2 in MPa, steel in m².
    /// </summary>
    public static JsonObject Check(IModelView m, JsonObject a)
    {
        var project = DesignSettings.Project(m);
        var standard = DesignStandards.ConcreteOf(project);
        if (standard.Key != DesignStandards.Ec2)
            throw new CommandException($"A strut-and-tie model is checked by EN 1992-1-1 6.5, and this project designs concrete to {standard.Label}, whose strut-and-tie rules Lapin does not have.");
        var c = DesignRun.Values(m, project) with { Fck = Fck(m, a) };
        var t = Args.Number(a, "thickness");
        if (t <= 0) throw new CommandException("The model's thickness (m) is above nought.");

        // catalogue nodes: [{id, x, y, support?: x | y | xy, fx?, fy?, bearing?, raise?, sigma2?}]; m, kN, sigma2 in MPa.
        // catalogue struts: [{id, from, to, width, cracked?, spread?: {b, steel?}}]; from and to are node ids, m, steel in m².
        // catalogue ties: [{id, from, to, bars?, diameter?, anchorage?: [{node, nodeLength, barLength}]}]; m.
        var joints = Objects(a["nodes"], "nodes").Select(JointOf).ToList();
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < joints.Count; i++)
            if (!byId.TryAdd(joints[i].Id, i)) throw new CommandException($"Two nodes are named {joints[i].Id}.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        var members = Objects(a["struts"], "struts").Select(o => MemberOf(o, false)).Concat(Objects(a["ties"], "ties").Select(o => MemberOf(o, true))).ToList();
        if (members.Count == 0) throw new CommandException("The model has no strut or tie.");
        if (joints.All(j => j.Fx == 0 && j.Fy == 0)) throw new CommandException("The model has no load: give fx or fy on a node.");

        Member MemberOf(JsonObject o, bool tie)
        {
            var id = Args.Str(o["id"], "An id") ?? throw new CommandException("Every strut and tie has an id.");
            if (!names.Add(id)) throw new CommandException($"Two struts or ties are named {id}.");
            int End(string key) => Args.Str(o[key], key) is { } n && byId.TryGetValue(n, out var i)
                ? i : throw new CommandException($"{id}: {key} is a node's id.");
            var (from, to) = (End("from"), End("to"));
            var (dx, dy) = (joints[to].X - joints[from].X, joints[to].Y - joints[from].Y);
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-6) throw new CommandException($"{id}: its two nodes are at one point.");
            return new Member(id, tie, from, to, dx / length, dy / length, length, o);
        }

        // The joints' equilibrium: a member's tension pulls each end towards the other, a support pushes back along its axis.
        var holds = joints.SelectMany((j, i) => new[] { j.HoldsX ? 2 * i : -1, j.HoldsY ? 2 * i + 1 : -1 }).Where(row => row >= 0).ToList();
        var unknowns = members.Count + holds.Count;
        var matrix = Enumerable.Range(0, 2 * joints.Count).Select(_ => new double[unknowns]).ToArray();
        for (var k = 0; k < members.Count; k++)
        {
            var e = members[k];
            matrix[2 * e.From][k] += e.Ux; matrix[2 * e.From + 1][k] += e.Uy;
            matrix[2 * e.To][k] -= e.Ux; matrix[2 * e.To + 1][k] -= e.Uy;
        }
        for (var k = 0; k < holds.Count; k++) matrix[holds[k]][members.Count + k] = 1;
        var solved = Solve(matrix, joints.SelectMany(j => new[] { -j.Fx, -j.Fy }).ToArray(), unknowns);
        var force = solved[..members.Count];
        var reaction = new double[2 * joints.Count];
        for (var k = 0; k < holds.Count; k++) reaction[holds[k]] = solved[members.Count + k];
        // A force below this is the elimination's rounding, not a member in tension or compression.
        var nought = 1e-6 * joints.Max(j => Math.Abs(j.Fx) + Math.Abs(j.Fy));

        var norm = c.Ndp.Norm;
        var all = new List<Check>();
        var notes = new List<string>();
        var struts = new JsonArray();
        var ties = new JsonArray();
        for (var k = 0; k < members.Count; k++)
        {
            var e = members[k];
            var checks = e.Tie ? TieChecks(e, force[k]) : StrutChecks(e, force[k]);
            all.AddRange(checks);
            (e.Tie ? ties : struts).Add((JsonNode)new JsonObject
            {
                ["id"] = e.Id, ["from"] = joints[e.From].Id, ["to"] = joints[e.To].Id,
                ["force"] = Round(force[k]), ["length"] = Round(e.Length), ["checks"] = ChecksArray(checks),
            });
        }

        var nodes = new JsonArray();
        for (var i = 0; i < joints.Count; i++)
        {
            var j = joints[i];
            var (rx, ry) = (reaction[2 * i], reaction[2 * i + 1]);
            var here = members.Select((e, k) => (E: e, Force: force[k])).Where(x => x.E.From == i || x.E.To == i).ToList();
            // A strut that came out in tension is a bar anchored here all the same.
            var directions = Directions(here.Where(x => x.E.Tie || x.Force > nought).Select(x => x.E));
            var limit = NodeLimit(c, directions);
            var clause = $"{norm} 6.5.4(4)({(directions == 0 ? "a" : directions == 1 ? "b" : "c")})";
            var factor = NodeFactor(c, directions);
            if (j.Sigma2 is { } sigma2) (limit, clause) = (TriaxialLimit(c, sigma2), $"{norm} 6.5.4(6)");
            else if (j.Raised) (limit, factor, clause) = (limit * Raise, factor * Raise, $"{norm} 6.5.4(5)");

            Check Compression(string key, string name, double stress)
            {
                List<Shown> values = [new("σEd", stress, "MPa"), new("σRd,max", limit, "MPa"), new("ν'", NuPrime(c), "")];
                if (j.Sigma2 == null) values.Add(new("k", factor, ""));
                return new Check(key, name, clause, stress / limit, values);
            }

            var checks = new List<Check>();
            var strutStress = here.Where(x => !x.E.Tie && x.Force < -nought)
                .Select(x => -x.Force / (Width(x.E) * t) / 1000).DefaultIfEmpty(0).Max();
            if (strutStress > 0) checks.Add(Compression("stm.node", "Node compression", strutStress));
            var outside = Math.Max(Math.Sqrt(rx * rx + ry * ry), Math.Sqrt(j.Fx * j.Fx + j.Fy * j.Fy));
            if (outside > nought)
            {
                if (j.Bearing is { } bearing) checks.Add(Compression("stm.bearing", "Bearing on the node", outside / (bearing * t) / 1000));
                else notes.Add($"Node {j.Id}: no bearing given, so the stress under its load or support is not checked.");
            }
            all.AddRange(checks);
            var node = new JsonObject { ["id"] = j.Id, ["type"] = directions == 0 ? "CCC" : directions == 1 ? "CCT" : "CTT", ["checks"] = ChecksArray(checks) };
            if (j.HoldsX || j.HoldsY) { node["rx"] = Round(rx); node["ry"] = Round(ry); }
            nodes.Add((JsonNode)node);
        }

        return new JsonObject
        {
            ["ok"] = all.All(x => x.Done && x.Utilisation <= 1 + 1e-9), ["indicative"] = true,
            ["standard"] = DesignStandards.ConcreteOf(project, c.Ndp).Label,
            ["fck"] = Round(c.FckMpa), ["fcd"] = Round(c.Fcd / 1000), ["fyd"] = Round(c.Fyd / 1000),
            ["nodes"] = nodes, ["struts"] = struts, ["ties"] = ties,
            ["notes"] = new JsonArray(notes.Select(n => (JsonNode)n).ToArray()),
        };

        List<Check> StrutChecks(Member e, double n)
        {
            var width = Width(e);
            var cracked = Flag(e.Given["cracked"], "cracked") ?? true;
            var limit = StrutLimit(c, cracked);
            var stress = Math.Abs(n) / (width * t) / 1000;
            var clause = $"{norm} 6.5.2({(cracked ? 2 : 1)})";
            List<Shown> values = [new("F", Math.Abs(n), "kN"), new("σEd", stress, "MPa"), new("σRd,max", limit, "MPa"), new("ν'", NuPrime(c), "")];
            var tension = n > nought;
            List<Check> checks =
            [
                new("stm.strut", "Strut compression", clause, stress / limit, values,
                    tension ? "This strut is in tension: a strut-and-tie model takes tension only in its ties." : null, Done: !tension),
            ];
            if (e.Given["spread"] is { } given && !tension) checks.Add(Spread(e, given as JsonObject ?? throw new CommandException($"{e.Id}: spread is {{b, steel}}."), width, -n));
            return checks;
        }

        Check Spread(Member e, JsonObject spread, double width, double f)
        {
            var b = Positive(spread["b"], $"{e.Id}: spread's b, the width it spreads in (m)");
            if (b < width) throw new CommandException($"{e.Id}: spread's b is at least the strut's width.");
            var tension = TransverseTie(b, width, e.Length, f);
            var required = tension / c.Fyd;
            var steel = spread["steel"] is { } s ? Positive(s, $"{e.Id}: spread's steel (m²)") : (double?)null;
            // Figure 6.25 draws eq. 6.59 for a strut narrower than the length it bends over.
            var tooWide = b > e.Length / 2 && width >= e.Length / 2;
            var note = tooWide ? "6.5.3(3)(b) takes a strut narrower than H/2: not verified."
                : steel == null ? "Give the transverse steel (spread.steel, m²) across this strut to verify it." : null;
            return new Check("stm.transverse", "Transverse tension of the strut", $"{norm} 6.5.3(3)", steel is { } given ? required / given : 0,
                [new("T", tension, "kN"), new("bef", FieldWidth(b, width, e.Length), "m"), new("As,req", required * 1e6, "mm²"), new("As,prov", (steel ?? 0) * 1e6, "mm²")],
                note, Done: note == null);
        }

        List<Check> TieChecks(Member e, double n)
        {
            var bars = e.Given["bars"] is { } count ? Positive(count, $"{e.Id}: bars") : (double?)null;
            var diameter = e.Given["diameter"] is { } d ? Positive(d, $"{e.Id}: diameter (m)") : (double?)null;
            if (bars is { } whole && whole != Math.Floor(whole)) throw new CommandException($"{e.Id}: bars is a whole number.");
            var provided = bars is { } nb && diameter is { } phi ? nb * Math.PI * phi * phi / 4 : (double?)null;
            var required = Math.Max(0, n) / c.Fyd;
            var compressed = n < -nought;
            var note = compressed ? "This tie is in compression: it takes a strut, with a width."
                : provided == null && required > 0 ? "Give the tie's bars and diameter to verify it." : null;
            List<Check> checks =
            [
                new("stm.tie", "Tie tension", $"{norm} 6.5.3(1)", provided is { } have ? required / have : 0,
                    [new("F", Math.Abs(n), "kN"), new("fyd", c.Fyd / 1000, "MPa"), new("As,req", required * 1e6, "mm²"), new("As,prov", (provided ?? 0) * 1e6, "mm²")],
                    note, Done: note == null),
            ];
            var bare = new List<string> { joints[e.From].Id, joints[e.To].Id };
            foreach (var at in Objects(e.Given["anchorage"], $"{e.Id}: anchorage"))
            {
                var node = Args.Str(at["node"], "node");
                if (node != joints[e.From].Id && node != joints[e.To].Id) throw new CommandException($"{e.Id}: an anchorage is at one of its two nodes.");
                var nodeLength = Positive(at["nodeLength"], $"{e.Id}: nodeLength (m)");
                var barLength = Positive(at["barLength"], $"{e.Id}: barLength (m)");
                checks.Add(new Check("stm.anchorage", $"Tie anchorage in node {node}", $"{norm} 6.5.4(7)", AnchorageUse(nodeLength, barLength),
                    [new("lnode", nodeLength, "m"), new("lbar", barLength, "m")], "The bond length lbd of 8.4 is not checked here."));
                bare.Remove(node);
            }
            if (bare.Count > 0)
                notes.Add($"Tie {e.Id}: no anchorage given at node {string.Join(" or ", bare)}, so 6.5.4(7) is not checked there.");
            return checks;
        }

        static double Width(Member e) => Positive(e.Given["width"], $"{e.Id}: width, the strut's at its nodes (m)");
    }

    /// <summary>The model's fck (Pa): <c>fck</c> in MPa, or else the <c>material</c>'s own.</summary>
    static double Fck(IModelView m, JsonObject a)
    {
        if (a["fck"] != null) return InTable(Args.Number(a, "fck") * 1e6, "fck");
        var name = Args.Str(a["material"], "material") ?? throw new CommandException("Say the concrete: fck (MPa) or a material.");
        var material = StructuralMaterials.Of(m, StructuralMaterials.EntityOf(m, name));
        if (material.Kind != "concrete") throw new CommandException($"{name} is not a concrete.");
        return InTable(material.Fc?.Value ?? throw new CommandException(DesignRun.NoFck), $"{name}'s fck");
    }

    /// <summary>Outside Table 3.1's classes the clause's strengths do not hold: above fck 250, ν' is below nought.</summary>
    static double InTable(double pascals, string what) =>
        pascals is >= 12e6 and <= 90e6 ? pascals : throw new CommandException($"{what} is in MPa, from 12 to 90 (Table 3.1's classes).");

    static Joint JointOf(JsonObject o)
    {
        var id = Args.Str(o["id"], "An id") ?? throw new CommandException("Every node has an id.");
        var support = Args.Str(o["support"], $"{id}: support");
        if (support is not (null or "x" or "y" or "xy")) throw new CommandException($"{id}: a support holds x, y or xy.");
        double Value(string key) => o[key] == null ? 0 : Args.Number(o, key);
        return new Joint(id, Args.Number(o, "x"), Args.Number(o, "y"), support is "x" or "xy", support is "y" or "xy", Value("fx"), Value("fy"),
            o["bearing"] is { } bearing ? Positive(bearing, $"{id}: bearing (m)") : null, Flag(o["raise"], "raise") ?? false,
            o["sigma2"] is { } sigma2 ? Positive(sigma2, $"{id}: sigma2 (MPa)") : null);
    }

    static List<JsonObject> Objects(JsonNode? list, string what) => list switch
    {
        null => [],
        JsonArray l when l.Count <= MaxItems && l.All(x => x is JsonObject) => l.Cast<JsonObject>().ToList(),
        _ => throw new CommandException($"{what} is a list of at most {MaxItems} objects."),
    };

    static double Positive(JsonNode? n, string what) =>
        Json.Number(n) is { } v && double.IsFinite(v) && v > 0 ? v : throw new CommandException($"{what} is a number above nought.");

    static bool? Flag(JsonNode? n, string what) => n switch
    {
        null => null,
        JsonValue v when v.TryGetValue<bool>(out var b) => b,
        _ => throw new CommandException($"{what} is true or false."),
    };

    /// <summary>
    /// How many lines the bars at a node lie along: two within a degree of each other are one. They are taken by their angle, not
    /// as listed: "within a degree" does not chain, so the count would turn on the order.
    /// </summary>
    static int Directions(IEnumerable<Member> bars)
    {
        static double Angle(Member bar)
        {
            var angle = Math.Atan2(bar.Uy, bar.Ux);
            return angle < 0 ? angle + Math.PI : angle % Math.PI;
        }
        var lines = new List<Member>();
        foreach (var bar in bars.OrderBy(Angle))
            if (lines.All(x => Math.Abs(x.Ux * bar.Uy - x.Uy * bar.Ux) > Math.Sin(Math.PI / 180))) lines.Add(bar);
        return lines.Count;
    }

    /// <summary>
    /// The unknowns of <paramref name="a"/> x = <paramref name="b"/> (a row per node and direction, a column per member force or
    /// reaction) by elimination with full pivoting. A mechanism is allowed where its loads balance on it (rows left over, their
    /// right-hand side nought); a column left without a pivot is a force equilibrium does not give.
    /// </summary>
    static double[] Solve(double[][] a, double[] b, int n)
    {
        var rows = a.Length;
        var column = Enumerable.Range(0, n).ToArray();
        var load = b.Max(Math.Abs);
        var rank = 0;
        for (; rank < Math.Min(rows, n); rank++)
        {
            int pr = rank, pc = rank;
            for (var i = rank; i < rows; i++)
                for (var j = rank; j < n; j++)
                    if (Math.Abs(a[i][j]) > Math.Abs(a[pr][pc])) (pr, pc) = (i, j);
            if (Math.Abs(a[pr][pc]) < 1e-9) break;
            (a[rank], a[pr]) = (a[pr], a[rank]);
            (b[rank], b[pr]) = (b[pr], b[rank]);
            foreach (var row in a) (row[rank], row[pc]) = (row[pc], row[rank]);
            (column[rank], column[pc]) = (column[pc], column[rank]);
            for (var i = rank + 1; i < rows; i++)
            {
                var factor = a[i][rank] / a[rank][rank];
                for (var j = rank; j < n; j++) a[i][j] -= factor * a[rank][j];
                b[i] -= factor * b[rank];
            }
        }
        // 0.1 % of the largest load: node coordinates typed to the millimetre leave less than that.
        for (var i = rank; i < rows; i++)
            if (Math.Abs(b[i]) > 1e-3 * load)
                throw new CommandException("The model is not in equilibrium under these loads: it is a mechanism. Add a strut, a tie or a support, or move a node.");
        if (rank < n) throw new CommandException("The model is statically indeterminate: equilibrium alone does not give its forces. Remove a redundant strut, tie or support.");
        var y = new double[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var sum = b[i];
            for (var j = i + 1; j < n; j++) sum -= a[i][j] * y[j];
            y[i] = sum / a[i][i];
        }
        var x = new double[n];
        for (var i = 0; i < n; i++) x[column[i]] = y[i];
        return x;
    }

    static double Round(double v) => Math.Round(v, 4);

    static JsonArray ChecksArray(List<Check> checks) => new(checks.Select(x => (JsonNode)x.ToJson()).ToArray());
}
