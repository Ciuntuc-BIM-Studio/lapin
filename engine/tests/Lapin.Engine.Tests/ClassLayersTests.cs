using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Layers named by IFC class (docs/plan-bimify.md stage 2, decision 1400; in-app idea #232): the mapping IFC class → layer (Lapin's
/// defaults, or the project's own read from a CSV file of <c>IfcClass,Layer name</c> lines), elements moved to their class's layer
/// with only the layer changing, the layers missing made, a layer switched off hiding its elements, and the layers written to IFC as
/// IfcPresentationLayerAssignment and read back.
/// </summary>
public class ClassLayersTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule());

    static string Box(Fixture f, double x, double y, double width, double length, double height) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(x, y, 0), ["width"] = width, ["length"] = length, ["height"] = height })!["id"]!;

    static List<string> LayerNames(Fixture f) => [.. DraftLayers.Stored(Spatial.Project(f.Model)!.Attrs).Select(o => (string)o["name"]!)];

    [Fact]
    public void A_CSV_file_of_class_and_layer_lines_is_read_tolerantly_and_written_back()
    {
        var text = "IFC class,Layer\n# Swedish\nIfcWall,Väggar\nifcslab;Bjälklag\nIfcDoor,\"Dörrar, inre\"\nnot a class,Junk\nIfcWall,Twice\n\nIfcWindow\tFönster\n";
        var map = ClassLayers.ParseCsv(text, out var skipped);
        Assert.Equal([(IfcClass.Wall, "Väggar"), (IfcClass.Slab, "Bjälklag"), (IfcClass.Door, "Dörrar, inre"), (IfcClass.Window, "Fönster")], map);
        // The line that is no class is counted; a class named twice keeps its first.
        Assert.Equal(1, skipped);
        var csv = ClassLayers.ToCsv(map);
        Assert.Contains("IfcDoor,\"Dörrar, inre\"", csv);
        Assert.Equal(map, ClassLayers.ParseCsv(csv, out var again));
        Assert.Equal(0, again);
    }

    [Fact]
    public void Classified_solids_go_to_their_class_layers_the_layers_made_and_only_the_layer_changes()
    {
        var f = F();
        var wall = Box(f, 0, 0, 5, 0.3, 3);
        var slab = Box(f, 10, 0, 6, 4, 0.2);
        var r = (JsonObject)f.Run("studio.bimify", new JsonObject
        {
            ["items"] = new JsonArray(new JsonObject { ["id"] = wall, ["class"] = "IfcWall" }, new JsonObject { ["id"] = slab, ["class"] = "IfcSlab", ["native"] = false }),
            ["layers"] = true,
        })!;
        Assert.Equal("Walls", f.Model.Get(wall)!.Str("layer"));
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
        Assert.Equal("Slabs", f.Model.Get(slab)!.Str("layer"));
        Assert.Equal("primitive", f.Model.Get(slab)!.Str("operation"));
        Assert.Contains("Walls", LayerNames(f));
        Assert.Contains("Slabs", LayerNames(f));
        Assert.Equal(2, r["layers"]!["created"]!.AsArray().Count);
        // One undo step: the layers go with the classes.
        f.Session.Undo();
        Assert.Null(f.Model.Get(wall)!.Str("layer"));
        Assert.DoesNotContain("Walls", LayerNames(f));
    }

    [Fact]
    public void A_solid_made_native_keeps_its_own_layer_when_layers_are_not_asked()
    {
        var f = F();
        var wall = Box(f, 0, 0, 5, 0.3, 3);
        f.Run("layers.set", new JsonObject { ["ids"] = new JsonArray(wall), ["layer"] = "Massing" });
        var r = (JsonObject)f.Run("studio.bimify", new JsonObject { ["items"] = new JsonArray(new JsonObject { ["id"] = wall, ["class"] = "IfcWall" }) })!;
        Assert.Single(r["converted"]!.AsArray());
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
        Assert.Equal("Massing", f.Model.Get(wall)!.Str("layer"));
        Assert.Null(r["layers"]);
    }

    [Fact]
    public void A_mapping_of_the_users_own_moves_classified_elements_and_keeps_what_it_does_not_name()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var column = Box(f, 10, 0, 0.4, 0.4, 3);
        f.Run("studio.setClass", new JsonObject { ["ids"] = new JsonArray(column), ["class"] = "IfcColumn" });
        f.Run("layers.setClassMap", new JsonObject { ["csv"] = "IfcWall,Väggar\nIfcSlab,Bjälklag\n" });
        Assert.True(ClassLayers.Custom(f.Model));
        f.Run("layers.set", new JsonObject { ["ids"] = new JsonArray(column), ["layer"] = "Structure" });
        var r = (JsonObject)f.Run("layers.fromClasses", new JsonObject())!;
        Assert.Equal("Väggar", f.Model.Get(wall)!.Str("layer"));
        // Not in the mapping: its own layer kept.
        Assert.Equal("Structure", f.Model.Get(column)!.Str("layer"));
        Assert.Equal(1, (int)r["byLayer"]!["Väggar"]!);
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Class);
        // Back to Lapin's: the mapping names columns, and Apply takes the column now.
        f.Run("layers.setClassMap", new JsonObject { ["reset"] = true });
        f.Run("layers.fromClasses", new JsonObject { ["ids"] = new JsonArray(column, wall) });
        Assert.Equal("Columns", f.Model.Get(column)!.Str("layer"));
        Assert.Equal("Walls", f.Model.Get(wall)!.Str("layer"));
        var q = f.Session.Query("layers.classMap", new JsonObject())!;
        Assert.False((bool)q["custom"]!);
        Assert.StartsWith("IFC class,Layer\nIfcWall,Walls\n", (string)q["csv"]!);
    }

    [Fact]
    public void A_layer_switched_off_hides_its_elements()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        f.Run("layers.fromClasses", new JsonObject { ["ids"] = new JsonArray(wall) });
        Assert.Empty(ClassLayers.HiddenLayers(f.Model));
        f.Run("standards.set", new JsonObject { ["kind"] = "layer", ["entry"] = new JsonObject { ["id"] = "Walls", ["name"] = "Walls", ["visible"] = false } });
        Assert.Contains("Walls", ClassLayers.HiddenLayers(f.Model));
    }

    [Fact]
    public void Layers_are_written_to_IFC_as_presentation_layer_assignments_and_read_back()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0);
        var slab = Box(f, 10, 0, 6, 4, 0.2);
        f.Run("studio.setClass", new JsonObject { ["ids"] = new JsonArray(slab), ["class"] = "IfcSlab" });
        f.Run("layers.fromClasses", new JsonObject());
        var dir = Directory.CreateTempSubdirectory("lapin-layers").FullName;
        try
        {
            var path = Path.Combine(dir, "l.ifc");
            IfcExport.Write(f.Session, path);
            var text = File.ReadAllText(path);
            Assert.Contains("IFCPRESENTATIONLAYERASSIGNMENT('Walls',$,(#", text);
            Assert.Contains("IFCPRESENTATIONLAYERASSIGNMENT('Slabs',$,(#", text);
            var g = F();
            IfcImport.Run(g.Session, File.ReadAllBytes(path), "l.ifc", null, out _);
            Assert.Equal("Walls", g.Model.Get(wall)!.Str("layer"));
            Assert.Equal("Slabs", g.Model.Get(slab)!.Str("layer"));
            Assert.Contains("Walls", LayerNames(g));
        }
        finally { Directory.Delete(dir, true); }
    }
    /// <summary>Another program's file: a box on a storey, its body's representation on layer „A-WALL”, an IfcLayerWithStyle naming a second box's body item.</summary>
    [Fact]
    public void Another_programs_layers_are_read_onto_its_elements()
    {
        static string G(string tag) => ("3La" + tag).PadRight(22, '0');
        var ifc = $"""
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');
            FILE_NAME('other.ifc','2026-12-07T00:00:00',(''),(''),'','Other 1.0','');
            FILE_SCHEMA(('IFC4'));
            ENDSEC;
            DATA;
            #6=IFCDIRECTION((1.,0.,0.));
            #7=IFCDIRECTION((0.,0.,1.));
            #8=IFCCARTESIANPOINT((0.,0.,0.));
            #9=IFCAXIS2PLACEMENT3D(#8,#7,#6);
            #10=IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.0E-5,#9,$);
            #11=IFCSIUNIT(*,.LENGTHUNIT.,.MILLI.,.METRE.);
            #12=IFCUNITASSIGNMENT((#11));
            #13=IFCPROJECT('{G("Project")}',$,'Other',$,$,$,$,(#10),#12);
            #20=IFCSITE('{G("Site")}',$,'Site',$,$,#21,$,$,.ELEMENT.,$,$,$,$,$);
            #21=IFCLOCALPLACEMENT($,#9);
            #30=IFCBUILDING('{G("Building")}',$,'B',$,$,#31,$,$,.ELEMENT.,$,$,$);
            #31=IFCLOCALPLACEMENT(#21,#9);
            #40=IFCBUILDINGSTOREY('{G("Storey")}',$,'Ground',$,$,#41,$,$,.ELEMENT.,0.);
            #41=IFCLOCALPLACEMENT(#31,#9);
            #42=IFCRELAGGREGATES('{G("AggSite")}',$,$,$,#13,(#20));
            #43=IFCRELAGGREGATES('{G("AggBuilding")}',$,$,$,#20,(#30));
            #44=IFCRELAGGREGATES('{G("AggStorey")}',$,$,$,#30,(#40));
            #90=IFCAXIS2PLACEMENT2D(#8,$);
            #91=IFCRECTANGLEPROFILEDEF(.AREA.,$,#90,400.,400.);
            #92=IFCEXTRUDEDAREASOLID(#91,#9,#7,1000.);
            #93=IFCEXTRUDEDAREASOLID(#91,#9,#7,2000.);
            #99=IFCSHAPEREPRESENTATION(#10,'Body','SweptSolid',(#92));
            #98=IFCSHAPEREPRESENTATION(#10,'Body','SweptSolid',(#93));
            #100=IFCPRODUCTDEFINITIONSHAPE($,$,(#99));
            #101=IFCPRODUCTDEFINITIONSHAPE($,$,(#98));
            #102=IFCCARTESIANPOINT((3000.,0.,0.));
            #103=IFCAXIS2PLACEMENT3D(#102,$,$);
            #104=IFCLOCALPLACEMENT(#41,#103);
            #110=IFCBUILDINGELEMENTPROXY('{G("BoxA")}',$,'Box A',$,$,#41,#100,$,.NOTDEFINED.);
            #111=IFCBUILDINGELEMENTPROXY('{G("BoxB")}',$,'Box B',$,$,#104,#101,$,.NOTDEFINED.);
            #112=IFCRELCONTAINEDINSPATIALSTRUCTURE('{G("Contains")}',$,$,$,(#110,#111),#40);
            #120=IFCPRESENTATIONLAYERASSIGNMENT('A-WALL',$,(#99),$);
            #121=IFCPRESENTATIONLAYERWITHSTYLE('S-COLS',$,(#93),$,.T.,.F.,.F.,());
            ENDSEC;
            END-ISO-10303-21;

            """;
        var f = F();
        var r = IfcImport.Run(f.Session, System.Text.Encoding.UTF8.GetBytes(ifc), "other.ifc", null, out _);
        Assert.Equal("A-WALL", f.Model.Get(G("BoxA"))!.Str("layer"));
        Assert.Equal("S-COLS", f.Model.Get(G("BoxB"))!.Str("layer"));
        Assert.Contains("A-WALL", LayerNames(f));
        Assert.Contains("S-COLS", LayerNames(f));
        Assert.Contains(r.Notes, n => n.Contains("layer"));
    }
}
