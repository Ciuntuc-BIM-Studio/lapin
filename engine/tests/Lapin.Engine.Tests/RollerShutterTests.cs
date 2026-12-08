using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Roller shutters (forum topic 388, GitHub #38, decision 1199): a sunshade kind fitted to a door or window. A monoblock box sits
/// over the window in the wall's thickness, its opening grown by the box's height and the lintel over the box, the window where it
/// stood; a front box stands on the facade over the opening, a box in the reveal at the opening's top. The curtain runs in its
/// guide rails down to its bottom slat as far as it is lowered, by its type or by itself. Quantities (box, curtain, rails), the
/// roller shutter schedule, the window's field, IFC (IfcShadingDevice SHUTTER over its parts, the box's U-value) and the venetian
/// blind closing fully and set into the reveal.
/// </summary>
public sealed class RollerShutterTests
{
    static (Fixture F, string Wall, string Window) Setup()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        return (f, wall, window);
    }

    static string On(Fixture f, string window, JsonObject what) { what["hostId"] = window; return (string)f.Run("architecture.addSunshade", what)!["id"]!; }

    static string Shutter(Fixture f, string window, JsonObject? spec = null)
    {
        var type = (string)f.Run("architecture.createSunshadeType", new JsonObject { ["kind"] = "shutter", ["spec"] = spec ?? new JsonObject() })!["id"]!;
        return On(f, window, new JsonObject { ["typeId"] = type });
    }

    static (Vec3 Min, Vec3 Max)? Part(Fixture f, string id, string key) =>
        f.Session.Geometry(id)!.Parts.FirstOrDefault(p => p.Key == key) is { } p ? Measure.Bounds(p.Solid)!.Value : null;

    static double LintelBottom(Fixture f, string wall) =>
        f.Session.Geometry(wall)!.Parts.Where(p => p.Key!.StartsWith("lintel:", StringComparison.Ordinal)).Min(p => Measure.Bounds(p.Solid)!.Value.Min.Z);

    static Openings.Placed Placed(Fixture f, string window) => Openings.Place(f.Model, Openings.OpeningOf(f.Model, window)!);

    static void SetType(Fixture f, string shutter, JsonObject spec) =>
        f.Run("architecture.updateSunshadeType", new JsonObject { ["id"] = Sunshades.TypeOf(f.Model, f.Model.Get(shutter)!)!.Id, ["spec"] = spec });

    [Fact]
    public void A_monoblock_box_grows_the_opening_over_the_window_and_the_lintel_sits_over_it()
    {
        var (f, wall, window) = Setup();
        var spec = Openings.SpecOf(f.Model, window)!;
        var before = Placed(f, window);
        var lintel = LintelBottom(f, wall);
        var windowBounds = f.Bounds(window);
        var face = Walls.Section(f.Model, f.Model.Get(wall)!).Min(b => b.From);
        var inner = Walls.Section(f.Model, f.Model.Get(wall)!).Max(b => b.To);

        var shutter = Shutter(f, window);
        var e = f.Model.Get(shutter)!;
        Assert.Equal("SHUTTER", e.PredefinedType);
        Assert.Null(e.Str("objectType"));
        var s = Sunshades.SpecOf(f.Model, e);
        Assert.Equal("monoblock", s.Str("position"));
        var bh = s.Num("boxHeight");

        // The opening is the window plus the box; the window stands where it stood; the lintel goes up over the box.
        var after = Placed(f, window);
        Assert.Equal(before.Height + bh, after.Height, 6);
        Assert.Equal(before.FillSill, after.FillSill, 6);
        Assert.Equal(lintel + bh, LintelBottom(f, wall), 6);
        var wb = f.Bounds(window);
        Assert.Equal(windowBounds.Min.Z, wb.Min.Z, 6);
        Assert.Equal(windowBounds.Max.Z, wb.Max.Z, 6);

        // The box over the window, in the wall's thickness; the curtain and its rails in the reveal, between the jambs.
        var head = spec.SillHeight + spec.Height;
        var box = Part(f, shutter, "shutter:box")!.Value;
        Assert.Equal(head, box.Min.Z, 6);
        Assert.Equal(head + bh, box.Max.Z, 6);
        var all = f.Bounds(shutter);
        Assert.True(all.Min.Y > face - 1e-6 && all.Max.Y < inner + 1e-6, $"in the wall: {all.Min.Y}…{all.Max.Y} within {face}…{inner}");
        Assert.Equal(spec.Width, all.Max.X - all.Min.X, 6);
        Assert.Equal(spec.SillHeight, all.Min.Z, 6);
        Assert.NotNull(Part(f, shutter, "shutter:rails"));
        Assert.NotNull(Part(f, shutter, "shutter:bottom"));

        // Front: the box on the facade over the opening, which is the window's again.
        SetType(f, shutter, new JsonObject { ["position"] = "front" });
        Assert.Equal(before.Height, Placed(f, window).Height, 6);
        Assert.Equal(lintel, LintelBottom(f, wall), 6);
        box = Part(f, shutter, "shutter:box")!.Value;
        Assert.Equal(head, box.Min.Z, 6);
        Assert.True(box.Max.Y < face + 1e-6 && box.Min.Y < face - 0.05, "on the facade");
        // Past the jambs by its overhangs: the rails on the facade beside the opening.
        Assert.Equal(spec.Width + s.Num("overhangLeft") + s.Num("overhangRight"), f.Bounds(shutter).Max.X - f.Bounds(shutter).Min.X, 6);

        // In the reveal: the box at the opening's top, inside it; the opening the window's.
        SetType(f, shutter, new JsonObject { ["position"] = "reveal" });
        Assert.Equal(before.Height, Placed(f, window).Height, 6);
        box = Part(f, shutter, "shutter:box")!.Value;
        Assert.Equal(head, box.Max.Z, 6);
        Assert.Equal(head - bh, box.Min.Z, 6);
        Assert.True(box.Min.Y > face - 1e-6, "in the reveal");

        // Monoblock again, then deleted: the opening is the window's again (worked out, never stored).
        SetType(f, shutter, new JsonObject { ["position"] = "monoblock" });
        Assert.Equal(before.Height + bh, Placed(f, window).Height, 6);
        Assert.Null(f.Model.Get(Openings.OpeningOf(f.Model, window)!.Id)!.Attrs[Openings.HoleHeightKey]);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(shutter) });
        Assert.Equal(before.Height, Placed(f, window).Height, 6);
        Assert.Equal(lintel, LintelBottom(f, wall), 6);
    }

    [Fact]
    public void A_box_that_does_not_fit_under_the_wall_top_is_refused()
    {
        var (f, wall, window) = Setup();
        var spec = Openings.SpecOf(f.Model, window)!;
        var top = f.Model.Get(wall)!.NumOrNull("height") ?? Walls.DefaultHeight;
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = window, ["sill"] = top - spec.Height - 0.05 });
        var ex = Assert.ThrowsAny<CommandException>(() => Shutter(f, window));
        Assert.Contains("box", ex.Message);
        // On the facade it fits: nothing grows.
        Shutter(f, window, new JsonObject { ["position"] = "front" });
        Assert.Single(f.Model.OfClass(Sunshades.Class));
    }

    [Fact]
    public void The_curtain_is_lowered_by_its_type_or_by_itself()
    {
        var (f, _, window) = Setup();
        var spec = Openings.SpecOf(f.Model, window)!;
        var shutter = Shutter(f, window);
        var s = Sunshades.SpecOf(f.Model, f.Model.Get(shutter)!);
        var (sill, h, bs) = (spec.SillHeight, spec.Height, s.Num("bottomSlat"));
        double Bottom() => Part(f, shutter, "shutter:bottom")!.Value.Min.Z;
        Assert.Equal(sill + (h - bs) * (1 - s.Num("lowered")), Bottom(), 6);
        // Down: the bottom slat on the sill, the curtain up to the box.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["lowered"] = 1 } });
        Assert.Equal(sill, Bottom(), 6);
        var curtain = Part(f, shutter, "shutter:curtain")!.Value;
        Assert.Equal(sill + h, curtain.Max.Z, 6);
        Assert.Equal(sill + bs, curtain.Min.Z, 6);
        // Up: no curtain below the box, the bottom slat under it.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["lowered"] = 0 } });
        Assert.Null(Part(f, shutter, "shutter:curtain"));
        Assert.Equal(sill + h - bs, Bottom(), 6);
        // Its own state back to its type's; the type's changes every one of it.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["lowered"] = null } });
        SetType(f, shutter, new JsonObject { ["lowered"] = 0.5 });
        Assert.Equal(sill + (h - bs) * 0.5, Bottom(), 6);
        Assert.ThrowsAny<Exception>(() => f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["lowered"] = 2 } }));
    }

    [Fact]
    public void Quantities_schedules_and_the_windows_field_measure_them()
    {
        var (f, wall, window) = Setup();
        var spec = Openings.SpecOf(f.Model, window)!;
        var shutter = Shutter(f, window);
        var second = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 1 })!["id"]!;
        On(f, second, new JsonObject { ["typeId"] = Sunshades.TypeOf(f.Model, f.Model.Get(shutter)!)!.Id });
        On(f, second, new JsonObject { ["kind"] = "canopy" });
        var s = Sunshades.SpecOf(f.Model, f.Model.Get(shutter)!);
        var q = f.Session.Quantities(shutter).Single(x => x.Name == Sunshades.QuantitySet).Quantities;
        double Q(string n) => q.Single(x => x.Name == n).Value;
        Assert.Equal(spec.Width, Q("BoxLength"), 6);
        Assert.Equal((spec.Width - 2 * s.Num("railWidth")) * spec.Height, Q("CurtainArea"), 6);
        Assert.Equal(2 * spec.Height, Q("GuideRailLength"), 6);
        Assert.Equal(s.Num("boxDepth"), Q("Width"), 6);

        // The window's field names its shutter; a window without one has none.
        Assert.Equal(Sunshades.TypeOf(f.Model, f.Model.Get(shutter)!)!.Name, DerivedFields.Value(f.Model, f.Model.Get(window)!, "rollerShutter"));
        var third = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 5 })!["id"]!;
        Assert.Null(DerivedFields.Value(f.Model, f.Model.Get(third)!, "rollerShutter"));

        // The roller shutter schedule: the two of one size in a row, the canopy left out, the total.
        var id = (string)f.Run("architecture.importSchedule", new JsonObject { ["builtin"] = "rollerShutters" })!["id"]!;
        var grid = new FieldSchedule().Grid(f.Session.Reader, f.Model.Get(id)!);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal("monoblock", grid.Rows[0][1]);
        Assert.Equal("2", grid.Rows[0][5]);
        Assert.Equal((2 * Q("CurtainArea")).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), grid.Rows[^1][7]);
    }

    [Fact]
    public void IFC_writes_a_shutter_over_its_parts_with_stable_ids_and_reads_it_back()
    {
        var (f, _, window) = Setup();
        var shutter = Shutter(f, window);
        string Export()
        {
            using var ms = new MemoryStream();
            IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
            return Encoding.UTF8.GetString(ms.ToArray());
        }
        static HashSet<string> Parts(string ifc) => [.. Regex.Matches(ifc, @"IFCBUILDINGELEMENTPART\('([^']+)'").Select(x => x.Groups[1].Value)];
        var ifc = Export();
        Assert.Contains(".SHUTTER.", ifc);
        Assert.Contains("'Shutter box'", ifc);
        Assert.Contains("'Shutter curtain'", ifc);
        Assert.Contains("'Guide rail'", ifc);
        Assert.Contains("'Bottom slat'", ifc);
        Assert.Contains("'" + Sunshades.BoxPropertySet + "'", ifc);
        Assert.Contains("'ThermalTransmittance'", ifc);
        var first = Parts(ifc);
        Assert.True(first.Count >= 4, "the box, curtain, rails and bottom slat (and the wall's own parts)");
        // Lowered and its type changed: the same elements, the same GlobalIds.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["lowered"] = 0.9 } });
        SetType(f, shutter, new JsonObject { ["boxHeight"] = 0.25 });
        Assert.Equal(first, Parts(Export()));

        var path = Path.Combine(Path.GetTempPath(), $"shutter-{Guid.NewGuid():N}.ifc");
        File.WriteAllText(path, ifc);
        try
        {
            var g = new Fixture();
            IfcImport.Run(g.Session, path, null, out _);
            var back = Assert.Single(g.Model.OfClass(Sunshades.Class));
            Assert.Equal("shutter", Sunshades.SpecOf(g.Model, back).Kind.Key);
            Assert.Equal(IfcClass.Window, g.Model.Get(back.Str("host")!)!.Class);
            Assert.NotEmpty(g.Session.Geometry(back.Id)!.Parts);
            // Its parts are its own again, not elements beside it.
            Assert.Empty(g.Model.OfClass("IfcBuildingElementPart"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_venetian_blind_closes_fully_and_goes_into_the_reveal()
    {
        var (f, wall, window) = Setup();
        var spec = Openings.SpecOf(f.Model, window)!;
        var before = Placed(f, window);
        var face = Walls.Section(f.Model, f.Model.Get(wall)!).Min(b => b.From);
        var type = (string)f.Run("architecture.createSunshadeType", new JsonObject { ["kind"] = "jalousie", ["spec"] = new JsonObject { ["angle"] = 90 } })!["id"]!;
        var blind = On(f, window, new JsonObject { ["typeId"] = type });
        Assert.NotEmpty(f.Session.Geometry(blind)!.Parts);
        f.Run("architecture.updateSunshadeType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["angle"] = -90 } });
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.updateSunshadeType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["angle"] = 95 } }));
        // Closed: each slat stands upright, as wide (high) as its width, so they overlap.
        var s = Sunshades.SpecOf(f.Model, f.Model.Get(blind)!);
        Assert.True(s.Num("slatWidth") > s.Num("spacing"));

        // A negative distance off the wall: into the reveal, between the jambs, its box at the opening's top; the opening unchanged.
        f.Run("architecture.updateSunshadeType", new JsonObject { ["id"] = type, ["spec"] = new JsonObject { ["standoff"] = -0.05 } });
        var b = f.Bounds(blind);
        Assert.True(b.Min.Y > face - 1e-6, "in the reveal");
        Assert.Equal(spec.Width, b.Max.X - b.Min.X, 6);
        Assert.Equal(spec.SillHeight + spec.Height, b.Max.Z, 6);
        Assert.Equal(before.Height, Placed(f, window).Height, 6);
    }

    [Fact]
    public void The_types_dialog_preview_draws_every_box_position()
    {
        var f = new Fixture();
        foreach (var pos in new[] { "monoblock", "front", "reveal" })
        {
            var p = (JsonObject)f.Session.Query("architecture.sunshadePreview", new JsonObject { ["spec"] = new JsonObject { ["kind"] = "shutter", ["position"] = pos } })!;
            foreach (var view in new[] { "front", "section", "plan" })
                Assert.True(((JsonArray)p[view]!["strokes"]!).Count > 3, $"{pos}: {view}");
            Assert.True(Json.Number(p["height"]) >= 1.5 - 1e-6);
        }
        // Every style of a shutter starts a type of the kind.
        Assert.Equal(3, Sunshades.Styles.Count(x => x.Kind == "shutter"));
    }

    /// <summary>
    /// A monoblock box set into the reveal (forum topic 388, decision 1624): the wall's outer layers run on in front of it over the
    /// box's height, closing the recess (the render 20 mm, then 10 mm of the brick when the box sits 30 mm deep), in the body, the
    /// outer face and the opening's solid; the wall left open in front of it when its type says so, or with no set-back.
    /// </summary>
    [Fact]
    public void The_wall_runs_on_in_front_of_a_monoblock_box_set_into_the_reveal()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Rendered brick",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Render", ["thickness"] = 0.02 },
                new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true },
                new JsonObject { ["material"] = "Plaster", ["thickness"] = 0.015 }),
        })!["id"]!;
        var wall = f.Wall(0, 0, 6, 0, type);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var bands = Walls.Section(f.Model, f.Model.Get(wall)!);
        var render = bands.Single(b => b.Name.Contains("Render", StringComparison.OrdinalIgnoreCase) || f.Model.Get(b.Material ?? "")?.Name == "Render");
        var renderOnMax = render.To >= bands.Max(b => b.To) - 1e-9;

        var shutter = Shutter(f, window, new JsonObject { ["inset"] = 0.03 });
        // The shutter on the rendered face.
        if (renderOnMax != Placed(f, window).Cover!.Value.OnMax) f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(shutter), ["attrs"] = new JsonObject { ["flip"] = true } });
        var p = Placed(f, window);
        var cover = p.Cover!.Value;
        Assert.Equal(renderOnMax, cover.OnMax);
        var bh = Sunshades.SpecOf(f.Model, f.Model.Get(shutter)!).Num("boxHeight");
        Assert.Equal(bh, cover.BoxHeight, 9);
        Assert.Equal(0.03, cover.Depth, 9);
        Assert.Equal(p.Sill + p.Height - bh, p.ThroughTop, 9);

        double Volume(string material) => f.Session.Geometry(wall)!.Parts
            .Where(x => x.Name.Contains(material, StringComparison.OrdinalIgnoreCase) || f.Model.Get(x.Material ?? "")?.Name == material).Sum(x => Measure.Volume(x.Solid));
        var closed = (Render: Volume("Render"), Brick: Volume("Brick"));
        var face = ElementFaces.Of((IServices)f.Session.Catalog, f.Model.Get(wall)!, f.Model).Single(x => x.Role == (renderOnMax ? "Face.Left" : "Face.Right"));
        var other = ElementFaces.Of((IServices)f.Session.Catalog, f.Model.Get(wall)!, f.Model).Single(x => x.Role == (renderOnMax ? "Face.Right" : "Face.Left"));
        var z0 = Spatial.Base(f.Model, f.Model.Get(wall)!);
        // The outer face's hole stops under the box; the inner face's goes up over it.
        Assert.Equal(z0 + p.ThroughTop, face.Holes!.Single().Max(q => q.Z), 6);
        Assert.Equal(z0 + p.Sill + p.Height, other.Holes!.Single().Max(q => q.Z), 6);
        // The opening's solid (what IFC writes) is one stepped body: the box's height behind the covering.
        var cutter = Openings.CutterIn(f.Model, f.Model.Get(wall)!, p)!;
        var frame = Openings.FrameOf(f.Model, f.Model.Get(wall)!, p.Along);
        var through = frame.YMax - frame.YMin + 0.1;
        Assert.Equal(p.Width * ((p.Height - bh) * through + bh * (through - 0.05 - 0.03)), Measure.Volume(cutter), 6);

        // Its type leaves the wall open in front: the render and the brick lose the box's height across that depth.
        SetType(f, shutter, new JsonObject { ["wallInFront"] = false });
        Assert.Null(Placed(f, window).Cover);
        var open = (Render: Volume("Render"), Brick: Volume("Brick"));
        Assert.True(closed.Render - open.Render > 1e-6, $"the render runs in front: {closed.Render} > {open.Render}");
        Assert.True(closed.Brick - open.Brick > 1e-6, $"10 mm of the brick runs in front: {closed.Brick} > {open.Brick}");
        Assert.True(closed.Render - open.Render <= p.Width * bh * 0.02 + 1e-6);
        // 10 mm of the brick over the box's height, less the slot the window's reveal finish takes under the covering (it wraps the soffit).
        Assert.InRange(closed.Brick - open.Brick, p.Width * (bh - 0.05) * 0.01, p.Width * bh * 0.01 + 1e-6);

        // Set flush with the face: nothing in front of it.
        SetType(f, shutter, new JsonObject { ["wallInFront"] = true, ["inset"] = 0 });
        Assert.Null(Placed(f, window).Cover);
        // Back to 30 mm: the same body again.
        SetType(f, shutter, new JsonObject { ["inset"] = 0.03 });
        Assert.Equal(closed.Brick, Volume("Brick"), 9);
        Assert.Equal(closed.Render, Volume("Render"), 9);
    }

    /// <summary>
    /// The render returned under the wall covering a monoblock box (forum topic 388, post 8; decision 1832): the window's exterior
    /// reveal lines the covering's underside from the facade to the box's front, never into the box (the box's front piece is an
    /// inspection cover, not the render's place); its type's Finish returned under the box off leaves the covering's underside bare
    /// and the wall over it uncut; a box the wall does not cover takes the head's finish away on its side (nothing to line there).
    /// </summary>
    [Fact]
    public void The_render_returns_under_the_covering_to_the_boxs_front()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Rendered brick",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Render", ["thickness"] = 0.02 },
                new JsonObject { ["material"] = "Brick", ["thickness"] = 0.25, ["core"] = true },
                new JsonObject { ["material"] = "Plaster", ["thickness"] = 0.015 }),
        })!["id"]!;
        var wall = f.Wall(0, 0, 6, 0, type);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var shutter = Shutter(f, window, new JsonObject { ["inset"] = 0.03 });
        Assert.True(Sunshades.SpecOf(f.Model, f.Model.Get(shutter)!).Bool("returnUnder"), "on by default");
        var box = Part(f, shutter, "shutter:box")!.Value;
        var head = box.Min.Z;
        var bands = Walls.Section(f.Model, f.Model.Get(wall)!);
        // The box's face: the one the box's front is nearer to.
        var (faceLo, faceHi) = (bands.Min(b => b.From), bands.Max(b => b.To));
        var onLow = box.Min.Y - faceLo < faceHi - box.Max.Y;
        var face = onLow ? faceLo : faceHi;
        var front = onLow ? box.Min.Y : box.Max.Y;
        Assert.Equal(0.03, Math.Abs(front - face), 6);
        var reveal = f.Session.Geometry(window)!.Parts.Single(p => p.Key == (onLow ? "reveal:outside" : "reveal:inside")).Solid;
        // Over the window's head: only between the face and the box's front, 20 mm of render under the covering.
        var over = reveal.Vertices.Where(v => v.Z > head + 1e-6).ToList();
        Assert.NotEmpty(over);
        Assert.Equal(head + 0.02, over.Max(v => v.Z), 6);
        Assert.All(over.Where(v => v.X > box.Min.X + 1e-6 && v.X < box.Max.X - 1e-6), v => Assert.InRange(v.Y, Math.Min(face, front) - 1e-6, Math.Max(face, front) + 1e-6));
        double Volume(string material) => f.Session.Geometry(wall)!.Parts
            .Where(x => f.Model.Get(x.Material ?? "")?.Name == material).Sum(x => Measure.Volume(x.Solid));
        var returned = (Render: Volume("Render"), Brick: Volume("Brick"));

        // Off: no head under the covering, the jambs stop at the window's head, the covering's brick not cut for the return.
        SetType(f, shutter, new JsonObject { ["returnUnder"] = false });
        reveal = f.Session.Geometry(window)!.Parts.Single(p => p.Key == (onLow ? "reveal:outside" : "reveal:inside")).Solid;
        Assert.Equal(head, Measure.Bounds(reveal)!.Value.Max.Z, 6);
        Assert.True(Volume("Brick") > returned.Brick + 1e-7, "the covering keeps its brick");

        // A box the wall does not cover: no head finish on its side (it would float in the recess, or run into the box).
        SetType(f, shutter, new JsonObject { ["returnUnder"] = true, ["wallInFront"] = false });
        reveal = f.Session.Geometry(window)!.Parts.Single(p => p.Key == (onLow ? "reveal:outside" : "reveal:inside")).Solid;
        Assert.Equal(head, Measure.Bounds(reveal)!.Value.Max.Z, 6);
    }

    /// <summary>A sunshade's own projection and state set before it is placed (GitHub #198, decision 1621) come with it; out of range, refused.</summary>
    [Fact]
    public void A_sunshade_takes_its_own_values_when_it_is_placed()
    {
        var (f, _, window) = Setup();
        var type = (string)f.Run("architecture.createSunshadeType", new JsonObject { ["kind"] = "shutter" })!["id"]!;
        var id = On(f, window, new JsonObject { ["typeId"] = type, ["lowered"] = 0.75, ["projection"] = 0.4, ["flip"] = true });
        var e = f.Model.Get(id)!;
        Assert.Equal(0.75, e.Num("lowered"), 9);
        Assert.Equal(0.4, e.Num("projection"), 9);
        Assert.True(e.Bool("flip"));
        Assert.Equal(0.75, Sunshades.Lowered(e, Sunshades.SpecOf(f.Model, e)), 9);
        Assert.ThrowsAny<Exception>(() => On(f, window, new JsonObject { ["typeId"] = type, ["lowered"] = 2 }));
    }
}
