using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Part types an extension brings in from another program's file (contract 1.5; docs/plan-extension-modules.md, decision 5015): a
/// thin host API over Studio's parts, not a second part system. Studio registers it (<c>r.Service&lt;IPartImports&gt;</c>); an
/// extension's engine half reaches it in its own command as <c>ctx.Services.Get&lt;IPartImports&gt;()</c> (null when the product has
/// no Studio). The whole import is the command's one undo step.
/// <para>
/// Each type is a part type (<c>LapinSolidType</c> with a definition) whose bodies are fixed bodies of their triangles (a closed
/// B-rep made from them by Lapin's kernel), in the part's own frame, metres; each instance a placed part of it, typed by it, with
/// its full placement. Placed parts of one type share one body (instancing). Keys are the extension's, scoped by
/// <see cref="PartImport.Source"/>: the same key imported again updates that type or instance in place, its GlobalId kept.
/// </para>
/// <para>
/// What the user changed on an imported type since the last import (its name, IFC class, predefined type, a body's material) or on
/// an instance (its name) is theirs and stays: a field is taken again from the import only while it still holds what the last
/// import gave. The extension's own property set is the extension's: replaced by each import.
/// </para>
/// </summary>
public interface IPartImports
{
    /// <summary>
    /// The types and instances made, or updated by their keys. A type or instance that cannot be made is left out with why
    /// (<see cref="PartImportResult.Problems"/>); nothing of it is half made. Throws <see cref="CommandException"/> only for what the
    /// whole import cannot be (no source, a property set named <c>Pset_…</c>).
    /// </summary>
    PartImportResult Import(ICommandContext ctx, PartImport import);

    /// <summary>The part types this source brought into the project, as they stand now (after the user's changes).</summary>
    IReadOnlyList<ImportedPartType> Types(IModelView model, string source);

    /// <summary>
    /// An imported type's BIM side changed as Lapin's own type editing changes it (Studio's <c>updatePart</c>: its placed parts
    /// follow): its name, IFC class, predefined type and bodies' materials (by body name; a material named that the project lacks is
    /// made). What is null stays. Its bodies, GlobalIds and placed parts stay. A translation profile applied again is this.
    /// </summary>
    PartImported Remap(ICommandContext ctx, string source, string key, PartRemap change);

    /// <summary>
    /// Why <paramref name="body"/> would be left out of an import (its triangles close no solid, or cannot all face one way), or
    /// null: what an extension shows before importing says the same as the import.
    /// </summary>
    string? Check(PartBodyImport body);

    /// <summary>
    /// Contract 1.6 (decision 5309): a part definition in the Parts editor's schema (<see cref="PartTypeImport.Definition"/>)
    /// checked and built as a part of it would be, at its defaults or with <paramref name="values"/> over them (by parameter key, in
    /// the part's units: metres, degrees), nothing of the model touched: each of its own bodies (cutters and driving bodies left out)
    /// with its volume and extents in the part's frame, and what its steps passed over. An extension measures a translation with it
    /// before it imports one, and the import builds the same. Throws <see cref="CommandException"/> with why when the definition does
    /// not check or its values do not hold.
    /// </summary>
    PartEvaluation Evaluate(IServices services, JsonObject definition, IReadOnlyDictionary<string, double>? values = null);
}

/// <summary>What <see cref="IPartImports.Evaluate"/> built: the part's own bodies and what its steps passed over, with why.</summary>
public sealed record PartEvaluation(IReadOnlyList<PartEvaluatedBody> Bodies, IReadOnlyList<string> Problems);

/// <summary>A body built: its name, volume (m³) and extents (the least and most of its vertices, metres, the part's frame).</summary>
public sealed record PartEvaluatedBody(string Name, double Volume, Vec3 Min, Vec3 Max);

/// <summary>What <see cref="IPartImports.Remap"/> changes on an imported type; null: as it is.</summary>
public sealed record PartRemap
{
    public string? Name { get; init; }
    public string? IfcClass { get; init; }
    public string? PredefinedType { get; init; }
    public IReadOnlyDictionary<string, string>? Materials { get; init; }
}

/// <summary>
/// One import: the extension's <see cref="Source"/> (its module id: keys are its own), the types, and the instances placed.
/// <see cref="StoreyId"/>: the storey new instances stand on (null: the lowest; made when the project has none); an instance kept
/// from before stays on its own. <see cref="RemoveMissing"/>: placed parts this source made of the types imported, whose keys
/// are not in this import, are taken out (an occurrence the source no longer has).
/// </summary>
public sealed record PartImport(string Source, IReadOnlyList<PartTypeImport> Types, IReadOnlyList<PartInstanceImport> Instances)
{
    public string? StoreyId { get; init; }
    public bool RemoveMissing { get; init; } = true;
}

/// <summary>
/// A part type: its key (stable across imports), name and bodies; the IFC class it is written as (<c>IfcBuildingElementProxy</c>
/// by default; its Lapin category follows the class, a proxy's is Other) and predefined type; a description; and the extension's
/// own property set (<see cref="PropertySet"/>, never <c>Pset_…</c>) with text <see cref="Properties"/>.
/// </summary>
public sealed record PartTypeImport(string Key, string Name, IReadOnlyList<PartBodyImport> Bodies)
{
    public string IfcClass { get; init; } = Lapin.Model.IfcClass.BuildingElementProxy;
    public string? PredefinedType { get; init; }
    public string? Description { get; init; }
    public string? PropertySet { get; init; }
    public IReadOnlyDictionary<string, string>? Properties { get; init; }

    /// <summary>
    /// Contract 1.6: the type as a parametric part, a definition in the Parts editor's schema (<c>{params, sketches?, bodies,
    /// features?, sizes?}</c>, metres and degrees, the part's frame; docs/plan-parts-editor.md), checked as <c>studio.createPart</c>
    /// checks one, so its parameters drive its bodies in Lapin. A body's <c>material</c> there is a material's name (made, in the
    /// body's <c>colour</c> #rrggbb, when the project has none of that name), never an id. A chamfer, fillet or push/pull among its
    /// <c>features</c> given by its points (<c>a</c>, <c>b</c>; <c>point</c>, <c>normal</c>) at the defaults, without <c>anchors</c>,
    /// is found on its body (<c>on</c>, when not named) and anchored to the bodies' corners as the Parts editor anchors a picked step,
    /// so it follows the parameters; a step whose edge or face no body has keeps the type out with why. With no <c>bodies</c> of its
    /// own, <see cref="Bodies"/> are its bodies, fixed (its parameters then drive nothing). Null: a static type of <see cref="Bodies"/>, as in 1.5.
    /// </summary>
    public JsonObject? Definition { get; init; }
}

/// <summary>
/// A body: its name and triangles (metres, the part's own frame; a curve already laid by Lapin's chord rule). <see cref="Material"/>
/// names a material of the project (made, in <see cref="Colour"/>, when the project has none of that name); without one the body
/// takes the colour alone through a material named after it.
/// </summary>
public sealed record PartBodyImport(string Name, IReadOnlyList<Vec3> Vertices, IReadOnlyList<(int A, int B, int C)> Triangles)
{
    public string? Material { get; init; }
    /// <summary>#rrggbb.</summary>
    public string? Colour { get; init; }
}

/// <summary>
/// Where an instance stands: the images of the part's x, y and z axes and of its origin, world, metres (a rigid placement, maybe
/// mirrored). Lapin keeps a turn about z as the placed part's rotation, and any other turn as its tilt.
/// </summary>
public readonly record struct PartPlacement(Vec3 Origin, Vec3 X, Vec3 Y, Vec3 Z)
{
    public static readonly PartPlacement Identity = new(Vec3.Zero, new Vec3(1, 0, 0), new Vec3(0, 1, 0), Vec3.UnitZ);

    /// <summary>A placement from a 4 × 4 matrix of rows for a row vector on the left (the translation in the last row), scaled to metres by <paramref name="unit"/> (metres per unit).</summary>
    public static PartPlacement FromRows(double[][] m, double unit) => new(
        new Vec3(m[3][0] * unit, m[3][1] * unit, m[3][2] * unit),
        new Vec3(m[0][0], m[0][1], m[0][2]), new Vec3(m[1][0], m[1][1], m[1][2]), new Vec3(m[2][0], m[2][1], m[2][2]));

    /// <summary>A point of the part's frame in the world.</summary>
    public Vec3 Apply(Vec3 p) => Origin + X * p.X + Y * p.Y + Z * p.Z;

    /// <summary>Why it is not a rigid placement (axes of length one, square to each other), or null.</summary>
    public string? Problem()
    {
        const double tol = 1e-6;
        if (Math.Abs(X.Length - 1) > tol || Math.Abs(Y.Length - 1) > tol || Math.Abs(Z.Length - 1) > tol) return "its placement scales the part";
        if (Math.Abs(Vec3.Dot(X, Y)) > tol || Math.Abs(Vec3.Dot(Y, Z)) > tol || Math.Abs(Vec3.Dot(Z, X)) > tol) return "its placement shears the part";
        return null;
    }
}

/// <summary>An instance: its key (stable across imports), the key of its type in this import, where it stands, its name (else its type's) and text properties in the type's set.</summary>
public sealed record PartInstanceImport(string Key, string TypeKey, PartPlacement At)
{
    public string? Name { get; init; }
    public IReadOnlyDictionary<string, string>? Properties { get; init; }
}

/// <summary>What an import made: each type and instance with its id (a GlobalId) and whether it is new; what was left out, with why; how many placed parts were taken out.</summary>
public sealed record PartImportResult(IReadOnlyList<PartImported> Types, IReadOnlyList<PartImported> Instances, IReadOnlyList<PartImportProblem> Problems, int Removed);

/// <summary>A type or instance made (<see cref="Created"/>) or updated, and the fields of it kept as the user changed them (<c>name</c>, <c>ifcClass</c>, <c>predefinedType</c>, <c>material:&lt;body&gt;</c>).</summary>
public sealed record PartImported(string Key, string Id, bool Created, IReadOnlyList<string> Kept);

public sealed record PartImportProblem(string Key, string Reason);

/// <summary>An imported part type as it stands: its key, id, name, IFC class and predefined type, and each body's material (by body name).</summary>
public sealed record ImportedPartType(string Key, string Id, string Name, string IfcClass, string? PredefinedType, IReadOnlyDictionary<string, string?> Materials, int Instances);
