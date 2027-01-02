using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform.Analysis;

/// <summary>
/// What an optimisation proposal puts a bar on (docs/plan-fem-optimization.md O2): its <see cref="Section"/> as the module's types
/// read one (a profile's name, a profile library copy's section with its <c>profileId</c>, or a rectangle <c>{kind, width, depth}</c> in
/// metres), its <see cref="Material"/> by name (made in the project when it is new), and the <see cref="Name"/> a new type takes.
/// </summary>
public sealed record ResizeTo(JsonNode Section, string Material, string Name);

/// <summary>
/// A module's bars resized by the optimisation loop (the structure's columns and beams, the steel module's members), through the
/// module's own types: the analysis names what the bars end with, the module finds or makes the type and puts them on it.
/// </summary>
public interface IMemberResizing
{
    /// <summary>Whether it resizes <paramref name="element"/> (an element of its classes, with a type of its own kind).</summary>
    bool Handles(IModelView m, Entity element);

    /// <summary>
    /// Puts <paramref name="elements"/> (all of one class) on a type of that class with exactly <paramref name="to"/>'s section and
    /// material: one the project has, else a new one named <see cref="ResizeTo.Name"/>, made like the first element's type (its other
    /// values kept). The elements keep their ids; the type they leave stays. Returns the type.
    /// </summary>
    Entity Assign(ICommandContext ctx, IReadOnlyList<Entity> elements, ResizeTo to);
}

/// <summary>Elements priced by the project's estimate: each one's direct cost (its share of the lines that price it), in the estimate's currency.</summary>
public sealed record ElementCosts(string Currency, IReadOnlyDictionary<string, double> Costs);

/// <summary>
/// The cost module's prices of elements (docs/plan-fem-optimization.md §7: the optimisation minimises the cost when the project has
/// prices), through the platform so the analysis needs no cost module. Null when the project has no estimate; an element no line
/// prices is left out of <see cref="ElementCosts.Costs"/>.
/// </summary>
public interface IElementCosts
{
    ElementCosts? Of(IQueryContext query, IReadOnlyCollection<string> ids);
}
