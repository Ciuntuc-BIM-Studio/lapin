using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// The project before an export, in the import survey's shape (File → Export IFC or Fragments): its elements by kind
/// and discipline, its storeys (every one, the empty ones marked `off`) with how many each holds, so an export is chosen as an import is. The kinds and storeys
/// left out become the elements the export leaves out (<see cref="Excluded"/>).
/// </summary>
public static class ModelSurvey
{
    /// <summary>What an export counts: an element with a body (Lapin's own, or a reference's), not an opening, a grid or an annotation.</summary>
    public static bool IsElement(Session s, Entity e) =>
        (s.Catalog.Geometry(e.Class) != null || StoredBodies.Has(e))
        && e.Class is not (IfcClass.OpeningElement or IfcClass.Grid or IfcClass.Annotation)
        && (s.Catalog.Class(e.Class)?.Kind ?? "element") == "element";

    public static string KindOf(Entity e) => IfcSurvey.KindOf(e.Class, e.Name);

    /// <summary>The kinds an IFC export leaves out unless chosen: entourage, which shows a site's scale but is no part of the building.</summary>
    public static readonly IReadOnlySet<string> OffByDefault = new HashSet<string> { "LapinEntourage" };

    public static JsonObject Of(Session s)
    {
        var m = s.Model;
        var kinds = new Dictionary<string, int>();
        var per = new Dictionary<string, int>();
        var none = 0;
        foreach (var e in m.Entities)
        {
            if (!IsElement(s, e)) continue;
            var kind = KindOf(e);
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            if (Spatial.StoreyOf(m, e.Id) is { } st) per[st.Id] = per.GetValueOrDefault(st.Id) + 1; else none++;
        }
        // Every storey, those with no element too (GitHub issue #196, decision 1610): an empty one starts unticked (`off`), and a storey
        // not chosen is not written (IfcExportOptions.Storeys).
        var storeys = Spatial.Storeys(m).Select(st => (st.Id, st.Name, st.Num("elevation"), per.GetValueOrDefault(st.Id)));
        var o = IfcSurvey.Shape(Spatial.Project(m)?.Name ?? "Project", 0, "Lapin", null, kinds, storeys, none);
        foreach (var st in (o["storeys"] as JsonArray ?? []).OfType<JsonObject>())
            if ((int?)st["count"] == 0) st["off"] = true;
        // The kinds left out unless chosen start unticked.
        foreach (var k in (o["groups"] as JsonArray ?? []).SelectMany(g => g?["kinds"] as JsonArray ?? []).OfType<JsonObject>())
            if (OffByDefault.Contains((string?)k["key"] ?? "")) { k["off"] = true; k["label"] = "Entourage"; }
        return o;
    }

    /// <summary>The elements an export leaves out: of a kind or on a storey not chosen ("" for those on none), those given as hidden, and those outside the section box given.</summary>
    public static HashSet<string> Excluded(Session s, JsonObject p)
    {
        static IReadOnlySet<string>? Set(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x ?? "").ToHashSet() : null;
        var kinds = Set(p["kinds"]);
        var storeys = Set(p["storeys"]);
        var o = Set(p["hidden"])?.ToHashSet() ?? [];
        // Entourage (people, cars) is left out unless the kinds chosen take it or it is asked for (`entourage: true`).
        if (kinds == null && !(p["entourage"] is JsonValue ev && ev.TryGetValue<bool>(out var withEntourage) && withEntourage))
            foreach (var e in s.Model.Entities) if (OffByDefault.Contains(e.Class)) o.Add(e.Id);
        // Only what is inside the 3D view's section box (`sectionBox: {min, max, rot}`, report #222): the elements wholly outside it left out.
        if (p["sectionBox"] is JsonObject box) o.UnionWith(SectionBoxSelection.Outside(s, SectionBoxViews.BoxOf(box)));
        if (kinds == null && storeys == null) return o;
        foreach (var e in s.Model.Entities)
        {
            if (!IsElement(s, e)) continue;
            if (kinds != null && !kinds.Contains(KindOf(e))) { o.Add(e.Id); continue; }
            if (storeys != null && !storeys.Contains(Spatial.StoreyOf(s.Model, e.Id)?.Id ?? "")) o.Add(e.Id);
        }
        return o;
    }
}
