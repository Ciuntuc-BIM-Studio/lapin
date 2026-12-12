using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>Layer combinations (forum topic 488, decision 3130): named states of the drafting layers' On and Lock, applied in one undo step.</summary>
public class LayerCombosTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static void Layer(Fixture f, string name, bool visible = true, bool locked = false) =>
        f.Run("drafting.setLayer", new JsonObject { ["name"] = name, ["visible"] = visible, ["locked"] = locked });

    static CadLayer L(Fixture f, string name) => Drafts.Layers(f.Model).Single(l => l.Name == name);
    static JsonObject Combos(Fixture f) => (JsonObject)f.Session.Query("drafting.layerCombos", new JsonObject())!;

    [Fact]
    public void A_combination_keeps_each_layers_on_and_lock_and_applies_them_in_one_undo_step()
    {
        var f = F();
        Layer(f, "A-WALL");
        Layer(f, "A-FURN");
        Layer(f, "A-ANNO");
        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "All" });
        Layer(f, "A-FURN", visible: false);
        Layer(f, "A-ANNO", locked: true);
        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "Structure" });

        var list = Combos(f);
        Assert.Equal(["All", "Structure"], list["combos"]!.AsArray().Select(c => (string)c!["name"]!));
        // The layers as they are match the one just saved: worked out, not stored.
        Assert.Equal("Structure", (string?)list["current"]);
        var structure = list["combos"]![1]!["layers"]!.AsObject();
        Assert.False((bool)structure["A-FURN"]!["visible"]!);
        Assert.True((bool)structure["A-ANNO"]!["locked"]!);

        // Applied: every layer as "All" holds it, in one undo step.
        var r = f.Run("drafting.applyLayerCombo", new JsonObject { ["name"] = "All" })!;
        Assert.Equal(2, (int)r["changed"]!);
        Assert.True(L(f, "A-FURN").Visible);
        Assert.False(L(f, "A-ANNO").Locked);
        Assert.Equal("All", (string?)Combos(f)["current"]);
        f.Session.Undo();
        Assert.False(L(f, "A-FURN").Visible);
        Assert.True(L(f, "A-ANNO").Locked);
    }

    [Fact]
    public void A_layer_made_after_the_combination_keeps_its_state_and_a_layer_renamed_or_removed_is_followed()
    {
        var f = F();
        Layer(f, "A-WALL", visible: false);
        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "Walls off" });
        Layer(f, "A-WALL", visible: true);
        Layer(f, "A-NEW", locked: true);
        f.Run("drafting.applyLayerCombo", new JsonObject { ["name"] = "Walls off" });
        Assert.False(L(f, "A-WALL").Visible);
        Assert.True(L(f, "A-NEW").Locked);

        // Renamed: the combination follows it.
        f.Run("drafting.setLayer", new JsonObject { ["name"] = "A-WALL", ["newName"] = "A-WALLS" });
        var layers = Combos(f)["combos"]![0]!["layers"]!.AsObject();
        Assert.False(layers.ContainsKey("A-WALL"));
        Assert.False((bool)layers["A-WALLS"]!["visible"]!);
        // Renamed in Drafting standards too.
        f.Run("standards.set", new JsonObject { ["kind"] = "layer", ["entry"] = new JsonObject { ["id"] = "A-WALLS", ["name"] = "WALLS" } });
        Assert.True(Combos(f)["combos"]![0]!["layers"]!.AsObject().ContainsKey("WALLS"));
        // Removed: it leaves the combination.
        f.Run("drafting.removeLayer", new JsonObject { ["name"] = "WALLS" });
        Assert.False(Combos(f)["combos"]![0]!["layers"]!.AsObject().ContainsKey("WALLS"));
    }

    [Fact]
    public void Combinations_are_updated_renamed_and_removed_and_a_project_without_them_stores_nothing()
    {
        var f = F();
        Layer(f, "A-WALL");
        Assert.Null(Spatial.Project(f.Model)!.Attrs[DraftLayers.CombosKey]);
        Assert.Empty(Combos(f)["combos"]!.AsArray());
        Assert.Null((string?)Combos(f)["current"]);

        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "Work" });
        Layer(f, "A-WALL", locked: true);
        // Saved again under its name: updated in its place, not a second one.
        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "Work" });
        Assert.Single(Combos(f)["combos"]!.AsArray());
        Assert.True((bool)Combos(f)["combos"]![0]!["layers"]!["A-WALL"]!["locked"]!);

        f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "Print" });
        Assert.Throws<CommandException>(() => f.Run("drafting.renameLayerCombo", new JsonObject { ["name"] = "Work", ["newName"] = "Print" }));
        Assert.Throws<CommandException>(() => f.Run("drafting.saveLayerCombo", new JsonObject { ["name"] = "  " }));
        Assert.Throws<CommandException>(() => f.Run("drafting.applyLayerCombo", new JsonObject { ["name"] = "Nope" }));
        f.Run("drafting.renameLayerCombo", new JsonObject { ["name"] = "Work", ["newName"] = "Working" });
        Assert.Equal(["Working", "Print"], Combos(f)["combos"]!.AsArray().Select(c => (string)c!["name"]!));
        f.Run("drafting.removeLayerCombo", new JsonObject { ["name"] = "Working" });
        f.Run("drafting.removeLayerCombo", new JsonObject { ["name"] = "Print" });
        // None left: the key goes, as a project that never had any.
        Assert.Null(Spatial.Project(f.Model)!.Attrs[DraftLayers.CombosKey]);
    }
}
