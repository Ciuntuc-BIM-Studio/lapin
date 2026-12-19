using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// Blender LiveSync bridge (forum topic 319, docs/plan-render-bridge.md):
/// writes an instanced GLB (<c>lapin-live.glb</c>) and a <c>manifest.json</c> atomically into a target sync folder
/// so the Blender add-on (<c>scripts/blender-livesync/lapin_livesync.py</c>) reloads geometry live without touching user materials or cameras.
/// </summary>
public static class BlenderSync
{
    public const string GlbFile = "lapin-live.glb";
    public const string ManifestFile = "manifest.json";

    public static JsonObject Write(Session session, string folder, MeshExportOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(folder)) throw new CommandException("Blender LiveSync needs a target folder path.");
        Directory.CreateDirectory(folder);
        var opts = (options ?? new MeshExportOptions("glb")) with { Format = "glb", Instances = true };
        var (bytes, result) = MeshExport.Write(session, opts);

        var glbPath = Path.Combine(folder, GlbFile);
        var glbTmp = glbPath + ".tmp";
        File.WriteAllBytes(glbTmp, bytes);
        File.Move(glbTmp, glbPath, overwrite: true);

        var manifest = new JsonObject
        {
            ["project"] = session.Model.OfClass("IfcProject").FirstOrDefault()?.Name ?? "Lapin",
            ["revision"] = session.Model.Revision,
            ["updatedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["file"] = GlbFile,
            ["elements"] = result.Elements,
            ["triangles"] = result.Triangles,
            ["materials"] = result.Materials,
        };
        var manifestPath = Path.Combine(folder, ManifestFile);
        var manifestTmp = manifestPath + ".tmp";
        File.WriteAllText(manifestTmp, manifest.ToJsonString());
        File.Move(manifestTmp, manifestPath, overwrite: true);

        return new JsonObject
        {
            ["folder"] = folder,
            ["glbPath"] = glbPath,
            ["manifestPath"] = manifestPath,
            ["revision"] = session.Model.Revision,
            ["elements"] = result.Elements,
            ["triangles"] = result.Triangles,
        };
    }
}
