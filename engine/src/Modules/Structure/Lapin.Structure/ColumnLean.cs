using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A leaning column's tilt (docs/plan-slanted-members.md §3.2, S3, decision 3779): its axis through its base point
/// (<c>at</c>, at its base height <see cref="Z0"/>), tilted <see cref="Degrees"/> from vertical towards the plan direction
/// <see cref="Toward"/> (degrees from +x, absolute). Its section stays square to the axis, turned about it by <c>rotation</c>;
/// its height stays vertical.
/// <para>A leaning column is built as the plumb column it would be (its "plumb space": today's prism over its placed section,
/// with its ends level, square or attached) carried into the world by one affine map, <see cref="ToWorld"/>: the plan stretched
/// by 1 / cos θ along <see cref="Toward"/> about the base point (a section square to the tilted axis, seen in a level cut, is
/// that long), then sheared by tan θ per metre of height. Level planes stay level, planes stay planes, so a level, square or
/// attached end is exact; volumes grow by 1 / cos θ, so the body holds its section's area times its true length.</para>
/// </summary>
public sealed record ColumnTilt(double Degrees, double Toward, Vec2 At, double Z0)
{
    public double Rad => Degrees * Math.PI / 180;
    public double Cos => Math.Cos(Rad);
    public double Tan => Math.Tan(Rad);
    /// <summary>The plan direction it leans to (unit).</summary>
    public Vec2 E => new(Math.Cos(Toward * Math.PI / 180), Math.Sin(Toward * Math.PI / 180));
    /// <summary>Square to <see cref="E"/> in plan, to its left (the axis it tilts about).</summary>
    public Vec2 K => E.Perp;
    /// <summary>The axis's unit direction, up.</summary>
    public Vec3 Axis { get { var s = Math.Sin(Rad); return new Vec3(E.X * s, E.Y * s, Cos); } }

    /// <summary>How far in plan the axis is off its base point at height <paramref name="z"/>.</summary>
    public Vec2 Shift(double z) => E * ((z - Z0) * Tan);

    /// <summary>The axis's point at height <paramref name="z"/>.</summary>
    public Vec3 AxisAt(double z) => (At + Shift(z)).At(z);

    /// <summary>
    /// A vector of the plumb column turned with the axis, rigidly (about <see cref="K"/> by the lean): up goes to <see cref="Axis"/>,
    /// a level vector across the plumb section to one square to the tilted axis. What the reinforcement is laid by (S4): its loops
    /// and bars keep their true sizes, where <see cref="ToWorld"/> stretches the plan to give the level cut.
    /// </summary>
    public Vec3 Turn(Vec3 v)
    {
        var k = new Vec3(K.X, K.Y, 0);
        var (c, s) = (Cos, Math.Sin(Rad));
        return v * c + Vec3.Cross(k, v) * s + k * (Vec3.Dot(k, v) * (1 - c));
    }

    /// <summary>A point of the plumb column carried into the world.</summary>
    public Vec3 ToWorld(Vec3 y)
    {
        var w = y.Xy - At;
        var (a, b) = (Vec2.Dot(w, E), Vec2.Dot(w, K));
        var p = At + E * (a / Cos) + K * b + Shift(y.Z);
        return p.At(y.Z);
    }

    /// <summary>A point of the world as the plumb column's (the inverse of <see cref="ToWorld"/>).</summary>
    public Vec3 ToPlumb(Vec3 x)
    {
        var w = x.Xy - At - Shift(x.Z);
        var (a, b) = (Vec2.Dot(w, E) * Cos, Vec2.Dot(w, K));
        return (At + E * a + K * b).At(x.Z);
    }

    /// <summary>A body of the plumb column carried into the world (its normals worked out again).</summary>
    public Solid World(Solid s) => SolidBuilder.Transform(s, ToWorld);

    /// <summary>Plan points of the plumb column's section as the leaning column's level cut at height <paramref name="z"/>.</summary>
    public Vec2[] CutAt(IEnumerable<Vec2> placed, double z) => placed.Select(p => ToWorld(p.At(z)).Xy).ToArray();

    /// <summary>A world triangle a target's body was read as, in the plumb column's space (whether it looks down kept as it is).</summary>
    public BodySampler.Tri ToPlumb(BodySampler.Tri t)
    {
        var (a, b, c) = (ToPlumb(t.A), ToPlumb(t.B), ToPlumb(t.C));
        var was = Vec3.Cross(t.B - t.A, t.C - t.A).Z;
        var now = Vec3.Cross(b - a, c - a).Z;
        // The map keeps the winding; a face steep enough to turn over in plumb space looks the other way there.
        var down = was * now < 0 ? !t.Down : t.Down;
        return BodySampler.Of(a, b, c, down);
    }

    /// <summary>A plane in plumb space (z over its plan) through <paramref name="p"/> square to <paramref name="n"/> in the world.</summary>
    public ColumnPlane PlumbPlane(Vec3 p, Vec3 n)
    {
        var (u, v) = VecMath.PlaneBasis(n);
        return ColumnPlane.Of(ToPlumb(p), ToPlumb(p + u), ToPlumb(p + v));
    }

    /// <summary>A plumb-space plane as the world's: a point on it over the base point and its normal, up or down.</summary>
    public (Vec3 Point, Vec3 Normal) WorldPlane(ColumnPlane q, bool up)
    {
        var (a, b, c) = (ToWorld(At.At(q.Z(At))), ToWorld((At + new Vec2(1, 0)).At(q.Z(At + new Vec2(1, 0)))), ToWorld((At + new Vec2(0, 1)).At(q.Z(At + new Vec2(0, 1)))));
        var n = Vec3.Cross(b - a, c - a).Normalized();
        if (n.Z < 0) n = -n;
        return (a, up ? n : -n);
    }
}

/// <summary>
/// Columns' lean (docs/plan-slanted-members.md S3, decisions 3779, 4080–4081): <see cref="Key"/> degrees from vertical (0 to
/// <see cref="Max"/>; absent or 0: plumb, the column exactly as before), <see cref="TowardKey"/> the plan direction, degrees
/// from +x. Its ends are level (absent) or square to the axis (<see cref="BaseCutKey"/>, <see cref="TopCutKey"/>); an attached
/// end follows its target on the tilted axis. Stage 3 does not lean (and says so, the column standing plumb) a column with a
/// capital or a drop panel, with finish layers, with steel ends, or tapered.
/// </summary>
public static class ColumnLean
{
    public const string Key = "lean", TowardKey = "leanToward", BaseCutKey = "baseCut", TopCutKey = "topCut";
    public static readonly string[] Cuts = ["level", "square"];
    /// <summary>The steepest lean, degrees.</summary>
    public const double Max = 60;

    /// <summary>The lean asked for (degrees, clamped to 0..<see cref="Max"/>), with its direction (a negative lean leans the other way).</summary>
    public static (double Degrees, double Toward) Asked(Entity column)
    {
        var l = column.NumOrNull(Key) ?? 0;
        var t = column.NumOrNull(TowardKey) ?? 0;
        if (l < 0) (l, t) = (-l, t + 180);
        return (Math.Min(l, Max), t);
    }

    /// <summary>Whether the column holds a lean of its own (it may still be refused).</summary>
    public static bool Leans(Entity column) => column.Class == IfcClass.Column && Math.Abs(column.NumOrNull(Key) ?? 0) > 1e-9;

    /// <summary>Why a leaning column stands plumb in this stage; null when it leans (or does not ask to).</summary>
    public static string? Refused(IModelView m, Entity column)
    {
        if (!Leans(column) || column.Attrs["at"] is null || StoredBodies.Has(column)) return null;
        if (column.Attrs["steelEnds"] is JsonObject) return "A column with steel ends cannot lean yet: it stands plumb (its lean is kept).";
        if (column.Attrs[Taper.Key] is JsonObject) return "A tapered column cannot lean yet: it stands plumb (its lean is kept).";
        if (ColumnHeads.Of(m, column) != null) return "A column with a capital or a drop panel cannot lean yet: it stands plumb (its lean is kept).";
        if (Columns.Layers(m, column).Count > 0) return "A column with finish layers cannot lean yet: it stands plumb (its lean is kept).";
        return null;
    }

    /// <summary>The column's tilt as it is built; null for a plumb column and for one refused (<see cref="Refused"/>).</summary>
    public static ColumnTilt? Of(IModelView m, Entity column)
    {
        if (!Leans(column) || column.Attrs["at"] is null || StoredBodies.Has(column) || Refused(m, column) != null) return null;
        var (deg, toward) = Asked(column);
        if (deg < 1e-9) return null;
        return new ColumnTilt(deg, toward, Place.Point(column), Place.Elevation(m, column) + column.Num("baseOffset"));
    }

    /// <summary>The cut asked for at an end: level (absent, or anything but square) or square to the axis.</summary>
    public static string CutAt(Entity column, bool top) => column.Str(top ? TopCutKey : BaseCutKey) == "square" ? "square" : "level";

    /// <summary>
    /// How far in plan a leaning column's top may lie off its base point, worked out from its own attributes and its type's height
    /// only (no build): what a beam looking for columns near its axis widens its reach by for that column.
    /// </summary>
    public static double Reach(IModelView m, Entity column)
    {
        if (!Leans(column)) return 0;
        var (deg, _) = Asked(column);
        var h = column.NumOrNull("height") ?? Place.TypeOf(m, column.Id)?.NumOrNull("height") ?? Place.StoreyHeight(m, column);
        return Math.Abs(h) * Math.Tan(deg * Math.PI / 180);
    }

    /// <summary>The lean and its direction from a top point in plan and the column's height (the tool's second click): degrees.</summary>
    public static (double Lean, double Toward) FromTop(Vec2 at, Vec2 top, double height)
    {
        var d = top - at;
        if (d.Length < 1e-9 || !(height > 0)) return (0, 0);
        var lean = Math.Atan2(d.Length, height) * 180 / Math.PI;
        return (Math.Round(lean, 9), Math.Round(Math.Atan2(d.Y, d.X) * 180 / Math.PI, 9));
    }

    /// <summary>The lean arrow in plan (decision 3781): from the base point towards the top's, with its head; none when it is shorter than a centimetre.</summary>
    public static IEnumerable<PlanItem> Arrow(ColumnTilt t, double height)
    {
        var tip = t.At + t.Shift(t.Z0 + height);
        var len = (tip - t.At).Length;
        if (len < 0.01) yield break;
        var head = Math.Min(0.15, len / 3);
        var back = tip - t.E * head;
        yield return new PlanItem("symbol", false, [t.At, tip]);
        yield return new PlanItem("symbol", false, [back + t.K * (head / 2), tip, back - t.K * (head / 2)]);
    }
}
