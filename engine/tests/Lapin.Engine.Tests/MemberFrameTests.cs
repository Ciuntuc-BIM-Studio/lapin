using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Wood;

namespace Lapin.Engine.Tests;

/// <summary>
/// Members from lines (docs/plan-members-from-lines.md, decisions 3262–3266, forum topic 502): drafted lines on a section made one
/// truss by Convert to… — each line a member of its profile, its role from where it lies, cut at the nodes by the joint rules — then
/// repeated, its profiles changed with its keys and GlobalIds kept, its lines replaced, listed in the Timber schedule and the Member
/// frames schedule, written to IFC as an IfcElementAssembly TRUSS of IfcMembers; each command one undo step.
/// </summary>
public sealed class MemberFrameTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new WoodModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Line(double x0, double y0, double x1, double y1) => new() { ["type"] = "line", ["a"] = J(x0, y0), ["b"] = J(x1, y1) };

    static string Section(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(-1, -2), ["end"] = J(12, -2) })!["id"]!;

    static List<string> Draw(Fixture f, string view, string? layer, params JsonObject[] shapes)
    {
        var a = new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shapes) };
        if (layer != null) a["layer"] = layer;
        return [.. f.Run("drafting.draw", a)!["ids"]!.AsArray().Select(x => (string)x!)];
    }

    static JsonObject Convert(Fixture f, string view, IEnumerable<string> ids, JsonObject? options = null, bool keep = false) =>
        (JsonObject)f.Run("drafting.convert", new JsonObject { ["viewId"] = view, ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]), ["converter"] = "memberFrame", ["options"] = options ?? [], ["keep"] = keep })!;

    // A Howe truss, 8 m span, 2 m rise (a pitch of atan 0.5), its heel at (x0, y0) of the section: the bottom chord in one piece,
    // two top chords, three posts (the king post in the middle) and two diagonals down to the middle.
    static List<string> Howe(Fixture f, string view, double x0, double y0) => Draw(f, view, null,
        Line(x0, y0, x0 + 8, y0), Line(x0, y0, x0 + 4, y0 + 2), Line(x0 + 4, y0 + 2, x0 + 8, y0),
        Line(x0 + 2, y0, x0 + 2, y0 + 1), Line(x0 + 4, y0, x0 + 4, y0 + 2), Line(x0 + 6, y0, x0 + 6, y0 + 1),
        Line(x0 + 2, y0 + 1, x0 + 4, y0), Line(x0 + 6, y0 + 1, x0 + 4, y0));

    static string Frame(Fixture f) => Assert.Single(f.Model.OfClass(MemberFrames.Class)).Id;

    static JsonArray Members(Fixture f, string id) => f.Session.Query("structure.frameMembers", new JsonObject { ["id"] = id })!["members"]!.AsArray();

    static JsonObject Member(Fixture f, string id, double ax, double ay, double bx, double by) =>
        Members(f, id).OfType<JsonObject>().Single(m => Near(m["a"]!, ax, ay) && Near(m["b"]!, bx, by));

    static bool Near(JsonNode p, double x, double y) => Math.Abs((double)p[0]! - x) < 1e-6 && Math.Abs((double)p[1]! - y) < 1e-6;

    /// <summary>The members' bodies overlap nowhere: their union holds as much as they do.</summary>
    static void NoOverlap(Fixture f, string id)
    {
        var solids = f.Session.Geometry(id)!.Parts.Select(p => p.Solid).ToList();
        var union = f.Session.Catalog.Get<ISolidBooleans>()!.Union(solids)!;
        Assert.Equal(solids.Sum(Measure.Volume), Measure.Volume(union), 6);
    }

    static readonly double Alpha = Math.Atan(0.5);
    // The chords' half depth (45×145) and the mitre's reach past a heel: half the depth over tan(α/2) = 0.0725 / (√5 − 2).
    const double H = 0.0725;
    static readonly double Heel = H / Math.Tan(Alpha / 2);

    [Fact]
    public void A_Howe_truss_drawn_as_lines_on_a_section_is_one_frame_of_cut_members()
    {
        var f = F();
        var view = Section(f);
        var lines = Howe(f, view, 0, 3);
        var r = Convert(f, view, lines);
        Assert.Equal(8, (int)r["converted"]!);
        var id = Frame(f);
        // The lines went with it; its type holds them, in its own 2D from the lowest left corner.
        Assert.All(lines, l => Assert.Null(f.Model.Get(l)));
        var type = MemberFrameCommands.TypeOf(f.Model, f.Model.Get(id)!)!;
        Assert.Equal("Truss 1", type.Name);
        Assert.Equal("timber", type.Str("kind"));
        Assert.Equal("TRUSS", type.Str("assembly"));
        Assert.Equal("C24", type.Str("grade"));
        var ms = Members(f, id).OfType<JsonObject>().ToList();
        Assert.Equal(8, ms.Count);

        // Roles from where the lines lie: one bottom chord, two top chords, three posts inside, two webs; chords 45x145, the rest 45x95.
        Assert.Equal(1, ms.Count(m => (string)m["role"]! == "bottomChord"));
        Assert.Equal(2, ms.Count(m => (string)m["role"]! == "topChord"));
        Assert.Equal(3, ms.Count(m => (string)m["role"]! == "post"));
        Assert.Equal(2, ms.Count(m => (string)m["role"]! == "web"));
        Assert.All(ms, m => Assert.Equal((string)m["role"]! is "topChord" or "bottomChord" ? "45x145 mm" : "45x95 mm", (string)m["sectionLabel"]!));

        // The bottom chord, mitred with each top chord at the heels: 8 m and twice 0.0725 / tan(α/2) = 0.0725 × (√5 + 2), 8.614230 m.
        var bottom = Member(f, id, 0, 0, 8, 0);
        Assert.Equal(8 + 2 * Heel, (double)bottom["length"]!, 6);
        Assert.Equal(8.614230, (double)bottom["length"]!, 6);
        var heelCut = Assert.Single(bottom["startCuts"]!.AsArray());
        Assert.Equal("mitre", (string)heelCut!["kind"]!);
        Assert.Equal(90 - Alpha / 2 * 180 / Math.PI, (double)heelCut["angle"]!, 6);
        // A top chord: the mitre at the heel, a plumb cut at the apex (its upper edge reaches the middle 0.0725 × tan α further):
        // √20 + 0.03625 + 0.307115 = 4.815501 m; the plumb cut turns α = 26.565051° from square.
        var top = Member(f, id, 0, 0, 4, 2);
        Assert.Equal(Math.Sqrt(20) + H * 0.5 + Heel, (double)top["length"]!, 6);
        Assert.Equal(4.815501, (double)top["length"]!, 6);
        var apex = Assert.Single(top["endCuts"]!.AsArray());
        Assert.Equal("mitre", (string)apex!["kind"]!);
        Assert.Equal(Alpha * 180 / Math.PI, (double)apex["angle"]!, 6);
        // The king post, of a lower rank: on the bottom chord's top face, under both top chords' lower faces, which meet over its
        // axis 0.0725 / cos α under the apex: 2 − 0.081057 − 0.0725 = 1.846443 m.
        var king = Member(f, id, 4, 0, 4, 2);
        Assert.Equal(2 - H / Math.Cos(Alpha) - H, (double)king["length"]!, 6);
        Assert.Equal(1.846443, (double)king["length"]!, 6);
        Assert.Equal(2, king["endCuts"]!.AsArray().Count(c => (string)c!["kind"]! == "face"));
        // A diagonal butts against the bottom chord's face: a cut 90° − atan 0.5 = 63.434949° from square.
        var diagonal = Member(f, id, 2, 1, 4, 0);
        var onChord = diagonal["endCuts"]!.AsArray().Single(c => (string)c!["kind"]! == "face" && (string)c["against"]! == (string)bottom["key"]!)!;
        Assert.Equal(90 - Alpha * 180 / Math.PI, (double)onChord["angle"]!, 6);

        // Where it was drawn, in the section's plane: the heel's mitre reaches 0.307115 m out, the chord's underside 0.0725 under 3 m.
        var plane = Views.PlaneOf(f.Model, f.Session.Catalog, f.Model.Get(view)!)!;
        var (lo, hi) = f.Bounds(id);
        Assert.Equal(3 - H, lo.Z, 6);
        var along = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).Select(v => Vec3.Dot(v - plane.Origin, plane.Right)).ToList();
        Assert.Equal(-Heel, along.Min(), 6);
        Assert.Equal(8 + Heel, along.Max(), 6);
        Assert.Equal(0.045, Math.Abs(Vec3.Dot(hi - lo, plane.Normal)), 6);
        // No two members overlap.
        NoOverlap(f, id);
        // Its quantities.
        var q = f.Session.Quantities(id).Single(s => s.Name == "Lapin_FrameQuantities");
        Assert.Equal(8, q.Quantities.Single(x => x.Name == "MemberCount").Value);
        Assert.Equal(8, q.Quantities.Single(x => x.Name == "Span").Value, 9);
        Assert.Equal(2, q.Quantities.Single(x => x.Name == "Height").Value, 9);

        // One step back: the lines again, no frame and no type.
        f.Session.Undo();
        Assert.All(lines, l => Assert.NotNull(f.Model.Get(l)));
        Assert.Empty(f.Model.OfClass(MemberFrames.Class));
        Assert.Empty(f.Model.OfClass(MemberFrames.TypeClass));
    }

    [Fact]
    public void A_Fink_and_a_Warren_from_lines()
    {
        var f = F();
        var view = Section(f);
        // A Fink (W) truss: webs from the top chords' quarter points to the bottom chord's thirds and up to the apex.
        var fink = Draw(f, view, null, Line(0, 0, 8, 0), Line(0, 0, 4, 2), Line(4, 2, 8, 0),
            Line(2, 1, 8.0 / 3, 0), Line(8.0 / 3, 0, 4, 2), Line(4, 2, 16.0 / 3, 0), Line(16.0 / 3, 0, 6, 1));
        Convert(f, view, fink);
        var finkId = Frame(f);
        var ms = Members(f, finkId).OfType<JsonObject>().ToList();
        Assert.Equal(4, ms.Count(m => (string)m["role"]! == "web"));
        NoOverlap(f, finkId);
        // Every web stands on the bottom chord's top face.
        foreach (var w in ms.Where(m => (string)m["role"]! == "web"))
            Assert.Equal(H, f.Session.Geometry(finkId)!.Parts.Single(p => p.Key == $"member:{w["key"]}").Solid.Vertices.Min(v => v.Z), 6);

        // A Warren girder with end posts, steel chords and angle webs from the options: chords end square at the corners (nothing
        // of their rank meets them there), the end posts between the chords' faces.
        var g = F();
        var v2 = Section(g);
        var warren = Draw(g, v2, null, Line(0, 0, 6, 0), Line(0, 1, 6, 1), Line(0, 0, 0, 1), Line(6, 0, 6, 1),
            Line(0, 0, 1.5, 1), Line(1.5, 1, 3, 0), Line(3, 0, 4.5, 1), Line(4.5, 1, 6, 0));
        Convert(g, v2, warren, new JsonObject { ["chordProfile"] = "RHS 100×100×5", ["webProfile"] = "L 60×60×6", ["assembly"] = "GIRDER", ["grade"] = "S355" });
        var id = Frame(g);
        var type = MemberFrameCommands.TypeOf(g.Model, g.Model.Get(id)!)!;
        Assert.Equal("steel", type.Str("kind"));
        Assert.Equal("Frame 1", type.Name);
        var all = Members(g, id).OfType<JsonObject>().ToList();
        Assert.Equal(2, all.Count(m => (string)m["role"]! == "post"));
        Assert.Equal(6, (double)Member(g, id, 0, 0, 6, 0)["length"]!, 9);
        Assert.Equal(6, (double)Member(g, id, 0, 1, 6, 1)["length"]!, 9);
        Assert.Equal(1 - 0.1, (double)Member(g, id, 0, 0, 0, 1)["length"]!, 9);
        NoOverlap(g, id);
    }

    [Fact]
    public void A_script_places_another_frame_of_a_type_upright_along_x_or_along_the_axes_it_gives()
    {
        // structure.placeFrame: kept for scripts (the interface repeats frames with structure.repeatFrame).
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 0, 3));
        var id = Frame(f);
        var type = MemberFrameCommands.TypeOf(f.Model, f.Model.Get(id)!)!.Id;
        var placed = (string)f.Run("structure.placeFrame", new JsonObject { ["typeId"] = type, ["origin"] = new JsonArray(10.0, 2.0, 0.5) })!["id"]!;
        var (o, x, y, n) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(placed)!);
        Assert.Equal(0, (o - new Vec3(10, 2, 0.5)).Length, 9);
        Assert.Equal(0, (x - new Vec3(1, 0, 0)).Length, 9);
        Assert.Equal(0, (y - Vec3.UnitZ).Length, 9);
        Assert.Equal(type, MemberFrameCommands.TypeOf(f.Model, f.Model.Get(placed)!)!.Id);
        Assert.Equal(Members(f, id).Count, Members(f, placed).Count);
        // Along y, its y axis made square to it.
        var turned = (string)f.Run("structure.placeFrame", new JsonObject { ["typeId"] = type, ["origin"] = new JsonArray(0.0, 8.0, 0.0), ["xAxis"] = new JsonArray(0.0, 2.0, 0.0), ["yAxis"] = new JsonArray(0.0, 0.3, 1.0) })!["id"]!;
        var (_, tx, ty, _) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(turned)!);
        Assert.Equal(0, (tx - new Vec3(0, 1, 0)).Length, 9);
        Assert.Equal(0, (ty - Vec3.UnitZ).Length, 9);
        Assert.Throws<CommandException>(() => f.Run("structure.placeFrame", new JsonObject { ["typeId"] = type }));
        Assert.Throws<CommandException>(() => f.Run("structure.placeFrame", new JsonObject { ["typeId"] = id, ["origin"] = new JsonArray(0.0, 0.0, 0.0) }));
    }

    [Fact]
    public void A_truss_repeats_at_a_spacing_and_its_profiles_change_with_its_keys_kept()
    {
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 0, 3));
        var id = Frame(f);
        var (o, _, _, n) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(id)!);
        var ids = f.Run("structure.repeatFrame", new JsonObject { ["id"] = id, ["spacing"] = 0.6, ["count"] = 5 })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(4, ids.Count);
        for (var k = 0; k < 4; k++)
        {
            var (ok, _, _, _) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(ids[k])!);
            Assert.Equal(0, ((ok - o) - n * (0.6 * (k + 1))).Length, 9);
            Assert.Equal(MemberFrameCommands.TypeOf(f.Model, f.Model.Get(id)!)!.Id, MemberFrameCommands.TypeOf(f.Model, f.Model.Get(ids[k])!)!.Id);
        }
        // One step: all four go back.
        f.Session.Undo();
        Assert.Single(f.Model.OfClass(MemberFrames.Class));
        f.Session.Redo();
        Assert.Equal(5, f.Model.OfClass(MemberFrames.Class).Count());

        // The bottom chord made 45x195: every frame follows, the members keep their keys.
        var keys = Members(f, id).Select(m => (string)m!["key"]!).ToList();
        var bottom = (string)Member(f, id, 0, 0, 8, 0)["key"]!;
        f.Run("structure.updateFrameMember", new JsonObject { ["id"] = ids[2], ["keys"] = new JsonArray(bottom), ["section"] = "45x195 mm", ["grade"] = "C30" });
        Assert.Equal(keys, Members(f, id).Select(m => (string)m!["key"]!).ToList());
        foreach (var e in f.Model.OfClass(MemberFrames.Class))
            Assert.Equal(3 - 0.0975, f.Bounds(e.Id).Min.Z, 6);
        var changed = Member(f, id, 0, 0, 8, 0);
        Assert.Equal("45x195 mm", (string)changed["sectionLabel"]!);
        Assert.Equal("C30", (string)changed["effectiveGrade"]!);
        // A profile no library has is refused.
        Assert.Throws<CommandException>(() => f.Run("structure.updateFrameMember", new JsonObject { ["id"] = id, ["key"] = bottom, ["section"] = "banana" }));
        // A heel butted rather than mitred: the bottom chord ends square under the top chord, the top chord sits on its top face.
        var topKey = (string)Member(f, id, 0, 0, 4, 2)["key"]!;
        f.Run("structure.updateFrameMember", new JsonObject { ["id"] = id, ["key"] = topKey, ["startJoint"] = "butt" });
        Assert.Equal("butt", (string)Member(f, id, 0, 0, 4, 2)["startJoint"]!);
        Assert.Equal("face", (string)Member(f, id, 0, 0, 4, 2)["startCuts"]![0]!["kind"]!);
    }

    [Fact]
    public void A_frame_moves_turns_and_copies_with_the_generic_tools()
    {
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 0, 3));
        var id = Frame(f);
        var (o, x, _, _) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(id)!);
        var volume = f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        // Copied 2 m along y: the copy is a frame of the same type there, the same members.
        var copy = (string)f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(0, 2), ["copy"] = true })!["ids"]![0]!;
        Assert.Equal(MemberFrames.Class, f.Model.Get(copy)!.Class);
        var (oc, _, _, _) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(copy)!);
        Assert.Equal(0, (oc - (o + new Vec3(0, 2, 0))).Length, 9);
        Assert.Equal(volume, f.Session.Geometry(copy)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
        // Turned a quarter about its origin: its span runs along y.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = new JsonArray(o.X, o.Y), ["angle"] = 90 });
        var (_, xr, _, _) = MemberFrameCommands.PlacementOf(f.Model, f.Model.Get(id)!);
        Assert.Equal(0, (xr - new Vec3(-x.Y, x.X, 0)).Length, 9);
        Assert.Equal(volume, f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
    }

    [Fact]
    public void Its_lines_are_drawn_back_edited_and_replaced_with_their_members_kept()
    {
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 1, 3));
        var id = Frame(f);
        var before = Members(f, id).OfType<JsonObject>().ToDictionary(m => (string)m["key"]!, m => (string)m["role"]!);
        // Edit lines: on layers named after their profiles.
        var drawn = f.Run("structure.frameLinesToDrafting", new JsonObject { ["id"] = id, ["viewId"] = view })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(8, drawn.Count);
        Assert.Equal(new[] { "45x145 mm", "45x95 mm" }, drawn.Select(d => f.Model.Get(d)!.Str("layer")).Distinct().Order());
        // The left diagonal's upper end moved along the top chord (2,1) → (1.9,0.95), the right one taken out, a web from the middle
        // to (5,1.5) on the right top chord added on the layer of a bigger section.
        var left = drawn.Single(d => f.Model.Get(d)!.Attrs["shape"] is JsonObject s && Near(s["a"]!, 3, 4) && Near(s["b"]!, 5, 3));
        var right = drawn.Single(d => f.Model.Get(d)!.Attrs["shape"] is JsonObject s && Near(s["a"]!, 7, 4) && Near(s["b"]!, 5, 3));
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(left, right) });
        var moved = Draw(f, view, "45x95 mm", Line(2.9, 3.95, 5, 3));
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "70x145 mm" });
        var added = Draw(f, view, "70x145 mm", Line(5, 3, 6, 4.5));
        var keep = drawn.Where(d => d != left && d != right).Concat(moved).Concat(added).ToList();
        f.Run("structure.replaceFrameLines", new JsonObject { ["id"] = id, ["viewId"] = view, ["ids"] = new JsonArray([.. keep.Select(k => (JsonNode)k)]) });
        Assert.All(keep, k => Assert.Null(f.Model.Get(k)));
        var after = Members(f, id).OfType<JsonObject>().ToList();
        Assert.Equal(8, after.Count);
        // The moved diagonal is the member it was (the right one, its ends far from the new line, is gone; the new line is a new member).
        var diag = Member(f, id, 1.9, 0.95, 4, 0);
        Assert.Equal(before.Single(b => b.Value == "web" && b.Key == (string)diag["key"]!).Key, (string)diag["key"]!);
        var strut = Member(f, id, 4, 0, 5, 1.5);
        Assert.Equal("m9", (string)strut["key"]!);
        Assert.Equal("70x145 mm", (string)strut["sectionLabel"]!);
        Assert.Equal("web", (string)strut["role"]!);
        // One step back.
        f.Session.Undo();
        Assert.Equal(before.Keys.Order(), Members(f, id).Select(m => (string)m!["key"]!).Order());
    }

    [Fact]
    public void Trusses_are_listed_in_the_timber_schedule_and_the_member_frames_schedule()
    {
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 0, 3));
        var id = Frame(f);
        f.Run("structure.repeatFrame", new JsonObject { ["id"] = id, ["spacing"] = 0.6, ["count"] = 10 });
        var rows = TimberSchedule.Rows(new QueryCtx(f)).Where(r => r.Roof == "Truss 1").ToList();
        var chord = rows.Single(r => r.Role == "Bottom chord");
        Assert.Equal("45x145 mm", chord.Section);
        Assert.Equal("C24", chord.Grade);
        Assert.Equal(8.61, chord.Length, 9);
        Assert.Equal(10, chord.Count);
        Assert.Equal(20, rows.Where(r => r.Role == "Top chord").Sum(r => r.Count));
        Assert.Equal(80, rows.Sum(r => r.Count));
        var frames = MemberFramesSchedule.Rows(f.Model);
        Assert.Equal(80, frames.Sum(r => r.Count));
        Assert.Equal(8.614, frames.Single(r => r.Member == "Bottom chord").Length, 9);
    }

    [Fact]
    public void A_truss_goes_to_IFC_as_an_assembly_of_typed_members_with_stable_ids()
    {
        var f = F();
        var view = Section(f);
        Convert(f, view, Howe(f, view, 0, 3));
        var id = Frame(f);
        f.Run("structure.repeatFrame", new JsonObject { ["id"] = id, ["spacing"] = 0.6, ["count"] = 2 });
        StepFile Export()
        {
            var path = Path.Combine(Path.GetTempPath(), $"frames-{Guid.NewGuid():N}.ifc");
            try { IfcExport.Write(f.Session, path); return StepFile.Read(path); }
            finally { File.Delete(path); }
        }
        var file = Export();
        Assert.Equal(2, file.OfType("IFCELEMENTASSEMBLY").Count(a => a[9] is StepEnum { Value: "TRUSS" }));
        Assert.Equal(6, file.OfType("IFCMEMBER").Count(m => m[8] is StepEnum { Value: "CHORD" }));
        Assert.Equal(6, file.OfType("IFCMEMBER").Count(m => m[8] is StepEnum { Value: "POST" }));
        Assert.Equal(4, file.OfType("IFCMEMBER").Count(m => m[8] is StepEnum { Value: "MEMBER" }));
        Assert.Contains(file.OfType("IFCPROPERTYSET"), p => (string?)p[2] == "Lapin_FrameMember");
        var ids = file.OfType("IFCMEMBER").Select(m => (string)m[0]!).Order().ToList();
        // A profile changed: the same members, the same GlobalIds.
        f.Run("structure.updateFrameMember", new JsonObject { ["id"] = id, ["keys"] = new JsonArray(Members(f, id).Select(m => (JsonNode)(string)m!["key"]!).ToArray()), ["section"] = "45x170 mm" });
        Assert.Equal(ids, Export().OfType("IFCMEMBER").Select(m => (string)m[0]!).Order().ToList());
    }

    [Fact]
    public void Arcs_and_single_lines_make_no_frame()
    {
        var f = F();
        var view = Section(f);
        var arc = Draw(f, view, null, new JsonObject { ["type"] = "arc", ["c"] = J(0, 0), ["r"] = 2, ["start"] = 0, ["end"] = 1 });
        var one = Draw(f, view, null, Line(0, 0, 4, 0));
        var preview = f.Session.Query("drafting.convertPreview", new JsonObject { ["viewId"] = view, ["ids"] = new JsonArray((JsonNode)arc[0], (JsonNode)one[0]), ["converter"] = "memberFrame" })!;
        Assert.Equal(0, (int)preview["ok"]!);
        Assert.Throws<CommandException>(() => Convert(f, view, one));
        // Offered on a section, not on a 3D view's nothing.
        Assert.Contains("memberFrame", f.Session.Query("drafting.converters", new JsonObject { ["viewId"] = view })!["converters"]!.AsArray().Select(c => (string)c!["id"]!));
    }

    /// <summary>The session's geometry as a schedule asks it.</summary>
    sealed class QueryCtx(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }
}
