using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// How an air terminal is mounted (GitHub issue #194, decisions 1650–1653): <c>mounting</c> on a diffuser or an extract grille,
/// <c>ceiling</c> (the default: what every terminal was, face down, its collar up), <c>wall</c> (a sidewall register or return
/// grille: its face vertical towards the room, its connection at its back, its rotation the wall's) or <c>floor</c> (face up,
/// its connection under it). The role stays what it is; the node's body, ports, plan symbol and IFC predefined type follow:
/// a supply diffuser on a wall is an IfcAirTerminal REGISTER, an extract grille stays GRILLE anywhere.
/// <para>On a wall, the size reads as a wall device's: <c>width</c> across the face, <c>height</c> up it, <c>depth</c> into the
/// wall; the role's own box (width, depth across the face on a ceiling, height the collar) is turned up by swapping its depth
/// and height, and a node's own depth and height swap when its mounting turns between a ceiling or floor and a wall, so the
/// face keeps its size. Hosted (decision 1500), a wall terminal sits on the wall's face like an outlet and follows the wall.</para>
/// </summary>
public static class TerminalMounting
{
    public const string Key = "mounting";
    public const string Ceiling = "ceiling", Wall = "wall", Floor = "floor";
    public static readonly string[] Values = [Ceiling, Wall, Floor];
    /// <summary>The symbol keys of the terminals on a wall (a set may give them their own symbol, an ANSI set its sidewall symbols).</summary>
    public const string DiffuserWall = "diffuserWall", GrilleWall = "grilleWall";
    public static readonly string[] WallKeys = [DiffuserWall, GrilleWall];
    /// <summary>How far under the ceiling a wall terminal's top goes when it is put on a wall without a height (m, indicative).</summary>
    public const double UnderCeiling = 0.15;

    /// <summary>Whether a role takes a mounting: the air terminals.</summary>
    public static bool Takes(Role role) => role.Id is "diffuser" or "grille";

    /// <summary>A terminal's mounting (ceiling when it says none); null for a node of another role.</summary>
    public static string? Of(Entity e) => Nodes.RoleOf(e) is { } r && Takes(r) ? Normal(e.Str(Key)) : null;
    static string Normal(string? v) => v is Wall or Floor ? v : Ceiling;

    public static bool OnWall(Entity e) => Of(e) == Wall;

    /// <summary>The role's box as the node is mounted: on a wall, its depth and height swapped (the face turned up).</summary>
    public static Vec3 DefaultSize(Entity e, Role role) => Takes(role) && e.Str(Key) == Wall ? Turned(role.Size) : role.Size;
    public static Vec3 Turned(Vec3 s) => new(s.X, s.Z, s.Y);

    /// <summary>A port of the terminal as it is mounted (in the node's frame): on a wall at the middle of its back, on a floor under it.</summary>
    public static RolePort Port(Entity e, Role role, RolePort p, Vec3 size) => Of(e) switch
    {
        Wall => p with { At = new Vec3(0, size.Y / 2, size.Z / 2), Dir = new Vec3(0, 1, 0) },
        Floor => p with { At = new Vec3(0, 0, 0), Dir = new Vec3(0, 0, -1) },
        _ => p,
    };

    /// <summary>The IFC predefined type: a supply diffuser on a wall is a REGISTER; otherwise the role's.</summary>
    public static string Predefined(Role role, string? mounting) => role.Id == "diffuser" && mounting == Wall ? "REGISTER" : role.Predefined;

    /// <summary>The symbol key a terminal draws by: on a wall, its wall key; otherwise its role's.</summary>
    public static string? SymbolKey(Entity e, Role role) => Takes(role) && OnWall(e) ? role.Id + "Wall" : null;

    /// <summary>The role a wall key stands for (null when it is not one).</summary>
    public static Role? RoleOfKey(string key) => key switch { DiffuserWall => Roles.Require("diffuser"), GrilleWall => Roles.Require("grille"), _ => null };

    public static string Label(string key) => key == DiffuserWall ? "Sidewall register (supply)" : "Sidewall grille (extract)";

    /// <summary>
    /// The terminal turned from one mounting to another (attributes only, no host): its <c>mounting</c> written (none for a ceiling),
    /// its own depth and height swapped when it turns between lying and standing, its predefined type the mounting's.
    /// </summary>
    public static Entity Turn(Entity e, string from, string to)
    {
        var role = Nodes.RoleOf(e)!;
        var a = e.CloneAttrs();
        if (to == Ceiling) a.Remove(Key); else a[Key] = to;
        if ((from == Wall) != (to == Wall))
        {
            var (d, h) = (a["depth"]?.DeepClone(), a["height"]?.DeepClone());
            a.Remove("depth"); a.Remove("height");
            if (h != null) a["depth"] = h;
            if (d != null) a["height"] = d;
        }
        return e.With(attrs: a, predefinedType: Predefined(role, to));
    }

    /// <summary>
    /// A wall terminal's height when none is given: its top <see cref="UnderCeiling"/> under the ceiling over it (a false ceiling's
    /// or the slab's soffit), measured to its centre from the finished floor; with no ceiling found, its role's height.
    /// </summary>
    public static double WallMount(IModelView m, string? storeyId, Vec2 p, Vec3 size, Role role)
    {
        var floor = HostedDevices.FinishedFloor(m, storeyId, p);
        if (HostedDevices.CeilingOver(m, storeyId, p) is { } c)
        {
            var mount = HostedDevices.Underside(m, c) - UnderCeiling - size.Z / 2 - floor;
            if (mount > size.Z / 2) return Math.Round(mount / 0.005) * 0.005;
        }
        return role.Elevation;
    }

    /// <summary>The mounting a host's face implies: a wall's side a wall, a floor's top a floor, an underside a ceiling.</summary>
    public static string ForFace(string? face) => face switch { "left" or "right" => Wall, "top" => Floor, _ => Ceiling };

    /// <summary>
    /// After its mounting changed (Properties, a script): the terminal turned, and put on a host of that mounting where it is
    /// (a wall face within reach, the ceiling over it, the floor under it) at the mounting's height; nothing found, it lets go of a
    /// host of the other kind and stays where it is (on a floor, its top flush with the storey's level).
    /// </summary>
    public static void Remount(ICommandContext ctx, Entity before, Entity e)
    {
        var m = ctx.Model;
        var role = Nodes.RoleOf(e)!;
        var (from, to) = (Normal(before.Str(Key)), Normal(e.Str(Key)));
        if (from == to) return;
        // Turned (its own depth and height swapped), unless the same edit gave its sizes: those are already the new mounting's.
        static string? J(Entity x, string k) => x.Attrs[k]?.ToJsonString();
        var sized = J(e, "depth") != J(before, "depth") || J(e, "height") != J(before, "height");
        var turned = sized ? e.With(predefinedType: Predefined(role, to)) : Turn(e, from, to);
        var storeyId = Spatial.StoreyOf(m, e.Id)?.Id;
        var attrs = HostedDevices.IsHosted(turned) && ForFace(turned.Str(HostedDevices.FaceKey)) == to ? turned.CloneAttrs() : HostedDevices.Unhosted(turned);
        var hosted = HostedDevices.IsHosted(turned) && ForFace(turned.Str(HostedDevices.FaceKey)) == to;
        if (!hosted && storeyId != null && HostedDevices.Host(m, attrs, role, storeyId, Nodes.Position(turned), to, null))
        {
            hosted = true;
            var probe = turned.With(attrs: attrs);
            attrs[HostedDevices.MountKey] = to == Wall
                ? WallMount(m, storeyId, Nodes.Position(turned), Nodes.Size(m, probe, role), role)
                : to == Floor ? -Nodes.Size(m, probe, role).Z : 0;
            attrs.Remove(HostedDevices.AtKey);
        }
        if (!hosted && to == Floor) attrs["elevation"] = -Nodes.Size(m, turned.With(attrs: attrs), role).Z;
        var with = turned.With(attrs: attrs);
        ctx.Replace(with);
        if (hosted) HostedDevices.Settle(ctx, with);
        else Runs.RefollowOn(ctx, e.Id);
    }
}
