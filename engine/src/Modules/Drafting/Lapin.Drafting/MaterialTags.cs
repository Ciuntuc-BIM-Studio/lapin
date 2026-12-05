using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Tag by category's Materials (in-app question #236, Darlie: "tag the material… just like revit"; decision 1197): one material
/// tag on each material a view shows (its cut areas', and in a section, an elevation or a saved 3D view the faces it sees), placed
/// where the material shows most, its leader pointing there, its head up and to the right; a material tagged in the view already
/// (a tag reading the material it points at) is left alone. Each is a material tag as the Tag tool places it (the material's name
/// in a box, a straight leader), so it moves, changes and deletes as any.
/// </summary>
public sealed class MaterialTags : ICategoryTags
{
    public const string Category = "materials";

    public IEnumerable<(string Id, string Label)> Categories(IModelView m, Entity view)
    {
        if (view.Id == GraphicsSets.View3d || (view.Str("kind") ?? "plan") is not ("plan" or "section" or "elevation" or "3d")) yield break;
        yield return (Category, "Materials");
    }

    public int Tag(ICommandContext ctx, Entity view, string category)
    {
        if (category != Category) throw new CommandException($"„{category}” is not a category this module tags.");
        var drawn = Views.Render(ctx.Query, view);
        if (drawn.Generated == null || drawn.Frame == null || drawn.Seen == null) return 0;
        var book = DraftingResources.Book(ctx.Model);
        var c = new ViewContext(ctx.Model, view, drawn.Kind, drawn.Frame, drawn.Scale, book, drawn.Generated, ctx.Query.Geometry) { Seen = drawn.Seen, Query = ctx.Query, Services = ctx.Services };
        // What the view's material tags read already.
        var tagged = new HashSet<string>();
        foreach (var t in ctx.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TAG" && x.Str("viewId") == view.Id).ToList())
            if (MaterialKeys.Reads(t.Str("field"), t.Str("template") ?? Tags.FreeText(t)) && ctx.Model.Get(t.Str("element") ?? "") is { } e && Tags.SeenMaterial(c, t, e, p => p) is { } read)
                tagged.Add(read);
        var mm = drawn.Scale / 1000;
        var made = 0;
        foreach (var spot in drawn.Seen.Largest())
        {
            if (!tagged.Add(spot.Material) || ctx.Model.Get(spot.Element) is not { } element || element.Class == IfcClass.Annotation) continue;
            // Up and to the right of where it points, a little further each time so the heads do not stack.
            var at = spot.At + new Vec2(12 + 2 * (made % 4), 9 + 6 * (made % 4)) * mm;
            Tags.Add(ctx, new JsonObject
            {
                ["viewId"] = view.Id, ["element"] = spot.Element, ["field"] = "materialName", ["frame"] = "box",
                ["at"] = new JsonArray(at.X, at.Y), ["end"] = new JsonArray(spot.At.X, spot.At.Y),
            }, freeze: false);
            made++;
        }
        return made;
    }
}
