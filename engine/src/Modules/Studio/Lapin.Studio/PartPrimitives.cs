using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A part's round bodies without a sketch (the Christmas model's gap 3): <c>{name, op: "sphere", radius, offset?}</c>, a ball
/// centred on its offset (the part's point when none), and <c>{name, op: "torus", radius, tube, axis?, offset?}</c>, a ring
/// whose tube's middle runs <c>radius</c> round its centre, the tube <c>tube</c> thick each way, about <c>axis</c> (x, y or z,
/// z when none: lying flat). Their numbers may be formulas of the part's parameters. Built as Studio's sphere and torus
/// primitives are (<see cref="Solids.Primitive"/>): as fine as the chord rule asks (<see cref="Chords"/>) at their largest
/// radius and, for a torus, round its tube; closed bodies, so they join, cut and take the part's steps as any other.
/// </summary>
public static class PartPrimitives
{
    public const string Sphere = "sphere";
    public const string Torus = "torus";
    public static readonly string[] Ops = [Sphere, Torus];
    /// <summary>The torus' tube radius (its ring's radius is <c>radius</c>).</summary>
    public const string TubeKey = "tube";

    public static bool Is(JsonObject b) => (string?)b["op"] is Sphere or Torus;

    /// <summary>The body, centred on the part's point and moved by its offset.</summary>
    public static Solid Build(JsonObject b, IReadOnlyDictionary<string, double> values, string name, Vec3 offset)
    {
        var op = (string?)b["op"];
        double N(string key) => b[key] == null ? 0 : Parts.Eval(b[key], values, $"{name}'s {key}");
        var r = N("radius");
        if (op == Sphere)
        {
            if (!(r > 0)) throw new CommandException($"{name}: a sphere needs a radius of more than nothing.");
            var s = Solids.Primitive("sphere", new Vec3(0, 0, -r), 0, 0, 0, 0, r, 0);
            return SolidBuilder.Translate(s.Solid ?? throw new CommandException($"{name}: {s.Problem}"), offset);
        }
        var t = N(TubeKey);
        if (!(r > 0) || !(t > 0) || t >= r) throw new CommandException($"{name}: a torus needs a radius to its tube's middle and a smaller tube radius (tube).");
        var made = Solids.Primitive("torus", new Vec3(0, 0, -t), 0, 0, 0, 0, r, t);
        var flat = made.Solid ?? throw new CommandException($"{name}: {made.Problem}");
        var axis = Axis(b, name);
        // Turned so its axis (z as built) lies along the one asked; a right-handed turn keeps the faces outward.
        Func<Vec3, Vec3> turn = axis switch
        {
            "x" => p => new Vec3(p.Z, p.X, p.Y),
            "y" => p => new Vec3(p.Y, p.Z, p.X),
            _ => p => p,
        };
        return SolidBuilder.Transform(flat, p => turn(p) + offset);
    }

    static string Axis(JsonObject b, string name) => ((string?)b["axis"])?.Trim().ToLowerInvariant() switch
    {
        null or "" or "z" => "z",
        "x" => "x",
        "y" => "y",
        var other => throw new CommandException($"{name}: a torus turns about x, y or z, not „{other}”."),
    };

    /// <summary>A round body checked with the defaults: its numbers read, it builds.</summary>
    public static void Check(JsonObject b, string name, IReadOnlyDictionary<string, double> defaults)
    {
        if ((string?)b["op"] == Torus) Axis(b, name);
        Build(b, defaults, name, Vec3.Zero);
    }

    /// <summary>
    /// {partId, shape: sphere | torus, radius, tube? (a torus'), axis?, offset? [x, y, z], mode?, of?, material?, name?, when?}
    /// → {name}: a round body added to the part, its numbers maybe formulas (<c>=R</c>); one step.
    /// </summary>
    static JsonNode? Add(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var shape = ((string?)a["shape"])?.Trim().ToLowerInvariant() ?? Sphere;
        if (!Ops.Contains(shape)) throw new CommandException($"„{shape}” is not a round body ({string.Join(", ", Ops)}).");
        var defaults = Parts.Values(def, null);
        var names = (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => Parts.BodyName(b, i + 1)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null;
        if (name != null && names.Contains(name)) throw new CommandException($"The part has a body „{name}” already.");
        for (var k = names.Count + 1; name == null; k++) if (!names.Contains($"Body {k}")) name = $"Body {k}";
        var body = new JsonObject { ["name"] = name, ["op"] = shape, ["radius"] = Formula(a["radius"], defaults, $"„{name}”'s radius") };
        if (shape == Torus) body[TubeKey] = Formula(a[TubeKey], defaults, $"„{name}”'s tube");
        foreach (var key in new[] { "axis", "mode", "of", "material" })
            if (((string?)a[key])?.Trim() is { Length: > 0 } v && !(key == "mode" && v == "new")) body[key] = v;
        if (shape == Sphere) body.Remove("axis");
        if (a["offset"] is JsonArray { Count: 3 } off) body["offset"] = new JsonArray([.. off.Select(x => Formula(x, defaults, $"„{name}”'s offset"))]);
        if (a["when"] != null) body["when"] = Formula(a["when"], defaults, $"„{name}”'s condition");
        var list = def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray());
        list.Add((JsonNode)body);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["name"] = name };
    }

    /// <summary>A number, or a formula text (<c>=R/2</c>) kept as it is once it reads with the defaults.</summary>
    static JsonNode Formula(JsonNode? n, IReadOnlyDictionary<string, double> defaults, string what)
    {
        if (n == null) throw new CommandException($"{what} is missing.");
        Parts.Eval(n, defaults, what);
        return n.DeepClone();
    }

    public static void Register(IModuleRegistry r) => r.Command("addPartPrimitive", "Round body", Add);
}
