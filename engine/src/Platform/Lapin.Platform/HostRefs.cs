using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The Host section's stored references and kept formulas (docs/plan-hosting.md H3; forum topic 413): an element hosted along a
/// wall (a door, a window, an opening; a device or a piece on a wall's face) may keep <c>hostRef</c>, where its place is measured
/// from and to (<c>along: {from, to, distance}</c>: from the wall's start, end, centre, or the start or end of the clear span it is
/// in, to its own start, centre or end; <c>vertical: {to, distance}</c>: its bottom, centre or top over what its height is measured
/// from) and <c>hostFormulas</c> (<c>along</c>, <c>height</c>: a formula of the project's language, <c>host.length</c>,
/// <c>host.clearSpan</c>, <c>host.spanStart</c>, <c>host.spanEnd</c>, <c>self.width</c>, <c>self.height</c> and whatever a parameter
/// formula reads). After every command its host changed in, the element goes back to its distance from its reference (a formula
/// worked out again first), so a wall trimmed at its end keeps a window measured from that end where it was from it; moved on its
/// own, its distance is measured again. A kept formula wins over a move by hand until its tick is taken off; one that no longer
/// works out leaves the last place and says why on the Why line. An element without them behaves as before (its place from the
/// wall's start).
/// </summary>
public static class HostRefs
{
    public const string RefKey = "hostRef", FormulasKey = "hostFormulas";
    public static readonly string[] AlongFrom = ["start", "end", "centre", "span", "spanEnd"];
    public static readonly string[] AlongTo = ["start", "centre", "end"];
    public static readonly string[] VerticalTo = ["bottom", "centre", "top"];
    public static readonly string[] Fields = ["along", "height"];

    /// <summary>Where an element is along its host: its middle, its width, its face, the host's length and the clear span it is in.</summary>
    public readonly record struct Line(Entity Host, double Along, double Width, string Face, double Length, double SpanStart, double SpanEnd);

    public static Line? LineOf(IModelView m, IServices s, Entity e)
    {
        if (Hosts.AlongOnHost(m, s, e) is not { } on || Hosts.Frames(s) is not { } f) return null;
        var length = f.Face(m, on.Host, "inside", 0)?.Length ?? PathCurve.Of(on.Host).Length;
        var spans = f.ClearSpans(m, s, on.Host, on.Face is "right" ? "right" : "left");
        var span = spans.FirstOrDefault(x => on.Along >= x.From - 1e-6 && on.Along <= x.To + 1e-6);
        var (a, b) = spans.Count > 0 && span != default ? span : (0, length);
        return new Line(on.Host, on.Along, on.Width, on.Face, length, a, b);
    }

    /// <summary>Its height as host.move takes it (a sill, a mount to where mountAt says), how tall it is, and where the mount is taken.</summary>
    public static (double Height, double Tall, string At)? Heights(IModelView m, IServices s, Entity e)
    {
        if (Hosts.Frames(s)?.InsideOf(m, e) is { } i) return (i.Sill, i.Height, "bottom");
        if (Hosts.KindOf(s, m, e) is { } k) return (e.Num(Hosts.MountKey), k.Size(m, e).Z, e.Str(Hosts.AtKey) ?? k.DefaultMountAt);
        return null;
    }

    static (double Origin, double Dir) Origin(Line l, string from) => from switch
    {
        "end" => (l.Length, -1),
        "centre" => (l.Length / 2, 1),
        "span" => (l.SpanStart, 1),
        "spanEnd" => (l.SpanEnd, -1),
        _ => (0, 1),
    };

    /// <summary>The element's point measured to, from its middle, the way the distance runs: its start is its edge nearer the reference.</summary>
    static double Own(string to, double width) => to switch { "start" => -width / 2, "end" => width / 2, _ => 0 };

    /// <summary>Its distance along from the reference <paramref name="from"/> to its point <paramref name="to"/>.</summary>
    public static double Distance(Line l, string from, string to)
    {
        var (o, dir) = Origin(l, from);
        return dir * (l.Along - o) + Own(to, l.Width);
    }

    /// <summary>Where its middle goes for a distance <paramref name="d"/> from <paramref name="from"/> to its <paramref name="to"/>.</summary>
    public static double Middle(Line l, string from, string to, double d)
    {
        var (o, dir) = Origin(l, from);
        return o + dir * (d - Own(to, l.Width));
    }

    static double AtOffset(string at, double tall) => at switch { "centre" => tall / 2, "top" => tall, _ => 0 };
    static double VOwn(string to, double tall) => to switch { "centre" => tall / 2, "top" => tall, _ => 0 };

    /// <summary>Its vertical distance: its bottom, centre or top over what its height is measured from.</summary>
    public static double VDistance((double Height, double Tall, string At) h, string to) => h.Height - AtOffset(h.At, h.Tall) + VOwn(to, h.Tall);

    /// <summary>The height (host.move's) for a vertical distance <paramref name="d"/> to its <paramref name="to"/>.</summary>
    public static double HeightFor((double Height, double Tall, string At) h, string to, double d) => d - VOwn(to, h.Tall) + AtOffset(h.At, h.Tall);

    public static (string From, string To) AlongRef(Entity e) =>
        e.Attrs[RefKey] is JsonObject r && r["along"] is JsonObject a ? ((string?)a["from"] ?? "start", (string?)a["to"] ?? "centre") : ("start", "centre");

    public static string VerticalRef(Entity e) => e.Attrs[RefKey] is JsonObject r && r["vertical"] is JsonObject v ? (string?)v["to"] ?? "bottom" : "bottom";

    public static string? FormulaOf(Entity e, string field) => e.Attrs[FormulasKey] is JsonObject f ? (string?)f[field] : null;

    /// <summary>A kept formula worked out for the element: a number, or null with why.</summary>
    public static (double? Value, string? Error) Evaluate(IModelView m, IServices s, Entity e, string formula)
    {
        if (LineOf(m, s, e) is not { } l) return (null, "It is not hosted along a wall.");
        var tall = Heights(m, s, e)?.Tall ?? 0;
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        XValue? Name(string name) => name.ToLowerInvariant() switch
        {
            "host.length" => XValue.Of(l.Length),
            "host.clearspan" => XValue.Of(l.SpanEnd - l.SpanStart),
            "host.spanstart" => XValue.Of(l.SpanStart),
            "host.spanend" => XValue.Of(l.SpanEnd),
            "self.width" => XValue.Of(l.Width),
            "self.height" => XValue.Of(tall),
            _ => ParamFormulas.Read(m, e, type, null, name),
        };
        var (v, error) = Expr.TryEvalValue(formula.TrimStart('=', ' '), Name);
        if (v is not { } value) return (null, error ?? "It gives no value.");
        return value.Number is { } n && double.IsFinite(n) ? (n, null) : (null, $"„{value.Text}” is a text, not a number.");
    }

    /// <summary>The first kept formula of the element that does not work out, and why (the Why line's).</summary>
    public static (string Field, string Error)? Failing(IModelView m, IServices s, Entity e)
    {
        foreach (var field in Fields)
            if (FormulaOf(e, field) is { Length: > 0 } f && Evaluate(m, s, e, f) is { Value: null, Error: var why }) return (field, why ?? "");
        return null;
    }

    /// <summary>What host.of adds: the stored references with their distances now, and the kept formulas.</summary>
    public static void Describe(IModelView m, IServices s, Entity e, JsonObject o)
    {
        if (LineOf(m, s, e) is not { } l) return;
        var (from, to) = AlongRef(e);
        var vto = VerticalRef(e);
        var r = new JsonObject
        {
            ["along"] = new JsonObject { ["from"] = from, ["to"] = to, ["distance"] = Math.Round(Distance(l, from, to), 6) },
            ["stored"] = e.Attrs[RefKey] is JsonObject,
        };
        if (Heights(m, s, e) is { } h) r["vertical"] = new JsonObject { ["to"] = vto, ["distance"] = Math.Round(VDistance(h, vto), 6) };
        r["span"] = new JsonArray(Math.Round(l.SpanStart, 6), Math.Round(l.SpanEnd, 6));
        o["ref"] = r;
        if (e.Attrs[FormulasKey] is JsonObject f) o["formulas"] = f.DeepClone();
        if (Failing(m, s, e) is { } bad) o["formulaError"] = bad.Error;
    }

    /// <summary>Puts the element where its stored distances (or kept formulas) say; true when it moved.</summary>
    public static bool Apply(ICommandContext ctx, Entity e, bool useDistances)
    {
        var m = ctx.Model;
        if (LineOf(m, ctx.Services, e) is not { } l) return false;
        var (from, to) = AlongRef(e);
        double? along = null, height = null;
        var stored = e.Attrs[RefKey] as JsonObject;
        var d = FormulaOf(e, "along") is { Length: > 0 } fa ? Evaluate(m, ctx.Services, e, fa).Value
            : useDistances ? Json.Number((stored?["along"] as JsonObject)?["distance"]) : null;
        if (d is { } dist) { var mid = Middle(l, from, to, dist); if (Math.Abs(mid - l.Along) > 1e-9) along = mid; }
        if (Heights(m, ctx.Services, e) is { } h)
        {
            var vto = VerticalRef(e);
            var vd = FormulaOf(e, "height") is { Length: > 0 } fh ? Evaluate(m, ctx.Services, e, fh).Value
                : useDistances ? Json.Number((stored?["vertical"] as JsonObject)?["distance"]) : null;
            if (vd is { } v) { var z = HeightFor(h, vto, v); if (Math.Abs(z - h.Height) > 1e-9) height = z; }
        }
        if (along == null && height == null) return false;
        Hosts.MoveAlong(ctx, e, along, height);
        return true;
    }

    /// <summary>The stored distances measured again where the element is now (after a move by hand).</summary>
    public static void Remeasure(ICommandContext ctx, Entity e)
    {
        var m = ctx.Model;
        if (e.Attrs[RefKey] is not JsonObject stored || LineOf(m, ctx.Services, e) is not { } l) return;
        var next = (JsonObject)stored.DeepClone();
        var (from, to) = AlongRef(e);
        next["along"] = new JsonObject { ["from"] = from, ["to"] = to, ["distance"] = Math.Round(Distance(l, from, to), 6) };
        if (Heights(m, ctx.Services, e) is { } h) { var vto = VerticalRef(e); next["vertical"] = new JsonObject { ["to"] = vto, ["distance"] = Math.Round(VDistance(h, vto), 6) }; }
        if (JsonNode.DeepEquals(next, stored)) return;
        var attrs = e.CloneAttrs();
        attrs[RefKey] = next;
        ctx.Replace(e.With(attrs: attrs));
    }

    public static void Register(IModuleRegistry r)
    {
        // Where the Host section measures from and to, stored on the element with the distances it has now: {ids, along?: {from, to}, vertical?: {to}}.
        r.Command("host.setRef", "Host reference", (ctx, a) =>
        {
            var along = a["along"] as JsonObject;
            var vertical = a["vertical"] as JsonObject;
            var n = 0;
            foreach (var id in Args.Ids(a))
            {
                if (ctx.Model.Get(id) is not { } e || LineOf(ctx.Model, ctx.Services, e) is not { } l) continue;
                var (from, to) = AlongRef(e);
                if ((string?)along?["from"] is { } f) from = AlongFrom.Contains(f) ? f : throw new CommandException($"Measured from is one of: {string.Join(", ", AlongFrom)}.");
                if ((string?)along?["to"] is { } t) to = AlongTo.Contains(t) ? t : throw new CommandException($"Measured to is one of: {string.Join(", ", AlongTo)}.");
                var stored = new JsonObject { ["along"] = new JsonObject { ["from"] = from, ["to"] = to, ["distance"] = Math.Round(Distance(l, from, to), 6) } };
                if (Heights(ctx.Model, ctx.Services, e) is { } h)
                {
                    var vto = VerticalRef(e);
                    if ((string?)vertical?["to"] is { } v) vto = VerticalTo.Contains(v) ? v : throw new CommandException($"Vertical to is one of: {string.Join(", ", VerticalTo)}.");
                    stored["vertical"] = new JsonObject { ["to"] = vto, ["distance"] = Math.Round(VDistance(h, vto), 6) };
                }
                var attrs = e.CloneAttrs();
                attrs[RefKey] = stored;
                ctx.Replace(e.With(attrs: attrs));
                n++;
            }
            if (n == 0) throw new CommandException("Nothing selected is hosted along a wall.");
            return null;
        });
        // The Host section's values typed: {id, along?: distance from its reference, height?: vertical distance, offset?: off its face}.
        r.Command("host.place", "Place on host", (ctx, a) =>
        {
            if (ctx.Model.Get((string?)a["id"] ?? "") is not { } e || LineOf(ctx.Model, ctx.Services, e) is not { } l) throw new CommandException("It is not hosted along a wall.");
            if (Json.Number(a["offset"]) is { } off && Hosts.KindOf(ctx.Services, ctx.Model, e) is { } k && l.Face is "left" or "right")
            {
                var attrs = e.CloneAttrs();
                attrs[Hosts.FaceKey] = l.Face;
                attrs[Hosts.FaceOffsetKey] = Math.Round(off, 6);
                var with = e.With(attrs: attrs);
                ctx.Replace(with);
                if (!k.OwnFollowers) Hosts.Settle(ctx, k, with);
                e = ctx.Model.Get(e.Id)!;
            }
            double? along = null, height = null;
            if (Json.Number(a["along"]) is { } d) { var (from, to) = AlongRef(e); along = Middle(l, from, to, d); }
            if (Json.Number(a["height"]) is { } v && Heights(ctx.Model, ctx.Services, e) is { } h) height = HeightFor(h, VerticalRef(e), v);
            if (along != null || height != null) Hosts.MoveAlong(ctx, e, along, height);
            return null;
        });
        // A formula in a Host field: worked out now; with keep, stored and worked out again whenever the host changes. {id, field, formula?, keep?}
        r.Command("host.setFormula", "Host formula", (ctx, a) =>
        {
            if (ctx.Model.Get((string?)a["id"] ?? "") is not { } e || LineOf(ctx.Model, ctx.Services, e) is null) throw new CommandException("It is not hosted along a wall.");
            var field = (string?)a["field"] is "along" or "height" ? (string)a["field"]! : throw new CommandException("A host formula is for along or height.");
            var formula = ((string?)a["formula"])?.Trim().TrimStart('=').Trim();
            var keep = a["keep"] is not JsonValue kv || !kv.TryGetValue<bool>(out var k) || k;
            var attrs = e.CloneAttrs();
            var kept = attrs[FormulasKey] as JsonObject is { } had ? (JsonObject)had.DeepClone() : new JsonObject();
            if (string.IsNullOrEmpty(formula)) kept.Remove(field);
            else
            {
                if (ParamFormulas.IsTemplate(formula)) throw new CommandException("A host formula is an expression, not a text with fields.");
                ParamFormulas.Check(formula);
                var (value, error) = Evaluate(ctx.Model, ctx.Services, e, formula);
                if (value is not { } n) throw new CommandException(error ?? "The formula gives no value.");
                if (keep) kept[field] = formula; else kept.Remove(field);
                // Worked out once now, into the distance its reference measures.
                if (field == "along") { var l = LineOf(ctx.Model, ctx.Services, e)!.Value; var (from, to) = AlongRef(e); Hosts.MoveAlong(ctx, e, Middle(l, from, to, n), null); }
                else if (Heights(ctx.Model, ctx.Services, e) is { } h) Hosts.MoveAlong(ctx, e, null, HeightFor(h, VerticalRef(e), n));
                attrs = ctx.Model.Get(e.Id)!.CloneAttrs();
            }
            if (kept.Count > 0) attrs[FormulasKey] = kept; else attrs.Remove(FormulasKey);
            ctx.Replace(ctx.Model.Get(e.Id)!.With(attrs: attrs));
            return null;
        });
        r.Service<ICommandFollowUp>(new HostRefFollowers());
    }
}

/// <summary>
/// Keeps the Host section's stored references and kept formulas (<see cref="HostRefs"/>): after a command that changed a wall, the
/// elements along it with either go back to their distances (their formulas worked out again); those moved on their own have their
/// distances measured again, or, with a kept formula, go back to it.
/// </summary>
sealed class HostRefFollowers : ICommandFollowUp
{
    static readonly string[] Inside = [IfcClass.Door, IfcClass.Window, IfcClass.OpeningElement];

    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var changes = edit.EntityChanges;
        if (changes.Count == 0 || Hosts.Frames(ctx.Services) is not { } frames) return result;
        var m = ctx.Model;
        var hosts = new HashSet<string>();
        var own = new HashSet<string>();
        var openings = false;
        foreach (var c in changes)
        {
            if (c.After is not { } x) continue;
            if (frames.IsFaceHost(x)) hosts.Add(x.Id);
            if (x.Attrs[HostRefs.RefKey] != null || x.Attrs[HostRefs.FormulasKey] != null) own.Add(x.Id);
            if (Inside.Contains(x.Class)) openings = true;
        }
        // Only when a wall changed is every element that keeps a reference looked at (a door's place is on its opening, so its own change is not enough).
        var candidates = new List<Entity>();
        if (hosts.Count > 0)
        {
            var classes = Inside.Concat(ctx.Services.All<IHostedKind>().SelectMany(k => k.Classes)).Distinct();
            foreach (var cls in classes)
                foreach (var e in m.OfClass(cls))
                    if (e.Attrs[HostRefs.RefKey] != null || e.Attrs[HostRefs.FormulasKey] != null) candidates.Add(e);
        }
        else
        {
            foreach (var id in own) if (m.Get(id) is { } e) candidates.Add(e);
            // A door or window moved by hand changes its opening, not itself: those that keep a reference are measured again.
            if (openings)
                foreach (var cls in Inside)
                    foreach (var e in m.OfClass(cls))
                        if (!own.Contains(e.Id) && (e.Attrs[HostRefs.RefKey] != null || e.Attrs[HostRefs.FormulasKey] != null)) candidates.Add(e);
        }
        foreach (var e0 in candidates)
        {
            if (m.Get(e0.Id) is not { } e || HostRefs.LineOf(m, ctx.Services, e) is not { } l) continue;
            if (hosts.Contains(l.Host.Id)) { if (HostRefs.Apply(ctx, e, useDistances: true) && m.Get(e.Id) is { } moved) HostRefs.Remeasure(ctx, moved); }
            else if (HostRefs.Apply(ctx, e, useDistances: false) && m.Get(e.Id) is { } back) HostRefs.Remeasure(ctx, back);
            else HostRefs.Remeasure(ctx, e);
        }
        return result;
    }
}
