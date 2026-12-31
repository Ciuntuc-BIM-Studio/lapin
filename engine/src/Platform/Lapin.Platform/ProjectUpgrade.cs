using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A module's upgrade of a project an older Lapin wrote: run on what the file
/// holds as it opens, before anything is drawn (no undo step). An upgrade
/// that has nothing to change gives the lists back as they came.
/// </summary>
public interface IProjectUpgrade
{
    /// <summary>The entities as this version keeps them, and the relations (those of entities gone left out).</summary>
    (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations);
}

/// <summary>
/// The project's marks of the keys its curtain walls' pieces were written with (decision 1557): a project made by this build has
/// <see cref="CurtainKeys"/>, so the upgrade of an older one's (Lapin.Architecture's <c>CurtainBendKeysUpgrade</c>) runs once.
/// </summary>
public static class ProjectRevs
{
    public const string CurtainKeysKey = "curtainKeysRev";
    public const int CurtainKeys = 1;

    /// <summary>
    /// A project made by a build whose room dimensions leave out duplicates by default (forum topic 415): a project without
    /// the mark (made before) keeps making every string until its rules say otherwise.
    /// </summary>
    public const string DimRulesKey = "dimRulesRev";
    public const int DimRules = 1;

    /// <summary>
    /// A project made by a build whose placed parts are cut by the cut order only when asked (the Sagrada Família example's findings
    /// 1 and 12, decision 4334): an older one's upgrade (Lapin.Studio's <c>PartCutsUpgrade</c>) turns the project's "placed parts
    /// are cut" on when it has parts, so they stay cut as it drew them.
    /// </summary>
    public const string PartCutsKey = "partCutsRev";
    public const int PartCuts = 1;

    /// <summary>
    /// A project made by a build whose lofts left to their default match corner to corner when every profile has as many corners
    /// (decision 4354): an older one's upgrade (Lapin.Studio's <c>LoftMatchUpgrade</c>) writes <c>match: "length"</c> on its lofts
    /// without one, so they keep the shapes they had.
    /// </summary>
    public const string LoftMatchKey = "loftMatchRev";
    public const int LoftMatch = 1;

    /// <summary>
    /// A project made by a build whose textures start at their elements' hatch origins (forum topic 660, decision 5080): an older
    /// one's upgrade (<see cref="TextureMaps.HatchUpgrade"/>) keeps its elements' textures apart from their hatch origins.
    /// </summary>
    public const string TextureHatchKey = "textureHatchRev";
    public const int TextureHatch = 1;
}
