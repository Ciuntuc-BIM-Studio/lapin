using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>A layer as a command gives it: a material by name, a thickness in metres, the core mark, its priority at joins (null: its material's), its note (how it is laid in this build-up),
/// its category (null: its material's), whether a wall's layer extends down and up into the floors' layers ranked under it, its own graphics over its material's (decision 758),
/// its declared thermal resistance in m²K/W (null: d/λ; <see cref="MaterialLayer"/>).</summary>
public sealed record LayerSpec(string Material, double Thickness, bool Core = false, string? Color = null, string? Name = null, double? From = null, double? To = null, IReadOnlyList<LayerPartSpec>? Parts = null, int? Priority = null, string? Note = null,
    string? Category = null, bool ExtendDown = false, bool ExtendUp = false, JsonObject? Graphics = null, LayerBridgeSpec? Bridge = null, double? ThermalResistance = null, double? DeclaredSd = null, bool Wraps = false);

/// <summary>The studs bridging a layer as a command gives them (forum topic 412): their material by name, width and spacing (m), or the fraction (0–1) as a fallback.</summary>
public sealed record LayerBridgeSpec(string Material, double? Width = null, double? Spacing = null, double? Fraction = null, string? Color = null);

/// <summary>A piece of a layer in its height as a command gives it (decision 264): a material by name, its height in metres.</summary>
public sealed record LayerPartSpec(string Material, double Height, string? Name = null, string? Color = null);

/// <summary>
/// Layered types, whatever they are (a wall, a slab, a foundation's stem):
/// the type carries an IfcMaterialLayerSet through an IfcRelAssociatesMaterial;
/// its occurrences lay it with their own IfcMaterialLayerSetUsage. The
/// platform's, since several modules build on it.
/// </summary>
/// <summary>One layer of an element's layer set as a band across its axis: from, to, its material, its name, its place in the set, whether it is the core; its own graphics (decision 758, <see cref="MaterialLayer.Graphics"/>).</summary>
public readonly record struct LayerBand(double From, double To, string Material, string Name, int Index, bool Core, double? Z0 = null, double? Z1 = null, IReadOnlyList<LayerPart>? Parts = null, int Rank = 0,
    string? Category = null, bool ExtendDown = false, bool ExtendUp = false, JsonObject? Graphics = null, bool Wraps = false);

public static class LayerSets
{
    /// <summary>A thickness (metres) in millimetres for a type's name, to a tenth (report #94: a 12.5 mm board), whole ones without decimals: "300", "12.5".</summary>
    public static string Millimetres(double m) => (Math.Round(m * 10000) / 10).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The largest declared thermal resistance a layer takes (m²K/W; PR #247, issue #124), one limit for the commands, the type
    /// editors, a type file and IFC import: a 400 mm board of λ 0.008 is 50, so more is a slip (a unit, an R-value in ft²·°F·h/BTU)
    /// rather than a product. An IFC import leaves a larger one out (the layer keeps d/λ) and says so, so every type it makes stays
    /// saveable; it never clamps, which would invent a value the file did not give.
    /// </summary>
    public const double MaxDeclaredResistance = 50;

    /// <summary>Whether a declared layer R is one a layer takes: above 0, finite, at most <see cref="MaxDeclaredResistance"/>.</summary>
    public static bool DeclaredResistanceOk(double r) => r > 0 && r <= MaxDeclaredResistance && double.IsFinite(r);

    /// <summary>
    /// The largest declared sd a layer takes (m; issue #262): a vapour barrier's foil is "sd ≥ 1500 m" on its sheet, so 5000 m holds every
    /// product and more is a slip (a unit, a μ typed as sd). One limit for the commands, the type editors, a type file and IFC import;
    /// an import leaves a larger one out (the layer keeps μ·d) and says so, never clamping it.
    /// </summary>
    public const double MaxDeclaredSd = 5000;

    /// <summary>
    /// The smallest declared sd a layer takes (m): 1 mm, below any product's sheet (a breathable membrane is sd ≈ 0.02 m) and the type
    /// editors' own step, so a value a layer took survives the editors, a type file and IFC (written to 9 decimals) unchanged.
    /// </summary>
    public const double MinDeclaredSd = 0.001;

    /// <summary>Whether a declared layer sd is one a layer takes: finite, from <see cref="MinDeclaredSd"/> to <see cref="MaxDeclaredSd"/>.</summary>
    public static bool DeclaredSdOk(double sd) => sd >= MinDeclaredSd && sd <= MaxDeclaredSd && double.IsFinite(sd);

    public static Entity? Of(IModelView m, string typeId) =>
        m.RelatingOf(typeId, IfcClass.RelAssociatesMaterial) is { Class: IfcClass.MaterialLayerSet } set ? set : null;

    public static IReadOnlyList<MaterialLayer> LayersOf(IModelView m, string typeId) =>
        Of(m, typeId) is { } set ? Layers.Read(set) : [];

    /// <summary>Layers as a command gives them (material by name, thickness, core), checked.</summary>
    public static IReadOnlyList<LayerSpec> Parse(JsonNode? node, string what = "A type")
    {
        if (node is not JsonArray arr) throw new CommandException($"{what} needs its layers.");
        var o = new List<LayerSpec>();
        foreach (var n in arr)
        {
            if (n is not JsonObject l) throw new CommandException("Every layer is an object: material and thickness.");
            var material = ((string?)l["material"])?.Trim();
            var thickness = Json.Number(l["thickness"]);
            if (string.IsNullOrEmpty(material)) throw new CommandException("Every layer needs a material.");
            // Zero is a layer of no thickness worth modelling (a membrane, paint, decision 291): drawn as a line, measured by area.
            if (thickness is not >= 0) throw new CommandException("Every layer needs a thickness.");
            // How high the layer goes over the element's base (null: the whole height).
            var from = Json.Number(l["from"]) is { } f && f > 0 ? f : (double?)null;
            var to = Json.Number(l["to"]) is { } t && t > 0 ? t : (double?)null;
            if (to is { } tt && tt <= (from ?? 0) + 1e-6) throw new CommandException("A layer's top must be above its bottom.");
            // Its priority where elements join (report #81), 0–100; none: its material's.
            int? priority = null;
            if (l["priority"] is JsonValue pv)
            {
                if (Json.Number(pv) is not { } pn || !(pn >= 0 && pn <= 100)) throw new CommandException("A layer's priority runs from 0 to 100.");
                priority = (int)Math.Round(pn);
            }
            // How it is laid in this build-up (docs/plan-buildup-tags.md): free text, kept as given (its lines too), none when blank.
            var note = l["note"] is JsonValue nv && nv.TryGetValue<string>(out var ns) && ns.Trim().Length > 0 ? ns.Trim() : null;
            if (note is { Length: > 2000 }) throw new CommandException("A layer's note is at most 2000 characters.");
            // What the layer is in this build-up (the forum's topic #30): one of the materials' categories; none: its material's.
            string? category = null;
            if (l["category"] is JsonValue cv && cv.TryGetValue<string>(out var cs) && cs.Trim().Length > 0)
                category = Materials.Categories.FirstOrDefault(x => string.Equals(x, cs.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new CommandException($"„{cs.Trim()}” is not a layer's category ({string.Join(", ", Materials.Categories)}).");
            // How it draws in this build-up over its material (decision 758): a kind of view's graphics, checked against the project as it is written (Resolve).
            JsonObject? graphics = l["graphics"] switch
            {
                null => null,
                JsonObject g => g.Count > 0 ? (JsonObject)g.DeepClone() : null,
                _ => throw new CommandException("A layer's graphics are {cutLine?, separatorLine?, hatch?, fill?, …, byScale?}, as a material's kind of view."),
            };
            // A declared R of the product at this thickness (m²K/W), over d/λ; none (or null): d/λ.
            double? declared = null;
            if (l["thermalResistance"] is JsonValue rv)
            {
                if (Json.Number(rv) is not { } rn || !DeclaredResistanceOk(rn))
                    throw new CommandException($"A layer's declared thermal resistance is above 0 and at most {MaxDeclaredResistance.ToString(System.Globalization.CultureInfo.InvariantCulture)} m²K/W.");
                declared = rn;
            }
            // A declared sd of the product at this thickness (m), over μ·d in the Glaser check; none (or null): μ·d.
            double? declaredSd = null;
            // Omitted or null: none; anything else must be a number in range (an object or an array is refused, never dropped).
            if (l["declaredSd"] is { } sdNode)
            {
                if (sdNode is not JsonValue sv || Json.Number(sv) is not { } sn || !DeclaredSdOk(sn))
                    throw new CommandException($"A layer's declared sd is a number from {MinDeclaredSd.ToString(System.Globalization.CultureInfo.InvariantCulture)} to {MaxDeclaredSd.ToString(System.Globalization.CultureInfo.InvariantCulture)} m.");
                declaredSd = sn;
            }
            o.Add(new LayerSpec(material, thickness.Value, l["core"] is JsonValue c && c.TryGetValue<bool>(out var core) && core, (string?)l["color"], (string?)l["name"], from, to, ParseParts(l["parts"]), priority, note,
                category, True(l["extendDown"]), True(l["extendUp"]), graphics, ParseBridge(l["bridge"]), declared, declaredSd, True(l["wraps"])));
        }
        Validate(o, what);
        return o;
    }

    /// <summary>
    /// The studs bridging a layer (forum topic 412, EN ISO 6946 § 6.7): {material, width, spacing} (m), or {material, fraction} (0–1) as a
    /// fallback; width and spacing win over a fraction given with them, which is then dropped (it is worked out on every ask). Null: none.
    /// </summary>
    public static LayerBridgeSpec? ParseBridge(JsonNode? node)
    {
        if (node is null) return null;
        if (node is not JsonObject b) throw new CommandException("A layer's studs are {material, width, spacing} or {material, fraction}.");
        var material = ((string?)b["material"])?.Trim();
        if (string.IsNullOrEmpty(material)) throw new CommandException("A bridged layer needs the studs' material.");
        var width = Json.Number(b["width"]);
        var spacing = Json.Number(b["spacing"]);
        var fraction = Json.Number(b["fraction"]);
        if (width != null || spacing != null)
        {
            if (width is not { } w || spacing is not { } sp) throw new CommandException("The studs need both their width and their spacing (or a fraction instead).");
            if (!(w > 0 && w <= 1)) throw new CommandException("A stud is wider than 0 and at most 1000 mm.");
            if (!(sp > w && sp <= 10)) throw new CommandException("The studs' spacing (centre to centre) is more than their width and at most 10 m.");
            return new LayerBridgeSpec(material, w, sp, null, (string?)b["color"]);
        }
        if (fraction is not { } f) throw new CommandException("The studs need their width and spacing, or the fraction of the layer they take.");
        if (!(f > 0 && f < 1)) throw new CommandException("The studs' fraction is more than 0 and less than 1 (7.5 % is 0.075).");
        return new LayerBridgeSpec(material, null, null, f, (string?)b["color"]);
    }

    static bool True(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>A layer's pieces in its height (decision 264), bottom up: a material and a height each; none for a layer of one material.</summary>
    static IReadOnlyList<LayerPartSpec>? ParseParts(JsonNode? node)
    {
        if (node is not JsonArray arr || arr.Count == 0) return null;
        var o = new List<LayerPartSpec>();
        foreach (var n in arr)
        {
            if (n is not JsonObject p) throw new CommandException("Every piece of a layer in its height is an object: material and height.");
            var material = ((string?)p["material"])?.Trim();
            if (string.IsNullOrEmpty(material)) throw new CommandException("Every piece of a layer in its height needs a material.");
            if (Json.Number(p["height"]) is not { } h || !(h > 0)) throw new CommandException("Every piece of a layer in its height needs a height.");
            o.Add(new LayerPartSpec(material, h, (string?)p["name"] is { Length: > 0 } name ? name : null, (string?)p["color"]));
        }
        return o;
    }

    public static void Validate(IReadOnlyList<LayerSpec> layers, string what = "A type")
    {
        if (layers.Count == 0) throw new CommandException($"{what} needs at least one layer.");
        if (layers.Any(l => !(l.Thickness >= 0) || double.IsInfinity(l.Thickness))) throw new CommandException("Every layer needs a thickness.");
        if (layers.Count(l => l.Core) > 1) throw new CommandException("Only one layer can be the core.");
        // A layer of thickness 0 (a membrane, paint; decision 291) is kept, but the core and the build-up need a body.
        if (!layers.Any(l => l.Thickness > 0)) throw new CommandException($"{what} needs at least one layer with a thickness.");
        if (layers.Any(l => l.Core && !(l.Thickness > 0))) throw new CommandException("The core needs a thickness.");
    }

    /// <summary>The layers with their materials, made when the project has none of that name.</summary>
    public static List<MaterialLayer> Resolve(IEdit edit, IReadOnlyList<LayerSpec> layers) =>
        layers.Select((l, i) => new MaterialLayer(Materials.Ensure(edit, l.Material, l.Color).Id, l.Thickness, l.Core, l.Name, l.From, l.To,
            l.Parts is { Count: > 0 } ps ? ps.Select(p => new LayerPart(Materials.Ensure(edit, p.Material, p.Color).Id, p.Height, p.Name)).ToList() : null, l.Priority, l.Note,
            l.Category, l.ExtendDown ? true : null, l.ExtendUp ? true : null, DraftingResources.CheckLayerGraphics(edit.Model, l.Graphics, $"Layer {i + 1}'s graphics"),
            l.Bridge is { } b ? new LayerBridge(Materials.Ensure(edit, b.Material, b.Color).Id, b.Width, b.Spacing, b.Fraction) : null, l.ThermalResistance, l.DeclaredSd, l.Wraps ? true : null)).ToList();

    /// <summary>A stored layer as a command would give it again (materials by name), its pieces in height with it.</summary>
    public static LayerSpec SpecOf(IModelView m, MaterialLayer l) =>
        new(m.Get(l.Material)?.Name ?? "Material", l.Thickness, l.Core, Name: l.Name, From: l.From, To: l.To,
            Parts: l.Parts?.Select(p => new LayerPartSpec(m.Get(p.Material)?.Name ?? "Material", p.Height, p.Name)).ToList(), Priority: l.Priority, Note: l.Note,
            Category: l.Category, ExtendDown: l.ExtendDown == true, ExtendUp: l.ExtendUp == true, Graphics: l.Graphics?.DeepClone() as JsonObject,
            Bridge: l.Bridge is { } b ? new LayerBridgeSpec(m.Get(b.Material)?.Name ?? "Material", b.Width, b.Spacing, b.Fraction) : null, ThermalResistance: l.ThermalResistance, DeclaredSd: l.DeclaredSd, Wraps: l.Wraps == true);

    /// <summary>A new layer set, associated with the type.</summary>
    public static Entity Attach(IEdit edit, Entity type, IReadOnlyList<LayerSpec> layers)
    {
        var set = new Entity(edit.NewId(), IfcClass.MaterialLayerSet, type.Name, Layers.Write(Resolve(edit, layers)));
        edit.Add(set);
        edit.Relate(IfcClass.RelAssociatesMaterial, set.Id, type.Id);
        return set;
    }

    /// <summary>The type's layers rewritten in its own set (made when it has none).</summary>
    public static void Rewrite(IEdit edit, Entity type, IReadOnlyList<LayerSpec> layers)
    {
        var resolved = Resolve(edit, layers);
        if (Of(edit.Model, type.Id) is { } set) edit.Replace(set.With(attrs: Layers.Write(resolved, set.CloneAttrs())));
        else Attach(edit, type, layers);
    }

    /// <summary>
    /// The occurrence's own usage of the type's set: made when it has none,
    /// pointed at the set, its offset given by <paramref name="offset"/> (from
    /// the layers and whether it runs the negative way); none when the type has
    /// no layers.
    /// </summary>
    public static void LayOut(IEdit edit, Entity occurrence, Entity type, string direction, Func<IReadOnlyList<MaterialLayer>, bool, double> offset, bool? negativeWhenNew = null)
    {
        var set = Of(edit.Model, type.Id);
        if (set == null)
        {
            if (UsageOf(edit.Model, occurrence.Id) is { } usage) edit.Remove(usage.Id);
            return;
        }
        Point(edit, occurrence, set, direction, offset, negativeWhenNew);
    }

    /// <summary>The layer set the occurrence's usage points at, whoever's it is (its type's, or its own), if it has one.</summary>
    public static Entity? UsedSetOf(IModelView m, string occurrenceId) =>
        UsageOf(m, occurrenceId) is { } u && Layers.ReadUsage(u) is { } lu && m.Get(lu.ForLayerSet) is { Class: IfcClass.MaterialLayerSet } set ? set : null;

    /// <summary>The layers of the set the occurrence's usage points at (its type's, or its own); none when it has no usage.</summary>
    public static IReadOnlyList<MaterialLayer> UsedLayersOf(IModelView m, string occurrenceId) =>
        UsedSetOf(m, occurrenceId) is { } set ? Layers.Read(set) : [];

    /// <summary>How many usages point at each layer set: what tells a set an element has to itself from one it shares with a copy of it.</summary>
    public static Dictionary<string, int> Users(IModelView m)
    {
        var o = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var u in m.OfClass(IfcClass.MaterialLayerSetUsage))
            if (Layers.ReadUsage(u) is { } lu) o[lu.ForLayerSet] = o.GetValueOrDefault(lu.ForLayerSet) + 1;
        return o;
    }

    /// <summary>Whether the layer set is a type's (associated with one), not an element's own.</summary>
    public static bool IsTypes(IModelView m, string setId) =>
        m.RelationsOf(setId, IfcClass.RelAssociatesMaterial).Any(r => r.Relating == setId);

    /// <summary>
    /// An element of no type (forum chat, Akani 18.12.2026: "No type"): its usage points at a layer set of its own, holding
    /// <paramref name="layers"/>; the set it already uses rewritten when it is its alone (no type's, no other usage pointing
    /// at it: <paramref name="users"/>, <see cref="Users"/>, asked once per command), else a new one made for it, so a copy
    /// that shares its set is never changed with it. Its offset as <see cref="LayOut"/> gives it.
    /// </summary>
    public static Entity LayOutOwn(IEdit edit, Entity occurrence, IReadOnlyList<MaterialLayer> layers, string direction, Func<IReadOnlyList<MaterialLayer>, bool, double> offset,
        bool? negativeWhenNew = null, IReadOnlyDictionary<string, int>? users = null)
    {
        if (layers.Count == 0 || !layers.Any(l => l.Thickness > 0)) throw new CommandException("An element of no type needs a layer with a thickness.");
        var current = UsedSetOf(edit.Model, occurrence.Id);
        Entity set;
        if (current != null && !IsTypes(edit.Model, current.Id) && (users ?? Users(edit.Model)).GetValueOrDefault(current.Id) <= 1)
            edit.Replace(set = current.With(attrs: Layers.Write(layers, current.CloneAttrs())));
        else
        {
            set = new Entity(edit.NewId(), IfcClass.MaterialLayerSet, occurrence.Name, Layers.Write(layers));
            edit.Add(set);
        }
        Point(edit, occurrence, set, direction, offset, negativeWhenNew);
        return set;
    }

    /// <summary>The occurrence's usage (made when it has none) pointed at <paramref name="set"/>, its offset given by <paramref name="offset"/>.</summary>
    static void Point(IEdit edit, Entity occurrence, Entity set, string direction, Func<IReadOnlyList<MaterialLayer>, bool, double> offset, bool? negativeWhenNew)
    {
        var usage = UsageOf(edit.Model, occurrence.Id);
        var layers = Layers.Read(set);
        var negative = usage != null ? Layers.ReadUsage(usage) is { Negative: true } : negativeWhenNew ?? false;
        var attrs = Layers.WriteUsage(new LayerUsage(set.Id, negative, offset(layers, negative)));
        attrs["layerSetDirection"] = direction;
        if (usage == null)
        {
            var made = new Entity(edit.NewId(), IfcClass.MaterialLayerSetUsage, "", attrs);
            edit.Add(made);
            edit.Relate(IfcClass.RelAssociatesMaterial, made.Id, occurrence.Id);
        }
        else edit.Replace(usage.With(attrs: attrs));
    }

    /// <summary>An occurrence's own layer set usage, if it has one.</summary>
    /// <summary>The element's layers as bands across its axis (by its usage), with material, name, place, whether it is the core and its priority at joins (<see cref="Layers.Rank"/>); null when it has no layer set.</summary>
    public static IReadOnlyList<LayerBand>? BandsOf(IModelView m, string occurrenceId)
    {
        if (UsageOf(m, occurrenceId) is not { } u || Layers.ReadUsage(u) is not { } usage || m.Get(usage.ForLayerSet) is not { } set) return null;
        var layers = Layers.Read(set);
        var bands = Layers.Bands(layers, usage);
        var core = Layers.CoreIndex(layers);
        var table = CutOrder.MaterialsOf(m);
        return layers.Select((l, i) => new LayerBand(bands[i].From, bands[i].To, l.Material, l.Name ?? m.Get(l.Material)?.Name ?? $"Layer {i + 1}", i, i == core, l.From, l.To, l.Parts,
            Layers.Rank(l.Priority, table != null && Json.Number(table[l.Material]) is { } n ? (int)n : null, i == core), l.Category, l.ExtendDown == true, l.ExtendUp == true, l.Graphics, l.Wraps == true)).ToList();
    }

    /// <summary>
    /// The layers an element draws by its part keys: its layer set's bands, else a column's finish layers round its core
    /// (decision 719, <see cref="ColumnLayers.BandsOf"/>); null when it has neither. What reads an element's parts by their
    /// <c>layer:&lt;n&gt;</c> keys in a view (subcategories, layers modes, a small-scale cut's core) asks this.
    /// </summary>
    public static IReadOnlyList<LayerBand>? DrawnBandsOf(IModelView m, string occurrenceId) => BandsOf(m, occurrenceId) ?? ColumnLayers.BandsOf(m, occurrenceId);

    /// <summary>
    /// A layer's role, as Visibility / Graphics names its subcategories: the core; else by the layer's own category when it gives
    /// one (the forum's topic #30), else by its material's (a finish by <see cref="Materials.IsFinish"/>, by its name when it has
    /// no category): finishes, insulation, membranes or other layers.
    /// </summary>
    public static string SubOf(IModelView m, LayerBand band)
    {
        if (band.Core) return "core";
        var mat = m.Get(band.Material);
        if (band.Category == null && mat != null && Materials.IsFinish(mat)) return "finishes";
        return (band.Category ?? mat?.Str("category")?.Trim())?.ToLowerInvariant() switch
        {
            "finish" => "finishes",
            "insulation" => "insulation",
            "membrane" => "membranes",
            _ => "otherLayers",
        };
    }

    /// <summary>Whether a layer is a finish: by its own category, else its material's (<see cref="SubOf"/>).</summary>
    public static bool IsFinish(IModelView m, LayerBand band) => SubOf(m, band) == "finishes";

    /// <summary>Flips a layered element across its axis: its usage's sense turns and its offset changes sign (false: it has no layers).</summary>
    public static bool Flip(IEdit edit, string occurrenceId)
    {
        if (UsageOf(edit.Model, occurrenceId) is not { } usage || Layers.ReadUsage(usage) is not { } u) return false;
        edit.Replace(usage.With(attrs: Layers.WriteUsage(u with { Negative = !u.Negative, Offset = -u.Offset })));
        return true;
    }

    public static Entity? UsageOf(IModelView m, string occurrenceId) =>
        m.RelatingOf(occurrenceId, IfcClass.RelAssociatesMaterial) is { Class: IfcClass.MaterialLayerSetUsage } u ? u : null;
}
