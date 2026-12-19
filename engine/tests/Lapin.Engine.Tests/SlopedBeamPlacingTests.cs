using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Steel;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Slanted members S2 (docs/plan-slanted-members.md §3.3, §4.2, §5; decisions 3780, 3783): a sloped beam's free ends cut square
/// to its axis or level, a join's cut winning; the Beam tool's two points on a section or an elevation; a beam's tops set under a
/// roof, a slab or a beam once (`structure.beamToPlanes`, addBeam's `under`); Convert to… beams on sections and elevations; steel
/// ends read on a sloped structure beam.
/// </summary>
public sealed class SlopedBeamPlacingTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-sloped2-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { /* left for the system */ } }

    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new SteelModule(), new DraftingModule());
    const double Ref = 3;
    static JsonArray J(double x, double y) => [x, y];

    static string Beam(Fixture f, double x1, double y1, double x2, double y2, double top, double end, string? startCut = null, string? endCut = null, string? typeId = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["topOffset"] = top, [Beams.TopEndKey] = end };
        if (startCut != null) a["startCut"] = startCut;
        if (endCut != null) a["endCut"] = endCut;
        if (typeId != null) a["typeId"] = typeId;
        return (string)f.Run("structure.addBeam", a)!["id"]!;
    }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;
    static Solid Body(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Single().Solid;
    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static Dictionary<string, double> Q(Fixture f, string beam) =>
        f.Session.Quantities(beam).Single(q => q.Name == "Qto_BeamBaseQuantities").Quantities.ToDictionary(q => q.Name, q => q.Value);

    // The 6 m beam rising 1,5 m of S1, 250 × 400: tan α = 0,25, cos α = 6 / √38,25, true length 6,18466, vertical depth 0,41231.
    static readonly double TrueLength = Math.Sqrt(38.25);
    static readonly double Cos = 6 / TrueLength;
    static readonly double Vd = 0.4 / Cos;

    // ---------------------------------------------------------------- end cuts

    [Fact]
    public void Square_ends_cut_the_beam_square_to_its_axis_through_its_top_line_and_keep_its_volume_and_true_length()
    {
        var f = F();
        var id = Beam(f, 0, 0, 6, 0, 0, 1.5, "square", "square");
        Assert.Equal("square", E(f, id).Str(Beams.StartCutKey));
        // A square plane through the top point at each end: the bottom corner lies 0,4 · sin α = 0,09701 further along in plan.
        var sin = 1.5 / TrueLength;
        var box = f.Bounds(id);
        Assert.Equal(0, box.Min.X, 9);
        Assert.Equal(6 + 0.4 * sin, box.Max.X, 9);
        Assert.Equal(Ref + 1.5, box.Max.Z, 9);
        // Two planes square to the axis, the true length apart on the top line: the prism holds 0,25 × 0,40 × 6,18466 as the plumb one.
        Assert.Equal(0.25 * 0.4 * TrueLength, Volume(f, id), 9);
        Assert.Equal(TrueLength, Q(f, id)["Length"], 9);
        Assert.Equal(0.25 * 0.4 * TrueLength, Q(f, id)["GrossVolume"], 9);
        // The end faces are square to the axis: their normal is ±(cos α, 0, sin α).
        var ends = Body(f, id).Faces.Where(x => x.Tag == "cut").ToList();
        Assert.Equal(2, ends.Count);
        Assert.All(ends, x => Assert.Equal(1, Math.Abs(x.Normal.X * Cos + x.Normal.Z * sin), 9));
    }

    [Fact]
    public void A_level_start_rests_on_a_bearing_at_its_height_and_a_level_end_runs_on_under_a_level_soffit()
    {
        var f = F();
        // Level at the start: a horizontal face at 3,00, the top's knife edge at x = 0; the bottom reaches 3,00 at x = 0,41231 / 0,25.
        var start = Beam(f, 0, 0, 6, 0, 0, 1.5, startCut: "level");
        var box = f.Bounds(start);
        Assert.Equal(Ref, box.Min.Z, 9);
        Assert.Equal(0, box.Min.X, 9);
        // The wedge under 3,00 taken off: ½ × 1,64924 × 0,41231 × 0,25 = 0,085.
        var wedge = 0.5 * (Vd / 0.25) * Vd * 0.25;
        Assert.Equal(0.25 * 0.4 * TrueLength - wedge, Volume(f, start), 9);
        // The centre line meets 3,00 at x = 0,82462: the true length from there to the plumb end, area × it the gross volume.
        var length = (6 - Vd / 2 / 0.25) / Cos;
        Assert.Equal(length, Q(f, start)["Length"], 9);
        Assert.Equal(0.25 * 0.4 * length, Q(f, start)["GrossVolume"], 9);
        Assert.Equal(Volume(f, start), Q(f, start)["GrossVolume"], 9);
        Assert.Contains(Body(f, start).Faces, x => x.Tag == "cut" && Math.Abs(x.Normal.Z + 1) < 1e-9);

        // Level at the end: a horizontal top at 4,50 from x = 6 on, the body running on until its bottom meets it.
        var end = Beam(f, 0, 3, 6, 3, 0, 1.5, endCut: "level");
        var b2 = f.Bounds(end);
        Assert.Equal(Ref + 1.5, b2.Max.Z, 9);
        Assert.Equal(6 + Vd / 0.25, b2.Max.X, 9);
        Assert.Equal(0.25 * 0.4 * TrueLength + wedge, Volume(f, end), 9);
        Assert.Equal((6 + Vd / 2 / 0.25) / Cos, Q(f, end)["Length"], 9);
    }

    [Fact]
    public void A_joined_end_keeps_the_joins_plumb_cut_and_a_level_end_too_shallow_is_cut_plumb_with_a_problem()
    {
        var f = F();
        var plain = Beam(f, 0, 0, 3, 0, 0, 1);
        var plainVolume = Volume(f, plain);
        var g = F();
        // The two halves of a ridge, joined there: a square end asked at the ridge is not cut (the join's cut wins).
        var left = Beam(g, 0, 0, 3, 0, 0, 1, endCut: "square");
        Beam(g, 3, 0, 6, 0, 1, 0, startCut: "square");
        Assert.Equal(3, g.Bounds(left).Max.X, 9);
        Assert.Equal(plainVolume, Volume(g, left), 9);
        Assert.DoesNotContain(Body(g, left).Faces, x => x.Tag == "cut");

        // A 2° slope: a level end would run 0,4 / tan 2° = 11,5 m on: cut plumb, and said.
        var h = F();
        var flat = Beam(h, 0, 0, 6, 0, 0, 6 * Math.Tan(2 * Math.PI / 180), endCut: "level");
        var geometry = h.Session.Geometry(flat)!;
        Assert.Contains(geometry.Diagnostics!, d => d.Contains("A level end on a slope this shallow"));
        Assert.Equal(6, h.Bounds(flat).Max.X, 9);
        // A plumb (or no) cut asked by name changes nothing, and anything else is refused.
        var named = Beam(h, 0, 4, 6, 4, 0, 1.5, "plumb", "plumb");
        Assert.Null(E(h, named).Attrs[Beams.StartCutKey]);
        Assert.Throws<CommandException>(() => Beam(h, 0, 8, 6, 8, 0, 1.5, "mitre"));
    }

    [Fact]
    public void A_level_beam_ignores_its_end_cuts_and_builds_exactly_as_before()
    {
        var f = F();
        var a = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var before = Body(f, a).Vertices;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(a), ["attrs"] = new JsonObject { [Beams.StartCutKey] = "square", [Beams.EndCutKey] = "level" } });
        Assert.Equal(before, Body(f, a).Vertices);
        Assert.Equal(6, Q(f, a)["Length"], 12);
    }

    [Fact]
    public void A_sloped_steel_beam_takes_its_square_ends_by_booleans_and_its_steel_ends_on_the_slope()
    {
        var f = F();
        var ipe = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = "IPE 300" })!["id"]!;
        var id = Beam(f, 0, 0, 6, 0, 0, 1.5, "square", "square", typeId: ipe);
        var section = Beams.Spec(f.Model, E(f, id)).Section;
        var area = Math.Abs(Polygon2.SignedArea(section.Outline()));
        // Square planes through the top line's ends: the prism of its section between them, area × the true length.
        Assert.Equal(area * TrueLength, Volume(f, id), 6);
        Assert.Equal(0, f.Bounds(id).Min.X, 6);

        // Steel ends (S2): read on the sloped axis, the steel module's body built; a square end 100 mm out lengthens it by that.
        var g = F();
        var ipe2 = (string)g.Run("structure.createBeamType", new JsonObject { ["section"] = "IPE 300" })!["id"]!;
        var s = Beam(g, 0, 0, 6, 0, 0, 1.5, typeId: ipe2);
        g.Run("steel.setEnds", new JsonObject { ["ids"] = new JsonArray(s), ["start"] = new JsonObject { ["cut"] = "square", ["extension"] = 0.1 } });
        var geometry = g.Session.Geometry(s)!;
        Assert.DoesNotContain(geometry.Diagnostics ?? [], d => d.Contains("steel ends"));
        Assert.Equal(area * (TrueLength + 0.1), Volume(g, s), 6);
        Assert.True(g.Bounds(s).Min.X < -0.09);
    }

    [Fact]
    public void IFC_writes_a_square_cut_sloped_beam_as_its_sweep_clipped_by_the_square_planes_and_reads_it_back()
    {
        var f = F();
        var id = Beam(f, 0, 0, 6, 0, 0, 1.5, "square", "level");
        var volume = Volume(f, id);
        var path = Path.Combine(_dir, "cuts.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        var lines = text.Split('\n');
        Assert.Contains("'Curve3D'", text);
        Assert.Equal(2, lines.Count(l => l.Contains("IFCBOOLEANCLIPPINGRESULT")));
        // Two half spaces: the square start's plane square to the axis, the level end's horizontal.
        Assert.Equal(2, lines.Count(l => l.Contains("IFCHALFSPACESOLID")));
        Assert.True(lines.Count(l => l.Contains("IFCDIRECTION((0.9701425,0.,0.242535625))")) >= 2);
        Assert.Contains(lines, l => l.Contains("IFCDIRECTION((-0.,-0.,-1.))"));
        Assert.Contains("'startCut'", text);
        Assert.Contains("'endCut'", text);
        var g = F();
        IfcImport.Run(g.Session, path, null, out _);
        var back = g.Model.Get(id)!;
        Assert.False(StoredBodies.Has(back));
        Assert.Equal("square", back.Str(Beams.StartCutKey));
        Assert.Equal("level", back.Str(Beams.EndCutKey));
        Assert.Equal(volume, Volume(g, id), 6);
    }

    // ---------------------------------------------------------------- placing in a section or an elevation

    static string Section(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(-1, -2), ["end"] = J(12, -2) })!["id"]!;

    [Fact]
    public void Two_points_clicked_on_a_section_are_the_beams_ends_in_the_model_on_the_storey_holding_its_lower_end()
    {
        var f = F();
        f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 });
        var view = Section(f);
        var plane = Views.PlaneOf(f.Model, f.Session.Catalog, Views.Find(f.Model, view)!)!;
        // The drawing's points of (1, −2, 3) and (7, −2, 4,5): the beam rises from the level above the ground floor.
        var (a, b) = (plane.Local(new Vec3(1, -2, 3)).At, plane.Local(new Vec3(7, -2, 4.5)).At);
        var id = (string)f.Run("structure.addBeam", new JsonObject { ["viewId"] = view, ["a"] = J(a.X, a.Y), ["b"] = J(b.X, b.Y), ["startCut"] = "level" })!["id"]!;
        var e = E(f, id);
        Assert.Equal(new Vec2(1, -2), Joins.Start(e));
        Assert.Equal(new Vec2(7, -2), Joins.End(e));
        var ground = Spatial.Storeys(f.Model).Single(s => s.Num("elevation") == 0);
        Assert.Equal(ground.Id, Spatial.StoreyOf(f.Model, id)!.Id);
        Assert.Equal(0, e.Num("topOffset"), 9);
        Assert.Equal(1.5, e.Num(Beams.TopEndKey), 9);
        Assert.Equal("level", e.Str(Beams.StartCutKey));

        // Drawn by its bottom line, wholly over the first floor's level: on the first floor, its top over the line by the vertical depth.
        var (c, d) = (plane.Local(new Vec3(0, -2, 3.5)).At, plane.Local(new Vec3(4, -2, 4.5)).At);
        var up = (string)f.Run("structure.addBeam", new JsonObject { ["viewId"] = view, ["a"] = J(c.X, c.Y), ["b"] = J(d.X, d.Y), ["insertion"] = "bottom" })!["id"]!;
        Assert.Equal("First floor", Spatial.StoreyOf(f.Model, up)!.Name);
        var slope = Beams.SlopeOf(f.Model, E(f, up))!;
        Assert.Equal(3.5 + slope.VerticalDepth, Beams.Top(f.Model, E(f, up)), 9);
        // A line standing upright is not a beam.
        var (p, q) = (plane.Local(new Vec3(9, -2, 0)).At, plane.Local(new Vec3(9, -2, 3)).At);
        Assert.Throws<CommandException>(() => f.Run("structure.addBeam", new JsonObject { ["viewId"] = view, ["a"] = J(p.X, p.Y), ["b"] = J(q.X, q.Y) }));
        // On a plan view the points are plan points, the heights the bar's.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = ground.Id })!["id"]!;
        var flat = (string)f.Run("structure.addBeam", new JsonObject { ["viewId"] = plan, ["storeyId"] = ground.Id, ["a"] = J(0, 5), ["b"] = J(6, 5), ["topOffset"] = -0.1 })!["id"]!;
        Assert.Equal(new Vec2(0, 5), Joins.Start(E(f, flat)));
        Assert.Null(Beams.SlopeOf(f.Model, E(f, flat)));
        Assert.Equal(-0.1, E(f, flat).Num("topOffset"), 9);
    }

    [Fact]
    public void Linework_on_a_section_converts_to_sloped_beams_and_a_steep_piece_is_left_as_drawn()
    {
        var f = F();
        var view = Section(f);
        var plane = Views.PlaneOf(f.Model, f.Session.Catalog, Views.Find(f.Model, view)!)!;
        Vec2 P(double x, double z) => plane.Local(new Vec3(x, -2, z)).At;
        // A portal's beam in two raking halves (a polyline over the ridge) and a post upright beside it.
        var (a, r, b) = (P(0, 3), P(3, 4), P(6, 3));
        var (u, v) = (P(8, 0), P(8, 3));
        var drawn = f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = view, ["shapes"] = new JsonArray(
                new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(a.X, a.Y), J(r.X, r.Y), J(b.X, b.Y)) },
                new JsonObject { ["type"] = "line", ["a"] = J(u.X, u.Y), ["b"] = J(v.X, v.Y) }),
        })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var result = f.Run("drafting.convert", new JsonObject { ["viewId"] = view, ["converter"] = "beams", ["ids"] = new JsonArray(drawn[0], drawn[1]) })!;
        var beams = f.Model.OfClass(IfcClass.Beam).OrderBy(x => Joins.Start(x).X).ToList();
        Assert.Equal(2, beams.Count);
        Assert.Equal(new Vec2(0, -2), Joins.Start(beams[0]));
        Assert.Equal(new Vec2(3, -2), Joins.End(beams[0]));
        Assert.Equal(0, beams[0].Num("topOffset"), 9);
        Assert.Equal(1, beams[0].Num(Beams.TopEndKey), 9);
        Assert.Equal(1, beams[1].Num("topOffset"), 9);
        Assert.Equal(0, beams[1].Num(Beams.TopEndKey), 9);
        // The upright line is left as drawn.
        Assert.Equal(1, (int)result["left"]!);
        // The converter is offered on sections and elevations.
        Assert.Contains("section", Lapin.Structure.LineworkConverters.Beams.Views);
        Assert.Contains("elevation", Lapin.Structure.LineworkConverters.Beams.Views);
    }

    // ---------------------------------------------------------------- under a roof, a slab, a beam

    static string Slab(Fixture f, double offset)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(-1, -1), J(9, -1), J(9, 6), J(-1, 6)) };
        var id = (string)f.Run("architecture.addSlab", a)!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { ["offset"] = offset } });
        return id;
    }

    [Fact]
    public void Beams_set_under_a_roof_take_its_underside_at_their_ends_in_one_step_less_the_offset()
    {
        var f = F();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(0, 0), J(10, 0), J(10, 6), J(0, 6)) })!["id"]!;
        // Two beams running up the roof's slope from the eave towards the ridge, and one along it.
        var up = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 5, ["y1"] = 1, ["x2"] = 5, ["y2"] = 2.5 })!["id"]!;
        var along = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 3, ["y1"] = 1.5, ["x2"] = 7, ["y2"] = 1.5 })!["id"]!;
        var r = f.Run("structure.beamToPlanes", new JsonObject { ["ids"] = new JsonArray(up, along), ["offset"] = 0.05 })!;
        Assert.Contains(f.Model.Get(roof)!.Name, r["under"]!.ToJsonString());
        var tris = BodySampler.TrianglesOf(f.Model.Get(roof)!, f.Model, f.Session.Catalog, uncut: true);
        foreach (var id in new[] { up, along })
        {
            var e = E(f, id);
            var slope = Beams.SlopeOf(f.Model, e);
            double TopAt(Vec2 p) => slope?.TopAt(p) ?? Beams.Top(f.Model, e);
            var left = (Joins.End(e) - Joins.Start(e)).Normalized().Perp;
            foreach (var p in new[] { Joins.Start(e), Joins.End(e) })
            {
                // At each end the body's top stands 50 mm under the roof's underside where it is lowest across the beam's width.
                var under = new[] { p, p + left * 0.125, p - left * 0.125 }.Min(q => BodySampler.UnderAt(tris, q, 0)!.Value);
                Assert.Equal(under - 0.05, TopAt(p), 6);
            }
        }
        // Running up the slope it rises; along the eave it stays level.
        Assert.True(E(f, up).Num(Beams.TopEndKey) > E(f, up).Num("topOffset") + 0.1);
        Assert.Null(Beams.SlopeOf(f.Model, E(f, along)));
        // One step for both: undone, both are as they were.
        f.Session.Undo();
        Assert.Null(E(f, up).Attrs[Beams.TopEndKey]);
        Assert.Equal(0, E(f, along).Num("topOffset"), 12);
        // Under a slab named as the target: the slab's soffit, level. Where no roof is over it: refused.
        var g = F();
        var slab = Slab(g, 2.6);
        var b = (string)g.Run("structure.addBeam", new JsonObject { ["storeyId"] = g.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["topOffset"] = -1 })!["id"]!;
        Assert.Throws<CommandException>(() => g.Run("structure.beamToPlanes", new JsonObject { ["ids"] = new JsonArray(b) }));
        g.Run("structure.beamToPlanes", new JsonObject { ["ids"] = new JsonArray(b), ["targetId"] = slab });
        var soffit = g.Session.Geometry(slab)!.Parts.Min(p => Measure.Bounds(p.Solid)!.Value.Min.Z);
        Assert.Equal(soffit, Beams.Top(g.Model, E(g, b)), 6);
        Assert.Null(E(g, b).Attrs[Beams.TopEndKey]);
    }

    [Fact]
    public void The_Beam_tools_Under_the_roof_places_a_beam_under_the_roof_in_the_same_step()
    {
        var f = F();
        f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(J(0, 0), J(10, 0), J(10, 6), J(0, 6)) });
        var id = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 5, ["y1"] = 1, ["x2"] = 5, ["y2"] = 2.5, ["under"] = "roof", ["insertion"] = "bottom" })!["id"]!;
        var e = E(f, id);
        Assert.NotNull(Beams.SlopeOf(f.Model, e));
        // Undone in one step: no beam left.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.Beam));
    }
}
