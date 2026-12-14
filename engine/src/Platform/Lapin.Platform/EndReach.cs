using System.Globalization;
using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// How far a tool that works out by itself where an element goes may carry it (forum topic 516, in-app reports #314–316,
/// decision 3485): Trim/Extend elements (<c>element.trimExtend</c>, and the elements along a polyline that share it), Extend wall,
/// Join walls carried on to where their axes meet, a fillet or chamfer of two walls, and Align. A boundary nearly parallel to an
/// element's axis meets it only very far away (a wall a few millionths of a degree off square to another was carried on some
/// 31,000 km, and the plan holding it no longer came): such a boundary is refused, and so is any end carried on farther than
/// <see cref="MaxCarry"/>, with the distance said; the model is left as it was. What the user draws, types or drags (a wall's
/// length, its grips, moving an end) is not limited, and a project that already holds a longer element opens as it is.
/// </summary>
public static class EndReach
{
    /// <summary>The farthest (metres) such a tool carries an end on, or moves an element, by itself.</summary>
    public const double MaxCarry = 50;

    /// <summary>The smallest angle (degrees) between an element's axis and a boundary it is carried on to.</summary>
    public const double MinAngle = 0.5;

    /// <summary>Refuses an end of <paramref name="name"/> carried on <paramref name="distance"/> (metres) past where it was.</summary>
    public static void Check(double distance, string name)
    {
        if (!double.IsFinite(distance) || distance > MaxCarry)
            throw new CommandException(Invariant($"„{name}” would be carried on {Distance(distance)} to meet it, more than the {MaxCarry:0} m this tool carries an end: pick a nearer boundary, or draw it (or type its length) instead."));
    }

    /// <summary>Refuses <paramref name="name"/> moved <paramref name="distance"/> (metres) by a tool that works out where it goes (Align).</summary>
    public static void CheckMove(double distance, string name)
    {
        if (!double.IsFinite(distance) || distance > MaxCarry)
            throw new CommandException(Invariant($"„{name}” would move {Distance(distance)} to reach it, more than the {MaxCarry:0} m this tool moves an element: pick a nearer reference, or move it by hand."));
    }

    /// <summary>
    /// Refuses a straight axis along <paramref name="axis"/> brought to a line along <paramref name="boundary"/> when the two are
    /// within <see cref="MinAngle"/> of parallel; <paramref name="distance"/>: how far past its end the element would be carried (0 when the crossing is on it).
    /// </summary>
    public static void CheckAngle(Vec2 axis, Vec2 boundary, string name, double distance)
    {
        var (u, v) = (axis.Normalized(), boundary.Normalized());
        var degrees = Math.Asin(Math.Min(1, Math.Abs(Vec2.Cross(u, v)))) * 180 / Math.PI;
        if (degrees >= MinAngle) return;
        var meet = distance > 1e-9 ? $": they meet only {Distance(distance)} past its end" : "";
        throw new CommandException(Invariant($"„{name}” runs nearly parallel to the boundary ({Angle(degrees)}° apart, under {MinAngle:0.#}°){meet}. Pick a boundary that crosses it."));
    }

    static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>A distance as people read it: metres, or kilometres past ten of them.</summary>
    public static string Distance(double m) =>
        !double.IsFinite(m) ? "an endless distance"
        : m >= 10_000 ? (m / 1000).ToString("#,0", CultureInfo.InvariantCulture) + " km"
        : m.ToString("#,0.##", CultureInfo.InvariantCulture) + " m";

    static string Angle(double degrees) => degrees >= 0.01 ? degrees.ToString("0.##", CultureInfo.InvariantCulture) : degrees.ToString("0.######", CultureInfo.InvariantCulture) is var s && s != "0" ? s : degrees.ToString("0.###E+0", CultureInfo.InvariantCulture);
}
