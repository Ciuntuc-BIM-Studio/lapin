using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #384 (an IFC4 file in millimetres imported and exported again): what the file says of a reference is
/// written back in the export's metres, the doors and windows its walls' openings hold keep filling them when the walls
/// are made native from their triangles, and a referenced wall deleted says which of its doors went with it.
/// </summary>
public partial class IfcRecognitionTests
{
    /// <summary>A door alone in a file in millimetres, with a length in a set of its own and a quantity: 780 × 2100.</summary>
    string DoorInMillimetres()
    {
        var x = new Foreign();
        var door = x.Element("IFCDOOR", "mm-door", "D1", x.Place(0, 0, 0), x.Shape(x.Box(0, 0, 0, 780, 60, 2100)), "2100.", "780.", E("DOOR"), E("SINGLE_SWING_LEFT"), Null);
        var width = x.F.Add("IFCPROPERTYSINGLEVALUE", S("ClearWidth"), Null, "IFCPOSITIVELENGTHMEASURE(740.)", Null);
        var label = x.F.Add("IFCPROPERTYSINGLEVALUE", S("Mark"), Null, "IFCLABEL('D-01')", Null);
        var set = x.F.Add("IFCPROPERTYSET", x.G("mm-pset"), Null, S("Company_Door"), Null, L([width, label]));
        x.F.Add("IFCRELDEFINESBYPROPERTIES", x.G("mm-pset-rel"), Null, Null, Null, L([door]), set);
        var q = x.F.Add("IFCQUANTITYLENGTH", S("Width"), Null, Null, "780.", Null);
        var area = x.F.Add("IFCQUANTITYAREA", S("Area"), Null, Null, "1.638", Null);
        var qs = x.F.Add("IFCELEMENTQUANTITY", x.G("mm-qto"), Null, S("Qto_DoorBaseQuantities"), Null, Null, L([q, area]));
        x.F.Add("IFCRELDEFINESBYPROPERTIES", x.G("mm-qto-rel"), Null, Null, Null, L([door]), qs);
        return x.Write(Path.Combine(_dir, "door-mm.ifc"));
    }

    static StepFile Exported(Fixture f, string dir, string name)
    {
        var path = Path.Combine(dir, name);
        IfcExport.Write(f.Session, path);
        return StepFile.Read(File.ReadAllBytes(path));
    }

    [Fact]
    public void A_references_carried_lengths_are_written_in_the_exports_metres()
    {
        var f = Full();
        IfcImport.Run(f.Session, DoorInMillimetres(), new IfcImportOptions("reference"), out _);
        var door = f.Model.Get(Guid("foreign-test", "mm-door"))!;
        Assert.True(StoredBodies.Has(door));
        var step = Exported(f, _dir, "door-mm-out.ifc");
        var written = Assert.Single(step.OfType("IFCDOOR"));
        // OverallHeight and OverallWidth: 2.1 × 0.78 m, not 2100 × 780 (the report: a schedule read the doors 780 m wide).
        Assert.Equal(2.1, (double)written[8]!, 9);
        Assert.Equal(0.78, (double)written[9]!, 9);
        var lengths = step.OfType("IFCPROPERTYSINGLEVALUE").Where(p => (string?)p[0] == "ClearWidth").ToList();
        Assert.Equal(0.74, (double)((StepTyped)Assert.Single(lengths)[2]!).Value!, 9);
        // A label stays as it was; a quantity's length in metres; an area in a file of millimetres with no area unit, as it was.
        Assert.Equal("D-01", (string)((StepTyped)step.OfType("IFCPROPERTYSINGLEVALUE").Single(p => (string?)p[0] == "Mark")[2]!).Value!);
        Assert.Equal(0.78, (double)step.OfType("IFCQUANTITYLENGTH").Single(q => (string?)q[0] == "Width")[3]!, 9);
        Assert.Equal(1.638, (double)step.OfType("IFCQUANTITYAREA").Single(q => (string?)q[0] == "Area")[3]!, 9);
    }

    [Fact]
    public void A_door_imported_before_its_lengths_were_kept_in_metres_is_written_in_metres_by_its_body()
    {
        var f = Full();
        IfcImport.Run(f.Session, DoorInMillimetres(), new IfcImportOptions("reference"), out _);
        // As a project imported by an older build holds it: the file's millimetres, no mark of SI.
        var door = f.Model.Get(Guid("foreign-test", "mm-door"))!;
        f.Session.Edit("old", edit =>
        {
            var attrs = door.CloneAttrs();
            var src = (JsonObject)attrs[IfcSource.Key]!;
            src.Remove(IfcCarry.SiKey);
            var a = (JsonArray)src["e"]!["a"]!;
            a[8] = "2100.";
            a[9] = "780.";
            edit.Replace(door.With(attrs: attrs));
        });
        var written = Assert.Single(Exported(f, _dir, "door-old-out.ifc").OfType("IFCDOOR"));
        Assert.Equal(2.1, (double)written[8]!, 9);
        Assert.Equal(0.78, (double)written[9]!, 9);
    }

    /// <summary>
    /// The wall of <see cref="WallWithDoor"/> as a B-rep (its opening cut into its body, so only its triangles read it), its door's
    /// body standing out of the wall's face (a frame and architraves the file draws past the hole): no box of it inside the hole.
    /// </summary>
    string BrepWallWithDoorOut()
    {
        var x = new Foreign();
        var wallPl = x.Place(0, 0, 0);
        var wall = x.Element("IFCWALL", "ref-wall", "W1", wallPl, x.Shape(x.Box(2500, 0, 0, 5000, 300, 2800)), E("STANDARD"));
        x.Material(wall, x.Brick);
        var op = x.Element("IFCOPENINGELEMENT", "ref-op", "Door opening", x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(2000, 0, 0, 900, 500, 2100)), E("OPENING"));
        var door = x.Element("IFCDOOR", "ref-door", "D1", x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(2000, 700, 0, 900, 100, 2100)), "2100.", "900.", E("DOOR"), E("SINGLE_SWING_RIGHT"), Null);
        x.F.Add("IFCRELVOIDSELEMENT", x.G("ref-v"), Null, Null, Null, wall, op);
        x.F.Add("IFCRELFILLSELEMENT", x.G("ref-f"), Null, Null, Null, op, door);
        return x.Write(Path.Combine(_dir, "wall-door-out-of-face.ifc"));
    }

    [Fact]
    public void A_wall_made_native_from_its_triangles_keeps_its_files_opening_and_what_fills_it()
    {
        var (wallId, doorId) = (Guid("foreign-test", "ref-wall"), Guid("foreign-test", "ref-door"));
        var f = Full();
        IfcImport.Run(f.Session, BrepWallWithDoorOut(), new IfcImportOptions("reference"), out _);
        f.Session.Edit("Recognise", edit => MeshRecognition.Recognize(edit, f.Session.Catalog, [wallId, doorId]));
        var step = Exported(f, _dir, "wall-door-out-of-face-out.ifc");
        // The file's opening, under its GlobalId, filled by the file's door (the door's box stood outside the hole: it was left
        // a reference beside an empty opening, and the export lost the relationship).
        var opening = Assert.Single(step.OfType("IFCOPENINGELEMENT"));
        Assert.Equal(Guid("foreign-test", "ref-op"), (string?)opening[0]);
        var fill = Assert.Single(step.OfType("IFCRELFILLSELEMENT"));
        Assert.Equal(opening.Id, ((StepRef)fill[4]!).Id);
        Assert.Equal(doorId, (string?)step.Get(fill[5])![0]);
    }

    [Fact]
    public void A_referenced_wall_deleted_says_which_doors_went_with_it_or_keeps_them()
    {
        var (wallId, doorId) = (Guid("foreign-test", "ref-wall"), Guid("foreign-test", "ref-door"));
        var f = Full();
        IfcImport.Run(f.Session, WallWithDoor(), new IfcImportOptions("reference"), out _);
        var r = f.Run("element.delete", new JsonObject { ["id"] = wallId })!;
        Assert.Equal(doorId, (string?)Assert.Single((JsonArray)r["alsoDeleted"]!));
        Assert.Contains("keepHosted", (string)r["warning"]!);
        Assert.Null(f.Model.Get(doorId));

        var g = Full();
        IfcImport.Run(g.Session, WallWithDoor(), new IfcImportOptions("reference"), out _);
        Assert.Null(g.Run("element.delete", new JsonObject { ["id"] = wallId, ["keepHosted"] = true }));
        Assert.Null(g.Model.Get(wallId));
        // The door stays, a reference filling nothing, its GlobalId its own.
        Assert.True(StoredBodies.Has(g.Model.Get(doorId)!));
        Assert.Null(ReferenceFills.HostOf(g.Model, doorId));
    }

    [Fact]
    public void Openings_side_by_side_that_read_as_one_hole_stay_the_files_two_each_with_its_fill()
    {
        // Report #384 (2): glazed panels one beside the next, their openings touching, read from the wall's triangles as one hole.
        var x = new Foreign();
        var wallPl = x.Place(0, 0, 0);
        var wall = x.Element("IFCWALL", "pair-wall", "W1", wallPl, x.Shape(x.Box(2500, 0, 0, 5000, 300, 2800)), E("STANDARD"));
        x.Material(wall, x.Brick);
        foreach (var (key, cx) in new[] { ("a", 1550.0), ("b", 2450.0) })
        {
            var op = x.Element("IFCOPENINGELEMENT", "pair-op-" + key, "Panel opening " + key, x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(cx, 0, 0, 900, 500, 2100)), E("OPENING"));
            var win = x.Element("IFCWINDOW", "pair-win-" + key, "Panel " + key, x.Place(0, 0, 0, 0, wallPl), x.Shape(x.Box(cx, 0, 0, 880, 60, 2080)), "2100.", "900.", E("WINDOW"), Null, Null);
            x.F.Add("IFCRELVOIDSELEMENT", x.G("pair-v-" + key), Null, Null, Null, wall, op);
            x.F.Add("IFCRELFILLSELEMENT", x.G("pair-f-" + key), Null, Null, Null, op, win);
        }
        var f = Full();
        IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "wall-pair.ifc")), new IfcImportOptions("reference"), out _);
        var ids = new[] { "pair-wall", "pair-win-a", "pair-win-b" }.Select(k => Guid("foreign-test", k)).ToList();
        f.Session.Edit("Recognise", edit => MeshRecognition.Recognize(edit, f.Session.Catalog, ids));
        var step = Exported(f, _dir, "wall-pair-out.ifc");
        var openings = step.OfType("IFCOPENINGELEMENT").Select(o => (string)o[0]!).ToHashSet();
        Assert.Equal(new[] { "pair-op-a", "pair-op-b" }.Select(k => Guid("foreign-test", k)).ToHashSet(), openings);
        var fills = step.OfType("IFCRELFILLSELEMENT").Select(r => ((string)step.Get(r[4])![0]!, (string)step.Get(r[5])![0]!)).ToHashSet();
        Assert.Equal(new[] { "a", "b" }.Select(k => (Guid("foreign-test", "pair-op-" + k), Guid("foreign-test", "pair-win-" + k))).ToHashSet(), fills);
    }

    /// <summary>
    /// Audit 28.12.2026: a profile drawn with lines trimmed by parameter (a 300 mm square, each side an IfcLine of a 300 mm
    /// vector from 0 to 1) in a file in millimetres. A line's parameter counts its vector's lengths, it is no length itself:
    /// the vector goes to 0.3 m and the parameters stay 0 and 1. They were divided by 1000 as well, so the re-exported
    /// profile's sides were 0.3 mm long. An arc's parameters are angles, as before.
    /// </summary>
    [Fact]
    public void A_carried_profiles_lines_trimmed_by_parameter_keep_their_parameters_in_metres()
    {
        var x = new Foreign();
        string Side(double px, double py, double dx, double dy)
        {
            var line = x.F.Add("IFCLINE", x.F.Add("IFCCARTESIANPOINT", $"({R(px)},{R(py)})"), x.F.Add("IFCVECTOR", x.F.Add("IFCDIRECTION", $"({R(dx)},{R(dy)})"), "300."));
            var trimmed = x.F.Add("IFCTRIMMEDCURVE", line, "(IFCPARAMETERVALUE(0.))", "(IFCPARAMETERVALUE(1.))", ".T.", E("PARAMETER"));
            return x.F.Add("IFCCOMPOSITECURVESEGMENT", E("CONTINUOUS"), ".T.", trimmed);
        }
        var outline = x.F.Add("IFCCOMPOSITECURVE", L([Side(0, 0, 1, 0), Side(300, 0, 0, 1), Side(300, 300, -1, 0), Side(0, 300, 0, -1)]), ".F.");
        var prof = x.F.Add("IFCARBITRARYCLOSEDPROFILEDEF", E("AREA"), S("Square 300"), outline);
        var mat = x.F.Add("IFCMATERIAL", S("Concrete C30/37"), Null, S("Concrete"));
        var set = x.F.Add("IFCMATERIALPROFILESET", S("Square 300"), Null, L([x.F.Add("IFCMATERIALPROFILE", Null, Null, mat, prof, Null, Null)]), Null);
        var column = x.Element("IFCCOLUMN", "trim-col", "C1", x.Place(0, 0, 0), x.Shape(x.Box(0, 0, 0, 300, 300, 3000)), E("COLUMN"));
        x.Material(column, x.F.Add("IFCMATERIALPROFILESETUSAGE", set, "5", Null));
        var f = Full();
        IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "trimmed-profile-mm.ifc")), new IfcImportOptions("reference"), out _);
        var step = Exported(f, _dir, "trimmed-profile-mm-out.ifc");
        var written = Assert.Single(step.OfType("IFCARBITRARYCLOSEDPROFILEDEF"), p => (string?)p[1] == "Square 300");
        // As any reader takes it, Lapin's own here: the square's corners in metres.
        var corners = new IfcModel(step).CurvePoints(((StepRef)written[2]!).Id);
        Assert.Equal(0.3, corners.Max(p => p.X) - corners.Min(p => p.X), 9);
        Assert.Equal(0.3, corners.Max(p => p.Y) - corners.Min(p => p.Y), 9);
        foreach (var t in step.OfType("IFCTRIMMEDCURVE"))
            if (step.Get(t[0])?.Type == "IFCLINE") Assert.Equal(1.0, (double)((StepTyped)((List<object?>)t[2]!)[0]!).Value!, 12);
    }
}
