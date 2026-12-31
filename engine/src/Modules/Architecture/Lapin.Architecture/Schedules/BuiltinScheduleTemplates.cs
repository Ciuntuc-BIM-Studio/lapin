using System.Globalization;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Schedules;

/// <summary>
/// The room, door, window and wall type schedules as field schedules a user can change (docs/plan-schedules-2.md, S5, decision
/// 4884): shipped templates that give the fixed schedules' tables, offered beside them in New schedule from a template (their
/// kind is null, so the ribbon's buttons and the browser's list still make the fixed ones, unchanged). The fields they read are
/// worked out here, on every ask, the way the fixed schedules work them out; the differences a field schedule cannot give
/// (columns of their own per storey or per parameter, the layer rows) are written beside the tests
/// (<c>ShippedScheduleTemplateTests</c>).
/// </summary>
public static class BuiltinScheduleTemplates
{
    static string Mm(double m) => Math.Round(m * 1000).ToString(CultureInfo.InvariantCulture);

    public static void Register(IModuleRegistry r)
    {
        RegisterRooms(r);
        RegisterJoinery(r);
        RegisterWallTypes(r);
    }

    // ------------------------------------------------------------ rooms

    static void RegisterRooms(IModuleRegistry r)
    {
        // The order of the storeys, lowest first (the room schedule's order), and the measures the room schedule writes: the net
        // area as the project shows it (its rounding step), the perimeter, the height and the net volume.
        DerivedFields.Add(Rooms.Class, new("roomStoreyOrder", "Room: its storey's place, lowest first", (m, e) =>
            Spatial.StoreyOf(m, e.Id) is { } s ? Spatial.Storeys(m).Select(x => x.Id).ToList().IndexOf(s.Id).ToString(CultureInfo.InvariantCulture) : null));
        DerivedFields.Add(Rooms.Class, new("roomHeight", "Room: height (m)", (m, e) => DerivedFields.Number(Rooms.HeightOf(e, m))));
        static Rooms.RoomMeasures? Measures(IQueryContext q, Entity e) => Rooms.Of(e, q.Model, q.Geometry) is { } o ? Rooms.MeasuresOf(e, o, q.Model) : null;
        DerivedFields.AddQueried(Rooms.Class, new("roomArea", "Room: area as the project shows it (m²)", (q, e) =>
        {
            if (Measures(q, e) is not { } x) return null;
            var book = DraftingResources.Book(q.Model);
            return DerivedFields.Number(AreaRounding.Shown(x.NetArea, book.AreaRounding, ProjectQuantities.AreaUnit(book)));
        }));
        DerivedFields.AddQueried(Rooms.Class, new("roomPerimeter", "Room: perimeter (m)", (q, e) => Measures(q, e) is { } x ? DerivedFields.Number(x.Perimeter) : null));
        DerivedFields.AddQueried(Rooms.Class, new("roomVolume", "Room: volume (m³)", (q, e) => Measures(q, e) is { } x ? DerivedFields.Number(x.NetVolume) : null));
        r.Service(ShippedScheduleTemplate.Of("roomList", "Room list", null, """
            {
              "filter": { "classes": ["IfcSpace"] },
              "totals": "always",
              "sort": ["roomStoreyOrder", "number"],
              "columns": [
                { "field": "storey.name", "heading": "Storey", "aggregate": "first" },
                { "field": "number", "heading": "Number", "aggregate": "first" },
                { "field": "name", "heading": "Name", "aggregate": "first" },
                { "field": "function", "heading": "Function", "aggregate": "first" },
                { "field": "department", "heading": "Department", "aggregate": "first" },
                { "field": "roomArea", "heading": "Area (m²)", "aggregate": "sum", "decimals": 2 },
                { "field": "roomPerimeter", "heading": "Perimeter (m)", "aggregate": "first", "decimals": 2 },
                { "field": "roomHeight", "heading": "Height (m)", "aggregate": "first", "decimals": 2 },
                { "field": "roomVolume", "heading": "Volume (m³)", "aggregate": "first", "decimals": 2 }
              ]
            }
            """));
    }

    // ------------------------------------------------------------ doors and windows

    static void RegisterJoinery(IModuleRegistry r)
    {
        foreach (var cls in new[] { IfcClass.Door, IfcClass.Window })
        {
            // The joinery schedule's line it is counted on (its type's, its mirror image's, its own size's) and that line's cells.
            DerivedFields.Add(cls, new("joineryLine", "Joinery schedule: its line (type, mirror image or size)", (m, e) => Schedules.LineOf(m, e)?.Key));
            DerivedFields.Add(cls, new("joineryMark", "Joinery schedule: mark", (m, e) => Schedules.LineOf(m, e)?.Mark));
            DerivedFields.Add(cls, new("joineryName", "Joinery schedule: name", (m, e) => Schedules.LineOf(m, e)?.Name));
            DerivedFields.Add(cls, new("joineryWidth", "Joinery schedule: width (mm)", (m, e) => Schedules.LineOf(m, e) is { } l ? Mm(l.Spec?.Width ?? 0) : null));
            DerivedFields.Add(cls, new("joineryHeight", "Joinery schedule: height (mm)", (m, e) => Schedules.LineOf(m, e) is { } l ? Mm(l.Spec?.Height ?? 0) : null));
            DerivedFields.Add(cls, new("joineryOpening", "Joinery schedule: opening", (m, e) => Schedules.LineOf(m, e) is { } l ? l.Spec == null ? "—" : ScheduleLayout.OperationText(l.Spec) : null));
            DerivedFields.Add(cls, new("joinerySill", "Joinery schedule: sill height (mm)", (m, e) => Schedules.LineOf(m, e) is { Kind: "window", Spec: { } s } ? Mm(s.SillHeight) : null));
            DerivedFields.Add(cls, new("joineryU", "Joinery schedule: U (W/m²K)", (m, e) => Schedules.LineOf(m, e) is { } l
                ? Schedules.ParamsOf(m, l.Type, e).Where(p => TagText.Squash(p.Key) == "uvalue" && p.Value.Length > 0).Select(p => p.Value).FirstOrDefault()
                  ?? l.Spec?.ThermalTransmittance?.ToString(CultureInfo.InvariantCulture)
                : null));
            DerivedFields.Add(cls, new("joineryFire", "Joinery schedule: fire rating", (m, e) => Schedules.LineOf(m, e) is { } l
                ? Schedules.ParamsOf(m, l.Type, e).Where(p => Schedules.IsFireRating(p.Key) && p.Value.Length > 0).Select(p => p.Value).FirstOrDefault()
                : null));
        }
        r.Service(ShippedScheduleTemplate.Of("doorList", "Door list", null, JoineryTemplate("IfcDoor")));
        r.Service(ShippedScheduleTemplate.Of("windowList", "Window list", null, JoineryTemplate("IfcWindow")));
    }

    /// <summary>The door or window schedule's list without its cards: a line per type (its mirror image, its own sizes), by mark then width.</summary>
    static string JoineryTemplate(string cls) => $$"""
        {
          "filter": { "classes": ["{{cls}}"], "conditions": [{ "field": "joineryLine", "op": "exists" }] },
          "groupBy": ["joineryLine"], "groupColumns": false, "count": false, "totals": false,
          "sort": ["joineryMark", "joineryWidth"],
          "columns": [
            { "field": "joineryMark", "heading": "Mark", "aggregate": "first" },
            { "field": "joineryName", "heading": "Name", "aggregate": "first" },
            { "field": "joineryWidth", "heading": "Width (mm)", "aggregate": "first" },
            { "field": "joineryHeight", "heading": "Height (mm)", "aggregate": "first" },
            { "field": "joineryOpening", "heading": "Opening", "aggregate": "first" },
            { "field": "joinerySill", "heading": "Sill", "aggregate": "first" },
            { "field": "class", "heading": "Total", "aggregate": "rows" },
            { "field": "joineryU", "heading": "U", "aggregate": "list" },
            { "field": "joineryFire", "heading": "Fire", "aggregate": "list" }
          ]
        }
        """;

    // ------------------------------------------------------------ wall types

    static void RegisterWallTypes(IModuleRegistry r)
    {
        // A wall's type as the type assemblies schedule writes it: its mark, its total thickness, its R and U from its layers.
        static Entity? WallType(IModelView m, Entity e) => m.RelatingOf(e.Id, IfcClass.RelDefinesByType) is { Class: IfcClass.WallType } t ? t : null;
        DerivedFields.Add(IfcClass.Wall, new("wallTypeMark", "Wall type: mark", (m, e) => WallType(m, e)?.Str("mark")));
        DerivedFields.Add(IfcClass.Wall, new("wallTypeThickness", "Wall type: total thickness (mm)", (m, e) => WallType(m, e) is { } t
            ? Math.Round(LayerSets.LayersOf(m, t.Id).Sum(l => l.Thickness) * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture) : null));
        DerivedFields.Add(IfcClass.Wall, new("wallTypeR", "Wall type: R (m²K/W)", (m, e) => WallType(m, e) is { } t && Thermal.Of(m, t) is { Complete: true } th ? DerivedFields.Number(th.RTotal) : null));
        DerivedFields.Add(IfcClass.Wall, new("wallTypeU", "Wall type: U (W/m²K)", (m, e) => WallType(m, e) is { } t && Thermal.Of(m, t) is { } th ? th.U is { } u ? DerivedFields.Number(u) : "incomplete" : null));
        r.Service(ShippedScheduleTemplate.Of("wallTypeList", "Wall type list", null, """
            {
              "filter": { "classes": ["IfcWall"], "conditions": [{ "field": "wallTypeThickness", "op": "exists" }] },
              "groupBy": ["type"], "groupColumns": false, "count": false, "totals": false,
              "sort": ["type"],
              "columns": [
                { "field": "class", "heading": "Kind", "aggregate": "first" },
                { "field": "type", "heading": "Type", "aggregate": "first" },
                { "field": "wallTypeMark", "heading": "Mark", "aggregate": "first" },
                { "field": "wallTypeThickness", "heading": "Thickness (mm)", "aggregate": "first" },
                { "field": "class", "heading": "Elements", "aggregate": "rows" },
                { "field": "wallTypeR", "heading": "R (m²K/W)", "aggregate": "first", "decimals": 3 },
                { "field": "wallTypeU", "heading": "U (W/m²K)", "aggregate": "first", "decimals": 3 }
              ]
            }
            """));
    }
}
