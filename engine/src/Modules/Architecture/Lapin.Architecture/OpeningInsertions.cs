using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A door's or window's insertion in plan, for DXF blocks (forum topic 361, decision 1515): the middle of its opening on the
/// wall's axis (the middle of the wall's thickness), X along the wall, Y across it to its left, each turned over by the fill's
/// hand and side, so a door of the other hand is the same block mirrored; its size the opening's width and height.
/// </summary>
sealed class OpeningInsertions : IPlanInsertions
{
    static Entity? Opening(IModelView m, Entity e) => e.Class is IfcClass.Door or IfcClass.Window ? Openings.OpeningOf(m, e.Id) : null;

    public (Vec2 At, Vec2 X, Vec2 Y)? FrameOf(IModelView m, Entity e)
    {
        if (Opening(m, e) is not { } opening || Openings.WallOf(m, opening.Id) is not { } wall) return null;
        var along = opening.Num("along");
        var f = Openings.FrameOf(m, wall, along);
        var at = f.Start + f.Dir * along + f.Left * f.Centre;
        return (at, f.Dir * (e.Bool("flipHand") ? -1 : 1), f.Left * (e.Bool("flipSide") ? -1 : 1));
    }

    public (double Width, double Height)? SizeOf(IModelView m, Entity e)
    {
        if (Opening(m, e) is not { } opening) return null;
        var p = Openings.Place(m, opening);
        return (p.Width, p.Height);
    }
}
