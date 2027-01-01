using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Walls, floors, doors and windows given another type of their kind (Manage → Map imported types): a wall keeps its
/// core's middle where the old type had it (an imported wall's axis is the file's reference line, often a face), a
/// floor and a door or window as their own commands give a type.
/// </summary>
public sealed class TypeAssigner : ITypeAssigner
{
    public IReadOnlyCollection<string> TypeClasses { get; } = [IfcClass.WallType, IfcClass.SlabType, IfcClass.DoorType, IfcClass.WindowType, Roofs.RoofTypes.Class, Ceilings.TypeClass];

    public void Assign(IEdit edit, IServices services, Entity element, Entity type)
    {
        switch (element.Class)
        {
            case IfcClass.Wall:
                var bands = Walls.Section(edit.Model, element);
                var core = bands.Any(b => b.Core) ? bands.First(b => b.Core) : bands.MaxBy(b => b.To - b.From);
                var middle = (core.From + core.To) / 2;
                edit.Relate(IfcClass.RelDefinesByType, type.Id, element.Id);
                LayerSets.LayOut(edit, edit.Model.Get(element.Id)!, type, "AXIS2", (layers, negative) =>
                {
                    var i = Layers.CoreIndex(layers);
                    var before = layers.Take(i).Sum(l => l.Thickness);
                    return Math.Round(middle - (negative ? -1 : 1) * (before + layers[i].Thickness / 2), 6);
                });
                break;
            case IfcClass.Slab:
                Slabs.SetType(edit, element, type);
                break;
            case Ceilings.Class:
                Ceilings.SetType(edit, element, type);
                break;
            case IfcClass.Door or IfcClass.Window:
                Openings.SetType(edit, element, type);
                break;
            default:
                edit.Relate(IfcClass.RelDefinesByType, type.Id, element.Id);
                break;
        }
    }

    /// <summary>As WallTypes.Update and Slabs.UpdateType do after the layers changed: every wall and floor of the type on its new layers, a wall with its type's sweeps.</summary>
    /// <summary>A wall type's walls' kept reference lines, read before its layer set is rewritten in place (GitHub #377).</summary>
    public object? Updating(IEdit edit, IServices services, Entity type) =>
        type.Class == IfcClass.WallType ? WallReference.BeforeOfType(edit.Model, type.Id) : null;

    public void Updated(IEdit edit, IServices services, Entity type) => Updated(edit, services, type, null);

    public void Updated(IEdit edit, IServices services, Entity type, object? state)
    {
        var kept = state as Dictionary<string, double?>;
        foreach (var e in edit.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).ToList())
        {
            if (type.Class == IfcClass.WallType && e.Class == IfcClass.Wall)
            {
                if (kept != null) Walls.LayOut(edit, e, edit.Model.Get(type.Id)!, kept.GetValueOrDefault(e.Id));
                else Walls.LayOut(edit, e, edit.Model.Get(type.Id)!);
                WallSweepTypes.Rebuild(edit, edit.Model.Get(e.Id)!);
            }
            else if (type.Class == IfcClass.SlabType && e.Class == IfcClass.Slab) Slabs.SetType(edit, e, edit.Model.Get(type.Id)!);
            else if (type.Class == Ceilings.TypeClass && e.Class == Ceilings.Class) Ceilings.SetType(edit, e, edit.Model.Get(type.Id)!);
        }
    }
}
