using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Structure;

namespace Lapin.Rebar;

/// <summary>
/// A pile's cage (decision 1035), on its pile type as <c>bars</c>, the way a column type's bars are (decision 218): <see cref="Count"/>
/// longitudinal bars of <see cref="Diameter"/> round the section inside the spiral (or the hoops of a rectangular pile), the cover to
/// the spiral <see cref="Cover"/>; the spiral (<see cref="SpiralDiameter"/>, <see cref="Pitch"/>) from the cage's foot to the pile's
/// top; the bars on past the top into the footing by their anchorage (<see cref="Anchorage"/>: the user's, else
/// <see cref="PileBars.DefaultAnchorage"/>, NP 123 9.4.4 and EN 1992-1-1 8.4). Steel by name (B500C…, OB37 plain).
/// </summary>
public sealed record PileBarsSpec(bool Enabled, int Count, double Diameter, double Cover, string Steel, double? Anchorage, bool Spiral, double SpiralDiameter, double Pitch, int Mark, int SpiralMark)
{
    public const string Key = "bars";

    public static PileBarsSpec Default() => new(true, 8, 0.016, 0.075, RebarShapes.DefaultSteel, null, true, 0.008, 0.2, 0, 0);

    public static PileBarsSpec? Of(Entity? type) => type?.Attrs[Key] is JsonObject o ? From(o) : null;

    public static PileBarsSpec From(JsonObject o)
    {
        var d = Default();
        var spiral = o["spiral"] as JsonObject;
        return new PileBarsSpec(o["enabled"] is JsonValue ev && ev.TryGetValue<bool>(out var en) ? en : d.Enabled, (int)(Json.Number(o["count"]) ?? d.Count), Json.Number(o["diameter"]) ?? d.Diameter,
            Json.Number(o["cover"]) ?? d.Cover, (string?)o["steel"] ?? d.Steel, Json.Number(o["anchorage"]),
            spiral?["enabled"] is JsonValue sv && sv.TryGetValue<bool>(out var se) ? se : d.Spiral, Json.Number(spiral?["diameter"]) ?? d.SpiralDiameter, Json.Number(spiral?["pitch"]) ?? d.Pitch,
            (int)(Json.Number(o["mark"]) ?? 0), (int)(Json.Number(spiral?["mark"]) ?? 0));
    }

    public JsonObject ToJson() => new()
    {
        ["enabled"] = Enabled, ["count"] = Count, ["diameter"] = Diameter, ["cover"] = Cover, ["steel"] = Steel, ["anchorage"] = Anchorage, ["mark"] = Mark,
        ["spiral"] = new JsonObject { ["enabled"] = Spiral, ["diameter"] = SpiralDiameter, ["pitch"] = Pitch, ["mark"] = SpiralMark },
    };

    /// <summary>Ribbed bars (every steel Lapin knows but OB37, a plain bar).</summary>
    public bool Ribbed => Steel != "OB37";
}

public static class PileBars
{
    /// <summary>The characteristic yield strength of a steel by name (MPa): B500 and BST 500S 500, PC52 345, OB37 235 (indicative).</summary>
    public static double Fyk(string steel) => steel switch { "PC52" => 345, "OB37" => 235, _ => 500 };

    /// <summary>
    /// The bars' design anchorage length into the footing by SR EN 1992-1-1 8.4.3–8.4.4 (indicative): lb,rqd = (Ø/4)(σsd/fbd) with
    /// σsd = fyd = fyk/1.15, fbd = 2.25 η1 η2 fctd (good bond η1 = 1, η2 = 1 up to Ø32), fctd = fctk,0.05/1.5, fctk,0.05 = 0.7 × 0.30 fck^(2/3)
    /// (Table 3.1); lbd = lb,rqd (α1…α5 = 1), not under lb,min = max(0.3 lb,rqd, 10Ø, 100 mm). <paramref name="fck"/> MPa (the footing's).
    /// </summary>
    public static double Lbd(double diameter, string steel, double fck, bool ribbed = true)
    {
        var fctd = 0.7 * 0.30 * Math.Pow(fck, 2.0 / 3) / 1.5;
        var eta2 = diameter <= 0.032 ? 1 : (132 - diameter * 1000) / 100;
        // A plain bar bonds far worse: EN 1992-1-1 has no fbd for it; the old rule (STAS 10107/0-90, NP 123's 40 Ø) is taken by the minimum.
        var fbd = 2.25 * 1 * eta2 * fctd * (ribbed ? 1 : 0.5);
        var rqd = diameter / 4 * (Fyk(steel) / 1.15) / fbd;
        return Math.Max(rqd, Math.Max(0.3 * rqd, Math.Max(10 * diameter, 0.1)));
    }

    /// <summary>
    /// The anchorage into the footing by default (indicative, the user's to change): NP 123 9.4.4.1, a pinned head: at least 25 cm;
    /// 9.4.4.2, a fixed head: by calculation (<see cref="Lbd"/>) but at least 20 Ø (ribbed) or 40 Ø (plain). With the rule said.
    /// </summary>
    public static (double Length, string Rule) DefaultAnchorage(string connection, PileBarsSpec s, double fck)
    {
        if (connection != "fixed") return (0.25, "NP 123 9.4.4.1: at least 25 cm (a pinned head)");
        var lbd = Lbd(s.Diameter, s.Steel, fck, s.Ribbed);
        var least = (s.Ribbed ? 20 : 40) * s.Diameter;
        return (Math.Max(lbd, least), $"NP 123 9.4.4.2: by calculation, lbd = {lbd * 1000:0} mm (SR EN 1992-1-1 8.4.4, fck {fck:0} MPa), at least {(s.Ribbed ? 20 : 40)} Ø = {least * 1000:0} mm");
    }

    /// <summary>The footing's fck (MPa) as its material says (its strength class), else C25/30's 25 (indicative).</summary>
    public static double FckOf(IModelView m, Entity? footing)
    {
        var id = footing == null ? null : Place2.TypeOf(m, footing.Id)?.Str("concrete");
        if (id != null && m.Get(id) is { } mat && StructuralMaterials.Of(m, mat).Fc is { } fc && fc.Value > 1e6) return fc.Value / 1e6;
        return 25;
    }

    /// <summary>A pile's cage laid: its bars (each a chain up), its spiral (one helix) or hoops, their lengths, and the anchorage taken.</summary>
    public sealed record Laid(Entity Pile, PileBarsSpec Spec, List<Vec3[]> Bars, double BarLength, List<Vec3[]> Spiral, double SpiralLength, int Hoops, double Anchorage, string AnchorageRule);

    public static PileBarsSpec? SpecOf(IModelView m, Entity pile) => PileBarsSpec.Of(m.RelatingOf(pile.Id, IfcClass.RelDefinesByType));

    public static Laid? Of(IModelView m, Entity pile)
    {
        if (pile.Class != IfcClass.Pile || SpecOf(m, pile) is not { Enabled: true } s) return null;
        var (section, _, length, bell) = Piles.Spec(m, pile);
        if (section.Kind is not ("circle" or "rectangle")) return null;
        var level = Piles.Level(pile, m);
        var type = m.RelatingOf(pile.Id, IfcClass.RelDefinesByType);
        var connection = Piles.ConnectionOf(type);
        var (anchorage, rule) = s.Anchorage is { } own ? (own, "the type's own") : DefaultAnchorage(connection, s, FckOf(m, level.Cap));
        // The bars go from the cage's foot (the cover over the toe, the bell under the shaft left out) to the footing's underside plus their anchorage.
        var foot = level.Bottom + (bell?.Total ?? 0) + s.Cover;
        var underside = level.Cap != null ? level.Top - Piles.EmbedOf(m, pile) : level.Top;
        var top = underside + anchorage;
        if (top - foot < 0.1) return null;
        var at = Args.PointOf(pile.Attrs["at"]);
        var rot = pile.Num("rotation") * Math.PI / 180;
        var (u, v) = (new Vec2(Math.Cos(rot), Math.Sin(rot)), new Vec2(-Math.Sin(rot), Math.Cos(rot)));
        var spiralD = s.Spiral ? s.SpiralDiameter : 0;
        var inset = s.Cover + spiralD + s.Diameter / 2;
        var places = new List<Vec2>();
        if (section.Kind == "circle")
        {
            var r = section.Width / 2 - inset;
            if (r <= 0) return null;
            for (var i = 0; i < s.Count; i++) { var a = 2 * Math.PI * i / s.Count; places.Add(new Vec2(r * Math.Cos(a), r * Math.Sin(a))); }
        }
        else
        {
            var (hx, hy) = (section.Width / 2 - inset, section.Depth / 2 - inset);
            if (hx <= 0 || hy <= 0) return null;
            // Evenly round the inset rectangle from a corner, as far apart along its sides.
            var ring = new[] { new Vec2(-hx, -hy), new Vec2(hx, -hy), new Vec2(hx, hy), new Vec2(-hx, hy) };
            var per = 4 * (hx + hy);
            for (var i = 0; i < s.Count; i++)
            {
                var d = per * i / s.Count;
                for (var k = 0; k < 4; k++)
                {
                    var (p, q) = (ring[k], ring[(k + 1) % 4]);
                    var side = (q - p).Length;
                    if (d <= side + 1e-12) { places.Add(p + (q - p) * (d / side)); break; }
                    d -= side;
                }
            }
        }
        Vec2 W(Vec2 p) => at + u * p.X + v * p.Y;
        var bars = places.Select(p => new[] { W(p).At(foot), W(p).At(top) }).ToList();
        // The spiral (a round pile) from the foot to the pile's top, or hoops (a rectangular one) at its pitch.
        var spiral = new List<Vec3[]>();
        var (spiralLength, hoops) = (0.0, 0);
        if (s.Spiral && s.Pitch > 0)
        {
            var run = level.Top - foot;
            if (section.Kind == "circle")
            {
                var r = section.Width / 2 - s.Cover - spiralD / 2;
                var turns = run / s.Pitch;
                var steps = Math.Max(8, (int)Math.Ceiling(turns * Chords.Circle(r)));
                spiral.Add([.. Enumerable.Range(0, steps + 1).Select(k => { var t = turns * k / steps; var a = 2 * Math.PI * t; return W(new Vec2(r * Math.Cos(a), r * Math.Sin(a))).At(foot + run * k / steps); })]);
                spiralLength = turns * Math.Sqrt(Math.Pow(2 * Math.PI * r, 2) + s.Pitch * s.Pitch);
            }
            else
            {
                var (hx, hy) = (section.Width / 2 - s.Cover - spiralD / 2, section.Depth / 2 - s.Cover - spiralD / 2);
                hoops = (int)Math.Floor(run / s.Pitch + 1e-9) + 1;
                for (var i = 0; i < hoops; i++)
                {
                    var z = foot + i * s.Pitch;
                    spiral.Add([W(new Vec2(-hx, -hy)).At(z), W(new Vec2(hx, -hy)).At(z), W(new Vec2(hx, hy)).At(z), W(new Vec2(-hx, hy)).At(z), W(new Vec2(-hx, -hy)).At(z)]);
                }
                spiralLength = 2 * (2 * hx + 2 * hy);
            }
        }
        return new Laid(pile, s, bars, top - foot, spiral, spiralLength, hoops, anchorage, rule);
    }

    static string PartitionOf(IModelView m, Entity pile) => m.RelatingOf(pile.Id, IfcClass.RelDefinesByType)?.Str(Rebars.ColumnBarsPartitionKey)?.Trim() ?? "";

    /// <summary>The schedule's entries: each pile's bars (straight) and its spiral or hoops under its type's marks.</summary>
    public static IEnumerable<(Entity Owner, RebarSchedule.Entry Entry)> Owned(IModelView m)
    {
        var st = RebarSettings.Of(m);
        foreach (var e in m.OfClass(IfcClass.Pile))
        {
            if (Of(m, e) is not { } laid) continue;
            var part = PartitionOf(m, e);
            var s = laid.Spec;
            yield return (e, new RebarSchedule.Entry(s.Mark, s.Diameter, "Straight bar", laid.Bars.Count, laid.BarLength, Derived: true, Partition: part) { MarkText = RebarMarks.ColumnBarsText(st, s.Mark, part, s.Diameter) });
            if (laid.Spiral.Count == 0) continue;
            yield return laid.Hoops > 0
                ? (e, new RebarSchedule.Entry(s.SpiralMark, s.SpiralDiameter, "Stirrup", laid.Hoops, laid.SpiralLength, Derived: true, Partition: part) { MarkText = RebarMarks.StirrupText(st, s.SpiralMark, part, s.SpiralDiameter) })
                : (e, new RebarSchedule.Entry(s.SpiralMark, s.SpiralDiameter, "Spiral", 1, laid.SpiralLength, Derived: true, Partition: part) { MarkText = RebarMarks.StirrupText(st, s.SpiralMark, part, s.SpiralDiameter) });
        }
    }

    public static IEnumerable<RebarSchedule.Entry> Entries(IModelView m) => Owned(m).Select(x => x.Entry);

    /// <summary>The highest mark the pile types hold in a partition: their bars' (<paramref name="spiral"/> false) or their spirals'.</summary>
    public static int HighestMark(IModelView m, string partition, bool spiral) => m.OfClass(IfcClass.PileType)
        .Where(t => (t.Str(Rebars.ColumnBarsPartitionKey)?.Trim() ?? "") == partition).Select(t => PileBarsSpec.Of(t) is { } s ? (spiral ? s.SpiralMark : s.Mark) : 0).DefaultIfEmpty(0).Max();

    /// <summary>The piles' cages as a view sees them: dots where the bars pierce it, lines up a section, the spiral's turns.</summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c, RebarSettings st, RebarVisibility vis)
    {
        var m = c.Model;
        if (!Rebar3D.Shows(c, out var limit, out var plan)) yield break;
        foreach (var e in m.OfClass(IfcClass.Pile))
        {
            if (Of(m, e) is not { } laid) continue;
            if (!vis.Longitudinal)
            {
                var (dots, lines) = Rebar3D.Project(c, laid.Bars, limit, plan);
                if (dots.Count > 0 || lines.Count > 0)
                {
                    var mk = new ViewMark($"{e.Id}:pileBars");
                    Rebar3D.Draw(mk, c, st, dots, lines, laid.Spec.Diameter, RebarShapes.LongitudinalLayer);
                    yield return mk;
                }
            }
            if (!vis.Stirrups && laid.Spiral.Count > 0)
            {
                var (dots, lines) = Rebar3D.Project(c, laid.Spiral, limit, plan);
                if (dots.Count > 0 || lines.Count > 0)
                {
                    var mk = new ViewMark($"{e.Id}:pileSpiral");
                    Rebar3D.Draw(mk, c, st, dots, lines, laid.Spec.SpiralDiameter, RebarShapes.StirrupLayer);
                    yield return mk;
                }
            }
        }
    }

    /// <summary>
    /// A pile type's cage set from a command: {id, enabled?, count?, diameter?, cover?, steel?, anchorage? (m | null: NP 123's), spiral?:
    /// {enabled?, diameter?, pitch?}, mark?, spiralMark?, partition?}. One undo step.
    /// </summary>
    public static void Set(ICommandContext ctx, JsonObject a)
    {
        var type = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.PileType } t ? t : throw new CommandException("A pile's bars are set on its pile type.");
        var now = PileBarsSpec.Of(type) ?? PileBarsSpec.Default();
        var enabled = a["enabled"] is JsonValue ev && ev.TryGetValue<bool>(out var en) ? en : now.Enabled;
        var count = (int)Math.Round(Json.Number(a["count"]) ?? now.Count);
        if (count is < 4 or > 60) throw new CommandException("A pile has 4 to 60 longitudinal bars.");
        var d = Json.Number(a["diameter"]) ?? now.Diameter;
        if (!(d >= 0.008 && d <= 0.04)) throw new CommandException("A pile's bar is between 8 and 40 mm thick.");
        var cover = Json.Number(a["cover"]) ?? now.Cover;
        if (!(cover >= 0.02 && cover <= 0.2)) throw new CommandException("The cover is 20 to 200 mm (a bored pile's is 75 mm, SR EN 1536).");
        var steel = (string?)a["steel"] ?? now.Steel;
        if (!RebarShapes.Steels.Contains(steel)) throw new CommandException($"The steel is one of {string.Join(", ", RebarShapes.Steels)}.");
        var anchorage = a.ContainsKey("anchorage") ? Json.Number(a["anchorage"]) : now.Anchorage;
        if (anchorage is { } an && !(an >= 0.1 && an <= 3)) throw new CommandException("The bars go 0.1 to 3 m into the footing.");
        var sp = a["spiral"] as JsonObject;
        var spiral = sp?["enabled"] is JsonValue sv && sv.TryGetValue<bool>(out var se) ? se : now.Spiral;
        var sd = Json.Number(sp?["diameter"]) ?? now.SpiralDiameter;
        var pitch = Json.Number(sp?["pitch"]) ?? now.Pitch;
        if (spiral && !(sd >= 0.006 && sd <= 0.02 && pitch >= 0.05 && pitch <= 0.5)) throw new CommandException("A spiral is 6 to 20 mm thick at a pitch of 50 to 500 mm.");
        var partition = a.ContainsKey("partition") ? ((string?)a["partition"])?.Trim() ?? "" : type.Str(Rebars.ColumnBarsPartitionKey)?.Trim() ?? "";
        var st = RebarSettings.Of(ctx.Model);
        var mark = (int)(Json.Number(a["mark"]) ?? now.Mark);
        if (enabled && mark <= 0) mark = Rebars.NextMark(ctx.Model, partition, RebarMarks.PrefixOf(st, "straight"));
        var spiralMark = (int)(Json.Number(a["spiralMark"]) ?? now.SpiralMark);
        if (enabled && spiral && spiralMark <= 0) spiralMark = Rebars.NextMark(ctx.Model, partition, RebarMarks.PrefixOf(st, "stirrup"));
        var attrs = type.CloneAttrs();
        if (partition.Length > 0) attrs[Rebars.ColumnBarsPartitionKey] = partition; else attrs.Remove(Rebars.ColumnBarsPartitionKey);
        attrs[PileBarsSpec.Key] = new PileBarsSpec(enabled, count, d, cover, steel, anchorage, spiral, sd, pitch, mark, spiralMark).ToJson();
        ctx.Replace(type.With(attrs: attrs));
    }

    /// <summary>A pile's cage as the properties panel shows it: the anchorage taken and why, the bars' and the spiral's lengths.</summary>
    public static JsonObject? Info(IModelView m, Entity pile) => Of(m, pile) is not { } l ? null : new JsonObject
    {
        ["bars"] = l.Bars.Count, ["diameter"] = l.Spec.Diameter, ["barLength"] = Math.Round(l.BarLength, 4), ["anchorage"] = Math.Round(l.Anchorage, 4), ["rule"] = l.AnchorageRule,
        ["spiral"] = l.Spiral.Count > 0 ? new JsonObject { ["diameter"] = l.Spec.SpiralDiameter, ["pitch"] = l.Spec.Pitch, ["length"] = Math.Round(l.SpiralLength, 4), ["hoops"] = l.Hoops } : null,
    };
}

/// <summary>What the rebar module reads of a pile (the structure module's own helpers are internal).</summary>
static class Place2
{
    public static Entity? TypeOf(IModelView m, string id) => m.RelatingOf(id, IfcClass.RelDefinesByType);
}
