using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>A run as <see cref="FlowWalk"/> saw it: its vertex, the flow it carries at its entry, its length as built, its corners and the branches on its span.</summary>
internal readonly record struct WalkedRun(Entity Run, PlumbingCalc.Vertex Vertex, Runs.Setting Setting, double Flow, double Length, int Corners, int Tees);

/// <summary>
/// A network walked from its root for its pressure losses (ventilation V2, heating H2; decisions 3411, 3416), as the water calculation
/// walks its own: each run is entered at a station of its plan line, each piece of it from the entry to what hangs on it carries the
/// flow of what lies beyond that piece (<c>flowOf</c>), its friction the gradient × the piece's length scaled to the run as built; a
/// run's fittings (a bend at each corner of its plan line, a tee at each branch on its span) at its entry's dynamic pressure. Every
/// node is told the loss along its path from the root (Pa).
/// </summary>
internal static class FlowWalk
{
    public delegate double Loss(Entity run, Runs.Setting setting, double flow);

    public static void Walk(IModelView m, PlumbingCalc.Vertex root, Func<IReadOnlyList<PlumbingCalc.Vertex>, double> flowOf, Loss gradient, Loss dynamic,
        double zetaBend, double zetaTee, Action<WalkedRun, double, double> onRun, Action<PlumbingCalc.Vertex, double> onNode)
    {
        void Down(PlumbingCalc.Vertex v, double lossIn)
        {
            if (v.Run is not { } run)
            {
                onNode(v, lossIn);
                foreach (var (child, _) in v.Children) Down(child, lossIn);
                return;
            }
            var setting = Runs.SettingOf(m, run);
            var length = MepRunSchedule.Length(m, run, setting);
            var plan = PlumbingCalc.PlanLength(run);
            var k = plan > 1e-9 ? length / plan : 0;
            var flow = flowOf([v]);
            var corners = Math.Max(0, Runs.Points(run).Count - 2);
            var tees = v.Children.Count(c => c.Child.Run != null && c.Station > 1e-6 && c.Station < plan - 1e-6);
            var fittings = (corners * zetaBend + tees * zetaTee) * dynamic(run, setting, flow);
            double friction = 0;
            foreach (var side in new[] { 1, -1 })
            {
                var hung = v.Children.Where(x => side > 0 ? x.Station >= v.Entry - 1e-9 : x.Station < v.Entry - 1e-9).OrderBy(x => Math.Abs(x.Station - v.Entry)).ToList();
                double at = v.Entry, along = 0;
                foreach (var (child, station) in hung)
                {
                    var beyond = hung.SkipWhile(x => x.Child != child).Select(x => x.Child).ToList();
                    along += gradient(run, setting, flowOf(beyond)) * Math.Abs(station - at) * k;
                    Down(child, lossIn + fittings + along);
                    at = station;
                }
                friction = Math.Max(friction, along);
            }
            onRun(new WalkedRun(run, v, setting, flow, length, corners, tees), friction, fittings);
        }
        Down(root, 0);
    }

    /// <summary>The flow of a set of vertices whose flows add (air, heat): the sum of what each carries.</summary>
    public static double Sum(IReadOnlyList<PlumbingCalc.Vertex> beyond) => beyond.Sum(x => x.Sum);

    /// <summary>
    /// The root a network is read from: a source of the service (the one with the largest duty first), else the free run end from
    /// which the most endpoints are reached (null when there is none).
    /// </summary>
    public static PlumbingCalc.Vertex? Root(IModelView m, Entity system, Func<Entity, PlumbingCalc.Own> own, out PlumbingCalc.Tree tree)
    {
        var service = Systems.Service(system);
        var runs = Runs.Of(m, system.Id).ToList();
        var nodes = runs.SelectMany(r => new[] { Runs.EndOf(m, r, "start")?.NodeId, Runs.EndOf(m, r, "end")?.NodeId }).OfType<string>()
            .Distinct().Select(m.Get).OfType<Entity>().Concat(Nodes.Of(m, system.Id)).DistinctBy(n => n.Id).ToList();
        var source = nodes.Where(n => Nodes.RoleOf(n) is { } r && r.KindIn(service) == "source" && Nodes.LocalPorts(m, n).Any(p => Roles.Takes(p, service)))
            .OrderByDescending(n => n.NumOrNull("duty") ?? Nodes.RoleOf(n)!.Duty).ThenBy(n => n.Name, StringComparer.Ordinal).FirstOrDefault();
        if (source != null)
        {
            tree = new PlumbingCalc.Tree(m, system, own);
            var v = tree.FromNode(source);
            PlumbingCalc.Tree.Sum(v);
            return v;
        }
        PlumbingCalc.Vertex? best = null;
        PlumbingCalc.Tree? bestTree = null;
        foreach (var run in runs.OrderBy(r => r.Name, StringComparer.Ordinal))
            foreach (var end in new[] { "start", "end" })
            {
                if (Runs.EndOf(m, run, end) != null) continue;
                var t = new PlumbingCalc.Tree(m, system, own);
                var v = t.FromRun(run, end == "start" ? 0 : PlumbingCalc.PlanLength(run));
                PlumbingCalc.Tree.Sum(v);
                if (best == null || v.Count > best.Count) (best, bestTree) = (v, t);
            }
        tree = bestTree ?? new PlumbingCalc.Tree(m, system, own);
        return best;
    }
}
