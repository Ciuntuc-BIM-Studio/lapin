using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Package;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>Engine findings of the audit of 24.12.2026 (docs/audit-2026-12-24.md, section 1), the second lot.</summary>
public class AuditEngineB20261224Tests
{
    [Fact]
    public void E17_a_save_hashes_the_file_once_and_copies_it_once()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bases-{Guid.NewGuid():N}.lapin");
        var bytes = RandomNumberGenerator.GetBytes(1 << 20);
        File.WriteAllBytes(path, bytes);
        // A save: the recovery journal starts from the file's hash, then the file is taken (its private copy).
        var sha = PackageBases.Hash(path);
        var b = PackageBases.Keep(path)!;
        Assert.Equal(1, PackageBases.HashesOf(path));
        Assert.Equal(sha, b.Sha);
        Assert.NotNull(b.Copy);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(b.Copy!))).ToLowerInvariant());
        // Taken again unchanged: neither hashed nor copied again.
        Assert.Equal(b.Copy, PackageBases.Keep(path)!.Copy);
        Assert.Equal(1, PackageBases.HashesOf(path));
        // Written again: hashed once more.
        File.WriteAllBytes(path, RandomNumberGenerator.GetBytes(1 << 19));
        PackageBases.Hash(path);
        var c = PackageBases.Keep(path)!;
        Assert.Equal(2, PackageBases.HashesOf(path));
        PackageBases.Release(b.Copy!);
        PackageBases.Release(c.Copy!);
        File.Delete(path);
    }

    /// <summary>A module whose marks fail as a bug would (an empty <c>First()</c>, a null).</summary>
    sealed class Faulty : ILapinModule, IViewAnnotations
    {
        public string Id => "faulty";
        public string Name => "Faulty";
        public void Register(IModuleRegistry r) => r.Service<IViewAnnotations>(this);
        public IEnumerable<ViewMark> Marks(ViewContext c) => throw new NullReferenceException("a tag with no host");
    }

    [Fact]
    public void E16_a_module_whose_marks_fail_leaves_the_rest_of_the_view_drawn_and_says_so()
    {
        var f = new Fixture(new ArchitectureModule(), new Faulty());
        f.Wall(0, 0, 5, 0);
        f.Session.TakeWarnings();
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = "plan:" + f.Storey })!;
        Assert.NotEmpty(d.ToJsonString());
        Assert.Contains(f.Session.TakeWarnings(), w => w.Contains("Faulty failed"));
    }

    [Theory]
    [InlineData(0.5, 0.1)]
    [InlineData(3, 0.25)]
    [InlineData(40, 0.3)]
    public void B1_a_thick_band_on_an_arc_is_cut_by_the_rule_for_every_curve(double radius, double t)
    {
        // Audit B1.6: Chords, not fixed pi/32 pieces; the outer side (the larger) sets how many, the inner has as many.
        var sweep = Math.PI * 0.75;
        var band = Lapin.Studio.Thick.Build(new Arc(new Vec2(1, 2), radius, 0.2, 0.2 + sweep), t, "centre");
        Assert.Null(band.Problem);
        var n = Chords.Count(radius + t / 2, sweep, 8);
        Assert.Equal(2 * (n + 1), band.Outer.Count);
    }
}
