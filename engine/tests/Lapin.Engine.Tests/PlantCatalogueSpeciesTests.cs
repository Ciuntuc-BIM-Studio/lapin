using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// A species chosen from an extension's catalogue (docs/plan-plant-providers.md S5, decision 3471): the planting keeps its own
/// copy (name, Latin name, type, height, crown, colour, family) and the catalogue's tag (`provider`: the extension's id;
/// `ref`: the species' name in its catalogue). Plans, sections and quantities read the copy alone, so a project opened without
/// the extension draws and counts it as it did; the realistic view's instances carry the tag for a plant provider.
/// </summary>
public sealed class PlantCatalogueSpeciesTests
{
    static Fixture Site() => new(new CivilModule());

    const string Provider = "ro.ciuntucbimstudio.treegen";

    /// <summary>A Small-leaved Lime as the TreeGen catalogue copies it, and the same species without the tag.</summary>
    static JsonObject Lime(bool tagged)
    {
        var o = new JsonObject
        {
            ["name"] = "Small-leaved Lime", ["latin"] = "Tilia cordata", ["type"] = "tree", ["height"] = 17, ["crown"] = 7.1,
            ["color"] = "#648b30", ["share"] = 1, ["family"] = "broadleaf",
        };
        if (tagged) { o["provider"] = Provider; o["ref"] = "Small-leaved Lime"; }
        return o;
    }

    static string Add(Fixture f, JsonObject species, double x) =>
        (string)f.Run("civil.addPlanting", new JsonObject { ["x"] = x, ["y"] = 0, ["seed"] = 5, ["species"] = new JsonArray(species) })!["id"]!;

    [Fact]
    public void A_catalogue_species_keeps_its_tag_through_the_planting_and_an_edit()
    {
        var f = Site();
        var id = Add(f, Lime(true), 0);
        var sp = Assert.Single(Plantings.SpeciesOf(f.Model.Get(id)!));
        Assert.Equal(Provider, sp.Provider);
        Assert.Equal("Small-leaved Lime", sp.Ref);
        Assert.Equal("Tilia cordata", sp.Latin);
        Assert.Equal("broadleaf", sp.Family);
        // Written back with it; another species added beside it in an edit keeps it too.
        var json = Plantings.SpeciesJson([sp]);
        Assert.Equal(Provider, (string?)json[0]!["provider"]);
        Assert.Equal("Small-leaved Lime", (string?)json[0]!["ref"]);
        f.Run("civil.updatePlanting", new JsonObject { ["id"] = id, ["species"] = new JsonArray(json[0]!.DeepClone(), Plantings.SpeciesJson([Plantings.Catalog[1]])[0]!.DeepClone()) });
        var after = Plantings.SpeciesOf(f.Model.Get(id)!);
        Assert.Equal(2, after.Count);
        Assert.Equal(Provider, after[0].Provider);
        Assert.Null(after[1].Provider);
    }

    [Fact]
    public void Lapins_own_species_are_written_as_before_without_a_tag()
    {
        foreach (var json in Plantings.SpeciesJson(Plantings.Catalog))
        {
            Assert.False(((JsonObject)json!).ContainsKey("provider"));
            Assert.False(((JsonObject)json!).ContainsKey("ref"));
        }
        // A tag that is not text, or blank, is no tag.
        var odd = Lime(false);
        odd["provider"] = "  ";
        odd["ref"] = 3;
        var p = Plantings.Parse(odd)!;
        Assert.Null(p.Provider);
        Assert.Null(p.Ref);
    }

    [Fact]
    public void Plans_sections_and_quantities_read_the_copy_alone_so_the_tag_changes_nothing()
    {
        var f = Site();
        var tagged = Add(f, Lime(true), 0);
        var plain = Add(f, Lime(false), 0);
        static string Parts(ElementGeometry? g) => string.Join(";", (g?.Parts ?? []).Select(p => $"{p.Name}|{p.Color}|{p.Key}|{p.Solid.Vertices.Length}|{p.Solid.Faces.Length}|{string.Join(",", p.Solid.Vertices.Select(v => $"{v.X:0.######},{v.Y:0.######},{v.Z:0.######}"))}"));
        Assert.Equal(Parts(f.Session.Geometry(plain)), Parts(f.Session.Geometry(tagged)));
        string Q(string id) => string.Join(";", Plantings.Quantities(f.Model.Get(id)!, f.Session.Geometry(id), f.Model)
            .Select(q => $"{q.Name}:{string.Join(",", q.Quantities.Select(x => $"{x.Name}={x.Value:0.###}"))}"));
        Assert.Equal(Q(plain), Q(tagged));
    }

    [Fact]
    public void The_realistic_views_instances_carry_the_tag_for_a_plant_provider()
    {
        var f = Site();
        var id = Add(f, Lime(true), 0);
        var own = Add(f, (JsonObject)Plantings.SpeciesJson([Plantings.Catalog[0]])[0]!.DeepClone(), 20);
        var items = (JsonArray)f.Session.Query("civil.plantInstances", new JsonObject { ["ids"] = new JsonArray(id, own) })!["items"]!;
        var tagged = items.Single(i => (string?)i!["id"] == id)!["species"]![0]!;
        Assert.Equal(Provider, (string?)tagged["provider"]);
        Assert.Equal("Small-leaved Lime", (string?)tagged["ref"]);
        Assert.Equal("Tilia cordata", (string?)tagged["latin"]);
        // Its family is the kind Lapin draws it by without the extension.
        Assert.Equal("broadleaf", (string?)tagged["kind"]);
        var mine = items.Single(i => (string?)i!["id"] == own)!["species"]![0]!.AsObject();
        Assert.False(mine.ContainsKey("provider"));
        Assert.False(mine.ContainsKey("ref"));
    }

    [Fact]
    public void A_saved_project_opens_with_its_catalogue_species_and_their_tags()
    {
        var f = Site();
        var id = Add(f, Lime(true), 0);
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = LapinPackage.Read(ms);
        var g = Site();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        var sp = Assert.Single(Plantings.SpeciesOf(g.Model.Get(id)!));
        Assert.Equal(Provider, sp.Provider);
        Assert.Equal("Small-leaved Lime", sp.Ref);
        Assert.Equal(17, sp.Height);
    }
}
