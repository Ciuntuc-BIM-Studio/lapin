using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The Group Manager's visibility (in-app report #269, after Vectorworks' design layers): each group is shown, grey or hidden,
/// for the whole project (<c>display</c> on the group; absent: shown) and, over it, in a view of its own choosing
/// (<c>groupDisplay</c> on the view, {groupId: visible | grey | hidden}; absent: the project's), so a new view follows the project
/// until it is told otherwise. Grey draws its members halftone, as a halftone link (drawings, sheets, PDFs and the 3D's 35 %),
/// hidden leaves them out; both through <see cref="VisibilityGraphics"/>, the one resolver every drawing and the 3D ask. Nothing
/// is stored on the members, and a project made before has neither key, so no upgrade is needed.
/// </summary>
public static partial class GroupDisplay
{
    public const string Key = "display";
    public const string ViewKey = "groupDisplay";
    public const string Visible = "visible", Grey = "grey", Hidden = "hidden";
    public static readonly string[] Modes = [Visible, Grey, Hidden];

    [GeneratedRegex(@"^Group \d+$")]
    private static partial Regex AutoName();

    /// <summary>Whether a group carries a name of its own (not the "Group N" every new group is given).</summary>
    public static bool Named(Entity group) => !AutoName().IsMatch(group.Name);

    /// <summary>A group's display for the project: visible, grey or hidden.</summary>
    public static string Of(Entity group) => group.Str(Key) is Grey or Hidden ? group.Str(Key)! : Visible;

    /// <summary>The view's own display of a group, or null when it follows the project's.</summary>
    public static string? InView(Entity view, string groupId) => (string?)(view.Attrs[ViewKey] as JsonObject)?[groupId] is { } s && Modes.Contains(s) ? s : null;

    /// <summary>
    /// Each member of a group that is not plainly shown, with its group's display as <paramref name="viewRows"/> (a view's own) or
    /// the project's give it: only grey and hidden are listed. Empty when every group is shown.
    /// </summary>
    public static Dictionary<string, string> Members(IModelView m, JsonObject? viewRows)
    {
        var o = new Dictionary<string, string>();
        foreach (var g in Groups.All(m))
        {
            var mode = (string?)viewRows?[g.Id] is { } own && Modes.Contains(own) ? own : Of(g);
            if (mode == Visible) continue;
            foreach (var id in Groups.MembersOf(m, g.Id)) o[id] = mode;
        }
        return o;
    }

    static string Mode(JsonNode? n, bool allowFollow)
    {
        var s = (string?)n;
        if (s == null && allowFollow) return "";
        return s is { } x && Modes.Contains(x) ? x : throw new CommandException($"„{s}” is not visible, grey or hidden.");
    }

    /// <summary>A group as the Group Manager lists it.</summary>
    public static JsonObject ToJson(IModelView m, Entity g, Entity? view)
    {
        var members = Groups.MembersOf(m, g.Id).ToList();
        var storeys = members.Select(id => Spatial.StoreyOf(m, id)?.Id).OfType<string>().Distinct().ToList();
        var viewIds = members.Select(id => m.Get(id)?.Str("viewId")).OfType<string>().Distinct().ToList();
        return new JsonObject
        {
            ["id"] = g.Id, ["name"] = g.Name, ["named"] = Named(g), ["members"] = members.Count,
            ["display"] = Of(g), ["viewDisplay"] = view == null ? null : InView(view, g.Id),
            ["component"] = g.Str("component"), ["class"] = g.Str("ifcClass"), ["source"] = g.Str("source"),
            ["storeys"] = new JsonArray([.. storeys.Select(x => (JsonNode)x)]),
            ["views"] = new JsonArray([.. viewIds.Select(x => (JsonNode)x)]),
        };
    }

    public static void Register(IModuleRegistry r)
    {
        // {ids | id, display: visible | grey | hidden, viewId?}: the project's display of the groups, or, given a view, the view's own
        // (display null: the view follows the project again). A level's default plan becomes its plan view to keep it; the project's
        // 3D view keeps it with its other settings. One undo step.
        r.Command("group.setDisplay", "Group visibility", (ctx, a) =>
        {
            var ids = Args.Ids(a).Where(id => ctx.Model.Get(id) is { Class: Groups.Class }).Distinct().ToList();
            if (ids.Count == 0) throw new CommandException("Select a group to change how it is shown.");
            if ((string?)a["viewId"] is { Length: > 0 } viewId)
            {
                var mode = Mode(a["display"], true);
                void Change(JsonObject attrs)
                {
                    var rows = attrs[ViewKey] as JsonObject ?? [];
                    foreach (var id in ids) { if (mode == "") rows.Remove(id); else rows[id] = mode; }
                    if (rows.Count == 0) attrs.Remove(ViewKey); else attrs[ViewKey] = rows;
                }
                if (viewId == GraphicsSets.View3d)
                {
                    var (v3, write) = GraphicsSets.Target(ctx, viewId);
                    var attrs = v3.CloneAttrs();
                    attrs.Remove("kind");
                    Change(attrs);
                    write(attrs);
                    return new JsonObject { ["id"] = viewId };
                }
                var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("There is no such view.");
                return new JsonObject { ["id"] = Views.OwnView(ctx, view, Change) };
            }
            var display = Mode(a["display"], false);
            foreach (var id in ids)
            {
                var g = ctx.Model.Get(id)!;
                var attrs = g.CloneAttrs();
                if (display == Visible) attrs.Remove(Key); else attrs[Key] = display;
                ctx.Replace(g.With(attrs: attrs));
            }
            return null;
        });

        // The Group Manager's list: {viewId?}: every group with its members' count, whether it is named, its display in the project and
        // the view's own (null: the project's), named groups first by name, then the numbered ones by their number.
        r.Query("group.list", (q, a) =>
        {
            var view = (string?)a["viewId"] is { Length: > 0 } vid ? Views.Find(q.Model, vid) : null;
            static int Number(Entity g) => int.TryParse(g.Name.AsSpan(6), out var n) ? n : 0;
            var all = Groups.All(q.Model).ToList();
            var named = all.Where(Named).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase);
            var numbered = all.Where(g => !Named(g)).OrderBy(Number);
            return new JsonArray([.. named.Concat(numbered).Select(g => (JsonNode)ToJson(q.Model, g, view))]);
        });
    }
}
