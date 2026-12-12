using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Direct modelling's new solids (docs/plan-direct-3d-modelling.md, in-app idea #297, decisions 3220–3222): a face, or a
/// closed region of one, or a closed region of 2D outlines drawn on a plan or a reference plane, extruded into a solid of
/// its own (BricsCAD's DME, Direct Modeling Extrude; Ctrl + Push/Pull). The element it was drawn from is left as it was:
/// no step, no cut, no host. The new solid is a <c>prism</c> marked <c>standalone</c>, its true size (it shares no
/// volume with its neighbour), in the face's material, of the class asked for (else its source's IFC class)
/// and, with the phases module, created in the phase asked for (an extension classed New beside an Existing slab).
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>The field that marks a prism as a solid of its own (not a push of its host, never a cut).</summary>
    public const string StandaloneKey = "standalone";

    /// <summary>Whether a prism is a solid of its own (Ctrl + Push/Pull, DME).</summary>
    public static bool Standalone(Entity e) => e.Attrs[StandaloneKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// <c>{id, point, normal, distance, class?, phase?, name?}</c>: the face of element <c>id</c> picked (or the region of it
    /// round the pick, where lines sketched on it split it) extruded by the distance along its normal (negative: into the
    /// element) into a new solid; or <c>{outline: [[x, y, z]…], holes?, normal, distance, storeyId?, class?, phase?, name?}</c>:
    /// a closed planar region (<c>studio.regionAt</c>'s) extruded the same way. One undo step; returns <c>{id, how: "new"}</c>.
    /// </summary>
    static JsonNode? ExtrudeNew(ICommandContext ctx, JsonObject a)
    {
        var d = Json.Number(a["distance"]) ?? throw new CommandException("How far: type a distance (negative goes the other way).");
        if (Math.Abs(d) < 1e-6) throw new CommandException("Extrude by more than nothing.");
        List<Vec3> outline;
        List<List<Vec3>> holes;
        Vec3 normal;
        string storey;
        string? sourceClass = null, material = null, sourceName = null;
        if (a["outline"] is JsonArray given)
        {
            outline = given.Select(Features.P).OfType<Vec3>().ToList();
            holes = (a["holes"] as JsonArray)?.OfType<JsonArray>().Select(h => h.Select(Features.P).OfType<Vec3>().ToList()).Where(h => h.Count >= 3).ToList() ?? [];
            normal = Features.P(a["normal"]) is { } n && n.Length > 1e-9 ? n.Normalized() : NormalOf(outline) ?? throw new CommandException("The region needs three corners at least, not in a line.");
            if (outline.Count > 1 && (outline[0] - outline[^1]).Length < 1e-9) outline.RemoveAt(outline.Count - 1);
            if (outline.Count < 3 || NormalOf(outline) is null) throw new CommandException("The region needs three corners at least, not in a line.");
            if (outline.Concat(holes.SelectMany(h => h)).Any(q => Math.Abs(Vec3.Dot(q - outline[0], normal)) > 1e-4)) throw new CommandException("The region is not flat: its corners lie off one plane.");
            storey = (string?)a["storeyId"] is { Length: > 0 } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey).Id
                : (Spatial.Storeys(ctx.Model).LastOrDefault(s => s.Num("elevation") <= outline.Min(q => q.Z) + 1e-6) ?? Spatial.Storeys(ctx.Model).FirstOrDefault())?.Id
                ?? throw new CommandException("The project has no storey.");
        }
        else
        {
            var (e, solids, p, n) = RequirePick(ctx, a, "a face");
            var face = BrepPick.Face(solids, p, n) ?? throw new CommandException("There is no flat face there.");
            var region = RegionOnFace(ctx.Model, face, p);
            outline = region?.Outline ?? face.Outer.ToList();
            holes = region?.Holes ?? face.Holes.Select(h => h.ToList()).ToList();
            normal = face.Normal;
            storey = Spatial.StoreyOf(ctx.Model, e.Id)?.Id ?? throw new CommandException($"„{e.Name}” is not an element.");
            sourceClass = e.Class;
            sourceName = e.Name;
            material = ctx.Query.Geometry(e.Id)?.Parts.FirstOrDefault(x => BrepPick.Face([x.Solid], p, n) != null)?.Material;
        }
        // Its class: the one asked for, else its source's IFC class (a slab's extension is a slab: a proxy written as IfcSlab, as
        // EXTRUDE's SLAB is), else a proxy.
        var (cls, exportAs) = (string?)a["class"] is { Length: > 0 } word ? ClassOf(word)
            : sourceClass != null && sourceClass.StartsWith("Ifc", StringComparison.Ordinal) ? ClassOf(sourceClass) : (IfcClass.BuildingElementProxy, null);
        var attrs = new JsonObject
        {
            ["operation"] = "prism", ["depth"] = d, ["normal"] = Features.J(normal), [StandaloneKey] = true,
            ["outline"] = new JsonArray(outline.Select(q => (JsonNode)Features.J(q)).ToArray()),
            ["holes"] = new JsonArray(holes.Select(h => (JsonNode)new JsonArray(h.Select(q => (JsonNode)Features.J(q)).ToArray())).ToArray()),
        };
        if (exportAs != null) attrs["exportAs"] = exportAs;
        if (material != null) attrs["material"] = material;
        if ((string?)a["phase"] is { Length: > 0 } phase)
        {
            var phases = ctx.Services.Get<IPhaseService>() ?? throw new CommandException("Phases are not part of this edition: leave the phase out.");
            if (!phases.HasPhase(ctx.Model, phase)) throw new CommandException($"There is no phase „{phase}”.");
            attrs["phaseCreated"] = phase;
        }
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : sourceName != null ? $"Extruded from {sourceName}" : $"Extruded region {ctx.Model.OfClass(cls).Count() + 1}";
        var solid = new Entity(ctx.NewId(), cls, name, attrs);
        ctx.Add(solid);
        Spatial.Contain(ctx, storey, solid.Id);
        return new JsonObject { ["id"] = solid.Id, ["how"] = "new" };
    }

    /// <summary>A flat loop's unit normal (Newell's, counter-clockwise seen from it), or null when it has no area.</summary>
    static Vec3? NormalOf(IReadOnlyList<Vec3> loop)
    {
        var n = Vec3.Zero;
        for (var i = 0; i < loop.Count; i++)
        {
            var (p, q) = (loop[i], loop[(i + 1) % loop.Count]);
            n += new Vec3((p.Y - q.Y) * (p.Z + q.Z), (p.Z - q.Z) * (p.X + q.X), (p.X - q.X) * (p.Y + q.Y));
        }
        return n.Length < 1e-9 ? null : n.Normalized();
    }
}
