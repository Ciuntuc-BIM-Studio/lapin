using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>The ground's height at a point in plan (model height), for what stands on it (a scaffold's feet); a service of the module that holds the terrain.</summary>
public interface IGround
{
    double? ElevationAt(IModelView model, double x, double y);

    /// <summary>
    /// The ground under a point in plan as a closed solid (the terrain's body as its platforms level it, model heights), and the
    /// terrain it is: what an excavation is dug out of, so its top follows the ground (decision 5287). Null where no terrain reaches.
    /// </summary>
    GroundBody? BodyUnder(IModelView model, IServices services, double x, double y) => null;
}

/// <summary>A terrain's ground as a solid (<see cref="IGround.BodyUnder"/>): the terrain's id and its body.</summary>
public sealed record GroundBody(string Terrain, Solid Body);

/// <summary>
/// What a module digs out of a terrain beside the terrain's own platforms, ditches and paths (decision 5287): an excavation's
/// body raised through the ground (its sides going on up past the surface), taken out of the terrain's body; the earth it took
/// stays a part of the terrain of its own (<see cref="Key"/>), drawn only while the element is not (filled back when the view
/// does not show the excavation: a final phase, a date after the backfill). In the order given: a topsoil strip before what is
/// dug under it.
/// </summary>
public sealed record GroundCut(string Element, Solid Cutter)
{
    /// <summary>The key of the terrain's part that stands for the earth a cut took, while the element is hidden.</summary>
    public static string Key(string element) => KeyPrefix + element;
    public const string KeyPrefix = "backfill:";
    /// <summary>The element a terrain part stands in for (its key's id), or null.</summary>
    public static string? ElementOf(string? partKey) => partKey != null && partKey.StartsWith(KeyPrefix, StringComparison.Ordinal) ? partKey[KeyPrefix.Length..] : null;
}

/// <summary>The cuts a module digs into a terrain (<see cref="GroundCut"/>); a service of the module that makes them (site works).</summary>
public interface IGroundCuts
{
    IEnumerable<GroundCut> CutsOf(IModelView model, IServices services, Entity terrain);
}

/// <summary>
/// The project's phases as other modules need them, a service of the module
/// that owns them: the execution phase temporary elements (formwork,
/// scaffolding) are created and demolished in.
/// </summary>
public interface IPhaseService
{
    /// <summary>The active phase if it is an execution phase, else the first execution phase; one is added (after the others) when the project has none.</summary>
    string EnsureExecutionPhase(ICommandContext ctx);

    /// <summary>Whether the project has a phase of that id (a phase a new element is created in, decision 3220).</summary>
    bool HasPhase(IModelView model, string id) => false;
}

/// <summary>
/// A temporary element's life on the work schedule (docs/plan-4d5d.md, stage 3): a formwork or a scaffold has no task of
/// its own, it lives by its hosts' tasks. <see cref="Hosts"/> are the elements it serves (the floor a formwork forms, the
/// walls a scaffold stands along); it goes up when the first task building a host starts, and comes down, for a formwork,
/// <see cref="StripAfter"/> working days after the task casting its host's core finishes, for a scaffold
/// (<see cref="UntilLast"/>) when the last task on its hosts (their finishes too) finishes, <see cref="StripAfter"/> working
/// days after it. An excavation (decision 5287) is dug <see cref="Lead"/> working days before the first task on its hosts (its
/// footings) starts and filled back when the last task on <see cref="Until"/> (its footings and what stands in it: the basement
/// walls, the slab's bottom layers) finishes.
/// </summary>
public sealed record TemporaryLife(string Element, string Kind, IReadOnlyList<string> Hosts, int StripAfter, bool UntilLast, int Lead = 0, IReadOnlyList<string>? Until = null);

/// <summary>The temporary elements of the model and the hosts they live by; a service of the module that makes them (site works).</summary>
public interface ITaskLife
{
    IEnumerable<TemporaryLife> Temporaries(IModelView model);

    /// <summary>The same, with the services a life worked out from the elements' bodies needs (what stands in an excavation).</summary>
    IEnumerable<TemporaryLife> Temporaries(IModelView model, IServices services) => Temporaries(model);
}
