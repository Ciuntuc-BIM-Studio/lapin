using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform.Analysis;

/// <summary>
/// A support placed on an analysis node: its six degrees of freedom in global axes, each held, free or a spring
/// (kN/m, kN·m/rad), and whether it lifts (compression only). A placed support owns the node's six degrees of freedom; derived
/// supports (a footing, a base, a pile, a slab or a wall) stay underneath for their ground springs, and the named physical
/// support it overrides is said beside it. It is stored as IFC keeps it: an <c>IfcStructuralPointConnection</c> whose
/// <c>appliedCondition</c> is its <c>IfcBoundaryNodeCondition</c> (<see cref="Condition"/>).
/// </summary>
public sealed record PlacedSupportSpec(string[] States, double?[] Springs, bool CompressionOnly)
{
    public static readonly string[] StateNames = ["held", "free", "spring"];
    /// <summary>
    /// The presets a support starts from. <c>roller</c> holds only UZ (free to slide in X and Y); <c>rollerAlongX</c> holds UY and UZ (free to
    /// slide along X only); <c>rollerAlongY</c> holds UX and UZ (free to slide along Y only). All three leave the three turns free.
    /// </summary>
    public static readonly string[] Presets = ["fixed", "pinned", "roller", "rollerAlongX", "rollerAlongY", "custom"];

    public bool[] Restraints => States.Select(s => s == "held").ToArray();

    /// <summary>The shape the six states make: fixed, pinned, roller, rollerAlongX, rollerAlongY or custom (the IFC boundary condition's kind).</summary>
    public string Kind
    {
        get
        {
            if (Enumerable.Range(0, 6).Any(i => States[i] == "spring" && Springs[i] != null)) return "custom";
            if (States.All(s => s == "held")) return "fixed";
            if (States.SequenceEqual(["held", "held", "held", "free", "free", "free"])) return "pinned";
            if (States.SequenceEqual(["free", "free", "held", "free", "free", "free"])) return "roller";
            if (States.SequenceEqual(["free", "held", "held", "free", "free", "free"])) return "rollerAlongX";
            if (States.SequenceEqual(["held", "free", "held", "free", "free", "free"])) return "rollerAlongY";
            return "custom";
        }
    }

    public int Held => States.Count(s => s == "held");

    public static PlacedSupportSpec Preset(string preset)
    {
        var held = new[] { "held", "held", "held", "held", "held", "held" };
        var free = new[] { "free", "free", "free", "free", "free", "free" };
        return preset switch
        {
            "fixed" => new(held, new double?[6], false),
            "pinned" => new(["held", "held", "held", "free", "free", "free"], new double?[6], false),
            "roller" or "rollerZ" => new(["free", "free", "held", "free", "free", "free"], new double?[6], false),
            "rollerAlongX" => new(["free", "held", "held", "free", "free", "free"], new double?[6], false),
            "rollerAlongY" => new(["held", "free", "held", "free", "free", "free"], new double?[6], false),
            "custom" => new(free, new double?[6], false),
            _ => throw new CommandException($"A support's preset is fixed, pinned, roller, rollerAlongX, rollerAlongY or custom, not „{preset}”."),
        };
    }

    /// <summary>
    /// The entity's <c>appliedCondition</c>, IfcBoundaryNodeCondition's six values as IFC gives them: <c>translational</c> (X, Y, Z) and
    /// <c>rotational</c> (X, Y, Z), each <c>true</c> (held), <c>false</c> (free) or the spring's stiffness (kN/m, kN·m/rad; the IFC export
    /// writes it in N/m and N·m/rad).
    /// </summary>
    public JsonObject Condition() => new()
    {
        ["translational"] = Triple(0),
        ["rotational"] = Triple(3),
    };

    JsonArray Triple(int first) => new(Enumerable.Range(first, 3).Select(i => States[i] switch
    {
        "held" => JsonValue.Create(true),
        "spring" when Springs[i] is { } k => JsonValue.Create(k),
        _ => JsonValue.Create(false),
    }).ToArray());

    /// <summary>The six states an <c>appliedCondition</c> says; null when it is not one (not six values, a stiffness not above 0 and within the limit).</summary>
    public static PlacedSupportSpec? FromCondition(JsonNode? condition, bool compressionOnly)
    {
        if (condition is not JsonObject c || c["translational"] is not JsonArray t || c["rotational"] is not JsonArray r || t.Count != 3 || r.Count != 3) return null;
        var states = new string[6];
        var springs = new double?[6];
        for (var i = 0; i < 6; i++)
        {
            var v = i < 3 ? t[i] : r[i - 3];
            if (v is JsonValue jv && jv.TryGetValue<bool>(out var held)) states[i] = held ? "held" : "free";
            else if (Json.Number(v) is { } k && double.IsFinite(k) && k > 0 && k <= MaxStiffness) { states[i] = "spring"; springs[i] = k; }
            else return null;
        }
        return new PlacedSupportSpec(states, springs, compressionOnly);
    }

    /// <summary>The largest stiffness a spring takes (kN/m, kN·m/rad), as a physical support's.</summary>
    public const double MaxStiffness = 1e12;

    public JsonObject ToJson() => new()
    {
        ["dofs"] = new JsonArray(States.Select(s => (JsonNode)s).ToArray()),
        ["springs"] = new JsonArray(Springs.Select(x => (JsonNode?)(x is { } v ? JsonValue.Create(v) : null)).ToArray()),
        ["compressionOnly"] = CompressionOnly,
    };
}

/// <summary>A placed node support read from its entity (class <c>IfcStructuralPointConnection</c>): its anchor, its optional host, its six states and where it resolved in the analytical model.</summary>
public sealed class PlacedSupport
{
    public const string Class = "IfcStructuralPointConnection";
    public const string DofNames = "UX, UY, UZ, RX, RY, RZ";

    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Vec3 At { get; init; }
    public string? HostId { get; init; }
    public required PlacedSupportSpec Spec { get; init; }
    /// <summary>The analytical node it resolved to on the last build (null: detached, or out of scope; see <see cref="OutOfScope"/> and <see cref="Detached"/>).</summary>
    public ANode? Node { get; set; }
    /// <summary>True when the build left the support out because its host, storey or kind is outside the options it asked for, not because it was lost.</summary>
    public bool OutOfScope { get; set; }
    public bool Detached => Node == null && !OutOfScope;
    /// <summary>True when another placed support resolved to the same node: neither is applied and the analysis refuses to run.</summary>
    public bool Conflict { get; set; }
    /// <summary>The physical support whose node it overrides (a footing, a base, a pile, a slab or a wall), when one held the node; null otherwise.</summary>
    public string? Overrides { get; set; }

    public static PlacedSupport? Read(Entity e)
    {
        if (e.Class != Class) return null;
        if (Args.TryPoint3(e.Attrs["at"]) is not { } at) return null;
        var only = e.Attrs["compressionOnly"] is JsonValue cv && cv.TryGetValue<bool>(out var b) && b;
        if (PlacedSupportSpec.FromCondition(e.Attrs["appliedCondition"], only) is not { } spec) return null;
        return new PlacedSupport { Id = e.Id, Name = e.Name, At = at, HostId = e.Str("hostId"), Spec = spec };
    }

    public static IEnumerable<PlacedSupport> All(IModelView m) => m.OfClass(Class).Select(Read).OfType<PlacedSupport>();
}
