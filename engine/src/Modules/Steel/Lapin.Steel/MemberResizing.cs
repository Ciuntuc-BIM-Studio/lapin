using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Structure;

namespace Lapin.Steel;

/// <summary>
/// The optimisation loop's Apply on steel members (docs/plan-fem-optimization.md O2): the members put, as steel.setType does, on a
/// member type with exactly the section and the material (the first the project has), else on a new one made like their type, named
/// after the section. A tapered member is left to its own taper (not resized).
/// </summary>
public sealed class SteelResizing : IMemberResizing
{
    public bool Handles(IModelView m, Entity element) =>
        element.Class == SteelModule.Member && m.RelatingOf(element.Id, IfcClass.RelDefinesByType) is null or { Class: SteelModule.MemberType } && Taper.Of(element) == null;

    public Entity Assign(ICommandContext ctx, IReadOnlyList<Entity> elements, ResizeTo to)
    {
        if (elements.Count == 0) throw new CommandException("Nothing to resize.");
        var section = Section.Parse(to.Section);
        var material = Materials.Ensure(ctx, to.Material);
        var type = StructureResizing.Find(ctx.Model, SteelModule.MemberType, section, material.Id) ?? Make(ctx, ctx.Model.RelatingOf(elements[0].Id, IfcClass.RelDefinesByType), section, material.Id, to.Name);
        foreach (var e in elements) SteelModule.SetType(ctx, ctx.Model.Get(e.Id) ?? throw Refusal.Gone(e.Id), type);
        return type;
    }

    static Entity Make(ICommandContext ctx, Entity? like, Section section, string materialId, string name)
    {
        if (like is not { Class: SteelModule.MemberType }) return SteelModule.CreateType(ctx, name, section, ctx.Model.Get(materialId)!.Name);
        var attrs = like.CloneAttrs();
        attrs.Remove("mark");
        attrs["section"] = section.ToJson();
        attrs["material"] = materialId;
        var type = new Entity(ctx.NewId(), SteelModule.MemberType, name, attrs, like.PredefinedType);
        ctx.Add(type);
        return type;
    }
}
