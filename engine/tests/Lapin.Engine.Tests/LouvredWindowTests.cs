using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Louvred (jalousie) windows (forum topic 408, decisions 1566 and 1569): a pane of a window's grid filled by a bank of horizontal
/// blades turning together between two carriers. The blades' count follows their width and overlap (or a count of their own), each
/// turns about its pivot, closed they lap as shingles; the body, the plan, the elevation's jalousie lines, the section's true blades,
/// the quantities (blades, their area, the free ventilation area), the schedule's words and IFC (OTHEROPERATION with Lapin's terms) all
/// come from the one layout.
/// </summary>
public class LouvredWindowTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-louvre").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static (Fixture F, string Wall, string Window, string Type) Placed(JoinerySpec spec)
    {
        var f = new Fixture();
        var type = f.Type("Block 200", ("Plaster", 0.015, false), ("Block", 0.2, true), ("Render", 0.02, false));
        var wall = f.Wall(0, 0, 6, 0, type);
        var typeId = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3, ["typeId"] = typeId })!["id"]!;
        return (f, wall, window, typeId);
    }

    static JoineryPanel Bank(JoinerySpec s) => Joinery.Normalised(s).Single(p => LouvreBanks.Is(p.Operation));

    [Fact]
    public void The_blades_are_counted_from_their_width_and_overlap_or_given()
    {
        var s = JoinerySpecs.LouvreWindow;
        Assert.Null(Joinery.Problem(s));
        Assert.Equal("window", Joinery.KindOf(s));
        // 600 × 1200 in a 50 mm aluminium frame: a bank 500 × 1100; blades 152 lapping 12, a pitch of 140: 7 blades over 992 mm, 108 left.
        var b = LouvreBanks.Layout(s, Bank(s));
        Assert.Equal(1.1, b.Cell.Z1 - b.Cell.Z0, 9);
        Assert.Equal(0.14, b.Pitch, 9);
        Assert.Equal(0.012, b.Overlap, 9);
        Assert.Equal(7, b.Count);
        Assert.Equal(0.5 - 2 * 0.025, b.Length, 9);
        // Centred in the bank: as much left under the lowest blade as over the highest.
        var bottom = b.First - b.Width / 2 - b.Cell.Z0;
        var top = b.Cell.Z1 - (b.First + 6 * b.Pitch + b.Width / 2);
        Assert.Equal(0.054, bottom, 9);
        Assert.Equal(bottom, top, 9);
        // A count of its own: the blades spread over the bank, the overlap what follows.
        var ten = LouvreBanks.Layout(s with { Louvre = new JoineryLouvre(Count: 10) }, Bank(s));
        Assert.Equal(10, ten.Count);
        Assert.Equal((1.1 - 0.152) / 9, ten.Pitch, 9);
        Assert.Equal(0.152 - (1.1 - 0.152) / 9, ten.Overlap, 9);
        // Wider blades, fewer of them; a bank lower than a blade, or too many blades, cannot be built.
        Assert.Equal(6, LouvreBanks.Layout(s with { Louvre = new JoineryLouvre(Width: 0.2, Overlap: 0.02) }, Bank(s)).Count);
        Assert.NotNull(Joinery.Problem(s with { Louvre = new JoineryLouvre(Count: 400) }));
        Assert.NotNull(Joinery.Problem(s with { Height = 0.2 }));
        Assert.NotNull(Joinery.Problem(s with { Louvre = new JoineryLouvre(Blade: "paper") }));
        Assert.NotNull(Joinery.Problem(s with { Louvre = new JoineryLouvre(Angle: 89, MaxAngle: 85) }));
        // A blade longer than glass is usually made: a warning, never a refusal.
        var wide = s with { Width = 1.4 };
        Assert.Null(Joinery.Problem(wide));
        Assert.NotNull(LouvreBanks.Warning(wide));
        Assert.Null(LouvreBanks.Warning(s));
    }

    [Fact]
    public void Each_blade_turns_about_its_pivot_and_closed_they_lap_as_shingles()
    {
        var s = JoinerySpecs.LouvreWindow;
        var p = Bank(s);
        // At 60°: the blade's upper edge in, its lower edge out, each the half width from the pivot, turned 60° from upright.
        var open = LouvreBanks.Layout(s, p, 60);
        Assert.Equal(Math.PI / 3, open.Tilt, 9);
        var sec = open.Section();
        var upperMid = new Vec2((sec[1].X + sec[2].X) / 2, (sec[1].Y + sec[2].Y) / 2);
        Assert.Equal(0.076 * Math.Cos(Math.PI / 3), upperMid.X, 9);
        Assert.Equal(-0.076 * Math.Sin(Math.PI / 3), upperMid.Y, 9);
        var boxes = Joinery.Boxes(s with { Louvre = new JoineryLouvre(Angle: 60) }).Where(x => x.Role == "blade").ToList();
        Assert.Equal(7, boxes.Count);
        Assert.All(boxes, x =>
        {
            Assert.NotNull(x.Member);
            Assert.Equal(open.Y, (x.Min.Y + x.Max.Y) / 2, 9);
            Assert.Equal(2 * open.Half.Up, x.Max.Z - x.Min.Z, 9);
        });
        // Closed (0°): the blades rest at the least tilt their thickness lets them lap at, 12 mm over each other, never through.
        var closed = LouvreBanks.Layout(s, p);
        Assert.Equal(Math.Asin(0.006 / 0.14), closed.Tilt, 9);
        Assert.Equal(0.006, closed.Pitch * Math.Sin(closed.Tilt), 9);
        Assert.Equal(0, closed.Gap, 9);
        Assert.True(2 * closed.Half.Up - closed.Pitch > 0.011, "neighbouring blades overlap when closed");
        // Opening further narrows the bank's lines in elevation: more light between the blades.
        Assert.True(open.Half.Up < closed.Half.Up);
    }

    [Fact]
    public void A_placed_window_has_closed_blades_and_carriers_in_its_materials()
    {
        var spec = JoinerySpecs.AluminiumLouvreWindow;
        var (f, wall, window, _) = Placed(spec);
        var parts = f.Session.Geometry(window)!.Parts;
        var blade = Assert.Single(parts, x => x.Key == "blade");
        Assert.Contains(parts, x => x.Key == "carrier");
        Assert.DoesNotContain(parts, x => x.Key == "sash");
        foreach (var x in parts.Concat(f.Session.Geometry(wall)!.Parts))
            Assert.True(Topology.IsManifold(x.Solid), $"{x.Key ?? x.Name}: {string.Join("; ", Topology.Validate(x.Solid).Select(d => d.Message))}");
        // Every blade's true section along its length: 152 × 12 mm, 800 mm long (900 less the 50 mm frame and 25 mm carriers each side).
        var b = LouvreBanks.Layout(spec, Bank(spec));
        Assert.Equal(b.Count * 0.152 * 0.012 * 0.75, Measure.Volume(blade.Solid), 6);
        // Aluminium blades have a material of their own; glass ones are the type's glass.
        Assert.Equal("Aluminium louvre blade", f.Model.Get(blade.Material!)!.Name);
        var (g, _, glass, _) = Placed(JoinerySpecs.LouvreWindow);
        var gb = g.Session.Geometry(glass)!.Parts.Single(x => x.Key == "blade");
        Assert.Equal("Glass", g.Model.Get(gb.Material!)!.Name);
    }

    [Fact]
    public void Plans_elevations_and_sections_draw_the_bank()
    {
        var s = JoinerySpecs.LouvreWindow with { Louvre = new JoineryLouvre(Angle: 45) };
        var b = LouvreBanks.Layout(s, Bank(s));
        // The plan at a blade's pivot (LOD 300): that blade cut through its true section, thin for glass; no swing.
        var z = b.First + 3 * b.Pitch;
        var fine = JoinerySymbols.Plan(s, z);
        var cut = Assert.Single(fine, x => x.Closed && Math.Abs(x.Pts.Min(q => q.X) - b.X0) < 1e-9 && Math.Abs(x.Pts.Max(q => q.X) - b.X1) < 1e-9);
        Assert.Equal("thin", cut.Weight);
        Assert.Equal(0.006 / Math.Cos(Math.PI / 4), cut.Pts.Max(q => q.Y) - cut.Pts.Min(q => q.Y), 9);
        // LOD 200: the front and back of the blades' sweep.
        var medium = JoinerySymbols.Plan(s, z, level: PlanDetail.Medium);
        Assert.Equal(2, medium.Count(x => !x.Closed && x.Pts.Count == 2 && Math.Abs(x.Pts[0].X - b.X0) < 1e-9 && Math.Abs(x.Pts[1].X - b.X1) < 1e-9));
        // Elevation: the carriers, a line at each blade's lower edge and one over the top blade; no triangle, no sash outline.
        var elevation = JoinerySymbols.Elevation(s);
        var lines = elevation.Where(x => !x.Closed && x.Pts.Count == 2 && Math.Abs(x.Pts[0].Y - x.Pts[1].Y) < 1e-12 && Math.Abs(x.Pts[0].X - b.X0) < 1e-9).ToList();
        Assert.Equal(b.Count + 1, lines.Count);
        Assert.Equal(2, elevation.Count(x => !x.Closed && x.Pts.Count == 2 && Math.Abs(x.Pts[0].X - x.Pts[1].X) < 1e-12));
        Assert.DoesNotContain(elevation, x => x.Pts.Count == 3);
        // With hardware: the lever on its carrier.
        Assert.True(JoinerySymbols.Elevation(s, hardware: true).Count(x => x.Closed && x.Weight == "outline") >= 2);
        // Section: each blade cut with its true section (four corners, turned 45°), the carriers seen beyond.
        var section = JoinerySymbols.Section(s, 0);
        var blades = section.Where(x => x.Closed && x.Pts.Count == 4 && Math.Abs(x.Pts[0].X - x.Pts[1].X) > 1e-6 && Math.Abs(x.Pts[0].Y - x.Pts[1].Y) > 1e-6).ToList();
        Assert.Equal(b.Count, blades.Count);
    }

    [Fact]
    public void Quantities_count_the_blades_and_the_free_ventilation_area()
    {
        var s = JoinerySpecs.LouvreWindow;
        var q = LouvreBanks.Quantities(s).ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(7, q["BladeCount"]);
        Assert.Equal(0.45, q["BladeLength"], 9);
        Assert.Equal(7 * 0.45, q["BladeLengthTotal"], 9);
        Assert.Equal(7 * 0.45 * 0.152, q["BladeArea"], 9);
        // At 85°: six gaps between seven blades, each 140 · sin 85° less the 6 mm glass, 450 mm long; closed, none.
        Assert.Equal(0.45 * 6 * (0.14 * Math.Sin(85 * Math.PI / 180) - 0.006), q["FreeArea"], 9);
        Assert.Equal(0, q["FreeAreaShown"], 9);

        var (f, _, window, _) = Placed(s);
        var set = f.Session.Quantities(window).Single(x => x.Name == "Lapin_Louvre");
        Assert.Equal(7, set.Quantities.Single(x => x.Name == "BladeCount").Value);
    }

    [Fact]
    public void The_schedule_and_the_classification_name_it()
    {
        var s = JoinerySpecs.LouvreWindow;
        Assert.Equal("louvre", ScheduleLayout.OperationText(s));
        Assert.Equal("7 blades, glass, 152 mm, up to 85°", ScheduleLayout.HangingText(s));
        Assert.Equal("lamele mobile", ScheduleLayout.OperationText(s, "ro"));
        Assert.Equal("7 lamele, sticlă, 152 mm, până la 85°", ScheduleLayout.HangingText(s, "ro"));
        // A bank under a fixed light is a louvre window (W-73); a type classified W-73 with casements is told it does not match.
        var light = s with { Height = 1.8, Rows = [2, 1], Panels = [new(0, 0, "louvre"), new(0, 1, "fixed")] };
        Assert.Null(Joinery.Problem(light));
        Assert.Equal("fixed + louvre", ScheduleLayout.OperationText(light).Split(" + ").Order().Aggregate((a, b) => a + " + " + b));
        Assert.Equal(new JoineryClass("window", "specialty", "W-73"), JoineryTaxonomy.Derive(light));
        var said = JoinerySpec.DefaultWindow() with { Classification = new JoineryClass("window", "specialty", "W-73") };
        Assert.NotNull(JoineryTaxonomy.Mismatch(said));
        Assert.Null(JoineryTaxonomy.Mismatch(s with { Classification = new JoineryClass("window", "specialty", "W-73") }));
    }

    [Fact]
    public void Ifc_says_other_operation_with_lapins_terms_and_reads_them_back()
    {
        var s = JoinerySpecs.AluminiumLouvreWindow;
        var t = JoineryIfc.Of(s);
        Assert.Equal("SINGLE_PANEL", t.Operation);
        Assert.Equal("OTHEROPERATION", Assert.Single(t.Panels).Operation);
        var props = t.Properties!.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal("LOUVRE", props["PanelOperations"]);
        Assert.Equal("aluminium", props["LouvreBlade"]);
        Assert.Equal("0.152", props["LouvreBladeWidth"]);
        Assert.Equal("0.14", props["LouvrePitch"]);
        Assert.Equal("45", props["LouvreAngle"]);
        Assert.Equal("left", props["LouvreOperator"]);
        Assert.Equal("right", JoineryIfc.Of(s, mirrored: true).Properties!.Single(x => x.Name == "LouvreOperator").Value);
        Assert.DoesNotContain(t.Properties!, x => x.Name.StartsWith("Pset_", StringComparison.Ordinal));
        // Lapin's term read back on a panel, the settings from the set.
        var back = JoineryIfc.FromIfc(JoinerySpec.DefaultWindow() with { Width = 0.9, Height = 1.2 }, "SINGLE_PANEL", null, [new IfcJoineryPanel("LOUVRE", "MIDDLE")])!;
        Assert.Equal("louvre", Assert.Single(Joinery.Normalised(back)).Operation);
        var settings = LouvreBanks.FromProperties(n => props.GetValueOrDefault(n))!;
        Assert.Equal(s.Louvre! with { Thickness = 0.012 }, settings);
        Assert.Equal("louvre-fixed", LouvreBanks.FromTerm("louvre_fixed"));
    }

    [Fact]
    public void An_ifc_file_carries_the_blades_and_lapin_reads_its_own_back()
    {
        var (f, _, window, typeId) = Placed(JoinerySpecs.AluminiumLouvreWindow);
        var path = Path.Combine(_dir, "louvre.ifc");
        IfcExport.Write(f.Session, path);
        var text = File.ReadAllText(path);
        Assert.Contains(".OTHEROPERATION.", text);
        Assert.Contains("'LouvreBlade'", text);
        Assert.Contains("IFCMATERIALCONSTITUENT('Blade',$,", text);
        Assert.Contains("'Lapin_Louvre'", text);

        var g = new Fixture();
        IfcImport.Run(g.Session, path, null, out _);
        var type = Assert.Single(g.Session.Model.OfClass(IfcClass.WindowType));
        var spec = JoinerySpec.From(type.Attrs["spec"])!;
        Assert.Equal("louvre", Assert.Single(Joinery.Normalised(spec)).Operation);
        Assert.Equal(JoinerySpecs.AluminiumLouvreWindow.Louvre, spec.Louvre);

        // GlobalIds stay: the window and its type keep theirs when the blades are turned and the body rebuilt.
        var before = f.Model.Get(window)!.Id;
        f.Run("architecture.updateJoineryType", new JsonObject { ["id"] = typeId, ["spec"] = (JoinerySpec.From(f.Model.Get(typeId)!.Attrs["spec"])! with { Louvre = new JoineryLouvre(Blade: "aluminium", Angle: 80) }).ToJson() });
        Assert.NotNull(f.Model.Get(before));
        IfcExport.Write(f.Session, Path.Combine(_dir, "louvre2.ifc"));
        var again = File.ReadAllText(Path.Combine(_dir, "louvre2.ifc"));
        var gid = System.Text.RegularExpressions.Regex.Match(text, @"IFCWINDOW\('([^']+)'").Groups[1].Value;
        Assert.Contains($"IFCWINDOW('{gid}'", again);
    }

    [Fact]
    public void A_curtain_wall_type_s_plain_mullions_turn_into_fins_at_an_angle()
    {
        // Leo9idas's façade of turned fins (forum topic 408, S5): a plain mullion 50 × 200 turned 30° on every grid line of the type.
        var f = new Fixture(new ArchitectureModule(), new Lapin.Drafting.DraftingModule());
        var d = CurtainSpec.Default;
        var spec = d with { Mullion = new CurtainSection(0.05, 0.2, null, new MemberPlace(Rotate: 30)) };
        var type = (string)f.Run("architecture.createCurtainWallType", new JsonObject { ["name"] = "Fins", ["spec"] = spec.ToJson() })!["id"]!;
        var id = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["height"] = 3 })!["id"]!;
        var fin = f.Session.Geometry(id)!.Parts.Single(p => p.Key == "mullion:1").Solid;
        var (a, b) = Measure.Bounds(fin)!.Value;
        var r = Math.PI / 6;
        Assert.Equal(0.05 * Math.Cos(r) + 0.2 * Math.Sin(r), b.X - a.X, 6);
        Assert.Equal(0.05 * Math.Sin(r) + 0.2 * Math.Cos(r), b.Y - a.Y, 6);
        Assert.Equal(0.05 * 0.2 * 3, Measure.Volume(fin), 6);
    }

    [Fact]
    public void The_presets_are_offered_and_existing_windows_are_unchanged()
    {
        var f = new Fixture();
        var catalog = (JsonObject)f.Session.Catalog.Catalogs["architecture.joinery"]!;
        foreach (var key in new[] { "louvre-window", "louvre-window-aluminium" })
        {
            var spec = JoinerySpec.From(catalog["doorPresets"]![key])!;
            Assert.Null(Joinery.Problem(spec));
            Assert.True(LouvreBanks.Of(spec));
        }
        Assert.Contains("louvre", catalog["windowOperations"]!.AsArray().Select(x => (string)x!));
        Assert.True((bool)catalog["louvre"]!["indicative"]!);
        // A window without a bank: no blades, no carriers, no Louvre in its JSON.
        var plain = JoinerySpec.DefaultWindow();
        Assert.DoesNotContain(Joinery.Boxes(plain), b => b.Role is "blade" or "carrier");
        Assert.Null(plain.ToJson()["louvre"]);
        Assert.Null(JoineryIfc.Of(plain).Properties?.FirstOrDefault(x => x.Name.StartsWith("Louvre", StringComparison.Ordinal)).Name);
        // The configurator's preview reads the bank out.
        var preview = f.Session.Query("architecture.joineryPreview", new JsonObject { ["spec"] = JoinerySpecs.LouvreWindow.ToJson() }) as JsonObject;
        Assert.Equal(7, (int)preview!["louvre"]!["banks"]![0]!["blades"]!);
    }
}
