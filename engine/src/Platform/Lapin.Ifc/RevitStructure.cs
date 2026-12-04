namespace Lapin.Ifc;

/// <summary>
/// One layer of a Revit type's compound structure as its source gives it (docs/plan-speckle.md S4.2): its place in the list (0 the
/// exterior side of a wall, the top of a floor or roof), its function (Structure, Substrate, Insulation, Finish1, Finish2, Membrane…),
/// its material's name and its thickness in metres.
/// </summary>
public sealed record SourceLayer(int Index, string? Function, string? Material, double Thickness);

/// <summary>
/// The bridge's reading of a Revit compound structure into Lapin's layers (decision 1097), shared by every route that carries it (the
/// Speckle receive: <c>Type Parameters › Structure</c> of Revit's v3 connector; the local Revit bench): the layers in their order, those
/// of no thickness left out (a membrane is a line in Revit, nothing in a body), the core where Revit's function is Structure (else the
/// thickest), each material by its Revit name. Nothing is made of it: the recognisers lay them out and the fidelity gate measures the body.
/// </summary>
public static class RevitStructure
{
    /// <summary>Lapin's layers (exterior or top first, as Revit lists them), or null when none has a thickness.</summary>
    public static List<(string Material, double Thickness, bool Core)>? Layers(IEnumerable<SourceLayer> given)
    {
        var layers = given.Where(l => l.Thickness > 1e-6).OrderBy(l => l.Index).ToList();
        if (layers.Count == 0) return null;
        var core = layers.FindIndex(l => string.Equals(l.Function, "Structure", StringComparison.OrdinalIgnoreCase));
        if (core < 0) core = layers.IndexOf(layers.MaxBy(l => l.Thickness)!);
        return [.. layers.Select((l, i) => (l.Material is { Length: > 0 } m ? m : "Layer", Math.Round(l.Thickness, 6), i == core))];
    }

    /// <summary>A layer's place from its key as Revit's connector writes it ("Plaster (2)": 2); null without one.</summary>
    public static int? IndexOf(string key)
    {
        var open = key.LastIndexOf('(');
        return open >= 0 && key.EndsWith(')') && int.TryParse(key[(open + 1)..^1], out var i) ? i : null;
    }
}
