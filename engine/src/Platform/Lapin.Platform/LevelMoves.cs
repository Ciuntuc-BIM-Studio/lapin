using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a module's elements would make of a level moved (forum topic 404, plan-direct-editing T2, decision 4983): the elements
/// whose top a level puts at or under their base (a wall or a column going up to a storey), worked out from the model as it is.
/// A level move that would leave one so is refused, naming it.
/// </summary>
public interface ILevelHeights
{
    /// <summary>The elements whose top a level puts at or under their base, in <paramref name="m"/> as it is now.</summary>
    IEnumerable<Entity> Collapsed(IModelView m);
}

/// <summary>
/// A level moved (forum topic 404, plan-direct-editing T2, decision 4983). The rule: everything that references the level follows
/// it. What stands on it keeps its base offset and goes with it (its heights are worked out from its storey on every build); the
/// storey under it, whose top was on it, keeps its top on it (its height changes), so what goes up to the storey's top (a beam,
/// a column to the storey above) follows; walls and columns whose top goes to it stretch or shrink; what stands at a height of
/// its own stays. Either the other levels stay where they are (the level's own top kept on the level above: its height changes),
/// or the levels above shift with it. A move that would leave an element no height is refused, naming it. One undo step.
/// </summary>
public static class LevelMoves
{
    /// <summary>How near a storey's top must be to a level to be on it (m).</summary>
    public const double On = 1e-3;

    /// <summary>The least room a level moved keeps from its neighbours (m).</summary>
    public const double Gap = 0.01;

    static double Top(Entity s) => s.Num("elevation") + s.Num("height", 3);

    static double R(double v) => Math.Round(v * 1e6) / 1e6;

    /// <summary>The elements a level now leaves without a height, by id.</summary>
    public static IReadOnlySet<string> Collapsed(ICommandContext ctx) =>
        ctx.Services.All<ILevelHeights>().SelectMany(h => h.Collapsed(ctx.Model)).Select(e => e.Id).ToHashSet();

    /// <summary>Refused when the edit has left an element without a height that had one (<paramref name="before"/>: those that had none).</summary>
    public static void Refuse(ICommandContext ctx, IReadOnlySet<string> before)
    {
        var now = ctx.Services.All<ILevelHeights>().SelectMany(h => h.Collapsed(ctx.Model)).Where(e => !before.Contains(e.Id)).DistinctBy(e => e.Id).ToList();
        if (now.Count == 0) return;
        var names = string.Join(", ", now.Take(3).Select(e => $"„{e.Name}”")) + (now.Count > 3 ? $" and {now.Count - 3} more" : "");
        throw new CommandException(now.Count == 1
            ? $"{names} would have no height: its top would be at or under its base. The level is not moved."
            : $"{names} would have no height: their tops would be at or under their bases. The level is not moved.");
    }

    /// <summary>
    /// The storeys under the ones raised by <paramref name="rise"/> (from <paramref name="was"/>, each one's elevation before), whose
    /// top was on the level: their height changes so their top stays on it. One raised too is left alone.
    /// </summary>
    public static void FollowBelow(ICommandContext ctx, IReadOnlyDictionary<string, double> was, double rise)
    {
        foreach (var (id, z) in was)
            foreach (var below in Spatial.Storeys(ctx.Model).Where(s => !was.ContainsKey(s.Id) && Math.Abs(Top(s) - z) <= On).ToList())
            {
                var attrs = below.CloneAttrs();
                var h = R(z + rise - below.Num("elevation"));
                if (h < Gap) throw new CommandException($"„{below.Name}” would have no height: the level is not moved past it.");
                attrs["height"] = h;
                ctx.Replace(below.With(attrs: attrs));
            }
    }

    /// <summary>
    /// The level of <paramref name="storey"/> moved to <paramref name="elevation"/>: the others kept where they are (its top kept on
    /// the level above when it was on it) or, with <paramref name="shift"/>, the levels above moved with it; the storey under it
    /// keeps its top on it. Refused when it would pass a neighbour or leave an element without a height.
    /// </summary>
    public static void Move(ICommandContext ctx, Entity storey, double elevation, bool shift)
    {
        Pins.Refuse([storey]);
        var old = storey.Num("elevation");
        var rise = R(elevation - old);
        if (Math.Abs(rise) <= 1e-9) return;
        var before = Collapsed(ctx);
        var storeys = Spatial.Storeys(ctx.Model).ToList();
        var below = storeys.Where(s => s.Id != storey.Id && s.Num("elevation") < old - 1e-9).LastOrDefault();
        var above = storeys.Where(s => s.Id != storey.Id && s.Num("elevation") > old + 1e-9).FirstOrDefault();
        if (below != null && elevation < below.Num("elevation") + Gap)
            throw new CommandException($"„{storey.Name}” would pass „{below.Name}”: a level is moved between its neighbours.");
        if (!shift && above != null && elevation > above.Num("elevation") - Gap)
            throw new CommandException($"„{storey.Name}” would pass „{above.Name}”: a level is moved between its neighbours, or with the levels above it.");
        var moving = shift ? storeys.Where(s => s.Id == storey.Id || s.Num("elevation") > old + 1e-9).ToList() : [storey];
        if (shift) Pins.Refuse(moving);
        var was = moving.ToDictionary(s => s.Id, s => s.Num("elevation"));
        foreach (var s in moving)
        {
            var attrs = s.CloneAttrs();
            attrs["elevation"] = CoreModule.CheckLevel(R(s.Num("elevation") + rise));
            // The others kept: its own top stays on the level above (its height changes); with the levels above, it moves whole.
            if (!shift && above != null && Math.Abs(Top(s) - above.Num("elevation")) <= On) attrs["height"] = R(above.Num("elevation") - elevation);
            ctx.Replace(s.With(attrs: attrs));
        }
        FollowBelow(ctx, was, rise);
        Refuse(ctx, before);
    }
}
