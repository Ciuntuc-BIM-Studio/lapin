using System.Text;
using System.Text.Json.Nodes;
using Lapin.Drawing.Import;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A layered wall's bands on layers of their own and each element as a DXF GROUP (forum topic 361, decision 1516): a map row reads
/// the band's material and its category (<c>{materialCategory}</c>), and the round-trip profile groups each element's entities
/// (unnamed groups in ACAD_GROUP, each entity naming its group as a reactor).
/// </summary>
public sealed class DxfComponentsTests
{
    static (Fixture F, string Plan, string Wall) Layered()
    {
        var f = new Fixture();
        var type = f.Type("Insulated", ("Brick", 0.25, true), ("Mineral wool", 0.10, false));
        foreach (var (name, category, hatch) in new[] { ("Brick", "Masonry", "LINES45"), ("Mineral wool", "Insulation", "CROSS") })
        {
            var id = f.Model.OfClass(IfcClass.Material).First(m => m.Name == name).Id;
            f.Run("material.update", new JsonObject
            {
                ["id"] = id, ["category"] = category,
                ["plan"] = new JsonObject { ["hatch"] = hatch, ["fill"] = "#eeeeee" },
                ["section"] = new JsonObject { ["hatch"] = hatch, ["fill"] = "#eeeeee" },
            });
        }
        var wall = f.Wall(0, 0, 6, 0, type, height: 3);
        f.Wall(6, 0, 6, 4, type, height: 3);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan, wall);
    }

    [Fact]
    public void A_layered_walls_bands_go_on_their_materials_layers()
    {
        var (f, plan, _) = Layered();
        f.Run("view.dxfStandards", new JsonObject { ["profile"] = JsonNode.Parse("""{"id":"bands","name":"Bands","layers":"hybrid","colors":"bylayer","hatches":"native"}""") });
        var doc = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", "bands"));
        Assert.Contains("Walls-Insulation-Hatch", doc.Layers.Keys);
        Assert.Contains("Walls-Masonry-Hatch", doc.Layers.Keys);
        Assert.Contains("Walls-Cut", doc.Layers.Keys);
        Assert.Contains(doc.Entities.OfType<DxfHatch>(), h => h.Layer == "Walls-Insulation-Hatch" && h.Pattern == "CROSS");
        Assert.Contains(doc.Entities.OfType<DxfHatch>(), h => h.Layer == "Walls-Masonry-Hatch" && h.Pattern == "LINES45");
    }

    [Fact]
    public void A_map_row_matches_a_bands_material_and_its_number()
    {
        var (f, plan, _) = Layered();
        f.Run("view.dxfStandards", new JsonObject
        {
            ["map"] = JsonNode.Parse("""{"id":"mat","rows":[{"kind":"model","material":"Mineral wool","name":"WOOL-{component}"},{"kind":"model","name":"{Category}"}]}"""),
        });
        f.Run("view.dxfStandards", new JsonObject { ["profile"] = JsonNode.Parse("""{"id":"mat","name":"Mat","layers":"mat","hatches":"native"}""") });
        var doc = DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", "mat"));
        Assert.Contains(doc.Layers.Keys, k => k.StartsWith("WOOL-", StringComparison.Ordinal) && k.Length > 5);
    }

    [Fact]
    public void Round_trip_groups_each_elements_entities()
    {
        var (f, plan, wall) = Layered();
        var text = Encoding.Latin1.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", "round-trip"));
        var lines = text.Split('\n').Select(l => l.Trim()).ToList();
        // GROUP objects, each in ACAD_GROUP as *A<n>, its description naming its element.
        var groups = new List<(string Handle, string Description, List<string> Members)>();
        for (var i = 0; i + 1 < lines.Count; i += 2)
            if (lines[i] == "0" && lines[i + 1] == "GROUP")
            {
                var (h, d, mem) = ("", "", new List<string>());
                for (var j = i + 2; j + 1 < lines.Count && lines[j] != "0"; j += 2)
                {
                    if (lines[j] == "5") h = lines[j + 1];
                    if (lines[j] == "300") d = lines[j + 1];
                    if (lines[j] == "340") mem.Add(lines[j + 1]);
                }
                groups.Add((h, d, mem));
            }
        Assert.True(groups.Count >= 2);
        var g = Assert.Single(groups, x => x.Description.Contains(wall));
        Assert.True(g.Members.Count > 3);
        Assert.Contains($"\n  3\n*A1\n350\n", text);
        // Each member is an entity naming its group as a reactor.
        foreach (var h in g.Members)
            Assert.Contains($"\n  5\n{h}\n102\n{{ACAD_REACTORS\n330\n{g.Handle}\n102\n}}\n", text);
        // Still read as before.
        Assert.NotEmpty(DxfReader.Read(Encoding.Latin1.GetBytes(text)).Entities);
        // A profile without groups writes none.
        Assert.DoesNotContain("\nGROUP\n", Encoding.Latin1.GetString(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", "coordination")));
    }
}
