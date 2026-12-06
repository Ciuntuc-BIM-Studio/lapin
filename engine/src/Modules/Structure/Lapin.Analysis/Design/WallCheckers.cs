using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>
/// A bar resting on a wall (a beam, a lintel, a joist, a post): its name, its section's width across the wall (m) and the
/// force its end gives the wall in each combination (kN, the end's whole force: the bearing's demand, on the safe side).
/// </summary>
public sealed record WallBearing(string Name, double Width, IReadOnlyList<(string Key, string Name, double Force)> Forces);

/// <summary>
/// What a module's wall checker is given (docs/plan-earth-buildings.md S1, the checkers' registry): the model and the project's
/// design values, the wall's material (its entity and as the analysis read it), the wall itself (its id, name, storey, solid
/// length at its foot, core thickness, height, whether a slab holds its head), its forces at its foot, middle and head in each
/// ultimate combination (and seismic bound), the same in each characteristic combination when asked (an allowable-stress
/// format reads those), and the bars resting on it. Derived on every ask, as everything here.
/// </summary>
public sealed record WallCheckInput(IModelView Model, JsonObject? Project, Entity Material, StructuralMaterial Mat, string SourceId, string Name, string? StoreyId,
    double Length, double Thickness, double Height, bool HeadOnSlab, IReadOnlyList<WallForceSet> Ultimate, Func<IReadOnlyList<WallForceSet>> Service,
    IReadOnlyList<WallBearing> Bearings);

/// <summary>A wall checker's answer: its checks (each key starting with the kind: „earth.shear”) and its notes.</summary>
public sealed record WallCheckResult(List<Check> Checks, List<string> Notes);

/// <summary>
/// The checks of the walls of one material kind a module adds (a service: docs/plan-earth-buildings.md S1, earth). The design
/// run asks the one of a wall's kind; without one a wall of that kind is not checked, and the run says so. Its checks' keys
/// start with <see cref="Kind"/> and name the masonry's resistances the walls' table shows: „{kind}.vertical.foot”,
/// „{kind}.vertical.middle”, „{kind}.shear” (VRd), „{kind}.bending” (MRd).
/// </summary>
public interface IWallChecker
{
    string Kind { get; }
    /// <summary>What every table and colouring of its walls must say (an experimental module's notice); null: nothing.</summary>
    string? Notice => null;
    WallCheckResult Check(WallCheckInput input);
}
