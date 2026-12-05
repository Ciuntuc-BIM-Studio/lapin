using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Ready-made roofs in the configurator (decision 1153, the user's request of 05.12.2026): a walkable and an inverted terrace, an
/// extensive and an intensive green roof, each a flat roof with its whole build-up bottom up and a screed laid to falls; and a
/// thatched roof. The falls are one rule on the roof (to the edges, towards the middle, to one edge, at a grade), the falls layer
/// its least thickness at the low points, the layers over it riding on it; bodies, the cut envelope, quantities and the
/// configurator's section read the same surface; IFC writes the layers as a layer set. The styles there were are as they were.
/// </summary>
public sealed class RoofPresetTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-roof-presets").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static JsonArray Rect10x6 => new(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6));

    static string AddRoof(Fixture f, string style, JsonArray? points = null) =>
        (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = points ?? Rect10x6, ["style"] = style })!["id"]!;

    static void Set(Fixture f, string roof, JsonObject attrs) => f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = attrs });

    static ElementGeometry Geo(Fixture f, string roof) => f.Session.Geometry(roof)!;

    static double Volume(Fixture f, string roof, string key) => Geo(f, roof).Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));

    static (Vec3 Min, Vec3 Max) Box(Solid s) => Measure.Bounds(s)!.Value;

    static double Q(Fixture f, string roof, string set, string name, string? part = null) =>
        f.Session.Quantities(roof).Single(s => s.Name == set && (part == null || s.Part == part)).Quantities.Single(q => q.Name == name).Value;

    public static TheoryData<string, int> Flat => new() { { "flat_terrace_walkable", 7 }, { "flat_terrace_inverted", 6 }, { "flat_green_extensive", 9 }, { "flat_green_intensive", 9 } };

    [Theory]
    [MemberData(nameof(Flat))]
    public void Each_ready_made_flat_roof_brings_its_build_up_bottom_up_and_builds(string id, int count)
    {
        var f = new Fixture();
        var style = RoofCatalog.StyleOf(id)!;
        Assert.Equal("flat", style.Shape);
        Assert.Equal(count, style.Layers!.Count);
        var roof = AddRoof(f, id);
        var e = f.Model.Get(roof)!;
        Assert.Equal(id, e.Str("style"));
        // The layers as the style gives them, in order, each a material of the project with its thickness.
        var layers = Roof.LayersOf(e);
        Assert.Equal(style.Layers.Select(l => (l.Material, l.Thickness, l.Name)), layers.Select(l => (l.Material, l.Thickness, l.Name)));
        Assert.All(layers, l => Assert.NotNull(f.Model.OfClass(IfcClass.Material).FirstOrDefault(x => x.Name == l.Material)));
        // The slab at the bottom, the walking or growing layer on top; the falls in the screed.
        Assert.Equal("structure", layers[0].Role);
        Assert.Equal("Reinforced concrete", layers[0].Material);
        Assert.Contains(layers[^1].Role, new[] { "finish", "ballast", "vegetation" });
        // Every layer a role of the configurator's list; the screeds screeds.
        Assert.All(layers, l => Assert.Contains(l.Role, RoofCatalog.LayerRoles));
        Assert.All(layers.Where(l => l.Material == "Screed"), l => Assert.Equal("screed", l.Role));
        Assert.Equal(RoofFalls.Edges, e.Str(RoofFalls.Key));
        Assert.Equal(2.0, e.NumOrNull(RoofFalls.GradeKey));
        Assert.Equal("Screed to falls", layers[(int)e.NumOrNull(RoofFalls.LayerKey)!.Value].Name);
        // It builds: a part per layer, nothing said against it.
        var g = Geo(f, roof);
        Assert.Empty(g.Diagnostics ?? []);
        Assert.Equal(Enumerable.Range(0, count).Select(i => $"layer:{i}"), g.Parts.Select(p => p.Key));
        // Every value it ships is said to be indicative.
        Assert.Contains("indicative", style.Description);
    }

    [Fact]
    public void The_green_roofs_grow_green_on_earth()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_green_extensive");
        Assert.Equal("#7d9a4f", f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Sedum vegetation").Str("color"));
        Assert.Equal("EARTH", MaterialGraphics.FromName("Soil substrate").Hatch);
        var layers = Roof.LayersOf(f.Model.Get(roof)!);
        // Root-resistant waterproofing under the drainage, the fleece and the substrate.
        var names = layers.Select(l => l.DisplayName).ToList();
        Assert.True(names.IndexOf("Root-resistant waterproofing") < names.IndexOf("Protection and drainage board"));
        Assert.True(names.IndexOf("Protection and drainage board") < names.IndexOf("Filter fleece"));
        Assert.True(names.IndexOf("Filter fleece") < names.IndexOf("Extensive substrate"));
        Assert.Equal(0.10, layers.Single(l => l.Name == "Extensive substrate").Thickness, 9);
        Assert.Equal(0.30, Roof.LayersOf(f.Model.Get(AddRoof(f, "flat_green_intensive"))!).Single(l => l.Name == "Intensive substrate").Thickness, 9);
    }

    /// <summary>A 10 × 6 m terrace: a hip of falls 3 m in from the long edges, 2 % (6 cm), over the 4 cm least of the screed.</summary>
    [Fact]
    public void The_screed_falls_to_the_edges_and_the_layers_over_it_ride_on_it()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_terrace_walkable");
        var layers = Roof.LayersOf(f.Model.Get(roof)!);
        // The screed: 4 cm × 60 m², and under the hip of falls b²(3a − b)/12 × 2 % = 72 × 0.02.
        Assert.Equal(0.04 * 60 + 72 * 0.02, Volume(f, roof, "layer:3"), 6);
        var screed = Box(Geo(f, roof).Parts.Single(p => p.Key == "layer:3").Solid);
        var under = layers.Take(3).Sum(l => l.Thickness);
        Assert.Equal(3 + under, screed.Min.Z, 6);
        Assert.Equal(3 + under + 0.04 + 0.06, screed.Max.Z, 6);
        // The layers under it level, those over it their own thickness all over (60 m² × their thickness), raised 6 cm at the ridge.
        Assert.Equal(60 * 0.15, Volume(f, roof, "layer:2"), 6);
        Assert.Equal(3 + under, Box(Geo(f, roof).Parts.Single(p => p.Key == "layer:2").Solid).Max.Z, 6);
        for (var i = 4; i < layers.Count; i++) Assert.Equal(60 * layers[i].Thickness, Volume(f, roof, $"layer:{i}"), 6);
        var top = Box(Geo(f, roof).Parts.Single(p => p.Key == $"layer:{layers.Count - 1}").Solid);
        Assert.Equal(3 + layers.Sum(l => l.Thickness) + 0.06, top.Max.Z, 6);
        // What it cuts with is the whole build-up over the falls.
        var env = Roof.Envelope(f.Model.Get(roof)!, f.Model)!;
        Assert.Equal(top.Max.Z, Box(env).Max.Z, 6);
        Assert.Equal(Geo(f, roof).Parts.Sum(p => Measure.Volume(p.Solid)), Measure.Volume(env), 6);
        // Its quantities: the screed's least, greatest and average thickness, its true volume; the falls.
        Assert.Equal(0.04, Q(f, roof, "Lapin_RoofLayerQuantities", "MinThickness", "layer:3"), 9);
        Assert.Equal(0.10, Q(f, roof, "Lapin_RoofLayerQuantities", "MaxThickness", "layer:3"), 9);
        Assert.Equal(0.04 + 72 * 0.02 / 60, Q(f, roof, "Lapin_RoofLayerQuantities", "AverageThickness", "layer:3"), 6);
        Assert.Equal(0.04 * 60 + 72 * 0.02, Q(f, roof, "Lapin_RoofLayerQuantities", "GrossVolume", "layer:3"), 6);
        Assert.Equal(0.06, Q(f, roof, "Lapin_RoofFallsQuantities", "Fall"), 9);
        Assert.Equal(0.02, Q(f, roof, "Lapin_RoofFallsQuantities", "Slope"), 9);
    }

    [Fact]
    public void The_falls_go_towards_the_middle_or_to_one_edge_at_the_grade_asked()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_terrace_inverted");
        // To the middle: the edges high (6 cm over the least), the valley along the middle; 60 × 3 − 72 under the turned hip.
        Set(f, roof, new JsonObject { [RoofFalls.Key] = RoofFalls.Middle });
        Assert.Equal(0.04 * 60 + (60 * 3 - 72) * 0.02, Volume(f, roof, "layer:1"), 6);
        // To one edge (the first, y = 0) at 1.5 %: one plane 6 m deep, 9 cm high at the far edge.
        Set(f, roof, new JsonObject { [RoofFalls.Key] = RoofFalls.Edge, [RoofFalls.EdgeKey] = 0, [RoofFalls.GradeKey] = 1.5 });
        Assert.Equal(0.04 * 60 + 60 * 3 * 0.015, Volume(f, roof, "layer:1"), 6);
        var screed = Geo(f, roof).Parts.Single(p => p.Key == "layer:1").Solid;
        var low = screed.Vertices.Where(v => v.Y < 1e-6).Max(v => v.Z);
        var high = screed.Vertices.Where(v => v.Y > 6 - 1e-6).Max(v => v.Z);
        Assert.Equal(0.09, high - low, 6);
        // None: level, every layer its area × thickness, as a roof without falls has always been.
        Set(f, roof, new JsonObject { [RoofFalls.Key] = RoofFalls.None });
        var layers = Roof.LayersOf(f.Model.Get(roof)!);
        for (var i = 0; i < layers.Count; i++) Assert.Equal(60 * layers[i].Thickness, Volume(f, roof, $"layer:{i}"), 6);
        Assert.DoesNotContain(f.Session.Quantities(roof), s => s.Name == "Lapin_RoofFallsQuantities");
    }

    [Fact]
    public void An_L_shaped_terrace_falls_to_all_its_edges_like_a_hip_roof()
    {
        var f = new Fixture();
        var l = new JsonArray(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 4), new JsonArray(4, 4), new JsonArray(4, 10), new JsonArray(0, 10));
        var roof = AddRoof(f, "flat_terrace_walkable", l);
        Assert.Empty(Geo(f, roof).Diagnostics ?? []);
        var screed = Geo(f, roof).Parts.Single(p => p.Key == "layer:3").Solid;
        var under = Roof.LayersOf(f.Model.Get(roof)!).Take(3).Sum(x => x.Thickness);
        // Never thinner than its least anywhere, at most 2 m in from an edge (the arms 4 m wide): 4 cm over.
        Assert.All(screed.Vertices.Where(v => v.Z > 3 + under + 1e-6), v => Assert.InRange(v.Z, 3 + under + 0.04 - 1e-9, 3 + under + 0.04 + 0.04 + 1e-9));
        Assert.Equal(3 + under + 0.08, Box(screed).Max.Z, 6);
    }

    [Fact]
    public void Falls_without_their_layer_say_so_and_lay_the_roof_level()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_terrace_walkable");
        Set(f, roof, new JsonObject { [RoofFalls.LayerKey] = 42 });
        Assert.Contains(Geo(f, roof).Diagnostics ?? [], d => d.Contains("falls' layer", StringComparison.Ordinal));
        Assert.Equal(60 * 0.04, Volume(f, roof, "layer:3"), 6);
        // Not said: the first layer named screed (or falls, tapered).
        Set(f, roof, new JsonObject { [RoofFalls.LayerKey] = null });
        Assert.Equal(3, RoofFalls.DefaultLayer(Roof.LayersOf(f.Model.Get(roof)!)));
        Assert.Equal(0.04 * 60 + 72 * 0.02, Volume(f, roof, "layer:3"), 6);
    }

    [Fact]
    public void The_configurators_preview_shows_the_falls_in_its_section_and_summary()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_terrace_walkable");
        var p = (JsonObject)f.Session.Query("architecture.roofPreview", new JsonObject { ["id"] = roof })!;
        var summary = ((JsonArray)p["summary"]!).Select(r => ((string)r![0]!, (string)r[1]!)).ToList();
        Assert.Contains(("Falls", "2.0 % to the edges · 6 cm"), summary);
        var items = ((JsonArray)p["section"]!["items"]!).OfType<JsonObject>().ToList();
        // The screed cut across the ridge: its top rises from the eaves to the middle and down again (5 points over, 5 under).
        var screed = items.Single(i => (string?)i["role"] == "layer:3");
        Assert.True(((JsonArray)screed["pts"]!).Count >= 10);
        // The level layers stay four corners.
        Assert.Equal(8, ((JsonArray)items.Single(i => (string?)i["role"] == "layer:2")["pts"]!).Count);
    }

    [Fact]
    public void Picking_another_style_takes_the_build_up_and_its_falls_away()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_green_extensive");
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "modern_minimalist" });
        var e = f.Model.Get(roof)!;
        Assert.Empty(Roof.LayersOf(e));
        Assert.All(RoofFalls.Fields, k => Assert.Null(e.Attrs[k]));
        Assert.Equal(["deck", "covering"], Geo(f, roof).Parts.Select(p => p.Key));
        // And back: the whole build-up again, the falls with it.
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = roof, ["style"] = "flat_terrace_walkable" });
        Assert.Equal(7, Roof.LayersOf(f.Model.Get(roof)!).Count);
        Assert.Equal(RoofFalls.Edges, f.Model.Get(roof)!.Str(RoofFalls.Key));
    }

    [Fact]
    public void A_project_style_saved_from_a_terrace_keeps_its_falls()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "flat_terrace_walkable");
        Set(f, roof, new JsonObject { [RoofFalls.Key] = RoofFalls.Middle, [RoofFalls.GradeKey] = 1.5 });
        f.Run("architecture.saveRoofStyle", new JsonObject { ["id"] = roof, ["name"] = "Our terrace" });
        var other = AddRoof(f, "modern_minimalist");
        var sid = (string)ProjectRoofStyles.All(f.Model).Single()["id"]!;
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = other, ["style"] = sid });
        var e = f.Model.Get(other)!;
        Assert.Equal(RoofFalls.Middle, e.Str(RoofFalls.Key));
        Assert.Equal(1.5, e.NumOrNull(RoofFalls.GradeKey));
        Assert.Equal(7, Roof.LayersOf(e).Count);
    }

    [Fact]
    public void The_thatched_roof_is_reed_thirty_centimetres_thick_on_battens_and_rafters_at_fifty_degrees()
    {
        var f = new Fixture();
        var style = RoofCatalog.StyleOf("thatched_reed")!;
        Assert.Equal("Thatch", style.Covering);
        Assert.True(style.Pitch >= 45);
        var roof = AddRoof(f, "thatched_reed");
        var e = f.Model.Get(roof)!;
        Assert.Equal("gable", e.Str("shape"));
        Assert.Equal("none", e.Str("gutterProfile"));
        var r = Roof.Resolve(e, f.Model)!;
        Assert.True(r.Framed);
        Assert.Equal(0.30, r.Covering.Thickness, 9);
        Assert.True(r.Covering.MinPitch <= style.Pitch);
        var g = Geo(f, roof);
        Assert.Empty(g.Diagnostics ?? []);
        Assert.Contains(g.Parts, p => p.Key == "covering" && p.Material == f.Model.OfClass(IfcClass.Material).Single(x => x.Name == "Thatch").Id);
        Assert.Contains(g.Parts, p => p.Key?.StartsWith("timber:", StringComparison.Ordinal) == true);
        // Its build-up from the top: the thatch, the battens, the rafters.
        var b = new RoofBuildUps().Of(f.Model, e)!;
        Assert.Equal(["Thatch", "Battens and counter-battens"], b.Layers.Take(2).Select(l => l.Name));
    }

    [Fact]
    public void The_styles_there_were_bring_no_layers_nor_falls()
    {
        foreach (var s in RoofCatalog.Styles.Where(s => !s.Id.StartsWith("flat_", StringComparison.Ordinal) && s.Id != "thatched_reed"))
        {
            Assert.Null(s.Layers);
            Assert.Null(s.Falls);
            var attrs = Roof.Attrs(s, [new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 6), new Vec2(0, 6)]);
            Assert.Null(attrs["layers"]);
            Assert.All(RoofFalls.Fields, k => Assert.Null(attrs[k]));
        }
        // A flat roof of its own layers made before falls (none said) builds level, as it always did.
        var f = new Fixture();
        var roof = AddRoof(f, "modern_minimalist");
        Set(f, roof, new JsonObject { ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.2 }, new JsonObject { ["material"] = "Screed", ["thickness"] = 0.05 }) });
        Assert.Null(f.Model.Get(roof)!.Attrs[RoofFalls.Key]);
        Assert.Equal(60 * 0.05, Volume(f, roof, "layer:1"), 6);
        Assert.Equal(3.25, Box(Roof.Envelope(f.Model.Get(roof)!, f.Model)!).Max.Z, 6);
    }

    [Fact]
    public void IFC_writes_a_terraces_layers_as_its_layer_set()
    {
        var f = new Fixture();
        AddRoof(f, "flat_terrace_walkable");
        var path = Path.Combine(_dir, "terrace.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(path);
        var set = file.OfType("IFCMATERIALLAYERSET").Single(s => (s[1] as string)?.EndsWith("build-up", StringComparison.Ordinal) == true);
        var layers = ((List<object?>)set[0]!).Select(file.Get).ToList();
        Assert.Equal(7, layers.Count);
        Assert.Equal([0.15, 0.004, 0.15, 0.04, 0.008, 0.04, 0.02], layers.Select(l => Convert.ToDouble(l![1])));
        Assert.Equal("Screed to falls", layers[3]![3]);
        Assert.Contains("falls", (string)layers[3]![4]!);
        var usage = file.OfType("IFCMATERIALLAYERSETUSAGE").Single(u => u[0] is StepRef r && r.Id == set.Id);
        Assert.Equal("AXIS3", ((StepEnum)usage[1]!).Value);
        var roof = file.OfType("IFCROOF").Single();
        Assert.Contains(file.OfType("IFCRELASSOCIATESMATERIAL"), a => a[5] is StepRef u && u.Id == usage.Id && ((List<object?>)a[4]!).OfType<StepRef>().Any(x => x.Id == roof.Id));
    }
}
