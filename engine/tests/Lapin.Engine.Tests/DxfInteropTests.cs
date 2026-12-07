using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing.Export;
using Lapin.Drawing.Hatch;
using Lapin.Drawing.Import;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// DXF interoperability (forum topic 361, docs/plan-dxf-interop.md, decisions 1510–1514): layer maps resolved by one rule, export
/// profiles (colours by layer, native HATCH for the materials' hatches, the model alone, XDATA with each element's class, type and
/// GlobalId), read back through Lapin's own reader. Without a profile, or with the classic one, the file is what it always was.
/// </summary>
public sealed class DxfInteropTests
{
    /// <summary>Two brick walls (hatched LINES45 in their cut, filled grey) meeting at a corner, a door in one, and a plan of the storey.</summary>
    static (Fixture F, string Plan, string Wall, string Door) House()
    {
        var f = new Fixture();
        var type = f.Type("Brick", ("Brick", 0.25, true));
        var brick = f.Model.OfClass(IfcClass.Material).First(m => m.Name == "Brick").Id;
        f.Run("material.update", new JsonObject
        {
            ["id"] = brick,
            ["plan"] = new JsonObject { ["hatch"] = "LINES45", ["fill"] = "#dddddd" },
            ["section"] = new JsonObject { ["hatch"] = "LINES45", ["fill"] = "#dddddd" },
        });
        var wall = f.Wall(0, 0, 6, 0, type, height: 3);
        f.Wall(6, 0, 6, 4, type, height: 3);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["x"] = 3, ["y"] = 0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan, wall, door);
    }

    static byte[] Dxf(Fixture f, string plan, string? profile = null) => Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", profile);

    static string Text(byte[] b) => Encoding.Latin1.GetString(b);

    /// <summary>The file without its first comment line (which names the profile).</summary>
    static string Body(byte[] b) { var t = Text(b); return t[t.IndexOf('\n', 4)..]; }

    [Fact]
    public void Classic_profile_writes_what_no_profile_writes()
    {
        var (f, plan, _, _) = House();
        Assert.Equal(Body(Dxf(f, plan)), Body(Dxf(f, plan, "classic")));
        Assert.Contains("profile Lapin (classic)", Text(Dxf(f, plan, "classic")));
        Assert.DoesNotContain("LAPIN\n", Text(Dxf(f, plan)));
    }

    [Fact]
    public void Coordination_puts_elements_on_their_layers_by_layer_with_native_hatches()
    {
        var (f, plan, _, _) = House();
        var doc = DxfReader.Read(Dxf(f, plan, "coordination"));
        Assert.Contains("Walls", doc.Layers.Keys);
        Assert.Contains("Doors", doc.Layers.Keys);
        Assert.DoesNotContain("CUT", doc.Layers.Keys);
        // ByLayer: no entity carries a colour of its own.
        Assert.All(doc.Entities, e => Assert.True(e.ByLayer, $"{e.GetType().Name} on {e.Layer} has a colour of its own"));
        // The walls' brick hatch as HATCH entities with the pattern's line family, not loose lines; the grey fill as a solid HATCH.
        var hatches = doc.Entities.OfType<DxfHatch>().Where(h => h.Layer == "Walls").ToList();
        Assert.Contains(hatches, h => !h.Solid && h.Pattern == "LINES45" && h.Definition.Count > 0 && h.Loops.Count > 0);
        Assert.Contains(hatches, h => h.Solid);
        // The classic file draws the same hatch as lines.
        var classic = DxfReader.Read(Dxf(f, plan));
        Assert.DoesNotContain(classic.Entities.OfType<DxfHatch>(), h => h.Pattern == "LINES45");
        Assert.True(classic.Entities.OfType<DxfLine>().Count(l => l.Layer == "HATCH") > doc.Entities.OfType<DxfLine>().Count(l => l.Layer == "Walls"));
    }

    [Fact]
    public void Round_trip_profile_carries_class_type_and_GlobalId_as_XDATA()
    {
        var (f, plan, wall, door) = House();
        var bytes = Dxf(f, plan, "round-trip");
        var doc = DxfReader.Read(bytes);
        Assert.Contains("IfcWall", doc.Layers.Keys);
        Assert.Contains("IfcDoor", doc.Layers.Keys);
        var wallOnes = doc.Entities.Where(e => e.XData?.TryGetValue("LAPIN", out var x) == true && x.Contains($"guid={wall}")).ToList();
        Assert.NotEmpty(wallOnes);
        Assert.All(wallOnes, e => Assert.Equal("IfcWall", e.Layer));
        var x = wallOnes[0].XData!["LAPIN"];
        Assert.Contains("v=1", x);
        Assert.Contains("class=IfcWall", x);
        Assert.Contains(x, s => s.StartsWith("type=Brick", StringComparison.Ordinal));
        Assert.Contains(doc.Entities, e => e.XData?["LAPIN"].Contains($"guid={door}") == true);
        // The application is registered, the handles are unique and $HANDSEED is above them.
        var text = Text(bytes);
        Assert.Contains("AcDbRegAppTableRecord\n  2\nLAPIN\n", text);
        var handles = Handles(text);
        Assert.Equal(handles.Count, handles.Distinct().Count());
        var seed = Convert.ToInt32(System.Text.RegularExpressions.Regex.Match(text, @"\$HANDSEED\n  5\n([0-9A-F]+)").Groups[1].Value, 16);
        Assert.True(seed >= handles.Max()); // the seed itself is the largest group 5 of the file, and unique (above)
        // Annotations and drafting carry none.
        Assert.DoesNotContain(doc.Entities, e => e.Layer is "Dimensions" or "Annotations" && e.XData != null);
    }

    /// <summary>Every handle (group 5) of the file's entities and records.</summary>
    static List<int> Handles(string text)
    {
        var lines = text.Split('\n');
        var o = new List<int>();
        for (var i = 0; i + 1 < lines.Length; i += 2)
            if (lines[i].Trim() == "5") o.Add(Convert.ToInt32(lines[i + 1].Trim(), 16));
        return o;
    }

    [Fact]
    public void Fabrication_keeps_the_model_alone()
    {
        var (f, plan, _, _) = House();
        var doc = DxfReader.Read(Dxf(f, plan, "fabrication"));
        Assert.NotEmpty(doc.Entities);
        Assert.DoesNotContain(doc.Entities, e => e is DxfText or DxfHatch or DxfSolid);
        Assert.All(doc.Entities, e => Assert.Contains(e.Layer, new[] { "Walls", "Doors", "Other" }));
    }

    [Fact]
    public void A_sheet_takes_the_profile_too()
    {
        var (f, plan, _, _) = House();
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["paper"] = "A3", ["orientation"] = "landscape", ["name"] = "Plan" })!["id"]!;
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan });
        var doc = DxfReader.Read(Sheets.Dxf(f.Session.Reader, f.Model.Get(sheet)!, profile: "coordination"));
        Assert.Contains("Walls", doc.Layers.Keys);
        Assert.Contains("Sheet", doc.Layers.Keys);
    }

    [Fact]
    public void An_unknown_profile_is_refused()
    {
        var (f, plan, _, _) = House();
        Assert.Throws<CommandException>(() => Dxf(f, plan, "nope"));
    }

    // ----- the resolver -----

    static DxfLayerMap Map(string json) => DxfLayers.MapFrom((JsonObject)JsonNode.Parse(json)!);

    [Fact]
    public void First_matching_row_wins_lists_prefixes_and_tokens()
    {
        var map = Map("""
            {"id":"t","rows":[
              {"kind":"model","layer":["HATCH","FILL"],"name":"{Category}-Hatch"},
              {"kind":"model","name":"{code}"},
              {"kind":"model","name":"{ifcClass}"},
              {"layer":"ROOM-TAG*","name":"Tags"},
              {"pen":"DIMENSION","name":"Dims"}],
             "tables":{"code":{"walls":"A-WALL"}}}
            """);
        Assert.Equal("Walls-Hatch", DxfLayers.Resolve(map, new("HATCH", "IfcWall", "walls")).Name);
        Assert.Equal("A-WALL", DxfLayers.Resolve(map, new("CUT", "IfcWall", "walls")).Name);
        // No code for doors: that row does not apply, the next one does.
        Assert.Equal("IfcDoor", DxfLayers.Resolve(map, new("SEEN", "IfcDoor", "doors")).Name);
        Assert.Equal("Tags", DxfLayers.Resolve(map, new("ROOM-TAG-AREA")).Name);
        Assert.Equal("Dims", DxfLayers.Resolve(map, new("TEXT", Pen: "DIMENSION")).Name);
        // Nothing matched: the classic layer.
        Assert.Equal("GRID", DxfLayers.Resolve(map, new("GRID")).Name);
        Assert.Equal("CUT", DxfLayers.Resolve(null, new("CUT", "IfcWall", "walls")).Name);
    }

    [Fact]
    public void Iso_13567_fields_are_padded_and_checked()
    {
        var iso = DxfLayers.BuiltIn().Maps.First(m => m.Id == "iso13567");
        Assert.True(iso.Indicative);
        Assert.Empty(DxfLayers.Check(iso));
        Assert.Equal("A-21----E-", DxfLayers.Resolve(iso, new("CUT", "IfcWall", "walls")).Name);
        Assert.Equal("A-21----H-", DxfLayers.Resolve(iso, new("HATCH", "IfcWall", "walls")).Name);
        Assert.Equal("S-28----E-", DxfLayers.Resolve(iso, new("SEEN", "IfcColumn", "columns")).Name);
        Assert.Equal("A-------D-", DxfLayers.Resolve(iso, new("DIMENSION")).Name);
        var bad = Map("""
            {"id":"b","rows":[{"fields":[{"name":"agent","value":"ARX","length":2},{"name":"element","value":"{el}","length":6},{"name":"presentation","value":"e","length":2}]}],
             "tables":{"el":{"walls":"WALLS-TOO-LONG"}}}
            """);
        var problems = DxfLayers.Check(bad);
        Assert.Contains(problems, p => p.Contains("Row 1, field agent") && p.Contains("longer"));
        Assert.Contains(problems, p => p.Contains("Row 1, field presentation") && p.Contains("A–Z"));
        Assert.Contains(problems, p => p.Contains("Row 1, field element") && p.Contains("WALLS-TOO-LONG"));
        // At export a value that does not fit skips its row (the classic layer then).
        Assert.Equal("CUT", DxfLayers.Resolve(bad, new("CUT", "IfcWall", "walls")).Name);
    }

    [Fact]
    public void Every_built_in_map_checks_out_and_every_profile_names_one()
    {
        var (maps, profiles) = DxfLayers.BuiltIn();
        Assert.Equal("classic", maps[0].Id);
        foreach (var m in maps) Assert.Empty(DxfLayers.Check(m));
        foreach (var p in profiles) Assert.Contains(maps, m => m.Id == p.Layers);
    }

    [Fact]
    public void A_project_keeps_its_own_maps_and_profiles_one_undo_step_each()
    {
        var (f, plan, _, _) = House();
        Assert.Throws<CommandException>(() => f.Run("view.dxfStandards", new JsonObject
        {
            ["map"] = JsonNode.Parse("""{"id":"office","rows":[{"fields":[{"name":"agent","value":"TOOLONG","length":2}]}]}"""),
        }));
        f.Run("view.dxfStandards", new JsonObject
        {
            ["map"] = JsonNode.Parse("""{"id":"office","name":"Office","rows":[{"kind":"model","category":"walls","name":"Z-WALLS","color":"1","weight":0.5}]}"""),
        });
        f.Run("view.dxfStandards", new JsonObject
        {
            ["profile"] = JsonNode.Parse("""{"id":"office","name":"Office","layers":"office","colors":"bylayer","hatches":"lines"}"""),
        });
        var list = (JsonObject)f.Session.Query("export.dxfProfiles", [])!;
        Assert.Contains(((JsonArray)list["profiles"]!).OfType<JsonObject>(), p => (string?)p["id"] == "office" && (bool?)p["builtIn"] == false);
        Assert.Contains(((JsonArray)list["maps"]!).OfType<JsonObject>(), p => (string?)p["id"] == "aia-ncs" && (bool?)p["indicative"] == true);
        var doc = DxfReader.Read(Dxf(f, plan, "office"));
        var layer = doc.Layers["Z-WALLS"];
        Assert.Equal(0.5, layer.Weight, 3);
        Assert.Contains("CUT", doc.Layers.Keys); // doors, unmatched, keep the classic layer
        // A profile still using it keeps the map.
        Assert.Throws<CommandException>(() => f.Run("view.dxfStandards", new JsonObject { ["removeMap"] = "office" }));
        f.Session.Undo();
        Assert.Throws<CommandException>(() => Dxf(f, plan, "office"));
    }

    [Fact]
    public void A_hatch_boundary_must_be_simple_closed_and_not_empty()
    {
        Assert.True(HatchBoundary.Valid([new(0, 0), new(1, 0), new(1, 1), new(0, 1)]));
        Assert.False(HatchBoundary.Valid([new(0, 0), new(1, 1), new(1, 0), new(0, 1)])); // a bow tie
        Assert.False(HatchBoundary.Valid([new(0, 0), new(1, 0), new(2, 0)])); // no area
        Assert.False(HatchBoundary.Valid([new(0, 0), new(1, 0)]));
    }

    [Fact]
    public void The_reader_reads_XDATA_by_application()
    {
        var w = new DxfWriter { XData = ["v=1", "guid=abc"] };
        w.Line(new Vec2(0, 0), new Vec2(1, 0), w.Layer("A", "#000000", 0.25, null));
        w.XData = null;
        w.Line(new Vec2(0, 0), new Vec2(0, 1), w.Layer("A", "#000000", 0.25, null));
        var doc = DxfReader.Read(w.Bytes("test"));
        var lines = doc.Entities.OfType<DxfLine>().ToList();
        Assert.Equal(["v=1", "guid=abc"], lines[0].XData!["LAPIN"]);
        Assert.Null(lines[1].XData);
    }
}
