using System.Text;
using Lapin.Geometry;
using Lapin.Ifc;

namespace Lapin.Engine.Tests;

/// <summary>
/// The chord rule at the size a body is drawn at (audit 02.01.2027, P7 and P8): a type's map placed by a scaling operator is laid
/// as big as it is placed (<see cref="Chords.Placed"/>), and a thin plate turned out of the world's axes is read as thin for the
/// small-body rule (<see cref="Measure.Narrowest"/>).
/// </summary>
[Collection(Scaling.Serial)]
public class ChordsPlacedTests
{
    [Fact]
    public void A_curve_laid_to_be_scaled_keeps_the_rule_at_its_placed_size()
    {
        Assert.True(Chords.Circle(0.05) < Chords.Circle(0.5));
        Assert.Equal(Chords.Circle(0.5), Placed(10, () => Chords.Circle(0.05)));
        // A body in millimetres placed by 0.001: a 50 "m" circle is a 50 mm one.
        Assert.Equal(Chords.Circle(0.05), Placed(0.001, () => Chords.Circle(50)));
        // Nested, they multiply; disposed, the rule is as it was.
        using (Chords.Placed(10, 10)) using (Chords.Placed(0.1, 0.1)) Assert.Equal(Chords.Tolerance, Chords.Current, 15);
        Assert.Equal(Chords.Tolerance, Chords.Current, 15);
        // The small-body rule reads the body's placed size: a 5 mm body drawn 10 times larger is a 50 mm one (sag 0.5 mm there).
        using (Chords.Placed(10, 10)) using (Chords.ForBody(0.005)) Assert.Equal(0.0005 / 10, Chords.Current, 15);
        // Stretched 10 times one way only: the sag follows the most, the smallest side the least.
        using (Chords.Placed(10, 1)) using (Chords.ForBody(0.005)) Assert.Equal(0.00005 / 10, Chords.Current, 15);
    }

    static int Placed(double scale, Func<int> f) { using (Chords.Placed(scale, scale)) return f(); }

    [Fact]
    public void A_thin_plate_turned_out_of_the_axes_reads_as_thin()
    {
        // A plate 0.5 × 0.5 × 0.008 m turned 45° about x, then 30° about z: the world's box is over 0.35 m each way.
        var pts = new List<Vec3>();
        for (var i = 0; i < 8; i++)
        {
            var p = new Vec3((i & 1) * 0.5, (i >> 1 & 1) * 0.5, (i >> 2 & 1) * 0.008);
            double c = Math.Cos(Math.PI / 4), s = Math.Sin(Math.PI / 4);
            p = new Vec3(p.X, c * p.Y - s * p.Z, s * p.Y + c * p.Z);
            double c2 = Math.Cos(Math.PI / 6), s2 = Math.Sin(Math.PI / 6);
            pts.Add(new Vec3(c2 * p.X - s2 * p.Y, s2 * p.X + c2 * p.Y, p.Z) + new Vec3(3, -2, 1));
        }
        Assert.Equal(0.008, Measure.Narrowest(pts), 9);
        Assert.Equal(0.008 * Chords.BodyShare, Chords.ToleranceFor(Measure.Narrowest(pts)), 12);
        // Along the world's axes it stays what it was; never less than the body is.
        Assert.Equal(0.3, Measure.Narrowest([new(0, 0, 0), new(1, 0, 0), new(0, 2, 0), new(0, 0, 0.3), new(1, 2, 0.3)]), 9);
        Assert.Equal(double.PositiveInfinity, Measure.Narrowest([]));
    }

    /// <summary>
    /// A file of three cylinders 0.5 m in radius: one its own, two a type's map of a 0.05 m cylinder placed ten times larger (shared
    /// by both, so laid once in the map's coordinates).
    /// </summary>
    static string Cylinders()
    {
        var s = new StringBuilder("""
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');
            FILE_NAME('cylinders.ifc','2027-01-02T00:00:00',(''),(''),'','','');
            FILE_SCHEMA(('IFC4'));
            ENDSEC;
            DATA;
            #1=IFCORGANIZATION($,'Test',$,$,$);
            #2=IFCAPPLICATION(#1,'1.0','test','T');
            #3=IFCOWNERHISTORY(#5,#2,$,.NOTDEFINED.,$,$,$,0);
            #4=IFCPERSON($,'User',$,$,$,$,$,$);
            #5=IFCPERSONANDORGANIZATION(#4,#1,$);
            #6=IFCDIRECTION((1.,0.,0.));
            #7=IFCDIRECTION((0.,0.,1.));
            #8=IFCCARTESIANPOINT((0.,0.,0.));
            #9=IFCAXIS2PLACEMENT3D(#8,#7,#6);
            #10=IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.0E-5,#9,$);
            #11=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);
            #12=IFCUNITASSIGNMENT((#11));
            #13=IFCPROJECT('2CylProject00000000000',#3,'Cylinders',$,$,$,$,(#10),#12);
            #20=IFCSITE('2CylSite0000000000000',#3,'Site',$,$,#21,$,$,.ELEMENT.,$,$,$,$,$);
            #21=IFCLOCALPLACEMENT($,#9);
            #40=IFCBUILDINGSTOREY('2CylStorey00000000000',#3,'Storey',$,$,#41,$,$,.ELEMENT.,0.);
            #41=IFCLOCALPLACEMENT(#21,#9);
            #42=IFCRELAGGREGATES('2CylRelAgg00000000000',#3,$,$,#13,(#20));
            #43=IFCRELAGGREGATES('2CylRelAgg00000000001',#3,$,$,#20,(#40));
            #90=IFCAXIS2PLACEMENT2D(#8,$);
            #91=IFCCIRCLEPROFILEDEF(.AREA.,$,#90,0.5);
            #92=IFCEXTRUDEDAREASOLID(#91,#9,#7,0.1);
            #93=IFCSHAPEREPRESENTATION(#10,'Body','SweptSolid',(#92));
            #94=IFCPRODUCTDEFINITIONSHAPE($,$,(#93));
            #95=IFCCIRCLEPROFILEDEF(.AREA.,$,#90,0.05);
            #96=IFCEXTRUDEDAREASOLID(#95,#9,#7,0.01);
            #97=IFCSHAPEREPRESENTATION(#10,'Body','SweptSolid',(#96));
            #200=IFCREPRESENTATIONMAP(#9,#97);

            """);
        var id = 1000;
        void Product(double x, int shape)
        {
            s.Append($"#{id}=IFCCARTESIANPOINT(({x:0.0},0.,0.));\n#{id + 1}=IFCAXIS2PLACEMENT3D(#{id},$,$);\n#{id + 2}=IFCLOCALPLACEMENT(#41,#{id + 1});\n");
            s.Append($"#{id + 3}=IFCBUILDINGELEMENTPROXY('2CylProduct{id:D11}',#3,'cylinder',$,$,#{id + 2},#{shape},$,.NOTDEFINED.);\n");
            id += 4;
        }
        Product(0, 94);
        for (var k = 0; k < 2; k++)
        {
            s.Append($"#{id}=IFCCARTESIANTRANSFORMATIONOPERATOR3D($,$,#8,10.,$);\n#{id + 1}=IFCMAPPEDITEM(#200,#{id});\n");
            s.Append($"#{id + 2}=IFCSHAPEREPRESENTATION(#10,'Body','MappedRepresentation',(#{id + 1}));\n#{id + 3}=IFCPRODUCTDEFINITIONSHAPE($,$,(#{id + 2}));\n");
            var pds = id + 3;
            id += 4;
            Product(2 + 2 * k, pds);
        }
        s.Append("ENDSEC;\nEND-ISO-10303-21;\n");
        return s.ToString();
    }

    [Fact]
    public void A_map_placed_ten_times_larger_is_laid_as_finely_as_a_body_of_that_size()
    {
        var model = new IfcModel(StepFile.Read(Encoding.UTF8.GetBytes(Cylinders())));
        var products = model.File.OfType("IFCBUILDINGELEMENTPROXY").Select(p => p.Id).OrderBy(x => x).ToList();
        int Points(IEnumerable<MeshBuilder> meshes) => meshes.Sum(m => m.Welded().V.Count);
        var own = Points(model.Shape(products[0]).Body.Select(b => b.Mesh));
        // Its own shape, placed (the operator's scale in its transform) and shared (laid once in the map's coordinates).
        Assert.Equal(own, Points(model.Shape(products[1]).Body.Select(b => b.Mesh)));
        var key = model.SharedKey(products[1])!.Value.Key;
        Assert.Equal(key, model.SharedKey(products[2])!.Value.Key);
        Assert.Equal(own, Points(model.SharedBody(key).Select(b => b.Mesh)));
        // Before, at the map's own 0.05 m: 24 sides where the rule gives 50 at 0.5 m.
        Assert.Equal(2 * Chords.Circle(0.5), own);
    }
}
