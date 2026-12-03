using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Host;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// What topologicpy needs of Lapin (docs/python.md, *Using topologicpy*; decision 1029): <c>element.bodies</c>, the
/// elements' exact planar faces (a wall's, a room's, a storey's elements), and Preferences → Python's list of the Pythons
/// on this computer (<see cref="PythonFinder"/>): conda's environments, pyenv's, virtual environments and those used before.
/// </summary>
public sealed class TopologicTests : IDisposable
{
    readonly string _home = Directory.CreateTempSubdirectory("lapin-pythons-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_home, true); } catch (IOException) { }
    }

    /// <summary>The volume a closed set of faces holds (the divergence theorem over each face's area vector, holes taken out).</summary>
    static double Volume(JsonObject part)
    {
        var v = ((JsonArray)part["vertices"]!).Select(p => new Vec3((double)p![0]!, (double)p[1]!, (double)p[2]!)).ToArray();
        double total = 0;
        foreach (var f in (JsonArray)part["faces"]!)
        {
            var rings = new List<int[]> { ((JsonArray)f!["outer"]!).Select(i => (int)i!).ToArray() };
            if (f["holes"] is JsonArray holes) rings.AddRange(holes.Select(h => ((JsonArray)h!).Select(i => (int)i!).ToArray()));
            foreach (var ring in rings)
            {
                var pts = ring.Select(i => v[i]).ToList();
                total += Vec3.Dot(pts[0], VecMath.NewellNormal(pts));  // Newell's vector: as long as the ring's area
            }
        }
        return total / 3;
    }

    [Fact]
    public void Element_bodies_are_exact_planar_faces_closed_and_rooms_and_storeys_come_too()
    {
        var f = new Fixture();
        var walls = new[] { ((0.0, 0.0), (5.0, 0.0)), ((5.0, 0.0), (5.0, 4.0)), ((5.0, 4.0), (0.0, 4.0)), ((0.0, 4.0), (0.0, 0.0)) }
            .Select(w => f.Wall(w.Item1.Item1, w.Item1.Item2, w.Item2.Item1, w.Item2.Item2)).ToList();
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;

        var r = (JsonObject)f.Session.Query("element.bodies", new JsonObject { ["ids"] = new JsonArray(walls[0], room, "no-such-id") })!;
        var elements = ((JsonArray)r["elements"]!).Select(e => (JsonObject)e!).ToList();
        Assert.Equal([walls[0], room], elements.Select(e => (string)e["id"]!));
        Assert.Equal(["no-such-id"], ((JsonArray)r["unknownIds"]!).Select(x => (string)x!));
        Assert.Equal("IfcSpace", (string)elements[1]["ifcClass"]!);
        Assert.Equal(f.Storey, (string)elements[1]["storey"]!);

        // Polygons, not triangles: a straight wall's layer is a box of six faces; each part closed (its volume positive).
        foreach (var part in ((JsonArray)elements[0]["parts"]!).Select(p => (JsonObject)p!))
        {
            Assert.True(((JsonArray)part["faces"]!).Any(x => ((JsonArray)x!["outer"]!).Count >= 4), "the faces are polygons");
            Assert.True(Volume(part) > 0, "the faces close round the part, facing out");
        }
        // The room: its air, from the walls' inner faces up to its height, as its own quantities say.
        var air = ((JsonArray)elements[1]["parts"]!).Sum(p => Volume((JsonObject)p!));
        var qs = f.Session.Quantities(room).SelectMany(s => s.Quantities).ToList();
        var net = qs.First(q => q.Name == "NetVolume").Value;
        Assert.InRange(air, net * 0.999, net * 1.001);

        // The storey brings its walls and its room.
        var all = (JsonObject)f.Session.Query("element.bodies", new JsonObject { ["ids"] = new JsonArray(f.Storey) })!;
        var ids = ((JsonArray)all["elements"]!).Select(e => (string)e!["id"]!).ToHashSet();
        Assert.Superset(new HashSet<string>([.. walls, room]), ids);
        Assert.Throws<CommandException>(() => f.Session.Query("element.bodies", new JsonObject()));
    }

    [Fact]
    public void Set_body_sets_the_programs_values_with_the_body_in_one_undo_step()
    {
        var f = new Fixture();
        JsonObject Box(double a) => new()
        {
            ["faces"] = new JsonArray(
                Ring([0, 0, 0], [0, 1, 0], [a, 1, 0], [a, 0, 0]), Ring([0, 0, 1], [a, 0, 1], [a, 1, 1], [0, 1, 1]),
                Ring([0, 0, 0], [a, 0, 0], [a, 0, 1], [0, 0, 1]), Ring([a, 0, 0], [a, 1, 0], [a, 1, 1], [a, 0, 1]),
                Ring([a, 1, 0], [0, 1, 0], [0, 1, 1], [a, 1, 1]), Ring([0, 1, 0], [0, 0, 0], [0, 0, 1], [0, 1, 1])),
        };
        static JsonObject Ring(params double[][] pts) => new() { ["outer"] = new JsonArray([.. pts.Select(p => (JsonNode)new JsonArray(p[0], p[1], p[2]))]) };
        var id = (string)f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcMember", ["body"] = Box(1), ["attrs"] = new JsonObject { ["zone"] = 1 } })!["id"]!;
        JsonNode? Extra() => f.Model.Get(id)!.Attrs[ExternalBodies.ExtraKey];

        f.Run("element.setBody", new JsonObject { ["id"] = id, ["body"] = Box(2) });
        Assert.Equal(1, (int)Extra()!["zone"]!);
        f.Run("element.setBody", new JsonObject { ["id"] = id, ["body"] = Box(3), ["attrs"] = new JsonObject { ["zone"] = 2 } });
        Assert.Equal(2, (int)Extra()!["zone"]!);
        f.Session.Undo();
        Assert.Equal(1, (int)Extra()!["zone"]!);
        f.Run("element.setBody", new JsonObject { ["id"] = id, ["body"] = Box(1), ["attrs"] = null });
        Assert.Null(Extra());
        Assert.ThrowsAny<Exception>(() => f.Run("element.setBody", new JsonObject { ["id"] = id, ["body"] = Box(1), ["attrs"] = 5 }));
    }

    static void Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
    }

    [Fact]
    public void Preferences_lists_conda_mamba_pyenv_venvs_and_the_pythons_used_before()
    {
        var bin = (string prefix) => Path.Combine(prefix, "bin", "python");
        Touch(bin(Path.Combine(_home, "miniconda3")));
        Touch(bin(Path.Combine(_home, "miniconda3", "envs", "topology")));
        Touch(bin(Path.Combine(_home, "micromamba", "envs", "geo")));
        Touch(bin(Path.Combine(_home, ".local", "share", "mamba", "envs", "mm")));
        Touch(bin(Path.Combine(_home, ".pyenv", "versions", "3.12.4")));
        Touch(bin(Path.Combine(_home, ".virtualenvs", "bim")));
        var elsewhere = Path.Combine(_home, "work", "env");
        Touch(bin(elsewhere));
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_home, ".conda")).FullName, "environments.txt"), elsewhere + "\n" + Path.Combine(_home, "miniconda3", "envs", "topology") + "\n");
        var used = Path.Combine(_home, "project", ".venv", "bin", "python");
        Touch(used);

        var list = PythonFinder.Candidates(_home, [used, Path.Combine(_home, "gone", "python")], [], windows: false);
        var mine = list.Where(c => c.Path.StartsWith(_home, StringComparison.Ordinal)).ToList();
        Assert.Contains(mine, c => c.Source == "conda" && c.Env == "base");
        Assert.Contains(mine, c => c.Source == "conda" && c.Env == "topology");
        Assert.Contains(mine, c => c.Source == "conda" && c.Env == "geo");
        Assert.Contains(mine, c => c.Source == "conda" && c.Env == "mm");
        Assert.Contains(mine, c => c.Source == "conda" && c.Path == bin(elsewhere));
        Assert.Contains(mine, c => c.Source == "pyenv" && c.Env == "3.12.4");
        Assert.Contains(mine, c => c.Source == "venv" && c.Env == "bim");
        Assert.Contains(mine, c => c.Source == "used before" && c.Path == used);
        // Each once (environments.txt names topology again), only what exists.
        Assert.Single(mine, c => c.Env == "topology");
        Assert.DoesNotContain(mine, c => c.Path.Contains("gone", StringComparison.Ordinal));
    }

    [Fact]
    public void A_python_used_is_remembered_first_and_only_once()
    {
        PythonFinder.Remember(_home, "/a/bin/python");
        PythonFinder.Remember(_home, "/b/bin/python");
        PythonFinder.Remember(_home, "/a/bin/python");
        PythonFinder.Remember(_home, "python3");
        Assert.Equal(["/a/bin/python", "/b/bin/python"], PythonFinder.Used(_home));
    }

    [Fact]
    public async Task The_list_gives_each_python_its_version_and_whether_it_is_usable()
    {
        var r = await PythonFinder.List(_home, refresh: true);
        var rows = ((JsonArray)r["pythons"]!).Select(x => (JsonObject)x!).ToList();
        Assert.Equal("3.11", (string)r["minimum"]!);
        foreach (var row in rows)
        {
            var v = Version.Parse((string)row["version"]!);
            Assert.Equal(v >= ScriptHost.Minimum, (bool)row["usable"]!);
            Assert.False(string.IsNullOrEmpty((string?)row["executable"]));
        }
        Assert.Equal(rows.Count, rows.Select(x => (string)x["executable"]!).Distinct().Count());
    }
}
