using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Structure;

/// <summary>
/// The optimisation loop's Apply on the structure's columns and beams (docs/plan-fem-optimization.md O2): the bars put, as
/// structure.setType does, on a column or beam type that has exactly the section and the material (the first the project has), else
/// on a new one made like the bars' type (its height, its layers, its articles kept), named after the section.
/// </summary>
public sealed class StructureResizing : IMemberResizing
{
    public bool Handles(IModelView m, Entity element) =>
        element.Class is IfcClass.Column or IfcClass.Beam && Place.TypeOf(m, element.Id) is null or { Class: IfcClass.ColumnType or IfcClass.BeamType } && Taper.Of(element) == null;

    public Entity Assign(ICommandContext ctx, IReadOnlyList<Entity> elements, ResizeTo to)
    {
        if (elements.Count == 0) throw new CommandException("Nothing to resize.");
        var cls = elements[0].Class;
        var typeClass = cls == IfcClass.Column ? IfcClass.ColumnType : IfcClass.BeamType;
        var section = Section.Parse(to.Section);
        var material = Materials.Ensure(ctx, to.Material);
        var type = Find(ctx.Model, typeClass, section, material.Id) ?? Make(ctx, typeClass, Place.TypeOf(ctx.Model, elements[0].Id), section, material.Id, to.Name);
        foreach (var e in elements) StructureTypes.SetType(ctx, ctx.Model.Get(e.Id) ?? throw Refusal.Gone(e.Id), type);
        return type;
    }

    /// <summary>A type of the class with exactly this section (its kind, sizes and name, within 1 µm) and this material.</summary>
    public static Entity? Find(IModelView m, string typeClass, Section section, string materialId) =>
        m.OfClass(typeClass).FirstOrDefault(t => t.Str("material") == materialId && Section.From(t.Attrs["section"]) is { } s && Same(s, section));

    public static bool Same(Section a, Section b) =>
        a.Kind == b.Kind && Near(a.Width, b.Width) && Near(a.Depth, b.Depth) && Near(a.Web, b.Web) && Near(a.Flange, b.Flange) && Near(a.Lip, b.Lip)
        && string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) && a.ProfileId == b.ProfileId;

    static bool Near(double x, double y) => Math.Abs(x - y) < 1e-6;

    /// <summary>A new type like <paramref name="like"/> (every value of it kept but its mark), its section, material and name these; a bare one without it.</summary>
    static Entity Make(ICommandContext ctx, string typeClass, Entity? like, Section section, string materialId, string name)
    {
        if (like == null || like.Class != typeClass)
            return typeClass == IfcClass.ColumnType
                ? Columns.CreateType(ctx, name, section, null, ctx.Model.Get(materialId)!.Name)
                : Beams.CreateType(ctx, name, section, ctx.Model.Get(materialId)!.Name);
        var attrs = like.CloneAttrs();
        attrs.Remove("mark");
        attrs["section"] = section.ToJson();
        attrs["material"] = materialId;
        var type = new Entity(ctx.NewId(), typeClass, name, attrs, like.PredefinedType);
        ctx.Add(type);
        return type;
    }
}
