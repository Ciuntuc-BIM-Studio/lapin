using System.Text.Json.Nodes;
using Lapin.Drawing.Export;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// DXF export profiles and layer maps (forum topic 361, docs/plan-dxf-interop.md, decisions 1510–1514): Lapin's built-in ones
/// (<see cref="DxfLayers.BuiltIn"/>) and the project's own (<c>dxfLayerMaps</c>, <c>dxfProfiles</c> on the project, an id of its
/// own replacing a built-in one of that id), what a profile asks of the drawing (pens kept apart by class or element, the
/// materials' hatches kept as HATCH) and of the writer (the map, the colour mode, what goes in, each element's XDATA).
/// Without a profile, or with <c>classic</c>, a DXF is written exactly as before.
/// </summary>
public static class DxfExports
{
    public const string MapsKey = "dxfLayerMaps", ProfilesKey = "dxfProfiles";

    sealed record Asked(Pens.SourceLevel Sources, bool NativeHatches, bool Blocks);
    static readonly AsyncLocal<Asked?> Current = new();

    sealed class Restore(Asked? was) : IDisposable { public void Dispose() => Current.Value = was; }

    /// <summary>While the scope lasts, the views drawn (<see cref="Views.Render"/>) keep their pens apart as <paramref name="profile"/> needs.</summary>
    public static IDisposable Scope(DxfProfile? profile)
    {
        var was = Current.Value;
        var map = profile?.Layers;
        Current.Value = profile == null ? null
            : new Asked(profile.XData || profile.Blocks.Count > 0 ? Pens.SourceLevel.Element : map is "classic" && profile.Content == "all" ? Pens.SourceLevel.None : Pens.SourceLevel.Class,
                profile.NativeHatches, profile.Blocks.Count > 0);
        return new Restore(was);
    }

    /// <summary>
    /// While the scope lasts, the views drawn keep their hatches and solid fills as hatches (decision 1511), their pens by style alone:
    /// a drawing written out as drafting (a clip's, forum topic 619), not a DXF.
    /// </summary>
    public static IDisposable HatchesScope()
    {
        var was = Current.Value;
        Current.Value = new Asked(Pens.SourceLevel.None, true, false);
        return new Restore(was);
    }

    /// <summary>Whether the DXF write in progress keeps hatches as HATCH (decision 1511): the materials' in <see cref="Pens.Of"/>, and the
    /// surface, floor, finish and hardscape hatches the views' own code lays (decision 1521). False outside a DXF write: the screen, PDF and classic DXF.</summary>
    public static bool NativeHatches => Current.Value?.NativeHatches == true;

    /// <summary>
    /// A hatch laid by a view's own code kept for DXF as one HATCH when the write asks for it (decision 1521): its pattern as laid,
    /// its loops (each checked: <see cref="HatchBoundary.Valid"/>) and the strokes drawn; a solid fill without a pattern. Nothing
    /// otherwise: the strokes are written as lines, as always.
    /// </summary>
    public static PenHatch? Native(Lapin.Drawing.Hatch.HatchPattern? pattern, Lapin.Drawing.Hatch.HatchOptions? laid, IReadOnlyList<IReadOnlyList<Lapin.Geometry.Vec2>> loops,
        IReadOnlyList<(Lapin.Geometry.Vec2 A, Lapin.Geometry.Vec2 B)> strokes)
    {
        if (!NativeHatches || loops.Count == 0 || !loops.All(l => Lapin.Drawing.Hatch.HatchBoundary.Valid(l))) return null;
        var boundary = PenHatch.Straight(loops);
        if (pattern == null || laid == null) return PenHatch.Filled(boundary, loops);
        return strokes.Count > 0 ? PenHatch.Laid(pattern, laid, boundary, strokes) : null;
    }

    /// <summary>A view's pen options as the DXF write in progress asks (none: as they are).</summary>
    /// <remarks>A plan's elements carry their insertion frames when the profile writes blocks (decision 1515); an element whose IFC
    /// class the user chose (IfcReclass) is filed by that class, as the IFC export writes it.</remarks>
    public static Pens.Options Apply(IQueryContext q, string kind, Pens.Options o) => Current.Value is { } a
        ? o with { Sources = a.Sources, NativeHatches = a.NativeHatches, Frames = a.Blocks && kind == "plan" ? FramesOf(q.Model, q.Services) : null, ClassOf = ChosenClassOf(q.Model) }
        : o;

    /// <summary>The class chosen for each element or its type (<see cref="IfcReclass.ChosenClass"/>), asked once per element; null: none chosen.</summary>
    public static Func<string, string?> ChosenClassOf(IModelView m)
    {
        var cache = new System.Collections.Concurrent.ConcurrentDictionary<string, string?>();
        return id => cache.GetOrAdd(id, k => m.Get(k) is { } e ? IfcReclass.ChosenClass(m, e) : null);
    }

    /// <summary>
    /// Each element's insertion frame in plan (decision 1515): a module's (<see cref="IPlanInsertions"/>: a door's or window's
    /// opening on its wall's axis, turned by its hand and side), else one placed by a point and a rotation (<c>at</c>,
    /// <c>rotation</c>: furniture, columns); null: none, the element stays loose. Asked once per element.
    /// </summary>
    public static Func<string, PenFrame?> FramesOf(IModelView m, IServices services)
    {
        var cache = new Dictionary<string, PenFrame?>();
        var modules = services.All<IPlanInsertions>();
        return id =>
        {
            if (cache.TryGetValue(id, out var hit)) return hit;
            PenFrame? f = null;
            if (m.Get(id) is { } e)
            {
                foreach (var s in modules)
                    if (s.FrameOf(m, e) is { } x) { f = new PenFrame(x.At, x.X, x.Y); break; }
                if (f == null && Args.TryPoint(e.Attrs["at"]) is { } at)
                {
                    var r = e.Num("rotation") * Math.PI / 180;
                    var dx = new Lapin.Geometry.Vec2(Math.Cos(r), Math.Sin(r));
                    f = new PenFrame(at, dx, dx.Perp);
                }
            }
            return cache[id] = f;
        };
    }

    static Entity? Project(IModelView m) => Spatial.Project(m);

    /// <summary>The layer maps: Lapin's, then the project's (one of a built-in's id replaces it).</summary>
    public static List<DxfLayerMap> Maps(IModelView m)
    {
        var own = (Project(m)?.Attrs[MapsKey] as JsonArray ?? []).OfType<JsonObject>().Select(DxfLayers.MapFrom).Where(x => x.Id.Length > 0).ToList();
        return [.. DxfLayers.BuiltIn().Maps.Where(b => own.All(o => o.Id != b.Id)), .. own];
    }

    /// <summary>The profiles: Lapin's, then the project's (one of a built-in's id replaces it).</summary>
    public static List<DxfProfile> Profiles(IModelView m)
    {
        var own = (Project(m)?.Attrs[ProfilesKey] as JsonArray ?? []).OfType<JsonObject>().Select(DxfLayers.ProfileFrom).Where(x => x.Id.Length > 0).ToList();
        return [.. DxfLayers.BuiltIn().Profiles.Where(b => own.All(o => o.Id != b.Id)), .. own];
    }

    /// <summary>A profile by its id (null or empty: none, the classic DXF) and its layer map.</summary>
    public static (DxfProfile Profile, DxfLayerMap Map)? Find(IModelView m, string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var p = Profiles(m).FirstOrDefault(x => x.Id == id) ?? throw new CommandException($"There is no DXF export profile \"{id}\" (Manage → DXF export profiles lists them).");
        var map = Maps(m).FirstOrDefault(x => x.Id == p.Layers) ?? throw new CommandException($"The DXF profile \"{p.Name}\" names a layer map \"{p.Layers}\" the project does not have.");
        return (p, map);
    }

    /// <summary>
    /// The writer's options for a profile: its map, colour mode and content, and, when it asks for XDATA, each element's: <c>v=1</c>,
    /// <c>class</c>, <c>guid</c> (its id, the GlobalId), <c>name</c>, <c>type</c> and <c>typeId</c> when it has a type.
    /// </summary>
    public static DxfExportOptions Options(IModelView m, DxfProfile p, DxfLayerMap map, IServices? services = null)
    {
        Func<string, IReadOnlyList<string>?>? xdata = null;
        if (p.XData)
        {
            var cache = new Dictionary<string, IReadOnlyList<string>?>();
            xdata = id =>
            {
                if (cache.TryGetValue(id, out var hit)) return hit;
                List<string>? o = null;
                if (m.Get(id) is { } e)
                {
                    o = ["v=1", $"class={e.Class}", $"guid={e.Id}"];
                    if (e.Name.Length > 0) o.Add($"name={e.Name}");
                    if (Types.Of(m, e) is { } t) { o.Add($"type={t.Name}"); o.Add($"typeId={t.Id}"); }
                }
                return cache[id] = o;
            };
        }
        return new DxfExportOptions(map, p.Colors, p.Content, xdata)
        {
            Blocks = p.Blocks.ToHashSet(StringComparer.OrdinalIgnoreCase),
            BlockName = id => m.Get(id) is { } e ? BlockName(m, services, e) : null,
            BlockAttributes = id => m.Get(id) is { } e ? BlockAttributes(m, e) : [],
            MaterialOf = id => m.Get(id) is { } mat ? (mat.Name, mat.Str("category")) : null,
            Groups = p.Groups,
            NativeDimensions = p.NativeDimensions,
            GroupDescription = id => m.Get(id) is { } e ? $"{(e.Name.Length > 0 ? e.Name : e.Class)} ({e.Id})" : null,
        };
    }

    /// <summary>
    /// A block's name before its variants are told apart (decision 1515): a door's or window's type and its width × height in mm
    /// (<c>Door_900x2100</c>), else the element's type's name, else its class.
    /// </summary>
    public static string BlockName(IModelView m, IServices? services, Entity e)
    {
        var type = Types.Of(m, e);
        var name = type?.Name is { Length: > 0 } tn ? tn : e.Class.StartsWith("Ifc", StringComparison.Ordinal) ? e.Class[3..] : e.Class;
        foreach (var s in services?.All<IPlanInsertions>() ?? [])
            if (s.SizeOf(m, e) is { } size) return $"{name}_{Math.Round(size.Width * 1000)}x{Math.Round(size.Height * 1000)}";
        return name;
    }

    /// <summary>What each INSERT says of its element (decision 1515): its mark (its own, else its rule's) and its type's name, as attributes.</summary>
    public static IReadOnlyList<(string Tag, string Value)> BlockAttributes(IModelView m, Entity e)
    {
        var o = new List<(string, string)>();
        if (TagText.Mark(m, e) is { Length: > 0 } mark) o.Add(("MARK", mark));
        if (Types.Of(m, e)?.Name is { Length: > 0 } t) o.Add(("TYPE", t));
        return o;
    }

    /// <summary>The header comment's words for a profile (so an import can tell which profile and map wrote the file).</summary>
    public static string Comment(DxfProfile p, DxfLayerMap map) => $" · profile {p.Name} ({p.Id}) · layers {map.Name} ({map.Id})";

    public static void Register(IModuleRegistry r)
    {
        // The profiles and maps an export can take: Lapin's and the project's, each said whether it is Lapin's (built in) and indicative.
        r.Query("export.dxfProfiles", (q, _) =>
        {
            var builtIn = DxfLayers.BuiltIn();
            var own = new HashSet<string>((Project(q.Model)?.Attrs[ProfilesKey] as JsonArray ?? []).OfType<JsonObject>().Select(o => (string?)o["id"] ?? ""));
            var ownMaps = new HashSet<string>((Project(q.Model)?.Attrs[MapsKey] as JsonArray ?? []).OfType<JsonObject>().Select(o => (string?)o["id"] ?? ""));
            return new JsonObject
            {
                ["profiles"] = new JsonArray(Profiles(q.Model).Select(p => { var o = DxfLayers.ToJson(p); o["builtIn"] = !own.Contains(p.Id); return (JsonNode)o; }).ToArray()),
                ["maps"] = new JsonArray(Maps(q.Model).Select(x => { var o = DxfLayers.ToJson(x); o["builtIn"] = !ownMaps.Contains(x.Id); return (JsonNode)o; }).ToArray()),
                ["conditions"] = new JsonArray(DxfLayers.Conditions.Select(c => (JsonNode)c).ToArray()),
            };
        });

        // The project's own maps and profiles, each set whole (`map` or `profile`: its JSON, replacing one of its id) or removed
        // (`removeMap`, `removeProfile`: an id); a map is checked first (ISO 13567 fields, conditions), refused with its rows named. One undo step.
        r.Command("view.dxfStandards", "DXF export profiles", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            var maps = attrs[MapsKey] as JsonArray ?? [];
            var profiles = attrs[ProfilesKey] as JsonArray ?? [];
            static void Put(JsonArray list, JsonObject item, string id)
            {
                var at = list.Select((x, i) => ((string?)x?["id"], i)).FirstOrDefault(t => t.Item1 == id, (null, -1)).Item2;
                if (at >= 0) list[at] = item; else list.Add((JsonNode)item);
            }
            static void Drop(JsonArray list, string id)
            {
                foreach (var x in list.Where(x => (string?)x?["id"] == id).ToList()) list.Remove(x);
            }
            if (a["map"] is JsonObject mo)
            {
                var map = DxfLayers.MapFrom(mo);
                if (map.Id is "" or "classic") throw new CommandException("A layer map needs an id of its own (not classic).");
                if (DxfLayers.Check(map) is { Count: > 0 } wrong) throw new CommandException("The layer map has problems: " + string.Join(" ", wrong));
                Put(maps, DxfLayers.ToJson(map), map.Id);
            }
            if (a["profile"] is JsonObject po)
            {
                var p = DxfLayers.ProfileFrom(po);
                if (p.Id.Length == 0) throw new CommandException("A profile needs an id.");
                var known = DxfLayers.BuiltIn().Maps.Select(x => x.Id).Concat(maps.Select(x => (string?)x?["id"] ?? ""));
                if (!known.Contains(p.Layers)) throw new CommandException($"There is no layer map \"{p.Layers}\".");
                Put(profiles, DxfLayers.ToJson(p), p.Id);
            }
            if ((string?)a["removeMap"] is { } rm)
            {
                if (profiles.Any(x => (string?)x?["layers"] == rm) && DxfLayers.BuiltIn().Maps.All(x => x.Id != rm))
                    throw new CommandException($"A profile still uses the layer map \"{rm}\".");
                Drop(maps, rm);
            }
            if ((string?)a["removeProfile"] is { } rp) Drop(profiles, rp);
            if (maps.Count > 0) attrs[MapsKey] = maps.DeepClone(); else attrs.Remove(MapsKey);
            if (profiles.Count > 0) attrs[ProfilesKey] = profiles.DeepClone(); else attrs.Remove(ProfilesKey);
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });
    }
}

/// <summary>
/// Where a module's elements are inserted in plan, for DXF blocks (decision 1515): the insertion point and the element's axes
/// (X along, Y across; a left-handed pair for a mirrored one), in model metres; and a size for the block's name (a door's width
/// and height). Null: not one of its elements.
/// </summary>
public interface IPlanInsertions
{
    (Lapin.Geometry.Vec2 At, Lapin.Geometry.Vec2 X, Lapin.Geometry.Vec2 Y)? FrameOf(IModelView m, Entity e);
    (double Width, double Height)? SizeOf(IModelView m, Entity e) => null;
}
