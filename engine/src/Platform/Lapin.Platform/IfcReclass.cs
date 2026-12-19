using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A module's entities whose IFC class the user may choose (forum topic 451, Mike's point 1: an MEP node, run or carrier and their
/// types): the class each is written as by itself and the classes offered. The entity keeps its own class in the model, so what
/// the module does with it (its role, its ports, its body) never changes; only the IFC export writes the class chosen.
/// </summary>
public interface IIfcReclassable
{
    /// <summary>The entity's family; null: not this module's.</summary>
    IfcClassFamily? FamilyOf(IModelView model, Entity e);
}

/// <summary>
/// What an entity may be written as: <see cref="Native"/> is the element class it is written as by itself (for a type, its elements'
/// class: an IfcJunctionBox's type is written IfcJunctionBoxType), <see cref="Classes"/> the element classes offered.
/// </summary>
public sealed record IfcClassFamily(string Native, IReadOnlyList<string> Classes, bool IsType = false);

/// <summary>An IFC class, predefined type and object type chosen (null: as by itself).</summary>
public sealed record IfcClassing(string? Class, string? Predefined, string? ObjectType);

/// <summary>
/// The IFC class, predefined type and object type the user chose for an element or a type (attribute <see cref="Key"/>), written
/// by the IFC export in place of its own; the entity's class, GlobalId and behaviour stay. An element of a type takes its type's
/// class (IFC wants an element and its type of one class); its predefined type and object type may be its own.
/// </summary>
public static class IfcReclass
{
    public const string Key = "ifcExport";

    public static IfcClassing? Own(Entity e) => e.Attrs[Key] is JsonObject o
        ? new(Text(o["class"]), Text(o["predefinedType"])?.ToUpperInvariant(), Text(o["objectType"]))
        : null;

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 } t ? t : null;

    static Entity? TypeOf(IModelView m, Entity e) => m.RelatingOf(e.Id, IfcClass.RelDefinesByType);

    public static IfcClassFamily? Family(IServices services, IModelView m, Entity e)
    {
        foreach (var s in services.All<IIfcReclassable>()) if (s.FamilyOf(m, e) is { } f) return f;
        return null;
    }

    /// <summary>Whether <paramref name="predefined"/> is one of the class's predefined types (USERDEFINED and NOTDEFINED always are).</summary>
    public static bool Fits(string cls, string? predefined)
    {
        if (predefined is null) return true;
        if (predefined is "USERDEFINED" or "NOTDEFINED") return IfcPredefinedTypes.Of(cls).HasPredefined;
        var (types, has) = IfcPredefinedTypes.Of(cls);
        return has && types != null && types.Contains(predefined);
    }

    /// <summary>
    /// What the IFC export writes an element as when it or its type chose (null: neither did): the class (null: its own), its
    /// predefined type (the chosen one, else its own when the class has it, else NOTDEFINED) and object type.
    /// </summary>
    public static IfcClassing? Resolved(IModelView m, Entity e)
    {
        var own = Own(e);
        var type = TypeOf(m, e);
        var typed = type != null ? Own(type) : null;
        if (own == null && typed == null) return null;
        var cls = type != null && typed?.Class != null ? typed.Class : own?.Class;
        var pre = own?.Predefined ?? typed?.Predefined;
        if (pre != null && cls != null && !Fits(cls, pre)) pre = null;
        if (pre == null && cls != null) pre = e.PredefinedType is { } p && Fits(cls, p.ToUpperInvariant()) ? p.ToUpperInvariant() : "NOTDEFINED";
        var objectType = own?.ObjectType ?? typed?.ObjectType ?? (cls == null ? e.Str("objectType") : null);
        return new(cls, pre, objectType);
    }

    /// <summary>The class the user chose for an element, its own or its type's (<see cref="Resolved"/>); null: neither chose one.</summary>
    public static string? ChosenClass(IModelView m, Entity e) => Resolved(m, e)?.Class;

    /// <summary>
    /// The IFC class an element is written as, one rule for every export (the IFC export's KindOf, the mesh exports, the layers by
    /// IFC class): the class chosen for it or its type (<see cref="ChosenClass"/>), else the class it is classed as (<c>exportAs</c>,
    /// a Studio solid's), else its own. A module's own kind (IIfcExportKind) is the IFC export's alone, before this.
    /// </summary>
    public static string WrittenClass(IModelView m, Entity e) =>
        ChosenClass(m, e) ?? (e.Str("exportAs") is { Length: > 3 } x && x.StartsWith("Ifc", StringComparison.Ordinal) ? x : e.Class);

    /// <summary>The element class the entity is written as now, as the standard property sets apply to it (a type: its elements' class).</summary>
    public static string ClassFor(IServices services, IModelView m, Entity e)
    {
        if (Family(services, m, e) is not { } fam) return e.Class;
        if (fam.IsType) return Own(e)?.Class ?? fam.Native;
        return Resolved(m, e)?.Class ?? fam.Native;
    }

    /// <summary>The class a typed element takes from its type (null: it has no type of a family).</summary>
    static string? TypeClass(IServices services, IModelView m, Entity e) =>
        TypeOf(m, e) is { } t && Family(services, m, t) is { IsType: true } tf ? Own(t)?.Class ?? tf.Native : null;

    static JsonObject? ToJson(IfcClassing? c) => c is null || c.Class == null && c.Predefined == null && c.ObjectType == null ? null : new JsonObject
    {
        ["class"] = c.Class, ["predefinedType"] = c.Predefined, ["objectType"] = c.ObjectType,
    };

    static JsonArray Strings(IEnumerable<string> s) => new([.. s.Select(x => (JsonNode)x)]);

    public static void Register(IModuleRegistry r)
    {
        // What an element or a type is written as in IFC, and what it may be: {id} → {native, classes [{class, predefined, hasPredefined}],
        // own?, effective {class, predefinedType, objectType}, isType, type? {id, name, class}}; null when its class is not to be chosen.
        r.Query("element.ifcClass", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "");
            if (e == null || Family(q.Services, q.Model, e) is not { } fam) return null;
            var own = Own(e);
            var type = fam.IsType ? null : TypeOf(q.Model, e);
            var typeClass = fam.IsType ? null : TypeClass(q.Services, q.Model, e);
            var resolved = fam.IsType ? own : Resolved(q.Model, e);
            var cls = resolved?.Class ?? typeClass ?? fam.Native;
            var o = new JsonObject
            {
                ["native"] = fam.Native,
                ["isType"] = fam.IsType,
                ["classes"] = new JsonArray([.. new[] { fam.Native }.Concat(fam.Classes).Distinct().Select(c =>
                {
                    var (types, has) = IfcPredefinedTypes.Of(c);
                    return (JsonNode)new JsonObject { ["class"] = c, ["hasPredefined"] = has, ["predefined"] = Strings((types ?? new HashSet<string>()).Order(StringComparer.Ordinal)) };
                })]),
                ["own"] = ToJson(own),
                ["effective"] = new JsonObject
                {
                    ["class"] = cls,
                    ["predefinedType"] = resolved?.Predefined ?? (fam.IsType ? null : e.PredefinedType),
                    ["objectType"] = resolved?.ObjectType ?? (fam.IsType ? null : e.Str("objectType")),
                },
            };
            if (type != null && typeClass != null) o["type"] = new JsonObject { ["id"] = type.Id, ["name"] = type.Name, ["class"] = typeClass };
            return o;
        });

        // The IFC class, predefined type and object type of elements or types (forum topic 451, Mike's point 1): {ids, class?, predefinedType?,
        // objectType?}, each key given changes that one (empty: back to its own). A typed element takes its type's class; a type's class goes to
        // its elements. Values of a standard set the new class does not take are removed ({removed}: how many), in the same step.
        r.Command("element.setIfcClass", "IFC class", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which element?");
            var removed = 0;
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException("Which element?");
                var fam = Family(ctx.Services, ctx.Model, e) ?? throw new CommandException($"„{e.Name}” is not an element whose IFC class is chosen here (an MEP device, box, run or carrier, or its type).");
                var own = Own(e) ?? new IfcClassing(null, null, null);
                var (cls, pre, objectType) = (own.Class, own.Predefined, own.ObjectType);
                var typeClass = fam.IsType ? null : TypeClass(ctx.Services, ctx.Model, e);
                if (a.ContainsKey("class"))
                {
                    var given = Text(a["class"]);
                    if (given != null && given != fam.Native && !fam.Classes.Contains(given))
                        throw new CommandException($"{given} is not one of the classes offered for „{e.Name}” ({string.Join(", ", new[] { fam.Native }.Concat(fam.Classes).Distinct())}).");
                    if (typeClass != null && (given ?? fam.Native) != typeClass && given != null)
                        throw new CommandException($"„{e.Name}” takes its IFC class from its type „{TypeOf(ctx.Model, e)!.Name}” ({typeClass}): change it on the type.");
                    cls = given == fam.Native || typeClass != null ? null : given;
                }
                var effective = cls ?? typeClass ?? fam.Native;
                if (pre != null && !Fits(effective, pre)) pre = null;
                if (a.ContainsKey("predefinedType"))
                {
                    var p = Text(a["predefinedType"])?.ToUpperInvariant();
                    if (p != null && !Fits(effective, p))
                    {
                        var (types, has) = IfcPredefinedTypes.Of(effective);
                        throw new CommandException(!has ? $"{effective} has no predefined type."
                            : $"„{p}” is not a predefined type of {effective} ({string.Join(", ", (types ?? new HashSet<string>()).Order(StringComparer.Ordinal).Append("USERDEFINED").Append("NOTDEFINED"))}).");
                    }
                    pre = p;
                }
                if (a.ContainsKey("objectType")) objectType = Text(a["objectType"]);
                if (objectType is { Length: > 255 }) throw new CommandException("An object type is 255 characters at most.");
                if (pre == "USERDEFINED" && objectType == null && (typeClass == null || TypeOf(ctx.Model, e) is not { } tt || Own(tt)?.ObjectType == null))
                    throw new CommandException("A user-defined predefined type names itself: give its object type too.");
                ctx.Replace(Write(e, new(cls, pre, objectType)));
                removed += Clean(ctx, id, effective);
                if (!fam.IsType) continue;
                // A type's elements: their class is the type's now, their own predefined types kept where the class has them.
                foreach (var el in ctx.Model.RelatedOf(id, IfcClass.RelDefinesByType).ToList())
                {
                    if (Own(el) is { } eo && (eo.Class != null || eo.Predefined != null && !Fits(effective, eo.Predefined)))
                        ctx.Replace(Write(el, new(null, eo.Predefined != null && Fits(effective, eo.Predefined) ? eo.Predefined : null, eo.ObjectType)));
                    removed += Clean(ctx, el.Id, effective);
                }
            }
            return new JsonObject { ["removed"] = removed };
        });
    }

    static Entity Write(Entity e, IfcClassing c)
    {
        var attrs = e.CloneAttrs();
        if (ToJson(c) is { } j) attrs[Key] = j; else attrs.Remove(Key);
        return e.With(attrs: attrs);
    }

    /// <summary>The element's parameters of a standard set its class no longer takes, removed: how many.</summary>
    static int Clean(ICommandContext ctx, string id, string cls)
    {
        var e = ctx.Model.Get(id)!;
        if (e.Attrs["params"] is not JsonArray list) return 0;
        var keep = new JsonArray();
        var removed = 0;
        foreach (var p in list.OfType<JsonObject>())
        {
            var set = Params.SetOf(p);
            if (set != null && StandardPsets.IsStandard(set) && StandardPsets.All.FirstOrDefault(s => s.Name == set) is { } std && !StandardPsets.AppliesTo(std, cls)) { removed++; continue; }
            keep.Add((JsonNode)p.DeepClone());
        }
        if (removed == 0) return 0;
        var attrs = e.CloneAttrs();
        if (keep.Count == 0) attrs.Remove("params"); else attrs["params"] = keep;
        ctx.Replace(e.With(attrs: attrs));
        return removed;
    }
}
