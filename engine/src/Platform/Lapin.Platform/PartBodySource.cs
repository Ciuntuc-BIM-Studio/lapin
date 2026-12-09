using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A part's bodies for another module (decision 2324): a part made in the Parts editor (Studio's <c>LapinSolidType</c> with its
/// definition) given to an MEP device type as its body, without the module depending on Studio. Studio sets <see cref="Current"/>
/// when it registers; without Studio there is none, and a type naming a part keeps its kind's body.
/// </summary>
public interface IPartBodies
{
    /// <summary>The part's bodies at its default values, in its own frame (metres), each with its name and material role; null when the id is no part.</summary>
    IReadOnlyList<(string Name, string? Material, Solid Solid)>? Bodies(IModelView model, string partId, IServices? services);
}

public static class PartBodySource
{
    public static IPartBodies? Current { get; set; }
}
