using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Platform;
using Lapin.Platform.Lighting;

namespace Lapin.Engine.Tests;

/// <summary>
/// EULUMDAT files (.ldt, forum topic 660, decision 5067), read into the same profile as an IES file: samples written here after
/// the public description of the format (one value a line: the header, the lamp sets, the direct ratios, the C and gamma
/// angles, the intensities in cd per 1000 lm for the planes the symmetry needs), CC0.
/// </summary>
public class EulumdatTests
{
    /// <summary>A EULUMDAT file of <paramref name="isym"/>, its <paramref name="mc"/> C planes evenly round and its gamma angles, the intensities given by plane (cd/klm).</summary>
    internal static string Ldt(int isym, int mc, double[] gammas, double[][] planes, double flux = 1000, double lor = 80, string colour = "3000K", double factor = 1, string decimalSep = ".")
    {
        string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture).Replace(".", decimalSep);
        var b = new StringBuilder();
        void L(object v) => b.Append(v is double d ? N(d) : v.ToString()).Append("\r\n");
        L("Lapin test file (hand-written, CC0)");
        L(isym == 1 ? 1 : 3); L(isym); L(mc); L(N(360.0 / mc)); L(gammas.Length); L(N(gammas.Length > 1 ? gammas[1] - gammas[0] : 0));
        L("TR-0001"); L("Test luminaire"); L("LDL-1"); L("test.ldt"); L("29.12.2026");
        foreach (var v in new double[] { 200, 0, 100, 150, 0, 0, 0, 0, 0 }) L(v);
        L(100.0); L(lor); L(factor); L(0.0);
        L(1); L(1); L("LED"); L(flux); L(colour); L("1B"); L(12.0);
        for (var i = 0; i < 10; i++) L(0.5);
        for (var i = 0; i < mc; i++) L(i * 360.0 / mc);
        foreach (var g in gammas) L(g);
        foreach (var p in planes) foreach (var v in p) L(v);
        return b.ToString();
    }

    static readonly double[] Quarter = [0, 15, 30, 45, 60, 75, 90];

    /// <summary>A rotationally symmetric downlight: I(γ) = I₀ cos γ in cd/klm, I₀ = 1000 · 0.8 / π so its output is 80 % of its lamps' 1000 lm.</summary>
    static string Cosine(double flux = 1000, string sep = ".") =>
        Ldt(1, 24, [.. Enumerable.Range(0, 19).Select(i => i * 5.0)], [[.. Enumerable.Range(0, 19).Select(i => Math.Round(800 / Math.PI * Math.Cos(i * 5 * Math.PI / 180), 3))]], flux, decimalSep: sep);

    [Fact]
    public void Its_header_lamps_and_colour_are_read()
    {
        var d = LdtData.Parse(Cosine(), out var error)!;
        Assert.Null(error);
        Assert.Equal(1, d.Symmetry);
        Assert.Equal(24, d.CAngles.Length);
        Assert.Equal(19, d.GammaAngles.Length);
        Assert.Equal("Test luminaire", d.Luminaire);
        Assert.Equal(1000, d.LampLumens);
        Assert.Equal(80, d.LightOutputRatio);
        Assert.Equal(3000, d.Kelvin);
        Assert.Equal(12, d.Watts);
        Assert.Single(d.Planes);
        // An 830 lamp: 3000 K.
        Assert.Equal(3000, LdtData.Parse(Ldt(1, 1, Quarter, [[100, 90, 80, 70, 60, 50, 0]], colour: "830"), out _)!.Kelvin);
    }

    [Fact]
    public void Its_intensities_are_in_candela_of_the_lamps_flux_and_its_output_is_the_light_output_ratio()
    {
        var d = LdtData.Parse(Cosine(), out _)!;
        Assert.Equal(800 / Math.PI, d.Candela(0, 0), 2);
        Assert.Equal(800 / Math.PI * Math.Cos(Math.PI / 3), d.Candela(60, 123), 2);
        Assert.Equal(0, d.Candela(120, 0));
        Assert.InRange(d.TotalLumens(), 790, 810);
        // Twice the lamps' flux, twice the candela; a decimal comma read as a point (European makers' files).
        Assert.Equal(2 * 800 / Math.PI, LdtData.Parse(Cosine(2000), out _)!.Candela(0, 45), 2);
        Assert.Equal(800 / Math.PI, LdtData.Parse(Cosine(1000, ","), out _)!.Candela(0, 0), 2);
    }

    [Fact]
    public void Its_symmetries_are_expanded()
    {
        double[] g = [0, 90];
        // Isym 2: C 0–180 given, mirrored about that plane.
        var two = LdtData.Parse(Ldt(2, 4, g, [[100, 100], [50, 50], [20, 20]]), out _)!;
        Assert.Equal((100.0, 50.0, 20.0, 50.0), (two.Candela(30, 0), two.Candela(30, 90), two.Candela(30, 180), two.Candela(30, 270)));
        // Isym 3: C 270 → 0 → 90 given, mirrored about the C 90–270 plane (C 180 as C 0).
        var three = LdtData.Parse(Ldt(3, 4, g, [[30, 30], [100, 100], [60, 60]]), out _)!;
        Assert.Equal(100, three.Candela(30, 180), 6);
        Assert.Equal(80, three.Candela(30, 135), 6);
        Assert.Equal(65, three.Candela(30, 225), 6);
        Assert.Equal(30, three.Candela(30, 270), 6);
        // Isym 4: C 0–90 given, mirrored about both planes.
        var four = LdtData.Parse(Ldt(4, 4, g, [[100, 100], [40, 40]]), out _)!;
        Assert.Equal((100.0, 40.0, 100.0, 40.0, 70.0, 70.0), (four.Candela(30, 0), four.Candela(30, 90), four.Candela(30, 180), four.Candela(30, 270), four.Candela(30, 45), four.Candela(30, 135)));
        // Isym 0: every plane, C 315 half way between C 270 and C 0 round again.
        var none = LdtData.Parse(Ldt(0, 4, g, [[100, 100], [0, 0], [0, 0], [300, 300]]), out _)!;
        Assert.Equal(200, none.Candela(30, 315), 6);
    }

    [Fact]
    public void Damaged_files_are_refused_in_plain_words()
    {
        Assert.Null(LdtData.Parse("", out var e1));
        Assert.NotNull(e1);
        Assert.Null(LdtData.Parse("Maker\nnot a number\n", out var e2));
        Assert.Contains("EULUMDAT", e2);
        var cut = Cosine();
        Assert.Null(LdtData.Parse(cut[..(cut.Length / 2)], out var e3));
        Assert.Contains("ends", e3);
        Assert.Null(LightProfile.FromFile("ies:x", "x", "neither", out var e4));
        Assert.Contains("IES", e4);
    }

    [Fact]
    public void An_ldt_file_comes_into_the_project_as_a_profile_as_an_ies_file_does()
    {
        var f = new Fixture();
        var text = Cosine();
        var r = (JsonObject)f.Run("light.addProfile", new JsonObject { ["name"] = "downlight.ldt", ["text"] = text })!;
        var key = (string)r["key"]!;
        Assert.InRange((double)r["lumens"]!, 790, 810);
        Assert.Equal(3000, (double)r["kelvin"]!);
        // The same text again is the same profile.
        Assert.Equal((string)r["id"]!, (string)((JsonObject)f.Run("light.addProfile", new JsonObject { ["name"] = "again.ldt", ["text"] = text })!)["id"]!);
        var p = Lights.Profile(f.Model, key)!;
        Assert.True(p.IsFile);
        // A cosine: half its peak at 60° off the nadir, as the same distribution from an IES file.
        Assert.Equal(0.5, p.Sample(60, 0), 2);
        Assert.Equal(LightProfile.TableSize, ((JsonArray)((JsonObject)f.Session.Query("light.profile", new JsonObject { ["key"] = key })!)["table"]!).Count);
        Assert.Contains(key, ((JsonArray)f.Session.Query("light.profiles", new JsonObject())!).Select(x => (string?)x!["key"]));
    }
}
