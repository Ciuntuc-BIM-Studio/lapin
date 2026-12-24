using System.Runtime.CompilerServices;
using Lapin.Drawing.Import;

namespace Lapin.Platform;

/// <summary>
/// A CAD drawing's bytes, a DXF or a DWG, read as the one <see cref="DxfDocument"/> the importer, the links and the profile
/// libraries take (docs/dxf-import.md, DWG): a DWG by Lapin's DWG reader (Lapin.Dwg, docs/plan-dwg.md), anything else by
/// <see cref="DxfReader"/>. A DWG of a version the reader does not know, or a damaged one, is refused with a sentence
/// naming the version and suggesting DXF (an <see cref="InvalidDataException"/>, as the DXF reader's refusals are).
/// </summary>
public static class DrawingFiles
{
    /// <summary>The file types File → Import DXF… and Link DXF… pick.</summary>
    public static readonly string[] Extensions = ["dxf", "dwg"];

    public static DxfDocument Read(byte[] bytes) => DxfReader.IsDwg(bytes) ? Dwg(bytes) : DxfReader.Read(bytes);

    // A method of its own, not inlined: the browser's engine runs Lapin.Dwg in the interpreter, and compiled code
    // names its types only here (docs/plan-browser-engine.md, Lazy parts).
    [MethodImpl(MethodImplOptions.NoInlining)]
    static DxfDocument Dwg(byte[] bytes) => Lapin.Drawing.Import.Dwg.DwgReader.Read(bytes);
}
