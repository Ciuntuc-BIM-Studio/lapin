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
            var made = 0;
            var per = new JsonObject();
            foreach (var cat in asked)
            {
                // The view read again for each: a category may make the view its own (an implicit plan saved) or change its settings.
                var view = Current(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
                var tagger = taggers.FirstOrDefault(t => t.Categories(ctx.Model, view).Any(c => c.Id == cat))
                    ?? throw new CommandException($"„{cat}” is not a category this view tags.");
                var n = tagger.Tag(ctx, view, cat);
                per[cat] = n;
                made += n;
            }
            return new JsonObject { ["tagged"] = made, ["byCategory"] = per };
        });
    }

    /// <summary>The view as it is now: a level's default plan once saved as its floor plan view (a setting made it its own), that view.</summary>
    static Entity? Current(IModelView m, string viewId) =>
        viewId.StartsWith(StoreyPlans.Prefix, StringComparison.Ordinal) && StoreyPlans.Of(m, viewId[StoreyPlans.Prefix.Length..]) is { } saved ? saved : Views.Find(m, viewId);
}
