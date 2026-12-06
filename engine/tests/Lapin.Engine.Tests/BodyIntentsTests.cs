using Lapin.Geometry;
using Lapin.Ifc;

namespace Lapin.Engine.Tests;

/// <summary>
/// The bridge's readers of intent from bodies (<see cref="BodyIntents"/>, docs/plan-speckle.md S4.1, decision 1028), shared by the Speckle
/// receive and the Revit import extension: the cases and numbers of the extension's <c>RevitIntentTests</c> (curtain walls, roofs,
/// railings), given as bodies rather than an IFC file, and a monolithic run.
/// </summary>
public sealed class BodyIntentsTests
{
    internal static MeshBuilder Prism(IReadOnlyList<(double X, double Y, double Z)> ring, (double X, double Y, double Z) sweep)
    {
        var m = new MeshBuilder();
        var n = ring.Count;
        foreach (var p in ring) m.Add(new Vec3(p.X, p.Y, p.Z));
        foreach (var p in ring) m.Add(new Vec3(p.X + sweep.X, p.Y + sweep.Y, p.Z + sweep.Z));
        for (var i = 1; i + 1 < n; i++) { m.T.Add((0, i + 1, i)); m.T.Add((n, n + i, n + i + 1)); }
        for (var i = 0; i < n; i++) { var j = (i + 1) % n; m.T.Add((i, j, n + j)); m.T.Add((i, n + j, n + i)); }
        return m;
    }

    internal static MeshBuilder Box(double x0, double y0, double z0, double x1, double y1, double z1) =>
        Prism([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0));

    /// <summary>A curtain wall of two bays, three mullions up, one along the bottom and the top of each bay, a glazed panel in each.</summary>
    internal static List<CurtainPart> TwoBays(double dx = 0, double dy = 0)
    {
        var parts = new List<CurtainPart>();
        CurtainPart Of(string kind, string type, MeshBuilder m) => new(kind, [.. m.V.Select(v => new Vec3(v.X + dx, v.Y + dy, v.Z))], type);
        foreach (var u in new[] { 0.0, 1.48, 2.96 }) parts.Add(Of("member", "40 x 100", Box(u, -0.08, 0, u + 0.04, 0.02, 2.7)));
        foreach (var (a, b) in new[] { (0.04, 1.48), (1.52, 2.96) })
        {
            parts.Add(Of("member", "40 x 100", Box(a, -0.08, 0, b, 0.02, 0.04)));
            parts.Add(Of("member", "40 x 100", Box(a, -0.08, 2.66, b, 0.02, 2.7)));
            parts.Add(Of("panel", "Glazed", Box(a, -0.0127, 0.04, b, 0.0127, 2.66)));
        }
        return parts;
    }

    [Fact]
    public void A_curtain_wall_of_mullions_and_panels_is_said_by_its_grid_and_sections()
    {
        var (it, why) = BodyIntents.CurtainWall(TwoBays());
        Assert.Null(why);
        Assert.Equal("curtainWall", (string?)it!["kind"]);
        Assert.Equal("[0,0]", it["start"]!.ToJsonString());
        Assert.Equal("[3,0]", it["end"]!.ToJsonString());
        Assert.Equal(2.7, (double)it["height"]!, 6);
        var spec = it["spec"]!;
        Assert.Equal("[1.5]", spec["u"]!["offsets"]!.ToJsonString());
        Assert.Equal("[]", spec["v"]!["offsets"]!.ToJsonString());
        Assert.Equal("glass", (string?)spec["panel"]!["kind"]);
        Assert.Equal(0.0254, (double)spec["panel"]!["thickness"]!, 6);
        // Its members 40 wide, 100 deep, their centre 30 mm off the panels' plane towards −y: the axis's right (Lapin's offset).
        foreach (var k in new[] { "boundary", "mullion", "transom" })
        {
            Assert.Equal(0.04, (double)spec[k]!["width"]!, 6);
            Assert.Equal(0.1, (double)spec[k]!["depth"]!, 6);
            Assert.Equal(0.03, (double)spec[k]!["offset"]!, 6);
        }
    }

    /// <summary>One panel behind members set 37 mm off its plane (Revit's "Empty" curtain wall): the panel runs to the grid lines, 20 mm into each member.</summary>
    internal static List<CurtainPart> OnePanelBehind(double dx = 0)
    {
        CurtainPart Of(string kind, string type, MeshBuilder m) => new(kind, [.. m.V.Select(v => new Vec3(v.X + dx, v.Y, v.Z))], type);
        return
        [
            Of("member", "40 x 30", Box(0, 0.0245, 0, 0.04, 0.0545, 2.7)), Of("member", "40 x 30", Box(2.96, 0.0245, 0, 3, 0.0545, 2.7)),
            Of("member", "40 x 30", Box(0.04, 0.0245, 0, 2.96, 0.0545, 0.04)), Of("member", "40 x 30", Box(0.04, 0.0245, 2.66, 2.96, 0.0545, 2.7)),
            Of("panel", "Glazed", Box(0.02, -0.0125, 0.02, 2.98, 0.0125, 2.68)),
        ];
    }

    [Fact]
    public void A_panel_running_behind_members_set_off_its_plane_says_how_far_it_runs_into_them()
    {
        var (it, why) = BodyIntents.CurtainWall(OnePanelBehind());
        Assert.Null(why);
        var b = it!["spec"]!["boundary"]!;
        Assert.Equal(0.02, (double)b["engage"]!, 6);
        Assert.Equal(-0.0395, (double)b["offset"]!, 6);
        // Panels flush with the members' faces: none.
        Assert.Equal(0, Lapin.Model.Json.Number(BodyIntents.CurtainWall(TwoBays()).Intent!["spec"]!["boundary"]!["engage"]) ?? -1, 6);
    }

    /// <summary>
    /// A storefront as Revit's: end mullions 150 wide the wall's height (0 to 4 m), a 50 mm mullion between, its sill and head 136 mm high
    /// standing 88 mm under the base and over the top, a glazed panel in each bay between their faces.
    /// </summary>
    internal static List<CurtainPart> Storefront(double dx = 0)
    {
        CurtainPart Of(string kind, string type, MeshBuilder m) => new(kind, [.. m.V.Select(v => new Vec3(v.X + dx, v.Y, v.Z))], type);
        var parts = new List<CurtainPart>
        {
            Of("member", "150x150mm", Box(0, -0.075, 0, 0.15, 0.075, 4)), Of("member", "150x150mm", Box(2.85, -0.075, 0, 3, 0.075, 4)),
            Of("member", "50x150mm", Box(1.475, -0.075, 0, 1.525, 0.075, 4)),
        };
        foreach (var (a, b) in new[] { (0.15, 1.475), (1.525, 2.85) })
        {
            parts.Add(Of("member", "150x150mm", Box(a, -0.075, -0.088, b, 0.075, 0.048)));
            parts.Add(Of("member", "150x150mm", Box(a, -0.075, 3.952, b, 0.075, 4.088)));
            parts.Add(Of("panel", "Glazed", Box(a, -0.0125, 0.048, b, 0.0125, 3.952)));
        }
        return parts;
    }

    [Fact]
    public void A_storefront_whose_sill_and_head_stand_out_past_its_end_mullions_says_their_own_section()
    {
        var (it, why) = BodyIntents.CurtainWall(Storefront());
        Assert.Null(why);
        Assert.Equal(0, (double)it!["base"]!, 6);
        Assert.Equal(4, (double)it["height"]!, 6);
        var spec = it["spec"]!;
        Assert.Equal(0.15, (double)spec["boundary"]!["width"]!, 6);
        Assert.Equal(0.05, (double)spec["mullion"]!["width"]!, 6);
        Assert.Equal(0.136, (double)spec["edgeRails"]!["width"]!, 6);
        Assert.Equal(0.088, (double)spec["edgeRails"]!["outside"]!, 6);
        Assert.Equal("[1.5]", spec["u"]!["offsets"]!.ToJsonString());
        // Its sill and head the boundary's section, inside: none of their own, as before.
        Assert.Null(BodyIntents.CurtainWall(TwoBays()).Intent!["spec"]!["edgeRails"]);
    }

    /// <summary>
    /// Decision 1184: a curtain wall of three bays and two rows as Revit's "Empty" one with "Doors_Sgl_Glass_No_Frame" in the middle bay's
    /// bottom cell: members 40 wide and 100 deep, the panels running to the grid lines (into the end mullions, the sill and the head
    /// wholly, into the inner ones half), the door filling its cell between the members' faces, standing on the sill: a 12 mm glass
    /// sheet 5 mm off the panels' plane towards +y, a pull handle near its end (<paramref name="door"/>: its pieces; null: none).
    /// </summary>
    internal static List<CurtainPart> GlassDoorWall(double dx = 0, IReadOnlyList<MeshBuilder>? door = null)
    {
        CurtainPart Of(string kind, string type, MeshBuilder m) => new(kind, [.. m.V.Select(v => new Vec3(v.X + dx, v.Y, v.Z))], type);
        var parts = new List<CurtainPart>();
        foreach (var u in new[] { 0.0, 0.98, 1.98, 2.96 }) parts.Add(Of("member", "40 x 100", Box(u, -0.08, 0, u + 0.04, 0.02, 2.7)));
        foreach (var (a, b) in new[] { (0.04, 0.98), (1.02, 1.98), (2.02, 2.96) })
            foreach (var (z0, z1) in new[] { (0.0, 0.04), (2.28, 2.32), (2.66, 2.7) }) parts.Add(Of("member", "40 x 100", Box(a, -0.08, z0, b, 0.02, z1)));
        foreach (var (a, b) in new[] { (0.0, 1.0), (1.0, 2.0), (2.0, 3.0) })
            foreach (var (z0, z1) in new[] { (0.0, 2.3), (2.3, 2.7) })
                if (a != 1.0 || z0 != 0) parts.Add(Of("panel", "Glazed", Box(a, -0.0125, z0, b, 0.0125, z1)));
        var pieces = door ?? [Box(1.02, -0.001, 0.04, 1.98, 0.011, 2.28), Box(1.85, -0.02, 0.9, 1.9, 0.03, 1.6)];
        var all = pieces.SelectMany(m => m.V.Select(v => new Vec3(v.X + dx, v.Y, v.Z))).ToList();
        parts.Add(new CurtainPart("door", all, "Glass_Panel", Id: "door-1", Name: "Doors - Glass_Panel",
            Pieces: [.. pieces.Select(m => (IReadOnlyList<Vec3>)[.. m.V.Select(v => new Vec3(v.X + dx, v.Y, v.Z))])]));
        return parts;
    }

    [Fact]
    public void A_curtain_wall_with_a_frameless_glass_door_in_a_cell_says_the_door_with_its_cell_and_glass()
    {
        var (it, why) = BodyIntents.CurtainWall(GlassDoorWall());
        Assert.Null(why);
        var spec = it!["spec"]!;
        Assert.Equal("[1,2]", spec["u"]!["offsets"]!.ToJsonString());
        Assert.Equal(0.02, (double)spec["mullion"]!["engage"]!, 6);
        var door = Assert.Single(it["doors"]!.AsArray())!;
        Assert.Equal("door-1", (string?)door["id"]);
        Assert.Equal("Glass_Panel", (string?)door["typeName"]);
        Assert.Equal("panel:1:0", (string?)door["cell"]);
        Assert.True((bool)door["onSill"]!);
        // Its cell between the members' faces, its glass as thick as the file's, in it with no gap, 5 mm off the plane to the left (−y is Lapin's +Y).
        Assert.Equal(0.96, (double)door["width"]!, 6);
        Assert.Equal(2.24, (double)door["height"]!, 6);
        Assert.Equal(0.012, (double)door["glass"]!, 6);
        Assert.Equal(0, (double)door["gap"]!, 6);
        Assert.Equal(0, (double)door["floor"]!, 6);
        Assert.Equal(-0.005, (double)door["offset"]!, 6);
        // The handle near its end: hinged at its start.
        Assert.Equal("start", (string?)door["hinge"]);
        Assert.Equal("[\"glass\",\"hardware\"]", door["roles"]!.ToJsonString());
        // The handle near its start: hinged at its end.
        var other = BodyIntents.CurtainWall(GlassDoorWall(door: [Box(1.02, -0.001, 0.04, 1.98, 0.011, 2.28), Box(1.1, -0.02, 0.9, 1.15, 0.03, 1.6)])).Intent!;
        Assert.Equal("end", (string?)other["doors"]![0]!["hinge"]);
    }

    [Fact]
    public void A_curtain_wall_door_that_is_not_frameless_glass_or_does_not_fill_its_cell_says_why()
    {
        // Two solid leaves with no glass in them: neither frameless glass nor framed leaves round their glass (decision 1227).
        MeshBuilder[] framed = [Box(1.02, -0.022, 0.04, 1.499, 0.022, 2.28), Box(1.501, -0.022, 0.04, 1.98, 0.022, 2.28)];
        Assert.Equal("a curtain wall a door of which is neither frameless glass nor framed leaves with no frame (a later stage)",
            BodyIntents.CurtainWall(GlassDoorWall(door: framed)).Why);
        // A glass sheet too thick for toughened glass.
        Assert.Equal("a curtain wall a door of which is not one frameless glass leaf (framed leaves, a frame or two leaves: a later stage)",
            BodyIntents.CurtainWall(GlassDoorWall(door: [Box(1.02, -0.02, 0.04, 1.98, 0.02, 2.28)])).Why);
        // Down to the floor through the sill: not its cell.
        Assert.Equal("a curtain wall a door of which does not fill its cell between its members (a later stage)",
            BodyIntents.CurtainWall(GlassDoorWall(door: [Box(1.02, -0.001, 0, 1.98, 0.011, 2.28)])).Why);
        // A window in a cell, a door where a panel is: why not.
        var parts = TwoBays();
        parts.Add(new CurtainPart("window", Box(1.52, -0.05, 0.04, 2.96, 0.05, 2.66).V, "Window"));
        Assert.Equal("a curtain wall with a window in a cell (a later stage)", BodyIntents.CurtainWall(parts).Why);
        parts = TwoBays();
        parts.Add(new CurtainPart("door", Box(1.52, -0.006, 0.04, 2.96, 0.006, 2.66).V, "Glass"));
        Assert.Equal("a curtain wall whose cells are not each one panel (a later stage)", BodyIntents.CurtainWall(parts).Why);
    }

    /// <summary>
    /// A leaf's frame round its glass (decision 1227): a rectangle <paramref name="x0"/>..<paramref name="x1"/> by <paramref name="z0"/>..<paramref name="z1"/>
    /// with a hole <paramref name="inset"/> in from every side, from <paramref name="y0"/> to <paramref name="y1"/>; one closed solid, its faces outwards.
    /// </summary>
    internal static MeshBuilder Ring(double x0, double z0, double x1, double z1, double inset, double y0, double y1)
    {
        var m = new MeshBuilder();
        (double X, double Z)[] outer = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)];
        (double X, double Z)[] inner = [(x0 + inset, z0 + inset), (x1 - inset, z0 + inset), (x1 - inset, z1 - inset), (x0 + inset, z1 - inset)];
        foreach (var y in new[] { y0, y1 }) { foreach (var (x, z) in outer) m.Add(new Vec3(x, y, z)); foreach (var (x, z) in inner) m.Add(new Vec3(x, y, z)); }
        static int O0(int k) => k % 4;
        static int I0(int k) => 4 + k % 4;
        static int O1(int k) => 8 + k % 4;
        static int I1(int k) => 12 + k % 4;
        for (var k = 0; k < 4; k++)
        {
            m.T.Add((O0(k), O0(k + 1), I0(k + 1))); m.T.Add((O0(k), I0(k + 1), I0(k)));
            m.T.Add((O1(k), I1(k + 1), O1(k + 1))); m.T.Add((O1(k), I1(k), I1(k + 1)));
            m.T.Add((O0(k), O1(k + 1), O0(k + 1))); m.T.Add((O0(k), O1(k), O1(k + 1)));
            m.T.Add((I0(k), I0(k + 1), I1(k + 1))); m.T.Add((I0(k), I1(k + 1), I1(k)));
        }
        return m;
    }

    /// <summary>
    /// Decision 1227, a storefront as Revit's: three bays 1 m apart (lines at 0.02, 1, 2 and 2.98 m: members 40 × 100 mm, the panels' plane
    /// at y 0), a transom at 2.3 m over the middle bay only (in the outer bays the lower and upper panels meet at 2.3 m with no member), the
    /// top member of the last bay run over the end mullion to its grid line (2.98 m), the end mullion stopping under it at 2.66 m; in the
    /// middle bay's bottom cell a double door of framed leaves and no frame: two 44 mm leaves 2 mm apart, each a frame 60 mm wide round
    /// 20 mm glass, pull handles both faces.
    /// </summary>
    internal static List<(string Kind, string Type, MeshBuilder[] Meshes)> StorefrontMeshes(double dx = 0, IReadOnlyList<MeshBuilder>? door = null)
    {
        var o = new List<(string, string, MeshBuilder[])>();
        void Add(string kind, string type, params MeshBuilder[] ms) => o.Add((kind, type, [.. ms.Select(m => Shift(m, dx))]));
        Add("member", "40 x 100", Box(0, -0.08, 0, 0.04, 0.02, 2.7));
        foreach (var u in new[] { 0.98, 1.98 }) Add("member", "40 x 100", Box(u, -0.08, 0, u + 0.04, 0.02, 2.7));
        Add("member", "40 x 100", Box(2.96, -0.08, 0, 3.0, 0.02, 2.66));
        foreach (var (a, b) in new[] { (0.04, 0.98), (1.02, 1.98), (2.02, 2.96) }) Add("member", "40 x 100", Box(a, -0.08, 0, b, 0.02, 0.04));
        foreach (var (a, b) in new[] { (0.04, 0.98), (1.02, 1.98), (2.02, 2.98) }) Add("member", "40 x 100", Box(a, -0.08, 2.66, b, 0.02, 2.7));
        Add("member", "40 x 100", Box(1.02, -0.08, 2.28, 1.98, 0.02, 2.32));
        foreach (var (a, b) in new[] { (0.04, 0.98), (2.02, 2.96) })
            foreach (var (z0, z1) in new[] { (0.04, 2.3), (2.3, 2.66) }) Add("panel", "Glazed", Box(a, -0.0125, z0, b, 0.0125, z1));
        Add("panel", "Glazed", Box(1.02, -0.0125, 2.32, 1.98, 0.0125, 2.66));
        Add("door", "Glass_Dbl_Door", [.. door ?? [
            Ring(1.02, 0.04, 1.499, 2.28, 0.06, -0.022, 0.022), Ring(1.501, 0.04, 1.98, 2.28, 0.06, -0.022, 0.022),
            Box(1.08, -0.01, 0.1, 1.439, 0.01, 2.22), Box(1.561, -0.01, 0.1, 1.92, 0.01, 2.22),
            Box(1.46, -0.06, 0.9, 1.48, -0.022, 1.1), Box(1.522, -0.06, 0.9, 1.542, -0.022, 1.1), Box(1.46, 0.022, 0.9, 1.48, 0.06, 1.1), Box(1.522, 0.022, 0.9, 1.542, 0.06, 1.1)]]);
        return o;
    }

    static MeshBuilder Shift(MeshBuilder m, double dx)
    {
        var o = new MeshBuilder();
        foreach (var v in m.V) o.Add(new Vec3(v.X + dx, v.Y, v.Z));
        o.T.AddRange(m.T);
        return o;
    }

    internal static List<CurtainPart> StorefrontWall(double dx = 0, IReadOnlyList<MeshBuilder>? door = null) =>
        [.. StorefrontMeshes(dx, door).Select(p => p.Kind == "door"
            ? new CurtainPart("door", [.. p.Meshes.SelectMany(m => m.V)], p.Type, Id: "door-2", Name: "Doors - Glass_Dbl_Door", Pieces: [.. p.Meshes.Select(m => (IReadOnlyList<Vec3>)m.V)])
            : new CurtainPart(p.Kind, p.Meshes[0].V, p.Type))];

    [Fact]
    public void A_storefront_says_its_segments_with_no_member_its_joined_corner_and_its_door_of_framed_leaves()
    {
        var (it, why) = BodyIntents.CurtainWall(StorefrontWall());
        Assert.Null(why);
        var spec = it!["spec"]!;
        Assert.Equal("[1,2]", spec["u"]!["offsets"]!.ToJsonString());
        Assert.Equal("[2.3]", spec["v"]!["offsets"]!.ToJsonString());
        // The wall from 0 to 3 m, 2.7 m high; the outer bays' transom segments left out, the end's top corner joined over the mullion.
        Assert.Equal("[0,0]", it["start"]!.ToJsonString());
        Assert.Equal("[3,0]", it["end"]!.ToJsonString());
        Assert.Equal(2.7, (double)it["height"]!, 6);
        Assert.Equal("{\"open\":[\"transom:0:1\",\"transom:2:1\"],\"corners\":[\"endTop\"]}", it["grid"]!.ToJsonString());
        // The door: its cell between the members' faces (0.96 × 2.24 m), two leaves 44 mm thick, glass 20 mm set 60 mm in all round, 2 mm
        // between the leaves, the cell parted at their middle (0.48 m each side), on the panels' plane, no gaps to the cell.
        var door = Assert.Single(it["doors"]!.AsArray())!;
        Assert.Equal("framed", (string?)door["kind"]);
        Assert.Equal("panel:1:0", (string?)door["cell"]);
        Assert.True((bool)door["onSill"]!);
        Assert.Equal(2, (int)door["leaves"]!);
        Assert.Equal(0.96, (double)door["width"]!, 6);
        Assert.Equal(2.24, (double)door["height"]!, 6);
        Assert.Equal(0.044, (double)door["leaf"]!, 6);
        Assert.Equal(0.02, (double)door["glass"]!, 6);
        Assert.Equal(0.06, (double)door["stile"]!, 6);
        Assert.Equal(0.06, (double)door["glassBottom"]!, 6);
        Assert.Equal(0.06, (double)door["glassTop"]!, 6);
        Assert.Equal(0.002, (double)door["gap"]!, 6);
        Assert.Equal("[0.48,0.48]", door["columns"]!.ToJsonString());
        Assert.Equal(0, (double)door["side"]!, 6);
        Assert.Equal(0, (double)door["head"]!, 6);
        Assert.Equal(0, (double)door["rise"]!, 6);
        Assert.Equal(0, (double)door["offset"]!, 6);
        Assert.Null(door["hinge"]);
        Assert.Equal("[\"leaf\",\"leaf\",\"glass\",\"glass\",\"hardware\",\"hardware\",\"hardware\",\"hardware\"]", door["roles"]!.ToJsonString());
    }

    [Fact]
    public void A_storefront_whose_corner_or_leaves_are_otherwise_says_why()
    {
        // The end mullion stopping short of the top with no member over it: not a joined corner.
        var parts = StorefrontWall();
        parts.RemoveAll(p => p.Kind == "member" && p.Vertices.Max(v => v.X) > 2.979 && p.Vertices.Min(v => v.Z) > 2.6 && p.Vertices.Max(v => v.X) < 2.981);
        parts.Add(new CurtainPart("member", Box(2.02, -0.08, 2.66, 2.96, 0.02, 2.7).V, "40 x 100"));
        Assert.Equal("a curtain wall a vertical grid line of which does not run its whole height (a later stage)", BodyIntents.CurtainWall(parts).Why);
        // A transom over half a bay only (in each outer bay, so the wall's axis stays where it is): neither a member nor a segment left out.
        parts = StorefrontWall();
        parts.Add(new CurtainPart("member", Box(0.04, -0.08, 2.28, 0.5, 0.02, 2.32).V, "40 x 100"));
        parts.Add(new CurtainPart("member", Box(2.5, -0.08, 2.28, 2.96, 0.02, 2.32).V, "40 x 100"));
        Assert.Equal("a curtain wall a horizontal grid line of which does not run its whole length (a later stage)", BodyIntents.CurtainWall(parts).Why);
        // Leaves of two panes each, and leaves whose glass is off their middle.
        MeshBuilder[] twoPanes = [Ring(1.02, 0.04, 1.499, 2.28, 0.06, -0.022, 0.022), Ring(1.501, 0.04, 1.98, 2.28, 0.06, -0.022, 0.022),
            Box(1.08, -0.01, 0.1, 1.439, 0.01, 1.1), Box(1.08, -0.01, 1.2, 1.439, 0.01, 2.22), Box(1.561, -0.01, 0.1, 1.92, 0.01, 2.22)];
        Assert.Equal("a curtain wall a door of which has a leaf of more than one pane or none (a later stage)", BodyIntents.CurtainWall(StorefrontWall(door: twoPanes)).Why);
        MeshBuilder[] offMiddle = [Ring(1.02, 0.04, 1.499, 2.28, 0.06, -0.022, 0.022), Ring(1.501, 0.04, 1.98, 2.28, 0.06, -0.022, 0.022),
            Box(1.08, 0, 0.1, 1.439, 0.02, 2.22), Box(1.561, 0, 0.1, 1.92, 0.02, 2.22)];
        Assert.Equal("a curtain wall a door of which has its glass otherwise than on its leaves' middle (a later stage)", BodyIntents.CurtainWall(StorefrontWall(door: offMiddle)).Why);
    }

    [Fact]
    public void A_flat_roof_is_said_with_its_layers_bottom_up()
    {
        var (it, _) = BodyIntents.Roof(Box(0, 0, 2.2, 6, 4, 2.5), [("Timber joists", 0.2), ("Insulation", 0.08), ("Asphalt", 0.02)]);
        Assert.Equal("flat", (string?)it!["shape"]);
        Assert.Equal(2.2, (double)it["z"]!, 6);
        Assert.Equal(["Timber joists", "Insulation", "Asphalt"], it["layers"]!.AsArray().Select(l => (string?)l!["material"]));
        Assert.Equal(24, Math.Abs(Polygon2.SignedArea([.. it["contour"]!.AsArray().Select(p => new Vec2((double)p![0]!, (double)p[1]!))])), 6);
        Assert.Equal("a flat roof whose layers are not given (Lapin's is a deck under a covering)", BodyIntents.Roof(Box(0, 0, 2.2, 6, 4, 2.5), null).Why);
    }

    [Fact]
    public void A_gable_roof_is_said_by_its_contour_and_planes()
    {
        // Pitch 40° both ways over 6 m, 0.2 thick square to the slope, plumb fascias, swept 10 m along x.
        double k = Math.Tan(40 * Math.PI / 180), t = 0.2 / Math.Cos(40 * Math.PI / 180);
        var ring = new (double, double, double)[] { (0, 3, 3 + 3 * k), (0, 6, 3), (0, 6, 3 + t), (0, 3, 3 + t + 3 * k), (0, 0, 3 + t), (0, 0, 3) };
        var (it, _) = BodyIntents.Roof(Prism(ring, (10, 0, 0)), null);
        Assert.Equal("roof", (string?)it!["kind"]);
        Assert.Null(it["shape"]);
        Assert.Equal(3, (double)it["z"]!, 6);
        var edges = it["edges"]!.AsArray().Select(e => ((string?)e!["kind"], Lapin.Model.Json.Number(e["pitch"]) ?? 0)).ToList();
        Assert.Equal(2, edges.Count(e => e.Item1 == "eave" && Math.Abs(e.Item2 - 40) < 1e-6));
        Assert.Equal(2, edges.Count(e => e.Item1 == "gable"));
        Assert.Equal(0.2, (double)it["layers"]![0]!["thickness"]!, 6);
    }

    /// <summary>A railing of two end posts, three between, a top rail and two thin rails under it, one mesh as rvt-ifc writes it.</summary>
    internal static MeshBuilder Railing(double rise, double dx = 0, double dy = 0)
    {
        var m = new MeshBuilder();
        void Bar(double x0, double y0, double z0, double x1, double y1, double z1, double dz = 0)
        {
            var o = m.V.Count;
            foreach (var (px, pz) in new[] { (x0, z0), (x1, z0 + dz), (x1, z1 + dz), (x0, z1) })
            {
                m.Add(new Vec3(px + dx, y0 + dy, pz));
                m.Add(new Vec3(px + dx, y1 + dy, pz));
            }
            int[][] quads = [[0, 2, 4, 6], [1, 7, 5, 3], [0, 1, 3, 2], [2, 3, 5, 4], [4, 5, 7, 6], [6, 7, 1, 0]];
            foreach (var q in quads) { m.T.Add((o + q[0], o + q[1], o + q[2])); m.T.Add((o + q[0], o + q[2], o + q[3])); }
        }
        var len = 6.0;
        double Z(double u) => u / len * rise;
        foreach (var u in new[] { 0.0, 6.0 }) Bar(u - 0.0125, -0.0125, Z(u), u + 0.0125, 0.0125, Z(u) + 1.0);
        foreach (var u in new[] { 1.5, 3.0, 4.5 }) Bar(u - 0.0125, -0.0125, Z(u) + 0.25, u + 0.0125, 0.0125, Z(u) + 1.0);
        Bar(0, -0.025, 1.0, len, 0.025, 1.05, rise);
        foreach (var h in new[] { 0.4, 0.7 }) Bar(0, -0.002, h - 0.002, len, 0.002, h + 0.002, rise);
        return m;
    }

    [Fact]
    public void A_level_railing_is_said_by_its_parts_and_one_along_a_stair_says_why_not()
    {
        var (it, _) = BodyIntents.Railing([Railing(0)]);
        Assert.Equal("railing", (string?)it!["kind"]);
        Assert.Single(it["parts"]!["middle"]!.AsArray());
        Assert.NotNull(it["parts"]!["top"]);
        Assert.NotNull(it["parts"]!["bottom"]);
        Assert.Equal(1.5, (double)it["parts"]!["balusters"]!["spacing"]!, 6);
        Assert.Equal("a railing that rises along a stair or ramp (a later stage)", BodyIntents.Railing([Railing(1.0)]).Why);
    }

    /// <summary>A straight monolithic run: <paramref name="risers"/> steps of 0.175 × 0.28 on a waist, 1.2 wide, its side profile swept across.</summary>
    internal static MeshBuilder Run(int risers = 8, double rise = 0.175, double going = 0.28, double width = 1.2, double waist = 0.15, double x0 = 0, double y0 = 0, double z0 = 0)
    {
        // The profile in (u, z): up the steps, then down the soffit parallel to the pitch, the bottom cut level at the foot.
        var pitch = Math.Atan2(rise, going);
        var vw = waist / Math.Cos(pitch);
        var ring = new List<(double U, double Z)> { (0, 0) };
        for (var i = 0; i < risers; i++) { ring.Add((i * going, (i + 1) * rise)); ring.Add(((i + 1) * going, (i + 1) * rise)); }
        var endU = risers * going;
        // The soffit: under the steps' inner corners by vw, from the run's end back to where it meets the floor.
        var zEnd = risers * rise - vw;
        ring.Add((endU, zEnd));
        var uFoot = endU - zEnd / Math.Tan(pitch);
        ring.Add((uFoot, 0));
        // Swept across along y; the profile's points in the xz-plane, counter-clockwise when seen from −y.
        var pts = ring.Select(p => (x0 + p.U, y0, z0 + p.Z)).ToList();
        return Extrude(pts, (0, width, 0));
    }

    /// <summary>A planar ring swept by a vector (any ring, triangulated in its plane).</summary>
    static MeshBuilder Extrude(IReadOnlyList<(double X, double Y, double Z)> ring, (double X, double Y, double Z) sweep)
    {
        var m = new MeshBuilder();
        var n = ring.Count;
        foreach (var p in ring) m.Add(new Vec3(p.X, p.Y, p.Z));
        foreach (var p in ring) m.Add(new Vec3(p.X + sweep.X, p.Y + sweep.Y, p.Z + sweep.Z));
        m.Polygon([.. Enumerable.Range(0, n).Reverse()], []);
        m.Polygon([.. Enumerable.Range(n, n)], []);
        for (var i = 0; i < n; i++) { var j = (i + 1) % n; m.T.Add((i, j, n + j)); m.T.Add((i, n + j, n + i)); }
        return m;
    }

    [Fact]
    public void A_monolithic_run_is_said_by_its_risers_going_and_waist()
    {
        var (it, why) = BodyIntents.Stair(Run());
        Assert.Null(why);
        Assert.Equal("stair", (string?)it!["kind"]);
        Assert.Equal(8, (int)it["risers"]!);
        Assert.Equal(0.28, (double)it["tread"]!, 6);
        Assert.Equal(1.2, (double)it["width"]!, 6);
        Assert.Equal(1.4, (double)it["height"]!, 6);
        Assert.Equal(0.15, (double)it["waist"]!, 4);
        Assert.Equal(0, (double)it["rotation"]!, 6);
        Assert.Equal("[0,0.6]", it["at"]!.ToJsonString());
    }

    [Fact]
    public void A_mesh_is_read_as_its_separate_pieces()
    {
        Assert.Equal(8, BodyIntents.Pieces(Railing(0)).Count());
        var two = BodyIntents.Merged([Box(0, 0, 0, 1, 1, 1), Box(2, 0, 0, 3, 1, 1)]);
        Assert.Equal(2, BodyIntents.Pieces(two).Count());
    }
}
