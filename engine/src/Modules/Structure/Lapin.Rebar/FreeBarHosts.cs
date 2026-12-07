using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// A host's box in its own frame (decision 1424, plan-rebar-free S8): its body's extent along its plan direction <see cref="Angle"/>
/// (radians; a beam's or a wall's axis, else the element's rotation, else x), across it and up. A free bar that follows its host keeps
/// the box it was laid against (<c>hostFrame</c>) and, when the host moves, turns, grows or changes thickness, each of its points is
/// carried so that it stays as far from the face it was nearest on each axis as it was: the cover kept, the ends following the
/// host's ends.
/// </summary>
public sealed record HostBox(double Angle, Vec3 Min, Vec3 Max)
{
    public Vec3 Local(Vec3 p)
    {
        var (c, s) = (Math.Cos(Angle), Math.Sin(Angle));
        return new Vec3(p.X * c + p.Y * s, -p.X * s + p.Y * c, p.Z);
    }

    public Vec3 World(Vec3 l)
    {
        var (c, s) = (Math.Cos(Angle), Math.Sin(Angle));
        return new Vec3(l.X * c - l.Y * s, l.X * s + l.Y * c, l.Z);
    }

    static double Axis(double x, double a0, double b0, double a1, double b1) => x - a0 <= b0 - x ? a1 + (x - a0) : b1 - (b0 - x);

    /// <summary>A point laid against this box carried onto <paramref name="now"/>: on each axis as far from its nearer face as it was.</summary>
    public Vec3 Carry(Vec3 p, HostBox now)
    {
        var l = Local(p);
        var m = new Vec3(Axis(l.X, Min.X, Max.X, now.Min.X, now.Max.X), Axis(l.Y, Min.Y, Max.Y, now.Min.Y, now.Max.Y), Axis(l.Z, Min.Z, Max.Z, now.Min.Z, now.Max.Z));
        return now.World(m);
    }

    /// <summary>A direction turned as the box turned.</summary>
    public Vec3 Turn(Vec3 d, HostBox now) => now.World(Local(d));

    public bool Same(HostBox o) => Math.Abs(Angle - o.Angle) < 1e-9 && (Min - o.Min).Length < 1e-7 && (Max - o.Max).Length < 1e-7;

    public JsonObject ToJson() => new() { ["angle"] = Math.Round(Angle, 9), ["min"] = FreeBars.J(Min), ["max"] = FreeBars.J(Max) };

    public static HostBox? From(JsonNode? n) => n is JsonObject o && Json.Number(o["angle"]) is { } a && FreeBars.V(o["min"]) is { } lo && FreeBars.V(o["max"]) is { } hi ? new HostBox(a, lo, hi) : null;

    /// <summary>The host's box now, from its body as its module builds it; null when it has none.</summary>
    public static HostBox? Of(IModelView m, IServices services, Entity host)
    {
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
        var frame = new HostBox(angle, default, default);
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
/// or outside the host.
/// </summary>
public static class FreeBarHosts
{
    public const string FrameKey = "hostFrame", FollowKey = "followHost", CoverKey = "cover";

    /// <summary>Whether the bar follows its host: it has one and was not told not to.</summary>
    public static bool Follows(Entity bar) => bar.Str("host") != null && !(bar.Attrs[FollowKey] is JsonValue v && v.TryGetValue<bool>(out var f) && !f);

    /// <summary>The bar's attributes with the box its host has now (or none, when it follows none).</summary>
    public static void Sync(IModelView m, IServices services, JsonObject attrs)
    {
        var bar = new Entity("", FreeBars.Class, "", attrs);
        if (!Follows(bar) || m.Get(bar.Str("host")!) is not { } host || HostBox.Of(m, services, host) is not { } box) { attrs.Remove(FrameKey); return; }
        attrs[FrameKey] = box.ToJson();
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
        foreach (var e in HostClasses.SelectMany(m.OfClass))
        {
            if (StoredBodies.Has(e) || HostBox.Of(m, services, e) is not { } box) continue;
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

    /// <summary>The cover check against the kept box: each point inside the host with its surface at least the cover from every face.</summary>
    public static IEnumerable<FreeBarIssue> Check(IModelView m, Entity bar, IReadOnlyList<Vec3> points)
    {
        if (!Follows(bar) || HostBox.From(bar.Attrs[FrameKey]) is not { } box) yield break;
        var cover = CoverOf(m, bar);
        var r = (bar.NumOrNull("diameter") ?? 0.012) / 2;
        for (var i = 0; i < points.Count; i++)
        {
            var l = box.Local(points[i]);
            double[] lo = [l.X - box.Min.X, l.Y - box.Min.Y, l.Z - box.Min.Z], hi = [box.Max.X - l.X, box.Max.Y - l.Y, box.Max.Z - l.Z];
            var nearest = Math.Min(lo.Min(), hi.Min());
            if (nearest < -1e-6) { yield return new FreeBarIssue("outside", i, FormattableString.Invariant($"Point {i + 1} of the bar is outside its host.")); continue; }
            var have = nearest - r;
            if (have < cover - 0.001)
                yield return new FreeBarIssue("cover", i, FormattableString.Invariant($"At point {i + 1} the bar has {Math.Round(have * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture)} mm of cover, under the {Math.Round(cover * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture)} mm asked."));
        }
    }
}

/// <summary>The bars carried after every command that changed their host (<see cref="FreeBarHosts"/>).</summary>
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
        foreach (var bar in bars)
        {
            var hostId = bar.Str("host")!;
            if (m.Get(hostId) is not { } host) continue;
            if (!boxes.TryGetValue(hostId, out var now)) boxes[hostId] = now = HostBox.Of(m, ctx.Services, host);
            if (now == null) continue;
            var was = HostBox.From(bar.Attrs[FreeBarHosts.FrameKey]);
            if (was != null && was.Same(now)) continue;
            // Moved with its host in this command, or never laid against it: it only takes the box as it is now.
            if (was == null || moved.Contains(bar.Id))
            {
                var attrs = bar.CloneAttrs();
                attrs[FreeBarHosts.FrameKey] = now.ToJson();
                ctx.Replace(bar.With(attrs: attrs));
                continue;
            }
            ctx.Replace(bar.With(attrs: FreeBarHosts.Carried(bar, was, now)));
        }
        return result;
    }
}
