using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Protocol;

/// <summary>
/// The calls that use Lapin.Mesh (3D exports, Fragments, BIM Open Schema, meshes from other programs), apart from
/// <see cref="Dispatch"/>: each in a method of its own, never inlined, so that a call that does not use them touches
/// nothing of that assembly. The browser's engine downloads it the first time one of them runs
/// (docs/plan-browser-engine.md, Lazy parts); the desktop runs them as before.
/// </summary>
public sealed partial class EngineDispatcher
{
    sealed record FragSurveyed(string Key, Lapin.Mesh.Fragments.FragModel Model);
    sealed record BosSurveyed(string Key, Lapin.Mesh.Bos.BosView View);

    static Lapin.Mesh.Fragments.FragImportOptions ImportOptions(JsonObject p) =>
        new(Chosen(p["kinds"]), Chosen(p["storeys"]), p["group"] is not JsonValue gv || !gv.TryGetValue<bool>(out var gb) || gb,
            Editable: (string?)p["mode"] == "editable" || p["editable"] is JsonValue ev && ev.TryGetValue<bool>(out var eb) && eb,
            // "auto" and "editable": recognised from their triangles where a module takes them; "reference" (the default): as the file draws them.
            Recognize: (string?)p["mode"] is "auto" or "editable");

    /// <summary>The model as a 3D mesh (docs/plan-mesh-export.md): glb, gltf, usdz, usda or dae; a 3D view's visible elements, or all; a phase; edges; the origin.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) ExportMesh(JsonObject p, Func<ArraySegment<byte>, string, JsonObject> deliver)
    {
        var options = Lapin.Mesh.MeshExportOptions.From(p, session.Catalog);
        if ((string?)p["link"] is { } linkId) return ExportLinkMesh(linkId, options, p, deliver);
        // The kinds and storeys chosen (the export survey's), and what lies outside a section box (Fragments, BOS: whole elements, as IFC; report #222), left out as the hidden are.
        if (p["kinds"] is JsonArray || p["storeys"] is JsonArray || p["sectionBox"] is JsonObject)
        {
            // A mesh is for showing the model: its entourage goes with it unless the kinds chosen leave it out.
            var q = (JsonObject)p.DeepClone();
            q["entourage"] = true;
            options = options with { Hidden = Lapin.Ifc.ModelSurvey.Excluded(session, q) };
        }
        // The realistic look the interface gave the render links (R5): asked by a live viewer (docs/plan-godot-live.md L5), so a
        // partial export brings a planting's plants and the drawn textures as the link's file has them; plants: "simple" keeps the bodies.
        if (p["realistic"] is JsonValue rv && rv.TryGetValue<bool>(out var realistic) && realistic && _render is Lapin.Mesh.RenderLinkWriter writer)
            options = options with { Realistic = writer.Look.For(session.Query, (string?)p["plants"] != "simple") };
        var (bytes, result) = Lapin.Mesh.MeshExport.Write(session, options);
        var name = $"{(session.Path is { } sp ? Path.GetFileNameWithoutExtension(sp) : "project")}.{result.Extension ?? options.Extension}";
        var delivered = deliver(bytes, name);
        foreach (var (k, v) in result.ToJson()) delivered[k] = v?.DeepClone();
        return (delivered, null);
    }

    /// <summary>
    /// A separate link's 3D (decision 4907): the source exported whole, placed as the link stands and from the host export's
    /// origin, its ids behind the link's (<see cref="Lapin.Mesh.LinkedMesh"/>), so a presenter loads a federated model a model at a time.
    /// A view, ids, cut planes, cameras and the sun are the host's: none is asked of the source; of the hidden, only the link's keys.
    /// </summary>
    (object? Result, Diff? Diff) ExportLinkMesh(string linkId, Lapin.Mesh.MeshExportOptions options, JsonObject p, Func<ArraySegment<byte>, string, JsonObject> deliver)
    {
        var link = session.Model.Get(linkId) is { Class: Links.Class } l ? l : throw new CommandException($"„{linkId}” is not a link.");
        if (!LinkedModels.IsSeparate(link)) throw new CommandException($"„{link.Name}” is part of the project: its elements come with the project's own export.");
        var src = LinkedModels.Of(link, session.Path) ?? throw new CommandException($"„{link.Name}”'s project cannot be found.");
        var (hostOrigin, hostRoot, _) = Lapin.Mesh.MeshScene.OriginOf(session.Model, options.Origin);
        var at = LinkedModels.Placement.Of(link);
        // What the host hides of the link (a 4D day's elements not yet standing, by their keys) hidden in the source by its own ids.
        var prefix = link.Id + "#";
        var hidden = options.Hidden?.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k[prefix.Length..]).ToHashSet();
        var own = options with { Origin = "internal", ViewId = null, Hidden = hidden is { Count: > 0 } ? hidden : null, Ids = null, Planes = null, Cameras = false, Sun = false };
        if (p["realistic"] is JsonValue rv && rv.TryGetValue<bool>(out var realistic) && realistic && _render is Lapin.Mesh.RenderLinkWriter writer)
            own = own with { Realistic = writer.Look.For(src.Session.Query, (string?)p["plants"] != "simple") };
        var (bytes, result) = Lapin.Mesh.MeshExport.Write(src.Session, own, scene => Lapin.Mesh.LinkedMesh.Place(scene, at, hostOrigin, hostRoot, link.Id, link.Name));
        var delivered = deliver(bytes, $"{Path.GetFileNameWithoutExtension(src.File)}.{result.Extension ?? options.Extension}");
        foreach (var (k, v) in result.ToJson()) delivered[k] = v?.DeepClone();
        delivered["link"] = link.Id;
        return (delivered, null);
    }

    /// <summary>The render links' writer (docs/plan-render-bridge.md R2): Lapin.Mesh's, made only off the browser.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static IRenderLinkWriter NewRenderWriter(Session session) => new Lapin.Mesh.RenderLinkWriter(session);

    /// <summary>Blender LiveSync (forum topic 319): writes instanced lapin-live.glb + manifest.json atomically into a target sync folder.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) BlenderSyncExport(JsonObject p)
    {
        var folder = (string?)p["folder"] ?? throw new CommandException("project.blenderSync needs a 'folder' path.");
        var options = Lapin.Mesh.MeshExportOptions.From(p, session.Catalog);
        return (Lapin.Mesh.BlenderSync.Write(session, folder, options), null);
    }

    /// <summary>The 3D formats (docs/plan-render-bridge.md R4): Lapin's own in their order, then those the product's modules registered.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) MeshFormats() => (Lapin.Mesh.MeshFormats.ToJson(session.Catalog), null);

    /// <summary>What a Fragments file holds, in the IFC survey's shape, kept read for the import that follows.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) FragSurvey(JsonObject p)
    {
        var (bytes, name, _, key) = IfcBytes(p);
        ReportProgress("Reading the file", 0, 0);
        var model = Lapin.Mesh.Fragments.FragImport.Read(bytes, name);
        _fragSurveyed = new FragSurveyed(key, model);
        return (Lapin.Mesh.Fragments.FragSurvey.Of(model, name, bytes.Length), null);
    }

    /// <summary>
    /// A That Open Fragments file (.frag, docs/fragments.md) into the open project: its items as references with their bodies, by path or by its bytes;
    /// the kinds and storeys chosen (the survey's), as one group unless asked otherwise.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) ImportFragments(JsonObject p)
    {
        ReportProgress("Reading the file", 0, 0);
        var (bytes, name, _, key) = IfcBytes(p);
        var options = ImportOptions(p);
        var model = _fragSurveyed is FragSurveyed fs && fs.Key == key ? fs.Model : Lapin.Mesh.Fragments.FragImport.Read(bytes, name);
        _fragSurveyed = null;
        var r = Lapin.Mesh.Fragments.FragImport.Run(session, model, name, out var imported, options);
        return (r.ToJson(), imported);
    }

    /// <summary>What a BIM Open Schema file holds (docs/bos.md), in the IFC survey's shape, kept read for the import that follows.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) BosSurvey(JsonObject p)
    {
        var (bytes, name, _, key) = IfcBytes(p);
        ReportProgress("Reading the file", 0, 0);
        var view = Lapin.Mesh.Bos.BosImport.Read(bytes, name);
        _bosSurveyed = new BosSurveyed(key, view);
        return (Lapin.Mesh.Bos.BosSurvey.Of(view, name, bytes.Length), null);
    }

    /// <summary>
    /// A BIM Open Schema file (.bos, docs/bos.md) into the open project, as a Fragments file comes in: references with their bodies,
    /// the kinds and storeys chosen, as one group unless asked otherwise; recognised or made editable on request.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) ImportBos(JsonObject p)
    {
        ReportProgress("Reading the file", 0, 0);
        var (bytes, name, _, key) = IfcBytes(p);
        var options = ImportOptions(p);
        var view = _bosSurveyed is BosSurveyed bs && bs.Key == key ? bs.View : Lapin.Mesh.Bos.BosImport.Read(bytes, name);
        _bosSurveyed = null;
        var r = Lapin.Mesh.Bos.BosImport.Run(session, view, name, out var imported, options);
        return (r.ToJson(), imported);
    }

    /// <summary>A mesh from another program (OBJ, STL, glTF, GLB, PLY, COLLADA .dae/.zae) into the open project as references (MeshImport); a .gltf's buffers beside it read from its folder.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    (object? Result, Diff? Diff) ImportMesh(JsonObject p)
    {
        ReportProgress("Reading the file", 0, 0);
        var (bytes, name, path, _) = IfcBytes(p);
        var r = Lapin.Mesh.MeshImport.Run(session, bytes, name, p, path != null ? Path.GetDirectoryName(path) : null, out var imported);
        return (r.ToJson(), imported);
    }
}
