using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// A STEP file read by Lapin's own STEP import (<see cref="StepBreps"/>, what File → Import STEP… reads) and given back as data,
/// placing nothing (contract 1.5, decision 5016): an extension's engine half decides what becomes what. Each distinct shape once,
/// its triangles in its own frame (metres, laid by the chord rule), with its name, product, colour and what of its faces was read;
/// each placement of a shape with its transform and the assembly occurrences it goes through. The file is only read.
/// </summary>
public static class StepProducts
{
    /// <summary>The file's shapes and placements; throws <see cref="CommandException"/> (naming <paramref name="name"/>) for a file that is not STEP Lapin reads.</summary>
    public static StepProductsRead Read(byte[] bytes, string name = "the file")
    {
        StepRead read;
        try { read = StepBreps.ReadSolids(bytes); }
        // What a malformed file can raise while it is read: a message, never the engine's failure (as studio.importStep).
        catch (Exception ex) when (ex is FormatException or InvalidDataException or IndexOutOfRangeException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or InvalidCastException or NullReferenceException or OverflowException)
        {
            throw new CommandException($"„{name}” could not be read as a STEP file: {ex.Message}");
        }
        var shapes = new List<StepShape>();
        var seen = new HashSet<int>();
        var placements = new List<StepPlacement>();
        foreach (var s in read.Solids)
        {
            if (seen.Add(s.Shape))
            {
                var local = s.Local;
                shapes.Add(new StepShape(s.Shape, s.Name, s.Product, s.Color,
                    local == null ? [] : [.. local.V], local == null ? [] : [.. local.T],
                    s.Faces, s.Read, s.Approximated, s.Skipped));
            }
            placements.Add(new StepPlacement(s.Shape, s.Product, new PartPlacement(s.At.O, s.At.X, s.At.Y, s.At.Z), s.Occurrences));
        }
        return new StepProductsRead(shapes, placements, read.Unit, read.Schema, read.Notes);
    }
}

/// <summary>A STEP file as data: its shapes, their placements, its length unit (metres per unit), schema and notes on what was left out as a whole.</summary>
public sealed record StepProductsRead(IReadOnlyList<StepShape> Shapes, IReadOnlyList<StepPlacement> Placements, double Unit, string Schema, IReadOnlyList<string> Notes);

/// <summary>
/// A shape (a solid of the file): its entity number (<see cref="Id"/>, what placements name), its own name, the product it is the
/// shape of, its colour (#rrggbb), its triangles (metres, its own frame; none when no face could be drawn), and its faces: how many,
/// how many read as the file has them, and those drawn approximately or left out, by why. A shape with a face left out is not the
/// file's shape: a caller keeps it out, or a reference, never a part (the fidelity rule).
/// </summary>
public sealed record StepShape(int Id, string Name, string? Product, string? Colour, IReadOnlyList<Vec3> Vertices, IReadOnlyList<(int A, int B, int C)> Triangles,
    int Faces, int Read, IReadOnlyDictionary<string, int> Approximated, IReadOnlyDictionary<string, int> Skipped);

/// <summary>A placement of a shape: the product it stands for, its transform (its frame into the file's top one, metres), and the assembly occurrences it goes through, top first („Side:2”).</summary>
public sealed record StepPlacement(int Shape, string? Product, PartPlacement At, IReadOnlyList<string> Occurrences);
