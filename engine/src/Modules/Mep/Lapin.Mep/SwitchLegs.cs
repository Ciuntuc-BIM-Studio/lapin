using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Switch legs (forum topic 329, decision 1504): which lights a switch switches, a logical relation and not a cable. The switch
/// keeps the lights' ids (<c>lights</c>) and its leg's letter (<c>legLetter</c>: a, b…, the next free one on its storey). Its
/// plan draws the leg, derived on every ask and never stored: an arc from the switch to the nearest light, then light to
/// light by the nearest each time (the same chain at every ask), bulging a fifth of its chord, dashed and thin, with the
/// letter beside the switch and each light, sized on paper. A light moved, its arc follows; a light deleted is out of the
/// leg. IFC: each switch with a leg is an IfcDistributionCircuit LIGHTING grouping the switch and its lights.
/// </summary>
public static class SwitchLegs
{
    public const string LightsKey = "lights", LetterKey = "legLetter";
    /// <summary>Optional paper size (mm, default 2.5) and offset ([dx, dy] paper mm, default [2, 2]) for the leg letter on plans (in-app idea #267).</summary>
    public const string LetterSizeKey = "legLetterSize", LetterOffsetKey = "legLetterOffset";
    /// <summary>Two-way switching (decision 1533): each of the two switches names the other; the leg's lights stay on the first.</summary>
    public const string PartnerKey = "twoWayWith";

    public static string? PartnerOf(Entity e) => e.Str(PartnerKey);

    /// <summary>The switch whose leg this one is in: its own, or its two-way partner's when that one holds the lights.</summary>
    public static Entity LegOwner(IModelView m, Entity sw) =>
        LightsOf(sw).Count == 0 && PartnerOf(sw) is { } p && m.Get(p) is { } other && LightsOf(other).Count > 0 ? other : sw;
    /// <summary>The plan items' sub-category: a view's switch legs (Visibility / Graphics may turn them off).</summary>
    public const string Sub = "switchLegs";

    public static IReadOnlyList<string> LightsOf(Entity e) =>
        e.Attrs[LightsKey] is JsonArray a ? [.. a.Select(x => (string?)x).OfType<string>()] : [];

    public static JsonObject WithLights(Entity e, IReadOnlyList<string> lights)
    {
        var a = e.CloneAttrs();
        if (lights.Count == 0) { a.Remove(LightsKey); a.Remove(LetterKey); }
        else a[LightsKey] = new JsonArray([.. lights.Distinct().Select(x => (JsonNode)x)]);
        return a;
    }

    /// <summary>A switch's attributes with no two-way partner and no leg of its own left.</summary>
    public static JsonObject Unpaired(Entity e)
    {
        var a = e.CloneAttrs();
        a.Remove(PartnerKey);
        if (LightsOf(e).Count == 0) a.Remove(LetterKey);
        return a;
    }

    public static bool IsSwitch(Entity e) => Nodes.RoleOf(e) is { IfcClass: "IfcSwitchingDevice" };
    public static bool IsLight(Entity e) => Nodes.RoleOf(e) is { IfcClass: "IfcLightFixture" };

    /// <summary>One leg's arc: from a switch or light to the next light, as plan points.</summary>
    public sealed record Arc(string From, string To, Vec2 A, Vec2 B);

    /// <summary>The leg's arcs, chained from the switch by the nearest light each time (ties by id).</summary>
    public static List<Arc> Arcs(IModelView m, Entity sw)
    {
        var o = new List<Arc>();
        var left = LightsOf(sw).Select(m.Get).OfType<Entity>().Where(Nodes.IsNode).ToList();
        var (fromId, from) = (sw.Id, Nodes.Position(sw));
        while (left.Count > 0)
        {
            var next = left.OrderBy(l => Math.Round((Nodes.Position(l) - from).Length, 9)).ThenBy(l => l.Id, StringComparer.Ordinal).First();
            left.Remove(next);
            o.Add(new Arc(fromId, next.Id, from, Nodes.Position(next)));
            (fromId, from) = (next.Id, Nodes.Position(next));
        }
        return o;
    }

    /// <summary>The next letter free on a storey's switches (a, b, … z, aa…).</summary>
    public static string NextLetter(IModelView m, string? storeyId)
    {
        var used = Nodes.All(m).Where(n => IsSwitch(n) && Spatial.StoreyOf(m, n.Id)?.Id == storeyId).Select(n => n.Str(LetterKey)).OfType<string>().ToHashSet();
        for (var i = 0; ; i++)
        {
            var s = i < 26 ? ((char)('a' + i)).ToString() : $"{(char)('a' + i / 26 - 1)}{(char)('a' + i % 26)}";
            if (!used.Contains(s)) return s;
        }
    }

    /// <summary>The leg's plan items: each arc (dashed, thin, the switch's colour) and the letter beside the switch and each light, sized on paper.</summary>
    public static List<PlanItem> Plan(IModelView m, Entity sw, string color)
    {
        var o = new List<PlanItem>();
        var arcs = Arcs(m, sw);
        if (arcs.Count == 0) return o;
        var style = new Lapin.Drawing.LineStyleSpec(1, color, "dashed");
        // The first arc bulges to the switch's front (off its wall), the others the same way round.
        var r = Nodes.Rotation(sw);
        var front = new Vec2(Math.Sin(r), -Math.Cos(r));
        var first = arcs[0].B - arcs[0].A;
        var turn = Cross(first, front) >= 0 ? 1 : -1;
        foreach (var a in arcs)
            if (Bulged(a.A, a.B, 0.2 * turn) is { Count: >= 2 } pts) o.Add(new PlanItem("symbol", false, pts, Style: style, Sub: Sub));
        // Two-way: an arc between the two switches too, the partner lettered as the leg.
        var partner = PartnerOf(sw) is { } pid && m.Get(pid) is { } pe && Nodes.IsNode(pe) ? pe : null;
        if (partner != null && Bulged(Nodes.Position(sw), Nodes.Position(partner), -0.2 * turn) is { Count: >= 2 } between)
            o.Add(new PlanItem("symbol", false, between, Style: style, Sub: Sub));
        var letter = sw.Str(LetterKey) ?? "";
        if (letter.Length > 0)
        {
            // Paper mm at 1:50 (Nodes.SymbolScale = 50 -> 1 mm paper = 0.05 m model).
            var sizeMm = sw.NumOrNull(LetterSizeKey) is { } s && s >= 0.5 && s <= 20 ? s : 2.5;
            var h = sizeMm * (Nodes.SymbolScale / 1000.0);
            double offXmm = 2.0, offYmm = 2.0;
            if (sw.Attrs[LetterOffsetKey] is JsonArray { Count: >= 2 } offArr)
            {
                if (Json.Number(offArr[0]) is { } ox && double.IsFinite(ox)) offXmm = Math.Clamp(ox, -50, 50);
                if (Json.Number(offArr[1]) is { } oy && double.IsFinite(oy)) offYmm = Math.Clamp(oy, -50, 50);
            }
            var off = new Vec2(offXmm * (Nodes.SymbolScale / 1000.0), offYmm * (Nodes.SymbolScale / 1000.0));
            var at = new List<Vec2> { Nodes.Position(sw) };
            if (partner != null) at.Add(Nodes.Position(partner));
            at.AddRange(arcs.Select(a => a.B));
            foreach (var p in at)
                o.Add(new PlanItem("text", false, [p + off], Style: style, Sub: Sub)
                { Text = letter, TextHeight = h, Paper = new PaperAnchor(p, Nodes.SymbolScale) });
        }
        return o;
    }

    static double Cross(Vec2 p, Vec2 q) => p.X * q.Y - p.Y * q.X;

    /// <summary>An arc from a to b whose middle stands off the chord by <paramref name="rise"/> × its length (left of a→b when positive), by Chords.</summary>
    public static List<Vec2> Bulged(Vec2 a, Vec2 b, double rise)
    {
        var chord = b - a;
        var c = chord.Length;
        if (c < 1e-6) return [];
        var s = Math.Abs(rise) * c;           // the sagitta
        var radius = (c * c / 4 + s * s) / (2 * s);
        var mid = (a + b) * 0.5;
        var left = new Vec2(-chord.Y / c, chord.X / c) * Math.Sign(rise);
        var centre = mid - left * (radius - s);
        var from = Math.Atan2(a.Y - centre.Y, a.X - centre.X);
        var to = Math.Atan2(b.Y - centre.Y, b.X - centre.X);
        var sweep = to - from;
        // The short way round, on the bulge's side.
        while (sweep > Math.PI) sweep -= 2 * Math.PI;
        while (sweep < -Math.PI) sweep += 2 * Math.PI;
        var pts = Chords.Arc(centre, radius, from, sweep, 6);
        pts[0] = a; pts[^1] = b;
        return pts;
    }

    static List<string> IdList(JsonNode? n) => n is JsonArray arr ? [.. arr.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>().Distinct()] : [];

    public static void Register(IModuleRegistry r)
    {
        // A switch's leg made or grown: {switchId, lightIds[], letter?} — the lights it switches (any light, hosted or not).
        r.Command("switchLights", "Switch lights", (ctx, a) =>
        {
            var sw = ctx.Model.Get((string?)a["switchId"] ?? "") is { } s && IsSwitch(s) ? s : throw new CommandException("Pick a switch first.");
            var ids = IdList(a["lightIds"]);
            foreach (var id in ids)
                if (ctx.Model.Get(id) is not { } l || !IsLight(l)) throw new CommandException("A switch switches lights only.");
            var lights = LightsOf(sw).Concat(ids).Distinct().ToList();
            var attrs = WithLights(sw, lights);
            attrs[LetterKey] = (string?)a["letter"] is { Length: > 0 } given ? given : sw.Str(LetterKey) ?? NextLetter(ctx.Model, Spatial.StoreyOf(ctx.Model, sw.Id)?.Id);
            ctx.Replace(sw.With(attrs: attrs));
            return new JsonObject { ["letter"] = (string?)attrs[LetterKey], ["count"] = lights.Count };
        });
        // How a leg's letter is written on plans (in-app report #267): {switchId, size?, offset?}, the size in paper mm (0.5–20; null:
        // 2.5), the offset from each point the letter stands by [dx, dy] in paper mm (−50–50 each; null: [2, 2]). On the leg's own switch.
        r.Command("legLetterStyle", "Leg letter", (ctx, a) =>
        {
            var sw = ctx.Model.Get((string?)a["switchId"] ?? "") is { } s && IsSwitch(s) ? LegOwner(ctx.Model, s) : throw new CommandException("Pick a switch first.");
            var attrs = sw.CloneAttrs();
            if (a.ContainsKey("size"))
            {
                if (a["size"] is null) attrs.Remove(LetterSizeKey);
                else attrs[LetterSizeKey] = Json.Number(a["size"]) is { } mm && mm >= 0.5 && mm <= 20 ? mm : throw new CommandException("The letter's size is 0.5 to 20 mm on paper.");
            }
            if (a.ContainsKey("offset"))
            {
                if (a["offset"] is null) attrs.Remove(LetterOffsetKey);
                else if (a["offset"] is JsonArray { Count: 2 } off && Json.Number(off[0]) is { } dx && Json.Number(off[1]) is { } dy && Math.Abs(dx) <= 50 && Math.Abs(dy) <= 50)
                    attrs[LetterOffsetKey] = new JsonArray(dx, dy);
                else throw new CommandException("The letter's offset is [dx, dy], each −50 to 50 mm on paper.");
            }
            ctx.Replace(sw.With(attrs: attrs));
            return new JsonObject { ["id"] = sw.Id };
        });
        // A second switch for a leg (two-way switching, decision 1533): {switchId, otherId}; the other's own lights join the leg.
        r.Command("twoWay", "Two-way switch", (ctx, a) =>
        {
            var m = ctx.Model;
            var sw = m.Get((string?)a["switchId"] ?? "") is { } s && IsSwitch(s) ? s : throw new CommandException("Pick a switch first.");
            var other = m.Get((string?)a["otherId"] ?? "") is { } o && IsSwitch(o) && o.Id != sw.Id ? o : throw new CommandException("Pick the second switch.");
            sw = LegOwner(m, sw);
            if (PartnerOf(sw) is { } was && was != other.Id && m.Get(was) is { } old) ctx.Replace(old.With(attrs: Unpaired(old)));
            var lights = LightsOf(sw).Concat(LightsOf(other)).Distinct().ToList();
            var attrs = WithLights(sw, lights);
            var letter = sw.Str(LetterKey) ?? other.Str(LetterKey) ?? NextLetter(m, Spatial.StoreyOf(m, sw.Id)?.Id);
            attrs[LetterKey] = letter;
            attrs[PartnerKey] = other.Id;
            ctx.Replace(sw.With(attrs: attrs));
            var oa = WithLights(other, []);
            oa[PartnerKey] = sw.Id;
            oa[LetterKey] = letter;
            ctx.Replace(other.With(attrs: oa));
            return new JsonObject { ["letter"] = letter };
        });
        // Lights taken out of a switch's leg ({switchId, lightIds?}: none given, all of them).
        r.Command("unswitch", "Unswitch lights", (ctx, a) =>
        {
            var sw = ctx.Model.Get((string?)a["switchId"] ?? "") is { } s && IsSwitch(s) ? s : throw new CommandException("Pick a switch.");
            var take = a["lightIds"] is JsonArray ? IdList(a["lightIds"]).ToHashSet() : null;
            sw = LegOwner(ctx.Model, sw);
            var left = take == null ? [] : LightsOf(sw).Where(x => !take.Contains(x)).ToList();
            var attrs = WithLights(sw, left);
            if (left.Count == 0)
            {
                // The whole leg gone: the two-way partner lets go too.
                if (PartnerOf(sw) is { } pid && ctx.Model.Get(pid) is { } partner) ctx.Replace(partner.With(attrs: Unpaired(partner)));
                attrs.Remove(PartnerKey);
            }
            ctx.Replace(sw.With(attrs: attrs));
            return null;
        });
    }
}
