using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Platform;
using Lapin.Platform.Lighting;

namespace Lapin.Engine.Tests;

/// <summary>
/// The GLB's lights and cameras (docs/plan-render-bridge.md, R1; the file part of S6 in docs/plan-render.md): the elements'
/// lights as KHR_lights_punctual in the units the extension asks (candela, the colour from the kelvin, the cone's half
/// angles), a panel as a spot with a note, those off or hidden left out; the saved 3D views' cameras looking at their
/// targets from where the 3D view stands them after the turn to Y up; the origin as the geometry's; the sun when asked.
/// </summary>
public sealed class MeshLightsCamerasTests
{
    sealed record Project(Fixture F, string Spot, string Point, string Area, string Off, string Hidden, string Street, string Axo);

    /// <summary>Five walls, four lit (a spot, a point, a panel, one more point) and one switched off; two saved 3D views, one orthographic; the base point moved.</summary>
    static Project Make()
    {
        var f = new Fixture();
        f.Run("project.location", new JsonObject { ["base"] = new JsonObject { ["x"] = 10, ["y"] = 20, ["elevation"] = 1 } });
        var spot = f.Wall(0, 0, 4, 0);
        var point = f.Wall(0, 4, 4, 4);
        var area = f.Wall(6, 0, 6, 4);
        var off = f.Wall(8, 0, 8, 4);
        var hidden = f.Wall(10, 0, 10, 4);
        void Light(string id, JsonObject o) { o["ids"] = new JsonArray(id); f.Run("light.set", o); }
        Light(spot, new JsonObject { ["kind"] = "spot", ["lumens"] = 650, ["kelvin"] = 2700, ["beam"] = 36, ["field"] = 50 });
        Light(point, new JsonObject { ["kind"] = "point", ["lumens"] = 1000, ["kelvin"] = 4000 });
        Light(area, new JsonObject { ["kind"] = "area", ["lumens"] = 3000, ["kelvin"] = 5000, ["width"] = 0.6, ["length"] = 0.6 });
        Light(off, new JsonObject { ["kind"] = "point", ["lumens"] = 900, ["on"] = false });
        Light(hidden, new JsonObject { ["kind"] = "point", ["lumens"] = 800 });
        string View(string name, JsonObject camera) => (string)f.Run("view.create", new JsonObject { ["kind"] = "3d", ["name"] = name, ["camera"] = camera })!["id"]!;
        var street = View("Street", new JsonObject { ["azimuth"] = 0.7, ["pitch"] = -0.4, ["distance"] = 25, ["target"] = new JsonArray(2, 1, 1.5), ["fov"] = 50, ["aspect"] = 1.5 });
        var axo = View("Axo", new JsonObject { ["azimuth"] = -2.3, ["pitch"] = -0.6, ["distance"] = 40, ["target"] = new JsonArray(0, 0, 0), ["ortho"] = true, ["aspect"] = 2 });
        return new(f, spot, point, area, off, hidden, street, axo);
    }

    /// <summary>The export as project.exportMesh takes it (its defaults: lights and cameras on), the hidden wall hidden.</summary>
    static (JsonElement Root, byte[] Bin, MeshExportResult Result) Export(Project p, JsonObject? args = null)
    {
        args ??= new JsonObject();
        args["hidden"] ??= new JsonArray(p.Hidden);
        var (bytes, result) = MeshExport.Write(p.F.Session, MeshExportOptions.From(args));
        var (doc, bin) = GltfWriter.ReadGlb(bytes);
        return (doc.RootElement.Clone(), bin, result);
    }

    static IEnumerable<JsonElement> Arr(JsonElement e, string name) => e.TryGetProperty(name, out var a) ? a.EnumerateArray() : [];

    static JsonElement[] LightsOf(JsonElement root) =>
        root.TryGetProperty("extensions", out var x) && x.TryGetProperty("KHR_lights_punctual", out var k) ? [.. k.GetProperty("lights").EnumerateArray()] : [];

    static bool Declared(JsonElement root) => Arr(root, "extensionsUsed").Any(x => x.GetString() == "KHR_lights_punctual");

    static JsonElement NodeNamed(JsonElement root, string name) => Arr(root, "nodes").Single(n => n.GetProperty("name").GetString() == name);

    static double[] Vec(JsonElement n, string key) => [.. n.GetProperty(key).EnumerateArray().Select(v => v.GetDouble())];

    /// <summary>A vector turned by a quaternion (x, y, z, w).</summary>
    static Vec3 Rotate(double[] q, Vec3 v)
    {
        var u = new Vec3(q[0], q[1], q[2]);
        var t = 2 * Vec3.Cross(u, v);
        return v + q[3] * t + Vec3.Cross(u, t);
    }

    static Vec3 YUp(Vec3 v) => new(v.X, v.Z, -v.Y);

    static void Near(Vec3 expected, Vec3 actual, double tol)
    {
        Assert.True((expected - actual).Length < tol, $"expected {expected}, got {actual}");
    }

    /// <summary>The light of an element's node: its index in the extension's list.</summary>
    static int LightIndex(JsonElement node) => node.GetProperty("extensions").GetProperty("KHR_lights_punctual").GetProperty("light").GetInt32();

    [Fact]
    public void The_lights_go_as_KHR_lights_punctual_in_candela_with_their_colour_and_cone()
    {
        var p = Make();
        var (root, _, result) = Export(p);
        Assert.True(Declared(root));
        var lights = LightsOf(root);
        // The spot, the point and the panel: the light switched off and the hidden wall's left out.
        Assert.Equal(3, lights.Length);
        Assert.DoesNotContain(Arr(root, "nodes"), n => n.GetProperty("name").GetString() == "Light " + p.Off);
        Assert.DoesNotContain(Arr(root, "nodes"), n => n.GetProperty("name").GetString() == "Light " + p.Hidden);

        JsonElement Of(string id) => lights[LightIndex(NodeNamed(root, "Light " + id))];
        void Colour(JsonElement l, double kelvin)
        {
            var (r, g, b) = Kelvin.Rgb(kelvin);
            var c = Vec(l, "color");
            Assert.Equal(r, c[0], 5); Assert.Equal(g, c[1], 5); Assert.Equal(b, c[2], 5);
        }

        var spot = Of(p.Spot);
        Assert.Equal("spot", spot.GetProperty("type").GetString());
        Assert.Equal(650 / (2 * Math.PI * (1 - Math.Cos(25 * Math.PI / 180))), spot.GetProperty("intensity").GetDouble(), 3);
        Assert.Equal(18 * Math.PI / 180, spot.GetProperty("spot").GetProperty("innerConeAngle").GetDouble(), 9);
        Assert.Equal(25 * Math.PI / 180, spot.GetProperty("spot").GetProperty("outerConeAngle").GetDouble(), 9);
        Colour(spot, 2700);

        var point = Of(p.Point);
        Assert.Equal("point", point.GetProperty("type").GetString());
        Assert.Equal(1000 / (4 * Math.PI), point.GetProperty("intensity").GetDouble(), 3);
        Assert.False(point.TryGetProperty("spot", out _));
        Colour(point, 4000);

        // A panel: a spot over the half sphere it lights, its lumens in it, with a note.
        var area = Of(p.Area);
        Assert.Equal("spot", area.GetProperty("type").GetString());
        Assert.Equal(3000 / (2 * Math.PI), area.GetProperty("intensity").GetDouble(), 3);
        Assert.Equal(Math.PI / 2, area.GetProperty("spot").GetProperty("outerConeAngle").GetDouble(), 9);
        Assert.Equal(0, area.GetProperty("spot").GetProperty("innerConeAngle").GetDouble());
        Colour(area, 5000);
        Assert.Contains(result.Notes, n => n.StartsWith("1 area light written as spot", StringComparison.Ordinal));

        // Every cone as glTF asks: 0 ≤ inner < outer ≤ π/2.
        foreach (var l in lights.Where(l => l.GetProperty("type").GetString() == "spot"))
        {
            var (inner, outer) = (l.GetProperty("spot").GetProperty("innerConeAngle").GetDouble(), l.GetProperty("spot").GetProperty("outerConeAngle").GetDouble());
            Assert.InRange(inner, 0, outer - 1e-9);
            Assert.True(outer <= Math.PI / 2);
        }
    }

    [Fact]
    public void A_light_hangs_under_its_element_where_the_view_places_it_aimed_as_it_is()
    {
        var p = Make();
        var (root, _, _) = Export(p);
        var sources = Lights.Sources(p.F.Session.Reader).ToDictionary(s => s.ElementId);
        var origin = new Vec3(10, 20, 1);
        foreach (var id in new[] { p.Spot, p.Point, p.Area })
        {
            var index = Arr(root, "nodes").Select((n, i) => (n, i)).Single(x => x.n.GetProperty("name").GetString() == "Light " + id).i;
            var element = Arr(root, "nodes").Single(n => n.TryGetProperty("extras", out var x) && x.TryGetProperty("globalId", out var g) && g.GetString() == id && x.TryGetProperty("ifcClass", out _));
            Assert.Contains(index, element.GetProperty("children").EnumerateArray().Select(c => c.GetInt32()));
            var node = Arr(root, "nodes").ElementAt(index);
            var t = Vec(node, "translation");
            Near(YUp(sources[id].Position - origin), new Vec3(t[0], t[1], t[2]), 1e-6);
            if (node.TryGetProperty("rotation", out _))
                Near(YUp(sources[id].Aim), Rotate(Vec(node, "rotation"), new Vec3(0, 0, -1)), 1e-6);
        }
    }

    [Fact]
    public void The_saved_3d_views_go_as_cameras_looking_at_their_targets()
    {
        var p = Make();
        var (root, _, _) = Export(p);
        var cameras = Arr(root, "cameras").ToArray();
        Assert.Equal(2, cameras.Length);
        var origin = new Vec3(10, 20, 1);

        var street = NodeNamed(root, "Street");
        var cam = cameras[street.GetProperty("camera").GetInt32()];
        Assert.Equal("Street", cam.GetProperty("name").GetString());
        Assert.Equal("perspective", cam.GetProperty("type").GetString());
        Assert.Equal(50 * Math.PI / 180, cam.GetProperty("perspective").GetProperty("yfov").GetDouble(), 9);
        Assert.Equal(1.5, cam.GetProperty("perspective").GetProperty("aspectRatio").GetDouble(), 9);
        Assert.Equal(0.05, cam.GetProperty("perspective").GetProperty("znear").GetDouble(), 9);
        Assert.Equal(p.Street, street.GetProperty("extras").GetProperty("viewId").GetString());
        // Where the 3D view stands it (camera.ts: the target less the look times the distance), Y up, from the base point.
        var look = new Vec3(Math.Cos(0.7) * Math.Cos(-0.4), Math.Sin(0.7) * Math.Cos(-0.4), Math.Sin(-0.4));
        var target = new Vec3(2, 1, 1.5) - origin;
        var eye = target - look * 25;
        var t = Vec(street, "translation");
        Near(YUp(eye), new Vec3(t[0], t[1], t[2]), 1e-6);
        var q = Vec(street, "rotation");
        // glTF's camera looks down its −Z: at the target; its +Y up (no roll), its +X level.
        var forward = Rotate(q, new Vec3(0, 0, -1));
        Near(YUp(target - eye).Normalized(), forward, 1e-6);
        Near(YUp(target - eye).Normalized(), (YUp(target) - new Vec3(t[0], t[1], t[2])).Normalized(), 1e-6);
        Assert.True(Rotate(q, new Vec3(0, 1, 0)).Y > 0);
        Assert.Equal(0, Rotate(q, new Vec3(1, 0, 0)).Y, 6);

        var axo = NodeNamed(root, "Axo");
        var ortho = cameras[axo.GetProperty("camera").GetInt32()];
        Assert.Equal("orthographic", ortho.GetProperty("type").GetString());
        var ymag = 40 * Math.Tan(45 * Math.PI / 360);
        Assert.Equal(ymag, ortho.GetProperty("orthographic").GetProperty("ymag").GetDouble(), 9);
        Assert.Equal(ymag * 2, ortho.GetProperty("orthographic").GetProperty("xmag").GetDouble(), 9);
        Assert.True(ortho.GetProperty("orthographic").GetProperty("zfar").GetDouble() > ortho.GetProperty("orthographic").GetProperty("znear").GetDouble());
        var axoLook = new Vec3(Math.Cos(-2.3) * Math.Cos(-0.6), Math.Sin(-2.3) * Math.Cos(-0.6), Math.Sin(-0.6));
        Near(YUp(axoLook), Rotate(Vec(axo, "rotation"), new Vec3(0, 0, -1)), 1e-6);

        // Under the project, beside the building: the root's offset carries them as it carries the geometry.
        var children = Arr(root, "nodes").First().GetProperty("children").EnumerateArray().Select(c => Arr(root, "nodes").ElementAt(c.GetInt32()).GetProperty("name").GetString()).ToList();
        Assert.Contains("Street", children);
        Assert.Contains("Axo", children);
    }

    [Fact]
    public void Lights_and_cameras_move_with_the_origin_as_the_geometry_does()
    {
        var p = Make();
        var (based, baseBin, _) = Export(p);
        var (inner, innerBin, _) = Export(p, new JsonObject { ["origin"] = "internal" });
        // The geometry's shift: a wall's lowest corner.
        static double[] Min(JsonElement root, string id)
        {
            var node = Arr(root, "nodes").Single(n => n.TryGetProperty("extras", out var x) && x.TryGetProperty("globalId", out var g) && g.GetString() == id && x.TryGetProperty("ifcClass", out _));
            var mesh = Arr(root, "meshes").ElementAt(node.GetProperty("mesh").GetInt32());
            var position = mesh.GetProperty("primitives")[0].GetProperty("attributes").GetProperty("POSITION").GetInt32();
            return [.. Arr(root, "accessors").ElementAt(position).GetProperty("min").EnumerateArray().Select(v => v.GetDouble())];
        }
        var (a, b) = (Min(based, p.Spot), Min(inner, p.Spot));
        var shift = new Vec3(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
        Near(YUp(new Vec3(10, 20, 1)), shift, 1e-4);
        foreach (var name in new[] { "Light " + p.Spot, "Light " + p.Point, "Street", "Axo" })
        {
            var (x, y) = (Vec(NodeNamed(based, name), "translation"), Vec(NodeNamed(inner, name), "translation"));
            Near(shift, new Vec3(y[0] - x[0], y[1] - x[1], y[2] - x[2]), 1e-4);
        }
    }

    [Fact]
    public void Nothing_of_it_when_asked_not_to_and_the_extension_only_with_lights()
    {
        var p = Make();
        var (root, _, _) = Export(p, new JsonObject { ["lights"] = false, ["cameras"] = false });
        Assert.False(Declared(root));
        Assert.False(root.TryGetProperty("extensions", out _));
        Assert.False(root.TryGetProperty("cameras", out _));
        Assert.DoesNotContain(Arr(root, "nodes"), n => n.TryGetProperty("camera", out _) || n.TryGetProperty("extensions", out _));

        // A model without lights: its cameras go, the extension is not declared.
        var f = new Fixture();
        f.Wall(0, 0, 4, 0);
        f.Run("view.create", new JsonObject { ["kind"] = "3d", ["name"] = "Only", ["camera"] = new JsonObject { ["azimuth"] = 0, ["pitch"] = -0.3, ["distance"] = 10, ["target"] = new JsonArray(0, 0, 0) } });
        var (doc, _) = GltfWriter.ReadGlb(MeshExport.Write(f.Session, MeshExportOptions.From(new JsonObject())).Bytes);
        Assert.False(Declared(doc.RootElement));
        Assert.Single(Arr(doc.RootElement, "cameras"));
        // Its default field of view, the 3D view's 45°, and no aspect it does not know.
        var cam = Arr(doc.RootElement, "cameras").Single().GetProperty("perspective");
        Assert.Equal(Math.PI / 4, cam.GetProperty("yfov").GetDouble(), 9);
        Assert.False(cam.TryGetProperty("aspectRatio", out _));

        // The other formats carry none: the options are glTF's.
        var usda = System.Text.Encoding.UTF8.GetString(MeshExport.Write(p.F.Session, MeshExportOptions.From(new JsonObject { ["format"] = "usda" })).Bytes);
        Assert.DoesNotContain("Light", usda.Replace("Lighting", ""), StringComparison.Ordinal);
    }

    [Fact]
    public void The_names_stay_from_one_export_to_the_next()
    {
        var p = Make();
        static List<string> Names(JsonElement root) => [.. Arr(root, "nodes").Select(n => n.GetProperty("name").GetString()!).Where(n => n.StartsWith("Light ", StringComparison.Ordinal) || n is "Street" or "Axo")];
        var first = Names(Export(p).Root);
        // Something else changes in between: a wall more.
        p.F.Wall(0, 8, 4, 8);
        var second = Names(Export(p).Root);
        Assert.Equal(5, first.Count);
        Assert.Equal(first.Order(), second.Order());
        Assert.Contains("Light " + p.Spot, first);
        Assert.Equal(LightsOf(Export(p).Root).Select(l => l.GetProperty("name").GetString()).Order(), first.Where(n => n.StartsWith("Light ", StringComparison.Ordinal)).Order());
    }

    [Fact]
    public void The_sun_when_asked_is_a_directional_light_from_where_it_stands()
    {
        var p = Make();
        var (root, _, result) = Export(p, new JsonObject { ["sun"] = true, ["sunDate"] = "2026-06-21", ["sunHour"] = 13 });
        var node = NodeNamed(root, "Sun");
        var sun = LightsOf(root)[LightIndex(node)];
        Assert.Equal("directional", sun.GetProperty("type").GetString());
        Assert.Equal(MeshLights.SunLux, sun.GetProperty("intensity").GetDouble());
        Assert.False(node.TryGetProperty("translation", out _));
        var (lon, lat, _) = Sun.Place(p.F.Model);
        var pos = Sun.At(Sun.Utc(new DateOnly(2026, 6, 21), 13, Sun.ZoneOf(lon), Sun.InEurope(lon, lat)), lat, lon);
        var toward = Sun.Direction(p.F.Model, pos);
        // The light travels from the sun: the node's −Z away from it.
        Near(YUp(-toward), Rotate(Vec(node, "rotation"), new Vec3(0, 0, -1)), 1e-6);
        Assert.Contains(result.Notes, n => n.StartsWith("The sun of 2026-06-21 at 13:00", StringComparison.Ordinal));
        // Not without asking, and none at night.
        Assert.DoesNotContain(Arr(Export(p).Root, "nodes"), n => n.GetProperty("name").GetString() == "Sun");
        var (night, _, nightResult) = Export(p, new JsonObject { ["sun"] = true, ["sunDate"] = "2026-12-21", ["sunHour"] = 2 });
        Assert.DoesNotContain(Arr(night, "nodes"), n => n.GetProperty("name").GetString() == "Sun");
        Assert.Contains(nightResult.Notes, n => n.Contains("the file has no sun", StringComparison.Ordinal));
    }

    [Fact]
    public void The_file_keeps_to_the_spec_bounds_indices_and_declarations()
    {
        var p = Make();
        var (root, bin, _) = Export(p, new JsonObject { ["sun"] = true, ["sunDate"] = "2026-06-21", ["sunHour"] = 13 });
        var accessors = Arr(root, "accessors").ToArray();
        var views = Arr(root, "bufferViews").ToArray();
        // Every POSITION with its bounds, and the bounds the data's.
        foreach (var prim in Arr(root, "meshes").SelectMany(m => Arr(m, "primitives")))
        {
            var a = accessors[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
            var v = views[a.GetProperty("bufferView").GetInt32()];
            var (offset, count) = (v.GetProperty("byteOffset").GetInt32(), a.GetProperty("count").GetInt32());
            var data = Enumerable.Range(0, count * 3).Select(i => BitConverter.ToSingle(bin, offset + i * 4)).ToArray();
            var (min, max) = (Vec(a, "min"), Vec(a, "max"));
            for (var k = 0; k < 3; k++)
            {
                var axis = Enumerable.Range(0, count).Select(i => (double)data[i * 3 + k]).ToArray();
                Assert.Equal(axis.Min(), min[k], 4);
                Assert.Equal(axis.Max(), max[k], 4);
            }
        }
        // The extension declared, every light and camera a node points at there, each light and camera used once.
        Assert.True(Declared(root));
        var lights = LightsOf(root);
        var cameras = Arr(root, "cameras").ToArray();
        var usedLights = Arr(root, "nodes").Where(n => n.TryGetProperty("extensions", out _)).Select(LightIndex).ToList();
        var usedCameras = Arr(root, "nodes").Where(n => n.TryGetProperty("camera", out _)).Select(n => n.GetProperty("camera").GetInt32()).ToList();
        Assert.Equal(Enumerable.Range(0, lights.Length), usedLights.Order());
        Assert.Equal(Enumerable.Range(0, cameras.Length), usedCameras.Order());
        foreach (var l in lights)
        {
            Assert.Contains(l.GetProperty("type").GetString(), new[] { "point", "spot", "directional" });
            Assert.True(l.GetProperty("intensity").GetDouble() > 0);
        }
        // Rotations are unit quaternions; every node reached once from the scene.
        foreach (var n in Arr(root, "nodes").Where(n => n.TryGetProperty("rotation", out _)))
        {
            var q = Vec(n, "rotation");
            Assert.Equal(1, Math.Sqrt(q.Sum(x => x * x)), 6);
        }
        var nodes = Arr(root, "nodes").ToArray();
        var seen = new int[nodes.Length];
        void Walk(int i) { seen[i]++; foreach (var c in Arr(nodes[i], "children")) Walk(c.GetInt32()); }
        foreach (var r in Arr(root, "scenes").Single().GetProperty("nodes").EnumerateArray()) Walk(r.GetInt32());
        Assert.All(seen, s => Assert.Equal(1, s));
    }
}
