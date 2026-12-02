using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A member of varying depth (decision 968, forum topic 341): a web-tapered column or rafter, as a pre-engineered building's
/// frames are welded from plates. The section is its type's but for its depth, which runs evenly from <see cref="StartDepth"/>
/// at the axis's start to <see cref="EndDepth"/> at its end (either left out: the type's), its width, web and flanges kept.
/// <see cref="Align"/> says which side stays straight along the axis: <c>top</c> (the section's top, a rafter's top flange, the
/// default), <c>bottom</c>, or <c>center</c> (both sides lean, evenly). Kept on a steel member, or a straight beam or column of a
/// steel profile, under <see cref="Key"/>, beside its ends; what is derived from the body (its quantities, its drawings, its
/// connections' plates, IFC) follows it.
/// </summary>
public sealed record Taper(double? StartDepth, double? EndDepth, string Align = "top")
{
    public const string Key = "taper";
    public static readonly string[] Aligns = ["top", "bottom", "center"];
    /// <summary>The kinds whose depth can vary: each point of their outline lies on its top half or its bottom half, never on the middle.</summary>
    public static readonly string[] Kinds = ["I", "U", "T", "RHS", "rectangle"];

    /// <summary>The depths at the axis's start and end: given, else the section's.</summary>
    public (double Start, double End) Depths(Section s) => (StartDepth ?? s.Depth, EndDepth ?? s.Depth);

    /// <summary>Whether it changes anything on this section: a kind that tapers, a depth other than the section's at an end.</summary>
    public bool Tapers(Section s)
    {
        if (!Kinds.Contains(s.Kind)) return false;
        var (a, b) = Depths(s);
        return Math.Abs(a - s.Depth) > 1e-9 || Math.Abs(b - s.Depth) > 1e-9;
    }

    /// <summary>The section with another depth, as a welded one (no catalogue name, no library profile).</summary>
    public static Section At(Section s, double depth) => s with { Depth = depth, Name = null, ProfileId = null };

    /// <summary>The section halfway along: what the analytical model and the schedules take for the whole member.</summary>
    public Section Mid(Section s) { var (a, b) = Depths(s); return At(s, (a + b) / 2); }

    /// <summary>The least depth the section's kind allows: deeper than its flanges (a hollow one's walls), and 10 mm more.</summary>
    public static double Least(Section s) => s.Kind switch
    {
        "I" or "U" => 2 * s.Flange,
        "T" => s.Flange,
        "RHS" => 2 * s.Web,
        _ => 0,
    } + 0.01;

    /// <summary>How it reads after its section's name: „IPE 400 600→300”.</summary>
    public string Label(Section s) { var (a, b) = Depths(s); return $"{s.Label} {a * 1000:0}→{b * 1000:0}"; }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["align"] = Align };
        if (StartDepth is { } a) o["startDepth"] = Math.Round(a, 9);
        if (EndDepth is { } b) o["endDepth"] = Math.Round(b, 9);
        return o;
    }

    public static Taper? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        double? D(string k) => Json.Number(o[k]) is > 0 and var v ? v : null;
        var align = (string?)o["align"] is { } x && Aligns.Contains(x) ? x : "top";
        var t = new Taper(D("startDepth"), D("endDepth"), align);
        return t.StartDepth == null && t.EndDepth == null ? null : t;
    }

    /// <summary>The taper an element keeps, null when none.</summary>
    public static Taper? Of(Entity e) => From(e.Attrs[Key]);

    /// <summary>The taper an element keeps when it changes its section, null otherwise.</summary>
    public static Taper? On(Entity e, Section s) => Of(e) is { } t && t.Tapers(s) ? t : null;

    /// <summary>A taper as a command gives it, checked against the section it goes on.</summary>
    public static Taper Parse(JsonObject a, Section s)
    {
        if ((string?)a["align"] is { } x && !Aligns.Contains(x)) throw new CommandException("A tapered member keeps its top, its bottom or its axis straight.");
        if (!Kinds.Contains(s.Kind)) throw new CommandException($"A {s.Label} cannot taper: only I, U, T and rectangular hollow sections, and rectangles, vary in depth.");
        var least = Least(s);
        double? D(string k)
        {
            if (Json.Number(a[k]) is not { } v) return null;
            if (v < least) throw new CommandException($"A {s.Label} tapers no shallower than {least * 1000:0} mm.");
            if (v > 10) throw new CommandException("A member's depth is under 10 m.");
            return v;
        }
        return new Taper(D("startDepth"), D("endDepth"), (string?)a["align"] ?? "top");
    }
}
