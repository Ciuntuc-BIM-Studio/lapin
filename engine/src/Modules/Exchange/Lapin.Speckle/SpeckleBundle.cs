using System.Collections;
using Speckle.Objects.Data;
using Speckle.Objects.Other;
using Speckle.Sdk;
using Speckle.Sdk.Bundles;
using Speckle.Sdk.Bundles.Handles;
using Speckle.Sdk.Models;
using Speckle.Sdk.Models.Collections;
using SpecLevel = Speckle.Bundle.Spec.Level;
using SpecMaterial = Speckle.Bundle.Spec.Material;

namespace Lapin.Speckle;

/// <summary>
/// The model as a Speckle bundle (decision 1105): what <see cref="SpeckleConvert"/> makes (Project → Building → Storey →
/// IFC class, each element a data object keyed by its GlobalId, its meshes, materials and storeys), written into the SDK's
/// <see cref="BundleBuilder"/> for <c>Send3</c>, the send of servers from Speckle 2026.9 on. Each bundle holds the whole
/// model sent, so every version stands on its own: a legacy send (<c>Send2</c>) uploads only the objects the server does
/// not already have (its local cache and the server's own check), and on app.speckle.systems a second send of the same
/// model gave a version that showed nothing. The same tree, the same GlobalIds as applicationIds, the same properties.
/// </summary>
public static class SpeckleBundle
{
    /// <summary>The data objects' Speckle type, as the legacy send names them.</summary>
    const string DataObjectType = "Objects.Data.DataObject";

    /// <summary>A bundle of <paramref name="root"/>, written by <paramref name="producer"/> (Lapin), in metres; the caller sends and disposes it.</summary>
    public static BundleBuilder Build(RootCollection root, ISpeckleApplication producer, CancellationToken ct = default)
    {
        var b = new BundleBuilder(producer, "m");
        try
        {
            // The materials and the meshes each colours; the storeys and the elements on each.
            var materialOf = new Dictionary<string, BundleMaterial>(StringComparer.Ordinal);
            if (root["renderMaterialProxies"] is IEnumerable proxies)
                foreach (var p in proxies.OfType<RenderMaterialProxy>())
                {
                    var mat = p.value;
                    var key = p.applicationId ?? mat.applicationId ?? mat.name;
                    var handle = b.GetOrAddMaterial(key, new SpecMaterial(mat.name, mat.diffuse, mat.opacity, mat.metalness, mat.roughness, null, null));
                    foreach (var id in p.objects) materialOf[id] = handle;
                }
            var levelOf = new Dictionary<string, BundleLevel>(StringComparer.Ordinal);
            if (root["levelProxies"] is IEnumerable levels)
                foreach (var l in levels.OfType<LevelProxy>())
                {
                    var elevation = l.value.properties.TryGetValue("elevation", out var e) && e is IConvertible c ? c.ToDouble(System.Globalization.CultureInfo.InvariantCulture) : 0;
                    var handle = b.GetOrAddLevel(l.applicationId ?? l.value.name, new SpecLevel(l.value.name, elevation));
                    foreach (var id in l.objects) levelOf[id] = handle;
                }

            // What the project says of the send (source, units, origin, what, notes): the model's own properties.
            foreach (var (k, v) in root.properties)
                b.AddModelProperty(k, v is IEnumerable list and not string ? string.Join("; ", list.Cast<object?>()) : v);

            var top = b.GetOrAddContainer(root.applicationId ?? "project", root.name, null, "Project");

            void Collect(Collection c, BundleContainer parent)
            {
                foreach (var child in c.elements)
                {
                    ct.ThrowIfCancellationRequested();
                    switch (child)
                    {
                        case DataObject d:
                            Element(d, parent, null);
                            break;
                        case Collection sub:
                            var subtype = sub.elements.Any(x => x is DataObject) ? "Category" : "Collection";
                            Collect(sub, b.GetOrAddContainer(sub.applicationId ?? $"{parent.Key}/{sub.name}", sub.name, parent, subtype));
                            break;
                    }
                }
            }

            void Element(DataObject d, BundleContainer? collection, BundleObject? parent)
            {
                var id = d.applicationId ?? throw new InvalidOperationException($"„{d.name}” has no GlobalId to send.");
                var o = b.GetOrAddObject(id);
                d.properties.TryGetValue("IFC class", out var ifcClass);
                o.SetProperties(d.properties, d.name, DataObjectType, ifcClass as string, null, null, null);
                if (parent != null) parent.AddChild(o, null);
                else o.Collection = collection;
                if (levelOf.TryGetValue(id, out var level)) o.Level = level;
                foreach (var mesh in d.displayValue)
                {
                    var g = o.AddGeometry(mesh, mesh.applicationId);
                    if (mesh.applicationId != null && materialOf.TryGetValue(mesh.applicationId, out var mat)) g.Material = mat;
                }
                if (d["@elements"] is IEnumerable children)
                    foreach (var child in children.OfType<DataObject>()) Element(child, null, o);
            }

            Collect(root, top);
            return b;
        }
        catch
        {
            b.Dispose();
            throw;
        }
    }
}
