using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// Layer combinations (forum topic 488, decision 3130), as Archicad's: a named state of the drafting layers, each layer's
/// On and Lock, saved from the layers as they are and applied in one click (one undo step). Kept on the project under
/// <see cref="DraftLayers.CombosKey"/> as <c>[{ name, layers: { "&lt;layer&gt;": { visible, locked } } }]</c>, in their order.
/// A layer the combination does not name (made after it was saved) keeps its state when it is applied; a layer renamed or
/// removed is followed (<see cref="DraftLayers.Repoint"/>). Which combination the layers match now is worked out on each
/// ask (<see cref="Matching"/>), never stored. Purely added: a project without combinations reads and draws as before.
/// </summary>
public static class LayerCombos
{
    /// <summary>A combination: its name and the state it gives each layer it names.</summary>
    public sealed record Combo(string Name, IReadOnlyDictionary<string, (bool Visible, bool Locked)> Layers);

    public static string NameArg(string? s) =>
        s?.Trim() is { Length: > 0 and <= 120 } name ? name : throw new CommandException("A layer combination needs a name.");

    /// <summary>The project's combinations, in their order (one of a name taken once, the first).</summary>
    public static List<Combo> Read(IModelView m)
    {
        var list = new List<Combo>();
        foreach (var o in (Spatial.Project(m)?.Attrs[DraftLayers.CombosKey] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (o["name"] is not JsonValue nv || !nv.TryGetValue<string>(out var name) || name.Trim() is not { Length: > 0 } n || list.Any(c => c.Name == n)) continue;
            var layers = new Dictionary<string, (bool, bool)>();
            foreach (var (layer, state) in o["layers"] as JsonObject ?? [])
                if (state is JsonObject st) layers[layer] = (B(st["visible"], true), B(st["locked"], false));
            list.Add(new Combo(n, layers));
        }
        return list;
    }

    static bool B(JsonNode? x, bool d) => x is JsonValue v && v.TryGetValue<bool>(out var b) ? b : d;

    static JsonObject ComboJson(Combo c) => new()
    {
        ["name"] = c.Name,
        ["layers"] = new JsonObject(c.Layers.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)new JsonObject { ["visible"] = kv.Value.Visible, ["locked"] = kv.Value.Locked }))),
    };

    static void Write(ICommandContext ctx, IEnumerable<Combo> combos)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        var list = combos.ToList();
        if (list.Count == 0) attrs.Remove(DraftLayers.CombosKey);
        else attrs[DraftLayers.CombosKey] = new JsonArray([.. list.Select(c => (JsonNode)ComboJson(c))]);
        ctx.Replace(project.With(attrs: attrs));
    }

    /// <summary>The layers' state now, as a combination of that name would keep it.</summary>
    public static Combo Now(IModelView m, string name) =>
        new(name, Drafts.Layers(m).ToDictionary(l => l.Name, l => (l.Visible, l.Locked)));

    /// <summary>The first combination the layers match now (every layer it names in its state); null when none.</summary>
    public static string? Matching(IModelView m, IReadOnlyList<Combo> combos)
    {
        var layers = Drafts.Layers(m).ToDictionary(l => l.Name);
        return combos.FirstOrDefault(c => c.Layers.Count > 0 && c.Layers.All(kv => !layers.TryGetValue(kv.Key, out var l) || (l.Visible, l.Locked) == kv.Value)
            && c.Layers.Keys.Any(layers.ContainsKey))?.Name;
    }

    /// <summary>What the Layers dialog lists: the combinations, each with its layers, and the one the layers match now.</summary>
    public static JsonObject ToJson(IModelView m)
    {
        var combos = Read(m);
        return new JsonObject { ["combos"] = new JsonArray([.. combos.Select(c => (JsonNode)ComboJson(c))]), ["current"] = Matching(m, combos) };
    }

    /// <summary>A combination of the layers as they are now: a new one last, one of that name updated in its place.</summary>
    public static void Save(ICommandContext ctx, string name)
    {
        var combos = Read(ctx.Model);
        var now = Now(ctx.Model, name);
        var i = combos.FindIndex(c => c.Name == name);
        if (i >= 0) combos[i] = now; else combos.Add(now);
        Write(ctx, combos);
    }

    public static void Rename(ICommandContext ctx, string name, string newName)
    {
        var combos = Read(ctx.Model);
        var i = combos.FindIndex(c => c.Name == name);
        if (i < 0) throw new CommandException($"There is no layer combination „{name}”.");
        if (newName == name) return;
        if (combos.Any(c => c.Name == newName)) throw new CommandException($"There is a layer combination „{newName}” already.");
        combos[i] = combos[i] with { Name = newName };
        Write(ctx, combos);
    }

    public static void Remove(ICommandContext ctx, string name)
    {
        var combos = Read(ctx.Model);
        if (combos.RemoveAll(c => c.Name == name) == 0) throw new CommandException($"There is no layer combination „{name}”.");
        Write(ctx, combos);
    }

    /// <summary>The layers made as the combination says (those it does not name kept); how many changed.</summary>
    public static int Apply(ICommandContext ctx, string name)
    {
        var combo = Read(ctx.Model).FirstOrDefault(c => c.Name == name) ?? throw new CommandException($"There is no layer combination „{name}”.");
        var layers = Drafts.Layers(ctx.Model).ToList();
        var changed = 0;
        for (var i = 0; i < layers.Count; i++)
        {
            if (!combo.Layers.TryGetValue(layers[i].Name, out var st) || (layers[i].Visible, layers[i].Locked) == st) continue;
            layers[i] = layers[i] with { Visible = st.Visible, Locked = st.Locked };
            changed++;
        }
        if (changed > 0) Drafts.WriteLayers(ctx, layers);
        return changed;
    }
}
