using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// The structure types' configurator preview (decision 529's way, decisions 1018 and 1019): the type being edited, unsaved, made
/// in a scratch project by the module's own commands and stood up as the model builds it. A pile type: a 1.6 m square pile cap
/// on one pile of the type (a pile cap of one pile), the cap's top at the storey. The section runs through the pile's axis.
/// </summary>
sealed class PileTypePreview : ITypePreview
{
    public bool Handles(string typeClass) => typeClass == IfcClass.PileType;

    public TypePreviewSample Build(TypePreviewScratch s, JsonObject type, JsonObject sample)
    {
        var args = (JsonObject)type.DeepClone();
        args.Remove("id");
        var typeId = (string?)s.Run("structure.createPileType", args)?["id"] ?? throw new CommandException("The pile type could not be made.");
        var r = s.Run("structure.addPileCap", new JsonObject { ["storeyId"] = s.Storey, ["typeId"] = typeId, ["x"] = 0.0, ["y"] = 0.0, ["columns"] = 1, ["rows"] = 1, ["depth"] = 0.8 });
        var cap = (string?)r?["id"] ?? throw new CommandException("The sample pile could not be made.");
        var piles = (r?["piles"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
        return new TypePreviewSample([.. piles, cap], new Vec2(-1.5, 0), new Vec2(1.5, 0), 1.0);
    }
}

/// <summary>A column type's sample: one column of it on the storey, as tall as the storey, its head under the storey above.</summary>
sealed class ColumnTypePreview : ITypePreview
{
    public bool Handles(string typeClass) => typeClass == IfcClass.ColumnType;

    public TypePreviewSample Build(TypePreviewScratch s, JsonObject type, JsonObject sample)
    {
        var args = (JsonObject)type.DeepClone();
        args.Remove("id");
        var typeId = (string?)s.Run("structure.createColumnType", args)?["id"] ?? throw new CommandException("The column type could not be made.");
        var id = (string?)s.Run("structure.addColumn", new JsonObject { ["storeyId"] = s.Storey, ["typeId"] = typeId, ["x"] = 0.0, ["y"] = 0.0 })?["id"]
            ?? throw new CommandException("The sample column could not be made.");
        var reach = 1.0;
        if (s.Model.Get(typeId) is { } t && ColumnHeads.Read(t) is { } head)
            reach = Math.Max(reach, Math.Max(head.Drop?.Length ?? 0, head.Capital?.Length ?? 0) / 2 + 0.5);
        return new TypePreviewSample([id], new Vec2(-reach, 0), new Vec2(reach, 0), 1.0);
    }
}
