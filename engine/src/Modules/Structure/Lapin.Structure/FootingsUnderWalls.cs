using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// Strip foundations under walls (decision 5253): one strip foundation per wall, its axis on the centre of the wall's
/// load-bearing core (its core layer, else its thickest; the whole wall when it has no layers), so the foundation's core
/// (laid on its axis) and its footing (centred on it) stand right under the wall's core whatever the wall's reference line.
/// Straight core lines meeting at a corner or a T are trimmed or extended to where they cross, so the foundations' axes meet
/// there and join as walls do. The foundation stands on the storey asked for, else the one under the walls' (the highest
/// lower), else the walls' own, its top at the wall's base: its own offset from the storey (the footing's
/// <c>offset</c>) makes up what its type's bottom and heights leave. A wall's foundation remembers the wall
/// (<c>underWall</c>): run again, it is moved where the wall now is, keeping its id.
/// </summary>
public static class FootingsUnderWalls
{
    public const string Key = "underWall";

    /// <summary>A wall's core centre line: its ends, its arc's rise, and how thick the wall is (how far a corner may be from its ends).</summary>
    public sealed record CoreLine(Entity Wall, Vec2 Start, Vec2 End, double Rise, double Thickness);

    /// <summary>The centre of a wall's load-bearing core, across its axis (left positive); null when the wall has no body across it.</summary>
    public static (double Centre, double Thickness)? CoreOf(IModelView m, Entity wall, IPathElements? paths)
    {
        if (LayerSets.BandsOf(m, wall.Id) is { Count: > 0 } bands)
        {
            var core = bands.FirstOrDefault(b => b.Core);
            if (!(core.To - core.From > 1e-9)) core = bands.MaxBy(b => b.To - b.From);
            return ((core.From + core.To) / 2, bands.Max(b => b.To) - bands.Min(b => b.From));
        }
        if (paths?.FrameOf(wall, m) is { } f && f.YMax - f.YMin > 1e-9) return ((f.YMin + f.YMax) / 2, f.YMax - f.YMin);
        return null;
    }

    /// <summary>The wall's core line, its axis moved across to its core's centre (an arc kept concentric).</summary>
    public static CoreLine? LineOf(IModelView m, Entity wall, IPathElements? paths)
    {
        if (wall.Attrs["start"] is not JsonArray || wall.Attrs["end"] is not JsonArray || CoreOf(m, wall, paths) is not { } core) return null;
        var c = PathCurve.Of(wall);
        if (c.Chord < 1e-3) return null;
        var y = core.Centre;
        if (!c.IsArc) return new CoreLine(wall, c.At(0, y), c.At(c.Length, y), 0, core.Thickness);
        // A left offset moves away from the centre of an arc bulging left (rise > 0): its radius grows, its rise with it.
        var r = c.Radius;
        var r2 = r + Math.Sign(c.Rise) * y;
        if (r2 < 1e-3) return null;
        return new CoreLine(wall, c.At(0, y), c.At(c.Length, y), c.Rise * r2 / r, core.Thickness);
    }

    /// <summary>
    /// The straight core lines' ends trimmed or extended to where they cross another's: an end within the walls' thickness (the
    /// thicker's, and 5 cm) of the crossing, the crossing on the other's line or as near its ends, goes to the crossing; of
    /// several, the nearest. Two ends going to one crossing make an L, one a T. Lines nearly parallel (under ~3°) never cross.
    /// </summary>
    public static List<CoreLine> Meet(IReadOnlyList<CoreLine> lines)
    {
        var ends = lines.Select(l => new[] { l.Start, l.End }).ToArray();
        var best = lines.Select(_ => new[] { double.PositiveInfinity, double.PositiveInfinity }).ToArray();
        for (var i = 0; i < lines.Count; i++)
            for (var j = 0; j < lines.Count; j++)
            {
                if (i == j || lines[i].Rise != 0 || lines[j].Rise != 0) continue;
                var (a, b) = (lines[i].Start, lines[i].End);
                var (c, d) = (lines[j].Start, lines[j].End);
                var (u, v) = (b - a, d - c);
                var cross = Vec2.Cross(u, v);
                if (Math.Abs(cross) < 0.05 * u.Length * v.Length) continue;
                var t = Vec2.Cross(c - a, v) / cross;
                var p = a + u * t;
                var reach = Math.Max(lines[i].Thickness, lines[j].Thickness) + 0.05;
                // The crossing on the other's line, or within reach past its ends.
                var s = Vec2.Dot(p - c, v.Normalized());
                if (s < -reach || s > v.Length + reach) continue;
                for (var k = 0; k < 2; k++)
                {
                    var dist = ((k == 0 ? a : b) - p).Length;
                    if (dist <= reach && dist < best[i][k]) { best[i][k] = dist; ends[i][k] = p; }
                }
            }
        return lines.Select((l, i) => (ends[i][1] - ends[i][0]).Length < 1e-3 ? l : l with { Start = ends[i][0], End = ends[i][1] }).ToList();
    }

    /// <summary>How high a strip foundation of the type stands from its bottom: its footing and its stem, or its profile's top.</summary>
    public static double Height(IModelView m, Entity type) =>
        StripFootings.ProfileOf(m, type) is { } p ? p.Bounds.Item4 : type.Num("footingHeight", 0.4) + type.Num("stemHeight", 1.4);

    /// <summary>The walls a command means: those named, else every wall of the storey given, else of the ground floor (the storey nearest ±0,00).</summary>
    public static List<Entity> Walls(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var named = Args.Ids(a).Concat((a["wallIds"] as JsonArray)?.Select(x => (string?)x).OfType<string>() ?? []).Distinct().ToList();
        if (named.Count > 0)
            return named.Select(id => m.Get(id) is { Class: IfcClass.Wall } w ? w : throw new CommandException("Only walls are founded: select the walls to put strip foundations under.")).ToList();
        var storey = (string?)a["storeyId"] is { } sid ? Spatial.Require(m, sid, IfcClass.BuildingStorey)
            : Spatial.Storeys(m).MinBy(s => Math.Abs(s.Num("elevation"))) ?? throw new CommandException("The project has no storey.");
        return m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure).Where(e => e.Class == IfcClass.Wall).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The command: a strip foundation under each wall, or the one it has moved under it again. Returns the foundations' ids, in
    /// the walls' order, and the walls skipped (no body, too short, curved into nothing).
    /// </summary>
    public static JsonObject Found(ICommandContext ctx, JsonObject a, IPathElements paths, JoinStyle style)
    {
        var m = ctx.Model;
        var walls = Walls(ctx, a);
        if (walls.Count == 0) throw new CommandException("There are no walls to put foundations under: select them, or name their storey.");
        var skipped = new JsonArray();
        var lines = new List<CoreLine>();
        foreach (var w in walls)
            if (LineOf(m, w, paths) is { } l) lines.Add(l);
            else skipped.Add((JsonNode)w.Id);
        lines = Meet(lines);
        var stem = a["stem"] is JsonValue sv && sv.TryGetValue<bool>(out var sb) ? sb : (bool?)null;
        var type = stem == false && (string?)a["typeId"] == null ? StripFootings.FootingAloneType(ctx)
            : Lapin.Structure.Place.TypeFor(ctx, a, IfcClass.FootingType, () => StripFootings.DefaultType(ctx), StripFootings.IsStrip);
        var height = Height(m, type);
        var ids = new JsonArray();
        var existing = m.OfClass(IfcClass.Footing).Where(f => f.Str(Key) != null).GroupBy(f => f.Str(Key)!).ToDictionary(g => g.Key, g => g.First());
        foreach (var l in lines)
        {
            var wallStorey = Spatial.StoreyOf(m, l.Wall.Id);
            var storey = (string?)a["foundationStoreyId"] is { } fs ? Spatial.Require(m, fs, IfcClass.BuildingStorey)
                : wallStorey == null ? Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey.")
                : Spatial.Storeys(m).Where(s => s.Num("elevation") < wallStorey.Num("elevation") - 1e-6).MaxBy(s => s.Num("elevation")) ?? wallStorey;
            // The top at the wall's base: the storey's level, the type's bottom and heights, and the foundation's own offset for the rest.
            var top = Spatial.Base(m, l.Wall);
            var offset = Math.Round(top - (storey.Num("elevation") + type.Num("bottom", -1.8) + height), 9);
            if (existing.TryGetValue(l.Wall.Id, out var was) && ctx.Model.Get(was.Id) is { } f)
            {
                var attrs = f.CloneAttrs();
                attrs["start"] = Lapin.Structure.Place.Json2(l.Start);
                attrs["end"] = Lapin.Structure.Place.Json2(l.End);
                if (l.Rise != 0) attrs[PathCurve.Key] = Math.Round(l.Rise, 9); else attrs.Remove(PathCurve.Key);
                if (Math.Abs(offset) > 1e-9) attrs["offset"] = offset; else attrs.Remove("offset");
                ctx.Replace(f.With(attrs: attrs));
                if (Spatial.StoreyOf(ctx.Model, f.Id)?.Id != storey.Id) Spatial.Contain(ctx, storey.Id, f.Id);
                if (Lapin.Structure.Place.TypeOf(ctx.Model, f.Id)?.Id != type.Id) StripFootings.SetType(ctx, ctx.Model.Get(f.Id)!, type);
                ids.Add((JsonNode)f.Id);
                continue;
            }
            var made = StripFootings.Add(ctx, paths, storey, l.Start, l.End, type, style, l.Rise);
            var mine = made.CloneAttrs();
            mine[Key] = l.Wall.Id;
            if (Math.Abs(offset) > 1e-9) mine["offset"] = offset;
            ctx.Replace(made.With(attrs: mine));
            ids.Add((JsonNode)made.Id);
        }
        // Joined once all stand where they go (one moved again may now meet another).
        foreach (var id in ids.Select(x => (string)x!)) Joins.Auto(ctx, paths, id, style);
        return new JsonObject { ["ids"] = ids, ["skipped"] = skipped, ["typeId"] = type.Id };
    }
}
