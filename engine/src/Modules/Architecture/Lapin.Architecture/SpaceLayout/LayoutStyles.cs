using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// Layout styles (docs/plan-shell-volume.md §2.5, decision 3672; stage 5): named sets of the space layout's build rules (wall
/// types by role, the slab, heights, openings by function, the stair, outdoor spaces, the roof), kept in the project as
/// <c>LapinLayoutStyle</c> resources and edited in a dialog, read and written by the notebook (<c>style("Brick house")</c>).
/// A build's <c>rules.style</c> takes a style's rules under its own (the build's own win, key by key, objects merged); a space's
/// <c>style=</c> on its programme line gives it that style's openings (an <c>openings</c> list, or the entry of its id or
/// function in an <c>openings</c> object). The rules stay plain data, so code keeps full control.
/// </summary>
public static class LayoutStyles
{
    public const string Class = "LapinLayoutStyle";

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Layout style", [], "#8a6d3b", Kind: "resource", Template: false));

        // The project's styles, then the built-in ones it has none of the same name of: [{id, name, rules, builtIn?, frame}] (frame: the
        // colour its frames build, for its card).
        r.Query("layoutStyles", (q, _) => new JsonObject
        {
            ["styles"] = new JsonArray([
                .. q.Model.OfClass(Class).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(e => (JsonNode)new JsonObject
                    {
                        ["id"] = e.Id, ["name"] = e.Name, ["rules"] = e.Attrs["rules"]?.DeepClone() ?? new JsonObject(),
                        ["frame"] = FrameOf(e.Name, e.Attrs["rules"] as JsonObject ?? []),
                    }),
                .. BuiltIn.Where(b => !q.Model.OfClass(Class).Any(e => string.Equals(e.Name, b.Name, StringComparison.OrdinalIgnoreCase)))
                    .Select(b => (JsonNode)new JsonObject { ["id"] = b.Id, ["name"] = b.Name, ["rules"] = b.Rules(), ["builtIn"] = true, ["frame"] = FrameOf(b.Name, b.Rules()) }),
            ]),
        });

        // A style saved ({id?, name, rules}): a new one without an id, else that one changed. One undo step. {id, name}.
        r.Command("saveLayoutStyle", "Layout style", (ctx, a) =>
        {
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A style has a name.");
            var rules = a["rules"] as JsonObject ?? throw new CommandException("A style's rules are an object: {types, slab, openings, roof, …}.");
            if (rules.ContainsKey("style")) throw new CommandException("A style does not name another style.");
            // A built-in style's id: a copy of it in the project (of the same name, it then wins over the built-in one).
            var existing = (string?)a["id"] is { Length: > 0 } id && !BuiltIn.Any(b => b.Id == id) ? ctx.Model.Get(id) is { Class: Class } e ? e : throw new CommandException("There is no such style.") : null;
            if (ctx.Model.OfClass(Class).Any(x => x.Id != existing?.Id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new CommandException($"There is a style called „{name}” already.");
            var attrs = existing?.CloneAttrs() ?? [];
            attrs["rules"] = rules.DeepClone();
            if (existing == null)
            {
                var made = new Entity(ctx.NewId(), Class, name, attrs);
                ctx.Add(made);
                return new JsonObject { ["id"] = made.Id, ["name"] = name };
            }
            ctx.Replace(existing.With(name: name, attrs: attrs));
            return new JsonObject { ["id"] = existing.Id, ["name"] = name };
        });

        r.Command("deleteLayoutStyle", "Delete layout style", (ctx, a) =>
        {
            if (BuiltIn.Any(b => b.Id == (string?)a["id"])) throw new CommandException("A built-in style cannot be deleted: save a copy under another name to change it.");
            if (ctx.Model.Get((string?)a["id"] ?? "") is not { Class: Class } e) throw new CommandException("There is no such style.");
            ctx.Remove(e.Id);
            return null;
        });
    }

    /// <summary>A project's style by its name (or id), or null.</summary>
    public static Entity? Find(IModelView m, string nameOrId) =>
        m.Get(nameOrId) is { Class: Class } byId ? byId : m.OfClass(Class).FirstOrDefault(e => string.Equals(e.Name, nameOrId, StringComparison.OrdinalIgnoreCase));

    /// <summary>A style's rules by its name (or id): the project's, else a built-in one of that name (a copy); null when neither.</summary>
    public static JsonObject? RulesOf(IModelView m, string nameOrId) =>
        Find(m, nameOrId) is { } own ? (JsonObject)(own.Attrs["rules"]?.DeepClone() ?? new JsonObject())
        : BuiltIn.FirstOrDefault(b => b.Id == nameOrId || string.Equals(b.Name, nameOrId, StringComparison.OrdinalIgnoreCase))?.Rules();

    /// <summary>A style Lapin ships (decision 3812): its rules made in code, offered beside the project's; a project style of the same name wins.</summary>
    /// <param name="Frame">The colour its doors' and windows' frames are when its rules do not say (<c>frame</c>): shown on its card.</param>
    public sealed record BuiltInStyle(string Id, string Name, Func<JsonObject> Rules, string? Frame = null);

    /// <summary>
    /// The built-in styles: <c>Modern</c> (<see cref="ModernStyle"/>), <c>Traditional</c> and <c>Brick</c> (<see cref="HouseStyles"/>,
    /// decision 3849).
    /// </summary>
    public static readonly IReadOnlyList<BuiltInStyle> BuiltIn =
    [
        new("builtin:modern", ModernStyle.Name, ModernStyle.Rules, ModernStyle.Frame),
        new("builtin:traditional", HouseStyles.TraditionalName, HouseStyles.Traditional, HouseStyles.TraditionalFrame),
        new("builtin:brick", HouseStyles.BrickName, HouseStyles.Brick, HouseStyles.BrickFrame),
    ];

    /// <summary>Lapin's default windows' frame colour (<see cref="JoinerySpec.DefaultWindow"/>).</summary>
    public const string DefaultFrame = "#f2f2f2";

    /// <summary>The frames' colour a style builds (decision 3849, its card's field): its <c>frame</c>, else the built-in style's of that name, else Lapin's.</summary>
    public static string FrameOf(string name, JsonObject rules) =>
        (string?)rules["frame"] is { Length: > 0 } f ? f
        : BuiltIn.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))?.Frame ?? DefaultFrame;

    /// <summary>
    /// A build's rules with the styles they name worked in: <c>style</c> (the rules over the style's), then each space's
    /// <c>style=</c> (its openings). Throws when a style named is not in the project.
    /// </summary>
    public static JsonObject Resolve(IModelView m, JsonObject rules, Layout layout)
    {
        var o = (JsonObject)rules.DeepClone();
        if ((string?)o["style"] is { Length: > 0 } name)
        {
            var style = RulesOf(m, name) ?? throw new CommandException($"The project has no layout style „{name}”.");
            o.Remove("style");
            o = Merge(style, o);
        }
        foreach (var sp in layout.Programme.Where(p => p.Style is { Length: > 0 }))
        {
            var style = RulesOf(m, sp.Style!) ?? throw new CommandException($"„{sp.Id}” has the style „{sp.Style}”, which the project does not have.");
            var openings = style["openings"];
            var mine = openings is JsonArray ? openings
                : openings is JsonObject byKey ? byKey[sp.Id] ?? (sp.Function is { } f ? byKey[f] ?? byKey[f.ToLowerInvariant()] : null)
                : null;
            if (mine == null) continue;
            var into = o["openings"] as JsonObject ?? (JsonObject)(o["openings"] = new JsonObject());
            if (!into.ContainsKey(sp.Id)) into[sp.Id] = mine.DeepClone();
        }
        return o;
    }

    /// <summary><paramref name="over"/> merged over <paramref name="under"/>: objects key by key, anything else replaced.</summary>
    public static JsonObject Merge(JsonObject under, JsonObject over)
    {
        foreach (var (k, v) in over)
            under[k] = v is JsonObject vo && under[k] is JsonObject uo ? Merge((JsonObject)uo.DeepClone(), vo) : v?.DeepClone();
        return under;
    }
}
