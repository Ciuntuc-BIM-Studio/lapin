using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The rooms' finishes as their dimensions read them (forum topic 620): the outline <see cref="RoomFinishes.FinishedOf"/>
/// gives the room's net area, read from the model on every ask, so a string made to the finishes says what the area says.
/// </summary>
sealed class RoomFinishFaces : IRoomFinishFaces
{
    public IReadOnlyList<Vec2>? Finished(IQueryContext q, Entity room)
    {
        var m = q.Model;
        if (RoomFinishes.WallFaceOf(m, room) <= 0 || Rooms.Of(room, m, q.Geometry) is not { } o) return null;
        return RoomFinishes.FinishedOf(m, room, o)?.Outline.Outer;
    }

    public IEnumerable<string> RoomsOf(IModelView m, Entity changed)
    {
        switch (changed.Class)
        {
            case RoomFinishes.Class:
                if (changed.Str("roomId") is { } id) yield return id;
                break;
            case RoomFinishes.TypeClass or RoomFinishes.PartTypeClass:
                var type = changed.Class == RoomFinishes.PartTypeClass ? changed.Str("finishType") : changed.Id;
                if (type == null) break;
                foreach (var room in m.OfClass(Rooms.Class).Where(r => r.Str("finishType") == type)) yield return room.Id;
                break;
        }
    }
}
