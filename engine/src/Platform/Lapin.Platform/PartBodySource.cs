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

    /// <summary>
    /// The bodies of a part definition kept outside the project's parts (a shell's source, decision 3668), with <paramref name="values"/>
    /// over its defaults, in its own frame (metres); throws a <see cref="CommandException"/> saying why when they do not build.
    /// </summary>
    IReadOnlyList<(string Name, string? Material, Solid Solid)> BodiesOf(System.Text.Json.Nodes.JsonObject def, System.Text.Json.Nodes.JsonObject? values, IServices? services) =>
        throw new CommandException("This edition cannot build a part's bodies.");

    /// <summary>A part definition checked as the Parts editor checks one (its parameters, sketches and bodies); throws saying why.</summary>
    System.Text.Json.Nodes.JsonObject Check(System.Text.Json.Nodes.JsonNode? def) => throw new CommandException("This edition cannot check a part.");

    /// <summary>A definition's parameter values worked out (its defaults, <paramref name="values"/> over them, the derived ones); throws saying why.</summary>
    IReadOnlyDictionary<string, double> ValuesOf(System.Text.Json.Nodes.JsonObject def, System.Text.Json.Nodes.JsonObject? values) =>
        throw new CommandException("This edition cannot work out a part's values.");
}

public static class PartBodySource
{
    public static IPartBodies? Current { get; set; }
}
