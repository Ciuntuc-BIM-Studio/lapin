using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A module's room finishes as a room's dimensions read them (forum topic 620): the room's outline to its walls' finished
/// face, the one its own area is measured to, and the rooms a changed element is the finish of, so their generated strings
/// are made again when the finish changes.
/// </summary>
public interface IRoomFinishFaces
{
    /// <summary>The room's outer outline to the finished face of its walls' finish; null when the room has no walls finish.</summary>
    IReadOnlyList<Vec2>? Finished(IQueryContext q, Entity room);

    /// <summary>The rooms whose finish <paramref name="changed"/> is part of (a finish laid in a room, its type or a part's type); none when it is not a finish.</summary>
    IEnumerable<string> RoomsOf(IModelView m, Entity changed);
}
