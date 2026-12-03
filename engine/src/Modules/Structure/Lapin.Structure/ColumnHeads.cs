using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A column's capital (decision 1019): <c>flared</c>, its sides running straight from the shaft's section out to a
/// <see cref="Length"/> × <see cref="Width"/> top (a round column's to a circle of <see cref="Length"/>), or <c>stepped</c>, a
/// block that size; <see cref="Height"/> tall, under the drop panel (or the column's top when it has none).
/// </summary>
public sealed record ColumnCapital(string Shape, double Length, double Width, double Height)
{
    public bool Flared => Shape == "flared";
    public JsonObject ToJson() => new() { ["shape"] = Shape, ["length"] = Length, ["width"] = Width, ["height"] = Height };
}

/// <summary>A drop panel (decision 1019): a rectangular plate <see cref="Length"/> × <see cref="Width"/>, <see cref="Thickness"/> thick, at the column's top under the slab.</summary>
public sealed record DropPanel(double Length, double Width, double Thickness)
{
    public JsonObject ToJson() => new() { ["length"] = Length, ["width"] = Width, ["thickness"] = Thickness };
}

/// <summary>What a concrete column type carries at its top: a capital, a drop panel, or both (the drop panel on top).</summary>
public sealed record ColumnHead(ColumnCapital? Capital, DropPanel? Drop)
{
    public double Height => (Capital?.Height ?? 0) + (Drop?.Thickness ?? 0);
    public bool Any => Capital != null || Drop != null;
}

/// <summary>
/// Column heads (decision 1019): a column type's <c>capital</c> and <c>dropPanel</c> attributes, parts of the column's own body
/// keyed <c>capital</c> and <c>dropPanel</c>, the shaft (<c>body</c>) stopping under them, so the column's top stays where it was
/// (the slab's soffit). Only a rectangular, round or polygonal (concrete) section takes one; a steel profile does not. In IFC the
/// column stays one IfcColumn whose Body holds the shaft, the capital and the drop panel; its type's intent carries the sizes.
/// </summary>
public static class ColumnHeads
{
    public const string CapitalKey = "capital";
    public const string DropKey = "dropPanel";
    public static readonly string[] Shapes = ["flared", "stepped"];

    public static ColumnHead? Read(Entity? type)
    {
        if (type == null) return null;
        ColumnCapital? capital = null;
        if (type.Attrs[CapitalKey] is JsonObject c && Json.Number(c["length"]) is { } cl && cl > 0 && Json.Number(c["height"]) is { } ch && ch > 0)
            capital = new ColumnCapital((string?)c["shape"] == "stepped" ? "stepped" : "flared", cl, Json.Number(c["width"]) is { } cw && cw > 0 ? cw : cl, ch);
        DropPanel? drop = null;
        if (type.Attrs[DropKey] is JsonObject d && Json.Number(d["length"]) is { } dl && dl > 0 && Json.Number(d["thickness"]) is { } dt && dt > 0)
            drop = new DropPanel(dl, Json.Number(d["width"]) is { } dw && dw > 0 ? dw : dl, dt);
        return capital == null && drop == null ? null : new ColumnHead(capital, drop);
    }

    /// <summary>The head of a column's type, when its section takes one.</summary>
    public static ColumnHead? Of(IModelView m, Entity column)
    {
        var type = Place.TypeOf(m, column.Id);
        if (Read(type) is not { } head) return null;
        return Takes(Section.From(type!.Attrs["section"]) ?? Section.Rectangle(0.3, 0.3)) ? head : null;
    }

    /// <summary>Whether a section takes a head: a concrete one (rectangle, circle, regular polygon).</summary>
    public static bool Takes(Section s) => s.Kind is "rectangle" or "circle" or "polygon";

    /// <summary>
    /// A command's <c>capital</c> and <c>dropPanel</c> set on a type's attributes (null, or a size of 0, takes one away), checked
    /// against its section: a capital at least as large as the shaft, a drop panel at least as large as the capital's top.
    /// </summary>
    public static void Apply(JsonObject attrs, JsonObject a, Section section)
    {
        if (a.ContainsKey(CapitalKey))
        {
            if (a[CapitalKey] is JsonObject c && Json.Number(c["length"]) is { } l && l > 0)
            {
                var shape = ((string?)c["shape"])?.Trim().ToLowerInvariant() ?? "flared";
                if (!Shapes.Contains(shape)) throw new CommandException("A capital is flared or stepped.");
                var w = section.Kind == "circle" ? l : Json.Number(c["width"]) is { } cw && cw > 0 ? cw : l;
                var h = Json.Number(c["height"]) ?? 0;
                if (!(h > 0)) throw new CommandException("A capital's height must be positive.");
                attrs[CapitalKey] = new ColumnCapital(shape, l, w, h).ToJson();
            }
            else attrs.Remove(CapitalKey);
        }
        if (a.ContainsKey(DropKey))
        {
            if (a[DropKey] is JsonObject d && Json.Number(d["length"]) is { } l && l > 0)
            {
                var w = Json.Number(d["width"]) is { } dw && dw > 0 ? dw : l;
                var t = Json.Number(d["thickness"]) ?? 0;
                if (!(t > 0)) throw new CommandException("A drop panel's thickness must be positive.");
                attrs[DropKey] = new DropPanel(l, w, t).ToJson();
            }
            else attrs.Remove(DropKey);
        }
        if (attrs[CapitalKey] == null && attrs[DropKey] == null) return;
        if (!Takes(section)) throw new CommandException("Only a concrete section (a rectangle, a circle or a polygon) takes a capital or a drop panel.");
        var probe = new Entity("probe", IfcClass.ColumnType, "", attrs);
        var head = Read(probe)!;
        if (head.Capital is { } cap && (cap.Length < section.Width - 1e-9 || cap.Width < section.Depth - 1e-9))
            throw new CommandException("A capital is at least as large as the column's section.");
        var (minL, minW) = head.Capital is { } c2 ? (c2.Length, c2.Width) : (section.Width, section.Depth);
        if (head.Drop is { } drop && (drop.Length < minL - 1e-9 || drop.Width < minW - 1e-9))
            throw new CommandException("A drop panel is at least as large as what is under it.");
    }

    /// <summary>A ring of <paramref name="n"/> corners on an ellipse of semi-axes <paramref name="a"/>, <paramref name="b"/> (the first on +x).</summary>
    static List<Vec2> Ellipse(double a, double b, int n) =>
        [.. Enumerable.Range(0, n).Select(k => new Vec2(a * Math.Cos(2 * Math.PI * k / n), b * Math.Sin(2 * Math.PI * k / n)))];

    /// <summary>For a round shaft under a flared capital: the corners the chord rule gives the capital's top, which the shaft's ring takes too, so the two meet edge to edge.</summary>
    public static int? RoundCorners(Section s, ColumnHead head) =>
        s.Kind == "circle" && head.Capital is { Flared: true } c ? Chords.Circle(Math.Max(c.Length, c.Width) / 2) : null;

    /// <summary>The shaft's own outline (about its point): the section's, or a round one with as many corners as its flared capital's top.</summary>
    public static IReadOnlyList<Vec2> ShaftOutline(Section s, ColumnHead head) =>
        RoundCorners(s, head) is { } n ? Ellipse(s.Width / 2, s.Width / 2, n) : s.Outline();

    /// <summary>
    /// The head's parts as solids for a column at <paramref name="at"/> turned <paramref name="rotation"/>° whose top is at
    /// <paramref name="top"/>: the drop panel under the top, the capital under it (flared: lofted from the shaft's outline up to
    /// its top; stepped: a block), bottom up.
    /// </summary>
    public static List<(string Key, string Name, Solid Solid, IReadOnlyList<Vec2> Plan)> Solids(Section s, ColumnHead head, Vec2 at, double rotation, double top)
    {
        var o = new List<(string, string, Solid, IReadOnlyList<Vec2>)>();
        var z = top;
        if (head.Drop is { } d)
        {
            var fp = Place.Placed(Section.Rectangle(d.Length, d.Width).Outline(), at, rotation);
            if (Prism.ExtrudeFootprint(fp, z - d.Thickness, d.Thickness, "drop panel") is { } solid) o.Add((DropKey, "Drop panel", solid, fp));
            z -= d.Thickness;
        }
        if (head.Capital is { } c)
        {
            var z0 = z - c.Height;
            IReadOnlyList<Vec2> topRing;
            if (s.Kind == "circle")
            {
                var n = Chords.Circle(Math.Max(c.Length, c.Width) / 2);
                topRing = Ellipse(c.Length / 2, c.Width / 2, n);
            }
            else if (s.Kind == "polygon")
                topRing = [.. s.Outline().Select(p => new Vec2(p.X * c.Length / s.Width, p.Y * c.Width / s.Depth))];
            else topRing = Section.Rectangle(c.Length, c.Width).Outline();
            var topPlaced = Place.Placed(topRing, at, rotation);
            Solid? solid;
            if (c.Flared)
            {
                var bottom = Place.Placed(ShaftOutline(s, head), at, rotation);
                solid = Lofts.Rings([bottom.Select(p => p.At(z0)).ToList(), topPlaced.Select(p => p.At(z)).ToList()], "capital");
            }
            else solid = Prism.ExtrudeFootprint(topPlaced, z0, c.Height, "capital");
            if (solid != null) o.Add((CapitalKey, "Capital", solid, topPlaced));
        }
        // Bottom up: the capital, then the drop panel.
        o.Reverse();
        return o;
    }

    /// <summary>The head's parts' volumes worked out from their sizes (a round capital's true cone, not its chords).</summary>
    public static double Volume(Section s, ColumnHead head)
    {
        var v = head.Drop is { } d ? d.Length * d.Width * d.Thickness : 0;
        if (head.Capital is { } c)
        {
            var top = s.Kind == "circle" ? Math.PI * c.Length * c.Width / 4 : s.Kind == "polygon" ? s.SharpArea * c.Length * c.Width / (s.Width * s.Depth) : c.Length * c.Width;
            var bottom = s.SharpArea;
            // A frustum between similar ends (a cone's, a pyramid's), else the prismoid's rule.
            v += c.Flared ? c.Height / 6 * (top + bottom + 4 * Mid(s, c)) : top * c.Height;
        }
        return v;
    }

    /// <summary>The area halfway up a flared capital: its section at the mean of the shaft's and the top's sizes.</summary>
    static double Mid(Section s, ColumnCapital c)
    {
        var (l, w) = ((s.Width + c.Length) / 2, (s.Depth + c.Width) / 2);
        return s.Kind == "circle" ? Math.PI * l * w / 4 : s.Kind == "polygon" ? s.SharpArea * l * w / (s.Width * s.Depth) : l * w;
    }
}
