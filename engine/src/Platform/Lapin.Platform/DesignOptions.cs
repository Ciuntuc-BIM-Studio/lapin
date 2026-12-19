using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>Whether two elements may interact (join, bound rooms, cut, clash); true unless design options keep them apart.</summary>
public interface IElementCoexistence
{
    bool Coexist(IModelView m, Entity a, Entity b);
}

/// <summary>
/// Design Options (forum topic 422, decision 1800, docs/plan-design-options.md):
/// <c>LapinOptionSet</c> entities hold mutually exclusive design alternatives with a primary option;
/// elements carry <c>optionId</c> (omitted = main model); views choose per-set overrides (<c>options: {setId: optionId}</c>)
/// or Automatic (primary).
/// </summary>
public sealed class DesignOptions : IViewElementFilter, IElementCoexistence
{
    public const string Class = "LapinOptionSet";
    public const string OptionKey = "optionId";

    public sealed record OptionEntry(string Id, string Name);

    public static List<OptionEntry> OptionsOf(Entity set)
    {
        var list = new List<OptionEntry>();
        if (set.Attrs["options"] is not JsonArray arr) return list;
        foreach (var n in arr)
            if (n is JsonObject o && (string?)o["id"] is { Length: > 0 } id)
                list.Add(new OptionEntry(id, (string?)o["name"] ?? id));
        return list;
    }

    public static (Entity Set, OptionEntry Option)? FindOption(IModelView m, string? optionId)
    {
        if (string.IsNullOrWhiteSpace(optionId)) return null;
        foreach (var set in m.OfClass(Class))
            foreach (var opt in OptionsOf(set))
                if (opt.Id == optionId) return (set, opt);
        return null;
    }

    public bool Coexist(IModelView m, Entity a, Entity b)
    {
        var oa = a.Str(OptionKey);
        var ob = b.Str(OptionKey);
        if (string.IsNullOrWhiteSpace(oa) || string.IsNullOrWhiteSpace(ob) || oa == ob) return true;
        var fa = FindOption(m, oa);
        var fb = FindOption(m, ob);
        if (fa == null || fb == null) return true;
        return fa.Value.Set.Id != fb.Value.Set.Id;
    }

    public (bool Hide, string? Color)? For(IModelView m, Entity view, Entity element)
    {
        var optId = element.Str(OptionKey);
        if (string.IsNullOrWhiteSpace(optId)) return null;
        if (FindOption(m, optId) is not var (set, _)) return null;
        var chosen = (view.Attrs["options"] as JsonObject)?[set.Id] is JsonValue jv && jv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s)
            ? s
            : set.Str("primary");
        return optId == chosen ? null : (true, null);
    }

    public static void Register(IModuleRegistry r)
    {
        var svc = new DesignOptions();
        r.Service<IViewElementFilter>(svc);
        r.Service<IElementCoexistence>(svc);

        r.Command("options.createSet", "Create design option set", (ctx, a) =>
        {
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) name = $"Option Set {ctx.Model.OfClass(Class).Count() + 1}";
            var names = a["options"] is JsonArray arr && arr.Count > 0
                ? arr.Select(x => (string?)x).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).ToList()
                : ["Option 1", "Option 2"];
            if (names.Count == 0) names = ["Option 1", "Option 2"];

            var opts = new JsonArray();
            string? primaryId = null;
            foreach (var n in names)
            {
                var oid = ctx.NewId();
                primaryId ??= oid;
                opts.Add((JsonNode)new JsonObject { ["id"] = oid, ["name"] = n });
            }
            var set = new Entity(ctx.NewId(), Class, name, new JsonObject
            {
                ["options"] = opts,
                ["primary"] = primaryId,
            });
            ctx.Add(set);
            return new JsonObject { ["id"] = set.Id, ["primary"] = primaryId, ["options"] = opts.DeepClone() };
        });

        r.Command("options.addOption", "Add design option", (ctx, a) =>
        {
            var setId = (string?)a["setId"] ?? throw new CommandException("options.addOption needs setId.");
            var set = ctx.Model.Get(setId) is { Class: Class } s ? s : throw new CommandException("Option set not found.");
            var name = ((string?)a["name"])?.Trim();
            var existing = OptionsOf(set);
            if (string.IsNullOrEmpty(name)) name = $"Option {existing.Count + 1}";
            var oid = ctx.NewId();
            var attrs = set.CloneAttrs();
            var arr = attrs["options"] as JsonArray ?? new JsonArray();
            arr.Add((JsonNode)new JsonObject { ["id"] = oid, ["name"] = name });
            attrs["options"] = arr;
            ctx.Replace(set.With(attrs: attrs));
            return new JsonObject { ["setId"] = setId, ["optionId"] = oid, ["name"] = name };
        });

        r.Command("options.setPrimary", "Set primary design option", (ctx, a) =>
        {
            var setId = (string?)a["setId"] ?? throw new CommandException("options.setPrimary needs setId.");
            var optionId = (string?)a["optionId"] ?? throw new CommandException("options.setPrimary needs optionId.");
            var set = ctx.Model.Get(setId) is { Class: Class } s ? s : throw new CommandException("Option set not found.");
            if (!OptionsOf(set).Any(o => o.Id == optionId)) throw new CommandException("Option not found in this set.");
            var attrs = set.CloneAttrs();
            attrs["primary"] = optionId;
            ctx.Replace(set.With(attrs: attrs));
            return new JsonObject { ["setId"] = setId, ["primary"] = optionId };
        });

        r.Command("options.assign", "Assign elements to design option", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("options.assign needs element ids.");
            var optionId = (string?)a["optionId"];
            if (!string.IsNullOrWhiteSpace(optionId) && FindOption(ctx.Model, optionId) == null)
                throw new CommandException("Design option not found.");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException($"Element {id} not found.");
                var attrs = e.CloneAttrs();
                if (string.IsNullOrWhiteSpace(optionId)) attrs.Remove(OptionKey);
                else attrs[OptionKey] = optionId;
                ctx.Replace(e.With(attrs: attrs));
            }
            return new JsonObject { ["count"] = ids.Count, ["optionId"] = optionId };
        });

        r.Command("options.setViewOption", "Set view design option", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? throw new CommandException("options.setViewOption needs viewId.");
            var setId = (string?)a["setId"] ?? throw new CommandException("options.setViewOption needs setId.");
            var optionId = (string?)a["optionId"];
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("View not found.");
            var set = ctx.Model.Get(setId) is { Class: Class } s ? s : throw new CommandException("Option set not found.");
            if (!string.IsNullOrWhiteSpace(optionId) && !OptionsOf(set).Any(o => o.Id == optionId))
                throw new CommandException("Option not found in this set.");
            var savedId = Views.OwnView(ctx, view, attrs =>
            {
                var map = attrs["options"] as JsonObject ?? new JsonObject();
                if (string.IsNullOrWhiteSpace(optionId)) map.Remove(setId);
                else map[setId] = optionId;
                if (map.Count == 0) attrs.Remove("options");
                else attrs["options"] = map;
            });
            return new JsonObject { ["viewId"] = savedId, ["setId"] = setId, ["optionId"] = optionId };
        });

        r.Command("options.accept", "Accept design option", (ctx, a) =>
        {
            var setId = (string?)a["setId"] ?? throw new CommandException("options.accept needs setId.");
            var set = ctx.Model.Get(setId) is { Class: Class } s ? s : throw new CommandException("Option set not found.");
            var chosenId = (string?)a["optionId"] ?? set.Str("primary") ?? throw new CommandException("No primary option to accept.");
            var allOpts = OptionsOf(set).Select(o => o.Id).ToHashSet();
            if (!allOpts.Contains(chosenId)) throw new CommandException("Option not found in this set.");

            var promoted = 0;
            var removed = 0;
            foreach (var e in ctx.Model.Entities.ToList())
            {
                var oid = e.Str(OptionKey);
                if (oid == null || !allOpts.Contains(oid)) continue;
                if (oid == chosenId)
                {
                    var ea = e.CloneAttrs();
                    ea.Remove(OptionKey);
                    ctx.Replace(e.With(attrs: ea));
                    promoted++;
                }
                else
                {
                    ctx.Remove(e.Id);
                    removed++;
                }
            }
            // Clear view overrides referencing this set.
            foreach (var v in ctx.Model.OfClass(Views.Class).ToList())
            {
                if (v.Attrs["options"] is JsonObject map && map.ContainsKey(setId))
                {
                    var va = v.CloneAttrs();
                    var m2 = (JsonObject)va["options"]!;
                    m2.Remove(setId);
                    if (m2.Count == 0) va.Remove("options");
                    ctx.Replace(v.With(attrs: va));
                }
            }
            ctx.Remove(setId);
            return new JsonObject { ["promoted"] = promoted, ["removed"] = removed };
        });

        r.Query("options.compare", (q, a) =>
        {
            var setId = (string?)a["setId"] ?? throw new CommandException("options.compare needs setId.");
            var set = q.Model.Get(setId) is { Class: Class } s ? s : throw new CommandException("Option set not found.");
            var arr = new JsonArray();
            foreach (var opt in OptionsOf(set))
            {
                var elems = q.Model.Entities.Where(e => e.Str(OptionKey) == opt.Id).ToList();
                var byClass = new JsonObject();
                foreach (var grp in elems.GroupBy(e => e.Class)) byClass[grp.Key] = grp.Count();
                arr.Add((JsonNode)new JsonObject
                {
                    ["optionId"] = opt.Id,
                    ["name"] = opt.Name,
                    ["primary"] = set.Str("primary") == opt.Id,
                    ["count"] = elems.Count,
                    ["byClass"] = byClass,
                });
            }
            return new JsonObject { ["setId"] = setId, ["name"] = set.Name, ["options"] = arr };
        });

        r.Query("options.list", (q, _) =>
        {
            var arr = new JsonArray();
            foreach (var set in q.Model.OfClass(Class))
            {
                arr.Add((JsonNode)new JsonObject
                {
                    ["id"] = set.Id,
                    ["name"] = set.Name,
                    ["primary"] = set.Str("primary"),
                    ["options"] = set.Attrs["options"]?.DeepClone() ?? new JsonArray(),
                });
            }
            return new JsonObject { ["sets"] = arr };
        });

        // Section Box precision & workflow (in-app report #335): exact numeric bounds with snap step & fit to selection.
        r.Command("view.setSectionBoxBounds", "Set section box bounds", (ctx, a) =>
        {
            var viewId = (string?)a["viewId"] ?? GraphicsSets.View3d;
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("View not found.");
            var p0 = Args.TryPoint3(a["min"]) ?? throw new CommandException("view.setSectionBoxBounds needs min: [x, y, z].");
            var p1 = Args.TryPoint3(a["max"]) ?? throw new CommandException("view.setSectionBoxBounds needs max: [x, y, z].");
            var pad = Json.Number(a["padding"]) ?? 0.0;
            var step = Json.Number(a["snapStep"]) ?? 0.0;
            static double Snap(double v, double s) => s > 1e-6 ? Math.Round(v / s) * s : v;
            var min = new Vec3(Snap(Math.Min(p0.X, p1.X) - pad, step), Snap(Math.Min(p0.Y, p1.Y) - pad, step), Snap(Math.Min(p0.Z, p1.Z) - pad, step));
            var max = new Vec3(Snap(Math.Max(p0.X, p1.X) + pad, step), Snap(Math.Max(p0.Y, p1.Y) + pad, step), Snap(Math.Max(p0.Z, p1.Z) + pad, step));
            var boxJson = new JsonObject
            {
                ["on"] = true,
                ["min"] = new JsonArray(Math.Round(min.X, 6), Math.Round(min.Y, 6), Math.Round(min.Z, 6)),
                ["max"] = new JsonArray(Math.Round(max.X, 6), Math.Round(max.Y, 6), Math.Round(max.Z, 6)),
            };
            var savedId = Views.OwnView(ctx, view, attrs => attrs["sectionBox"] = boxJson);
            return new JsonObject { ["viewId"] = savedId, ["sectionBox"] = boxJson.DeepClone() };
        });

        r.Command("view.fitSectionBox", "Fit section box to selection", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("view.fitSectionBox needs element ids.");
            var viewId = (string?)a["viewId"] ?? GraphicsSets.View3d;
            var view = Views.Find(ctx.Model, viewId) ?? throw new CommandException("View not found.");
            var pad = Json.Number(a["padding"]) ?? 0.5;
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
            foreach (var id in ids)
            {
                var geo = ctx.Query.Geometry(id);
                if (geo == null) continue;
                var b = Measure.Bounds(geo.Parts.Select(p => p.Solid));
                if (b == null) continue;
                if (b.Value.Min.X < minX) minX = b.Value.Min.X;
                if (b.Value.Min.Y < minY) minY = b.Value.Min.Y;
                if (b.Value.Min.Z < minZ) minZ = b.Value.Min.Z;
                if (b.Value.Max.X > maxX) maxX = b.Value.Max.X;
                if (b.Value.Max.Y > maxY) maxY = b.Value.Max.Y;
                if (b.Value.Max.Z > maxZ) maxZ = b.Value.Max.Z;
            }
            if (!double.IsFinite(minX)) throw new CommandException("Selected elements have no 3D geometry.");
            var boxJson = new JsonObject
            {
                ["on"] = true,
                ["min"] = new JsonArray(Math.Round(minX - pad, 6), Math.Round(minY - pad, 6), Math.Round(minZ - pad, 6)),
                ["max"] = new JsonArray(Math.Round(maxX + pad, 6), Math.Round(maxY + pad, 6), Math.Round(maxZ + pad, 6)),
            };
            var savedId = Views.OwnView(ctx, view, attrs => attrs["sectionBox"] = boxJson);
            return new JsonObject { ["viewId"] = savedId, ["sectionBox"] = boxJson.DeepClone() };
        });
    }
}
