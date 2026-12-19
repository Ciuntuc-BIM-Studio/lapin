using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Steel;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Sloped beams by their two end heights (docs/plan-slanted-members.md S1, decisions 3778–3784, forum topic 544): `topOffsetEnd`
/// beside `topOffset`, the section square to the axis, no roll, plumb ends, the plan's joins kept, true-length quantities, an IFC
/// Curve3D axis and a clipped sweep; a beam without the new attributes builds exactly as before.
/// </summary>
public sealed class SlopedBeamTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-sloped-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { /* left for the system */ } }

    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new SteelModule());

    /// <summary>The storey's top (where the level above starts): the default storey is 3 m high at 0.</summary>
    const double Ref = 3;

    static string Beam(Fixture f, double x1, double y1, double x2, double y2, double? top = null, double? end = null, string? insertion = null, string? typeId = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 };
        if (top != null) a["topOffset"] = top;
        if (end != null) a[Beams.TopEndKey] = end;
        if (insertion != null) a[Beams.InsertionKey] = insertion;
        if (typeId != null) a["typeId"] = typeId;
        return (string)f.Run("structure.addBeam", a)!["id"]!;
    }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;
    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static Dictionary<string, double> Q(Fixture f, string beam) =>
        f.Session.Quantities(beam).Single(q => q.Name == "Qto_BeamBaseQuantities").Quantities.ToDictionary(q => q.Name, q => q.Value);

    static string ColumnType(Fixture f, double? height = null)
    {
        var a = new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 } };
        if (height != null) a["height"] = height;
        return (string)f.Run("structure.createColumnType", a)!["id"]!;
    }

    static void Column(Fixture f, string type, double x, double y) =>
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y, ["typeId"] = type });

    // ---------------------------------------------------------------- a level beam stays as it was

    [Fact]
    public void A_beam_without_the_new_attributes_builds_exactly_as_before_and_an_equal_end_top_or_a_top_line_changes_nothing()
    {
        var f = F();
        var plain = Beam(f, 0, 0, 6, 0, top: -0.2);
        var b = E(f, plain);
        Assert.Null(b.Attrs[Beams.TopEndKey]);
        Assert.Null(b.Attrs[Beams.InsertionKey]);
        Assert.Null(Beams.SlopeOf(f.Model, b));
        // Today's body: the plan footprint extruded up from the top less the depth (0,25 × 0,40 below 2,80).
        var expected = Prism.ExtrudeFootprint([new Vec2(0, -0.125), new Vec2(6, -0.125), new Vec2(6, 0.125), new Vec2(0, 0.125)], 2.8 - 0.4, 0.4, "beam")!;
        var body = f.Session.Geometry(plain)!.Parts.Single().Solid;
        Assert.Equal(expected.Vertices.Length, body.Vertices.Length);
        Assert.All(expected.Vertices, v => Assert.Contains(body.Vertices, w => (w - v).Length < 1e-12));
        Assert.Equal(2.8, Beams.Top(f.Model, b), 12);
        Assert.Equal(0.25 * 0.4 * 6, Volume(f, plain), 9);
        Assert.Equal(6, Q(f, plain)["Length"], 12);
        // An end top equal to the start's is no slope: addBeam keeps nothing, an update keeps the beam level, the body identical.
        var same = Beam(f, 0, 5, 6, 5, top: -0.2, end: -0.2, insertion: "top");
        Assert.Null(E(f, same).Attrs[Beams.TopEndKey]);
        Assert.Null(E(f, same).Attrs[Beams.InsertionKey]);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(plain), ["attrs"] = new JsonObject { [Beams.TopEndKey] = -0.2 } });
        Assert.Null(Beams.SlopeOf(f.Model, E(f, plain)));
        var again = f.Session.Geometry(plain)!.Parts.Single().Solid;
        Assert.Equal(body.Vertices, again.Vertices);
        // IFC: a level beam's axis stays the plan's Curve2D and its body the plain sweep, as before.
        var path = Path.Combine(_dir, "level.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        Assert.Contains("'Curve2D'", text);
        Assert.DoesNotContain("'Curve3D'", text);
        Assert.DoesNotContain("IFCBOOLEANCLIPPINGRESULT", text);
    }

    // ---------------------------------------------------------------- the sloped body

    [Fact]
    public void A_six_metre_beam_rising_one_and_a_half_metres_has_its_section_square_to_the_axis_plumb_ends_and_its_true_length()
    {
        var f = F();
        var id = Beam(f, 0, 0, 6, 0, top: 0, end: 1.5);
        var b = E(f, id);
        Assert.Equal(1.5, b.Num(Beams.TopEndKey));
        var slope = Beams.SlopeOf(f.Model, b)!;
        // True length √(6² + 1,5²) = 6,1847 m; cos α = 6 / 6,1847; the 0,40 deep section is 0,4 / cos α = 0,41231 deep vertically.
        var trueLength = Math.Sqrt(36 + 2.25);
        Assert.Equal(6.18466, trueLength, 5);
        Assert.Equal(0.4 * trueLength / 6, slope.VerticalDepth, 12);
        Assert.Equal(14.036243, slope.Degrees, 6);
        // Its top at each end: the level above (3 m) at the start, 1,5 m over it at the end; plumb ends at x = 0 and 6.
        var box = f.Bounds(id);
        Assert.Equal(0, box.Min.X, 9);
        Assert.Equal(6, box.Max.X, 9);
        Assert.Equal((-0.125, 0.125), (Math.Round(box.Min.Y, 9), Math.Round(box.Max.Y, 9)));
        Assert.Equal(Ref + 1.5, box.Max.Z, 9);
        Assert.Equal(Ref - 0.4 * trueLength / 6, box.Min.Z, 9);
        Assert.Equal(Ref, Beams.Top(f.Model, b), 12);
        // Volume: a prism square to the axis, 0,25 × 0,40 × 6,1847 swept along it, then cut plumb at both ends. The plumb cut takes
        // a wedge off the start (its top corner reaches 0,4 · sin α · ½ … past the end plane) and adds the same wedge at the end, so
        // the two cancel: the body holds 0,25 × 0,40 × 6,1847 = 0,61847 m³ (as the plan's footprint 6 × 0,25 by 0,41231 vertically).
        var wedge = 0.25 * 0.5 * (0.4 * Math.Sin(Math.Atan(0.25))) * (0.4 * Math.Cos(Math.Atan(0.25)));
        Assert.Equal(0.25 * 0.4 * trueLength - wedge + wedge, Volume(f, id), 9);
        Assert.Equal(6 * 0.25 * (0.4 * trueLength / 6), Volume(f, id), 9);
        var q = Q(f, id);
        Assert.Equal(6.184658, q["Length"], 6);
        Assert.Equal(0.25 * 0.4 * trueLength, q["GrossVolume"], 9);
        Assert.Equal(0.618466, q["NetVolume"], 6);
        // Every vertex lies on the top plane or on the bottom plane 0,41231 under it.
        var body = f.Session.Geometry(id)!.Parts.Single().Solid;
        Assert.All(body.Vertices, v => Assert.True(Math.Abs(v.Z - (Ref + 0.25 * v.X)) < 1e-9 || Math.Abs(v.Z - (Ref + 0.25 * v.X - slope.VerticalDepth)) < 1e-9));
        // Its plan outline is its footprint, as a level beam's.
        var outline = f.Session.Geometry(id)!.Plan!.Single(p => p.Kind == "outline").Points;
        Assert.Equal((0, 6), (Math.Round(outline.Min(p => p.X), 9), Math.Round(outline.Max(p => p.X), 9)));
        // The envelope it cuts walls with is the same sloped body.
        Assert.Equal(Volume(f, id), Measure.Volume(Beams.Envelope(b, f.Model)!), 9);
    }

    [Fact]
    public void Heights_may_give_the_centre_or_bottom_line_and_z1_z2_are_read_as_offsets_on_the_storey()
    {
        var f = F();
        var dv = 0.4 * Math.Sqrt(36 + 2.25) / 6;
        // The bottom line from 3,00 to 4,50 in the model: offsets 0 and 1,5, the top a vertical depth above.
        var bottom = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["z1"] = 3.0, ["z2"] = 4.5, [Beams.InsertionKey] = "bottom" })!["id"]!;
        var b = E(f, bottom);
        Assert.Equal((0.0, 1.5, "bottom"), (b.Num("topOffset"), b.Num(Beams.TopEndKey), b.Str(Beams.InsertionKey)));
        Assert.Equal(Ref, f.Bounds(bottom).Min.Z, 9);
        Assert.Equal(Ref + 1.5 + dv, f.Bounds(bottom).Max.Z, 9);
        // The centre line: half the vertical depth either way.
        var centre = Beam(f, 0, 3, 6, 3, top: 0, end: 1.5, insertion: "center");
        Assert.Equal(Ref - dv / 2, f.Bounds(centre).Min.Z, 9);
        Assert.Equal(Ref + 1.5 + dv / 2, f.Bounds(centre).Max.Z, 9);
        // A level beam by its centre line: its top half its depth over the height given.
        var level = Beam(f, 0, 6, 6, 6, top: 0, insertion: "center");
        Assert.Equal((Ref - 0.2, Ref + 0.2), (Math.Round(f.Bounds(level).Min.Z, 9), Math.Round(f.Bounds(level).Max.Z, 9)));
        Assert.Throws<CommandException>(() => Beam(f, 0, 9, 6, 9, insertion: "middle"));
    }

    [Fact]
    public void A_curved_beam_cannot_slope_it_is_refused_by_the_command_and_built_level_with_a_problem_when_given_one()
    {
        var f = F();
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["x3"] = 3, ["y3"] = 1, [Beams.TopEndKey] = 1.0 };
        Assert.Throws<CommandException>(() => f.Run("structure.addBeam", a));
        a.Remove(Beams.TopEndKey);
        var arc = (string)f.Run("structure.addBeam", a)!["id"]!;
        var before = Volume(f, arc);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(arc), ["attrs"] = new JsonObject { [Beams.TopEndKey] = 1.0 } });
        Assert.Null(Beams.SlopeOf(f.Model, E(f, arc)));
        var g = f.Session.Geometry(arc)!;
        Assert.Contains(g.Diagnostics!, d => d.Contains("curved beam cannot slope"));
        Assert.Equal(before, Volume(f, arc), 9);
        Assert.Equal(Ref, f.Bounds(arc).Max.Z, 9);
    }

    // ---------------------------------------------------------------- joins and columns

    [Fact]
    public void Two_raking_beams_meet_at_the_ridge_on_a_plumb_plane_and_a_level_beam_tees_into_a_sloped_beams_side()
    {
        var f = F();
        // The ridge at x = 3, 1 m over the eaves: each half 3 m in plan, √10 along its slope.
        var left = Beam(f, 0, 0, 3, 0, top: 0, end: 1);
        var right = Beam(f, 3, 0, 6, 0, top: 1, end: 0);
        Assert.Equal(3, f.Bounds(left).Max.X, 9);
        Assert.Equal(3, f.Bounds(right).Min.X, 9);
        var dv = 0.4 * Math.Sqrt(10) / 3;
        Assert.Equal(0.25 * 0.4 * Math.Sqrt(10), Volume(f, left), 9);
        Assert.Equal(0.25 * 0.4 * Math.Sqrt(10), Volume(f, right), 9);
        // At the ridge both stand to the same top and bottom: the joint is one plumb face.
        bool OnRidge(Vec3 v) => Math.Abs(v.X - 3) < 1e-9;
        var l = f.Session.Geometry(left)!.Parts.Single().Solid.Vertices.Where(OnRidge).Select(v => Math.Round(v.Z, 9)).Distinct().Order().ToList();
        var r = f.Session.Geometry(right)!.Parts.Single().Solid.Vertices.Where(OnRidge).Select(v => Math.Round(v.Z, 9)).Distinct().Order().ToList();
        Assert.Equal([Math.Round(Ref + 1 - dv, 9), Ref + 1], l);
        Assert.Equal(l, r);
        Assert.Equal(Math.Sqrt(10), Q(f, left)["Length"], 9);

        // A level beam from the side into a sloped beam's side: it stops on its face (a T), the sloped beam whole.
        var g = F();
        var main = Beam(g, 0, 0, 6, 0, top: 0, end: 1.5);
        var whole = Volume(g, main);
        var tee = Beam(g, 3, -3, 3, 0, top: 0);
        Assert.Equal(-0.125, g.Bounds(tee).Max.Y, 9);
        Assert.Equal(whole, Volume(g, main), 9);
    }

    [Fact]
    public void A_sloped_beam_stops_at_the_faces_of_the_columns_it_meets_at_its_height_there()
    {
        var f = F();
        var full = ColumnType(f);
        Column(f, full, 0, 0);
        Column(f, full, 6, 0);
        // From 2,50 to 3,00: both columns (0 … 3 m) reach it; the clear span 0,20 … 5,80 along the plan, its true length by the slope.
        var id = Beam(f, 0, 0, 6, 0, top: -0.5, end: 0);
        var span = Beams.SpanOf(f.Model, E(f, id));
        Assert.Equal((0.2, 5.8), (Math.Round(span.S0, 9), Math.Round(span.S1, 9)));
        var cos = 6 / Math.Sqrt(36 + 0.25);
        Assert.Equal(5.6 / cos, Q(f, id)["Length"], 9);
        Assert.Equal(0.25 * 0.4 * 5.6 / cos, Q(f, id)["NetVolume"], 6);
        Assert.Equal((0.2, 5.8), (Math.Round(f.Bounds(id).Min.X, 9), Math.Round(f.Bounds(id).Max.X, 9)));

        // A column whose top stays under the beam where the beam crosses it is not met there, though it reaches the beam's low end.
        var g = F();
        Column(g, ColumnType(g), 0, 0);
        Column(g, ColumnType(g, 2.5), 6, 0);
        // From 2,00 to 3,00: at x = 5,8 … 6,2 the bottom is ≥ 2,93 − 0,40 / cos α = 2,52, over the 2,50 m column.
        var beam = Beam(g, 0, 0, 6, 0, top: -1, end: 0);
        var s = Beams.SpanOf(g.Model, E(g, beam));
        Assert.Equal(0.2, s.S0, 9);
        Assert.False(s.TrimmedEnd);
    }

    [Fact]
    public void The_slope_typed_in_Properties_sets_each_beams_end_top_from_its_own_run_in_one_step()
    {
        var f = F();
        var a = Beam(f, 0, 0, 6, 0, top: -0.2);
        var b = Beam(f, 0, 3, 4, 3, top: 0);
        f.Run("structure.setBeamSlope", new JsonObject { ["ids"] = new JsonArray(a, b), ["slope"] = 0.25 });
        Assert.Equal(1.3, E(f, a).Num(Beams.TopEndKey), 9);
        Assert.Equal(1.0, E(f, b).Num(Beams.TopEndKey), 9);
        Assert.Equal(14.036243, Beams.SlopeOf(f.Model, E(f, b))!.Degrees, 6);
        f.Session.Undo();
        Assert.Null(E(f, a).Attrs[Beams.TopEndKey]);
        Assert.Null(E(f, b).Attrs[Beams.TopEndKey]);
        f.Session.Redo();
        f.Run("structure.setBeamSlope", new JsonObject { ["ids"] = new JsonArray(a), ["slope"] = 0 });
        Assert.Null(E(f, a).Attrs[Beams.TopEndKey]);
    }

    [Fact]
    public void An_existing_beams_end_heights_are_set_by_model_heights_or_offsets_in_one_step_forum_topic_556()
    {
        var f = F();
        var a = Beam(f, 0, 0, 6, 0, top: -0.2);
        var b = Beam(f, 0, 3, 6, 3);
        // The end raised to 4,50 in the model (the storey's top is 3,00): the start kept, one step for both beams.
        f.Run("structure.setBeamEnds", new JsonObject { ["ids"] = new JsonArray(a, b), ["z2"] = 4.5 });
        Assert.Equal((-0.2, 1.5), (E(f, a).Num("topOffset"), E(f, a).Num(Beams.TopEndKey)));
        Assert.Equal((0.0, 1.5), (E(f, b).Num("topOffset"), E(f, b).Num(Beams.TopEndKey)));
        Assert.Equal(Ref + 1.5, f.Bounds(b).Max.Z, 9);
        f.Session.Undo();
        Assert.Null(E(f, a).Attrs[Beams.TopEndKey]);
        Assert.Null(E(f, b).Attrs[Beams.TopEndKey]);
        f.Session.Redo();
        // The start by its model height, the end kept.
        f.Run("structure.setBeamEnds", new JsonObject { ["id"] = b, ["z1"] = 3.5 });
        Assert.Equal((0.5, 1.5), (E(f, b).Num("topOffset"), E(f, b).Num(Beams.TopEndKey)));
        // Offsets do the same; ends at one height make the beam level again.
        f.Run("structure.setBeamEnds", new JsonObject { ["id"] = b, ["topOffsetEnd"] = 0.5 });
        Assert.Equal(0.5, E(f, b).Num("topOffset"), 12);
        Assert.Null(E(f, b).Attrs[Beams.TopEndKey]);
        Assert.Null(Beams.SlopeOf(f.Model, E(f, b)));
        // Nothing given, or not a beam: refused.
        Assert.Throws<CommandException>(() => f.Run("structure.setBeamEnds", new JsonObject { ["id"] = b }));
        var arc = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 9, ["x2"] = 6, ["y2"] = 9, ["x3"] = 3, ["y3"] = 10 })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("structure.setBeamEnds", new JsonObject { ["id"] = arc, ["z2"] = 4 }));
    }

    // ---------------------------------------------------------------- moves, steel, IFC

    [Fact]
    public void A_move_up_raises_both_ends_and_a_level_beam_stays_level()
    {
        var f = F();
        var sloped = Beam(f, 0, 0, 6, 0, top: 0, end: 1.5);
        var level = Beam(f, 0, 4, 6, 4, top: -0.3);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(sloped, level), ["op"] = "move", ["by"] = new JsonArray(0, 0), ["up"] = 0.5 });
        Assert.Equal((0.5, 2.0), (E(f, sloped).Num("topOffset"), E(f, sloped).Num(Beams.TopEndKey)));
        Assert.Equal(0.2, E(f, level).Num("topOffset"), 9);
        Assert.Null(E(f, level).Attrs[Beams.TopEndKey]);
    }

    [Fact]
    public void A_sloped_steel_profile_beam_runs_along_its_slope_and_takes_its_steel_ends_on_it()
    {
        var f = F();
        var ipe = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = "IPE 300" })!["id"]!;
        var id = Beam(f, 0, 0, 6, 0, top: 0, end: 1.5, typeId: ipe);
        var section = Beams.Spec(f.Model, E(f, id)).Section;
        var area = Math.Abs(Polygon2.SignedArea(section.Outline()));
        var trueLength = Math.Sqrt(38.25);
        Assert.Equal(area * trueLength, Volume(f, id), 9);
        Assert.Equal(Ref + 1.5, f.Bounds(id).Max.Z, 9);
        Assert.Equal((0, 6), (Math.Round(f.Bounds(id).Min.X, 9), Math.Round(f.Bounds(id).Max.X, 9)));
        // The steel module reads it on its slope (its stick, its connections).
        var ax = MemberAxes.Of(f.Model, E(f, id))!;
        Assert.Equal(new Vec3(0, 0, Ref), ax.Start);
        Assert.Equal(new Vec3(6, 0, Ref + 1.5), ax.End);
        // Steel ends on a sloped beam (S2, decision 3783): read on its slope, the body the steel module's, 100 mm longer at the start.
        f.Run("steel.setEnds", new JsonObject { ["ids"] = new JsonArray(id), ["start"] = new JsonObject { ["cut"] = "square", ["extension"] = 0.1 } });
        Assert.NotNull(E(f, id).Attrs[SteelEnd.Key]);
        var g = f.Session.Geometry(id)!;
        Assert.DoesNotContain(g.Diagnostics ?? [], d => d.Contains("steel ends"));
        Assert.Equal(area * (trueLength + 0.1), Volume(f, id), 6);
    }

    [Fact]
    public void IFC_writes_a_sloped_beam_with_a_Curve3D_axis_a_clipped_sweep_of_its_true_section_and_its_intent()
    {
        var f = F();
        var id = Beam(f, 0, 0, 6, 0, top: 0, end: 1.5);
        var volume = Volume(f, id);
        var path = Path.Combine(_dir, "sloped.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        var lines = text.Split('\n');
        // The axis in space: its two ends on the top line, (0, 0, 3) and (6, 0, 4,5), storey-local (the storey at 0).
        Assert.Contains("'Curve3D'", text);
        Assert.Contains(lines, l => l.Contains("IFCCARTESIANPOINT((6.,0.,4.5))"));
        Assert.Contains(lines, l => l.Contains("IFCCARTESIANPOINT((0.,0.,3.))"));
        // The body: its rectangle 250 × 400 swept along the slope (cos α = 0,97014, sin α = 0,24254), clipped plumb at both ends.
        Assert.Contains(lines, l => l.Contains("IFCRECTANGLEPROFILEDEF") && l.Contains("0.25") && l.Contains("0.4"));
        Assert.Contains(lines, l => l.Contains("IFCDIRECTION((0.970142") && l.Contains("0.242535"));
        Assert.Equal(2, lines.Count(l => l.Contains("IFCBOOLEANCLIPPINGRESULT")));
        Assert.Contains("'Clipping'", text);
        // Lapin_Intent carries the end height.
        Assert.Contains("'topOffsetEnd'", text);
        // Read back by Lapin: the same sloped beam, its id, its end height and its body.
        var g = F();
        IfcImport.Run(g.Session, path, null, out _);
        var back = g.Model.Get(id)!;
        Assert.False(StoredBodies.Has(back));
        Assert.Equal(1.5, back.Num(Beams.TopEndKey), 9);
        Assert.Equal(volume, Volume(g, id), 6);
    }

    [Fact]
    public void A_mitred_sloped_beam_is_written_as_the_body_it_is()
    {
        var f = F();
        var a = Beam(f, 0, 0, 6, 0, top: 0, end: 1.5);
        Beam(f, 6, 0, 6, 4, top: 1.5, end: 1.5);
        // The mitre reaches past the axis's end on the outside of the corner (its volume the same as the beam's to its axis's end).
        Assert.Equal(6.125, f.Bounds(a).Max.X, 9);
        var path = Path.Combine(_dir, "mitre.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        // Mitred, its body is no plain clipped sweep: no clipping is written for it, its axis still the Curve3D.
        Assert.DoesNotContain("IFCBOOLEANCLIPPINGRESULT", text);
        Assert.Contains("'Curve3D'", text);
    }
}
