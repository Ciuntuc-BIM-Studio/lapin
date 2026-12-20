using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Rebar;

/// <summary>
/// A host's box in its own frame (decision 1424, plan-rebar-free S8): its body's extent along its plan direction <see cref="Angle"/>
/// (radians; a beam's or a wall's axis, else the element's rotation, else x), across it and up. A free bar that follows its host keeps
/// the box it was laid against (<c>hostFrame</c>) and, when the host moves, turns, grows or changes thickness, each of its points is
/// carried so that it stays as far from the face it was nearest on each axis as it was: the cover kept, the ends following the
/// host's ends.
/// <para>An inclined host (docs/plan-slanted-members.md S4, decision 3781) has a <see cref="Tilt"/> too: the frame turned about its
/// across axis (local y) by that many radians, so a sloped beam's local x runs up its axis (its slope) and a leaning column's local z
/// up its tilted axis (its lean, negative: <see cref="Angle"/> its lean's plan direction). The cover is then kept square to the
/// faces, and a bar follows a host whose slope changes. Absent (0) the box is as before, and stored without it.</para>
/// </summary>
public sealed record HostBox(double Angle, Vec3 Min, Vec3 Max, double Tilt = 0)
{
    public Vec3 Local(Vec3 p)
    {
        var (c, s) = (Math.Cos(Angle), Math.Sin(Angle));
        var (x, y) = (p.X * c + p.Y * s, -p.X * s + p.Y * c);
        if (Tilt == 0) return new Vec3(x, y, p.Z);
        var (ct, st) = (Math.Cos(Tilt), Math.Sin(Tilt));
        return new Vec3(x * ct + p.Z * st, y, -x * st + p.Z * ct);
    }

    public Vec3 World(Vec3 l)
    {
        var (x, z) = (l.X, l.Z);
        if (Tilt != 0)
        {
            var (ct, st) = (Math.Cos(Tilt), Math.Sin(Tilt));
            (x, z) = (l.X * ct - l.Z * st, l.X * st + l.Z * ct);
        }
        var (c, s) = (Math.Cos(Angle), Math.Sin(Angle));
        return new Vec3(x * c - l.Y * s, x * s + l.Y * c, z);
    }

    static double Axis(double x, double a0, double b0, double a1, double b1) => x - a0 <= b0 - x ? a1 + (x - a0) : b1 - (b0 - x);

    /// <summary>A point laid against this box carried onto <paramref name="now"/>: on each axis as far from its nearer face as it was.</summary>
    public Vec3 Carry(Vec3 p, HostBox now)
    {
        var l = Local(p);
        var m = new Vec3(Axis(l.X, Min.X, Max.X, now.Min.X, now.Max.X), Axis(l.Y, Min.Y, Max.Y, now.Min.Y, now.Max.Y), Axis(l.Z, Min.Z, Max.Z, now.Min.Z, now.Max.Z));
        return now.World(m);
    }

    /// <summary>
    /// A stored body's box (decision DEC_S3: a scripted girder or pier made by <c>element.createBody</c>): in the frame its placement
    /// turns it to in plan, along the body's own longest plan direction there (its vertices' principal axis; 0 for a round or
    /// square plan, which has none), so a girder set in world coordinates without a placement still has its axis.
    /// </summary>
    static HostBox? OfStored(IModelView m, IServices services, Entity host)
    {
        double turn = 0;
        List<Vec3> pts;
        if (StoredBodies.InstanceOf(host) is var (bodyId, xf))
        {
            if (m.Get(bodyId) is not { } shared) return null;
            var local = StoredBodies.SharedParts(shared).SelectMany(p => p.Solid.Vertices).ToList();
            if (local.Count == 0) return null;
            turn = Math.Atan2(xf[1], xf[0]) + Principal(local);
            pts = [.. local.Select(p => StoredBodies.Apply(xf, p))];
        }
        else
        {
            pts = StoredBodies.Geometry(host, m, services)?.Parts.Where(p => p.HasSolid).SelectMany(p => p.Solid.Vertices).ToList() ?? [];
            if (pts.Count == 0) return null;
            turn = Principal(pts);
        }
        var frame = new HostBox(Math.Round(turn, 12), default, default);
        var l = pts.Select(frame.Local).ToList();
        return frame with
        {
            Min = new Vec3(l.Min(p => p.X), l.Min(p => p.Y), l.Min(p => p.Z)),
            Max = new Vec3(l.Max(p => p.X), l.Max(p => p.Y), l.Max(p => p.Z)),
        };
    }

    /// <summary>The points' principal plan direction (radians, in (−π/2, π/2]); 0 when they spread alike every way (within 1 %).</summary>
    public static double Principal(IReadOnlyList<Vec3> pts)
    {
        double cx = 0, cy = 0;
        foreach (var p in pts) { cx += p.X; cy += p.Y; }
        cx /= pts.Count; cy /= pts.Count;
        double sxx = 0, syy = 0, sxy = 0;
        foreach (var p in pts) { var (dx, dy) = (p.X - cx, p.Y - cy); sxx += dx * dx; syy += dy * dy; sxy += dx * dy; }
        var spread = Math.Sqrt((sxx - syy) * (sxx - syy) + 4 * sxy * sxy);
        if (spread <= 0.01 * (sxx + syy) || sxx + syy < 1e-18) return 0;
        var a = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
        return Math.Abs(a) < 1e-12 ? 0 : a;
    }

    /// <summary>A direction turned as the box turned.</summary>
    public Vec3 Turn(Vec3 d, HostBox now) => now.World(Local(d));

    public bool Same(HostBox o) => Math.Abs(Angle - o.Angle) < 1e-9 && Math.Abs(Tilt - o.Tilt) < 1e-9 && (Min - o.Min).Length < 1e-7 && (Max - o.Max).Length < 1e-7;

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["angle"] = Math.Round(Angle, 9), ["min"] = FreeBars.J(Min), ["max"] = FreeBars.J(Max) };
        if (Tilt != 0) o["tilt"] = Math.Round(Tilt, 9);
        return o;
    }

    public static HostBox? From(JsonNode? n) => n is JsonObject o && Json.Number(o["angle"]) is { } a && FreeBars.V(o["min"]) is { } lo && FreeBars.V(o["max"]) is { } hi
        ? new HostBox(a, lo, hi, Json.Number(o["tilt"]) ?? 0) : null;

    /// <summary>
    /// An inclined host's frame (S4): a sloped beam's plan direction and slope (rising from its start to its end), a leaning
    /// column's lean direction and minus its lean; null for a level or plumb one (and any other element).
    /// </summary>
    static (double Angle, double Tilt)? Inclined(IModelView m, Entity host)
    {
        if (host.Class == IfcClass.Beam && Beams.SlopeOf(m, host) is { } slope) return (Math.Atan2(slope.U.Y, slope.U.X), Math.Atan(slope.Rise));
        if (host.Class == IfcClass.Column && ColumnLean.Of(m, host) is { } t) return (t.Toward * Math.PI / 180, -t.Rad);
        return null;
    }

    /// <summary>The host's box now, from its body as its module builds it (a script's or a reference's stored body: <see cref="OfStored"/>); null when it has none.</summary>
    public static HostBox? Of(IModelView m, IServices services, Entity host)
    {
        if (StoredBodies.Has(host)) return OfStored(m, services, host);
        ElementGeometry? g;
        try { g = services.Get<IGeometryProducers>()?.Geometry(host.Class)?.Invoke(host, m, services); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or CommandException) { return null; }
        var pts = g?.Parts.Where(p => p.Instances is not { Count: > 0 }).SelectMany(p => p.Solid.Vertices).ToList();
        if (pts is not { Count: > 0 }) return null;
        var angle = 0.0;
        if (host.Attrs["start"] is JsonArray && host.Attrs["end"] is JsonArray)
        {
            var (a, b) = (Args.PointOf(host.Attrs["start"]), Args.PointOf(host.Attrs["end"]));
            if ((b - a).Length > 1e-9) angle = Math.Atan2(b.Y - a.Y, b.X - a.X);
        }
        else if (host.NumOrNull("rotation") is { } deg) angle = deg * Math.PI / 180;
        var tilt = 0.0;
        if (Inclined(m, host) is var (ia, it)) (angle, tilt) = (ia, Math.Round(it, 12));
        var frame = new HostBox(angle, default, default, tilt);
        var local = pts.Select(frame.Local).ToList();
        return frame with
        {
            Min = new Vec3(local.Min(p => p.X), local.Min(p => p.Y), local.Min(p => p.Z)),
            Max = new Vec3(local.Max(p => p.X), local.Max(p => p.Y), local.Max(p => p.Z)),
        };
    }
}

/// <summary>
/// Free bars that follow their host (decision 1424): after every command, a bar whose host's box changed is carried onto the new
/// box (<see cref="HostBox.Carry"/>) in the same undo step; one moved itself in that command (moved together with its host) only
/// takes the new box. And the cover check: a point closer to the host's faces than the cover (the bar's own, else the settings'),
/// or outside the host. A bar may also be anchored into other members (<see cref="AnchorsKey"/>, docs/plan-rebar-anchored.md,
/// decisions 3491–3496): a point outside its host is then checked against the member it lies in, and the length it has in each
/// is reported; the bar follows its host only.
/// </summary>
public static class FreeBarHosts
{
    public const string FrameKey = "hostFrame", FollowKey = "followHost", CoverKey = "cover";
    /// <summary>The members the bar's ends continue into (ids), beside its host; the box each had when last seen; the length asked in each (m).</summary>
    public const string AnchorsKey = "anchorHosts", AnchorFramesKey = "anchorFrames", AnchorageKey = "anchorage";

    /// <summary>Whether the bar follows its host: it has one and was not told not to.</summary>
    public static bool Follows(Entity bar) => bar.Str("host") != null && !(bar.Attrs[FollowKey] is JsonValue v && v.TryGetValue<bool>(out var f) && !f);

    /// <summary>The members the bar is anchored into, as it lists them (none: an empty list).</summary>
    public static IReadOnlyList<string> Anchors(Entity bar) => AnchorsOf(bar.Attrs);

    static List<string> AnchorsOf(JsonObject attrs) => attrs[AnchorsKey] is JsonArray a ? [.. a.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>()] : [];

    /// <summary>The bar's attributes with the box its host has now and each anchor's (or none, when it follows none).</summary>
    public static void Sync(IModelView m, IServices services, JsonObject attrs)
    {
        var bar = new Entity("", FreeBars.Class, "", attrs);
        if (!Follows(bar) || m.Get(bar.Str("host")!) is not { } host || HostBox.Of(m, services, host) is not { } box) { attrs.Remove(FrameKey); attrs.Remove(AnchorFramesKey); return; }
        attrs[FrameKey] = box.ToJson();
        var frames = new JsonObject();
        foreach (var id in AnchorsOf(attrs))
            if (m.Get(id) is { } anchor && HostBox.Of(m, services, anchor) is { } ab) frames[id] = ab.ToJson();
        if (frames.Count > 0) attrs[AnchorFramesKey] = frames; else attrs.Remove(AnchorFramesKey);
    }

    /// <summary>The bar's attributes carried from its kept box onto <paramref name="now"/>: its points, its path, its set's direction, its hooks' sides.</summary>
    public static JsonObject Carried(Entity bar, HostBox was, HostBox now)
    {
        var attrs = bar.CloneAttrs();
        foreach (var key in new[] { "points", "path" })
            if (attrs[key] is JsonArray a) attrs[key] = new JsonArray([.. a.Select(FreeBars.V).OfType<Vec3>().Select(p => (JsonNode)FreeBars.J(was.Carry(p, now)))]);
        if (FreeBars.V(attrs["direction"]) is { } d) attrs["direction"] = FreeBars.J(was.Turn(d, now));
        if (attrs["hooks"] is JsonObject hooks)
            foreach (var end in new[] { "start", "end" })
                if (hooks[end] is JsonObject h && FreeBars.V(h["toward"]) is { } tw) h["toward"] = FreeBars.J(was.Turn(tw, now));
        attrs[FrameKey] = now.ToJson();
        return attrs;
    }

    /// <summary>The classes a bar is hosted in when it finds its host itself.</summary>
    public static readonly string[] HostClasses = [IfcClass.Beam, IfcClass.Column, IfcClass.Slab, IfcClass.Wall, IfcClass.Footing, IfcClass.Stair, IfcClass.Pile, "IfcMember", "IfcRamp"];

    /// <summary>The element of <see cref="HostClasses"/> whose box holds the point (the smallest), or null.</summary>
    public static Entity? HostAt(IModelView m, IServices services, Vec3 p)
    {
        Entity? best = null;
        var least = double.MaxValue;
        // A script's element too (decision DEC_S3: a scripted girder, pier or deck), and a reference's; a script's proxy as well.
        foreach (var e in HostClasses.SelectMany(m.OfClass).Concat(m.OfClass(IfcClass.BuildingElementProxy).Where(ExternalBodies.IsOwned)))
        {
            if (HostBox.Of(m, services, e) is not { } box) continue;
            var l = box.Local(p);
            if (l.X < box.Min.X - 1e-6 || l.Y < box.Min.Y - 1e-6 || l.Z < box.Min.Z - 1e-6 || l.X > box.Max.X + 1e-6 || l.Y > box.Max.Y + 1e-6 || l.Z > box.Max.Z + 1e-6) continue;
            var d = box.Max - box.Min;
            var volume = d.X * d.Y * d.Z;
            if (volume < least) { least = volume; best = e; }
        }
        return best;
    }

    /// <summary>The cover the bar keeps in its host: its own, else the settings'.</summary>
    public static double CoverOf(IModelView m, Entity bar) => bar.NumOrNull(CoverKey) ?? RebarSettings.Of(m).Cover;

    /// <summary>
    /// A member a bar is measured in: a stored body's faces themselves (<see cref="HostMesh"/>), else the box kept with the bar.
    /// </summary>
    sealed record Member(Entity? Host, HostBox? Box, HostMesh? Mesh)
    {
        public bool Inside(Vec3 p) => Mesh?.Inside(p) ?? Nearest(p) >= -1e-6;

        /// <summary>How far the point is from the member's nearest face (m; negative outside a box).</summary>
        public double Nearest(Vec3 p)
        {
            if (Mesh != null) return Mesh.Distance(p);
            var l = Box!.Local(p);
            return Math.Min(Math.Min(Math.Min(l.X - Box.Min.X, l.Y - Box.Min.Y), l.Z - Box.Min.Z), Math.Min(Math.Min(Box.Max.X - l.X, Box.Max.Y - l.Y), Box.Max.Z - l.Z));
        }

        /// <summary>How much of the segment from <paramref name="a"/> to <paramref name="b"/> lies inside (m).</summary>
        public double InsideLength(Vec3 a, Vec3 b)
        {
            if (Mesh != null) return Mesh.InsideLength(a, b);
            var (la, lb) = (Box!.Local(a), Box.Local(b));
            var d = lb - la;
            double t0 = 0, t1 = 1;
            foreach (var (p, dd, lo, hi) in new[] { (la.X, d.X, Box.Min.X, Box.Max.X), (la.Y, d.Y, Box.Min.Y, Box.Max.Y), (la.Z, d.Z, Box.Min.Z, Box.Max.Z) })
            {
                if (Math.Abs(dd) < 1e-15) { if (p < lo - 1e-9 || p > hi + 1e-9) return 0; continue; }
                var (u, v) = ((lo - p) / dd, (hi - p) / dd);
                if (u > v) (u, v) = (v, u);
                t0 = Math.Max(t0, u);
                t1 = Math.Min(t1, v);
                if (t1 <= t0) return 0;
            }
            return (t1 - t0) * d.Length;
        }
    }

    /// <summary>The host as the bar is measured in it: its stored body's faces, else the box kept with the bar.</summary>
    static Member? HostMember(IModelView m, Entity bar)
    {
        if (!Follows(bar) || HostBox.From(bar.Attrs[FrameKey]) is not { } box) return null;
        var host = m.Get(bar.Str("host")!);
        return new Member(host, box, host != null && StoredBodies.Has(host) ? HostMesh.Of(m, host) : null);
    }

    /// <summary>The members the bar is anchored into as it is measured in them (those that are gone, or have no box kept, left out).</summary>
    static List<Member> AnchorMembers(IModelView m, Entity bar)
    {
        var o = new List<Member>();
        var anchors = Anchors(bar);
        if (anchors.Count == 0) return o;
        var frames = bar.Attrs[AnchorFramesKey] as JsonObject;
        foreach (var id in anchors)
        {
            if (m.Get(id) is not { } host) continue;
            var mesh = StoredBodies.Has(host) ? HostMesh.Of(m, host) : null;
            var box = HostBox.From(frames?[id]);
            if (mesh == null && box == null) continue;
            o.Add(new Member(host, box, mesh));
        }
        return o;
    }

    /// <summary>
    /// The cover check: each point inside the host with its surface at least the cover from every face. Against the kept box; a
    /// stored body's (a script's girder, decision DEC_S3) against its faces themselves (<see cref="HostMesh"/>), so a box
    /// girder's void, a round pier and a varying depth are what the bar is measured to. A point outside the host may lie in a
    /// member the bar is anchored into, measured to that member's faces; with its own <see cref="AnchorageKey"/>, a member it
    /// has less of its length in than that is listed (<paramref name="shape"/>: the bar worked out, for its centreline).
    /// </summary>
    public static IEnumerable<FreeBarIssue> Check(IModelView m, Entity bar, IReadOnlyList<Vec3> points, FreeBarShape? shape = null)
    {
        if (HostMember(m, bar) is not { } host) yield break;
        var cover = CoverOf(m, bar);
        var r = (bar.NumOrNull("diameter") ?? 0.012) / 2;
        var anchors = AnchorMembers(m, bar);
        var anchored = Anchors(bar).Count > 0;
        for (var i = 0; i < points.Count; i++)
        {
            // The host first, then each member it is anchored into: the first that gives the point its cover, else the best of those it lies in.
            double? best = null;
            foreach (var member in anchors.Count == 0 ? [host] : (IEnumerable<Member>)[host, .. anchors])
            {
                if (!member.Inside(points[i])) continue;
                var have = member.Nearest(points[i]) - r;
                if (best == null || have > best) best = have;
                if (have >= cover - 0.001) break;
            }
            if (best is not { } got)
            {
                yield return new FreeBarIssue("outside", i, anchored
                    ? FormattableString.Invariant($"Point {i + 1} of the bar is outside its host and the members it is anchored into.")
                    : FormattableString.Invariant($"Point {i + 1} of the bar is outside its host."));
                continue;
            }
            if (got < cover - 0.001) yield return CoverIssue(i, got, cover);
        }
        if (bar.NumOrNull(AnchorageKey) is not { } need || anchors.Count == 0 || shape == null) yield break;
        var chain = FreeBars.Chain(shape.Centreline);
        foreach (var member in anchors)
        {
            var length = Embedded(member, chain);
            if (length >= need - 0.001) continue;
            var at = Math.Max(0, Enumerable.Range(0, points.Count).FirstOrDefault(i => member.Inside(points[i]), 0));
            yield return new FreeBarIssue("anchorage", at, FormattableString.Invariant(
                $"The bar is anchored {Mm(length)} mm into {member.Host!.Name}, under the {Mm(need)} mm asked."));
        }
    }

    static string Mm(double m) => Math.Round(m * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture);

    static double Embedded(Member member, IReadOnlyList<Vec3> chain)
    {
        var sum = 0.0;
        for (var k = 0; k + 1 < chain.Count; k++) sum += member.InsideLength(chain[k], chain[k + 1]);
        return sum;
    }

    /// <summary>
    /// The length of the bar's centreline (its bends and hooks' tails too) in each member it is anchored into, in the order it lists
    /// them: {host, name, length (m)}; a member whose box is not kept (the bar follows no host) has no length.
    /// </summary>
    public static JsonArray AnchoredLengths(IModelView m, Entity bar, FreeBarShape shape)
    {
        var o = new JsonArray();
        var members = AnchorMembers(m, bar).ToDictionary(x => x.Host!.Id);
        var chain = FreeBars.Chain(shape.Centreline);
        foreach (var id in Anchors(bar))
        {
            if (m.Get(id) is not { } host) continue;
            o.Add((JsonNode)new JsonObject
            {
                ["host"] = id, ["name"] = host.Name,
                ["length"] = members.TryGetValue(id, out var member) ? Math.Round(Embedded(member, chain), 4) : null,
            });
        }
        return o;
    }

    static FreeBarIssue CoverIssue(int i, double have, double cover) =>
        new("cover", i, FormattableString.Invariant($"At point {i + 1} the bar has {Math.Round(have * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture)} mm of cover, under the {Math.Round(cover * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture)} mm asked."));
}

/// <summary>
/// The bars carried after every command that changed their host (<see cref="FreeBarHosts"/>); a bar whose anchor member changed
/// takes that member's box as it is now, not moved (docs/plan-rebar-anchored.md): its check then says whether it still lies in it.
/// </summary>
sealed class FreeBarFollowUp : ICommandFollowUp
{
    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var changes = edit.EntityChanges;
        if (changes.Count == 0) return result;
        var m = ctx.Model;
        // Only when something besides free bars changed: a bar's own edit syncs itself.
        if (changes.All(ch => (ch.After ?? ch.Before) is { } e && FreeBars.Is(e))) return result;
        var bars = FreeBars.Of(m).Where(FreeBarHosts.Follows).ToList();
        if (bars.Count == 0) return result;
        var moved = changes.Select(ch => ch.Id).ToHashSet();
        var boxes = new Dictionary<string, HostBox?>();
        HostBox? BoxOf(Entity host)
        {
            if (!boxes.TryGetValue(host.Id, out var box)) boxes[host.Id] = box = HostBox.Of(m, ctx.Services, host);
            return box;
        }
        foreach (var bar in bars)
        {
            if (m.Get(bar.Str("host")!) is not { } host) continue;
            JsonObject? attrs = null;
            if (BoxOf(host) is { } now)
            {
                var was = HostBox.From(bar.Attrs[FreeBarHosts.FrameKey]);
                if (was == null || !was.Same(now))
                {
                    // Moved with its host in this command, or never laid against it: it only takes the box as it is now.
                    if (was == null || moved.Contains(bar.Id)) { attrs = bar.CloneAttrs(); attrs[FreeBarHosts.FrameKey] = now.ToJson(); }
                    else attrs = FreeBarHosts.Carried(bar, was, now);
                }
            }
            // The members it is anchored into: their boxes as they are now, the bar left where it is.
            var anchors = FreeBarHosts.Anchors(bar);
            if (anchors.Count > 0)
            {
                var kept = bar.Attrs[FreeBarHosts.AnchorFramesKey] as JsonObject;
                JsonObject? frames = null;
                foreach (var id in anchors)
                {
                    if (m.Get(id) is not { } anchor || BoxOf(anchor) is not { } box) continue;
                    if (HostBox.From(kept?[id]) is { } had && had.Same(box)) continue;
                    frames ??= kept != null ? (JsonObject)kept.DeepClone() : new JsonObject();
                    frames[id] = box.ToJson();
                }
                if (frames != null) { attrs ??= bar.CloneAttrs(); attrs[FreeBarHosts.AnchorFramesKey] = frames; }
            }
            if (attrs != null) ctx.Replace(bar.With(attrs: attrs));
        }
        return result;
    }
}

/// <summary>
/// A stored body's triangles in world coordinates (decision DEC_S3), read from its parts as kept (to 0.1 mm, as written), once per
/// version of the element: whether a point is inside it (a ray's crossings, the majority of three rays) and how far it is from its
/// nearest face. A body of more than <see cref="MaxTriangles"/> triangles has none (the box check stands).
/// </summary>
public sealed class HostMesh
{
    public const int MaxTriangles = 50_000;
    readonly Vec3[] _a, _b, _c;

    HostMesh(List<(Vec3, Vec3, Vec3)> tris)
    {
        _a = [.. tris.Select(t => t.Item1)];
        _b = [.. tris.Select(t => t.Item2)];
        _c = [.. tris.Select(t => t.Item3)];
    }

    public int Count => _a.Length;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, HostMesh?[]> Meshes = new();

    public static HostMesh? Of(IModelView m, Entity host) => Meshes.GetValue(host, h => [Build(m, h)])[0];

    static HostMesh? Build(IModelView m, Entity host)
    {
        JsonObject? body;
        double[]? xf = null;
        if (StoredBodies.InstanceOf(host) is var (bodyId, placed)) { body = m.Get(bodyId)?.Attrs[StoredBodies.Key] as JsonObject; xf = placed; }
        else body = host.Attrs[StoredBodies.Key] as JsonObject;
        if (body?["parts"] is not JsonArray parts) return null;
        var tris = new List<(Vec3, Vec3, Vec3)>();
        foreach (var part in parts.OfType<JsonObject>())
        {
            var (v, t) = StoredBodies.ReadPart(part);
            var n = v.Length / 3;
            Vec3 P(int i) { var p = new Vec3(v[3 * i], v[3 * i + 1], v[3 * i + 2]); return xf != null ? StoredBodies.Apply(xf, p) : p; }
            for (var k = 0; k + 2 < t.Length; k += 3)
            {
                if (t[k] < 0 || t[k + 1] < 0 || t[k + 2] < 0 || t[k] >= n || t[k + 1] >= n || t[k + 2] >= n) continue;
                tris.Add((P(t[k]), P(t[k + 1]), P(t[k + 2])));
                if (tris.Count > MaxTriangles) return null;
            }
        }
        return tris.Count > 0 ? new HostMesh(tris) : null;
    }

    /// <summary>Whether the point is inside: two of three slanted rays cross the faces an odd number of times.</summary>
    public bool Inside(Vec3 p)
    {
        Vec3[] rays = [new(0.8017, 0.4561, 0.3863), new(-0.3517, 0.8213, -0.4491), new(0.1931, -0.5279, 0.8271)];
        var odd = 0;
        foreach (var d in rays)
        {
            var hits = 0;
            for (var i = 0; i < _a.Length; i++) if (Crosses(p, d, _a[i], _b[i], _c[i])) hits++;
            if (hits % 2 == 1) odd++;
        }
        return odd >= 2;
    }

    /// <summary>
    /// How much of the segment from <paramref name="a"/> to <paramref name="b"/> lies inside (m): cut where it crosses the faces,
    /// each piece inside when its middle is (<see cref="Inside"/>).
    /// </summary>
    public double InsideLength(Vec3 a, Vec3 b)
    {
        var d = b - a;
        var len = d.Length;
        if (len < 1e-12) return 0;
        var ts = new List<double> { 0, 1 };
        for (var i = 0; i < _a.Length; i++)
            if (Along(a, d, _a[i], _b[i], _c[i]) is { } t && t > 0 && t < 1) ts.Add(t);
        ts.Sort();
        var sum = 0.0;
        for (var k = 0; k + 1 < ts.Count; k++)
        {
            var (t0, t1) = (ts[k], ts[k + 1]);
            if (t1 - t0 < 1e-9) continue;
            if (Inside(a + d * ((t0 + t1) / 2))) sum += (t1 - t0) * len;
        }
        return sum;
    }

    /// <summary>Where along <paramref name="d"/> from <paramref name="o"/> (in its lengths) the line crosses the triangle, or null.</summary>
    static double? Along(Vec3 o, Vec3 d, Vec3 a, Vec3 b, Vec3 c)
    {
        var (e1, e2) = (b - a, c - a);
        var h = Vec3.Cross(d, e2);
        var det = Vec3.Dot(e1, h);
        if (Math.Abs(det) < 1e-15) return null;
        var f = 1 / det;
        var s = o - a;
        var u = f * Vec3.Dot(s, h);
        if (u < -1e-9 || u > 1 + 1e-9) return null;
        var q = Vec3.Cross(s, e1);
        var w = f * Vec3.Dot(d, q);
        if (w < -1e-9 || u + w > 1 + 1e-9) return null;
        return f * Vec3.Dot(e2, q);
    }

    /// <summary>Möller–Trumbore: whether the ray from <paramref name="o"/> along <paramref name="d"/> crosses the triangle ahead of it.</summary>
    static bool Crosses(Vec3 o, Vec3 d, Vec3 a, Vec3 b, Vec3 c)
    {
        var (e1, e2) = (b - a, c - a);
        var h = Vec3.Cross(d, e2);
        var det = Vec3.Dot(e1, h);
        if (Math.Abs(det) < 1e-15) return false;
        var f = 1 / det;
        var s = o - a;
        var u = f * Vec3.Dot(s, h);
        if (u < 0 || u > 1) return false;
        var q = Vec3.Cross(s, e1);
        var w = f * Vec3.Dot(d, q);
        if (w < 0 || u + w > 1) return false;
        return f * Vec3.Dot(e2, q) > 1e-12;
    }

    /// <summary>How far the point is from the nearest face (m).</summary>
    public double Distance(Vec3 p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < _a.Length; i++) best = Math.Min(best, (Closest(p, _a[i], _b[i], _c[i]) - p).Length);
        return best;
    }

    /// <summary>The triangle's point nearest <paramref name="p"/> (Ericson, Real-Time Collision Detection, 5.1.5).</summary>
    public static Vec3 Closest(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
    {
        Vec3 ab = b - a, ac = c - a, ap = p - a;
        double d1 = Vec3.Dot(ab, ap), d2 = Vec3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        var bp = p - b;
        double d3 = Vec3.Dot(ab, bp), d4 = Vec3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        var cp = p - c;
        double d5 = Vec3.Dot(ab, cp), d6 = Vec3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        var denom = 1 / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }
}
