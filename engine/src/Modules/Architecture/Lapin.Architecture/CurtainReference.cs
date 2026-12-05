using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A curtain wall's reference line (forum topic 380, decision 1174), as walls have theirs (<see cref="WallReference"/>): the axis
/// stays on the members' centre (where the grid, the cut through a host wall and every key are laid), and the line the wall is drawn
/// on, snapped and dragged by is beside it: its <c>centre</c> (the axis, none kept), its <c>exteriorFace</c> or <c>interiorFace</c>
/// (the outer or inner face of its deepest member, out of the building being the axis' right, its left when flipped), or an
/// <c>offset</c> (metres left of the axis). Derived on every ask from the type; kept: when the type changes the wall grows round
/// the line, and flipped it turns round it. The boundary drawn in elevation (Profile…) is the same whatever the line.
/// </summary>
public static class CurtainReference
{
    public const string Key = WallReference.Key;
    /// <summary>A curtain wall mirrored across its axis (out of the building on its left).</summary>
    public const string FlippedKey = "flipped";

    public static readonly string[] Kinds = ["centre", "exteriorFace", "interiorFace", "offset"];

    public readonly record struct Line(string Kind, double Offset = 0)
    {
        public bool IsCentre => Kind == "centre" || Kind == "offset" && Math.Abs(Offset) < 1e-12;

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["kind"] = Kind };
            if (Kind == "offset") o["offset"] = Math.Round(Offset, 9);
            return o;
        }
    }

    /// <summary>A line as asked: a name, or {kind, offset?}; the walls' names for the same lines are taken too.</summary>
    public static Line Parse(JsonNode? n)
    {
        var kind = n is JsonObject o ? (string?)o["kind"] : n is JsonValue v && v.TryGetValue<string>(out var t) ? t : null;
        kind = kind switch
        {
            null or "" or "centre" or "center" or "coreCentre" => "centre",
            "exteriorFace" or "exterior" or "outer" => "exteriorFace",
            "interiorFace" or "interior" or "inner" => "interiorFace",
            "offset" => "offset",
            _ => throw new CommandException("A curtain wall's reference line is its centre, its exterior or interior face, or an offset."),
        };
        if (kind != "offset") return new Line(kind);
        var off = Json.Number((n as JsonObject)?["offset"]) ?? throw new CommandException("Give the reference line's offset from the curtain wall's centre.");
        if (!double.IsFinite(off) || Math.Abs(off) > 10) throw new CommandException("A curtain wall's reference line is at most 10 m off its centre.");
        return new Line(kind, off);
    }

    /// <summary>The line the wall keeps; null: its centre.</summary>
    public static Line? Stored(Entity w)
    {
        if (w.Attrs[Key] is not JsonObject o) return null;
        try { var r = Parse(o); return r.IsCentre ? null : r; }
        catch (CommandException) { return null; }
    }

    /// <summary>1, or −1 for a flipped curtain wall: which way out of the building lies (the axis' right, times this).</summary>
    public static double Side(Entity w) => w.Bool(FlippedKey) ? -1 : 1;

    /// <summary>How far its members reach out of the building and into it from the axis (the deepest of each, ≥ 0).</summary>
    public static (double Exterior, double Interior) Faces(CurtainSpec spec)
    {
        var sections = new List<CurtainSection> { spec.Mullion, spec.Transom };
        if (spec.Boundary is { } b) sections.Add(b);
        if (spec.EdgeRails is { } er) sections.Add(er);
        var half = spec.PanelThickness / 2;
        return (Math.Max(half, sections.Max(s => s.Offset + s.Depth / 2)), Math.Max(half, sections.Max(s => s.Depth / 2 - s.Offset)));
    }

    /// <summary>How far left of the axis the line lies, for a wall of <paramref name="spec"/> mirrored or not (<paramref name="side"/>).</summary>
    public static double LeftOf(CurtainSpec spec, double side, Line r)
    {
        var (ext, inn) = Faces(spec);
        return r.Kind switch
        {
            "exteriorFace" => -side * ext,
            "interiorFace" => side * inn,
            "offset" => r.Offset,
            _ => 0,
        };
    }

    /// <summary>The wall's reference line now (null when it keeps none) and how far left of its axis it lies.</summary>
    public static (PathCurve Line, double Left)? LineOf(IModelView m, Entity w)
    {
        if (Stored(w) is not { } r) return null;
        var left = LeftOf(CurtainWalls.SpecOf(m, w), Side(w), r);
        return (WallReference.Offset(PathCurve.Of(w), left), left);
    }

    /// <summary>The axis of a wall drawn on <paramref name="r"/> from s to e (an arc of that rise): set off from the line drawn, concentric on an arc.</summary>
    public static PathCurve AxisOf(CurtainSpec spec, Line r, Vec2 s, Vec2 e, double rise)
    {
        var line = new PathCurve(s, e, rise);
        return r.IsCentre ? line : WallReference.Offset(line, -LeftOf(spec, 1, r));
    }

    /// <summary>Where the wall's kept line is now, left of its axis (null: it keeps none): taken before its type or side changes.</summary>
    public static double? Before(IModelView m, Entity w) => Stored(w) is { } r ? LeftOf(CurtainWalls.SpecOf(m, w), Side(w), r) : null;

    /// <summary>After its type or side changed: the axis set off so the kept line is where it was, <paramref name="before"/> left of the old axis.</summary>
    public static void Keep(IEdit edit, string id, double? before)
    {
        if (before is not { } y0 || edit.Model.Get(id) is not { } w || Stored(w) is not { } r) return;
        var shift = y0 - LeftOf(CurtainWalls.SpecOf(edit.Model, w), Side(w), r);
        if (Math.Abs(shift) < 1e-9) return;
        var moved = WallReference.Offset(PathCurve.Of(w), shift);
        var attrs = w.CloneAttrs();
        attrs["start"] = new JsonArray(Math.Round(moved.Start.X, 9), Math.Round(moved.Start.Y, 9));
        attrs["end"] = new JsonArray(Math.Round(moved.End.X, 9), Math.Round(moved.End.Y, 9));
        if (moved.IsArc) attrs[PathCurve.Key] = Math.Round(moved.Rise, 9);
        edit.Replace(w.With(attrs: attrs));
    }

    /// <summary>The curtain walls keep <paramref name="line"/> (their centre: none); they do not move.</summary>
    public static void Set(IEdit edit, IEnumerable<string> ids, Line line)
    {
        var any = false;
        foreach (var id in ids.Distinct())
        {
            any = true;
            var w = Spatial.Require(edit.Model, id, CurtainWalls.Class);
            var attrs = w.CloneAttrs();
            if (line.IsCentre) { if (attrs.Remove(Key)) edit.Replace(w.With(attrs: attrs)); continue; }
            attrs[Key] = line.ToJson();
            edit.Replace(w.With(attrs: attrs));
        }
        if (!any) throw new CommandException("Which curtain wall?");
    }

    /// <summary>
    /// The curtain wall mirrored across its axis: out of the building goes to the other side (its members' offsets, its profiles,
    /// its panels' offsets with it), its doors open to the other face. One that keeps a line turns round it (its axis moved so the
    /// face it names stays on the line); its grid, keys and ends stay.
    /// </summary>
    public static void Flip(IEdit edit, Entity w)
    {
        var before = Before(edit.Model, w);
        var attrs = w.CloneAttrs();
        if (w.Bool(FlippedKey)) attrs.Remove(FlippedKey); else attrs[FlippedKey] = true;
        edit.Replace(w.With(attrs: attrs));
        Keep(edit, w.Id, before);
        foreach (var door in CurtainCells.DoorsOf(edit.Model, w))
        {
            var da = door.CloneAttrs();
            da["flipSide"] = !door.Bool("flipSide");
            edit.Replace(door.With(attrs: da));
        }
    }

    /// <summary>
    /// What the interface is told of a curtain wall besides its attributes: its kept line (<c>referenceAxis</c>, as a wall's, so its
    /// snaps, grips and dimensions use it) and its grid as laid (<c>gridLines</c>: along and up, each line's place, label and kind,
    /// for the grid's grips; decision 1175). Derived, never stored.
    /// </summary>
    public sealed class Props : INodeProps
    {
        public void Add(Entity e, IModelView m, JsonObject props)
        {
            if (e.Class != CurtainWalls.Class) return;
            if (LineOf(m, e) is { } kept)
            {
                var (line, left) = kept;
                var o = new JsonObject { ["start"] = new JsonArray(Math.Round(line.Start.X, 9), Math.Round(line.Start.Y, 9)), ["end"] = new JsonArray(Math.Round(line.End.X, 9), Math.Round(line.End.Y, 9)), ["left"] = Math.Round(left, 9) };
                if (line.IsArc) o["arc"] = Math.Round(line.Rise, 9);
                props["referenceAxis"] = o;
            }
            var (_, _, l) = CurtainWalls.LayoutOf(m, e);
            static JsonArray Lines(IReadOnlyList<double> at, Func<int, string> label, Func<int, string> kind) =>
                new(at.Select((x, i) => (JsonNode)new JsonArray(Math.Round(x, 6), label(i), kind(i))).ToArray());
            props["gridLines"] = new JsonObject { ["u"] = Lines(l.U, l.UL, l.UKind), ["v"] = Lines(l.V, l.VL, l.VKind) };
        }
    }
}
