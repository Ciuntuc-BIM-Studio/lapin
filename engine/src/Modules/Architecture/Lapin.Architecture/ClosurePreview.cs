using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The Opening closures dialog's preview (forum topic 393, decision 1283, docs/plan-opening-wraps.md stage 2): the closure being
/// edited, as the draft is now, on a window in a piece of wall of a wall type (the one chosen, else the project's first), its frame
/// where the dialog says, with an exterior sill and an interior board when asked; built by the same code that builds a placed
/// window (<see cref="Openings"/>' dressing), in a model of its own, never the project's. Answered as two sections cut through
/// the wall's and the window's parts: a plan through the window's middle height (X along the wall, the window's middle at 0;
/// Y across it, the exterior towards −Y) and a vertical section through its middle (Y across, Z up from the wall's base), each
/// cut face with its material, so the dialog draws the jamb, the head and the sill as they will be built.
/// </summary>
public static class ClosurePreview
{
    const double Margin = 0.6;

    public static JsonObject Of(OpeningClosures.Closure closure, IModelView project, IServices services, string? wallTypeId, string from, bool sills)
    {
        var spec = JoinerySpec.DefaultWindow("Preview");
        if (sills) spec = spec with { Details = new JoineryDetails(SillInside: new JoinerySill(), SillOutside: new JoinerySill(true, 0.04, 0.02, 0.02, 5)) };
        var store = new ModelStore();
        var history = new History(store);
        Entity? wall = null, fill = null;
        var length = spec.Width + 2 * Margin;
        var height = spec.SillHeight + spec.Height + 0.6;
        try
        {
            history.Execute("Preview", edit =>
            {
                foreach (var m in project.OfClass(IfcClass.Material)) edit.Add(m);
                var storey = Spatial.EnsureStorey(edit);
                var own = (wallTypeId != null ? project.Get(wallTypeId) : null) is { Class: IfcClass.WallType } chosen ? chosen : project.OfClass(IfcClass.WallType).FirstOrDefault();
                var layers = own != null ? LayerSets.LayersOf(project, own.Id).Select(l => LayerSets.SpecOf(project, l)).ToList() : null;
                // No lintel in the preview: the closure is what is shown.
                var type = WallTypes.Create(edit, own?.Name, layers is { Count: > 0 } ? layers : WallTypes.DefaultLayers,
                    lintels: new JsonObject { ["mode"] = "none", ["bearing"] = 0, ["height"] = 0.25 });
                wall = Walls.AddUnjoined(edit, storey.Id, new Vec2(-length / 2, 0), new Vec2(length / 2, 0), height, 0, type);
                var joinery = Openings.CreateType(edit, spec);
                fill = Openings.AddFill(edit, store.Get(wall.Id)!, joinery, length / 2, spec.SillHeight);
                var attrs = store.Get(fill.Id)!.CloneAttrs();
                attrs["position"] = new JoineryPosition(JoineryPosition.Froms.Contains(from) ? from : "core").ToJson();
                attrs[OpeningClosures.Key] = closure.ToJson();
                // The draft on the sill edge too, so its bottom (or what it lays under a sill) shows.
                attrs[OpeningClosures.EdgesKey] = new JsonObject { ["sill"] = new JsonObject { [OpeningClosures.Key] = closure.ToJson() } };
                edit.Replace(store.Get(fill.Id)!.With(attrs: attrs));
            });
        }
        catch (CommandException e) { return new JsonObject { ["problem"] = e.Message }; }

        var parts = new List<(string Element, GeometryPart Part)>();
        var problems = new List<string>();
        var producers = services.Get<IGeometryProducers>();
        foreach (var e in new[] { store.Get(wall!.Id)!, store.Get(fill!.Id)! })
        {
            if (producers?.Geometry(e.Class) is not { } producer || producer(e, store, services) is not { } g) continue;
            parts.AddRange(g.Parts.Select(p => (e.Class == IfcClass.Wall ? "wall" : "fill", p)));
            if (e.Class != IfcClass.Wall) problems.AddRange(g.Diagnostics ?? []);
        }
        var solids = parts.Select(p => p.Part.Solid).ToList();
        // Shifted so the window's middle is at X = 0 (the wall was laid from −length/2).
        JsonArray Cut(Vec3 point, Vec3 normal, Func<Vec3, Vec2> flat)
        {
            var (_, faces) = SectionCaps.MakeWithFaces(solids, [ClipPlane.Through(point, normal)]);
            var o = new JsonArray();
            for (var i = 0; i < parts.Count; i++)
            {
                var loops = faces[i].Where(f => Math.Abs(Vec3.Dot(f.Origin - point, normal)) < 1e-6)
                    .SelectMany(f => f.Loops.Select(l => (JsonNode)new JsonArray(l.Select(q => { var w = flat(f.At(q)); return (JsonNode)new JsonArray(Math.Round(w.X, 5), Math.Round(w.Y, 5)); }).ToArray()))).ToArray();
                if (loops.Length == 0) continue;
                var (element, p) = parts[i];
                o.Add((JsonNode)new JsonObject { ["element"] = element, ["name"] = p.Name, ["key"] = p.Key, ["color"] = p.Color, ["material"] = p.Material, ["loops"] = new JsonArray(loops) });
            }
            return o;
        }
        var t = Walls.Section(store, store.Get(wall.Id)!) is { Count: > 0 } bands ? bands.Max(b => b.To) - bands.Min(b => b.From) : Walls.DefaultThickness;
        var mid = spec.SillHeight + spec.Height / 2;
        return new JsonObject
        {
            ["plan"] = Cut(new Vec3(0, 0, mid), new Vec3(0, 0, -1), q => new Vec2(q.X, q.Y)),
            ["section"] = Cut(new Vec3(0, 0, 0), new Vec3(-1, 0, 0), q => new Vec2(q.Y, q.Z)),
            ["width"] = spec.Width, ["sill"] = spec.SillHeight, ["head"] = spec.SillHeight + spec.Height, ["thickness"] = t,
            ["problems"] = new JsonArray(problems.Distinct().Select(x => (JsonNode)x).ToArray()),
        };
    }
}
