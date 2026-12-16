using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drawing;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 546: a platform's plan label and a hardscape's level, fall and corner levels can be hidden. The platform and the
/// hardscape have categories of their own in Visibility / Graphics (Platforms under Topography, Hardscapes beside it), their
/// labels are the Site levels annotations, owned by their element, and a platform may switch its label off; a view with no
/// setting draws what it drew.
/// </summary>
public sealed class SiteLabelsTests
{
    static Fixture F()
    {
        var f = new Fixture(new ArchitectureModule(), new CivilModule());
        f.Session.New();
        return f;
    }
    static JsonArray Rect(double x0, double y0, double x1, double y1) =>
        new([.. new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2))]);

    static (Fixture F, string Terrain, string Pad) Platform()
    {
        var f = F();
        var t = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 40, ["y2"] = 40, ["elevation"] = 0 })!["id"]!;
        var pad = (string)f.Run("civil.addPlatform", new JsonObject { ["terrainId"] = t, ["x1"] = 10, ["y1"] = 10, ["x2"] = 20, ["y2"] = 20, ["elevation"] = 0.75 })!["id"]!;
        return (f, t, pad);
    }

    static string NewPlan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static List<ViewMark> Marks(Fixture f, string view) => Views.Render(f.Session.Reader, f.Model.Get(view)!).Marks;
    static IEnumerable<string> TextsOf(Fixture f, string view, string owner) => Marks(f, view).Where(m => m.Owner == owner).SelectMany(m => m.Texts).Select(t => t.Text.Text);
    static bool Hides(Fixture f, string view, string id) => VisibilityGraphics.Of(f.Model, f.Model.Get(view)!).Hides(f.Model.Get(id)!);
    static void Graphics(Fixture f, string view, JsonObject a) { a["id"] = view; f.Run("view.graphics", a); }
    static JsonObject Hidden => new() { ["hidden"] = true };

    [Fact]
    public void A_platforms_label_is_its_own_mark_with_the_same_text_and_place()
    {
        var (f, t, pad) = Platform();
        var plan = NewPlan(f);
        var label = Marks(f, plan).Single(m => m.Owner == pad && m.Texts.Count > 0);
        var text = Assert.Single(label.Texts);
        Assert.Equal("Platform 1 +0.75", text.Text.Text);
        Assert.Equal(15, text.Text.At.X, 6);
        Assert.Equal(15, text.Text.At.Y, 6);
        Assert.Equal(VisibilityGraphics.SiteLevels, VisibilityGraphics.AnnotationOf(f.Model.Get(pad)!, label));
        // No longer on the terrain's mark.
        Assert.DoesNotContain(TextsOf(f, plan, t), x => x.StartsWith("Platform 1", StringComparison.Ordinal));
        // The drawing writes it as before (the golden sweep's text).
        var pens = ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = plan })!)["pens"]!.AsArray().OfType<JsonObject>();
        Assert.Contains(pens.Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray()), x => (string)x!["text"]! == "Platform 1 +0.75");
    }

    [Fact]
    public void Platforms_hidden_hide_the_platform_and_its_label_and_keep_the_terrain()
    {
        var (f, t, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["category"] = "platforms", ["value"] = Hidden });
        Assert.True(Hides(f, plan, pad));
        Assert.False(Hides(f, plan, t));
        Assert.Empty(TextsOf(f, plan, pad));
        Assert.Contains(Marks(f, plan), m => m.Owner == t);
        // Another view keeps both.
        var other = NewPlan(f);
        Assert.False(Hides(f, other, pad));
        Assert.Single(TextsOf(f, other, pad));
    }

    [Fact]
    public void Topography_hidden_still_hides_the_platforms_and_their_labels()
    {
        var (f, t, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["category"] = "topography", ["value"] = Hidden });
        Assert.True(Hides(f, plan, t));
        Assert.True(Hides(f, plan, pad));
        Assert.Empty(TextsOf(f, plan, pad));
    }

    [Fact]
    public void Site_levels_hidden_hide_the_label_and_keep_the_platform()
    {
        var (f, _, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["annotation"] = VisibilityGraphics.SiteLevels, ["value"] = Hidden });
        Assert.False(Hides(f, plan, pad));
        Assert.Empty(TextsOf(f, plan, pad));
        // The site plan has its own graphics: still there.
        var site = f.Model.OfClass(Views.Class).Single(v => SitePlans.Of(v) == SitePlans.Situation);
        Assert.Single(TextsOf(f, site.Id, pad));
    }

    [Fact]
    public void A_platform_hidden_by_class_or_with_its_label_off_writes_none()
    {
        var (f, _, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["class"] = IfcClass.EarthworksCut, ["value"] = Hidden });
        Assert.Empty(TextsOf(f, plan, pad));
        var other = NewPlan(f);
        Assert.Single(TextsOf(f, other, pad));
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(pad), ["attrs"] = new JsonObject { [CivilModule.HideLabelKey] = true } });
        Assert.Empty(TextsOf(f, other, pad));
        Assert.False(Hides(f, other, pad));
        // One undo step brings it back.
        f.Session.Undo();
        Assert.Single(TextsOf(f, other, pad));
    }

    [Fact]
    public void A_platform_takes_topographys_pens_and_its_own_over_them()
    {
        var topo = new JsonObject { ["topography"] = new JsonObject { ["projection"] = new JsonObject { ["color"] = "#00aa00", ["pattern"] = "dashed" } } };
        var r = LineStyles.For(topo, null, null, null, 100)!;
        Assert.Equal("#00aa00", r(LineRole.Projection, IfcClass.EarthworksCut, null)!.Color);
        topo["platforms"] = new JsonObject { ["projection"] = new JsonObject { ["color"] = "#aa0000" } };
        r = LineStyles.For(topo, null, null, null, 100)!;
        var line = r(LineRole.Projection, IfcClass.EarthworksCut, null)!;
        Assert.Equal("#aa0000", line.Color);
        Assert.Equal(Dashes.Of("dashed"), line.Dash);
        // The terrain keeps Topography's alone.
        Assert.Equal("#00aa00", r(LineRole.Projection, IfcClass.GeographicElement, null)!.Color);
        // A DXF layer map still reads a platform as Topography, a hardscape as none (the layers it wrote).
        Assert.Equal("topography", LineStyles.ExportCategoryOf(IfcClass.EarthworksCut));
        Assert.Null(LineStyles.ExportCategoryOf(Hardscapes.Class));
    }

    [Fact]
    public void A_halftone_on_topography_still_greys_a_platform()
    {
        var (f, _, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["category"] = "topography", ["value"] = new JsonObject { ["halftone"] = true } });
        var vg = VisibilityGraphics.Of(f.Model, f.Model.Get(plan)!);
        Assert.Equal(vg.HalftoneColor, vg.ColorOf(f.Model.Get(pad)!));
    }

    static string Hardscape(Fixture f, JsonObject a) { a["storeyId"] = f.Storey; return (string)f.Run("civil.addHardscape", a)!["id"]!; }

    [Fact]
    public void A_hardscape_hides_by_its_own_category_and_its_levels_by_site_levels()
    {
        var f = F();
        var flat = Hardscape(f, new JsonObject { ["points"] = Rect(0, 0, 10, 6), ["elevation"] = 1.25, ["type"] = "stoneSlabs" });
        var sloped = Hardscape(f, new JsonObject { ["points"] = Rect(0, 10, 20, 12.4), ["grade"] = "2 %", ["direction"] = 270, ["elevation"] = 1 });
        var plan = NewPlan(f);
        // As before: its level, its fall.
        Assert.Contains(TextsOf(f, plan, flat), x => x.Contains("+1.25"));
        Assert.Contains(TextsOf(f, plan, sloped), x => x.Contains("2.0 %"));
        var hatch = Marks(f, plan).Count(m => m.Owner == null && m.Lines.Any(l => l.Layer == CivilModule.HardscapeLayer));
        Assert.Equal(2, hatch);
        Assert.Equal("hardscapes", ReferenceLayers.CategoryOf(f.Model.Get(flat)!));

        // Site levels hidden: the labels go, the hardscapes and their paving stay.
        Graphics(f, plan, new JsonObject { ["annotation"] = VisibilityGraphics.SiteLevels, ["value"] = Hidden });
        Assert.Empty(TextsOf(f, plan, flat));
        Assert.Empty(TextsOf(f, plan, sloped));
        // The fall's arrow goes with its text.
        Assert.DoesNotContain(Marks(f, plan), m => m.Owner == sloped && VisibilityGraphics.AnnotationOf(f.Model.Get(sloped)!, m) == VisibilityGraphics.SiteLevels);
        Assert.False(Hides(f, plan, flat));
        Assert.Equal(2, Marks(f, plan).Count(m => m.Owner == null && m.Lines.Any(l => l.Layer == CivilModule.HardscapeLayer)));

        // Hardscapes hidden in another view: the hardscapes, their labels and their paving go.
        var other = NewPlan(f);
        Graphics(f, other, new JsonObject { ["category"] = "hardscapes", ["value"] = Hidden });
        Assert.True(Hides(f, other, flat));
        Assert.Empty(TextsOf(f, other, flat));
        Assert.DoesNotContain(Marks(f, other), m => m.Lines.Any(l => l.Layer == CivilModule.HardscapeLayer));

        // Topography hidden leaves them, as before (they had no category).
        var third = NewPlan(f);
        Graphics(f, third, new JsonObject { ["category"] = "topography", ["value"] = Hidden });
        Assert.False(Hides(f, third, flat));
        Assert.Contains(TextsOf(f, third, flat), x => x.Contains("+1.25"));
    }

    [Fact]
    public void A_view_style_graphics_set_hides_them_in_every_view_that_takes_it()
    {
        var (f, _, pad) = Platform();
        var plan = NewPlan(f);
        Graphics(f, plan, new JsonObject { ["annotation"] = VisibilityGraphics.SiteLevels, ["value"] = Hidden });
        var set = (string)f.Run("view.saveGraphicsSet", new JsonObject { ["id"] = plan, ["name"] = "No site levels" })!["id"]!;
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["graphicsSet"] = set });
        var fresh = NewPlan(f);
        Assert.Empty(TextsOf(f, fresh, pad));
    }

    [Fact]
    public void The_dialog_lists_the_new_categories_their_parent_and_the_annotation()
    {
        var (f, _, _) = Platform();
        var info = (JsonObject)f.Session.Query("view.visibility", new JsonObject { ["id"] = NewPlan(f) })!;
        var cats = info["categories"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Contains("platforms", cats);
        Assert.Contains("hardscapes", cats);
        Assert.Equal("topography", (string?)info["parents"]?["platforms"]);
        Assert.Contains(VisibilityGraphics.SiteLevels, info["annotations"]!.AsArray().Select(x => (string)x!));
    }
}
