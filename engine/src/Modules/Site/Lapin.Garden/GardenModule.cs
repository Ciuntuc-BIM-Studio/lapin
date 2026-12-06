using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// Garden and small farm (docs/plan-garden.md, stages G1 and G2a): beds, rows and field plots sown with crops from a library of crops
/// common in Romania, counted and drawn, in plan and in 3D; polytunnels and simple greenhouses over them (<see cref="GreenhouseCommands"/>). Built in since
/// decision 1232 (first made as the extension <c>ro.ciuntucbimstudio.garden</c>, whose projects it opens unchanged: the same module id,
/// classes, commands and attributes); free, experimental and non-commercial. Each command is one undo step; counts, areas and
/// harvest dates are worked out on every ask.
/// </summary>
public sealed class GardenModule : ILapinModule
{
    public const string ModuleId = "garden";
    public string Id => ModuleId;
    public string Name => "Garden";

    public void Register(IModuleRegistry r)
    {
        r.Class(new(Beds.Class, "Garden bed",
        [
            new("rows", "Rows side by side", "number", Min: 1, Max: 100, ShowIf: FieldDescriptor.When("kind", "row")),
            new("raised", "Raised by", "length", Min: 0, Max: 2, ShowIf: FieldDescriptor.When("kind", "!row")),
            new("angle", "Rows' direction (°)", "number", Min: -360, Max: 360, ShowIf: FieldDescriptor.When("kind", "!row")),
            new("planted", "Planting date", "text"),
            new("seed", "Seed", "number", Min: 0, Max: 1e9),
        ], "#6a9a4a")
        {
            // Site content: plans draw a bed by its outline, rows and plants whatever its height (a raised bed on a slope over
            // the plan's cut), site plans by them as the site (ClassDescriptor.PlanBySymbol, decision 1067).
            PlanBySymbol = true,
        });
        r.Class(new(Crops.Class, "Crop", [], "#6a9a4a", Kind: "resource"));
        r.Geometry(Beds.Class, (e, m, s) => Beds.Geometry(e, m, s));
        r.Quantities(Beds.Class, Beds.Quantities);
        r.Service<IScheduleSource>(new GardenSchedule());
        // Polytunnels and greenhouses (stage G2a, decision 1137): their types, drawing, configurator, quantities and schedules.
        GreenhouseCommands.Register(r);
        r.Catalog("crops", new JsonArray([.. Crops.Builtin.Select(c => (JsonNode)Crops.ToJson(c))]));

        // The library as the project has it: the shipped crops (each "shipped", or "changed" when the project has its own copy) and
        // the project's own ("project"), with where the shipped values come from.
        r.Query("crops", (q, _) =>
        {
            var own = Crops.Project(q.Model).Select(x => x.Crop.Key).ToHashSet();
            return new JsonObject
            {
                ["crops"] = new JsonArray([.. Crops.Library(q.Model).Select(c => (JsonNode)Crops.ToJson(c,
                    Crops.Shipped(c.Key) == null ? "project" : own.Contains(c.Key) ? "changed" : "shipped"))]),
                ["source"] = Crops.Source,
            };
        });

        // A bed's zones as they are laid out: crops, spacing, rows, plants, areas and harvest dates (the properties panel).
        r.Query("bed", (q, a) => Beds.Summary(q.Model, Spatial.Require(q.Model, (string?)a["id"], Beds.Class)));

        // The plants of the beds asked for (all without ids), for the realistic view's detailed vegetation: read only.
        r.Query("plantInstances", (q, a) =>
        {
            var ids = (a["ids"] as JsonArray)?.Select(n => (string?)n).OfType<string>().ToHashSet();
            var items = new JsonArray();
            foreach (var e in q.Model.OfClass(Beds.Class))
            {
                if (ids != null && !ids.Contains(e.Id)) continue;
                try { items.Add((JsonNode)Beds.Instances(q.Model, e, q.Services)); } catch (CommandException) { }
            }
            return new JsonObject { ["items"] = items };
        });

        // A bed or plot (an outline: points) or a row (a path: points), with its crop or its zones.
        r.Command("addBed", "Garden bed", (ctx, a) =>
        {
            var kind = (string?)a["kind"] is { } k && Beds.Kinds.Contains(k) ? k : "bed";
            var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
            var attrs = new JsonObject
            {
                ["kind"] = kind, ["exportAs"] = IfcClass.GeographicElement,
                ["seed"] = Json.Number(a["seed"]) ?? Random.Shared.Next(1, 100000),
            };
            if (kind == "row") attrs["path"] = Beds.PointsJson(CheckPath(Args.Points(a)));
            else attrs["contour"] = Beds.PointsJson(CheckOutline(Args.Points(a)));
            attrs["zones"] = Beds.ZonesArg(ctx.Model, a["zones"]) ?? Beds.ZonesArg(ctx.Model, new JsonArray(new JsonObject
            {
                ["crop"] = ((string?)a["crop"])?.Trim() is { Length: > 0 } c ? c : kind switch { "plot" => "maize", "row" => "tomato", _ => "lettuce" },
            }));
            SetOptions(attrs, a);
            var label = kind switch { "plot" => "Plot", "row" => "Row", _ => "Bed" };
            var n = ctx.Model.OfClass(Beds.Class).Count(x => Beds.KindOf(x) == kind) + 1;
            var e = new Entity(ctx.NewId(), Beds.Class, ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : $"{label} {n}", attrs, Beds.Predefined);
            // Checked whole before it goes in: rows that would be too many refuse the command.
            Beds.LayoutOf(ctx.Model, e);
            ctx.Add(e);
            Spatial.Contain(ctx, storeyId, e.Id);
            return new JsonObject { ["id"] = e.Id };
        });

        r.Command("updateBed", "Change garden bed", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Beds.Class);
            var attrs = e.CloneAttrs();
            if (a["points"] != null)
            {
                if (Beds.KindOf(e) == "row") attrs["path"] = Beds.PointsJson(CheckPath(Args.Points(a)));
                else attrs["contour"] = Beds.PointsJson(CheckOutline(Args.Points(a)));
            }
            if (Beds.ZonesArg(ctx.Model, a["zones"]) is { } zones) attrs["zones"] = zones;
            SetOptions(attrs, a);
            var next = e.With(attrs: attrs);
            Beds.LayoutOf(ctx.Model, next);
            ctx.Replace(next);
            return null;
        });

        // A crop of the project's library, new or changed (a shipped crop's key: the project's copy of it, which the beds then use).
        r.Command("setCrop", "Crop", (ctx, a) => new JsonObject { ["key"] = SetCrop(ctx, a["crop"] as JsonObject ?? throw new CommandException("Which crop?")) });

        // Several crops at once (a library file read by the interface): one undo step.
        r.Command("importCrops", "Import crops", (ctx, a) =>
        {
            var keys = new JsonArray();
            foreach (var n in a["crops"] as JsonArray ?? throw new CommandException("Which crops?"))
                keys.Add((JsonNode)SetCrop(ctx, n as JsonObject ?? throw new CommandException("A crop is an object.")));
            return new JsonObject { ["keys"] = keys };
        });

        // The project's crop of this key taken out: a shipped crop goes back to Lapin's values; a crop of the project's own only when no bed uses it.
        r.Command("removeCrop", "Remove crop", (ctx, a) =>
        {
            var key = ((string?)a["key"])?.Trim() ?? throw new CommandException("Which crop?");
            var own = Crops.Project(ctx.Model).Where(x => x.Crop.Key == key).ToList();
            if (own.Count == 0) throw new CommandException(Crops.Shipped(key) != null ? "That crop is Lapin's own: there is nothing of the project's to remove." : $"There is no crop „{key}” in the project.");
            if (Crops.Shipped(key) == null)
            {
                var users = ctx.Model.OfClass(Beds.Class).Where(b => Beds.ZonesOf(b).Any(z => z.Crop == key)).Select(b => b.Name).ToList();
                if (users.Count > 0) throw new CommandException($"Beds grow it ({string.Join(", ", users.Take(5))}): give them another crop first.");
            }
            foreach (var (e, _) in own) ctx.Remove(e.Id);
            return null;
        });
    }

    static string SetCrop(ICommandContext ctx, JsonObject o)
    {
        var key = ((string?)o["key"])?.Trim() is { Length: > 0 } k ? Crops.KeyOf(k) : ((string?)o["name"])?.Trim() is { Length: > 0 } n ? Crops.KeyOf(n) : throw new CommandException("A crop needs a name.");
        var existing = Crops.Project(ctx.Model).FirstOrDefault(x => x.Crop.Key == key);
        var crop = Crops.Read(o, existing.Crop ?? Crops.Shipped(key)) ?? throw new CommandException("A crop needs a name.");
        crop = crop with { Key = key };
        var attrs = Crops.ToJson(crop);
        if (existing.Entity != null) ctx.Replace(existing.Entity.With(name: crop.Name, attrs: attrs));
        else ctx.Add(new Entity(ctx.NewId(), Crops.Class, crop.Name, attrs));
        return key;
    }

    /// <summary>The options a bed takes from a command: the rows' direction (null: along its longest edge), the planting date ("" or null: none), raised, rows, seed.</summary>
    static void SetOptions(JsonObject attrs, JsonObject a)
    {
        if (a.ContainsKey("angle"))
        {
            if (Json.Number(a["angle"]) is { } deg && double.IsFinite(deg)) attrs["angle"] = deg;
            else attrs.Remove("angle");
        }
        if (a.ContainsKey("planted"))
        {
            var s = ((string?)a["planted"])?.Trim();
            if (string.IsNullOrEmpty(s)) attrs.Remove("planted");
            else if (DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) attrs["planted"] = s;
            else throw new CommandException("A planting date is written as year-month-day (2027-05-15).");
        }
        if (Json.Number(a["raised"]) is { } raised) attrs["raised"] = Math.Clamp(raised, 0, 2);
        if (Json.Number(a["rows"]) is { } rows) attrs["rows"] = Math.Clamp(Math.Round(rows), 1, 100);
        if (Json.Number(a["seed"]) is { } seed) attrs["seed"] = Math.Clamp(Math.Round(seed), 0, 1e9);
    }

    /// <summary>An outline that encloses an area, counter-clockwise, its repeated points dropped.</summary>
    public static IReadOnlyList<Vec2> CheckOutline(IReadOnlyList<Vec2> pts)
    {
        var clean = Clean(pts);
        if (clean.Count > 1 && (clean[0] - clean[^1]).Length <= 1e-6) clean.RemoveAt(clean.Count - 1);
        if (clean.Count < 3 || Math.Abs(Polygon2.SignedArea(clean)) < 1e-4) throw new CommandException("A bed needs an outline that encloses an area.");
        if (!Simple(clean)) throw new CommandException("A bed's outline must not cross itself.");
        return Polygon2.EnsureCcw(clean).ToList();
    }

    /// <summary>A row's path: two points apart at least.</summary>
    public static IReadOnlyList<Vec2> CheckPath(IReadOnlyList<Vec2> pts)
    {
        var clean = Clean(pts);
        if (clean.Count < 2) throw new CommandException("A row needs a path of two points at least.");
        return clean;
    }

    static List<Vec2> Clean(IReadOnlyList<Vec2> pts)
    {
        var clean = new List<Vec2>();
        foreach (var p in pts)
        {
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y)) throw new CommandException("A point is not a number.");
            if (clean.Count == 0 || (p - clean[^1]).Length > 1e-6) clean.Add(p);
        }
        return clean;
    }

    /// <summary>Whether no two edges of the outline that are not neighbours cross.</summary>
    static bool Simple(IReadOnlyList<Vec2> p)
    {
        var n = p.Count;
        static double Cross(Vec2 a, Vec2 b, Vec2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
            {
                if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                Vec2 a = p[i], b = p[(i + 1) % n], c = p[j], d = p[(j + 1) % n];
                double d1 = Cross(a, b, c), d2 = Cross(a, b, d), d3 = Cross(c, d, a), d4 = Cross(c, d, b);
                if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return false;
            }
        return true;
    }
}

/// <summary>The garden schedule: a row per bed and crop, with its plants, area, rows' length, planting date and first harvest, and the totals.</summary>
public sealed class GardenSchedule : IScheduleSource
{
    public string Kind => "garden";
    public string Label => "Garden schedule";

    public ScheduleGrid Grid(IQueryContext q)
    {
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var rows = new List<IReadOnlyList<string>>();
        long plants = 0; double area = 0;
        foreach (var e in q.Model.OfClass(Beds.Class).OrderBy(b => b.Name, StringComparer.CurrentCulture))
        {
            Beds.Layout layout;
            try { layout = Beds.LayoutOf(q.Model, e); } catch (CommandException) { continue; }
            foreach (var z in layout.Zones)
            {
                rows.Add([e.Name, z.Crop.Name, z.Crop.Ro, z.Crop.Latin ?? "", z.Crop.Family, z.Plants.ToString(CultureInfo.InvariantCulture), N(z.Area), N(z.Length),
                    e.Str("planted") ?? "", Beds.Harvest(e, z.Crop)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""]);
                plants += z.Plants; area += z.Area;
            }
        }
        if (rows.Count > 0) rows.Add(["Total", "", "", "", "", plants.ToString(CultureInfo.InvariantCulture), N(area), "", "", ""]);
        return new ScheduleGrid(Label, ["Bed", "Crop", "Romanian name", "Latin name", "Family", "Plants", "Area (m²)", "Rows' length (m)", "Planted", "First harvest"], rows);
    }
}
