using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Furniture;

/// <summary>
/// Furniture modelled freely (decision 1203; in-app question #237): a group or a component given a furniture class (one piece, its
/// members its body) and a Studio solid classed Furniture that is in no such group. The furniture schedules count them beside the
/// module's pieces: by their type's name (a component's, the name given to a group, a solid's type or name), kind (their predefined
/// type, else Furniture), size (width × depth × height of their box) and the room holding their middle.
/// </summary>
public static class ModelledFurniture
{
    public const string StudioClass = "IfcFurnishingElement";
    public static readonly string[] Classes = [FurnitureModule.Class, StudioClass, "IfcSystemFurnitureElement"];

    public static bool Is(IModelView m, Entity e) =>
        e.Class == Groups.Class ? ClassedGroups.ClassOf(m, e) is { } c && Classes.Contains(c)
        : e.Class == StudioClass && ClassedGroups.Owning(m, e.Id) == null;

    public static IEnumerable<Entity> All(IModelView m) => Groups.All(m).Concat(m.OfClass(StudioClass)).Where(e => Is(m, e));

    public static string TypeName(IModelView m, Entity e) =>
        e.Class == Groups.Class ? ClassedGroups.TypeNameOf(m, e) : m.RelatingOf(e.Id, IfcClass.RelDefinesByType)?.Name ?? e.Name;

    /// <summary>Its kind: its predefined type in words (TABLE → Table), else Furniture.</summary>
    public static string Kind(IModelView m, Entity e) =>
        (e.Class == Groups.Class ? ClassedGroups.PredefinedOf(m, e) : e.PredefinedType) is { Length: > 0 } p && p is not ("USERDEFINED" or "NOTDEFINED")
            ? char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant().Replace('_', ' ') : "Furniture";

    static (Lapin.Geometry.Vec3 Min, Lapin.Geometry.Vec3 Max)? Box(IQueryContext q, Entity e) =>
        e.Class == Groups.Class ? ClassedGroups.Measure(q.Model, e, id => q.Geometry(id)).Box : Measure.Bounds(q.Geometry(e.Id)?.Parts.Select(p => p.Solid) ?? []);

    public static string Size(IQueryContext q, Entity e) =>
        Box(q, e) is { } b ? $"{FurnitureRooms.Mm(b.Max.X - b.Min.X)} × {FurnitureRooms.Mm(b.Max.Y - b.Min.Y)} × {FurnitureRooms.Mm(b.Max.Z - b.Min.Z)}" : "";

    /// <summary>Where it stands in plan: the middle of its body.</summary>
    public static Vec2? Point(IQueryContext q, Entity e) =>
        e.Class == Groups.Class ? ClassedGroups.Middle(q.Model, e, id => q.Geometry(id))
        : Measure.Bounds(q.Geometry(e.Id)?.Parts.Select(p => p.Solid) ?? []) is { } b ? new Vec2((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2) : null;

    public static Entity? StoreyOf(IModelView m, Entity e) => e.Class == Groups.Class ? ClassedGroups.StoreyOf(m, e) : Spatial.StoreyOf(m, e.Id);
}

/// <summary>Where each piece stands: the room (its number and name) whose outline holds its middle, on its storey.</summary>
static class FurnitureRooms
{
    public static Dictionary<string, Entity?> Of(IQueryContext q)
    {
        var m = q.Model;
        var rooms = m.OfClass(Rooms.Class).Select(r => (Room: r, Storey: Spatial.StoreyOf(m, r.Id)?.Id, Outline: Rooms.Of(r, m, id => q.Geometry(id)))).Where(x => x.Outline != null).ToList();
        var o = new Dictionary<string, Entity?>();
        foreach (var e in m.OfClass(FurnitureModule.Class))
        {
            var p = Args.PointOf(e.Attrs["at"]);
            var storey = Spatial.StoreyOf(m, e.Id)?.Id;
            o[e.Id] = rooms.FirstOrDefault(r => r.Storey == storey && r.Outline!.Holds(p)).Room;
        }
        // Furniture modelled freely (decision 1203): by the middle of its body.
        foreach (var e in ModelledFurniture.All(m))
        {
            var storey = ModelledFurniture.StoreyOf(m, e)?.Id;
            o[e.Id] = ModelledFurniture.Point(q, e) is { } p ? rooms.FirstOrDefault(r => r.Storey == storey && r.Outline!.Holds(p)).Room : null;
        }
        return o;
    }

    /// <summary>The room one piece stands in, as <see cref="Of"/> finds it.</summary>
    public static Entity? Of(IQueryContext q, Entity e)
    {
        var m = q.Model;
        var modelled = e.Class != FurnitureModule.Class;
        if (modelled && ModelledFurniture.Point(q, e) is null) return null;
        var p = modelled ? ModelledFurniture.Point(q, e)!.Value : Args.PointOf(e.Attrs["at"]);
        var storey = (modelled ? ModelledFurniture.StoreyOf(m, e) : Spatial.StoreyOf(m, e.Id))?.Id;
        return m.OfClass(Rooms.Class).Where(r => Spatial.StoreyOf(m, r.Id)?.Id == storey).FirstOrDefault(r => Rooms.Of(r, m, id => q.Geometry(id))?.Holds(p) == true);
    }

    public static string Label(Entity? room) => room == null ? "" : room.Str("number") is { Length: > 0 } n ? $"{n} {room.Name}" : room.Name;

    /// <summary>A kind's label; a kitchen's with its layout when it is not the straight one.</summary>
    public static string KindLabel(Spec s) => s.Kind.Key == FurnitureModels.Key ? $"{FurnitureModels.Of(s).Group} · {FurnitureModels.Of(s).Name}" : s.Kind.Key == Casework.Key ? $"{s.Kind.Label} · {Casework.Label(s)}" : s.Kind.Key == "kitchen" && KitchenLayouts.Of(s) is var l && l != "one-wall" ? $"{s.Kind.Label} · {KitchenLayouts.Label(l)}" : s.Kind.Label;

    public static string Mm(double v) => Lapin.Model.Numbers.Mm(v);

    public static string Size(Entity e, Spec s) => s.Kind.Key == "kitchen"
        ? $"{Mm(e.NumOrNull("length") ?? s.W)} × {Mm(KitchenLayouts.Depth(s))} × {Mm(s.H)}"
        : s.Kind.Key == FurnitureModels.Key && FurnitureModels.SizeOf(s, FurnitureModels.Of(s)) is var m ? $"{Mm(m.W)} × {Mm(m.D)} × {Mm(m.H)}"
        : $"{Mm(s.W)} × {Mm(s.D)} × {Mm(s.H)}";
}

/// <summary>The furniture schedule: a row per type (a kitchen per length too), its kind, size, how many and the rooms they stand in; the total.</summary>
public sealed class FurnitureSchedule : IScheduleSource
{
    public string Kind => "furniture";
    public string Label => "Furniture schedule";

    /// <summary>
    /// What the schedule shows of a piece (its type's), as fields, and the field schedule that gives the same table (audit S1):
    /// a row per type and size, in the kinds' order, how many and the rooms they stand in, the count under them.
    /// </summary>
    public static void RegisterTemplate(IModuleRegistry r)
    {
        static Spec SpecOf(IModelView m, Entity e) => new(FurnitureModule.TypeOf(m, e)?.Attrs["spec"] as JsonObject);
        DerivedFields.Add(FurnitureModule.Class, new DerivedField("furnitureKind", "Furniture: kind", (m, e) => FurnitureRooms.KindLabel(SpecOf(m, e))));
        DerivedFields.Add(FurnitureModule.Class, new DerivedField("furnitureKindOrder", "Furniture: kind's place in the list", (m, e) => FurnitureKinds.All.ToList().IndexOf(SpecOf(m, e).Kind).ToString(CultureInfo.InvariantCulture)));
        DerivedFields.Add(FurnitureModule.Class, new DerivedField("furnitureSize", "Furniture: size (mm)", (m, e) => FurnitureRooms.Size(e, SpecOf(m, e))));
        DerivedFields.AddQueried(FurnitureModule.Class, new QueriedField("furnitureRoom", "Furniture: the room it stands in (number and name)", (q, e) => FurnitureRooms.Label(FurnitureRooms.Of(q, e)) is { Length: > 0 } l ? l : null));
        // Furniture modelled freely (decision 1203): a classed group or component, a Studio solid classed Furniture; the same fields.
        foreach (var cls in new[] { Groups.Class, ModelledFurniture.StudioClass })
        {
            DerivedFields.AddQueried(cls, new QueriedField("furnitureKind", "Furniture: kind", (q, e) => ModelledFurniture.Is(q.Model, e) ? ModelledFurniture.Kind(q.Model, e) : null));
            DerivedFields.AddQueried(cls, new QueriedField("furnitureKindOrder", "Furniture: kind's place in the list", (q, e) => ModelledFurniture.Is(q.Model, e) ? FurnitureKinds.All.Count().ToString(CultureInfo.InvariantCulture) : null));
            DerivedFields.AddQueried(cls, new QueriedField("furnitureSize", "Furniture: size (mm)", (q, e) => ModelledFurniture.Is(q.Model, e) ? ModelledFurniture.Size(q, e) : null));
            DerivedFields.AddQueried(cls, new QueriedField("furnitureRoom", "Furniture: the room it stands in (number and name)", (q, e) => ModelledFurniture.Is(q.Model, e) && FurnitureRooms.Label(FurnitureRooms.Of(q, e)) is { Length: > 0 } l ? l : null));
        }
        r.Service(ShippedScheduleTemplate.Of("furniture", "Furniture schedule", "furniture", """
            {
              "filter": { "classes": ["IfcFurniture", "IfcFurnishingElement"] },
              "groupBy": ["type", "furnitureSize"], "groupColumns": false, "count": false, "totals": "always",
              "sort": ["furnitureKindOrder", "type"],
              "columns": [
                { "field": "type", "heading": "Type", "aggregate": "first" },
                { "field": "furnitureKind", "heading": "Kind", "aggregate": "first" },
                { "field": "furnitureSize", "heading": "Size (mm)", "aggregate": "first" },
                { "field": "class", "heading": "Count", "aggregate": "rows" },
                { "field": "furnitureRoom", "heading": "Rooms", "aggregate": "list" }
              ]
            }
            """));
    }

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rooms = FurnitureRooms.Of(q);
        var groups = m.OfClass(FurnitureModule.Class)
            .Select(e => (E: e, T: FurnitureModule.TypeOf(m, e)))
            .GroupBy(x => (x.T?.Id ?? "", Size: FurnitureRooms.Size(x.E, new Spec(x.T?.Attrs["spec"] as JsonObject))))
            .Select(g =>
            {
                var s = new Spec(g.First().T?.Attrs["spec"] as JsonObject);
                var where = g.Select(x => FurnitureRooms.Label(rooms.GetValueOrDefault(x.E.Id))).Where(x => x.Length > 0).Distinct().OrderBy(x => x, StringComparer.Ordinal);
                return (Group: FurnitureKinds.All.ToList().IndexOf(s.Kind), Row: (IReadOnlyList<string>)[g.First().T?.Name ?? g.First().E.Name, FurnitureRooms.KindLabel(s), g.Key.Size, g.Count().ToString(CultureInfo.InvariantCulture), string.Join(", ", where)], Key: g.First().T?.Id);
            })
            // Furniture modelled freely (decision 1203): after the module's kinds, a row per type and size.
            .Concat(ModelledFurniture.All(m).Select(e => (E: e, Type: ModelledFurniture.TypeName(m, e), Size: ModelledFurniture.Size(q, e)))
                .GroupBy(x => (x.Type, x.Size))
                .Select(g =>
                {
                    var where = g.Select(x => FurnitureRooms.Label(rooms.GetValueOrDefault(x.E.Id))).Where(x => x.Length > 0).Distinct().OrderBy(x => x, StringComparer.Ordinal);
                    return (Group: int.MaxValue, Row: (IReadOnlyList<string>)[g.Key.Type, ModelledFurniture.Kind(m, g.First().E), g.Key.Size, g.Count().ToString(CultureInfo.InvariantCulture), string.Join(", ", where)], Key: (string?)g.First().E.Id);
                }))
            .OrderBy(x => x.Group).ThenBy(x => x.Row[0], StringComparer.Ordinal).ToList();
        var rows = groups.Select(x => x.Row).ToList();
        var keys = groups.Select(x => x.Key).ToList();
        if (rows.Count > 0) { rows.Add(["Total", "", "", groups.Sum(x => int.Parse(x.Row[3], CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture), ""]); keys.Add(null); }
        return new ScheduleGrid(Label, ["Type", "Kind", "Size (mm)", "Count", "Rooms"], rows, keys);
    }
}

/// <summary>Furniture by room: each room (in its storey's order, then by number) with each type standing in it and how many; the pieces in no room last.</summary>
public sealed class FurnitureByRoom : IScheduleSource
{
    public string Kind => "furnitureRooms";
    public string Label => "Furniture by room";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rooms = FurnitureRooms.Of(q);
        var storeys = Spatial.Storeys(m).Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var rows = new List<IReadOnlyList<string>>();
        var byRoom = m.OfClass(FurnitureModule.Class).Concat(ModelledFurniture.All(m)).GroupBy(e => rooms.GetValueOrDefault(e.Id)?.Id ?? "")
            .OrderBy(g => g.Key == "" ? 1 : 0)
            .ThenBy(g => g.Key == "" ? 0 : storeys.GetValueOrDefault(Spatial.StoreyOf(m, g.Key)?.Id ?? "", 99))
            .ThenBy(g => g.Key == "" ? "" : m.Get(g.Key)?.Str("number") ?? "", StringComparer.Ordinal);
        foreach (var g in byRoom)
        {
            var room = g.Key == "" ? null : m.Get(g.Key);
            var label = room == null ? "(no room)" : FurnitureRooms.Label(room);
            var first = true;
            foreach (var t in g.GroupBy(e => e.Class != FurnitureModule.Class ? "modelled:" + ModelledFurniture.TypeName(m, e) : FurnitureModule.TypeOf(m, e)?.Id ?? e.Id).OrderBy(t => t.First().Name, StringComparer.Ordinal))
            {
                // Furniture modelled freely (decision 1203): its type's name and kind.
                if (t.First().Class != FurnitureModule.Class)
                {
                    rows.Add([first ? label : "", ModelledFurniture.TypeName(m, t.First()), ModelledFurniture.Kind(m, t.First()), t.Count().ToString(CultureInfo.InvariantCulture)]);
                    first = false;
                    continue;
                }
                var s = new Spec(FurnitureModule.TypeOf(m, t.First())?.Attrs["spec"] as JsonObject);
                rows.Add([first ? label : "", t.First().Name, FurnitureRooms.KindLabel(s), t.Count().ToString(CultureInfo.InvariantCulture)]);
                first = false;
            }
        }
        return new ScheduleGrid(Label, ["Room", "Type", "Kind", "Count"], rows);
    }
}

/// <summary>
/// The kitchen units (decision 472): for each kitchen, its units from the left as seen from its front, base line then
/// wall line, with their kind, width, height and front (the ones its type lays, and those the rest of its run is split into).
/// </summary>
public sealed class KitchenUnitsSchedule : IScheduleSource
{
    public string Kind => "kitchenUnits";
    public string Label => "Kitchen units";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rooms = FurnitureRooms.Of(q);
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var e in m.OfClass(FurnitureModule.Class).OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            var s = new Spec(FurnitureModule.TypeOf(m, e)?.Attrs["spec"] as JsonObject);
            if (s.Kind.Key != "kitchen") continue;
            var b = new Builder(new Vec2(0, 0), 0, 0, e.Bool("mirror") ^ FurnitureBodies.Handed(s));
            FurnitureBodies.Build(b, s, e.NumOrNull("length"));
            var label = FurnitureRooms.Label(rooms.GetValueOrDefault(e.Id)) is { Length: > 0 } room ? $"{e.Name} ({room})" : e.Name;
            var first = true;
            foreach (var u in b.Units)
            {
                rows.Add([first ? label : "", u.Line, u.Index.ToString(CultureInfo.InvariantCulture), u.Kind, FurnitureRooms.Mm(u.Width), u.Height > 0 ? FurnitureRooms.Mm(u.Height) : "", u.Detail]);
                keys.Add(e.Id);
                first = false;
            }
        }
        return new ScheduleGrid(Label, ["Kitchen", "Line", "No.", "Unit", "Width (mm)", "Height (mm)", "Front / appliance"], rows, keys);
    }
}

/// <summary>
/// The cut list (decision 475): for each casework type the project places, its boards then its fronts, a row per part,
/// carcass and size (length along the grain × width × thickness, whole millimetres) with its material and how many the
/// pieces of the type take. Hardware (runners, hinges, legs, handles) is not listed.
/// </summary>
public sealed class CutListSchedule : IScheduleSource
{
    public string Kind => "cutList";
    public string Label => "Cut list";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        var types = m.OfClass(FurnitureModule.Class)
            .Select(e => FurnitureModule.TypeOf(m, e)).Where(t => t != null).GroupBy(t => t!.Id)
            .Select(g => (Type: g.First()!, Count: g.Count()))
            .Where(x => new Spec(x.Type.Attrs["spec"] as JsonObject).Kind.Key == Casework.Key)
            .OrderBy(x => x.Type.Name, StringComparer.Ordinal);
        foreach (var (type, count) in types)
        {
            var s = new Spec(type.Attrs["spec"] as JsonObject);
            var b = new Builder(new Vec2(0, 0), 0, 0, false);
            FurnitureBodies.Build(b, s);
            var first = true;
            foreach (var front in new[] { false, true })
                foreach (var g in b.Boards.Where(x => x.Front == front)
                    .GroupBy(x => (x.Part, x.Carcass, x.Role, L: FurnitureRooms.Mm(x.Length), W: FurnitureRooms.Mm(x.Width), T: FurnitureRooms.Mm(x.Thickness))))
                {
                    var k = g.Key;
                    rows.Add([first ? type.Name : "", front ? "Fronts" : "Boards", k.Part, k.Carcass > 0 ? k.Carcass.ToString(CultureInfo.InvariantCulture) : "", k.L, k.W, k.T,
                        s.MaterialName(k.Role), (g.Count() * count).ToString(CultureInfo.InvariantCulture)]);
                    keys.Add(type.Id);
                    first = false;
                }
        }
        return new ScheduleGrid(Label, ["Type", "Group", "Part", "Carcass", "Length (mm)", "Width (mm)", "Thickness (mm)", "Material", "Count"], rows, keys);
    }
}
