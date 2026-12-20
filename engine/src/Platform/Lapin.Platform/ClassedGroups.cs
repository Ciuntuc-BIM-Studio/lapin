using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A group or a component given an IFC class (docs/groups.md, decision 1203; in-app question #237: a reception desk made of Studio
/// boxes, grouped, classed Furniture and listed in the furniture schedule). The group stays a group (picked, moved, copied and opened
/// as one) and becomes one element of that class: schedules list it once, with its name, type, size and materials, and not its
/// members; the IFC export writes it as one element of the class under the group's GlobalId, its members' bodies its body, the members
/// not written on their own. A plain group keeps its class (<c>ifcClass</c>), its predefined type and its type's name
/// (<c>objectType</c>) itself; an instance of a component reads them from its component, so every instance is classed alike, its
/// type the component's name. Nothing else changes for a group without a class.
/// </summary>
public static class ClassedGroups
{
    public const string ClassKey = "ifcClass";
    public const string TypeKey = "objectType";

    /// <summary>What a group may be, as Properties and the Classify dialog offer it: Furniture first (IFC4's IfcFurniture; Studio's own IfcFurnishingElement is taken as it).</summary>
    public static readonly (string Class, string Label)[] Offered =
    [
        ("IfcFurniture", "Furniture"), (IfcClass.BuildingElementProxy, "Proxy (generic)"), ("IfcSystemFurnitureElement", "System furniture"),
        ("IfcSanitaryTerminal", "Sanitary fixture"), ("IfcMember", "Member"), ("IfcPlate", "Plate"), ("IfcCovering", "Covering"), ("IfcRailing", "Railing"),
        (IfcClass.Stair, "Stair"), (IfcClass.Ramp, "Ramp"), ("IfcChimney", "Chimney"), (IfcClass.Wall, "Wall"), (IfcClass.Slab, "Slab"), (IfcClass.Column, "Column"),
        (IfcClass.Beam, "Beam"), (IfcClass.Roof, "Roof"), (IfcClass.Footing, "Footing"), (IfcClass.Door, "Door"), (IfcClass.Window, "Window"),
        ("IfcShadingDevice", "Shading device"), ("IfcElementAssembly", "Assembly"),
    ];

    /// <summary>The entity a group's class is kept on: its component for an instance, else the group itself.</summary>
    public static Entity Holder(IModelView m, Entity group) => Components.Of(group) is { } c && m.Get(c) is { } component ? component : group;

    /// <summary>The IFC class a group was given; null for any other entity and for a group without one.</summary>
    public static string? ClassOf(IModelView m, Entity e) =>
        e.Class == Groups.Class && Holder(m, e).Str(ClassKey) is { Length: > 0 } c ? c : null;

    /// <summary>Whether it is a group given a class: one element.</summary>
    public static bool Is(IModelView m, Entity e) => ClassOf(m, e) != null;

    /// <summary>
    /// The class an element counts as (filters, schedules, tags, formulas): a classed group's; else, for an element whose own class is
    /// an IFC one (a Studio solid, a proxy), the class the IFC export writes it as (<see cref="IfcReclass.WrittenClass"/>: a placed part
    /// classed as a window is a window, in-app report #355); a class of Lapin's own (LapinSkirting) stays what it is asked by.
    /// </summary>
    public static string ElementClass(IModelView m, Entity e) =>
        ClassOf(m, e) ?? (e.Class.StartsWith("Ifc", StringComparison.Ordinal) ? IfcReclass.WrittenClass(m, e) : e.Class);

    /// <summary>A classed group's predefined type (its component's for an instance).</summary>
    public static string? PredefinedOf(IModelView m, Entity group) => Holder(m, group).PredefinedType;

    /// <summary>A classed group's type, as schedules and IFC's ObjectType name it: its component's name, else the name given, else its own.</summary>
    public static string TypeNameOf(IModelView m, Entity group) =>
        Holder(m, group) is var h && h.Id != group.Id ? h.Name : group.Str(TypeKey) is { Length: > 0 } t ? t : group.Name;

    /// <summary>The classed group an element is a member of: it stands in it as one of its parts.</summary>
    public static Entity? Owning(IModelView m, string memberId) => Groups.Of(m, memberId) is { } g && Is(m, g) ? g : null;

    /// <summary>The storey a classed group stands on: its first member's that has one.</summary>
    public static Entity? StoreyOf(IModelView m, Entity group) =>
        Groups.MembersOf(m, group.Id).Select(x => Spatial.StoreyOf(m, x)).FirstOrDefault(s => s != null);

    /// <summary>A class as a group keeps it: an IFC class's spelling (Studio's Furniture as IFC4's IfcFurniture), checked; null for none.</summary>
    public static string? Canonical(string? word)
    {
        var w = word?.Trim() ?? "";
        if (w.Length == 0 || w.Equals("none", StringComparison.OrdinalIgnoreCase) || w.Equals(Groups.Class, StringComparison.OrdinalIgnoreCase)) return null;
        if (w.Equals("furniture", StringComparison.OrdinalIgnoreCase) || w.Equals("IfcFurnishingElement", StringComparison.OrdinalIgnoreCase)) return "IfcFurniture";
        if (Offered.FirstOrDefault(o => string.Equals(o.Class, w, StringComparison.OrdinalIgnoreCase) || string.Equals(o.Label, w, StringComparison.OrdinalIgnoreCase)).Class is { } known) return known;
        if (IfcElementClasses.Resolve(w) is { } element) return element;
        throw new CommandException($"„{w}” is not an IFC class of an element.");
    }

    /// <summary>
    /// A group given a class (null: none, a plain group again), maybe its predefined type and its type's name: kept on its component
    /// for an instance (every instance alike; its type is the component's name, renamed by Rename component), on the group otherwise.
    /// </summary>
    public static void Set(ICommandContext ctx, Entity group, string? cls, bool predefinedGiven, string? predefined, bool typeGiven, string? typeName)
    {
        var holder = Holder(ctx.Model, group);
        var attrs = holder.CloneAttrs();
        var was = holder.Str(ClassKey);
        if (cls == null) attrs.Remove(ClassKey); else attrs[ClassKey] = cls;
        var pre = predefinedGiven ? predefined?.Trim().ToUpperInvariant() is { Length: > 0 } p ? p : null : cls == was ? holder.PredefinedType : null;
        if (cls == null) pre = null;
        if (pre != null && !Regex.IsMatch(pre, "^[A-Z0-9_]+$")) throw new CommandException($"„{pre}” is not a predefined type (capitals, digits and _).");
        if (typeGiven && holder.Id == group.Id)
        {
            if (typeName?.Trim() is { Length: > 0 } t) attrs[TypeKey] = t; else attrs.Remove(TypeKey);
        }
        ctx.Replace(new Entity(holder.Id, holder.Class, holder.Name, attrs, pre));
    }

    /// <summary>A group copied: its copy classed as it is (an instance's copy reads its component's anyway).</summary>
    public static void Carry(ICommandContext ctx, Entity from, string twinId)
    {
        if (Components.Of(from) != null || from.Str(ClassKey) is not { Length: > 0 } cls || ctx.Model.Get(twinId) is not { } twin) return;
        var attrs = twin.CloneAttrs();
        attrs[ClassKey] = cls;
        if (from.Str(TypeKey) is { Length: > 0 } t) attrs[TypeKey] = t;
        ctx.Replace(new Entity(twin.Id, twin.Class, twin.Name, attrs, from.PredefinedType));
    }

    /// <summary>The box round a group's members in its own frame (an instance's turned back by its angle), and their volume.</summary>
    public static ((Vec3 Min, Vec3 Max)? Box, double Volume) Measure(IModelView m, Entity group, Func<string, ElementGeometry?> geometry)
    {
        var degrees = Components.InstanceOf(m, group)?.Degrees ?? 0;
        var (c, s) = (Math.Cos(-degrees * Math.PI / 180), Math.Sin(-degrees * Math.PI / 180));
        (Vec3 Min, Vec3 Max)? box = null;
        var volume = 0.0;
        foreach (var id in Groups.MembersOf(m, group.Id))
            foreach (var part in geometry(id)?.Parts ?? [])
            {
                volume += Lapin.Geometry.Measure.Volume(part.Solid);
                foreach (var v in part.Solid.Vertices)
                {
                    var p = new Vec3(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z);
                    box = box is { } b ? (new Vec3(Math.Min(b.Min.X, p.X), Math.Min(b.Min.Y, p.Y), Math.Min(b.Min.Z, p.Z)), new Vec3(Math.Max(b.Max.X, p.X), Math.Max(b.Max.Y, p.Y), Math.Max(b.Max.Z, p.Z))) : (p, p);
                }
            }
        return (box, volume);
    }

    /// <summary>The middle of a classed group's members in plan (world), for where it stands (a room holding it).</summary>
    public static Vec2? Middle(IModelView m, Entity group, Func<string, ElementGeometry?> geometry)
    {
        var all = Groups.MembersOf(m, group.Id).SelectMany(id => geometry(id)?.Parts.Select(p => p.Solid) ?? []).ToList();
        return Lapin.Geometry.Measure.Bounds(all) is { } b ? new Vec2((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2) : null;
    }

    /// <summary>A classed group's quantities: its width (x), depth (y) and height in its own frame, its members' volume, one piece.</summary>
    public static IReadOnlyList<QuantitySet> Quantities(IModelView m, Entity group, Func<string, ElementGeometry?> geometry)
    {
        var cls = ClassOf(m, group);
        if (cls == null) return [];
        var (box, volume) = Measure(m, group, geometry);
        var list = new List<Quantity>();
        if (box is { } b)
        {
            list.Add(new("Width", b.Max.X - b.Min.X, "LENGTH", "Width"));
            list.Add(new("Depth", b.Max.Y - b.Min.Y, "LENGTH", "Depth"));
            list.Add(new("Height", b.Max.Z - b.Min.Z, "LENGTH", "Height"));
        }
        if (volume > 0) list.Add(new("NetVolume", volume, "VOLUME", "Net volume"));
        list.Add(new("Count", 1, "COUNT", "Count"));
        return [new QuantitySet($"Qto_{(cls.StartsWith("Ifc", StringComparison.Ordinal) ? cls[3..] : cls)}BaseQuantities", list)];
    }

    /// <summary>The materials of a classed group's members, by name.</summary>
    public static List<string> MaterialNames(IQueryContext q, Entity group) =>
        [.. Groups.MembersOf(q.Model, group.Id).Select(q.Model.Get).OfType<Entity>().SelectMany(x => ElementFilter.MaterialsOf(q, x))
            .Distinct().Select(id => q.Model.Get(id)?.Name).OfType<string>().Where(n => n.Length > 0).Distinct()];

    static string Mm(double v) => Math.Round(v * 1000).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A classed group's size as a schedule writes it: width × depth × height in whole millimetres.</summary>
    public static string? Size(IQueryContext q, Entity group) =>
        Measure(q.Model, group, id => q.Geometry(id)).Box is { } b ? $"{Mm(b.Max.X - b.Min.X)} × {Mm(b.Max.Y - b.Min.Y)} × {Mm(b.Max.Z - b.Min.Z)}" : null;

    public static void Register(IModuleRegistry r)
    {
        // What a classed group shows in schedules, filters and the fields' pickers: its members' materials and its size.
        DerivedFields.AddQueried(Groups.Class, new QueriedField("material", "Its members' materials", (q, e) => Is(q.Model, e) && MaterialNames(q, e) is { Count: > 0 } l ? string.Join(", ", l) : null));
        DerivedFields.AddQueried(Groups.Class, new QueriedField("size", "Its size, width × depth × height (mm)", (q, e) => Is(q.Model, e) ? Size(q, e) : null));

        // A group or a component given an IFC class (none: a group again), its predefined type, its type's name: {ids | id, class, predefinedType?, typeName?}.
        r.Command("group.setClass", "Group class", (ctx, a) =>
        {
            var ids = a["ids"] is JsonArray ? Args.Ids(a) : [(string?)a["id"] ?? ""];
            var groups = ids.Select(ctx.Model.Get).OfType<Entity>().Select(e => e.Class == Groups.Class ? e : Groups.Of(ctx.Model, e.Id)).OfType<Entity>().DistinctBy(g => g.Id).ToList();
            if (groups.Count == 0) throw new CommandException("Select a group or a component to give it a class.");
            var cls = Canonical((string?)a["class"]);
            var done = new HashSet<string>();
            foreach (var g in groups)
                if (done.Add(Holder(ctx.Model, g).Id))
                    Set(ctx, ctx.Model.Get(g.Id)!, cls, a.ContainsKey("predefinedType"), (string?)a["predefinedType"], a.ContainsKey("typeName"), (string?)a["typeName"]);
            return new JsonObject { ["class"] = cls, ["groups"] = groups.Count };
        });

        // A group's class as Properties shows it: {id} → {class, predefinedType, typeName, component, componentName, offered: [{class, label, predefined}]}.
        r.Query("group.class", (q, a) =>
        {
            var g = q.Model.Get((string?)a["id"] ?? "") is { Class: Groups.Class } x ? x : throw new CommandException("Not a group.");
            var holder = Holder(q.Model, g);
            var component = holder.Id != g.Id ? holder : null;
            return new JsonObject
            {
                ["class"] = ClassOf(q.Model, g), ["predefinedType"] = holder.PredefinedType,
                ["typeName"] = component?.Name ?? g.Str(TypeKey), ["component"] = component?.Id, ["componentName"] = component?.Name,
                ["offered"] = new JsonArray([.. Offered.Select(o => (JsonNode)new JsonObject
                {
                    ["class"] = o.Class, ["label"] = o.Label,
                    ["predefined"] = new JsonArray([.. (IfcPredefinedTypes.Ifc4.GetValueOrDefault(o.Class) ?? []).Select(p => (JsonNode)p)]),
                })]),
            };
        });
    }
}
