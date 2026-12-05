using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A round column's or pile's outline in plan (decision 955 for round sections): its type's circle, made of Lapin's chords, about
/// where it stands. Any other section (a rectangle, a regular polygon, a profile) is its own outline and follows no arc.
/// </summary>
public sealed class StructurePlanArcs : IPlanArcs
{
    public Vec2? Centre(Entity element, IModelView model)
    {
        var section = element.Class switch
        {
            IfcClass.Column => Columns.Spec(model, element).Section,
            IfcClass.Pile => Piles.Spec(model, element).Section,
            _ => null,
        };
        return section is { Kind: "circle" } && Args.TryPoint(element.Attrs["at"]) is { } at ? at : null;
    }
}
