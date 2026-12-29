using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The project's slope notation and the roof tag (decision 3867, docs/plan-roof-drawings.md "Later"): roofs' pitches
/// written in degrees (the default, as roof plans always wrote them), percent, 1:n, n:12 or degrees with percent, chosen in the
/// drafting standards; a roof tag type whose fields ({roofPitch}, {roofArea}, {roofBuildup}…) read the roof as it is now.
/// </summary>
public sealed class RoofSlopeNotationTests
{
    [Fact]
    public void A_pitch_is_written_in_each_notation()
    {
        Assert.Equal("30°", SlopeNotation.Text(30, (string?)null));
        Assert.Equal("27.5°", SlopeNotation.Text(27.5, SlopeNotation.Degrees));
        Assert.Equal("57.7 %", SlopeNotation.Text(30, SlopeNotation.Percent));
        Assert.Equal("100 %", SlopeNotation.Text(45, SlopeNotation.Percent));
        Assert.Equal("1:1.73", SlopeNotation.Text(30, SlopeNotation.Ratio));
        Assert.Equal("1:1", SlopeNotation.Text(45, SlopeNotation.Ratio));
        Assert.Equal("6.9:12", SlopeNotation.Text(30, SlopeNotation.Twelfths));
        Assert.Equal("12:12", SlopeNotation.Text(45, SlopeNotation.Twelfths));
        Assert.Equal("30° (57.7 %)", SlopeNotation.Text(30, SlopeNotation.DegreesAndPercent));
        // A level plane has no ratio; an unknown notation is degrees.
        Assert.Equal("0°", SlopeNotation.Text(0, SlopeNotation.Ratio));
        Assert.Equal("30°", SlopeNotation.Text(30, "grads"));
        // The default as stored: nothing.
        Assert.Null(SlopeNotation.Of(SlopeNotation.Degrees));
        Assert.Null(Standards.Read(null).SlopeNotation);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(100)]
    public void A_slope_typed_in_percent_is_kept_in_degrees_and_comes_back_exactly(double percent)
    {
        // Forum topic 646: Spanish practice types pitches and falls in percent; the roof keeps degrees.
        var degrees = SlopeNotation.PercentToDegrees(percent);
        Assert.Equal(percent, SlopeNotation.DegreesToPercent(degrees), 9);
        Assert.Equal(Math.Atan(percent / 100) * 180 / Math.PI, degrees, 12);
        // Through the model: a roof's pitch set from the percent reads back as that percent, and the roof builds.
        var (f, roof, _) = Project();
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(roof), ["attrs"] = new JsonObject { ["pitch"] = degrees } });
        Assert.Equal(percent, SlopeNotation.DegreesToPercent(f.Model.Get(roof)!.Num("pitch")), 9);
        Assert.Equal(degrees, PitchOf(f, roof), 9);
        Assert.NotNull(f.Session.Geometry(roof));
    }

    [Fact]
    public void The_slope_input_unit_is_a_project_preference_degrees_by_default()
    {
        var (f, _, _) = Project();
        Assert.Null(DraftingResources.Book(f.Model).SlopeInput);
        f.Run("standards.options", new JsonObject { ["slopeInput"] = "percent" });
        Assert.Equal("percent", DraftingResources.Book(f.Model).SlopeInput);
        Assert.Equal("percent", (string?)Standards.ToJson(DraftingResources.Book(f.Model))["slopeInput"]);
        // The notation drawings write is its own choice: typing in percent leaves the roof plan's arrows in degrees.
        Assert.Null(DraftingResources.Book(f.Model).SlopeNotation);
        // One undo step back to degrees; deg stores nothing.
        f.Session.Undo();
        Assert.Null(DraftingResources.Book(f.Model).SlopeInput);
        f.Run("standards.options", new JsonObject { ["slopeInput"] = "percent" });
        f.Run("standards.options", new JsonObject { ["slopeInput"] = "deg" });
        Assert.False(Standards.ToJson(DraftingResources.Book(f.Model)).ContainsKey("slopeInput"));
        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["slopeInput"] = "ratio" }));
        // The roof's pitch fields say they are slopes, so the interface types them in this unit.
        var fields = f.Session.Reader.Describe(IfcClass.Roof)!.Fields;
        Assert.All(new[] { "pitch", "upperPitch", Roof.HipPitchKey }, k => Assert.True(fields.Single(x => x.Key == k).Slope));
        Assert.False(fields.Single(x => x.Key == "overhang").Slope);
    }

    static List<string> Texts(Fixture f, string view) =>
        ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!)["pens"]!.AsArray()
            .OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();

    /// <summary>A hip roof (10 × 6 m) on the ground floor and a plan half a metre over it whose range reaches down to it.</summary>
    static (Fixture F, string Roof, string Plan) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 6 })!["id"]!;
        var top = f.Session.Geometry(roof)!.Parts.Where(p => !PlanRoofs.Framing(p.Key)).SelectMany(p => p.Solid.Vertices).Max(v => v.Z);
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Roof plan", ["elevation"] = Math.Round(top + 0.5, 3), ["height"] = 3.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        return (f, roof, plan);
    }

    static double PitchOf(Fixture f, string roof) => Roof.Resolve(f.Model.Get(roof)!, f.Model)!.Rules[0].Pitch;

    [Fact]
    public void The_roof_plans_arrows_follow_the_projects_notation_degrees_by_default()
    {
        var (f, roof, plan) = Project();
        var pitch = PitchOf(f, roof);
        // As before: degrees.
        Assert.Equal(4, Texts(f, plan).Count(t => t == RoofPlanMarks.PitchText(pitch)));
        Assert.EndsWith("°", RoofPlanMarks.PitchText(pitch));

        f.Run("standards.options", new JsonObject { ["slopeNotation"] = "percent" });
        Assert.Equal("percent", DraftingResources.Book(f.Model).SlopeNotation);
        var pct = (Math.Tan(pitch * Math.PI / 180) * 100).ToString("0.#", CultureInfo.InvariantCulture) + " %";
        Assert.Equal(4, Texts(f, plan).Count(t => t == pct));
        Assert.DoesNotContain(RoofPlanMarks.PitchText(pitch), Texts(f, plan));

        f.Run("standards.options", new JsonObject { ["slopeNotation"] = "ratio" });
        Assert.Equal(4, Texts(f, plan).Count(t => t.StartsWith("1:", StringComparison.Ordinal)));

        // Back to degrees: nothing stored, the drawing as before.
        f.Run("standards.options", new JsonObject { ["slopeNotation"] = "deg" });
        Assert.Null(DraftingResources.Book(f.Model).SlopeNotation);
        Assert.False(Standards.ToJson(DraftingResources.Book(f.Model)).ContainsKey("slopeNotation"));
        Assert.Equal(4, Texts(f, plan).Count(t => t == RoofPlanMarks.PitchText(pitch)));

        Assert.Throws<CommandException>(() => f.Run("standards.options", new JsonObject { ["slopeNotation"] = "grads" }));
    }

    [Fact]
    public void A_roofs_fields_read_its_pitch_areas_and_build_up()
    {
        var (f, roof, _) = Project();
        var e = f.Model.Get(roof)!;
        var pitch = PitchOf(f, roof);
        Assert.Equal(RoofPlanMarks.PitchText(pitch), TagText.Value(f.Model, e, "roofPitch"));
        var q = Roof.Quantities(e, null, f.Model).First(s => s.Name == "Qto_RoofBaseQuantities").Quantities;
        string M2(string n) => q.First(x => x.Name == n).Value.ToString("0.00", CultureInfo.InvariantCulture) + " m²";
        Assert.Equal(M2("GrossArea"), TagText.Value(f.Model, e, "roofArea"));
        Assert.Equal(M2("NetArea"), TagText.Value(f.Model, e, "RoofAreaNet"));
        Assert.Equal(M2("ProjectedArea"), TagText.Value(f.Model, e, "roofAreaPlan"));
        // The sloped area is larger than the plan's.
        Assert.True(q.First(x => x.Name == "GrossArea").Value > q.First(x => x.Name == "ProjectedArea").Value);
        var covering = Roof.Resolve(e, f.Model)!.Covering.Id;
        Assert.Equal(covering, TagText.Value(f.Model, e, "roofCovering"));
        Assert.Equal(covering, TagText.Value(f.Model, e, "roofBuildup"));

        // In the project's notation.
        f.Run("standards.options", new JsonObject { ["slopeNotation"] = "deg-percent" });
        Assert.StartsWith(RoofPlanMarks.PitchText(pitch) + " (", TagText.Value(f.Model, f.Model.Get(roof)!, "roofPitch"));
        // An imperial area unit.
        f.Run("standards.options", new JsonObject { ["areaUnit"] = "ft2" });
        Assert.EndsWith(" ft²", TagText.Value(f.Model, f.Model.Get(roof)!, "roofArea"));
    }

    [Fact]
    public void A_roof_tagged_with_no_field_takes_the_roof_tag_and_the_office_edits_it()
    {
        var (f, roof, plan) = Project();
        Assert.Equal(RoofFields.TagId, Standards.DefaultRoofTag.Id);
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = roof, ["at"] = new JsonArray(12, 3) })!["id"]!;
        Assert.Equal(RoofFields.TagId, f.Model.Get(tag)!.Str("tagType"));
        var e = f.Model.Get(roof)!;
        var pitch = RoofPlanMarks.PitchText(PitchOf(f, roof));
        var area = "A = " + TagText.Value(f.Model, e, "roofArea");
        var texts = Texts(f, plan);
        Assert.Contains(area, texts);
        Assert.Contains(TagText.Value(f.Model, e, "roofBuildup"), texts);
        // The pitch: the four arrows and the tag.
        Assert.Equal(5, texts.Count(t => t == pitch));

        // The office's own template, in its notation.
        f.Run("standards.options", new JsonObject { ["slopeNotation"] = "in12" });
        f.Run("standards.set", new JsonObject { ["kind"] = "tag", ["entry"] = new JsonObject
        {
            ["id"] = "roof", ["name"] = "Roof", ["classes"] = new JsonArray("IfcRoof"), ["template"] = "Pitch {roofPitch}|{roofCovering}",
        } });
        var twelve = TagText.Value(f.Model, f.Model.Get(roof)!, "roofPitch");
        Assert.EndsWith(":12", twelve);
        texts = Texts(f, plan);
        Assert.Contains("Pitch " + twelve, texts);
        Assert.DoesNotContain(area, texts);
    }

    [Fact]
    public void A_roof_tag_placed_before_keeps_what_it_wrote_and_a_saved_list_can_add_the_roof_tag()
    {
        var (f, roof, plan) = Project();
        // A project whose tag types were saved without the roof tag (as before it existed): a roof's tag writes its mark.
        f.Run("standards.remove", new JsonObject { ["kind"] = "tag", ["id"] = "roof" });
        Assert.Null(Standards.TagTypeOf(DraftingResources.Book(f.Model), "roof"));
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = roof, ["at"] = new JsonArray(12, 3) })!["id"]!;
        Assert.Null(f.Model.Get(tag)!.Str("tagType"));
        Assert.Contains(TagText.Mark(f.Model, f.Model.Get(roof)!), Texts(f, plan));
        // Added from the built-in types: the old tag keeps its mark, a new one takes the roof tag.
        Assert.Equal("roof", (string?)f.Run("standards.addTagPreset", new JsonObject { ["preset"] = "roof" })!["id"]);
        Assert.Null(f.Model.Get(tag)!.Str("tagType"));
        var second = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = roof, ["at"] = new JsonArray(-2, 3) })!["id"]!;
        Assert.Equal("roof", f.Model.Get(second)!.Str("tagType"));
    }
}
