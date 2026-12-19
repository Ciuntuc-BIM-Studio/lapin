using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using Lapin.Geometry;

namespace Lapin.Mesh;

/// <summary>
/// Minimal 3MF (3D Manufacturing Format, Core Spec 1.2.3) writer: OPC zip containing
/// <c>[Content_Types].xml</c>, <c>_rels/.rels</c>, and <c>3D/3dmodel.model</c> in millimetres, Z-up.
/// Preserves separate bodies/elements and base material colours for CNC/CAM and additive manufacturing.
/// </summary>
public static class ThreeMfWriter
{
    const string ContentTypesXml =
        """<?xml version="1.0" encoding="UTF-8"?>""" + "\n" +
        """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">""" + "\n" +
        """  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>""" + "\n" +
        """  <Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/>""" + "\n" +
        """</Types>""" + "\n";

    const string RelsXml =
        """<?xml version="1.0" encoding="UTF-8"?>""" + "\n" +
        """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""" + "\n" +
        """  <Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/>""" + "\n" +
        """</Relationships>""" + "\n";

    public static byte[] Write(MeshScene scene)
    {
        // A survey-origin export keeps positions relative to the survey point; the root adds the real coordinates back.
        var (rx, ry, rz) = scene.RootOffset;
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8"?>""").Append('\n');
        sb.Append("""<model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">""").Append('\n');
        sb.Append("  <metadata name=\"Application\">Lapin</metadata>\n");
        if (!string.IsNullOrWhiteSpace(scene.Project))
            sb.Append("  <metadata name=\"Title\">").Append(Esc(scene.Project)).Append("</metadata>\n");
        sb.Append("  <resources>\n");

        // Base materials (id = 1)
        if (scene.Materials.Count > 0)
        {
            sb.Append("    <basematerials id=\"1\">\n");
            foreach (var m in scene.Materials)
            {
                var r = (byte)Math.Clamp((int)Math.Round(m.R * 255), 0, 255);
                var g = (byte)Math.Clamp((int)Math.Round(m.G * 255), 0, 255);
                var b = (byte)Math.Clamp((int)Math.Round(m.B * 255), 0, 255);
                var a = (byte)Math.Clamp((int)Math.Round(m.Alpha * 255), 0, 255);
                sb.Append($"      <base name=\"{Esc(m.Name)}\" displaycolor=\"#{r:X2}{g:X2}{b:X2}{a:X2}\"/>\n");
            }
            sb.Append("    </basematerials>\n");
        }

        var nextId = 2;
        var built = new List<int>();
        foreach (var grp in scene.Groups)
            foreach (var e in grp.Elements.SelectMany(x => x.Flatten()))
            {
                if (e.Parts.Count == 0) continue;
                var objId = nextId++;
                built.Add(objId);
                sb.Append($"    <object id=\"{objId}\" type=\"model\" name=\"{Esc(e.Name)}\">\n");
                sb.Append("      <mesh>\n");
                sb.Append("        <vertices>\n");
                var offsets = new int[e.Parts.Count];
                var vCount = 0;
                for (var pi = 0; pi < e.Parts.Count; pi++)
                {
                    offsets[pi] = vCount;
                    var pos = e.Parts[pi].Positions;
                    for (var i = 0; i + 2 < pos.Length; i += 3)
                    {
                        sb.Append("          <vertex x=\"").Append(Fmt((pos[i] + rx) * 1000.0))
                          .Append("\" y=\"").Append(Fmt((pos[i + 1] + ry) * 1000.0))
                          .Append("\" z=\"").Append(Fmt((pos[i + 2] + rz) * 1000.0)).Append("\"/>\n");
                        vCount++;
                    }
                }
                sb.Append("        </vertices>\n");
                sb.Append("        <triangles>\n");
                for (var pi = 0; pi < e.Parts.Count; pi++)
                {
                    var p = e.Parts[pi];
                    var off = offsets[pi];
                    var matAttr = scene.Materials.Count > 0 && p.Material >= 0 && p.Material < scene.Materials.Count
                        ? $" pid=\"1\" p1=\"{p.Material}\""
                        : "";
                    var idx = p.Indices;
                    for (var t = 0; t + 2 < idx.Length; t += 3)
                        sb.Append($"          <triangle v1=\"{off + idx[t]}\" v2=\"{off + idx[t + 1]}\" v3=\"{off + idx[t + 2]}\"{matAttr}/>\n");
                }
                sb.Append("        </triangles>\n");
                sb.Append("      </mesh>\n");
                sb.Append("    </object>\n");
            }

        sb.Append("  </resources>\n");
        sb.Append("  <build>\n");
        foreach (var id in built) sb.Append($"    <item objectid=\"{id}\"/>\n");
        sb.Append("  </build>\n");
        sb.Append("</model>\n");

        return PackZip(sb.ToString());
    }

    /// <summary>Export named solids (in metres) as a 3MF package in millimetres, Z-up.</summary>
    public static byte[] FromSolids(IReadOnlyList<(string Name, Solid Solid)> solids, string origin = "corner", string title = "Lapin Part")
    {
        var shift = CncCheck.OriginShift(solids.Select(s => s.Solid), origin);

        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8"?>""").Append('\n');
        sb.Append("""<model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">""").Append('\n');
        sb.Append("  <metadata name=\"Application\">Lapin</metadata>\n");
        sb.Append("  <metadata name=\"Title\">").Append(Esc(title)).Append("</metadata>\n");
        sb.Append("  <resources>\n");

        var nextId = 1;
        var built = new List<int>();
        foreach (var (name, solid) in solids)
        {
            var tris = Measure.Triangles(solid).ToList();
            if (tris.Count == 0) continue;
            var objId = nextId++;
            built.Add(objId);
            sb.Append($"    <object id=\"{objId}\" type=\"model\" name=\"{Esc(name)}\">\n");
            sb.Append("      <mesh>\n        <vertices>\n");
            foreach (var v in solid.Vertices)
            {
                var p = v + shift;
                sb.Append("          <vertex x=\"").Append(Fmt(p.X * 1000.0))
                  .Append("\" y=\"").Append(Fmt(p.Y * 1000.0))
                  .Append("\" z=\"").Append(Fmt(p.Z * 1000.0)).Append("\"/>\n");
            }
            sb.Append("        </vertices>\n        <triangles>\n");
            foreach (var (ia, ib, ic) in tris)
                sb.Append($"          <triangle v1=\"{ia}\" v2=\"{ib}\" v3=\"{ic}\"/>\n");
            sb.Append("        </triangles>\n      </mesh>\n    </object>\n");
        }

        sb.Append("  </resources>\n  <build>\n");
        foreach (var id in built) sb.Append($"    <item objectid=\"{id}\"/>\n");
        sb.Append("  </build>\n</model>\n");

        return PackZip(sb.ToString());
    }

    static byte[] PackZip(string modelXml)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Add(string path, string text)
            {
                var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
                using var s = entry.Open();
                var bytes = Encoding.UTF8.GetBytes(text);
                s.Write(bytes);
            }
            Add("[Content_Types].xml", ContentTypesXml);
            Add("_rels/.rels", RelsXml);
            Add("3D/3dmodel.model", modelXml);
        }
        return ms.ToArray();
    }

    static string Fmt(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    static string Esc(string s) => SecurityElement.Escape(s) ?? "";
}
