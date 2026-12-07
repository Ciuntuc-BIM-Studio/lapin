using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A door or a window made of a free solid (docs/plan-bimify.md stage 4, decision 1401; in-app idea #232): a solid classed IfcDoor
/// or IfcWindow standing in a native wall becomes a real opening of that wall filled with a door or window of the project's, sized
/// to the solid. The module that owns walls places it; a service, so Studio need not know walls.
/// </summary>
public interface IWallFills
{
    /// <summary>
    /// The native wall <paramref name="body"/> stands in (most of its box inside the wall's length, thickness and height; of several,
    /// the one it overlaps most), or null with <paramref name="why"/>.
    /// </summary>
    string? HostOf(IModelView m, IReadOnlyList<Vec3> body, out string? why);

    /// <summary>
    /// A door (<paramref name="door"/>) or window placed in the native wall <paramref name="body"/> stands in: a hole through the wall
    /// as wide as the body along it and as high, from its underside, filled with the project's first door or window type at that size;
    /// the fill takes <paramref name="id"/> (the solid's GlobalId). Null with <paramref name="why"/> when no wall takes it or it does
    /// not fit there.
    /// </summary>
    string? Place(IEdit edit, string id, bool door, IReadOnlyList<Vec3> body, out string? why);
}
