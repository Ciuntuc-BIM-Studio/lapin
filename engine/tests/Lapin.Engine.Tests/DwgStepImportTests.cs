using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The DWG and STEP readers wired to their commands (audit of 24.12.2026, A2.1 and A2.2): a DWG comes in through Import DXF's
/// commands (<c>drafting.dxfInfo</c>, <c>drafting.importDxf</c>, <c>drafting.linkDxf</c>) as a DXF does, and a STEP file's solids
/// through <c>studio.importStep</c> as Studio body solids, placed and in its units, with what of them was read said.
/// </summary>
public class DwgStepImportTests(ITestOutputHelper output)
{
    static Fixture Drafting() => new(new DraftingModule());
    static Fixture Studio() => new(new DraftingModule(), new StudioModule());
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Dwg(string version) => Convert.ToBase64String(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "dwg", $"synthetic_{version}.dwg")));

    public static TheoryData<string> Versions => new() { "AC1018", "AC1024", "AC1027", "AC1032" };

    // ------------------------------------------------------------ DWG

    /// <summary>
    /// The fixture drawing (100 lines on WALLS, 20 circles, 10 arcs, a bulged polyline, a text, a two-line MTEXT, a point, 5 inserts
    /// of DOOR, millimetres) looked at and imported by the DXF commands, in every version the reader knows: one undo step.
    /// </summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void A_DWG_is_looked_at_and_imported_by_the_DXF_commands(string version)
    {
        var f = Drafting();
        var plan = Plan(f);
        var info = f.Session.Query("drafting.dxfInfo", new JsonObject { ["viewId"] = plan, ["name"] = "plan.dwg", ["data"] = Dwg(version) })!;
        Assert.Equal("DWG", (string?)info["format"]);
        Assert.Equal(version, (string?)info["version"]);
        Assert.Equal(DxfImport.DwgRelease(version), (string?)info["release"]);
        // $INSUNITS says millimetres (the drawing is only 0.1 m across in them, so the dialog proposes metres, as for a DXF).
        Assert.Equal(4, (int)info["units"]!["insunits"]!);
        Assert.Equal("mm", (string?)info["units"]!["declared"]);
        Assert.Equal(100 + 5, (int)info["counts"]!["lines"]!); // the door's line in each of its 5 inserts
        Assert.Contains(info["layers"]!.AsArray(), l => (string?)l!["name"] == "WALLS");

        var before = Drafts.On(f.Model, plan).Count();
        var r = f.Run("drafting.importDxf", new JsonObject { ["viewId"] = plan, ["name"] = "plan.dwg", ["data"] = Dwg(version), ["units"] = "mm" })!;
        output.WriteLine(r.ToJsonString());
        Assert.Equal("mm", (string?)r["units"]);
        var shapes = Drafts.On(f.Model, plan).Select(Drafts.ShapeOf).Where(s => s != null).ToList();
        Assert.True(shapes.Count >= 100 + 20 + 10 + 1, $"{shapes.Count} shapes");
        // In metres: the line from (42, 0) to (42, 10) mm.
        Assert.Contains(shapes, s => s is Line l && (l.A - new Vec2(0.042, 0)).Length < 1e-9 && (l.B - new Vec2(0.042, 0.01)).Length < 1e-9);
        // The text and the MTEXT's two lines.
        Assert.Equal(3, (int)r["texts"]!);
        // A paper space's viewport is no drawing: not said as left out.
        Assert.Empty(r["notes"]!.AsArray());
        f.Session.Undo();
        Assert.Equal(before, Drafts.On(f.Model, plan).Count());
    }

    [Fact]
    public void A_DWG_links_like_a_DXF()
    {
        var f = Drafting();
        var plan = Plan(f);
        var r = f.Run("drafting.linkDxf", new JsonObject { ["viewId"] = plan, ["name"] = "plan.dwg", ["data"] = Dwg("AC1032") })!;
        Assert.NotNull((string?)r["id"] ?? (string?)r["linkId"]);
    }

    /// <summary>A DWG of a version the reader does not know is refused naming the version and saying how to bring it (DXF).</summary>
    [Fact]
    public void A_DWG_version_it_cannot_read_is_refused_naming_it_and_suggesting_DXF()
    {
        var f = Drafting();
        var plan = Plan(f);
        string Why(string head)
        {
            var b = new byte[0x200];
            Encoding.ASCII.GetBytes(head).CopyTo(b, 0);
            return Assert.Throws<CommandException>(() => f.Run("drafting.importDxf", new JsonObject { ["viewId"] = plan, ["name"] = "old.dwg", ["data"] = Convert.ToBase64String(b) })).Message;
        }
        foreach (var (v, release) in new[] { ("AC1021", "2007"), ("AC1015", "R13–2000"), ("AC1009", "AC1009") })
        {
            var why = Why(v);
            Assert.Contains(release, why);
            Assert.Contains("DXF", why);
        }
        Assert.Contains("damaged", Why("AC1032"));
    }

    // ------------------------------------------------------------ STEP

    static (Fixture F, string Box, string Cylinder) Parts()
    {
        var f = Studio();
        var box = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(1, 2), ["width"] = 1, ["length"] = 2, ["height"] = 0.5, ["name"] = "Block" })!["id"]!;
        var cyl = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "cylinder", ["at"] = new JsonArray(5, 0), ["radius"] = 0.3, ["height"] = 1.2, ["name"] = "Shaft" })!["id"]!;
        return (f, box, cyl);
    }

    static (Vec3 Min, Vec3 Max) Box(IEnumerable<Vec3> pts)
    {
        var l = pts.ToList();
        return (new(l.Min(p => p.X), l.Min(p => p.Y), l.Min(p => p.Z)), new(l.Max(p => p.X), l.Max(p => p.Y), l.Max(p => p.Z)));
    }

    static List<Vec3> Points(Session s, string id) => [.. s.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices)];
    static double Volume(Session s, string id) => s.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>A box and a cylinder written by Lapin's STEP export come back as Studio body solids where they were, with their volumes, every face read.</summary>
    [Fact]
    public void STEP_solids_come_in_as_Studio_body_solids_in_place()
    {
        var (src, box, cyl) = Parts();
        var (bytes, _) = StepExport.Bytes(src.Session, "parts.step");
        var f = Studio();
        var before = f.Model.Entities.Count();
        var r = f.Run("studio.importStep", new JsonObject { ["name"] = "parts.step", ["data"] = Convert.ToBase64String(bytes) })!;
        output.WriteLine(r.ToJsonString());
        Assert.Equal(2, (int)r["solids"]!);
        Assert.Equal(2, (int)r["made"]!);
        Assert.Equal("mm", (string?)r["units"]);
        Assert.Equal((int)r["faces"]!["total"]!, (int)r["faces"]!["read"]!);
        Assert.Empty(r["faces"]!["skipped"]!.AsObject());
        var ids = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        foreach (var id in ids) Assert.Equal("body", f.Model.Get(id)!.Str("operation"));
        string Named(string n) => ids.Single(i => f.Model.Get(i)!.Name == n);
        foreach (var (name, source) in new[] { ("Block", box), ("Shaft", cyl) })
        {
            var (a, b) = (Box(Points(src.Session, source)), Box(Points(f.Session, Named(name))));
            // Within the chords' 2 mm: the export's cylinder and the import's are faceted from different starting angles.
            Assert.True((a.Min - b.Min).Length < 2e-3 && (a.Max - b.Max).Length < 2e-3, $"{name}: {a} / {b}");
            var (v0, v1) = (Volume(src.Session, source), Volume(f.Session, Named(name)));
            output.WriteLine($"{name}: volume {v1:0.######} / {v0:0.######}");
            Assert.InRange(v1 / v0, 0.985, 1.015);
        }
        // One group named after the file, in one undo step.
        Assert.Contains(f.Model.Entities, e => e.Name == "parts" && e.Class == Groups.Class);
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    /// <summary>A file in metres, not millimetres: the same numbers, a thousand times bigger.</summary>
    [Fact]
    public void A_STEP_file_s_length_unit_is_respected()
    {
        var (src, box, _) = Parts();
        var text = Encoding.UTF8.GetString(StepExport.Bytes(src.Session, "parts.step").Bytes);
        Assert.Contains("SI_UNIT(.MILLI.,.METRE.)", text);
        var metres = text.Replace("SI_UNIT(.MILLI.,.METRE.)", "SI_UNIT($,.METRE.)", StringComparison.Ordinal);
        var f = Studio();
        var r = f.Run("studio.importStep", new JsonObject { ["name"] = "big.stp", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(metres)) })!;
        Assert.Equal("m", (string?)r["units"]);
        var id = r["ids"]!.AsArray().Select(x => (string)x!).Single(i => f.Model.Get(i)!.Name == "Block");
        var (a, b) = (Box(Points(src.Session, box)), Box(Points(f.Session, id)));
        Assert.Equal((a.Max - a.Min).X * 1000, (b.Max - b.Min).X, 3);
    }

    /// <summary>
    /// An assembly (AP214's way): the box's representation placed twice in an assembly's by representation relationships with an
    /// item-defined transformation (5 m along x; 10 m along y turned a quarter about z): two solids, there, and none at the part's own origin.
    /// </summary>
    [Fact]
    public void An_assembly_places_each_occurrence_of_a_part()
    {
        var f0 = Studio();
        var box = (string)f0.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(0.5, 1), ["width"] = 1, ["length"] = 2, ["height"] = 0.5, ["name"] = "Block" })!["id"]!;
        var text = Encoding.UTF8.GetString(StepExport.Bytes(f0.Session, "part.step").Bytes);
        var ids = System.Text.RegularExpressions.Regex.Matches(text, @"#(\d+)=").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        var rep = System.Text.RegularExpressions.Regex.Match(text, @"#(\d+)=ADVANCED_BREP_SHAPE_REPRESENTATION\('[^']*',\(#\d+,[^)]*\),(#\d+)\)");
        Assert.True(rep.Success);
        var (part, context) = (rep.Groups[1].Value, rep.Groups[2].Value);
        var n = ids.Max() + 1;
        int N() => n++;
        var sb = new StringBuilder();
        int Axis(double x, double y, bool turned)
        {
            var (p, z, d) = (N(), N(), N());
            sb.Append($"#{p}=CARTESIAN_POINT('',({x},{y},0.));\n#{z}=DIRECTION('',(0.,0.,1.));\n#{d}=DIRECTION('',({(turned ? "0." : "1.")},{(turned ? "1." : "0.")},0.));\n");
            var a = N();
            sb.Append($"#{a}=AXIS2_PLACEMENT_3D('',#{p},#{z},#{d});\n");
            return a;
        }
        var origin = Axis(0, 0, false);
        var at1 = Axis(5000, 0, false);
        var at2 = Axis(0, 10000, true);
        var assembly = N();
        sb.Append($"#{assembly}=SHAPE_REPRESENTATION('assembly',(#{origin},#{at1},#{at2}),{context});\n");
        foreach (var at in new[] { at1, at2 })
        {
            var t = N();
            sb.Append($"#{t}=ITEM_DEFINED_TRANSFORMATION('','',#{origin},#{at});\n");
            sb.Append($"#{N()}=(REPRESENTATION_RELATIONSHIP('','',#{part},#{assembly})REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION(#{t})SHAPE_REPRESENTATION_RELATIONSHIP());\n");
        }
        var file = text.Replace("ENDSEC;\nEND-ISO-10303-21;", sb + "ENDSEC;\nEND-ISO-10303-21;", StringComparison.Ordinal);
        Assert.NotEqual(text, file);

        var read = StepBreps.ReadSolids(Encoding.UTF8.GetBytes(file));
        Assert.Equal(2, read.Solids.Count);
        var boxes = read.Solids.Select(s => Box(s.Mesh.V)).OrderBy(b => b.Min.Y).ToList();
        // The part spans x 0–1, y 0–2 (its centre at 0.5, 1).
        Assert.True((boxes[0].Min - new Vec3(5, 0, 0)).Length < 1e-6 && (boxes[0].Max - new Vec3(6, 2, 0.5)).Length < 1e-6, $"{boxes[0]}");
        // Turned a quarter: x → y, y → −x, then 10 m along y.
        Assert.True((boxes[1].Min - new Vec3(-2, 10, 0)).Length < 1e-6 && (boxes[1].Max - new Vec3(0, 11, 0.5)).Length < 1e-6, $"{boxes[1]}");

        var f = Studio();
        var r = f.Run("studio.importStep", new JsonObject { ["name"] = "assembly.step", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(file)) })!;
        Assert.Equal(2, (int)r["made"]!);
    }

    /// <summary>A face on a surface Lapin does not read: counted and named, and the solid stays a reference (the fidelity rule), not a solid with a hole.</summary>
    [Fact]
    public void A_face_left_out_is_said_and_keeps_its_solid_a_reference()
    {
        var f0 = Studio();
        f0.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(0, 0), ["width"] = 1, ["length"] = 1, ["height"] = 1, ["name"] = "Block" });
        var text = Encoding.UTF8.GetString(StepExport.Bytes(f0.Session, "part.step").Bytes);
        var at = text.IndexOf("=PLANE(", StringComparison.Ordinal);
        Assert.True(at > 0);
        var file = text[..at] + "=OFFSET_SURFACE(" + text[(at + "=PLANE(".Length)..];
        var f = Studio();
        var r = f.Run("studio.importStep", new JsonObject { ["name"] = "odd.step", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(file)) })!;
        output.WriteLine(r.ToJsonString());
        Assert.Equal(0, (int)r["made"]!);
        Assert.Equal(1, (int)r["references"]!);
        Assert.Equal(1, (int)r["faces"]!["skipped"]!["faces on OFFSET_SURFACE"]!);
        Assert.Equal(5, (int)r["faces"]!["read"]!);
        Assert.Equal(1, (int)r["kept"]!["faces left out"]!);
        var id = (string)r["ids"]![0]!;
        Assert.Null(f.Model.Get(id)!.Str("operation"));
    }

    [Fact]
    public void A_file_with_no_solid_is_refused_with_a_reason()
    {
        var f = Studio();
        var empty = "ISO-10303-21;\nHEADER;\nFILE_SCHEMA(('AUTOMOTIVE_DESIGN'));\nENDSEC;\nDATA;\n#1=CARTESIAN_POINT('',(0.,0.,0.));\nENDSEC;\nEND-ISO-10303-21;\n";
        var why = Assert.Throws<CommandException>(() => f.Run("studio.importStep", new JsonObject { ["name"] = "e.step", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(empty)) })).Message;
        Assert.Contains("no solid", why);
    }
}
