using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A structure type changed after it was made (report #42: a size typed
/// wrong): a column's or a beam's section and height, a strip foundation's
/// stem, footing, core and bottom, a pad footing's steps and bottom, the name,
/// the material.
/// The elements of the type follow it. A type still named after its size
/// takes the new size's name, unless a name is given; elements named as
/// their type are renamed with it.
/// </summary>
public static class StructureTypes
{
    /// <summary>The name a type is given from its size when it is made without one, in the project's length unit (<see cref="SizeNames"/>).</summary>
    public static string? AutoName(IModelView m, Entity type) => AutoName(m, type, SizeNames.Unit(m));

    /// <summary>The name a type is given from its size, its sizes in <paramref name="unit"/> (mm, cm or m).</summary>
    public static string? AutoName(IModelView m, Entity type, string unit) => type.Class switch
    {
        IfcClass.ColumnType => Section.From(type.Attrs["section"]) is { } s ? $"Column {SizeNames.Of(s, unit)}" : null,
        IfcClass.BeamType => Section.From(type.Attrs["section"]) is { } s ? $"Beam {SizeNames.Of(s, unit)}" : null,
        IfcClass.FootingType when StripFootings.ProfileOf(m, type) is { } p => $"SF {p.Name}",
        IfcClass.FootingType when StripFootings.IsStrip(type) => LayerSets.LayersOf(m, type.Id) is { Count: > 0 } layers
            ? $"SF {SizeNames.Length((layers.FirstOrDefault(l => l.Core) ?? layers.MaxBy(l => l.Thickness)!).Thickness, unit)}" : null,
        IfcClass.PileType => Section.From(type.Attrs["section"]) is { } ps ? Piles.AutoName(ps, type.Num("length", 12), unit) : null,
        IfcClass.FootingType when PadFootings.IsPad(type) => PadFootings.Steps(type) is { Count: > 0 } steps ? PadFootings.AutoName(steps[0], unit) : null,
        _ => null,
    };

    /// <summary>The unit a type's name is still its size in (a name made before the project's unit changed too), or null when it is named otherwise.</summary>
    public static string? NamedAfterSize(IModelView m, Entity type) => SizeNames.Units.FirstOrDefault(u => AutoName(m, type, u) == type.Name);

    /// <summary>The material named in the arguments, or <paramref name="fallback"/> when none (or an empty one) is.</summary>
    public static string MaterialOr(string? material, string fallback) => !string.IsNullOrWhiteSpace(material) ? material.Trim() : fallback;

    /// <summary>An element put on a type (structure.setType, and the optimisation's Apply): a column, beam, pile or footing on a type of its kind.</summary>
    public static void SetType(ICommandContext ctx, Entity e, Entity type)
    {
        var fits = (e.Class, type.Class) switch
        {
            (IfcClass.Column, IfcClass.ColumnType) or (IfcClass.Beam, IfcClass.BeamType) or (IfcClass.Pile, IfcClass.PileType) => true,
            // A pad (or a pile cap, decision 1018) stands at a point, a strip along an axis.
            (IfcClass.Footing, IfcClass.FootingType) => (e.Attrs["at"] != null) == PadFootings.IsPad(type),
            _ => false,
        };
        if (!fits) throw new CommandException($"„{type.Name}” is not a type for „{e.Name}”.");
        if (e.Class == IfcClass.Footing && StripFootings.IsStrip(type)) StripFootings.SetType(ctx, e, type);
        else ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
        // A pile is of its type's kind (BORED, DRIVEN…).
        if (e.Class == IfcClass.Pile && type.PredefinedType is { } kind && ctx.Model.Get(e.Id) is { } p && p.PredefinedType != kind) ctx.Replace(p.With(predefinedType: kind));
    }

    public static void Update(ICommandContext edit, Entity type, JsonObject a)
    {
        var oldName = type.Name;
        var autoUnit = NamedAfterSize(edit.Model, type);
        var attrs = type.CloneAttrs();
        switch (type.Class)
        {
            case IfcClass.ColumnType or IfcClass.BeamType:
                if (a["section"] != null || a["profile"] != null) attrs["section"] = Section.FromArgs(edit, a, out _).ToJson();
                if (type.Class == IfcClass.ColumnType && a.ContainsKey("height"))
                {
                    // Empty: as tall as the storey again.
                    if (Json.Number(a["height"]) is { } h) attrs["height"] = h > 0 ? h : throw new CommandException("A column's height must be positive.");
                    else attrs.Remove("height");
                }
                // A column's capital and drop panel (decision 1019): {shape, length, width, height}, {length, width, thickness}; null none.
                if (type.Class == IfcClass.ColumnType && (a.ContainsKey(ColumnHeads.CapitalKey) || a.ContainsKey(ColumnHeads.DropKey) || a["section"] != null || a["profile"] != null))
                    ColumnHeads.Apply(attrs, a, Section.From(attrs["section"]) ?? Section.Rectangle(0.3, 0.3));
                // A column's finish layers round its core (decision 719): [{material, thickness, name?, category?, faces?}]; null or [] none.
                if (type.Class == IfcClass.ColumnType && a.ContainsKey(ColumnLayers.Key))
                {
                    var layers = ColumnLayers.Parse(edit, a[ColumnLayers.Key]);
                    if (layers.Count > 0) attrs[ColumnLayers.Key] = ColumnLayers.Write(layers); else attrs.Remove(ColumnLayers.Key);
                }
                // A beam type as a lintel (report #135): its mark, default bearing, stock lengths, manufacturer and code; a key sent empty taken away.
                if (new[] { LintelTypes.MarkKey, LintelTypes.BearingKey, LintelTypes.LengthsKey, LintelTypes.ManufacturerKey, LintelTypes.CodeKey }.Any(a.ContainsKey))
                {
                    var lengths = a.ContainsKey(LintelTypes.LengthsKey)
                        ? (a[LintelTypes.LengthsKey] as JsonArray ?? []).Select(Json.Number).OfType<double>().ToList()
                        : (attrs[LintelTypes.LengthsKey] as JsonArray ?? []).Select(Json.Number).OfType<double>().ToList();
                    if (lengths.Any(l => !(l > 0))) throw new CommandException("A stock length must be positive.");
                    // Each length kept keeps its code.
                    var had = LintelTypes.Read(edit.Model, type);
                    var codes = lengths.Select(l => had?.CodeOf(l) is { } c && c != had.Code ? c : "").ToList();
                    string? Text(string k) => a.ContainsKey(k) ? (string?)a[k] : attrs[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : null;
                    var bearing = a.ContainsKey(LintelTypes.BearingKey) ? Json.Number(a[LintelTypes.BearingKey]) : Json.Number(attrs[LintelTypes.BearingKey]);
                    if (bearing is < 0) throw new CommandException("A bearing is zero or more.");
                    LintelTypes.Write(attrs, lengths, codes, Text(LintelTypes.CodeKey), Text(LintelTypes.ManufacturerKey), bearing, Text(LintelTypes.MarkKey));
                }
                break;
            case IfcClass.FootingType when StripFootings.IsStrip(type):
                // Its profile (decision 297): one of the project's, a ready-made one, or none (profile: null) for the standard stem on a footing.
                if (a.ContainsKey(Profiles.Key) && a[Profiles.Key] == null && a[Profiles.IdKey] == null && a["catalog"] == null)
                {
                    if (LayerSets.LayersOf(edit.Model, type.Id).Count == 0) throw new CommandException("This type was made of a profile: it has no stem layers to go back to; make a standard type instead.");
                    attrs.Remove(Profiles.Key);
                    attrs.Remove(Profiles.IdKey);
                }
                else if (Profiles.FromArgs(edit, a) is { } profile) Profiles.Assign(attrs, profile.Shape, profile.Id);
                foreach (var key in new[] { "stemHeight", "footingWidth", "footingHeight" })
                    if (Json.Number(a[key]) is { } v) attrs[key] = v > 0 ? v : throw new CommandException("The stem's height and the footing's width and height must be positive.");
                if (Json.Number(a["bottom"]) is { } sb) attrs["bottom"] = sb;
                break;
            case IfcClass.FootingType when PadFootings.IsPad(type):
                if (a["steps"] is JsonArray arr)
                {
                    var steps = arr.OfType<JsonObject>().Select(s => new PadStep(Json.Number(s["length"]) ?? 0, Json.Number(s["width"]) ?? 0, Json.Number(s["height"]) ?? 0)).ToList();
                    if (steps.Count == 0) throw new CommandException("A pad footing needs at least one step.");
                    if (steps.Any(s => !(s.Length > 0 && s.Width > 0 && s.Height > 0))) throw new CommandException("Every step needs a length, a width and a height.");
                    attrs["steps"] = new JsonArray(steps.Select(s => (JsonNode)new JsonObject { ["length"] = s.Length, ["width"] = s.Width, ["height"] = s.Height }).ToArray());
                }
                if (Json.Number(a["bottom"]) is { } pb) attrs["bottom"] = pb;
                break;
            case IfcClass.PileType:
                if (a["section"] != null || a["profile"] != null) attrs["section"] = Section.FromArgs(edit, a, out _).ToJson();
                if (Json.Number(a["length"]) is { } pl) attrs["length"] = pl > 0 ? pl : throw new CommandException("A pile's length must be positive.");
                if (a.ContainsKey(Piles.ConstructionKey)) { if (Piles.Construction((string?)a[Piles.ConstructionKey]) is { } c) attrs[Piles.ConstructionKey] = c; else attrs.Remove(Piles.ConstructionKey); }
                if (a.ContainsKey("soil")) { if (PileSoil.Parse(a["soil"]) is { } soil) attrs[Piles.SoilKey] = soil; else attrs.Remove(Piles.SoilKey); }
                if (a.ContainsKey(Piles.ConnectionKey)) { if (Piles.Connection((string?)a[Piles.ConnectionKey]) is { } cn) attrs[Piles.ConnectionKey] = cn; else attrs.Remove(Piles.ConnectionKey); }
                // How far the head goes into the footing: a length, or null for its connection's default (NP 123 9.4.4).
                if (a.ContainsKey(Piles.EmbedKey))
                {
                    if (Json.Number(a[Piles.EmbedKey]) is { } em) attrs[Piles.EmbedKey] = em >= 0 ? em : throw new CommandException("A pile's head goes into its footing, not out of it.");
                    else attrs.Remove(Piles.EmbedKey);
                }
                if (a.ContainsKey(Piles.BellKey)) { if (PileBell.From(a[Piles.BellKey]) is { } b) attrs[Piles.BellKey] = b.ToJson(); else attrs.Remove(Piles.BellKey); }
                if (PileBell.From(attrs[Piles.BellKey]) is { } bell) Piles.Checked(bell, Section.From(attrs["section"]) ?? Section.Circle(0.6), Json.Number(attrs["length"]) ?? 12);
                // Its kind (BORED, DRIVEN…): the type's and its piles'.
                if ((string?)a["predefinedType"] is { Length: > 0 } kind)
                {
                    var k = Piles.Kind(kind);
                    type = type.With(predefinedType: k);
                    foreach (var p in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(e => e.Class == IfcClass.Pile && e.PredefinedType != k).ToList())
                        edit.Replace(p.With(predefinedType: k));
                }
                break;
            default:
                throw new CommandException($"„{type.Name}” is not a column, beam, footing or pile type.");
        }
        // Its material by name (forum topic 190: a beam of timber or steel, not concrete), made in the project when it is new:
        // a column's or beam's body, a footing's concrete (a strip's footing; its stem keeps its layers). Left out or empty: kept.
        if ((string?)a["material"] is { } material && !string.IsNullOrWhiteSpace(material))
            attrs[type.Class == IfcClass.FootingType ? "concrete" : "material"] = Materials.Ensure(edit, material.Trim()).Id;
        edit.Replace(type.With(attrs: attrs));

        // A strip foundation's core: the stem's concrete layer, the others kept.
        if (type.Class == IfcClass.FootingType && StripFootings.IsStrip(type) && Json.Number(a["core"]) is { } core)
        {
            if (!(core > 0)) throw new CommandException("The core must be thicker than nothing.");
            var layers = LayerSets.LayersOf(edit.Model, type.Id);
            if (layers.Count > 0)
            {
                var coreAt = layers.ToList().FindIndex(l => l.Core) is >= 0 and var i ? i : layers.ToList().IndexOf(layers.MaxBy(l => l.Thickness)!);
                var specs = layers.Select((l, k) => new LayerSpec(edit.Model.Get(l.Material)?.Name ?? "Reinforced concrete", k == coreAt ? core : l.Thickness, l.Core, Name: l.Name)).ToList();
                LayerSets.Rewrite(edit, edit.Model.Get(type.Id)!, specs);
                foreach (var f in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(e => e.Class == IfcClass.Footing).ToList())
                    StripFootings.SetType(edit, f, edit.Model.Get(type.Id)!);
            }
        }

        var current = edit.Model.Get(type.Id)!;
        var name = a.ContainsKey("name") && !string.IsNullOrWhiteSpace((string?)a["name"]) ? ((string)a["name"]!).Trim()
            : a.ContainsKey("name") ? AutoName(edit.Model, current) ?? oldName
            // Still named after its size: renamed when the size changes, in the project's unit; a name in another unit stays while its size does.
            : autoUnit != null && AutoName(edit.Model, current, autoUnit) != oldName ? AutoName(edit.Model, current) ?? oldName
            : oldName;
        if (name == oldName) return;
        edit.Replace(current.With(name: name));
        foreach (var e in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(e => e.Name == oldName).ToList())
            edit.Replace(e.With(name: name));
    }
}
