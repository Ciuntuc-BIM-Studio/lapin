using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// A garden bed, a row or a field plot (docs/plan-garden.md §4): a Lapin class written to IFC as IfcGeographicElement VEGETATION,
/// as a planting is. A bed or a plot is an outline sown in rows across it, in zones side by side (each zone a crop and a share of
/// the width, its own spacing or its crop's); a row is a path with one or more rows along it, of one crop. The plants are placed
/// on the rows at their spacing, nudged and sized a little by the bed's seed (the same bed always grows the same way) and stood on
/// the ground (the terrain's, through IGround, else the storey's). Counts, areas and the first harvest are worked out on every ask,
/// never stored.
/// </summary>
public static class Beds
{
    public const string Class = "LapinGardenBed";
    public const string Predefined = "VEGETATION";
    public static readonly string[] Kinds = ["bed", "row", "plot"];

    /// <summary>The closest spacing a crop or a zone may have (1 cm), and the most rows one bed lays.</summary>
    public const double MinSpacing = 0.01;
    public const int MaxRows = 20_000;

    /// <summary>Above these, the bed is drawn coarser: plants one by one up to <see cref="BodyPlants"/>, else row strips up to <see cref="BodyRows"/>, else a carpet per zone.</summary>
    public const int BodyPlants = 1_500, BodyRows = 400, PlanPlants = 3_000, PlanRows = 1_500;

    /// <summary>The most plant bodies one part of the body holds (see <see cref="Geometry"/>).</summary>
    public const int PartPlants = 100;

    /// <summary>The most plants the realistic view is sent of one bed (a field of maize has tens of thousands): past it, every n-th.</summary>
    public const int MaxDrawn = 6_000;

    /// <summary>A zone of a bed: its crop and its share of the bed's width, and its own spacing when it has one.</summary>
    public sealed record Zone(string Crop, double Share = 1, double? InRow = null, double? Between = null);

    /// <summary>A zone as the bed uses it: its crop resolved, the spacing it is sown at, its band across the bed.</summary>
    public sealed record ZoneUse(int Index, Crop Crop, double InRow, double Between, double Share)
    {
        public int Rows { get; set; }
        public long Plants { get; set; }
        public double Area { get; set; }
        public double Length { get; set; }
    }

    /// <summary>A straight piece of a row, from A to B, of a zone, with the plants it holds.</summary>
    public sealed record Piece(int Zone, Vec2 A, Vec2 B, int Plants);

    /// <summary>A plant: its zone, where it stands, its size against its crop's and its seed.</summary>
    public sealed record Plant(int Zone, Vec2 At, double Scale, int Seed);

    public sealed record Layout(string Kind, List<ZoneUse> Zones, List<Piece> Pieces, IReadOnlyList<Vec2> Outline, double Angle)
    {
        public long Plants => Zones.Sum(z => z.Plants);
        public double Area => Zones.Sum(z => z.Area);
    }

    public static string KindOf(Entity e) => e.Str("kind") is { } k && Kinds.Contains(k) ? k : "bed";

    public static IReadOnlyList<Vec2> Contour(Entity e, string key = "contour") => Args.StoredPoints(e.Attrs[key]);

    public static JsonArray PointsJson(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);

    /// <summary>The bed's zones as kept (at least one: a bed without any is sown with lettuce).</summary>
    public static List<Zone> ZonesOf(Entity e)
    {
        var list = new List<Zone>();
        if (e.Attrs["zones"] is JsonArray arr)
            foreach (var n in arr)
                if (n is JsonObject o && ((string?)o["crop"])?.Trim() is { Length: > 0 } c)
                    list.Add(new Zone(c, Math.Max(0, Json.Number(o["share"]) ?? 1), Json.Number(o["inRow"]), Json.Number(o["between"])));
        return list.Count > 0 ? list : [new Zone("lettuce")];
    }

    /// <summary>Zones from a command's JSON, checked: a crop each, shares above zero, spacings no closer than 1 cm. Null when none were given.</summary>
    public static JsonArray? ZonesArg(IModelView m, JsonNode? n)
    {
        if (n is not JsonArray arr) return null;
        var o = new JsonArray();
        foreach (var x in arr)
        {
            if (x is not JsonObject z || ((string?)z["crop"])?.Trim() is not { Length: > 0 } crop) throw new CommandException("Each zone of a bed needs a crop.");
            if (Crops.Find(m, crop) == null) throw new CommandException($"There is no crop „{crop}” in the library.");
            var share = Json.Number(z["share"]) ?? 1;
            if (!(share > 0) || !double.IsFinite(share)) throw new CommandException("A zone's share of the bed is above zero.");
            var zo = new JsonObject { ["crop"] = crop, ["share"] = share };
            foreach (var k in new[] { "inRow", "between" })
                if (Json.Number(z[k]) is { } v)
                {
                    if (!(v >= MinSpacing) || !double.IsFinite(v)) throw new CommandException("Plants stand at least 1 cm apart.");
                    zo[k] = v;
                }
            o.Add((JsonNode)zo);
        }
        if (o.Count == 0) throw new CommandException("A bed has at least one zone.");
        return o;
    }

    /// <summary>The direction the rows run (radians): the bed's own angle, else along its longest edge (a row: along its path).</summary>
    public static double AngleOf(Entity e, IReadOnlyList<Vec2> outline)
    {
        if (e.NumOrNull("angle") is { } deg && double.IsFinite(deg)) return deg * Math.PI / 180;
        var best = 0.0; var angle = 0.0;
        for (var i = 0; i < outline.Count; i++)
        {
            var d = outline[(i + 1) % outline.Count] - outline[i];
            if (d.Length > best + 1e-9) { best = d.Length; angle = Math.Atan2(d.Y, d.X); }
        }
        return angle;
    }

    /// <summary>The bed's rows and plants as its zones and their crops lay them out: counted exactly, nothing placed yet.</summary>
    public static Layout LayoutOf(IModelView m, Entity e)
    {
        var kind = KindOf(e);
        var zones = ZonesOf(e).Select((z, i) =>
        {
            var crop = Crops.Find(m, z.Crop) ?? Crops.Unknown(z.Crop);
            return new ZoneUse(i, crop, Math.Max(MinSpacing, z.InRow ?? crop.InRow), Math.Max(MinSpacing, z.Between ?? crop.Between), z.Share);
        }).ToList();
        var pieces = new List<Piece>();
        if (kind == "row")
        {
            // A row: one crop (the first zone's), `rows` rows side by side along the path, `between` apart.
            var path = Contour(e, "path");
            var z = zones[0];
            zones = [z];
            var rows = (int)Math.Clamp(Math.Round(e.Num("rows", 1)), 1, 100);
            z.Rows = rows;
            for (var j = 0; j < rows; j++)
            {
                var off = (j - (rows - 1) / 2.0) * z.Between;
                for (var i = 0; i + 1 < path.Count; i++)
                {
                    var d = path[i + 1] - path[i];
                    if (d.Length < 1e-9) continue;
                    var nrm = new Vec2(-d.Y, d.X) * (1 / d.Length) * off;
                    AddPiece(pieces, z, path[i] + nrm, path[i + 1] + nrm);
                }
            }
            var len = 0.0;
            for (var i = 0; i + 1 < path.Count; i++) len += (path[i + 1] - path[i]).Length;
            z.Area = len * rows * z.Between;
            return new Layout(kind, zones, pieces, path, path.Count > 1 ? Math.Atan2(path[1].Y - path[0].Y, path[1].X - path[0].X) : 0);
        }
        var outline = Contour(e);
        if (outline.Count < 3) return new Layout(kind, zones, pieces, outline, 0);
        var angle = AngleOf(e, outline);
        Vec2 dir = new(Math.Cos(angle), Math.Sin(angle)), across = new(-dir.Y, dir.X);
        double s0 = outline.Min(p => Dot(p, across)), s1 = outline.Max(p => Dot(p, across));
        var total = zones.Sum(z => z.Share);
        if (!(total > 0)) total = zones.Count;
        var b0 = s0;
        foreach (var z in zones)
        {
            var b1 = z.Index == zones.Count - 1 ? s1 : b0 + (s1 - s0) * (total > 0 ? z.Share / total : 1.0 / zones.Count);
            var width = b1 - b0;
            // Rows between/2 in from the band's edges, between apart; a band narrower than that gets one row down its middle.
            var n = width >= z.Between ? (int)Math.Floor(width / z.Between + 1e-9) : width > 1e-6 ? 1 : 0;
            if (pieces.Count + n > MaxRows) throw new CommandException($"A bed lays at most {MaxRows} rows: space the rows wider or split it.");
            var first = b0 + (width - (n - 1) * z.Between) / 2;
            for (var k = 0; k < n; k++)
            {
                var s = first + k * z.Between;
                var ts = Crossings(outline, across, dir, s);
                for (var i = 0; i + 1 < ts.Count; i += 2) AddPiece(pieces, z, across * s + dir * ts[i], across * s + dir * ts[i + 1]);
                z.Rows++;
            }
            z.Area = Math.Abs(Polygon2.SignedArea(Band(outline, across, b0, b1)));
            b0 = b1;
        }
        return new Layout(kind, zones, pieces, outline, angle);
    }

    static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

    /// <summary>A piece of a row with as many plants as fit it at the zone's spacing (one on a piece at least half a spacing long).</summary>
    static void AddPiece(List<Piece> pieces, ZoneUse z, Vec2 a, Vec2 b)
    {
        var len = (b - a).Length;
        var n = (int)Math.Floor(len / z.InRow + 1e-9);
        if (n == 0 && len >= z.InRow * 0.5) n = 1;
        z.Length += len;
        z.Plants += n;
        pieces.Add(new Piece(z.Index, a, b, n));
    }

    /// <summary>Where the line s·across + t·dir crosses the outline: the t's, sorted, in pairs in and out.</summary>
    static List<double> Crossings(IReadOnlyList<Vec2> poly, Vec2 across, Vec2 dir, double s)
    {
        var ts = new List<double>();
        for (var i = 0; i < poly.Count; i++)
        {
            Vec2 p = poly[i], q = poly[(i + 1) % poly.Count];
            double sp = Dot(p, across), sq = Dot(q, across);
            // Half-open, so a vertex on the line counts once.
            if ((sp <= s && s < sq) || (sq <= s && s < sp))
            {
                var l = (s - sp) / (sq - sp);
                ts.Add(Dot(p + (q - p) * l, dir));
            }
        }
        ts.Sort();
        return ts;
    }

    /// <summary>The outline clipped to the band b0 ≤ s ≤ b1 across the rows (its area is the zone's).</summary>
    public static List<Vec2> Band(IReadOnlyList<Vec2> poly, Vec2 across, double b0, double b1) =>
        Clip(Clip([.. poly], p => Dot(p, across) - b0), p => b1 - Dot(p, across));

    /// <summary>A polygon clipped to where <paramref name="f"/> ≥ 0 (Sutherland–Hodgman against one straight edge).</summary>
    static List<Vec2> Clip(List<Vec2> poly, Func<Vec2, double> f)
    {
        var o = new List<Vec2>();
        for (var i = 0; i < poly.Count; i++)
        {
            Vec2 a = poly[i], b = poly[(i + 1) % poly.Count];
            double fa = f(a), fb = f(b);
            if (fa >= 0) o.Add(a);
            if ((fa >= 0) != (fb >= 0)) o.Add(a + (b - a) * (fa / (fa - fb)));
        }
        return o;
    }

    static int SeedOf(int bed, int piece, int k) => unchecked(bed * 7919 + piece * 104729 + k * 1299709 + 17);

    /// <summary>A small seeded random (xorshift): the same seed, the same numbers.</summary>
    sealed class Rng(int seed)
    {
        uint _s = seed == 0 ? 0x9e3779b9u : (uint)seed;
        public double Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s / 4294967296.0; }
    }

    /// <summary>
    /// The plants of the layout, in row order: each at its place on its row (spread evenly, the leftover split at both ends), nudged
    /// by up to 8 % of the spacing along the row and 6 % across it, sized 0.85–1.15 of its crop, all by the bed's seed. With
    /// <paramref name="every"/>, only every n-th plant (what the realistic view draws of a field).
    /// </summary>
    public static IEnumerable<Plant> Plants(Entity e, Layout layout, int every = 1)
    {
        var seed = (int)Math.Round(e.Num("seed", 1));
        long i = 0;
        for (var pi = 0; pi < layout.Pieces.Count; pi++)
        {
            var piece = layout.Pieces[pi];
            if (piece.Plants == 0) continue;
            var z = layout.Zones[piece.Zone];
            var d = piece.B - piece.A;
            var len = d.Length;
            if (len < 1e-9) continue;
            Vec2 u = d * (1 / len), v = new(-u.Y, u.X);
            var start = (len - (piece.Plants - 1) * z.InRow) / 2;
            for (var k = 0; k < piece.Plants; k++, i++)
            {
                if (every > 1 && i % every != 0) continue;
                var s = SeedOf(seed, pi, k);
                var rng = new Rng(s);
                var along = start + k * z.InRow + (rng.Next() - 0.5) * 0.16 * z.InRow;
                var off = (rng.Next() - 0.5) * 0.12 * Math.Min(z.Between, z.Crop.Spread);
                yield return new Plant(piece.Zone, piece.A + u * along + v * off, 0.85 + 0.3 * rng.Next(), s);
            }
        }
    }

    /// <summary>The ground under a point: the terrain's (IGround), else the storey's elevation; a raised bed's top over that.</summary>
    public static Func<Vec2, double> GroundOf(IModelView m, Entity e, IServices? services, Layout layout)
    {
        var ground = services?.Get<IGround>();
        var storey = Spatial.Elevation(m, e);
        double At(Vec2 p) => ground?.ElevationAt(m, p.X, p.Y) ?? storey;
        var raised = Math.Max(0, e.Num("raised"));
        if (raised <= 0 || layout.Outline.Count < 3) return At;
        // A raised bed: a flat top over the highest ground under its outline.
        var top = layout.Outline.Max(At) + raised;
        return _ => top;
    }

    /// <summary>The date the first harvest is due: the planting date plus its crop's days (null without either).</summary>
    public static DateOnly? Harvest(Entity e, Crop crop) =>
        PlantedOf(e) is { } d && crop.Days is { } n ? d.AddDays(n) : null;

    public static DateOnly? PlantedOf(Entity e) =>
        DateOnly.TryParseExact(e.Str("planted"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>
    /// The bed's geometry: in plan its outline (a row: its path), the rows and a small circle per plant (from a site plan's scale
    /// up, and only up to <see cref="PlanPlants"/> plants: a field shows its rows, a large one its zones); its body each zone in its
    /// crop's colour (a flower's in its bloom's), plants one by one, row strips, or a carpet over the zone, by how many there are; a
    /// raised bed's soil under them.
    /// </summary>
    public static ElementGeometry? Geometry(Entity e, IModelView m, IServices? services)
    {
        var layout = LayoutOf(m, e);
        var ground = GroundOf(m, e, services, layout);
        var plan = new List<PlanItem>();
        var parts = new List<GeometryPart>();
        var notes = new List<string>();
        var isRow = layout.Kind == "row";
        if (!isRow && layout.Outline.Count >= 3) plan.Add(new PlanItem("symbol", true, layout.Outline));
        if (isRow && layout.Outline.Count >= 2) plan.Add(new PlanItem("symbol", false, layout.Outline, PlanDetail.Coarse, PlanDetail.Coarse));
        // The rows: every one up to PlanRows, from a site plan's scale up; past that, the zones' bands alone.
        if (layout.Pieces.Count <= PlanRows)
            foreach (var p in layout.Pieces) plan.Add(new PlanItem("symbol", false, [p.A, p.B], isRow ? PlanDetail.Coarse : PlanDetail.Medium, PlanDetail.Fine, new Lapin.Drawing.LineStyleSpec(Color: "#7a8f6a")));
        if (!isRow && layout.Zones.Count > 1 && layout.Outline.Count >= 3)
        {
            Vec2 dir = new(Math.Cos(layout.Angle), Math.Sin(layout.Angle)), across = new(-dir.Y, dir.X);
            foreach (var band in Bands(layout, across).Skip(1))
            {
                var ts = Crossings(layout.Outline, across, dir, band.From);
                for (var i = 0; i + 1 < ts.Count; i += 2) plan.Add(new PlanItem("dashed", false, [across * band.From + dir * ts[i], across * band.From + dir * ts[i + 1]]));
            }
        }
        var plants = layout.Plants <= Math.Max(PlanPlants, BodyPlants) ? Plants(e, layout).ToList() : null;
        if (plants != null && plants.Count <= PlanPlants)
            foreach (var p in plants)
            {
                var r = Math.Max(0.02, layout.Zones[p.Zone].Crop.Spread / 2 * p.Scale);
                plan.Add(new PlanItem("symbol", true, Circle(p.At, r, 8), PlanDetail.Medium, PlanDetail.Fine));
            }
        // The bodies.
        var soilTop = (double?)null;
        if (Math.Max(0, e.Num("raised")) > 0 && layout.Outline.Count >= 3)
        {
            var at = GroundOf(m, e, services, layout with { Outline = [] });
            var low = layout.Outline.Min(at);
            soilTop = ground(layout.Outline[0]);
            if (Prism.ExtrudeFootprint(Polygon2.EnsureCcw(layout.Outline).ToList(), low, soilTop.Value - low, "soil") is { } soil)
                parts.Add(new GeometryPart("Soil", "#7a5a3c", soil, null, "soil"));
        }
        for (var zi = 0; zi < layout.Zones.Count; zi++)
        {
            var z = layout.Zones[zi];
            var c = z.Crop;
            var solids = new List<Solid>();
            if (plants != null && layout.Plants <= BodyPlants)
            {
                foreach (var p in plants.Where(p => p.Zone == zi))
                    if (PlantBody(c, p.At, ground(p.At), c.Height * p.Scale, Math.Max(0.02, c.Spread / 2 * p.Scale)) is { } s) solids.Add(s);
            }
            else if (layout.Pieces.Count <= BodyRows)
            {
                // Row strips: the crop's spread wide (no wider than its row), its height high, on the ground at the piece's middle.
                var w = Math.Min(c.Spread, z.Between * 0.9) / 2;
                foreach (var piece in layout.Pieces.Where(x => x.Zone == zi && x.Plants > 0))
                {
                    var d = piece.B - piece.A;
                    if (d.Length < 1e-6) continue;
                    var v = new Vec2(-d.Y, d.X) * (1 / d.Length) * w;
                    if (Prism.ExtrudeFootprint([piece.A - v, piece.B - v, piece.B + v, piece.A + v], ground((piece.A + piece.B) * 0.5), c.Height, "row") is { } s) solids.Add(s);
                }
            }
            else if (!isRow && layout.Outline.Count >= 3)
            {
                // A carpet over the zone's band, its crop's height (a field of wheat seen from afar).
                Vec2 dir = new(Math.Cos(layout.Angle), Math.Sin(layout.Angle)), across = new(-dir.Y, dir.X);
                var band = Bands(layout, across).ElementAt(zi);
                var poly = Band(layout.Outline, across, band.From, band.To);
                if (poly.Count >= 3 && Math.Abs(Polygon2.SignedArea(poly)) > 1e-6)
                {
                    var z0 = poly.Average(p => ground(p));
                    if (Prism.ExtrudeFootprint(Polygon2.EnsureCcw(poly).ToList(), z0, c.Height, "carpet") is { } s) solids.Add(s);
                }
                notes.Add($"{c.Name}: {z.Plants} plants, drawn as one block.");
            }
            // In parts of at most PartPlants bodies: the render's coarser copies (MeshSimplify) cost far more on one mesh of a thousand plants than on ten of a hundred.
            var colour = c.Habit == "flower" && c.Bloom is { } b ? b : c.Color;
            for (var k = 0; k < solids.Count; k += PartPlants)
                parts.Add(new GeometryPart(c.Name, colour, Combine(solids.GetRange(k, Math.Min(PartPlants, solids.Count - k)), "crop"), null, $"crop:{zi}"));
        }
        if (layout.Plants == 0) notes.Add("No plant fits: enlarge the bed or space the plants closer.");
        return new ElementGeometry(parts, plan, layout.Outline, notes.Count > 0 ? notes : null);
    }

    /// <summary>Each zone's band across the rows: from, to.</summary>
    static IEnumerable<(double From, double To)> Bands(Layout layout, Vec2 across)
    {
        double s0 = layout.Outline.Min(p => Dot(p, across)), s1 = layout.Outline.Max(p => Dot(p, across));
        var total = layout.Zones.Sum(z => z.Share);
        var b0 = s0;
        foreach (var z in layout.Zones)
        {
            var b1 = z.Index == layout.Zones.Count - 1 ? s1 : b0 + (s1 - s0) * (total > 0 ? z.Share / total : 1.0 / layout.Zones.Count);
            yield return (b0, b1);
            b0 = b1;
        }
    }

    static List<Vec2> Circle(Vec2 c, double r, int n) => [.. Enumerable.Range(0, n).Select(k => c + new Vec2(Math.Cos(2 * Math.PI * k / n), Math.Sin(2 * Math.PI * k / n)) * r)];

    /// <summary>
    /// A plant's body, low-poly (a bed may hold hundreds): a leafy vegetable or herb a low dome as wide as its spread, maize a
    /// slender spindle, a flower a stem's column under a head (all one closed solid of six sides).
    /// </summary>
    public static Solid? PlantBody(Crop c, Vec2 at, double z, double h, double r) => c.Habit switch
    {
        "maize" => Lathe(at, z, [(0, r * 0.08), (h * 0.3, r * 0.55), (h * 0.6, r * 0.6), (h * 0.85, r * 0.3), (h, r * 0.05)], 6, "plant"),
        "flower" => Lathe(at, z, [(0, r * 0.25), (h * 0.55, r * 0.45), (h * 0.8, r), (h, r * 0.6)], 6, "plant"),
        _ => Lathe(at, z, [(0, r * 0.5), (h * 0.35, r), (h * 0.75, r * 0.8), (h, r * 0.2)], 6, "plant"),
    };

    static Solid? Lathe(Vec2 at, double z, IReadOnlyList<(double Z, double R)> profile, int sides, string tag) =>
        Lofts.Rings([.. profile.Select(p => (IReadOnlyList<Vec3>)[.. Enumerable.Range(0, sides).Select(k =>
            new Vec3(at.X + Math.Max(0.005, p.R) * Math.Cos(2 * Math.PI * k / sides), at.Y + Math.Max(0.005, p.R) * Math.Sin(2 * Math.PI * k / sides), z + p.Z))])], tag);

    /// <summary>Solids made one (their faces side by side, no boolean: plants do not cut each other).</summary>
    public static Solid Combine(IReadOnlyList<Solid> solids, string tag)
    {
        if (solids.Count == 1) return solids[0];
        var vertices = new List<Vec3>();
        var faces = new List<Face>();
        foreach (var s in solids)
        {
            var at = vertices.Count;
            vertices.AddRange(s.Vertices);
            faces.AddRange(s.Faces.Select(f => f with { Outer = f.Outer.Select(i => i + at).ToArray(), Holes = f.Holes.Select(h => h.Select(i => i + at).ToArray()).ToArray() }));
        }
        return new Solid([.. vertices], [.. faces], tag);
    }

    /// <summary>What a bed measures: its plants and area, and per crop its plants, area, rows and their length.</summary>
    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var layout = LayoutOf(m, e);
        yield return new QuantitySet("Lapin_GardenQuantities", [new("Count", layout.Plants, "COUNT", "Plants"), new("Area", layout.Area, "AREA", "Sown area")]);
        foreach (var z in layout.Zones)
            yield return new QuantitySet("Lapin_GardenQuantities",
                [new("Count", z.Plants, "COUNT", "Plants"), new("Area", z.Area, "AREA", "Area"), new("Rows", z.Rows, "COUNT", "Rows"), new("Length", z.Length, "LENGTH", "Rows' length")],
                $"crop:{z.Index}", z.Crop.Name);
    }

    /// <summary>
    /// A bed's plants for the realistic view's detailed vegetation, as the app's plant sources send them (lapin-pro
    /// ui/src/viewport/vegetation.ts, PlantingPlants): a species per zone (its name, the kind it is drawn as, its colour, a
    /// flower's its bloom's, height and crown) and seven numbers a plant: zone, x, y, z, height, crown radius, seed. A field past
    /// <see cref="MaxDrawn"/> plants is sent every n-th (`drawn` says how many of `count`).
    /// </summary>
    public static JsonObject Instances(IModelView m, Entity e, IServices? services)
    {
        var layout = LayoutOf(m, e);
        var ground = GroundOf(m, e, services, layout);
        var every = layout.Plants > MaxDrawn ? (int)Math.Ceiling(layout.Plants / (double)MaxDrawn) : 1;
        var flat = new JsonArray();
        var drawn = 0;
        foreach (var p in Plants(e, layout, every))
        {
            var c = layout.Zones[p.Zone].Crop;
            foreach (var v in new double[] { p.Zone, Math.Round(p.At.X, 4), Math.Round(p.At.Y, 4), Math.Round(ground(p.At), 4), Math.Round(c.Height * p.Scale, 4), Math.Round(Math.Max(0.02, c.Spread / 2 * p.Scale), 4), p.Seed })
                flat.Add((JsonNode)JsonValue.Create(v));
            drawn++;
        }
        return new JsonObject
        {
            ["id"] = e.Id,
            ["species"] = new JsonArray([.. layout.Zones.Select(z => (JsonNode)new JsonObject
            {
                ["name"] = z.Crop.Name, ["kind"] = z.Crop.Kind, ["color"] = z.Crop.Habit == "flower" && z.Crop.Bloom is { } b ? b : z.Crop.Color,
                ["height"] = z.Crop.Height, ["crown"] = z.Crop.Spread,
            })]),
            ["plants"] = flat,
            ["count"] = layout.Plants,
            ["drawn"] = drawn,
        };
    }

    /// <summary>
    /// What the properties panel shows of a bed: per zone its crop, spacing, rows, plants, area, the first harvest; and whether it is
    /// protected (its middle under a greenhouse: worked out, never stored, for the calendar and the frost of later stages).
    /// </summary>
    public static JsonObject Summary(IModelView m, Entity e)
    {
        var layout = LayoutOf(m, e);
        var cover = Greenhouses.CoverOf(m, e);
        return new JsonObject
        {
            ["id"] = e.Id, ["kind"] = layout.Kind, ["plants"] = layout.Plants, ["area"] = Math.Round(layout.Area, 3),
            ["protected"] = cover != null, ["cover"] = cover == null ? null : new JsonObject { ["id"] = cover.Id, ["name"] = cover.Name },
            ["angle"] = Math.Round(layout.Angle * 180 / Math.PI, 3), ["planted"] = e.Str("planted"),
            ["zones"] = new JsonArray([.. layout.Zones.Select(z => (JsonNode)new JsonObject
            {
                ["crop"] = z.Crop.Key, ["name"] = z.Crop.Name, ["ro"] = z.Crop.Ro, ["share"] = z.Share, ["inRow"] = z.InRow, ["between"] = z.Between,
                ["rows"] = z.Rows, ["plants"] = z.Plants, ["area"] = Math.Round(z.Area, 3), ["length"] = Math.Round(z.Length, 3),
                ["harvest"] = Harvest(e, z.Crop)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            })]),
        };
    }
}
