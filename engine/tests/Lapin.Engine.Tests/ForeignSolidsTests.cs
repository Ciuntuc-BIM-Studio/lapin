using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Free-form solids from other programs as Studio's (docs/plan-bim-bridge.md AC2): a revolution about a tilted axis (decision 990),
/// made here as a faceted mesh (Archicad's morphs give the same; fixtures/morph holds the upright ones).
/// </summary>
public sealed class ForeignSolidsTests(ITestOutputHelper output)
{
    /// <summary>A profile (radius, along) turned in <paramref name="n"/> facets about an axis through <paramref name="o"/> along <paramref name="a"/>, its ends capped.</summary>
    static (List<Vec3> V, List<(int, int, int)> T) Lathe((double R, double Z)[] profile, int n, Vec3 o, Vec3 a)
    {
        var u = Math.Abs(a.Z) > 1 - 1e-9 ? new Vec3(1, 0, 0) : Vec3.Cross(new Vec3(0, 0, 1), a).Normalized();
        var w = Vec3.Cross(a, u);
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        foreach (var (r, z) in profile)
            for (var k = 0; k < n; k++)
            {
                var ang = 2 * Math.PI * k / n;
                v.Add(o + a * z + u * (r * Math.Cos(ang)) + w * (r * Math.Sin(ang)));
            }
        for (var i = 0; i + 1 < profile.Length; i++)
            for (var k = 0; k < n; k++)
            {
                var (p, q) = (i * n + k, i * n + (k + 1) % n);
                t.Add((p, q, q + n));
                t.Add((p, q + n, p + n));
            }
        var top = (profile.Length - 1) * n;
        for (var k = 1; k + 1 < n; k++) { t.Add((0, k + 1, k)); t.Add((top, top + k, top + k + 1)); }
        return (v, t);
    }

    [Fact]
    public void A_revolution_about_a_tilted_axis_comes_in_as_Studios_revolution_on_a_plane_through_its_axis()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Drafting.DraftingModule(), new StudioModule());
        var axis = new Vec3(Math.Sin(Math.PI / 6), 0, Math.Cos(Math.PI / 6));
        var (v, t) = Lathe([(0.3, 0), (0.4, 0.3), (0.25, 0.7), (0.3, 1.0)], 72, new Vec3(5, 5, 1), axis);
        var mesh = new ForeignMesh([new ForeignMeshPiece("body", v, t)], new Vec2(0, 0), 0, 0, "tilted-vase", null, null);
        var fe = new ForeignElement("", ForeignMesh.SolidClass, null, "Tilted vase", null, f.Storey, [], null, [], null, null, null, null, new JsonObject(), Mesh: mesh);
        string? made = null;
        f.Session.Edit("Recognise", edit => made = new ForeignSolids().Recognize(edit, fe, new RecognitionContext(f.Session.Catalog)));
        var e = f.Model.Get(made!)!;
        Assert.Equal("revolve", e.Str("operation"));
        // Its profile and axis on a plane through the axis.
        var profile = f.Model.Get(e.Str("profile")!)!;
        var view = f.Model.Get(profile.Str("viewId")!)!;
        Assert.Equal(RefPlanes.Kind, view.Str("kind"));
        Assert.Equal(0, Vec3.Dot(RefPlanes.Of(view).Normal, axis), 9);
        // Measured in its axis's frame: Lapin's chords and the 72 facets one turn.
        var file = new MeshBuilder();
        file.V.AddRange(v);
        file.T.AddRange(t);
        var rev = RecognitionFidelity.RevolutionOf([file])!;
        Assert.Equal(1, Vec3.Dot(rev.Axis, axis), 9);
        var native = RecognitionFidelity.Meshes(RecognitionFidelity.NativeGeometry(e, f.Model, f.Session.Catalog));
        var check = RecognitionFidelity.CheckRevolution(e.Id, "IfcBuildingElementProxy", e.Class, e.Name, [file], native, rev, FidelityOptions.Default);
        output.WriteLine($"{check.Reason} box {check.BoxMm} volume {check.Volume} facet {check.FacetMm}");
        Assert.True(check.Pass, check.Reason);
    }
}
