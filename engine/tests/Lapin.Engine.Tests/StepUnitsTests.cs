using System.Globalization;
using System.Text;
using Lapin.Geometry;
using Lapin.Ifc;

namespace Lapin.Engine.Tests;

/// <summary>
/// A STEP file's length unit is the one its geometric context assigns (GLOBAL_UNIT_ASSIGNED_CONTEXT), and a part drawn in inches or feet
/// is laid by the chord rule at its real size: the same triangles as the same part drawn in millimetres (audit 02.01.2027).
/// </summary>
public class StepUnitsTests
{
    /// <summary>
    /// A closed cylinder of <paramref name="radius"/> and <paramref name="height"/> (file units) about the z axis, its units written
    /// as <paramref name="units"/> (complex instances numbered from #1; the context assigns <paramref name="assigned"/>).
    /// </summary>
    static byte[] Cylinder(double radius, double height, string units, int assigned)
    {
        var sb = new StringBuilder("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION((''),'2;1');\nFILE_NAME('c','',(''),(''),'','','');\nFILE_SCHEMA(('AUTOMOTIVE_DESIGN'));\nENDSEC;\nDATA;\n");
        sb.Append(units);
        var n = 100;
        int Add(string s) { sb.Append('#').Append(++n).Append('=').Append(s).Append(";\n"); return n; }
        static string R(double d) => d.ToString("0.0###########", CultureInfo.InvariantCulture);
        int P(double x, double y, double z) => Add($"CARTESIAN_POINT('',({R(x)},{R(y)},{R(z)}))");
        int D(double x, double y, double z) => Add($"DIRECTION('',({R(x)},{R(y)},{R(z)}))");
        int Axis(double z) => Add($"AXIS2_PLACEMENT_3D('',#{P(0, 0, z)},#{D(0, 0, 1)},#{D(1, 0, 0)})");
        var v0 = Add($"VERTEX_POINT('',#{P(radius, 0, 0)})");
        var v1 = Add($"VERTEX_POINT('',#{P(radius, 0, height)})");
        var bottom = Add($"EDGE_CURVE('',#{v0},#{v0},#{Add($"CIRCLE('',#{Axis(0)},{R(radius)})")},.T.)");
        var top = Add($"EDGE_CURVE('',#{v1},#{v1},#{Add($"CIRCLE('',#{Axis(height)},{R(radius)})")},.T.)");
        var seam = Add($"EDGE_CURVE('',#{v0},#{v1},#{Add($"LINE('',#{P(radius, 0, 0)},#{Add($"VECTOR('',#{D(0, 0, 1)},1.)")})")},.T.)");
        int Oe(int e, bool with) => Add($"ORIENTED_EDGE('',*,*,#{e},{(with ? ".T." : ".F.")})");
        int Face(int[] oes, int surface, bool sense) =>
            Add($"ADVANCED_FACE('',(#{Add($"FACE_OUTER_BOUND('',#{Add($"EDGE_LOOP('',({string.Join(',', oes.Select(x => "#" + x))}))")},.T.)")}),#{surface},{(sense ? ".T." : ".F.")})");
        var fb = Face([Oe(bottom, false)], Add($"PLANE('',#{Axis(0)})"), false);
        var ft = Face([Oe(top, true)], Add($"PLANE('',#{Axis(height)})"), true);
        var fs = Face([Oe(bottom, true), Oe(seam, true), Oe(top, false), Oe(seam, false)], Add($"CYLINDRICAL_SURFACE('',#{Axis(0)},{R(radius)})"), true);
        var brep = Add($"MANIFOLD_SOLID_BREP('Pin',#{Add($"CLOSED_SHELL('',(#{fb},#{ft},#{fs}))")})");
        var ctx = Add($"(GEOMETRIC_REPRESENTATION_CONTEXT(3)GLOBAL_UNIT_ASSIGNED_CONTEXT((#{assigned}))REPRESENTATION_CONTEXT('',''))");
        Add($"ADVANCED_BREP_SHAPE_REPRESENTATION('',(#{brep}),#{ctx})");
        return Encoding.ASCII.GetBytes(sb.Append("ENDSEC;\nEND-ISO-10303-21;\n").ToString());
    }

    const string Millimetres = "#1=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.));\n";

    /// <summary>An inch as CAD kernels write it: the millimetre it is based on first, then the inch the context assigns (#3).</summary>
    const string Inches = "#1=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.));\n#2=LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE(25.4),#1);\n"
        + "#4=DIMENSIONAL_EXPONENTS(1.,0.,0.,0.,0.,0.,0.);\n#3=(CONVERSION_BASED_UNIT('INCH',#2)LENGTH_UNIT()NAMED_UNIT(#4));\n";

    /// <summary>A foot named in lower case, its factor in metres.</summary>
    const string Feet = "#1=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT($,.METRE.));\n#2=LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE(0.3048),#1);\n"
        + "#4=DIMENSIONAL_EXPONENTS(1.,0.,0.,0.,0.,0.,0.);\n#3=(CONVERSION_BASED_UNIT('foot',#2)LENGTH_UNIT()NAMED_UNIT(#4));\n";

    static (double Unit, MeshBuilder Mesh) Read(byte[] bytes)
    {
        var r = StepBreps.ReadSolids(bytes);
        return (r.Unit, r.Solids.Single().Mesh);
    }

    static (Vec3 Min, Vec3 Max) Box(MeshBuilder m) =>
        (new Vec3(m.V.Min(v => v.X), m.V.Min(v => v.Y), m.V.Min(v => v.Z)), new Vec3(m.V.Max(v => v.X), m.V.Max(v => v.Y), m.V.Max(v => v.Z)));

    /// <summary>
    /// An inch file whose millimetre (the inch's base) comes before the inch its context assigns is read in inches: a pin of
    /// 1 in radius and 2 in tall is 50.8 mm across and 50.8 mm tall. Before, the first length unit of the file was taken, so it came in
    /// 25.4 times too small, 2 mm across.
    /// </summary>
    [Fact]
    public void An_inch_file_is_read_in_the_unit_its_context_assigns()
    {
        var (unit, mesh) = Read(Cylinder(1, 2, Inches, 3));
        Assert.Equal(0.0254, unit, 12);
        var (min, max) = Box(mesh);
        Assert.Equal(0.0508, max.Z - min.Z, 9);
        Assert.Equal(0.0508, max.X - min.X, 6);
    }

    /// <summary>A foot's factor is read from its measure, whatever the case of its name.</summary>
    [Fact]
    public void A_foot_is_read_from_its_measure()
    {
        var (unit, mesh) = Read(Cylinder(1, 2, Feet, 3));
        Assert.Equal(0.3048, unit, 12);
        var (min, max) = Box(mesh);
        Assert.Equal(0.6096, max.Z - min.Z, 9);
    }

    /// <summary>
    /// A part drawn in inches is laid as the same part drawn in millimetres: the same number of triangles, the same points. Before, an
    /// inch file was read as if its inches were metres and scaled afterwards, so its curves were laid for a body 39.37 times larger: a
    /// pin of 10 in radius and 2 in tall (254 mm, 50.8 mm) would take 223 sides where the rule gives it 50 (a sag of 1/100 of 50.8 mm).
    /// </summary>
    [Fact]
    public void A_part_in_inches_is_laid_as_the_same_part_in_millimetres()
    {
        var (_, inches) = Read(Cylinder(10, 2, Inches, 3));
        var (_, mm) = Read(Cylinder(254, 50.8, Millimetres, 1));
        Assert.Equal(mm.T.Count, inches.T.Count);
        Assert.Equal(mm.V.Count, inches.V.Count);
        for (var i = 0; i < mm.V.Count; i++) Assert.True((mm.V[i] - inches.V[i]).Length < 1e-9, $"point {i}: {mm.V[i]} / {inches.V[i]}");
    }
}
