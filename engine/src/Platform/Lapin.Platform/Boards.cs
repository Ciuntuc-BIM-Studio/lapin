using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A board's grain (docs/plan-woodworking.md §3.1, decision 1573): along the longest side of its face (the default, what nothing set
/// means), vertical, horizontal, or a drawn direction in the part's own axes. Stored as <c>grain</c>: a word, or <c>[x, y, z]</c>.
/// A furniture panel's grain led by one of its edges (decision 3188) is a drawn direction that also names that <see cref="Edge"/>
/// (left … top), so the lists say which edge rather than the vector.
/// </summary>
public sealed record Grain(string Mode, Vec3? Direction = null, string? Edge = null)
{
    public const string Longest = "longest", Vertical = "vertical", Horizontal = "horizontal", Drawn = "direction";
    public static readonly string[] Modes = [Longest, Vertical, Horizontal, Drawn];
    public static readonly Grain Default = new(Longest);

    /// <summary>A stored grain; null when there is none or it does not read.</summary>
    public static Grain? Read(JsonNode? n)
    {
        if (n is JsonArray { Count: 3 } a && a.Select(Json.Number).ToList() is [{ } x, { } y, { } z] && new Vec3(x, y, z) is var d && d.Length > 1e-9)
            return new Grain(Drawn, d.Normalized());
        return (n is JsonValue v && v.TryGetValue<string>(out var w) ? w : null) switch
        {
            Longest => Default, Vertical => new(Vertical), Horizontal => new(Horizontal),
            _ => null,
        };
    }

    /// <summary>A grain as given to a command: a word or three numbers; refused otherwise.</summary>
    public static Grain Check(JsonNode? n) => Read(n is JsonValue v && v.TryGetValue<string>(out var s) ? JsonValue.Create(s.Trim().ToLowerInvariant()) : n)
        ?? throw new CommandException("A grain is longest, vertical, horizontal, or a direction [x, y, z] in the part's axes.");

    public JsonNode ToJson() => Direction is { } d ? new JsonArray(d.X, d.Y, d.Z) : JsonValue.Create(Mode)!;

    /// <summary>How the lists write it.</summary>
    public string Label => Mode switch
    {
        Vertical => "Vertical", Horizontal => "Horizontal",
        Drawn when Edge is { Length: > 0 } e => $"Along its {e.ToLowerInvariant()} edge",
        Drawn when Direction is { } d => FormattableString.Invariant($"Drawn ({d.X:0.##}, {d.Y:0.##}, {d.Z:0.##})"),
        _ => "Longest side",
    };
}

/// <summary>
/// A board as measured from its body (<see cref="Boards.Measure"/>): its length along the grain, its width across it and its thickness
/// through it (metres); the three directions in the world (<see cref="Along"/> × <see cref="Across"/> = <see cref="Normal"/>), and the
/// corner where the three least extents meet.
/// </summary>
public sealed record BoardSize(double Length, double Width, double Thickness, Vec3 Along, Vec3 Across, Vec3 Normal, Vec3 Corner);

/// <summary>What a module says of one of its parts as a board: its grain, its part type, the part's own axes, whether the grain was set.</summary>
public sealed record BoardFacts(Grain Grain, string? PartType, Vec3 X, Vec3 Z, bool GrainSet);

/// <summary>A module's boards (Studio's placed parts and solids): the facts of a part of an element, null when it is not a board of theirs.</summary>
public interface IBoardFacts
{
    BoardFacts? Of(IModelView m, Entity e, GeometryPart part);
}

/// <summary>
/// Boards measured from their bodies (docs/plan-woodworking.md, decision 1573): the thickness through the largest faces, the face's
/// axes along its own edges where the box is least, the grain on the face as asked; and a board laid flat (STEP for CNC).
/// </summary>
public static class Boards
{
    static double Extent(Solid s, Vec3 axis, out double min)
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
        foreach (var v in s.Vertices) { var d = Vec3.Dot(v, axis); if (d < lo) lo = d; if (d > hi) hi = d; }
        min = lo;
        return s.Vertices.Length == 0 ? 0 : hi - lo;
    }

    static Vec3 Unit(Vec3 v) => v.Normalized();

    /// <summary>The face normal whose faces (either way) are the largest in all: a board's two big faces.</summary>
    static Vec3 ThicknessAxis(Solid s)
    {
        var clusters = new List<(Vec3 N, double Area)>();
        foreach (var f in s.Faces)
        {
            var pts = f.Outer.Select(i => s.Vertices[i]).ToArray();
            var area = VecMath.NewellNormal(pts).Length;
            foreach (var h in f.Holes) area -= VecMath.NewellNormal(h.Select(i => s.Vertices[i]).ToArray()).Length;
            if (f.Normal.Length < 1e-9 || area <= 0) continue;
            var n = Unit(f.Normal);
            var k = clusters.FindIndex(c => Math.Abs(Vec3.Dot(c.N, n)) > 0.9995);
            if (k >= 0) clusters[k] = (clusters[k].N, clusters[k].Area + area);
            else clusters.Add((n, area));
        }
        if (clusters.Count == 0) return Vec3.UnitZ;
        // Equal areas (a cube): the first, so the answer is the same each time.
        var best = clusters[0];
        foreach (var c in clusters) if (c.Area > best.Area * (1 + 1e-9)) best = c;
        return best.N;
    }

    /// <summary>
    /// A board's sizes: its thickness along the normal of its largest faces; on its face, <i>up</i> is the part's Z laid on it (on a lying
    /// board the part's Y, front to back) and the axes tried are up and the face's own edge directions, the box of least area kept;
    /// the grain then along the longer side (longest), along up (vertical), across it (horizontal) or along the drawn direction laid on the face.
    /// </summary>
    public static BoardSize Measure(Solid s, Vec3 partX, Vec3 partZ, Grain grain)
    {
        var n = ThicknessAxis(s);
        partX = Unit(partX);
        partZ = Unit(partZ);
        var partY = Unit(Vec3.Cross(partZ, partX));
        Vec3 OnFace(Vec3 d) => d - n * Vec3.Dot(d, n);
        var upZ = OnFace(partZ);
        var up = upZ.Length > 0.5 ? Unit(upZ) : Unit(OnFace(partY).Length > 1e-6 ? OnFace(partY) : OnFace(partX));
        // The face's axes: up, and the edges of faces lying on the face's plane, the least box kept (ties: up).
        var candidates = new List<Vec3> { up };
        foreach (var f in s.Faces)
        {
            if (f.Normal.Length < 1e-9 || Math.Abs(Vec3.Dot(Unit(f.Normal), n)) < 0.9995) continue;
            for (var i = 0; i < f.Outer.Length; i++)
            {
                var e = OnFace(s.Vertices[f.Outer[(i + 1) % f.Outer.Length]] - s.Vertices[f.Outer[i]]);
                if (e.Length < 1e-6) continue;
                e = Unit(e);
                if (candidates.All(c => Math.Abs(Vec3.Dot(c, e)) < 0.99999 && Math.Abs(Vec3.Dot(Vec3.Cross(n, c), e)) < 0.99999)) candidates.Add(e);
                if (candidates.Count > 64) break;
            }
        }
        var (a, aLen, bLen) = (up, 0.0, 0.0);
        var least = double.PositiveInfinity;
        foreach (var c in candidates)
        {
            var la = Extent(s, c, out _);
            var lb = Extent(s, Unit(Vec3.Cross(n, c)), out _);
            if (la * lb < least * (1 - 1e-9)) { least = la * lb; (a, aLen, bLen) = (c, la, lb); }
        }
        var b = Unit(Vec3.Cross(n, a));
        // The face's up and across: the least box's axis nearest the part's up.
        var (faceUp, faceAcross) = Math.Abs(Vec3.Dot(a, up)) >= Math.Abs(Vec3.Dot(b, up)) ? (a, b) : (b, a);
        Vec3 along = grain.Mode switch
        {
            Grain.Vertical => faceUp,
            Grain.Horizontal => faceAcross,
            Grain.Drawn when grain.Direction is { } d && OnFace(partX * d.X + partY * d.Y + partZ * d.Z) is var g && g.Length > 1e-6 => Unit(g),
            _ => aLen >= bLen - 1e-9 ? a : b,
        };
        // A direction each way is one grain: point it up, else along the part's X, so the same board says the same each time.
        var (dz, dx, dy) = (Vec3.Dot(along, partZ), Vec3.Dot(along, partX), Vec3.Dot(along, partY));
        if (dz < -1e-6 || Math.Abs(dz) <= 1e-6 && (dx < -1e-6 || Math.Abs(dx) <= 1e-6 && dy < 0)) along = -along;
        var across = Unit(Vec3.Cross(n, along));
        var length = Extent(s, along, out var minAlong);
        var width = Extent(s, across, out var minAcross);
        var thickness = Extent(s, n, out var minN);
        var corner = along * minAlong + across * minAcross + n * minN;
        return new BoardSize(length, width, thickness, along, across, n, corner);
    }

    /// <summary>
    /// A board laid flat for a nesting program: its grain along X, across it Y, its thickness up Z, its corner at <paramref name="at"/>.
    /// (along, across, normal) is right-handed, so the faces keep their outward way.
    /// </summary>
    public static Solid Flat(Solid s, BoardSize b, Vec3 at)
    {
        Vec3 Map(Vec3 v) { var d = v - b.Corner; return new Vec3(Vec3.Dot(d, b.Along), Vec3.Dot(d, b.Across), Vec3.Dot(d, b.Normal)) + at; }
        Vec3 Dir(Vec3 v) => new(Vec3.Dot(v, b.Along), Vec3.Dot(v, b.Across), Vec3.Dot(v, b.Normal));
        return new Solid([.. s.Vertices.Select(Map)], [.. s.Faces.Select(f => f with { Normal = Dir(f.Normal) })], s.Tag);
    }

    /// <summary>A length in whole millimetres, as the cut lists write it.</summary>
    public static string Mm(double metres) => Math.Round(metres * 1000).ToString("0", CultureInfo.InvariantCulture);
}

/// <summary>
/// One board of the model (a body of a placed part or of a solid): its element, its part, its name, material, size, grain, part type
/// and assembly. <see cref="BoardList.Of"/> lists them; the part list (Studio) and STEP by property read them.
/// </summary>
public sealed record BoardRow(Entity Element, GeometryPart Part, int Index, string Board, string? MaterialId, string Material, BoardSize Size, Grain Grain, bool GrainSet, string? PartType, string? Assembly)
{
    /// <summary>The board's own fields for a condition or a grouping, read before its element's (<see cref="ElementFields.Own"/>): sizes in millimetres.</summary>
    public IReadOnlyDictionary<string, FieldValue> Fields()
    {
        FieldValue Mm(double v) { var r = Math.Round(v * 1000, 1); return new FieldValue(r, r.ToString("0.#", CultureInfo.InvariantCulture)); }
        var d = new Dictionary<string, FieldValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["Material"] = FieldValue.OfText(Material), ["Thickness"] = Mm(Size.Thickness), ["Length"] = Mm(Size.Length), ["Width"] = Mm(Size.Width),
            ["Part type"] = FieldValue.OfText(PartType), ["PartType"] = FieldValue.OfText(PartType), ["Grain"] = FieldValue.OfText(Grain.Label),
            ["Board"] = FieldValue.OfText(Board), ["Part"] = FieldValue.OfText(Element.Name), ["Assembly"] = FieldValue.OfText(Assembly),
        };
        return d;
    }
}

/// <summary>The model's boards: every part a module answers for as a board (<see cref="IBoardFacts"/>), or every body of the elements given.</summary>
public static class BoardList
{
    /// <summary>
    /// The boards of <paramref name="elements"/> (null: the model's): the parts a module says are boards; with <paramref name="any"/>,
    /// every other body too, measured along its longest side in the world's axes (a STEP export of any element by board).
    /// </summary>
    public static List<BoardRow> Of(IQueryContext q, IEnumerable<Entity>? elements = null, bool any = false)
    {
        var m = q.Model;
        var sources = q.Services.All<IBoardFacts>();
        var rows = new List<BoardRow>();
        foreach (var e in (elements ?? m.Entities).ToList())
        {
            ElementGeometry? geo;
            try { geo = q.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
            if (geo == null) continue;
            var group = Groups.Of(m, e.Id);
            for (var i = 0; i < geo.Parts.Count; i++)
            {
                var p = geo.Parts[i];
                if (p.Solid.Faces.Length == 0) continue;
                BoardFacts? facts = null;
                foreach (var src in sources) if ((facts = src.Of(m, e, p)) != null) break;
                if (facts == null && !any) continue;
                facts ??= new BoardFacts(Grain.Default, null, new Vec3(1, 0, 0), Vec3.UnitZ, false);
                var size = Boards.Measure(p.Solid, facts.X, facts.Z, facts.Grain);
                var material = p.Material != null && m.Get(p.Material) is { } mat ? mat.Name : "";
                rows.Add(new BoardRow(e, p, i, geo.Parts.Count == 1 && p.Name == e.Name ? e.Name : p.Name, p.Material, material, size, facts.Grain, facts.GrainSet, facts.PartType, group?.Name));
            }
        }
        return rows;
    }
}
