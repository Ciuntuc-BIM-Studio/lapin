using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// The named parts of beams and columns (<see cref="IElementParts"/>, decision 3504): a beam's <c>axis</c> (at its bottom,
/// between the faces of the columns it stands in), <c>top</c>, <c>bottom</c>, <c>left</c>, <c>right</c>, <c>start</c>,
/// <c>end</c> and its bottom edges <c>bottom_left</c>, <c>bottom_right</c>; a column's <c>axis</c> (from its bottom's centre
/// to its top's), <c>top</c>, <c>bottom</c> and <c>side[i]</c>, one per side of its section. Their faces renamed
/// (<see cref="StructureFaces"/>); a footing keeps its faces' own names (<c>top</c>, <c>side[0]</c>…).
/// </summary>
public sealed class StructureParts : IElementParts
{
    public bool Covers(string ifcClass) => ifcClass is IfcClass.Beam or IfcClass.Column;

    static readonly (string Role, string Name)[] BeamNames =
    [
        ("Axis", "axis"), ("Top", "top"), ("Bottom", "bottom"), ("Side.Left", "left"), ("Side.Right", "right"),
        ("End.Start", "start"), ("End.End", "end"), ("Edge.BottomLeft", "bottom_left"), ("Edge.BottomRight", "bottom_right"),
    ];

    public IReadOnlyList<NamedPart> PartsOf(Entity e, IModelView m, IServices services)
    {
        var faces = ElementFaces.Of(services, e, m);
        var parts = new List<NamedPart>();
        if (e.Class == IfcClass.Beam)
        {
            foreach (var (role, name) in BeamNames)
                if (faces.FirstOrDefault(f => f.Role == role) is { } f) parts.Add(NamedPart.From(name, f));
            return parts;
        }
        var top = faces.FirstOrDefault(f => f.Role == "Top");
        var bottom = faces.FirstOrDefault(f => f.Role == "Bottom");
        if (top != null && bottom != null) parts.Add(new("axis", "Axis", NamedPart.Edge, [bottom.Centre, top.Centre], Vec3.UnitZ));
        if (top != null) parts.Add(NamedPart.From("top", top));
        if (bottom != null) parts.Add(NamedPart.From("bottom", bottom));
        foreach (var f in faces.Where(f => f.Role.StartsWith("Side[", StringComparison.Ordinal)))
            parts.Add(NamedPart.From("side" + f.Role["Side".Length..], f));
        return parts;
    }
}
