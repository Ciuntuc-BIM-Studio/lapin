using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Lighting;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Rendering light out of the box (forum topic 660 by Leo9idas, decisions 5060–5068): a glowing material on one part of any
/// imported object (a lamp's bulb) shines reliably, from its whole surface or aimed sideways or along its face; a material set
/// on one part of an element; lights placed for rendering apart from MEP (a point, a spot aimed at a point, a panel), in the
/// one list of lights, drawn in plans by a symbol in their own category, left out of IFC; EULUMDAT files (.ldt) read into the
/// same profiles as IES files, on samples written here after the public description of the format.
/// </summary>
public class RenderLightTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-render-lights").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    static Fixture Make() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());

    static JsonObject Part(JsonObject mesh, string? material, string name)
    {
        var o = (JsonObject)mesh.DeepClone();
        o["name"] = name;
        if (material != null) o["material"] = material;
        return o;
    }

    /// <summary>A lamp as an imported body: a 0.3 m cube of a base and, over it, a 0.1 m cube bulb, both of "Lamp body" until told otherwise.</summary>
    static string Lamp(Fixture f, string bulbMaterial = "Lamp body", double x = 0)
    {
        var body = new JsonObject { ["parts"] = new JsonArray(
            Part(ExternalBodyTests.Box(0.3, 0.3, 0.3, x, 0, 0), "Lamp body", "Base"),
            Part(ExternalBodyTests.Box(0.1, 0.1, 0.1, x + 0.1, 0.1, 0.3), bulbMaterial, "Bulb")) };
        return (string)f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcFurniture", ["storey"] = f.Storey, ["body"] = body })!["id"]!;
    }

    static List<JsonObject> Sources(Fixture f) => [.. ((JsonArray)f.Session.Query("light.sources", new JsonObject())!).OfType<JsonObject>()];

    static string MaterialNamed(Fixture f, string name) => Materials.Find(f.Model, name)?.Id ?? (string)f.Run("material.create", new JsonObject { ["name"] = name })!["id"]!;

    // ─── A glowing material on a part ────────────────────────────────────

    [Fact]
    public void A_glowing_material_on_one_part_of_an_imported_body_lights_from_that_part_only()
    {
        var f = Make();
        var lamp = Lamp(f, "Bulb glass");
        var glass = Materials.Find(f.Model, "Bulb glass")!.Id;
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glass), ["kind"] = "area", ["lumens"] = 800, ["kelvin"] = 2700, ["at"] = "centre" });
        var s = Sources(f).Single();
        Assert.Equal(lamp, (string?)s["id"]);
        Assert.Equal(glass, (string?)s["material"]);
        // In the bulb's box, not the whole lamp's: its middle at 0.35 m.
        var at = (JsonArray)s["position"]!;
        Assert.Equal((0.15, 0.15, 0.35), ((double)at[0]!, (double)at[1]!, (double)at[2]!));
        // Today's default output is kept: aimed down, from one point.
        Assert.Equal(-1, (double)((JsonArray)s["direction"]!)[2]!);
        Assert.Equal("aim", (string?)s["emit"]);
        Assert.Null(s["area"]);
    }

    [Fact]
    public void A_material_shines_from_its_whole_surface_its_lumens_over_its_parts_area()
    {
        var f = Make();
        var lamp = Lamp(f, "Bulb glass");
        var glass = Materials.Find(f.Model, "Bulb glass")!.Id;
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glass), ["kind"] = "point", ["lumens"] = 600 });
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glass), ["emit"] = "surface" });
        var s = Sources(f).Single();
        Assert.Equal("surface", (string?)s["emit"]);
        // The bulb's six faces of 0.1 × 0.1 m: 0.06 m², from the middle of the bulb.
        Assert.Equal(0.06, (double)s["area"]!, 6);
        Assert.Equal(["part:1"], ((JsonArray)s["parts"]!).Select(k => (string?)k));
        var at = (JsonArray)s["position"]!;
        Assert.Equal(0.35, (double)at[2]!, 6);
        // An element's or a type's light cannot shine from its surface: that is a material's.
        Assert.Contains("material", Assert.Throws<CommandException>(() => f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(lamp), ["emit"] = "surface" })).Message);
        Assert.Throws<CommandException>(() => f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glass), ["emit"] = "everywhere" }));
        // Back to aimed, one step.
        f.Session.Undo();
        Assert.Equal("aim", (string?)Sources(f).Single()["emit"]);
    }

    [Fact]
    public void A_light_aims_sideways_along_the_elements_x_or_along_its_parts_face()
    {
        var f = Make();
        // An open panel facing +x: one quad at x = 1, wound so its normal points +x.
        var quad = new JsonObject { ["positions"] = new JsonArray(1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1), ["indices"] = new JsonArray(0, 1, 2, 0, 2, 3) };
        var panel = (string)f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcFurniture", ["storey"] = f.Storey, ["body"] = new JsonObject { ["parts"] = new JsonArray(Part(quad, "Diffuser", "Face")) } })!["id"]!;
        var diffuser = Materials.Find(f.Model, "Diffuser")!.Id;
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(diffuser), ["kind"] = "area", ["aim"] = "normal" });
        var s = Sources(f).Single();
        Assert.Equal(panel, (string?)s["id"]);
        var d = ((JsonArray)s["direction"]!).Select(x => (double)x!).ToArray();
        Assert.Equal(1, Math.Abs(d[0]), 6);
        Assert.Equal(0, d[2], 6);
        // Across its aim, never along it (a panel's sides).
        var across = ((JsonArray)s["across"]!).Select(x => (double)x!).ToArray();
        Assert.Equal(0, d[0] * across[0] + d[1] * across[1] + d[2] * across[2], 6);
        // Sideways: along the element's x, out of its box's side, at its middle height.
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(diffuser), ["aim"] = "side" });
        s = Sources(f).Single();
        Assert.Equal([1.0, 0, 0], ((JsonArray)s["direction"]!).Select(x => (double)x!));
        Assert.Equal(1.01, (double)((JsonArray)s["position"]!)[0]!, 6);
        Assert.Equal(0.5, (double)((JsonArray)s["position"]!)[2]!, 6);
        // A closed bulb faces every way: along its face is down then.
        var lamp = Lamp(f, "Bulb glass", x: 5);
        var glass = Materials.Find(f.Model, "Bulb glass")!.Id;
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glass), ["aim"] = "normal" });
        Assert.Equal(-1, (double)((JsonArray)Sources(f).Single(x => (string?)x["id"] == lamp)["direction"]!)[2]!);
    }

    // ─── A material on one part ──────────────────────────────────────────

    [Fact]
    public void A_part_of_an_element_takes_a_material_of_its_own_in_one_step_and_lights_with_it()
    {
        var f = Make();
        var lamp = Lamp(f);
        var other = Lamp(f, x: 3);
        Assert.Empty(Sources(f));
        var glow = MaterialNamed(f, "Warm glow");
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(glow), ["kind"] = "point", ["lumens"] = 450, ["emit"] = "surface" });
        Assert.Empty(Sources(f));
        // The bulb of one lamp takes it: that lamp lights from its bulb; the other, the same body, stays dark.
        f.Run("element.setPartMaterial", new JsonObject { ["id"] = lamp, ["key"] = "part:1", ["material"] = glow });
        var s = Sources(f).Single();
        Assert.Equal(lamp, (string?)s["id"]);
        Assert.Equal(glow, (string?)s["material"]);
        Assert.Equal(0.06, (double)s["area"]!, 6);
        var parts = f.Session.Geometry(lamp)!.Parts;
        Assert.Equal(glow, parts.Single(p => p.Key == "part:1").Material);
        Assert.Equal(Materials.Find(f.Model, "Lamp body")!.Id, parts.Single(p => p.Key == "part:0").Material);
        Assert.Equal(Materials.Find(f.Model, "Lamp body")!.Id, f.Session.Geometry(other)!.Parts.Single(p => p.Key == "part:1").Material);
        // Its stored body is the file's: nothing written into it.
        Assert.Equal(Materials.Find(f.Model, "Lamp body")!.Id, (string?)f.Model.Get(f.Model.Get(lamp)!.Str(StoredBodies.BodyOf)!)!.Attrs[StoredBodies.Key]!["parts"]![1]!["material"]);
        // One undo step.
        f.Session.Undo();
        Assert.Empty(Sources(f));
        f.Session.Redo();
        Assert.Single(Sources(f));
        // Null: back to its own.
        f.Run("element.setPartMaterial", new JsonObject { ["id"] = lamp, ["keys"] = new JsonArray("part:1"), ["material"] = null });
        Assert.Empty(Sources(f));
        Assert.Null(f.Model.Get(lamp)!.Attrs[PartMaterials.Key]);
        // Checked: a part it has, a material of the project, an element.
        Assert.Throws<CommandException>(() => f.Run("element.setPartMaterial", new JsonObject { ["id"] = lamp, ["key"] = "part:9", ["material"] = glow }));
        Assert.Throws<CommandException>(() => f.Run("element.setPartMaterial", new JsonObject { ["id"] = lamp, ["key"] = "part:1", ["material"] = f.Storey }));
        Assert.Throws<CommandException>(() => f.Run("element.setPartMaterial", new JsonObject { ["id"] = glow, ["key"] = "part:1", ["material"] = glow }));
    }

    [Fact]
    public void A_material_replaced_carries_the_parts_given_it()
    {
        var f = Make();
        var lamp = Lamp(f);
        var a = MaterialNamed(f, "Opal A");
        var b = MaterialNamed(f, "Opal B");
        f.Run("element.setPartMaterial", new JsonObject { ["id"] = lamp, ["key"] = "part:1", ["material"] = a });
        f.Run("material.replace", new JsonObject { ["id"] = a, ["with"] = b });
        Assert.Equal(b, f.Session.Geometry(lamp)!.Parts.Single(p => p.Key == "part:1").Material);
    }

    // ─── Lights placed for rendering ─────────────────────────────────────

    [Fact]
    public void A_point_light_is_placed_on_a_storey_and_listed_with_the_other_lights()
    {
        var f = Make();
        var id = (string)f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(1, 2), ["lumens"] = 1200, ["kelvin"] = 3000 })!["id"]!;
        var e = f.Model.Get(id)!;
        Assert.Equal(RenderLights.Class, e.Class);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, id)!.Id);
        var s = Sources(f).Single();
        Assert.Equal(id, (string?)s["id"]);
        Assert.Equal("point", (string?)s["kind"]);
        Assert.Equal(1200, (double)s["lumens"]!);
        var at = ((JsonArray)s["position"]!).Select(x => (double)x!).ToArray();
        Assert.Equal([1, 2, Spatial.Elevation(f.Model, e) + RenderLights.DefaultHeight], at);
        // One undo step.
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        Assert.Empty(Sources(f));
        // Checked.
        Assert.Throws<CommandException>(() => f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["kind"] = "laser" }));
        Assert.Throws<CommandException>(() => f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["kelvin"] = 200 }));
        Assert.Throws<CommandException>(() => f.Run("light.place", new JsonObject { ["at"] = new JsonArray(0, 0) }));
    }

    [Fact]
    public void A_spot_is_aimed_at_a_point_and_aimed_again_and_moves_with_its_aim()
    {
        var f = Make();
        var id = (string)f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = 2.4, ["kind"] = "spot", ["beam"] = 30, ["field"] = 50, ["aimAt"] = new JsonArray(3, 0) })!["id"]!;
        var e = f.Model.Get(id)!;
        Assert.Equal(0, e.Num("rotation"), 6);
        Assert.Equal(Math.Atan2(2.4, 3) * 180 / Math.PI, e.Num("tilt"), 4);
        var d = ((JsonArray)Sources(f).Single()["direction"]!).Select(x => (double)x!).ToArray();
        Assert.Equal(3 / Math.Sqrt(9 + 2.4 * 2.4), d[0], 6);
        Assert.Equal(-2.4 / Math.Sqrt(9 + 2.4 * 2.4), d[2], 6);
        // Aimed again: straight under it.
        f.Run("light.aim", new JsonObject { ["id"] = id, ["aimAt"] = new JsonArray(0, 0, 0) });
        Assert.Equal(90, f.Model.Get(id)!.Num("tilt"), 6);
        // Aimed at a point up a wall, sideways and up.
        f.Run("light.aim", new JsonObject { ["id"] = id, ["aimAt"] = new JsonArray(0, 5, 2.4) });
        Assert.Equal((90.0, 0.0), (Math.Round(f.Model.Get(id)!.Num("rotation"), 6), Math.Round(f.Model.Get(id)!.Num("tilt"), 6)));
        // Moved and turned as any element: its point and its plan direction go with it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(2, 1) });
        var at = (JsonArray)Sources(f).Single()["position"]!;
        Assert.Equal((2.0, 1.0), ((double)at[0]!, (double)at[1]!));
        f.Run("light.set", new JsonObject { ["ids"] = new JsonArray(id), ["lumens"] = 350 });
        Assert.Equal(350, (double)Sources(f).Single()["lumens"]!);
    }

    [Fact]
    public void A_panel_light_is_its_own_size_and_every_light_draws_lines_and_a_plan_symbol_but_no_body()
    {
        var f = Make();
        var panel = (string)f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["kind"] = "area" })!["id"]!;
        var s = Sources(f).Single();
        Assert.Equal((RenderLights.DefaultPanel, RenderLights.DefaultPanel), ((double)s["width"]!, (double)s["length"]!));
        foreach (var kind in new[] { "point", "spot" })
            f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(4, 0), ["kind"] = kind });
        foreach (var e in f.Model.OfClass(RenderLights.Class))
        {
            var g = f.Session.Geometry(e.Id)!;
            Assert.Empty(g.Parts);
            Assert.NotEmpty(g.Lines!);
            Assert.NotEmpty(g.Plan!);
        }
        // In plans by its symbol whatever its height; its own category in Visibility / Graphics.
        Assert.Contains(RenderLights.Class, Lapin.Drawing.Views.Generator.SymbolicInPlan);
        Assert.Equal(RenderLights.Category, Lapin.Drawing.LineStyles.CategoryOf(RenderLights.Class));
        Assert.Contains(RenderLights.Category, Lapin.Drawing.LineStyles.Categories);
        // No IFC element: the export leaves it out; the lights of the fixtures still go.
        var path = Path.Combine(_dir, "lights.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("'Area light'", text);
        Assert.DoesNotContain("'Spot light'", text);
        Assert.Equal(3, Sources(f).Count);
        Assert.NotNull(panel);
    }

    [Fact]
    public void A_light_placed_for_rendering_goes_out_with_the_scenes_lights()
    {
        var f = Make();
        var lamp = Lamp(f);
        var id = (string)f.Run("light.place", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(2, 2), ["kind"] = "spot", ["aimAt"] = new JsonArray(2, 2) })!["id"]!;
        var (bytes, _) = Lapin.Mesh.MeshExport.Write(f.Session, Lapin.Mesh.MeshExportOptions.From(new JsonObject()));
        var (doc, _) = Lapin.Mesh.GltfWriter.ReadGlb(bytes);
        var root = doc.RootElement;
        var lights = root.GetProperty("extensions").GetProperty("KHR_lights_punctual").GetProperty("lights").EnumerateArray().ToList();
        Assert.Single(lights);
        Assert.Equal("spot", lights[0].GetProperty("type").GetString());
        Assert.NotNull(lamp);
    }
}
