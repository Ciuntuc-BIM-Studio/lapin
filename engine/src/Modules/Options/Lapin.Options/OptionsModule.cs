using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Options;

/// <summary>
/// Design options (docs/plan-design-options.md, decision 1800; stages O1–O3, decisions 4020–4029): option sets (each an entity
/// of class <see cref="DesignOptions.SetClass"/>: its options in order and its primary), each element's option (its
/// <see cref="DesignOptions.Key"/>; a door or window follows its wall's), each view's choice per set (Automatic: the primary,
/// or the option being edited), and the active option new elements go into. Views leave out the options they do not show
/// (<see cref="IViewElementFilter"/>), the IFC export writes the primary options only (<see cref="IIfcExportFilter.SkipsElement"/>),
/// and the platform keeps two options of one set apart (joins, room bounds, clash: <see cref="DesignOptions.Coexist(IModelView, Entity, Entity)"/>).
/// Every command is one undo step and keeps the GlobalIds of what it moves.
/// </summary>
public sealed class OptionsModule : ILapinModule, IViewElementFilter, IIfcExportFilter, IElementCoexistence, ICommandFollowUp
{
    /// <summary>What Properties says hides an element when this filter does (audit P18).</summary>
    string IViewElementFilter.Why => "design-option";

    public string Id => "options";
    public string Name => "Design options";

    public (bool Hide, string? Color)? For(IModelView m, Entity view, Entity e) =>
        DesignOptions.Any(m) && DesignOptions.HiddenIn(m, view, e) ? (true, null) : null;

    public bool SkipsElement(IModelView model, Entity element) => DesignOptions.Any(model) && !DesignOptions.InPrimary(model, element);

    public bool Coexist(IModelView m, Entity a, Entity b) => DesignOptions.Coexist(m, a, b);

    static Entity SetEntity(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: DesignOptions.SetClass } s ? s : throw new CommandException("There is no such option set.");

    static (Entity Set, DesignOptionSet Read) SetOfOption(IModelView m, string? optionId) =>
        DesignOptions.SetOf(m, optionId) is { } set ? (m.Get(set.Id)!, set) : throw new CommandException("There is no such design option.");

    static JsonArray OptionsJson(IEnumerable<DesignOption> options) =>
        new(options.Select(o => (JsonNode)new JsonObject { ["id"] = o.Id, ["name"] = o.Name }).ToArray());

    static void WriteSet(ICommandContext ctx, Entity set, IReadOnlyList<DesignOption> options, string? primary, string? name = null)
    {
        var attrs = set.CloneAttrs();
        attrs["options"] = OptionsJson(options);
        if (primary != null) attrs["primary"] = primary; else attrs.Remove("primary");
        ctx.Replace(set.With(name: name ?? set.Name, attrs: attrs));
    }

    static string NameOr(JsonNode? n, string fallback) => ((string?)n)?.Trim() is { Length: > 0 } s ? s : fallback;

    /// <summary>A name not yet taken among <paramref name="taken"/>: "Option 3".</summary>
    static string NextName(string stem, IEnumerable<string> taken)
    {
        var used = taken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++) if (!used.Contains($"{stem} {i}")) return $"{stem} {i}";
    }

    /// <summary>The ids asked for with what goes with them: a group's members, what is attached to them (a Studio void).</summary>
    static List<string> Expanded(ICommandContext ctx, IEnumerable<string> ids)
    {
        var (elements, _) = Groups.Expand(ctx.Model, ids);
        var o = elements.ToList();
        var carried = o.ToHashSet();
        foreach (var x in ctx.Services.All<IAttachedElements>()) foreach (var id in x.Attached(ctx.Model, carried)) if (carried.Add(id)) o.Add(id);
        return o;
    }

    /// <summary>
    /// Elements put in an option (null: the main model), keeping their GlobalIds. A door, a window or an opening in a wall of an
    /// option is in that option with its wall: refused anywhere else; one in a main-model wall may be in any option (a new door
    /// in an existing wall). The joins between elements that no longer meet go. How many changed.
    /// </summary>
    public static int Assign(ICommandContext ctx, IEnumerable<string> asked, string? optionId)
    {
        var m = ctx.Model;
        if (optionId != null && DesignOptions.SetOf(m, optionId) == null) throw new CommandException("There is no such design option.");
        var ids = Expanded(ctx, asked).Where(id => m.Get(id) is { } e && DesignOptions.May(m, e)).ToList();
        if (ids.Count == 0) throw new CommandException("Only what stands on a storey can be in a design option: walls, floors, doors, rooms, furniture, solids.");
        var target = ids.ToHashSet();
        // A wall's openings and what fills them go with it, unless they are given an option of their own here.
        foreach (var id in ids.ToList())
            foreach (var opening in m.RelatedOf(id, IfcClass.RelVoidsElement).Where(o => o.Class == IfcClass.OpeningElement))
            {
                if (target.Add(opening.Id)) ids.Add(opening.Id);
                foreach (var filler in m.RelatedOf(opening.Id, IfcClass.RelFillsElement)) if (target.Add(filler.Id)) ids.Add(filler.Id);
            }
        string? HostNow(Entity host) => target.Contains(host.Id) ? optionId : DesignOptions.Own(host);
        var changed = 0;
        foreach (var id in ids)
        {
            var e = m.Get(id)!;
            string? own = optionId;
            if (Spatial.HostOf(m, e) is { } host && host.Id != e.Id)
            {
                var hostOption = HostNow(host);
                if (hostOption != null && hostOption != optionId)
                    throw new CommandException($"„{e.Name}” is in „{host.Name}”, which is in a design option: it stays in that option with its wall.");
                // In its wall's option: it follows the wall, nothing of its own.
                if (hostOption != null) own = null;
            }
            if (DesignOptions.Own(e) == own) continue;
            var attrs = e.CloneAttrs();
            if (own != null) attrs[DesignOptions.Key] = own; else attrs.Remove(DesignOptions.Key);
            ctx.Replace(e.With(attrs: attrs));
            changed++;
        }
        Unjoin(ctx, ids);
        return changed;
    }

    /// <summary>The joins of <paramref name="ids"/> with elements they no longer meet (two options of one set) go, and what they joined is worked out again.</summary>
    static void Unjoin(ICommandContext ctx, IEnumerable<string> ids)
    {
        var m = ctx.Model;
        var gone = new List<Relation>();
        foreach (var id in ids)
            if (m.Get(id) is { } e)
                foreach (var r in Joins.Of(m, id))
                    if (m.Get(Joins.Other(r, id)) is { } other && !DesignOptions.Coexist(m, e, other) && gone.All(g => g.Id != r.Id)) gone.Add(r);
        if (gone.Count == 0) return;
        foreach (var r in gone) ctx.RemoveRelation(r.Id);
        if (ctx.Services.Get<IPathElements>() is { } paths) Joins.Refresh(ctx, paths, gone.SelectMany(r => r.Related.Prepend(r.Relating)).Distinct().Where(x => m.Get(x) != null));
    }

    /// <summary>
    /// Copies of <paramref name="ids"/> where they are (element.transform's copy: new GlobalIds, their joins among them kept), put
    /// in <paramref name="optionId"/>, then joined to what they meet there. The copies, by original.
    /// </summary>
    static IReadOnlyDictionary<string, string> CopyInto(ICommandContext ctx, IReadOnlyList<string> ids, string optionId)
    {
        var t = ElementTransform.Run(ctx, new JsonObject { ["op"] = "copy", ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]), ["by"] = new JsonArray(0, 0) });
        var m = ctx.Model;
        foreach (var (_, copy) in t.Copies)
        {
            if (m.Get(copy) is not { } c || !DesignOptions.May(m, c)) continue;
            var attrs = c.CloneAttrs();
            // A copied door in a copied wall follows its wall; anything else names the option.
            if (Spatial.HostOf(m, c) is { } host && host.Id != c.Id && t.Copies.Values.Contains(host.Id)) attrs.Remove(DesignOptions.Key);
            else attrs[DesignOptions.Key] = optionId;
            ctx.Replace(c.With(attrs: attrs));
        }
        ElementTransform.JoinWhatMeets(ctx, t);
        return t.Copies;
    }

    /// <summary>A schedule's entity class (the architecture module's), which may list every option of a set.</summary>
    const string ScheduleClass = "LapinSchedule";

    /// <summary>
    /// An element's length, area and volume as the takeoff reads them (QuantityNames): its whole set's, else its parts' added up;
    /// the net area and volume, else the gross; a room's floor area.
    /// </summary>
    static (double Length, double Area, double Volume) Measures(IQueryContext q, Entity e)
    {
        var sets = q.Quantities(e.Id);
        if (sets.Count == 0) return (0, 0, 0);
        static double Pick(IReadOnlyList<Quantity> qs, params string[][] names)
        {
            foreach (var list in names) foreach (var n in list) if (qs.FirstOrDefault(x => x.Name == n) is { } hit) return hit.Value;
            return 0;
        }
        var whole = sets.FirstOrDefault(s => s.Part == null);
        IEnumerable<QuantitySet> taken = whole != null ? [whole] : sets;
        double length = 0, area = 0, volume = 0;
        foreach (var s in taken)
        {
            length += Pick(s.Quantities, QuantityNames.Length);
            area += Pick(s.Quantities, QuantityNames.NetArea, QuantityNames.GrossArea);
            volume += Pick(s.Quantities, QuantityNames.NetVolume, QuantityNames.GrossVolume);
        }
        // Parts measured apart (a layered wall's layers) share one length: the element's, not their sum.
        if (whole == null && sets.Count > 1) length = sets.Max(s => Pick(s.Quantities, QuantityNames.Length));
        return (length, area, volume);
    }

    /// <summary>The elements that name an option as their own.</summary>
    static List<Entity> In(IModelView m, string optionId) => m.Entities.Where(e => DesignOptions.Own(e) == optionId).ToList();

    public void Register(IModuleRegistry r)
    {
        r.Class(new(DesignOptions.SetClass, "Design option set", [], "#8a6fb0", Kind: "resource", Template: false));
        r.Service<IViewElementFilter>(this);
        r.Service<IIfcExportFilter>(this);
        r.Service<IElementCoexistence>(this);
        r.Service<ICommandFollowUp>(this);

        // A new set {name, options?: [names]}: two options when none are named ("Option 1", "Option 2"), the first primary.
        r.Command("createSet", "New option set", (ctx, a) =>
        {
            var names = (a["options"] as JsonArray)?.Select(x => ((string?)x)?.Trim()).OfType<string>().Where(x => x.Length > 0).ToList() ?? [];
            if (names.Count == 0) names = ["Option 1", "Option 2"];
            var sets = DesignOptions.Sets(ctx.Model);
            var name = NameOr(a["name"], NextName("Option set", sets.Select(s => s.Name)));
            var options = names.Select(n => new DesignOption(ctx.NewId(), n)).ToList();
            var id = ctx.NewId();
            ctx.Add(new Entity(id, DesignOptions.SetClass, name, new JsonObject { ["options"] = OptionsJson(options), ["primary"] = options[0].Id }));
            return new JsonObject { ["id"] = id, ["options"] = new JsonArray([.. options.Select(o => (JsonNode)o.Id)]) };
        });

        r.Command("renameSet", "Rename option set", (ctx, a) =>
        {
            var set = SetEntity(ctx.Model, (string?)a["setId"]);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A set needs a name.");
            ctx.Replace(set.With(name: name));
            return null;
        });

        // A set goes as it is accepted (O6): its primary's elements become the main model's, the other options' go with it (the dialog asks first).
        r.Command("deleteSet", "Delete option set", (ctx, a) => Accept(ctx, SetEntity(ctx.Model, (string?)a["setId"]), null));

        // Accept (O6): one option of a set (by default its primary) becomes the main model, keeping its GlobalIds; the other options'
        // elements are deleted, the set goes, and the views that named it show everything again. The interface saves a version first.
        r.Command("accept", "Accept design option", (ctx, a) => Accept(ctx, SetEntity(ctx.Model, (string?)a["setId"]), (string?)a["optionId"]));

        r.Command("addOption", "New design option", (ctx, a) =>
        {
            var set = SetEntity(ctx.Model, (string?)a["setId"]);
            var read = DesignOptions.Read(set);
            var option = new DesignOption(ctx.NewId(), NameOr(a["name"], NextName("Option", read.Options.Select(o => o.Name))));
            WriteSet(ctx, set, [.. read.Options, option], read.Primary);
            return new JsonObject { ["id"] = option.Id };
        });

        r.Command("renameOption", "Rename design option", (ctx, a) =>
        {
            var (set, read) = SetOfOption(ctx.Model, (string?)a["optionId"]);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("An option needs a name.");
            WriteSet(ctx, set, [.. read.Options.Select(o => o.Id == (string?)a["optionId"] ? o with { Name = name } : o)], read.Primary);
            return null;
        });

        // An option goes with its elements (the dialog asks first); its set keeps the others. Not the primary, nor a set's last.
        r.Command("deleteOption", "Delete design option", (ctx, a) =>
        {
            var id = (string?)a["optionId"];
            var (set, read) = SetOfOption(ctx.Model, id);
            if (read.Primary == id) throw new CommandException("The primary option cannot be deleted: make another one primary first.");
            if (read.Options.Count <= 1) throw new CommandException("A set keeps at least one option.");
            var elements = In(ctx.Model, id!).Select(e => e.Id).ToList();
            if (elements.Count > 0)
            {
                var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Nothing can delete here.");
                catalog.Command("element.delete")!.Handler(ctx, new JsonObject { ["ids"] = new JsonArray([.. elements.Select(x => (JsonNode)x)]) });
            }
            ForgetOptions(ctx, new HashSet<string> { id! }, null);
            WriteSet(ctx, ctx.Model.Get(set.Id)!, [.. read.Options.Where(o => o.Id != id)], read.Primary);
            return new JsonObject { ["deleted"] = elements.Count };
        });

        // The design as it stands: views on Automatic, main-model rooms and the IFC export follow at once.
        r.Command("setPrimary", "Primary option", (ctx, a) =>
        {
            var id = (string?)a["optionId"];
            var (set, read) = SetOfOption(ctx.Model, id);
            WriteSet(ctx, set, read.Options, id);
            return null;
        });

        // Elements into an option, or the main model (null), their GlobalIds kept; a door follows its wall.
        r.Command("assign", "Move to option", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select what to move into a design option.");
            var option = (string?)a["optionId"];
            return new JsonObject { ["changed"] = Assign(ctx, ids, option) };
        });

        // Add to set (Revit's): the selected main-model elements into the set's primary option, and with `copies` a copy of them in each other option.
        r.Command("add", "Add to option set", (ctx, a) =>
        {
            var set = SetEntity(ctx.Model, (string?)a["setId"]);
            var read = DesignOptions.Read(set);
            var ids = Expanded(ctx, Args.Ids(a)).Where(id => ctx.Model.Get(id) is { } e && DesignOptions.May(ctx.Model, e) && DesignOptions.OptionOf(ctx.Model, e) == null).ToList();
            if (ids.Count == 0) throw new CommandException("Select elements of the main model to add to the set.");
            var copies = a["copies"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && cb;
            var made = new JsonObject();
            if (copies)
                foreach (var o in read.Options.Where(o => o.Id != read.Primary))
                    made[o.Id] = new JsonArray([.. CopyInto(ctx, ids, o.Id).Values.Select(x => (JsonNode)x)]);
            Assign(ctx, ids, read.Primary);
            return new JsonObject { ["optionId"] = read.Primary, ["copies"] = made };
        });

        // A new option holding a copy of every element of one, to change from there.
        r.Command("duplicate", "Duplicate design option", (ctx, a) =>
        {
            var from = (string?)a["optionId"];
            var (set, read) = SetOfOption(ctx.Model, from);
            var option = new DesignOption(ctx.NewId(), NameOr(a["name"], (read.Option(from)?.Name ?? "Option") + " copy"));
            WriteSet(ctx, set, [.. read.Options, option], read.Primary);
            var ids = In(ctx.Model, from!).Select(e => e.Id).ToList();
            var copies = ids.Count > 0 ? CopyInto(ctx, ids, option.Id) : new Dictionary<string, string>();
            return new JsonObject { ["id"] = option.Id, ["copies"] = copies.Count };
        });

        // The option being edited (null: the main model): new elements go into it, and the views on Automatic show it.
        r.Command("setActive", "Edit design option", (ctx, a) =>
        {
            var id = (string?)a["optionId"];
            if (id != null) SetOfOption(ctx.Model, id);
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            if (id != null) attrs[DesignOptions.ActiveKey] = id; else attrs.Remove(DesignOptions.ActiveKey);
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });

        // What a view or a schedule shows of a set: {id, setId, optionId} (null: Automatic, the primary; a schedule also "all": every option).
        r.Command("viewOption", "View design option", (ctx, a) =>
        {
            var v = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Views.Class or ScheduleClass } x ? x : throw new CommandException("Not a view or a schedule.");
            var set = DesignOptions.Read(SetEntity(ctx.Model, (string?)a["setId"]));
            var option = (string?)a["optionId"];
            if (option == DesignOptions.AllOptions && v.Class != ScheduleClass) throw new CommandException("A view shows one option of a set; a schedule may list them all.");
            if (option != null && option != DesignOptions.AllOptions && !set.Has(option)) throw new CommandException("That option is not in the set.");
            var attrs = v.CloneAttrs();
            var chosen = attrs[DesignOptions.ViewKey] as JsonObject ?? [];
            if (option != null) chosen[set.Id] = option; else chosen.Remove(set.Id);
            if (chosen.Count > 0) attrs[DesignOptions.ViewKey] = chosen; else attrs.Remove(DesignOptions.ViewKey);
            ctx.Replace(v.With(attrs: attrs));
            return null;
        });

        // The sets, each option's own element count, and the option being edited.
        r.Query("sets", (q, _) =>
        {
            var m = q.Model;
            var counts = new Dictionary<string, int>();
            if (DesignOptions.Any(m)) foreach (var e in m.Entities) if (DesignOptions.Own(e) is { } own) counts[own] = counts.GetValueOrDefault(own) + 1;
            var o = new JsonObject
            {
                ["sets"] = new JsonArray([.. DesignOptions.Sets(m).Select(s => (JsonNode)new JsonObject
                {
                    ["id"] = s.Id, ["name"] = s.Name, ["primary"] = s.Primary,
                    ["options"] = new JsonArray([.. s.Options.Select(x => (JsonNode)new JsonObject { ["id"] = x.Id, ["name"] = x.Name, ["count"] = counts.GetValueOrDefault(x.Id) })]),
                })]),
            };
            if (DesignOptions.Active(m) is { } active) o["active"] = active;
            return o;
        });

        // Compare options (O4), derived on every ask: per option of a set {setId}, its own elements by class (count, length, area,
        // volume), its rooms and their areas, and the estimate of its elements when the product has the cost module and the project an estimate.
        r.Query("compare", (q, a) =>
        {
            var m = q.Model;
            var set = DesignOptions.Read(SetEntity(m, (string?)a["setId"]));
            var estimates = q.Services.Get<IElementsEstimate>();
            var byOption = set.Options.ToDictionary(o => o.Id, _ => new List<Entity>());
            foreach (var e in m.Entities)
                if (DesignOptions.OptionOf(m, e) is { } opt && byOption.TryGetValue(opt, out var list) && ElementFilter.IsListed(q, e)) list.Add(e);
            var options = new JsonArray();
            foreach (var o in set.Options)
            {
                var classes = new Dictionary<string, (int Count, double Length, double Area, double Volume)>();
                var rooms = new JsonArray();
                double roomArea = 0;
                foreach (var e in byOption[o.Id])
                {
                    var (length, area, volume) = Measures(q, e);
                    if (e.Class == IfcClass.Space)
                    {
                        rooms.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["area"] = Math.Round(area, 3) });
                        roomArea += area;
                        continue;
                    }
                    var c = classes.GetValueOrDefault(e.Class);
                    classes[e.Class] = (c.Count + 1, c.Length + length, c.Area + area, c.Volume + volume);
                }
                var row = new JsonObject
                {
                    ["id"] = o.Id, ["name"] = o.Name, ["primary"] = set.Primary == o.Id, ["elements"] = byOption[o.Id].Count,
                    ["classes"] = new JsonArray([.. classes.OrderBy(kv => q.Describe(kv.Key)?.Label ?? kv.Key, StringComparer.CurrentCultureIgnoreCase).Select(kv => (JsonNode)new JsonObject
                    {
                        ["class"] = kv.Key, ["label"] = q.Describe(kv.Key)?.Label ?? kv.Key, ["count"] = kv.Value.Count,
                        ["length"] = Math.Round(kv.Value.Length, 3), ["area"] = Math.Round(kv.Value.Area, 3), ["volume"] = Math.Round(kv.Value.Volume, 4),
                    })]),
                    ["rooms"] = rooms, ["roomArea"] = Math.Round(roomArea, 3),
                };
                if (estimates?.Estimate(q, e => DesignOptions.OptionOf(m, e) == o.Id) is { } est) row["estimate"] = est;
                options.Add((JsonNode)row);
            }
            return new JsonObject { ["setId"] = set.Id, ["name"] = set.Name, ["options"] = options };
        });

        // What the 3D leaves out: the elements of the options it does not show (each set's primary, or the option being edited), by id.
        r.Query("look", (q, _) =>
        {
            var m = q.Model;
            var o = new JsonObject();
            if (!DesignOptions.Any(m)) return o;
            var active = DesignOptions.Active(m);
            var shown = DesignOptions.Sets(m).ToDictionary(s => s.Id, s => s.Has(active) ? active : s.Primary);
            foreach (var e in m.Entities)
                if (DesignOptions.OptionOf(m, e) is { } option && DesignOptions.SetOf(m, option) is { } set && shown[set.Id] != option)
                    o[e.Id] = new JsonObject { ["hidden"] = true, ["optionId"] = option };
            return o;
        });
    }

    /// <summary>
    /// A set accepted: <paramref name="optionId"/> (null: its primary) made the main model's, its elements keeping their GlobalIds;
    /// every other option's elements deleted (element.delete, which takes what is hosted in them along); the set gone and nothing
    /// naming it. What it did: <c>{accepted, kept, deleted}</c>.
    /// </summary>
    static JsonObject Accept(ICommandContext ctx, Entity set, string? optionId)
    {
        var read = DesignOptions.Read(set);
        var chosen = optionId ?? read.Primary;
        if (optionId != null && !read.Has(optionId)) throw new CommandException("That option is not in the set.");
        var others = read.Options.Where(o => o.Id != chosen).SelectMany(o => In(ctx.Model, o.Id)).Select(e => e.Id).ToList();
        if (others.Count > 0)
        {
            var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Nothing can delete here.");
            catalog.Command("element.delete")!.Handler(ctx, new JsonObject { ["ids"] = new JsonArray([.. others.Select(x => (JsonNode)x)]) });
        }
        var kept = 0;
        if (chosen != null)
            foreach (var e in In(ctx.Model, chosen)) { var attrs = e.CloneAttrs(); attrs.Remove(DesignOptions.Key); ctx.Replace(e.With(attrs: attrs)); kept++; }
        ForgetOptions(ctx, read.Options.Select(o => o.Id).ToHashSet(), set.Id);
        ctx.Remove(set.Id);
        return new JsonObject { ["accepted"] = chosen, ["kept"] = kept, ["deleted"] = others.Count };
    }

    /// <summary>Views and the project stop naming options that go (the views on them back to Automatic, the main model edited again).</summary>
    static void ForgetOptions(ICommandContext ctx, IReadOnlySet<string> options, string? setId)
    {
        var m = ctx.Model;
        foreach (var v in m.OfClass(Views.Class).ToList())
            if (v.Attrs[DesignOptions.ViewKey] is JsonObject chosen && chosen.Any(kv => options.Contains((string?)kv.Value ?? "") || kv.Key == setId))
            {
                var attrs = v.CloneAttrs();
                var c = (JsonObject)attrs[DesignOptions.ViewKey]!;
                foreach (var key in c.Where(kv => options.Contains((string?)kv.Value ?? "") || kv.Key == setId).Select(kv => kv.Key).ToList()) c.Remove(key);
                if (c.Count == 0) attrs.Remove(DesignOptions.ViewKey);
                ctx.Replace(v.With(attrs: attrs));
            }
        if (Spatial.Project(m) is { } project && project.Str(DesignOptions.ActiveKey) is { } active && options.Contains(active))
        {
            var attrs = project.CloneAttrs();
            attrs.Remove(DesignOptions.ActiveKey);
            ctx.Replace(project.With(attrs: attrs));
        }
    }

    /// <summary>
    /// After every command but this module's own: what it made on a storey goes into the active option (a part of an assembly
    /// into its whole's; a door in a wall of that option follows the wall).
    /// </summary>
    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        if (command.StartsWith("options.", StringComparison.Ordinal) || DesignOptions.Active(ctx.Model) is not { } active) return result;
        var m = ctx.Model;
        var seen = new HashSet<string>();
        foreach (var c in edit.EntityChanges)
        {
            if (!seen.Add(c.Id) || c.Before != null || m.Get(c.Id) is not { } e || DesignOptions.Own(e) != null || !DesignOptions.May(m, e)) continue;
            if (DesignOptions.OptionOf(m, e) == active) continue;
            var option = m.RelatingOf(e.Id, IfcClass.RelAggregates) is { } whole && whole.Class != IfcClass.BuildingStorey ? DesignOptions.OptionOf(edit, whole) : active;
            if (option == null) continue;
            var attrs = e.CloneAttrs();
            attrs[DesignOptions.Key] = option;
            ctx.Replace(e.With(attrs: attrs));
        }
        return result;
    }
}
