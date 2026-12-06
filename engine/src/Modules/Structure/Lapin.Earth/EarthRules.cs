using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Earth;

/// <summary>A prescriptive rule measured on a wall: its key and label, the measure, its unit, the user's limit (null: none) and whether it holds (null: no limit, or nothing to measure), and how it was measured.</summary>
public sealed record EarthRule(string Key, string Label, double? Value, string Unit, double? Limit, bool Max, bool? Ok, string Note)
{
    public JsonObject ToJson() => new()
    {
        ["key"] = Key, ["name"] = Label, ["value"] = Value is { } v && double.IsFinite(v) ? Math.Round(v, 4) : null, ["unit"] = Unit,
        ["limit"] = Limit, ["kind"] = Max ? "max" : "min", ["ok"] = Ok, ["note"] = Note,
    };
}

/// <summary>An earth wall as the rules see it: its id, name, storey, material and technique, its core thickness, height and the rules measured on it.</summary>
public sealed record EarthRuleWall(string Id, string Name, string? StoreyId, string MaterialId, string Material, string Technique, double Thickness, double Length, double Height, string Direction, List<EarthRule> Rules);

/// <summary>A storey's wall density per direction: the earth walls' plan area (Σ L t) over the floor area, and where the floor's area came from.</summary>
public sealed record EarthDensity(string? StoreyId, double AreaX, double AreaY, double Floor, string FloorSource);

/// <summary>
/// The prescriptive rules of earth walls (docs/plan-earth-buildings.md S1), measured on the model's walls, openings, storeys,
/// zones and beams on every ask (never stored), each against the user's limit (earth.setProject limits; none shipped):
/// thickness, h/t (h the clear height under a ring-beam zone), L/t (the longest stretch between walls that brace it: joined
/// at 60° or more, at least the project's length), storeys, height, openings (the widest, their sum over the length, the least
/// distance to a corner, the narrowest pier), the wall density in X and Y (±30°, as the analysis' walls table), the bond beam
/// (a ring-beam zone at the top of the wall's type, or a beam along its top) and the plinth (the type's bottom zones of a
/// material that is not earth). Read from the analytical walls the modules contribute (the core's axis, thickness and material).
/// </summary>
public static class EarthRules
{
    const double AngleMin = 60;

    sealed record Wall(AnalyticalShell S, Vec2 A, Vec2 B, EarthValues V, string Material);

    static string F(double v, string f = "0.###") => v.ToString(f, CultureInfo.InvariantCulture);

    public static (List<EarthRuleWall> Walls, List<EarthDensity> Density, List<string> Notes) Of(IModelView m, IServices services)
    {
        var s = EarthSettings.Of(m);
        var all = new AnalyticalContribution { Services = services };
        foreach (var src in services.All<IAnalyticalElements>()) src.Contribute(m, all);
        var shells = all.Shells.Where(x => x.Kind == "wall" && x.Line is { Count: >= 2 }).ToList();
        var earth = new List<Wall>();
        var matCache = new Dictionary<string, (EarthValues? V, string Name)>();
        (EarthValues? V, string Name) MatOf(string? id)
        {
            if (id == null) return (null, "");
            if (matCache.TryGetValue(id, out var had)) return had;
            var e = StructuralMaterials.EntityOf(m, id);
            var fields = MaterialFields.Of(e);
            return matCache[id] = (EarthMaterial.Of(e, fields, $"{e.Name} {fields.Category} {e.Str("ifcCategory")}".ToLowerInvariant(), s.KE), e.Name);
        }
        foreach (var sh in shells)
            if (MatOf(sh.MaterialId) is { V: { } v } mm) earth.Add(new Wall(sh, sh.Line![0], sh.Line[^1], v, mm.Name));
        var notes = new List<string>();
        var rows = new List<EarthRuleWall>();
        if (earth.Count == 0) return (rows, [], notes);

        var storeyCount = earth.Select(w => w.S.StoreyId).Distinct().Count();
        var beams = all.Frames.Where(f => f.Kind == "beam" && f.Points.Count >= 2).ToList();
        double? L(string k) => s.Limits.TryGetValue(k, out var x) ? x : null;
        EarthRule Rule(string key, double? value, string note)
        {
            var r = EarthSettings.Rules.First(x => x.Key == key);
            var limit = L(key);
            bool? ok = value is { } v && limit is { } lim ? (r.Max ? v <= lim + 1e-9 : v >= lim - 1e-9) : null;
            return new EarthRule(key, r.Label, value, r.Unit, limit, r.Max, ok, note);
        }

        foreach (var w in earth)
        {
            var sh = w.S;
            var t = sh.Thickness;
            var axis = w.B - w.A;
            var len = axis.Length;
            var dir = axis.Normalized();
            var height = sh.Z1 - sh.Z0;
            var type = m.Get(sh.SectionKey);
            var zones = ZonesOf(type);
            // The type's zones on this height: a ring-beam zone at the top, the bottom zones of a material that is not earth.
            var bands = Bands(zones, height);
            var ring = bands.Where(b => b.Role == "ringBeam" && b.Z1 >= height - 1e-6).Sum(b => b.Z1 - b.Z0);
            var plinth = 0.0;
            foreach (var b in bands)
            {
                if (b.Role == "ringBeam" || MatOf(b.Material).V != null) break;
                plinth = b.Z1;
            }
            var clear = height - ring;
            var list = new List<EarthRule>
            {
                Rule("thickness", t, "the core's thickness"),
                Rule("ht", clear / t, ring > 0 ? $"h = {F(clear, "0.##")} m, the wall's height less its ring-beam zone" : $"h = {F(clear, "0.##")} m, the wall's height"),
            };

            // Bracing walls: another wall whose end meets this one's axis, or whose axis this one's end meets, at 60° or more.
            var supports = new List<double>();
            var braces = new List<string>();
            foreach (var o in shells)
            {
                if (ReferenceEquals(o, sh) || o.StoreyId != sh.StoreyId) continue;
                var (oa, ob) = (o.Line![0], o.Line[^1]);
                var od = ob - oa;
                if (od.Length < 1e-6 || od.Length < s.CrossWallMin - 1e-9) continue;
                var cos = Math.Abs(Vec2.Dot(dir, od.Normalized()));
                if (cos > Math.Cos(AngleMin * Math.PI / 180) + 1e-9) continue;
                var reach = t / 2 + o.Thickness / 2 + 0.05;
                double? at = null;
                foreach (var p in new[] { oa, ob })
                {
                    var u = Vec2.Dot(p - w.A, dir);
                    if (u < -reach || u > len + reach) continue;
                    if (Math.Abs(Vec2.Cross(dir, p - w.A)) <= reach) { at = Math.Clamp(u, 0, len); break; }
                }
                if (at == null)
                    foreach (var (p, u0) in new[] { (w.A, 0.0), (w.B, len) })
                    {
                        var ou = Vec2.Dot(p - oa, od.Normalized());
                        if (ou >= -reach && ou <= od.Length + reach && Math.Abs(Vec2.Cross(od.Normalized(), p - oa)) <= reach) { at = u0; break; }
                    }
                if (at is { } a) { supports.Add(a); braces.Add(o.Name); }
            }
            var marks = supports.Order().ToList();
            var free = new List<double> { 0 };
            free.AddRange(marks);
            free.Add(len);
            var gaps = free.Zip(free.Skip(1), (a, b) => b - a).ToList();
            var unsupported = gaps.Count > 0 ? gaps.Max() : len;
            list.Add(Rule("lt", unsupported / t, braces.Count == 0 ? $"no wall braces it: L = {F(len, "0.##")} m" : $"L = {F(unsupported, "0.##")} m between {string.Join(", ", braces.Distinct().Take(6))}"));
            list.Add(Rule("storeys", storeyCount, "the storeys with earth walls"));
            list.Add(Rule("height", height, "the wall's height"));

            // Openings along the axis.
            var spans = sh.Openings.Select(o => { var c = Vec2.Dot(o.Centre - w.A, dir); return (L: c - o.HalfWidth, R: c + o.HalfWidth, W: 2 * o.HalfWidth); }).OrderBy(o => o.L).ToList();
            if (spans.Count > 0)
            {
                list.Add(Rule("openingWidth", spans.Max(o => o.W), $"{spans.Count} opening(s)"));
                list.Add(Rule("openingRatio", spans.Sum(o => o.W) / len, $"Σ widths {F(spans.Sum(o => o.W), "0.##")} m over L = {F(len, "0.##")} m"));
                list.Add(Rule("cornerDistance", Math.Max(0, Math.Min(spans[0].L, len - spans[^1].R)), "from the nearer end of the wall"));
                var piers = spans.Zip(spans.Skip(1), (a, b) => b.L - a.R).ToList();
                list.Add(piers.Count > 0 ? Rule("pierWidth", Math.Max(0, piers.Min()), $"{piers.Count} pier(s) between openings") : Rule("pierWidth", null, "one opening: no pier between openings"));
            }
            else
            {
                list.Add(Rule("openingWidth", null, "no opening"));
                list.Add(Rule("openingRatio", 0, "no opening"));
                list.Add(Rule("cornerDistance", null, "no opening"));
                list.Add(Rule("pierWidth", null, "no opening"));
            }

            // Bond beam: a ring-beam zone at its top, or a beam along its top over most of its length.
            var beamAlong = beams.FirstOrDefault(b =>
            {
                var (p0, p1) = (b.Points[0], b.Points[^1]);
                if (Math.Min(p0.Z, p1.Z) < sh.Z1 - 0.6 || Math.Max(p0.Z, p1.Z) > sh.Z1 + 0.6) return false;
                var reach = t / 2 + 0.15;
                bool On(Vec3 p) => Math.Abs(Vec2.Cross(dir, new Vec2(p.X, p.Y) - w.A)) <= reach;
                if (!On(p0) || !On(p1)) return false;
                var (u0, u1) = (Vec2.Dot(new Vec2(p0.X, p0.Y) - w.A, dir), Vec2.Dot(new Vec2(p1.X, p1.Y) - w.A, dir));
                var cover = Math.Min(len, Math.Max(u0, u1)) - Math.Max(0, Math.Min(u0, u1));
                return cover >= 0.8 * len;
            });
            var bond = ring > 0 || beamAlong != null;
            list.Add(new EarthRule("bondBeam", "Bond beam", bond ? 1 : 0, "", s.BondBeamRequired ? 1 : null, false, s.BondBeamRequired ? bond : null,
                ring > 0 ? $"a ring-beam zone {F(ring, "0.##")} m high at the top of its type" : beamAlong != null ? $"the beam {beamAlong.Name} along its top" : "none found: no ring-beam zone, no beam along its top"));
            list.Add(Rule("plinth", plinth, plinth > 0 ? "the type's bottom zones that are not earth" : "no bottom zone of another material in its type (a plinth below it, as a wall of its own, is not read)"));

            var dirName = Math.Abs(dir.X) >= Math.Cos(Math.PI / 6) ? "X" : Math.Abs(dir.Y) >= Math.Cos(Math.PI / 6) ? "Y" : "–";
            rows.Add(new EarthRuleWall(sh.SourceId, sh.Name, sh.StoreyId, sh.MaterialId!, w.Material, w.V.Technique.Key, t, len, height, dirName, list));
        }

        // Wall density per storey and direction: Σ L t of the earth walls over the floor's area.
        var density = new List<EarthDensity>();
        foreach (var g in rows.GroupBy(r => r.StoreyId))
        {
            var slabs = all.Shells.Where(x => x.Kind == "slab" && x.StoreyId == g.Key && x.Outline is { Count: >= 3 }).ToList();
            double floor; string source;
            if (slabs.Count > 0) { floor = slabs.Sum(x => Math.Abs(Polygon2.SignedArea(x.Outline!))); source = $"the floors of the storey ({slabs.Count})"; }
            else
            {
                var pts = earth.Where(w => w.S.StoreyId == g.Key).SelectMany(w => new[] { w.A, w.B }).ToList();
                floor = (pts.Max(p => p.X) - pts.Min(p => p.X)) * (pts.Max(p => p.Y) - pts.Min(p => p.Y));
                source = "no floor on the storey: the box round its earth walls' axes";
            }
            var ax = g.Where(r => r.Direction == "X").Sum(r => r.Length * r.Thickness);
            var ay = g.Where(r => r.Direction == "Y").Sum(r => r.Length * r.Thickness);
            density.Add(new EarthDensity(g.Key, ax, ay, floor, source));
            foreach (var r in g)
            {
                var mine = r.Direction == "X" ? ax : r.Direction == "Y" ? ay : 0;
                r.Rules.Add(Rule("wallDensity", floor > 1e-9 && r.Direction != "–" ? 100 * mine / floor : null,
                    r.Direction == "–" ? "an oblique wall: in neither direction" : $"Σ L t in {r.Direction} = {F(mine, "0.###")} m² over {F(floor, "0.##")} m² ({source})"));
            }
        }
        return (rows, density, notes);
    }

    sealed record Zone(string Role, double? Height, string Material);
    sealed record Band(string Role, string Material, double Z0, double Z1);

    static List<Zone> ZonesOf(Entity? type) => type?.Attrs["zones"] is JsonArray arr
        ? arr.OfType<JsonObject>().Select(o => new Zone((string?)o["role"] ?? "masonry", Json.Number(o["height"]), (string?)o["material"] ?? "")).ToList() : [];

    /// <summary>The zones on a wall <paramref name="height"/> tall, as a zoned wall lays them: fixed heights, the rest to the rest zone (else the topmost masonry one).</summary>
    static List<Band> Bands(List<Zone> zones, double height)
    {
        var left = Math.Max(0, height - zones.Sum(z => z.Height ?? 0));
        var taker = zones.FindIndex(z => z.Height == null);
        if (taker < 0) taker = zones.FindLastIndex(z => z.Role == "masonry");
        var o = new List<Band>();
        var at = 0.0;
        for (var i = 0; i < zones.Count; i++)
        {
            var top = Math.Min(at + (zones[i].Height ?? 0) + (i == taker ? left : 0), height);
            if (top - at > 1e-9) o.Add(new Band(zones[i].Role, zones[i].Material, at, top));
            at = Math.Max(at, top);
        }
        return o;
    }
}
