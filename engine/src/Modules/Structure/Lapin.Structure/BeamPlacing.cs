using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// Placing a beam off the plan (docs/plan-slanted-members.md S2, decision 3783): two points clicked on a section's, an
/// elevation's or a reference plane's drawing are the ends of its reference line in the model; and a beam's two tops set
/// under a roof, a slab or another beam (<c>structure.beamToPlanes</c>, the Beam tool's Under the roof), once.
/// </summary>
public static class BeamPlacing
{
    /// <summary>
    /// The storey a beam whose reference line runs from <paramref name="z1"/> to <paramref name="z2"/> goes on: the one
    /// asked for when both heights lie in it (over its level, up to its top, where the level above starts), else the one
    /// holding the lower end (a beam's top meets the level above, so a height on a level belongs to the storey under it).
    /// </summary>
    public static Entity StoreyFor(IModelView m, double z1, double z2, Entity? preferred)
    {
        static bool Holds(Entity s, double z) => z > s.Num("elevation") + 1e-6 && z <= s.Num("elevation") + s.Num("height", 3) + 1e-6;
        if (preferred != null && Holds(preferred, z1) && Holds(preferred, z2)) return preferred;
        var low = Math.Min(z1, z2);
        var storeys = Spatial.Storeys(m).OrderBy(s => s.Num("elevation")).ToList();
        if (storeys.Count == 0) throw new CommandException("The project has no storey to put the beam on.");
        return storeys.FirstOrDefault(s => Holds(s, low)) ?? (low <= storeys[0].Num("elevation") ? storeys[0] : storeys.LastOrDefault(s => s.Num("elevation") < low) ?? storeys[0]);
    }

    /// <summary>
    /// Two points of a view's drawing (<c>a</c>, <c>b</c>: x along the view, y up) as a beam's ends in the model: their plan
    /// points and their heights. A plan's points are plan points with no height (null).
    /// </summary>
    public static (Vec2 S, Vec2 E, double? Z1, double? Z2) FromView(IQueryContext q, Entity view, Vec2 a, Vec2 b)
    {
        var plane = Views.PlaneNow(q, view, (a.X + b.X) / 2) ?? throw new CommandException("The view lies on no plane (a 3D view): draw the beam on a plan, a section or an elevation.");
        var (p, r) = (plane.World(a), plane.World(b));
        if (Math.Abs(plane.Normal.Z) > 0.999) return (p.Xy, r.Xy, null, null);
        if ((r.Xy - p.Xy).Length < 1e-3)
            throw new CommandException("The two points stand one over the other: a beam runs along the view, a column stands upright.");
        return (p.Xy, r.Xy, p.Z, r.Z);
    }

    /// <summary>
    /// The body top a beam takes under a target at a plan end point: the lowest face looking down over the point and over the two
    /// corners of the beam's width there (so no edge pokes through), above the beam's level, less the offset; null where the target
    /// is not over it.
    /// </summary>
    static double? UnderAt(List<BodySampler.Tri> tris, Vec2 p, Vec2 left, double halfWidth, double above, double offset)
    {
        double? best = null;
        foreach (var q in new[] { p, p + left * halfWidth, p - left * halfWidth })
        {
            if (BodySampler.UnderAt(tris, q, above) is not { } z) return null;
            best = best is { } x ? Math.Min(x, z) : z;
        }
        return best - offset;
    }

    /// <summary>
    /// A beam's two tops under a target (decision 3783): its start's and its end's offsets (on its reference line) so that the top
    /// of its body at each drawn end stands <paramref name="offset"/> under the target's underside there. <paramref name="targetId"/>
    /// null: the lowest roof over both its ends. The beam need not be in the model yet (its attributes are what is read).
    /// </summary>
    public static (double TopOffset, double TopOffsetEnd, Entity Target) Under(IModelView m, IServices services, Entity beam, Entity storey, string? targetId, double offset)
    {
        var (s, e) = (Joins.Start(beam), Joins.End(beam));
        var run = (e - s).Length;
        if (run < 1e-3) throw new CommandException("A beam needs two different points.");
        if (Math.Abs(beam.Num(PathCurve.Key)) > 1e-9) throw new CommandException("A curved beam cannot slope yet: it is not set under a target.");
        var left = (e - s).Normalized().Perp;
        var section = Beams.Spec(m, beam).Section;
        var half = section.Width / 2;
        var level = storey.Num("elevation");
        IEnumerable<Entity> candidates = targetId != null
            ? [m.Get(targetId) ?? throw new CommandException("There is no such element to set the beam under.")]
            : m.OfClass(IfcClass.Roof).ToList();
        (double T1, double T2, Entity Target)? found = null;
        foreach (var t in candidates)
        {
            if (t.Id == beam.Id) continue;
            var tris = BodySampler.Sample(beam, [t], m, services, uncut: true).Tris;
            if (UnderAt(tris, s, left, half, level, offset) is not { } t1 || UnderAt(tris, e, left, half, level, offset) is not { } t2) continue;
            if (found == null || t1 < found.Value.T1) found = (t1, t2, t);
        }
        if (found is not { } f)
            throw new CommandException(targetId != null ? "That element is not over both ends of the beam." : "No roof is over both ends of the beam.");
        // The body's tops; its reference line under them by what its insertion raises the top (half or all of its vertical depth).
        var rise = f.T2 - f.T1;
        var cos = run / Math.Sqrt(run * run + rise * rise);
        var vertical = section.Depth / cos;
        var raise = beam.Str(Beams.InsertionKey) switch { "center" => vertical / 2, "bottom" => vertical, _ => 0 };
        var reference = level + storey.Num("height", 3);
        return (Math.Round(f.T1 - raise - reference, 9), Math.Round(f.T2 - raise - reference, 9), f.Target);
    }

    /// <summary>The end cut an argument names (<c>startCut</c>, <c>endCut</c>): null when not given or plumb (the default), refused when not one.</summary>
    public static string? Cut(JsonNode? n) => (string?)n switch
    {
        null or "plumb" => null,
        { } c when c is "square" or "level" => c,
        _ => throw new CommandException("A beam's end is cut plumb, square or level."),
    };
}
