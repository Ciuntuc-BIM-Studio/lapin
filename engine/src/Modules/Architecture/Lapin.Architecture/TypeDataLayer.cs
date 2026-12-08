using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A type's data as free text (report #76 for doors and windows, forum topic 411 for walls): a few fixed fields and parameters of
/// the user's own, stored as the user's parameters of the type, an element's own value over its type's, so tags, schedules and the
/// properties panel read them as they read any. Each fixed field is written to <see cref="Set"/> (the user's set, never „Pset_”)
/// or, where IFC has a standard property for it, to the class's common set (<see cref="SetOf"/>).
/// </summary>
public sealed class TypeDataLayer(string set, (string Key, string Name)[] fields, Func<string, string, string> setOf)
{
    /// <summary>The set the data is written to in IFC.</summary>
    public string Set => set;

    /// <summary>The fixed fields: the command's key, the parameter's name.</summary>
    public IReadOnlyList<(string Key, string Name)> Fields => fields;

    /// <summary>The set a field is written to for an entity of a class.</summary>
    public string SetOf(string key, string ifcClass) => setOf(key, ifcClass);

    bool IsFixed(string name) => fields.Any(f => TagText.Squash(f.Name) == TagText.Squash(name));

    /// <summary>A stored data value of an entity (its type's when it has none of its own).</summary>
    public string? Get(IModelView m, Entity e, string key)
    {
        var (_, name) = fields.First(f => f.Key == key);
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        return Of(e, key, name) ?? Of(type, key, name);
    }

    string? Of(Entity? e, string key, string name)
    {
        if (e == null) return null;
        var pset = SetOf(key, e.Class);
        return (e.Attrs["params"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(p => Params.Same(p, pset, name)) is { } p && ((string?)p["value"]) is { Length: > 0 } v ? v : null;
    }

    /// <summary>
    /// Writes the data to a type or an element: each key present in <paramref name="data"/> is set to its text (empty or null: taken off,
    /// so an element falls back to its type's); with <paramref name="extras"/> ([{name, value}]) the extra parameters are exactly those.
    /// </summary>
    public void Apply(IEdit edit, Entity target, JsonObject? data, JsonArray? extras)
    {
        var list = target.Attrs["params"] is JsonArray old ? (JsonArray)old.DeepClone() : [];
        void Remove(string? pset, string name)
        {
            foreach (var p in list.OfType<JsonObject>().Where(p => Params.Same(p, pset, name)).ToList()) list.Remove(p);
        }
        void Put(string? pset, string name, string value)
        {
            Remove(pset, name);
            var entry = new JsonObject { ["name"] = name, ["kind"] = "text", ["value"] = value };
            if (pset != null) entry["pset"] = pset;
            list.Add((JsonNode)entry);
        }
        foreach (var (key, name) in fields)
        {
            if (data == null || !data.ContainsKey(key)) continue;
            var pset = SetOf(key, target.Class);
            var text = ((string?)data[key])?.Trim();
            if (string.IsNullOrEmpty(text)) Remove(pset, name); else Put(pset, name, text);
        }
        if (extras != null)
        {
            foreach (var p in list.OfType<JsonObject>().Where(p => Params.SetOf(p) == set && !IsFixed((string?)p["name"] ?? "")).ToList()) list.Remove(p);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in extras)
            {
                var name = ((string?)n?["name"])?.Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (IsFixed(name)) throw new CommandException($"„{name}” is one of the fields above.");
                if (!seen.Add(name)) throw new CommandException($"„{name}” is there twice.");
                Put(set, name, ((string?)n!["value"])?.Trim() ?? "");
            }
        }
        var attrs = target.CloneAttrs();
        if (list.Count == 0) attrs.Remove("params"); else attrs["params"] = list;
        edit.Replace(target.With(attrs: attrs));
    }

    static readonly Regex Number = new(@"^\s*[-+]?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

    /// <summary>A value as text reads as a number: its leading number, a comma taken as the decimal point ("1,1 W/m²K" is 1.1); null when it does not.</summary>
    public static double? Parse(string? text)
    {
        if (text == null || Number.Match(text) is not { Success: true } m) return null;
        return double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0 ? v : null;
    }

    /// <summary>Whether the type or the element has any of the data.</summary>
    public bool Any(IModelView m, Entity e)
    {
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        bool Has(Entity? x) => x != null && (x.Attrs["params"] as JsonArray)?.OfType<JsonObject>().Any(p => Params.SetOf(p) == set || fields.Any(f => Params.Same(p, SetOf(f.Key, x.Class), f.Name))) == true;
        return Has(e) || Has(type);
    }
}

/// <summary>
/// A wall type's assembly data (forum topic 411, decision 1670): U-value, Rw (weighted sound reduction index), fire classification,
/// vapour control, and rows of the user's own, as free text on the type with an element's own value over it — the door and window
/// data layer (<see cref="JoineryData"/>) for walls. The fire rating is <c>Pset_WallCommon</c>'s FireRating, the rest are in
/// <c>Lapin_Wall</c>. A U-value left empty is the one worked out from the layers (<see cref="Thermal"/>, forum topic 412), which
/// tags read as {U-value} too; one typed as a number wins there and in IFC's ThermalTransmittance; Rw is also written as the common
/// set's AcousticRating (<see cref="WallDataSets"/>).
/// </summary>
public static class WallData
{
    /// <summary>The set the data is written to in IFC; the user's, so never „Pset_”.</summary>
    public const string Set = "Lapin_Wall";

    /// <summary>The fixed fields: the command's key, the parameter's name.</summary>
    public static readonly (string Key, string Name)[] Fields =
    [
        ("uValue", "U-value"), ("rw", "Rw"), ("fireRating", "FireRating"), ("vapourControl", "Vapour control"),
    ];

    /// <summary>The set a field is written to: the fire rating in Pset_WallCommon, the rest in <see cref="Set"/>.</summary>
    public static string SetOf(string key, string ifcClass) => key == "fireRating" ? "Pset_WallCommon" : Set;

    public static readonly TypeDataLayer Layer = new(Set, Fields, SetOf);
}

/// <summary>A wall's Pset_WallCommon AcousticRating from its Rw (forum topic 411), when the wall or its type has one; the user's own AcousticRating wins.</summary>
sealed class WallDataSets : IIfcElementSets
{
    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        if (element.Class != IfcClass.Wall || WallData.Layer.Get(model, element, "rw") is not { } rw) yield break;
        yield return new IfcStandardSet("Pset_WallCommon", [new("AcousticRating", "IFCLABEL", rw)]);
    }
}
