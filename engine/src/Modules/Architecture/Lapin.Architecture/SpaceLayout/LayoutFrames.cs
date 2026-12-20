using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// Where a layout's square grid lies in the project (<c>frame:</c>, <see cref="LayoutFrame"/>): its origin and angle, given in the
/// text or read from the project's UCS (<see cref="Location.Ucs"/>) each time, so a layout follows a turned site. The layout is
/// worked out in its own grid; the build places it, the plan's drawing turns it, the façade checks count its angle.
/// </summary>
public static class LayoutFrames
{
    /// <summary>A frame resolved: the layout's 0,0 in the plan (m) and its x axis's angle (degrees anticlockwise from the project's).</summary>
    public readonly record struct Placed(double X, double Y, double Angle)
    {
        public static readonly Placed Identity = new(0, 0, 0);
        public bool IsIdentity => Math.Abs(X) < 1e-12 && Math.Abs(Y) < 1e-12 && Math.Abs(Angle) < 1e-12;
        /// <summary>A layout point (m) in the plan.</summary>
        public Vec2 Place(double x, double y)
        {
            var (px, py) = LayoutFrame.Place(x, y, (X, Y, Angle));
            return new Vec2(px, py);
        }
        /// <summary>A layout direction (unit or not) in the plan: turned, not moved.</summary>
        public Vec2 Turn(Vec2 d)
        {
            var a = Angle * Math.PI / 180;
            var (c, s) = (Math.Cos(a), Math.Sin(a));
            return new Vec2(d.X * c - d.Y * s, d.X * s + d.Y * c);
        }
        /// <summary>A point of the plan in the layout's grid (m).</summary>
        public Vec2 Local(Vec2 p)
        {
            var a = -Angle * Math.PI / 180;
            var (c, s) = (Math.Cos(a), Math.Sin(a));
            var (dx, dy) = (p.X - X, p.Y - Y);
            return new Vec2(dx * c - dy * s, dx * s + dy * c);
        }
    }

    /// <summary>The frame a layout is placed by in this project: its own, the project's UCS (identity when it has none), or none.</summary>
    public static Placed Resolve(LayoutFrame? f, IModelView m)
    {
        if (f == null) return Placed.Identity;
        if (!f.Ucs) return new Placed(f.X, f.Y, f.Angle);
        return Location.Ucs(m) is { } u ? new Placed(u.Origin.X, u.Origin.Y, u.Angle) : Placed.Identity;
    }

    /// <summary>
    /// True north as the layout's grid sees it (degrees anticlockwise from the grid's +y): the project's, less the grid's turn, so
    /// a façade named S is the one facing south whichever way the grid is turned.
    /// </summary>
    public static double NorthInGrid(double projectNorth, Placed f) => projectNorth - f.Angle;

    /// <summary>The frame as readLayout answers it: {x, y, angle, ucs}; null when the layout lies on the project's axes.</summary>
    public static JsonObject? ToJson(LayoutFrame? f, Placed p) => f == null ? null : new JsonObject
    {
        ["x"] = Math.Round(p.X, 6), ["y"] = Math.Round(p.Y, 6), ["angle"] = Math.Round(p.Angle, 9), ["ucs"] = f.Ucs,
    };
}
