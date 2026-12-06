using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// The greenhouses' class, commands and queries (docs/plan-garden.md, G2a): the type library (<c>garden.greenhouseTypes</c>,
/// <c>setGreenhouseType</c>, <c>importGreenhouseTypes</c>, <c>removeGreenhouseType</c>), a greenhouse drawn as a rectangle
/// (<c>addGreenhouse</c>), changed (<c>updateGreenhouse</c>) and filled with beds (<c>fillGreenhouse</c>), what it measures
/// (<c>garden.greenhouse</c>), the configurator's preview (an <see cref="ITypePreview"/>), its moves (<see cref="IElementPlacement"/>)
/// and its schedules. Each command is one undo step.
/// </summary>
public static class GreenhouseCommands
{
    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Greenhouses.Class, "Greenhouse",
        [
            new("length", "Length", "length", Min: 1, Max: 200),
            new("width", "Width", "length", Min: 1, Max: 30),
            new("angle", "Rotation (°)", "number", Min: -360, Max: 360),
        ], "#9fb9c2")
        {
            // Site content: drawn in plan by its footprint, frames and doors whatever its height, as the beds are (PlanBySymbol).
            PlanBySymbol = true,
        });
        r.Class(new(GreenhouseTypes.Class, "Greenhouse type", [], "#9fb9c2", Kind: "resource"));
        r.Geometry(Greenhouses.Class, (e, m, s) => Greenhouses.Geometry(e, m, s));
        r.Quantities(Greenhouses.Class, Greenhouses.Quantities);
        r.Service<ITypePreview>(new GreenhousePreview());
        r.Service<IElementPlacement>(new GreenhousePlacement());
        r.Service<IScheduleSource>(new GreenhouseSchedule());
        r.Service<IScheduleSource>(new GreenhouseMemberSchedule());
        r.Catalog("greenhouseTypes", new JsonArray([.. GreenhouseTypes.Builtin.Select(c => (JsonNode)GreenhouseTypes.ToJson(c))]));

        // The library as the project has it: Lapin's types (each "shipped", or "changed" when the project has its own copy) and the project's own.
        r.Query("greenhouseTypes", (q, _) =>
        {
            var own = GreenhouseTypes.Project(q.Model).Select(x => x.Type.Key).ToHashSet();
            return new JsonObject
            {
                ["types"] = new JsonArray([.. GreenhouseTypes.Library(q.Model).Select(c => (JsonNode)GreenhouseTypes.ToJson(c,
                    GreenhouseTypes.Shipped(c.Key) == null ? "project" : own.Contains(c.Key) ? "changed" : "shipped"))]),
                ["source"] = GreenhouseTypes.Source,
            };
        });

        // A greenhouse's values, what it measures and the beds under it (the properties panel).
        r.Query("greenhouse", (q, a) => Greenhouses.Summary(q.Model, Spatial.Require(q.Model, (string?)a["id"], Greenhouses.Class)));

        // A type of the project's library, new or changed (a shipped type's key: the project's copy of it, which its greenhouses then use).
        r.Command("setGreenhouseType", "Greenhouse type", (ctx, a) =>
        {
            var key = SetType(ctx, a["type"] as JsonObject ?? throw new CommandException("Which greenhouse type?"));
            Retitle(ctx, key);
            return new JsonObject { ["key"] = key };
        });

        r.Command("importGreenhouseTypes", "Import greenhouse types", (ctx, a) =>
        {
            var keys = new JsonArray();
            foreach (var n in a["types"] as JsonArray ?? throw new CommandException("Which greenhouse types?"))
            {
                var key = SetType(ctx, n as JsonObject ?? throw new CommandException("A greenhouse type is an object."));
                Retitle(ctx, key);
                keys.Add((JsonNode)key);
            }
            return new JsonObject { ["keys"] = keys };
        });

        // The project's type of this key taken out: a shipped type goes back to Lapin's values; one of the project's own only when no greenhouse is of it.
        r.Command("removeGreenhouseType", "Remove greenhouse type", (ctx, a) =>
        {
            var key = ((string?)a["key"])?.Trim() ?? throw new CommandException("Which greenhouse type?");
            var own = GreenhouseTypes.Project(ctx.Model).Where(x => x.Type.Key == key).ToList();
            if (own.Count == 0) throw new CommandException(GreenhouseTypes.Shipped(key) != null ? "That type is Lapin's own: there is nothing of the project's to remove." : $"There is no greenhouse type „{key}” in the project.");
            if (GreenhouseTypes.Shipped(key) == null)
            {
                var users = ctx.Model.OfClass(Greenhouses.Class).Where(g => g.Str("type") == key).Select(g => g.Name).ToList();
                if (users.Count > 0) throw new CommandException($"Greenhouses are of it ({string.Join(", ", users.Take(5))}): give them another type first.");
            }
            foreach (var (e, _) in own) ctx.Remove(e.Id);
            Retitle(ctx, key);
            return null;
        });

        // A greenhouse: {storeyId?, type?, own?, points: [a, b, side?] | start, angle?, length?, width?, name?} → {id}. Two points along one
        // of its long sides and a third on the side it stands (its width); without the third, the type's width to the right.
        r.Command("addGreenhouse", "Greenhouse", (ctx, a) =>
        {
            var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
            var typeKey = ((string?)a["type"])?.Trim() is { Length: > 0 } tk ? tk : "tunnel-6";
            var type = GreenhouseTypes.Find(ctx.Model, typeKey) ?? throw new CommandException($"There is no greenhouse type „{typeKey}”.");
            var attrs = new JsonObject { ["type"] = typeKey, ["exportAs"] = "IfcElementAssembly" };
            if (a["own"] is JsonObject own) attrs["own"] = own.DeepClone();
            var spec = attrs["own"] is JsonObject o ? GreenhouseTypes.Read(o, type) ?? type : type;
            Place(attrs, a, spec);
            var e = new Entity(ctx.NewId(), Greenhouses.Class, "", attrs, "USERDEFINED");
            spec = Greenhouses.SpecOf(ctx.Model, e);
            attrs["objectType"] = spec.KindLabel;
            var label = spec.Tunnel ? "Polytunnel" : "Greenhouse";
            var n = ctx.Model.OfClass(Greenhouses.Class).Count(x => Greenhouses.SpecOf(ctx.Model, x).Tunnel == spec.Tunnel) + 1;
            e = e.With(name: ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : $"{label} {n}", attrs: attrs);
            Greenhouses.EnsureMaterials(ctx, spec);
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        // Changed in place (its id and its parts' ids kept): {id, type?, own? (null: none), points?, start?, angle?, length?, width?}.
        r.Command("updateGreenhouse", "Change greenhouse", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Greenhouses.Class);
            var attrs = e.CloneAttrs();
            if (((string?)a["type"])?.Trim() is { Length: > 0 } tk)
            {
                if (GreenhouseTypes.Find(ctx.Model, tk) == null) throw new CommandException($"There is no greenhouse type „{tk}”.");
                attrs["type"] = tk;
            }
            if (a.ContainsKey("own"))
            {
                if (a["own"] is JsonObject own) attrs["own"] = own.DeepClone();
                else attrs.Remove("own");
            }
            Place(attrs, a, null);
            var next = e.With(attrs: attrs);
            var spec = Greenhouses.SpecOf(ctx.Model, next);
            attrs["objectType"] = spec.KindLabel;
            Greenhouses.EnsureMaterials(ctx, spec);
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });

        // Beds along the greenhouse, side by side across it with paths between, inside its sides and short of its ends by a path: {id, bed?, path?, edge?, crop?} → {ids}.
        r.Command("fillGreenhouse", "Fill with beds", (ctx, a) =>
        {
            var g = Spatial.Require(ctx.Model, (string?)a["id"], Greenhouses.Class);
            var spec = Greenhouses.SpecOf(ctx.Model, g);
            var p = Greenhouses.PlacementOf(g);
            var bed = Math.Clamp(Json.Number(a["bed"]) ?? 1.2, 0.3, 10);
            var path = Math.Clamp(Json.Number(a["path"]) ?? 0.5, 0.2, 5);
            var edge = Math.Clamp(Json.Number(a["edge"]) ?? (spec.Tunnel ? 0.3 : 0.1), 0, 3);
            var crop = ((string?)a["crop"])?.Trim() is { Length: > 0 } c ? c : "lettuce";
            if (Crops.Find(ctx.Model, crop) == null) throw new CommandException($"There is no crop „{crop}” in the library.");
            var lay = FillLayout(p.Width, p.Length, bed, path, edge);
            if (lay.Count == 0) throw new CommandException("No bed fits: narrow the beds or the paths.");
            var storeyId = Spatial.StoreyOf(ctx.Model, g.Id)?.Id ?? Spatial.Storeys(ctx.Model).First().Id;
            var ids = new JsonArray();
            var number = ctx.Model.OfClass(Beds.Class).Count(x => Beds.KindOf(x) == "bed");
            foreach (var (t0, t1, s0, s1) in lay)
            {
                Vec2[] pts = [p.At(s0, t0), p.At(s1, t0), p.At(s1, t1), p.At(s0, t1)];
                var attrs = new JsonObject
                {
                    ["kind"] = "bed", ["exportAs"] = IfcClass.GeographicElement, ["seed"] = Random.Shared.Next(1, 100000),
                    ["contour"] = Beds.PointsJson(Polygon2.EnsureCcw(pts)), ["angle"] = Math.Round(p.Angle * 180 / Math.PI, 6),
                    ["zones"] = Beds.ZonesArg(ctx.Model, new JsonArray(new JsonObject { ["crop"] = crop })),
                };
                var e = new Entity(ctx.NewId(), Beds.Class, $"Bed {++number}", attrs, Beds.Predefined);
                Beds.LayoutOf(ctx.Model, e);
                ctx.Add(e);
                Spatial.Contain(ctx, storeyId, e.Id);
                ids.Add((JsonNode)e.Id);
            }
            return new JsonObject { ["ids"] = ids };
        });
    }

    /// <summary>
    /// The beds a greenhouse W wide and L long takes (each its band across, t0–t1, and along, s0–s1): as many beds as fit inside its
    /// sides' edge with a path between each two, the room left over split at both sides; along it, short of each end by a path.
    /// </summary>
    public static List<(double T0, double T1, double S0, double S1)> FillLayout(double width, double length, double bed, double path, double edge)
    {
        var inner = width - 2 * edge;
        var n = (int)Math.Floor((inner + path) / (bed + path) + 1e-9);
        var o = new List<(double, double, double, double)>();
        if (n < 1 || length - 2 * path < 0.3) return o;
        var used = n * bed + (n - 1) * path;
        var t = -width / 2 + edge + (inner - used) / 2;
        for (var k = 0; k < n; k++, t += bed + path) o.Add((t, t + bed, path, length - path));
        return o;
    }

    static string SetType(ICommandContext ctx, JsonObject o)
    {
        var key = ((string?)o["key"])?.Trim() is { Length: > 0 } k ? Crops.KeyOf(k) : ((string?)o["name"])?.Trim() is { Length: > 0 } n ? Crops.KeyOf(n) : throw new CommandException("A greenhouse type needs a name.");
        var existing = GreenhouseTypes.Project(ctx.Model).FirstOrDefault(x => x.Type.Key == key);
        var type = GreenhouseTypes.Read(o, existing.Type ?? GreenhouseTypes.Shipped(key)) ?? throw new CommandException("A greenhouse type needs a name.");
        type = type with { Key = key };
        var attrs = GreenhouseTypes.ToJson(type);
        if (existing.Entity != null) ctx.Replace(existing.Entity.With(name: type.Name, attrs: attrs));
        else ctx.Add(new Entity(ctx.NewId(), GreenhouseTypes.Class, type.Name, attrs));
        Greenhouses.EnsureMaterials(ctx, type);
        return key;
    }

    /// <summary>The greenhouses of a type changed say their kind again (IFC's object type), in the same step.</summary>
    static void Retitle(ICommandContext ctx, string key)
    {
        foreach (var g in ctx.Model.OfClass(Greenhouses.Class).Where(x => x.Str("type") == key).ToList())
        {
            var label = Greenhouses.SpecOf(ctx.Model, g).KindLabel;
            if (g.Str("objectType") == label) continue;
            var attrs = g.CloneAttrs();
            attrs["objectType"] = label;
            ctx.Replace(g.With(attrs: attrs));
        }
    }

    /// <summary>
    /// Where a command puts a greenhouse: <c>points</c> (two along a long side, a third on the side it stands; a lean-to's back is the
    /// side drawn), else <c>start</c>, <c>angle</c> (degrees), <c>length</c>, <c>width</c>, each when given. <paramref name="spec"/>: a new
    /// one's type, whose width and length it takes when not drawn.
    /// </summary>
    static void Place(JsonObject attrs, JsonObject a, GreenhouseSpec? spec)
    {
        if (a["points"] is JsonArray)
        {
            var pts = Args.Points(a);
            if (pts.Count < 2) throw new CommandException("A greenhouse is drawn by two points along a side and a third for its width.");
            Vec2 p1 = pts[0], p2 = pts[1];
            if (pts.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y))) throw new CommandException("A point is not a number.");
            var along = p2 - p1;
            if (along.Length < 1) throw new CommandException("A greenhouse is 1 m long at least.");
            var u = along * (1 / along.Length);
            double width;
            if (pts.Count >= 3)
            {
                // The third point's side: the greenhouse stands to the right of the side drawn (turned round when it is on its left).
                var cross = Vec2.Cross(u, pts[2] - p1);
                width = Math.Abs(cross);
                if (cross > 0) { (p1, p2) = (p2, p1); u = u * -1; }
            }
            else width = spec?.Width ?? Json.Number(attrs["width"]) ?? 6;
            if (width < 1) throw new CommandException("A greenhouse is 1 m wide at least.");
            var v = new Vec2(-u.Y, u.X);
            var start = p1 - v * (width / 2);
            attrs["start"] = new JsonArray(Math.Round(start.X, 6), Math.Round(start.Y, 6));
            attrs["angle"] = Degrees(Math.Atan2(u.Y, u.X));
            attrs["length"] = Math.Round(Math.Min(200, along.Length), 6);
            attrs["width"] = Math.Round(Math.Min(30, width), 6);
            return;
        }
        if (a["start"] != null) attrs["start"] = PointJson(Args.Point(a["start"], "start"));
        else if (attrs["start"] == null) attrs["start"] = new JsonArray(0.0, 0.0);
        if (Json.Number(a["angle"]) is { } deg && double.IsFinite(deg)) attrs["angle"] = deg;
        else if (attrs["angle"] == null) attrs["angle"] = 0.0;
        if (Json.Number(a["length"]) is { } len) attrs["length"] = len >= 1 && double.IsFinite(len) ? Math.Min(200, len) : throw new CommandException("A greenhouse is 1 m long at least.");
        else if (attrs["length"] == null) attrs["length"] = spec?.Length ?? 20;
        if (Json.Number(a["width"]) is { } wid) attrs["width"] = wid >= 1 && double.IsFinite(wid) ? Math.Min(30, wid) : throw new CommandException("A greenhouse is 1 m wide at least.");
        else if (attrs["width"] == null) attrs["width"] = spec?.Width ?? 6;
    }

    static JsonArray PointJson(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));

    /// <summary>An angle (radians) in degrees, −180 &lt; a ≤ 180, rounded as a stored angle is.</summary>
    public static double Degrees(double radians)
    {
        var deg = Math.Round(radians * 180 / Math.PI, 6);
        return deg - 360 * Math.Ceiling((deg - 180) / 360);
    }
}

/// <summary>
/// The configurator's preview (decision 529's <c>types.preview</c>): the type being edited, unsaved, stood up by the module's own
/// command in a scratch project (a greenhouse of the type's own size about the origin), cut across its middle looking back to its
/// front end, so the preview is the greenhouse as the model builds it.
/// </summary>
sealed class GreenhousePreview : ITypePreview
{
    public bool Handles(string typeClass) => typeClass == GreenhouseTypes.Class;

    public TypePreviewSample Build(TypePreviewScratch s, JsonObject type, JsonObject sample)
    {
        var key = ((string?)type["key"])?.Trim();
        var basis = GreenhouseTypes.Find(s.Source, key) ?? GreenhouseTypes.OfKind((string?)type["kind"]);
        var spec = GreenhouseTypes.Read((JsonObject)type.DeepClone(), basis) ?? basis;
        var r = s.Run("garden.addGreenhouse", new JsonObject
        {
            ["storeyId"] = s.Storey, ["type"] = basis.Key, ["own"] = GreenhouseTypes.ToJson(spec),
            ["start"] = new JsonArray(0.0, 0.0), ["angle"] = 0.0, ["length"] = spec.Length, ["width"] = spec.Width,
        });
        var id = (string?)r?["id"] ?? throw new CommandException("The greenhouse could not be laid out.");
        var mid = spec.Length / 2;
        var reach = spec.Width / 2 + 1;
        // Across the middle, from its right to its left, looking to its left: back along the length, to the front end.
        return new TypePreviewSample([id], new Vec2(mid, -reach), new Vec2(mid, reach), mid + 1);
    }
}

/// <summary>Moved, turned, mirrored or copied: its first end's middle carried, its direction turned (mirrored: from its other end, so a lean-to keeps its back against what it was against, mirrored).</summary>
sealed class GreenhousePlacement : IElementPlacement
{
    public bool Handles(Entity e) => e.Class == Greenhouses.Class;

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        if (Carried(ctx.Model, e, t) is { } attrs) ctx.Replace(e.With(attrs: attrs));
    }

    public JsonObject? Carried(IModelView m, Entity e, Placement2D t)
    {
        var p = Greenhouses.PlacementOf(e);
        var attrs = e.CloneAttrs();
        Vec2 start; double angle;
        if (t.Mirrored) { start = t.Point(p.At(p.Length, 0)); angle = t.Angle(p.Angle) + Math.PI; }
        else { start = t.Point(p.Start); angle = t.Angle(p.Angle); }
        attrs["start"] = new JsonArray(Math.Round(start.X, 6), Math.Round(start.Y, 6));
        attrs["angle"] = GreenhouseCommands.Degrees(angle);
        return attrs;
    }
}

/// <summary>The greenhouses' schedule: a row each, its type, size, frames, weight, covering, doors and vents, footprint, beds under it and air.</summary>
public sealed class GreenhouseSchedule : IScheduleSource
{
    public string Kind => "greenhouses";
    public string Label => "Greenhouse schedule";

    public ScheduleGrid Grid(IQueryContext q)
    {
        static string N(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = new List<IReadOnlyList<string>>();
        double weight = 0, footprint = 0, beds = 0;
        foreach (var e in q.Model.OfClass(Greenhouses.Class).OrderBy(b => b.Name, StringComparer.CurrentCulture))
        {
            var t = Greenhouses.Measure(q.Model, e);
            var s = t.Spec;
            var under = Greenhouses.BedsUnder(q.Model, e).Sum(b => { try { return Beds.LayoutOf(q.Model, b).Area; } catch (CommandException) { return 0; } });
            var covering = s.Covering == "film" ? $"{N(t.FilmArea, "0.#")} m² film" : $"{t.Panels} panels, {t.Sheets} {(s.Covering == "glass" ? "panes" : "sheets")}";
            rows.Add([e.Name, s.Name, s.KindLabel, N(s.Width), N(s.Length), N(s.Height), t.Frames.ToString(CultureInfo.InvariantCulture), N(t.Weight, "0.#"),
                covering, t.Doors.ToString(CultureInfo.InvariantCulture), (t.RoofVents + t.EndVents).ToString(CultureInfo.InvariantCulture), N(t.Footprint), N(under), N(t.Volume, "0.#")]);
            weight += t.Weight; footprint += t.Footprint; beds += under;
        }
        if (rows.Count > 0) rows.Add(["Total", "", "", "", "", "", "", N(weight, "0.#"), "", "", "", N(footprint), N(beds), ""]);
        return new ScheduleGrid(Label, ["Greenhouse", "Type", "Kind", "Width (m)", "Length (m)", "Height (m)", "Frames", "Members (kg)", "Covering", "Doors", "Vents", "Footprint (m²)", "Beds under cover (m²)", "Air (m³)"], rows);
    }
}

/// <summary>The greenhouses' members: a row per greenhouse, role and profile, with their count, length and weight (indicative), and the totals per profile.</summary>
public sealed class GreenhouseMemberSchedule : IScheduleSource
{
    public string Kind => "greenhouseMembers";
    public string Label => "Greenhouse members";

    public ScheduleGrid Grid(IQueryContext q)
    {
        static string N(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);
        var rows = new List<IReadOnlyList<string>>();
        var byProfile = new SortedDictionary<string, (double Length, double Weight)>(StringComparer.Ordinal);
        foreach (var e in q.Model.OfClass(Greenhouses.Class).OrderBy(b => b.Name, StringComparer.CurrentCulture))
            foreach (var m in Greenhouses.Measure(q.Model, e).Members)
            {
                rows.Add([e.Name, m.Role, m.Profile.Label, m.Count.ToString(CultureInfo.InvariantCulture), N(m.Length), N(m.Profile.MassPerMetre, "0.###"), N(m.Weight, "0.#")]);
                var (l, w) = byProfile.GetValueOrDefault(m.Profile.Label);
                byProfile[m.Profile.Label] = (l + m.Length, w + m.Weight);
            }
        foreach (var (label, (l, w)) in byProfile) rows.Add(["Total", "", label, "", N(l), "", N(w, "0.#")]);
        return new ScheduleGrid(Label, ["Greenhouse", "Members", "Profile", "Count", "Length (m)", "kg/m", "Weight (kg)"], rows);
    }
}
