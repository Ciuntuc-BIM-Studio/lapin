using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall whose thickness varies along its length (forum topic 336, historic buildings; docs/plan-tapered-walls.md, stage L3,
/// decisions 1060 and 1480): Archicad's trapezoid wall. A straight wall's <see cref="Key"/> (its thickness at its end, metres;
/// on the wall only, a type has no length) makes it thinner or thicker from its start to its end; its start keeps the thickness
/// its layers give. Its faces stay vertical planes, so each layer is still a prism, over a trapezoid instead of a rectangle.
/// <list type="bullet">
/// <item>Which face stays as drawn (<see cref="WallTaper.FaceKey"/>, shared with the taper over the height): the first layer's
/// (<c>first</c>), the last one's (<c>last</c>) or neither, both moving by half (<c>centre</c>, the axis staying on the core's
/// middle all along). When the wall has none of its own, the face its kept reference line is on, as in Archicad: a reference on
/// the exterior side keeps <c>first</c>, on the interior side <c>last</c>, on the core's centre <c>centre</c>; a wall that keeps
/// no reference line keeps its exterior face (<c>first</c>).</item>
/// <item>Which layer takes the change (<see cref="WallTaper.LayerKey"/>): the core when none is given. The finishes keep their
/// thickness and follow their face (measured normal to it, so across the axis they are thickness / cos φ wide).</item>
/// </list>
/// The axis stays the straight line the wall was drawn on. Built as every wall is (<see cref="Walls.LayoutOf"/>): its section's
/// band edges carry how far they move across per metre along (<see cref="Walls.Band.KFrom"/>, <see cref="Walls.Band.KTo"/>)
/// and the joins follow the faces' real lines (<see cref="JoinWall.KMin"/>, <see cref="JoinWall.KMax"/>). Absent, or equal to
/// the start's thickness, nothing changes: the wall is built exactly as it was.
/// Stage L3 does not taper along a curved wall, nor one that leans or tapers over its height (it keeps its thickness, with a
/// problem saying why), nor leaves the tapering layer under <see cref="WallTaper.MinLayer"/> at either end.
/// </summary>
public static class WallWedge
{
    public const string Key = "thicknessEnd";
    public const string Centre = "centre";
    /// <summary>The faces that can stay as drawn along the wall.</summary>
    public static readonly string[] Faces = [WallTaper.First, WallTaper.Last, Centre];

    /// <summary>
    /// A wall's taper along its length as it is built: its section's band edges at its drawn start and how far each moves across
    /// per metre along the axis (<see cref="Edges"/>, in the order of <see cref="Walls.SectionPlumb"/>), the tapering band, the
    /// faces' slopes (min and max across the axis), its axis length and its thickness at the start and at the end.
    /// </summary>
    public sealed record Wedge(IReadOnlyList<(double From, double KFrom, double To, double KTo)> Edges, int Layer, double KMin, double KMax, double Length, double Start, double End)
    {
        /// <summary>The bands as built: at the drawn start, each edge with its slope.</summary>
        public IReadOnlyList<Walls.Band> Apply(IReadOnlyList<Walls.Band> bands) =>
            [.. bands.Select((b, i) => i < Edges.Count ? b with { From = Edges[i].From, To = Edges[i].To, KFrom = Edges[i].KFrom, KTo = Edges[i].KTo } : b)];

        /// <summary>Its thickness at <paramref name="x"/> along the axis from its drawn start.</summary>
        public double ThicknessAt(double x) => Start + (End - Start) * x / Length;

        /// <summary>Its faces across the axis at <paramref name="x"/> along it.</summary>
        public (double Min, double Max) FacesAt(double x) =>
            (Edges.Min(e => e.From + e.KFrom * x), Edges.Max(e => e.To + e.KTo * x));

        /// <summary>A band's thickness as its quantities give it: the tapering layer's mean, every other layer's normal one.</summary>
        public double Width(int i) => i == Layer
            ? (Edges[i].To - Edges[i].From) + (Edges[i].KTo - Edges[i].KFrom) * Length / 2
            : (Edges[i].To - Edges[i].From) / Math.Sqrt(1 + Edges[i].KFrom * Edges[i].KFrom);

        /// <summary>The wall's mean thickness.</summary>
        public double MeanThickness => (Start + End) / 2;
    }

    /// <summary>The thickness at the end set on the wall; null when it has none.</summary>
    public static double? EndOf(Entity wall) => wall.Class == IfcClass.Wall ? wall.NumOrNull(Key) : null;

    /// <summary>Whether the wall is asked to taper along its length: a thickness at its end other than its start's.</summary>
    public static bool Wanted(IModelView m, Entity wall)
    {
        if (EndOf(wall) is not { } end) return false;
        var bands = Walls.SectionPlumb(m, wall);
        return bands.Count > 0 && Math.Abs(end - (bands.Max(b => b.To) - bands.Min(b => b.From))) > 1e-9;
    }

    /// <summary>The face that stays as drawn: the wall's own, else the side its kept reference line is on, else the first layer's.</summary>
    public static string FaceOf(IModelView m, Entity wall)
    {
        if (wall.Str(WallTaper.FaceKey) is { } own && Faces.Contains(own)) return own;
        if (wall.Attrs[WallReference.Key] is not JsonObject) return WallTaper.First;
        var r = WallReference.Stored(wall);
        if (r == null) return Centre;
        var bands = Walls.SectionPlumb(m, wall);
        double y;
        try { y = WallReference.LeftOf(bands, r.Value); }
        catch (CommandException) { return WallTaper.First; }
        var core = bands.Any(b => b.Core) ? bands.Where(b => b.Core).ToList() : [bands.MaxBy(b => b.To - b.From)];
        var mid = (core.Min(b => b.From) + core.Max(b => b.To)) / 2;
        if (Math.Abs(y - mid) < 1e-6) return Centre;
        var firstAtMin = bands[0].From <= bands[^1].From + 1e-12;
        return (y < mid) == firstAtMin ? WallTaper.First : WallTaper.Last;
    }

    /// <summary>The wedge the wall is built with; null for a wall of one thickness along its length, or one stage L3 cannot build (<see cref="Problem"/>).</summary>
    public static Wedge? Of(IModelView m, Entity wall)
    {
        if (!Wanted(m, wall) || Refusal(m, wall) != null) return null;
        return Build(m, wall, out _);
    }

    /// <summary>The problem a wall asked to taper along its length that stage L3 cannot build shows; null for every other wall.</summary>
    public static string? Problem(IModelView m, Entity wall)
    {
        if (!Wanted(m, wall)) return null;
        if (Refusal(m, wall) is { } refused) return refused;
        Build(m, wall, out var why);
        return why;
    }

    /// <summary>Why stage L3 cannot taper this wall along its length; null when it can.</summary>
    public static string? Refusal(IModelView m, Entity wall)
    {
        const string stays = "it keeps its thickness (Thickness at end empty)";
        if (PathCurve.Of(wall).IsArc) return $"A curved wall cannot vary in thickness along its length yet: {stays}.";
        if (WallTaper.Wanted(m, wall)) return $"A wall tapered over its height cannot vary in thickness along its length as well yet: {stays}.";
        if (Math.Abs(WallLean.Angle(m, wall)) > 1e-9) return $"A leaning wall cannot vary in thickness along its length yet: {stays}.";
        if ((Walls.End(wall) - Walls.Start(wall)).Length < 1e-3) return $"The wall has no length: {stays}.";
        return null;
    }

    static Wedge? Build(IModelView m, Entity wall, out string? problem)
    {
        problem = null;
        var bands = Walls.SectionPlumb(m, wall);
        var length = (Walls.End(wall) - Walls.Start(wall)).Length;
        if (bands.Count == 0 || EndOf(wall) is not { } end) return null;
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        var start = yMax - yMin;
        var change = end - start;
        var firstAtMin = bands[0].From <= bands[^1].From + 1e-12;
        var face = FaceOf(m, wall);
        // How far each face moves across per metre along the axis.
        var (kMin, kMax) = face == Centre ? (-change / 2 / length, change / 2 / length)
            : (face == WallTaper.First) == firstAtMin ? (0d, change / length) : (-change / length, 0d);
        var layer = WallTaper.LayerOf(m, wall) is { } asked ? bands.ToList().FindIndex(b => b.Index == asked) : -1;
        if (layer < 0)
        {
            if (WallTaper.LayerOf(m, wall) is { } missing) problem = $"The wall has no layer {missing + 1} to taper: its core tapers.";
            layer = Math.Max(0, bands.ToList().FindIndex(b => b.Core));
        }
        // Each layer on the min side of the tapering one follows the min face, each on the max side the max face, at its normal
        // thickness (across the axis, its distance from that face over cos φ); the tapering layer takes what is left between them.
        var (cMin, cMax) = (Math.Sqrt(1 + kMin * kMin), Math.Sqrt(1 + kMax * kMax));
        var t = bands[layer];
        double Low(double y) => kMin == 0 ? y : yMin + (y - yMin) * cMin;
        double High(double y) => kMax == 0 ? y : yMax - (yMax - y) * cMax;
        var edges = new (double From, double KFrom, double To, double KTo)[bands.Count];
        for (var i = 0; i < bands.Count; i++)
        {
            var b = bands[i];
            if (i == layer) continue;
            edges[i] = b.To <= t.From + 1e-9 ? (Low(b.From), kMin, Low(b.To), kMin) : (High(b.From), kMax, High(b.To), kMax);
        }
        edges[layer] = (Low(t.From), kMin, High(t.To), kMax);
        var (s0, s1) = (edges[layer].To - edges[layer].From, edges[layer].To + edges[layer].KTo * length - edges[layer].From - edges[layer].KFrom * length);
        if (s0 < WallTaper.MinLayer - 1e-9 || s1 < WallTaper.MinLayer - 1e-9)
        {
            problem = $"A thickness at the end of {end:0.###} m leaves its tapering layer ({t.Name}) less than {WallTaper.MinLayer * 1000:0} mm: the wall keeps its thickness.";
            return null;
        }
        return new Wedge(edges, layer, kMin, kMax, length, start, end);
    }

    /// <summary>The wall's section as built when it tapers along its length: <paramref name="bands"/> with their edges' slopes; as they are else.</summary>
    internal static IReadOnlyList<Walls.Band> Sectioned(IModelView m, Entity wall, IReadOnlyList<Walls.Band> bands) =>
        EndOf(wall) != null && Of(m, wall) is { } w ? w.Apply(bands) : bands;

    /// <summary>The slope (across per metre along) of the edge of <paramref name="bands"/> at <paramref name="y"/>; inside a band, its edges' share; 0 for a wall of one thickness.</summary>
    public static double SlopeAt(IReadOnlyList<Walls.Band> bands, double y)
    {
        if (!bands.Any(b => b.KFrom != 0 || b.KTo != 0)) return 0;
        foreach (var b in bands)
        {
            if (Math.Abs(b.From - y) < 1e-9) return b.KFrom;
            if (Math.Abs(b.To - y) < 1e-9) return b.KTo;
        }
        foreach (var b in bands)
            if (y > b.From && y < b.To) return b.KFrom + (b.KTo - b.KFrom) * (y - b.From) / (b.To - b.From);
        return y <= bands.Min(b => b.From) ? bands.MinBy(b => b.From).KFrom : bands.MaxBy(b => b.To).KTo;
    }

    /// <summary>Sets (or, for null, clears) a wall's thickness at its end from a command's arguments.</summary>
    public static void Set(JsonObject attrs, JsonObject a)
    {
        if (!a.ContainsKey(Key)) return;
        if (a[Key] is null) { attrs.Remove(Key); return; }
        var v = Json.Number(a[Key]) ?? throw new CommandException("Thickness at end is a length in metres.");
        if (!double.IsFinite(v) || v < WallTaper.MinLayer || v > 10) throw new CommandException($"Thickness at end is between {WallTaper.MinLayer} m and 10 m.");
        attrs[Key] = v;
    }
}
