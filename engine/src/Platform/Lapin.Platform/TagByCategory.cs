using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What tags a category's elements in a view with one call (forum topic 367, ravk; decision 1189, Revit's "Tag by Category"):
/// a module says which categories it tags in a view and places one tag on each element of the category the view shows that
/// has none there yet. Slopes and levels are the drafting module's, doors and windows the architecture module's.
/// </summary>
public interface ICategoryTags
{
    /// <summary>The categories this module tags in <paramref name="view"/>: an id the command takes, and its label.</summary>
    IEnumerable<(string Id, string Label)> Categories(IModelView m, Entity view);

    /// <summary>Tags every element of <paramref name="category"/> the view shows and has no such tag of in it yet; how many it placed.</summary>
    int Tag(ICommandContext ctx, Entity view, string category);
}

/// <summary>Tag by Category: <c>view.tagCategories {viewId}</c> lists what the product tags in a view; <c>view.tagByCategory {viewId, categories}</c> tags them, one undo step.</summary>
public static class TagByCategory
{
    public static void Register(IModuleRegistry r)
    {
        r.Query("view.tagCategories", (q, a) =>
        {
            var view = Views.Find(q.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var list = new JsonArray();
            foreach (var t in q.Services.All<ICategoryTags>())
                foreach (var (id, label) in t.Categories(q.Model, view))
                    list.Add((JsonNode)new JsonObject { ["id"] = id, ["label"] = label });
            return list;
        });

        r.Command("view.tagByCategory", "Tag by category", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("Tags are placed in a view.");
            if (Views.Find(ctx.Model, viewId) is null) throw new CommandException("There is no such view.");
            var asked = (a["categories"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (asked.Count == 0) throw new CommandException("Tick at least one category.");
            var taggers = ctx.Services.All<ICategoryTags>();
            // Kept to a plan region (forum topic 635, decision 4784): the categories tagged as the region draws them (its cut and
            // range, or the other storey it shows), and only the tags inside its outline kept; they are the plan's annotations.
            var scope = PlanRegions.ScopeOf(ctx.Model, a["region"], Current(ctx.Model, viewId));
            var made = 0;
            var per = new JsonObject();
            foreach (var cat in asked)
            {
                // The view read again for each: a category may make the view its own (an implicit plan saved) or change its settings.
                var view = Current(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
                var tagger = taggers.FirstOrDefault(t => t.Categories(ctx.Model, view).Any(c => c.Id == cat))
                    ?? throw new CommandException($"„{cat}” is not a category this view tags.");
                int n;
                if (scope == null) n = tagger.Tag(ctx, view, cat);
                else
                {
                    var before = Annotations(ctx.Model, view.Id).Select(x => x.Id).ToHashSet();
                    tagger.Tag(ctx, PlanRegions.AsView(ctx.Model, view, scope.Region), cat);
                    n = 0;
                    foreach (var tag in Annotations(ctx.Model, view.Id).Where(x => !before.Contains(x.Id)).ToList())
                        if (Where(tag) is { } at && scope.Holds(at)) n++;
                        else ctx.Remove(tag.Id);
                }
                per[cat] = n;
                made += n;
            }
            return new JsonObject { ["tagged"] = made, ["byCategory"] = per };
        });
    }

    static IEnumerable<Entity> Annotations(IModelView m, string viewId) => m.OfClass(IfcClass.Annotation).Where(x => x.Str("viewId") == viewId);

    /// <summary>Where a tag stands on what it tags: a leader's end on its element, else its point.</summary>
    static Lapin.Geometry.Vec2? Where(Entity tag) => Args.TryPoint(tag.Attrs["end"]) ?? Args.TryPoint(tag.Attrs["a"]) ?? Args.TryPoint(tag.Attrs["at"]);

    /// <summary>The view as it is now: a level's default plan once saved as its floor plan view (a setting made it its own), that view.</summary>
    static Entity? Current(IModelView m, string viewId) =>
        viewId.StartsWith(StoreyPlans.Prefix, StringComparison.Ordinal) && StoreyPlans.Of(m, viewId[StoreyPlans.Prefix.Length..]) is { } saved ? saved : Views.Find(m, viewId);
}
