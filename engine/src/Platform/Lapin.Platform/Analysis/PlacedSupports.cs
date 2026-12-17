using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform.Analysis;

/// <summary>
/// A support placed on an analysis node: its six degrees of freedom in global axes, each held, free or a spring
/// (kN/m, kN·m/rad), and whether it lifts (compression only). A placed support owns the node's six degrees of freedom; derived
/// supports (a footing, a base, a pile, a slab or a wall) stay underneath for their ground springs, and the named physical
/// support it overrides is said beside it.
/// </summary>
public sealed record PlacedSupportSpec(string[] States, double?[] Springs, bool CompressionOnly)
{
    public static readonly string[] StateNames = ["held", "free", "spring"];
    public static readonly string[] Presets = ["fixed", "pinned", "roller", "custom"];

    public bool[] Restraints => States.Select(s => s == "held").ToArray();

    /// <summary>The shape the six states make: fixed, pinned, roller or custom (the IFC boundary condition's kind).</summary>
    public string Kind
    {
        get
        {
            if (Enumerable.Range(0, 6).Any(i => States[i] == "spring" && Springs[i] != null)) return "custom";
            if (States.All(s => s == "held")) return "fixed";
            if (States.SequenceEqual(["held", "held", "held", "free", "free", "free"])) return "pinned";
            if (States.SequenceEqual(["free", "free", "held", "free", "free", "free"])) return "roller";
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
            "custom" => new(free, new double?[6], false),
            _ => throw new CommandException($"A support's preset is fixed, pinned, roller or custom, not „{preset}”."),
        };
    }

    public JsonObject ToJson() => new()
    {
        ["dofs"] = new JsonArray(States.Select(s => (JsonNode)s).ToArray()),
        ["springs"] = new JsonArray(Springs.Select(x => (JsonNode?)(x is { } v ? JsonValue.Create(v) : null)).ToArray()),
        ["compressionOnly"] = CompressionOnly,
    };
}

/// <summary>A placed node support read from its entity (class <c>LapinNodeSupport</c>): its anchor, its optional host, its six states and where it resolved in the analytical model.</summary>
public sealed class PlacedSupport
{
    public const string Class = "LapinNodeSupport";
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
        if (e.Attrs["dofs"] is not JsonArray da || da.Count != 6) return null;
        var states = new string[6];
        for (var i = 0; i < 6; i++)
        {
            if (da[i] is not JsonValue sv || !sv.TryGetValue<string>(out var s) || !PlacedSupportSpec.StateNames.Contains(s)) return null;
            states[i] = s;
        }
        var springs = new double?[6];
        if (e.Attrs["springs"] is JsonArray sa && sa.Count == 6)
            for (var i = 0; i < 6; i++)
                if (states[i] == "spring" && Json.Number(sa[i]) is { } k && double.IsFinite(k) && k >= 0 && k <= 1e12) springs[i] = k;
        var only = e.Attrs["compressionOnly"] is JsonValue cv && cv.TryGetValue<bool>(out var b) && b;
        return new PlacedSupport { Id = e.Id, Name = e.Name, At = at, HostId = e.Str("hostId"), Spec = new PlacedSupportSpec(states, springs, only) };
    }

    public static IEnumerable<PlacedSupport> All(IModelView m) => m.OfClass(Class).Select(Read).OfType<PlacedSupport>();
}
