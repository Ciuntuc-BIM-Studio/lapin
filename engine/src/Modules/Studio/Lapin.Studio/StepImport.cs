using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// File → Import STEP… (docs/plan-studio-parametric.md X2): a STEP file's solids (AP203, AP214, AP242: MANIFOLD_SOLID_BREP,
/// BREP_WITH_VOIDS, FACETED_BREP) read by <see cref="StepBreps"/> and made Studio body solids, one per placed solid, placed as
/// the file's assemblies place them, in the file's units, on the storey asked for (else the lowest), as one group named after the
/// file, in one undo step. What was read is said: every face counted, read, drawn approximately or left out, each with why. As an
/// IFC import keeps what it cannot reproduce a reference, a solid with a face left out, or of more than
/// <see cref="MaxTriangles"/> triangles, stays a reference (shown, snapped to, Studio → Make Studio solid when wanted); asked
/// for references (<c>asReferences</c>), every solid stays one. The file is only read, never written.
/// </summary>
static class StepImport
{
    /// <summary>The most triangles a STEP solid becomes a Studio solid with: a machined part's curved faces, short of a mesh that would weigh the project down.</summary>
    public const int MaxTriangles = 50_000;

    const string Grey = "#c9ced6";

    internal static void Register(IModuleRegistry r) =>
        r.Command("importStep", "Import STEP", (ctx, a) => Run(ctx, a));

    /// <summary>The file named by the arguments: by path, or its bytes base64 in <c>data</c> with its <c>name</c>.</summary>
    static (byte[] Bytes, string Name) Load(JsonObject a)
    {
        if ((string?)a["data"] is { Length: > 0 } data)
            return (Convert.FromBase64String(data), (string?)a["name"] ?? "part.step");
        var path = HostFiles.Check((string?)a["path"] ?? throw new CommandException("Which STEP file?"));
        if (!File.Exists(path)) throw new CommandException($"There is no file at {path}.");
        return (File.ReadAllBytes(path), Path.GetFileName(path));
    }

    static JsonObject Run(ICommandContext ctx, JsonObject a)
    {
        var (bytes, name) = Load(a);
        StepRead read;
        try { read = StepBreps.ReadSolids(bytes); }
        // What a malformed file can raise while it is read: a message, never the engine's failure.
        catch (Exception ex) when (ex is FormatException or InvalidDataException or IndexOutOfRangeException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or InvalidCastException or NullReferenceException or OverflowException)
        {
            throw new CommandException($"„{name}” could not be read as a STEP file: {ex.Message}");
        }
        if (read.Solids.Count == 0)
            throw new CommandException($"„{name}” holds no solid Lapin reads (MANIFOLD_SOLID_BREP, BREP_WITH_VOIDS or FACETED_BREP).{(read.Notes.Count > 0 ? " " + string.Join(" ", read.Notes) : "")}");
        var asReferences = a["asReferences"] is JsonValue rv && rv.TryGetValue<bool>(out var rb) && rb;
        var shift = a["at"] is JsonArray { Count: >= 2 } at && Json.Number(at[0]) is { } ax && Json.Number(at[1]) is { } ay
            ? new Vec3(ax, ay, at.Count > 2 ? Json.Number(at[2]) ?? 0 : 0) : Vec3.Zero;

        var ids = new JsonArray();
        var kept = new Dictionary<string, int>(StringComparer.Ordinal);
        var approximated = new Dictionary<string, int>(StringComparer.Ordinal);
        var skipped = new Dictionary<string, int>(StringComparer.Ordinal);
        int made = 0, references = 0, triangles = 0, faces = 0, facesRead = 0, empty = 0;
        var editor = ctx.Services.Get<IReferenceEditor>();
        Groups.Around(ctx, Path.GetFileNameWithoutExtension(name), edit =>
        {
            var storey = (string?)a["storeyId"] is { Length: > 0 } sid && edit.Model.Get(sid) is { Class: IfcClass.BuildingStorey } given ? given
                : Spatial.EnsureStorey(edit);
            var n = 0;
            foreach (var s in read.Solids)
            {
                n++;
                faces += s.Faces;
                facesRead += s.Read;
                foreach (var (k, v) in s.Approximated) approximated[k] = approximated.GetValueOrDefault(k) + v;
                foreach (var (k, v) in s.Skipped) skipped[k] = skipped.GetValueOrDefault(k) + v;
                if (s.Mesh.T.Count == 0) { empty++; continue; }
                var label = s.Product is { Length: > 0 } p ? p : s.Name is { Length: > 0 } sn ? sn : $"Solid {n}";
                var vertices = s.Mesh.V.Select(v => v + shift).ToList();
                var attrs = new JsonObject
                {
                    [StoredBodies.Key] = StoredBodies.Write([(label, s.Color ?? Grey, (IReadOnlyList<Vec3>)vertices, (IReadOnlyList<(int A, int B, int C)>)s.Mesh.T)]),
                    ["source"] = name,
                };
                var e = new Entity(edit.NewId(), IfcClass.BuildingElementProxy, label, attrs);
                edit.Add(e);
                Spatial.Contain(edit, storey.Id, e.Id);
                triangles += s.Mesh.T.Count;
                // The fidelity rule (docs/spec-ifc.md): what is not reproduced stays the file's, a reference.
                string? why = asReferences ? "asked as references"
                    : s.Skipped.Count > 0 ? "faces left out"
                    : editor == null ? "no Studio" : editor.MakeEditable(edit, ctx.Services, e, MaxTriangles);
                if (why == null) made++;
                else { references++; kept[why] = kept.GetValueOrDefault(why) + 1; }
                // A Studio solid keeps the reference's id.
                ids.Add((JsonNode)e.Id);
            }
        });
        if (made + references == 0) throw new CommandException($"„{name}” holds solids, but none with a face Lapin can draw.");

        var notes = new JsonArray();
        foreach (var x in read.Notes) notes.Add((JsonNode)x);
        if (empty > 0) notes.Add((JsonNode)$"{empty} solid{(empty == 1 ? "" : "s")} with no face Lapin can draw left out.");
        return new JsonObject
        {
            ["file"] = name,
            ["schema"] = read.Schema,
            ["units"] = Units(read.Unit),
            ["solids"] = made + references,
            ["made"] = made,
            ["references"] = references,
            ["kept"] = Counts(kept),
            ["triangles"] = triangles,
            ["faces"] = new JsonObject { ["total"] = faces, ["read"] = facesRead, ["approximated"] = Counts(approximated), ["skipped"] = Counts(skipped) },
            ["ids"] = ids,
            ["notes"] = notes,
        };
    }

    static JsonObject Counts(Dictionary<string, int> d)
    {
        var o = new JsonObject();
        foreach (var (k, v) in d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)) o[k] = v;
        return o;
    }

    static string Units(double metres) => metres switch
    {
        0.001 => "mm", 0.01 => "cm", 0.1 => "dm", 1 => "m", 1000 => "km", 0.0254 => "in", 0.3048 => "ft", 1e-6 => "µm",
        _ => $"{metres:0.######} m",
    };
}
