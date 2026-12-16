using System.Text.Json.Nodes;
using Lapin.Platform;
using Lapin.Platform.ProfileLibraries;
using Lapin.Steel;
using Lapin.Structure;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>The profile manager (docs/plan-profile-manager.md, P1): usage flags on both stores, old profiles read unchanged.</summary>
public class ProfileManagerTests
{
    static Fixture F() => new(new StructureModule(), new SteelModule());

    [Fact]
    public void A_profile_keeps_its_known_flags_in_order_and_an_old_one_reads_unchanged()
    {
        var p = SectionProfile.From(JsonNode.Parse("""{"name":"U 40","kind":"U","material":"aluminium","h":0.04,"b":0.03,"tw":0.002,"tf":0.002,"uses":["handrail","nonsense","baseShoe","handrail"]}"""))!;
        Assert.Equal(["handrail", "baseShoe"], p.Uses);
        Assert.Equal("""["handrail","baseShoe"]""", p.ToJson()["uses"]!.ToJsonString());

        // A profile written before the flags: no `uses` read, none written, the same JSON back.
        var old = BuiltInProfiles.Find("IPE 300")!;
        var json = old.ToJson();
        Assert.Null(json["uses"]);
        Assert.Empty(SectionProfile.From(json)!.Uses);
        Assert.True(JsonNode.DeepEquals(json, SectionProfile.From(json)!.ToJson()));
    }

    [Fact]
    public void Flags_on_a_project_copy_are_one_undo_step_and_leave_it_its_librarys()
    {
        var f = F();
        var ipe = BuiltInProfiles.Find("IPE 300")!;
        var used = f.Run("profiles.use", new JsonObject { ["profile"] = ipe.ToJson(), ["library"] = BuiltInProfiles.Name })!;
        var id = (string)used["id"]!;
        var section = used["section"]!.ToJsonString();

        f.Run("profiles.setUses", new JsonObject { ["id"] = id, ["uses"] = new JsonArray("beam", "column") });
        Assert.Equal(["beam", "column"], ProjectProfiles.Read(f.Model.Get(id)!)!.Uses);

        // Copied again from the library (no flags there): the same copy, not one that differs.
        var again = f.Run("profiles.use", new JsonObject { ["profile"] = ipe.ToJson(), ["library"] = BuiltInProfiles.Name })!;
        Assert.Equal(id, (string)again["id"]!);
        Assert.False((bool)again["differs"]!);
        Assert.Equal(section, again["section"]!.ToJsonString());

        f.Session.Undo();
        Assert.Empty(ProjectProfiles.Read(f.Model.Get(id)!)!.Uses);
    }

    [Fact]
    public void An_update_from_the_library_keeps_the_projects_flags_when_the_library_has_none()
    {
        var f = F();
        var ipe = BuiltInProfiles.Find("IPE 300")!;
        var id = (string)f.Run("profiles.use", new JsonObject { ["profile"] = ipe.ToJson(), ["library"] = BuiltInProfiles.Name })!["id"]!;
        f.Run("profiles.setUses", new JsonObject { ["id"] = id, ["uses"] = new JsonArray("beam") });
        f.Run("profiles.update", new JsonObject { ["id"] = id, ["profile"] = (ipe with { Tw = 0.0075 }).ToJson() });
        var copy = ProjectProfiles.Read(f.Model.Get(id)!)!;
        Assert.Equal(0.0075, copy.Tw, 9);
        Assert.Equal(["beam"], copy.Uses);
    }

    [Fact]
    public void A_2D_project_profile_takes_flags_beside_its_one_use()
    {
        var f = F();
        var id = (string)f.Run("profile.create", new JsonObject { ["catalog"] = "halfRound" })!["id"]!;
        f.Run("profiles.setUses", new JsonObject { ["id"] = id, ["uses"] = new JsonArray("handrail", "skirting") });
        var e = f.Model.Get(id)!;
        Assert.Equal("sweep", e.Str("use"));
        Assert.Equal(["handrail", "skirting"], ProfileUses.From(e.Attrs["uses"]));
        f.Run("profiles.setUses", new JsonObject { ["id"] = id, ["uses"] = new JsonArray() });
        Assert.Null(f.Model.Get(id)!.Attrs["uses"]);
        Assert.Throws<CommandException>(() => f.Run("profiles.setUses", new JsonObject { ["id"] = f.Storey, ["uses"] = new JsonArray("beam") }));
    }

    [Fact]
    public void Kinds_fit_uses_as_the_pickers_offer_them()
    {
        Assert.True(ProfileUses.KindFits("I", "beam"));
        Assert.False(ProfileUses.KindFits("I", "handrail"));
        Assert.True(ProfileUses.KindFits("CHS", "handrail"));
        Assert.True(ProfileUses.KindFits("outline", "skirting"));
    }
}
