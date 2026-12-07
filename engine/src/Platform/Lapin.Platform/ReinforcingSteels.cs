using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a reinforcing steel is besides its name (docs/plan-national-packs.md P2, P6): the symbol its bars are written with
/// (RB for SR24's plain bars and DB for SD40's deformed ones, in Thailand), its characteristic yield strength fyk and its
/// ductility class. The project's rule packs give them (the <c>rebar</c> section's <c>steelInfo</c>, or <c>steels</c> written as
/// objects); Lapin's own steels have the fyk Lapin always took for them, and no symbol of their own, so a project without a pack
/// writes and designs as before. Read from the model alone, so the analysis reads it without the reinforcement module.
/// </summary>
public static class ReinforcingSteels
{
    public const string Section = "rebar", InfoKey = "steelInfo";
    /// <summary>The steel a bar takes when nothing names one (the reinforcement module's default).</summary>
    public const string Fallback = "B500C";
    public const int MaxSymbol = 8;

    /// <summary>A steel's own: a symbol (null: the notation's), fyk in MPa (null: not known), a ductility class (null: not said).</summary>
    public sealed record Info(string? Symbol, double? FykMpa, string? Ductility);

    /// <summary>The fyk Lapin has always taken for its own steels (MPa): the Romanian PC52 and OB37, else 500 (B500B, B500C, BST 500S).</summary>
    public static double BuiltinFyk(string steel) => steel switch { "PC52" => 345, "OB37" => 235, _ => 500 };

    /// <summary>Lapin's own steels, whose fyk <see cref="BuiltinFyk"/> knows.</summary>
    public static readonly string[] Builtin = ["B500C", "B500B", "BST 500S", "PC52", "OB37"];

    /// <summary>The packs' info on every steel they describe, by name.</summary>
    public static IReadOnlyDictionary<string, Info> All(IModelView m)
    {
        var o = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
        if (RulePacks.RawSection(m, Section) is not { } raw) return o;
        // Steels written as objects in the list, then steelInfo over them.
        if (raw["steels"] is JsonArray list)
            foreach (var x in list.OfType<JsonObject>())
                if (x["name"] is JsonValue nv && nv.TryGetValue<string>(out var n) && n.Trim() is { Length: > 0 } name && Read(x) is { } i) o[name] = i;
        if (raw[InfoKey] is JsonObject info)
            foreach (var (name, v) in info)
                if (v is JsonObject x && Read(x) is { } i) o[name] = o.TryGetValue(name, out var had) ? new Info(i.Symbol ?? had.Symbol, i.FykMpa ?? had.FykMpa, i.Ductility ?? had.Ductility) : i;
        return o;
    }

    /// <summary>A steel's info given as an object (refused: null); text values trimmed, out-of-range ones left out.</summary>
    public static Info? Read(JsonObject x)
    {
        var symbol = x["symbol"] is JsonValue sv && sv.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 and <= MaxSymbol } st && !st.Contains('{') ? st : null;
        var fyk = Json.Number(x["fyk"]) is { } f && f >= 100 && f <= 1000 ? f : (double?)null;
        var duct = x["ductility"] is JsonValue dv && dv.TryGetValue<string>(out var d) && d.Trim() is { Length: > 0 and <= 8 } dt ? dt : null;
        return new Info(symbol, fyk, duct);
    }

    /// <summary>The symbol the packs give a steel (null: the notation's own).</summary>
    public static string? SymbolOf(IModelView m, string? steel) => steel != null && All(m).TryGetValue(steel, out var i) ? i.Symbol : null;

    /// <summary>A steel's fyk (MPa): the packs', else Lapin's for its own steels; null for another steel the packs give no fyk.</summary>
    public static double? FykOf(IModelView m, string steel) =>
        All(m).TryGetValue(steel, out var i) && i.FykMpa is { } f ? f : Builtin.Contains(steel, StringComparer.OrdinalIgnoreCase) ? BuiltinFyk(steel) : null;

    /// <summary>The steel the project's new bars take: its rebar settings', else its packs' default, else Lapin's.</summary>
    public static string ProjectSteel(IModelView m) =>
        (Spatial.Project(m)?.Attrs["rebarSettings"]?["steel"] as JsonValue)?.TryGetValue<string>(out var s) == true && s.Length > 0 ? s
        : RulePacks.RawSection(m, Section)?["defaultSteel"] is JsonValue dv && dv.TryGetValue<string>(out var d) && d.Length > 0 ? d
        : Fallback;
}
