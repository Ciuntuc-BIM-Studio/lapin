using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A door's or window's data as free text (report #76): U-value, g-value, safety glass, fire rating and fittings, and a few
/// parameters of the user's own ("sauna window", "frosted glass"). They are the user's parameters of the type, with an element's
/// own value over its type's, so tags (<c>{U-value}</c>), schedules and the properties panel read them as they read any;
/// the fire rating is <c>Pset_DoorCommon</c> / <c>Pset_WindowCommon</c>'s FireRating, the rest are in <c>Lapin_Joinery</c>.
/// IFC takes the U-value as ThermalTransmittance when it reads as a number (<see cref="JoineryDataSets"/>).
/// </summary>
public static class JoineryData
{
    /// <summary>The set the data is written to in IFC; the user's, so never „Pset_”.</summary>
    public const string Set = "Lapin_Joinery";

    /// <summary>The fixed fields: the command's key, the parameter's name.</summary>
    public static readonly (string Key, string Name)[] Fields =
    [
        ("uValue", "U-value"), ("gValue", "g-value"), ("safetyGlass", "Safety glass"), ("fireRating", "FireRating"), ("fittings", "Fittings"),
    ];

    /// <summary>The set a field is written to for an entity: the fire rating in the class's common set, the rest in <see cref="Set"/>.</summary>
    public static string SetOf(string key, string ifcClass) => key == "fireRating" ? (ifcClass is IfcClass.Door or IfcClass.DoorType ? "Pset_DoorCommon" : "Pset_WindowCommon") : Set;

    /// <summary>The data layer itself (<see cref="TypeDataLayer"/>), shared with the wall types' (<see cref="WallData"/>).</summary>
    public static readonly TypeDataLayer Layer = new(Set, Fields, SetOf);

    /// <summary>A stored data value of an entity (its type's when it has none of its own).</summary>
    public static string? Get(IModelView m, Entity e, string key) => Layer.Get(m, e, key);

    /// <summary>Writes the data to a type or an element (<see cref="TypeDataLayer.Apply"/>).</summary>
    public static void Apply(IEdit edit, Entity target, JsonObject? data, JsonArray? extras) => Layer.Apply(edit, target, data, extras);

    /// <summary>A U-value as text reads as a number: its leading number, a comma taken as the decimal point ("1,1 W/m²K" is 1.1); null when it does not.</summary>
    public static double? Parse(string? text) => TypeDataLayer.Parse(text);

    /// <summary>Whether the type or the element has any of the data: only then are the common set's computed properties written.</summary>
    public static bool Any(IModelView m, Entity e) => Layer.Any(m, e);
}

/// <summary>
/// A door's or window's standard properties from its data (report #76): ThermalTransmittance when the U-value reads as a number,
/// and for a window GlazingAreaFraction (the glass's share of the opening). Written only for elements that have data, so a project
/// without any exports as it did.
/// </summary>
sealed class JoineryDataSets : IIfcElementSets
{
    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        if (element.Class is not (IfcClass.Door or IfcClass.Window)) yield break;
        // The glazing's build-up (forum topic 34) as IFC's Pset_DoorWindowGlazingType names it: the panes, the first three's
        // thicknesses, laminated or not; the g-value as its solar heat gain when it reads as a ratio.
        if (Openings.SpecOf(model, element.Id) is { Frameless: null } gs && GlazingBuildUp.Parse(gs.Sash.Glazing) is { } g)
        {
            var glazing = new List<IfcStandardProperty> { new("GlassLayers", "IFCCOUNTMEASURE", g.Panes.Count) };
            for (var i = 0; i < Math.Min(3, g.Panes.Count); i++) glazing.Add(new($"GlassThickness{i + 1}", "IFCPOSITIVELENGTHMEASURE", Math.Round(g.Panes[i], 5)));
            glazing.Add(new("IsLaminated", "IFCBOOLEAN", g.Laminated));
            if (JoineryData.Parse(JoineryData.Get(model, element, "gValue")) is { } gv && gv <= 1) glazing.Add(new("SolarHeatGainTransmittance", "IFCNORMALISEDRATIOMEASURE", gv));
            yield return new IfcStandardSet("Pset_DoorWindowGlazingType", glazing);
        }
        var props = new List<IfcStandardProperty>();
        if (JoineryData.Any(model, element))
        {
            if (JoineryData.Parse(JoineryData.Get(model, element, "uValue")) is { } u) props.Add(new("ThermalTransmittance", "IFCTHERMALTRANSMITTANCEMEASURE", u));
            if (element.Class == IfcClass.Window && Openings.SpecOf(model, element.Id) is { } spec && spec.Width * spec.Height > 1e-9)
            {
                var glass = Joinery.Boxes(spec).Where(b => b.Role == "glass").Sum(b => (b.Max.X - b.Min.X) * (b.Max.Z - b.Min.Z));
                if (glass > 0) props.Add(new("GlazingAreaFraction", "IFCNORMALISEDRATIOMEASURE", Math.Round(Math.Min(1, glass / (spec.Width * spec.Height)), 4)));
            }
        }
        // How it is worked, when its type's classification says it (decision 943): HasDrive, automatic or motorised.
        if (Openings.SpecOf(model, element.Id)?.Classification?.OperationMode is { } mode) props.Add(new("HasDrive", "IFCBOOLEAN", mode == "automatic"));
        if (props.Count > 0) yield return new IfcStandardSet(element.Class == IfcClass.Door ? "Pset_DoorCommon" : "Pset_WindowCommon", props);
    }
}
